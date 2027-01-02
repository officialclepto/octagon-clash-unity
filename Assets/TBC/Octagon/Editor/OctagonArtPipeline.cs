using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Import rules for the owner's art:
    /// - Art/Fighters/&lt;key&gt;/&lt;key&gt;.fbx: the Babylon build's fighter GLBs converted to FBX (Blender 4.2, see Docs/Art-Provenance.md),
    ///   imported as Humanoid so every Mixamo clip plays on every fighter.
    /// - Art/Animations/*.fbx: the owner's Mixamo downloads, Humanoid, each with a mirrored copy ("_M") for southpaw / other-hand use.
    /// - Resources/Octagon/UI: sprites for menus and HUD. Arena textures keep mipmaps.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class OctagonArtImport : AssetPostprocessor
    {
        public const string Root = "Assets/TBC/Octagon/Art/";
        public const string FighterDir = Root + "Fighters/";
        public const string AnimDir = Root + "Animations/";
        public const string IconDir = Root + "Icons/";
        public const string UiDir = "Assets/TBC/Octagon/Resources/Octagon/UI/";

        static readonly HashSet<string> Loops = new HashSet<string>
        {
            "Fight_Idle", "Mma_Idle", "Fight_Idle_Live", "Boxing", // Build 018: the living idle (Cascadeur)
            "Breathing_Idle", "Step_Forward", "Step_Backward", "Step_Left", "Step_Right",
            "Walking", "Walking_Backwards", "Walk_Forward", "Stunned", "Dizzy_Idle", "Elbow_Punching", "Cheering", "Standing", "Waving",
            // Build 015: the owner's new takes (Tools/meshy_rig_to_fbx.py) that end where they begin
            "Walk_Stride", "Idle_Gesture", "Idle_Casual", "Ready_Stance"
        };
        // falls, takedowns and get-ups keep their travel in the pose; everything else stays in place (the sim owns position)
        static readonly HashSet<string> BakeTravel = new HashSet<string>
        {
            "Knocked_Down", "Livershot_Knockdown", "Knocked_Out", "Getting_Up", "Sweep_Fall", "Leg_Sweep", "Takedown_Attacker",
            "Takedown_Victim", "Crouch_To_Stand", "Head_Hit", "Hit_To_Body", "Stunned",
            "Walk_Forward", // walks on the spot: keeps the sway of the hips over the feet
            // Build 015: the new walk (put on the spot in Blender), the get-up, the second head hit (like the first), and the takes whose
            // travel Tools/meshy_rig_to_fbx.py took out (@inplace, @flat, @still). Left out of this list, Unity takes the travel out by the
            // centre of mass instead, which drags the hips 0.11-0.16 m against a swinging leg (the clips015 lab measures it)
            "Walk_Stride", "Kip_Up", "Head_Hit__2", "Flying_Knee", "Roundhouse_Kick__2", "Roundhouse_Kick__spin"
        };

        /// <summary>Build 015: the takes of the rebuilt fighters (Tools/meshy_rig_to_fbx.py takes) and the model each came with. A skin-less FBX
        /// gives Unity no rest pose: it made each take's avatar on the take's first frame (it put the arms in a T, but the legs stayed as the
        /// take starts: a fight stance, a kick's chamber, the walk's swinging foot), and every leg then moved from that wrong start: the new
        /// walk's right foot never went flat (the feet015 lab). OctagonArtPipeline.Build puts each on the T-pose of its model.</summary>
        public static readonly Dictionary<string, string> RebuiltTakes = new Dictionary<string, string>
        {
            ["Downed_Roll"] = "clepto", ["Duck_Under"] = "clepto", ["Flying_Knee"] = "clepto", ["Head_Hit__2"] = "clepto", ["Idle_Casual"] = "clepto",
            ["Idle_Gesture"] = "clepto", ["Roundhouse_Kick__2"] = "clepto", ["Step_Punch"] = "clepto", ["Victory__2"] = "clepto", ["Walk_Stride"] = "clepto",
            ["Kip_Up"] = "tp", ["Ready_Stance"] = "tp", ["Jumping_Head_Kick"] = "tp", ["Roundhouse_Kick__spin"] = "tp", ["Shadow_Punch"] = "tp"
        };

        // Raising this re-imports every model and texture in the project (packages too), so only when settings change for assets
        // already imported. Build 015 kept 3: the import rules it changed are for files new in Build 015.
        public override uint GetVersion() => 3;
        string P => assetPath.Replace('\\', '/');

        void OnPreprocessModel()
        {
            bool fighter = P.StartsWith(FighterDir), anim = P.StartsWith(AnimDir);
            if (!fighter && !anim) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.useFileScale = true;
            mi.isReadable = fighter; // Build 011: the face layer reads a fighter's mesh (where the face is, and the swelling); the clips' meshes stay unread
            bool belt = Path.GetFileNameWithoutExtension(P) == "belt";
            if (belt) { mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false; mi.isReadable = true; return; } // ChampionBelt bends it round the waist
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; // Mixamo clip FBX files keep their T-pose rest, so each builds its own avatar
            mi.importAnimation = anim;
            mi.optimizeGameObjects = false;
            if (fighter) mi.importBlendShapes = false;
        }

        /// <summary>Build 015: the fingers of a humanoid hand as Unity names them ("Left Index Proximal").</summary>
        public static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        public static readonly string[] Joints = { "Proximal", "Intermediate", "Distal" };

        /// <summary>Build 015: the bodies made before the rebuilt models have no finger bones, only the end of the middle finger under each
        /// hand. <see cref="OctagonArtPipeline.GiveFingers"/> writes Clepto's thirty finger bones, fitted to each hand, into their avatars
        /// (the .fbx.meta); this puts the bones themselves into the model, under the hands, before Unity builds the avatar from it. Nothing
        /// is skinned to them (the glove covers the hand), but every clip's fingers move them now, and the glove follows.</summary>
        void OnPostprocessMeshHierarchy(GameObject root)
        {
            if (!P.StartsWith(FighterDir)) return;
            var hd = ((ModelImporter)assetImporter).humanDescription;
            if (hd.human == null || hd.skeleton == null) return;
            var mapped = new Dictionary<string, string>();
            foreach (var hb in hd.human) mapped[hb.humanName] = hb.boneName;
            var rest = new Dictionary<string, SkeletonBone>();
            foreach (var b in hd.skeleton) if (!rest.ContainsKey(b.name)) rest[b.name] = b;
            var named = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (!named.ContainsKey(t.name)) named[t.name] = t;
            int made = 0;
            foreach (var side in new[] { "Left", "Right" })
            {
                if (!mapped.TryGetValue(side + "Hand", out var handName) || !named.TryGetValue(handName, out var hand)) continue;
                // the file's units against the avatar's (both metres in these models)
                float unit = rest.TryGetValue(handName, out var hr) && hr.position.sqrMagnitude > 1e-12f ? hand.localPosition.magnitude / hr.position.magnitude : 1f;
                foreach (var finger in Fingers)
                {
                    var parent = hand;
                    foreach (var joint in Joints)
                    {
                        if (!mapped.TryGetValue(side + " " + finger + " " + joint, out var name)) break;
                        if (!named.TryGetValue(name, out var t))
                        {
                            if (!rest.TryGetValue(name, out var bone)) break;
                            t = new GameObject(name).transform;
                            t.SetParent(parent, false);
                            t.localPosition = bone.position * unit; t.localRotation = bone.rotation; t.localScale = bone.scale;
                            named[name] = t;
                            made++;
                        }
                        parent = t;
                    }
                }
            }
            if (made > 0) Debug.Log($"Octagon: {Path.GetFileNameWithoutExtension(P)} gets {made} finger bones (Clepto's, fitted to its hands)");
        }

        /// <summary>Build 007: the fighter models came with separate vertex normals on every texture island, up to 90° apart at one spot, which
        /// drew hard-edged patches on noses, ears, arms and backs.</summary>
        void OnPostprocessModel(GameObject g)
        {
            if (!P.StartsWith(FighterDir)) return;
            foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.sharedMesh != null) SmoothSeams(smr.sharedMesh);
        }

        /// <summary>Vertices that share a spot get one normal: the angle-weighted sum of all faces there. Sides more than 100° apart (a
        /// hem, the rim of a glove) stay apart. Tools/mend_seams.py fits the light maps to the same sum. Returns the corners moved.</summary>
        public static int SmoothSeams(Mesh mesh)
        {
            var p = mesh.vertices; var n = mesh.normals; var t = mesh.tangents; var tri = mesh.triangles;
            if (n.Length != p.Length) return 0;
            float Corner(Vector3 x, Vector3 y) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(x, y) / Mathf.Max(1e-20f, x.magnitude * y.magnitude), -1f, 1f));
            var sum = new Vector3[p.Length];
            for (int i = 0; i < tri.Length; i += 3)
            {
                int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                Vector3 ab = p[b] - p[a], bc = p[c] - p[b], ca = p[a] - p[c], face = Vector3.Cross(ab, -ca);
                float size = face.magnitude; // Vector3.normalized gives up on triangles this small
                if (size < 1e-16f) continue;
                face /= size;
                sum[a] += face * Corner(ab, -ca); sum[b] += face * Corner(bc, -ab); sum[c] += face * Corner(ca, -bc);
            }
            float grid = 1e6f / Mathf.Max(1e-6f, mesh.bounds.size.magnitude), limit = Mathf.Cos(100f * Mathf.Deg2Rad);
            var spots = new Dictionary<Vector3Int, List<int>>();
            for (int v = 0; v < p.Length; v++)
            {
                var key = Vector3Int.RoundToInt(p[v] * grid);
                if (!spots.TryGetValue(key, out var at)) spots[key] = at = new List<int>(4);
                at.Add(v);
            }
            int moved = 0;
            var old = (Vector3[])n.Clone();
            foreach (var at in spots.Values)
            {
                if (at.Count < 2) continue;
                foreach (int v in at)
                {
                    var m = Vector3.zero;
                    foreach (int u in at) if (Vector3.Dot(old[u], old[v]) > limit) m += sum[u];
                    float size = m.magnitude;
                    if (size < 1e-6f) continue;
                    n[v] = m / size;
                    if (Vector3.Dot(n[v], old[v]) < .9998f) moved++;
                    if (t.Length != p.Length) continue;
                    Vector3 side = t[v]; side -= n[v] * Vector3.Dot(n[v], side);
                    if (side.sqrMagnitude > 1e-6f) { side.Normalize(); t[v] = new Vector4(side.x, side.y, side.z, t[v].w); }
                }
            }
            mesh.normals = n;
            if (t.Length == p.Length) mesh.tangents = t;
            return moved;
        }

        void OnPreprocessAnimation()
        {
            if (!P.StartsWith(AnimDir)) return;
            var mi = (ModelImporter)assetImporter;
            var defs = mi.defaultClipAnimations;
            if (defs == null || defs.Length == 0) return;
            string name = Path.GetFileNameWithoutExtension(P);
            ModelImporterClipAnimation Make(bool mirror)
            {
                var c = defs[0];
                var d = new ModelImporterClipAnimation
                {
                    name = mirror ? name + "_M" : name, takeName = c.takeName, firstFrame = c.firstFrame, lastFrame = c.lastFrame,
                    loopTime = Loops.Contains(name), loopPose = false, mirror = mirror,
                    lockRootRotation = true, keepOriginalOrientation = true,
                    lockRootHeightY = true, keepOriginalPositionY = true,
                    lockRootPositionXZ = BakeTravel.Contains(name), keepOriginalPositionXZ = true,
                    wrapMode = Loops.Contains(name) ? WrapMode.Loop : WrapMode.ClampForever
                };
                return d;
            }
            mi.clipAnimations = new[] { Make(false), Make(true) };
        }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(P);
            if (P.StartsWith(FighterDir))
            {
                ti.textureType = n.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !n.EndsWith("_metal_smooth") && !n.EndsWith("_normal");
                ti.flipGreenChannel = n == "belt_normal"; // the one map that came green-down: its raised letters were lit from below
                ti.maxTextureSize = 2048; // Build 015: the rebuilt fighters' maps are 2048 (the older ones are 1024 and stay so)
                ti.mipmapEnabled = true;
                ti.anisoLevel = 2;
                return;
            }
            if (P.StartsWith(UiDir))
            {
                bool arena = n == "mat" || n == "crowd" || n == "postpad" || n == "banner" || n == "board" || n.StartsWith("card_");
                ti.textureType = arena ? TextureImporterType.Default : TextureImporterType.Sprite;
                if (!arena) { ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.alphaIsTransparency = true; }
                else { ti.mipmapEnabled = true; ti.anisoLevel = 4; }
                ti.wrapMode = n == "crowd" || n == "banner" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.maxTextureSize = n == "mat" ? 2048 : n == "title_bg" || n == "select_bg" ? 2048 : 1024;
                ti.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            if (P.StartsWith(IconDir))
            {
                ti.textureType = n.StartsWith("Splash") ? TextureImporterType.Sprite : TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 2048;
            }
        }
    }

    /// <summary>Build 005 fix: the menu theme streams (never fully decoded in memory) as Vorbis on every platform.</summary>
    public sealed class OctagonAudioImport : AssetPostprocessor
    {
        public const string AudioDir = "Assets/TBC/Octagon/Resources/Octagon/Audio/";
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(AudioDir)) return;
            var ai = (AudioImporter)assetImporter;
            // Build 016: the recorded hits are short and many play at once: in memory, mono, ready the moment a punch lands
            bool hit = assetPath.Replace('\\', '/').Contains("/Audio/Hits/");
            ai.forceToMono = hit;
            ai.loadInBackground = !hit;
            var s = ai.defaultSampleSettings;
            s.loadType = hit ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = .7f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            ai.defaultSampleSettings = s;
        }
    }

    /// <summary>Builds materials, character prefabs, the belt prop and the animation library (with measured clip timing).</summary>
    public static class OctagonArtPipeline
    {
        public const string CharacterDir = "Assets/TBC/Octagon/Resources/Octagon/Characters/";
        public const string PropDir = "Assets/TBC/Octagon/Resources/Octagon/Props/";
        public const string LibraryPath = "Assets/TBC/Octagon/Resources/Octagon/AnimLibrary.asset";
        public const string ReferenceCharacter = "clepto";

        [MenuItem("Octagon Clash/Setup/Build Fighters and Animations", priority = 21)]
        public static void BuildMenu()
        {
            var report = Build();
            Debug.Log("Octagon: " + report);
            EditorUtility.DisplayDialog("Octagon Clash", report, "OK");
        }

        public static string Build()
        {
            EnsureFolder(CharacterDir.TrimEnd('/'));
            EnsureFolder(PropDir.TrimEnd('/'));
            var lines = new List<string>();
            var chars = new List<OctagonAnimLibrary.CharacterInfo>();
            GameObject belt = null;
            if (!AssetDatabase.IsValidFolder(OctagonArtImport.FighterDir.TrimEnd('/'))) return "No fighters in " + OctagonArtImport.FighterDir;
            GiveFingers(lines); // Build 015
            foreach (var dir in AssetDatabase.GetSubFolders(OctagonArtImport.FighterDir.TrimEnd('/')).OrderBy(d => d))
            {
                string key = Path.GetFileName(dir);
                // Build 008: Clepto keeps one look (the cap and the locs); his second model stays in Art/ but is no longer built into the game
                if (key == "chris") { lines.Add("chris: retired (Clepto has one look)"); continue; }
                string fbx = dir + "/" + key + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { lines.Add(key + ": no FBX"); continue; }
                var mat = BuildMaterial(dir, key);
                if (key == "belt")
                {
                    belt = SavePrefab(model, mat, PropDir + "belt.prefab", false, out _, out _);
                    lines.Add("belt: prop prefab");
                    continue;
                }
                var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
                if (avatar == null || !avatar.isHuman || !avatar.isValid) { lines.Add(key + ": avatar not humanoid/valid, skipped"); continue; }
                var prefab = SavePrefab(model, mat, CharacterDir + key + ".prefab", true, out float height, out string note);
                chars.Add(new OctagonAnimLibrary.CharacterInfo { key = key, prefab = prefab, height = height });
                lines.Add($"{key}: humanoid, {height:0.00} m{note}");
            }

            var clips = new List<OctagonAnimLibrary.ClipInfo>();
            int healed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { OctagonArtImport.AnimDir.TrimEnd('/') }))
            {
                // every clip builds its own avatar from its T-pose rest; reset any importer left on another setup
                var mi = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if (mi == null || mi.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel && mi.clipAnimations.Length == 2) continue;
                mi.sourceAvatar = null;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.SaveAndReimport();
                healed++;
            }
            if (healed > 0) lines.Add("clips: re-imported " + healed + " with their own avatars");
            // Build 015: each take of a rebuilt fighter on the T-pose of its model (see OctagonArtImport.RebuiltTakes). The take's root is
            // the model's armature node (the same axes), so every bone of the same name takes the model's rest as it is.
            int rested = 0;
            foreach (var kv in OctagonArtImport.RebuiltTakes)
            {
                var mi = AssetImporter.GetAtPath(OctagonArtImport.AnimDir + kv.Key + ".fbx") as ModelImporter;
                var model = AssetImporter.GetAtPath(OctagonArtImport.FighterDir + kv.Value + "/" + kv.Value + ".fbx") as ModelImporter;
                if (mi == null || model == null) { lines.Add("clips: no take " + kv.Key + " or no model " + kv.Value + " for it"); continue; }
                var hd = mi.humanDescription;
                var rest = OnRest(hd.skeleton, model.humanDescription.skeleton, out int copied);
                if (rest == null) { lines.Add($"clips: {kv.Key} shares only {copied} bones with {kv.Value}'s model"); continue; }
                if (SameRest(rest, hd.skeleton)) continue;
                hd.skeleton = rest;
                mi.humanDescription = hd;
                mi.SaveAndReimport();
                rested++;
            }
            if (rested > 0) lines.Add($"clips: {rested} takes of the rebuilt fighters put on their models' T-pose");
            var refChar = chars.FirstOrDefault(c => c.key == ReferenceCharacter) ?? chars.FirstOrDefault();
            if (refChar != null && AssetDatabase.IsValidFolder(OctagonArtImport.AnimDir.TrimEnd('/')))
            {
                var inst = (GameObject)Object.Instantiate(refChar.prefab);
                inst.hideFlags = HideFlags.HideAndDontSave;
                inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
                var animator = inst.GetComponentInChildren<Animator>();
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { OctagonArtImport.AnimDir.TrimEnd('/') }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string name = Path.GetFileNameWithoutExtension(path);
                    var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                    var clip = all.FirstOrDefault(c => c.name == name);
                    var mirror = all.FirstOrDefault(c => c.name == name + "_M");
                    if (clip == null) { lines.Add(name + ": no clip"); continue; }
                    var info = new OctagonAnimLibrary.ClipInfo { name = name, clip = clip, mirror = mirror, length = clip.length, loop = clip.isLooping };
                    Analyse(animator, info);
                    if (info.loop) info.groundPace = GroundPace(animator, clip);
                    clips.Add(info);
                }
                Object.DestroyImmediate(inst);
                lines.Add($"{clips.Count} clips analysed on {refChar.key}");
            }

            var lib = AssetDatabase.LoadAssetAtPath<OctagonAnimLibrary>(LibraryPath);
            if (lib == null) { lib = ScriptableObject.CreateInstance<OctagonAnimLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
            lib.characters = chars.ToArray();
            lib.clips = clips.OrderBy(c => c.name).ToArray();
            lib.belt = belt;
            lib.buildNote = "Built " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " · " + chars.Count + " fighters · " + clips.Count + " clips";
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            OctagonAnimLibrary.ClearCache();
            return lib.buildNote + "\n" + string.Join("\n", lines);
        }

        static Material BuildMaterial(string dir, string key)
        {
            string path = dir + "/" + key + "_Mat.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + key + "_albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + key + "_normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + key + "_metal_smooth.png");
            mat.SetTexture("_BaseMap", albedo); mat.SetColor("_BaseColor", Color.white);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            if (ms != null)
            {
                mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                // Build 005 fix: skin at .85 x the gloss map (up to x1.2 more with sweat) read as plastic; the belt stays polished
                mat.SetFloat("_Smoothness", key == "belt" ? .85f : .62f); mat.SetFloat("_SmoothnessTextureChannel", 0);
            }
            else mat.SetFloat("_Smoothness", .35f);
            if (key == "belt") { mat.SetFloat("_Cull", 0); mat.doubleSidedGI = true; }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject SavePrefab(GameObject model, Material mat, string path, bool humanoid, out float height, out string note)
        {
            note = "";
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var m = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < m.Length; i++) m[i] = mat;
                r.sharedMaterials = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = true; smr.quality = SkinQuality.Bone4; }
            }
            height = 0;
            if (humanoid)
            {
                var an = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
                an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.runtimeAnimatorController = null;
                var b = new Bounds();
                bool any = false;
                foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mb = r.sharedMesh != null ? r.sharedMesh.bounds : new Bounds();
                    var wb = TransformBounds(r.transform, mb);
                    if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
                }
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                height = any ? b.max.y - Mathf.Min(0, b.min.y) : 0;
                if (head != null && (height < .8f || height > 2.6f)) { height = head.position.y / .87f; note = " (height from head bone)"; }
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            return prefab;
        }

        static Bounds TransformBounds(Transform t, Bounds b)
        {
            var c = b.center; var e = b.extents;
            var res = new Bounds(t.TransformPoint(c), Vector3.zero);
            for (int i = 0; i < 8; i++)
                res.Encapsulate(t.TransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
            return res;
        }

        /// <summary>
        /// Samples the clip on the reference fighter at 60 Hz. The effector is the hand/foot/knee that travels furthest from its
        /// first-frame position relative to the hips; impact = its peak displacement; start/end = where it leaves/returns to guard.
        /// </summary>
        /// <summary>Build 015: strikes whose take the name hint cannot read, measured in Blender (Tools/meshy_rig_to_fbx.py): the owner's
        /// flying knee opens in the air, and its trailing leg tucking up moves further than the knee does. Effector, start, impact,
        /// end (seconds into the clip).</summary>
        static readonly Dictionary<string, (OctagonAnimLibrary.Effector effector, float start, float impact, float end)> Timed =
            new Dictionary<string, (OctagonAnimLibrary.Effector, float, float, float)>
            {
                { "Flying_Knee", (OctagonAnimLibrary.Effector.LeftKnee, 0f, .27f, .95f) }, // the lead knee at its highest; landed on both feet
            };

        static void Analyse(Animator animator, OctagonAnimLibrary.ClipInfo info)
        {
            var graph = PlayableGraph.Create("Octagon clip analysis");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "a", animator);
            var p = AnimationClipPlayable.Create(graph, info.clip);
            p.SetApplyFootIK(false);
            output.SetSourcePlayable(p);
            var root = animator.transform;
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            var hips = B(HumanBodyBones.Hips);
            Transform[] eff = { B(HumanBodyBones.LeftHand), B(HumanBodyBones.RightHand), B(HumanBodyBones.LeftFoot), B(HumanBodyBones.RightFoot), B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.RightLowerLeg) };
            OctagonAnimLibrary.Effector[] kinds = { OctagonAnimLibrary.Effector.LeftHand, OctagonAnimLibrary.Effector.RightHand, OctagonAnimLibrary.Effector.LeftFoot,
                OctagonAnimLibrary.Effector.RightFoot, OctagonAnimLibrary.Effector.LeftKnee, OctagonAnimLibrary.Effector.RightKnee };
            int n = Mathf.Max(2, Mathf.CeilToInt(info.length * 60f) + 1);
            var rel = new Vector3[eff.Length, n];
            Vector3 lf0 = Vector3.zero, rf0 = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                p.SetTime(Mathf.Min(info.length, i / 60f));
                graph.Evaluate(0);
                Vector3 h = root.InverseTransformPoint(hips.position);
                for (int e = 0; e < eff.Length; e++) rel[e, i] = root.InverseTransformPoint(eff[e].position) - h;
                if (i == 0) { lf0 = root.InverseTransformPoint(eff[2].position); rf0 = root.InverseTransformPoint(eff[3].position); }
            }
            graph.Destroy();
            info.leftLead = lf0.z > rf0.z;
            if (Timed.TryGetValue(info.name, out var tm))
            {
                info.effector = tm.effector; info.start = tm.start; info.impact = tm.impact; info.end = Mathf.Min(info.length, tm.end);
                int te = System.Array.IndexOf(kinds, tm.effector), ti = Mathf.Clamp(Mathf.RoundToInt(tm.impact * 60f), 0, n - 1);
                if (te >= 0) { var tr = rel[te, ti]; info.reach = new Vector2(tr.x, tr.z).magnitude; }
                return;
            }
            // limb hint from the clip name: punches/elbows/blocks/hits are hands, kicks/sweeps are legs, knees are knees/feet
            string nm = OctagonAnimLibrary.BaseName(info.name); // "Lead_Jab__2" is analysed like "Lead_Jab"
            bool legs = nm.Contains("Kick") || nm.Contains("Sweep") || nm.Contains("Knee");
            bool hands = !legs && (nm.Contains("Punch") || nm.Contains("Jab") || nm.Contains("Cross") || nm.Contains("Hook") || nm.Contains("Uppercut") ||
                                   nm.Contains("Elbow") || nm.Contains("Block") || nm.Contains("Boxing") || nm.Contains("Taunt") || nm.Contains("Wav") || nm.Contains("Cheer"));
            int best = -1; float bestPeak = 0;
            for (int e = 0; e < eff.Length; e++)
            {
                if (hands && e >= 2) continue;
                if (legs && e < 2) continue;
                float peak = 0;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, (rel[e, i] - rel[e, 0]).magnitude);
                if (e >= 4) peak *= .8f;
                if (peak > bestPeak) { bestPeak = peak; best = e; }
            }
            if (best < 0 || bestPeak < .12f) { info.effector = OctagonAnimLibrary.Effector.None; info.start = 0; info.impact = info.length * .5f; info.end = info.length; return; }
            info.effector = kinds[best];
            int imp = 0; float m = 0;
            for (int i = 0; i < n; i++) { float d = (rel[best, i] - rel[best, 0]).magnitude; if (d > m) { m = d; imp = i; } }
            int s = imp; while (s > 0 && (rel[best, s - 1] - rel[best, 0]).magnitude > m * .15f) s--;
            int en = imp; while (en < n - 1 && (rel[best, en + 1] - rel[best, 0]).magnitude > m * .22f) en++;
            info.start = s / 60f; info.impact = imp / 60f; info.end = Mathf.Min(info.length, en / 60f + .05f);
            var r = rel[best, imp]; info.reach = new Vector2(r.x, r.z).magnitude;
        }

        /// <summary>Build 015: the bodies not rebuilt yet (the roster's other seven and the five create-a-fighter bodies), which get the finger
        /// bones of the rebuilt Clepto. A rebuilt model brings its own: when one comes in, its old bone map is cleared (Docs/New-Models.md)
        /// and Unity maps its fingers, so this leaves it alone.</summary>
        public static readonly string[] FingerlessBodies =
            { "ben", "blake", "cf_ath", "cf_fem", "cf_heavy", "cf_lean", "cf_mid", "hayden", "james", "joseph", "justus", "shane" };

        /// <summary>Build 015: writes Clepto's thirty finger bones into the avatar of each of <see cref="FingerlessBodies"/> that has none,
        /// fitted to its hand: placed in the frame the glove takes from a hand without fingers (the knuckles on along the forearm, the back
        /// of the hand up in the T-pose) and scaled so that the middle finger ends where the model's own marker does. So the glove sits as
        /// it did, at the same size, and now follows the fingers. Each body given them is imported again (OctagonArtImport adds the bones).</summary>
        static int GiveFingers(List<string> lines)
        {
            string fbx = OctagonArtImport.FighterDir + ReferenceCharacter + "/" + ReferenceCharacter + ".fbx";
            var src = AssetImporter.GetAtPath(fbx) as ModelImporter;
            var srcModel = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (src == null || srcModel == null) { lines.Add("fingers: no " + ReferenceCharacter + " model to take the hands from"); return 0; }
            var template = new HandTemplate[2];
            for (int s = 0; s < 2; s++)
                if ((template[s] = HandTemplate.Of(srcModel, src.humanDescription, s)) == null)
                {
                    lines.Add($"fingers: {ReferenceCharacter}'s {(s == 0 ? "left" : "right")} hand has no fingers to copy");
                    return 0;
                }
            int given = 0;
            foreach (var key in FingerlessBodies)
            {
                string path = OctagonArtImport.FighterDir + key + "/" + key + ".fbx";
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (mi == null || model == null) continue;
                var hd = mi.humanDescription;
                if (hd.human == null || hd.human.Length == 0 || hd.skeleton == null || hd.human.Any(h => HandTemplate.IsFinger(h.humanName))) continue;
                var human = hd.human.ToList();
                var skeleton = hd.skeleton.ToList();
                string why = null;
                for (int s = 0; s < 2 && why == null; s++) why = template[s].FitTo(model, human, skeleton, s);
                if (why != null) { lines.Add($"fingers: {key}: {why}"); continue; }
                hd.human = human.ToArray();
                hd.skeleton = skeleton.ToArray();
                mi.humanDescription = hd;
                mi.SaveAndReimport();
                given++;
            }
            if (given > 0) lines.Add($"fingers: {given} bodies given {ReferenceCharacter}'s finger bones");
            return given;
        }

        /// <summary>Build 015: one hand's fifteen finger bones (thumb, index, middle, ring, little; each proximal, intermediate, distal) in
        /// the frame the glove takes from a hand without fingers (+Z on along the forearm, +Y up, in the T-pose), positions over the length
        /// to the middle fingertip as the glove measures it (past the last joint by .85 of the last bone).</summary>
        sealed class HandTemplate
        {
            /// <summary>Mixamo's names: under "mixamorig:LeftHand" the new bones are "mixamorig:LeftHandIndex1" and so on.</summary>
            static readonly string[] MixamoFingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
            static readonly System.Reflection.FieldInfo ParentName = typeof(SkeletonBone).GetField("parentName",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            readonly Vector3[] at = new Vector3[15];
            readonly Quaternion[] turn = new Quaternion[15];

            public static bool IsFinger(string humanName) =>
                humanName != null && (humanName.EndsWith("Proximal") || humanName.EndsWith("Intermediate") || humanName.EndsWith("Distal"));

            static Quaternion Frame(Vector3 hand, Vector3 fore)
            {
                Vector3 axis = (hand - fore).normalized;
                return Quaternion.LookRotation(axis, Vector3.ProjectOnPlane(Vector3.up, axis).normalized);
            }

            static Transform Find(Transform t, string name)
            {
                if (string.IsNullOrEmpty(name)) return null;
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
                return null;
            }

            static string Bone(IEnumerable<HumanBone> human, string humanName)
            {
                foreach (var h in human) if (h.humanName == humanName) return h.boneName;
                return null;
            }

            /// <summary>The hand of a model with fingers (null if any finger bone is missing).</summary>
            public static HandTemplate Of(GameObject model, HumanDescription hd, int side)
            {
                string sideName = side == 0 ? "Left" : "Right";
                var root = model.transform;
                var hand = Find(root, Bone(hd.human, sideName + "Hand"));
                var fore = Find(root, Bone(hd.human, sideName + "LowerArm"));
                if (hand == null || fore == null) return null;
                Vector3 Pos(Transform x) => root.InverseTransformPoint(x.position);
                var bones = new Transform[15];
                for (int f = 0; f < 5; f++)
                    for (int j = 0; j < 3; j++)
                        if ((bones[3 * f + j] = Find(root, Bone(hd.human, sideName + " " + OctagonArtImport.Fingers[f] + " " + OctagonArtImport.Joints[j]))) == null) return null;
                Vector3 h = Pos(hand), mid = Pos(bones[7]), last = Pos(bones[8]);
                float tip = (last + (last - mid) * .85f - h).magnitude;
                if (tip < 1e-4f) return null;
                var inv = Quaternion.Inverse(Frame(h, Pos(fore)));
                var t = new HandTemplate();
                for (int i = 0; i < 15; i++)
                {
                    t.at[i] = inv * (Pos(bones[i]) - h) / tip;
                    t.turn[i] = inv * (Quaternion.Inverse(root.rotation) * bones[i].rotation);
                }
                return t;
            }

            /// <summary>Adds this hand's fingers to a model's avatar (bone map and rest pose), fitted to its hand on that side. Null when done,
            /// else why not.</summary>
            public string FitTo(GameObject model, List<HumanBone> human, List<SkeletonBone> skeleton, int side)
            {
                string sideName = side == 0 ? "Left" : "Right";
                var root = model.transform;
                string handName = Bone(human, sideName + "Hand");
                var hand = Find(root, handName);
                var fore = Find(root, Bone(human, sideName + "LowerArm"));
                if (hand == null || fore == null) return $"no {sideName.ToLowerInvariant()} hand or forearm";
                int at = skeleton.FindIndex(b => b.name == handName);
                if (at < 0) return handName + " is not in the avatar's skeleton";
                Vector3 h = root.InverseTransformPoint(hand.position);
                Quaternion handRot = Quaternion.Inverse(root.rotation) * hand.rotation;
                float scale = Mathf.Max(1e-6f, hand.lossyScale.x / Mathf.Max(1e-6f, root.lossyScale.x));
                var frame = Frame(h, root.InverseTransformPoint(fore.position));
                // the model's own hand: from the wrist to the farthest bone under it (the end of the middle finger), as the glove measures it
                float reach = 0f;
                foreach (var c in hand.GetComponentsInChildren<Transform>(true))
                    if (c != hand) reach = Mathf.Max(reach, (root.InverseTransformPoint(c.position) - h).magnitude);
                if (reach < .05f) return $"its {sideName.ToLowerInvariant()} hand is only {reach * 100f:0.0} cm long";
                var added = new List<SkeletonBone>();
                for (int f = 0; f < 5; f++)
                {
                    string parent = handName;
                    Vector3 parentAt = h;
                    Quaternion parentRot = handRot;
                    for (int j = 0; j < 3; j++)
                    {
                        int i = 3 * f + j;
                        string name = handName + MixamoFingers[f] + (j + 1);
                        if (Find(root, name) != null || skeleton.Any(b => b.name == name)) return "it already has a bone named " + name;
                        Vector3 p = h + frame * (this.at[i] * reach);
                        Quaternion r = frame * turn[i];
                        object bone = new SkeletonBone
                        {
                            name = name,
                            position = Quaternion.Inverse(parentRot) * (p - parentAt) / scale,
                            rotation = Quaternion.Inverse(parentRot) * r,
                            scale = Vector3.one,
                        };
                        ParentName?.SetValue(bone, parent);
                        added.Add((SkeletonBone)bone);
                        human.Add(new HumanBone
                        {
                            boneName = name,
                            humanName = sideName + " " + OctagonArtImport.Fingers[f] + " " + OctagonArtImport.Joints[j],
                            limit = new HumanLimit { useDefaultValues = true },
                        });
                        parent = name; parentAt = p; parentRot = r;
                    }
                }
                skeleton.InsertRange(at + 1, added);
                return null;
            }
        }

        /// <summary>Build 015: a take's skeleton with the model's rest on every bone the two share (the roots, named after their files, keep theirs).</summary>
        static SkeletonBone[] OnRest(SkeletonBone[] take, SkeletonBone[] model, out int copied)
        {
            copied = 0;
            if (take == null || model == null || take.Length == 0 || model.Length == 0) return null;
            var byName = new Dictionary<string, SkeletonBone>();
            foreach (var b in model) if (!byName.ContainsKey(b.name)) byName[b.name] = b;
            var rest = (SkeletonBone[])take.Clone();
            for (int i = 0; i < rest.Length; i++)
            {
                if (!byName.TryGetValue(rest[i].name, out var m)) continue;
                rest[i].position = m.position; rest[i].rotation = m.rotation; rest[i].scale = m.scale;
                copied++;
            }
            return copied >= 50 ? rest : null; // the 59 bones of the rig less the leaves; a take of another rig shares next to none
        }

        static bool SameRest(SkeletonBone[] a, SkeletonBone[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i].name != b[i].name || (a[i].position - b[i].position).sqrMagnitude > 1e-10f || Quaternion.Angle(a[i].rotation, b[i].rotation) > .01f) return false;
            return true;
        }

        /// <summary>
        /// The speed a clip that walks on the spot has to be moved at: how fast its planted foot (toes on the floor) slides back
        /// under the body, in metres per second for Animator.humanScale = 1. About 0 for an idle.
        /// </summary>
        static float GroundPace(Animator animator, AnimationClip clip)
        {
            var graph = PlayableGraph.Create("Octagon ground pace");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "a", animator);
            var p = AnimationClipPlayable.Create(graph, clip);
            p.SetApplyFootIK(true); // as the walkers play it
            output.SetSourcePlayable(p);
            var root = animator.transform;
            Transform[] toe =
            {
                animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot)
            };
            int n = Mathf.Max(3, Mathf.CeilToInt(clip.length * 60f) + 1);
            var at = new Vector3[2, n];
            float low0 = float.MaxValue, low1 = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                p.SetTime(Mathf.Min(clip.length, i / 60f));
                graph.Evaluate(0);
                for (int f = 0; f < 2; f++) at[f, i] = root.InverseTransformPoint(toe[f].position);
                low0 = Mathf.Min(low0, at[0, i].y); low1 = Mathf.Min(low1, at[1, i].y);
            }
            graph.Destroy();
            float sum = 0; int count = 0;
            for (int i = 1; i < n; i++)
                for (int f = 0; f < 2; f++)
                {
                    float floor = (f == 0 ? low0 : low1) + .02f;
                    if (at[f, i].y > floor || at[f, i - 1].y > floor) continue;
                    sum += (at[f, i - 1].z - at[f, i].z) * 60f; count++;
                }
            return count == 0 ? 0 : sum / count / Mathf.Max(.1f, animator.humanScale);
        }

        // ------------------------------------------------------------------ branding: app icons, splash, names
        public static string ApplyBranding()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(OctagonArtImport.IconDir + "AppIcon-1024.png");
            if (icon == null) return "branding: no app icon at " + OctagonArtImport.IconDir;
            PlayerSettings.productName = "Octagon Clash";
            PlayerSettings.companyName = "Christopher Hoffman Films";
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            string adaptive = "";
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(OctagonArtImport.IconDir + "AdaptiveForeground-432.png");
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(OctagonArtImport.IconDir + "AdaptiveBackground-432.png");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                bool isAdaptive = kind.ToString().Contains("Adaptive");
                foreach (var pi in icons)
                {
                    int layers = Mathf.Max(1, pi.minLayerCount);
                    var tex = new Texture2D[layers];
                    for (int t = 0; t < layers; t++) tex[t] = layers == 1 ? icon : t == 0 ? (bg != null ? bg : icon) : (fg != null ? fg : icon);
                    pi.SetTextures(tex); // adaptive: background, foreground, monochrome (foreground)
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                if (isAdaptive) adaptive = " + Android adaptive";
            }
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (var pi in icons) pi.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, icons);
            }
            var splash = AssetDatabase.LoadAssetAtPath<Sprite>(OctagonArtImport.IconDir + "Splash-Landscape.png");
            var badge = AssetDatabase.LoadAssetAtPath<Sprite>(OctagonArtImport.UiDir + "badge.png");
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.backgroundColor = new Color(.02f, .03f, .06f);
            if (splash != null) { PlayerSettings.SplashScreen.background = splash; PlayerSettings.SplashScreen.backgroundPortrait = splash; }
            if (badge != null) PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, badge) };
            AssetDatabase.SaveAssets();
            return "branding: Octagon Clash icon (Motor City MMA art)" + adaptive + ", splash " + (splash != null ? "on" : "missing");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
