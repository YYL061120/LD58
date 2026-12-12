using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>
    /// Looks up the generated art and sounds under Assets/Resources/Gen by key, so story files can name
    /// a background or a character without anyone wiring it in the Inspector.
    /// Every lookup may return null: callers keep a plain fallback so a missing file never breaks a scene.
    /// </summary>
    public static class GameArt
    {
        const string Root = "Gen/";
        static readonly Dictionary<string, Object> cache = new();

        static T Load<T>(string path) where T : Object
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (cache.TryGetValue(path, out var o)) return o as T;
            var a = Resources.Load<T>(path);
            cache[path] = a;
            return a;
        }

        /// <summary>400x300 location painting: dorm, warehouse, apartment, willow, store, exchange, office, ending_good...</summary>
        public static Sprite Scene(string key) => Load<Sprite>(Root + "Scenes/" + Norm(key));

        /// <summary>400x300 standing figure drawn to sit 1:1 on a scene. Falls back from "dale_angry" to "dale".</summary>
        public static Sprite Figure(string key, string pose = null)
        {
            key = Norm(key);
            if (!string.IsNullOrEmpty(pose))
            {
                var p = Load<Sprite>(Root + "Figures/" + key + "_" + Norm(pose));
                if (p) return p;
            }
            return Load<Sprite>(Root + "Figures/" + key);
        }

        /// <summary>320x240 framed portrait for the phone screen.</summary>
        public static Sprite Portrait(string key) => Load<Sprite>(Root + "Portraits/" + Norm(key));

        /// <summary>UI kit sprite (9-sliced where it has borders).</summary>
        public static Sprite UI(string name) => Load<Sprite>(Root + "UI/" + name);

        /// <summary>
        /// A sound by key. A recording dropped into Resources/Recorded under the same name (grumble.wav, hmm.wav...)
        /// wins over the generated one, so a real take replaces a synthesised sound without touching code.
        /// </summary>
        public static AudioClip Sound(string key)
        {
            var rec = Load<AudioClip>("Recorded/" + Norm(key));
            return rec ? rec : Load<AudioClip>(Root + "Audio/" + Norm(key));
        }

        static readonly Dictionary<string, int> turns = new();

        /// <summary>
        /// Sound(key), taking turns with its other takes (grumble, grumble_2, grumble_3...) when there are any, so a
        /// cue heard twice in one scene is not the same take twice.
        /// </summary>
        public static AudioClip SoundTurn(string key)
        {
            var first = Sound(key);
            if (!first) return null;
            int takes = 1;
            while (takes < 8 && Sound(key + "_" + (takes + 1))) takes++;
            if (takes == 1) return first;
            turns.TryGetValue(key, out int t);
            turns[key] = t + 1;
            int i = t % takes;
            return i == 0 ? first : Sound(key + "_" + (i + 1));
        }

        public static Sprite[] Frames(string folder)
        {
            var all = Resources.LoadAll<Sprite>(Root + folder);
            System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
            return all;
        }

        static string Norm(string key) => (key ?? "").Trim().ToLowerInvariant().Replace(' ', '_');

        /// <summary>Character key from a display name: "Mr. Dale Cooper" -> "dale".</summary>
        public static string KeyOf(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "";
            foreach (var w in displayName.Split(' ', '.'))
                if (w.Length > 2 && w != "Mr" && w != "Mrs" && w != "Ms") return w.ToLowerInvariant();
            return displayName.ToLowerInvariant();
        }

        /// <summary>Puts a UI-kit sprite on an Image, sliced if it has borders. Returns false (and leaves the image alone) if missing.</summary>
        public static bool Skin(Image img, string name, Color? tint = null)
        {
            var s = UI(name);
            if (!img || !s) return false;
            img.sprite = s;
            img.type = s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = tint ?? Color.white;
            return true;
        }
    }
}
