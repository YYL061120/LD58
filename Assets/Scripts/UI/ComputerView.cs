using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>The monitor: desktop icons, the messenger (SMS) and the debtor profile window.</summary>
    public class ComputerView : MonoBehaviour
    {
        public MessengerWindow Messenger { get; private set; }
        public ProfileWindow Profile { get; private set; }
        GameFlow flow;
        Hotspot hotProfile, hotMessage;

        public void Build(GameUIRoot ui, GameFlow f)
        {
            flow = f;
            var a = ui.art;
            // the screen catches every click, so nothing on the desk underneath (phone, keys) can be reached from here
            UIKit.FullImg(transform, "Screen", a.screen, a.screen ? Color.white : new Color(0.3f, 0.5f, 0.8f), raycast: true);
            // desktop icons: a blue selection box behind icon and label, and the icon springs up (drawings: profile
            // 41..143 x 145..283, message 37..155 x 340..456, return 43..144 x 522..625; labels underneath)
            var selProfile = SelectBox("SelProfile", 24, 134, 138, 192);
            var selMessage = SelectBox("SelMessage", 22, 330, 146, 158);
            hotProfile = UIKit.PopHotspot(transform, "Profile", 30, 138, 125, 180, a.iconProfileHover, 92, 214, () => OpenProfile(null), 1.12f);
            hotMessage = UIKit.PopHotspot(transform, "Message", 28, 332, 135, 150, a.iconMessageHover, 96, 398, () => OpenMessenger(null), 1.12f);
            UIKit.PopHotspot(transform, "Return", 32, 512, 122, 140, a.iconReturnHover, 93, 573, () => { if (!Messenger.Running) flow.ShowDesk(); }, 1.12f);
            hotProfile.select = selProfile;
            hotMessage.select = selMessage;

            var mRoot = UIKit.Fill(transform, "Messenger");
            Messenger = mRoot.gameObject.AddComponent<MessengerWindow>();
            Messenger.Build(ui, f);
            var pRoot = UIKit.Fill(transform, "Profile");
            Profile = pRoot.gameObject.AddComponent<ProfileWindow>();
            Profile.Build(ui, f);
            mRoot.gameObject.SetActive(false);
            pRoot.gameObject.SetActive(false);
            BuildLanguageSwitch(ui);
        }

        GameObject langZh;

        /// <summary>
        /// The "ENG" in the taskbar's tray (drawn at 1129..1225 x 1003..1057) switches the language. In Chinese a patch of
        /// taskbar grey covers it and says 中文 instead.
        /// </summary>
        void BuildLanguageSwitch(GameUIRoot ui)
        {
            const float x = 1116, y = 996, w = 124, h = 68;
            var patch = UIKit.Img(transform, "LangZh", null, x, y, w, h, new Color32(123, 125, 125, 255));
            UIKit.Text(patch.transform, "T", "中文", 0, -2, w, h, 46, Color.white, TMPro.TextAlignmentOptions.Center);
            langZh = patch.gameObject;
            var hover = UIKit.Img(transform, "LangHover", null, x, y, w, h, new Color(1, 1, 1, 0.18f));
            hover.gameObject.SetActive(false);
            UIKit.Hotspot(transform, "Hot_Lang", x, y, w, h, hover.gameObject, () =>
            {
                Loc.SetZh(!Loc.Zh);
                ui.Sfx("click", 0.7f);
                Juice.Punch(patch.rectTransform, 0.1f, 0.2f);
            });
            ShowLanguage();
            Loc.Changed += ShowLanguage;
        }

        void ShowLanguage() { if (langZh) langZh.SetActive(Loc.Zh); }

        void OnDestroy() => Loc.Changed -= ShowLanguage;

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
        }

        /// <summary>The translucent box a desktop draws behind a selected icon and its label.</summary>
        GameObject SelectBox(string name, float x, float y, float w, float h)
        {
            var fill = UIKit.Img(transform, name, null, x, y, w, h, new Color(0.55f, 0.75f, 1f, 0.32f));
            var edge = new Color(0.85f, 0.93f, 1f, 0.9f);
            const float t = 4;
            UIKit.Img(fill.transform, "Top", null, 0, 0, w, t, edge);
            UIKit.Img(fill.transform, "Bottom", null, 0, h - t, w, t, edge);
            UIKit.Img(fill.transform, "Left", null, 0, t, t, h - 2 * t, edge);
            UIKit.Img(fill.transform, "Right", null, w - t, t, t, h - 2 * t, edge);
            fill.gameObject.SetActive(false);
            return fill.gameObject;
        }

        // an open app keeps its icon selected
        void Update()
        {
            Keep(hotProfile, Profile && Profile.gameObject.activeSelf);
            Keep(hotMessage, Messenger && Messenger.gameObject.activeSelf);
        }

        static void Keep(Hotspot h, bool open)
        {
            if (!h || h.keepSelect == open) return;
            h.keepSelect = open;
            if (h.select) h.select.SetActive(open || h.Over);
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
        TextMeshProUGUI receipt;          // "Delivered" / "Read" under your last bubble
        Coroutine scrollRoutine;
        readonly List<Button> choiceButtons = new();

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
                string sub = c.IsOpen ? (c.HasPhone ? Fmt.Phone(c.phone) : Loc.T("no number")) : Fmt.Status(c);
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
            var rt = Draw(e);
            Resize(smooth: true);
            if (!rt) return;
            // new messages pop in from their own side
            Juice.PopIn(rt, 0.55f, 0.3f);
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0;
            Juice.Fade(cg, 1, 0.12f);
        }

        RectTransform Draw(Entry e)
        {
            if (receipt) { Destroy(receipt.gameObject); receipt = null; }
            if (e.kind == Kind.Narration || e.kind == Kind.Notice)
            {
                float w = LogW - 120;
                measure.fontSize = 28;
                string note = TextFx.Prepare(e.text, TextFx.Amber);
                var sz = measure.GetPreferredValues(note, w - 40, 0);
                if (e.kind == Kind.Notice)
                {
                    // profile changes and payments: a little yellow pill in the middle of the log
                    float pw = Mathf.Min(w, measure.GetPreferredValues(e.text, 2000, 0).x + 56);
                    var pill = UIKit.Img(content, "Notice", null, (LogW - pw) / 2, contentHeight, pw, sz.y + 18, new Color(1f, 0.93f, 0.6f));
                    GameArt.Skin(pill, "nametag");
                    UIKit.Text(pill.transform, "T", e.text, 0, 0, pw, sz.y + 18, 28, UIKit.Ink, TextAlignmentOptions.Center);
                    contentHeight += sz.y + 30;
                    return pill.rectTransform;
                }
                var t = UIKit.Text(content, "Note", note, 60, contentHeight, w, sz.y + 6, 28, new Color(0.36f, 0.38f, 0.52f), TextAlignmentOptions.Center);
                TextFx.Attach(t);
                contentHeight += sz.y + 18;
                return t.rectTransform;
            }

            bool mine = e.kind == Kind.Player;
            measure.fontSize = TextSize;
            string shown = TextFx.Prepare(e.text, mine ? TextFx.Gold : TextFx.Amber);
            var pref = measure.GetPreferredValues(shown, BubbleMax, 0);
            float tw = Mathf.Min(BubbleMax, pref.x + 2), th = pref.y;
            float bw = tw + Pad * 2 + 8, bh = th + Pad * 2 + 6;
            float x = mine ? LogW - 24 - bw : 24;
            var bubble = UIKit.Img(content, mine ? "Me" : "Them", null, x, contentHeight, bw, bh,
                                   mine ? new Color(0.3f, 0.52f, 0.92f) : new Color(1f, 1f, 1f));
            if (!GameArt.Skin(bubble, mine ? "bubble_right" : "bubble_left"))
            {
                var o = bubble.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.25f); o.effectDistance = new Vector2(2, -2);
            }
            TextFx.Attach(UIKit.Text(bubble.transform, "Text", shown, Pad + 4, Pad, tw + 4, th, TextSize, mine ? Color.white : UIKit.Ink));
            contentHeight += bh + 14;
            return bubble.rectTransform;
        }

        void Resize(bool smooth = false)
        {
            content.sizeDelta = new Vector2(LogW, Mathf.Max(LogH, contentHeight));
            Canvas.ForceUpdateCanvases();
            if (scrollRoutine != null) StopCoroutine(scrollRoutine);
            if (!smooth || !isActiveAndEnabled) { scroll.verticalNormalizedPosition = 0f; return; }
            scrollRoutine = StartCoroutine(ScrollDown());
        }

        IEnumerator ScrollDown()
        {
            float from = scroll.verticalNormalizedPosition;
            yield return Juice.Tween(0.3f, k => { if (scroll) scroll.verticalNormalizedPosition = Mathf.Lerp(from, 0f, k); });
            scrollRoutine = null;
        }

        void ShowReceipt(string text)
        {
            if (receipt) Destroy(receipt.gameObject);
            receipt = UIKit.Text(content, "Receipt", text, 24, contentHeight - 10, LogW - 48, 30, 24, new Color(0.45f, 0.45f, 0.55f), TextAlignmentOptions.MidlineRight);
            contentHeight += 22;
            Resize(smooth: true);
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
            UIKit.Skin(b);
            UIKit.Icon(b, "icon_sms");
            Juice.SlideIn((RectTransform)b.transform, new Vector2(0, -30), 0.3f);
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
            if (Log(c).Count > 0) Add(Kind.Narration, "- " + Loc.T(GameClock.I.Weekday) + " " + GameClock.I.ClockText + " -");

            while (true)
            {
                var ev = runner.Next();
                if (ev.kind == DlgEventKind.End) break;
                switch (ev.kind)
                {
                    case DlgEventKind.Stage:
                        // texts have no picture to stage; sounds, shakes and pauses still apply
                        if (ev.cmd == "sfx") ui.Sfx(ev.arg?.Trim().Split(' ')[0]);
                        else if (ev.cmd == "shake") ui.Shake(10, 0.3f);
                        else if (ev.cmd == "wait" && float.TryParse(ev.arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sec)) yield return new WaitForSeconds(Mathf.Clamp(sec, 0, 5));
                        break;
                    case DlgEventKind.Choices:
                        yield return Choose(ev.choices);
                        runner.Choose(picked);
                        break;
                    case DlgEventKind.Notice:
                        Add(Kind.Notice, ev.text);
                        flow.OnDialogueEvent(ev);
                        ui.Sfx(ev.cmd == "collect" ? "cash" : ev.cmd == "deadend" ? "stamp" : "paper", 0.7f);
                        yield return Beat(0.6f);
                        break;
                    default:
                        if (ev.role == LineRole.Npc)
                        {
                            if (receipt) receipt.text = Loc.T("Read");
                            yield return Typing(string.IsNullOrEmpty(ev.speaker) ? c.displayName : Loc.T(ev.speaker), ev.text);
                            Add(Kind.Npc, ev.text);
                            ui.Play(ui.sounds.msgReceive, 0.7f);
                            yield return Beat(0.2f);
                        }
                        else if (ev.role == LineRole.Player)
                        {
                            Add(Kind.Player, ev.text);
                            ui.Play(ui.sounds.msgSend, 0.7f);
                            yield return Beat(0.3f);
                            ShowReceipt(Loc.T("Delivered"));
                            yield return Beat(0.15f);
                        }
                        else
                        {
                            Add(Kind.Narration, ev.text);
                            yield return Beat(0.5f);
                        }
                        break;
                }
            }
            Running = false;
            ShowIdle();
            BuildContacts();
        }

        static bool Hurry()
        {
            var kb = Keyboard.current;
            var m = Mouse.current;
            return (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)) || (m != null && m.leftButton.isPressed);
        }

        /// <summary>A pause between messages that Ctrl or a held click shortens.</summary>
        static IEnumerator Beat(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime * (Hurry() ? 5f : 1f)) yield return null;
        }

        IEnumerator Typing(string who, string text)
        {
            UIKit.Clear(input);
            var t = UIKit.Text(input, "Typing", Loc.F("{0} is typing...", who), 40, 90, InW - 80, 60, 30, UIKit.Muted, TextAlignmentOptions.Center);
            // a "..." bubble at the bottom of the log with three hopping dots
            var bubble = UIKit.Img(content, "TypingBubble", null, 24, contentHeight, 120, 66, Color.white);
            GameArt.Skin(bubble, "bubble_left");
            var dots = new RectTransform[3];
            for (int i = 0; i < 3; i++) dots[i] = UIKit.Img(bubble.transform, "Dot" + i, null, 30 + i * 24, 26, 12, 12, new Color(0.45f, 0.45f, 0.55f)).rectTransform;
            content.sizeDelta = new Vector2(LogW, Mathf.Max(LogH, contentHeight + 80));
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
            Juice.PopIn(bubble.rectTransform, 0.5f, 0.25f);
            // long enough to read as "typing", short enough not to drag; hold Ctrl or click to hurry it
            float wait = Mathf.Clamp(0.35f + text.Length * 0.011f, 0.5f, 1.5f);
            for (float e = 0; e < wait; e += Time.deltaTime * (Hurry() ? 6f : 1f))
            {
                for (int i = 0; i < 3; i++)
                    dots[i].anchoredPosition = new Vector2(30 + i * 24, -26 + Mathf.Round(Mathf.Max(0, Mathf.Sin(e * 9f - i * 0.9f)) * 8f));
                if (Random.value < 0.04f) ui.Blip(2.2f, 0.06f, "tick");
                yield return null;
            }
            Destroy(bubble.gameObject);
            UIKit.Clear(input);
        }

        IEnumerator Choose(List<DlgChoice> list)
        {
            UIKit.Clear(input);
            picked = -1;
            float gap = 8, h = Mathf.Min(78, (InH - 20 - gap * (list.Count - 1)) / list.Count);
            float y = (InH - (h * list.Count + gap * (list.Count - 1))) / 2f;
            choiceButtons.Clear();
            var keySprite = GameArt.UI("keycap");
            for (int i = 0; i < list.Count; i++)
            {
                int idx = i;
                string text = System.Text.RegularExpressions.Regex.Replace(list[i].label, @"^\[([^\]]+)\]\s*", m => $"<color=#1f3a8c>[{m.Groups[1].Value}]</color> ");
                var b = UIKit.Button(input, "Choice" + i, text, 20, y, InW - 40, h, () => { if (picked < 0) picked = idx; }, 26);
                UIKit.Skin(b);
                var label = b.Label();
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Truncate;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.enableAutoSizing = true; label.fontSizeMin = 20; label.fontSizeMax = 30;
                float ks = Mathf.Min(44, h - 12);
                UIKit.Place(label.rectTransform, ks + 26, 0, InW - 40 - ks - 40, h);
                var key = UIKit.Img(b.transform, "Key", keySprite, 10, (h - ks) / 2, ks, ks, keySprite ? Color.white : new Color(0, 0, 0, 0.15f));
                UIKit.Text(key.transform, "N", (i + 1).ToString(), 0, -2, ks, ks, 28, UIKit.Gold, TextAlignmentOptions.Center);
                var cg = b.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                Juice.Fade(cg, 1, 0.18f, i * 0.05f);
                Juice.SlideIn((RectTransform)b.transform, new Vector2(0, -24), 0.28f, Ease.OutBackSoft, i * 0.05f);
                choiceButtons.Add(b);
                y += h + gap;
            }
            ui.Sfx("pop", 0.3f);
            while (picked < 0)
            {
                var kb = Keyboard.current;
                if (kb != null && !OverlayView.Paused && !DevMenu.Blocking)
                    for (int i = 0; i < list.Count && i < 9; i++)
                        if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) { picked = i; break; }
                yield return null;
            }
            ui.Sfx("select", 0.5f);
            if (picked < choiceButtons.Count && choiceButtons[picked]) Juice.Punch(choiceButtons[picked].transform, 0.05f, 0.2f);
            yield return new WaitForSeconds(0.15f);
            choiceButtons.Clear();
            UIKit.Clear(input);
        }
    }

    public class ProfileWindow : MonoBehaviour
    {
        RectTransform list, factRows;
        Image portrait, portraitStamp;
        TextMeshProUGUI head, facts;
        CaseRuntime selected;
        GameUIRoot ui;
        GameFlow flow;
        Button report;

        const float WinX = 120, WinY = 90, WinW = 1200, WinH = 900;
        const float FactsH = 490, FactsHWithReport = 416;   // the report button sits under the entries

        public void Build(GameUIRoot root, GameFlow f)
        {
            ui = root; flow = f;
            var a = ui.art;
            UIKit.Img(transform, "Window", a.profileWindow, WinX, WinY, WinW, WinH, a.profileWindow ? Color.white : new Color(0.93f, 0.88f, 0.88f), raycast: true);
            var closeHover = UIKit.Img(transform, "CloseHover", null, 1160, 124, 64, 60, new Color(1, 0.3f, 0.3f, 0.3f)).gameObject;
            UIKit.Hotspot(transform, "Hot_Close", 1160, 124, 64, 60, closeHover, () => gameObject.SetActive(false));

            list = UIKit.Rect(transform, "List", 236, 228, 220, 690);
            UIKit.Img(transform, "Divider", null, 462, 232, 3, 680, new Color(0.3f, 0.3f, 0.4f, 0.35f));
            portrait = UIKit.Img(transform, "Portrait", null, 480, 232, 240, 180, Color.white);
            portrait.preserveAspect = true;
            portraitStamp = UIKit.Img(transform, "PortraitStamp", null, 500, 330, 180, 72, new Color(1, 1, 1, 0.9f));
            portraitStamp.preserveAspect = true;
            portraitStamp.transform.localEulerAngles = new Vector3(0, 0, -10);
            portraitStamp.gameObject.SetActive(false);
            head = UIKit.Text(transform, "Head", "", 735, 236, 470, 180, 36, UIKit.Ink);
            factRows = UIKit.Rect(transform, "FactRows", 482, 428, 724, 490);
            facts = UIKit.Text(transform, "Facts", "", 482, 428, 724, 490, 33, UIKit.Ink);   // used for measuring and the note
            facts.lineSpacing = 4;

            // the player's call: this file can't be collected (see GameFlow.WriteOff)
            report = UIKit.Button(transform, "Report", "REPORT DEAD END", 900, 858, 306, 60, () => flow?.AskWriteOff(selected), 27);
            var cb = report.colors;
            cb.normalColor = new Color(0.6f, 0.13f, 0.13f, 0.95f);
            cb.highlightedColor = new Color(0.78f, 0.2f, 0.18f, 1f);
            cb.pressedColor = new Color(0.42f, 0.08f, 0.08f, 1f);
            cb.selectedColor = cb.normalColor;
            report.colors = cb;
            report.gameObject.SetActive(false);
        }

        public void Open(CaseRuntime c)
        {
            gameObject.SetActive(true);
            if (c != null) selected = c;
            if (selected == null || !selected.visible) selected = CaseManager.I.Visible.FirstOrDefault();
            Refresh();
            var win = (RectTransform)transform;
            Juice.Kill(win);
            win.localScale = Vector3.one;
            Juice.PopIn(win, 0.9f, 0.25f);
            ui?.Sfx("pop", 0.5f);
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
                                     () => { if (selected != cc) ui?.Sfx("paper", 0.4f); selected = cc; Refresh(); }, 34, paper: true);
                if (c != selected && c.facts.Any(f => f.fresh)) UIKit.Img(b.transform, "NewDot", GameArt.UI("pip_today"), 196, 10, 18, 18, UIKit.Gold);
                var label = b.Label();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                if (cc == selected) UIKit.Img(b.transform, "SelectedBg", null, 0, 0, 220, 84, new Color(0.3f, 0.3f, 0.6f, 0.15f)).transform.SetAsFirstSibling();
                y += 88;
            }

            UIKit.Clear(factRows);
            portraitStamp.gameObject.SetActive(false);
            bool canReport = selected != null && selected.IsOpen;
            report.gameObject.SetActive(canReport);
            float factsH = canReport ? FactsHWithReport : FactsH;
            if (selected == null) { head.text = Loc.T("No files."); facts.text = ""; portrait.enabled = false; return; }
            var s = selected;
            portrait.sprite = s.so ? s.so.portrait : null;
            portrait.enabled = portrait.sprite;
            if (!s.IsOpen)
            {
                var st = GameArt.UI(s.outcome == CaseOutcome.Collected ? "stamp_paid_s" : "stamp_deadend_s");
                portraitStamp.sprite = st;
                portraitStamp.gameObject.SetActive(st);
            }
            string statusColor = s.outcome == CaseOutcome.Collected ? "2a7a3a" : s.outcome == CaseOutcome.DeadEnd ? "a02020" : "1f3a8c";
            head.text = $"<size=54>{s.displayName}</size>\n<color=#55556a>{Loc.F("File {0}", s.id)}</color>   {Loc.F("Owes {0}", MoneyManager.Usd(s.owed))}\n<color=#{statusColor}>{Fmt.Status(s)}</color>";

            // one row per profile entry: a small mark for how sure we are, then the entry
            float fy = 0;
            int row = 0;
            foreach (var f in s.facts)
            {
                string val = Loc.T(f.value);
                string line = f.state switch
                {
                    FactState.KnownTrue => val,
                    FactState.Unknown => $"<color=#8a8a95><i>{val} (?)</i></color>",
                    _ => $"<color=#b02020><s>{val}</s> {Loc.T("(false)")}</color>"
                };
                if (!string.IsNullOrEmpty(f.oldValue)) line = $"<color=#9a9aa5><s>{Loc.T(f.oldValue)}</s></color>  {line}";
                string text = $"<color=#55556a>{Loc.T(f.key)}:</color> {line}";
                facts.fontSize = 31;
                float h = Mathf.Max(44, facts.GetPreferredValues(text, 660, 0).y + 8);
                if (fy + h > factsH) break;
                string icon = f.state == FactState.Fake ? "icon_deadend" : f.state == FactState.Unknown ? "icon_file"
                            : f.key == "Phone" ? "icon_number" : f.key == "Address" ? "icon_address" : "icon_profile";
                var ic = GameArt.UI(icon);
                if (ic) UIKit.Img(factRows, "Icon", ic, 0, fy + 2, 40, 40, f.state == FactState.Unknown ? new Color(1, 1, 1, 0.55f) : Color.white);
                var t = UIKit.Text(factRows, "Fact", text, ic ? 54 : 0, fy + 4, ic ? 670 : 724, h, 31, UIKit.Ink);
                if (f.fresh)
                {
                    // changed since you last looked: a yellow marker that fades
                    var mark = UIKit.Img(factRows, "Fresh", null, -8, fy, 740, h, new Color(1f, 0.9f, 0.3f, 0.55f));
                    mark.transform.SetAsFirstSibling();
                    Juice.Fade(mark, 0f, 2.2f, 0.6f + row * 0.1f);
                    UIKit.Text(factRows, "New", "NEW", 660, fy + 4, 64, h, 22, UIKit.Bad, TextAlignmentOptions.TopRight);
                    f.fresh = false;
                }
                var cg = t.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                Juice.Fade(cg, 1, 0.2f, row * 0.04f);
                fy += h + 4;
                row++;
            }
            facts.text = "";
            if (!string.IsNullOrEmpty(s.note))
                UIKit.Text(factRows, "Note", $"<color=#55556a>{Loc.T(s.note)}</color>", 0, fy + 14, canReport ? 400 : 724, Mathf.Max(40, (canReport ? 490 : factsH) - fy - 14), 28, UIKit.Ink);
        }
    }
}
