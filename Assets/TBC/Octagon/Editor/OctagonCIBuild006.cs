using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 006: strike lab
        /// <summary>Batch entry: film every standing strike of the player fighter (Clepto) frame by frame for animation review.
        /// Writes lab_&lt;move&gt;_&lt;nn&gt;.png (side camera) and lab_&lt;move&gt;_tv.png (the broadcast camera at contact) to Logs/OctagonCI.</summary>
        public static void RunStrikeLab()
        {
            try
            {
                OctagonTools.GenerateAll();
                Directory.CreateDirectory(OutDir);
                var go = new GameObject("Octagon strike lab") { hideFlags = HideFlags.DontSave };
                try
                {
                    BroadcastLook.CaptureStills = true;
                    var dir = go.AddComponent<OctagonFightDirector>();
                    dir.Boot();
                    var cam = dir.FightCam;
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                    cam.targetTexture = rt;
                    hudRef = null; // fighters only
                    StrikeLab(dir, cam, rt, "clepto", "tp", "");
                    cam.targetTexture = null;
                    rt.Release();
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
            catch (Exception e) { Fail("strike lab: " + e); }
            Finish(Application.isBatchMode);
        }

        // ------------------------------------------------------------------ Build 006: checks and captures
        static void CaptureBuild006(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int ia = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), ib = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (ia < 0 || ib < 0) { Fail("build 006: roster ids clepto / tp missing"); return; }
            const float dt = 1f / 60f;
            var h = dir.DebugHud;
            string prevTouch = PlayerPrefs.GetString("octagon.touch", "");
            try
            {
                // ---- gloves: closed fists on both owner models
                dir.DebugStartFight(0, ia, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                var va = dir.DebugView(0); var vb = dir.DebugView(1);
                bool gloved = va?.rig != null && vb?.rig != null && va.rig.WearingGloves && vb.rig.WearingGloves;
                float handScale = va?.Bone(HumanBodyBones.LeftHand) != null ? va.Bone(HumanBodyBones.LeftHand).localScale.x : 1;
                Check(gloved && handScale < .5f, $"gloves: both fighters wear gloved fists over folded hands (hand scale {handScale:0.00})");

                // ---- punches: the stance holds (the old mirrored clips swapped the feet and spun the fighter), the procedural layer
                // runs, and the fist arrives on the opponent's drawn target
                var moves = new (string id, FighterCommand cmd, string style)[]
                {
                    ("jab", new FighterCommand { jab = true }, "jab"), ("cross", new FighterCommand { cross = true }, "cross"),
                    ("hook", new FighterCommand { hook = true }, "lead hook"), ("uppercut", new FighterCommand { uppercut = true }, "rear uppercut"),
                    ("body_jab", new FighterCommand { jab = true, level = true }, "body jab"),
                    ("rear_body_hook", new FighterCommand { uppercut = true, level = true }, "rear body hook"),
                };
                // Clepto (orthodox) throws every punch; Shane (southpaw: the lead is the right hand) throws the head shots
                int isp = Array.FindIndex(dir.Data.fighters, f => f.id == "shane");
                if (isp < 0) Fail("build 006: roster id shane (southpaw) missing");
                var attackers = isp >= 0 ? new[] { ia, isp } : new[] { ia };
                foreach (int att in attackers)
                foreach (var (id, cmd, style) in moves)
                {
                    if (att != ia && (id == "body_jab" || id == "rear_body_hook")) continue;
                    string who = $"{dir.Data.fighters[att].id}, {(dir.Data.fighters[att].Stance == Stance.Southpaw ? "southpaw" : "orthodox")}";
                    dir.DebugStartFight(0, att, ib);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, 1.0f);
                    var sim = dir.Sim;
                    for (int k = 0; k < 30; k++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(dt); }
                    var move = sim.ResolveMove(Translate(cmd), cmd.level);
                    if (move == null) { Fail("build 006: no move for " + id); continue; }
                    int impact = Mathf.RoundToInt((move.startup + move.active * .5f) * 60f), total = Mathf.CeilToInt((move.startup + move.active + move.recovery) * 60f);
                    float minGap = 9, reachErr = 9; string seen = null; float layerW = 0;
                    var v = dir.DebugView(0);
                    for (int k = 0; k < total; k++)
                    {
                        sim.Tick(k == 0 ? cmd : default, default);
                        dir.DebugProcessEvents(); sim.events.Clear();
                        dir.DebugRender(dt);
                        var a = sim.f[0];
                        Vector3 lead = v.Bone(a.LeadSide < 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                        Vector3 rear = v.Bone(a.LeadSide < 0 ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot).position;
                        minGap = Mathf.Min(minGap, Vector3.Dot(lead - rear, a.Forward));
                        if (k == impact && v.rig != null)
                        {
                            seen = v.rig.StrikeStyleName; layerW = v.rig.StrikeLayerWeight;
                            bool leftHand = (move.Limb == Limb.LeadHand) == (a.LeadSide < 0);
                            Vector3 wrist = v.Bone(leftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                            reachErr = Vector3.Distance(wrist, v.rig.StrikeTarget);
                        }
                    }
                    Check(minGap > .25f && seen == style && layerW > .95f && reachErr < .22f,
                        $"punch {id} ({who}): stance held (lead foot ahead by at least {minGap:0.00} m), style '{seen}' at weight {layerW:0.00}, fist {reachErr:0.00} m from its target");
                }

                // ---- gloves on the broadcast camera at a jab's impact
                dir.DebugStartFight(0, ia, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 1.05f);
                for (int k = 0; k < 30; k++) { dir.Sim.Tick(default, default); dir.Sim.events.Clear(); dir.DebugRender(dt); }
                for (int k = 0; k < 7; k++) { dir.Sim.Tick(k == 0 ? new FighterCommand { jab = true } : default, default); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(dt); }
                Shot(cam, rt, "16a_gloves_jab_impact");

                // ---- touch buttons: new art on every button, new default arcs, pressed state
                if (h != null)
                {
                    PlayerPrefs.DeleteKey("octagon.touch");
                    dir.DebugAttachHud();
                    h.SetScheme("buttons");
                    h.DebugSetLefty(false);
                    h.ShowTouchControls = true; h.Device = PromptDevice.Touch;
                    h.ShowScreen("fight");
                    Check(h.StyledTouchButtons == OctagonHud.TouchIds.Length && OctagonHud.CurrentTouchLayoutVersion >= 2,
                        $"controls: all {h.StyledTouchButtons} touch buttons wear the Build 006 art (family colour, gloss, ring, glow); layout v{OctagonHud.CurrentTouchLayoutVersion}");
                    for (int k = 0; k < 10; k++) h.UpdateFight(dir.Sim, dt, false, "");
                    for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30);
                    Shot(cam, rt, "16b_touch_buttons");
                    h.DebugHoldTouch("jab", true); h.DebugHoldTouch("block", true);
                    Shot(cam, rt, "16c_touch_buttons_pressed");
                    h.DebugHoldTouch("jab", false); h.DebugHoldTouch("block", false);
                    h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard;
                }
            }
            catch (Exception e) { Fail("build 006 captures: " + e); }
            finally
            {
                if (string.IsNullOrEmpty(prevTouch)) PlayerPrefs.DeleteKey("octagon.touch"); else PlayerPrefs.SetString("octagon.touch", prevTouch);
            }
        }

        static readonly (string id, FighterCommand cmd, float dist)[] LabMoves =
        {
            ("jab", new FighterCommand { jab = true }, 1.3f),
            ("cross", new FighterCommand { cross = true }, 1.3f),
            ("hook", new FighterCommand { hook = true }, 1.1f),
            ("uppercut", new FighterCommand { uppercut = true }, 1.05f),
            ("body_jab", new FighterCommand { jab = true, level = true }, 1.25f),
            ("body_hook", new FighterCommand { hook = true, level = true }, 1.1f),
            ("rear_body_hook", new FighterCommand { uppercut = true, level = true }, 1.1f),
            ("low_kick", new FighterCommand { lowKick = true }, 1.3f),
            ("body_kick", new FighterCommand { kick = true }, 1.35f),
            ("head_kick", new FighterCommand { kick = true, level = true }, 1.35f),
        };

        const int LabFrames = 8;

        /// <summary>"-labMoves jab,cross" on the command line films only those strikes.</summary>
        static HashSet<string> LabFilter()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-labMoves");
            return i >= 0 && i + 1 < args.Length ? new HashSet<string>(args[i + 1].Split(',')) : null;
        }

        static void StrikeLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, string attacker, string defender, string tag)
        {
            int ia = Array.FindIndex(dir.Data.fighters, f => f.id == attacker), ib = Array.FindIndex(dir.Data.fighters, f => f.id == defender);
            if (ia < 0 || ib < 0) { Fail($"strike lab: roster ids missing {attacker} / {defender}"); return; }
            const float dt = 1f / 60f;
            var filter = LabFilter();
            int filmed = 0;
            foreach (var (id, cmd, dist) in LabMoves)
            {
                if (filter != null && !filter.Contains(id)) continue;
                dir.DebugStartFight(0, ia, ib);
                // batch mode never advances a player-loop frame, and Unity skins each SkinnedMeshRenderer once per frame, so without
                // this every capture of a move shows the pose from its first render (the bones and gloves move, the skin does not)
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, dist);
                var sim = dir.Sim;
                for (int k = 0; k < 40; k++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(dt); }
                var move = sim.ResolveMove(Translate(cmd), cmd.level);
                if (move == null) { Fail("strike lab: no move for " + id); continue; }
                int total = Mathf.CeilToInt((move.startup + move.active + move.recovery) * 60f) + 10;
                int impact = Mathf.RoundToInt((move.startup + move.active * .5f) * 60f);
                var want = new SortedSet<int>();
                for (int n = 0; n < LabFrames; n++) want.Add(Mathf.RoundToInt(n * (total - 1) / (LabFrames - 1f)));
                want.Add(impact);
                int shot = 0;
                var bones = new System.Text.StringBuilder();
                for (int k = 0; k < total; k++)
                {
                    sim.Tick(k == 0 ? cmd : default, default);
                    dir.DebugProcessEvents();
                    sim.events.Clear();
                    dir.DebugRender(dt);
                    LogBones(bones, k, sim.f[0], sim.f[1], dir.DebugView(0), dir.DebugView(1));
                    if (k == impact)
                    {
                        Shot(cam, rt, $"lab{tag}_{id}_tv");
                        if (dir.DebugView(0) is FighterView va && va.Bone(HumanBodyBones.LeftHand) != null)
                        {
                            var fa0 = sim.f[0];
                            Vector3 Fw = fa0.Forward, Rt = fa0.Right;
                            bool leftPunch = move.Limb == Limb.LeadHand ? fa0.LeadSide < 0 : fa0.LeadSide > 0;
                            Vector3 fist = va.Bone(leftPunch ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                            float fov0 = cam.fieldOfView;
                            cam.fieldOfView = 24f;
                            cam.transform.position = fist + (leftPunch ? -Rt : Rt) * .75f + Vector3.up * .18f - Fw * .25f;
                            cam.transform.LookAt(fist);
                            Shot(cam, rt, $"lab{tag}_{id}_fist");
                            Vector3 face = va.Bone(HumanBodyBones.Head).position;
                            cam.transform.position = face + Fw * 1.15f + Rt * .45f - Vector3.up * .05f;
                            cam.transform.LookAt(face - Vector3.up * .12f);
                            Shot(cam, rt, $"lab{tag}_{id}_guard");
                            cam.fieldOfView = fov0;
                        }
                        var fa = sim.f[0]; var fb = sim.f[1]; var v = dir.DebugView(0); var vb = dir.DebugView(1);
                        if (fa.move != null && v != null && v.Bone(HumanBodyBones.LeftHand) != null)
                        {
                            Vector3 tip = CombatGeometry.StrikeTip(fa, fa.moveTime);
                            Vector3 hl = v.Bone(HumanBodyBones.LeftHand).position, hr = v.Bone(HumanBodyBones.RightHand).position;
                            Vector3 sl = v.Bone(HumanBodyBones.LeftUpperArm).position, sr = v.Bone(HumanBodyBones.RightUpperArm).position;
                            Vector3 fl = v.Bone(HumanBodyBones.LeftFoot).position, fr = v.Bone(HumanBodyBones.RightFoot).position;
                            Vector3 F = fa.Forward, R = fa.Right;
                            string L(Vector3 p) { Vector3 d = p - fa.pos; return $"(f{Vector3.Dot(d, F):+0.00;-0.00} r{Vector3.Dot(d, R):+0.00;-0.00} u{d.y:0.00})"; }
                            var rig = v.rig;
                            string layer = rig != null ? $" layer {rig.StrikeStyleName ?? "clip"} w {rig.StrikeLayerWeight:0.00}" : "";
                            Info($"  lab {id} tick {k} mode {fa.mode} t {fa.moveTime:0.000} ext {CombatGeometry.Extension(fa, fa.moveTime):0.00} tip {L(tip)} handL {L(hl)} handR {L(hr)} shL {L(sl)} shR {L(sr)} footL {L(fl)} footR {L(fr)} reachLimit {fa.reachLimit:0.00}{layer}");
                            if (vb?.rig != null)
                            {
                                vb.rig.VisualHurtbox(fb, move.Level, out var vis, out var sm);
                                Info($"  lab {id} target {move.Level}: drawn {L(vis)} sim {L(sm)} (drawn - sim {(vis - sm).y:+0.00;-0.00} up)");
                            }
                        }
                        else Info($"  lab {id} tick {k}: mode {fa.mode}, no move or no rig");
                    }
                    if (!want.Contains(k)) continue;
                    // three cameras: the attacker's left side, right side, and overhead
                    var a = sim.f[0]; var b = sim.f[1];
                    Vector3 line = b.pos - a.pos; line.y = 0;
                    Vector3 fwd = line.normalized, right = Vector3.Cross(Vector3.up, fwd);
                    Vector3 focus = a.pos + line * .42f + Vector3.up * 1.1f;
                    float fov = cam.fieldOfView;
                    cam.fieldOfView = 30f;
                    cam.transform.position = focus - right * 3.3f + Vector3.up * .15f; cam.transform.LookAt(focus);
                    Shot(cam, rt, $"lab{tag}_{id}_L{shot:00}");
                    cam.transform.position = focus + right * 3.3f + Vector3.up * .15f; cam.transform.LookAt(focus);
                    Shot(cam, rt, $"lab{tag}_{id}_R{shot:00}");
                    cam.transform.position = focus + Vector3.up * 3.6f - fwd * .01f; cam.transform.LookAt(focus, fwd);
                    Shot(cam, rt, $"lab{tag}_{id}_T{shot:00}");
                    shot++;
                    cam.fieldOfView = fov;
                }
                File.WriteAllText(Path.Combine(OutDir, $"lab{tag}_{id}_bones.txt"), bones.ToString());
                filmed++;
                Info($"strike lab {id}: {move.name} startup {move.startup:0.00}s active {move.active:0.00}s recovery {move.recovery:0.00}s, {shot} frames x 3 cameras");
            }
            Pass($"strike lab: filmed {filmed} strikes of {attacker}");
        }

        static readonly HumanBodyBones[] LabBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        /// <summary>One line per tick: mode, move time, then every lab bone of both fighters in the attacker's frame (f, r, u).</summary>
        static void LogBones(System.Text.StringBuilder sb, int tick, FighterState a, FighterState b, FighterView va, FighterView vb)
        {
            Vector3 F = a.Forward, R = a.Right;
            void P(Vector3 p) { Vector3 d = p - a.pos; sb.Append($" {Vector3.Dot(d, F):0.000},{Vector3.Dot(d, R):0.000},{d.y:0.000}"); }
            sb.Append($"{tick} {a.mode} {a.moveTime:0.000} |");
            foreach (var hb in LabBones) { var t = va?.Bone(hb); if (t != null) P(t.position); else sb.Append(" -"); }
            sb.Append(" |");
            foreach (var hb in LabBones) { var t = vb?.Bone(hb); if (t != null) P(t.position); else sb.Append(" -"); }
            sb.Append('\n');
        }

        static ActionRequest Translate(in FighterCommand c)
        {
            if (c.jab) return ActionRequest.Jab;
            if (c.cross) return ActionRequest.Cross;
            if (c.hook) return ActionRequest.Hook;
            if (c.uppercut) return ActionRequest.Uppercut;
            if (c.kick) return ActionRequest.Kick;
            if (c.lowKick) return ActionRequest.LowKick;
            return ActionRequest.None;
        }
    }
}
