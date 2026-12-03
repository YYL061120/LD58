using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>Top strip: weekday, remaining hours, money against the target, clock-out button.</summary>
    public class HudView : MonoBehaviour
    {
        TextMeshProUGUI day, clock, money;
        Image[] pips;
        Button clockOut;

        public void Build(GameUIRoot ui, GameFlow flow)
        {
            UIKit.Img(transform, "Bar", null, 0, 0, GameUIRoot.W, 64, new Color(0.04f, 0.04f, 0.07f, 0.96f), raycast: true);
            day = UIKit.Text(transform, "Day", "", 22, 8, 390, 50, 42, Color.white, TextAlignmentOptions.MidlineLeft);
            int n = GameClock.I ? GameClock.I.hoursPerDay : 6;
            pips = new Image[n];
            for (int i = 0; i < n; i++) pips[i] = UIKit.Img(transform, "Pip" + i, null, 420 + i * 36, 18, 28, 28, UIKit.Gold);
            clock = UIKit.Text(transform, "Clock", "", 420 + n * 36 + 12, 8, 150, 50, 42, Color.white, TextAlignmentOptions.MidlineLeft);
            money = UIKit.Text(transform, "Money", "", 740, 8, 470, 50, 42, UIKit.Gold, TextAlignmentOptions.MidlineRight);
            clockOut = UIKit.Button(transform, "ClockOut", "CLOCK OUT", 1228, 9, 196, 46, flow.AskClockOut, 32);

            if (GameClock.I) GameClock.I.OnTimeChanged += Refresh;
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (GameClock.I) GameClock.I.OnTimeChanged -= Refresh;
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged -= Refresh;
        }

        public void Refresh()
        {
            var c = GameClock.I; var m = MoneyManager.I;
            if (c)
            {
                day.text = $"{c.Weekday.Substring(0, 3).ToUpperInvariant()}  <size=32><color=#9a9aa8>DAY {c.currentDay}/{c.totalDays}</color></size>";
                clock.text = c.ClockText;
                for (int i = 0; i < pips.Length; i++)
                {
                    int remaining = c.minutesLeftToday - i * 60;
                    pips[i].color = remaining >= 60 ? UIKit.Gold : remaining > 0 ? new Color(0.6f, 0.5f, 0.2f) : new Color(0.22f, 0.22f, 0.27f);
                }
            }
            if (m) money.text = $"{MoneyManager.Usd(m.totalCollected)} <size=32><color=#9a9aa8>/ {MoneyManager.Usd(m.target)}</color></size>";
        }

        public void SetInteractable(bool on) => clockOut.SetEnabled(on);
    }
}
