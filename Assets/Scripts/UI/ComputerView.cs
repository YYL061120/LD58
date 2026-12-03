using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>The monitor: desktop icons, the messenger (SMS) and the debtor profile window.</summary>
    public class ComputerView : MonoBehaviour
    {
        public MessengerWindow Messenger { get; private set; }
        public ProfileWindow Profile { get; private set; }
        GameFlow flow;

        public void Build(GameUIRoot ui, GameFlow f)
        {
            flow = f;
            var a = ui.art;
            UIKit.FullImg(transform, "Screen", a.screen, a.screen ? Color.white : new Color(0.3f, 0.5f, 0.8f));
            var hProfile = UIKit.FullImg(transform, "ProfileHover", a.iconProfileHover, Color.white).gameObject;
            var hMessage = UIKit.FullImg(transform, "MessageHover", a.iconMessageHover, Color.white).gameObject;
            var hReturn = UIKit.FullImg(transform, "ReturnHover", a.iconReturnHover, Color.white).gameObject;
            UIKit.Hotspot(transform, "Hot_Profile", 30, 138, 125, 152, hProfile, () => OpenProfile(null));
            UIKit.Hotspot(transform, "Hot_Message", 28, 332, 135, 132, hMessage, () => OpenMessenger(null));
            UIKit.Hotspot(transform, "Hot_Return", 32, 512, 122, 120, hReturn, () => { if (!Messenger.Running) flow.ShowDesk(); });

            var mRoot = UIKit.Fill(transform, "Messenger");
            Messenger = mRoot.gameObject.AddComponent<MessengerWindow>();
            Messenger.Build(ui, f);
            var pRoot = UIKit.Fill(transform, "Profile");
            Profile = pRoot.gameObject.AddComponent<ProfileWindow>();
            Profile.Build(ui);
            mRoot.gameObject.SetActive(false);
            pRoot.gameObject.SetActive(false);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
        }

        public void OpenMessenger(CaseRuntime c)
        {
            if (Messenger.Running) return;
            Profile.gameObject.SetActive(false);
            Messenger.Open(c);
        }

        public void OpenProfile(CaseRuntime c)
        {
            if (Messenger.Running) return;
            Messenger.gameObject.SetActive(false);
            Profile.Open(c);
        }

        public void Refresh()
        {
            if (Messenger.gameObject.activeSelf) Messenger.Refresh();
            if (Profile.gameObject.activeSelf) Profile.Refresh();
        }
    }

    public class MessengerWindow : MonoBehaviour
    {
        enum Kind { Npc, Player, Narration, Notice }
        struct Entry { public Kind kind; public string text; }

        GameUIRoot ui;
        GameFlow flow;
        RectTransform contacts, content, input;
        ScrollRect scroll;
        TextMeshProUGUI title;
        TextMeshProUGUI measure;
        CaseRuntime selected;
        float contentHeight;
        readonly Dictionary<CaseRuntime, List<Entry>> logs = new();

        public bool Running { get; private set; }
        int picked = -1;

        const float LogX = 425, LogY = 288, LogW = 865, LogH = 340;
        const float InX = 425, InY = 668, InW = 865, InH = 255;
        const float BubbleMax = 580, Pad = 16, TextSize = 34;

        public void Build(GameUIRoot root, GameFlow f)
        {
            ui = root; flow = f;
            var a = ui.art;
            UIKit.FullImg(transform, "Left", a.chatLeft, a.chatLeft ? Color.white : new Color(0.85f, 0.85f, 0.88f));
            UIKit.FullImg(transform, "Right", a.chatRight, a.chatRight ? Color.white : new Color(0.9f, 0.9f, 0.92f));
            UIKit.Img(transform, "BlockLeft", null, 108, 108, 270, 868, new Color(0, 0, 0, 0), raycast: true);
            UIKit.Img(transform, "BlockRight", null, 399, 108, 926, 868, new Color(0, 0, 0, 0), raycast: true);
            var closeHover = UIKit.Img(transform, "CloseHover", null, 1180, 165, 112, 108, new Color(1, 0.3f, 0.3f, 0.25f)).gameObject;
            if (a.chatClose) UIKit.FullImg(transform, "Close", a.chatClose, Color.white);
            UIKit.Hotspot(transform, "Hot_Close", 1180, 165, 112, 108, closeHover, () => { if (!Running) gameObject.SetActive(false); });

            title = UIKit.Text(transform, "Title", "", 720, 182, 450, 80, 40, UIKit.Ink, TextAlignmentOptions.MidlineLeft);
            contacts = UIKit.Rect(transform, "Contacts", 135, 212, 212, 720);

            var view = UIKit.Rect(transform, "LogView", LogX, LogY, LogW, LogH);
            view.gameObject.AddComponent<RectMask2D>();
            var viewImg = view.gameObject.AddComponent<Image>();
            viewImg.color = new Color(0, 0, 0, 0);
            content = UIKit.Rect(view, "Content", 0, 0, LogW, 10);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = view;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            input = UIKit.Rect(transform, "Input", InX, InY, InW, InH);
            measure = UIKit.Text(transform, "Measure", "", 0, 0, 10, 10, TextSize, Color.clear);
            measure.raycastTarget = false;
        }

        public void Open(CaseRuntime c)
        {
            gameObject.SetActive(true);
            if (c != null) selected = c;
            if (selected == null || !selected.visible)
                selected = CaseManager.I.Visible.FirstOrDefault(x => x.IsOpen && x.HasPhone) ?? CaseManager.I.Visible.FirstOrDefault();
            Refresh();
        }

        public void Refresh()
        {
            BuildContacts();
            RebuildLog();
            if (!Running) ShowIdle();
        }

        void BuildContacts()
        {
            UIKit.Clear(contacts);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string sub = c.IsOpen ? (c.HasPhone ? Fmt.Phone(c.phone) : "no number") : Fmt.Status(c);
                var b = UIKit.Button(contacts, "Contact_" + c.id, $"{c.displayName}\n<size=24><color=#55556a>{sub}</color></size>", 0, y, 212, 98, () =>
                {
                    if (Running) return;
                    selected = cc;
                    Refresh();
                }, 34, paper: true);
                var label = b.Label();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                if (cc == selected) UIKit.Img(b.transform, "SelectedBg", null, 0, 0, 212, 98, new Color(0.25f, 0.45f, 0.95f, 0.22f)).transform.SetAsFirstSibling();
                y += 102;
            }
            title.text = selected != null ? "- " + selected.displayName : "";
        }

        List<Entry> Log(CaseRuntime c)
        {
            if (!logs.TryGetValue(c, out var l)) logs[c] = l = new List<Entry>();
            return l;
        }

        void RebuildLog()
        {
            UIKit.Clear(content);
            contentHeight = 12;
            if (selected != null) foreach (var e in Log(selected)) Draw(e);
            Resize();
        }

        void Add(Kind kind, string text)
        {
            var e = new Entry { kind = kind, text = text };
            Log(selected).Add(e);
            Draw(e);
            Resize();
        }

        void Draw(Entry e)
        {
            if (e.kind == Kind.Narration || e.kind == Kind.Notice)
            {
                float w = LogW - 80;
                measure.fontSize = 28;
                var sz = measure.GetPreferredValues(e.text, w, 0);
                var t = UIKit.Text(content, "Note", e.text, 40, contentHeight, w, sz.y + 6, 28,
                                   e.kind == Kind.Notice ? new Color(0.65f, 0.45f, 0.05f) : new Color(0.42f, 0.42f, 0.5f), TextAlignmentOptions.Center);
                if (e.kind == Kind.Narration) t.fontStyle = FontStyles.Italic;
                contentHeight += sz.y + 18;
                return;
            }

            bool mine = e.kind == Kind.Player;
            measure.fontSize = TextSize;
            var pref = measure.GetPreferredValues(e.text, BubbleMax, 0);
            float tw = Mathf.Min(BubbleMax, pref.x + 2), th = pref.y;
            float bw = tw + Pad * 2, bh = th + Pad * 2;
            float x = mine ? LogW - 24 - bw : 24;
            var bubble = UIKit.Img(content, mine ? "Me" : "Them", null, x, contentHeight, bw, bh,
                                   mine ? new Color(0.3f, 0.52f, 0.92f) : new Color(1f, 1f, 1f));
            var o = bubble.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.25f); o.effectDistance = new Vector2(2, -2);
            UIKit.Text(bubble.transform, "Text", e.text, Pad, Pad, tw + 4, th, TextSize, mine ? Color.white : UIKit.Ink);
            contentHeight += bh + 14;
        }

        void Resize()
        {
            content.sizeDelta = new Vector2(LogW, Mathf.Max(LogH, contentHeight));
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }

        void ShowIdle()
        {
            UIKit.Clear(input);
            if (selected == null)
            {
                UIKit.Text(input, "Empty", "No contacts yet.", 0, 0, InW, InH, 30, UIKit.Muted, TextAlignmentOptions.Center);
                return;
            }
            var b = UIKit.Button(input, "Send", Fmt.ActionLabel("Text", selected, ActionType.SMS), 150, 60, InW - 300, 76, () => flow.StartSms(selected), 36);
            bool ok = ActionExecutor.I.CanStart(selected, ActionType.SMS, out var why);
            b.SetEnabled(ok);
            if (!ok) UIKit.Text(input, "Reason", why, 40, 150, InW - 80, 60, 30, UIKit.Bad, TextAlignmentOptions.Center);
        }

        /// <summary>Plays a text conversation inside the window. Charged and started by GameFlow.</summary>
        public IEnumerator Run(CaseRuntime c, DialogueRunner runner)
        {
            selected = c;
            Running = true;
            BuildContacts();
            RebuildLog();
            UIKit.Clear(input);
            if (Log(c).Count > 0) Add(Kind.Narration, "- " + GameClock.I.Weekday + " " + GameClock.I.ClockText + " -");

            while (true)
            {
                var ev = runner.Next();
                if (ev.kind == DlgEventKind.End) break;
                switch (ev.kind)
                {
                    case DlgEventKind.Choices:
                        yield return Choose(ev.choices);
                        runner.Choose(picked);
                        break;
                    case DlgEventKind.Notice:
                        Add(Kind.Notice, ev.text);
                        flow.OnDialogueEvent(ev);
                        yield return new WaitForSeconds(0.5f);
                        break;
                    default:
                        if (ev.role == LineRole.Npc)
                        {
                            yield return Typing(c.displayName, ev.text);
                            Add(Kind.Npc, ev.text);
                            ui.Play(ui.sounds.msgReceive, 0.7f);
                            yield return new WaitForSeconds(0.25f);
                        }
                        else if (ev.role == LineRole.Player)
                        {
                            Add(Kind.Player, ev.text);
                            ui.Play(ui.sounds.msgSend, 0.7f);
                            yield return new WaitForSeconds(0.45f);
                        }
                        else
                        {
                            Add(Kind.Narration, ev.text);
                            yield return new WaitForSeconds(0.6f);
                        }
                        break;
                }
            }
            Running = false;
            ShowIdle();
            BuildContacts();
        }

        IEnumerator Typing(string who, string text)
        {
            UIKit.Clear(input);
            var t = UIKit.Text(input, "Typing", who + " is typing", 40, 90, InW - 80, 60, 34, UIKit.Muted, TextAlignmentOptions.Center);
            float wait = Mathf.Clamp(0.5f + text.Length * 0.018f, 0.6f, 2.2f);
            for (float e = 0; e < wait; e += Time.deltaTime)
            {
                t.text = who + " is typing" + new string('.', 1 + (int)(e * 3f) % 3);
                yield return null;
            }
            UIKit.Clear(input);
        }

        IEnumerator Choose(List<DlgChoice> list)
        {
            UIKit.Clear(input);
            picked = -1;
            float gap = 8, h = Mathf.Min(78, (InH - 20 - gap * (list.Count - 1)) / list.Count);
            float y = (InH - (h * list.Count + gap * (list.Count - 1))) / 2f;
            for (int i = 0; i < list.Count; i++)
            {
                int idx = i;
                var b = UIKit.Button(input, "Choice" + i, list[i].label, 20, y, InW - 40, h, () => { if (picked < 0) picked = idx; }, 26);
                var label = b.Label();
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Truncate;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.enableAutoSizing = true; label.fontSizeMin = 20; label.fontSizeMax = 30;
                y += h + gap;
            }
            while (picked < 0) yield return null;
            UIKit.Clear(input);
        }
    }

    public class ProfileWindow : MonoBehaviour
    {
        RectTransform list;
        Image portrait;
        TextMeshProUGUI head, facts;
        CaseRuntime selected;

        const float WinX = 120, WinY = 90, WinW = 1200, WinH = 900;

        public void Build(GameUIRoot ui)
        {
            var a = ui.art;
            UIKit.Img(transform, "Window", a.profileWindow, WinX, WinY, WinW, WinH, a.profileWindow ? Color.white : new Color(0.93f, 0.88f, 0.88f), raycast: true);
            var closeHover = UIKit.Img(transform, "CloseHover", null, 1160, 124, 64, 60, new Color(1, 0.3f, 0.3f, 0.3f)).gameObject;
            UIKit.Hotspot(transform, "Hot_Close", 1160, 124, 64, 60, closeHover, () => gameObject.SetActive(false));

            list = UIKit.Rect(transform, "List", 236, 228, 220, 690);
            UIKit.Img(transform, "Divider", null, 462, 232, 3, 680, new Color(0.3f, 0.3f, 0.4f, 0.35f));
            portrait = UIKit.Img(transform, "Portrait", null, 480, 232, 240, 180, Color.white);
            portrait.preserveAspect = true;
            head = UIKit.Text(transform, "Head", "", 735, 236, 470, 180, 36, UIKit.Ink);
            facts = UIKit.Text(transform, "Facts", "", 482, 428, 724, 490, 33, UIKit.Ink);
            facts.lineSpacing = 4;
        }

        public void Open(CaseRuntime c)
        {
            gameObject.SetActive(true);
            if (c != null) selected = c;
            if (selected == null || !selected.visible) selected = CaseManager.I.Visible.FirstOrDefault();
            Refresh();
        }

        public void Refresh()
        {
            UIKit.Clear(list);
            float y = 0;
            foreach (var c in CaseManager.I.Visible)
            {
                var cc = c;
                string color = c.outcome == CaseOutcome.Collected ? "2a7a3a" : c.outcome == CaseOutcome.DeadEnd ? "a02020" : "55556a";
                var b = UIKit.Button(list, "File_" + c.id, $"{c.displayName}\n<size=24><color=#{color}>{Fmt.Status(c)}</color></size>", 0, y, 220, 84,
                                     () => { selected = cc; Refresh(); }, 34, paper: true);
                var label = b.Label();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                if (cc == selected) UIKit.Img(b.transform, "SelectedBg", null, 0, 0, 220, 84, new Color(0.3f, 0.3f, 0.6f, 0.15f)).transform.SetAsFirstSibling();
                y += 88;
            }

            if (selected == null) { head.text = "No files."; facts.text = ""; portrait.enabled = false; return; }
            var s = selected;
            portrait.sprite = s.so ? s.so.portrait : null;
            portrait.enabled = portrait.sprite;
            string statusColor = s.outcome == CaseOutcome.Collected ? "2a7a3a" : s.outcome == CaseOutcome.DeadEnd ? "a02020" : "1f3a8c";
            head.text = $"<size=54>{s.displayName}</size>\n<color=#55556a>File {s.id}</color>   Owes {MoneyManager.Usd(s.owed)}\n<color=#{statusColor}>{Fmt.Status(s)}</color>";

            var sb = new System.Text.StringBuilder();
            foreach (var f in s.facts)
            {
                string val = f.value;
                string line = f.state switch
                {
                    FactState.KnownTrue => val,
                    FactState.Unknown => $"<color=#8a8a95><i>{val} (?)</i></color>",
                    _ => $"<color=#b02020><s>{val}</s> (false)</color>"
                };
                if (!string.IsNullOrEmpty(f.oldValue)) line = $"<color=#9a9aa5><s>{f.oldValue}</s></color>  {line}";
                sb.Append("<color=#55556a>").Append(f.key).Append(":</color> ").Append(line).Append('\n');
            }
            if (!string.IsNullOrEmpty(s.note)) sb.Append("\n<color=#55556a><i>").Append(s.note).Append("</i></color>");
            facts.text = sb.ToString();
        }
    }
}
