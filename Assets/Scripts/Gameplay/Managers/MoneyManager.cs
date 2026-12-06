using System;
using UnityEngine;

namespace DebtJam
{
    public class MoneyManager : MonoBehaviour
    {
        public static MoneyManager I { get; private set; }

        [Header("Targets")]
        [Tooltip("The week's target before any write-offs.")]
        public int weekTarget = 50000;
        [Tooltip("Share of a proven dead end's debt the boss takes off the target when the player reports it.")]
        [Range(0, 1)] public float writeOffShare = 0.5f;
        [Tooltip("Below this the boss is not amused (bad ending).")]
        public int normalThreshold = 20000;

        [Header("Runtime (read only)")]
        public int totalCollected;
        public int collectedToday;
        [Tooltip("Taken off the target this week for dead ends the player reported in time.")]
        public int writtenOff;

        /// <summary>What the boss expects this week, after write-offs.</summary>
        public int Target => Mathf.Max(0, weekTarget - writtenOff);

        /// <summary>How much reporting this file as a dead end would take off the target.</summary>
        public int CutFor(CaseRuntime c) => c == null ? 0 : Mathf.RoundToInt(c.owed * writeOffShare / 100f) * 100;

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

        public void WriteOff(int amount)
        {
            writtenOff += Mathf.Max(0, amount);
            OnMoneyChanged?.Invoke();
        }

        /// <summary>Node in Story.txt that plays at the end of the week.</summary>
        public string EndingNode() =>
            totalCollected >= Target ? "ending_good" :
            totalCollected >= normalThreshold ? "ending_normal" : "ending_bad";

        public string EndingTitle() =>
            Loc.T(totalCollected >= Target ? "Target reached" :
            totalCollected >= normalThreshold ? "Surviving, barely" : "On the verge of being fired");

        public static string Usd(int v) => "$" + v.ToString("n0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
