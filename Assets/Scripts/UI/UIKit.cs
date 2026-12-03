using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>
    /// Small helpers for building uGUI in code. All positions are in "art pixels":
    /// x/y measured from the parent's top-left corner, y going down, matching the 1440x1080 artwork.
    /// </summary>
    public static class UIKit
    {
        public static TMP_FontAsset Font;
        public static Action OnClickSound, OnHoverSound;

        public static readonly Color Ink = new(0.13f, 0.12f, 0.2f);
        public static readonly Color PenBlue = new(0.12f, 0.2f, 0.55f);
        public static readonly Color Panel = new(0.05f, 0.05f, 0.08f, 0.97f);   // linear blending makes lower alpha look grey
        public static readonly Color Gold = new(1f, 0.83f, 0.35f);
        public static readonly Color Muted = new(0.55f, 0.55f, 0.6f);
        public static readonly Color Bad = new(0.78f, 0.16f, 0.16f);
        public static readonly Color Good = new(0.2f, 0.6f, 0.28f);

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Place(rt, x, y, w, h);
            return rt;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite s, float x, float y, float w, float h, Color? color = null, bool raycast = false)
        {
            var img = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            Setup(img, s, color, raycast);
            return img;
        }

        public static Image FullImg(Transform parent, string name, Sprite s, Color? color = null, bool raycast = false)
        {
            var img = Fill(parent, name).gameObject.AddComponent<Image>();
            Setup(img, s, color, raycast);
            return img;
        }

        static void Setup(Image img, Sprite s, Color? color, bool raycast)
        {
            img.sprite = s;
            img.color = color ?? (s ? Color.white : new Color(0, 0, 0, 0));
            img.raycastTarget = raycast;
            img.preserveAspect = false;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float x, float y, float w, float h,
                                           float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = Rect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            Style(t, text, size, color, align);
            return t;
        }

        public static void Style(TextMeshProUGUI t, string text, float size, Color color, TextAlignmentOptions align)
        {
            if (Font) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
        }

        /// <summary>A flat button with a label. Dark panel style by default; pass paper=true for ink-on-paper.</summary>
        public static Button Button(Transform parent, string name, string label, float x, float y, float w, float h,
                                    Action onClick, float size = 30, bool paper = false)
        {
            var rt = Rect(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            var cb = b.colors;
            if (paper)
            {
                cb.normalColor = new Color(1, 1, 1, 0);
                cb.highlightedColor = new Color(0.2f, 0.3f, 0.8f, 0.14f);
                cb.pressedColor = new Color(0.2f, 0.3f, 0.8f, 0.28f);
                cb.selectedColor = cb.normalColor;
                cb.disabledColor = new Color(1, 1, 1, 0);
            }
            else
            {
                cb.normalColor = new Color(0.14f, 0.14f, 0.2f, 0.95f);
                cb.highlightedColor = new Color(0.27f, 0.27f, 0.4f, 1f);
                cb.pressedColor = new Color(0.4f, 0.36f, 0.18f, 1f);
                cb.selectedColor = cb.normalColor;
                cb.disabledColor = new Color(0.16f, 0.16f, 0.18f, 0.6f);
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1, 1, 1, 0.25f);
                o.effectDistance = new Vector2(2, -2);
            }
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            b.targetGraphic = img;

            var t = Text(rt, "Label", label, 10, 0, w - 20, h, size, paper ? Ink : Color.white, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Truncate;   // the pixel font has no ellipsis glyph
            var fx = rt.gameObject.AddComponent<ButtonFeedback>();
            fx.label = t;
            fx.labelColor = t.color;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static TextMeshProUGUI Label(this Button b) => b.GetComponent<ButtonFeedback>().label;

        public static void SetEnabled(this Button b, bool on)
        {
            b.interactable = on;
            var fx = b.GetComponent<ButtonFeedback>();
            if (fx && fx.label) fx.label.color = on ? fx.labelColor : new Color(fx.labelColor.r, fx.labelColor.g, fx.labelColor.b, 0.4f);
        }

        /// <summary>Invisible clickable area that turns a full-frame hover sprite on while the pointer is over it.</summary>
        public static Hotspot Hotspot(Transform parent, string name, float x, float y, float w, float h, GameObject hover, Action onClick)
        {
            var img = Img(parent, name, null, x, y, w, h, new Color(0, 0, 0, 0), raycast: true);
            var hs = img.gameObject.AddComponent<Hotspot>();
            hs.hover = hover;
            hs.onClick = onClick;
            if (hover) hover.SetActive(false);
            return hs;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    public class ButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public TextMeshProUGUI label;
        public Color labelColor;
        Button button;
        void Awake() => button = GetComponent<Button>();
        public void OnPointerEnter(PointerEventData e) { if (button && button.interactable) UIKit.OnHoverSound?.Invoke(); }
        public void OnPointerClick(PointerEventData e) { if (button && button.interactable) UIKit.OnClickSound?.Invoke(); }
    }

    public class Hotspot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public GameObject hover;
        public Action onClick;
        public bool interactable = true;

        public void OnPointerEnter(PointerEventData e)
        {
            if (!interactable) return;
            if (hover) hover.SetActive(true);
            UIKit.OnHoverSound?.Invoke();
        }

        public void OnPointerExit(PointerEventData e) { if (hover) hover.SetActive(false); }

        public void OnPointerClick(PointerEventData e)
        {
            if (!interactable || e.button != PointerEventData.InputButton.Left) return;
            if (hover) hover.SetActive(false);
            UIKit.OnClickSound?.Invoke();
            onClick?.Invoke();
        }

        void OnDisable() { if (hover) hover.SetActive(false); }
    }
}
