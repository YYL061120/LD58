using System.Collections.Generic;

namespace DebtJam
{
    public enum DlgEventKind { Line, Notice, Choices, End, Stage }
    public enum LineRole { Npc, Player, System }

    public class DlgChoice
    {
        public int index;
        public string label;
    }

    public class DlgEvent
    {
        public DlgEventKind kind;
        public LineRole role;
        public string speaker;           // display name ("" for narration)
        public string text;
        public List<DlgChoice> choices;
        public string cmd;               // Stage: bg / show / hide / call / sfx / shake / wait. Notice: collect / deadend / fact / blur / fakefact / phone / address
        public string arg;               // the command's argument (Notice: amount, profile key, number or address)
    }

    /// <summary>What dialogue commands are allowed to touch outside the case itself.</summary>
    public interface IDialogueHost
    {
        void Collect(CaseRuntime rt, int amount);
        void DeadEnd(CaseRuntime rt);
        void CaseChanged(CaseRuntime rt);
        string Interpolate(string text, CaseRuntime rt);
    }

    /// <summary>
    /// Walks one conversation. Pull-based: the view calls Next() to get the next thing to show,
    /// and Choose() when the player picks an option. Commands run silently between lines.
    /// </summary>
    public class DialogueRunner
    {
        public const string PlayerSpeaker = "Me";
        const int MaxSteps = 2000;

        readonly DialogueScript script;
        readonly CaseRuntime rt;
        readonly IDialogueHost host;
        readonly Queue<DlgEvent> pending = new();

        DialogueNode node;
        int pc;
        List<Stmt> offered;          // choices currently shown
        bool ended;

        public string LastNode => node?.id;
        public bool Ended => ended;

        public DialogueRunner(DialogueScript script, CaseRuntime rt, IDialogueHost host)
        {
            this.script = script; this.rt = rt; this.host = host;
        }

        public bool Begin(string entry)
        {
            node = script.GetNode(entry);
            pc = 0; ended = node == null; offered = null; pending.Clear();
            return node != null;
        }

        public DlgEvent Next()
        {
            if (pending.Count > 0) return pending.Dequeue();
            if (ended || node == null) return Finish();
            if (offered != null) return ChoicesEvent();

            for (int guard = 0; guard < MaxSteps; guard++)
            {
                if (pending.Count > 0) return pending.Dequeue();
                if (ended) return Finish();
                if (pc >= node.stmts.Count) return Finish();

                var st = node.stmts[pc];
                switch (st.kind)
                {
                    case StmtKind.Line:
                        pc++;
                        return LineEvent(st);

                    case StmtKind.Goto:
                        pc++;
                        if (st.flag == null || FlagHolds(st.flag, st.negate)) Jump(st.target);
                        break;

                    case StmtKind.Command:
                        pc++;
                        Run(st);
                        break;

                    case StmtKind.Choice:
                        offered = new List<Stmt>();
                        while (pc < node.stmts.Count && node.stmts[pc].kind == StmtKind.Choice)
                        {
                            var c = node.stmts[pc++];
                            if (c.flag == null || FlagHolds(c.flag, c.negate)) offered.Add(c);
                        }
                        if (offered.Count == 0) { offered = null; return Finish(); }
                        return ChoicesEvent();
                }
            }
            UnityEngine.Debug.LogError($"[Dialogue] {script.sourceName}: too many steps (loop?) at node '{node?.id}'");
            return Finish();
        }

        public void Choose(int index)
        {
            if (offered == null || index < 0 || index >= offered.Count) return;
            var c = offered[index];
            offered = null;
            pending.Enqueue(new DlgEvent { kind = DlgEventKind.Line, role = LineRole.Player, speaker = PlayerSpeaker, text = Say(c.say) });
            Jump(c.target);
        }

        void Jump(string target)
        {
            if (target == DialogueScript.End) { ended = true; return; }
            node = script.GetNode(target);
            pc = 0;
            if (node == null) ended = true;
        }

        DlgEvent ChoicesEvent()
        {
            var list = new List<DlgChoice>();
            for (int i = 0; i < offered.Count; i++) list.Add(new DlgChoice { index = i, label = Say(offered[i].text) });
            return new DlgEvent { kind = DlgEventKind.Choices, choices = list };
        }

        DlgEvent Finish()
        {
            ended = true;
            return new DlgEvent { kind = DlgEventKind.End };
        }

        DlgEvent LineEvent(Stmt st)
        {
            var role = st.speaker == null || st.speaker == "System" ? LineRole.System
                     : st.speaker == PlayerSpeaker ? LineRole.Player : LineRole.Npc;
            return new DlgEvent
            {
                kind = DlgEventKind.Line, role = role,
                speaker = role == LineRole.System ? "" : st.speaker,
                text = Say(st.text)
            };
        }

        /// <summary>Text kept in the case (facts): English, placeholders filled.</summary>
        string Text(string s) => host != null ? host.Interpolate(s, rt) : s;
        /// <summary>Text shown on screen: in the player's language, placeholders filled.</summary>
        string Say(string s) => Text(Loc.T(s));

        bool FlagHolds(string flag, bool negate)
        {
            bool has = rt != null && rt.flags.Contains(flag);
            return negate ? !has : has;
        }

        void Notice(string text, string cmd, string arg = null) =>
            pending.Enqueue(new DlgEvent { kind = DlgEventKind.Notice, role = LineRole.System, speaker = "", text = text, cmd = cmd, arg = arg });

        void Run(Stmt st)
        {
            string arg = st.text;
            switch (st.cmd)
            {
                case "end": ended = true; return;
                case "cost": return; // read before the action starts, see DialogueScript.CostOf
            }
            if (System.Array.IndexOf(DialogueScript.StageCommands, st.cmd) >= 0)
            {
                // staging is for the view only and also works in story scripts
                pending.Enqueue(new DlgEvent { kind = DlgEventKind.Stage, cmd = st.cmd, arg = arg });
                return;
            }
            if (rt == null) return; // story scripts (intro / endings) have no case to change

            switch (st.cmd)
            {
                case "collect":
                {
                    int amount = int.TryParse(arg, out int a) ? a : rt.owed;
                    if (rt.outcome != CaseOutcome.Pending) return;
                    host?.Collect(rt, amount);
                    Notice(Loc.F("+{0} collected", $"${amount:n0}"), "collect", amount.ToString());
                    return;
                }
                case "deadend":
                    if (rt.outcome != CaseOutcome.Pending) return;
                    host?.DeadEnd(rt);
                    Notice(Loc.T("Case closed: dead end"), "deadend");
                    return;
                case "fact":
                case "blur":
                case "fakefact":
                {
                    if (!DialogueScript.SplitFact(arg, out var key, out var val)) return;
                    var state = st.cmd == "fact" ? FactState.KnownTrue : st.cmd == "blur" ? FactState.Unknown : FactState.Fake;
                    if (rt.SetFact(key, Text(val), state)) Notice(Loc.F("Profile updated: {0}", Loc.T(key)), st.cmd, key);
                    break;
                }
                case "phone":
                    rt.phone = arg;
                    if (rt.SetFact("Phone", arg, FactState.KnownTrue)) Notice(Loc.F("New number: {0}", arg), "phone", arg);
                    break;
                case "address":
                    rt.address = arg;
                    if (rt.SetFact("Address", arg, FactState.KnownTrue)) Notice(Loc.F("New address: {0}", Loc.T(arg)), "address", arg);
                    break;
                case "nophone": rt.phone = null; break;
                case "noaddress": rt.address = null; break;
                case "set": if (arg.Length > 0) rt.flags.Add(arg); break;
                case "unset": rt.flags.Remove(arg); break;
            }
            host?.CaseChanged(rt);
        }
    }
}
