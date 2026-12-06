using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DebtJam.UI
{
    /// <summary>Easing curves, t in 0..1.</summary>
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutQuad(float t) => 1 - (1 - t) * (1 - t);
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float InCubic(float t) => t * t * t;
        public static float InQuad(float t) => t * t;
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1) / 2;
        public static float InOutCubic(float t) => t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }
        public static float OutBackSoft(float t)
        {
            const float c1 = 0.9f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }
        public static float OutElastic(float t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            const float c4 = 2 * Mathf.PI / 3;
            return Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - 0.75f) * c4) + 1;
        }
    }

    /// <summary>
    /// Small coroutine tween library. Every tween runs on unscaled time on one hidden host,
    /// and a new tween on the same object and channel replaces the running one, so calls never fight.
    /// </summary>
    public class Juice : MonoBehaviour
    {
        enum Ch { Scale, Alpha, Move, Shake, Text, Rotate, Color, Custom }

        static Juice host;
        readonly Dictionary<(int, Ch), Coroutine> running = new();
        readonly Dictionary<int, Vector2> shakeBase = new();

        static Juice Host
        {
            get
            {
                if (!host)
                {
                    var go = new GameObject("[Juice]");
                    go.hideFlags = HideFlags.HideInHierarchy;
                    host = go.AddComponent<Juice>();
                }
                return host;
            }
        }

        static void Start(Object target, Ch ch, IEnumerator routine)
        {
            if (!target) return;
            var h = Host;
            var key = (target.GetInstanceID(), ch);
            if (h.running.TryGetValue(key, out var old) && old != null) h.StopCoroutine(old);
            h.running[key] = h.StartCoroutine(h.Wrap(key, routine));
        }

        IEnumerator Wrap((int, Ch) key, IEnumerator routine)
        {
            yield return routine;
            running.Remove(key);
        }

        public static void Kill(Object target)
        {
            if (!target || !host) return;
            int id = target.GetInstanceID();
            foreach (Ch ch in Enum.GetValues(typeof(Ch)))
                if (host.running.TryGetValue((id, ch), out var c) && c != null) { host.StopCoroutine(c); host.running.Remove((id, ch)); }
            if (host.shakeBase.TryGetValue(id, out var p) && target is RectTransform rt) { rt.anchoredPosition = p; host.shakeBase.Remove(id); }
        }

        /// <summary>Runs any routine on the juice host (fire and forget).</summary>
        public static Coroutine Run(IEnumerator routine) => Host.StartCoroutine(routine);

        /// <summary>Calls step(eased t) every frame for the duration.</summary>
        public static IEnumerator Tween(float duration, Action<float> step, Func<float, float> ease = null, float delay = 0f)
        {
            ease ??= Ease.OutCubic;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            if (duration <= 0) { step(ease(1)); yield break; }
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                step(ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            step(ease(1));
        }

        // ---------------- pivots ----------------
        /// <summary>Moves the pivot to the centre without moving the rect, so scaling grows from the middle.</summary>
        public static void Center(RectTransform rt)
        {
            if (!rt || rt.pivot == new Vector2(0.5f, 0.5f) || rt.anchorMin != rt.anchorMax || rt.GetComponent<KeepPivot>()) return;
            var size = rt.rect.size;
            var d = new Vector2(0.5f, 0.5f) - rt.pivot;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += Vector2.Scale(d, size);
        }

        // ---------------- scale ----------------
        public static void Scale(Transform t, Vector3 to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (!t) return;
            if (t is RectTransform rt) Center(rt);
            Vector3 from = t.localScale;
            Start(t, Ch.Scale, Tween(duration, k => { if (t) t.localScale = Vector3.LerpUnclamped(from, to, k); }, ease ?? Ease.OutBack, delay));
        }

        public static void Scale(Transform t, float to, float duration, Func<float, float> ease = null, float delay = 0f) =>
            Scale(t, Vector3.one * to, duration, ease, delay);

        /// <summary>Pops from a scale back to 1 (appear animations).</summary>
        public static void PopIn(Transform t, float from = 0.6f, float duration = 0.32f, float delay = 0f)
        {
            if (!t) return;
            if (t is RectTransform rt) Center(rt);
            t.localScale = Vector3.one * from;
            Scale(t, Vector3.one, duration, Ease.OutBack, delay);
        }

        /// <summary>Quick squash-and-settle: grows by amount, wobbles back to 1.</summary>
        public static void Punch(Transform t, float amount = 0.1f, float duration = 0.3f)
        {
            if (!t) return;
            if (t is RectTransform rt) Center(rt);
            Start(t, Ch.Scale, Tween(duration, k =>
            {
                if (!t) return;
                float damp = 1 - k;
                float s = 1 + amount * Mathf.Sin(k * Mathf.PI * 3f) * damp;
                float sq = 1 - amount * 0.5f * Mathf.Sin(k * Mathf.PI * 3f) * damp;
                t.localScale = new Vector3(s, sq + (s - 1) * 0.3f, 1);
            }, Ease.Linear));
        }

        // ---------------- alpha ----------------
        public static void Fade(CanvasGroup g, float to, float duration, float delay = 0f, Action done = null)
        {
            if (!g) return;
            float from = g.alpha;
            Start(g, Ch.Alpha, Then(Tween(duration, k => { if (g) g.alpha = Mathf.LerpUnclamped(from, to, k); }, Ease.OutQuad, delay), done));
        }

        public static void Fade(Graphic gr, float to, float duration, float delay = 0f, Action done = null)
        {
            if (!gr) return;
            float from = gr.color.a;
            Start(gr, Ch.Alpha, Then(Tween(duration, k =>
            {
                if (!gr) return;
                var c = gr.color; c.a = Mathf.LerpUnclamped(from, to, k); gr.color = c;
            }, Ease.OutQuad, delay), done));
        }

        public static void Tint(Graphic gr, Color to, float duration, float delay = 0f)
        {
            if (!gr) return;
            Color from = gr.color;
            Start(gr, Ch.Color, Tween(duration, k => { if (gr) gr.color = Color.LerpUnclamped(from, to, k); }, Ease.OutQuad, delay));
        }

        /// <summary>Flashes a graphic to a colour and back.</summary>
        public static void Flash(Graphic gr, Color flash, float duration = 0.35f)
        {
            if (!gr) return;
            Color baseColor = gr.color;
            Start(gr, Ch.Color, Tween(duration, k => { if (gr) gr.color = Color.Lerp(flash, baseColor, k); }, Ease.OutQuad));
        }

        // ---------------- position ----------------
        public static void Move(RectTransform rt, Vector2 to, float duration, Func<float, float> ease = null, float delay = 0f, Action done = null)
        {
            if (!rt) return;
            Vector2 from = rt.anchoredPosition;
            Start(rt, Ch.Move, Then(Tween(duration, k => { if (rt) rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k); }, ease ?? Ease.OutCubic, delay), done));
        }

        /// <summary>Starts offset from where the rect is now and slides into place.</summary>
        public static void SlideIn(RectTransform rt, Vector2 offset, float duration = 0.35f, Func<float, float> ease = null, float delay = 0f)
        {
            if (!rt) return;
            Center(rt);   // re-pivot first: a later Punch/PopIn re-pivoting mid-slide would land it half its size off
            Vector2 home = rt.anchoredPosition;
            rt.anchoredPosition = home + offset;
            Move(rt, home, duration, ease ?? Ease.OutBackSoft, delay);
        }

        /// <summary>Shakes around the current position and comes back to it.</summary>
        public static void Shake(RectTransform rt, float amplitude = 14f, float duration = 0.35f)
        {
            if (!rt) return;
            Center(rt);
            var h = Host;
            int id = rt.GetInstanceID();
            if (!h.shakeBase.ContainsKey(id)) h.shakeBase[id] = rt.anchoredPosition;
            Vector2 home = h.shakeBase[id];
            float seed = UnityEngine.Random.value * 100f;
            Start(rt, Ch.Shake, Then(Tween(duration, k =>
            {
                if (!rt) return;
                float a = amplitude * (1 - k) * (1 - k);
                float x = (Mathf.PerlinNoise(seed, k * 18f) - 0.5f) * 2f * a;
                float y = (Mathf.PerlinNoise(seed + 7.3f, k * 18f) - 0.5f) * 2f * a;
                rt.anchoredPosition = home + new Vector2(Mathf.Round(x), Mathf.Round(y));
            }, Ease.Linear), () => { if (rt) rt.anchoredPosition = home; h.shakeBase.Remove(id); }));
        }

        public static void Rotate(Transform t, float toDegrees, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (!t) return;
            if (t is RectTransform rt) Center(rt);
            float from = t.localEulerAngles.z;
            if (from > 180) from -= 360;
            Start(t, Ch.Rotate, Tween(duration, k => { if (t) t.localEulerAngles = new Vector3(0, 0, Mathf.LerpUnclamped(from, toDegrees, k)); }, ease ?? Ease.OutBack, delay));
        }

        /// <summary>Gentle endless bob (for "next" arrows). Stops when the object is destroyed or Kill is called.</summary>
        public static void Bob(RectTransform rt, float pixels = 6f, float speed = 5f)
        {
            if (!rt) return;
            Vector2 home = rt.anchoredPosition;
            Start(rt, Ch.Move, BobRoutine(rt, home, pixels, speed));
        }

        static IEnumerator BobRoutine(RectTransform rt, Vector2 home, float pixels, float speed)
        {
            float t = 0;
            while (rt)
            {
                t += Time.unscaledDeltaTime;
                rt.anchoredPosition = home + new Vector2(0, -Mathf.Round(Mathf.Abs(Mathf.Sin(t * speed)) * pixels));
                yield return null;
            }
        }

        // ---------------- numbers ----------------
        /// <summary>Rolls a number shown in text from one value to another.</summary>
        public static void Count(TMP_Text text, int from, int to, float duration, Func<int, string> format, Action<int> onStep = null)
        {
            if (!text) return;
            int last = from;
            Start(text, Ch.Text, Tween(duration, k =>
            {
                if (!text) return;
                int v = Mathf.RoundToInt(Mathf.LerpUnclamped(from, to, k));
                text.text = format(v);
                if (v != last) { onStep?.Invoke(v); last = v; }
            }, Ease.OutCubic));
        }

        static IEnumerator Then(IEnumerator a, Action done)
        {
            yield return a;
            done?.Invoke();
        }
    }

    /// <summary>Marks a rect whose pivot was placed on purpose; Juice.Center leaves it alone.</summary>
    public class KeepPivot : MonoBehaviour { }

    /// <summary>
    /// Makes a button feel physical: grows a little under the pointer, squashes when pressed,
    /// springs back on release. Works with any Selectable, or alone.
    /// </summary>
    public class Springy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float hover = 1.04f, press = 0.94f;
        public bool tilt;          // small random tilt on hover (paper items)
        Selectable sel;
        bool over;

        void Awake() => sel = GetComponent<Selectable>();
        bool Live => !sel || sel.interactable;

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            if (!Live) return;
            Juice.Scale(transform, hover, 0.16f, Ease.OutBack);
            if (tilt) Juice.Rotate(transform, UnityEngine.Random.Range(-1.6f, 1.6f), 0.2f);
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            Juice.Scale(transform, 1f, 0.18f, Ease.OutCubic);
            if (tilt) Juice.Rotate(transform, 0, 0.2f);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!Live) return;
            Juice.Scale(transform, press, 0.06f, Ease.OutQuad);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!Live) return;
            Juice.Scale(transform, over ? hover : 1f, 0.22f, Ease.OutBack);
        }

        void OnDisable()
        {
            over = false;
            Juice.Kill(transform);
            transform.localScale = Vector3.one;
            if (tilt) transform.localEulerAngles = Vector3.zero;
        }
    }
}
