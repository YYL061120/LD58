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

        static bool HasLetters(string s)
        {
            foreach (char c in s) if (char.IsLetter(c)) return true;
            return false;
        }

        public static void Style(TextMeshProUGUI t, string text, float size, Color color, TextAlignmentOptions align)
        {
            if (Font) t.font = Font;
            // fixed labels follow the language; text that code fills in later redraws itself
            // (the dev menu is a tool for the team and stays English)
            if (!string.IsNullOrEmpty(text) && HasLetters(text) && !t.GetComponentInParent<DevMenu>(true)) LocText.Bind(t, text);
            else t.text = text;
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
            if (!paper) rt.gameObject.AddComponent<Springy>();
            Juice.Center(rt);   // scale feedback grows from the middle
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>
        /// Swaps a flat button for the pixel button sprites (btn_normal / btn_hover / btn_pressed / btn_disabled)
        /// when they exist. Keeps the flat look otherwise.
        /// </summary>
        public static Button Skin(Button b, string prefix = "btn")
        {
            var normal = GameArt.UI(prefix + "_normal");
            if (!b || !normal) return b;
            var img = (Image)b.targetGraphic;
            img.sprite = normal;
            img.type = normal.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = Color.white;
            // the colour-tint transition already started fading the renderer dark on enable; CrossFadeColor stops that
            // tween and sets white at once (a plain SetColor gets overwritten by the running fade on the next frame)
            img.CrossFadeColor(Color.white, 0f, true, true);
            img.canvasRenderer.SetColor(Color.white);
            var outline = b.GetComponent<Outline>();
            if (outline) UnityEngine.Object.Destroy(outline);
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState
            {
                highlightedSprite = GameArt.UI(prefix + "_hover") ?? normal,
                pressedSprite = GameArt.UI(prefix + "_pressed") ?? normal,
                selectedSprite = normal,
                disabledSprite = GameArt.UI(prefix + "_disabled") ?? normal
            };
            var fx = b.GetComponent<ButtonFeedback>();
            if (fx && fx.label) { fx.labelColor = SkinLabel; fx.label.color = b.interactable ? SkinLabel : new Color(SkinLabel.r, SkinLabel.g, SkinLabel.b, 0.4f); }
            return b;
        }

        /// <summary>Puts a small icon (icon_call, icon_sms, icon_visit...) at the left of a button and moves the label over.</summary>
        public static Button Icon(Button b, string key, float size = 46)
        {
            var s = GameArt.UI(key);
            if (!b || !s) return b;
            var rt = (RectTransform)b.transform;
            var sz = rt.sizeDelta;
            var img = Img(rt, "Icon", s, 18, (sz.y - size) / 2, size, size);
            img.preserveAspect = true;
            var label = b.Label();
            if (label) Place(label.rectTransform, size + 28, 0, sz.x - size - 44, sz.y);
            return b;
        }

        /// <summary>Label colour on the pixel button sprites.</summary>
        public static Color SkinLabel = new(0.13f, 0.12f, 0.2f);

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

        /// <summary>
        /// A full-frame rect with its pivot on (cx, cy) in stage pixels: a full-frame overlay put inside it scales and
        /// swings around the middle of the thing it draws.
        /// </summary>
        public static RectTransform Pivot(Transform parent, string name, float cx, float cy)
        {
            var rt = Rect(parent, name, 0, 0, GameUIRoot.W, GameUIRoot.H);
            rt.pivot = new Vector2(cx / GameUIRoot.W, 1 - cy / GameUIRoot.H);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.gameObject.AddComponent<KeepPivot>();
            return rt;
        }

        /// <summary>
        /// A hotspot whose full-frame hover art springs up around (cx, cy) like the title's START button:
        /// grows with a bounce under the pointer, squashes on press, shrinks and fades when the pointer leaves.
        /// Returns the hotspot; its hover root also holds anything added later with AddToHover.
        /// </summary>
        public static Hotspot PopHotspot(Transform parent, string name, float x, float y, float w, float h,
                                         Sprite art, float cx, float cy, Action onClick, float scale = 1.05f)
        {
            var root = Fill(parent, name + "Hover");
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var pop = Pivot(root, "Pop", cx, cy);
            FullImg(pop, "Art", art, art ? Color.white : new Color(1, 1, 1, 0));
            var hs = Hotspot(parent, "Hot_" + name, x, y, w, h, root.gameObject, onClick);
            hs.pop = pop;
            hs.popScale = scale;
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

    public class Hotspot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
    {
        public GameObject hover;
        public Action onClick;
        public bool interactable = true;

        // optional springy hover (see UIKit.PopHotspot)
        public RectTransform pop;              // scaled around its pivot while hovered
        public float popScale = 1.05f;
        public float popSwing;                 // degrees of swing when the pointer arrives (keys on a hook)
        public Transform[] followers;          // always-visible things that grow along with pop (the monitor's sticky note)
        public GameObject select;              // shown while hovered: the blue box behind a desktop icon
        public bool keepSelect;                // keep the box after the pointer leaves (that app is open)
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!interactable) return;
            Over = true;
            if (hover) hover.SetActive(true);
            if (select && !select.activeSelf) { select.SetActive(true); Juice.PopIn(select.transform, 0.9f, 0.2f); }
            if (pop)
            {
                var g = hover ? hover.GetComponent<CanvasGroup>() : null;
                if (g) { Juice.Kill(g); g.alpha = 1; }
                pop.localScale = Vector3.one * 0.97f;
                Juice.Scale(pop, popScale, 0.3f, Ease.OutBack);
                if (popSwing != 0)
                {
                    pop.localEulerAngles = new Vector3(0, 0, popSwing);
                    Juice.Rotate(pop, 0, 0.8f, Ease.OutElastic);
                }
            }
            Follow(popScale, 0.3f, Ease.OutBack);
            UIKit.OnHoverSound?.Invoke();
        }

        public void OnPointerExit(PointerEventData e)
        {
            Over = false;
            if (select) select.SetActive(keepSelect);
            Follow(1f, 0.18f, Ease.OutCubic);
            var g = pop && hover ? hover.GetComponent<CanvasGroup>() : null;
            if (!g || !isActiveAndEnabled) { HideNow(); return; }
            Juice.Scale(pop, 1f, 0.18f, Ease.OutCubic);
            Juice.Fade(g, 0, 0.18f, 0, () => { if (!Over) HideNow(); });
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!interactable || !Over || !pop || e.button != PointerEventData.InputButton.Left) return;
            Juice.Scale(pop, popScale * 0.95f, 0.06f, Ease.OutQuad);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!pop || !Over) return;
            Juice.Scale(pop, popScale, 0.22f, Ease.OutBack);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!interactable || e.button != PointerEventData.InputButton.Left) return;
            Over = false;
            HideNow();
            Follow(1f, 0.12f, Ease.OutCubic);
            UIKit.OnClickSound?.Invoke();
            onClick?.Invoke();
        }

        void Follow(float to, float duration, Func<float, float> ease)
        {
            if (followers == null) return;
            foreach (var f in followers) if (f) Juice.Scale(f, to, duration, ease);
        }

        void HideNow()
        {
            if (hover) hover.SetActive(false);
            if (select) select.SetActive(keepSelect);
            if (pop) { Juice.Kill(pop); pop.localScale = Vector3.one; pop.localEulerAngles = Vector3.zero; }
        }

        void OnDisable()
        {
            Over = false;
            HideNow();
            if (followers != null) foreach (var f in followers) if (f) { Juice.Kill(f); f.localScale = Vector3.one; }
        }
    }
}
