using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 015: the rebuilt fighters (the owner's new Clepto and TP)

        /// <summary>The fifteen finger bones of each hand, as Unity's humanoid names them (left thumb proximal to right little distal).</summary>
        static readonly HumanBodyBones[] FingerBones015 =
            Enumerable.Range((int)HumanBodyBones.LeftThumbProximal, 30).Select(i => (HumanBodyBones)i).ToArray();

        /// <summary>The fighters rebuilt from the owner's new models, which have finger bones (Tools/meshy_rig_to_fbx.py).</summary>
        static readonly string[] Rebuilt015 = { "clepto", "tp" };

        /// <summary>When set, the kicks lab throws only this kick (takes015).</summary>
        static string KickOnly015;

        static void Labs015(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("fingers015")) { Fingers015(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("fingers015"); }
            if (want("handaxes015")) { HandAxes015(dir); Lap("handaxes015"); }
            if (want("clips015")) { Clips015(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("clips015"); }
            if (want("facemarks015")) { FaceMarks015(dir); Lap("facemarks015"); }
            if (want("lying015")) { Lying015(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("lying015"); }
            if (want("walk015")) { Walk015(dir); Lap("walk015"); }
            if (want("feet015")) { Feet015(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("feet015"); }
            if (want("takes015"))
            {
                // the kicks lab once for each take of the head kick (the lab's own fights only ever throw the take the first kick of a fight gets)
                var lib = OctagonAnimLibrary.Load();
                int count = lib.VariantCount("Roundhouse_Kick");
                for (int t = 0; t < count; t++)
                {
                    AnimatedFighterRig.DebugStrikeTake = t;
                    Info($"takes015: the kicks with take {t} ({lib.Variant("Roundhouse_Kick", t)?.name} for the head kick)");
                    KickOnly015 = "head_kick"; // every pair's numbers, and pictures of the first five
                    try { KickBuild007(dir, cam, rt, true); } finally { AnimatedFighterRig.DebugStrikeTake = -1; KickOnly015 = null; }
                }
                hudRef = null; cam.targetTexture = rt; Lap("takes015");
            }
        }

        /// <summary>Hair that hangs down the back is skinned to the chest, so on the mat it counts as back (SkinHeights). The rebuilt Clepto's
        /// locs reach 7 cm behind his shoulder blades (measured on the model in Blender: behind the spine the body is 12 cm deep just under
        /// them and 20 to 23 cm where they hang), so his skin rests on the mat when they are that far into it. The lying015 pictures show it.</summary>
        static float LocsUnder015(string model) => model == "clepto" ? .07f : 0f;

        /// <summary>"-labMoves facemarks015": finds the eyes, nose, mouth and chin on the rebuilt fighters' new faces, as the Face Damage
        /// Tool's Guess does, saves them in FaceMarks.json and runs the tool's own check on them. Run it once when a rebuilt model comes in
        /// (the marks of the old model are off its new face).</summary>
        static void FaceMarks015(OctagonFightDirector dir)
        {
            const string path = "Assets/TBC/Octagon/Resources/Octagon/Look/FaceMarks.json";
            const string keepPath = "Assets/TBC/Octagon/Resources/Octagon/Look/FaceKeepOut.json";
            var lib = OctagonAnimLibrary.Load();
            var set = JsonUtility.FromJson<FaceMarkSet>(System.IO.File.ReadAllText(path)) ?? new FaceMarkSet();
            var keepSet = (System.IO.File.Exists(keepPath) ? JsonUtility.FromJson<FaceKeepOutSet>(System.IO.File.ReadAllText(keepPath)) : null) ?? new FaceKeepOutSet();
            var mats = new MaterialLibrary();
            try
            {
                foreach (var key in Rebuilt015)
                {
                    var ch = lib.Character(key);
                    if (ch == null || ch.prefab == null) { Fail($"facemarks015: no prefab for {key}"); continue; }
                    var go = Object.Instantiate(ch.prefab); go.hideFlags = HideFlags.HideAndDontSave;
                    FighterFace f = null;
                    try
                    {
                        var an = go.GetComponentInChildren<Animator>();
                        // the model's own mesh (the face swaps in one with the layer added)
                        Mesh src = null; var head0 = an.GetBoneTransform(HumanBodyBones.Head);
                        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            if (r.sharedMesh != null && Array.IndexOf(r.bones, head0) >= 0 && (src == null || r.sharedMesh.vertexCount > src.vertexCount)) src = r.sharedMesh;
                        f = FighterFace.Make(an, key, mats);
                        if (f == null || !f.Valid) { Fail($"facemarks015: {key} has no face layer"); continue; }
                        var smr = f.Renderer; var head = an.GetBoneTransform(HumanBodyBones.Head);
                        FighterFace.Measure(smr.sharedMesh, Array.IndexOf(smr.bones, head), head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1, f.Frame, out var fp, out var onHead);
                        var g = FighterFace.Guess(fp, onHead, key);
                        if (g == null) { Fail($"facemarks015: no nose found on {key}'s head"); continue; }
                        g.body = key; g.manual = false;
                        int i = set.bodies.FindIndex(x => x.body == key);
                        var old = i >= 0 ? set.bodies[i] : null;
                        if (i >= 0) set.bodies[i] = g; else set.bodies.Add(g);
                        Info($"facemarks015: {key}: nose {g.nose:F3}, eyes {g.eyeL:F3} {g.eyeR:F3}, mouth {g.mouth:F3}, chin {g.chin:F3}" + (old != null ? $" (the old model's nose {old.nose:F3})" : ""));
                        // what is on the face but not skin (TP's glasses)
                        FighterFace.Measure(src, Array.IndexOf(smr.bones, head), head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1, f.Frame, out var sfp, out var sOnHead);
                        var off = KeepOut015(key, src, sfp, sOnHead, g);
                        keepSet.bodies.RemoveAll(x => x.body == key);
                        if (off.Count >= 20) keepSet.bodies.Add(new FaceKeepOut { body = key, vertices = src.vertexCount, off = Runs015(off) });
                        Info($"facemarks015: {key}: {off.Count} vertices on the face are not skin" + (off.Count >= 20 ? " (kept out of the face layer)" : " (too few to keep out)"));
                    }
                    finally { f?.Destroy(); Object.DestroyImmediate(go); }
                }
                set.bodies.Sort((x, y) => string.CompareOrdinal(x.body, y.body));
                System.IO.File.WriteAllText(path, Short015(JsonUtility.ToJson(set, true)) + "\n");
                UnityEditor.AssetDatabase.ImportAsset(path);
                keepSet.bodies.Sort((x, y) => string.CompareOrdinal(x.body, y.body));
                System.IO.File.WriteAllText(keepPath, JsonUtility.ToJson(keepSet, true) + "\n");
                UnityEditor.AssetDatabase.ImportAsset(keepPath);
                // faces already made keep the marks they were made with (the fight on screen has Clepto and TP): a fight of two others
                // lets them go, so the check below makes each face again from the new marks
                int o1 = Array.FindIndex(dir.Data.fighters, x => Array.IndexOf(Rebuilt015, x.model) < 0), o2 = o1 < 0 ? -1 : Array.FindIndex(dir.Data.fighters, o1 + 1, x => Array.IndexOf(Rebuilt015, x.model) < 0);
                if (o2 >= 0) { dir.DebugStartFight(0, o1, o2); dir.DebugRender(FightSim.Dt); }
                FighterFace.UseMarks(set);
                // each face with and without the keep-out
                var without = new Dictionary<string, int>();
                FighterFace.UseKeepOut(new FaceKeepOutSet());
                foreach (var key in Rebuilt015) without[key] = LayerOf015(lib, key, mats);
                FighterFace.UseKeepOut(keepSet);
                foreach (var key in Rebuilt015)
                {
                    var k = keepSet.Of(key);
                    if (k == null) continue;
                    int kept = LayerOf015(lib, key, mats);
                    Check(kept < without[key] && kept > 1500, $"facemarks015: {key}'s face layer leaves out what is not skin ({k.Indices().Count} vertices; {without[key]} triangles without them, {kept} with)");
                }
                foreach (var key in Rebuilt015)
                {
                    var want = set.Of(key);
                    var go = Object.Instantiate(lib.Character(key).prefab); go.hideFlags = HideFlags.HideAndDontSave;
                    var made = FighterFace.Make(go.GetComponentInChildren<Animator>(), key, mats);
                    float drift = made != null && made.Marks != null && want != null ? (made.Marks.nose - want.nose).magnitude : 9f;
                    made?.Destroy(); Object.DestroyImmediate(go);
                    Check(drift < .001f, $"facemarks015: {key}'s face is made from the new marks (the nose {drift * 100:0.0} cm from them)");
                    string line = FaceDamageWindow.Check(key, lib, mats, set);
                    Info("facemarks015: " + line);
                    Check(line.StartsWith("OK "), $"facemarks015: the Face Damage Tool finds {key}'s new face in order");
                }
            }
            finally { mats.Dispose(); }
        }

        /// <summary>The vertices on a rebuilt fighter's face that are not skin: light grey in its albedo, across the eyes (between the brows and
        /// the cheekbones) but not on them (the whites of the eyes are light too). On the rebuilt TP these are his glasses; the face layer
        /// leaves them out (FighterFace.KeepOut).</summary>
        static List<int> KeepOut015(string key, Mesh src, Vector3[] fp, float[] onHead, FaceMarks mk)
        {
            var off = new List<int>();
            string png = $"Assets/TBC/Octagon/Art/Fighters/{key}/{key}_albedo.png";
            if (src == null || !System.IO.File.Exists(png)) return off;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(System.IO.File.ReadAllBytes(png))) return off;
                var px = tex.GetPixels32(); int w = tex.width, h = tex.height;
                var uv = new List<Vector2>(); src.GetUVs(0, uv);
                if (uv.Count != src.vertexCount || fp.Length != src.vertexCount) return off;
                FighterFace.Plane(mk, out var lo, out var hi);
                float k = mk.Scale, zMin = mk.nose.z - .095f * k, eyes = mk.EyeLine;
                bool Near(int i, float band)
                {
                    var p = fp[i];
                    if (onHead[i] < .1f || p.x <= lo.x || p.x >= hi.x || p.y <= lo.y || p.y >= hi.y || p.z <= zMin) return false; // not in the layer anyway
                    if (Mathf.Abs(p.y - eyes) > band * k) return false;
                    return new Vector2(p.x - mk.eyeL.x, p.y - mk.eyeL.y).magnitude >= .013f * k && new Vector2(p.x - mk.eyeR.x, p.y - mk.eyeR.y).magnitude >= .013f * k;
                }
                (int mx, int mn) Albedo(int i)
                {
                    float u = uv[i].x - Mathf.Floor(uv[i].x), v = uv[i].y - Mathf.Floor(uv[i].y);
                    var c = px[Mathf.Clamp((int)(v * h), 0, h - 1) * w + Mathf.Clamp((int)(u * w), 0, w - 1)];
                    return (Mathf.Max(c.r, Mathf.Max(c.g, c.b)), Mathf.Min(c.r, Mathf.Min(c.g, c.b)));
                }
                var keep = new bool[src.vertexCount];
                for (int i = 0; i < src.vertexCount; i++)
                {
                    if (!Near(i, .035f)) continue;
                    var (mx, mn) = Albedo(i);
                    if (mx > 150 && mx - mn < 40) keep[i] = true;
                }
                // then along the mesh from there, three rings out: the frames' edges are shaded or take a little of the skin's colour in the albedo
                // (the blood ran over them and the bruises tinted them), but stay lighter and greyer than his skin. Vertices at one place (a seam
                // of the texture) are neighbours too.
                var tris = src.triangles;
                var at = new Dictionary<Vector3Int, List<int>>();
                for (int i = 0; i < fp.Length; i++)
                {
                    var key3 = Vector3Int.RoundToInt(fp[i] * 2000f); // half a millimetre
                    if (!at.TryGetValue(key3, out var l)) at[key3] = l = new List<int>();
                    l.Add(i);
                }
                var next = new List<int>[src.vertexCount];
                void Link(int x, int y) { (next[x] ??= new List<int>()).Add(y); }
                for (int t = 0; t + 2 < tris.Length; t += 3) { Link(tris[t], tris[t + 1]); Link(tris[t + 1], tris[t + 2]); Link(tris[t + 2], tris[t]); Link(tris[t + 1], tris[t]); Link(tris[t + 2], tris[t + 1]); Link(tris[t], tris[t + 2]); }
                var ring = Enumerable.Range(0, src.vertexCount).Where(i => keep[i]).ToList();
                for (int r = 0; r < 3 && ring.Count > 0; r++)
                {
                    var grown = new List<int>();
                    foreach (int i in ring)
                    {
                        IEnumerable<int> nb = next[i] ?? (IEnumerable<int>)Array.Empty<int>();
                        nb = nb.Concat(at[Vector3Int.RoundToInt(fp[i] * 2000f)]);
                        foreach (int j in nb)
                        {
                            if (keep[j] || !Near(j, .05f)) continue;
                            var (mx, mn) = Albedo(j);
                            if (mx > 120 && mx - mn < 75) { keep[j] = true; grown.Add(j); }
                        }
                    }
                    ring = grown;
                }
                for (int i = 0; i < src.vertexCount; i++) if (keep[i]) off.Add(i);
            }
            finally { Object.DestroyImmediate(tex); }
            return off;
        }

        /// <summary>Sorted vertex numbers as runs: "12,15-19".</summary>
        static string Runs015(List<int> v)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < v.Count;)
            {
                int j = i;
                while (j + 1 < v.Count && v[j + 1] == v[j] + 1) j++;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(v[i]);
                if (j > i) sb.Append('-').Append(v[j]);
                i = j + 1;
            }
            return sb.ToString();
        }

        /// <summary>How many triangles the face layer of a fighter has when it is made now.</summary>
        static int LayerOf015(OctagonAnimLibrary lib, string key, MaterialLibrary mats)
        {
            var go = Object.Instantiate(lib.Character(key).prefab); go.hideFlags = HideFlags.HideAndDontSave;
            var made = FighterFace.Make(go.GetComponentInChildren<Animator>(), key, mats);
            int t = made != null && made.Valid ? made.LayerTriangles : 0;
            made?.Destroy(); Object.DestroyImmediate(go);
            return t;
        }

        /// <summary>The numbers of a JsonUtility text at 4 decimals, as FaceMarks.json keeps them (JsonUtility writes floats with 17 digits).</summary>
        static string Short015(string json) => System.Text.RegularExpressions.Regex.Replace(json, @"-?\d+\.\d+([eE][-+]?\d+)?", m =>
        {
            string t = Math.Round(double.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture), 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            return t == "0" || t == "-0" ? "0.0" : t;
        });

        /// <summary>"-labMoves lying015": the rebuilt fighters on their backs in the guard, under the mount and stopped, from the side at the
        /// height of the mat, with how high over it their back (Clepto's locs included), seat and head are.</summary>
        /// <summary>"-labMoves walk015": each walk played straight on a fighter's model (no rig), with foot IK on and off, at the walkout's 0.8.
        /// Two numbers for how far the planted foot slides when the fighter is moved at the walk's pace: the walk tests' own (the lower toe
        /// is the planted one) and by contact (a toe or heel within 2 cm of its lowest), and the gait of one cycle, frame by frame.</summary>
        static void Walk015(OctagonFightDirector dir)
        {
            var lib = OctagonAnimLibrary.Load();
            const float dt = 1f / 60f, rate = .8f;
            foreach (var key in new[] { "clepto", "ben" })
            {
                var ch = lib.Character(key);
                if (ch == null || ch.prefab == null) continue;
                foreach (var clipName in new[] { AnimatedFighterRig.WalkClip, "Walk_Forward" })
                foreach (bool ik in new[] { true, false })
                {
                    var info = lib.Clip(clipName);
                    if (info == null) continue;
                    var go = Object.Instantiate(ch.prefab); go.hideFlags = HideFlags.HideAndDontSave;
                    try
                    {
                        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                        var an = go.GetComponentInChildren<Animator>();
                        var graph = UnityEngine.Playables.PlayableGraph.Create("walk015");
                        graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
                        var output = AnimationPlayableOutput.Create(graph, "a", an);
                        var cp = AnimationClipPlayable.Create(graph, info.clip);
                        cp.SetApplyFootIK(ik);
                        output.SetSourcePlayable(cp);
                        Transform B(HumanBodyBones b) => an.GetBoneTransform(b);
                        Transform lt = B(HumanBodyBones.LeftToes) ?? B(HumanBodyBones.LeftFoot), rtoe = B(HumanBodyBones.RightToes) ?? B(HumanBodyBones.RightFoot);
                        Transform lf = B(HumanBodyBones.LeftFoot), rf = B(HumanBodyBones.RightFoot);
                        var root = an.transform;
                        int n = Mathf.CeilToInt(info.length / rate / dt) + 1;
                        var L = new Vector3[n]; var R = new Vector3[n]; var LF = new Vector3[n]; var RF = new Vector3[n];
                        for (int i = 0; i < n; i++)
                        {
                            cp.SetTime((i * dt * rate) % info.length);
                            graph.Evaluate(0);
                            L[i] = root.InverseTransformPoint(lt.position); R[i] = root.InverseTransformPoint(rtoe.position);
                            LF[i] = root.InverseTransformPoint(lf.position); RF[i] = root.InverseTransformPoint(rf.position);
                        }
                        graph.Destroy();
                        float pace = info.groundPace * an.humanScale * rate;
                        // the tests' way: the lower toe is planted; the fighter moves forward at the pace
                        float slide = 0; int cnt = 0;
                        for (int i = 1; i < n; i++)
                        {
                            bool left = L[i].y < R[i].y; var c = left ? L : R;
                            if ((L[i - 1].y < R[i - 1].y) != left) continue;
                            var d = c[i] - c[i - 1]; d.z += pace * dt; d.y = 0;
                            slide += d.magnitude / dt; cnt++;
                        }
                        // by contact: a toe or a heel (the foot bone) within 2 cm of its lowest
                        float lowL = L.Min(p => p.y), lowR = R.Min(p => p.y), lowLF = LF.Min(p => p.y), lowRF = RF.Min(p => p.y);
                        float cs = 0; int cc = 0;
                        for (int i = 1; i < n; i++)
                        {
                            bool lOn = L[i].y < lowL + .02f || LF[i].y < lowLF + .02f, rOn = R[i].y < lowR + .02f || RF[i].y < lowRF + .02f;
                            if (lOn) { var d = L[i] - L[i - 1]; d.z += pace * dt; d.y = 0; cs += d.magnitude / dt; cc++; }
                            if (rOn) { var d = R[i] - R[i - 1]; d.z += pace * dt; d.y = 0; cs += d.magnitude / dt; cc++; }
                        }
                        Info($"walk015: {key} {clipName} foot IK {(ik ? "on" : "off")}, moved at {pace:0.00} m/s: the lower toe slides {slide / Mathf.Max(1, cnt):0.00} m/s, " +
                             $"a foot on the floor {cs / Mathf.Max(1, cc):0.00} m/s");
                        if (key == "clepto" && ik)
                        {
                            var sb = new System.Text.StringBuilder($"walk015: {clipName} gait (frame: left toe height/forward, left heel height | right toe, right heel; cm):");
                            for (int i = 0; i < n; i += 4) sb.Append($" {i}: {L[i].y * 100:0}/{L[i].z * 100:0},{LF[i].y * 100:0} | {R[i].y * 100:0}/{R[i].z * 100:0},{RF[i].y * 100:0};");
                            Info(sb.ToString());
                        }
                    }
                    finally { Object.DestroyImmediate(go); }
                }
            }
        }

        /// <summary>"-labMoves feet015": each foot on the skin, standing and through one cycle of the walk as the game plays it (the rig, foot IK):
        /// how high over the mat the heel and the tip of the toes are in the middle of each step, the foot's pitch, and pictures of both feet
        /// from the side. (walk015 found the rebuilt Clepto's left toes 7 cm up in his steps, where the right ones were on the floor.)</summary>
        static void Feet015(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            int Who(string id) => Array.FindIndex(data.fighters, f => f.id == id);
            string[] sideName = { "left", "right" };
            foreach (var who in new[] { "clepto", "tp", "ben" })
            {
                int a = Who(who), b = Who(who == "ben" ? "james" : "ben");
                if (a < 0 || b < 0) continue;
                dir.DebugStartFight(0, a, b);
                Unfreeze014();
                var view = dir.DebugView(0);
                if (view == null) continue;
                dir.DebugView(1).SetHidden(true);
                var s0 = dir.Sim.f[0];
                float h = s0.def.height;
                Transform[] foot = { view.Bone(HumanBodyBones.LeftFoot), view.Bone(HumanBodyBones.RightFoot) };
                Transform[] toes = { view.Bone(HumanBodyBones.LeftToes) ?? foot[0], view.Bone(HumanBodyBones.RightToes) ?? foot[1] };
                // a foot on the skin: the heel (the lowest of the back fifth), the tip of the toes (the lowest of the front fifth), the pitch between them
                (float heel, float tip, float pitch, float along) Sole(int side)
                {
                    var pts = new List<Vector3>();
                    foreach (var (verts, index, weights, bones) in Baked(view))
                        for (int i = 0; i < verts.Length && i < weights.Length; i++)
                        {
                            var bn = bones[weights[i].boneIndex0];
                            if (bn != null && (bn == foot[side] || bn.IsChildOf(foot[side]))) pts.Add(verts[i]);
                        }
                    if (pts.Count < 20) return (9, 9, 0, 0);
                    Vector3 dirF = Vector3.ProjectOnPlane(toes[side].position - foot[side].position, Vector3.up);
                    if (dirF.sqrMagnitude < 1e-6f) dirF = s0.Forward;
                    dirF.Normalize();
                    float min = pts.Min(q => Vector3.Dot(q, dirF)), max = pts.Max(q => Vector3.Dot(q, dirF)), len = max - min;
                    float heel = pts.Where(q => Vector3.Dot(q, dirF) < min + len * .2f).Min(q => q.y);
                    float tip = pts.Where(q => Vector3.Dot(q, dirF) > max - len * .2f).Min(q => q.y);
                    return (heel, tip, Mathf.Atan2(tip - heel, len * .8f) * Mathf.Rad2Deg, Vector3.Dot(foot[side].position - s0.pos, s0.Forward));
                }
                // standing (the fight's own idle, then the owner's)
                foreach (var idle in new[] { (string)null, AnimatedFighterRig.GestureIdle })
                {
                    view.Stand(.5f, true, idle);
                    dir.DebugRender(1f / 30f); dir.DebugRender(1f / 30f);
                    var L = Sole(0); var R = Sole(1);
                    Info($"feet015: {who} standing ({idle ?? "the fight's idle"}): left heel {L.heel * 100:0.0} cm, toes {L.tip * 100:0.0} cm, pitch {L.pitch:0}; " +
                         $"right heel {R.heel * 100:0.0}, toes {R.tip * 100:0.0}, pitch {R.pitch:0}");
                }
                // one cycle of the walk: each foot in the middle of its step (planted, under the hips)
                var clip = OctagonAnimLibrary.Load().Clip(AnimatedFighterRig.WalkClip);
                float cycle = clip != null ? clip.length / .8f : 1.3f;
                var samples = new List<(float t, (float heel, float tip, float pitch, float along) l, (float heel, float tip, float pitch, float along) r)>();
                for (float t = 0; t < cycle; t += 1f / 30f)
                {
                    view.Walk(t, default, t == 0);
                    dir.DebugRender(1f / 30f);
                    samples.Add((t, Sole(0), Sole(1)));
                }
                for (int side = 0; side < 2; side++)
                {
                    // the middle of the step: of the frames this foot is the lower, the one nearest under the hips
                    var mine = samples.Where(x => side == 0 ? Mathf.Min(x.l.heel, x.l.tip) < Mathf.Min(x.r.heel, x.r.tip) : Mathf.Min(x.r.heel, x.r.tip) < Mathf.Min(x.l.heel, x.l.tip)).ToList();
                    if (mine.Count == 0) { Info($"feet015: {who}'s {sideName[side]} foot is never the lower one in the walk"); continue; }
                    var mid = mine.OrderBy(x => Mathf.Abs((side == 0 ? x.l : x.r).along)).First();
                    var f = side == 0 ? mid.l : mid.r;
                    float heelAvg = mine.Average(x => (side == 0 ? x.l : x.r).heel), tipAvg = mine.Average(x => (side == 0 ? x.l : x.r).tip);
                    Info($"feet015: {who} walking, the {sideName[side]} foot in the middle of its step ({mid.t:0.00} s): heel {f.heel * 100:0.0} cm, toes {f.tip * 100:0.0} cm, " +
                         $"pitch {f.pitch:0}; over the {mine.Count} frames it is the lower foot: heel {heelAvg * 100:0.0}, toes {tipAvg * 100:0.0}");
                    // a picture of both feet from this foot's side, at the height of the mat
                    view.Walk(mid.t, default, true);
                    dir.DebugRender(1f / 30f); dir.DebugRender(1f / 30f);
                    Vector3 p = s0.pos, fwd = s0.Forward, right = Vector3.Cross(Vector3.up, fwd);
                    cam.targetTexture = rt;
                    Studio014(cam, rt, p + (side == 0 ? -right : right) * (1.1f * h) + Vector3.up * (.12f * h), p + Vector3.up * (.06f * h), 30f, $"f15_feet_{who}_{sideName[side]}");
                }
            }
        }

        static void Lying015(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            foreach (var key in Rebuilt015)
            {
                int b = Array.FindIndex(dir.Data.fighters, f => f.model == key);
                if (b < 0) { Fail($"lying015: no fighter has the model {key}"); continue; }
                dir.DebugStartFight(0, b, b); Unfreeze014(); Settle(dir, 1f);
                var sim = dir.Sim; sim.DebugStartTakedown(0);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null) { Fail($"lying015: {key} is not on the ground"); continue; }
                foreach (var at in new[] { "guard", "mount", "stopped" })
                {
                    if (at == "guard") { sim.ground.lastStrike = sim.ground.timer; Drive(dir, 6, t => default, null); }
                    else if (at == "mount") { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; sim.ground.lastStrike = sim.ground.timer; Drive(dir, 30, t => default, null); }
                    else
                    {
                        sim.ground.position = GroundPosition.Guard; sim.f[1].hp = 1;
                        for (int t = 0; t < 240 && sim.result == null; t++) { sim.Tick(t % 16 == 0 ? new FighterCommand { cross = true } : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                        Drive(dir, 70, t => default, null);
                    }
                    var v = dir.DebugView(1);
                    var h = SkinHeights(v);
                    Info($"lying015: {key} {at}: back {h["back"] * 100:0.0} cm over the mat ({(h["back"] + LocsUnder015(key)) * 100:0.0} without the locs), seat {Mathf.Min(h["hips"], h["thighs"]) * 100:0.0}, head {h["head"] * 100:0.0}");
                    var hips = v.Bone(HumanBodyBones.Hips); var neck = v.Bone(HumanBodyBones.Neck) ?? v.Bone(HumanBodyBones.Head);
                    if (hips == null || neck == null) continue;
                    Vector3 along = neck.position - hips.position; along.y = 0f; along.Normalize();
                    Vector3 side = Vector3.Cross(Vector3.up, along), mid = (hips.position + neck.position) * .5f; mid.y = 0f;
                    Studio014(cam, rt, mid + side * 1.5f + Vector3.up * .1f, mid + Vector3.up * .1f, 36f, $"f15_lying_{key}_{at}");
                    Studio014(cam, rt, mid - side * 1.5f + Vector3.up * .1f, mid + Vector3.up * .1f, 36f, $"f15_lying_{key}_{at}_other");
                }
            }
        }

        /// <summary>"-labMoves handaxes015": how every body's wrists and gloves turn through every clip in the library (the hand against the
        /// forearm, the forearm against the upper arm, the glove against the forearm and the hand's place, at five moments of each take),
        /// and each glove's frame and size in the bind pose. Written to Logs/OctagonCI/handaxes015.txt, to set beside a run made before a
        /// change to the hands' bones (Tools/compare_hand_axes.py).</summary>
        static void HandAxes015(OctagonFightDirector dir)
        {
            var lib = OctagonAnimLibrary.Load();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string Q(Quaternion q) => string.Format(inv, "{0:0.00000} {1:0.00000} {2:0.00000} {3:0.00000}", q.x, q.y, q.z, q.w);
            string V(Vector3 v) => string.Format(inv, "{0:0.00000} {1:0.00000} {2:0.00000}", v.x, v.y, v.z);
            var sb = new System.Text.StringBuilder();
            sb.Append("# bind body side fingers hand-length glove-unit mirrored | glove-in-forearm\n");
            sb.Append("# body side clip moment | hand-in-forearm | forearm-in-upperarm | glove-in-forearm | hand-at (root space)\n");
            int bodies = 0, lines = 0;
            foreach (var f in dir.Data.fighters)
            {
                var prefab = string.IsNullOrEmpty(f.resource) ? null : Resources.Load<GameObject>(f.resource);
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                try
                {
                    var an = go.GetComponentInChildren<Animator>();
                    if (an == null || !an.isHuman) { Fail($"handaxes015: {f.id} has no humanoid animator"); continue; }
                    var gloves = new FighterGloves(an, f.model, go.transform.forward, null);
                    var hand = new Transform[2]; var fore = new Transform[2]; var upper = new Transform[2];
                    for (int s = 0; s < 2; s++)
                    {
                        hand[s] = an.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        fore[s] = an.GetBoneTransform(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                        upper[s] = an.GetBoneTransform(s == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        gloves.HandLengths(s, out float model, out _);
                        gloves.Frame(s, out _, out var rot, out float unit, out bool mirrored);
                        sb.Append("bind ").Append(f.model).Append(' ').Append(s).Append(' ').Append(gloves.HasFingers ? 1 : 0)
                          .Append(string.Format(inv, " {0:0.00000} {1:0.00000} {2}", model, unit, mirrored ? 1 : 0))
                          .Append(" | ").Append(Q(Quaternion.Inverse(fore[s].rotation) * rot)).Append('\n');
                    }
                    var graph = PlayableGraph.Create("Octagon 015 hand axes");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(graph, "a", an);
                    foreach (var c in lib.clips)
                    {
                        if (c == null || c.clip == null) continue;
                        var p = AnimationClipPlayable.Create(graph, c.clip);
                        p.SetApplyFootIK(false);
                        output.SetSourcePlayable(p);
                        for (int k = 0; k < 5; k++)
                        {
                            p.SetTime(c.length * (.1f + .2f * k));
                            graph.Evaluate(0);
                            for (int s = 0; s < 2; s++)
                            {
                                gloves.Frame(s, out _, out var rot, out _, out _);
                                sb.Append(f.model).Append(' ').Append(s).Append(' ').Append(c.name).Append(' ').Append(k)
                                  .Append(" | ").Append(Q(Quaternion.Inverse(fore[s].rotation) * hand[s].rotation))
                                  .Append(" | ").Append(Q(Quaternion.Inverse(upper[s].rotation) * fore[s].rotation))
                                  .Append(" | ").Append(Q(Quaternion.Inverse(fore[s].rotation) * rot))
                                  .Append(" | ").Append(V(go.transform.InverseTransformPoint(hand[s].position))).Append('\n');
                                lines++;
                            }
                        }
                        p.Destroy();
                    }
                    graph.Destroy();
                    bodies++;
                }
                finally { Object.DestroyImmediate(go); }
            }
            System.IO.Directory.CreateDirectory(OutDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(OutDir, "handaxes015.txt"), sb.ToString());
            Check(bodies == dir.Data.fighters.Length && lines > 0, $"handaxes015: {bodies} bodies, {lines} hand samples written to {OutDir}/handaxes015.txt");
        }

        /// <summary>How curled a hand is: the mean of the knuckle and middle joint bends of the four fingers (degrees).</summary>
        static float Curl015(float[] a)
        {
            float sum = 0f;
            for (int f = 0; f < 4; f++) sum += a[4 * f] + a[4 * f + 1];
            return sum / 8f;
        }

        /// <summary>"-labMoves fingers015": the rebuilt Clepto and TP are humanoids with every finger bone, and every other body carries
        /// Clepto's, fitted to its hands (OctagonArtPipeline.GiveFingers), with the glove where it sat before at the same size. Their gloves
        /// read those bones, and where the pose lets them (relaxed hands: the owner's idle, the walk) the gloves' fingers follow the clip's;
        /// in the guard the fist stays. Close-ups of the gloves through the idle, the walk and the guard on Clepto, TP, Ben and the created
        /// woman, and each of them from head to foot, face and side.</summary>
        static void Fingers015(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            int Who(string id) => Array.FindIndex(data.fighters, f => f.id == id);

            // 1. the models: a valid humanoid avatar with all thirty finger bones (the bodies not rebuilt yet carry Clepto's, fitted to their hands)
            foreach (var f in data.fighters)
            {
                var prefab = string.IsNullOrEmpty(f.resource) ? null : Resources.Load<GameObject>(f.resource);
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                go.hideFlags = HideFlags.DontSave;
                try
                {
                    var an = go.GetComponentInChildren<Animator>();
                    int mapped = an != null && an.isHuman ? FingerBones015.Count(b => an.GetBoneTransform(b) != null) : 0;
                    if (Array.IndexOf(Rebuilt015, f.id) >= 0)
                    {
                        Check(an != null && an.isHuman && an.avatar != null && an.avatar.isValid && mapped == 30,
                            $"fingers015: {f.id} is a valid humanoid with all 30 finger bones mapped ({mapped})");
                        int verts = go.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0);
                        Info($"fingers015: {f.id}: right index {an?.GetBoneTransform(HumanBodyBones.RightIndexProximal)?.name} > " +
                             $"{an?.GetBoneTransform(HumanBodyBones.RightIndexIntermediate)?.name} > {an?.GetBoneTransform(HumanBodyBones.RightIndexDistal)?.name}, " +
                             $"thumb {an?.GetBoneTransform(HumanBodyBones.RightThumbProximal)?.name}; {verts} vertices");
                    }
                    else
                    {
                        // the bodies not rebuilt yet: Clepto's fingers, placed so that the glove keeps the frame and the size it had without them
                        Check(an != null && an.isHuman && an.avatar != null && an.avatar.isValid && mapped == 30,
                            $"fingers015: {f.id} ({f.model}, not rebuilt) is a valid humanoid with Clepto's 30 finger bones fitted to its hands ({mapped})");
                        if (an == null || mapped != 30) continue;
                        var gl = new FighterGloves(an, f.model, go.transform.forward, null);
                        float turn = 0f, size = 0f;
                        for (int s = 0; s < 2; s++)
                        {
                            var hand = an.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                            var fore = an.GetBoneTransform(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                            Vector3 axis = (hand.position - fore.position).normalized;
                            var was = Quaternion.LookRotation(axis, Vector3.ProjectOnPlane(Vector3.up, axis).normalized); // FighterGloves without fingers
                            var marker = hand.Cast<Transform>().FirstOrDefault(c => c.name.EndsWith("Middle4")); // the model's own end of the middle finger
                            gl.Frame(s, out _, out var frame, out _, out _);
                            gl.HandLengths(s, out float length, out _);
                            turn = Mathf.Max(turn, Quaternion.Angle(frame, was));
                            size = Mathf.Max(size, marker != null ? Mathf.Abs(length - Vector3.Distance(marker.position, hand.position)) : 1f);
                        }
                        Check(gl.HasFingers && turn < .5f && size < .0005f,
                            $"fingers015: {f.id}'s gloves read its finger bones and sit as before: their frame {turn:0.00}° from the old one, their size {size * 1000f:0.00} mm off");
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }

            int a = Who("clepto"), b = Who("tp");
            if (a < 0 || b < 0) { Fail("fingers015: roster ids missing"); return; }
            var lib = OctagonAnimLibrary.Load();
            var look = dir.DebugLook;
            bool dofWas = look != null && look.DebugDepthOfField;
            var hrt = new RenderTexture(720, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            try
            {
                if (look != null) look.DebugDepthOfField = false;
                // 2. the gloves in the game: the rebuilt two, a roster fighter and a created body with Clepto's fingers
                foreach (var who in Rebuilt015.Concat(new[] { "ben", "sparring_fem" }))
                {
                    if (Who(who) < 0) { Fail("fingers015: no fighter " + who); continue; }
                    dir.DebugStartFight(0, Who(who), Who(who == "clepto" ? "tp" : "clepto"));
                    Unfreeze014();
                    var view = dir.DebugView(0);
                    var rig = view?.rig;
                    var hp = rig?.Hands;
                    if (rig == null || hp == null || rig.Gloves == null) { Fail($"fingers015: {who} has no rig, gloves or hand poses"); continue; }
                    Check(rig.Gloves.HasFingers && hp.FollowsFingers, $"fingers015: {who}'s gloves read the model's finger bones");
                    dir.DebugView(1).SetHidden(true);

                    // the owner's idle: relaxed hands, the gloves' fingers the clip's own
                    var idle = lib.Clip(AnimatedFighterRig.GestureIdle);
                    if (idle == null) { Fail("fingers015: no clip " + AnimatedFighterRig.GestureIdle); continue; }
                    var curls = new List<(float t, float curl)>();
                    int steps = Mathf.Max(2, (int)(idle.length * 30f));
                    for (int k = 0; k < steps; k++)
                    {
                        float t = k / 30f;
                        view.Stand(t, k == 0, AnimatedFighterRig.GestureIdle);
                        dir.DebugRender(1f / 30f);
                        var ang = k % 3 == 0 ? hp.ClipAngles(1) : null;
                        if (ang != null) curls.Add((t, Curl015(ang)));
                    }
                    Check(rig.OverrideClip == AnimatedFighterRig.GestureIdle, $"fingers015: {who} plays the owner's idle ({rig.OverrideClip})");
                    Check(hp.FollowShare[0] > .9f && hp.FollowShare[1] > .9f,
                        $"fingers015: in the idle {who}'s gloves follow the clip's fingers (left {hp.FollowShare[0]:0.00}, right {hp.FollowShare[1]:0.00} of the way)");
                    float lo = curls.Count > 0 ? curls.Min(c => c.curl) : 0f, hi = curls.Count > 0 ? curls.Max(c => c.curl) : 0f;
                    Check(curls.Count > 10 && hi - lo > 4f && hi < 110f,
                        $"fingers015: {who}'s fingers move in the idle (curl {lo:0} to {hi:0} degrees over {curls.Count} samples)");
                    // the right glove at the idle's least and most curled moments and two between
                    var order = curls.OrderBy(c => c.curl).ToList();
                    var picks = order.Count == 0 ? new List<(float t, float curl)>() :
                        new[] { 0, order.Count / 3, 2 * order.Count / 3, order.Count - 1 }.Select(i => order[i]).ToList();
                    for (int i = 0; i < picks.Count; i++)
                    {
                        view.Stand(picks[i].t, true, AnimatedFighterRig.GestureIdle);
                        dir.DebugRender(1f / 30f); dir.DebugRender(1f / 30f);
                        HandShot(dir, cam, hrt, 0, 1, HandPose.Relaxed, $"f15_{who}_idle{i}_curl{picks[i].curl:0}", "three");
                        if (i == picks.Count - 1) HandShot(dir, cam, hrt, 0, 1, HandPose.Relaxed, $"f15_{who}_idle{i}_curl{picks[i].curl:0}", "palm");
                    }
                    // the whole body in the idle: front, three-quarter, the face
                    {
                        view.Stand(1.6f, true, AnimatedFighterRig.GestureIdle);
                        dir.DebugRender(1f / 30f); dir.DebugRender(1f / 30f);
                        var s0 = dir.Sim.f[0];
                        Vector3 p = s0.pos, fwd = s0.Forward, right = Vector3.Cross(Vector3.up, fwd);
                        float h = s0.def.height;
                        cam.targetTexture = rt;
                        Studio014(cam, rt, p + fwd * (1.55f * h) + Vector3.up * (.62f * h), p + Vector3.up * (.52f * h), 36f, $"f15_{who}_body_front");
                        Studio014(cam, rt, p + (fwd * 1.25f + right * .8f) * h + Vector3.up * (.66f * h), p + Vector3.up * (.52f * h), 36f, $"f15_{who}_body_three");
                        var head = view.Bone(HumanBodyBones.Head);
                        if (head != null) Studio014(cam, rt, head.position + fwd * (.5f * h) + Vector3.up * .03f, head.position + Vector3.up * .04f, 30f, $"f15_{who}_face");
                    }
                    // the walk: relaxed hands that swing with it
                    {
                        for (int k = 0; k <= 30; k++) { view.Walk(k / 30f, default, k == 0); dir.DebugRender(1f / 30f); }
                        Check(rig.OverrideClip == AnimatedFighterRig.WalkClip && hp.FollowShare[1] > .9f,
                            $"fingers015: {who} walks with the owner's walk ({rig.OverrideClip}), the gloves following its fingers ({hp.FollowShare[1]:0.00})");
                        HandShot(dir, cam, hrt, 0, 1, HandPose.Relaxed, $"f15_{who}_walk", "three");
                        var s0 = dir.Sim.f[0];
                        Vector3 p = s0.pos, fwd = s0.Forward, right = Vector3.Cross(Vector3.up, fwd);
                        float h = s0.def.height;
                        cam.targetTexture = rt;
                        for (int i = 0; i < 4; i++)
                        {
                            view.Walk(i * .26f, default, true);
                            dir.DebugRender(1f / 30f); dir.DebugRender(1f / 30f);
                            Studio014(cam, rt, p - right * (2.1f * h) + Vector3.up * (.55f * h), p + Vector3.up * (.5f * h), 34f, $"f15_{who}_walk_side{i}");
                        }
                    }
                    // the guard: the fist stays a fist (no following)
                    {
                        view.Override(null, 0);
                        for (int k = 0; k < 40; k++) dir.DebugRender(1f / 30f);
                        Check(hp.FollowShare[0] < .05f && hp.FollowShare[1] < .05f,
                            $"fingers015: in the guard {who}'s fists are the posed fist ({hp.FollowShare[0]:0.00}, {hp.FollowShare[1]:0.00} following the clip)");
                        HandShot(dir, cam, hrt, 0, 1, HandPose.GuardFist, $"f15_{who}_guard", "three");
                        HandShot(dir, cam, hrt, 0, 1, HandPose.GuardFist, $"f15_{who}_guard", "front");
                    }
                    dir.DebugView(1).SetHidden(false);
                }
            }
            finally
            {
                if (look != null) look.DebugDepthOfField = dofWas;
                cam.targetTexture = rt; cam.ResetAspect();
                hrt.Release();
            }
        }

        /// <summary>The farthest the hips get from where they start (flat) and the most they rise or sink, playing the clip on this body.</summary>
        static (float far, float rise) Travel015(Animator an, AnimationClip clip, float length)
        {
            var graph = PlayableGraph.Create("Octagon 015 travel");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "a", an);
            var p = AnimationClipPlayable.Create(graph, clip);
            p.SetApplyFootIK(false);
            output.SetSourcePlayable(p);
            var hips = an.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 first = Vector3.zero;
            float far = 0f, rise = 0f;
            int n = Mathf.Max(2, Mathf.CeilToInt(length * 30f) + 1);
            for (int i = 0; i < n; i++)
            {
                p.SetTime(Mathf.Min(length, i / 30f));
                graph.Evaluate(0);
                Vector3 h = an.transform.InverseTransformPoint(hips.position);
                if (i == 0) first = h;
                Vector3 d = h - first;
                far = Mathf.Max(far, new Vector2(d.x, d.z).magnitude);
                if (Mathf.Abs(d.y) > Mathf.Abs(rise)) rise = d.y;
            }
            graph.Destroy();
            return (far, rise);
        }

        /// <summary>"-labMoves clips015": the owner's new clips in the library and in the game: the extra takes of the head kick and
        /// the head hit, the flying knee (the game's leap, none of its own), the walk and the idles that loop, the roll up off the back;
        /// how far each take carries the hips on Clepto's body (the takes from Blender have a still root node, so whatever travel they
        /// have stays in the pose); film of each take of the head kick and of the roll-up. (The flying knee is in film010.)</summary>
        static void Clips015(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var lib = OctagonAnimLibrary.Load();
            int Who(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
            int a = Who("clepto"), b = Who("tp");
            if (a < 0 || b < 0) { Fail("clips015: roster ids missing"); return; }

            // 1. the library
            Check(lib.VariantCount("Roundhouse_Kick") == 3, $"clips015: three takes of the head kick ({lib.VariantCount("Roundhouse_Kick")}: the Mixamo one, the owner's roundhouse and the spinning one)");
            Check(lib.VariantCount("Head_Hit") == 2, $"clips015: two takes of the head hit ({lib.VariantCount("Head_Hit")})");
            var fk = lib.Clip(AnimatedFighterRig.FlyingKneeClip);
            Check(fk != null && fk.effector == OctagonAnimLibrary.Effector.LeftKnee && Mathf.Abs(fk.impact - .27f) < .02f && fk.end > .8f,
                $"clips015: the owner's flying knee strikes with the lead knee at {(fk != null ? fk.impact : -1f):0.00} s (Blender .27) and has landed by {(fk != null ? fk.end : -1f):0.00} s");
            var walk = lib.Clip(AnimatedFighterRig.WalkClip);
            Check(walk != null && walk.loop && walk.groundPace > 1.3f && walk.groundPace < 2f,
                $"clips015: the walk ({AnimatedFighterRig.WalkClip}) loops, its feet gripping at {(walk != null ? walk.groundPace : 0f):0.00} m/s (Walk_Forward's 1.63)");
            foreach (var n in new[] { AnimatedFighterRig.GestureIdle, AnimatedFighterRig.CasualIdle })
            {
                var c = lib.Clip(n);
                Check(c != null && c.loop, $"clips015: {n} loops ({(c != null ? c.length : 0f):0.0} s)");
            }
            Check(lib.Clip(AnimatedFighterRig.KipUpClip) != null, "clips015: the roll up off the back is in the library");

            // which takes move the fingers (humanoid finger muscles that change by more than a twentieth of their range): only those
            // bend the fighters' gloves when the hand pose follows the clip
            var bending = new List<string>(); var still = new List<string>();
            foreach (var c in lib.clips)
            {
                if (c == null || c.clip == null) continue;
                float range = 0f;
                foreach (var bnd in UnityEditor.AnimationUtility.GetCurveBindings(c.clip))
                {
                    if (!bnd.propertyName.Contains("Hand.")) continue; // "LeftHand.Index.1 Stretched" and the like (the wrist is "Left Hand Down-Up")
                    var curve = UnityEditor.AnimationUtility.GetEditorCurve(c.clip, bnd);
                    if (curve == null || curve.length == 0) continue;
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (var k in curve.keys) { lo = Mathf.Min(lo, k.value); hi = Mathf.Max(hi, k.value); }
                    range = Mathf.Max(range, hi - lo);
                }
                (range > .05f ? bending : still).Add(c.name);
            }
            Info($"clips015: {bending.Count} of {bending.Count + still.Count} takes move the fingers: {string.Join(", ", bending)}");
            Info($"clips015: still fingers in {string.Join(", ", still)}");

            // 2. how far the takes carry the hips
            var prefab = Resources.Load<GameObject>(dir.Data.fighters[a].resource);
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab);
                go.hideFlags = HideFlags.DontSave;
                try
                {
                    var an = go.GetComponentInChildren<Animator>();
                    foreach (var (n, limit) in new[] { ("Flying_Knee", .08f), ("Roundhouse_Kick__2", .17f), ("Roundhouse_Kick__spin", .1f), ("Walk_Stride", .1f),
                                                        ("Jumping_Head_Kick", -1f), ("Head_Hit__2", -1f), ("Kip_Up", -1f), ("Victory__2", -1f), ("Downed_Roll", -1f) })
                    {
                        var c = lib.Clip(n);
                        if (c == null || an == null) { Fail("clips015: no clip " + n); continue; }
                        var (far, rise) = Travel015(an, c.clip, c.length);
                        bool knee = n == "Flying_Knee";
                        if (n == "Roundhouse_Kick__2") // @flat30: it keeps 30 % of its 0.45 m step, so that it reaches the head from the game's range
                            Check(far > .09f && far < limit, $"clips015: {n} keeps 30 % of its step and no more ({far:0.00} m at most; 0.45 m in the take)");
                        else if (limit > 0) Check(far < limit && (!knee || Mathf.Abs(rise) < .08f),
                            $"clips015: {n} keeps the hips on the spot ({far:0.00} m at most{(knee ? $", height {rise:+0.00;-0.00} m: the leap is the game's" : "")})");
                        else Info($"clips015: {n} carries the hips {far:0.00} m at most, height {rise:+0.00;-0.00} m");
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }

            // 3. film: every take of the head kick, then the roll up off the back
            const float dt = 1f / 60f;
            int frames = 0;
            void Fresh(float dist) { dir.DebugStartFight(0, a, b); Unfreeze014(); Settle(dir, dist); }
            void Tick(FighterCommand ca, FighterCommand cb) { dir.Sim.Tick(ca, cb); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(dt); }
            void Side(int who, string name, float height)
            {
                var sim = dir.Sim;
                Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation; float fov = cam.fieldOfView;
                Vector3 line = sim.f[1].pos - sim.f[0].pos; line.y = 0;
                Vector3 f = line.sqrMagnitude > 1e-4f ? line.normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, f);
                Vector3 focus = (who < 0 ? sim.f[0].pos + line * .5f : sim.f[who].pos) + Vector3.up * height;
                cam.fieldOfView = 30f;
                cam.transform.position = focus - right * 3.6f + Vector3.up * .1f;
                cam.transform.LookAt(focus);
                Shot(cam, rt, name);
                cam.transform.SetPositionAndRotation(was, turn); cam.fieldOfView = fov;
                frames++;
            }
            try
            {
                int takes = lib.VariantCount("Roundhouse_Kick");
                for (int take = 0; take < takes; take++)
                {
                    AnimatedFighterRig.DebugStrikeTake = take;
                    Fresh(1.5f);
                    Tick(new FighterCommand { kick = true, level = true }, default);
                    string id = dir.Sim.f[0].move != null ? dir.Sim.f[0].move.id : "nothing";
                    int n = 0;
                    for (int k = 0; k < 70 && dir.Sim.f[0].mode == FighterMode.Attack; k++)
                    {
                        Tick(default, default);
                        if (k % 5 == 0) Side(-1, $"f15_kick{take}_{n++:00}", 1.05f);
                    }
                    Info($"clips015: head kick take {take} ({lib.Variant("Roundhouse_Kick", take)?.name}) thrown as {id}: {n} frames, it {(dir.Sim.f[0].stats.landed > 0 ? "landed" : "missed")}");
                }
            }
            finally { AnimatedFighterRig.DebugStrikeTake = -1; }
            try
            {
                AnimatedFighterRig.DebugKipUp = true;
                Fresh(1.0f);
                for (int k = 0; k < 60 && dir.Sim.f[1].mode != FighterMode.Knockdown && dir.Sim.f[1].mode != FighterMode.KO; k++)
                {
                    dir.Sim.f[1].daze = Mathf.Max(dir.Sim.f[1].daze, 99f);
                    Tick(k % 20 == 0 ? new FighterCommand { cross = true } : default, default);
                }
                var mode = dir.Sim.f[1].mode;
                Check(mode == FighterMode.Knockdown, $"clips015: a cross on a dazed TP puts him down ({mode})");
                for (int k = 0; k < 400 && dir.Sim.f[1].mode == FighterMode.Knockdown; k++) Tick(default, default);
                int n = 0;
                for (int k = 0; k < 150 && dir.Sim.f[1].mode == FighterMode.GetUp; k++)
                {
                    Tick(default, default);
                    if (k % 6 == 0) Side(1, $"f15_rollup_{n++:00}", .75f);
                }
                Check(n >= 8, $"clips015: TP rolls up off his back ({n} frames of it)");
                for (int k = 0; k < 24; k++) Tick(default, default);
                Side(1, $"f15_rollup_{n:00}_after", .95f);
            }
            finally { AnimatedFighterRig.DebugKipUp = null; }
            Pass($"clips015: {frames} frames of the owner's new clips");
        }
    }
}
