using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DebtJam
{
    /// <summary>
    /// English and Chinese. English is the game's own language: the story logic always runs on the English files,
    /// and everything the game keeps (facts, notes, addresses) stays English. Chinese is a layer on top, applied
    /// where text reaches the screen. Interface text comes from Assets/Story/zh/UI.txt ("English = 中文" lines);
    /// story text pairs each line of an English story file with the line in the same place in Assets/Story/zh.
    /// </summary>
    public static class Loc
    {
        const string PrefKey = "lang.zh";
        static readonly Dictionary<string, string> zh = new();
        static bool prefRead;
        static bool isZh;

        /// <summary>Raised after the language changes: views redraw their text.</summary>
        public static event Action Changed;

        public static bool Zh
        {
            get
            {
                if (!prefRead)
                {
                    prefRead = true;
                    // first run: follow the browser / system language
                    var sys = Application.systemLanguage;
                    bool chinese = sys == SystemLanguage.Chinese || sys == SystemLanguage.ChineseSimplified || sys == SystemLanguage.ChineseTraditional;
                    isZh = PlayerPrefs.HasKey(PrefKey) ? PlayerPrefs.GetInt(PrefKey) == 1 : chinese;
                }
                return isZh;
            }
        }

        public static void SetZh(bool on)
        {
            if (Zh == on) return;
            isZh = on;
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
            Changed?.Invoke();
        }

        /// <summary>The text in the current language: the Chinese line when there is one, else the English as given.</summary>
        public static string T(string en)
        {
            if (!Zh || string.IsNullOrEmpty(en)) return en;
            if (zh.TryGetValue(en, out var z)) return z;
            // multi-line text (a profile note) is looked up line by line
            if (en.IndexOf('\n') >= 0)
            {
                var parts = en.Split('\n');
                for (int i = 0; i < parts.Length; i++) parts[i] = zh.TryGetValue(parts[i], out var p) ? p : parts[i];
                return string.Join("\n", parts);
            }
            return en;
        }

        /// <summary>string.Format on the translated pattern: Loc.F("Talk to {0} first", name).</summary>
        public static string F(string en, params object[] args) => string.Format(T(en), args);

        /// <summary>Picks between two literal texts, for the few lines that are easier to write twice than to table.</summary>
        public static string Pick(string en, string chinese) => Zh ? chinese : en;

        public static bool Has(string en) => !string.IsNullOrEmpty(en) && zh.ContainsKey(en);

        public static void Clear() => zh.Clear();

        static void Add(string en, string z)
        {
            if (string.IsNullOrEmpty(en) || string.IsNullOrEmpty(z) || en == z) return;
            if (!zh.ContainsKey(en)) zh[en] = z;   // first one wins: the UI table is read before the stories
        }

        // ---------------- loading ----------------

        /// <summary>Reads UI.txt: one "English = 中文" pair per line, # comments. "\n" in either side is a line break.</summary>
        public static void AddTable(string source)
        {
            if (string.IsNullOrEmpty(source)) return;
            foreach (var raw in source.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                if (eq <= 0) continue;
                Add(line.Substring(0, eq).Replace("\\n", "\n"), line.Substring(eq + 3).Trim().Replace("\\n", "\n"));
            }
        }

        /// <summary>Learns the Chinese for every text line of an English story from its Chinese twin.</summary>
        public static void AddStory(DialogueScript en, DialogueScript cn, List<string> problems = null) =>
            Pair(en, cn, Add, problems);

        /// <summary>
        /// Walks an English story and its Chinese twin side by side and hands over each pair of texts. Only the lines
        /// that carry words take part (dialogue, choices, @note, @fact/@blur/@fakefact, @address), so staging commands
        /// can be added to the English file without touching the Chinese one. A node whose text lines don't line up is
        /// skipped (it stays English) and reported.
        /// </summary>
        public static void Pair(DialogueScript en, DialogueScript cn, Action<string, string> add, List<string> problems)
        {
            if (en == null || cn == null) return;
            foreach (var e in cn.errors) problems?.Add(e);
            PairList(en.sourceName, "(header)", en.header, cn.header, add, problems);
            foreach (var kv in en.nodes)
            {
                if (!cn.nodes.TryGetValue(kv.Key, out var cnNode)) { problems?.Add($"{cn.sourceName}: node '{kv.Key}' is missing"); continue; }
                PairList(cn.sourceName, kv.Key, kv.Value.stmts, cnNode.stmts, add, problems);
            }
            foreach (var id in cn.nodes.Keys)
                if (!en.nodes.ContainsKey(id)) problems?.Add($"{cn.sourceName}: node '{id}' is not in the English file");
        }

        static readonly string[] TextCommands = { "note", "fact", "blur", "fakefact", "address" };

        static bool CarriesText(Stmt s) =>
            s.kind == StmtKind.Line || s.kind == StmtKind.Choice ||
            (s.kind == StmtKind.Command && Array.IndexOf(TextCommands, s.cmd) >= 0);

        static void PairList(string file, string node, List<Stmt> enList, List<Stmt> cnList, Action<string, string> add, List<string> problems)
        {
            var a = enList.FindAll(CarriesText);
            var b = cnList.FindAll(CarriesText);
            if (a.Count != b.Count)
            {
                problems?.Add($"{file}: node '{node}' has {a.Count} text lines in English and {b.Count} in Chinese; it stays English");
                return;
            }
            for (int i = 0; i < a.Count; i++)
            {
                var x = a[i];
                var y = b[i];
                string where = $"{file}:{y.lineNo}";
                if (x.kind != y.kind || x.cmd != y.cmd)
                {
                    problems?.Add($"{where}: expected {Describe(x)} (English line {x.lineNo}), found {Describe(y)}; node '{node}' stays English");
                    return;
                }
                if (x.kind == StmtKind.Line && x.speaker != y.speaker)
                    problems?.Add($"{where}: speaker '{y.speaker}' should be '{x.speaker}' (keep the English speaker word)");
                if (x.kind == StmtKind.Choice && (x.target != y.target || x.flag != y.flag || x.negate != y.negate))
                    problems?.Add($"{where}: choice must keep '{(x.flag != null ? "{" + (x.negate ? "!" : "") + x.flag + "} " : "")}-> {x.target}'");
            }
            for (int i = 0; i < a.Count; i++)
            {
                var x = a[i];
                var y = b[i];
                switch (x.kind)
                {
                    case StmtKind.Line: add(x.text, y.text); break;
                    case StmtKind.Choice: add(x.text, y.text); add(x.say, y.say); break;
                    case StmtKind.Command:
                        if (x.cmd == "note" || x.cmd == "address") add(x.text, y.text);
                        else if (DialogueScript.SplitFact(x.text, out var k1, out var v1) && DialogueScript.SplitFact(y.text, out var k2, out var v2))
                        {
                            add(k1, k2);
                            add(v1, v2);
                        }
                        break;
                }
            }
        }

        static string Describe(Stmt s) => s.kind switch
        {
            StmtKind.Line => s.speaker != null ? $"a '{s.speaker}:' line" : "a narration line",
            StmtKind.Choice => "a choice",
            StmtKind.Command => "@" + s.cmd,
            _ => s.kind.ToString()
        };
    }

    /// <summary>
    /// Keeps a fixed label in the current language. Added by UIKit to every text made with words in it; when the
    /// language changes it rewrites the label, unless code has put something else in it since (that code redraws itself).
    /// </summary>
    public class LocText : MonoBehaviour
    {
        string key, shown;
        TMP_Text label;
        bool listening;

        public static void Bind(TMP_Text t, string english)
        {
            if (!t || string.IsNullOrEmpty(english)) return;
            var l = t.GetComponent<LocText>() ?? t.gameObject.AddComponent<LocText>();
            l.label = t;
            l.key = english;
            l.shown = t.text = Loc.T(english);
            // subscribed here, not in Awake: Awake waits until the object is first active, and many labels are
            // built on hidden panels
            if (!l.listening) { l.listening = true; Loc.Changed += l.Apply; }
        }

        void OnDestroy() { if (listening) Loc.Changed -= Apply; }

        void Apply()
        {
            if (!label || label.text != shown) return;
            shown = label.text = Loc.T(key);
        }
    }
}
