using UnityEngine;

namespace DebtJam
{
    /// <summary>
    /// One debtor. Everything written (name, debt, profile entries, all dialogue) lives in the story file;
    /// this asset only links the id to its art and that file.
    /// </summary>
    [CreateAssetMenu(menuName = "DebtJam/Debtor Profile")]
    public class DebtorProfileSO : ScriptableObject
    {
        [Tooltip("A-F. Other story files refer to this id in @unlock lines.")]
        public string debtorId;
        public Sprite portrait;
        [Tooltip("Background shown during a home visit. Leave empty for a plain dark backdrop.")]
        public Sprite visitBackground;
        [Tooltip("Story file in Assets/Story (see the README there for the format).")]
        public TextAsset story;
    }
}
