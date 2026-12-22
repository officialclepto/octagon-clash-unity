using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Build 011: the Face Damage Tool (Octagon Clash/Face Damage Tool), editor only. Pick a fighter and look at their face from any side with
    /// the marks of a fight on it: the stages of a fight (clean, after one round, two, three, a beating), or every zone, cut and stream of blood
    /// by hand. The five marks the damage is placed by (the eyes, the nose, the mouth, the chin) are drawn on the face; pick one and click the
    /// face to move it there, or type it in. Save writes them to Resources/Octagon/Look/FaceMarks.json, which the game reads. Validate checks
    /// every fighter: the face layer, where its marks came from and whether they sit on the face.
    /// </summary>
    public sealed class FaceDamageWindow : EditorWindow
    {
        [MenuItem("Octagon Clash/Face Damage Tool", priority = 11)]
        static void OpenWindow() => GetWindow<FaceDamageWindow>("Face Damage").Show();

        const string MarksPath = "Assets/TBC/Octagon/Resources/Octagon/Look/FaceMarks.json";
        static readonly string[] Stages = { "Clean", "Round 1", "Round 2", "Round 3", "Beaten" };
        static readonly string[] MarkNames = { "Left eye", "Right eye", "Nose tip", "Mouth", "Chin" };
        static readonly string[] ZoneNames = { "Left eye", "Right eye", "Left cheek", "Right cheek", "Nose", "Mouth" };
        static readonly string[] SpotNames = { "Over the left eye", "Over the right eye", "Bridge of the nose", "Under the left eye", "Under the right eye" };
        static readonly string[] StreamNames = { "From over the left eye", "From over the right eye", "From the bridge", "From under the left eye", "From under the right eye", "Nose", "Lip" };

        PreviewRenderUtility preview;
        OctagonAnimLibrary lib;
        MaterialLibrary mats;
        string[] keys = new string[0];
        int keyIdx = -1, stage = 2, pick = -1;
        GameObject instance;
        Animator animator;
        FighterFace face;
        readonly FaceDamage damage = new FaceDamage();
        FaceMarks work;
        bool dirty, showMarks = true, zonesOpen = true, cutsOpen, bloodOpen;
        float yaw, pitch = -4f, zoom = 1f;
        Vector2 scroll;
        string note = "";
        readonly List<string> report = new List<string>();
        Mesh sphere;
        Material dotMat, pickMat;
        Vector3[] facePoints; // the body's vertices in its face frame (for picking)

        void OnEnable()
        {
            lib = OctagonAnimLibrary.Load();
            keys = lib != null ? lib.characters.Where(c => c != null && c.prefab != null).Select(c => c.key).ToArray() : new string[0];
            mats = new MaterialLibrary();
            if (keys.Length > 0) Build(Mathf.Max(0, Array.IndexOf(keys, "clepto")));
        }

        void OnDisable()
        {
            Clear();
            preview?.Cleanup(); preview = null;
            mats?.Dispose(); mats = null;
            if (sphere != null) DestroyImmediate(sphere);
            if (dotMat != null) DestroyImmediate(dotMat);
            if (pickMat != null) DestroyImmediate(pickMat);
        }

        void Clear()
        {
            face?.Destroy(); face = null;
            if (instance != null) DestroyImmediate(instance);
            instance = null; animator = null; facePoints = null;
        }

        void Build(int k)
        {
            Clear();
            keyIdx = k;
            if (preview == null)
            {
                preview = new PreviewRenderUtility();
                preview.camera.fieldOfView = 22f;
                preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 20f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.15f, .15f, .16f);
                preview.ambientColor = new Color(.36f, .33f, .31f);
            }
            var ch = lib.Character(keys[k]);
            if (ch == null) return;
            instance = Instantiate(ch.prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(instance);
            animator = instance.GetComponentInChildren<Animator>();
            if (animator != null) { animator.runtimeAnimatorController = null; animator.applyRootMotion = false; }
            MakeFace();
            work = face != null ? face.Marks.Copy() : null;
            dirty = false;
        }

        void MakeFace()
        {
            face?.Destroy(); face = null; facePoints = null;
            face = FighterFace.Make(animator, keys[keyIdx], mats);
            note = face == null ? "No face layer for this body." : face.Valid ? "" : face.Note;
            if (face != null && !face.Valid) { face.Destroy(); face = null; }
            if (face == null) return;
            var smr = face.Renderer;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            FighterFace.Measure(smr.sharedMesh, Array.IndexOf(smr.bones, head), head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1, face.Frame, out facePoints, out _);
            Apply();
        }

        /// <summary>The marks of a fight at one of its stages: a little more on the right side, as an orthodox fighter's jab and cross land there.</summary>
        internal static void Stage(FaceDamage d, int st)
        {
            d.Clear();
            if (st == 0) return;
            float t = st / 3f;
            void Z(int z, float v) => d.zone[z] = Mathf.Clamp01(v);
            Z(FaceDamage.EyeL, .22f * t + (st >= 4 ? .45f : 0f)); Z(FaceDamage.EyeR, .36f * t + (st >= 4 ? .55f : 0f));
            Z(FaceDamage.CheekL, .26f * t + (st >= 4 ? .3f : 0f)); Z(FaceDamage.CheekR, .3f * t + (st >= 4 ? .35f : 0f));
            Z(FaceDamage.Nose, .3f * t + (st >= 4 ? .4f : 0f)); Z(FaceDamage.Mouth, .22f * t + (st >= 4 ? .4f : 0f));
            if (st >= 2) { d.cut[FaceDamage.BrowR] = .35f + .1f * (st - 2); d.blood[FaceDamage.BrowR] = .5f + .2f * (st - 2); }
            if (st >= 3) { d.cut[FaceDamage.Bridge] = .3f; d.blood[FaceDamage.Bridge] = .45f; d.blood[FaceDamage.NoseBleed] = .5f; }
            if (st >= 4)
            {
                d.cut[FaceDamage.BrowL] = .5f; d.blood[FaceDamage.BrowL] = 1f; d.cut[FaceDamage.UnderR] = .4f; d.blood[FaceDamage.UnderR] = .8f;
                d.blood[FaceDamage.NoseBleed] = 1f; d.blood[FaceDamage.MouthBleed] = .8f; d.blood[FaceDamage.BrowR] = 1f;
            }
            for (int z = 0; z < FaceDamage.Zones; z++) d.fresh[z] = st >= 3 ? .3f : 0f;
        }

        void Apply()
        {
            damage.version++;
            face?.Update(damage, 0f);
            Repaint();
        }

        void OnGUI()
        {
            if (lib == null || keys.Length == 0) { EditorGUILayout.HelpBox("No animation library or fighters (Resources/Octagon/AnimLibrary).", MessageType.Warning); return; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int k = EditorGUILayout.Popup(keyIdx, keys, EditorStyles.toolbarPopup, GUILayout.Width(110));
                if (k != keyIdx && (!dirty || EditorUtility.DisplayDialog("Face Damage Tool", "Drop the unsaved marks of " + keys[keyIdx] + "?", "Drop", "Keep"))) Build(k);
                int st = GUILayout.Toolbar(stage, Stages, EditorStyles.toolbarButton, GUILayout.Width(330));
                if (st != stage) { stage = st; Stage(damage, stage); Apply(); }
                showMarks = GUILayout.Toggle(showMarks, "Marks", EditorStyles.toolbarButton, GUILayout.Width(50));
                if (GUILayout.Button("Front", EditorStyles.toolbarButton, GUILayout.Width(44))) { yaw = 0; pitch = -4; }
                if (GUILayout.Button("¾", EditorStyles.toolbarButton, GUILayout.Width(26))) { yaw = 38; pitch = -6; }
                if (GUILayout.Button("Side", EditorStyles.toolbarButton, GUILayout.Width(40))) { yaw = 85; pitch = -4; }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Validate all fighters", EditorStyles.toolbarButton)) ValidateAll();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                var area = GUILayoutUtility.GetRect(200, 10000, 200, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                DrawPreview(area);
                using (var sv = new EditorGUILayout.ScrollViewScope(scroll, GUILayout.Width(340)))
                {
                    scroll = sv.scrollPosition;
                    Side();
                }
            }
        }

        Vector3 HeadWorld => face != null && work != null ? face.BindWorld((work.eyeL + work.eyeR) * .5f + new Vector3(0, -.012f, -.02f) * work.Scale) : animator != null && animator.GetBoneTransform(HumanBodyBones.Head) != null ? animator.GetBoneTransform(HumanBodyBones.Head).position : Vector3.up * 1.6f;

        void DrawPreview(Rect r)
        {
            var e = Event.current;
            var cam = preview != null ? preview.camera : null;
            if (r.Contains(e.mousePosition) && cam != null)
            {
                if (e.type == EventType.MouseDrag && e.button == 0) { yaw += e.delta.x * .5f; pitch = Mathf.Clamp(pitch - e.delta.y * .5f, -80f, 80f); e.Use(); }
                if (e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom * (1f + e.delta.y * .04f), .35f, 3f); e.Use(); }
                if (e.type == EventType.MouseDown && e.button == 0 && pick >= 0 && face != null && facePoints != null) { Pick(r, e.mousePosition); e.Use(); }
            }
            if (e.type != EventType.Repaint || preview == null) return;
            if (face == null)
            {
                EditorGUI.DrawRect(r, new Color(.15f, .15f, .16f));
                GUI.Label(r, "  " + (note.Length > 0 ? note : "No face."), EditorStyles.whiteLabel);
                return;
            }
            var smrT = face.Renderer.transform;
            Vector3 fwd = smrT.TransformDirection(face.Frame.fwd).normalized, up = smrT.TransformDirection(face.Frame.up).normalized;
            Vector3 c = HeadWorld;
            var dir = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, Vector3.Cross(up, fwd)) * fwd;
            cam.transform.position = c + dir * (.62f * zoom * (work != null ? work.Scale : 1f));
            cam.transform.LookAt(c, up);
            preview.lights[0].intensity = 1.2f; preview.lights[0].transform.rotation = cam.transform.rotation * Quaternion.Euler(28f, 22f, 0);
            preview.lights[1].intensity = .5f; preview.lights[1].transform.rotation = cam.transform.rotation * Quaternion.Euler(-15f, -150f, 0);
            preview.BeginPreview(r, GUIStyle.none);
            if (showMarks && work != null)
            {
                if (sphere == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphere = Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh); sphere.hideFlags = HideFlags.HideAndDontSave; DestroyImmediate(tmp); }
                if (dotMat == null) dotMat = Dot(new Color(.2f, 1f, .45f));
                if (pickMat == null) pickMat = Dot(new Color(1f, .85f, .1f));
                float k = work.Scale;
                var main = new[] { work.eyeL, work.eyeR, work.nose, work.mouth, work.chin };
                for (int i = 0; i < main.Length; i++)
                    preview.DrawMesh(sphere, Matrix4x4.TRS(face.BindWorld(main[i]), Quaternion.identity, Vector3.one * .006f * k), i == pick ? pickMat : dotMat, 0);
                foreach (var p in new[] { work.Brow(-1), work.Brow(1), work.Under(-1), work.Under(1), work.Bridge, work.Cheek(-1), work.Cheek(1) })
                    preview.DrawMesh(sphere, Matrix4x4.TRS(face.BindWorld(p), Quaternion.identity, Vector3.one * .0035f * k), dotMat, 0);
            }
            preview.Render(true);
            preview.EndAndDrawPreview(r);
            string src = face.Guessed ? "marks guessed from the mesh" : "marks from FaceMarks.json";
            GUI.Label(new Rect(r.x + 6, r.y + 4, r.width, 20), $"{keys[keyIdx]} · {Stages[stage]} · {src} · {face.LayerTriangles} face triangles · drag to turn, wheel to zoom{(pick >= 0 ? " · click the face to move the " + MarkNames[pick].ToLowerInvariant() : "")}", EditorStyles.whiteMiniLabel);
        }

        static Material Dot(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_BaseColor", c); m.color = c;
            return m;
        }

        /// <summary>The front-most vertex of the face under the mouse becomes the picked mark.</summary>
        void Pick(Rect r, Vector2 mouse)
        {
            var cam = preview.camera;
            Vector3 camPos = cam.transform.position;
            int at = -1, near = -1;
            float front = float.MaxValue, nearD2 = 20f * 20f;
            for (int i = 0; i < facePoints.Length; i++)
            {
                var p = facePoints[i];
                if (p.z < work.nose.z - .1f * work.Scale) continue; // the back of the head
                var w = face.BindWorld(p);
                var v = cam.WorldToViewportPoint(w);
                if (v.z <= 0f) continue;
                var g = new Vector2(r.x + v.x * r.width, r.y + (1f - v.y) * r.height);
                float d2 = (g - mouse).sqrMagnitude;
                if (d2 < nearD2) { nearD2 = d2; near = i; }
                if (d2 <= 10f * 10f) { float dist = (w - camPos).sqrMagnitude; if (dist < front) { front = dist; at = i; } } // the skin in front, under the mouse
            }
            if (at < 0) at = near;
            if (at < 0) return;
            var q = facePoints[at];
            switch (pick)
            {
                case 0: work.eyeL = q; break;
                case 1: work.eyeR = q; break;
                case 2: work.nose = q; break;
                case 3: work.mouth = q; break;
                default: work.chin = q; break;
            }
            dirty = true; work.manual = true;
            Repaint();
        }

        void Side()
        {
            if (face == null) { EditorGUILayout.HelpBox(note.Length > 0 ? note : "This body has no face layer.", MessageType.Warning); Report(); return; }
            EditorGUILayout.LabelField(keys[keyIdx] + "'s face" + (dirty ? " (marks not saved)" : ""), EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Marks (cm, from the head bone: x to their right, y up, z forward)", EditorStyles.miniBoldLabel);
            if (work != null)
            {
                var vals = new[] { work.eyeL, work.eyeR, work.nose, work.mouth, work.chin };
                for (int i = 0; i < vals.Length; i++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool on = GUILayout.Toggle(pick == i, "Pick", EditorStyles.miniButton, GUILayout.Width(36));
                        if (on != (pick == i)) pick = on ? i : -1;
                        EditorGUI.BeginChangeCheck();
                        var v = EditorGUILayout.Vector3Field(MarkNames[i], vals[i] * 100f) / 100f;
                        if (EditorGUI.EndChangeCheck())
                        {
                            switch (i) { case 0: work.eyeL = v; break; case 1: work.eyeR = v; break; case 2: work.nose = v; break; case 3: work.mouth = v; break; default: work.chin = v; break; }
                            dirty = true; work.manual = true;
                        }
                    }
                }
                EditorGUILayout.LabelField($"Eyes {(work.eyeR - work.eyeL).magnitude * 100f:0.0} cm apart (face scale {work.Scale:0.00})", EditorStyles.miniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(new GUIContent("Apply", "Rebuild the face layer with these marks"))) Rebuild();
                    if (GUILayout.Button(new GUIContent("Mirror L→R", "The right eye mirrors the left one"))) { work.eyeR = new Vector3(-work.eyeL.x, work.eyeL.y, work.eyeL.z); dirty = true; work.manual = true; }
                    if (GUILayout.Button(new GUIContent("Guess", "Where the eyes, nose and mouth would be on an adult's face, from the shape of this head"))) Guess();
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Save marks")) Save();
                    if (GUILayout.Button("Revert")) Build(keyIdx);
                }
            }
            EditorGUILayout.Space(6);
            EditorGUI.BeginChangeCheck();
            zonesOpen = EditorGUILayout.Foldout(zonesOpen, "Bruising and swelling (swells from .45; an eye at 1 is shut)", true);
            if (zonesOpen) for (int z = 0; z < FaceDamage.Zones; z++) damage.zone[z] = EditorGUILayout.Slider(ZoneNames[z], damage.zone[z], 0f, 1f);
            cutsOpen = EditorGUILayout.Foldout(cutsOpen, "Cuts (depth)", true);
            if (cutsOpen) for (int c = 0; c < FaceDamage.Spots; c++) damage.cut[c] = EditorGUILayout.Slider(SpotNames[c], damage.cut[c], 0f, 1f);
            bloodOpen = EditorGUILayout.Foldout(bloodOpen, "Blood (how far it has run)", true);
            if (bloodOpen) for (int b = 0; b < FaceDamage.Streams; b++) damage.blood[b] = EditorGUILayout.Slider(StreamNames[b], damage.blood[b], 0f, 1f);
            if (EditorGUI.EndChangeCheck()) Apply();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cutman")) { damage.Treat(); Apply(); }
                if (GUILayout.Button("Clean")) { stage = 0; Stage(damage, 0); Apply(); }
            }
            if (damage.cutman.Length > 0) EditorGUILayout.LabelField("Cutman: " + damage.cutman, EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Sees from the left {1f - damage.Blind(-1):0%}, from the right {1f - damage.Blind(1):0%}", EditorStyles.miniLabel);
            Report();
        }

        void Rebuild()
        {
            var set = Load();
            int i = set.bodies.FindIndex(b => b.body == keys[keyIdx]);
            var m = work.Copy(); m.body = keys[keyIdx];
            if (i >= 0) set.bodies[i] = m; else set.bodies.Add(m);
            FighterFace.UseMarks(set); // the next face made uses them (not saved yet)
            MakeFace();
        }

        void Guess()
        {
            if (facePoints == null) return;
            var smr = face.Renderer;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            FighterFace.Measure(smr.sharedMesh, Array.IndexOf(smr.bones, head), head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1, face.Frame, out var fp, out var onHead);
            var g = FighterFace.Guess(fp, onHead, keys[keyIdx]);
            if (g == null) { EditorUtility.DisplayDialog("Face Damage Tool", "No nose found on this head.", "OK"); return; }
            work = g; dirty = true;
        }

        static FaceMarkSet Load()
        {
            var set = File.Exists(MarksPath) ? JsonUtility.FromJson<FaceMarkSet>(File.ReadAllText(MarksPath)) : null;
            return set ?? new FaceMarkSet();
        }

        void Save()
        {
            var set = Load();
            var m = work.Copy(); m.body = keys[keyIdx]; m.manual = true;
            int i = set.bodies.FindIndex(b => b.body == m.body);
            if (i >= 0) set.bodies[i] = m; else set.bodies.Add(m);
            set.bodies.Sort((a, b) => string.CompareOrdinal(a.body, b.body));
            Directory.CreateDirectory(Path.GetDirectoryName(MarksPath));
            File.WriteAllText(MarksPath, JsonUtility.ToJson(set, true) + "\n");
            AssetDatabase.ImportAsset(MarksPath);
            FighterFace.UseMarks(set);
            MakeFace();
            dirty = false;
            Debug.Log("[Octagon] saved the face marks of " + m.body + " in " + MarksPath);
        }

        void Report()
        {
            if (report.Count == 0) return;
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            foreach (var line in report) EditorGUILayout.HelpBox(line, line.StartsWith("PROBLEM") ? MessageType.Error : MessageType.None);
        }

        /// <summary>Every fighter: a face layer is made, its marks are in the file, they sit on the face and look like a face.</summary>
        void ValidateAll()
        {
            report.Clear();
            var file = Load();
            report.Add(File.Exists(MarksPath) ? $"FaceMarks.json: {file.bodies.Count} bodies, {file.bodies.Count(b => b.manual)} set by hand." : "PROBLEM FaceMarks.json is missing: every face is guessed.");
            foreach (var key in keys) report.Add(Check(key, lib, mats, file));
        }

        /// <summary>One body's face: the problems, or what it is like (also used by the tests).</summary>
        /// <summary>How far a point of the face (face frame, metres) is from the skin: from the nearest triangle, not the nearest vertex
        /// (the vertices of a low-poly head are 2 cm apart).</summary>
        static float OffSkin(Vector3 p, Vector3[] fp, int[] tris)
        {
            float best = float.MaxValue;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = fp[tris[t]], b = fp[tris[t + 1]], c = fp[tris[t + 2]];
                float lo = Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - p.x, hi = p.x - Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                if (lo > 0f && lo * lo > best || hi > 0f && hi * hi > best) continue;
                best = Mathf.Min(best, (Closest(p, a, b, c) - p).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>The point of a triangle nearest a point (Ericson, Real-Time Collision Detection 5.1.5).</summary>
        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        public static string Check(string key, OctagonAnimLibrary lib, MaterialLibrary mats, FaceMarkSet file)
        {
            var ch = lib.Character(key);
            if (ch == null || ch.prefab == null) return "PROBLEM " + key + ": no prefab";
            var go = Instantiate(ch.prefab);
            go.hideFlags = HideFlags.HideAndDontSave;
            FighterFace f = null;
            try
            {
                var an = go.GetComponentInChildren<Animator>();
                f = FighterFace.Make(an, key, mats);
                if (f == null || !f.Valid) return "PROBLEM " + key + ": no face layer (" + (f != null ? f.Note : "no animator") + ")";
                var problems = new List<string>();
                var m = f.Marks;
                if (file.Of(key) == null) problems.Add("not in FaceMarks.json (guessed)");
                float apart = (m.eyeR - m.eyeL).magnitude;
                if (apart < .045f || apart > .085f) problems.Add($"eyes {apart * 100f:0.0} cm apart");
                if (m.eyeL.x >= m.eyeR.x) problems.Add("the left eye is not on the left");
                if (Mathf.Abs(m.eyeL.y - m.eyeR.y) > .012f) problems.Add($"the eyes are {Mathf.Abs(m.eyeL.y - m.eyeR.y) * 100f:0.0} cm apart in height");
                if (!(m.EyeLine > m.nose.y && m.nose.y > m.mouth.y && m.mouth.y > m.chin.y)) problems.Add("eyes, nose, mouth and chin are not in order from the top");
                if (m.nose.z < Mathf.Max(m.eyeL.z, m.eyeR.z)) problems.Add("the nose is behind the eyes");
                var smr = f.Renderer;
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                FighterFace.Measure(smr.sharedMesh, Array.IndexOf(smr.bones, head), head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1, f.Frame, out var fp, out _);
                var tris = smr.sharedMesh.triangles;
                foreach (var (name, p) in new[] { ("left eye", m.eyeL), ("right eye", m.eyeR), ("nose", m.nose), ("mouth", m.mouth), ("chin", m.chin) })
                {
                    float off = OffSkin(p, fp, tris);
                    if (off > .012f) problems.Add($"the {name} is {off * 100f:0.0} cm off the skin");
                }
                // the layer must reach the eyes, the nose and the mouth, and where cuts open (the marks fade out before its edge)
                float inner = Mathf.Min(Mathf.Min(f.Coverage(m.eyeL), f.Coverage(m.eyeR)), Mathf.Min(f.Coverage(m.nose), f.Coverage(m.mouth)));
                float outer = Mathf.Min(Mathf.Min(f.Coverage(m.Brow(-1)), f.Coverage(m.Brow(1))), Mathf.Min(f.Coverage(m.Under(-1)), f.Coverage(m.Under(1))));
                if (inner < .9f) problems.Add($"the face layer stops short of the eyes, nose or mouth ({inner:0.00})");
                if (outer < .5f) problems.Add($"the face layer stops short of the brows or under the eyes ({outer:0.00})");
                string what = $"{f.LayerTriangles} face triangles, eyes {apart * 100f:0.0} cm apart, marks {(f.Guessed ? "guessed" : file.Of(key) != null && file.Of(key).manual ? "set by hand" : "found")}";
                return (problems.Count > 0 ? "PROBLEM " : "OK ") + key + ": " + (problems.Count > 0 ? string.Join("; ", problems) + " · " : "") + what;
            }
            catch (Exception e) { return "PROBLEM " + key + ": " + e.Message; }
            finally { f?.Destroy(); DestroyImmediate(go); }
        }
    }
}
