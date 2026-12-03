using UnityEngine;

namespace DebtJam
{
    /// <summary>Checks whether an action on a case can start, charges its time and hands back the conversation.</summary>
    public class ActionExecutor : MonoBehaviour
    {
        public static ActionExecutor I { get; private set; }

        [Header("Default time cost in minutes (a story file can override with @cost in its entry node)")]
        public int callMinutes = 60;
        public int smsMinutes = 60;
        public int visitMinutes = 240;

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this;
        }

        public static string EntryNode(ActionType t) => t switch
        {
            ActionType.Call => "call",
            ActionType.SMS => "sms",
            ActionType.Visit => "visit",
            _ => null
        };

        public int DefaultCost(ActionType t) => t switch
        {
            ActionType.Call => callMinutes,
            ActionType.SMS => smsMinutes,
            ActionType.Visit => visitMinutes,
            _ => 0
        };

        public int CostOf(CaseRuntime rt, ActionType t) =>
            rt == null ? DefaultCost(t) : rt.script.CostOf(EntryNode(t), DefaultCost(t));

        public bool CanStart(CaseRuntime rt, ActionType t, out string reason)
        {
            reason = null;
            if (rt == null) { reason = "Pick a file first"; return false; }
            if (!rt.visible) { reason = "This file isn't on your desk yet"; return false; }
            if (!rt.IsOpen) { reason = rt.outcome == CaseOutcome.Collected ? "Case closed: paid" : "Case closed: dead end"; return false; }
            if (t != ActionType.Visit && !rt.HasPhone) { reason = "No phone number on file"; return false; }
            if (t == ActionType.Visit && !rt.HasAddress) { reason = "No valid address on file"; return false; }
            if (!rt.script.HasNode(EntryNode(t))) { reason = "Nothing to try here"; return false; }

            int cost = CostOf(rt, t);
            var clock = GameClock.I;
            if (clock && !clock.CanAfford(cost))
            {
                reason = $"Not enough time today (needs {GameClock.Hours(cost)}, {GameClock.Hours(clock.minutesLeftToday)} left)";
                return false;
            }
            return true;
        }

        /// <summary>Charges the time and returns a runner already positioned at the entry node.</summary>
        public bool TryStart(CaseRuntime rt, ActionType t, out DialogueRunner runner, out string reason)
        {
            runner = null;
            if (!CanStart(rt, t, out reason)) return false;
            GameClock.I?.Spend(CostOf(rt, t));
            rt.history.Add(t);
            runner = new DialogueRunner(rt.script, rt, CaseManager.I);
            runner.Begin(EntryNode(t));
            return true;
        }
    }
}
