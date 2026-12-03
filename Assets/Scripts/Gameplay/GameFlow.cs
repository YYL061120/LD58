using System.Collections;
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
    public class GameFlow : MonoBehaviour
    {
        public GameUIRoot ui;
        [Tooltip("Development: start straight at the desk, without title and intro.")]
        public bool skipTitle;

        bool busy;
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
            ui.Talk.OnEvent = OnDialogueEvent;
            Cases.OnCasesChanged += RefreshViews;
            ui.PlayMusic(ui.sounds.bgm);

            busy = true;
            ui.Hud.gameObject.SetActive(false);
            if (skipTitle) StartCoroutine(BeginWeek(false));
            else ui.Title.Show(() => StartCoroutine(BeginWeek(true)));
        }

        void OnDestroy() { if (Cases) Cases.OnCasesChanged -= RefreshViews; }

        // ---------------- week / days ----------------
        IEnumerator BeginWeek(bool intro)
        {
            busy = true;
            if (intro && Cases.Story.HasNode("intro"))
            {
                yield return ui.Overlay.Card("", "", 0.2f, fadeOut: false);
                ui.Title.gameObject.SetActive(false);
                StartCoroutine(ui.Overlay.HideCard());
                yield return PlayStory("intro");
            }
            ui.Title.gameObject.SetActive(false);
            yield return DayStartCard();
            busy = false;
        }

        IEnumerator DayStartCard()
        {
            ui.Play(ui.sounds.dayChange);
            string sub = $"Day {Clock.currentDay} of {Clock.totalDays}\n{GameClock.Hours(Clock.minutesLeftToday)} on the clock\n" +
                         $"{MoneyManager.Usd(Money.totalCollected)} of {MoneyManager.Usd(Money.target)} collected";
            yield return ui.Overlay.Card(Clock.Weekday, sub, 0f, fadeOut: false);
            ShowDesk();
            yield return ui.Overlay.HideCard();
        }

        IEnumerator EndDay(bool outOfHours)
        {
            busy = true;
            ShowDesk();
            string sub = (outOfHours ? "Out of hours for today." : "You clocked out.") +
                         $"\nCollected today: {MoneyManager.Usd(Money.collectedToday)}" +
                         $"\nThis week: {MoneyManager.Usd(Money.totalCollected)} / {MoneyManager.Usd(Money.target)}";
            yield return ui.Overlay.Card("End of " + Clock.Weekday, sub, 0f, fadeOut: false);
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
            string title = everythingClosed ? "Every file closed" : "Friday, 6 PM";
            string sub = everythingClosed ? "Nothing left on your desk.\nTime to report to the boss." : "The week is over.\nThe boss wants a word.";
            yield return ui.Overlay.Card(title, sub, 0f, fadeOut: false);

            string node = Money.EndingNode();
            ui.PlayMusic(node == "ending_bad" ? ui.sounds.endBad : node == "ending_normal" ? ui.sounds.endNormal : ui.sounds.bgm);
            ShowDesk();
            ui.Hud.gameObject.SetActive(false);
            StartCoroutine(ui.Overlay.HideCard());
            if (Cases.Story.HasNode(node)) yield return PlayStory(node);
            ui.Overlay.ShowEnding(Money.EndingTitle(), Summary());
        }

        string Summary()
        {
            var sb = new StringBuilder();
            sb.Append($"Collected this week: <color=#ffd35a>{MoneyManager.Usd(Money.totalCollected)}</color> of {MoneyManager.Usd(Money.target)}\n\n");
            foreach (var c in Cases.cases)
            {
                string line = !c.visible ? "<color=#77778a>file never reached your desk</color>"
                    : c.outcome == CaseOutcome.Collected ? $"<color=#6fd07f>paid {MoneyManager.Usd(c.collected)}</color> of {MoneyManager.Usd(c.owed)}"
                    : c.outcome == CaseOutcome.DeadEnd ? "<color=#e06060>dead end</color>"
                    : $"still open ({MoneyManager.Usd(c.owed)} owed)";
                sb.Append(c.visible ? c.displayName : "???").Append("  -  ").Append(line).Append('\n');
            }
            return sb.ToString();
        }

        IEnumerator PlayStory(string node)
        {
            var runner = new DialogueRunner(Cases.Story, null, Cases);
            if (!runner.Begin(node)) yield break;
            var setup = new TalkSetup { mode = TalkMode.Story, background = ui.art.screen, portrait = ui.art.boss };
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
            ui.Overlay.Confirm($"Clock out for today?\n<size=28><color=#9a9aa8>{GameClock.Hours(Clock.minutesLeftToday)} left on the clock will be lost.</color></size>",
                               "Clock out", "Keep working", () => { if (!busy) StartCoroutine(EndDay(false)); });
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
                ui.Overlay.Toast(why);
                return false;
            }
            busy = true;
            return true;
        }

        public void StartCall(CaseRuntime c)
        {
            if (Begin(c, ActionType.Call, out var runner)) StartCoroutine(CallRoutine(c, runner));
        }

        IEnumerator CallRoutine(CaseRuntime c, DialogueRunner runner)
        {
            ui.Play(ui.sounds.phonePickup);
            var setup = new TalkSetup
            {
                mode = TalkMode.Call,
                background = ui.art.deskPhonePickup ? ui.art.deskPhonePickup : ui.art.desk,
                portrait = c.so ? c.so.portrait : null,
                header = $"CALL  -  {c.displayName}  -  {Fmt.Phone(c.phone)}"
            };
            yield return ui.Talk.Play(setup, runner);
            yield return AfterAction();
        }

        public void StartVisit(CaseRuntime c)
        {
            if (Begin(c, ActionType.Visit, out var runner)) StartCoroutine(VisitRoutine(c, runner));
        }

        IEnumerator VisitRoutine(CaseRuntime c, DialogueRunner runner)
        {
            ui.Play(ui.sounds.car);
            yield return ui.Overlay.Card("Driving...", c.address, 1.8f, fadeOut: false);
            ShowDesk();
            var bgSprite = c.so && c.so.visitBackground ? c.so.visitBackground : ui.art.defaultVisitBg;
            var setup = new TalkSetup
            {
                mode = TalkMode.Visit,
                background = bgSprite,
                portrait = c.so ? c.so.portrait : null,
                header = $"VISIT  -  {c.displayName}  -  {c.address}"
            };
            StartCoroutine(ui.Overlay.HideCard());
            yield return ui.Talk.Play(setup, runner);
            yield return AfterAction();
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

        IEnumerator AfterAction()
        {
            RefreshViews();
            var unlocked = Cases.DrainUnlocks();
            if (unlocked.Count > 0)
            {
                ui.Overlay.Toast((unlocked.Count == 1 ? "New file on your desk: " : "New files on your desk: ") +
                                 string.Join(", ", unlocked.Select(u => u.displayName)), 3.2f);
                yield return new WaitForSeconds(1.2f);
            }

            if (Cases.AllResolved) { yield return new WaitForSeconds(0.6f); yield return EndWeek(true); yield break; }
            if (Clock.minutesLeftToday < 60) { yield return new WaitForSeconds(0.6f); yield return EndDay(true); yield break; }
            busy = false;
        }

        public void OnDialogueEvent(DlgEvent ev)
        {
            if (ev.kind != DlgEventKind.Notice || ev.text == null) return;
            if (ev.text.StartsWith("+$")) ui.Play(ui.sounds.collect);
            else if (ev.text.StartsWith("Case closed")) ui.Play(ui.sounds.deadEnd);
        }
    }
}
