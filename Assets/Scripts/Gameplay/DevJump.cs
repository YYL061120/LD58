using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DebtJam
{
    /// <summary>One file's state in a dev jump.</summary>
    [Serializable]
    public class DevCaseState
    {
        public string id;
        public string state = "";              // "" follows the desk preset; else open / paid / dead
        public List<string> flags = new();
    }

    /// <summary>
    /// A development shortcut: which screen or conversation to start at, and the state of the week around it.
    /// The dev menu fills one in, reloads the scene, and GameFlow starts there instead of at the title.
    /// The last jump is kept between sessions, so it can be repeated (F2) or pinned as the start of every Play.
    /// </summary>
    [Serializable]
    public class DevJump
    {
        public string target = "desk";         // what GameFlow.DevRun opens
        public string caseId = "A";            // the file the target is about
        public string node;                    // story node, for targets that play one
        public string label = "Desk";          // what the menu called it
        public int day = 1;                    // 1 = Monday
        public int clock = 12;                 // hour on the clock when it starts (the day runs 12:00 - 18:00)
        public int money = -1;                 // collected this week; -1 = whatever the closed files add up to
        public string desk = "start";          // the other files: start (as on Monday) / open (all on the desk) / closed (all paid)
        public List<DevCaseState> cases = new();

        public DevCaseState Case(string id, bool create = false)
        {
            var c = cases.FirstOrDefault(x => x.id == id);
            if (c == null && create) { c = new DevCaseState { id = id }; cases.Add(c); }
            return c;
        }

        public DevJump Clone() => JsonUtility.FromJson<DevJump>(JsonUtility.ToJson(this));

        public string Describe() =>
            $"{label}  -  {GameClock.WeekdayName(day)} {clock:00}:00  -  " + (money < 0 ? "money from closed files" : MoneyManager.Usd(money));

        // ---------------------------------------------------------------- start-up hand-over
        const string LastKey = "dev.last", PinKey = "dev.pin";
        static DevJump pending;
        static bool booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pending = null; booted = false; }

        public static DevJump Last => Load(LastKey);

        /// <summary>Start every new session (each Play in the editor, each page load) at the last jump.</summary>
        public static bool Pinned
        {
            get => PlayerPrefs.GetInt(PinKey, 0) == 1;
            set { PlayerPrefs.SetInt(PinKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Restarts the scene at this jump.</summary>
        public static void Go(DevJump j)
        {
            pending = j.Clone();
            Save(LastKey, pending);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>
        /// The jump this scene load should start at: the one just asked for, else the pinned one when the
        /// session starts. Restarting from the pause menu or "Play again" goes to the title as usual.
        /// </summary>
        public static DevJump TakePending()
        {
            var j = pending;
            pending = null;
            if (j == null && !booted && Pinned) j = Last;
            booted = true;
            return j;
        }

        public static void Save(string key, DevJump j)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(j));
            PlayerPrefs.Save();
        }

        public static DevJump Load(string key)
        {
            string s = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(s)) return null;
            try { return JsonUtility.FromJson<DevJump>(s); } catch { return null; }
        }

        // ---------------------------------------------------------------- story file helpers
        /// <summary>
        /// How a node is played: as a call, a text or a visit, decided by the entry node that reaches it
        /// in the fewest steps (ties: call, then text, then visit).
        /// </summary>
        public static ActionType ModeOf(DialogueScript s, string node)
        {
            node = node.ToLowerInvariant();
            var best = ActionType.Call;
            int bestDist = int.MaxValue;
            foreach (var t in new[] { ActionType.Call, ActionType.SMS, ActionType.Visit })
            {
                int d = Distance(s, ActionExecutor.EntryNode(t), node);
                if (d < bestDist) { bestDist = d; best = t; }
            }
            if (bestDist == int.MaxValue)
            {
                if (node.StartsWith("sms")) return ActionType.SMS;
                if (node.StartsWith("visit")) return ActionType.Visit;
            }
            return best;
        }

        static int Distance(DialogueScript s, string from, string to)
        {
            if (!s.HasNode(from)) return int.MaxValue;
            var dist = new Dictionary<string, int> { [from] = 0 };
            var queue = new Queue<string>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (id == to) return dist[id];
                var n = s.GetNode(id);
                if (n == null) continue;
                foreach (var st in n.stmts)
                {
                    if (string.IsNullOrEmpty(st.target)) continue;
                    var next = st.target.ToLowerInvariant();
                    if (next == DialogueScript.End || dist.ContainsKey(next)) continue;
                    dist[next] = dist[id] + 1;
                    queue.Enqueue(next);
                }
            }
            return int.MaxValue;
        }

        /// <summary>Every flag a story file sets or checks, in the order they first appear.</summary>
        public static List<string> FlagsOf(DialogueScript s)
        {
            var list = new List<string>();
            void Add(string f) { if (!string.IsNullOrEmpty(f) && !list.Contains(f)) list.Add(f); }
            foreach (var st in s.header) if (st.cmd == "set") Add(st.text?.Trim());
            foreach (var n in s.nodes.Values)
                foreach (var st in n.stmts)
                {
                    if (st.kind == StmtKind.Command && (st.cmd == "set" || st.cmd == "unset")) Add(st.text?.Trim());
                    Add(st.flag);
                }
            return list;
        }
    }
}
