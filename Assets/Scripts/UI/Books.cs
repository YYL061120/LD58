using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtJam.UI
{
    public static class Fmt
    {
        public static string Phone(string p)
        {
            if (string.IsNullOrEmpty(p) || !p.All(char.IsDigit)) return p;
            if (p.Length == 10) return $"{p.Substring(0, 3)}-{p.Substring(3, 3)}-{p.Substring(6)}";
            if (p.Length == 11) return $"{p.Substring(0, 3)}-{p.Substring(3, 4)}-{p.Substring(7)}";
            return p;
        }

        public static string Status(CaseRuntime c) => c.outcome switch
        {
            CaseOutcome.Collected => $"PAID {MoneyManager.Usd(c.collected)}",
            CaseOutcome.DeadEnd => "DEAD END",
            _ => "OPEN"
        };

        public static string ActionLabel(string verb, CaseRuntime c, ActionType t)
        {
            int cost = ActionExecutor.I ? ActionExecutor.I.CostOf(c, t) : 60;
            return cost > 0 ? $"{verb} {c.displayName} (-{GameClock.Hours(cost)})" : $"{verb} {c.displayName}";
        }
    }

    /// <summary>The paper notepad by the desk phone: pick a number, then call.</summary>
    public class PhoneBookView : MonoBehaviour
    {
        GameFlow flow;
        RectTransform list;
        TextMeshProUGUI reason;
        Button callButton;
        CaseRuntime selected;

        public void Build(GameUIRoot ui, GameFlow f)
        {
            flow = f;
            var shade = UIKit.FullImg(transform, "Shade", null, new Color(0, 0, 0, 0.35f), raycast: true);
            shade.gameObject.AddComponent<ClickRelay>().onClick = flow.ShowDesk;
            var pad = UIKit.FullImg(transform, "Notepad", ui.art.phoneBook, ui.art.phoneBook ? Color.white : new Color(1f, 0.93f, 0.55f));
            UIKit.Img(transform, "PadBlocker", null, 405, 20, 580, 1040, new Color(0, 0, 0, 0), raycast: true);
            if (!ui.art.phoneBook) UIKit.Text(transform, "Title", "Telephone", 460, 140, 480, 70, 52, UIKit.PenBlue);
            list = UIKit.Rect(transform, "List", 455, 250, 500, 560);
            callButton = UIKit.Button(transform, "Call", "Call", 465, 840, 480, 70, () => { if (selected != null) flow.StartCall(selected); }, 36);
            reason = UIKit.Text(transform, "Reason", "", 455, 916, 500, 90, 30, UIKit.Bad, TextAlignmentOptions.Top);
            UIKit.Button(transform, "Back", "Back", 1040, 960, 200, 60, flow.ShowDesk, 30);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            if (selected == null || !selected.visible) selected = CaseManager.I.Visible.FirstOrDefault(c => c.IsOpen && c.HasPhone);
            Refresh();
        }

        public void Refresh()
        {
            UIKit.Clear(list);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string number = c.HasPhone ? Fmt.Phone(c.phone) : "no number";
                string name = c.IsOpen ? c.displayName : $"<s>{c.displayName}</s>";
                string tag = c.IsOpen ? "" : $"  <size=24><color=#{(c.outcome == CaseOutcome.Collected ? "2a7a3a" : "a02020")}>{Fmt.Status(c)}</color></size>";
                var b = UIKit.Button(list, "Entry_" + c.id, $"{name}{tag}\n<size=32><color=#1f3a8c>{number}</color></size>", 0, y, 500, 86, () => { selected = cc; Refresh(); }, 42, paper: true);
                var label = b.Label();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                if (cc == selected)
                {
                    var mark = UIKit.Img(b.transform, "Selected", null, 0, 80, 500, 4, UIKit.PenBlue);
                    mark.transform.SetAsFirstSibling();
                    UIKit.Img(b.transform, "SelectedBg", null, 0, 0, 500, 86, new Color(0.2f, 0.3f, 0.8f, 0.12f)).transform.SetAsFirstSibling();
                }
                y += 92;
            }

            if (selected == null)
            {
                callButton.Label().text = "Call";
                callButton.SetEnabled(false);
                reason.text = "Pick a name";
                return;
            }
            callButton.Label().text = Fmt.ActionLabel("Call", selected, ActionType.Call);
            bool ok = ActionExecutor.I.CanStart(selected, ActionType.Call, out var why);
            callButton.SetEnabled(ok);
            reason.text = ok ? "" : why;
        }
    }

    /// <summary>The open address book: pick a debtor, then drive there.</summary>
    public class AddressBookView : MonoBehaviour
    {
        GameFlow flow;
        RectTransform list;
        Image portrait;
        TextMeshProUGUI detail, reason;
        Button driveButton;
        CaseRuntime selected;

        public void Build(GameUIRoot ui, GameFlow f)
        {
            flow = f;
            var shade = UIKit.FullImg(transform, "Shade", null, new Color(0, 0, 0, 0.35f), raycast: true);
            shade.gameObject.AddComponent<ClickRelay>().onClick = flow.ShowDesk;
            UIKit.FullImg(transform, "Book", ui.art.addressBook, ui.art.addressBook ? Color.white : new Color(0.93f, 0.86f, 0.62f));
            UIKit.Img(transform, "BookBlocker", null, 23, 144, 1382, 912, new Color(0, 0, 0, 0), raycast: true);

            UIKit.Text(transform, "Header", "ADDRESSES", 110, 200, 520, 70, 50, UIKit.Ink);
            list = UIKit.Rect(transform, "List", 100, 290, 540, 700);

            portrait = UIKit.Img(transform, "Portrait", null, 760, 205, 320, 240, Color.white);
            portrait.preserveAspect = true;
            detail = UIKit.Text(transform, "Detail", "", 760, 460, 520, 380, 36, UIKit.Ink);
            detail.lineSpacing = 6;
            driveButton = UIKit.Button(transform, "Drive", "Drive there", 770, 850, 500, 70, () => { if (selected != null) flow.StartVisit(selected); }, 36);
            reason = UIKit.Text(transform, "Reason", "", 760, 928, 520, 90, 30, UIKit.Bad, TextAlignmentOptions.Top);
            UIKit.Button(transform, "Back", "Back", 1240, 72, 180, 56, flow.ShowDesk, 30);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            if (selected == null || !selected.visible) selected = CaseManager.I.Visible.FirstOrDefault(c => c.IsOpen && c.HasAddress) ?? CaseManager.I.Visible.FirstOrDefault();
            Refresh();
        }

        public void Refresh()
        {
            UIKit.Clear(list);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string addr = c.HasAddress ? c.address : "address unknown";
                string name = c.IsOpen ? c.displayName : $"<s>{c.displayName}</s>";
                var b = UIKit.Button(list, "Entry_" + c.id, $"{name}\n<size=30><color=#1f3a8c>{addr}</color></size>", 0, y, 540, 86, () => { selected = cc; Refresh(); }, 42, paper: true);
                var label = b.Label();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                if (cc == selected) UIKit.Img(b.transform, "SelectedBg", null, 0, 0, 540, 86, new Color(0.2f, 0.3f, 0.8f, 0.14f)).transform.SetAsFirstSibling();
                y += 92;
            }

            portrait.sprite = selected?.so ? selected.so.portrait : null;
            portrait.enabled = portrait.sprite;
            if (selected == null)
            {
                detail.text = "";
                driveButton.SetEnabled(false);
                reason.text = "";
                return;
            }
            var c2 = selected;
            var addressFact = c2.GetFact("Address");
            string addrLine = c2.HasAddress ? c2.address
                : addressFact != null ? $"<color=#8a8a95><i>{addressFact.value} (unverified)</i></color>" : "<color=#8a8a95>unknown</color>";
            detail.text = $"<size=46>{c2.displayName}</size>\n" +
                          $"<color=#55556a>Address</color>\n{addrLine}\n\n" +
                          $"<color=#55556a>Owes</color> {MoneyManager.Usd(c2.owed)}    <color=#55556a>Status</color> {Fmt.Status(c2)}";
            driveButton.Label().text = Fmt.ActionLabel("Drive to", c2, ActionType.Visit);
            bool ok = ActionExecutor.I.CanStart(c2, ActionType.Visit, out var why);
            driveButton.SetEnabled(ok);
            reason.text = ok ? "" : why;
        }
    }
}
