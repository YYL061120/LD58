using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DebtJam.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DebtJam.EditorTools
{
    /// <summary>
    /// Wires the Gameplay scene: managers, UI root, art, sounds, debtor assets and story files.
    /// Safe to run again at any time. Also runs headless: -executeMethod DebtJam.EditorTools.DebtlineSetup.SetupBatch
    /// </summary>
    public static class DebtlineSetup
    {
        public const string ScenePath = "Assets/Scenes/Gameplay.unity";
        const string DebtorDir = "Assets/Scripts/Gameplay/DebtorsRelatedThings/Debtors";
        const string StoryDir = "Assets/Story";
        const string Desk = "Assets/Art/工位相关图片/";
        const string People = "Assets/Art/人物照片/";
        const string Snd = "Assets/Sound Effect/soundeffe/";

        // id, story file, portrait file
        static readonly (string id, string file, string portrait)[] Debtors =
        {
            ("A", "A_David", "David noframe"),
            ("B", "B_Dale", "Dale noframe"),
            ("C", "C_Karl", "Karl noframe"),
            ("D", "D_Jabari", "Jarabi noframe"),
            ("E", "E_Declan", "Declan noframe"),
            ("F", "F_Josiah", "Josiah noframe"),
        };

        static readonly string[] ArtFolders = { "Assets/Art/工位相关图片", "Assets/Art/人物照片", "Assets/Art/场景照片", "Assets/Art/title三个", "Assets/Resources/Gen" };
        const string GenUI = "Assets/Resources/Gen/UI/";
        const string SlicesFile = "Assets/Art/Generated/ui_slices.txt";
        static readonly string[] ArtFiles = { "Assets/Art/house.png" };

        [MenuItem("Tools/Debtline/Set Up Gameplay Scene")]
        public static void SetupMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Setup();
            StoryCheck.Run();
        }

        public static void SetupBatch()
        {
            int code = 1;
            try
            {
                Setup();
                code = StoryCheck.Run() ? 0 : 1;
            }
            catch (Exception e) { Debug.LogException(e); }
            Debug.Log("[Setup] finished with exit code " + code);
            EditorApplication.Exit(code);
        }

        public static void Setup()
        {
            FixImporters();
            ChineseFont.Build();
            var debtors = PrepareDebtors();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var keep = new HashSet<string> { "Main Camera", "EventSystem", "GameManager" };
            foreach (var root in scene.GetRootGameObjects())
            {
                bool isLight = root.GetComponents<Component>().Any(c => c && c.GetType().Name == "Light2D");
                if (!keep.Contains(root.name) && !isLight)
                {
                    Debug.Log("[Setup] removing old scene object " + root.name);
                    Object.DestroyImmediate(root);
                }
            }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    int n = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                    if (n > 0) Debug.Log($"[Setup] removed {n} missing script(s) from {t.name}");
                }

            var gm = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "GameManager") ?? new GameObject("GameManager");
            var cases = Ensure<CaseManager>(gm);
            Ensure<GameClock>(gm);
            Ensure<MoneyManager>(gm);
            Ensure<ActionExecutor>(gm);
            var ui = Ensure<GameUIRoot>(gm);
            var flow = Ensure<GameFlow>(gm);

            cases.allDebtors = debtors;
            cases.storyFile = Need<TextAsset>(StoryDir + "/Story.txt");
            cases.storyFileZh = Need<TextAsset>(StoryDir + "/zh/Story.txt");
            cases.uiZh = Need<TextAsset>(StoryDir + "/zh/UI.txt");
            flow.ui = ui;
            AssignArt(ui.art);
            AssignSounds(ui.sounds);
            foreach (var c in new Component[] { cases, ui, flow }) EditorUtility.SetDirty(c);

            var es = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "EventSystem");
            if (!es)
            {
                es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
            else if (!es.GetComponent<UnityEngine.EventSystems.BaseInputModule>())
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            var cam = scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).FirstOrDefault(c => c);
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                EditorUtility.SetDirty(cam);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Gameplay scene is set up.");
        }

        static T Ensure<T>(GameObject go) where T : Component => go.GetComponent<T>() ? go.GetComponent<T>() : go.AddComponent<T>();

        static T Need<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!a) Debug.LogWarning($"[Setup] missing {typeof(T).Name} at {path}");
            return a;
        }

        // ---------------- art import settings ----------------
        /// <summary>9-slice borders for the generated UI kit, from ArtDrafts/ui/slices.json (copied by import_to_unity.py).</summary>
        static Dictionary<string, Vector4> ReadSlices()
        {
            var map = new Dictionary<string, Vector4>();
            if (!File.Exists(SlicesFile)) return map;
            foreach (var raw in File.ReadAllLines(SlicesFile))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 5) continue;
                // file order: left bottom right top; Unity spriteBorder is (left, bottom, right, top) too
                map[p[0]] = new Vector4(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            }
            return map;
        }

        static void FixImporters()
        {
            var slices = ReadSlices();
            var folders = ArtFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            var paths = AssetDatabase.FindAssets("t:Texture2D", folders).Select(AssetDatabase.GUIDToAssetPath).Concat(ArtFiles).Distinct();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in paths)
                {
                    if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                    ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                    string file = Path.GetFileNameWithoutExtension(p);
                    bool soft = file == "vignette";
                    bool small = Mathf.Max(w, h) <= 800 && !soft;
                    bool tiles = (p.Contains("/Gen/Drive/") && !p.Contains("/orig/")) || file == "scanlines";
                    bool changed = false;
                    void Set<TV>(TV now, TV want, Action<TV> apply) { if (!EqualityComparer<TV>.Default.Equals(now, want)) { apply(want); changed = true; } }
                    Set(ti.textureType, TextureImporterType.Sprite, v => ti.textureType = v);
                    Set(ti.spriteImportMode, SpriteImportMode.Single, v => ti.spriteImportMode = v);
                    Set(ti.mipmapEnabled, false, v => ti.mipmapEnabled = v);
                    Set(ti.alphaIsTransparency, true, v => ti.alphaIsTransparency = v);
                    Set(ti.textureCompression, TextureImporterCompression.Uncompressed, v => ti.textureCompression = v);
                    Set(ti.filterMode, small ? FilterMode.Point : FilterMode.Bilinear, v => ti.filterMode = v);
                    Set(ti.maxTextureSize, 2048, v => ti.maxTextureSize = v);
                    Set(ti.wrapMode, tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, v => ti.wrapMode = v);
                    if (p.StartsWith(GenUI))
                    {
                        var border = slices.TryGetValue(file, out var b) ? b : Vector4.zero;
                        Set(ti.spriteBorder, border, v => ti.spriteBorder = v);
                        var tset = new TextureImporterSettings();
                        ti.ReadTextureSettings(tset);
                        if (tset.spriteMeshType != SpriteMeshType.FullRect)
                        {
                            tset.spriteMeshType = SpriteMeshType.FullRect;   // needed for sliced and tiled images
                            ti.SetTextureSettings(tset);
                            changed = true;
                        }
                    }
                    var webgl = ti.GetPlatformTextureSettings("WebGL");
                    if (webgl.overridden) { webgl.overridden = false; ti.SetPlatformTextureSettings(webgl); changed = true; }
                    if (changed) { ti.SaveAndReimport(); Debug.Log("[Setup] reimported " + p); }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        // ---------------- debtor assets ----------------
        static List<DebtorProfileSO> PrepareDebtors()
        {
            var existing = AssetDatabase.FindAssets("t:DebtorProfileSO", new[] { DebtorDir })
                .Select(g => AssetDatabase.LoadAssetAtPath<DebtorProfileSO>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s).ToList();
            var result = new List<DebtorProfileSO>();
            foreach (var (id, file, portrait) in Debtors)
            {
                var so = existing.FirstOrDefault(s => s.debtorId == id);
                if (!so)
                {
                    so = ScriptableObject.CreateInstance<DebtorProfileSO>();
                    so.debtorId = id;
                    AssetDatabase.CreateAsset(so, $"{DebtorDir}/{file}.asset");
                }
                string path = AssetDatabase.GetAssetPath(so);
                if (Path.GetFileNameWithoutExtension(path) != file)
                {
                    string err = AssetDatabase.RenameAsset(path, file);
                    if (!string.IsNullOrEmpty(err)) Debug.LogWarning("[Setup] rename failed: " + err);
                }
                so.story = Need<TextAsset>($"{StoryDir}/{file}.txt");
                so.storyZh = Need<TextAsset>($"{StoryDir}/zh/{file}.txt");
                so.portrait = Need<Sprite>($"{People}{portrait}.png");
                EditorUtility.SetDirty(so);
                result.Add(so);
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        // ---------------- art & sound ----------------
        static void AssignArt(UIArt a)
        {
            a.font = Need<TMP_FontAsset>("Assets/Font_Pixel/Materials/ThaleahFat_TTF SDF.asset");
            a.titleBg = Need<Sprite>("Assets/Art/title三个/start bg.png");
            a.titleLogo = Need<Sprite>("Assets/Art/title三个/start title.png");
            a.titleButton = Need<Sprite>("Assets/Art/title三个/start button.png");
            a.desk = Need<Sprite>(Desk + "desk default_large.png");
            a.deskComputerHover = Need<Sprite>(Desk + "computer_large.png");
            a.deskPhoneHover = Need<Sprite>(Desk + "phone_large.png");
            a.deskKeysHover = Need<Sprite>(Desk + "car keys_large.png");
            a.deskPhonePickup = Need<Sprite>(Desk + "desk phone pick up_large.png");
            a.screen = Need<Sprite>(Desk + "screen_large.png");
            a.iconProfileHover = Need<Sprite>(Desk + "profile_large.png");
            a.iconMessageHover = Need<Sprite>(Desk + "message_large.png");
            a.iconReturnHover = Need<Sprite>(Desk + "return_large.png");
            a.chatLeft = Need<Sprite>(Desk + "chatbox left_large.png");
            a.chatRight = Need<Sprite>(Desk + "chatbox right_large.png");
            a.chatClose = Need<Sprite>(Desk + "chatbox button_large.png");
            a.profileWindow = Need<Sprite>(Desk + "profile.png");
            a.phoneBook = Need<Sprite>(Desk + "telephone choose_large.png");
            a.addressBook = Need<Sprite>(Desk + "address.png");
            a.boss = Need<Sprite>(People + "boss.png");
            a.defaultVisitBg = Need<Sprite>("Assets/Art/场景照片/house.png");
        }

        static void AssignSounds(UISounds s)
        {
            s.click = Need<AudioClip>(Snd + "UI/minimalist-button-hover-sound-effect-399749.mp3");
            s.hover = null;
            s.msgSend = Need<AudioClip>(Snd + "Phone/message-send-292621.mp3");
            s.msgReceive = Need<AudioClip>(Snd + "Phone/message-envoye-iphone-apple-391098.mp3");
            s.phonePickup = Need<AudioClip>(Snd + "Phone/phone-pick-up-46796.mp3");
            s.phoneRing = Need<AudioClip>(Snd + "Phone/phone-ringing-382734.mp3");
            s.phoneUnavailable = Need<AudioClip>(Snd + "Phone/unavailable-phone-192489.mp3");
            s.car = Need<AudioClip>(Snd + "UI/simple-whoosh-382724.mp3");
            s.dayChange = Need<AudioClip>(Snd + "UI/day_change.mp3");
            s.collect = Need<AudioClip>(Snd + "atmosphere/debt_collect_success.mp3");
            s.deadEnd = Need<AudioClip>(Snd + "atmosphere/debt_collect_fail.mp3");
            s.bgm = Need<AudioClip>(Snd + "BGM/breez hill 实际上.mp3");
            s.endBad = Need<AudioClip>(Snd + "BGM/Bad_end.mp3");
            s.endNormal = Need<AudioClip>(Snd + "BGM/median+end.mp3");
            s.door = Need<AudioClip>(Snd + "atmosphere/dorm-door-opening-6038.mp3");
            s.whoosh = Need<AudioClip>(Snd + "UI/simple-whoosh-382724.mp3");
            s.snap = Need<AudioClip>(Snd + "UI/sound-effects-finger-snap-with-reverb-113861.mp3");
            s.keyboard = Need<AudioClip>(Snd + "UI/keyboard.mp3");
            s.ambFactory = Need<AudioClip>(Snd + "atmosphere/automotive-factory-general-atmosphere-2-23970.mp3");
            s.ambApartment = Need<AudioClip>(Snd + "atmosphere/apartment-amb-76895.mp3");
        }

        // ---------------- WebGL build ----------------
        public static void BuildWebGLBatch()
        {
            int code = 1;
            try { code = BuildWebGL("Builds/Remake-WebGL") ? 0 : 1; }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        /// <summary>
        /// The build to upload to itch.io: zip the contents of the folder (index.html at the top). Brotli files (.br) need the
        /// server to say so in its headers; itch.io does, a plain local file server does not, so this one is not for local testing.
        /// </summary>
        public static void BuildItchBatch()
        {
            int code = 1;
            try { code = BuildWebGL("Builds/Debtline", release: true) ? 0 : 1; }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        public static bool BuildWebGL(string outDir, bool release = false)
        {
            PlayerSettings.WebGL.compressionFormat = release ? WebGLCompressionFormat.Brotli : WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = !release;
            PlayerSettings.runInBackground = true;
            PlayerSettings.productName = "Debtline";   // the browser tab title and the loader's product name
            PlayerSettings.defaultWebScreenWidth = 960;
            PlayerSettings.defaultWebScreenHeight = 720;
            // our own page: the cover art and a yellow bar while loading, then a 4:3 stage that fills the window
            if (System.IO.File.Exists("Assets/WebGLTemplates/Debtline/index.html")) PlayerSettings.WebGL.template = "PROJECT:Debtline";
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
                extraScriptingDefines = release ? new string[0] : new[] { "DEBTLINE_TEST" }   // the dev menu, see GameFlow.DevTools
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[Build] {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024f):0.0} MB");
            return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }
    }
}
