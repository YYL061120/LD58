using System.Collections;
using System.Linq;
using DebtJam.UI;
using UnityEngine;

namespace DebtJam
{
    // Development shortcuts: start the scene at any screen or conversation (see DevJump and DevMenu).
    public partial class GameFlow
    {
        public bool DevBusy => busy || MessengerBusy;

        /// <summary>Sets the week up as the jump describes, then opens what it points at.</summary>
        IEnumerator DevRun(DevJump j)
        {
            busy = true;
            ui.Title.gameObject.SetActive(false);
            var c = Cases.Get(j.caseId) ?? Cases.cases.FirstOrDefault();
            DevApplyState(j, c);
            ShowDesk();
            if (DevMenu.I) DevMenu.I.Announce(j);

            switch (j.target)
            {
                case "title":
                    ui.Hud.gameObject.SetActive(false);
                    ui.Title.Show(() => StartCoroutine(BeginWeek(true)));
                    yield break;                                  // busy until START, as on a normal launch
                case "intro":
                    ui.Hud.gameObject.SetActive(false);
                    yield return BeginWeek(true);
                    yield break;
                case "daycard":
                    ui.Hud.gameObject.SetActive(false);
                    yield return DayStartCard();
                    break;
                case "desk":
                    break;
                case "computer":
                    ui.Computer.Open();
                    break;
                case "messenger":
                    ui.Computer.Open();
                    ui.Computer.OpenMessenger(c);
                    break;
                case "profile":
                    ui.Computer.Open();
                    ui.Computer.OpenProfile(c);
                    break;
                case "writeoff":
                    // the report dialog over the file, as the player sees it (proof or not is up to the state)
                    c.visible = true;
                    if (c.history.Count == 0) c.history.Add(ActionType.Call);
                    ui.Computer.Open();
                    ui.Computer.OpenProfile(c);
                    busy = false;
                    AskWriteOff(c);
                    yield break;
                case "phonebook":
                    ui.PhoneBook.Open(c);
                    break;
                case "addressbook":
                    ui.AddressBook.Open(c);
                    break;
                case "confirm":
                    busy = false;
                    AskClockOut();
                    yield break;
                case "receipt":
                case "receipt_late":
                    DevSampleLog(j.target == "receipt_late");
                    yield return EndDay(j.target == "receipt_late");
                    yield break;                                  // EndDay hands the next day back
                case "pause":
                    busy = false;
                    ui.Overlay.SetPaused(true);
                    yield break;
                case "newfile":
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return ui.Overlay.NewFile(c.displayName, c.so ? c.so.portrait : null);
                    break;
                case "drive":
                    yield return ui.Overlay.Drive(c.HasAddress ? c.address : DevAddress(c));
                    ShowDesk();
                    yield return ui.Overlay.HideCard();
                    break;
                case "snake":
                    SnakeGame.Show(ui);
                    break;
                case "outofhours":
                    // the hours are gone: the clock-out button glows and waits for the player
                    Clock.minutesLeftToday = 0;
                    Clock.Spend(0);
                    RefreshViews();
                    ui.Overlay.Toast("Out of hours. Clock out when you are ready.", ToastKind.Info, 4.5f);
                    break;
                case "toasts":
                    ui.Overlay.Toast("Pick a file first");
                    yield return new WaitForSecondsRealtime(1.6f);
                    ui.Overlay.Toast("+$3,000 collected", ToastKind.Good);
                    yield return new WaitForSecondsRealtime(1.6f);
                    ui.Overlay.Toast("Not enough time today (needs 4h, 1h left)", ToastKind.Error);
                    break;
                case "call":
                case "sms":
                case "visit":
                    yield return DevAction(c, j.target == "call" ? ActionType.Call : j.target == "sms" ? ActionType.SMS : ActionType.Visit);
                    yield break;                                  // AfterAction frees the desk
                case "node":
                    if (DevNode(c, j.node)) yield break;
                    break;
                case "story":
                    ui.Hud.gameObject.SetActive(false);
                    yield return PlayStory(j.node);
                    ShowDesk();
                    break;
                case "week":
                    DevMoneyFor(j.node);
                    yield return EndWeek(false);
                    yield break;
                case "allclosed":
                    yield return EndWeek(true);
                    yield break;
                case "ending":
                    DevMoneyFor(j.node);
                    ui.Hud.gameObject.SetActive(false);
                    ui.Overlay.ShowEnding(Money.EndingTitle(), Summary(), Money.EndingNode());
                    yield break;
                default:
                    ui.Overlay.Toast("Unknown dev target: " + j.target, ToastKind.Error);
                    break;
            }
            busy = false;
        }

        void DevApplyState(DevJump j, CaseRuntime target)
        {
            Clock.currentDay = Mathf.Clamp(j.day, 1, Clock.totalDays);
            int used = Mathf.Clamp((j.clock - Clock.dayStartHour) * 60, 0, Clock.MinutesPerDay);
            Clock.minutesLeftToday = Clock.MinutesPerDay - used;
            Clock.Spend(0);                                       // tells the HUD

            foreach (var c in Cases.cases)
            {
                var s = j.Case(c.id);
                string state = s != null && !string.IsNullOrEmpty(s.state) ? s.state
                             : j.desk == "closed" && c != target ? "paid" : "open";
                c.outcome = state == "paid" ? CaseOutcome.Collected : state == "dead" ? CaseOutcome.DeadEnd : CaseOutcome.Pending;
                c.collected = state == "paid" ? c.owed : 0;
                if (s != null) foreach (var f in s.flags) c.flags.Add(f);
                if (j.desk != "start" || (s != null && !string.IsNullOrEmpty(s.state))) c.visible = true;
            }
            Cases.DevRefreshVisibility();
            if (target != null) target.visible = true;
            Cases.DrainUnlocks();                                 // nothing set up here is news

            Money.totalCollected = j.money >= 0 ? j.money : Cases.cases.Sum(c => c.collected);
            Money.collectedToday = 0;
            Money.Add(0);
            Cases.CaseChanged(null);
        }

        /// <summary>Starts a real call / text / visit, first making sure it can start (time, number, address).</summary>
        IEnumerator DevAction(CaseRuntime c, ActionType t)
        {
            c.visible = true;
            if (t == ActionType.Visit && !c.HasAddress) c.address = DevAddress(c);
            if (t != ActionType.Visit && !c.HasPhone) c.phone = "5550100";
            int cost = ActionExecutor.I.CostOf(c, t);
            if (!Clock.CanAfford(cost)) { Clock.minutesLeftToday = cost; Clock.Spend(0); }
            busy = false;
            switch (t)
            {
                case ActionType.Call:
                    ui.PhoneBook.Open(c);
                    yield return new WaitForSecondsRealtime(0.45f);
                    StartCall(c);
                    break;
                case ActionType.SMS:
                    ui.Computer.Open();
                    ui.Computer.OpenMessenger(c);
                    yield return new WaitForSecondsRealtime(0.45f);
                    StartSms(c);
                    break;
                case ActionType.Visit:
                    ui.AddressBook.Open(c);
                    yield return new WaitForSecondsRealtime(0.45f);
                    StartVisit(c);
                    break;
            }
        }

        /// <summary>Plays a conversation from any node, staged as the call, text or visit it belongs to. Costs no time.</summary>
        bool DevNode(CaseRuntime c, string node)
        {
            var runner = new DialogueRunner(c.script, c, Cases);
            if (!runner.Begin(node))
            {
                ui.Overlay.Toast($"{c.displayName} has no node '{node}'", ToastKind.Error);
                return false;
            }
            var mode = DevJump.ModeOf(c.script, node);
            c.visible = true;
            c.history.Add(mode);
            busy = true;
            actionCase = c; actionType = mode; actionClock = Clock.ClockText;
            actionCollectedBefore = c.collected; actionOutcomeBefore = c.outcome;
            switch (mode)
            {
                case ActionType.SMS:
                    ui.Computer.Open();
                    ui.Computer.OpenMessenger(c);
                    StartCoroutine(SmsRoutine(c, runner));
                    break;
                case ActionType.Visit:
                    StartCoroutine(VisitRoutine(c, runner, drive: false));
                    break;
                default:
                    StartCoroutine(CallRoutine(c, runner));
                    break;
            }
            return true;
        }

        static string DevAddress(CaseRuntime c)
        {
            var f = c.GetFact("Address");
            if (f == null || string.IsNullOrEmpty(f.value)) return "Somewhere in town";
            int p = f.value.IndexOf('(');
            return (p > 0 ? f.value.Substring(0, p) : f.value).Trim();
        }

        /// <summary>
        /// A believable day for the receipt, with the clock and money to match: three quick actions and an early
        /// clock-out, or a day that ends with a half-day visit and runs out of hours.
        /// </summary>
        void DevSampleLog(bool late)
        {
            if (todayLog.Count > 0) return;
            string Name(string id, string fallback) => Cases.Get(id)?.displayName ?? fallback;
            var green = new Color(0.15f, 0.5f, 0.22f);
            var red = new Color(0.7f, 0.15f, 0.15f);
            todayLog.Add(new OverlayView.ReceiptLine { left = $"12:00 TEXT {Name("A", "David")}", right = "+$3,000", color = green });
            if (late)
            {
                todayLog.Add(new OverlayView.ReceiptLine { left = $"13:00 CALL {Name("C", "Karl")}", right = "DEAD END", color = red });
                todayLog.Add(new OverlayView.ReceiptLine { left = $"14:00 VISIT {Name("B", "Dale")}", right = "+$7,000", color = green });
            }
            else
            {
                todayLog.Add(new OverlayView.ReceiptLine { left = $"13:00 CALL {Name("B", "Dale")}", right = "-" });
                todayLog.Add(new OverlayView.ReceiptLine { left = $"14:00 CALL {Name("C", "Karl")}", right = "DEAD END", color = red });
            }
            int today = late ? 10000 : 3000;
            Clock.minutesLeftToday = late ? 0 : Clock.MinutesPerDay - 180;
            Clock.Spend(0);
            Money.collectedToday = today;
            if (Money.totalCollected < today) Money.totalCollected = today;
            Money.Add(0);
        }

        /// <summary>Makes sure the week's money leads to the asked ending.</summary>
        void DevMoneyFor(string endingNode)
        {
            int m = Money.totalCollected;
            if (endingNode == "ending_good" && m < Money.Target) m = Money.Target;
            else if (endingNode == "ending_normal" && (m < Money.normalThreshold || m >= Money.Target)) m = Money.normalThreshold;
            else if (endingNode == "ending_bad" && m >= Money.normalThreshold) m = Money.normalThreshold / 2;
            Money.totalCollected = m;
            Money.Add(0);
        }

        // ---------------- live cheats (no restart) ----------------
        public void DevAfterCheat()
        {
            foreach (var u in Cases.DrainUnlocks()) u.visible = true;
            RefreshViews();
        }

        public bool DevEndDay()
        {
            if (DevBusy || ui.Overlay.Busy) return false;
            StartCoroutine(EndDay(false));
            return true;
        }
    }
}
