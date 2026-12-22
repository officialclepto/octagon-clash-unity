using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Build 010: the Hand Pose Tool (Octagon Clash/Hand Pose Tool), editor only. Pick a fighter and a hand, look at it from any side,
    /// switch between the nine poses (or let a clip pick them, as the fight does) and watch the blend in slow motion on any of the
    /// game's clips. Per-joint sliders (every finger's three joints and spread; the thumb's curl, opposition and turn at its base, its
    /// knuckle and its tip) and the hand's size go into the fighter's profile (Resources/Octagon/HandProfiles/&lt;key&gt;.json), which
    /// the game reads. The glove can be hidden to see the hand inside it, and the hand's own bones drawn. Validate checks every fighter:
    /// the hand file, the arm bones the glove needs, the two skinned hands, their mirror images and the profiles.
    /// </summary>
    public sealed class HandPoseWindow : EditorWindow
    {
        [MenuItem("Octagon Clash/Hand Pose Tool", priority = 10)]
        static void OpenWindow() => GetWindow<HandPoseWindow>("Hand Pose").Show();

        const string ProfileFolder = "Assets/TBC/Octagon/Resources/Octagon/HandProfiles";
        static readonly string[] Sides = { "Left hand", "Right hand" };

        PreviewRenderUtility preview;
        OctagonAnimLibrary lib;
        string[] keys = new string[0], clipNames = new string[0];
        int keyIdx = -1, clipIdx;
        GameObject instance;
        Animator animator;
        FighterGloves gloves;
        FighterHandPose hands;
        PlayableGraph graph;
        AnimationClipPlayable clipPlayable;
        readonly FighterState idle = new FighterState();
        int side = 1;
        HandPose pose = HandPose.GuardFist;
        bool autoPose = true, showGlove = true, showBones, playing, bonesOpen;
        float clipTime, speed = .25f, yaw = 35f, pitch = -20f, zoom = 1f;
        Vector2 scroll;
        double lastTick;
        bool dirty;
        readonly List<string> report = new List<string>();
        Mesh sphere, baked;
        Material boneMat;

        void OnEnable()
        {
            lib = OctagonAnimLibrary.Load();
            keys = lib != null ? lib.characters.Where(c => c != null && c.prefab != null).Select(c => c.key).ToArray() : new string[0];
            clipNames = lib != null ? lib.clips.Where(c => c != null && c.clip != null).Select(c => c.name).ToArray() : new string[0];
            clipIdx = Mathf.Max(0, Array.IndexOf(clipNames, "Mma_Idle"));
            EditorApplication.update += Tick;
            if (keys.Length > 0) Build(Mathf.Max(0, Array.IndexOf(keys, "clepto")));
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Clear();
            preview?.Cleanup(); preview = null;
            if (sphere != null) DestroyImmediate(sphere);
            if (baked != null) DestroyImmediate(baked);
            if (boneMat != null) DestroyImmediate(boneMat);
        }

        void Clear()
        {
            if (graph.IsValid()) graph.Destroy();
            gloves?.Destroy(); gloves = null; hands = null;
            if (instance != null) DestroyImmediate(instance);
            instance = null; animator = null;
        }

        /// <summary>The fighter as the game builds it: the model, the gloves measured in its bind pose, the hand poses and its profile.</summary>
        void Build(int k)
        {
            Clear();
            keyIdx = k;
            dirty = false;
            if (preview == null)
            {
                preview = new PreviewRenderUtility();
                preview.camera.fieldOfView = 24f;
                preview.camera.nearClipPlane = .005f; preview.camera.farClipPlane = 20f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.16f, .16f, .17f);
                preview.ambientColor = new Color(.32f, .30f, .29f);
            }
            var ch = lib.Character(keys[k]);
            if (ch == null) return;
            instance = Instantiate(ch.prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(instance);
            animator = instance.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) { report.Insert(0, ch.key + ": the model has no humanoid avatar"); return; }
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            var uL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var uR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Vector3 bindFwd = uL != null && uR != null ? Vector3.ProjectOnPlane(Vector3.Cross(uR.position - uL.position, Vector3.up), Vector3.up) : Vector3.forward;
            var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);
            gloves = new FighterGloves(animator, ch.key, bindFwd, skin); // measured in the bind pose, like the game
            var def = CombatData.Load()?.fighters?.FirstOrDefault(f => f.model == ch.key);
            gloves.Attach(def != null ? def.gloves : Color.black, def != null ? def.shorts : new Color(.51f, .02f, .036f));
            hands = gloves.Skinned ? new FighterHandPose(gloves, ch.key) : null;
            graph = PlayableGraph.Create("Hand Pose Tool");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "pose", animator);
            var info = lib.Clip(clipNames.Length > 0 ? clipNames[clipIdx] : null);
            clipPlayable = AnimationClipPlayable.Create(graph, info?.clip);
            clipPlayable.SetApplyFootIK(false);
            output.SetSourcePlayable(clipPlayable);
            clipTime = info != null ? Mathf.Clamp(info.impact > 0 ? info.impact : .3f, 0, info.clip.length) : 0;
            Sample();
            hands?.Snap();
        }

        void SetClip(int idx)
        {
            clipIdx = idx;
            var info = lib.Clip(clipNames[idx]);
            if (!graph.IsValid() || info == null) return;
            var output = (AnimationPlayableOutput)graph.GetOutput(0);
            clipPlayable.Destroy();
            clipPlayable = AnimationClipPlayable.Create(graph, info.clip);
            clipPlayable.SetApplyFootIK(false);
            output.SetSourcePlayable(clipPlayable);
            clipTime = Mathf.Clamp(info.impact > 0 ? info.impact : 0, 0, info.clip.length);
            Sample();
        }

        /// <summary>The pose a clip calls for, as the fight would: a strike clenches the striking hand.</summary>
        HandPose AutoPose(int handSide)
        {
            string c = clipNames.Length > 0 ? clipNames[clipIdx] : "";
            if (c.StartsWith("Clinch")) return HandPose.ClinchGrip;
            if (c.StartsWith("Knocked") || c.StartsWith("Livershot") || c == "Sweep_Fall") return HandPose.KnockoutRelaxed;
            if (c.StartsWith("Takedown")) return HandPose.GrappleGrip;
            if (c == "Getting_Up" || c == "Crouch_To_Stand" || c == "Waving") return HandPose.Open;
            if (c == "Dizzy_Idle" || c == "Stunned" || c.StartsWith("Walk") || c == "Standing" || c == "Breathing_Idle") return HandPose.Relaxed;
            if (c == "Victory" || c == "Cheering") return HandPose.StrikeFist;
            var info = lib.Clip(c);
            if (info != null && (info.effector == OctagonAnimLibrary.Effector.LeftHand || info.effector == OctagonAnimLibrary.Effector.RightHand))
            {
                int striking = info.effector == OctagonAnimLibrary.Effector.LeftHand ? 0 : 1;
                float t = clipTime;
                bool live = t >= info.start - .05f && t <= info.end;
                if (striking == handSide && live) return HandPose.StrikeFist;
            }
            return HandPose.GuardFist;
        }

        void Sample()
        {
            if (!graph.IsValid()) return;
            clipPlayable.SetTime(clipTime);
            graph.Evaluate(0);
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min(.1f, (float)(now - lastTick));
            lastTick = now;
            if (hands == null) return;
            if (playing)
            {
                var info = lib.Clip(clipNames[clipIdx]);
                if (info != null && info.clip.length > 0) { clipTime += dt * speed; if (clipTime > info.clip.length) clipTime = 0; }
                Sample();
            }
            for (int s = 0; s < 2; s++) hands.Set(s, autoPose ? AutoPose(s) : pose, playing ? 12f : 14f);
            hands.Apply(dt * (playing ? speed : 1f));
            Repaint();
        }

        void OnGUI()
        {
            if (lib == null || keys.Length == 0) { EditorGUILayout.HelpBox("No animation library or fighters (Resources/Octagon/AnimLibrary).", MessageType.Warning); return; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int k = EditorGUILayout.Popup(keyIdx, keys, EditorStyles.toolbarPopup, GUILayout.Width(110));
                if (k != keyIdx && (!dirty || EditorUtility.DisplayDialog("Hand Pose Tool", "Drop the unsaved changes to " + keys[keyIdx] + "'s hands?", "Drop", "Keep"))) Build(k);
                side = GUILayout.Toolbar(side, Sides, EditorStyles.toolbarButton, GUILayout.Width(170));
                autoPose = GUILayout.Toggle(autoPose, "Pose from clip", EditorStyles.toolbarButton, GUILayout.Width(100));
                using (new EditorGUI.DisabledScope(autoPose)) pose = (HandPose)EditorGUILayout.EnumPopup(pose, EditorStyles.toolbarPopup, GUILayout.Width(130));
                showGlove = GUILayout.Toggle(showGlove, "Glove", EditorStyles.toolbarButton, GUILayout.Width(50));
                showBones = GUILayout.Toggle(showBones, "Bones", EditorStyles.toolbarButton, GUILayout.Width(50));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Validate all fighters", EditorStyles.toolbarButton)) ValidateAll();
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int c = EditorGUILayout.Popup(clipIdx, clipNames, EditorStyles.toolbarPopup, GUILayout.Width(150));
                if (c != clipIdx) SetClip(c);
                playing = GUILayout.Toggle(playing, playing ? "Pause" : "Play", EditorStyles.toolbarButton, GUILayout.Width(50));
                GUILayout.Label("Speed", GUILayout.Width(40));
                speed = GUILayout.HorizontalSlider(speed, .05f, 1f, GUILayout.Width(90));
                GUILayout.Label($"{speed:0.00}x", GUILayout.Width(40));
                var info = lib.Clip(clipNames.Length > 0 ? clipNames[clipIdx] : null);
                if (info != null)
                {
                    float t = GUILayout.HorizontalSlider(clipTime, 0, info.clip.length, GUILayout.MinWidth(120));
                    if (!Mathf.Approximately(t, clipTime)) { clipTime = t; Sample(); }
                    GUILayout.Label($"{clipTime:0.00} s", GUILayout.Width(50));
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                var area = GUILayoutUtility.GetRect(200, 10000, 200, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                DrawPreview(area);
                using (var sv = new EditorGUILayout.ScrollViewScope(scroll, GUILayout.Width(330)))
                {
                    scroll = sv.scrollPosition;
                    Sliders();
                }
            }
        }

        void DrawPreview(Rect r)
        {
            var e = Event.current;
            if (r.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDrag) { yaw += e.delta.x * .6f; pitch = Mathf.Clamp(pitch - e.delta.y * .6f, -85f, 85f); e.Use(); }
                if (e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom * (1f + e.delta.y * .04f), .3f, 4f); e.Use(); }
            }
            if (e.type != EventType.Repaint || preview == null) return;
            if (gloves == null || !gloves.Frame(side, out var wrist, out var rot, out var unit, out bool mirrored))
            {
                EditorGUI.DrawRect(r, new Color(.16f, .16f, .17f));
                GUI.Label(r, "  No glove on this fighter: run Validate.", EditorStyles.whiteLabel);
                return;
            }
            var target = hands != null ? hands.Target(side) : HandPose.GuardFist;
            float zc = target == HandPose.GuardFist || target == HandPose.StrikeFist ? 1.75f : target == HandPose.Open || target == HandPose.Parry ? 2.6f : 2.2f;
            Vector3 c = wrist + rot * (new Vector3(0, -.3f, zc) * unit);
            float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
            if (mirrored) dir.x = -dir.x;
            var cam = preview.camera;
            cam.transform.position = c + rot * dir * (11f * unit * zoom);
            cam.transform.LookAt(c, rot * Vector3.up);
            preview.lights[0].intensity = 1.25f; preview.lights[0].transform.rotation = cam.transform.rotation * Quaternion.Euler(35f, 25f, 0);
            preview.lights[1].intensity = .55f; preview.lights[1].transform.rotation = cam.transform.rotation * Quaternion.Euler(-20f, -150f, 0);
            preview.BeginPreview(r, GUIStyle.none);
            var rig = gloves.Rig(side);
            var cuffs = instance.GetComponentsInChildren<MeshRenderer>(true).Where(m => m.name.StartsWith("Cuff")).ToArray();
            foreach (var m in cuffs) m.enabled = showGlove;
            for (int s = 0; s < 2; s++) { var g = gloves.Rig(s); if (g?.renderer != null) g.renderer.enabled = showGlove; }
            if (!showGlove)
            {
                // the hand inside: the glove baked as it is now, drawn without its leather
                for (int s = 0; s < 2; s++)
                {
                    var g = gloves.Rig(s);
                    if (g?.renderer == null) continue;
                    if (baked == null) baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                    g.renderer.BakeMesh(baked, false); // world size, about the renderer's position and rotation
                    var t = g.renderer.transform;
                    var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                    var mats = g.renderer.sharedMaterials;
                    for (int k = 0; k < SkinnedHands.HandParts.Length && k < baked.subMeshCount; k++)
                        if (SkinnedHands.HandParts[k] != "leather") preview.DrawMesh(baked, m, mats[k], k);
                }
            }
            if (showBones && rig != null)
            {
                if (sphere == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphere = Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh); sphere.hideFlags = HideFlags.HideAndDontSave; DestroyImmediate(tmp); }
                if (boneMat == null) { boneMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { hideFlags = HideFlags.HideAndDontSave }; boneMat.SetColor("_BaseColor", new Color(1f, .75f, .1f)); boneMat.color = new Color(1f, .75f, .1f); }
                foreach (var b in rig.bones) preview.DrawMesh(sphere, Matrix4x4.TRS(b.position, Quaternion.identity, Vector3.one * unit * .16f), boneMat, 0);
            }
            preview.Render(true);
            preview.EndAndDrawPreview(r);
            GUI.Label(new Rect(r.x + 6, r.y + 4, r.width, 20), $"{keys[keyIdx]} · {Sides[side]} · {target}{(hands != null ? $" ({hands.Weight(side, target):0.00})" : "")} · drag to turn, wheel to zoom", EditorStyles.whiteMiniLabel);
        }

        static string Label(string joint)
        {
            switch (joint)
            {
                case "thumb.cmcFlex": return "Thumb curl at the base (CMC)";
                case "thumb.cmcAbd": return "Thumb opposition (CMC)";
                case "thumb.cmcPron": return "Thumb turn (CMC)";
                case "thumb.mcp": return "Thumb knuckle (MCP)";
                case "thumb.ip": return "Thumb tip (IP)";
            }
            var parts = joint.Split('.');
            string finger = char.ToUpper(parts[0][0]) + parts[0].Substring(1);
            switch (parts[1])
            {
                case "mcp": return finger + " knuckle (MCP)";
                case "pip": return finger + " middle joint (PIP)";
                case "dip": return finger + " tip joint (DIP)";
                default: return finger + " spread";
            }
        }

        void Sliders()
        {
            if (hands == null) { EditorGUILayout.HelpBox("This fighter has no skinned hands (the hands file did not load, or the glove fell back). Run Validate.", MessageType.Warning); Report(); return; }
            var pr = hands.Profile;
            EditorGUILayout.LabelField(keys[keyIdx] + "'s hands" + (dirty ? " (not saved)" : ""), EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            pr.scale = EditorGUILayout.Slider(new GUIContent("Hand size", "The hand and glove together; 1 = fitted to the model's own hand"), pr.scale, .8f, 1.25f);
            pr.fistCurl = EditorGUILayout.Slider(new GUIContent("Fist tightness", "Added to the knuckles and middle joints in the two fists"), pr.fistCurl, -15f, 15f);
            if (EditorGUI.EndChangeCheck()) { gloves.Scale(pr.scale); dirty = true; }
            EditorGUILayout.Space(4);
            var target = hands.Target(side);
            int t = (int)target;
            for (int j = 0; j < SkinnedHands.JointCount; j++)
            {
                if (j % 4 == 0 && j < 16 || j == 16) EditorGUILayout.Space(3);
                float poseAngle = SkinnedHands.Angles[t][j];
                EditorGUI.BeginChangeCheck();
                float v = EditorGUILayout.Slider(new GUIContent(Label(SkinnedHands.Joints[j]), $"Offset in degrees on top of every pose. In {target} this joint is at {poseAngle + pr.offsets[j]:0}°."), pr.offsets[j], -40f, 40f);
                if (EditorGUI.EndChangeCheck()) { pr.offsets[j] = v; dirty = true; }
            }
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save profile")) Save();
                if (GUILayout.Button("Revert")) Build(keyIdx);
                if (GUILayout.Button("Zero")) { pr.scale = 1; pr.fistCurl = 0; Array.Clear(pr.offsets, 0, pr.offsets.Length); gloves.Scale(1); dirty = true; }
            }
            bonesOpen = EditorGUILayout.Foldout(bonesOpen, "The hand's bones");
            if (bonesOpen)
            {
                var rig = gloves.Rig(side);
                for (int b = 0; b < rig.bones.Length; b++)
                {
                    var e = rig.bones[b].localEulerAngles;
                    EditorGUILayout.LabelField(rig.bones[b].name, $"{Wrap(e.x):0} {Wrap(e.y):0} {Wrap(e.z):0}", EditorStyles.miniLabel);
                }
            }
            Report();
        }

        static float Wrap(float a) => a > 180f ? a - 360f : a;

        void Report()
        {
            if (report.Count == 0) return;
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            foreach (var line in report)
                EditorGUILayout.HelpBox(line, line.Contains("PROBLEM") || line.Contains("MISSING") ? MessageType.Error : MessageType.None);
        }

        void Save()
        {
            var pr = hands.Profile;
            pr.fighter = keys[keyIdx];
            Directory.CreateDirectory(ProfileFolder);
            string path = ProfileFolder + "/" + keys[keyIdx] + ".json";
            File.WriteAllText(path, JsonUtility.ToJson(pr, true) + "\n");
            AssetDatabase.ImportAsset(path);
            dirty = false;
            Debug.Log("[Octagon] saved " + path);
        }

        /// <summary>Every fighter: the hands file, the bones the glove needs, both skinned hands as mirror images, the profile.</summary>
        void ValidateAll()
        {
            report.Clear();
            bool file = SkinnedHands.Load();
            report.Add(file ? $"Hands file: {SkinnedHands.Hand(false).vertexCount} vertices, {SkinnedHands.Bones.Length} bones, {SkinnedHands.PoseNames.Length} poses, {SkinnedHands.Joints.Length} joints."
                            : "MISSING: Resources/Octagon/Gloves/mma_hands (.bytes and the _albedo, _normal, _metal_smooth maps).");
            foreach (var ch in lib.characters.Where(c => c != null))
            {
                var problems = new List<string>(); var notes = new List<string>();
                if (ch.prefab == null) { report.Add($"PROBLEM {ch.key}: no prefab."); continue; }
                var go = Instantiate(ch.prefab);
                go.hideFlags = HideFlags.HideAndDontSave;
                FighterGloves g = null;
                try
                {
                    var an = go.GetComponentInChildren<Animator>();
                    if (an == null || an.avatar == null || !an.avatar.isHuman) { problems.Add("no humanoid avatar"); }
                    else
                    {
                        foreach (var b in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
                            if (an.GetBoneTransform(b) == null) problems.Add("no " + b + " bone");
                        if (an.GetBoneTransform(HumanBodyBones.LeftIndexProximal) == null && an.GetBoneTransform(HumanBodyBones.RightIndexProximal) == null)
                            notes.Add("no finger bones of its own (the glove brings them)");
                        foreach (var b in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                        {
                            var t = an.GetBoneTransform(b);
                            if (t != null && (t.lossyScale.x < 1e-3f || Mathf.Abs(t.lossyScale.x - t.lossyScale.y) > .01f * t.lossyScale.x)) problems.Add(b + " is scaled oddly in the model (" + t.lossyScale + ")");
                        }
                        if (problems.Count == 0 && file)
                        {
                            var uL = an.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var uR = an.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                            Vector3 fwd = Vector3.ProjectOnPlane(Vector3.Cross(uR.position - uL.position, Vector3.up), Vector3.up);
                            var skin = go.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);
                            Vector3 handScale = an.GetBoneTransform(HumanBodyBones.LeftHand).localScale;
                            g = new FighterGloves(an, ch.key, fwd, skin);
                            g.Attach(Color.black, Color.red);
                            if (!g.Skinned) problems.Add("the gloves fell back to the rigid one");
                            else
                            {
                                for (int s = 0; s < 2; s++)
                                {
                                    var rig = g.Rig(s);
                                    if (rig?.renderer == null || rig.bones.Length != SkinnedHands.BoneCount || rig.bones.Any(x => x == null)) problems.Add((s == 0 ? "left" : "right") + " hand's bones");
                                }
                                if (g.Rig(0) != null && g.Rig(1) != null && g.Rig(0).mirrored == g.Rig(1).mirrored) problems.Add("both hands the same way round (the thumb on the wrong side of one)");
                            }
                            g.Destroy();
                            if (an.GetBoneTransform(HumanBodyBones.LeftHand).localScale != handScale) problems.Add("the hand bone's scale was not given back");
                            g = null;
                        }
                    }
                    var pr = HandProfile.For(ch.key);
                    bool own = Resources.Load<TextAsset>(HandProfile.Folder + ch.key) != null;
                    notes.Add(own ? $"profile: size {pr.scale:0.00}, fist {pr.fistCurl:+0;-0;0}°, {pr.offsets.Count(o => Mathf.Abs(o) > .01f)} joints offset" : "no profile (the neutral one)");
                }
                catch (Exception e) { problems.Add("exception: " + e.Message); }
                finally { g?.Destroy(); DestroyImmediate(go); }
                report.Add((problems.Count > 0 ? "PROBLEM " : "OK ") + ch.key + ": " + string.Join("; ", problems.Concat(notes)));
            }
        }
    }
}
