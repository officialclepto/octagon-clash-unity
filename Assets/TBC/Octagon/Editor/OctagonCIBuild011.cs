using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 011: the face

        /// <summary>Every body with a face: the roster's models and the five create-a-fighter bodies.</summary>
        static readonly string[] FaceBodies = { "clepto", "tp", "ben", "blake", "courtney", "hayden", "james", "joseph", "justus", "shane", "cf_ath", "cf_fem", "cf_heavy", "cf_lean", "cf_mid" };

        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        /// <summary>"-labMoves facedump": every body's head as numbers (face frame, metres), for finding the eyes, the nose and the mouth.</summary>
        static void FaceDump011()
        {
            var lib = OctagonAnimLibrary.Load();
            string dir = Path.Combine(OutDir, "face011");
            Directory.CreateDirectory(dir);
            foreach (var key in FaceBodies)
            {
                var ch = lib != null ? lib.Character(key) : null;
                if (ch == null) { Fail("face dump: no character " + key); continue; }
                var go = UnityEngine.Object.Instantiate(ch.prefab);
                try
                {
                    var anim = go.GetComponentInChildren<Animator>();
                    var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                    SkinnedMeshRenderer smr = null;
                    foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (r.sharedMesh != null && head != null && Array.IndexOf(r.bones, head) >= 0 && (smr == null || r.sharedMesh.vertexCount > smr.sharedMesh.vertexCount)) smr = r;
                    if (smr == null || !FaceFrame.Of(smr, head, anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg), anim.GetBoneTransform(HumanBodyBones.RightUpperLeg), go.transform, out var frame)) { Fail("face dump: no head skin on " + key); continue; }
                    var mesh = smr.sharedMesh;
                    Check(mesh.isReadable, $"face dump: {key}'s mesh can be read in the game (Read/Write on)");
                    int hb = Array.IndexOf(smr.bones, head), nb = head.parent != null ? Array.IndexOf(smr.bones, head.parent) : -1;
                    FighterFace.Measure(mesh, hb, nb, frame, out var fp, out var onHead);
                    var normals = mesh.normals; var uv = mesh.uv;
                    var keep = new int[fp.Length];
                    int kept = 0;
                    for (int i = 0; i < fp.Length; i++) keep[i] = onHead[i] >= .05f ? kept++ : -1;
                    var sb = new StringBuilder(1 << 20);
                    var tex = smr.sharedMaterial != null ? smr.sharedMaterial.GetTexture("_BaseMap") ?? smr.sharedMaterial.mainTexture : null;
                    sb.Append("{\"body\":\"").Append(key).Append("\",\"albedo\":\"").Append(tex != null ? AssetDatabase.GetAssetPath(tex) : "").Append("\",\"metres\":").Append(F(frame.metres));
                    sb.Append(",\"verts\":").Append(mesh.vertexCount).Append(",\"subs\":").Append(mesh.subMeshCount).Append(",\"shapes\":").Append(mesh.blendShapeCount);
                    var guess = FighterFace.Guess(fp, onHead, key);
                    if (guess != null)
                    {
                        sb.Append(",\"guess\":{");
                        void P(string n, Vector3 p, bool last = false) => sb.Append('"').Append(n).Append("\":[").Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(p.z)).Append(']').Append(last ? "" : ",");
                        P("eyeL", guess.eyeL); P("eyeR", guess.eyeR); P("nose", guess.nose); P("mouth", guess.mouth); P("chin", guess.chin, true);
                        sb.Append('}');
                    }
                    sb.Append(",\"v\":[");
                    bool first = true;
                    for (int i = 0; i < fp.Length; i++)
                    {
                        if (keep[i] < 0) continue;
                        var n = frame.DirToFace(normals.Length > i ? normals[i] : Vector3.zero);
                        var t = uv.Length > i ? uv[i] : Vector2.zero;
                        if (!first) sb.Append(','); first = false;
                        sb.Append('[').Append(F(fp[i].x)).Append(',').Append(F(fp[i].y)).Append(',').Append(F(fp[i].z)).Append(',')
                          .Append(F(n.x)).Append(',').Append(F(n.y)).Append(',').Append(F(n.z)).Append(',').Append(F(t.x)).Append(',').Append(F(t.y)).Append(',').Append(F(onHead[i])).Append(']');
                    }
                    sb.Append("],\"t\":[");
                    first = true;
                    for (int sm = 0; sm < mesh.subMeshCount; sm++)
                    {
                        if (mesh.GetTopology(sm) != MeshTopology.Triangles) continue;
                        var tris = mesh.GetTriangles(sm);
                        for (int k = 0; k + 2 < tris.Length; k += 3)
                        {
                            int a = keep[tris[k]], b = keep[tris[k + 1]], c = keep[tris[k + 2]];
                            if (a < 0 || b < 0 || c < 0) continue;
                            if (!first) sb.Append(','); first = false;
                            sb.Append(a).Append(',').Append(b).Append(',').Append(c);
                        }
                    }
                    sb.Append("]}");
                    File.WriteAllText(Path.Combine(dir, key + ".json"), sb.ToString());
                    Info($"face dump: {key}: {kept} of {fp.Length} vertices on the head, {frame.metres:0.####} m a unit");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }

        // ------------------------------------------------------------------ Build 011 labs

        /// <summary>The face pictures' views (face frame): from the front a little above the guard, three-quarter and side from the
        /// fighter's right; and how far in front of the middle of the face the near plane may cut (what is between the lens and the face).</summary>
        static readonly (string tag, Vector3 dir, float clear)[] FaceViews =
        {
            ("front", new Vector3(0f, .16f, 1f), .075f),
            ("three", new Vector3(.62f, .1f, .78f), .1f),
            ("side", new Vector3(1f, .05f, .18f), .115f),
        };

        /// <summary>One close-up of a face, the lens on the face's own frame (it rides the head as the marks do).</summary>
        static Color32[] FaceShot(FighterFace face, Camera cam, RenderTexture rt, int view)
        {
            var m = face.Marks;
            Vector3 eyes = (m.eyeL + m.eyeR) * .5f, centre = (eyes + m.mouth) * .5f;
            centre.z = Mathf.Min(eyes.z, m.mouth.z) - .01f;
            Vector3 c = face.World(centre);
            float s = (face.World(m.eyeR) - face.World(m.eyeL)).magnitude / .064f; // the size of the face in the world
            Vector3 d = face.WorldDir(FaceViews[view].dir.normalized), up = face.WorldDir(Vector3.up);
            float dist = .42f * s;
            cam.transform.position = c + d * dist;
            cam.transform.LookAt(c, up);
            cam.fieldOfView = 24f;
            cam.nearClipPlane = Mathf.Max(.01f, dist - FaceViews[view].clear * s);
            cam.targetTexture = rt;
            ReadScene(cam, rt); // a warm-up frame: the first after a jump of the camera can be stale
            return ReadScene(cam, rt);
        }

        /// <summary>"-labMoves face011": every body of the roster in the fight's stages (clean, after two and three rounds, beaten), and the
        /// numbers behind the pictures: the marks found where they were set, the swelling out, the paint dark at the eye and wet under the cut,
        /// and what a repaint costs.</summary>
        static void FaceLab011(OctagonFightDirector dir, Camera cam)
        {
            const int FW = 640, FH = 720;
            var rt = new RenderTexture(FW, FH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var mainRt = cam.targetTexture; var hud = hudRef; hudRef = null;
            float near = cam.nearClipPlane, fov = cam.fieldOfView;
            Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
            var data = dir.Data;
            var seen = new HashSet<string>();
            var beaten = new List<Color32[]>(); var round2 = new List<Color32[]>();
            double paintMs = 0; long paintBytes = 0; int paints = 0, faces = 0;
            try
            {
                for (int i = 0; i < data.fighters.Length; i++)
                {
                    var fd = data.fighters[i];
                    if (string.IsNullOrEmpty(fd.model) || !seen.Add(fd.model)) continue;
                    dir.DebugStartFight(0, i, i == 1 ? 0 : 1);
                    Settle(dir, 2.6f);
                    for (int k = 0; k < 30; k++) dir.DebugRender(1f / 30);
                    var view = dir.DebugView(0);
                    var face = view.Face; var dmg = dir.Sim.f[0].face;
                    if (face == null || !face.Valid || dmg == null) { Fail($"face lab: {fd.id} ({fd.model}) has no face layer"); continue; }
                    faces++;
                    Check(!face.Guessed, $"face lab: {fd.id}'s marks are the ones set for {fd.model}, not a guess");
                    {
                        var cm = face.Marks;
                        float inner = Mathf.Min(Mathf.Min(face.Coverage(cm.eyeL), face.Coverage(cm.eyeR)), Mathf.Min(face.Coverage(cm.nose), face.Coverage(cm.mouth)));
                        float outer = Mathf.Min(Mathf.Min(face.Coverage(cm.Brow(-1)), face.Coverage(cm.Brow(1))), Mathf.Min(face.Coverage(cm.Under(-1)), face.Coverage(cm.Under(1))));
                        Check(inner > .9f && outer > .5f, $"face lab: {fd.id}'s face layer covers the eyes, the nose and the mouth ({inner:0.00}) and where cuts open ({outer:0.00}); {face.LayerTriangles} triangles");
                    }
                    var hidden = new List<Renderer>();
                    foreach (var r in view.root.GetComponentsInChildren<Renderer>())
                        if (r.enabled && r.gameObject.name.StartsWith("Glove")) { r.enabled = false; hidden.Add(r); }
                    void Stage(int st) { FaceDamageWindow.Stage(dmg, st); face.Update(dmg, 0f); }
                    var shots = new List<Color32[]>();
                    Stage(0); shots.Add(FaceShot(face, cam, rt, 0));
                    Stage(2); var r2 = FaceShot(face, cam, rt, 0); shots.Add(r2); round2.Add(r2);
                    Stage(3); shots.Add(FaceShot(face, cam, rt, 0));
                    Stage(4); var b4 = FaceShot(face, cam, rt, 0); shots.Add(b4); beaten.Add(b4);
                    shots.Add(FaceShot(face, cam, rt, 1)); shots.Add(FaceShot(face, cam, rt, 2));
                    WriteTiles("face011_" + fd.id, shots, FW, FH, 3);
                    foreach (var r in hidden) r.enabled = true;

                    // the numbers behind the beaten picture
                    var mk = face.Marks; Vector2 lo = face.PlaneLo, hi = face.PlaneHi;
                    Color Texel(Texture2D t, Vector3 p) => t.GetPixelBilinear((p.x - lo.x) / (hi.x - lo.x), (p.y - lo.y) / (hi.y - lo.y));
                    float Lum(Color c) => (c.r + c.g + c.b) / 3f;
                    Check(face.Weight(1) >= 90f, $"face lab: {fd.id}'s shut right eye is swollen out ({face.Weight(1):0} of 100)");
                    Check(face.Weight(4) >= 50f && face.Weight(0) >= 30f, $"face lab: {fd.id}'s nose and left eye are swollen ({face.Weight(4):0}, {face.Weight(0):0})");
                    float eye = Lum(Texel(face.Tint, mk.Eye(1))), edge = Lum(face.Tint.GetPixel(2, FighterFace.Size - 3));
                    Check(eye < .85f && edge > .97f, $"face lab: {fd.id}'s marks are dark at the shut eye ({eye:0.00}) and leave the edge of the layer alone ({edge:0.00})");
                    float wet = 0f;
                    for (int dx = -3; dx <= 3; dx++) for (int dy = -4; dy <= 1; dy++)
                        wet = Mathf.Max(wet, Texel(face.Wet, mk.Brow(1) + new Vector3(dx * .002f, dy * .003f, 0f)).a);
                    Check(wet > .15f, $"face lab: {fd.id}'s cut over the right eye bleeds (wet {wet:0.00})");
                    // a repaint: what it costs and that it makes no garbage (it runs at most four times a second in a fight)
                    face.Paint(dmg); // warm
                    long before = GC.GetTotalMemory(false);
                    var w = Stopwatch.StartNew();
                    for (int k = 0; k < 10; k++) { dmg.version++; face.Paint(dmg); }
                    w.Stop();
                    paintMs += w.Elapsed.TotalMilliseconds; paints += 10;
                    paintBytes = Math.Max(paintBytes, GC.GetTotalMemory(false) - before);
                    Stage(0);
                }
            }
            finally
            {
                cam.nearClipPlane = near; cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
                cam.targetTexture = mainRt; hudRef = hud;
                rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            }
            Check(faces >= 14, $"face lab: every body of the roster has a face ({faces})");
            // the Face Damage Tool's own check of every body (Validate all)
            {
                var lib = OctagonAnimLibrary.Load();
                var file = JsonUtility.FromJson<FaceMarkSet>(File.ReadAllText("Assets/TBC/Octagon/Resources/Octagon/Look/FaceMarks.json"));
                var mats = new MaterialLibrary();
                int bad = 0;
                foreach (var key in FaceBodies)
                {
                    string line = FaceDamageWindow.Check(key, lib, mats, file);
                    Info("face tool: " + line);
                    if (!line.StartsWith("OK ")) bad++;
                }
                mats.Dispose();
                Check(bad == 0, $"face tool: Validate all finds every body's face in order ({bad} with a problem)");
            }
            if (beaten.Count > 0) { WriteTiles("face011_all_beaten", beaten, FW, FH, 5); WriteTiles("face011_all_round2", round2, FW, FH, 5); }
            float ms = paints > 0 ? (float)(paintMs / paints) : 0f;
            Info($"face lab: a repaint takes {ms:0.00} ms in the editor; the heap grew {paintBytes} bytes over ten");
            Check(ms < 6f, $"face lab: a repaint is quick ({ms:0.00} ms in the editor)");
            Check(paintBytes < 32768, $"face lab: a repaint makes no garbage ({paintBytes} bytes over ten)");
        }

        /// <summary>A fight of two with nothing in the way: square on, this far apart, fresh.</summary>
        static void Square011(FightSim sim, float dist)
        {
            sim.clinch = null; sim.ground = null; sim.phase = FightPhase.Fighting;
            for (int i = 0; i < 2; i++)
            {
                var s = sim.f[i];
                s.mode = FighterMode.Neutral; s.move = null; s.modeTime = 0; s.role = GrappleRole.None;
                s.hp = 100; s.stamina = s.maxStamina = 100; s.daze = 0; s.guard = GuardLevel.None; s.counterWindow = 0; s.buffer = ActionRequest.None;
                s.pos = new Vector3(i == 0 ? -dist / 2 : dist / 2, 0, .3f); s.vel = Vector3.zero;
                s.yaw = i == 0 ? Mathf.PI / 2 : -Mathf.PI / 2;
            }
            sim.events.Clear();
        }

        static float LimbX011(FighterState s, MoveDef m) => m.Limb == Limb.LeadHand || m.Limb == Limb.LeadLeg ? s.LeadSide : -s.LeadSide;

        /// <summary>"-labMoves rules011": the face's rules. Where shots mark it, how often they cut, what a closing eye costs, what the
        /// cutman does, that the CPU goes after the eye, that the face leaves the rest of a fight alone, and how marked up CPU fights end.</summary>
        static void RulesLab011(CombatData data)
        {
            var watch = Stopwatch.StartNew();
            FightSim Fresh(string a, string b, int seed = 11, bool bang = false, int rounds = 3, float secs = 90f)
            {
                var sim = new FightSim(data, new FightConfig { fighterA = a, fighterB = b, seed = seed, standAndBang = bang, rounds = rounds, roundSeconds = secs });
                Square011(sim, 1.1f);
                return sim;
            }

            // where a shot lands: face to face, the left hand finds the right side of the face; a southpaw's the other way round
            {
                var sim = Fresh("clepto", "tp");
                var o = sim.f[1].face;
                string Side(FightSim on, string move)
                {
                    var d = on.f[1].face; d.Clear(); on.DebugMarkFace(0, move, 9f);
                    float r = d.zone[FaceDamage.EyeR] + d.zone[FaceDamage.CheekR], l = d.zone[FaceDamage.EyeL] + d.zone[FaceDamage.CheekL];
                    return r > l + 1e-5f ? "right" : l > r + 1e-5f ? "left" : "even";
                }
                var south = Fresh("shane", "tp");
                Check(sim.f[0].stance == Stance.Orthodox && south.f[0].stance == Stance.Southpaw, "rules011: Clepto stands orthodox, Shane southpaw");
                string got = $"orthodox jab {Side(sim, "jab")}, cross {Side(sim, "cross")}, lead hook {Side(sim, "hook")}, uppercut {Side(sim, "uppercut")}, head kick {Side(sim, "head_kick")}; " +
                             $"southpaw jab {Side(south, "jab")}, cross {Side(south, "cross")}, hook {Side(south, "hook")}";
                Info("rules011: where shots land on the face: " + got);
                Check(got == "orthodox jab right, cross left, lead hook right, uppercut left, head kick left; southpaw jab left, cross right, hook left",
                      "rules011: every shot marks the side of the face it lands on: " + got);
                int Most(string move)
                {
                    o.Clear(); sim.DebugMarkFace(0, move, 9f);
                    int best = 0; for (int z = 1; z < FaceDamage.Zones; z++) if (o.zone[z] > o.zone[best]) best = z;
                    return best;
                }
                Check(Most("jab") == FaceDamage.Nose && Most("cross") == FaceDamage.Nose, "rules011: straight punches mark the nose most");
                Check(Most("hook") == FaceDamage.CheekR && Most("head_kick") == FaceDamage.CheekL, "rules011: hooks and kicks mark the cheek they land on");
                Check(Most("uppercut") == FaceDamage.Mouth, "rules011: uppercuts mark the mouth");
                Check(Most("clinch_elbow") == FaceDamage.EyeR, "rules011: elbows mark the eye");
                o.Clear(); sim.DebugMarkFace(0, "jab", 9f);
                float one = o.zone[FaceDamage.Nose];
                for (int k = 0; k < 29; k++) sim.DebugMarkFace(0, "jab", 9f);
                Info($"rules011: one 9-point jab marks the nose {one:0.000}; thirty of them {o.zone[FaceDamage.Nose]:0.00}");
                Check(o.zone[FaceDamage.Nose] > .35f && o.zone[FaceDamage.Nose] < .9f, $"rules011: thirty clean jabs swell the nose without maxing it out ({o.zone[FaceDamage.Nose]:0.00})");

                // cuts: elbows open them most, a jab hardly ever, and beaten skin splits sooner
                float Rate(string move, float dmg, int n, float swollen = 0f)
                {
                    int cuts = 0;
                    for (int k = 0; k < n; k++)
                    {
                        o.Clear();
                        if (swollen > 0f) for (int z = 0; z < FaceDamage.Zones; z++) o.zone[z] = swollen;
                        sim.DebugMarkFace(0, move, dmg);
                        if (o.cutsOpened > 0) cuts++;
                    }
                    return cuts / (float)n;
                }
                float elbow = Rate("clinch_elbow", 10f, 20000), jab = Rate("jab", 10f, 80000), hook = Rate("hook", 10f, 40000), worn = Rate("hook", 10f, 40000, .8f);
                Info($"rules011: a clean 10-point shot opens a cut: elbow {elbow:P1}, hook {hook:P1}, jab {jab:P2}; a hook on a beaten face {worn:P1}");
                Check(elbow > .04f && elbow < .1f, $"rules011: an elbow cuts about one time in fifteen ({elbow:P1})");
                Check(jab > .001f && jab < .006f, $"rules011: a jab hardly ever cuts ({jab:P2})");
                Check(hook > .0035f && hook < .015f && worn > 1.8f * hook, $"rules011: a hook cuts now and then, beaten skin over twice as often ({hook:P1}, {worn:P1})");
            }

            // a shut eye: a fifth of the guards against shots from its side fail; the other side and the body are seen as before
            {
                var sim = Fresh("clepto", "tp");
                var o = sim.f[1].face;
                o.Clear(); o.zone[FaceDamage.EyeR] = 1f;
                int n = 20000, jabMiss = 0, crossMiss = 0, bodyMiss = 0;
                for (int k = 0; k < n; k++)
                {
                    if (sim.DebugBlindGuard(0, "jab")) jabMiss++;
                    if (sim.DebugBlindGuard(0, "cross")) crossMiss++;
                    if (sim.DebugBlindGuard(0, "body_jab")) bodyMiss++;
                }
                float jm = jabMiss / (float)n;
                Info($"rules011: with the right eye shut, guards against jabs fail {jm:P1}, against crosses {crossMiss / (float)n:P1}, against body jabs {bodyMiss / (float)n:P1}");
                Check(jm > .18f && jm < .26f && crossMiss == 0 && bodyMiss == 0, $"rules011: a shut eye misses about a fifth of the shots from its side ({jm:P1}) and only those");
                o.Clear(); o.cut[FaceDamage.BrowR] = 1f; o.blood[FaceDamage.BrowR] = 1f;
                Check(o.Blind(1) > .3f && o.Blind(-1) == 0f, $"rules011: blood from a cut over the eye runs into it ({o.Blind(1):0.00})");
            }

            // in a fight: a guard held up against jabs from the side of a shut eye lets about a fifth of them through
            {
                (int hits, int blocked, int jabs, int other) Guarding(bool shut)
                {
                    var sim = Fresh("clepto", "tp", 77, false, 3, 9999f);
                    int hits = 0, blocked = 0, jabs = 0, other = 0;
                    for (int rep = 0; rep < 160; rep++)
                    {
                        Square011(sim, 1.0f);
                        sim.f[1].face.Clear(); if (shut) sim.f[1].face.zone[FaceDamage.EyeR] = 1f;
                        sim.f[1].guardWear = 0f;
                        for (int t = 0; t < 70; t++)
                        {
                            sim.Tick(t == 16 ? new FighterCommand { jab = true } : default, new FighterCommand { block = true });
                            foreach (var e in sim.events)
                            {
                                if (e.attacker != 0 || e.move == null || e.move.id != "jab") continue;
                                if (e.type == FightEventType.Hit || e.type == FightEventType.Counter) hits++;
                                else if (e.type == FightEventType.Blocked || e.type == FightEventType.Parry) blocked++;
                                else if (e.type == FightEventType.Whiff || e.type == FightEventType.Evaded) other++;
                            }
                            sim.events.Clear();
                            sim.f[1].face.zone[FaceDamage.EyeR] = shut ? 1f : 0f; // the eye stays as it was set
                        }
                        jabs++;
                    }
                    return (hits, blocked, jabs, other);
                }
                var open = Guarding(false); var closed = Guarding(true);
                Info($"rules011: a held guard against {open.jabs} jabs: eyes open {open.hits} land, {open.blocked} blocked, {open.other} miss; right eye shut {closed.hits} land, {closed.blocked} blocked, {closed.other} miss");
                float share = closed.hits / (float)Mathf.Max(1, closed.hits + closed.blocked);
                Check(open.hits + open.blocked >= open.jabs * 8 / 10 && open.hits <= open.jabs / 20, "rules011: with both eyes open the held guard stops the jabs");
                Check(share > .1f && share < .34f, $"rules011: with the eye shut about a fifth of them get in ({share:P0})");
            }

            // the cutman: between rounds the cuts close part of the way, the blood is wiped, the swelling goes down a little
            {
                var d = new FaceDamage();
                d.cut[FaceDamage.BrowL] = .5f; d.blood[FaceDamage.BrowL] = .8f; d.zone[FaceDamage.EyeL] = .8f; d.blood[FaceDamage.NoseBleed] = .5f;
                d.Treat();
                Check(Mathf.Abs(d.cut[FaceDamage.BrowL] - .275f) < 1e-4f && Mathf.Abs(d.blood[FaceDamage.BrowL] - .096f) < 1e-4f && Mathf.Abs(d.zone[FaceDamage.EyeL] - .695f) < 1e-4f,
                      $"rules011: the cutman closes the cut part way ({d.cut[FaceDamage.BrowL]:0.000}), wipes the blood ({d.blood[FaceDamage.BrowL]:0.000}) and takes some swelling down ({d.zone[FaceDamage.EyeL]:0.000})");
                Check(d.cutman == "CUT OVER THE LEFT EYE CLOSED" && d.cutmanShort == "CUT CLOSED", "rules011: the round card says so: " + d.cutman + " / " + d.cutmanShort);
                d.Clear(); d.zone[FaceDamage.Nose] = .7f; d.Treat();
                Check(d.cutman == "THE NOSE ICED DOWN" && d.cutmanShort == "NOSE ICED", "rules011: a swollen nose is iced: " + d.cutman);
                d.Clear(); d.zone[FaceDamage.EyeR] = .6f; d.zone[FaceDamage.CheekR] = .5f; d.Treat();
                Check(d.cutman == "THE RIGHT EYE ICED DOWN" && d.cutmanShort == "EYE ICED", "rules011: a swollen eye is iced: " + d.cutman);
                d.Clear(); d.blood[FaceDamage.NoseBleed] = .3f; d.Treat();
                Check(d.cutman == "BLOOD WIPED AWAY", "rules011: a bloody nose is wiped: " + d.cutman);
                d.Clear(); d.zone[FaceDamage.CheekL] = .3f; d.Treat();
                Check(d.cutman == "" && d.cutmanShort == "", "rules011: a face with nothing to treat gets no line");

                // in a fight: a cut bleeds as the round goes on; the break treats it
                var sim = Fresh("clepto", "tp", 5, false, 3, 6f);
                var f = sim.f[1].face;
                f.cut[FaceDamage.BrowR] = .5f; f.blood[FaceDamage.BrowR] = .1f;
                for (int t = 0; t < 60 * 4 && sim.phase == FightPhase.Fighting; t++) { sim.Tick(default, default); sim.events.Clear(); }
                float bled = f.blood[FaceDamage.BrowR];
                Check(bled > .17f && bled < .26f, $"rules011: a cut of .5 bleeds down the face in four seconds (blood {bled:0.00})");
                for (int t = 0; t < 60 * 6 && sim.phase == FightPhase.Fighting; t++) { sim.Tick(default, default); sim.events.Clear(); }
                Check(sim.phase == FightPhase.RoundBreak && f.cut[FaceDamage.BrowR] < .3f && f.cutman.StartsWith("CUT OVER THE RIGHT EYE"),
                      $"rules011: at the break the cutman works on it (phase {sim.phase}, cut {f.cut[FaceDamage.BrowR]:0.00}, \"{f.cutman}\")");
            }

            // the CPU goes after a closing eye: more of its head shots come from that side
            {
                (float right, float left, int all) Sides(int shut, int seed)
                {
                    var sim = Fresh("clepto", "tp", seed, true, 5);
                    var cpu = new CpuBrain(0, Difficulty.Normal, seed * 7 + 1);
                    int inst = -1, right = 0, left = 0, all = 0;
                    for (int t = 0; t < 60 * 240; t++)
                    {
                        var me = sim.f[0]; var o = sim.f[1];
                        o.hp = 100; o.daze = 0; o.stamina = 100; me.hp = 100;
                        Array.Clear(o.face.zone, 0, FaceDamage.Zones); Array.Clear(o.face.cut, 0, FaceDamage.Spots); Array.Clear(o.face.blood, 0, FaceDamage.Streams);
                        if (shut != 0) o.face.zone[FaceDamage.EyeOf(shut)] = 1f;
                        sim.Tick(cpu.Finalize(cpu.Think(sim)), default);
                        cpu.PostTick(sim);
                        sim.events.Clear();
                        if (sim.phase == FightPhase.Over) break;
                        if (me.move != null && me.moveInstance != inst)
                        {
                            inst = me.moveInstance;
                            if (me.move.Level == StrikeLevel.Head)
                            {
                                all++;
                                if (FightSim.ArrivesOn(me, o, LimbX011(me, me.move)) > 0) right++; else left++;
                            }
                        }
                    }
                    return (right / (float)Mathf.Max(1, all), left / (float)Mathf.Max(1, all), all);
                }
                float baseR = 0, baseL = 0, huntR = 0, huntL = 0; int n0 = 0, n1 = 0, n2 = 0;
                for (int seed = 1; seed <= 3; seed++)
                {
                    var b = Sides(0, 300 + seed); baseR += b.right / 3f; baseL += b.left / 3f; n0 += b.all;
                    var r = Sides(1, 300 + seed); huntR += r.right / 3f; n1 += r.all;
                    var l = Sides(-1, 300 + seed); huntL += l.left / 3f; n2 += l.all;
                }
                Info($"rules011: the CPU's head shots on the right side of the face: {baseR:P0} of {n0}, {huntR:P0} of {n1} with that eye shut; on the left {baseL:P0}, {huntL:P0} of {n2} with that eye shut");
                Check(huntR > baseR + .06f && huntL > baseL + .06f, $"rules011: the CPU goes after the closing eye (right {baseR:P0} to {huntR:P0}, left {baseL:P0} to {huntL:P0})");
            }

            // the face has dice of its own: the same fight with and without faces runs the same until a face first sees less
            {
                (List<Vector4> trace, int firstBlind, string end) Run(int seed, bool noFace)
                {
                    FightSim.DebugNoFace = noFace;
                    try
                    {
                        var sim = Fresh("clepto", "tp", seed);
                        sim.f[0].pos = new Vector3(-1.45f, 0, 0); sim.f[1].pos = new Vector3(1.45f, 0, 0);
                        var a = new CpuBrain(0, Difficulty.Hard, seed * 7 + 1); var b = new CpuBrain(1, Difficulty.Hard, seed * 7 + 2);
                        var trace = new List<Vector4>(); int firstBlind = -1;
                        for (int t = 0; t < 60 * 60 * 6 && sim.phase != FightPhase.Over; t++)
                        {
                            sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                            a.PostTick(sim); b.PostTick(sim);
                            sim.events.Clear();
                            trace.Add(new Vector4(sim.f[0].pos.x + sim.f[0].pos.z * 3f, sim.f[1].pos.x + sim.f[1].pos.z * 3f, sim.f[0].hp, sim.f[1].hp));
                            if (firstBlind < 0 && !noFace)
                                for (int i = 0; i < 2; i++) if (sim.f[i].face.Blind(-1) > 0f || sim.f[i].face.Blind(1) > 0f) firstBlind = t;
                        }
                        var res = sim.result;
                        return (trace, firstBlind, res == null ? "unfinished" : $"{res.method} R{res.round} {res.time:0.0}s winner {res.winner}");
                    }
                    finally { FightSim.DebugNoFace = false; }
                }
                var one = Run(2026, false); var again = Run(2026, false);
                bool same = one.trace.Count == again.trace.Count && one.end == again.end;
                for (int t = 0; same && t < one.trace.Count; t++) same = one.trace[t] == again.trace[t];
                Check(same, $"rules011: the same seed fights the same fight with faces ({one.end})");
                int checkedFights = 0, wrong = 0; string note = "";
                for (int seed = 1; seed <= 6; seed++)
                {
                    var with = Run(4000 + seed, false); var without = Run(4000 + seed, true);
                    int diff = -1, len = Mathf.Min(with.trace.Count, without.trace.Count);
                    for (int t = 0; t < len && diff < 0; t++) if (with.trace[t] != without.trace[t]) diff = t;
                    if (diff < 0 && with.trace.Count != without.trace.Count) diff = len;
                    checkedFights++;
                    bool ok = diff < 0 || with.firstBlind >= 0 && diff >= with.firstBlind;
                    if (!ok) wrong++;
                    note += $"\n      seed {4000 + seed}: first blind tick {with.firstBlind}, first difference {diff}; {with.end} / without faces {without.end}";
                }
                Info("rules011: fights with and without faces:" + note);
                Check(wrong == 0, $"rules011: a face changes nothing in a fight until it first sees less ({wrong} of {checkedFights} fights went another way sooner)");
            }

            // CPU fights: how marked up they end, and what the face does to how they end (with the game's rates, and slower and faster ones)
            {
                var ids = data.fighters.Where(f => !f.trainingPartner).Select(f => f.id).ToArray();
                const int Fights = 72;
                (int ko, int subs, int judges, int cutFights, int cuts, int bruised, int swollen, int shut, int done, float headHits) Tally(bool noFace, float faceScale, float cutScale)
                {
                    FightSim.DebugNoFace = noFace; FightSim.DebugFaceScale = faceScale; FightSim.DebugCutScale = cutScale;
                    int ko = 0, subs = 0, judges = 0, cutFights = 0, cuts = 0, bruised = 0, swollen = 0, shut = 0, done = 0, hits = 0;
                    try
                    {
                        for (int k = 0; k < Fights && watch.Elapsed.TotalSeconds < 600; k++)
                        {
                            int ia = k % ids.Length, ib = (ia + 1 + k / ids.Length) % ids.Length;
                            if (ib == ia) ib = (ib + 1) % ids.Length;
                            var diff = k % 3 == 2 ? Difficulty.Hard : Difficulty.Normal;
                            var sim = new FightSim(data, new FightConfig { fighterA = ids[ia], fighterB = ids[ib], rounds = 3, roundSeconds = 90f, seed = 9100 + k, difficulty = diff });
                            sim.phase = FightPhase.Fighting; sim.events.Clear();
                            sim.f[0].pos = new Vector3(-1.45f, 0, 0); sim.f[0].yaw = Mathf.PI / 2;
                            sim.f[1].pos = new Vector3(1.45f, 0, 0); sim.f[1].yaw = -Mathf.PI / 2;
                            var a = new CpuBrain(0, diff, 9100 + k * 7 + 1); var b = new CpuBrain(1, diff, 9100 + k * 7 + 2);
                            float eye = 0f, zone = 0f;
                            for (int t = 0; t < 60 * 60 * 6 && sim.phase != FightPhase.Over; t++)
                            {
                                sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                                a.PostTick(sim); b.PostTick(sim);
                                sim.events.Clear();
                                if (noFace) continue;
                                for (int i = 0; i < 2; i++)
                                {
                                    var fc = sim.f[i].face;
                                    eye = Mathf.Max(eye, Mathf.Max(fc.zone[FaceDamage.EyeL], fc.zone[FaceDamage.EyeR]));
                                    for (int z = 0; z < FaceDamage.Zones; z++) zone = Mathf.Max(zone, fc.zone[z]);
                                }
                            }
                            done++;
                            hits += sim.f[0].stats.headLanded + sim.f[1].stats.headLanded;
                            var res = sim.result;
                            if (res != null && (res.method == FightMethod.KO || res.method == FightMethod.TKO)) ko++;
                            else if (res != null && res.method == FightMethod.Submission) subs++;
                            else judges++;
                            if (noFace) continue;
                            int opened = sim.f[0].face.cutsOpened + sim.f[1].face.cutsOpened;
                            cuts += opened; if (opened > 0) cutFights++;
                            if (zone >= .3f) bruised++;
                            if (eye >= FaceDamage.SwellFrom) swollen++;
                            if (eye >= .9f) shut++;
                        }
                    }
                    finally { FightSim.DebugNoFace = false; FightSim.DebugFaceScale = FightSim.DebugCutScale = 1f; }
                    return (ko, subs, judges, cutFights, cuts, bruised, swollen, shut, done, hits / (float)Mathf.Max(1, done));
                }
                float P(int x, int of) => x / (float)Mathf.Max(1, of);
                var o = Tally(true, 1f, 1f);
                Info($"rules011: {o.done} CPU fights without faces: KO/TKO {o.ko}, submissions {o.subs}, judges {o.judges}; {o.headHits:0} clean head shots a fight");
                var shipped = default((int ko, int subs, int judges, int cutFights, int cuts, int bruised, int swollen, int shut, int done, float headHits));
                foreach (var (fs, cs) in new[] { (1.6f, 1.6f), (1f, 1f), (.7f, .6f) })
                {
                    var w = Tally(false, fs, cs);
                    if (fs == 1f) shipped = w;
                    Info($"rules011: the same fights with faces{(fs == 1f ? " (as shipped)" : $" (marks x{fs}, cuts x{cs})")}: bruised {P(w.bruised, w.done):P0}, a swollen eye {P(w.swollen, w.done):P0}, " +
                         $"an eye nearly shut {P(w.shut, w.done):P0}, a cut {P(w.cutFights, w.done):P0} ({w.cuts} cuts); KO/TKO {w.ko}, submissions {w.subs}, judges {w.judges}");
                }
                var s = shipped;
                Check(s.done >= 48, $"rules011: enough CPU fights ran ({s.done})");
                Check(P(s.bruised, s.done) >= .6f, $"rules011: most fights leave a mark on a face ({P(s.bruised, s.done):P0})");
                Check(P(s.cutFights, s.done) >= .15f && P(s.cutFights, s.done) <= .5f, $"rules011: cuts open in some fights, not most ({P(s.cutFights, s.done):P0})");
                Check(P(s.swollen, s.done) >= .2f && P(s.swollen, s.done) <= .6f, $"rules011: an eye swells in a good share of fights ({P(s.swollen, s.done):P0})");
                Check(P(s.shut, s.done) <= .2f, $"rules011: an eye nearly shuts only in hard fights ({P(s.shut, s.done):P0})");
                Check(Mathf.Abs(P(s.ko, s.done) - P(o.ko, o.done)) <= .12f, $"rules011: the face changes the knockout rate only a little ({s.ko} of {s.done} with, {o.ko} of {o.done} without)");
            }
            Info($"rules011: {watch.Elapsed.TotalSeconds:0} s");
        }

        /// <summary>The tests' screen recorder: it does what it is asked and the test answers for the phone.</summary>
        sealed class FakeRecorder011 : KoShare.IRecorder
        {
            public bool available = true;
            public int starts, stops, cancels;
            public bool Available => available;
            public void Start(string answerTo) => starts++;
            public void Stop() => stops++;
            public void Cancel() => cancels++;
        }

        /// <summary>How many pixels of the HUD are on the screen.</summary>
        /// <summary>What of the HUD draws now (for a test that finds some of it on the screen).</summary>
        static string VisibleHud()
        {
            var canvas = hudRef != null ? hudRef.RootCanvas : null;
            if (canvas == null) return "no HUD";
            var seen = new List<string>();
            foreach (var g in canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
            {
                if (!g.enabled || g.color.a < .02f || g.canvasRenderer.GetInheritedAlpha() < .02f) continue;
                if (g is UnityEngine.UI.Text tx && string.IsNullOrEmpty(tx.text)) continue;
                var t = g.transform; string path = t.name;
                while (t.parent != null && t.parent != canvas.transform) { t = t.parent; path = t.name + "/" + path; }
                var r = ((RectTransform)g.transform).rect;
                seen.Add($"{path} {r.width:0}x{r.height:0}" + (g is UnityEngine.UI.Text tt ? " \"" + tt.text.Replace("\n", " ") + "\"" : ""));
                if (seen.Count >= 20) break;
            }
            return seen.Count > 0 ? string.Join("; ", seen) : "nothing";
        }

        static int HudPixels(Camera cam, RenderTexture rt)
        {
            if (!ReadHud(cam, rt, out var b, out var w)) return 0;
            int n = 0;
            for (int i = 0; i < b.Length; i++) if (b[i].r > 8 || b[i].g > 8 || b[i].b > 8 || w[i].r < 247 || w[i].g < 247 || w[i].b < 247) n++;
            return n;
        }

        /// <summary>"-labMoves share011": SHARE after a finish (with the tests' recorder in place of ReplayKit): offered after a KO, a TKO or a
        /// submission where the device can record, not after a decision or in training; the screen empties, the finish replays without the HUD,
        /// the share sheet comes up over the results, the results are not put up twice; a refusal or a failure goes back with a line saying so.</summary>
        static void ShareLab011(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var fake = new FakeRecorder011();
            KoShare.Test = null;
            Check(!KoShare.Supported, "share011: the editor has no screen recorder of its own (SHARE is the iPhone's)");
            {
                // the plugin is for the iPhone's Xcode project alone, and brings ReplayKit with it
                var pi = AssetImporter.GetAtPath("Assets/TBC/Octagon/Plugins/iOS/OctagonShare.mm") as PluginImporter;
                string frameworks = pi != null ? pi.GetPlatformData(BuildTarget.iOS, "FrameworkDependencies") ?? "" : "";
                Check(pi != null && pi.GetCompatibleWithPlatform(BuildTarget.iOS) && !pi.GetCompatibleWithPlatform(BuildTarget.Android) && !pi.GetCompatibleWithEditor()
                      && !pi.GetCompatibleWithAnyPlatform() && !pi.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) && frameworks.Contains("ReplayKit"),
                      $"share011: the share plugin is for the iPhone alone and links ReplayKit (frameworks \"{frameworks}\")");
            }
            {
                // the iPhone build's Info.plist gets the line iOS needs before Save Video (once, and only for an iPhone build)
                const string plist = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                                     "<plist version=\"1.0\">\n<dict>\n\t<key>CFBundleName</key>\n\t<string>Octagon Clash</string>\n\t<key>UIApplicationSceneManifest</key>\n\t<dict>\n\t\t<key>UIApplicationSupportsMultipleScenes</key>\n\t\t<false/>\n\t</dict>\n</dict>\n</plist>\n";
                string export = "Temp/OctagonPlist", path = Path.Combine(export, "Info.plist");
                Directory.CreateDirectory(export);
                File.WriteAllText(path, plist);
                OctagonIosBuild.OnPostprocessBuild(BuildTarget.Android, export);
                bool androidLeft = File.ReadAllText(path) == plist;
                OctagonIosBuild.OnPostprocessBuild(BuildTarget.iOS, export);
                string once = File.ReadAllText(path);
                OctagonIosBuild.OnPostprocessBuild(BuildTarget.iOS, export);
                bool twiceSame = File.ReadAllText(path) == once;
                string read = null;
                try
                {
                    var doc = new System.Xml.XmlDocument { XmlResolver = null };
                    using (var sr = new StringReader(once))
                    using (var xr = System.Xml.XmlReader.Create(sr, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null }))
                        doc.Load(xr);
                    var root = doc.SelectSingleNode("/plist/dict");
                    for (var n = root?.FirstChild; n != null; n = n.NextSibling)
                        if (n.Name == "key" && n.InnerText == OctagonIosBuild.PhotosKey) { read = n.NextSibling?.InnerText; break; }
                }
                catch (Exception e) { Info("share011: the plist doesn't read back: " + e.Message); }
                Check(androidLeft && twiceSame && read == OctagonIosBuild.PhotosWhy,
                      $"share011: an iPhone build's Info.plist gets the line for Save Video, once (\"{read}\"; another platform's left alone: {androidLeft})");
            }
            try
            {
                KoShare.Test = fake;
                dir.DebugStartFight(0, 0, 1);
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                for (int k = 0; k < 130; k++) dir.DebugTickRecord(default, default);
                // a cut or two first, for the results' CUTS OPENED row
                for (int k = 0; k < 40 && sim.f[1].face.cutsOpened == 0; k++) sim.DebugMarkFace(0, "clinch_elbow", 12f, 1f);
                sim.f[1].hp = 1;
                var punch = new FighterCommand { cross = true };
                for (int k = 0; k < 200 && sim.result == null; k++) { dir.DebugTickRecord(k == 0 ? punch : default, default); dir.DebugRender(FightSim.Dt); }
                if (sim.result == null) { Fail("share011: no knockout"); return; }
                for (int k = 0; k < 900 && dir.DebugPostFight(1f / 30); k++) { }
                for (int k = 0; k < 3000 && dir.DebugStepReplay(1f / 30); k++) { }
                for (int k = 0; k < 30; k++) dir.DebugShareStep(1f / 30);
                var hud = dir.DebugHud;
                Check(dir.DebugStateName == "Results" && hud.ResultShareShown && dir.DebugShareLabel == "SHARE KO",
                      $"share011: after a knockout the results offer SHARE KO (state {dir.DebugStateName}, label {dir.DebugShareLabel ?? "none"})");
                Shot(cam, rt, "share011_results");
                int shown = dir.DebugResultsShown;

                // what is offered when
                var method = sim.result.method;
                sim.result.method = FightMethod.Submission; string sub = dir.DebugShareLabel;
                sim.result.method = FightMethod.TKO; string tko = dir.DebugShareLabel;
                sim.result.method = FightMethod.Decision; string dec = dir.DebugShareLabel;
                sim.result.method = method;
                KoShare.Test = null; string none = dir.DebugShareLabel; KoShare.Test = fake;
                Check(sub == "SHARE SUB" && tko == "SHARE TKO" && dec == null && none == null,
                      $"share011: SHARE SUB after a tap-out, SHARE TKO after a stoppage, nothing after a decision ({dec ?? "none"}) or where the device can't record ({none ?? "none"})");

                // the flow: the screen empties while iOS asks, the replay of the finish runs once the recording has started, then the sheet
                dir.DebugShare();
                Check(dir.DebugStateName == "Sharing" && fake.starts == 1 && KoShare.State == KoShare.Phase.Asking, $"share011: SHARE starts the recording (state {dir.DebugStateName}, recorder {KoShare.State})");
                dir.DebugShareStep(1f / 30);
                int asking = HudPixels(cam, rt);
                if (asking > 0) Info("share011: on the screen while iOS asks: " + VisibleHud());
                Check(asking == 0, $"share011: nothing of the HUD on the screen while iOS asks ({asking} pixels)");
                Check(dir.DebugStateName == "Sharing", "share011: the replay waits for the recording to start");
                KoShare.Answer("OnShareRecording", "");
                dir.DebugShareStep(1f / 30);
                Check(dir.DebugStateName == "Replay" && dir.DebugSharing, $"share011: the recording on, the finish replays (state {dir.DebugStateName})");
                for (int k = 0; k < 45; k++) dir.DebugShareStep(1f / 30);
                int clip = HudPixels(cam, rt);
                Check(clip == 0, $"share011: the clip is the fight alone, no HUD ({clip} pixels)");
                Shot(cam, rt, "share011_clip");
                int steps = 0;
                while (dir.DebugStateName == "Replay" && steps++ < 3000) dir.DebugShareStep(1f / 30);
                Info($"share011: the shared clip is {steps / 30f + 1.5f:0.0} s long");
                Check(dir.DebugStateName == "Results" && fake.stops == 1 && KoShare.State == KoShare.Phase.Saving,
                      $"share011: at the end of the replay the clip is kept and the results come back (state {dir.DebugStateName}, recorder {KoShare.State}, stops {fake.stops})");
                Check(dir.DebugResultsShown == shown, $"share011: the results are not put up again, so a career fight counts once ({dir.DebugResultsShown - shown} more)");
                KoShare.Answer("OnShareSheet", "");
                Check(KoShare.State == KoShare.Phase.Sheet, "share011: the share sheet is up");
                KoShare.Answer("OnShareClosed", "shared");
                dir.DebugShareStep(1f / 30);
                Check(KoShare.State == KoShare.Phase.Idle && KoShare.Shared && hud.ResultNote == "CLIP SHARED", $"share011: shared, the results say so (\"{hud.ResultNote}\")");
                Check(hud.ResultShareShown, "share011: SHARE stays for another go");

                // iOS said no: back to the results with a line saying why
                dir.DebugShare();
                KoShare.Answer("OnShareFailed", "The user declined application recording");
                dir.DebugShareStep(1f / 30);
                Check(dir.DebugStateName == "Results" && hud.ResultNote.Contains("NOT ALLOWED") && KoShare.State == KoShare.Phase.Idle,
                      $"share011: a refusal goes back to the results with a line (state {dir.DebugStateName}, \"{hud.ResultNote}\")");
                Shot(cam, rt, "share011_refused");
                // the recording breaks off halfway
                dir.DebugShare(); KoShare.Answer("OnShareRecording", ""); dir.DebugShareStep(1f / 30);
                for (int k = 0; k < 20; k++) dir.DebugShareStep(1f / 30);
                KoShare.Answer("OnShareFailed", "Disk full");
                dir.DebugShareStep(1f / 30);
                Check(dir.DebugStateName == "Results" && hud.ResultNote.StartsWith("COULDN'T MAKE THE CLIP") && KoShare.State == KoShare.Phase.Idle && !dir.DebugSharing,
                      $"share011: a recording that breaks off goes back to the results (state {dir.DebugStateName}, \"{hud.ResultNote}\")");
                // no answer at all: after half a minute it gives up
                int cancels = fake.cancels;
                dir.DebugShare();
                for (int k = 0; k < 30 * 31 && dir.DebugStateName == "Sharing"; k++) dir.DebugShareStep(1f / 30);
                Check(dir.DebugStateName == "Results" && fake.cancels == cancels + 1 && KoShare.State == KoShare.Phase.Idle, $"share011: no answer from iOS: it gives up (state {dir.DebugStateName})");
                Check(dir.DebugResultsShown == shown, "share011: and never puts the results up again");

                // training: no SHARE
                dir.DebugStartFight(1, 0, 1);
                sim = dir.Sim;
                Check(sim.config.training, "share011: mode 1 is training");
                sim.result = new FightResult { method = FightMethod.KO, winner = 0 };
                sim.phase = FightPhase.Over;
                dir.DebugTickRecord(default, default);
                Check(dir.DebugShareLabel == null, "share011: no SHARE in training");
            }
            finally { KoShare.Test = null; KoShare.Abort(); }
        }
    }
}
