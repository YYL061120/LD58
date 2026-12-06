using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    public enum TalkMode { Call, Visit, Story }

    public class TalkSetup
    {
        public TalkMode mode;
        public string sceneKey;          // location painting (Resources/Gen/Scenes); falls back to background
        public Sprite background;
        public string who;               // character on the other side ("dale", "boss"), shown automatically
        public Sprite portrait;          // fallback portrait when the character has no framed one
        public Sprite figure;            // fallback standing figure (the boss)
        public string title;             // header, e.g. "DALE"
        public string subtitle;          // header second line: address or phone number
        public bool showAtStart;         // the person is already there (a visit picked up mid-way, e.g. from the dev menu)
        public bool endBlack;            // end on a black screen that stays up for the card that follows (no glimpse of the desk)
    }

    /// <summary>
    /// Full-screen conversation: phone calls, home visits and the boss's scenes.
    /// Story files stage it with @bg / @show / @hide / @call / @sfx / @shake / @wait (see Assets/Story/README.md).
    /// </summary>
    public class TalkView : MonoBehaviour, IPointerClickHandler
    {
        const float CharsPerSecond = 52f;
        const float BoxX = 60, BoxY = 770, BoxW = 1320, BoxH = 270;
        enum CallState { None, Dialing, Connected, HungUp, NoAnswer }

        GameUIRoot ui;
        CanvasGroup group;

        // scene
        RectTransform bgRoot;
        Image bgBack, bgFront, figure, figureGhost, photo, photoFrame, dim, fader, flash;
        GameObject taskbarZh;
        Image sceneFigure, sceneGhost, sceneFg;           // standing figure over the full-screen scene, and what stands in front of it
        Image videoFg;
        // boss scenes: a video call window on the computer screen
        RectTransform videoRoot;
        Image videoScene, videoFigure, videoGhost, videoRec;
        TextMeshProUGUI videoTitle;
        // the bad ending: the screen goes dark and only the unpaid-rent notice keeps blinking
        Image screenOff;
        RectTransform billNotice;
        CanvasGroup billGroup;
        string bgKey, shownKey;
        string stagedPose;   // the pose of the last @show: the boss's voice follows his face
        bool figureVisible, explicitStage;

        // phone
        RectTransform callRoot;
        Image callFrame, callPortrait, callUnknown, callDot, callFlash;
        TextMeshProUGUI callStatus, callTimer;
        Image[] voiceBars;
        CallState callState;
        float callStarted;
        AudioSource ringSource;

        // header, notes, stamp
        RectTransform headerRoot, notesRoot, stampRoot;
        Image headerChip, stampImg;
        TextMeshProUGUI headerChipText, headerTitle, headerSub, stampText, stampAmount;
        Image stampAmountBg;
        readonly List<RectTransform> notes = new();

        // dialogue box
        RectTransform boxRoot;
        Image box, nameTag, nextArrow;
        TextMeshProUGUI nameText, body;
        TextFx bodyFx;
        RectTransform choices;
        readonly List<Button> choiceButtons = new();
        string lastSpeaker;
        bool typing;

        bool advance, skip;
        Button skipButton;
        int picked = -1;
        bool waitingChoice;
        TalkSetup setup;

        public Action<DlgEvent> OnEvent;   // sound hooks for GameFlow
        public bool Running { get; private set; }

        static readonly Regex TagRx = new(@"^\[([^\]]+)\]\s*");

        // ======================================================== build
        public void Build(GameUIRoot root)
        {
            ui = root;
            group = gameObject.AddComponent<CanvasGroup>();

            bgRoot = UIKit.Fill(transform, "Scene");
            bgBack = UIKit.FullImg(bgRoot, "BgBack", null, Color.black);
            bgFront = UIKit.FullImg(bgRoot, "BgFront", null, new Color(1, 1, 1, 0));
            // the computer screen's taskbar says ENG; in Chinese it says 中文, as on the desktop (see ComputerView)
            var zh = UIKit.Img(bgRoot, "LangZh", null, 1116, 996, 124, 68, new Color32(123, 125, 125, 255));
            UIKit.Text(zh.transform, "T", "中文", 0, -2, 124, 68, 46, Color.white, TextAlignmentOptions.Center);
            taskbarZh = zh.gameObject;
            taskbarZh.SetActive(false);
            Loc.Changed += ShowTaskbarLanguage;

            sceneGhost = UIKit.FullImg(transform, "FigureGhost", null, new Color(1, 1, 1, 0));
            sceneFigure = UIKit.FullImg(transform, "Figure", null, new Color(1, 1, 1, 0));
            sceneGhost.preserveAspect = sceneFigure.preserveAspect = true;
            sceneFg = UIKit.FullImg(transform, "Foreground", null, new Color(1, 1, 1, 0));
            sceneFg.preserveAspect = true;
            figure = sceneFigure; figureGhost = sceneGhost;
            BuildVideo();

            // visit fallback: a framed photo when someone has no standing figure
            photoFrame = UIKit.Img(transform, "PhotoFrame", null, 430, 150, 580, 450, new Color(0.96f, 0.94f, 0.88f));
            photo = UIKit.Img(photoFrame.transform, "Photo", null, 18, 18, 544, 408, Color.white);
            photo.preserveAspect = true;
            photoFrame.gameObject.SetActive(false);

            screenOff = UIKit.FullImg(transform, "ScreenOff", null, new Color(0, 0, 0, 0));
            screenOff.gameObject.SetActive(false);
            dim = UIKit.FullImg(transform, "Dim", null, new Color(0, 0, 0, 0));
            BuildBillNotice();
            BuildCall();
            BuildHeader();

            // clicks anywhere advance; choice buttons sit above this and take their own clicks
            UIKit.FullImg(transform, "ClickCatcher", null, new Color(0, 0, 0, 0), raycast: true);

            notesRoot = UIKit.Rect(transform, "Notes", 0, 0, GameUIRoot.W, GameUIRoot.H);
            BuildStamp();
            BuildBox();

            choices = UIKit.Fill(transform, "Choices");
            skipButton = UIKit.Button(transform, "Skip", "SKIP >>", 1236, 18, 184, 52, () => { skip = true; advance = true; }, 30);
            UIKit.Skin(skipButton);

            flash = UIKit.FullImg(transform, "Flash", null, new Color(1, 1, 1, 0));
            fader = UIKit.FullImg(transform, "Fader", null, new Color(0, 0, 0, 0));

            ringSource = gameObject.AddComponent<AudioSource>();
            ringSource.playOnAwake = false;
            ringSource.loop = true;
        }

        void BuildVideo()
        {
            // 400x300 art at exactly 2x so the pixels stay square
            videoRoot = UIKit.Rect(transform, "VideoCall", 300, 52, 840, 690);
            var frame = UIKit.Img(videoRoot, "Frame", null, 0, 0, 840, 690, new Color(0.1f, 0.1f, 0.14f, 1f));
            if (!GameArt.Skin(frame, "panel_screen"))
            {
                var o = frame.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(5, -5);
            }
            var bar = UIKit.Img(videoRoot, "TitleBar", null, 8, 8, 824, 56, new Color(0.18f, 0.25f, 0.55f));
            GameArt.Skin(bar, "titlebar_blue");
            videoRec = UIKit.Img(bar.transform, "Rec", GameArt.UI("pip_full"), 18, 18, 20, 20, new Color(1f, 0.3f, 0.3f));
            videoTitle = UIKit.Text(bar.transform, "Title", "VIDEO CALL  -  BOSS", 50, 0, 600, 56, 32, Color.white, TextAlignmentOptions.MidlineLeft);
            var mask = UIKit.Rect(videoRoot, "View", 20, 76, 800, 600);
            mask.gameObject.AddComponent<RectMask2D>();
            videoScene = UIKit.FullImg(mask, "Scene", null, new Color(0.2f, 0.2f, 0.25f));
            videoGhost = UIKit.FullImg(mask, "Ghost", null, new Color(1, 1, 1, 0));
            videoFigure = UIKit.FullImg(mask, "Figure", null, new Color(1, 1, 1, 0));
            videoGhost.preserveAspect = videoFigure.preserveAspect = true;
            videoFg = UIKit.FullImg(mask, "Foreground", null, new Color(1, 1, 1, 0));
            // faint scanlines sell the "on a screen" look
            var lines = GameArt.UI("scanlines");
            if (lines) { var sl = UIKit.FullImg(mask, "Scanlines", lines, new Color(1, 1, 1, 0.25f)); sl.type = Image.Type.Tiled; }
            Juice.Center(videoRoot);
            videoRoot.gameObject.SetActive(false);
        }

        void BuildBillNotice()
        {
            billNotice = UIKit.Rect(transform, "BillNotice", 36, 30, 470, 76);
            billGroup = billNotice.gameObject.AddComponent<CanvasGroup>();
            var bg = UIKit.Img(billNotice, "Bg", null, 0, 0, 470, 76, new Color(0.45f, 0.06f, 0.06f, 0.95f));
            var rim = bg.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 0.35f, 0.3f, 0.9f); rim.effectDistance = new Vector2(3, -3);
            var icon = UIKit.Img(billNotice, "Icon", GameArt.UI("icon_message"), 16, 14, 48, 48, new Color(1f, 0.55f, 0.5f));
            icon.preserveAspect = true;
            UIKit.Text(billNotice, "Title", "RENT DUE NEXT WEEK", 80, 6, 380, 36, 30, new Color(1f, 0.85f, 0.8f), TextAlignmentOptions.MidlineLeft);
            UIKit.Text(billNotice, "Sub", "1 unread message - landlord", 80, 38, 380, 30, 24, new Color(1f, 0.6f, 0.55f), TextAlignmentOptions.MidlineLeft);
            billNotice.gameObject.AddComponent<KeepPivot>();   // pops in from its top-left corner
            billNotice.gameObject.SetActive(false);
        }

        /// <summary>The boss hangs up for good: the video window collapses like an old CRT, the desktop
        /// sinks into the dark, and the landlord's notice pops in and keeps blinking in the corner.</summary>
        IEnumerator ScreenOff()
        {
            Juice.Kill(videoRoot);
            var white = UIKit.FullImg(videoRoot, "Collapse", null, new Color(1, 1, 1, 0));
            yield return Juice.Tween(0.07f, k => white.color = new Color(1, 1, 1, 0.85f * k));
            yield return Juice.Tween(0.13f, k => videoRoot.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.012f, k), 1f), Ease.InQuad);
            yield return Juice.Tween(0.11f, k => videoRoot.localScale = new Vector3(Mathf.Lerp(1f, 0f, k), 0.012f, 1f), Ease.InQuad);
            videoRoot.gameObject.SetActive(false);
            Destroy(white.gameObject);
            videoRoot.localScale = Vector3.one;
            ui.Sfx("tick", 0.35f);
            screenOff.gameObject.SetActive(true);
            screenOff.color = new Color(0, 0, 0, 0);
            // linear colour space: 0.98 black still lets ~15% perceived brightness through, so the desktop
            // stays faintly visible behind the notice (0.88 only darkened it to ~38%)
            Juice.Fade(screenOff, 0.98f, 1.6f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime) yield return null;
            billNotice.gameObject.SetActive(true);
            Juice.PopIn(billNotice, 0.5f, 0.3f);
            ui.Sfx("error", 0.3f);
        }

        void BuildCall()
        {
            callRoot = UIKit.Rect(transform, "Call", 0, 0, GameUIRoot.W, GameUIRoot.H);
            callFrame = UIKit.Img(callRoot, "Frame", null, 380, 92, 680, 600, new Color(0.07f, 0.07f, 0.1f, 0.97f));
            if (!GameArt.Skin(callFrame, "panel_screen"))
            {
                var o = callFrame.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1, 1, 1, 0.3f); o.effectDistance = new Vector2(3, -3);
            }
            callPortrait = UIKit.Img(callRoot, "Portrait", null, 400, 112, 640, 480, Color.white);
            var unknownSprite = GameArt.UI("frame_unknown");
            callUnknown = UIKit.Img(callRoot, "Unknown", unknownSprite, 400, 112, 640, 480, unknownSprite ? Color.white : new Color(0.12f, 0.12f, 0.16f));
            if (!unknownSprite) UIKit.Text(callUnknown.transform, "Q", "?", 0, 120, 640, 240, 200, new Color(1, 1, 1, 0.25f), TextAlignmentOptions.Center);
            callFlash = UIKit.Img(callRoot, "Flash", null, 400, 112, 640, 480, new Color(1, 1, 1, 0));

            var strip = UIKit.Img(callRoot, "Status", null, 400, 604, 640, 72, new Color(0.03f, 0.03f, 0.05f, 0.92f));
            callDot = UIKit.Img(strip.transform, "Dot", GameArt.UI("pip_full"), 22, 24, 24, 24, UIKit.Gold);
            callStatus = UIKit.Text(strip.transform, "Text", "", 60, 0, 330, 72, 36, Color.white, TextAlignmentOptions.MidlineLeft);
            callTimer = UIKit.Text(strip.transform, "Timer", "", 460, 0, 160, 72, 36, new Color(0.75f, 0.75f, 0.82f), TextAlignmentOptions.MidlineRight);
            voiceBars = new Image[6];
            for (int i = 0; i < voiceBars.Length; i++)
                voiceBars[i] = UIKit.Img(strip.transform, "Bar" + i, null, 360 + i * 14, 33, 8, 6, new Color(0.45f, 0.9f, 0.55f));
            Juice.Center(callRoot);
            callRoot.gameObject.SetActive(false);
        }

        void BuildHeader()
        {
            headerRoot = UIKit.Rect(transform, "Header", 0, 0, GameUIRoot.W, 84);
            UIKit.Img(headerRoot, "Bar", null, 0, 0, GameUIRoot.W, 84, new Color(0, 0, 0, 0.55f));
            headerChip = UIKit.Img(headerRoot, "Chip", null, 24, 20, 130, 46, new Color(0.75f, 0.2f, 0.2f));
            headerChipText = UIKit.Text(headerChip.transform, "T", "", 0, 0, 130, 46, 32, Color.white, TextAlignmentOptions.Center);
            headerTitle = UIKit.Text(headerRoot, "Title", "", 172, 6, 900, 46, 42, Color.white, TextAlignmentOptions.MidlineLeft);
            headerSub = UIKit.Text(headerRoot, "Sub", "", 174, 46, 900, 34, 28, new Color(0.78f, 0.78f, 0.86f), TextAlignmentOptions.MidlineLeft);
        }

        void BuildStamp()
        {
            stampRoot = UIKit.Rect(transform, "Stamp", 420, 230, 600, 360);
            stampRoot.gameObject.AddComponent<CanvasGroup>();
            stampImg = UIKit.Img(stampRoot, "Img", null, 60, 40, 480, 210, Color.white);
            stampImg.preserveAspect = true;
            stampText = UIKit.Text(stampRoot, "Text", "", 0, 70, 600, 150, 120, UIKit.Bad, TextAlignmentOptions.Center);
            // the amount sits on a dark pill so it reads over any scene or shirt
            stampAmountBg = UIKit.Img(stampRoot, "AmountBg", null, 100, 262, 400, 92, new Color(0.08f, 0.1f, 0.14f, 0.9f));
            GameArt.Skin(stampAmountBg, "panel_dark");
            stampAmount = UIKit.Text(stampAmountBg.transform, "Amount", "", 12, 0, 376, 92, 68, UIKit.Gold, TextAlignmentOptions.Center);
            stampAmount.enableAutoSizing = true; stampAmount.fontSizeMin = 36; stampAmount.fontSizeMax = 68;
            stampAmountBg.gameObject.SetActive(false);
            stampRoot.gameObject.SetActive(false);
        }

        void BuildBox()
        {
            boxRoot = UIKit.Rect(transform, "BoxRoot", 0, 0, GameUIRoot.W, GameUIRoot.H);
            box = UIKit.Img(boxRoot, "Box", null, BoxX, BoxY, BoxW, BoxH, UIKit.Panel);
            if (!GameArt.Skin(box, "panel_dark"))
            {
                var o = box.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1, 1, 1, 0.35f); o.effectDistance = new Vector2(3, -3);
            }
            body = UIKit.Text(box.transform, "Body", "", 44, 34, BoxW - 96, BoxH - 60, 44, Color.white);
            body.characterSpacing = 3;            // pixel letters read better with a little air between them
            bodyFx = TextFx.Attach(body);
            body.lineSpacing = 8;

            var arrowSprite = GameArt.UI("arrow_next");
            nextArrow = UIKit.Img(box.transform, "Next", arrowSprite, BoxW - 70, BoxH - 58, 36, 30, arrowSprite ? Color.white : new Color(0, 0, 0, 0));
            if (!arrowSprite) UIKit.Text(nextArrow.transform, "V", "v", -4, -8, 44, 44, 38, UIKit.Gold, TextAlignmentOptions.Center);
            nextArrow.gameObject.SetActive(false);

            nameTag = UIKit.Img(boxRoot, "NameTag", null, BoxX + 36, BoxY - 50, 300, 60, new Color(0.16f, 0.14f, 0.24f, 0.98f));
            if (!GameArt.Skin(nameTag, "nametag"))
            {
                var o2 = nameTag.gameObject.AddComponent<Outline>();
                o2.effectColor = new Color(1, 1, 1, 0.35f); o2.effectDistance = new Vector2(2, -2);
            }
            nameText = UIKit.Text(nameTag.transform, "Name", "", 22, 0, 256, 60, 38, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
        }

        // ======================================================== input
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && !waitingChoice) advance = true;
        }

        static bool FastForward()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
        }

        void Update()
        {
            UpdateCallStrip();
            if (videoRoot && videoRoot.gameObject.activeInHierarchy)
                videoRec.color = new Color(1f, 0.3f, 0.3f, (int)(Time.unscaledTime * 1.6f) % 2 == 0 ? 1f : 0.25f);
            if (billNotice && billNotice.gameObject.activeInHierarchy)
                billGroup.alpha = (int)(Time.unscaledTime * 1.8f) % 2 == 0 ? 1f : 0.3f;
            var kb = Keyboard.current;
            if (kb == null || !Running || DevMenu.Blocking) return;
            if (waitingChoice)
            {
                for (int i = 0; i < choiceButtons.Count && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) Pick(i);
                return;
            }
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) advance = true;
        }

        // ======================================================== play
        public IEnumerator Play(TalkSetup s, DialogueRunner runner)
        {
            setup = s;
            Running = true;
            gameObject.SetActive(true);
            Reset(s);
            transform.SetAsLastSibling();
            // the overlay (pause menu, confirm box, toasts, day cards) must stay above the conversation
            if (ui.Overlay) ui.Overlay.transform.SetAsLastSibling();
            group.alpha = 1;
            fader.color = Color.black;
            Juice.Fade(fader, 0, 0.4f);
            bgRoot.localScale = Vector3.one * 1.06f;
            Juice.Scale(bgRoot, 1f, 1.6f, Ease.OutCubic);
            Juice.SlideIn(boxRoot, new Vector2(0, -60), 0.45f, Ease.OutCubic, 0.1f);
            if (headerRoot.gameObject.activeSelf) Juice.SlideIn(headerRoot, new Vector2(0, 90), 0.4f, Ease.OutCubic, 0.15f);
            if (s.mode == TalkMode.Call) yield return StartCall();
            if (s.mode == TalkMode.Story) yield return StartVideo();
            if (s.showAtStart && s.mode == TalkMode.Visit && !string.IsNullOrEmpty(s.who))
            {
                ShowCharacter(s.who, null);
                yield return Wait(0.2f);
            }
            advance = false;
            yield return null;

            while (true)
            {
                if (skip) break;
                var ev = runner.Next();
                if (ev.kind == DlgEventKind.End) break;
                OnEvent?.Invoke(ev);

                switch (ev.kind)
                {
                    case DlgEventKind.Stage:
                        yield return Stage(ev.cmd, ev.arg);
                        continue;
                    case DlgEventKind.Choices:
                        yield return Choose(ev.choices);
                        runner.Choose(picked);
                        continue;
                    case DlgEventKind.Notice:
                        yield return Notice(ev);
                        continue;
                }

                yield return BeforeLine(ev);
                ShowSpeaker(ev);
                yield return Type(ev);
                if (skip) break;
                yield return WaitAdvance();
            }

            if (s.mode == TalkMode.Call && callState == CallState.Connected) yield return SetCall(CallState.HungUp, quiet: false);
            yield return Close();
        }

        void Reset(TalkSetup s)
        {
            StopAllCoroutines();
            UIKit.Clear(dim.transform);
            ringSource.Stop();
            skip = false; picked = -1; lastSpeaker = null; explicitStage = false; typing = false;
            body.text = ""; nameTag.gameObject.SetActive(false); nextArrow.gameObject.SetActive(false);
            ClearChoices();
            ClearNotes();
            stampRoot.gameObject.SetActive(false);
            skipButton.gameObject.SetActive(s.mode == TalkMode.Story);

            // header
            bool call = s.mode == TalkMode.Call;
            headerRoot.gameObject.SetActive(s.mode != TalkMode.Story && !string.IsNullOrEmpty(s.title));
            headerChipText.text = Loc.T(call ? "CALL" : "VISIT");
            headerChip.color = call ? new Color(0.2f, 0.55f, 0.32f) : new Color(0.24f, 0.32f, 0.68f);
            headerTitle.text = (s.title ?? "").ToUpperInvariant();
            headerSub.text = Loc.T(s.subtitle ?? "");

            // scene
            var bg = GameArt.Scene(s.sceneKey) ?? s.background;
            bgBack.sprite = bg;
            bgBack.color = bg ? Color.white : new Color(0.06f, 0.06f, 0.08f);
            bgFront.color = new Color(1, 1, 1, 0);
            bgKey = s.sceneKey;
            AmbienceFor(s.sceneKey);
            SetForeground(sceneFg, s.mode == TalkMode.Story ? null : s.sceneKey);
            SetForeground(videoFg, null);

            bool story = s.mode == TalkMode.Story;
            figure = story ? videoFigure : sceneFigure;
            figureGhost = story ? videoGhost : sceneGhost;
            foreach (var img in new[] { sceneFigure, sceneGhost, videoFigure, videoGhost }) { Juice.Kill(img); img.color = new Color(1, 1, 1, 0); }
            videoRoot.gameObject.SetActive(story);
            if (story)
            {
                var office = GameArt.Scene(s.sceneKey ?? "office");
                videoScene.sprite = office;
                videoScene.color = office ? Color.white : new Color(0.25f, 0.24f, 0.3f);
                SetForeground(videoFg, s.sceneKey ?? "office");
                bgBack.sprite = s.background;
                bgBack.color = s.background ? Color.white : new Color(0.06f, 0.06f, 0.08f);
                bgKey = "screen";
                ui.Ambience(null);
            }
            ShowTaskbarLanguage();
            HideFigureNow();
            photoFrame.gameObject.SetActive(false);
            Juice.Kill(screenOff);
            screenOff.color = new Color(0, 0, 0, 0);
            screenOff.gameObject.SetActive(false);
            billNotice.gameObject.SetActive(false);
            var leftover = videoRoot.Find("Collapse");   // a screen-off that was cut short by closing the talk
            if (leftover) Destroy(leftover.gameObject);
            var vignette = GameArt.UI("vignette");
            dim.sprite = vignette;
            if (vignette) dim.color = new Color(1, 1, 1, call ? 1f : 0.55f);
            else dim.color = new Color(0, 0, 0, call ? 0.55f : s.mode == TalkMode.Story ? 0.08f : 0.05f);
            if (call && vignette) UIKit.FullImg(dim.transform, "Shade", null, new Color(0, 0, 0, 0.35f));

            callRoot.gameObject.SetActive(call);
            callState = CallState.None;
            foreach (var b in voiceBars) b.rectTransform.sizeDelta = new Vector2(8, 6);
        }

        IEnumerator Close()
        {
            Running = false;
            ringSource.Stop();
            ClearChoices();
            nextArrow.gameObject.SetActive(false);
            ui.Ambience(null);
            if (setup != null && setup.endBlack && ui.Overlay) yield return ui.Overlay.FadeToBlack(0.35f);
            else for (float t = 0; t < 0.28f; t += Time.unscaledDeltaTime) { group.alpha = 1 - t / 0.28f; yield return null; }
            group.alpha = 0;
            UIKit.Clear(dim.transform);
            gameObject.SetActive(false);
            group.alpha = 1;
        }

        // ======================================================== staging
        IEnumerator Stage(string cmd, string arg)
        {
            string a = (arg ?? "").Trim();
            string[] parts = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string first = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
            switch (cmd)
            {
                case "bg": SetBackground(first); break;
                case "show":
                    explicitStage = true;
                    stagedPose = first == "none" || parts.Length < 2 ? null : parts[1].ToLowerInvariant();
                    if (first == "none") HideFigure();
                    else ShowCharacter(first, parts.Length > 1 ? parts[1].ToLowerInvariant() : null);
                    yield return Wait(0.15f);
                    break;
                case "hide": explicitStage = true; stagedPose = null; HideFigure(); yield return Wait(0.2f); break;
                case "call":
                    yield return SetCall(first == "dialing" ? CallState.Dialing : first == "connected" ? CallState.Connected
                                       : first == "hungup" ? CallState.HungUp : CallState.NoAnswer, quiet: false);
                    break;
                case "sfx": ui.Sfx(first); break;
                case "shake": ui.Shake(18f, 0.4f); break;
                case "wait":
                    float sec = 0.5f;
                    if (a.Length > 0) float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec);
                    yield return Wait(Mathf.Clamp(sec, 0, 5));
                    break;
            }
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds && !skip; t += Time.unscaledDeltaTime * (FastForward() ? 4 : 1)) yield return null;
        }

        void SetBackground(string key)
        {
            if (setup.mode == TalkMode.Story && key != "screen" && key != "desk")
            {
                // boss scenes: the backdrop is what the webcam sees; "black" means the call is over
                if (key == "black") { StartCoroutine(ScreenOff()); return; }
                var v = GameArt.Scene(key);
                videoScene.sprite = v;
                videoScene.color = v ? Color.white : Color.black;
                SetForeground(videoFg, key);
                Juice.Flash(videoScene, Color.black, 0.35f);
                return;
            }
            if (key == bgKey) return;
            bgKey = key;
            ShowTaskbarLanguage();
            Sprite s = key == "black" ? null : key == "screen" ? ui.art.screen : key == "desk" ? ui.art.desk
                     : key == "house" ? (GameArt.Scene("house") ?? ui.art.defaultVisitBg) : GameArt.Scene(key);
            AmbienceFor(key);
            SetForeground(sceneFg, key);
            // crossfade: the new picture fades in on top, then becomes the back layer
            bgFront.sprite = s;
            bgFront.color = s ? new Color(1, 1, 1, 0) : new Color(0, 0, 0, 0);
            Juice.Fade(bgFront, 1, 0.45f, 0, () =>
            {
                bgBack.sprite = bgFront.sprite;
                bgBack.color = bgFront.sprite ? Color.white : Color.black;
                bgFront.color = new Color(1, 1, 1, 0);
            });
            bgRoot.localScale = Vector3.one * 1.03f;
            Juice.Scale(bgRoot, 1f, 0.9f, Ease.OutCubic);
            ui.Sfx("whoosh", 0.25f);
        }

        void ShowTaskbarLanguage() { if (taskbarZh) taskbarZh.SetActive(Loc.Zh && bgKey == "screen"); }

        void OnDestroy() => Loc.Changed -= ShowTaskbarLanguage;

        /// <summary>A scene can have a "&lt;key&gt;_fg" layer that is drawn in front of the figure (a desk, a counter).</summary>
        static void SetForeground(Image fg, string key)
        {
            var s = string.IsNullOrEmpty(key) ? null : GameArt.Scene(key + "_fg");
            fg.sprite = s;
            fg.color = s ? Color.white : new Color(1, 1, 1, 0);
        }

        void AmbienceFor(string key)
        {
            switch (key)
            {
                case "warehouse": case "warehouse_empty": ui.Ambience(ui.sounds.ambFactory); break;
                case "dorm": case "apartment": case "willow": case "willow_inside": case "house": case "store": case "exchange": ui.Ambience(ui.sounds.ambApartment); break;
                default: ui.Ambience(null); break;
            }
        }

        void ShowCharacter(string key, string pose)
        {
            if (setup.mode == TalkMode.Call) { ShowCaller(key); return; }

            var s = GameArt.Figure(key, pose);
            if (!s && key == setup.who && setup.figure) s = setup.figure;
            if (!s)
            {
                // nobody drawn for this one: a framed photo, or nothing
                var p = key == setup.who ? setup.portrait : null;
                HideFigure();
                if (p)
                {
                    photo.sprite = p;
                    photoFrame.gameObject.SetActive(true);
                    photoFrame.transform.localEulerAngles = new Vector3(0, 0, -2f);
                    Juice.PopIn(photoFrame.transform, 0.8f, 0.3f);
                    figureVisible = true;
                }
                shownKey = key;
                return;
            }
            photoFrame.gameObject.SetActive(false);

            if (figureVisible && shownKey == key && figure.sprite == s) { Juice.Punch(figure.transform, 0.03f, 0.25f); return; }

            if (figureVisible && figure.sprite && figure.color.a > 0.1f)
            {
                // pose change or someone else steps in: the old picture fades out under the new one
                figureGhost.sprite = figure.sprite;
                figureGhost.color = Color.white;
                Juice.Fade(figureGhost, 0, shownKey == key ? 0.12f : 0.3f);
                figure.sprite = s;
                if (shownKey == key) { figure.color = Color.white; Juice.Punch(figure.transform, 0.035f, 0.3f); }
                else { figure.color = new Color(1, 1, 1, 0); Juice.Fade(figure, 1, 0.3f); RiseIn(); }
            }
            else
            {
                figure.sprite = s;
                figure.color = new Color(1, 1, 1, 0);
                Juice.Fade(figure, 1, 0.3f);
                RiseIn();
            }
            shownKey = key; figureVisible = true;
            LeanOverForeground(OverForeground.Contains(s.name));   // after the swap, so its punch is the one that lands
        }

        // poses drawn leaning out over the desk toward the camera: the scene's foreground layer
        // (the desk) steps aside while they are up, or it would hide the very gesture that sells the pose
        static readonly HashSet<string> OverForeground = new HashSet<string> { "boss_angry" };

        void LeanOverForeground(bool over)
        {
            var fg = setup != null && setup.mode == TalkMode.Story ? videoFg : sceneFg;
            if (!fg || !fg.sprite) return;
            Juice.Fade(fg, over ? 0f : 1f, over ? 0.12f : 0.3f);
            if (over) { ui.Shake(10f, 0.25f); Juice.Punch(figure.transform, 0.06f, 0.35f); }
        }

        void RiseIn()
        {
            var rt = figure.rectTransform;
            Juice.Kill(rt);
            rt.anchoredPosition = Vector2.zero;
            Juice.SlideIn(rt, new Vector2(0, -36), 0.42f, Ease.OutBackSoft);
        }

        void HideFigure()
        {
            photoFrame.gameObject.SetActive(false);
            if (setup != null && setup.mode == TalkMode.Call) { ShowCaller("unknown"); return; }
            if (!figureVisible) return;
            figureVisible = false;
            shownKey = null;
            LeanOverForeground(false);
            Juice.Fade(figure, 0, 0.25f);
            Juice.Move(figure.rectTransform, new Vector2(0, -26), 0.25f, Ease.InQuad);
        }

        void HideFigureNow()
        {
            Juice.Kill(figure); Juice.Kill(figure.rectTransform); Juice.Kill(figureGhost);
            figure.color = figureGhost.color = new Color(1, 1, 1, 0);
            figure.rectTransform.anchoredPosition = Vector2.zero;
            figure.transform.localScale = Vector3.one;
            figureVisible = false; shownKey = null;
        }

        // ======================================================== boss video call
        IEnumerator StartVideo()
        {
            videoRoot.localScale = new Vector3(1f, 0.02f, 1f);
            ui.Sfx("pop", 0.5f);
            Juice.Scale(videoRoot, Vector3.one, 0.32f, Ease.OutBack, 0.15f);
            yield return Wait(0.45f);
        }

        // ======================================================== phone
        IEnumerator StartCall()
        {
            callPortrait.sprite = null;
            callPortrait.color = new Color(1, 1, 1, 0);
            callUnknown.gameObject.SetActive(true);
            callUnknown.color = GameArt.UI("frame_unknown") ? Color.white : new Color(0.12f, 0.12f, 0.16f);
            callStatus.text = ""; callTimer.text = "";
            Juice.SlideIn(callRoot, new Vector2(0, 60), 0.4f, Ease.OutBackSoft);
            yield return SetCall(CallState.Dialing, quiet: false);
            yield return Wait(0.9f);
        }

        void ShowCaller(string key)
        {
            var s = key == "unknown" ? null : GameArt.Portrait(key);
            if (!s && key == setup.who) s = setup.portrait;
            shownKey = key;
            if (!s)
            {
                Juice.Fade(callUnknown, 1, 0.2f);
                Juice.Fade(callPortrait, 0, 0.2f);
                return;
            }
            bool changed = callPortrait.sprite != s || callPortrait.color.a < 0.5f;
            callPortrait.sprite = s;
            if (changed)
            {
                Juice.Kill(callPortrait);
                callPortrait.color = Color.white;
                Juice.Fade(callUnknown, 0, 0.25f);
                callFlash.color = new Color(1, 1, 1, 0.9f);
                Juice.Fade(callFlash, 0, 0.45f);
                Juice.PopIn(callPortrait.transform, 0.92f, 0.3f);
            }
            else Juice.Punch(callPortrait.transform, 0.03f, 0.25f);
            figureVisible = true;
        }

        IEnumerator SetCall(CallState state, bool quiet)
        {
            if (setup.mode != TalkMode.Call || state == callState) yield break;
            var before = callState;
            callState = state;
            switch (state)
            {
                case CallState.Dialing:
                    StatusText(Loc.T("CALLING"), UIKit.Gold);
                    callTimer.text = "";
                    ShowCaller("unknown");
                    var ring = ui.Clip("ring");
                    if (ring && !quiet) { ringSource.clip = ring; ringSource.volume = 0.5f * ui.sfxVolume; ringSource.Play(); }
                    break;
                case CallState.Connected:
                    ringSource.Stop();
                    if (!quiet) ui.Sfx("pickup", 0.9f);
                    callStarted = Time.unscaledTime;
                    StatusText(Loc.T("CONNECTED"), new Color(0.45f, 0.9f, 0.55f));
                    Juice.Punch(callRoot, 0.015f, 0.25f);
                    if (!explicitStage || shownKey == null) ShowCaller(setup.who);
                    yield return Wait(0.25f);
                    break;
                case CallState.HungUp:
                    ringSource.Stop();
                    if (!quiet) ui.Sfx("hangup", 0.8f);
                    StatusText(Loc.T("CALL ENDED"), new Color(1f, 0.45f, 0.4f));
                    Juice.Tint(callPortrait, new Color(0.4f, 0.4f, 0.45f, callPortrait.color.a), 0.4f);
                    Juice.Shake(callRoot, 6, 0.2f);
                    yield return Wait(before == CallState.Connected ? 0.7f : 0.3f);
                    break;
                case CallState.NoAnswer:
                    ringSource.Stop();
                    StatusText(Loc.T("NO ANSWER"), new Color(1f, 0.45f, 0.4f));
                    Juice.Shake(callRoot, 8, 0.25f);
                    yield return Wait(0.5f);
                    break;
            }
        }

        void StatusText(string text, Color c)
        {
            callStatus.text = text;
            callStatus.color = c;
            callDot.color = c;
            Juice.Punch(callStatus.transform, 0.08f, 0.25f);
        }

        void UpdateCallStrip()
        {
            if (!callRoot || !callRoot.gameObject.activeInHierarchy) return;
            float t = Time.unscaledTime;
            switch (callState)
            {
                case CallState.Dialing:
                    callStatus.text = Loc.T("CALLING") + new string('.', (int)(t * 2.5f) % 4);
                    callDot.color = new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * 4)));
                    break;
                case CallState.Connected:
                    int sec = (int)(t - callStarted);
                    callTimer.text = $"{sec / 60:00}:{sec % 60:00}";
                    break;
            }
            for (int i = 0; i < voiceBars.Length; i++)
            {
                float h = typing && callState == CallState.Connected ? 6 + 24 * Mathf.Abs(Mathf.Sin(t * (11 + i * 3.1f) + i)) : 6;
                var rt = voiceBars[i].rectTransform;
                float nh = Mathf.Lerp(rt.sizeDelta.y, h, Time.unscaledDeltaTime * 18);
                rt.sizeDelta = new Vector2(8, nh);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -(36 - nh / 2));
            }
        }

        // ======================================================== lines
        IEnumerator BeforeLine(DlgEvent ev)
        {
            bool npc = ev.role == LineRole.Npc;
            bool spoken = ev.role != LineRole.System;
            if (setup.mode == TalkMode.Call)
            {
                // someone picks up as soon as anybody speaks
                if (spoken && callState == CallState.Dialing) yield return SetCall(CallState.Connected, quiet: false);
                yield break;
            }
            // visits and story scenes: the person appears with their first line unless the file staged it
            if (npc && !explicitStage && !figureVisible && !string.IsNullOrEmpty(setup.who))
            {
                ShowCharacter(setup.who, null);
                yield return Wait(0.2f);
            }
        }

        void ShowSpeaker(DlgEvent ev)
        {
            bool narration = ev.role == LineRole.System;
            bool me = ev.role == LineRole.Player;
            string speaker = narration ? "" : me ? Loc.T("You") : Loc.T(ev.speaker);

            if (!narration)
            {
                bool changed = speaker != lastSpeaker || !nameTag.gameObject.activeSelf;
                nameTag.gameObject.SetActive(true);
                nameText.text = speaker;
                // kit: yellow tag for the other side, grey for you; flat fallback: coloured text on dark
                bool skinned = GameArt.Skin(nameTag, me ? "btn_normal" : "nametag");
                nameText.color = skinned ? (me ? UIKit.PenBlue : UIKit.Ink) : me ? new Color(0.62f, 0.82f, 1f) : UIKit.Gold;
                float w = Mathf.Max(170, nameText.GetPreferredValues(speaker, 600, 60).x + 56);
                Juice.Kill(nameTag.transform);
                nameTag.transform.localScale = Vector3.one;
                UIKit.Place(nameTag.rectTransform, BoxX + 36, BoxY - 50, w, 60);
                UIKit.Place(nameText.rectTransform, 22, 0, w - 40, 60);
                if (changed) Juice.PopIn(nameTag.transform, 0.7f, 0.28f);
            }
            else nameTag.gameObject.SetActive(false);
            if (speaker != lastSpeaker && !narration) Juice.Punch(box.transform, 0.012f, 0.22f);
            lastSpeaker = speaker;

            body.color = narration ? new Color(0.72f, 0.78f, 0.95f) : Color.white;
            // narration stays upright (slanted pixel letters are hard to read); the colour sets it apart
            body.fontStyle = FontStyles.Normal;

            // the person on screen listens (dims a little) while you talk, and perks up when they speak
            if (setup.mode != TalkMode.Call && figureVisible && figure.color.a > 0.5f)
            {
                if (me) Juice.Tint(figure, new Color(0.8f, 0.8f, 0.86f, 1), 0.2f);
                else if (!narration)
                {
                    Juice.Tint(figure, Color.white, 0.15f);
                    Juice.Run(Bounce(figure.transform));
                }
            }
        }

        static IEnumerator Bounce(Transform t)
        {
            yield return Juice.Tween(0.28f, k =>
            {
                if (!t) return;
                float s = Mathf.Sin(k * Mathf.PI) * 0.012f;
                t.localScale = new Vector3(1 - s * 0.4f, 1 + s, 1);
            }, Ease.Linear);
        }

        float VoicePitch(DlgEvent ev)
        {
            if (ev.role == LineRole.Player) return 1.28f;
            switch (GameArt.KeyOf(ev.speaker))
            {
                case "david": return 1.18f;
                case "dale": return 1.0f;
                case "karl": return 0.85f;
                case "jabari": return 0.8f;
                case "declan": return 1.05f;
                case "josiah": return 0.94f;
                case "boss": return stagedPose == "angry" ? 0.62f : stagedPose == "smile" ? 0.8f : 0.72f;
                default: return 0.88f + Mathf.Abs((ev.speaker ?? "").GetHashCode() % 30) / 100f;
            }
        }

        IEnumerator Type(DlgEvent ev)
        {
            body.text = TextFx.Prepare(ev.text);
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
            bodyFx.Scan();
            int total = body.textInfo.characterCount;
            bool voiced = ev.role != LineRole.System;
            float pitch = VoicePitch(ev);
            // angry, the boss's voice goes gruff and louder
            bool gruff = GameArt.KeyOf(ev.speaker) == "boss" && stagedPose == "angry";
            float shown = 0, pause = 0;
            int lastShown = 0;
            advance = false;
            typing = true;
            while (lastShown < total)
            {
                if (advance || skip) { advance = false; break; }
                float ff = FastForward() ? 5 : 1;
                if (pause > 0) { pause -= Time.unscaledDeltaTime * ff; yield return null; continue; }
                shown += CharsPerSecond * ff * Time.unscaledDeltaTime;
                int now = Mathf.Min(total, (int)shown);
                for (int i = lastShown; i < now; i++)
                {
                    char c = body.textInfo.characterInfo[i].character;
                    if (voiced && char.IsLetterOrDigit(c) && i % 2 == 0) ui.Blip(pitch, gruff ? 0.3f : 0.22f, gruff ? "blip_gruff" : "blip");
                    bool end = i + 1 >= total;
                    if (!end && (c == '.' || c == '!' || c == '?')) { pause = 0.16f; now = i + 1; shown = now; break; }
                    if (!end && (c == ',' || c == ';' || c == ':')) { pause = 0.07f; now = i + 1; shown = now; break; }
                    // shouted and shaken words come out one letter at a time
                    if (!end && bodyFx.IsEmphasis(i) && c != ' ') { pause = 0.045f; now = i + 1; shown = now; break; }
                }
                lastShown = now;
                body.maxVisibleCharacters = lastShown;
                yield return null;
            }
            body.maxVisibleCharacters = 99999;
            typing = false;
        }

        IEnumerator WaitAdvance()
        {
            advance = false;
            var home = new Vector2(BoxW - 70, -(BoxH - 58));
            nextArrow.rectTransform.anchoredPosition = home;
            nextArrow.gameObject.SetActive(true);
            Juice.Bob(nextArrow.rectTransform, 7f, 5f);
            float t = 0;
            while (!advance && !skip)
            {
                t += Time.unscaledDeltaTime;
                if (FastForward() && t > 0.06f) break;
                yield return null;
            }
            Juice.Kill(nextArrow.rectTransform);
            nextArrow.rectTransform.anchoredPosition = home;
            nextArrow.gameObject.SetActive(false);
            advance = false;
            ui.Sfx("tick", 0.2f);
        }

        // ======================================================== notices
        IEnumerator Notice(DlgEvent ev)
        {
            switch (ev.cmd)
            {
                case "collect":
                    int.TryParse(ev.arg, out int amount);
                    yield return StampRoutine(Loc.T("PAID"), "stamp_paid", new Color(0.2f, 0.62f, 0.3f), amount);
                    break;
                case "deadend":
                    yield return StampRoutine(Loc.T("DEAD END"), "stamp_deadend", UIKit.Bad, 0);
                    break;
                default:
                    AddNote(ev);
                    yield return Wait(0.12f);
                    break;
            }
        }

        IEnumerator StampRoutine(string word, string sprite, Color color, int amount)
        {
            nextArrow.gameObject.SetActive(false);
            stampRoot.gameObject.SetActive(true);
            stampRoot.SetAsLastSibling();
            var cg = stampRoot.GetComponent<CanvasGroup>();
            Juice.Kill(cg);
            cg.alpha = 1;
            var s = GameArt.UI(sprite);
            stampImg.gameObject.SetActive(s);
            stampImg.sprite = s;
            stampText.gameObject.SetActive(!s);
            stampText.text = word;
            stampText.color = color;
            stampAmount.text = "";
            stampAmountBg.gameObject.SetActive(false);

            // the grey DEAD END ink vanishes on dark portraits and night scenes: give it a soft light rim
            var rim = stampImg.GetComponent<Outline>();
            if (!rim) rim = stampImg.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 0.97f, 0.9f, 0.7f);
            rim.effectDistance = new Vector2(3, -3);
            rim.enabled = sprite == "stamp_deadend";

            Transform stampT = s ? stampImg.transform : stampText.transform;
            Graphic stampG = s ? stampImg : stampText;
            stampT.localScale = Vector3.one * 2.6f;
            stampT.localEulerAngles = new Vector3(0, 0, -9f + UnityEngine.Random.Range(-3f, 3f));
            stampG.color = new Color(stampG.color.r, stampG.color.g, stampG.color.b, 0);
            Juice.Fade(stampG, 1, 0.1f);
            Juice.Scale(stampT, 1f, 0.16f, Ease.InQuad);
            yield return Wait(0.16f);
            ui.Sfx("stamp", 1f);
            ui.Shake(20f, 0.35f);
            Juice.Punch(stampT, 0.08f, 0.3f);
            flash.color = new Color(1, 1, 1, 0.35f);
            Juice.Fade(flash, 0, 0.3f);

            if (amount > 0)
            {
                yield return Wait(0.25f);
                ui.Sfx("cash", 0.9f);
                stampAmountBg.gameObject.SetActive(true);
                Juice.PopIn(stampAmountBg.transform, 0.5f, 0.35f);
                Juice.Count(stampAmount, 0, amount, 0.9f, v => "+" + MoneyManager.Usd(v), v => ui.Blip(1.6f, 0.1f, "coin"));
            }
            else Juice.Tint(dim, new Color(dim.color.r, dim.color.g, dim.color.b, Mathf.Max(dim.color.a, 0.5f)), 0.6f);

            float t = 0;
            advance = false;
            while (!advance && !skip && t < 2.4f) { t += Time.unscaledDeltaTime * (FastForward() ? 6 : 1); yield return null; }
            advance = false;
            Juice.Fade(cg, 0, 0.25f, 0, () => { stampRoot.gameObject.SetActive(false); cg.alpha = 1; });
            yield return Wait(0.2f);
        }

        void AddNote(DlgEvent ev)
        {
            string title, detail, icon;
            switch (ev.cmd)
            {
                case "phone": title = Loc.T("NEW NUMBER"); detail = Fmt.Phone(ev.arg); icon = "icon_number"; break;
                case "address": title = Loc.T("NEW ADDRESS"); detail = Loc.T(ev.arg); icon = "icon_address"; break;
                case "fakefact": title = Loc.T("PROVEN FALSE"); detail = Loc.T(ev.arg); icon = "icon_deadend"; break;
                case "blur": title = Loc.T("UNVERIFIED LEAD"); detail = Loc.T(ev.arg); icon = "icon_file"; break;
                default: title = Loc.T("PROFILE UPDATED"); detail = Loc.T(ev.arg); icon = "icon_profile"; break;
            }
            if (string.IsNullOrEmpty(detail)) detail = ev.text;

            float y = 104 + notes.Count * 104;
            // in a call the portrait frame ends at x 1060: the notes go narrower beside it
            bool narrow = callRoot && callRoot.gameObject.activeSelf;
            float nx = narrow ? 1074 : 960, nw = narrow ? 352 : 450;
            var card = UIKit.Img(notesRoot, "Note", null, nx, y, nw, 92, new Color(0.97f, 0.94f, 0.84f));
            if (!GameArt.Skin(card, "panel_paper"))
            {
                var o = card.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.25f, 0.2f, 0.15f, 0.8f); o.effectDistance = new Vector2(3, -3);
            }
            var ic = GameArt.UI(icon);
            float tx = 22;
            if (ic) { UIKit.Img(card.transform, "Icon", ic, 18, 22, 48, 48); tx = 80; }
            UIKit.Text(card.transform, "Title", title, tx, 10, nw - tx - 16, 34, narrow ? 26 : 30, ev.cmd == "fakefact" ? UIKit.Bad : UIKit.PenBlue, TextAlignmentOptions.MidlineLeft);
            var t2 = UIKit.Text(card.transform, "Detail", detail, tx, 44, nw - tx - 16, 40, narrow ? 26 : 30, UIKit.Ink, TextAlignmentOptions.MidlineLeft);
            t2.textWrappingMode = TextWrappingModes.NoWrap; t2.overflowMode = TextOverflowModes.Truncate;
            var rt = card.rectTransform;
            notes.Add(rt);
            Juice.SlideIn(rt, new Vector2(500, 0), 0.4f, Ease.OutBackSoft);
            card.transform.localEulerAngles = new Vector3(0, 0, UnityEngine.Random.Range(-1.5f, 1.5f));
            ui.Sfx("paper", 0.7f);
            ui.Sfx("pop", 0.4f);
            StartCoroutine(NoteLife(rt));
        }

        IEnumerator NoteLife(RectTransform rt)
        {
            yield return new WaitForSecondsRealtime(3.4f);
            if (!rt) yield break;
            Juice.Move(rt, rt.anchoredPosition + new Vector2(520, 0), 0.35f, Ease.InCubic);
            yield return new WaitForSecondsRealtime(0.36f);
            if (!rt) yield break;
            notes.Remove(rt);
            Destroy(rt.gameObject);
            // the rest slide up to close the gap
            for (int i = 0; i < notes.Count; i++)
                if (notes[i]) Juice.Move(notes[i], new Vector2(notes[i].anchoredPosition.x, -(104 + i * 104) - 46), 0.25f);   // centre pivot (SlideIn re-pivots): top edge + half of 92
        }

        void ClearNotes()
        {
            foreach (var n in notes) if (n) { Juice.Kill(n); Destroy(n.gameObject); }
            notes.Clear();
        }

        // ======================================================== choices
        IEnumerator Choose(List<DlgChoice> list)
        {
            ClearChoices();
            nextArrow.gameObject.SetActive(false);
            picked = -1;
            const float width = 1040, x = 200;
            float bottom = BoxY - 70;
            var heights = new float[list.Count];
            var labels = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                labels[i] = TagRx.Replace(list[i].label, m => $"<color=#1f3a8c>[{m.Groups[1].Value}]</color> ");   // dark blue: reads on the light button and its yellow hover
                float keep = body.fontSize;
                body.fontSize = 36;
                var size = body.GetPreferredValues(labels[i], width - 120, 0);
                body.fontSize = keep;
                heights[i] = Mathf.Max(66, size.y + 28);
            }
            float y = bottom;
            for (int i = list.Count - 1; i >= 0; i--) y -= heights[i] + 14;
            var keySprite = GameArt.UI("keycap");
            for (int i = 0; i < list.Count; i++)
            {
                int idx = i;
                var b = UIKit.Button(choices, "Choice" + i, labels[i], x, y, width, heights[i], () => Pick(idx), 36);
                UIKit.Skin(b);
                var label = b.Label();
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                UIKit.Place(label.rectTransform, 92, 0, width - 120, heights[i]);

                var key = UIKit.Img(b.transform, "Key", keySprite, 22, (heights[i] - 50) / 2, 52, 50, keySprite ? Color.white : new Color(1, 1, 1, 0.12f));
                UIKit.Text(key.transform, "N", (i + 1).ToString(), 0, -2, 52, 50, 34, UIKit.Gold, TextAlignmentOptions.Center);

                var cg = b.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                Juice.Fade(cg, 1, 0.2f, i * 0.06f);
                Juice.SlideIn((RectTransform)b.transform, new Vector2(70, 0), 0.32f, Ease.OutBackSoft, i * 0.06f);
                choiceButtons.Add(b);
                y += heights[i] + 14;
            }
            ui.Sfx("pop", 0.35f);
            waitingChoice = true;
            while (picked < 0) yield return null;
            waitingChoice = false;

            // the picked option flashes and stays a beat; the others fall away
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                var b = choiceButtons[i];
                b.interactable = false;
                var rt = (RectTransform)b.transform;
                if (i == picked)
                {
                    Juice.Punch(rt, 0.05f, 0.25f);
                    if (b.targetGraphic) Juice.Flash(b.targetGraphic, new Color(1f, 0.9f, 0.5f), 0.3f);
                }
                else
                {
                    Juice.Fade(b.GetComponent<CanvasGroup>(), 0, 0.15f);
                    Juice.Move(rt, rt.anchoredPosition + new Vector2(-40, 0), 0.18f, Ease.InQuad);
                }
            }
            ui.Sfx("select", 0.7f);
            yield return Wait(0.26f);
            ClearChoices();
        }

        void Pick(int i) { if (waitingChoice && picked < 0) picked = i; }

        void ClearChoices()
        {
            foreach (var b in choiceButtons) if (b) { Juice.Kill(b.transform); Juice.Kill(b.GetComponent<CanvasGroup>()); }
            choiceButtons.Clear();
            UIKit.Clear(choices);
            waitingChoice = false;
        }
    }
}
