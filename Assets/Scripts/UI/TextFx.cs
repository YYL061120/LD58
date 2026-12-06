using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace DebtJam.UI
{
    /// <summary>
    /// Animated emphasis in dialogue. Story lines can wrap words in
    ///   &lt;shake&gt;..&lt;/shake&gt;  jitter (fear, anger)
    ///   &lt;wave&gt;..&lt;/wave&gt;    a slow sine wave (sing-song, dizzy)
    ///   &lt;pop&gt;..&lt;/pop&gt;      gold, each letter lands big and settles (names, money, key facts)
    ///   &lt;big&gt;..&lt;/big&gt;      larger, lands hard and trembles (shouting)
    /// Prepare turns them into TMP link tags (plus colour / size where needed); this component, on the text that
    /// shows them, moves the letters inside those links every frame. Lines without them cost nothing.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TextFx : MonoBehaviour
    {
        public const string Gold = "#ffd35a", Amber = "#a8650a";   // amber reads on white paper and bubbles
        static readonly Regex Tags = new(@"<(/?)(shake|wave|pop|big)>", RegexOptions.IgnoreCase);

        /// <summary>Turns the story's effect tags into rich text TMP understands.</summary>
        public static string Prepare(string raw, string popColor = Gold)
        {
            if (string.IsNullOrEmpty(raw) || raw.IndexOf('<') < 0) return raw;
            return Tags.Replace(raw, m =>
            {
                bool close = m.Groups[1].Value == "/";
                switch (m.Groups[2].Value.ToLowerInvariant())
                {
                    case "pop": return close ? "</color></link>" : $"<link=\"fx:pop\"><color={popColor}>";
                    case "big": return close ? "</size></link>" : "<link=\"fx:big\"><size=135%>";
                    default: return close ? "</link>" : $"<link=\"fx:{m.Groups[2].Value.ToLowerInvariant()}\">";
                }
            });
        }

        /// <summary>The line with every tag (effect or rich text) removed, for logs and measuring.</summary>
        public static string Plain(string raw) => string.IsNullOrEmpty(raw) ? raw : Regex.Replace(raw, "<[^>]+>", "");

        public static TextFx Attach(TMP_Text t)
        {
            if (!t) return null;
            var fx = t.GetComponent<TextFx>();
            return fx ? fx : t.gameObject.AddComponent<TextFx>();
        }

        enum Kind { Shake, Wave, Pop, Big }
        struct Range { public Kind kind; public int first, count; }

        TMP_Text tmp;
        string lastText;
        bool hasFx;
        int seen;
        readonly List<Range> ranges = new();
        readonly List<float> revealed = new();

        void Awake() => tmp = GetComponent<TMP_Text>();

        /// <summary>Whether character i sits inside an effect that the typewriter should slow down for.</summary>
        public bool IsEmphasis(int i)
        {
            foreach (var r in ranges)
                if ((r.kind == Kind.Big || r.kind == Kind.Shake) && i >= r.first && i < r.first + r.count) return true;
            return false;
        }

        /// <summary>Reads the effect ranges of the current text (call after the mesh is up to date).</summary>
        public void Scan()
        {
            ranges.Clear();
            var ti = tmp.textInfo;
            for (int i = 0; i < ti.linkCount; i++)
            {
                var l = ti.linkInfo[i];
                string id = l.GetLinkID();
                if (!id.StartsWith("fx:")) continue;
                var kind = id == "fx:shake" ? Kind.Shake : id == "fx:wave" ? Kind.Wave : id == "fx:big" ? Kind.Big : Kind.Pop;
                ranges.Add(new Range { kind = kind, first = l.linkTextfirstCharacterIndex, count = l.linkTextLength });
            }
        }

        void LateUpdate()
        {
            if (!tmp) return;
            if (!ReferenceEquals(tmp.text, lastText))
            {
                lastText = tmp.text;
                hasFx = lastText != null && lastText.Contains("\"fx:");
                seen = 0;
                revealed.Clear();
                ranges.Clear();
                if (hasFx) { tmp.ForceMeshUpdate(); Scan(); }
            }
            if (!hasFx || ranges.Count == 0) return;

            tmp.ForceMeshUpdate();
            var ti = tmp.textInfo;
            float now = Time.unscaledTime;
            int visible = Mathf.Min(tmp.maxVisibleCharacters, ti.characterCount);
            while (revealed.Count < ti.characterCount) revealed.Add(-1);
            for (; seen < visible; seen++) revealed[seen] = now;

            foreach (var r in ranges)
            {
                for (int i = r.first; i < r.first + r.count && i < ti.characterCount; i++)
                {
                    var ci = ti.characterInfo[i];
                    if (!ci.isVisible || i >= visible) continue;
                    var verts = ti.meshInfo[ci.materialReferenceIndex].vertices;
                    int v = ci.vertexIndex;
                    Vector3 mid = (verts[v] + verts[v + 2]) / 2f;
                    float age = revealed[i] < 0 ? 99 : now - revealed[i];
                    Vector3 offset = Vector3.zero;
                    float scale = 1f;
                    float size = ci.pointSize / 44f;      // effects scale with the font size of the text
                    switch (r.kind)
                    {
                        case Kind.Shake:
                        {
                            int tick = Mathf.FloorToInt(now * 22f);
                            offset = new Vector3(Noise(i, tick) * 2.6f, Noise(i + 101, tick) * 2.6f, 0) * size;
                            break;
                        }
                        case Kind.Wave:
                            offset = new Vector3(0, Mathf.Sin(now * 6f + i * 0.55f) * 5f * size, 0);
                            break;
                        case Kind.Pop:
                            scale = Landing(age, 1.9f);
                            offset = new Vector3(0, Mathf.Sin(now * 3f + i * 0.4f) * 1.2f * size, 0);
                            break;
                        case Kind.Big:
                        {
                            scale = Landing(age, 2.4f);
                            int tick = Mathf.FloorToInt(now * 14f);
                            offset = new Vector3(Noise(i, tick) * 1.4f, Noise(i + 57, tick) * 1.4f, 0) * size;
                            break;
                        }
                    }
                    for (int k = 0; k < 4; k++)
                        verts[v + k] = mid + (verts[v + k] - mid) * scale + offset;
                }
            }
            tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        /// <summary>A letter that appears at `from` times its size and lands with a little bounce.</summary>
        static float Landing(float age, float from)
        {
            const float dur = 0.28f;
            if (age >= dur) return 1f;
            return Mathf.LerpUnclamped(from, 1f, Ease.OutBack(age / dur));
        }

        static float Noise(int i, int tick)
        {
            unchecked
            {
                int h = i * 73856093 ^ tick * 19349663;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return ((h & 0xffff) / 32767.5f) - 1f;
            }
        }
    }
}
