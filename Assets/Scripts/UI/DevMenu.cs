using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>
    /// Development menu (F1 or `): jump straight to any screen, any file's call / text / visit, or any node of a
    /// conversation, with the day, clock, money and other files set up around it. A jump restarts the scene, so
    /// every screen starts clean. F2 repeats the last jump; "Pin" starts every new session there (each Play in the
    /// editor), which makes tweak-and-check loops short. The live cheats change the running game instead.
    /// </summary>
    public class DevMenu : MonoBehaviour
    {
        public static DevMenu I { get; private set; }
        public static bool IsOpen { get; private set; }
        static int closedFrame = -10;
        /// <summary>True while the menu is open (and the frame it closed), so game keys and clicks are ignored.</summary>
        public static bool Blocking => IsOpen || Time.frameCount - closedFrame <= 1;

        const string DraftKey = "dev.draft", TabKey = "dev.tab";
        static readonly string[] Tabs = { "Screens", "Talks", "Story / ending", "Live cheats" };

        GameUIRoot ui;
        GameFlow flow;
        RectTransform stage, root, content, tabRow, context, lastRow;
        TextMeshProUGUI tagText, status;
        CanvasGroup tagGroup;
        DevJump draft;
        int tab;
        float statusTimer;

        static readonly Color Sel = new(1f, 0.83f, 0.35f, 1f);
        static readonly Color CallC = new(0.2f, 0.55f, 0.32f), SmsC = new(0.2f, 0.45f, 0.75f), VisitC = new(0.55f, 0.32f, 0.68f);

        // ================================================================ build
        public void Build(GameUIRoot uiRoot, GameFlow f)
        {
            I = this;
            IsOpen = false;
            ui = uiRoot; flow = f;
            draft = DevJump.Load(DraftKey) ?? new DevJump();
            tab = Mathf.Clamp(PlayerPrefs.GetInt(TabKey, 0), 0, Tabs.Length - 1);

            var canvasGo = new GameObject("Dev Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(GameUIRoot.W, GameUIRoot.H);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();
            stage = UIKit.Rect(canvasGo.transform, "Stage", 0, 0, GameUIRoot.W, GameUIRoot.H);
            stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
            stage.anchoredPosition = Vector2.zero;

            // what the last jump was / how to open the menu, in the corner for a moment
            tagText = UIKit.Text(stage, "Tag", "", 16, 1036, 1100, 40, 24, new Color(1f, 0.9f, 0.55f), TextAlignmentOptions.MidlineLeft);
            tagGroup = tagText.gameObject.AddComponent<CanvasGroup>();
            tagGroup.alpha = 0; tagGroup.blocksRaycasts = false;
            if (!DevJump.Pinned) Flash("` or F1: dev menu   -   F2: repeat last jump", 6f);

            var shade = UIKit.FullImg(stage, "Menu", null, new Color(0, 0, 0, 0.82f), raycast: true);
            root = shade.rectTransform;
            var panel = UIKit.Img(root, "Panel", null, 28, 22, 1384, 1036, new Color(0.06f, 0.06f, 0.09f, 0.98f));
            var o = panel.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 0.83f, 0.35f, 0.6f); o.effectDistance = new Vector2(3, -3);
            var p = panel.transform;
            UIKit.Text(p, "Title", "DEV JUMP", 24, 12, 400, 56, 44, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            UIKit.Text(p, "Keys", "` / F1 / Esc  close     F2  repeat last jump     every jump restarts the scene clean",
                       330, 12, 1030, 56, 24, new Color(1, 1, 1, 0.55f), TextAlignmentOptions.MidlineRight);
            lastRow = UIKit.Rect(p, "Last", 0, 70, 1384, 56);
            context = UIKit.Rect(p, "Context", 0, 136, 1384, 190);
            tabRow = UIKit.Rect(p, "Tabs", 0, 336, 1384, 60);
            UIKit.Img(p, "Rule", null, 20, 400, 1344, 3, new Color(1f, 0.83f, 0.35f, 0.5f));
            content = UIKit.Rect(p, "Content", 0, 414, 1384, 610);
            root.gameObject.SetActive(false);
        }

        // ================================================================ open / close / keys
        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.backquoteKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame) Toggle();
                else if (IsOpen && kb.escapeKey.wasPressedThisFrame) Close();
                else if (kb.f2Key.wasPressedThisFrame) RepeatLast();
            }
            if (IsOpen && tab == 3 && (statusTimer -= Time.unscaledDeltaTime) <= 0) { statusTimer = 0.25f; UpdateStatus(); }
        }

        void Toggle() { if (IsOpen) Close(); else Open(); }

        void Open()
        {
            IsOpen = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Rebuild();
            var panel = root.GetChild(0);
            panel.localScale = Vector3.one * 0.97f;
            Juice.Scale(panel, 1f, 0.15f, Ease.OutCubic);
            ui.Sfx("pop", 0.4f);
        }

        void Close()
        {
            IsOpen = false;
            closedFrame = Time.frameCount;
            root.gameObject.SetActive(false);
            ui.Sfx("tick", 0.4f);
        }

        void RepeatLast()
        {
            var last = DevJump.Last;
            if (last == null) { Flash("No jump yet: open the menu with ` or F1", 3f); return; }
            DevJump.Go(last);
        }

        /// <summary>Called by GameFlow when the scene started at a jump.</summary>
        public void Announce(DevJump j) => Flash("DEV  >  " + j.Describe() + (DevJump.Pinned ? "   (pinned start)" : ""), 3.5f);

        void Flash(string text, float seconds)
        {
            tagText.text = text;
            StopCoroutine(nameof(FlashRoutine));
            StartCoroutine(FlashRoutine(seconds));
        }

        IEnumerator FlashRoutine(float seconds)
        {
            tagGroup.alpha = 1;
            yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) { tagGroup.alpha = 1 - t / 0.6f; yield return null; }
            tagGroup.alpha = 0;
        }

        void SaveDraft() => DevJump.Save(DraftKey, draft);

        void Go(string target, string label, string node = null)
        {
            SaveDraft();
            var j = draft.Clone();
            j.target = target;
            j.node = node;
            j.label = label;
            DevJump.Go(j);
        }

        CaseRuntime Selected => CaseManager.I.Get(draft.caseId) ?? CaseManager.I.cases.FirstOrDefault();

        // ================================================================ layout
        void Rebuild()
        {
            BuildLast();
            BuildContext();
            BuildTabs();
            UIKit.Clear(content);
            switch (tab)
            {
                case 0: BuildScreens(); break;
                case 1: BuildTalks(); break;
                case 2: BuildStory(); break;
                case 3: BuildCheats(); break;
            }
        }

        void BuildLast()
        {
            UIKit.Clear(lastRow);
            var last = DevJump.Last;
            UIKit.Text(lastRow, "Text", last == null ? "<color=#8a8a99>No jump yet</color>" : "Last:  " + last.Describe(),
                       24, 0, 860, 56, 26, Color.white, TextAlignmentOptions.MidlineLeft).overflowMode = TextOverflowModes.Truncate;
            var rep = Btn(lastRow, "Repeat  (F2)", 900, 4, 210, 48, RepeatLast, 26);
            rep.SetEnabled(last != null);
            bool pinned = DevJump.Pinned;
            Chip(lastRow, pinned ? "Pinned as start" : "Pin as start", 1124, 4, 236, 48, pinned, () =>
            {
                if (!DevJump.Pinned && DevJump.Last == null) { Flash("Make a jump first, then pin it", 3f); return; }
                DevJump.Pinned = !DevJump.Pinned;
                Flash(DevJump.Pinned ? "Every new session (each Play / page load) starts at the last jump" : "Sessions start at the title again", 3.5f);
                Rebuild();
            });
        }

        void BuildContext()
        {
            UIKit.Clear(context);
            // day and clock
            Label(context, "Day", 24, 0);
            string[] days = { "Mon", "Tue", "Wed", "Thu", "Fri" };
            for (int i = 0; i < days.Length; i++)
            {
                int d = i + 1;
                Chip(context, days[i], 124 + i * 92, 0, 84, 50, draft.day == d, () => { draft.day = d; Changed(); });
            }
            Label(context, "Clock", 620, 0);
            int[] hours = { 12, 14, 16, 17 };
            for (int i = 0; i < hours.Length; i++)
            {
                int h = hours[i];
                Chip(context, $"{h}:00", 730 + i * 110, 0, 100, 50, draft.clock == h, () => { draft.clock = h; Changed(); });
            }
            UIKit.Text(context, "ClockNote", "17:00 = 1h left", 1176, 0, 190, 50, 22, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.MidlineLeft);

            // money and the other files
            Label(context, "Money", 24, 64);
            var money = new (string label, int v)[] { ("auto", -1), ("$0", 0), ("$20k", 20000), ("$40k", 40000) };
            for (int i = 0; i < money.Length; i++)
            {
                int v = money[i].v;
                Chip(context, money[i].label, 124 + i * 112, 64, 104, 50, draft.money == v, () => { draft.money = v; Changed(); });
            }
            Label(context, "Desk", 620, 64);
            var desks = new (string label, string v)[] { ("as Monday", "start"), ("all open", "open"), ("others paid", "closed") };
            for (int i = 0; i < desks.Length; i++)
            {
                string v = desks[i].v;
                Chip(context, desks[i].label, 730 + i * 210, 64, 200, 50, draft.desk == v, () => { draft.desk = v; Changed(); });
            }

            // which file
            Label(context, "File", 24, 128);
            var cases = CaseManager.I.cases;
            for (int i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var s = draft.Case(c.id);
                string mark = s == null || string.IsNullOrEmpty(s.state) ? "" : s.state == "paid" ? "  $" : s.state == "dead" ? "  x" : "";
                Chip(context, c.displayName + mark, 124 + i * 176, 128, 168, 50, draft.caseId == c.id, () => { draft.caseId = c.id; Changed(); });
            }
        }

        void BuildTabs()
        {
            UIKit.Clear(tabRow);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int t = i;
                string label = i == 1 ? $"Talks: {Selected?.displayName}" : Tabs[i];
                Chip(tabRow, label, 24 + i * 336, 4, 324, 54, tab == i, () => { tab = t; PlayerPrefs.SetInt(TabKey, t); Rebuild(); });
            }
        }

        void Changed() { SaveDraft(); Rebuild(); }

        // ================================================================ tabs
        void BuildScreens()
        {
            var c = Selected;
            string n = c?.displayName ?? "?";
            float y = 0;
            y = Group("Start of the week", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Title screen", () => Go("title", "Title screen")),
                ("Intro (boss call)", () => Go("intro", "Intro")),
                ("Day card", () => Go("daycard", "Day card")),
                ("Desk", () => Go("desk", "Desk")),
            });
            y = Group($"Computer and books  (file: {n})", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Computer", () => Go("computer", "Computer")),
                ($"Messages: {n}", () => Go("messenger", $"Messages {n}")),
                ($"Profile: {n}", () => Go("profile", $"Profile {n}")),
                ($"Report dead end: {n}", () => Go("writeoff", $"Report {n}")),
                ($"Phone book: {n}", () => Go("phonebook", $"Phone book {n}")),
                ($"Address book: {n}", () => Go("addressbook", $"Address book {n}")),
                ($"New file: {n}", () => Go("newfile", $"New file {n}")),
                ($"Drive to {n}", () => Go("drive", $"Drive {n}")),
                ("Toasts", () => Go("toasts", "Toasts")),
                ("GenSnake (easter egg)", () => Go("snake", "GenSnake")),
            });
            y = Group("End of the day", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Out of hours (desk)", () => Go("outofhours", "Out of hours")),
                ("Clock out?", () => Go("confirm", "Clock-out confirm")),
                ("Receipt: clocked out", () => Go("receipt", "Receipt")),
                ("Receipt: out of hours", () => Go("receipt_late", "Receipt (out of hours)")),
                ("Pause menu", () => Go("pause", "Pause menu")),
            });
        }

        void BuildTalks()
        {
            var c = Selected;
            if (c == null) return;
            var s = draft.Case(c.id);
            float y = 0;

            // this file's state and flags
            Label(content, "State", 24, y);
            var states = new (string label, string v)[] { ("from Desk", ""), ("open", "open"), ("paid", "paid"), ("dead end", "dead") };
            for (int i = 0; i < states.Length; i++)
            {
                string v = states[i].v;
                string cur = s?.state ?? "";
                Chip(content, states[i].label, 124 + i * 172, y, 164, 48, cur == v, () => { draft.Case(c.id, true).state = v; Changed(); });
            }
            UIKit.Text(content, "Owed", $"owes {MoneyManager.Usd(c.owed)}", 830, y, 300, 48, 24, new Color(1, 1, 1, 0.5f), TextAlignmentOptions.MidlineLeft);
            y += 60;

            Label(content, "Flags", 24, y);
            var flags = DevJump.FlagsOf(c.script);
            float x = 124;
            if (flags.Count == 0) UIKit.Text(content, "None", "this file checks no flags", x, y, 600, 48, 24, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.MidlineLeft);
            foreach (var f in flags)
            {
                float w = 40 + f.Length * 15;
                if (x + w > 1360) { x = 124; y += 56; }
                bool on = s != null && s.flags.Contains(f);
                string flag = f;
                Chip(content, f, x, y, w, 48, on, () =>
                {
                    var cs = draft.Case(c.id, true);
                    if (!cs.flags.Remove(flag)) cs.flags.Add(flag);
                    Changed();
                });
                x += w + 8;
            }
            y += 66;

            Label(content, "Real", 24, y);
            Btn(content, "Call", 124, y, 200, 52, () => Go("call", $"{c.displayName} call"), 28, CallC);
            Btn(content, "Text", 334, y, 200, 52, () => Go("sms", $"{c.displayName} text"), 28, SmsC);
            Btn(content, "Visit", 544, y, 200, 52, () => Go("visit", $"{c.displayName} visit"), 28, VisitC);
            UIKit.Text(content, "RealNote", "the whole action: book, time cost, receipt line, unlocks", 760, y, 600, 52, 22, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.MidlineLeft);
            y += 66;

            UIKit.Text(content, "NodesL", "Jump into a node  <color=#8a8a99>(free; flags above apply;</color> <color=#5fbf7a>call</color> <color=#6aa0e0>text</color> <color=#b685d9>visit</color><color=#8a8a99>)</color>",
                       24, y, 1340, 40, 26, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            y += 46;
            int col = 0;
            foreach (var node in c.script.nodes.Values)
            {
                var mode = DevJump.ModeOf(c.script, node.id);
                var color = mode == ActionType.SMS ? SmsC : mode == ActionType.Visit ? VisitC : CallC;
                string id = node.id;
                var b = Btn(content, id, 24 + col * 336, y, 324, 48, () => Go("node", $"{c.displayName} > {id}", id), 24, color);
                b.Label().alignment = TextAlignmentOptions.MidlineLeft;
                if (++col == 4) { col = 0; y += 56; }
            }
        }

        void BuildStory()
        {
            float y = 0;
            y = Group("Boss video only (back to the desk after)", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Intro", () => Go("story", "Story intro", "intro")),
                ("Good ending talk", () => Go("story", "Story ending_good", "ending_good")),
                ("Normal ending talk", () => Go("story", "Story ending_normal", "ending_normal")),
                ("Bad ending talk", () => Go("story", "Story ending_bad", "ending_bad")),
            });
            y = Group("Whole end of the week: Friday card, boss call, summary", y);
            Grid(ref y, new (string, Action)[]
            {
                ("-> target reached", () => Go("week", "Week end (good)", "ending_good")),
                ("-> surviving", () => Go("week", "Week end (normal)", "ending_normal")),
                ("-> about to be fired", () => Go("week", "Week end (bad)", "ending_bad")),
                ("Every file closed", () => Go("allclosed", "Every file closed")),
            });
            y = Group("Summary screen only", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Summary: good", () => Go("ending", "Summary (good)", "ending_good")),
                ("Summary: normal", () => Go("ending", "Summary (normal)", "ending_normal")),
                ("Summary: bad", () => Go("ending", "Summary (bad)", "ending_bad")),
            });
            UIKit.Text(content, "Note", "Money is raised or lowered to reach the ending you pick. Set Desk to \"others paid\" for a full summary.",
                       24, y + 6, 1340, 40, 24, new Color(1, 1, 1, 0.5f), TextAlignmentOptions.MidlineLeft);
        }

        void BuildCheats()
        {
            var c = Selected;
            string n = c?.displayName ?? "?";
            var mm = MoneyManager.I;
            var clock = GameClock.I;
            float y = 0;
            y = Group("Money (changes the running game, no restart)", y);
            Grid(ref y, new (string, Action)[]
            {
                ("+$1,000", () => { mm.Add(1000); Cheat(); }),
                ("+$5,000", () => { mm.Add(5000); Cheat(); }),
                ("+$20,000", () => { mm.Add(20000); Cheat(); }),
                ("Set to $0", () => { mm.totalCollected = 0; mm.collectedToday = 0; mm.Add(0); Cheat(); }),
            });
            y = Group("Clock", y);
            Grid(ref y, new (string, Action)[]
            {
                ("+1 hour", () => { clock.Spend(60); Cheat(); }),
                ("-1 hour", () => { clock.minutesLeftToday = Mathf.Min(clock.MinutesPerDay, clock.minutesLeftToday + 60); clock.Spend(0); Cheat(); }),
                ("Leave 1 hour", () => { clock.minutesLeftToday = 60; clock.Spend(0); Cheat(); }),
                ("Full day", () => { clock.minutesLeftToday = clock.MinutesPerDay; clock.Spend(0); Cheat(); }),
            });
            y = Group($"File: {n}", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Mark paid", () => { if (c != null && c.IsOpen) CaseManager.I.Collect(c, c.owed); Cheat(); }),
                ("Mark dead end", () => { if (c != null) CaseManager.I.DeadEnd(c); Cheat(); }),
                ("Reopen", () => { if (c != null) Reopen(c); Cheat(); }),
                ("Give proof", () => { if (c != null) { foreach (var p in c.proof) c.flags.Add(p); CaseManager.I.CaseChanged(c); } Cheat(); }),
                ("Put on desk", () => { if (c != null) { c.visible = true; CaseManager.I.CaseChanged(c); } Cheat(); }),
            });
            y = Group("Day", y);
            Grid(ref y, new (string, Action)[]
            {
                ("Clock out now", () =>
                {
                    if (flow.DevEndDay()) Close();
                    else Flash("Busy: finish the current scene first", 3f);
                }),
                ("Flash toasts", () => { Close(); StartCoroutine(Toasts()); }),
            });
            status = UIKit.Text(content, "Status", "", 24, y + 4, 1340, 40, 26, new Color(0.7f, 0.9f, 0.75f), TextAlignmentOptions.MidlineLeft);
            UpdateStatus();
        }

        void Cheat()
        {
            flow.DevAfterCheat();
            UpdateStatus();
            ui.Sfx("tick", 0.5f);
        }

        static void Reopen(CaseRuntime c)
        {
            var mm = MoneyManager.I;
            mm.totalCollected = Mathf.Max(0, mm.totalCollected - c.collected);
            mm.collectedToday = Mathf.Max(0, mm.collectedToday - c.collected);
            c.collected = 0;
            c.outcome = CaseOutcome.Pending;
            if (c.writtenOff) { c.writtenOff = false; mm.writtenOff = Mathf.Max(0, mm.writtenOff - mm.CutFor(c)); }
            mm.Add(0);
            CaseManager.I.CaseChanged(c);
        }

        void UpdateStatus()
        {
            if (!status) return;
            var clock = GameClock.I; var mm = MoneyManager.I; var c = Selected;
            status.text = $"Now:  {clock.Weekday} {clock.ClockText}  ({GameClock.Hours(clock.minutesLeftToday)} left)   -   {MoneyManager.Usd(mm.totalCollected)} / {MoneyManager.Usd(mm.Target)}" +
                          (c != null ? $"   -   {c.displayName}: {(c.visible ? Fmt.Status(c) : "not on the desk")}" : "") +
                          (flow.DevBusy ? "   -   <color=#e0a050>busy</color>" : "");
        }

        IEnumerator Toasts()
        {
            ui.Overlay.Toast("Pick a file first");
            yield return new WaitForSecondsRealtime(1.6f);
            ui.Overlay.Toast("+$3,000 collected", ToastKind.Good);
            yield return new WaitForSecondsRealtime(1.6f);
            ui.Overlay.Toast("Not enough time today (needs 4h, 1h left)", ToastKind.Error);
        }

        // ================================================================ widgets
        float Group(string title, float y)
        {
            UIKit.Text(content, "Group", title, 24, y, 1340, 38, 26, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            return y + 42;
        }

        void Grid(ref float y, (string label, Action act)[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0 && i % 4 == 0) y += 66;
                Btn(content, items[i].label, 24 + (i % 4) * 336, y, 324, 56, items[i].act, 26);
            }
            y += 74;
        }

        static void Label(Transform parent, string text, float x, float y) =>
            UIKit.Text(parent, "L_" + text, text, x, y, 100, 50, 26, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.MidlineLeft);

        static Button Btn(Transform parent, string label, float x, float y, float w, float h, Action onClick, float size, Color? strip = null)
        {
            var b = UIKit.Button(parent, "B_" + label, label, x, y, w, h, onClick, size);
            if (strip.HasValue)
            {
                UIKit.Img(b.transform, "Strip", null, 0, 0, 8, h, strip.Value);
                var l = b.Label();
                UIKit.Place(l.rectTransform, 20, 0, w - 28, h);
            }
            return b;
        }

        static Button Chip(Transform parent, string label, float x, float y, float w, float h, bool selected, Action onClick)
        {
            var b = UIKit.Button(parent, "C_" + label, label, x, y, w, h, onClick, 24);
            if (selected)
            {
                var cb = b.colors;
                cb.normalColor = cb.selectedColor = Sel;
                cb.highlightedColor = new Color(1f, 0.9f, 0.55f);
                b.colors = cb;
                var l = b.Label();
                l.color = UIKit.Ink;
                var fx = b.GetComponent<ButtonFeedback>();
                if (fx) fx.labelColor = UIKit.Ink;
            }
            return b;
        }
    }
}
