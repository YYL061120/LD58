using System.Collections;
using DebtJam.UI;
using UnityEngine;

namespace DebtJam
{
    // Reporting a dead end. From what a debtor said, the player decides a file can't be collected and reports it
    // from the profile window. Right (the file is a dead end and its proof flag is set): the boss calls in, takes
    // part of the debt off the week's target, and the file closes as written off. Wrong, or right without the
    // proof yet: he turns it down the same way in both cases (so a report never gives away the answer), and the
    // call costs an hour. A dead end the player only runs into (a wasted visit) closes with nothing off the target.
    public partial class GameFlow
    {
        const int WriteOffPenaltyMinutes = 60;

        public void AskWriteOff(CaseRuntime c)
        {
            if (c == null || !c.IsOpen || busy || MessengerBusy || ui.Overlay.Busy) return;
            if (!c.Contacted)
            {
                ui.Overlay.Toast(Loc.F("Talk to {0} first. The boss will want a reason.", c.displayName), ToastKind.Error);
                return;
            }
            ui.Overlay.Confirm(
                Loc.F("Report {0} as a dead end?", c.displayName) + "\n<size=28><color=#9a9aa8>" + Loc.F("Right: {0} comes off your target.", MoneyManager.Usd(Money.CutFor(c))) + "\n" +
                Loc.T("Wrong, or no proof yet: the boss says no, and it costs an hour.") + "</color></size>",
                Loc.T("Report"), Loc.T("Not yet"), () => { if (!busy) StartCoroutine(WriteOffRoutine(c)); });
        }

        IEnumerator WriteOffRoutine(CaseRuntime c)
        {
            busy = true;
            bool right = c.IsDeadFile && c.HasProof;
            bool fromComputer = ui.Computer.gameObject.activeSelf;
            string clock = Clock.ClockText;
            var modeBefore = ui.Hud.Mode;
            int cut = Money.CutFor(c);

            ui.Sfx("stamp", 0.8f);
            yield return new WaitForSeconds(0.4f);
            ui.Sfx("ring", 0.7f);
            yield return new WaitForSeconds(0.6f);

            if (right) Cases.WriteOff(c);           // the file reads WRITTEN OFF from here on; the target drops after the call
            string node = !right ? "writeoff_no"
                        : Cases.Story.HasNode("writeoff_ok_" + c.id) ? "writeoff_ok_" + c.id : "writeoff_ok";
            if (Cases.Story.HasNode(node)) yield return PlayStory(node, about: c);

            if (right) Money.WriteOff(cut);
            else Clock.Spend(Mathf.Min(WriteOffPenaltyMinutes, Clock.minutesLeftToday));
            todayLog.Add(new OverlayView.ReceiptLine
            {
                left = $"{clock} {Loc.Pick("REPORT", "上报")} {c.displayName}",
                right = Loc.T(right ? "WRITTEN OFF" : "REJECTED"),
                color = right ? new Color(0.62f, 0.45f, 0.05f) : new Color(0.7f, 0.15f, 0.15f)
            });

            ShowDesk();
            if (fromComputer) { ui.Computer.Open(); ui.Computer.OpenProfile(c); }
            RefreshViews();
            ui.Overlay.Toast(right ? Loc.F("Written off: target -{0}", MoneyManager.Usd(cut)) : Loc.T("Report rejected: -1h"), right ? ToastKind.Good : ToastKind.Error, 3.5f);
            yield return new WaitForSeconds(0.5f);
            foreach (var u in Cases.DrainUnlocks())
                yield return ui.Overlay.NewFile(u.displayName, u.so ? u.so.portrait : null);

            RefreshViews();
            var mode = ui.Hud.Mode;
            if (mode != modeBefore && mode == HudView.ClockOutMode.Report)
                ui.Overlay.Toast(Loc.T("Every file is closed. Press REPORT when you are done."), ToastKind.Good, 4.5f);
            else if (mode != modeBefore && mode == HudView.ClockOutMode.OutOfHours)
                ui.Overlay.Toast(Loc.T("Out of hours. Clock out when you are ready."), ToastKind.Info, 4.5f);
            busy = false;
        }
    }
}
