using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DebtJam.EditorTools
{
    /// <summary>
    /// Builds the Chinese font: a static TextMeshPro atlas holding only the characters the game uses (every character
    /// in Assets/Story/zh and in the scripts), hung under the pixel font as its fallback. The source is Fusion Pixel Font
    /// 12px (OFL, github.com/TakWolf/fusion-pixel-font), cut down to GB2312 plus what the game uses; it draws every glyph
    /// on a 12-pixel grid, so Chinese sits with the pixel lettering. Static means the source font stays out of the build.
    /// Runs with Tools > Debtline > Set Up Gameplay Scene, so new Chinese text is covered.
    /// </summary>
    public static class ChineseFont
    {
        const string Dir = "Assets/Font_Pixel/Chinese";
        const string SourcePath = Dir + "/FusionPixel-12px-zh_hans-Subset.ttf";
        const string AssetPath = Dir + "/FusionPixel SDF.asset";
        const string Name = "FusionPixel SDF";
        const string PixelFontPath = "Assets/Font_Pixel/Materials/ThaleahFat_TTF SDF.asset";
        /// <summary>The font's pixel is 1/12 of its em: sampling at 48 makes every font pixel exactly 4 atlas pixels.</summary>
        const int Sampling = 48, Padding = 6, AtlasSize = 2048;
        /// <summary>Chinese glyphs drawn at this share of the pixel font's size, so a line of both reads evenly.</summary>
        const float Scale = 0.94f;

        [MenuItem("Tools/Debtline/Rebuild Chinese Font")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            var pixel = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelFontPath);
            if (!source || !pixel) { Debug.LogWarning("[ChineseFont] missing " + (source ? PixelFontPath : SourcePath)); return; }

            string chars = UsedCharacters();
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (!fa)
            {
                fa = TMP_FontAsset.CreateFontAsset(source, Sampling, Padding, GlyphRenderMode.SDFAA, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
                fa.name = Name;
                AssetDatabase.CreateAsset(fa, AssetPath);
                fa.atlasTextures[0].name = Name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = Name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            else
            {
                fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;   // brings the source font back for the rebuild
                fa.ClearFontAssetData(true);
            }

            fa.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing))
                Debug.LogWarning($"[ChineseFont] {missing.Length} character(s) not in the font or the atlas is full: {missing.Substring(0, Mathf.Min(60, missing.Length))}");

            var face = fa.faceInfo;
            face.scale = Scale;
            fa.faceInfo = face;
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fa);
            foreach (var t in fa.atlasTextures) if (t) EditorUtility.SetDirty(t);

            if (pixel.fallbackFontAssetTable == null) pixel.fallbackFontAssetTable = new List<TMP_FontAsset>();
            // drop an earlier Chinese font (deleted or replaced) from the fallbacks
            if (pixel.fallbackFontAssetTable.RemoveAll(f => !f || (f != fa && AssetDatabase.GetAssetPath(f).StartsWith(Dir))) > 0)
                EditorUtility.SetDirty(pixel);
            if (!pixel.fallbackFontAssetTable.Contains(fa))
            {
                pixel.fallbackFontAssetTable.Insert(0, fa);
                EditorUtility.SetDirty(pixel);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ChineseFont] {fa.characterTable.Count} characters in {AssetPath}");
        }

        /// <summary>Everything outside plain ASCII in the Chinese story files, the UI table and the scripts, plus ASCII itself.</summary>
        static string UsedCharacters()
        {
            var set = new HashSet<char>();
            for (char c = ' '; c <= '~'; c++) set.Add(c);
            foreach (char c in "，。！？、：；“”‘’（）《》…—·￥【】「」～") set.Add(c);
            var files = Directory.GetFiles("Assets/Story/zh", "*.txt", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories));
            foreach (var f in files)
                foreach (char c in File.ReadAllText(f, Encoding.UTF8))
                    if (c > '~' && c != '\uFEFF' && !char.IsControl(c) && !char.IsSurrogate(c)) set.Add(c);   // FEFF: a file's BOM
            return new string(set.OrderBy(c => c).ToArray());
        }
    }
}
