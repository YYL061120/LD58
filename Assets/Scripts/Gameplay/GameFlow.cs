using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DebtJam.UI;
using UnityEngine;

namespace DebtJam
{
    /// <summary>
    /// The week from title to ending: opens views, starts actions, ends days and picks the ending.
    /// Rules live in the managers; this only sequences them.
    /// </summary>
    public partial class GameFlow : MonoBehaviour
    {
        public GameUIRoot ui;
        [Tooltip("Development: start straight at the desk, without title and intro.")]
        public bool skipTitle;
        [Tooltip("Development: F1 or ` opens a menu that jumps to any screen or conversation, F2 repeats the last jump. Only in the editor and in test builds; the itch.io build never has it.")]
        public bool devMenu = true;
#if UNITY_EDITOR || DEBTLINE_TEST   // DEBTLINE_TEST is set by DebtlineSetup.BuildWebGL for the local test build
        bool DevTools => devMenu;
#else
        bool DevTools => false;
#endif

        bool busy;
        readonly List<OverlayView.ReceiptLine> todayLog = new();
        GameClock Clock => GameClock.I;
        MoneyManager Money => MoneyManager.I;
        CaseManager Cases => CaseManager.I;
        bool MessengerBusy => ui.Computer && ui.Computer.Messenger.Running;

        void Start()
        {
            if (!ui) ui = GetComponent<GameUIRoot>() ? GetComponent<GameUIRoot>() : FindAnyObjectByType<GameUIRoot>();
            if (!ui || !Cases || !Clock || !Money || !ActionExecutor.I)
            {
                Debug.LogError("[GameFlow] Scene is missing GameUIRoot or a manager. Run Tools > Debtline > Set Up Gameplay Scene.");
                enabled = false;
                return;
            }
            ui.Build(this);
            if (DevTools) gameObject.AddComponent<DevMenu>().Build(ui, this);
            ui.Talk.OnEvent = OnDialogueEvent;
            Cases.OnCasesChanged += RefreshViews;
            Loc.Changed += RefreshViews;
            ui.PlayMusic(ui.sounds.bgm);

            busy = true;
            ui.Hud.gameObject.SetActive(false);
            var jump = DevTools ? DevJump.TakePending() : null;
            if (jump != null) StartCoroutine(DevRun(jump));
            else if (skipTitle) StartCoroutine(BeginWeek(false));
            else ui.Title.Show(() => StartCoroutine(BeginWeek(true)));
        }

        void OnDestroy() { if (Cases) Cases.OnCasesChanged -= RefreshViews; Loc.Changed -= RefreshViews; }

        // ---------------- week / days ----------------
        IEnumerator BeginWeek(bool intro)
        {
            busy = true;
            if (intro && Cases.Story.HasNode("intro"))
            {
                ui.FadeOutMusic(0.8f);   // the boss's call plays over silence: typing blips and his moods only
                yield return ui.Overlay.Card("", "", 0.2f, fadeOut: false);
                ui.Title.gameObject.SetActive(false);
                StartCoroutine(ui.Overlay.HideCard());
                yield return PlayStory("intro", endBlack: true);   // straight into the day card, no glimpse of the desk
                ui.PlayMusic(ui.sounds.bgm);
            }
            ui.Title.gameObject.SetActive(false);
            yield return DayStartCard();
            busy = false;
        }

        IEnumerator DayStartCard()
        {
            ui.Play(ui.sounds.dayChange);
            todayLog.Clear();
            int open = Cases.cases.Count(c => c.visible && c.IsOpen);
            string sub = Loc.F(open == 1 ? "{0} on the clock  -  {1} open file" : "{0} on the clock  -  {1} open files", GameClock.Hours(Clock.minutesLeftToday), open) + "\n" +
                         Loc.F("{0} of {1} collected", $"<color=#ffd35a>{MoneyManager.Usd(Money.totalCollected)}</color>", MoneyManager.Usd(Money.Target));
            yield return ui.Overlay.DayCard(Clock.currentDay, Clock.totalDays, sub);
            ShowDesk();
            yield return ui.Overlay.HideCard();
        }

        IEnumerator EndDay(bool outOfHours)
        {
            busy = true;
            ShowDesk();
            yield return ui.Overlay.Receipt(Loc.T(outOfHours ? "OUT OF HOURS" : "CLOCKED OUT"), DayReceipt());
            yield return ui.Overlay.Card("", "", 0.25f, fadeOut: false);
            if (!Clock.AdvanceDay())
            {
                yield return EndWeek(false);
                yield break;
            }
            Money.StartNewDay();
            yield return DayStartCard();
            busy = false;
        }

        IEnumerator EndWeek(bool everythingClosed)
        {
            busy = true;
            string title = Loc.T(everythingClosed ? "Every file closed" : "Friday, 6 PM");
            string sub = Loc.T(everythingClosed ? "Nothing left on your desk.\nTime to report to the boss." : "The week is over.\nThe boss wants a word.");
            yield return ui.Overlay.Card(title, sub, 0f, fadeOut: false);

            string node = Money.EndingNode();
            ui.PlayMusic(node == "ending_bad" ? ui.sounds.endBad : node == "ending_normal" ? ui.sounds.endNormal : ui.sounds.bgm);
            ShowDesk();
            ui.Hud.gameObject.SetActive(false);
            StartCoroutine(ui.Overlay.HideCard());
            if (Cases.Story.HasNode(node)) yield return PlayStory(node, endBlack: true);   // straight into the ending picture
            ui.Overlay.ShowEnding(Money.EndingTitle(), Summary(), node);
        }

        /// <summary>The till receipt printed at the end of a day: every action taken and what it brought in.</summary>
        List<OverlayView.ReceiptLine> DayReceipt()
        {
            var ink = UIKit.Ink;
            var muted = new Color(0.45f, 0.43f, 0.4f);
            var lines = new List<OverlayView.ReceiptLine>
            {
                new() { left = Loc.T("DEBTLINE RECOVERY"), big = true },
                new() { left = Loc.F("DAILY REPORT  -  {0}", Loc.T(Clock.Weekday).ToUpperInvariant()), color = muted },
                new() { rule = true },
            };
            if (todayLog.Count == 0) lines.Add(new() { left = Loc.T("no calls, no visits"), color = muted });
            lines.AddRange(todayLog);
            lines.Add(new() { rule = true });
            lines.Add(new() { left = Loc.T("HOURS USED"), right = $"{GameClock.Hours(Clock.MinutesUsedToday)} / {GameClock.Hours(Clock.MinutesPerDay)}", color = ink });
            lines.Add(new() { left = Loc.T("TODAY"), right = MoneyManager.Usd(Money.collectedToday), big = true, color = Money.collectedToday > 0 ? new Color(0.15f, 0.5f, 0.22f) : ink });
            lines.Add(new() { left = Loc.T("WEEK"), right = $"{MoneyManager.Usd(Money.totalCollected)} / {MoneyManager.Usd(Money.Target)}", color = ink });
            lines.Add(new() { rule = true });
            lines.Add(new() { left = Loc.T(Clock.IsLastDay ? "the boss is waiting." : "see you tomorrow."), color = muted });
            return lines;
        }

        string Summary()
        {
            var sb = new StringBuilder();
            sb.Append(Loc.F("Collected this week: {0} of {1}", $"<color=#ffd35a>{MoneyManager.Usd(Money.totalCollected)}</color>", MoneyManager.Usd(Money.Target)));
            if (Money.writtenOff > 0)
                sb.Append("  <color=#9a9aa8>" + Loc.F("({0} minus {1} written off)", MoneyManager.Usd(Money.weekTarget), MoneyManager.Usd(Money.writtenOff)) + "</color>");
            sb.Append("\n\n");
            foreach (var c in Cases.cases)
            {
                string line = !c.visible ? $"<color=#77778a>{Loc.T("file never reached your desk")}</color>"
                    : c.outcome == CaseOutcome.Collected ? $"<color=#6fd07f>{Loc.F("paid {0}", MoneyManager.Usd(c.collected))}</color> {Loc.F("of {0}", MoneyManager.Usd(c.owed))}"
                    : c.outcome == CaseOutcome.DeadEnd && c.writtenOff ? $"<color=#e0b43c>{Loc.T("written off")}</color> <color=#9a9aa8>{Loc.F("(target -{0})", MoneyManager.Usd(Money.CutFor(c)))}</color>"
                    : c.outcome == CaseOutcome.DeadEnd ? $"<color=#e06060>{Loc.T("dead end")}</color> <color=#9a9aa8>{Loc.T("(found the hard way)")}</color>"
                    : Loc.F("still open ({0} owed)", MoneyManager.Usd(c.owed));
                sb.Append(c.visible ? c.displayName : "???").Append("  -  ").Append(line).Append('\n');
            }
            return sb.ToString();
        }

        IEnumerator PlayStory(string node, bool endBlack = false, CaseRuntime about = null)
        {
            var runner = new DialogueRunner(Cases.Story, about, Cases);   // about: the file the boss talks about ({name}, {cut})
            if (!runner.Begin(node)) yield break;
            var setup = new TalkSetup
            {
                mode = TalkMode.Story, background = ui.art.screen, sceneKey = "office",
                who = "boss", figure = ui.art.boss, portrait = ui.art.boss, endBlack = endBlack
            };
            yield return ui.Talk.Play(setup, runner);
        }

        // ---------------- navigation ----------------
        public void ShowDesk()
        {
            if (MessengerBusy) return;
            ui.Computer.gameObject.SetActive(false);
            ui.PhoneBook.gameObject.SetActive(false);
            ui.AddressBook.gameObject.SetActive(false);
            ui.Hud.gameObject.SetActive(true);
            ui.Hud.Refresh();
        }

        public void OpenComputer() { if (!busy) ui.Computer.Open(); }
        public void OpenPhoneBook() { if (!busy) ui.PhoneBook.Open(); }
        public void OpenAddressBook() { if (!busy) ui.AddressBook.Open(); }

        public void AskClockOut()
        {
            if (busy || MessengerBusy || ui.Overlay.Busy) return;
            // nothing left to lose: no need to ask
            if (Cases.AllResolved) { StartCoroutine(EndWeek(true)); return; }
            if (Clock.minutesLeftToday < 60) { StartCoroutine(EndDay(true)); return; }
            ui.Overlay.Confirm(Loc.T("Clock out for today?") + "\n<size=28><color=#9a9aa8>" + Loc.F("{0} left on the clock will be lost.", GameClock.Hours(Clock.minutesLeftToday)) + "</color></size>",
                               Loc.T("Clock out"), Loc.T("Keep working"), () => { if (!busy) StartCoroutine(EndDay(false)); });
        }

        void RefreshViews()
        {
            if (!ui || !ui.Hud) return;
            ui.Hud.Refresh();
            if (ui.PhoneBook.gameObject.activeSelf) ui.PhoneBook.Refresh();
            if (ui.AddressBook.gameObject.activeSelf) ui.AddressBook.Refresh();
            if (ui.Computer.gameObject.activeSelf) ui.Computer.Refresh();
        }

        // ---------------- actions ----------------
        bool Begin(CaseRuntime c, ActionType t, out DialogueRunner runner)
        {
            runner = null;
            if (busy || MessengerBusy) return false;
            if (!ActionExecutor.I.TryStart(c, t, out runner, out var why))
            {
                ui.Overlay.Toast(why, ToastKind.Error);
                return false;
            }
            busy = true;
            actionCase = c; actionType = t;
            actionClock = ClockBefore(t, c);
            actionCollectedBefore = c.collected; actionOutcomeBefore = c.outcome;
            return true;
        }

        public void StartCall(CaseRuntime c)
        {
            if (Begin(c, ActionType.Call, out var runner)) StartCoroutine(CallRoutine(c, runner));
        }

        IEnumerator CallRoutine(CaseRuntime c, DialogueRunner runner)
        {
            var setup = new TalkSetup
            {
                mode = TalkMode.Call,
                background = ui.art.deskPhonePickup ? ui.art.deskPhonePickup : ui.art.desk,
                who = GameArt.KeyOf(c.displayName),
                portrait = c.so ? c.so.portrait : null,
                title = c.displayName,
                subtitle = Fmt.Phone(c.phone)
            };
            yield return ui.Talk.Play(setup, runner);
            yield return AfterAction();
        }

        public void StartVisit(CaseRuntime c)
        {
            if (Begin(c, ActionType.Visit, out var runner)) StartCoroutine(VisitRoutine(c, runner));
        }

        IEnumerator VisitRoutine(CaseRuntime c, DialogueRunner runner, bool drive = true)
        {
            if (drive) yield return ui.Overlay.Drive(c.address);
            ShowDesk();
            var bgSprite = c.so && c.so.visitBackground ? c.so.visitBackground : ui.art.defaultVisitBg;
            var setup = new TalkSetup
            {
                mode = TalkMode.Visit,
                sceneKey = SceneFor(c),
                background = bgSprite,
                who = GameArt.KeyOf(c.displayName),
                portrait = c.so ? c.so.portrait : null,
                title = c.displayName,
                subtitle = c.address,
                showAtStart = !drive
            };
            if (drive) StartCoroutine(ui.Overlay.HideCard());
            yield return ui.Talk.Play(setup, runner);
            yield return AfterAction();
        }

        /// <summary>Where a visit takes place: the story file's header @bg, else the usual place for that file.</summary>
        static string SceneFor(CaseRuntime c)
        {
            if (!string.IsNullOrEmpty(c.scene)) return c.scene;
            switch (c.id)
            {
                case "A": return "dorm";
                case "B": return "warehouse";
                case "D": return "apartment";
                case "E": return "willow";
                case "F": return "store";
                default: return "house";
            }
        }

        public void StartSms(CaseRuntime c)
        {
            if (Begin(c, ActionType.SMS, out var runner)) StartCoroutine(SmsRoutine(c, runner));
        }

        IEnumerator SmsRoutine(CaseRuntime c, DialogueRunner runner)
        {
            ui.Play(ui.sounds.msgSend, 0.5f);
            yield return ui.Computer.Messenger.Run(c, runner);
            yield return new WaitForSeconds(0.4f);
            yield return AfterAction();
        }

        CaseRuntime actionCase;
        ActionType actionType;
        string actionClock;
        int actionCollectedBefore;
        CaseOutcome actionOutcomeBefore;

        /// <summary>Clock time when an action started (TryStart has already paid for it).</summary>
        string ClockBefore(ActionType t, CaseRuntime c)
        {
            int cost = ActionExecutor.I.CostOf(c, t);
            int m = Clock.dayStartHour * 60 + Clock.MinutesUsedToday - cost;
            return $"{m / 60:00}:{m % 60:00}";
        }

        void LogAction()
        {
            var c = actionCase;
            if (c == null) return;
            string verb = Loc.T(actionType == ActionType.Call ? "CALL" : actionType == ActionType.Visit ? "VISIT" : "TEXT");
            string result; Color color = UIKit.Ink;
            if (c.collected > actionCollectedBefore) { result = "+" + MoneyManager.Usd(c.collected - actionCollectedBefore); color = new Color(0.15f, 0.5f, 0.22f); }
            else if (c.outcome == CaseOutcome.DeadEnd && actionOutcomeBefore != CaseOutcome.DeadEnd) { result = Loc.T("DEAD END"); color = new Color(0.7f, 0.15f, 0.15f); }
            else result = "-";
            todayLog.Add(new OverlayView.ReceiptLine { left = $"{actionClock} {verb} {c.displayName}", right = result, color = color });
            actionCase = null;
        }

        IEnumerator AfterAction()
        {
            // the phone book / address book sits right under the dialogue box; keep clicks that were
            // meant to advance the last line from landing on "Call" or "Drive" and starting another action
            float guardUntil = Time.unscaledTime + 0.7f;
            var modeBefore = ui.Hud.Mode;
            // a dead end the player ran into instead of reporting it: closed, but nothing off the target
            bool hardWay = actionCase != null && actionOutcomeBefore == CaseOutcome.Pending && actionCase.outcome == CaseOutcome.DeadEnd;
            LogAction();
            RefreshViews();
            yield return new WaitForSeconds(0.15f);
            foreach (var u in Cases.DrainUnlocks())
                yield return ui.Overlay.NewFile(u.displayName, u.so ? u.so.portrait : null);

            // the day never ends by itself (the player may still be reading a message): the clock-out button
            // lights up instead, and a toast says why
            RefreshViews();
            var mode = ui.Hud.Mode;
            if (hardWay)
                ui.Overlay.Toast(Loc.T("Dead end, found the hard way: nothing off your target. Report dead ends from the file before they eat your hours."), ToastKind.Error, 5.5f);
            else if (mode != modeBefore && mode == HudView.ClockOutMode.Report)
                ui.Overlay.Toast(Loc.T("Every file is closed. Press REPORT when you are done."), ToastKind.Good, 4.5f);
            else if (mode != modeBefore && mode == HudView.ClockOutMode.OutOfHours)
                ui.Overlay.Toast(Loc.T("Out of hours. Clock out when you are ready."), ToastKind.Info, 4.5f);
            while (Time.unscaledTime < guardUntil) yield return null;
            busy = false;
        }

        public void OnDialogueEvent(DlgEvent ev)
        {
            if (ev.kind != DlgEventKind.Notice || ev.text == null) return;
            if (ev.cmd == "collect") ui.Play(ui.sounds.collect);
            else if (ev.cmd == "deadend") ui.Play(ui.sounds.deadEnd);
        }
    }
}
