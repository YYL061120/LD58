using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DebtJam
{
    // A debtor's whole story lives in one plain-text file. Format reference: Assets/Story/README.md
    public enum StmtKind { Line, Choice, Goto, Command }

    public class Stmt
    {
        public StmtKind kind;
        public int lineNo;
        public string speaker;   // Line: speaker name, or null for narration
        public string text;      // Line text / Choice button label / Command argument
        public string say;       // Choice: what the player says (label without the [Tag])
        public string target;    // Choice / Goto destination node
        public string flag;      // optional condition flag for Choice / Goto
        public bool negate;      // condition is "flag NOT set"
        public string cmd;       // Command name, lower-case, without '@'
    }

    public class DialogueNode
    {
        public string id;
        public readonly List<Stmt> stmts = new();
    }

    public class DialogueScript
    {
        public const string End = "end";
        public static readonly string[] KnownCommands =
        {
            "name", "owed", "unlock", "note", "proof", "cost",
            "collect", "deadend", "fact", "blur", "fakefact",
            "phone", "address", "nophone", "noaddress",
            "set", "unset", "end",
            "bg", "show", "hide", "call", "sfx", "shake", "wait"
        };
        /// <summary>Commands that only change what is on screen (handled by the view, not the case).</summary>
        public static readonly string[] StageCommands = { "bg", "show", "hide", "call", "sfx", "shake", "wait" };

        // Keys the staging commands accept. StoryCheck reports anything else.
        public static readonly string[] BgKeys = { "dorm", "house", "warehouse", "apartment", "willow", "willow_inside", "store", "exchange", "office", "screen", "desk", "black" };
        public static readonly string[] ShowKeys = { "david", "dale", "karl", "jabari", "declan", "josiah", "owner", "neighbor", "boss", "unknown", "none" };
        public static readonly string[] CallStates = { "dialing", "connected", "hungup", "noanswer" };
        public static readonly string[] SfxKeys = { "ring", "pickup", "hangup", "unreachable", "sms", "door", "knock", "whoosh", "snap", "keyboard", "success", "fail", "cash", "stamp", "tick", "pop", "click", "coin", "unlock", "paper", "error", "select",
                                                            "grumble", "hmm", "chuckle", "sigh", "slam", "sting", "tap" };

        /// <summary>Checks the argument of a staging command; returns an error message or null.</summary>
        public static string CheckStage(string cmd, string arg)
        {
            string a = (arg ?? "").Trim().ToLowerInvariant();
            string first = a.Split(' ')[0];
            switch (cmd)
            {
                case "bg": return System.Array.IndexOf(BgKeys, first) < 0 ? $"@bg: unknown background '{a}' (use: {string.Join(", ", BgKeys)})" : null;
                case "show": return System.Array.IndexOf(ShowKeys, first) < 0 ? $"@show: unknown character '{first}' (use: {string.Join(", ", ShowKeys)})" : null;
                case "call": return System.Array.IndexOf(CallStates, first) < 0 ? $"@call: unknown state '{a}' (use: {string.Join(", ", CallStates)})" : null;
                case "sfx": return System.Array.IndexOf(SfxKeys, first) < 0 ? $"@sfx: unknown sound '{a}' (use: {string.Join(", ", SfxKeys)})" : null;
                case "wait": return a.Length > 0 && !float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? "@wait takes seconds, e.g. @wait 0.5" : null;
                case "hide": case "shake": return null;
            }
            return null;
        }
        static readonly string[] HeaderOnly = { "name", "owed", "unlock", "note", "proof" };

        public string sourceName;
        public readonly List<Stmt> header = new();
        public readonly Dictionary<string, DialogueNode> nodes = new();
        public readonly List<string> errors = new();

        static readonly Regex NodeRx = new(@"^===\s*([A-Za-z0-9_\-]+)\s*$");
        static readonly Regex ChoiceRx = new(@"^\*\s*(?:\{(!?)([A-Za-z0-9_\-]+)\}\s*)?(.+?)\s*->\s*([A-Za-z0-9_\-]+)\s*$");
        static readonly Regex GotoRx = new(@"^(?:\?\s*(!?)([A-Za-z0-9_\-]+)\s*)?->\s*([A-Za-z0-9_\-]+)\s*$");
        static readonly Regex CmdRx = new(@"^@([A-Za-z]+)\s*(.*)$");
        static readonly Regex SpeakerRx = new(@"^([A-Z][A-Za-z0-9 .'\-]{0,23}):\s+(.+)$");
        static readonly Regex TagRx = new(@"^\[[^\]]*\]\s*");

        public bool HasNode(string id) => !string.IsNullOrEmpty(id) && nodes.ContainsKey(id.ToLowerInvariant());
        public DialogueNode GetNode(string id) => id != null && nodes.TryGetValue(id.ToLowerInvariant(), out var n) ? n : null;

        public static DialogueScript Parse(string source, string sourceName)
        {
            var s = new DialogueScript { sourceName = sourceName };
            DialogueNode current = null;
            var lines = (source ?? "").Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = Clean(lines[i]).Trim();
                int ln = i + 1;
                if (raw.Length == 0 || raw.StartsWith("#") || raw.StartsWith("//")) continue;

                Match m;
                if ((m = NodeRx.Match(raw)).Success)
                {
                    string id = m.Groups[1].Value.ToLowerInvariant();
                    if (id == End) { s.Err(ln, "'end' is reserved and can't be a node name"); continue; }
                    if (s.nodes.ContainsKey(id)) s.Err(ln, $"node '{id}' is defined twice");
                    current = new DialogueNode { id = id };
                    s.nodes[id] = current;
                    continue;
                }

                Stmt st;
                if (raw.StartsWith("*"))
                {
                    m = ChoiceRx.Match(raw);
                    if (!m.Success) { s.Err(ln, "choice needs the form  * text -> node"); continue; }
                    string label = m.Groups[3].Value.Trim();
                    st = new Stmt
                    {
                        kind = StmtKind.Choice, negate = m.Groups[1].Value == "!",
                        flag = NullIfEmpty(m.Groups[2].Value), text = label,
                        say = TagRx.Replace(label, ""), target = m.Groups[4].Value.ToLowerInvariant()
                    };
                }
                else if ((m = GotoRx.Match(raw)).Success)
                {
                    st = new Stmt
                    {
                        kind = StmtKind.Goto, negate = m.Groups[1].Value == "!",
                        flag = NullIfEmpty(m.Groups[2].Value), target = m.Groups[3].Value.ToLowerInvariant()
                    };
                }
                else if (raw.StartsWith("?"))
                {
                    s.Err(ln, "conditional jump needs the form  ? flag -> node"); continue;
                }
                else if ((m = CmdRx.Match(raw)).Success)
                {
                    st = new Stmt { kind = StmtKind.Command, cmd = m.Groups[1].Value.ToLowerInvariant(), text = m.Groups[2].Value.Trim() };
                    if (System.Array.IndexOf(KnownCommands, st.cmd) < 0) { s.Err(ln, $"unknown command @{st.cmd}"); continue; }
                    if (current != null && System.Array.IndexOf(HeaderOnly, st.cmd) >= 0)
                    { s.Err(ln, $"@{st.cmd} only works in the header (before the first ===)"); continue; }
                    string stageErr = CheckStage(st.cmd, st.text);
                    if (stageErr != null) { s.Err(ln, stageErr); continue; }
                }
                else if ((m = SpeakerRx.Match(raw)).Success)
                {
                    st = new Stmt { kind = StmtKind.Line, speaker = m.Groups[1].Value.Trim(), text = m.Groups[2].Value.Trim() };
                }
                else
                {
                    st = new Stmt { kind = StmtKind.Line, speaker = null, text = raw };
                }

                st.lineNo = ln;
                if (current == null)
                {
                    if (st.kind != StmtKind.Command) { s.Err(ln, "only @commands may appear before the first === node"); continue; }
                    s.header.Add(st);
                }
                else current.stmts.Add(st);
            }
            s.ValidateTargets();
            return s;
        }

        void ValidateTargets()
        {
            foreach (var n in nodes.Values)
                foreach (var st in n.stmts)
                    if ((st.kind == StmtKind.Choice || st.kind == StmtKind.Goto) && st.target != End && !nodes.ContainsKey(st.target))
                        Err(st.lineNo, $"jump to missing node '{st.target}'");
        }

        void Err(int line, string msg) => errors.Add($"{sourceName}:{line}: {msg}");

        /// <summary>Time cost of an entry node: its own @cost line, else the fallback.</summary>
        public int CostOf(string entry, int fallback)
        {
            var n = GetNode(entry);
            if (n == null) return fallback;
            foreach (var st in n.stmts)
                if (st.kind == StmtKind.Command && st.cmd == "cost" && int.TryParse(st.text, out int c)) return c;
            return fallback;
        }

        /// <summary>Splits "Key = value" for @fact/@blur/@fakefact.</summary>
        public static bool SplitFact(string arg, out string key, out string value)
        {
            int eq = arg.IndexOf('=');
            key = eq < 0 ? arg.Trim() : arg.Substring(0, eq).Trim();
            value = eq < 0 ? "" : arg.Substring(eq + 1).Trim();
            return key.Length > 0;
        }

        static string NullIfEmpty(string v) => string.IsNullOrEmpty(v) ? null : v;

        /// <summary>The pixel font only covers basic Latin, so typographic punctuation is folded to ASCII.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '‘': case '’': case '‛': sb.Append('\''); break;
                    case '“': case '”': sb.Append('"'); break;
                    case '…': sb.Append("..."); break;
                    case '–': case '—': sb.Append(" - "); break;
                    case ' ': sb.Append(' '); break;
                    case '﻿': break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
