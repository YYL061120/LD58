using System.Collections.Generic;

namespace DebtJam
{
    public class Fact
    {
        public string key;
        public string value;
        public string oldValue;      // shown struck through after a correction
        public FactState state;
    }

    /// <summary>Live state of one debtor's case. Built from the header of the debtor's story file.</summary>
    public class CaseRuntime
    {
        public readonly DebtorProfileSO so;
        public readonly DialogueScript script;

        public string id;
        public string displayName;
        public int owed;
        public string note;
        public readonly List<string> unlockAfter = new();

        public string phone;
        public string address;

        public bool visible;
        public CaseOutcome outcome = CaseOutcome.Pending;
        public int collected;

        public readonly List<Fact> facts = new();
        public readonly HashSet<string> flags = new();
        public readonly List<ActionType> history = new();

        public bool HasPhone => !string.IsNullOrWhiteSpace(phone);
        public bool HasAddress => !string.IsNullOrWhiteSpace(address);
        public bool IsOpen => outcome == CaseOutcome.Pending;

        public CaseRuntime(DebtorProfileSO so, DialogueScript script, string fallbackId = "?")
        {
            this.so = so; this.script = script;
            id = so ? so.debtorId : fallbackId;
            displayName = id;
            foreach (var st in script.header) ApplyHeader(st);
        }

        void ApplyHeader(Stmt st)
        {
            string a = st.text;
            switch (st.cmd)
            {
                case "name": displayName = a; break;
                case "owed": int.TryParse(a.Replace(",", "").Replace("$", ""), out owed); break;
                case "note": note = string.IsNullOrEmpty(note) ? a : note + "\n" + a; break;
                case "unlock":
                    foreach (var part in a.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries))
                        unlockAfter.Add(part.Trim());
                    break;
                case "phone": phone = a; SetFact("Phone", a, FactState.KnownTrue); break;
                case "address": address = a; SetFact("Address", a, FactState.KnownTrue); break;
                case "fact":
                case "blur":
                case "fakefact":
                    if (DialogueScript.SplitFact(a, out var k, out var v))
                        SetFact(k, v, st.cmd == "fact" ? FactState.KnownTrue : st.cmd == "blur" ? FactState.Unknown : FactState.Fake, initial: true);
                    break;
                case "set": flags.Add(a); break;
            }
        }

        public Fact GetFact(string key)
        {
            foreach (var f in facts) if (string.Equals(f.key, key, System.StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        /// <summary>Returns true if anything visible changed.</summary>
        public bool SetFact(string key, string value, FactState state, bool initial = false)
        {
            var f = GetFact(key);
            if (f == null)
            {
                facts.Add(new Fact { key = key, value = value, state = state });
                return true;
            }
            if (f.value == value && f.state == state) return false;
            if (!initial && !string.IsNullOrEmpty(f.value) && f.value != value) f.oldValue = f.value;
            f.value = value;
            f.state = state;
            return true;
        }
    }
}
