using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    public enum ToastKind { Info, Good, Error }

    /// <summary>
    /// Everything drawn over the game: black title cards and day cards, the drive cutscene, the end-of-day receipt,
    /// toasts, the confirm box, the new-file folder, the pause menu and the ending screen.
    /// </summary>
    public class OverlayView : MonoBehaviour
    {
        GameUIRoot ui;

        // black card
        CanvasGroup cardGroup;
        TextMeshProUGUI cardTitle, cardSub, cardHint;
        RectTransform dayRow;
        bool cardClicked;

        // drive
        RectTransform driveRoot;
        CanvasGroup driveGroup;
        Image car, driveText;
        Image[] driveDots;
        Sprite[] puffStages, textStages;
        RectTransform puffRoot;
        TextMeshProUGUI driveTo;

        // receipt
        RectTransform receiptRoot, receiptPaper;
        CanvasGroup receiptGroup;

        // toast
        RectTransform toastRoot;
        Image toastBg, toastIcon;
        CanvasGroup toastGroup;
        TextMeshProUGUI toastText;
        Coroutine toastRoutine;

        // confirm
        GameObject confirmRoot;
        Image confirmShade;
        RectTransform confirmBox;
        TextMeshProUGUI confirmText;
        Button confirmYes, confirmNo;
        Action onYes;

        // new file folder
        RectTransform folderRoot;
        Image folderPhoto;
        TextMeshProUGUI folderName, folderStamp;

        // pause
        GameObject pauseRoot;
        RectTransform pausePanel;
        Slider musicSlider, sfxSlider;

        // ending
        GameObject endingRoot;
        Image endingArt, endingShade;
        CanvasGroup endingPanel;
        TextMeshProUGUI endingTitle, endingBody;
        RectTransform endingButtons;

        public static bool Paused { get; private set; }
        public bool Busy => cardGroup.gameObject.activeSelf || confirmRoot.activeSelf || endingRoot.activeSelf || receiptRoot.gameObject.activeSelf || Paused;

        public void Build(GameUIRoot root)
        {
            ui = root;
            BuildCard();
            BuildDrive();
            BuildReceipt();
            BuildFolder();
            BuildToast();
            BuildConfirm();
            BuildEnding();
            BuildPause();
        }

        // ======================================================== cards
        void BuildCard()
        {
            var card = UIKit.FullImg(transform, "Card", null, Color.black, raycast: true);
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<ClickRelay>().onClick = () => cardClicked = true;
            cardTitle = UIKit.Text(card.transform, "Title", "", 0, 330, GameUIRoot.W, 140, 104, Color.white, TextAlignmentOptions.Center);
            dayRow = UIKit.Rect(card.transform, "Days", 0, 492, GameUIRoot.W, 90);
            cardSub = UIKit.Text(card.transform, "Sub", "", 160, 610, GameUIRoot.W - 320, 300, 44, new Color(0.8f, 0.8f, 0.86f), TextAlignmentOptions.Top);
            cardSub.lineSpacing = 12;
            cardHint = UIKit.Text(card.transform, "Hint", "click to continue", 0, 980, GameUIRoot.W, 50, 30, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.Center);
            card.gameObject.SetActive(false);
        }

        /// <summary>Black card with a big line and a smaller one. Fades in, waits for a click (or the time), fades out.</summary>
        public IEnumerator Card(string title, string sub, float holdSeconds = 0f, bool fadeOut = true)
        {
            UIKit.Clear(dayRow);
            yield return CardRoutine(title, sub, holdSeconds, fadeOut, null);
        }

        /// <summary>Start-of-day card: weekday, a strip of the week's days (done ones crossed out) and the day's numbers.</summary>
        public IEnumerator DayCard(int day, int totalDays, string sub)
        {
            UIKit.Clear(dayRow);
            const float w = 120, gap = 18;
            float x0 = (GameUIRoot.W - (totalDays * w + (totalDays - 1) * gap)) / 2;
            var tiles = new List<(RectTransform rt, int d)>();
            for (int d = 1; d <= totalDays; d++)
            {
                var tile = UIKit.Img(dayRow, "Day" + d, null, x0 + (d - 1) * (w + gap), 0, w, 78,
                                     d == day ? UIKit.Gold : d < day ? new Color(0.22f, 0.22f, 0.27f) : new Color(0.12f, 0.12f, 0.16f));
                UIKit.Text(tile.transform, "T", GameClock.ShortDay(d), 0, 0, w, 78, 38,
                           d == day ? UIKit.Ink : d < day ? new Color(0.5f, 0.5f, 0.56f) : new Color(0.75f, 0.75f, 0.82f), TextAlignmentOptions.Center);
                tile.gameObject.AddComponent<CanvasGroup>().alpha = 0;
                tiles.Add((tile.rectTransform, d));
            }
            yield return CardRoutine(Loc.T(GameClock.WeekdayName(day)), sub, 0, false, () => Juice.Run(DayTiles(tiles, day)));
        }

        IEnumerator DayTiles(List<(RectTransform rt, int d)> tiles, int day)
        {
            foreach (var (rt, d) in tiles)
            {
                if (!rt) yield break;
                Juice.Fade(rt.GetComponent<CanvasGroup>(), 1, 0.15f);
                Juice.PopIn(rt, d == day ? 0.4f : 0.8f, d == day ? 0.45f : 0.2f);
                yield return new WaitForSecondsRealtime(0.06f);
            }
            yield return new WaitForSecondsRealtime(0.15f);
            foreach (var (rt, d) in tiles)
            {
                if (!rt || d >= day) continue;
                // done days get a red cross scribbled over them
                var x = UIKit.Text(rt, "X", "X", 0, -8, 120, 90, 96, new Color(0.85f, 0.2f, 0.2f, 0.9f), TextAlignmentOptions.Center);
                Juice.PopIn(x.transform, 2f, 0.18f);
                ui.Blip(0.7f, 0.3f, "tick");
                yield return new WaitForSecondsRealtime(0.08f);
            }
            var today = tiles.Find(t => t.d == day).rt;
            if (today) { Juice.Punch(today, 0.12f, 0.35f); ui.Sfx("pop", 0.5f); }
        }

        IEnumerator CardRoutine(string title, string sub, float holdSeconds, bool fadeOut, Action onShown)
        {
            var go = cardGroup.gameObject;
            go.transform.SetAsLastSibling();
            cardTitle.text = title;
            cardSub.text = sub ?? "";
            cardHint.enabled = holdSeconds <= 0f;
            cardHint.alpha = 0;
            if (go.activeSelf && cardGroup.alpha > 0.99f)
            {
                // already black: swap the text with a quick dip instead of fading the whole card
                cardTitle.alpha = cardSub.alpha = 0;
                yield return Juice.Tween(0.3f, k => cardTitle.alpha = cardSub.alpha = k);
            }
            else
            {
                go.SetActive(true);
                cardTitle.alpha = 1; cardSub.alpha = 0;
                yield return Fade(cardGroup, 0, 1, 0.35f);
            }
            if (!string.IsNullOrEmpty(title)) { Juice.SlideIn(cardTitle.rectTransform, new Vector2(0, 30), 0.45f, Ease.OutBackSoft); Juice.Punch(cardTitle.transform, 0.04f, 0.3f); }
            onShown?.Invoke();
            Juice.Run(Juice.Tween(0.4f, k => { if (cardSub) cardSub.alpha = k; }, Ease.OutQuad, 0.25f));
            cardClicked = false;
            float t = 0;
            while (holdSeconds > 0 ? t < holdSeconds : !(t > 0.35f && (cardClicked || KeyPressed())))
            {
                t += Time.unscaledDeltaTime;
                if (holdSeconds <= 0) cardHint.alpha = t < 1f ? 0 : 0.25f + 0.25f * Mathf.Sin((t - 1) * 3f);
                yield return null;
            }
            if (holdSeconds <= 0) ui.Sfx("tick", 0.4f);
            if (fadeOut) yield return HideCard();
        }

        /// <summary>Fades to an empty black card that stays up until the next card (which then only swaps its text) or HideCard.</summary>
        public IEnumerator FadeToBlack(float seconds)
        {
            cardTitle.text = cardSub.text = "";
            cardHint.enabled = false;
            UIKit.Clear(dayRow);
            var go = cardGroup.gameObject;
            go.transform.SetAsLastSibling();
            if (!go.activeSelf) { go.SetActive(true); cardGroup.alpha = 0; }
            yield return Fade(cardGroup, cardGroup.alpha, 1, seconds);
        }

        public IEnumerator HideCard()
        {
            if (!cardGroup.gameObject.activeSelf) yield break;
            yield return Fade(cardGroup, cardGroup.alpha, 0, 0.35f);
            cardGroup.gameObject.SetActive(false);
            UIKit.Clear(dayRow);
        }

        void ShowBlack()
        {
            cardTitle.text = cardSub.text = "";
            cardHint.enabled = false;
            UIKit.Clear(dayRow);
            cardGroup.gameObject.SetActive(true);
            cardGroup.alpha = 1;
            cardGroup.transform.SetAsLastSibling();
        }

        static bool KeyPressed()
        {
            var kb = Keyboard.current;
            return !Paused && !DevMenu.Blocking && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        }

        static bool ClickedOrKey()
        {
            if (KeyPressed()) return true;
            var m = Mouse.current;
            return !Paused && !DevMenu.Blocking && m != null && m.leftButton.wasPressedThisFrame;
        }

        static IEnumerator Fade(CanvasGroup g, float from, float to, float time)
        {
            for (float t = 0; t < time; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / time);
                yield return null;
            }
            g.alpha = to;
        }

        // ======================================================== drive cutscene
        // The jam's own drive animation, rebuilt from its frames (Assets/Art/过场动画/moving car.mp4 -> Resources/Gen/Drive/orig):
        // the pink car crosses a white screen right to left, puffing exhaust, while "MOVING..." is written in the corner.
        // The car now moves every frame instead of ten times a second; exhaust and handwriting keep their drawn frames.
        // All numbers below are in the clip's 400x300 pixels; the stage shows them 3.6x.
        const float DriveScale = 3.6f;
        const float CarW = 185, CarH = 96, CarTop = 120;          // car sprite and where it rides
        const float CarFrom = 262, CarSpeed = 162;               // left edge at the start; pixels per second (the clip: 16.2 a frame at 10 fps)
        const float DriveTime = 2.85f;                           // until the car is well off the left edge
        const float PuffEvery = 0.7f, PuffFirst = 0.4f, StageTime = 0.1f;
        // exhaust drawing k: offset from the car's rear when that puff left it, top, size
        static readonly Vector4[] PuffBoxes =
        {
            new(7, 156, 21, 43), new(-1, 135, 36, 83), new(-14, 129, 53, 95),
            new(-25, 111, 78, 135), new(-23, 93, 76, 170), new(-23, 93, 76, 170)
        };
        static readonly Vector4 TextBox = new(24, 30, 328, 58);
        static readonly Vector4[] DotBoxes = { new(304, 68, 10, 12), new(322, 70, 9, 8), new(339, 69, 10, 11) };

        static void PlaceArt(RectTransform rt, float x, float y, float w, float h) =>
            UIKit.Place(rt, Mathf.Round(x * DriveScale), Mathf.Round(y * DriveScale), w * DriveScale, h * DriveScale);

        void BuildDrive()
        {
            driveRoot = UIKit.Fill(transform, "Drive");
            driveGroup = driveRoot.gameObject.AddComponent<CanvasGroup>();
            UIKit.FullImg(driveRoot, "Paper", null, Color.white, raycast: true);
            const string dir = "Gen/Drive/orig/";
            puffStages = new Sprite[PuffBoxes.Length];
            for (int i = 0; i < puffStages.Length; i++) puffStages[i] = Resources.Load<Sprite>(dir + "puff_" + i);
            textStages = new Sprite[9];
            for (int i = 0; i < textStages.Length; i++) textStages[i] = Resources.Load<Sprite>(dir + "text_" + i);

            driveText = UIKit.Img(driveRoot, "Moving", null, 0, 0, 10, 10, Color.white);
            PlaceArt(driveText.rectTransform, TextBox.x, TextBox.y, TextBox.z, TextBox.w);
            driveDots = new Image[DotBoxes.Length];
            for (int i = 0; i < DotBoxes.Length; i++)
            {
                driveDots[i] = UIKit.Img(driveRoot, "Dot" + i, Resources.Load<Sprite>(dir + "dot_" + i), 0, 0, 10, 10, Color.white);
                PlaceArt(driveDots[i].rectTransform, DotBoxes[i].x, DotBoxes[i].y, DotBoxes[i].z, DotBoxes[i].w);
            }
            puffRoot = UIKit.Fill(driveRoot, "Puffs");
            var carSprite = Resources.Load<Sprite>(dir + "car");
            car = UIKit.Img(driveRoot, "Car", carSprite, 0, 0, 10, 10, carSprite ? Color.white : new Color(0, 0, 0, 0));
            PlaceArt(car.rectTransform, CarFrom, CarTop, CarW, CarH);

            // where to: small, in the handwriting's pale blue, under the road
            driveTo = UIKit.Text(driveRoot, "To", "", 0, 870, GameUIRoot.W, 60, 36, new Color(0.45f, 0.68f, 0.78f), TextAlignmentOptions.Center);
            driveRoot.gameObject.SetActive(false);
        }

        /// <summary>Car ride to an address. Ends on a black card; the caller hides it when the next scene is ready.</summary>
        public IEnumerator Drive(string destination)
        {
            if (!car.sprite)
            {
                ui.Sfx("whoosh");
                yield return Card(Loc.T("Driving..."), Loc.T(destination), 1.8f, fadeOut: false);
                yield break;
            }
            driveRoot.gameObject.SetActive(true);
            driveRoot.SetAsLastSibling();
            driveGroup.alpha = 0;
            driveText.enabled = false;
            foreach (var d in driveDots) d.enabled = false;
            UIKit.Clear(puffRoot);
            driveTo.text = string.IsNullOrEmpty(destination) ? "" : Loc.F("to {0}", Loc.T(destination));
            driveTo.alpha = 0;
            var carRt = car.rectTransform;
            PlaceArt(carRt, CarFrom, CarTop, CarW, CarH);
            ui.Sfx("door", 0.6f);
            ui.Sfx("engine", 0.8f);
            if (cardGroup.gameObject.activeSelf) StartCoroutine(HideCard());

            float t = 0, nextPuff = PuffFirst;
            int shownText = -1;
            while (t < DriveTime)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                driveGroup.alpha = Mathf.Clamp01(t / 0.25f);
                float carX = CarFrom - CarSpeed * t;
                // a bumpy road: now and then the body hops one pixel
                float hop = Mathf.Sin(t * 17f) > 0.75f ? -1 : 0;
                PlaceArt(carRt, carX, CarTop + hop, CarW, CarH);
                if (t >= nextPuff)
                {
                    Juice.Run(Puff(carX + CarW));
                    nextPuff += PuffEvery;
                }

                // "MOVING..." is written one stroke per frame, then the dots keep counting
                int stage = Mathf.FloorToInt((t - PuffFirst) / StageTime);
                if (stage >= 0 && stage != shownText && stage < textStages.Length - 1)
                {
                    shownText = stage;
                    driveText.enabled = true;
                    driveText.sprite = textStages[stage];
                    ui.Blip(1.5f + stage * 0.05f, 0.08f, "tick");
                }
                else if (stage >= textStages.Length - 1)
                {
                    driveText.sprite = textStages[textStages.Length - 2];     // MOVING, without the dots
                    int dots = Mathf.FloorToInt((t - PuffFirst - (textStages.Length - 1) * StageTime) / 0.22f) % 4;
                    for (int i = 0; i < driveDots.Length; i++) driveDots[i].enabled = i < dots;
                }
                driveTo.alpha = Mathf.Clamp01((t - 0.7f) / 0.4f);

                if (t > 0.5f && ClickedOrKey()) break;
                yield return null;
            }
            ui.Sfx("door", 0.5f);
            ShowBlack();
            cardGroup.alpha = 0;
            yield return Fade(cardGroup, 0, 1, 0.3f);
            driveRoot.gameObject.SetActive(false);
        }

        /// <summary>One puff of exhaust: left behind where the car's rear was, it billows through its drawings and fades.</summary>
        IEnumerator Puff(float rear)
        {
            var img = UIKit.Img(puffRoot, "Puff", null, 0, 0, 10, 10, Color.white);
            for (int k = 0; k < puffStages.Length; k++)
            {
                if (!img) yield break;
                var box = PuffBoxes[k];
                img.sprite = puffStages[k];
                img.enabled = puffStages[k];
                PlaceArt(img.rectTransform, rear + box.x, box.y, box.z, box.w);
                if (k == puffStages.Length - 1) img.color = new Color(1, 1, 1, 0.55f);    // the last drawing thins out
                yield return new WaitForSecondsRealtime(StageTime);
            }
            if (img) Destroy(img.gameObject);
        }

        // ======================================================== end-of-day receipt
        void BuildReceipt()
        {
            // shades are tuned for linear colour space: 0.85 black reads as roughly 40% brightness behind the modal
            var shade = UIKit.FullImg(transform, "Receipt", null, new Color(0, 0, 0, 0.85f), raycast: true);
            receiptRoot = shade.rectTransform;
            receiptGroup = shade.gameObject.AddComponent<CanvasGroup>();
            receiptRoot.gameObject.SetActive(false);
        }

        public class ReceiptLine
        {
            public string left, right;
            public Color color = UIKit.Ink;
            public bool rule;     // dashed separator
            public bool big;
        }

        /// <summary>Prints a till receipt line by line out of a slot, then stamps it. Waits for a click.</summary>
        public IEnumerator Receipt(string stamp, List<ReceiptLine> lines)
        {
            UIKit.Clear(receiptRoot);
            receiptRoot.gameObject.SetActive(true);
            receiptRoot.SetAsLastSibling();
            receiptGroup.alpha = 0;
            yield return Fade(receiptGroup, 0, 1, 0.25f);

            const float w = 600, x = (GameUIRoot.W - w) / 2, slotY = 930, lineH = 50;
            float height = 70;
            foreach (var l in lines) height += l.rule ? 30 : l.big ? 70 : lineH;
            height += 60;

            // the paper slides out of the slot as it prints; the window above the slot shows it
            var window = UIKit.Rect(receiptRoot, "Window", x - 40, 40, w + 80, slotY - 40);
            window.gameObject.AddComponent<RectMask2D>();
            receiptPaper = UIKit.Rect(window, "Paper", 40, slotY - 40, w, height);
            receiptPaper.gameObject.AddComponent<KeepPivot>();   // positioned by its top-left corner below; Rotate must not re-pivot it
            var paper = UIKit.Img(receiptPaper, "Bg", null, 0, 0, w, height, new Color(0.97f, 0.96f, 0.92f));
            if (GameArt.Skin(paper, "receipt")) paper.type = Image.Type.Tiled;   // the zigzag edge repeats every 12 px
            var slot = UIKit.Img(receiptRoot, "Slot", null, x - 50, slotY - 6, w + 100, 34, new Color(0.12f, 0.12f, 0.15f));
            UIKit.Img(slot.transform, "Lip", null, 30, 6, w + 40, 6, new Color(0, 0, 0, 0.9f));

            // write every line onto the paper now: the part still inside the printer is hidden by the window's
            // mask, so the feed below reveals them one by one, and a click to skip still leaves a complete receipt
            float y = 50, shown = 0;
            foreach (var l in lines)
            {
                float h = l.rule ? 30 : l.big ? 70 : lineH;
                if (l.rule) UIKit.Text(receiptPaper, "Rule", new string('-', 34), 36, y, w - 72, h, 30, new Color(0.4f, 0.38f, 0.35f), TextAlignmentOptions.Center);
                else
                {
                    float size = l.big ? 52 : 34;
                    if (!string.IsNullOrEmpty(l.left)) UIKit.Text(receiptPaper, "L", l.left, 40, y, w - 80, h, size, l.color, string.IsNullOrEmpty(l.right) ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft);
                    if (!string.IsNullOrEmpty(l.right)) UIKit.Text(receiptPaper, "R", l.right, 40, y, w - 80, h, size, l.color, TextAlignmentOptions.MidlineRight);
                }
                y += h;
            }
            // a click on ANY frame of the feed skips it (checking once per line dropped most clicks)
            bool skip = false;
            foreach (var l in lines)
            {
                float h = l.rule ? 30 : l.big ? 70 : lineH;
                // feed the paper up by this line, in two jerky steps like a thermal printer
                float target = shown + h;
                for (int step = 0; step < 2 && !skip; step++)
                {
                    float from = shown, to = Mathf.Lerp(shown, target, (step + 1) / 2f);
                    yield return Juice.Tween(0.05f, k =>
                    {
                        receiptPaper.anchoredPosition = new Vector2(40, -(slotY - 40) + Mathf.Lerp(from, to, k));
                        if (ClickedOrKey()) skip = true;
                    }, Ease.Linear);
                    shown = to;
                }
                if (skip) break;
                ui.Blip(l.rule ? 0.8f : 1.1f, 0.3f, "tick");
                for (float pause = 0; pause < 0.03f && !skip; pause += Time.unscaledDeltaTime)
                {
                    if (ClickedOrKey()) skip = true;
                    yield return null;
                }
                if (skip) break;
            }
            // finish feeding, tear off and centre the receipt on screen
            float end = height + 30;
            float fromY = shown;
            yield return Juice.Tween(0.25f, k => receiptPaper.anchoredPosition = new Vector2(40, -(slotY - 40) + Mathf.Lerp(fromY, end, k)), Ease.OutQuad);
            ui.Sfx("paper", 0.8f);
            float finalTop = Mathf.Max(60, (GameUIRoot.H - height) / 2 - 40);
            var moveFrom = receiptPaper.anchoredPosition;
            Juice.Rotate(receiptPaper, -1.5f, 0.4f);
            yield return Juice.Tween(0.4f, k => receiptPaper.anchoredPosition = Vector2.LerpUnclamped(moveFrom, new Vector2(40, -(finalTop - 40)), k), Ease.OutBackSoft);

            if (!string.IsNullOrEmpty(stamp))
            {
                // over the footer, so it never hides the action lines or the day's total
                var st = UIKit.Text(receiptPaper, "Stamp", stamp, 0, Mathf.Max(height * 0.42f, height - 175), w, 120, 84, new Color(0.8f, 0.15f, 0.15f, 0.85f), TextAlignmentOptions.Center);
                st.transform.localEulerAngles = new Vector3(0, 0, 12);
                Juice.PopIn(st.transform, 2.4f, 0.18f);
                yield return new WaitForSecondsRealtime(0.16f);
                ui.Sfx("stamp");
                ui.Shake(14, 0.3f);
            }
            var hint = UIKit.Text(receiptRoot, "Hint", "click to continue", 0, 1030, GameUIRoot.W, 40, 28, new Color(1, 1, 1, 0.5f), TextAlignmentOptions.Center);
            float t = 0;
            while (!(t > 0.4f && ClickedOrKey())) { t += Time.unscaledDeltaTime; hint.alpha = 0.3f + 0.3f * Mathf.Sin(t * 3); yield return null; }
            ui.Sfx("paper", 0.6f);
            var leaveFrom = receiptPaper.anchoredPosition;
            Juice.Run(Juice.Tween(0.3f, k => { if (receiptPaper) receiptPaper.anchoredPosition = leaveFrom + new Vector2(0, 1200 * k); }, Ease.InCubic));
            yield return Fade(receiptGroup, 1, 0, 0.3f);
            receiptRoot.gameObject.SetActive(false);
            UIKit.Clear(receiptRoot);
        }

        // ======================================================== new file folder
        void BuildFolder()
        {
            folderRoot = UIKit.Rect(transform, "NewFile", 450, 260, 540, 400);
            var bg = UIKit.Img(folderRoot, "Folder", null, 0, 0, 540, 400, new Color(0.88f, 0.74f, 0.47f));
            if (!GameArt.Skin(bg, "folder"))
            {
                UIKit.Img(folderRoot, "Tab", null, 24, -30, 180, 40, new Color(0.88f, 0.74f, 0.47f));
                var o = bg.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.35f, 0.25f, 0.12f, 1f); o.effectDistance = new Vector2(4, -4);
            }
            // laid out on the folder art (330x240 drawn at 540x400): the label window is about x 128..409, y 170..297;
            // the photo is clipped to the top edge, half above the folder
            var photoBack = UIKit.Img(folderRoot, "PhotoBack", null, 330, -78, 172, 140, Color.white);
            folderPhoto = UIKit.Img(photoBack.transform, "Photo", null, 8, 8, 156, 124, new Color(0.3f, 0.3f, 0.35f));
            folderPhoto.preserveAspect = true;
            photoBack.transform.localEulerAngles = new Vector3(0, 0, 6);
            var shadow = photoBack.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.35f); shadow.effectDistance = new Vector2(5, -5);
            UIKit.Img(folderRoot, "Clip", null, 404, -92, 16, 46, new Color(0.55f, 0.57f, 0.62f));
            UIKit.Text(folderRoot, "Label", "DEBTOR FILE", 140, 178, 258, 32, 24, new Color(0.45f, 0.35f, 0.2f), TextAlignmentOptions.Center);
            folderName = UIKit.Text(folderRoot, "Name", "", 140, 208, 258, 80, 56, UIKit.Ink, TextAlignmentOptions.Center);
            folderName.enableAutoSizing = true; folderName.fontSizeMin = 28; folderName.fontSizeMax = 56;
            folderStamp = UIKit.Text(folderRoot, "Stamp", "NEW FILE", 40, 300, 460, 90, 76, new Color(0.8f, 0.15f, 0.15f, 0.9f), TextAlignmentOptions.Center);
            Juice.Center(folderRoot);
            folderRoot.gameObject.SetActive(false);
        }

        /// <summary>A new debtor's folder lands on the desk, gets stamped and files itself away.</summary>
        public IEnumerator NewFile(string name, Sprite portrait)
        {
            folderRoot.gameObject.SetActive(true);
            folderRoot.SetAsLastSibling();
            folderName.text = name;
            folderPhoto.sprite = portrait;
            folderPhoto.color = portrait ? Color.white : new Color(0.3f, 0.3f, 0.35f);
            folderStamp.gameObject.SetActive(false);
            var home = new Vector2(450 + 270, -(260 + 200));
            folderRoot.anchoredPosition = home + new Vector2(900, 120);
            folderRoot.localEulerAngles = new Vector3(0, 0, 25);
            folderRoot.localScale = Vector3.one;
            ui.Sfx("whoosh", 0.5f);
            Juice.Move(folderRoot, home, 0.45f, Ease.OutBackSoft);
            Juice.Rotate(folderRoot, -4, 0.5f);
            yield return new WaitForSecondsRealtime(0.45f);
            ui.Sfx("paper");
            folderStamp.gameObject.SetActive(true);
            folderStamp.transform.localEulerAngles = new Vector3(0, 0, -10);
            Juice.PopIn(folderStamp.transform, 2.4f, 0.16f);
            yield return new WaitForSecondsRealtime(0.15f);
            ui.Sfx("stamp", 0.9f);
            ui.Sfx("unlock", 0.7f);
            ui.Shake(10, 0.25f);
            float t = 0;
            while (t < 1.4f && !(t > 0.3f && ClickedOrKey())) { t += Time.unscaledDeltaTime; yield return null; }
            // fly off towards the computer, where the file now is
            Juice.Move(folderRoot, new Vector2(720, -420), 0.4f, Ease.InCubic);
            Juice.Scale(folderRoot, 0.15f, 0.4f, Ease.InCubic);
            Juice.Rotate(folderRoot, 20, 0.4f, Ease.InCubic);
            yield return new WaitForSecondsRealtime(0.42f);
            ui.Sfx("pop", 0.5f);
            folderRoot.gameObject.SetActive(false);
            folderRoot.localScale = Vector3.one;
        }

        // ======================================================== toast
        void BuildToast()
        {
            toastBg = UIKit.Img(transform, "Toast", null, 270, 92, 900, 76, new Color(0.08f, 0.08f, 0.12f, 0.96f));
            toastRoot = toastBg.rectTransform;
            var to = toastBg.gameObject.AddComponent<Outline>();
            to.effectColor = new Color(1f, 0.83f, 0.35f, 0.7f); to.effectDistance = new Vector2(3, -3);
            toastGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.interactable = false;
            toastIcon = UIKit.Img(toastBg.transform, "Icon", null, 22, 16, 44, 44, Color.white);
            toastText = UIKit.Text(toastBg.transform, "Text", "", 80, 0, 790, 76, 36, Color.white, TextAlignmentOptions.MidlineLeft);
            toastBg.gameObject.SetActive(false);
        }

        public void Toast(string msg, float seconds = 2.6f) => Toast(msg, ToastKind.Info, seconds);

        public void Toast(string msg, ToastKind kind, float seconds = 2.6f)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(msg, kind, seconds));
        }

        IEnumerator ToastRoutine(string msg, ToastKind kind, float seconds)
        {
            toastRoot.gameObject.SetActive(true);
            toastRoot.SetAsLastSibling();
            var icon = GameArt.UI(kind == ToastKind.Error ? "icon_deadend" : kind == ToastKind.Good ? "icon_file" : "icon_message");
            toastIcon.sprite = icon;
            toastIcon.gameObject.SetActive(icon);
            float tx = icon ? 80 : 30;
            toastText.text = msg;
            toastText.color = kind == ToastKind.Error ? new Color(1f, 0.75f, 0.72f) : Color.white;
            var size = toastText.GetPreferredValues(msg, 860 - tx, 0);
            float h = Mathf.Max(76, size.y + 30);
            Juice.Kill(toastRoot);
            UIKit.Place(toastRoot, 270, 92, 900, h);
            UIKit.Place(toastText.rectTransform, tx, 0, 870 - tx, h);
            UIKit.Place(toastIcon.rectTransform, 22, (h - 44) / 2, 44, 44);
            toastBg.GetComponent<Outline>().effectColor = kind == ToastKind.Error ? new Color(1f, 0.35f, 0.3f, 0.9f) : kind == ToastKind.Good ? new Color(0.45f, 0.9f, 0.55f, 0.8f) : new Color(1f, 0.83f, 0.35f, 0.7f);
            toastGroup.alpha = 0;
            Juice.Fade(toastGroup, 1, 0.15f);
            Juice.SlideIn(toastRoot, new Vector2(0, 120), 0.35f, Ease.OutBackSoft);
            if (kind == ToastKind.Error) { ui.Sfx("error", 0.6f); yield return new WaitForSecondsRealtime(0.3f); Juice.Shake(toastRoot, 10, 0.3f); }
            else ui.Sfx(kind == ToastKind.Good ? "unlock" : "pop", 0.5f);
            yield return new WaitForSecondsRealtime(seconds);
            Juice.Fade(toastGroup, 0, 0.3f);
            Juice.Move(toastRoot, toastRoot.anchoredPosition + new Vector2(0, 60), 0.3f, Ease.InCubic);
            yield return new WaitForSecondsRealtime(0.32f);
            toastRoot.gameObject.SetActive(false);
            toastRoutine = null;
        }

        // ======================================================== confirm
        void BuildConfirm()
        {
            confirmShade = UIKit.FullImg(transform, "Confirm", null, new Color(0, 0, 0, 0.82f), raycast: true);
            confirmRoot = confirmShade.gameObject;
            var box = UIKit.Img(confirmShade.transform, "Box", null, 370, 350, 700, 350, UIKit.Panel);
            if (!GameArt.Skin(box, "panel_dark"))
            {
                var bo = box.gameObject.AddComponent<Outline>();
                bo.effectColor = new Color(1, 1, 1, 0.35f); bo.effectDistance = new Vector2(3, -3);
            }
            confirmBox = box.rectTransform;
            confirmText = UIKit.Text(box.transform, "Text", "", 40, 40, 620, 170, 40, Color.white, TextAlignmentOptions.Center);
            confirmYes = UIKit.Button(box.transform, "Yes", "Yes", 60, 240, 280, 70, () => CloseConfirm(true), 32);
            confirmNo = UIKit.Button(box.transform, "No", "No", 360, 240, 280, 70, () => CloseConfirm(false), 32);
            UIKit.Skin(confirmYes); UIKit.Skin(confirmNo);
            Juice.Center(confirmBox);
            confirmRoot.SetActive(false);
        }

        public void Confirm(string msg, string yes, string no, Action yesAction)
        {
            confirmText.text = msg;
            confirmYes.Label().text = yes;
            confirmNo.Label().text = no;
            onYes = yesAction;
            confirmRoot.transform.SetAsLastSibling();
            confirmRoot.SetActive(true);
            confirmShade.color = new Color(0, 0, 0, 0);
            Juice.Fade(confirmShade, 0.82f, 0.2f);
            Juice.PopIn(confirmBox, 0.75f, 0.3f);
            ui.Sfx("pop", 0.5f);
        }

        void CloseConfirm(bool yes)
        {
            Juice.Scale(confirmBox, 0.85f, 0.12f, Ease.InQuad);
            Juice.Fade(confirmShade, 0, 0.14f, 0, () => confirmRoot.SetActive(false));
            if (yes) onYes?.Invoke();
        }

        // ======================================================== ending
        void BuildEnding()
        {
            var end = UIKit.FullImg(transform, "Ending", null, new Color(0.02f, 0.02f, 0.04f, 1f), raycast: true);
            endingRoot = end.gameObject;
            endingArt = UIKit.FullImg(end.transform, "Art", null, new Color(1, 1, 1, 0));
            endingArt.preserveAspect = true;
            endingShade = UIKit.FullImg(end.transform, "Shade", GameArt.UI("vignette"), GameArt.UI("vignette") ? new Color(1, 1, 1, 0) : new Color(0, 0, 0, 0));
            var panel = UIKit.Img(end.transform, "Panel", null, 180, 200, 1080, 660, new Color(0.04f, 0.04f, 0.07f, 0.88f));
            endingPanel = panel.gameObject.AddComponent<CanvasGroup>();
            GameArt.Skin(panel, "panel_dark", new Color(1, 1, 1, 0.94f));
            endingTitle = UIKit.Text(end.transform, "Title", "", 0, 70, GameUIRoot.W, 120, 88, Color.white, TextAlignmentOptions.Center);
            endingBody = UIKit.Text(panel.transform, "Body", "", 50, 36, 980, 590, 34, new Color(0.88f, 0.88f, 0.92f));
            endingBody.lineSpacing = 6;
            endingButtons = UIKit.Rect(end.transform, "Buttons", 0, 900, GameUIRoot.W, 90);
            var replay = UIKit.Button(endingButtons, "Replay", "Play again", 360, 0, 340, 76, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex), 34);
            var quit = UIKit.Button(endingButtons, "Quit", "Quit", 740, 0, 340, 76, Quit, 34);
            UIKit.Skin(replay); UIKit.Skin(quit);
            endingRoot.SetActive(false);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ShowEnding(string title, string body, string endingNode = null)
        {
            endingTitle.text = title;
            endingBody.text = body;
            // size the panel to the summary and sit it on the buttons, so the ending picture shows above it
            float h = Mathf.Clamp(endingBody.GetPreferredValues(body, 980, 0).y + 76, 220, 660);
            UIKit.Place((RectTransform)endingBody.transform.parent, 180, 870 - h, 1080, h);
            UIKit.Place(endingBody.rectTransform, 50, 34, 980, h - 56);
            var art = GameArt.Scene(endingNode);
            endingArt.sprite = art;
            endingArt.color = art ? Color.white : new Color(0, 0, 0, 0);
            var sc = endingShade.color; sc.a = 0; endingShade.color = sc;
            endingPanel.alpha = 0;
            endingTitle.alpha = 0;
            endingButtons.gameObject.SetActive(false);
            endingRoot.transform.SetAsLastSibling();
            endingRoot.SetActive(true);
            StartCoroutine(EndingIn(art));
        }

        /// <summary>
        /// Comes straight out of the boss's last line (the talk ends on black): the picture alone first, at full
        /// brightness, with the title; then it dims a little and the week's summary slides up over it.
        /// </summary>
        IEnumerator EndingIn(Sprite art)
        {
            var cg = endingRoot.GetComponent<CanvasGroup>() ?? endingRoot.AddComponent<CanvasGroup>();
            cg.alpha = 0;
            if (art)
            {
                endingArt.transform.localScale = Vector3.one * 1.06f;
                Juice.Scale(endingArt.transform, 1f, 9f, Ease.OutCubic);
            }
            yield return Fade(cg, 0, 1, 1.0f);
            yield return new WaitForSecondsRealtime(0.4f);
            endingTitle.alpha = 1;
            Juice.PopIn(endingTitle.transform, 0.6f, 0.5f);
            ui.Sfx("stamp", 0.7f);
            // let the picture be seen; a click or a key moves on
            for (float t = 0; t < 2.6f && !ClickedOrKey(); t += Time.unscaledDeltaTime) yield return null;
            if (art) Juice.Fade(endingArt, 0.6f, 0.8f);
            Juice.Fade(endingShade, endingShade.sprite ? 0.8f : 0.35f, 0.8f);
            var panelRt = (RectTransform)endingPanel.transform;
            Juice.SlideIn(panelRt, new Vector2(0, 60), 0.5f, Ease.OutCubic);
            yield return Fade(endingPanel, 0, 1, 0.4f);
            endingBody.ForceMeshUpdate();
            int lines = endingBody.textInfo.lineCount;
            endingBody.maxVisibleLines = 0;
            for (int i = 1; i <= lines; i++)
            {
                endingBody.maxVisibleLines = i;
                ui.Blip(1.0f, 0.25f, "tick");
                yield return new WaitForSecondsRealtime(0.12f);
            }
            endingBody.maxVisibleLines = 99999;
            endingButtons.gameObject.SetActive(true);
            Juice.SlideIn(endingButtons, new Vector2(0, -140), 0.45f, Ease.OutBackSoft);
        }

        // ======================================================== pause
        void BuildPause()
        {
            var shade = UIKit.FullImg(transform, "Pause", null, new Color(0, 0, 0, 0.85f), raycast: true);
            pauseRoot = shade.gameObject;
            var panel = UIKit.Img(shade.transform, "Panel", null, 420, 210, 600, 640, UIKit.Panel);
            if (!GameArt.Skin(panel, "panel_dark"))
            {
                var o = panel.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1, 1, 1, 0.35f); o.effectDistance = new Vector2(3, -3);
            }
            pausePanel = panel.rectTransform;
            UIKit.Text(panel.transform, "Title", "PAUSED", 0, 30, 600, 90, 76, UIKit.Gold, TextAlignmentOptions.Center);
            var resume = UIKit.Button(panel.transform, "Resume", "Resume", 120, 140, 360, 72, () => SetPaused(false), 36);
            UIKit.Skin(resume);
            UIKit.Text(panel.transform, "MusicL", "Music", 60, 250, 200, 50, 34, Color.white, TextAlignmentOptions.MidlineLeft);
            musicSlider = MakeSlider(panel.transform, 230, 258, 310, v => ui.SetVolumes(v, ui.sfxVolume));
            UIKit.Text(panel.transform, "SfxL", "Sounds", 60, 330, 200, 50, 34, Color.white, TextAlignmentOptions.MidlineLeft);
            sfxSlider = MakeSlider(panel.transform, 230, 338, 310, v => { ui.SetVolumes(ui.musicVolume, v); ui.Sfx("tick", 0.6f); });
            var restart = UIKit.Button(panel.transform, "Restart", "Restart week", 120, 430, 360, 72, () =>
            {
                SetPaused(false);
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }, 34);
            UIKit.Skin(restart);
            var quit = UIKit.Button(panel.transform, "Quit", "Quit", 120, 520, 360, 72, Quit, 34);
            UIKit.Skin(quit);
            UIKit.Text(panel.transform, "Hint", "Esc to resume  -  hold Ctrl to fast-forward talk", 0, 650, 600, 40, 24, new Color(1, 1, 1, 0.5f), TextAlignmentOptions.Center);
            Juice.Center(pausePanel);
            pauseRoot.SetActive(false);
        }

        Slider MakeSlider(Transform parent, float x, float y, float w, Action<float> onChange)
        {
            var rt = UIKit.Rect(parent, "Slider", x, y, w, 36);
            var bg = UIKit.Img(rt, "Bg", null, 0, 10, w, 16, new Color(1, 1, 1, 0.15f));
            GameArt.Skin(bg, "bar_bg");
            var fillArea = UIKit.Rect(rt, "FillArea", 0, 10, w, 16);
            var fill = UIKit.Img(fillArea, "Fill", null, 0, 0, 10, 16, UIKit.Gold);
            GameArt.Skin(fill, "bar_fill");
            var handleArea = UIKit.Rect(rt, "HandleArea", 0, 0, w, 36);
            var handle = UIKit.Img(handleArea, "Handle", null, 0, 0, 28, 36, Color.white);
            GameArt.Skin(handle, "slider_knob");
            var s = rt.gameObject.AddComponent<Slider>();
            fill.rectTransform.anchorMin = new Vector2(0, 0); fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.pivot = new Vector2(0, 0.5f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            handle.rectTransform.anchorMin = new Vector2(0, 0); handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.sizeDelta = new Vector2(28, 0);
            handle.raycastTarget = true;
            bg.raycastTarget = true;
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1;
            s.onValueChanged.AddListener(v => onChange(v));
            handle.gameObject.AddComponent<Springy>().hover = 1.15f;
            return s;
        }

        public void TogglePause() => SetPaused(!Paused);

        public void SetPaused(bool on)
        {
            if (on == Paused) return;
            Paused = on;
            if (on)
            {
                musicSlider.SetValueWithoutNotify(ui.musicVolume);
                sfxSlider.SetValueWithoutNotify(ui.sfxVolume);
                pauseRoot.transform.SetAsLastSibling();
                pauseRoot.SetActive(true);
                Juice.PopIn(pausePanel, 0.8f, 0.3f);
                ui.Sfx("pop", 0.5f);
            }
            else
            {
                ui.Sfx("tick", 0.5f);
                pauseRoot.SetActive(false);
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !endingRoot.activeSelf && !DevMenu.Blocking && !SnakeGame.Blocking && !TitleView.Blocking)
            {
                if (confirmRoot.activeSelf) CloseConfirm(false);
                else TogglePause();
            }
        }

        void OnDestroy() => Paused = false;
    }

    /// <summary>Forwards a left click on this graphic.</summary>
    public class ClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public Action onClick;
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) onClick?.Invoke(); }
    }
}
