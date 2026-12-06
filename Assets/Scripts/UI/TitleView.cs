using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>Title screen: the logo floats in, the start button breathes, a click flashes into the game.</summary>
    public class TitleView : MonoBehaviour
    {
        GameUIRoot ui;
        Action onStart;
        bool started;
        RectTransform logo, button;
        Image buttonGlow, flash;
        TextMeshProUGUI hint, lang;
        RectTransform credits, creditsPanel;
        bool CreditsOpen => credits && credits.gameObject.activeSelf;
        static bool creditsShown;
        static int creditsClosedFrame = -10;
        /// <summary>The credits are open, or closed this frame: Esc belongs to them, not to the pause menu.</summary>
        public static bool Blocking => creditsShown || Time.frameCount - creditsClosedFrame <= 1;

        public void Build(GameUIRoot root)
        {
            ui = root;
            var a = ui.art;
            UIKit.FullImg(transform, "Bg", a.titleBg, a.titleBg ? Color.white : new Color(0.1f, 0.1f, 0.14f));

            // the logo and button art are full-frame overlays; wrap each in a rect centred on its drawing
            // so it can float and scale around its own middle (logo 90..1299 x 86..511, button 285..1141 x 588..775)
            logo = UIKit.Rect(transform, "LogoRoot", 0, 0, GameUIRoot.W, GameUIRoot.H);
            logo.pivot = new Vector2(694.5f / GameUIRoot.W, 1 - 298.5f / GameUIRoot.H);
            logo.anchoredPosition = new Vector2(694.5f, -298.5f);
            logo.gameObject.AddComponent<KeepPivot>();
            if (a.titleLogo) UIKit.FullImg(logo, "Logo", a.titleLogo, Color.white);
            else UIKit.Text(logo, "Logo", "DEBTLINE", 0, 200, GameUIRoot.W, 200, 140, Color.white, TextAlignmentOptions.Center);

            button = UIKit.Rect(transform, "ButtonRoot", 0, 0, GameUIRoot.W, GameUIRoot.H);
            button.pivot = new Vector2(713f / GameUIRoot.W, 1 - 681.5f / GameUIRoot.H);
            button.anchoredPosition = new Vector2(713f, -681.5f);
            button.gameObject.AddComponent<KeepPivot>();
            if (a.titleButton) UIKit.FullImg(button, "Button", a.titleButton, Color.white);
            buttonGlow = UIKit.FullImg(button, "ButtonGlow", a.titleButton, a.titleButton ? new Color(1f, 0.95f, 0.6f, 0f) : new Color(1, 1, 1, 0.1f));
            if (!a.titleButton) UIKit.Text(button, "Start", "START", 285, 588, 855, 186, 90, Color.white, TextAlignmentOptions.Center);
            var hover = UIKit.FullImg(button, "ButtonHover", a.titleButton, a.titleButton ? new Color(1f, 0.95f, 0.6f, 0.55f) : new Color(1, 1, 1, 0.15f));
            var hot = UIKit.Hotspot(transform, "Hot_Start", 285, 588, 855, 186, hover.gameObject, Begin);
            hot.gameObject.AddComponent<HoverScale>().target = button;

            hint = UIKit.Text(transform, "Hint", "click START or press Enter", 0, 790, GameUIRoot.W, 50, 30, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.Center);
            // a smaller button under START
            var cb = UIKit.Skin(UIKit.Button(transform, "Credits", "CREDITS", (GameUIRoot.W - 240) / 2, 858, 240, 60, OpenCredits, 30));
            cb.gameObject.AddComponent<HoverScale>().target = (RectTransform)cb.transform;
            UIKit.Text(transform, "Credit", "Ludum Dare 58 - remake build", 0, 1030, GameUIRoot.W - 24, 40, 24, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.MidlineRight);
            // the language switch; in the game it is the "ENG" in the computer's taskbar
            var langBtn = UIKit.Button(transform, "Lang", "", 20, 1018, 220, 52, () => { Loc.SetZh(!Loc.Zh); ui.Sfx("click", 0.7f); ShowLanguage(); }, 28);
            lang = langBtn.Label();
            ShowLanguage();
            BuildCredits();
            flash = UIKit.FullImg(transform, "Flash", null, new Color(1, 1, 1, 0));
        }

        void ShowLanguage() =>
            lang.text = Loc.Zh ? "<color=#8a8a95>ENG</color>  /  <color=#ffd35a>中文</color>" : "<color=#ffd35a>ENG</color>  /  <color=#8a8a95>中文</color>";

        // ---------------- credits ----------------
        void BuildCredits()
        {
            credits = UIKit.Fill(transform, "CreditsRoot");
            var shade = UIKit.FullImg(credits, "Shade", null, new Color(0, 0, 0, 0.78f), raycast: true);
            shade.gameObject.AddComponent<ClickRelay>().onClick = CloseCredits;
            const float w = 900, h = 800;
            creditsPanel = UIKit.Rect(credits, "Panel", (GameUIRoot.W - w) / 2, 120, w, h);
            var bg = UIKit.Img(creditsPanel, "Bg", null, 0, 0, w, h, UIKit.Panel, raycast: true);
            GameArt.Skin(bg, "panel_dark");
            Juice.Center(creditsPanel);

            var gold = UIKit.Gold;
            var dim = new Color(0.62f, 0.62f, 0.7f);
            UIKit.Text(creditsPanel, "Title", "CREDITS", 0, 40, w, 90, 76, gold, TextAlignmentOptions.Center);
            UIKit.Text(creditsPanel, "Sub", "DEBTLINE  -  a Ludum Dare 58 game, remade", 0, 130, w, 44, 28, dim, TextAlignmentOptions.Center);
            float y = 196;
            Role("GAME DESIGN", "the four of us");
            Role("ART", "two artists");
            Role("PROGRAMMING", "two programmers");
            UIKit.Img(creditsPanel, "Rule", null, 80, y + 6, w - 160, 3, new Color(1, 1, 1, 0.15f));
            UIKit.Text(creditsPanel, "AI", "Art and programming were both made with AI assistance.", 60, y + 24, w - 120, 56, 28, dim, TextAlignmentOptions.Center);
            UIKit.Text(creditsPanel, "Dev", "Developer mode: in the game, press F1 (or the ` key) to jump to any scene or conversation.", 60, y + 90, w - 120, 84, 26, new Color(0.5f, 0.75f, 0.85f), TextAlignmentOptions.Center);
            UIKit.Skin(UIKit.Button(creditsPanel, "Back", "BACK", (w - 220) / 2, h - 92, 220, 60, CloseCredits, 30));
            credits.gameObject.SetActive(false);

            void Role(string role, string who)
            {
                UIKit.Text(creditsPanel, "Role", role, 0, y, w, 40, 30, dim, TextAlignmentOptions.Center);
                UIKit.Text(creditsPanel, "Who", who, 0, y + 38, w, 56, 44, Color.white, TextAlignmentOptions.Center);
                y += 108;
            }
        }

        void OpenCredits()
        {
            if (started || CreditsOpen) return;
            ui.Sfx("paper", 0.6f);
            credits.gameObject.SetActive(true);
            creditsShown = true;
            creditsPanel.localScale = Vector3.one * 0.85f;
            Juice.Scale(creditsPanel, 1f, 0.3f, Ease.OutBack);
        }

        void CloseCredits()
        {
            if (!CreditsOpen) return;
            ui.Sfx("click", 0.6f);
            credits.gameObject.SetActive(false);
            creditsShown = false;
            creditsClosedFrame = Time.frameCount;
        }

        public void Show(Action start)
        {
            onStart = start;
            started = false;
            gameObject.SetActive(true);
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            logo.localScale = Vector3.one * 0.8f;
            logo.localEulerAngles = new Vector3(0, 0, -3);
            Juice.Scale(logo, 1f, 0.7f, Ease.OutElastic);
            Juice.Rotate(logo, 0, 0.6f, Ease.OutBack);
            button.localScale = Vector3.zero;
            Juice.Scale(button, 1f, 0.45f, Ease.OutBack, 0.35f);
            hint.alpha = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            ui.Sfx("pop", 0.5f);
        }

        void Update()
        {
            if (started) return;
            float t = Time.unscaledTime;
            // the logo floats; the button breathes
            logo.anchoredPosition = new Vector2(694.5f, -298.5f + Mathf.Round(Mathf.Sin(t * 1.6f) * 6f));
            buttonGlow.color = new Color(1f, 0.95f, 0.6f, 0.12f + 0.12f * Mathf.Sin(t * 3f));
            hint.alpha = Mathf.Min(1, hint.alpha + Time.unscaledDeltaTime) * (0.45f + 0.25f * Mathf.Sin(t * 2.4f));
            var kb = Keyboard.current;
            if (CreditsOpen)
            {
                if (kb != null && !DevMenu.Blocking && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) CloseCredits();
                return;
            }
            if (kb != null && !DevMenu.Blocking && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Begin();
        }

        void Begin()
        {
            if (started || CreditsOpen) return;
            started = true;
            StartCoroutine(BeginRoutine());
        }

        IEnumerator BeginRoutine()
        {
            ui.Sfx("select", 0.8f);
            ui.Sfx("whoosh", 0.5f);
            Juice.Punch(button, 0.12f, 0.3f);
            flash.color = new Color(1, 1, 1, 0.6f);
            Juice.Fade(flash, 0, 0.4f);
            yield return new WaitForSecondsRealtime(0.25f);
            Juice.Scale(logo, 1.15f, 0.5f, Ease.InCubic);
            onStart?.Invoke();
        }
    }

    /// <summary>Scales another rect a little while the pointer is over this one (the title's full-frame button).</summary>
    public class HoverScale : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public RectTransform target;
        public float scale = 1.05f;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => Juice.Scale(target, scale, 0.18f, Ease.OutBack);
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Juice.Scale(target, 1f, 0.2f, Ease.OutCubic);
    }
}
