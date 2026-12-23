using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TBC.Octagon.Editor
{
    /// <summary>Octagon Clash menu: open scenes, generate the native scene and material templates, build previews.
    /// Nothing here edits Build001 assets; the old "TBC Tools" menu is left exactly as it was.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class OctagonTools
    {
        public const string ScenePath = "Assets/Scenes/OctagonNative.unity";
        public const string Build001Scene = "Assets/Scenes/Build001.unity";
        public const string ResRoot = "Assets/TBC/Octagon/Resources/Octagon";
        public const string MatFolder = ResRoot + "/Materials";
        public const string DataPath = ResRoot + "/CombatData.json";
        public const string ControllerPath = "Assets/TBC/Octagon/Animation/OctagonFighter_Template.controller";
        public const string AppId = "com.christopherhoffmanfilms.octagonclash.unitypreview";
        public const string Version = "0.15.0";
        public const int BuildNumber = 15;
        public const string OutDir = "Builds/Build015";

        [MenuItem("Octagon Clash/Open Octagon Clash (Build 015)", priority = 1)]
        public static void OpenNative()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ScenePath)) GenerateAll();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Octagon Clash/Open Build 001 (regression baseline)", priority = 2)]
        public static void OpenBuild001()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Build001Scene);
        }

        [MenuItem("Octagon Clash/Validate Project", priority = 3)]
        public static void ValidateMenu() { Debug.Log(Validate(out bool ok)); if (!ok) Debug.LogError("Octagon validation found problems (see above)."); }

        public static string Validate(out bool ok)
        {
            bool good = true;
            var sb = new System.Text.StringBuilder("Octagon Clash validation\n");
            void Check(bool cond, string msg) { sb.Append(cond ? "  OK   " : "  FAIL ").Append(msg).Append('\n'); good &= cond; }
            Check(File.Exists(ScenePath), "native scene " + ScenePath);
            Check(File.Exists(Build001Scene), "Build001 regression scene " + Build001Scene);
            foreach (var n in MaterialLibrary.TemplateNames) Check(File.Exists(MatFolder + "/" + n + ".mat"), "material template " + n);
            var data = CombatData.Load();
            Check(data.moves.Length >= 16, "combat data moves: " + data.moves.Length);
            foreach (var m in data.moves) foreach (var c in m.chainsTo) Check(data.Move(c) != null, $"chain {m.id} -> {c}");
            foreach (var f in data.fighters)
            {
                bool has = Resources.Load<GameObject>(f.resource) != null;
                sb.Append("  INFO ").Append(f.name).Append(": ").Append(has ? "owner prefab found at Resources/" + f.resource : "no prefab (mannequin placeholder)").Append('\n');
            }
            ok = good;
            return sb.ToString();
        }

        [MenuItem("Octagon Clash/Setup/Generate Native Scene & Assets", priority = 40)]
        public static void GenerateAll()
        {
            Directory.CreateDirectory(MatFolder);
            AssetDatabase.Refresh();
            MakeTemplates();
            ExportData(false);
            Debug.Log("Octagon: " + OctagonArtPipeline.Build());
            Debug.Log("Octagon: " + OctagonArtPipeline.ApplyBranding());
            CreateScene(false);
            UpdateBuildSettings();
            ConfigureNativePlugins();
            AssetDatabase.SaveAssets();
            Debug.Log("Octagon: native scene and assets are ready. Open " + ScenePath + " and press Play.");
        }

        public const string IosHapticsPlugin = "Assets/TBC/Octagon/Plugins/iOS/OctagonHaptics.mm";

        /// <summary>The Taptic Engine bridge is Objective-C++ for the Xcode project only: iOS on, every other platform and the
        /// Editor off (Haptics.cs only declares its functions in iOS player builds).</summary>
        public static void ConfigureNativePlugins()
        {
            var pi = AssetImporter.GetAtPath(IosHapticsPlugin) as PluginImporter;
            if (pi == null) { Debug.LogWarning("Octagon: iOS haptics plugin not found at " + IosHapticsPlugin); return; }
            if (!pi.GetCompatibleWithAnyPlatform() && !pi.GetCompatibleWithEditor() && pi.GetCompatibleWithPlatform(BuildTarget.iOS)
                && !pi.GetCompatibleWithPlatform(BuildTarget.Android) && !pi.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64)) return;
            pi.SetCompatibleWithAnyPlatform(false);
            pi.SetCompatibleWithEditor(false);
            foreach (BuildTarget t in new[] { BuildTarget.Android, BuildTarget.StandaloneWindows, BuildTarget.StandaloneWindows64, BuildTarget.StandaloneOSX, BuildTarget.StandaloneLinux64, BuildTarget.WebGL })
                pi.SetCompatibleWithPlatform(t, false);
            pi.SetCompatibleWithPlatform(BuildTarget.iOS, true);
            pi.SaveAndReimport();
        }

        [MenuItem("Octagon Clash/Setup/Export Combat Data JSON (overwrite)", priority = 41)]
        public static void ExportDataOverwrite() => ExportData(true);

        static bool overwriteSilently;
        static void ExportData(bool overwrite)
        {
            overwriteSilently = false;
            if (File.Exists(DataPath) && !overwrite)
            {
                // data from an older build (e.g. Build 002's placeholder roster) is replaced so the Babylon roster appears
                var old = JsonUtility.FromJson<CombatData>(File.ReadAllText(DataPath));
                if (old != null && old.version >= CombatData.CurrentVersion) return;
                File.Copy(DataPath, DataPath + ".v" + (old != null ? old.version : 0) + ".bak", true);
                Debug.Log("Octagon: CombatData.json was version " + (old != null ? old.version : 0) + "; backed up and replaced with version " + CombatData.CurrentVersion + ".");
                overwrite = true; overwriteSilently = true;
            }
            if (File.Exists(DataPath) && !Application.isBatchMode && !overwriteSilently && !EditorUtility.DisplayDialog("Overwrite tuned data?", DataPath + " will be replaced with built-in defaults.", "Overwrite", "Cancel")) return;
            var json = JsonUtility.ToJson(CombatData.CreateDefault(), true);
            File.WriteAllText(DataPath, json);
            AssetDatabase.ImportAsset(DataPath);
        }

        static void MakeTemplates()
        {
            Make("OctagonLit", "Universal Render Pipeline/Lit", m => { });
            Make("OctagonLitInstanced", "Universal Render Pipeline/Lit", m => { m.enableInstancing = true; });
            Make("OctagonCutout", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .5f); m.SetFloat("_Cull", 0);
            });
            Make("OctagonUnlit", "Universal Render Pipeline/Unlit", m => { });
            Make("OctagonAdditive", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_ZWrite", 0);
            });
            // Build 004: particles (sweat, blood mist, camera flashes, dust) and lit transparent canvas stains
            Make("OctagonParticleAlpha", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            });
            Make("OctagonParticleAdditive", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_ZWrite", 0);
            });
            Make("OctagonLitTransparent", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            });
            // Build 011: the marks on a face (redness, bruises, cuts, blood) multiplied over the skin, so they darken every skin tone the way it would
            Make("OctagonMultiply", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 3); m.SetFloat("_ZWrite", 0);
            });
            // Build 011: wet blood on a face: lit, alpha blended with the shine faded by the alpha too (no shine where there is no blood)
            Make("OctagonWet", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_BlendModePreserveSpecular", 0);
            });
            MakeLookProfile();
        }

        /// <summary>The broadcast post-processing profile as an asset, so every effect it uses keeps its shader variants
        /// in device builds (URP strips post effects no profile uses). Runtime copies it and animates the copy.
        /// Build 007: URP counts an effect as used only while its strength is above zero, and every strength in here was zero. So no phone ever showed
        /// the lens kick, the colour fringe and the film grain; bloom and depth of field were kept only because two template profiles use them.
        /// The game sets the real values itself, so the ones in the asset don't change the picture: they are the mark that the effect is used.</summary>
        static void MakeLookProfile()
        {
            Profile(ResRoot + "/Look", "BroadcastProfile", (add, mark) =>
            {
                add(typeof(ColorAdjustments)); add(typeof(ShadowsMidtonesHighlights)); add(typeof(WhiteBalance)); add(typeof(Vignette));
                var tone = (Tonemapping)add(typeof(Tonemapping)); if (tone.mode.value == TonemappingMode.None) { tone.mode.value = TonemappingMode.ACES; mark(); }
                var dof = (DepthOfField)add(typeof(DepthOfField)); if (dof.mode.value == DepthOfFieldMode.Off) { dof.mode.value = DepthOfFieldMode.Gaussian; mark(); }
                void Used(VolumeParameter<float> p, float v) { if (p.value != 0) return; p.value = v; mark(); }
                Used(((Bloom)add(typeof(Bloom))).intensity, .5f);
                Used(((ChromaticAberration)add(typeof(ChromaticAberration))).intensity, .04f);
                Used(((LensDistortion)add(typeof(LensDistortion))).intensity, -.1f);
                Used(((FilmGrain)add(typeof(FilmGrain))).intensity, .12f);
                Used(((ScreenSpaceLensFlare)add(typeof(ScreenSpaceLensFlare))).intensity, .42f);
                Used(((MotionBlur)add(typeof(MotionBlur))).intensity, .3f);
            });
            // one profile marks one kind of bloom: this one (in the Editor folder, so it isn't shipped) keeps the fine bloom of the QUALITY preset
            Profile("Assets/TBC/Octagon/Editor", "KeepFineBloom", (add, mark) =>
            {
                var bloom = (Bloom)add(typeof(Bloom));
                if (bloom.intensity.value > 0 && bloom.highQualityFiltering.value) return;
                bloom.intensity.value = .62f; bloom.highQualityFiltering.value = true; mark();
            });
        }

        /// <summary>Makes a post-processing profile, or adds to it what it lacks: an existing one keeps its components and values (the owner may have tuned it).</summary>
        static void Profile(string folder, string name, Action<Func<Type, VolumeComponent>, Action> fill)
        {
            string path = folder + "/" + name + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            bool changed = false;
            if (profile == null)
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = name;
                AssetDatabase.CreateAsset(profile, path);
                changed = true;
            }
            fill(type =>
            {
                if (profile.TryGet(type, out VolumeComponent c)) return c;
                changed = true;
                c = profile.Add(type, false);
                c.name = type.Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }, () => changed = true);
            if (!changed) return;
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        static void Make(string name, string shader, Action<Material> setup)
        {
            string path = MatFolder + "/" + name + ".mat";
            if (File.Exists(path)) return; // never overwrite a template the owner may have tuned
            var s = Shader.Find(shader);
            if (s == null) { Debug.LogError("Octagon: shader not found: " + shader); return; }
            var m = new Material(s) { name = name };
            setup(m);
            try { BaseShaderGUI.SetMaterialKeywords(m); }
            catch (Exception e) { Debug.LogWarning("Octagon: could not validate keywords for " + name + ": " + e.Message); }
            if (name == "OctagonCutout") { m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest; }
            if (name == "OctagonAdditive" || name.StartsWith("OctagonParticle") || name == "OctagonLitTransparent" || name == "OctagonMultiply" || name == "OctagonWet") m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(m, path);
        }

        static void CreateScene(bool overwrite)
        {
            if (File.Exists(ScenePath) && !overwrite) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Octagon Native Fight (press Play)");
            go.AddComponent<OctagonFightDirector>();
            // Saved scene settings keep fog shader variants in device builds; ambient is set at runtime.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.018f, .022f, .032f);
            RenderSettings.fogStartDistance = 13f;
            RenderSettings.fogEndDistance = 34f;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Native scene first (default for the next preview); Build001 stays listed and enabled.</summary>
        static void UpdateBuildSettings()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("Octagon Clash/Assets/Create Animator Controller template", priority = 60)]
        public static void CreateControllerTemplate()
        {
            if (File.Exists(ControllerPath)) { Debug.Log("Octagon: controller template already exists at " + ControllerPath); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Attack", AnimatorControllerParameterType.Float);
            c.AddParameter("AttackPhase", AnimatorControllerParameterType.Float);
            c.AddParameter("Guard", AnimatorControllerParameterType.Bool);
            c.AddParameter("Down", AnimatorControllerParameterType.Bool);
            c.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            c.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            c.AddParameter("Mode", AnimatorControllerParameterType.Int);
            c.AddParameter("Stance", AnimatorControllerParameterType.Float);
            var sm = c.layers[0].stateMachine;
            foreach (var n in new[] { "Idle (assign clip)", "Locomotion (blend MoveX/MoveY)", "Strike (Attack index, AttackPhase)", "Guard", "Down" })
                sm.AddState(n);
            AssetDatabase.SaveAssets();
            Debug.Log("Octagon: created " + ControllerPath + ". Assign the owner's authorised clips, then put it on the model's Animator.");
        }

        [MenuItem("Octagon Clash/Assets/Save selected model as Clepto", priority = 61)] static void SaveClepto() => SaveSlot("Characters/Clepto");
        [MenuItem("Octagon Clash/Assets/Save selected model as TP", priority = 62)] static void SaveTP() => SaveSlot("Characters/TP");
        [MenuItem("Octagon Clash/Assets/Save selected model as Muay Thai partner", priority = 63)] static void SaveMT() => SaveSlot("Characters/SparringMuayThai");
        [MenuItem("Octagon Clash/Assets/Save selected model as Wrestler partner", priority = 64)] static void SaveWR() => SaveSlot("Characters/SparringWrestler");

        static void SaveSlot(string slot)
        {
            var selected = Selection.activeGameObject;
            if (selected == null) { EditorUtility.DisplayDialog("Select a calibrated model", "Select a model in the Hierarchy: 1 unit = 1 m, Y up, facing +Z, feet at the origin, Humanoid avatar.", "OK"); return; }
            string path = "Assets/TBC/Resources/" + slot + ".prefab"; // same Resources slots Build001 uses
            if (File.Exists(path) && !EditorUtility.DisplayDialog("Replace existing prefab?", path + " already exists and may be your working model.", "Replace", "Keep existing")) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = UnityEngine.Object.Instantiate(selected);
            temp.name = Path.GetFileNameWithoutExtension(path);
            temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try { PrefabUtility.SaveAsPrefabAsset(temp, path); } finally { UnityEngine.Object.DestroyImmediate(temp); }
            Debug.Log("Octagon: saved " + path);
        }

        // ------------------------------------------------------------ builds
        [MenuItem("Octagon Clash/Build/Android APK (Build 015)", priority = 80)] public static void AndroidRelease() => Build(BuildTarget.Android, false);
        [MenuItem("Octagon Clash/Build/Android APK (Build 015, Development + Profiler)", priority = 81)] public static void AndroidDev() => Build(BuildTarget.Android, true);
        [MenuItem("Octagon Clash/Build/Export iOS Xcode project (Build 015)", priority = 82)] public static void IOSRelease() => Build(BuildTarget.iOS, false);
        [MenuItem("Octagon Clash/Build/Export iOS Xcode project (Build 015, Development + Profiler)", priority = 83)] public static void IOSDev() => Build(BuildTarget.iOS, true);

        public static void Build(BuildTarget target, bool development)
        {
            if (!File.Exists(ScenePath)) GenerateAll();
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target)) throw new Exception("Install the " + target + " build module in Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                if (Application.isBatchMode) throw new Exception("Run Unity with -buildTarget " + target + ".");
                EditorUtility.DisplayDialog("Switch build target", "In File > Build Profiles switch to " + target + ", then run this menu again.", "OK");
                return;
            }
            var named = NamedBuildTarget.FromBuildTargetGroup(group);
            PlayerSettings.SetApplicationIdentifier(named, AppId);
            Debug.Log("Octagon: " + OctagonArtPipeline.ApplyBranding());
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = BuildNumber;
            PlayerSettings.iOS.buildNumber = BuildNumber.ToString();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // a thumb that slides over the edge of the screen in a fight doesn't leave the game: the first swipe from an edge is the game's, the second one iOS's
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            string suffix = development ? "-dev" : "";
            string output = target == BuildTarget.Android
                ? $"{OutDir}/OctagonClash-Build{BuildNumber:000}-{Version}{suffix}.apk"
                : $"{OutDir}/iOS-Xcode{suffix}";
            Directory.CreateDirectory(OutDir);
            if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = false;
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, target = target, locationPathName = output,
                options = development ? BuildOptions.Development | BuildOptions.ConnectWithProfiler : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
            // Build 008: the size of the file (an APK); BuildReport's totalSize is what went into it before compression, ten times as much
            string size = File.Exists(output) ? $"{new FileInfo(output).Length} bytes" : $"{report.summary.totalSize} bytes of content";
            string info = $"Octagon Clash {Version} (build {BuildNumber}{suffix}) {target}\nApp ID: {AppId}\nOutput: {Path.GetFullPath(output)}\nSize: {size}\nUnity: {Application.unityVersion}\nTime: {DateTime.Now:O}\n";
            if (File.Exists(output))
            {
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(output))
                    info += "SHA256: " + BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant() + "\n";
            }
            File.WriteAllText(OutDir + "/build-info" + (target == BuildTarget.iOS ? "-ios" : "-android") + suffix + ".txt", info);
            Debug.Log("Octagon build succeeded:\n" + info);
        }

        public static void BuildAndroidFromCommandLine() => Build(BuildTarget.Android, false);
        public static void ExportIOSFromCommandLine() => Build(BuildTarget.iOS, false);
    }
}
