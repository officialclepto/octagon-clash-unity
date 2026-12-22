using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 010: the hands

        /// <summary>The five views of one hand: the direction from the hand to the lens in glove space (+Z the knuckles, +Y the back of
        /// the hand, +X the thumb's side; turned over for a mirrored hand) and which way is up in the picture.</summary>
        static readonly (string tag, Vector3 from, Vector3 up)[] HandViews =
        {
            ("front", new Vector3(0f, .22f, 1f), Vector3.up),        // the punching face
            ("knuckle", new Vector3(0f, 1f, .5f), Vector3.forward),  // over the back of the hand to the knuckles
            ("palm", new Vector3(.12f, -1f, .3f), Vector3.forward),  // the curled fingers and the thumb across them
            ("side", new Vector3(1f, -.12f, .1f), Vector3.up),       // the thumb's side
            ("three", new Vector3(.62f, -.36f, .72f), Vector3.up),   // three-quarter: from the front, below and the thumb's side
        };

        /// <summary>Where a pose's hand is in glove space, and how far away the lens stands (in wrist radii).</summary>
        static (Vector3 centre, float dist) HandFraming(HandPose p)
        {
            switch (p)
            {
                case HandPose.GuardFist: case HandPose.StrikeFist: return (new Vector3(0f, -.3f, 1.75f), 10f);
                case HandPose.ClinchGrip: case HandPose.GrappleGrip: case HandPose.SubmissionGrip: return (new Vector3(0f, -.4f, 2.1f), 11f);
                default: return (new Vector3(0f, -.3f, 2.5f), 12.5f);
            }
        }

        /// <summary>Build 009's rigid glove, kept in the Editor for the before pictures (the game no longer ships it).</summary>
        static UnityEngine.Object Build009Glove(string name, Type type) =>
            AssetDatabase.LoadAssetAtPath("Assets/TBC/Octagon/Editor/Build009Glove/" + name + (type == typeof(TextAsset) ? ".bytes" : ".png"), type);

        /// <summary>One hand of one fighter from the five views (or the one named), framed on the glove's own frame, so Build 009's rigid
        /// glove and the new hand are seen from the same place. What stands between the lens and the hand is cut away by the near plane.</summary>
        static void HandShot(OctagonFightDirector dir, Camera cam, RenderTexture rt, int fighter, int side, HandPose framing, string name,
            string only = null, List<Color32[]> into = null)
        {
            var g = dir.DebugView(fighter)?.rig?.Gloves;
            if (g == null || !g.Frame(side, out var wrist, out var rot, out var unit, out bool mirrored) || unit <= 0) { Fail("hand lab: no glove on " + name); return; }
            unit /= Mathf.Max(.01f, g.Fit(side)); // the same lens for Build 009's glove and the new hand fitted to the model: the size shows as it is
            var (centre, dist) = HandFraming(framing);
            Vector3 c = wrist + rot * (centre * unit);
            float near = cam.nearClipPlane, fov = cam.fieldOfView;
            Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
            foreach (var (tag, from, up) in HandViews)
            {
                if (only != null && tag != only) continue;
                Vector3 f = from; if (mirrored) f.x = -f.x;
                cam.transform.position = c + (rot * f).normalized * (dist * unit);
                cam.transform.LookAt(c, rot * up);
                cam.fieldOfView = 24f;
                cam.nearClipPlane = Mathf.Max(.01f, (dist - 3.3f) * unit);
                cam.targetTexture = rt;
                cam.Render(); // a warm-up frame: the first picture after a jump of the camera can be stale
                if (into != null) into.Add(ReadScene(cam, rt)); else Shot(cam, rt, name + "_" + tag);
            }
            cam.nearClipPlane = near; cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
        }

        /// <summary>The states of the before-and-after pictures and the pose each calls for.</summary>
        static readonly (string id, HandPose pose)[] HandStates =
        {
            ("guard", HandPose.GuardFist), ("jab", HandPose.StrikeFist), ("block", HandPose.GuardFist), ("clinch", HandPose.ClinchGrip),
            ("ground", HandPose.GrappleGrip), ("sub", HandPose.SubmissionGrip), ("ko", HandPose.KnockoutRelaxed),
        };

        /// <summary>Puts fighter 0 (me) into a state against fighter 1 and gives the hand to look at (0 left, 1 right). "ko" starts a
        /// fight of its own (it ends the fight).</summary>
        static int HandState(OctagonFightDirector dir, string state, int me, int other)
        {
            var sim = dir.Sim;
            void Tick(FighterCommand a = default, FighterCommand b = default) { sim.Tick(a, b); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
            void Ticks(int count) { for (int t = 0; t < count; t++) Tick(); }
            int Lead() => sim.f[0].LeadSide < 0 ? 0 : 1;
            switch (state)
            {
                case "guard": Settle(dir, 2.6f); Ticks(40); return Lead();
                case "jab":
                {
                    Settle(dir, 2.6f); Ticks(30);
                    int lead = Lead();
                    var hand = dir.DebugView(0).Bone(lead == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    Vector3 fwd = CombatGeometry.Flat(sim.f[1].pos - sim.f[0].pos).normalized;
                    Tick(new FighterCommand { jab = true });
                    float far = 0; int reach = 0;
                    for (int t = 1; t < 30; t++)
                    {
                        Tick();
                        float ahead = Vector3.Dot(hand.position - sim.f[0].pos, fwd);
                        if (ahead > far) { far = ahead; reach = t; }
                        else if (t > reach + 1) break;
                    }
                    return lead;
                }
                case "block":
                    // the guard up well before the jab lands: a block, not a parry (pressed .04-.16 s before the blow, the hand parries)
                    Settle(dir, 1.1f); Ticks(10);
                    for (int t = 0; t < 30; t++) Tick(new FighterCommand { block = true }, t == 12 ? new FighterCommand { jab = true } : default);
                    return 1 - Lead();
                case "clinch": Settle(dir, .85f); sim.DebugStartClinch(0); Ticks(40); return Lead();
                case "ground": Settle(dir, .85f); sim.DebugStartTakedown(0); Ticks(90); return Lead();
                case "sub":
                    Settle(dir, .85f); sim.DebugStartTakedown(0); Ticks(20);
                    sim.DebugPosition(GroundPosition.Mount); Ticks(25);
                    sim.DebugHoldHere(0, SubHold.Armbar); Ticks(30);
                    return 1;
                case "ko":
                {
                    dir.DebugStartFight(0, me, other);
                    sim = dir.Sim;
                    Settle(dir, 1f);
                    for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); sim.events.Clear(); }
                    sim.f[0].hp = 1;
                    var punch = new FighterCommand { cross = true };
                    for (int k = 0; k < 200 && sim.result == null; k++) { sim.Tick(default, k == 0 ? punch : default); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                    if (sim.result == null) { Fail("hand lab: no knockout for the ko pictures"); return 1; }
                    for (int k = 0; k < 45 && dir.DebugPostFight(1f / 30); k++) { }
                    return 1;
                }
            }
            return 1;
        }

        /// <summary>What is wrong with a fighter's new hands, or null.</summary>
        static string HandProblems(AnimatedFighterRig rig)
        {
            if (rig == null) return "no rig";
            var g = rig.Gloves;
            if (g == null || !g.Skinned) return "Build 009's glove";
            if (rig.Hands == null) return "no hand poses";
            for (int s = 0; s < 2; s++)
            {
                var r = g.Rig(s);
                if (r == null || r.renderer == null) return "no skinned hand " + s;
                var m = r.renderer.sharedMesh;
                if (m == null || m.blendShapeCount != SkinnedHands.PoseCount || m.bindposes.Length != SkinnedHands.BoneCount) return "the hand mesh";
                if (r.renderer.bones.Length != SkinnedHands.BoneCount || r.renderer.bones.Any(b => b == null)) return "its bones";
                var mats = r.renderer.sharedMaterials;
                if (mats.Length != m.subMeshCount || mats.Any(x => x == null)) return "its materials";
                var skin = mats.FirstOrDefault(x => x.name.Contains("fingers"));
                Color c = skin != null && skin.HasProperty("_BaseColor") ? skin.GetColor("_BaseColor") : Color.clear;
                if (!(c.r > c.b * 1.2f && c.r > .3f)) return $"fingers {c.r:0.00} {c.g:0.00} {c.b:0.00}";
                foreach (var b in r.bones) { var q = b.localRotation; if (float.IsNaN(q.x + q.y + q.z + q.w)) return "a bone's rotation is not a number"; }
            }
            if (g.Rig(0).mirrored == g.Rig(1).mirrored) return "both hands the same way round";
            return null;
        }

        /// <summary>Build 010: the hands file and the pose maths, without a fight.</summary>
        static void HandTests()
        {
            bool loaded = SkinnedHands.Load();
            Check(loaded, "hands: the hands file and its three maps load (Resources/Octagon/Gloves/mma_hands*)");
            if (!loaded) return;
            var bones = SkinnedHands.Bones;
            Check(bones.Length == SkinnedHands.BoneCount && SkinnedHands.Joints.Length == SkinnedHands.JointCount && SkinnedHands.PoseNames.Length == SkinnedHands.PoseCount
                  && Enumerable.Range(0, SkinnedHands.PoseCount).All(p => SkinnedHands.PoseNames[p] == ((HandPose)p).ToString()),
                $"hands: {bones.Length} bones, {SkinnedHands.Joints.Length} joints, and the poses in HandPose's order ({string.Join(", ", SkinnedHands.PoseNames)})");
            // the rotations the game makes from joint angles are the ones the file was built with, on both hands
            var rot = new Quaternion[bones.Length];
            float worst = 0, worstMirror = 0;
            for (int m = 0; m < 2; m++)
            {
                bool mir = m == 1;
                var flex = bones.Select(b => SkinnedHands.MirrorAxis(b.flex, mir)).ToArray();
                var dorsal = bones.Select(b => SkinnedHands.MirrorAxis(b.dorsal, mir)).ToArray();
                var along = bones.Select(b => SkinnedHands.MirrorAxis(b.along, mir)).ToArray();
                for (int p = 0; p < SkinnedHands.PoseCount; p++)
                {
                    SkinnedHands.JointRotations(SkinnedHands.Angles[p], flex, dorsal, along, rot);
                    for (int b = 1; b < bones.Length; b++)
                    {
                        float d = Quaternion.Angle(rot[b], SkinnedHands.MirrorRotation(SkinnedHands.Rotations[p][b], mir));
                        if (mir) worstMirror = Mathf.Max(worstMirror, d); else worst = Mathf.Max(worst, d);
                    }
                }
            }
            Check(worst < .2f && worstMirror < .2f, $"hands: every pose's joint angles give the bone rotations the file was built with, on both hands (worst {worst:0.00}°, mirrored {worstMirror:0.00}°)");
            var h0 = SkinnedHands.Hand(false); var h1 = SkinnedHands.Hand(true);
            Check(h0 != null && h1 != null && h0.vertexCount == h1.vertexCount && h0.blendShapeCount == SkinnedHands.PoseCount && h1.blendShapeCount == SkinnedHands.PoseCount
                  && h0.bindposes.Length == SkinnedHands.BoneCount && h0.subMeshCount == SkinnedHands.HandParts.Length,
                $"hands: the hand and its mirror image: {h0?.vertexCount} vertices in {h0?.subMeshCount} parts ({string.Join(", ", SkinnedHands.HandParts)}), {h0?.blendShapeCount} pose shapes, {h0?.bindposes.Length} bones");
            if (h0 == null || h1 == null) return;
            var v0 = h0.vertices; var v1 = h1.vertices; float off = 0;
            for (int i = 0; i < v0.Length; i++) off = Mathf.Max(off, (new Vector3(-v0[i].x, v0[i].y, v0[i].z) - v1[i]).magnitude);
            float sumOff = 0; int badBone = 0;
            foreach (var w in h0.boneWeights)
            {
                sumOff = Mathf.Max(sumOff, Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f));
                if (Mathf.Max(Mathf.Max(w.boneIndex0, w.boneIndex1), Mathf.Max(w.boneIndex2, w.boneIndex3)) >= SkinnedHands.BoneCount) badBone++;
            }
            Check(off < 1e-5f && sumOff < 1e-3f && badBone == 0, $"hands: the left hand is the right one's mirror image (off by {off:0.000000}), every vertex's weights add up to one ({sumOff:0.0000}) on the hand's own bones ({badBone} not)");
            int tris = 0; for (int k = 0; k < h0.subMeshCount; k++) tris += (int)h0.GetIndexCount(k) / 3;
            var dv = new Vector3[h0.vertexCount]; var counts = new List<string>();
            for (int p = 0; p < h0.blendShapeCount; p++)
            {
                h0.GetBlendShapeFrameVertices(p, 0, dv, null, null);
                int moved = 0; float most = 0;
                foreach (var d in dv) { float l = d.magnitude; if (l > 1e-6f) moved++; most = Mathf.Max(most, l); }
                counts.Add($"{h0.GetBlendShapeName(p).Replace("pose:", "")} {moved} ({most:0.00})");
            }
            Info($"hands: {tris} triangles and {h0.vertexCount} vertices a hand, the wrap {SkinnedHands.Cuff(false)?.vertexCount} vertices; corrective shapes (vertices moved, most in wrist radii): {string.Join(", ", counts)}");
        }

        /// <summary>"-labMoves hands": Build 010's hands. The hands file and the pose maths; every fighter has the new hands on both arms
        /// (their own bones, skinned, nine poses, their own skin); posing allocates nothing. Then pictures, all from the glove's own frame
        /// with the same lens and lights: Clepto's and TP's hands in the guard, a jab, a block, the clinch, on top on the mat, an armbar and
        /// knocked out, from the front, the knuckles, the palm, the thumb's side and three-quarter, with Build 009's rigid glove
        /// (hb_*_before) and the new hand (hb_*_after); the nine poses on Clepto's right hand (hp_*); a jab filmed frame by frame
        /// (hh_*_jab_film); and every fighter's lead hand before and after (hr_*).</summary>
        static void HandLab(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            HandTests();
            int Who(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
            int n = dir.Data.fighters.Length;
            var look = dir.DebugLook;
            bool dofWas = look != null && look.DebugDepthOfField;
            var hrt = new RenderTexture(720, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            void Fresh(int a, int b)
            {
                dir.DebugStartFight(0, a, b);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
            }
            try
            {
                if (look != null) look.DebugDepthOfField = false;
                cam.targetTexture = hrt; cam.ResetAspect();

                // Clepto and TP: Build 009's glove, then the new hand, in the same moments
                foreach (var (who, against) in new[] { ("clepto", "tp"), ("tp", "clepto") })
                {
                    int a = Who(who), b = Who(against);
                    if (a < 0 || b < 0) { Fail("hand lab: roster ids missing " + who + " / " + against); continue; }
                    for (int pass = 0; pass < 2; pass++)
                    {
                        bool after = pass == 1;
                        FighterGloves.ForceLegacy = !after;
                        FighterGloves.LegacyLoad = after ? null : (Func<string, Type, UnityEngine.Object>)Build009Glove;
                        Fresh(a, b);
                        if (!after) Check(!dir.DebugView(0).rig.Gloves.Skinned, $"hand lab: {who} wears Build 009's glove for the before pictures");
                        foreach (var (state, pose) in HandStates)
                        {
                            int side = HandState(dir, state, a, b);
                            if (state == "ko") foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                            HandShot(dir, cam, hrt, 0, side, pose, $"hb_{who}_{state}_{(after ? "after" : "before")}");
                            if (!after) continue;
                            var hp = dir.DebugView(0).rig.Hands;
                            var s0 = dir.Sim.f[0];
                            if (hp == null) { Fail($"hands: {who} has no hand poses"); continue; }
                            Check(hp.Target(side) == pose && hp.Weight(side, pose) > .85f,
                                $"hands: {who} {state} ({s0.mode}{(s0.role != GrappleRole.None ? " " + s0.role : "")}): the {(side == 0 ? "left" : "right")} hand is in {hp.Target(side)} ({hp.Weight(side, pose):0.00} of the way), wants {pose}");
                            if (state == "guard" && who == "clepto")
                            {
                                // posing both hands every frame: no garbage, and cheap
                                for (int k = 0; k < 30; k++) hp.Drive(s0, 1f / 60, false, 0, 0, 0);
                                long before = GC.GetAllocatedBytesForCurrentThread();
                                var clock = Stopwatch.StartNew();
                                for (int k = 0; k < 600; k++) hp.Drive(s0, 1f / 60, false, 0, 0, 0);
                                clock.Stop();
                                long made = GC.GetAllocatedBytesForCurrentThread() - before;
                                Check(made == 0, $"hands: posing both hands allocates nothing ({made} bytes over 600 frames; {clock.Elapsed.TotalMilliseconds * 1000 / 600:0} µs a frame for both hands on this PC)");
                                // the nine poses on his right hand
                                foreach (HandPose p in Enum.GetValues(typeof(HandPose)))
                                {
                                    hp.Override = p; hp.Set(0, p); hp.Set(1, p); hp.Snap();
                                    dir.DebugRender(1f / 60);
                                    HandShot(dir, cam, hrt, 0, 1, p, $"hp_{who}_{p}");
                                }
                                hp.Override = null;
                                // the baked hand stays inside its bounds in the widest poses (no popping out of view at the screen's edge)
                                var r = dir.DebugView(0).rig.Gloves.Rig(1);
                                var baked = new Mesh(); float outside = 0, front = 0;
                                foreach (var p in new[] { HandPose.GuardFist, HandPose.Open })
                                {
                                    hp.Override = p; hp.Set(0, p); hp.Set(1, p); hp.Snap();
                                    r.renderer.BakeMesh(baked, false); // world size, about the glove's own position and rotation
                                    var bb = r.renderer.localBounds;
                                    float most = float.MinValue, k = 1f / Mathf.Max(1e-6f, r.root.lossyScale.x);
                                    foreach (var w in baked.vertices)
                                    {
                                        var v = w * k; // in wrist radii, as the bounds
                                        outside = Mathf.Max(outside, Mathf.Max(Mathf.Max(bb.min.x - v.x, v.x - bb.max.x), Mathf.Max(Mathf.Max(bb.min.y - v.y, v.y - bb.max.y), Mathf.Max(bb.min.z - v.z, v.z - bb.max.z))));
                                        most = Mathf.Max(most, v.z);
                                    }
                                    if (p == HandPose.GuardFist) front = most;
                                    Info($"hands: {p} reaches {most:0.00} wrist radii from the wrist");
                                }
                                hp.Override = null;
                                UnityEngine.Object.DestroyImmediate(baked);
                                Check(outside <= 0f && front > 2.4f && front < 3.1f, $"hands: the hand stays inside its bounds open and closed (by {outside:0.00} out), and the fist's front is where Build 009's was ({front:0.00} wrist radii, 2.72)");
                                // a jab, frame by frame, from three-quarter
                                Settle(dir, 2.6f); for (int k = 0; k < 30; k++) { dir.Sim.Tick(default, default); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                                int lead = dir.Sim.f[0].LeadSide < 0 ? 0 : 1;
                                var film = new List<Color32[]>();
                                for (int k = 0; k < 18; k++)
                                {
                                    dir.Sim.Tick(k == 0 ? new FighterCommand { jab = true } : default, default); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt);
                                    if (k % 2 == 1) HandShot(dir, cam, hrt, 0, lead, HandPose.GuardFist, "", "three", film);
                                }
                                WriteTiles($"hh_{who}_jab_film", film, hrt.width, hrt.height, 3);
                            }
                        }
                    }
                }

                // every fighter: the new hands, checked; the lead hand before and after
                var odd = new List<string>(); var lengths = new List<string>(); int good = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool after = pass == 1;
                    FighterGloves.ForceLegacy = !after;
                    FighterGloves.LegacyLoad = after ? null : (Func<string, Type, UnityEngine.Object>)Build009Glove;
                    for (int i = 0; i < n; i += 2)
                    {
                        Fresh(i, (i + 1) % n);
                        Settle(dir, 2.6f);
                        for (int t = 0; t < 40; t++) { dir.Sim.Tick(default, default); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                        for (int k = 0; k < 2; k++)
                        {
                            if (k == 1 && i + 1 >= n) continue; // an odd roster: the last pairs with the first, already counted
                            var def = dir.Data.fighters[k == 0 ? i : (i + 1) % n];
                            int lead = dir.Sim.f[k].LeadSide < 0 ? 0 : 1;
                            HandShot(dir, cam, hrt, k, lead, HandPose.GuardFist, $"hr_{def.id}_{(after ? "after" : "before")}", "three");
                            if (!after) continue;
                            HandShot(dir, cam, hrt, k, lead, HandPose.GuardFist, $"hr_{def.id}_after", "palm");
                            string why = HandProblems(dir.DebugView(k).rig);
                            if (why == null) good++; else odd.Add(def.id + ": " + why);
                            for (int s = 0; s < 2; s++)
                            {
                                dir.DebugView(k).rig.Gloves.HandLengths(s, out float model, out float glove);
                                if (s == 0) lengths.Add($"{def.id} {model * 100:0.0}/{glove * 100:0.0} cm, fitted x{dir.DebugView(k).rig.Gloves.Fit(0):0.00} to {glove * dir.DebugView(k).rig.Gloves.Fit(0) * 100:0.0}");
                            }
                        }
                    }
                }
                Info("hands: each model's own hand (wrist to the middle finger's end marker, bind pose) against the new open hand sized from the wrist, and the size it is fitted to: " + string.Join(", ", lengths));
                Check(odd.Count == 0, $"hands: all {n} fighters have the new hands on both arms: their own bones, skinned, nine poses, mirror images, their own skin ({good} of {n}){(odd.Count > 0 ? ": " + string.Join("; ", odd.Take(5)) : "")}");
            }
            finally
            {
                FighterGloves.ForceLegacy = false; FighterGloves.LegacyLoad = null;
                if (look != null) look.DebugDepthOfField = dofWas;
                cam.targetTexture = rt; cam.ResetAspect();
                hrt.Release(); UnityEngine.Object.DestroyImmediate(hrt);
            }
        }

        // ------------------------------------------------------------------ Build 010: timing pays

        /// <summary>Build 010 strikes one by one, in the simulation: the rush and the flying knee, a miss and the second knee, the knee into a
        /// shot and into the dip before it, the superman punch, the spinning back fist after a miss, the clinch uppercut and the knee to the
        /// head; the odds of a flash knockout; STAND & BANG.</summary>
        static void MoveTests010()
        {
            var data = CombatData.Load();
            Check(data.version >= CombatData.CurrentVersion, $"the combat data is version {data.version} (this build writes {CombatData.CurrentVersion})");
            foreach (var id in new[] { "flying_knee", "shot_knee", "superman_punch", "spinning_backfist", "clinch_uppercut", "clinch_head_knee" })
                Check(data.Move(id) != null, $"the move {id} is in the data");
            string Thrown(Rig r, int who) => r.sim.f[who].move != null ? r.sim.f[who].move.id : "nothing";
            var fwd = new FighterCommand { move = new Vector2(0, 1) };

            // rush in, then KICK: the flying knee, off the mat and across the gap
            {
                var r = new Rig(dist: 2.8f);
                r.Run(20, t => fwd);
                float d0 = r.sim.Distance;
                Check(r.sim.f[0].rush >= FightSim.RushMin, $"the stick all the way forward rushes in (rush {r.sim.f[0].rush:0.00} s, {d0:0.00} m apart)");
                r.Step(new FighterCommand { move = new Vector2(0, 1), kick = true }, default);
                Check(Thrown(r, 0) == "flying_knee", $"KICK while rushing in is the flying knee ({Thrown(r, 0)})");
                float top = 0f, closest = 9f;
                for (int t = 0; t < 45; t++) { r.Step(default, default); top = Mathf.Max(top, r.sim.f[0].air); closest = Mathf.Min(closest, r.sim.Distance); }
                Check(top > .15f, $"the flying knee leaves the mat ({top * 100:0} cm at the top)");
                // the thumb lets go of the stick as the other one presses: it still leaps; a moment later the rush has run out
                var letGo = new Rig(dist: 2.8f);
                letGo.Run(20, t => fwd);
                letGo.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(letGo, 0) == "flying_knee", $"KICK pressed as the stick comes back still leaps ({Thrown(letGo, 0)})");
                var late = new Rig(dist: 2.8f);
                late.Run(20, t => fwd);
                late.Run(20);
                late.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(late, 0) != "flying_knee", $"a third of a second after the stick came back KICK is a kick again ({Thrown(late, 0)}, rush {late.sim.f[0].rush:0.00})");
                Check(closest < d0 - .8f, $"the flying knee covers the gap ({d0:0.00} m to {closest:0.00} m)");
                Check(r.Landed(0) > 0, "the flying knee lands on a man who stands there");
                Violations(r, "flying knee");
            }
            // one that misses leaves him stumbling, and a second one straight after is slower
            {
                var r = new Rig(dist: 2.8f);
                r.Run(20, t => fwd);
                r.Step(new FighterCommand { move = new Vector2(0, 1), kick = true }, default);
                var back = new FighterCommand { move = new Vector2(0, -1) };
                bool stumbled = false;
                for (int t = 0; t < 60 && r.sim.f[0].mode == FighterMode.Attack; t++) { r.Step(default, back); stumbled |= r.sim.f[0].stumbling; }
                Check(r.Landed(0) == 0 && stumbled, $"a flying knee at a man who backs away misses and leaves him stumbling (landed {r.Landed(0)}, stumbling {stumbled})");
                r.Place(2.8f);
                r.Run(20, t => fwd);
                r.Step(new FighterCommand { move = new Vector2(0, 1), kick = true }, default);
                Check(Thrown(r, 0) == "flying_knee" && r.sim.f[0].repeatMult < 1f && r.sim.f[0].moveScale > 1.1f,
                      $"a second flying knee straight after is slower and weaker (x{r.sim.f[0].moveScale:0.00} the time, x{r.sim.f[0].repeatMult:0.00} the damage)");
            }
            // KICK as he shoots: the knee into the shot. Thrown as he drives in it meets him and stops it; thrown at the level change, while
            // he is still out of reach, it misses (it is a read, not a button that always works)
            {
                var r = new Rig(dist: 1.4f);
                r.Step(default, new FighterCommand { grapple = true });
                Check(r.sim.f[1].mode == FighterMode.Shoot, $"GRAB at mid range shoots ({r.sim.f[1].mode})");
                for (int t = 0; t < 30 && r.sim.f[1].mode == FighterMode.Shoot && r.sim.f[1].modeTime < .17f; t++) r.Step(default, default);
                float d = r.sim.Distance;
                r.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(r, 0) == "shot_knee", $"KICK as he shoots is the knee into the shot ({Thrown(r, 0)}, {d:0.00} m apart as he drives in)");
                r.Run(40);
                Check(r.Landed(0) > 0 && r.sim.ground == null, $"the knee meets the shot and stops the takedown (landed {r.Landed(0)}, ground {(r.sim.ground != null ? "yes" : "no")})");
                Check(r.log.Any(e => e.text == "KNEE INTO THE SHOT!"), "and it is called: KNEE INTO THE SHOT!");
                Violations(r, "knee into the shot");
                var early = new Rig(dist: 1.4f);
                early.Step(default, new FighterCommand { grapple = true });
                early.Step(new FighterCommand { kick = true }, default);
                early.Run(40);
                Check(early.Landed(0) == 0, $"thrown at the level change, while he is still {1.4f:0.0} m away, the knee misses ({early.Landed(0)} landed)");
            }
            // and as he dips for it (the CPU's tell); a player's LEVEL doesn't dip
            {
                var r = new Rig(dist: 1.4f);
                r.Run(10, null, t => new FighterCommand { level = true });
                Check(r.sim.f[1].crouch < .05f, $"LEVEL on its own doesn't dip ({r.sim.f[1].crouch:0.00})");
                r.Run(10, null, t => new FighterCommand { dip = true });
                Check(r.sim.f[1].crouch > .55f, $"the tell dips the level ({r.sim.f[1].crouch:0.00})");
                r.Step(new FighterCommand { kick = true }, new FighterCommand { dip = true });
                Check(Thrown(r, 0) == "shot_knee", $"KICK as he dips is the knee ({Thrown(r, 0)})");
            }
            // superman punch: rush in, then CROSS
            {
                var r = new Rig(dist: 2.8f);
                r.Run(20, t => fwd);
                r.Step(new FighterCommand { move = new Vector2(0, 1), cross = true }, default);
                Check(Thrown(r, 0) == "superman_punch", $"CROSS while rushing in is the superman punch ({Thrown(r, 0)})");
                float top = 0f;
                for (int t = 0; t < 40; t++) { r.Step(default, default); top = Mathf.Max(top, r.sim.f[0].air); }
                Check(top > .04f && r.Landed(0) > 0, $"the superman punch hops in and lands ({top * 100:0} cm off the mat, landed {r.Landed(0)})");
                Violations(r, "superman punch");
            }
            // a kick that misses, then HOOK: the spinning back fist
            {
                var r = new Rig(dist: 1.75f);
                r.Step(new FighterCommand { kick = true }, default);
                for (int t = 0; t < 60 && r.sim.f[0].spinWindow <= 0f; t++) r.Step(default, default);
                Check(r.sim.f[0].spinWindow > 0f && r.Landed(0) == 0, "a body kick that misses opens the moment to spin");
                var walkIn = new FighterCommand { move = new Vector2(0, 1) }; // he steps in on the miss
                for (int t = 0; t < 30 && r.sim.Distance > 1.1f && r.sim.f[0].spinWindow > .12f; t++) r.Step(default, walkIn);
                Check(r.sim.f[0].spinWindow > 0f, $"he steps in on the miss while the moment to spin lasts ({r.sim.Distance:0.00} m, {r.sim.f[0].spinWindow:0.00} s left)");
                r.Step(new FighterCommand { hook = true }, default);
                Check(Thrown(r, 0) == "spinning_backfist", $"HOOK right after a miss is the spinning back fist ({Thrown(r, 0)})");
                r.Run(50);
                Check(r.Landed(0) > 0, $"the spinning back fist lands ({r.Landed(0)})");
                Violations(r, "spinning back fist");
            }
            // in the clinch: UPPER is the uppercut, KICK with LEVEL the knee to the head
            {
                var r = new Rig(dist: .8f);
                r.sim.DebugStartClinch(0);
                r.Run(20);
                r.Step(new FighterCommand { uppercut = true }, default);
                Check(Thrown(r, 0) == "clinch_uppercut", $"UPPER in the clinch is the uppercut ({Thrown(r, 0)})");
                r.Run(40);
                r.Step(new FighterCommand { kick = true, level = true }, default);
                Check(Thrown(r, 0) == "clinch_head_knee", $"KICK with LEVEL in the clinch is the knee to the head ({Thrown(r, 0)})");
                r.Run(40);
                Check(r.Landed(0) >= 2, $"both land ({r.Landed(0)})");
                Violations(r, "clinch uppercut and knee");
            }
            // the odds of a flash knockout
            {
                var r = new Rig();
                var o = r.sim.f[1];
                float P(string id, bool timed = true, bool shot = false) => r.sim.FlashChance(o, data.Move(id), timed, shot);
                float jab = P("jab"), cross = P("cross"), kick = P("head_kick"), knee = P("shot_knee", true, true), leap = P("flying_knee"), spin = P("spinning_backfist");
                Check(P("cross", false) == 0f && P("body_kick") == 0f, "an untimed shot, or one to the body, never flashes anyone out");
                Check(jab < cross && cross < kick && kick < leap && leap == spin && leap < knee,
                    $"a fresh chin: jab {jab * 100:0.00}% < cross {cross * 100:0.00}% < head kick {kick * 100:0.00}% < a leap or spin {leap * 100:0.0}% < knee into the shot {knee * 100:0.0}%");
                o.stamina = 10f; o.daze = 60f; o.knockdownsTotal = 2;
                float worn = P("cross");
                Check(worn > cross * 2f && worn <= data.rules.flashCap + 1e-4f, $"tired, hurt and dropped twice he goes out easier: a cross {cross * 100:0.0}% → {worn * 100:0.0}% (at most {data.rules.flashCap * 100:0}%)");
            }
            // STAND & BANG: GRAB neither clinches nor shoots
            {
                var r = new Rig(dist: .85f);
                r.sim.config.standAndBang = true;
                r.Run(40, At(0, () => new FighterCommand { grapple = true }));
                bool clinched = r.sim.clinch != null;
                r.Place(1.5f);
                r.Run(40, At(0, () => new FighterCommand { grapple = true }));
                Check(!clinched && r.sim.ground == null && r.sim.f[0].stats.takedownAttempts == 0, "STAND & BANG: GRAB neither clinches nor shoots");
            }
        }

        sealed class Tally010
        {
            public int fights, flash, flashDowns, knockdowns, signatures, clinches, takedowns, unfinished, specials, specialsLanded;
            public float seconds; // how long the fights lasted, added up
            public readonly Dictionary<FightMethod, int> ends = new Dictionary<FightMethod, int>();
            public readonly Dictionary<string, int> started = new Dictionary<string, int>(), landed = new Dictionary<string, int>();
            public readonly int[] koRound = new int[8];
            public static void Add(Dictionary<string, int> d, string k) { d.TryGetValue(k, out int n); d[k] = n + 1; }
            public static int Get(Dictionary<string, int> d, string k) => d.TryGetValue(k, out int n) ? n : 0;
            public int Ends(params FightMethod[] ms) => ms.Sum(m => ends.TryGetValue(m, out int n) ? n : 0);
            public float Share(int n) => n / (float)Mathf.Max(1, fights);
            public string Mix() => string.Join(", ", ends.OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value}")) + (unfinished > 0 ? $", unfinished {unfinished}" : "");
        }

        /// <summary>CPU against CPU without drawing (Normal and Hard, 3 x 90 s, every pairing of the roster in turn).</summary>
        /// <summary>"-labMoves film010": the Build 010 strikes in their moment, Clepto on TP, from the broadcast camera and from the side
        /// (f10_&lt;strike&gt;_&lt;frame&gt;_tv / _side): the flying knee and the superman punch off a rush, the knee into a shot, the spinning
        /// back fist after a miss, the uppercut and the knee to the head in the clinch, a flying knee that ends it (with the screen), and
        /// the screen of a rocked player.</summary>
        static void Film010(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("film010: roster ids missing"); return; }
            const float dt = 1f / 60f;
            var fwd = new FighterCommand { move = new Vector2(0, 1) };
            int frames = 0;
            void Fresh(float dist)
            {
                dir.DebugStartFight(0, a, b);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, dist);
            }
            void Tick(FighterCommand ca, FighterCommand cb)
            {
                dir.Sim.Tick(ca, cb);
                dir.DebugProcessEvents();
                dir.Sim.events.Clear();
                dir.DebugRender(dt);
            }
            void Frame(string name)
            {
                var sim = dir.Sim;
                Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation; float fov = cam.fieldOfView;
                Shot(cam, rt, name + "_tv");
                Vector3 line = sim.f[1].pos - sim.f[0].pos; line.y = 0;
                Vector3 f = line.normalized, right = Vector3.Cross(Vector3.up, f);
                Vector3 focus = sim.f[0].pos + line * .5f + Vector3.up * 1.05f;
                cam.fieldOfView = 30f;
                cam.transform.position = focus - right * 3.6f + Vector3.up * .1f; cam.transform.LookAt(focus);
                Shot(cam, rt, name + "_side");
                cam.transform.SetPositionAndRotation(was, turn); cam.fieldOfView = fov;
                frames++;
            }
            // films a strike from the tick it is pressed: a frame every 'every' ticks while it lasts
            void Film(string id, int every, int ticks, FighterCommand press, Func<int, FighterCommand> hold = null, Func<int, FighterCommand> other = null)
            {
                int n = 0;
                for (int k = 0; k <= ticks; k++)
                {
                    Tick(k == 0 ? press : hold != null ? hold(k) : default, other != null ? other(k) : default);
                    if (k % every == 0) Frame($"f10_{id}_{n++:00}");
                }
                Info($"film010 {id}: {n} frames; the strike {(dir.Sim.f[0].stats.landed > 0 ? "landed" : "did not land")}");
            }
            try
            {
                // the flying knee and the superman punch: rush in, then the button
                foreach (var (id, press) in new[] { ("flying_knee", new FighterCommand { move = new Vector2(0, 1), kick = true }), ("superman_punch", new FighterCommand { move = new Vector2(0, 1), cross = true }) })
                {
                    Fresh(2.8f);
                    for (int k = 0; k < 18; k++) Tick(fwd, default);
                    Frame($"f10_{id}_rush");
                    Film(id, 4, 36, press);
                    Check(dir.Sim.f[0].stats.specials > 0, $"film010: {id.Replace('_', ' ')} thrown off the rush");
                }
                // the knee into the shot: TP shoots, Clepto meets him as he drives in
                {
                    Fresh(1.4f);
                    Tick(default, new FighterCommand { grapple = true });
                    for (int k = 0; k < 30 && dir.Sim.f[1].mode == FighterMode.Shoot && dir.Sim.f[1].modeTime < .17f; k++) Tick(default, default);
                    Frame("f10_shot_knee_shoot");
                    Film("shot_knee", 3, 27, new FighterCommand { kick = true });
                }
                // the spinning back fist: a body kick that misses, TP steps in, HOOK
                {
                    Fresh(1.75f);
                    Tick(new FighterCommand { kick = true }, default);
                    for (int k = 0; k < 60 && dir.Sim.f[0].spinWindow <= 0f; k++) Tick(default, default);
                    for (int k = 0; k < 30 && dir.Sim.Distance > 1.1f && dir.Sim.f[0].spinWindow > .12f; k++) Tick(default, fwd);
                    Film("spinning_backfist", 3, 33, new FighterCommand { hook = true });
                }
                // the clinch: the uppercut, then the knee to the head
                foreach (var (id, press) in new[] { ("clinch_uppercut", new FighterCommand { uppercut = true }), ("clinch_head_knee", new FighterCommand { kick = true, level = true }) })
                {
                    Fresh(.8f);
                    dir.Sim.DebugStartClinch(0);
                    for (int k = 0; k < 24; k++) Tick(default, default);
                    Film(id, 3, 30, press);
                }
                // a flying knee that ends it, with the screen: the finish named
                {
                    Fresh(2.8f);
                    hudRef = dir.DebugHud;
                    dir.Sim.f[1].hp = 1f;
                    for (int k = 0; k < 18; k++) Tick(fwd, default);
                    for (int k = 0; k < 40 && dir.Sim.result == null; k++) Tick(k == 0 ? new FighterCommand { move = new Vector2(0, 1), kick = true } : default, default);
                    var res = dir.Sim.result;
                    Check(res != null && res.finish == "FLYING KNEE KO", $"film010: a flying knee that ends it is called a FLYING KNEE KO ({(res != null ? res.finish : "no result")})");
                    for (int k = 0; k < 6; k++) Tick(default, default);
                    Frame("f10_ko_flying_knee");
                    hudRef = null;
                }
                // a rocked player (Clepto, the red corner, is the player): the picture drains and a dark red edge beats
                {
                    Fresh(1.6f);
                    for (int k = 0; k < 50; k++)
                    {
                        dir.Sim.f[0].daze = 95f;
                        Tick(default, default);
                        if (k == 20 || k == 35 || k == 49) Frame($"f10_rocked_{k:00}");
                    }
                    Fresh(1.6f);
                    for (int k = 0; k < 20; k++) Tick(default, default);
                    Frame("f10_rocked_none");
                }
                Pass($"film010: {frames} frames of the Build 010 strikes, two cameras each");
            }
            finally { hudRef = null; }
        }

        /// <summary>"-labMoves rules010": the rules tests' fights over eight sets of seeds (96: the tests' four and four more), with each of
        /// the CPU's Build 010 moves left out in turn: which one ends fights.</summary>
        static void RulesParts010()
        {
            const int sets = 12;
            string Parts(string name, FightSim.Debug010 off, bool flash) => RulesSet010(name, off, CpuBrain.NewMoves.None, flash, sets);
            var lines = new List<string>
            {
                Parts("Build 010", FightSim.Debug010.None, true),
                Parts("combo daze off", FightSim.Debug010.ComboDaze, true),
                Parts("chin off", FightSim.Debug010.Chin, true),
                Parts("guard wear off", FightSim.Debug010.GuardWear, true),
                Parts("bonuses off", FightSim.Debug010.Bonuses, true),
                Parts("faster follow-ups off", FightSim.Debug010.FastFollow, true),
                Parts("flash off", FightSim.Debug010.None, false),
                Parts("all the harder hitting and flash off", FightSim.Debug010.All, false),
                RulesSet010("Build 009 (all off)", FightSim.Debug010.All, CpuBrain.NewMoves.All, false, sets),
            };
            Info($"the rules tests' fights, {sets * 12}:\n      " + string.Join("\n      ", lines));
            Pass("rules010: measured");
        }

        static readonly float[] FlashBy = new float[4];

        /// <summary>The 48 fights of the rules tests' mix (Clepto, TP and the two partners, Normal, the same seeds), with the flash rolls
        /// and Build 010's parts on or off: how they end, how much lands and how much is left of the loser.</summary>
        static (int fights, int judges, int subs, int kos, string text) RulesTally010(FightSim.Debug010 off, CpuBrain.NewMoves movesOff, bool flash, int sets)
        {
            string text = RulesSet010("", off, movesOff, flash, sets, out var ends, out int fights);
            int N(FightMethod m) => ends.TryGetValue(m, out int n) ? n : 0;
            return (fights, N(FightMethod.Decision) + N(FightMethod.Draw), N(FightMethod.Submission), N(FightMethod.KO) + N(FightMethod.TKO), text.TrimStart(':', ' '));
        }

        static string RulesSet010(string name, FightSim.Debug010 off, CpuBrain.NewMoves movesOff, bool flash, int sets) =>
            RulesSet010(name, off, movesOff, flash, sets, out _, out _);

        static string RulesSet010(string name, FightSim.Debug010 off, CpuBrain.NewMoves movesOff, bool flash, int sets, out Dictionary<FightMethod, int> ends, out int fights)
        {
            string[] ids = { "clepto", "tp", "sparring_mt", "sparring_wr" };
            ends = new Dictionary<FightMethod, int>();
            fights = 0; int knockdowns = 0, landed = 0, takedowns = 0, shots = 0; float damage = 0f, hpLeft = 0f;
            try
            {
                FightSim.DebugOff = off; CpuBrain.DebugMovesOff = movesOff; FightSim.DebugFlashScale = flash ? 1f : 0f;
                for (int set = 0; set < sets; set++)
                    for (int i = 0; i < ids.Length; i++)
                        for (int j = 0; j < ids.Length; j++)
                        {
                            if (i == j) continue;
                            var r = Soak(ids[i], ids[j], 100 + i * 10 + j + set * 1000, 60 * 60 * 6, out _);
                            fights++;
                            var res = r.sim.result;
                            if (res != null) { ends.TryGetValue(res.method, out int n); ends[res.method] = n + 1; }
                            for (int k = 0; k < 2; k++) { var st = r.sim.f[k].stats; knockdowns += st.knockdowns; landed += st.landed; damage += st.damage; takedowns += st.takedowns; shots += st.takedownAttempts; }
                            hpLeft += Mathf.Min(r.sim.f[0].hp, r.sim.f[1].hp);
                        }
            }
            finally { FightSim.DebugOff = FightSim.Debug010.None; CpuBrain.DebugMovesOff = CpuBrain.NewMoves.None; FightSim.DebugFlashScale = 1f; }
            int judged = (ends.TryGetValue(FightMethod.Decision, out int d) ? d : 0) + (ends.TryGetValue(FightMethod.Draw, out int dr) ? dr : 0);
            return $"{name}: {string.Join(", ", ends.OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value}"))}; to the judges {judged} of {fights}; " +
                   $"a fight: {landed / (float)fights:0} landed, {damage / fights:0} damage, {knockdowns / (float)fights:0.00} knockdowns, takedowns {takedowns / (float)fights:0.0} of {shots / (float)fights:0.0}, the one worse off ends on {hpLeft / fights:0} health";
        }

        static Tally010 CpuFights010(CombatData data, string[] ids, int count, int seed0, bool ko, bool bang, double budget, Stopwatch watch, List<float> odds = null)
        {
            var t = new Tally010();
            int[] inst = new int[2];
            for (int k = 0; k < count && watch.Elapsed.TotalSeconds < budget; k++)
            {
                int ia = k % ids.Length, ib = (ia + 1 + k / ids.Length) % ids.Length;
                if (ib == ia) ib = (ib + 1) % ids.Length;
                var diff = k % 3 == 2 ? Difficulty.Hard : Difficulty.Normal;
                var sim = new FightSim(data, new FightConfig { fighterA = ids[ia], fighterB = ids[ib], rounds = 3, roundSeconds = 90f, seed = seed0 + k, difficulty = diff, koMode = ko, standAndBang = bang });
                sim.phase = FightPhase.Fighting; sim.events.Clear();
                sim.f[0].pos = new Vector3(-1.45f, 0, 0); sim.f[0].yaw = Mathf.PI / 2;
                sim.f[1].pos = new Vector3(1.45f, 0, 0); sim.f[1].yaw = -Mathf.PI / 2;
                var a = new CpuBrain(0, diff, seed0 + k * 7 + 1); var b = new CpuBrain(1, diff, seed0 + k * 7 + 2);
                inst[0] = inst[1] = -1;
                for (int tick = 0; tick < 60 * 60 * 6 && sim.phase != FightPhase.Over; tick++)
                {
                    sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                    a.PostTick(sim); b.PostTick(sim);
                    for (int i = 0; i < 2; i++)
                    {
                        var f = sim.f[i];
                        if (f.move != null && f.moveInstance != inst[i]) { inst[i] = f.moveInstance; Tally010.Add(t.started, f.move.id); }
                    }
                    foreach (var e in sim.events)
                    {
                        if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.move != null) Tally010.Add(t.landed, e.move.id);
                        else if (e.type == FightEventType.ClinchStart) t.clinches++;
                        else if (e.type == FightEventType.TakedownLanded) t.takedowns++;
                    }
                    sim.events.Clear();
                }
                t.fights++;
                odds?.Add(sim.DebugFlashOdds);
                if (odds != null) for (int q = 0; q < 4; q++) FlashBy[q] += sim.DebugFlashOddsBy[q];
                for (int i = 0; i < 2; i++)
                {
                    var s = sim.f[i].stats;
                    t.flashDowns += s.flashDowns; t.knockdowns += s.knockdowns; t.signatures += s.signatures; t.specials += s.specials; t.specialsLanded += s.specialsLanded;
                }
                var res = sim.result;
                if (res == null) { t.unfinished++; continue; }
                t.ends.TryGetValue(res.method, out int n); t.ends[res.method] = n + 1;
                t.seconds += (res.round - 1) * 90f + res.time;
                if (res.flash) t.flash++;
                if (res.method == FightMethod.KO || res.method == FightMethod.TKO) t.koRound[Mathf.Clamp(res.round, 0, 7)]++;
            }
            return t;
        }

        /// <summary>Build 010: how the fights end now, how often the new strikes come and land, and what KO MODE and STAND & BANG change. The
        /// owner's plan: 3 to 8 % of fights end in a flash knockout. First the same fights with no flash roll coming true, their odds added
        /// up: the number to scale the odds by for 5 %.</summary>
        static void FlashLab(CombatData data)
        {
            var watch = Stopwatch.StartNew();
            string[] ids = data.fighters.Where(f => !f.trainingPartner).Select(f => f.id).ToArray();
            string[] news = { "flying_knee", "shot_knee", "superman_punch", "spinning_backfist", "clinch_uppercut", "clinch_head_knee" };
            var odds = new List<float>();
            Tally010 calm = null, old = null;
            // what each part of Build 010's harder hitting does to how fights end: the same 72 fights with no flash knockout, all of it on,
            // all of it off (Build 009's rules and CPU), and one part off at a time
            var parts = new (string name, FightSim.Debug010 off, bool noMoves)[]
            {
                ("Build 010", FightSim.Debug010.None, false), ("Build 009 (all off)", FightSim.Debug010.All, true), ("the new CPU moves off", FightSim.Debug010.None, true),
                ("the combo daze off", FightSim.Debug010.ComboDaze, false), ("the weakening chin off", FightSim.Debug010.Chin, false),
                ("guard wear off", FightSim.Debug010.GuardWear, false), ("timing bonuses off", FightSim.Debug010.Bonuses, false), ("faster follow-ups off", FightSim.Debug010.FastFollow, false),
            };
            try
            {
                FightSim.DebugFlashScale = 0f;
                foreach (var (name, off, noMoves) in parts)
                {
                    FightSim.DebugOff = off; CpuBrain.DebugNoNewMoves = noMoves;
                    var t = CpuFights010(data, ids, 72, 7000, false, false, watch.Elapsed.TotalSeconds + 20, watch, off == FightSim.Debug010.None && !noMoves ? odds : null);
                    if (calm == null) calm = t;
                    if (off == FightSim.Debug010.All) old = t;
                    int judged = t.Ends(FightMethod.Decision, FightMethod.Draw);
                    Info($"no flash, {name}: {t.Mix()}; to the judges {judged * 100f / Mathf.Max(1, t.fights):0}%; knockdowns {t.knockdowns}; R1 KOs {t.koRound[1]}");
                }
            }
            finally { FightSim.DebugFlashScale = 1f; FightSim.DebugOff = FightSim.Debug010.None; CpuBrain.DebugNoNewMoves = false; }
            float Rate(float k) => odds.Count == 0 ? 0f : odds.Average(x => 1f - Mathf.Exp(-k * x));
            float lo = 0f, hi = 64f;
            for (int i = 0; i < 40; i++) { float mid = (lo + hi) * .5f; if (Rate(mid) < .05f) lo = mid; else hi = mid; }
            // the rules tests' fights (Clepto, TP and the partners at Normal), 144 of them, against Build 009's rules: knockouts come easier, but the
            // fights still go to the judges and end in submissions (48 fights are too few for it: a few fights either way is noise)
            {
                var now = RulesTally010(FightSim.Debug010.None, CpuBrain.NewMoves.None, true, 12);
                var was = RulesTally010(FightSim.Debug010.All, CpuBrain.NewMoves.All, false, 12);
                Info($"the rules tests' 144 fights: Build 010 {now.text}\n      Build 009's rules: {was.text}");
                Check(now.judges >= .5f * was.judges && now.judges * 12 >= now.fights,
                      $"the rules tests' fights still go to the judges: {now.judges} of {now.fights} (Build 009's rules: {was.judges})");
                Check(now.subs >= .5f * was.subs, $"and still end in submissions: {now.subs} (Build 009's rules: {was.subs})");
                Check(now.kos >= was.kos, $"and more of them end in a knockout: {now.kos} (Build 009's rules: {was.kos})");
            }
            float byAll = Mathf.Max(1e-6f, FlashBy.Sum());
            Info($"where the flash odds come from: timed to perfection {FlashBy[0] / byAll * 100:0}%, loaded punch or third shot {FlashBy[1] / byAll * 100:0}%, other counters {FlashBy[2] / byAll * 100:0}%, knee to the head in the clinch {FlashBy[3] / byAll * 100:0}%");
            Info($"without flash knockouts, {calm.fights} fights: {calm.Mix()}; KOs by round R1 {calm.koRound[1]} · R2 {calm.koRound[2]} · R3 {calm.koRound[3]}; " +
                 $"flash odds a fight {(odds.Count > 0 ? odds.Average() : 0f):0.000} (most {(odds.Count > 0 ? odds.Max() : 0f):0.000}): {Rate(1f) * 100:0.0}% of fights would end in one; x{lo:0.000} the odds for 5%");
            var std = CpuFights010(data, ids, 108, 7000, false, false, watch.Elapsed.TotalSeconds + 40, watch);
            var ko = CpuFights010(data, ids, 36, 8000, true, false, watch.Elapsed.TotalSeconds + 17, watch);
            var koBase = CpuFights010(data, ids, 36, 8000, false, false, watch.Elapsed.TotalSeconds + 17, watch); // the same fights, standard rules
            var bang = CpuFights010(data, ids, 36, 9000, false, true, watch.Elapsed.TotalSeconds + 17, watch);
            string Rounds(Tally010 t) => $"R1 {t.koRound[1]} · R2 {t.koRound[2]} · R3 {t.koRound[3]}";
            Info($"{std.fights} CPU fights of {ids.Length} roster fighters (Normal and Hard, 3 x 90 s): {std.Mix()}; KOs by round {Rounds(std)}");
            Info($"flash knockouts end {std.flash} fights ({std.Share(std.flash) * 100:0.0}%); flash knockdowns {std.flashDowns}, all knockdowns {std.knockdowns}; signature combos landed {std.signatures}");
            Info("the new strikes, thrown / landed: " + string.Join(" · ", news.Select(id => $"{id} {Tally010.Get(std.started, id)}/{Tally010.Get(std.landed, id)}")) +
                 $"; leaps and spins {std.specialsLanded}/{std.specials}; clinches {std.clinches}, takedowns {std.takedowns}");
            Info($"KO MODE, {ko.fights} fights: {ko.Mix()}; flash KOs {ko.flash}; KOs by round {Rounds(ko)}");
            Info($"STAND & BANG, {bang.fights} fights: {bang.Mix()}; clinches {bang.clinches}, takedowns {bang.takedowns}");
            Check(std.unfinished + ko.unfinished + bang.unfinished == 0, $"every CPU fight reaches a result ({std.unfinished + ko.unfinished + bang.unfinished} unfinished)");
            Check(std.fights >= 60, $"enough fights to judge ({std.fights})");
            float flash = std.Share(std.flash);
            Check(flash >= .02f && flash <= .10f, $"flash knockouts end a few fights, not many ({flash * 100:0.0}% of {std.fights}; the plan: 3 to 8%)");
            foreach (var id in news) Check(Tally010.Get(std.started, id) > 0, $"the CPU throws the {id.Replace('_', ' ')} ({Tally010.Get(std.started, id)} in {std.fights} fights)");
            float leaps = (Tally010.Get(std.started, "flying_knee") + Tally010.Get(std.started, "superman_punch")) / (float)Mathf.Max(1, std.fights);
            Check(leaps >= .25f && leaps <= 3f, $"the CPU rushes in for a leap now and then ({leaps:0.00} a fight)");
            // against the same fights with Build 009's rules and CPU (these nine fighters, at Normal and Hard, knock each other out far more
            // often than the four of the rules tests: about one fight in nine goes to the judges)
            if (old != null)
            {
                int judgesNow = calm.Ends(FightMethod.Decision, FightMethod.Draw), judgesOld = old.Ends(FightMethod.Decision, FightMethod.Draw);
                Check(judgesNow * 2 >= judgesOld, $"no flash knockouts: fights still go to the judges about as often as with Build 009's rules and CPU ({judgesNow} against {judgesOld} of {calm.fights})");
                Check(calm.knockdowns <= old.knockdowns * 1.6f + 4, $"no flash knockouts: not many more knockdowns than with Build 009's rules and CPU ({calm.knockdowns} against {old.knockdowns})");
            }
            Check(news.Sum(id => Tally010.Get(std.landed, id)) > news.Length, $"the new strikes land ({news.Sum(id => Tally010.Get(std.landed, id))})");
            Check(std.signatures > 0, $"signature combos land in CPU fights ({std.signatures})");
            int finishes = std.Ends(FightMethod.KO, FightMethod.TKO, FightMethod.Submission), judges = std.fights - finishes;
            // the rules tests keep their own check (a sixth of the fights or more to the judges); these nine fighters went to the judges in one
            // fight in nine with Build 009's rules, and flash knockouts take a few of those
            float oldShare = old != null ? old.Share(old.Ends(FightMethod.Decision, FightMethod.Draw)) : .11f;
            Check(std.Share(judges) >= oldShare * .45f && finishes * 6 >= std.fights,
                $"with flash knockouts fights still go to the judges ({judges} of {std.fights}, {std.Share(judges) * 100:0}%; Build 009's rules and CPU {oldShare * 100:0}%)");
            float koStd = koBase.Share(koBase.Ends(FightMethod.KO, FightMethod.TKO)), koKo = ko.Share(ko.Ends(FightMethod.KO, FightMethod.TKO));
            float koTime = ko.seconds / Mathf.Max(1, ko.fights), baseTime = koBase.seconds / Mathf.Max(1, koBase.fights);
            // nine in ten of these fights end by knockout anyway, so KO MODE shows in how soon (and the share must not drop by more than chance)
            Check(koKo >= koStd - .06f && koTime < baseTime * .85f,
                $"KO MODE: the same {ko.fights} fights end sooner ({koTime:0} s against {baseTime:0} s on average) and by knockout as often ({koKo * 100:0}% against {koStd * 100:0}%)");
            Check(bang.clinches == 0 && bang.takedowns == 0 && bang.Ends(FightMethod.Submission) == 0, "STAND & BANG has no clinch, takedown or hold");
            Info($"flash lab {watch.Elapsed.TotalSeconds:0} s");
        }
    }
}
