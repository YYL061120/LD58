using System;
using UnityEngine;

namespace DebtJam
{
    /// <summary>Five working days of six hours. Time only moves when an action is paid for.</summary>
    public class GameClock : MonoBehaviour
    {
        public static GameClock I { get; private set; }

        [Header("Config")]
        public int totalDays = 5;
        public int hoursPerDay = 6;
        [Tooltip("Clock shown at the start of a work day (24h).")]
        public int dayStartHour = 12;

        [Header("Runtime (read only)")]
        public int currentDay = 1;
        public int minutesLeftToday;

        public event Action OnTimeChanged;

        static readonly string[] Weekdays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        public int MinutesPerDay => hoursPerDay * 60;
        public int MinutesUsedToday => MinutesPerDay - minutesLeftToday;
        public bool IsLastDay => currentDay >= totalDays;
        public string Weekday => WeekdayName(currentDay);
        public string ClockText
        {
            get
            {
                int t = dayStartHour * 60 + MinutesUsedToday;
                return $"{t / 60:00}:{t % 60:00}";
            }
        }

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this;
            ResetClock();
        }

        public void ResetClock()
        {
            currentDay = 1;
            minutesLeftToday = MinutesPerDay;
            OnTimeChanged?.Invoke();
        }

        public bool CanAfford(int minutes) => minutesLeftToday >= minutes;

        public void Spend(int minutes)
        {
            minutesLeftToday = Mathf.Max(0, minutesLeftToday - Mathf.Max(0, minutes));
            OnTimeChanged?.Invoke();
        }

        /// <summary>Moves to the next morning. Returns false when the week is over.</summary>
        public bool AdvanceDay()
        {
            if (IsLastDay) { minutesLeftToday = 0; OnTimeChanged?.Invoke(); return false; }
            currentDay++;
            minutesLeftToday = MinutesPerDay;
            OnTimeChanged?.Invoke();
            return true;
        }

        public static string WeekdayName(int day) => Weekdays[Mathf.Clamp(day - 1, 0, Weekdays.Length - 1)];

        /// <summary>"MON" in English, "周一" in Chinese.</summary>
        public static string ShortDay(int day) => Loc.Zh ? Loc.T(WeekdayName(day)) : WeekdayName(day).Substring(0, 3).ToUpperInvariant();

        /// <summary>60 -> "1h", 90 -> "1.5h", 30 -> "30m".</summary>
        public static string Hours(int minutes)
        {
            if (minutes < 60) return minutes + Loc.Pick("m", "分钟");
            if (minutes % 60 == 0) return (minutes / 60) + Loc.Pick("h", "小时");
            return (minutes / 60f).ToString("0.#") + Loc.Pick("h", "小时");
        }
    }
}
