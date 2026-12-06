using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>Top strip: weekday, the day's hours as pips, the clock, money against the target, clock-out button.</summary>
    public class HudView : MonoBehaviour
    {
        const float BarH = 76, MoneyX = 660, MoneyW = 520;
        GameUIRoot ui;
        TextMeshProUGUI day, daySub, clock, money;
        Image[] pips;
        Image barFill;
        RectTransform moneyRoot;
        Button clockOut;
        Image clockOutGlow;
        Coroutine pulse;
        int shownMoney = -1, shownMinutesLeft = -1, shownDay = -1, shownTarget = -1;

        /// <summary>What the clock-out button means right now. The day never ends by itself: when there is nothing
        /// left to do, the button asks for attention and the player ends the day when they are ready.</summary>
        public enum ClockOutMode { Normal, OutOfHours, Report }
        public ClockOutMode Mode { get; private set; }

        public void Build(GameUIRoot root, GameFlow flow)
        {
            ui = root;
            var bar = UIKit.Img(transform, "Bar", null, 0, 0, GameUIRoot.W, BarH, new Color(0.04f, 0.04f, 0.07f, 0.96f), raycast: true);
            GameArt.Skin(bar, "panel_dark");
            day = UIKit.Text(transform, "Day", "", 26, 8, 100, 60, 46, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            daySub = UIKit.Text(transform, "DaySub", "", 122, 10, 110, 60, 26, new Color(0.6f, 0.6f, 0.68f), TextAlignmentOptions.MidlineLeft);

            int n = GameClock.I ? GameClock.I.hoursPerDay : 6;
            pips = new Image[n];
            for (int i = 0; i < n; i++)
            {
                pips[i] = UIKit.Img(transform, "Pip" + i, null, 240 + i * 42, 20, 36, 36, UIKit.Gold);
                Juice.Center(pips[i].rectTransform);
            }
            clock = UIKit.Text(transform, "Clock", "", 240 + n * 42 + 10, 8, 130, 60, 44, Color.white, TextAlignmentOptions.MidlineLeft);

            moneyRoot = UIKit.Rect(transform, "Money", MoneyX, 0, MoneyW, BarH);
            money = UIKit.Text(moneyRoot, "Text", "", 0, 6, MoneyW, 40, 38, Color.white, TextAlignmentOptions.MidlineLeft);
            var bg = UIKit.Img(moneyRoot, "BarBg", null, 0, 48, MoneyW, 18, new Color(1, 1, 1, 0.15f));
            GameArt.Skin(bg, "bar_bg");
            barFill = UIKit.Img(moneyRoot, "BarFill", null, 0, 48, 0, 18, new Color(0.35f, 0.75f, 0.4f));
            GameArt.Skin(barFill, "bar_fill");
            Juice.Center(moneyRoot);

            clockOutGlow = UIKit.Img(transform, "ClockOutGlow", null, 1212, 4, 216, 68, new Color(1f, 0.83f, 0.35f, 0f));
            clockOut = UIKit.Button(transform, "ClockOut", "CLOCK OUT", 1222, 12, 196, 52, flow.AskClockOut, 32);
            UIKit.Skin(clockOut);

            if (GameClock.I) GameClock.I.OnTimeChanged += Refresh;
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged += Refresh;
            if (CaseManager.I) CaseManager.I.OnCasesChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (GameClock.I) GameClock.I.OnTimeChanged -= Refresh;
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged -= Refresh;
            if (CaseManager.I) CaseManager.I.OnCasesChanged -= Refresh;
        }

        void OnEnable()
        {
            if (clockOut && Mode != ClockOutMode.Normal && pulse == null) pulse = StartCoroutine(Pulse());
        }

        void OnDisable() => pulse = null;

        void UpdateClockOut()
        {
            var c = GameClock.I; var cm = CaseManager.I;
            var mode = cm && cm.AllResolved ? ClockOutMode.Report
                     : c && c.minutesLeftToday < 60 ? ClockOutMode.OutOfHours
                     : ClockOutMode.Normal;
            if (mode == Mode) return;
            Mode = mode;
            clockOut.Label().text = Loc.T(mode == ClockOutMode.Report ? "REPORT" : "CLOCK OUT");
            if (pulse != null) { StopCoroutine(pulse); pulse = null; }
            clockOutGlow.color = new Color(1f, 0.83f, 0.35f, 0f);
            if (mode != ClockOutMode.Normal && isActiveAndEnabled) pulse = StartCoroutine(Pulse());
        }

        /// <summary>A gold glow that breathes behind the button, and a hop of the label now and then.</summary>
        IEnumerator Pulse()
        {
            var label = clockOut.Label();
            Juice.Punch(clockOut.transform, 0.2f, 0.4f);
            float next = Time.unscaledTime + 0.6f;
            while (true)
            {
                float t = Time.unscaledTime;
                clockOutGlow.color = new Color(1f, 0.83f, 0.35f, 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(t * 4f)));
                if (t >= next && label)
                {
                    Juice.Punch(label.transform, 0.18f, 0.35f);
                    next = t + 1.6f;
                }
                yield return null;
            }
        }

        static string MoneyText(int v, int target) => $"{MoneyManager.Usd(v)} <size=28><color=#9a9aa8>/ {MoneyManager.Usd(target)}</color></size>";

        public void Refresh()
        {
            var c = GameClock.I; var m = MoneyManager.I;
            bool live = isActiveAndEnabled;
            if (c)
            {
                day.text = GameClock.ShortDay(c.currentDay);
                daySub.text = Loc.F("DAY {0}/{1}", c.currentDay, c.totalDays);
                bool spent = live && shownDay == c.currentDay && shownMinutesLeft > c.minutesLeftToday;
                clock.text = c.ClockText;
                for (int i = 0; i < pips.Length; i++)
                {
                    int remaining = c.minutesLeftToday - i * 60;
                    int before = shownMinutesLeft - i * 60;
                    bool full = remaining >= 60, part = remaining > 0 && !full;
                    SetPip(pips[i], full ? "pip_today" : part ? "pip_full" : "pip_empty",
                           full ? UIKit.Gold : part ? new Color(0.6f, 0.5f, 0.2f) : new Color(0.22f, 0.22f, 0.27f));
                    // an hour just used up: the pip pops out and settles empty
                    if (spent && before > 0 && remaining < before && remaining < 60)
                    {
                        pips[i].transform.localScale = Vector3.one * 1.6f;
                        Juice.Scale(pips[i].transform, 1f, 0.35f, Ease.OutBack, (pips.Length - i) * 0.04f);
                    }
                }
                if (spent) { Juice.Punch(clock.transform, 0.15f, 0.35f); Juice.Flash(clock, UIKit.Gold, 0.6f); }
                shownMinutesLeft = c.minutesLeftToday;
                shownDay = c.currentDay;
            }
            if (m)
            {
                float p = m.Target > 0 ? Mathf.Clamp01(m.totalCollected / (float)m.Target) : 0;
                if (live && shownMoney >= 0 && m.totalCollected > shownMoney)
                {
                    int from = shownMoney, to = m.totalCollected;
                    Juice.Count(money, from, to, 1.1f, v => MoneyText(v, m.Target), v => ui.Blip(1.7f, 0.08f, "coin"));
                    Juice.Punch(moneyRoot, 0.06f, 0.4f);
                    Juice.Flash(money, UIKit.Gold, 0.8f);
                    float w0 = barFill.rectTransform.sizeDelta.x;
                    barFill.enabled = true;
                    Juice.Run(Juice.Tween(1.1f, k => { if (barFill) barFill.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(w0, Mathf.Max(14, MoneyW * p), k), 18); }, Ease.OutCubic));
                    FloatUp("+" + MoneyManager.Usd(to - from));
                }
                else if (live && shownTarget >= 0 && m.Target < shownTarget)
                {
                    // a dead end written off: the target counts down and the bar jumps forward
                    int from = shownTarget, to = m.Target, have = m.totalCollected;
                    Juice.Count(money, from, to, 1.2f, v => MoneyText(have, v), v => ui.Blip(1.2f, 0.08f, "tick"));
                    Juice.Punch(moneyRoot, 0.08f, 0.45f);
                    Juice.Flash(money, new Color(0.5f, 0.95f, 0.55f), 0.9f);
                    float w0 = barFill.rectTransform.sizeDelta.x;
                    barFill.enabled = true;
                    Juice.Run(Juice.Tween(1.2f, k => { if (barFill) barFill.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(w0, Mathf.Max(14, MoneyW * p), k), 18); }, Ease.OutCubic));
                    FloatUp(Loc.F("TARGET -{0}", MoneyManager.Usd(from - to)), new Color(0.5f, 0.95f, 0.55f));
                }
                else
                {
                    money.text = MoneyText(m.totalCollected, m.Target);
                    barFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(14, MoneyW * p), 18);
                    barFill.enabled = p > 0.001f;
                }
                shownMoney = m.totalCollected;
                shownTarget = m.Target;
            }
            UpdateClockOut();
        }

        void SetPip(Image img, string sprite, Color flat)
        {
            if (!GameArt.Skin(img, sprite)) img.color = flat;
        }

        /// <summary>A "+$3,000" that rises from the money and fades.</summary>
        void FloatUp(string text, Color? color = null)
        {
            var t = UIKit.Text(transform, "Float", text, MoneyX + 220, 72, 440, 50, 40, color ?? UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            var rt = t.rectTransform;
            Vector2 start = rt.anchoredPosition;
            Juice.PopIn(rt, 0.5f, 0.3f);
            start = rt.anchoredPosition;
            Juice.Run(Juice.Tween(1.6f, k =>
            {
                if (!t) return;
                rt.anchoredPosition = start + new Vector2(0, 50 * k);
                t.alpha = k < 0.6f ? 1 : 1 - (k - 0.6f) / 0.4f;
                if (k >= 1) Destroy(t.gameObject);
            }, Ease.OutCubic));
        }

        public void SetInteractable(bool on) => clockOut.SetEnabled(on);
    }
}
