using System;
using UnityEngine;

namespace DebtJam
{
    public class MoneyManager : MonoBehaviour
    {
        public static MoneyManager I { get; private set; }

        [Header("Targets")]
        public int target = 40000;
        [Tooltip("Below this the boss is not amused (bad ending).")]
        public int normalThreshold = 20000;

        [Header("Runtime (read only)")]
        public int totalCollected;
        public int collectedToday;

        public event Action OnMoneyChanged;

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this;
        }

        public void Add(int amount)
        {
            amount = Mathf.Max(0, amount);
            totalCollected += amount;
            collectedToday += amount;
            OnMoneyChanged?.Invoke();
        }

        public void StartNewDay() { collectedToday = 0; OnMoneyChanged?.Invoke(); }

        /// <summary>Node in Story.txt that plays at the end of the week.</summary>
        public string EndingNode() =>
            totalCollected >= target ? "ending_good" :
            totalCollected >= normalThreshold ? "ending_normal" : "ending_bad";

        public string EndingTitle() =>
            totalCollected >= target ? "Target reached" :
            totalCollected >= normalThreshold ? "Surviving, barely" : "On the verge of being fired";

        public static string Usd(int v) => "$" + v.ToString("n0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
