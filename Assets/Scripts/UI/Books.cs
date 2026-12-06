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
            CaseOutcome.Collected => Loc.F("PAID {0}", MoneyManager.Usd(c.collected)),
            CaseOutcome.DeadEnd => Loc.T(c.writtenOff ? "WRITTEN OFF" : "DEAD END"),
            _ => Loc.T("OPEN")
        };

        public static string ActionLabel(string verb, CaseRuntime c, ActionType t)
        {
            int cost = ActionExecutor.I ? ActionExecutor.I.CostOf(c, t) : 60;
            return cost > 0 ? Loc.F("{0} {1} (-{2})", Loc.T(verb), c.displayName, GameClock.Hours(cost)) : Loc.F("{0} {1}", Loc.T(verb), c.displayName);
        }
    }

    /// <summary>The paper notepad by the desk phone: pick a number, then call.</summary>
    public class PhoneBookView : MonoBehaviour
    {
        GameFlow flow;
        GameUIRoot ui;
        RectTransform list, content;
        Image shade;
        TextMeshProUGUI reason;
        Button callButton;
        CaseRuntime selected;

        public void Build(GameUIRoot root, GameFlow f)
        {
            ui = root; flow = f;
            var shade = UIKit.FullImg(transform, "Shade", null, new Color(0, 0, 0, 0.35f), raycast: true);
            shade.gameObject.AddComponent<ClickRelay>().onClick = flow.ShowDesk;
            this.shade = shade;
            content = UIKit.Fill(transform, "Content");
            var pad = UIKit.FullImg(content, "Notepad", ui.art.phoneBook, ui.art.phoneBook ? Color.white : new Color(1f, 0.93f, 0.55f));
            UIKit.Img(content, "PadBlocker", null, 405, 20, 580, 1040, new Color(0, 0, 0, 0), raycast: true);
            if (!ui.art.phoneBook) UIKit.Text(content, "Title", "Telephone", 460, 140, 480, 70, 52, UIKit.PenBlue);
            list = UIKit.Rect(content, "List", 455, 250, 500, 560);
            callButton = UIKit.Button(content, "Call", "Call", 465, 840, 480, 70, () => { if (selected != null) flow.StartCall(selected); }, 36);
            UIKit.Skin(callButton);
            UIKit.Icon(callButton, "icon_call");
            reason = UIKit.Text(content, "Reason", "", 455, 916, 500, 90, 30, UIKit.Bad, TextAlignmentOptions.Top);
            UIKit.Skin(UIKit.Button(content, "Back", "Back", 1040, 960, 200, 60, flow.ShowDesk, 30));
        }

        public void Open() => Open(null);

        /// <summary>Opens the book, on the given file if there is one.</summary>
        public void Open(CaseRuntime pick)
        {
            gameObject.SetActive(true);
            if (pick != null && pick.visible) selected = pick;
            // open on someone you can still act on: a closed file is only kept if nobody else is left
            else if (selected == null || !selected.visible || !selected.IsOpen) selected = CaseManager.I.Visible.FirstOrDefault(c => c.IsOpen && c.HasPhone) ?? (selected != null && selected.visible ? selected : null);
            Refresh();
            BookAnim.In(ui, shade, content, 0.35f);
        }

        public void Refresh()
        {
            UIKit.Clear(list);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string number = c.HasPhone ? Fmt.Phone(c.phone) : Loc.T("no number");
                string name = c.IsOpen ? c.displayName : $"<s>{c.displayName}</s>";
                string tag = c.IsOpen ? "" : $"  <size=24><color=#{(c.outcome == CaseOutcome.Collected ? "2a7a3a" : "a02020")}>{Fmt.Status(c)}</color></size>";
                var b = UIKit.Button(list, "Entry_" + c.id, $"{name}{tag}\n<size=32><color=#1f3a8c>{number}</color></size>", 0, y, 500, 86, () => { if (selected != cc) ui.Sfx("paper", 0.4f); selected = cc; Refresh(); }, 42, paper: true);
                BookAnim.Entry(b, c, 500);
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
                callButton.Label().text = Loc.T("Call");
                callButton.SetEnabled(false);
                reason.text = Loc.T("Pick a name");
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
        GameUIRoot ui;
        RectTransform list, content;
        Image portrait, shade;
        TextMeshProUGUI detail, reason;
        Button driveButton;
        CaseRuntime selected;

        public void Build(GameUIRoot root, GameFlow f)
        {
            ui = root; flow = f;
            var shade = UIKit.FullImg(transform, "Shade", null, new Color(0, 0, 0, 0.35f), raycast: true);
            shade.gameObject.AddComponent<ClickRelay>().onClick = flow.ShowDesk;
            this.shade = shade;
            content = UIKit.Fill(transform, "Content");
            UIKit.FullImg(content, "Book", ui.art.addressBook, ui.art.addressBook ? Color.white : new Color(0.93f, 0.86f, 0.62f));
            UIKit.Img(content, "BookBlocker", null, 23, 144, 1382, 912, new Color(0, 0, 0, 0), raycast: true);

            UIKit.Text(content, "Header", "ADDRESSES", 110, 200, 520, 70, 50, UIKit.Ink);
            list = UIKit.Rect(content, "List", 100, 290, 540, 700);

            portrait = UIKit.Img(content, "Portrait", null, 760, 205, 320, 240, Color.white);
            portrait.preserveAspect = true;
            detail = UIKit.Text(content, "Detail", "", 760, 460, 520, 380, 36, UIKit.Ink);
            detail.lineSpacing = 6;
            driveButton = UIKit.Button(content, "Drive", "Drive there", 770, 850, 500, 70, () => { if (selected != null) flow.StartVisit(selected); }, 36);
            UIKit.Skin(driveButton);
            UIKit.Icon(driveButton, "icon_visit");
            reason = UIKit.Text(content, "Reason", "", 760, 928, 520, 90, 30, UIKit.Bad, TextAlignmentOptions.Top);
            UIKit.Skin(UIKit.Button(content, "Back", "Back", 1240, 96, 180, 56, flow.ShowDesk, 30));
        }

        public void Open() => Open(null);

        /// <summary>Opens the book, on the given file if there is one.</summary>
        public void Open(CaseRuntime pick)
        {
            gameObject.SetActive(true);
            if (pick != null && pick.visible) selected = pick;
            else if (selected == null || !selected.visible || !selected.IsOpen)
                selected = CaseManager.I.Visible.FirstOrDefault(c => c.IsOpen && c.HasAddress) ?? (selected != null && selected.visible ? selected : CaseManager.I.Visible.FirstOrDefault());
            Refresh();
            BookAnim.In(ui, shade, content, 0.35f);
        }

        public void Refresh()
        {
            UIKit.Clear(list);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string addr = c.HasAddress ? Loc.T(c.address) : Loc.T("address unknown");
                string name = c.IsOpen ? c.displayName : $"<s>{c.displayName}</s>";
                var b = UIKit.Button(list, "Entry_" + c.id, $"{name}\n<size=30><color=#1f3a8c>{addr}</color></size>", 0, y, 540, 86, () => { if (selected != cc) ui.Sfx("paper", 0.4f); selected = cc; Refresh(); }, 42, paper: true);
                BookAnim.Entry(b, c, 540);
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
            string addrLine = c2.HasAddress ? Loc.T(c2.address)
                : addressFact != null ? $"<color=#8a8a95><i>{Loc.T(addressFact.value)} {Loc.T("(unverified)")}</i></color>" : $"<color=#8a8a95>{Loc.T("unknown")}</color>";
            detail.text = $"<size=46>{c2.displayName}</size>\n" +
                          $"<color=#55556a>{Loc.T("Address")}</color>\n{addrLine}\n\n" +
                          $"<color=#55556a>{Loc.T("Owes")}</color> {MoneyManager.Usd(c2.owed)}    <color=#55556a>{Loc.T("Status")}</color> {Fmt.Status(c2)}";
            driveButton.Label().text = Fmt.ActionLabel("Drive to", c2, ActionType.Visit);
            bool ok = ActionExecutor.I.CanStart(c2, ActionType.Visit, out var why);
            driveButton.SetEnabled(ok);
            reason.text = ok ? "" : why;
        }
    }

    /// <summary>Shared feel for the paper books: slide in, wobble entries, stamp closed files.</summary>
    static class BookAnim
    {
        public static void In(GameUIRoot ui, Image shade, RectTransform content, float shadeAlpha)
        {
            if (shade) { shade.color = new Color(0, 0, 0, 0); Juice.Fade(shade, shadeAlpha, 0.2f); }
            if (content)
            {
                Juice.Kill(content);
                content.anchoredPosition = Vector2.zero;
                content.localEulerAngles = new Vector3(0, 0, 2.5f);
                Juice.SlideIn(content, new Vector2(0, -700), 0.4f, Ease.OutBackSoft);
                Juice.Rotate(content, 0, 0.45f, Ease.OutBackSoft);
            }
            ui?.Sfx("paper", 0.8f);
        }

        public static void Entry(Button b, CaseRuntime c, float width)
        {
            var sp = b.gameObject.AddComponent<Springy>();
            sp.hover = 1.025f; sp.press = 0.98f; sp.tilt = true;
            Juice.Center((RectTransform)b.transform);
            if (c.IsOpen) return;
            var stamp = GameArt.UI(c.outcome == CaseOutcome.Collected ? "stamp_paid_s" : "stamp_deadend_s");
            if (!stamp) return;
            float w = stamp.rect.width * 0.8f, h = stamp.rect.height * 0.8f;
            var img = UIKit.Img(b.transform, "Stamp", stamp, width - w - 10, (86 - h) / 2, w, h, new Color(1, 1, 1, 0.85f));
            img.transform.localEulerAngles = new Vector3(0, 0, -8);
        }
    }
}
