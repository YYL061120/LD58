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
        TextMeshProUGUI hint;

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

            hint = UIKit.Text(transform, "Hint", "click START or press Enter", 0, 800, GameUIRoot.W, 50, 30, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.Center);
            UIKit.Text(transform, "Credit", "Ludum Dare 58 - remake build", 0, 1030, GameUIRoot.W - 24, 40, 24, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.MidlineRight);
            flash = UIKit.FullImg(transform, "Flash", null, new Color(1, 1, 1, 0));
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
            if (kb != null && !DevMenu.Blocking && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Begin();
        }

        void Begin()
        {
            if (started) return;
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
