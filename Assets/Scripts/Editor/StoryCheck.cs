using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DebtJam.EditorTools
{
    /// <summary>
    /// Parses every story file, then plays every conversation down every choice path
    /// and checks it ends. For David it also checks what each action collects.
    /// </summary>
    public static class StoryCheck
    {
        const string StoryDir = "Assets/Story";
        const int MaxPaths = 2000, MaxEvents = 400;

        class FakeHost : IDialogueHost
        {
            public void Collect(CaseRuntime rt, int amount) { if (!rt.IsOpen) return; rt.collected += amount; rt.outcome = CaseOutcome.Collected; }
            public void DeadEnd(CaseRuntime rt) { if (rt.IsOpen) rt.outcome = CaseOutcome.DeadEnd; }
            public void CaseChanged(CaseRuntime rt) { }
            public string Interpolate(string text, CaseRuntime rt) => text;
        }

        struct PathResult
        {
            public List<int> choices;
            public CaseOutcome outcome;
            public int collected;
            public int events;
            public bool loop;
            public HashSet<string> flags;
        }

        /// <summary>
        /// Each story's Chinese twin in Assets/Story/zh must line up with it, text line for text line. A node that
        /// doesn't stays English in the game; that is a warning, not an error, so a half-done translation still builds.
        /// </summary>
        static void CheckChinese(Dictionary<string, DialogueScript> scripts, List<string> report)
        {
            int pairs = 0;
            var problems = new List<string>();
            foreach (var kv in scripts)
            {
                string path = $"{StoryDir}/zh/{kv.Key}.txt";
                if (!File.Exists(path)) { problems.Add($"{kv.Key}: no Chinese file at {path}"); continue; }
                var cn = DialogueScript.Parse(File.ReadAllText(path), "zh/" + kv.Key);
                Loc.Pair(kv.Value, cn, (en, zh) => pairs++, problems);
            }
            if (!File.Exists(StoryDir + "/zh/UI.txt")) problems.Add("no interface table at " + StoryDir + "/zh/UI.txt");
            foreach (var p in problems) report.Add("warning: zh: " + p);
            report.Add($"zh: {pairs} story texts paired, {problems.Count} problem(s)");
        }

        [MenuItem("Tools/Debtline/Check Story Files")]
        public static void RunMenu() => Run();

        public static bool Run()
        {
            var errors = new List<string>();
            var report = new List<string>();
            var files = Directory.GetFiles(StoryDir, "*.txt").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToList();
            if (files.Count == 0) errors.Add("no story files in " + StoryDir);

            var scripts = new Dictionary<string, DialogueScript>();
            foreach (var path in files)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var s = DialogueScript.Parse(File.ReadAllText(path), name);
                scripts[name] = s;
                errors.AddRange(s.errors);
            }

            // Story.txt: intro, three endings, and the boss's answers to a dead-end report
            if (scripts.TryGetValue("Story", out var story))
            {
                var needed = new[] { "intro", "ending_bad", "ending_normal", "ending_good", "writeoff_ok", "writeoff_no" };
                foreach (var n in needed)
                    if (!story.HasNode(n)) errors.Add($"Story.txt: missing node '{n}'");
                foreach (var n in story.nodes.Keys.ToList())
                    Walk(story, null, n, errors, report, "Story");
            }
            else errors.Add("Story.txt is missing");

            // debtor files
            var ids = new HashSet<string>();
            foreach (var kv in scripts.Where(k => k.Key != "Story"))
            {
                var s = kv.Value;
                string id = kv.Key.Split('_')[0];
                ids.Add(id);
                var probe = new CaseRuntime(null, s, id);
                if (!s.header.Any(h => h.cmd == "name")) errors.Add($"{kv.Key}: no @name in the header");
                if (probe.owed <= 0) errors.Add($"{kv.Key}: @owed missing or zero");
                var entries = new[] { "call", "sms", "visit" }.Where(s.HasNode).ToList();
                if (entries.Count == 0) errors.Add($"{kv.Key}: no call, sms or visit node");

                // unreachable nodes
                var reached = new HashSet<string>();
                var stack = new Stack<string>(entries);
                while (stack.Count > 0)
                {
                    var n = stack.Pop();
                    if (!reached.Add(n)) continue;
                    foreach (var st in s.GetNode(n).stmts)
                        if ((st.kind == StmtKind.Choice || st.kind == StmtKind.Goto) && st.target != DialogueScript.End && s.HasNode(st.target))
                            stack.Push(st.target);
                }
                foreach (var n in s.nodes.Keys.Where(n => !reached.Contains(n)))
                    report.Add($"warning: {kv.Key}: node '{n}' is never reached");

                var all = new List<PathResult>();
                foreach (var e in entries) all.AddRange(Walk(s, id, e, errors, report, kv.Key));

                // a file that can be reported as a dead end: its proof must be something a conversation can find
                if (probe.IsDeadFile)
                {
                    foreach (var f in probe.proof)
                        if (!s.nodes.Values.Any(n => n.stmts.Any(st => st.kind == StmtKind.Command && st.cmd == "set" && st.text.Trim() == f)))
                            errors.Add($"{kv.Key}: @proof '{f}' is never @set by any node");
                    if (!all.Any(r => r.flags.Overlaps(probe.proof)))
                        errors.Add($"{kv.Key}: no single call, text or visit finds the proof ({string.Join(", ", probe.proof)})");
                    if (story != null && !story.HasNode("writeoff_ok_" + id))
                        report.Add($"{kv.Key}: dead file, the boss uses the generic writeoff_ok scene");
                    report.Add($"{kv.Key}: dead file, proof: {string.Join(", ", probe.proof)}");
                }
            }

            foreach (var kv in scripts.Where(k => k.Key != "Story"))
                foreach (var dep in new CaseRuntime(null, kv.Value, "?").unlockAfter)
                    if (!ids.Contains(dep)) errors.Add($"{kv.Key}: @unlock refers to unknown file id '{dep}'");

            CheckDavid(scripts, errors, report);
            CheckAssets(errors);

            CheckChinese(scripts, report);
            foreach (var r in report) Debug.Log("[StoryCheck] " + r);
            foreach (var e in errors) Debug.LogError("[StoryCheck] " + e);
            Debug.Log(errors.Count == 0
                ? $"[StoryCheck] PASSED: {files.Count} files, no errors."
                : $"[StoryCheck] FAILED: {errors.Count} error(s).");
            return errors.Count == 0;
        }

        /// <summary>Plays one entry down every choice path from a fresh case.</summary>
        static List<PathResult> Walk(DialogueScript s, string id, string entry, List<string> errors, List<string> report, string label, Action<CaseRuntime> prep = null)
        {
            var results = new List<PathResult>();
            var todo = new Queue<List<int>>();
            todo.Enqueue(new List<int>());
            var host = new FakeHost();
            int guard = 0;
            while (todo.Count > 0 && guard++ < MaxPaths)
            {
                var path = todo.Dequeue();
                var rt = id == null ? null : new CaseRuntime(null, s, id);
                if (rt != null) prep?.Invoke(rt);
                var runner = new DialogueRunner(s, rt, host);
                runner.Begin(entry);
                int step = 0, events = 0;
                bool loop = false;
                while (true)
                {
                    var ev = runner.Next();
                    if (++events > MaxEvents) { loop = true; break; }
                    if (ev.kind == DlgEventKind.End) break;
                    if (ev.kind != DlgEventKind.Choices) continue;
                    if (step < path.Count) { runner.Choose(path[step++]); continue; }
                    for (int i = 0; i < ev.choices.Count; i++) todo.Enqueue(new List<int>(path) { i });
                    goto next;
                }
                if (loop) errors.Add($"{label}/{entry}: path [{string.Join(",", path)}] never ends (loop?)");
                results.Add(new PathResult { choices = path, outcome = rt?.outcome ?? CaseOutcome.Pending, collected = rt?.collected ?? 0, events = events, loop = loop, flags = rt != null ? new HashSet<string>(rt.flags) : new HashSet<string>() });
                next:;
            }
            if (guard >= MaxPaths) report.Add($"warning: {label}/{entry}: stopped after {MaxPaths} paths");
            if (id != null)
            {
                var summary = results.GroupBy(r => r.outcome == CaseOutcome.Collected ? $"collected ${r.collected}" : r.outcome.ToString())
                                     .Select(g => $"{g.Count()}x {g.Key}");
                report.Add($"{label}/{entry}: {results.Count} path(s): {string.Join(", ", summary)}");
            }
            return results;
        }

        static void CheckDavid(Dictionary<string, DialogueScript> scripts, List<string> errors, List<string> report)
        {
            if (!scripts.TryGetValue("A_David", out var s)) { errors.Add("A_David.txt is missing"); return; }
            var expect = new Dictionary<string, int> { { "call", 3000 }, { "sms", 3000 }, { "visit", 2000 } };
            foreach (var kv in expect)
            {
                var results = Walk(s, "A", kv.Key, errors, new List<string>(), "A_David");
                if (results.Count == 0) { errors.Add($"A_David/{kv.Key}: no complete path"); continue; }
                foreach (var r in results)
                {
                    bool paid = r.outcome == CaseOutcome.Collected && r.collected == kv.Value;
                    bool spooked = kv.Key != "visit" && r.outcome == CaseOutcome.Pending && r.flags.Contains("spooked");
                    if (!paid && !spooked)
                        errors.Add($"A_David/{kv.Key}: path [{string.Join(",", r.choices)}] ends {r.outcome} ${r.collected}, expected collected ${kv.Value} (or spooked)");
                }
                if (kv.Key != "visit" && !results.Any(r => r.outcome == CaseOutcome.Collected))
                    errors.Add($"A_David/{kv.Key}: no path collects on the first contact");
                if (kv.Key == "visit") continue;
                // after a spooked hang-up, the next call or text pays in full
                var again = Walk(s, "A", kv.Key, errors, new List<string>(), "A_David", rt => rt.flags.Add("spooked"));
                foreach (var r in again)
                    if (r.outcome != CaseOutcome.Collected || r.collected != 3000)
                        errors.Add($"A_David/{kv.Key} after spooked: path [{string.Join(",", r.choices)}] ends {r.outcome} ${r.collected}, expected collected $3000");
            }
            var cost = new Dictionary<string, int> { { "call", 60 }, { "sms", 60 }, { "visit", 240 } };
            foreach (var kv in cost)
                if (s.CostOf(kv.Key, -1) != kv.Value) errors.Add($"A_David/{kv.Key}: @cost should be {kv.Value}");

            // the profile must change during a call
            var rt = new CaseRuntime(null, s, "A");
            var runner = new DialogueRunner(s, rt, new FakeHost());
            runner.Begin("call");
            for (int i = 0; i < MaxEvents; i++)
            {
                var ev = runner.Next();
                if (ev.kind == DlgEventKind.End) break;
                if (ev.kind == DlgEventKind.Choices) runner.Choose(0);
            }
            var reason = rt.GetFact("Reason for debt");
            if (reason == null || reason.state != FactState.KnownTrue || string.IsNullOrEmpty(reason.oldValue))
                errors.Add("A_David/call: 'Reason for debt' should be confirmed and show the old value struck through");
            if (!rt.flags.Contains("pressured")) errors.Add("A_David/call: first choice should set 'pressured'");
            report.Add($"A_David: call ends with Reason for debt = '{reason?.value}' (was '{reason?.oldValue}')");
        }

        static void CheckAssets(List<string> errors)
        {
            var debtors = AssetDatabase.FindAssets("t:DebtorProfileSO").Select(g => AssetDatabase.LoadAssetAtPath<DebtorProfileSO>(AssetDatabase.GUIDToAssetPath(g))).Where(d => d).ToList();
            foreach (var d in debtors)
            {
                if (!d.story) errors.Add($"debtor asset {d.name}: no story file");
                if (!d.portrait) errors.Add($"debtor asset {d.name}: no portrait");
            }
            if (debtors.Select(d => d.debtorId).Distinct().Count() != debtors.Count) errors.Add("two debtor assets share an id");
        }
    }
}
