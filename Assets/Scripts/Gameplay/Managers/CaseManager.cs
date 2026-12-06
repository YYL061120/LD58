using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtJam
{
    /// <summary>Owns every debtor's live case and applies what conversations do to them.</summary>
    [DefaultExecutionOrder(-100)]
    public class CaseManager : MonoBehaviour, IDialogueHost
    {
        public static CaseManager I { get; private set; }

        [Header("Debtors, in roster order")]
        public List<DebtorProfileSO> allDebtors = new();

        [Header("Intro and ending scenes (Assets/Story/Story.txt)")]
        public TextAsset storyFile;

        [Header("Chinese (Assets/Story/zh): Story.txt's twin and the interface table UI.txt")]
        public TextAsset storyFileZh;
        public TextAsset uiZh;

        public readonly List<CaseRuntime> cases = new();
        public DialogueScript Story { get; private set; }

        /// <summary>Cases that became visible since the last DrainUnlocks call.</summary>
        readonly List<CaseRuntime> newlyUnlocked = new();

        public event Action OnCasesChanged;

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this;
            Build();
        }

        public void Build()
        {
            cases.Clear();
            newlyUnlocked.Clear();
            foreach (var so in allDebtors)
            {
                if (!so) continue;
                if (!so.story) { Debug.LogWarning($"[CaseManager] {so.name} has no story file, skipped"); continue; }
                var script = DialogueScript.Parse(so.story.text, so.story.name);
                foreach (var e in script.errors) Debug.LogError("[Story] " + e);
                cases.Add(new CaseRuntime(so, script));
            }
            foreach (var c in cases)
                foreach (var id in c.unlockAfter)
                    if (Get(id) == null) Debug.LogWarning($"[CaseManager] {c.id} unlocks after unknown id '{id}'");

            RefreshVisibility();
            newlyUnlocked.Clear();   // what is open at the start isn't news

            Story = DialogueScript.Parse(storyFile ? storyFile.text : "", storyFile ? storyFile.name : "Story");
            foreach (var e in Story.errors) Debug.LogError("[Story] " + e);
            LoadChinese();
            OnCasesChanged?.Invoke();
        }

        /// <summary>Builds the Chinese layer: the interface table first, then every story's Chinese twin.</summary>
        void LoadChinese()
        {
            Loc.Clear();
            if (uiZh) Loc.AddTable(uiZh.text);
            var problems = new List<string>();
            foreach (var c in cases)
                if (c.so && c.so.storyZh) Loc.AddStory(c.script, DialogueScript.Parse(c.so.storyZh.text, "zh/" + c.so.storyZh.name), problems);
            if (storyFileZh) Loc.AddStory(Story, DialogueScript.Parse(storyFileZh.text, "zh/" + storyFileZh.name), problems);
            foreach (var p in problems) Debug.LogWarning("[Story zh] " + p);
        }

        public CaseRuntime Get(string id) => cases.FirstOrDefault(c => c.id == id);
        public IEnumerable<CaseRuntime> Visible => cases.Where(c => c.visible);
        public bool AllResolved => cases.Count > 0 && cases.All(c => !c.IsOpen);

        /// <summary>A file appears once every case it depends on is resolved, whatever the outcome.</summary>
        void RefreshVisibility()
        {
            foreach (var c in cases)
            {
                if (c.visible) continue;
                bool ready = c.unlockAfter.All(id => { var dep = Get(id); return dep == null || !dep.IsOpen; });
                if (ready) { c.visible = true; newlyUnlocked.Add(c); }
            }
        }

        /// <summary>Development: re-checks which files are on the desk after the dev menu changed outcomes.</summary>
        public void DevRefreshVisibility() => RefreshVisibility();

        public List<CaseRuntime> DrainUnlocks()
        {
            var list = new List<CaseRuntime>(newlyUnlocked);
            newlyUnlocked.Clear();
            return list;
        }

        // ---------------- IDialogueHost ----------------
        public void Collect(CaseRuntime rt, int amount)
        {
            if (rt == null || !rt.IsOpen) return;
            amount = Mathf.Max(0, amount);
            rt.collected += amount;
            rt.outcome = CaseOutcome.Collected;
            MoneyManager.I?.Add(amount);
            RefreshVisibility();
            OnCasesChanged?.Invoke();
        }

        public void DeadEnd(CaseRuntime rt)
        {
            if (rt == null || !rt.IsOpen) return;
            rt.outcome = CaseOutcome.DeadEnd;
            RefreshVisibility();
            OnCasesChanged?.Invoke();
        }

        /// <summary>The player reported the file as a dead end and was right: it closes without money.</summary>
        public void WriteOff(CaseRuntime rt)
        {
            if (rt == null || !rt.IsOpen) return;
            rt.outcome = CaseOutcome.DeadEnd;
            rt.writtenOff = true;
            RefreshVisibility();
            OnCasesChanged?.Invoke();
        }

        public void CaseChanged(CaseRuntime rt) => OnCasesChanged?.Invoke();

        public string Interpolate(string text, CaseRuntime rt)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            var mm = MoneyManager.I;
            text = text.Replace("{total}", MoneyManager.Usd(mm ? mm.totalCollected : 0))
                       .Replace("{target}", MoneyManager.Usd(mm ? mm.Target : 0));
            if (rt != null)
                text = text.Replace("{name}", rt.displayName).Replace("{owed}", MoneyManager.Usd(rt.owed))
                           .Replace("{cut}", MoneyManager.Usd(mm ? mm.CutFor(rt) : 0));
            return text;
        }
    }
}
