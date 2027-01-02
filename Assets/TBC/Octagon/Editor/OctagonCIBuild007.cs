using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 007: ground lab
        /// <summary>Batch entry: film the Build 007 ground game (closed guard, mount, punches, elbows, body shots, cover, strikes
        /// off the back, the pass, the bridge) from four cameras and check the bodies interlock. TP on top, Clepto underneath, as
        /// in the owner's Build 006 screenshot. Writes gl_&lt;scene&gt;_&lt;cam&gt;&lt;nn&gt;.png and bone logs to Logs/OctagonCI.</summary>
        public static void RunGroundLab()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false; // see RunAll
                OctagonTools.GenerateAll();
                Directory.CreateDirectory(OutDir);
                var go = new GameObject("Octagon ground lab") { hideFlags = HideFlags.DontSave };
                try
                {
                    BroadcastLook.CaptureStills = true;
                    var dir = go.AddComponent<OctagonFightDirector>();
                    dir.Boot(); OneCrowd(dir);
                    var cam = dir.FightCam;
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                    cam.targetTexture = rt;
                    hudRef = null; // fighters only
                    GroundLab(dir, cam, rt, "tp", "clepto");
                    cam.targetTexture = null;
                    rt.Release();
                }
                finally { BroadcastLook.CaptureStills = false; UnityEngine.Object.DestroyImmediate(go); }
            }
            catch (Exception e) { Fail("ground lab: " + e); }
            Finish(Application.isBatchMode);
        }

        /// <summary>Batch entry: the ground lab and the clinch lab in one Unity session.</summary>
        public static void RunLabs007()
        {
            string name = PlayerSettings.productName;
            Action desktop = null;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                OctagonTools.GenerateAll();
                OwnSettings();
                report.Clear(); failures = passes = 0; clock.Restart();
                Directory.CreateDirectory(OutDir);
                var go = new GameObject("Octagon labs") { hideFlags = HideFlags.DontSave };
                try
                {
                    BroadcastLook.CaptureStills = true;
                    var dir = go.AddComponent<OctagonFightDirector>();
                    dir.Boot(); OneCrowd(dir);
                    var cam = dir.FightCam;
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                    cam.targetTexture = rt;
                    hudRef = null;
                    // warm the arena lights and the broadcast camera before the first scene
                    dir.DebugStartFight(0, 0, 1); Settle(dir, 2f); for (int k = 0; k < 60; k++) dir.DebugRender(1f / 30);
                    var filter = LabFilter();
                    bool Want(string prefix) => filter == null || filter.Contains(prefix) || filter.Any(f => f.StartsWith(prefix));
                    if (filter != null && filter.Contains("as_notch")) { OctagonHud.DebugSafeArea = NotchArea; Info("every lab in this run has the free area of an iPhone with a notch (tablets: above the home bar)"); }
                    if (filter != null && filter.Contains("as_phone")) { desktop = AsPhone(dir); Info("every lab in this run is drawn with the phone's render profile, BALANCED"); }
                    if (filter != null && filter.Contains("nodoctor")) { FightSim.DebugNoDoctor = true; Info("the ringside doctor is off in this run (Build 014)"); }
                    if (Want("guard") || Want("mount") || Want("pass")) GroundLab(dir, cam, rt, "tp", "clepto");
                    // swap_<scene>: the same scene with the roles swapped (the smaller Clepto on top of the bigger TP)
                    if (filter != null && filter.Any(f => f.StartsWith("swap_"))) GroundLab(dir, cam, rt, "clepto", "tp", "swap_");
                    if (Want("clinch")) ClinchLab(dir, cam, rt, "clepto", "tp");
                    if (Want("holds")) { HoldLab(dir, cam, rt, "clepto", "tp"); hudRef = null; Lap("holds"); } // Build 008
                    if (Want("gloves")) { GloveLab(dir, cam, rt, filter != null && filter.Contains("gloves_diag")); hudRef = null; Lap("gloves"); } // Build 008
                    if (Want("hands")) { HandLab(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("hands"); } // Build 010
                    if (Want("moves010")) { MoveTests010(); Lap("Build 010 moves"); } // Build 010
                    if (Want("flash")) { FlashLab(dir.Data); Lap("flash"); } // Build 010
                    if (Want("rules010")) { RulesParts010(); Lap("rules010"); } // Build 010
                    if (Want("film010")) { Film010(dir, cam, rt); hudRef = null; Lap("film010"); } // Build 010
                    if (filter != null && filter.Contains("facedump")) { FaceDump011(); Lap("face dump"); } // Build 011
                    if (Want("face011")) { FaceLab011(dir, cam); Lap("face011"); } // Build 011
                    if (Want("rules011")) { RulesLab011(dir.Data); Lap("rules011"); } // Build 011
                    if (Want("share011") || Want("share014")) { ShareLab014(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("share014"); } // Build 011; Build 014 makes its own clip
                    if (Want("rules012")) { RulesLab012(dir.Data); Lap("rules012"); } // Build 012
                    if (Want("ground012")) { Ground012(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("ground012"); } // Build 012
                    if (Want("film012")) { Film012(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("film012"); } // Build 012
                    if (Want("rules013")) { RulesLab013(dir.Data); Lap("rules013"); } // Build 013
                    if (Want("career013")) { Career013(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("career013"); } // Build 013
                    Labs014(dir, cam, rt, Want); // Build 014: the officials, the face-off, the doctor
                    Labs015(dir, cam, rt, Want); // Build 015: the rebuilt fighters, their finger bones and the owner's new clips
                    Labs016(dir, cam, rt, Want); // Build 016: the KO fall, FIRST NIGHT, fight IQ, the new moves, skin tones, challenges, photo mode, sound
                    Labs017(dir, cam, rt, Want); // Build 017: footwork, the cage
                    Labs018(dir, cam, rt, Want); // Build 018: finishing a downed fighter, Ground School
                    Labs019(dir, cam, rt, Want); // Build 019: the overhaul
                    if (Want("crowd")) { CrowdCheck(dir); Lap("crowd"); } // Build 008
                    if (Want("tester")) { TesterCheck(dir, cam, rt); hudRef = null; Lap("tester"); } // Build 008
                    if (Want("grip")) { GripHud(dir, cam, rt); hudRef = null; Lap("grip hud"); } // Build 008 (the robot)
                    if (Want("look")) { LookLab(dir, cam, rt); hudRef = null; Lap("look"); } // Build 009 (the owner's reference picture)
                    if (Want("roster")) { RosterBuild009(dir, cam, rt); hudRef = null; Lap("roster"); } // Build 009
                    if (Want("class")) { ClassRulesBuild009(dir.Data); ClassLab(dir, cam, rt); hudRef = null; Lap("submission class"); } // Build 009
                    if (filter != null && filter.Contains("holds_swap")) { HoldLab(dir, cam, rt, "tp", "clepto", "swap_"); hudRef = null; Lap("holds swapped"); }
                    if (filter == null || filter.Contains("holds_all")) { HoldsEverySkin(dir, cam, rt); hudRef = null; Lap("holds on every skin"); } // Build 008
                    if (filter != null && filter.Contains("knee")) { KneeBuild007(dir, cam, rt, true); hudRef = null; Lap("knee"); }
                    if (filter != null && filter.Any(f => f.StartsWith("kicks"))) { KickBuild007(dir, cam, rt, true); hudRef = null; Lap("kicks"); }
                    if (filter != null && filter.Contains("punches")) { PunchBuild007(dir, cam, rt, true); hudRef = null; Lap("punches"); }
                    if (filter != null && filter.Contains("sim")) SimBuild007(); // the Build 007 sim checks without the full capture
                    if (Want("finish")) { FinishLab(dir, cam, rt); hudRef = null; Lap("finish"); }
                    if (filter != null && filter.Contains("mat")) { MatBuild007(dir, true); Lap("mat"); }
                    if (filter != null && filter.Contains("mat_nolive")) { AnimatedFighterRig.DebugNoLiveIdle = true; try { Info("mat: again, without the living idle"); MatBuild007(dir, true); } finally { AnimatedFighterRig.DebugNoLiveIdle = false; } Lap("mat without the living idle"); } // Build 018
                    if (filter != null && filter.Contains("feet")) { FeetBuild007(dir, true); Lap("feet"); }
                    if (filter != null && filter.Contains("effects")) EffectsBuild007();
                    if (filter != null && filter.Contains("phone")) { PhoneBuild007(dir, cam, rt, true); hudRef = null; Lap("phone"); }
                    if (filter != null && filter.Contains("stain")) { StainBuild007(dir, cam, rt, true); hudRef = null; Lap("stains"); }
                    if (Want("sweep")) { ReversalBuild007(dir, cam, rt, true); hudRef = null; Lap("sweep"); }
                    if (Want("takedown")) { TakedownBuild007(dir, cam, rt, true); hudRef = null; Lap("takedown"); }
                    if (Want("framing")) { FramingBuild007(dir, cam, rt, true); hudRef = null; Lap("framing"); }
                    if (filter != null && filter.Contains("replays")) { ReplaysLab(dir, cam); hudRef = null; Lap("replays"); }
                    if (filter != null && filter.Contains("kocam")) { KoCameraBuild007(dir, cam, rt, true); hudRef = null; Lap("finish camera"); }
                    if (filter != null && filter.Contains("waists")) { WaistsBuild007(dir); hudRef = null; Lap("waists"); }
                    if (filter != null && filter.Contains("shapes")) { ShapesBuild007(dir); hudRef = null; Lap("shapes"); }
                    if (filter != null && filter.Contains("belt")) { BeltBuild007(dir, cam, rt, true); hudRef = null; Lap("belt"); }
                    if (filter != null && filter.Contains("bodies")) { BodiesBuild007(dir, cam, rt); hudRef = null; Lap("bodies"); }
                    if (filter != null && filter.Contains("pops")) { RockedBuild007(dir, cam, rt, true); PopsBuild007(dir, 4, 5400, true); hudRef = null; Lap("pops"); }
                    if (filter != null && filter.Any(f => f.StartsWith("reel") && f != "reel014")) // (Build 014's highlights lab is its own)
                    {
                        ReelLab(dir, cam, !filter.Contains("reel_b"), !filter.Contains("reel_a"));
                        cam.targetTexture = rt; Lap("reel");
                    }
                    if (Want("controls"))
                    {
                        dir.DebugStartFight(0, 0, 1);
                        dir.DebugAttachHud(); hudRef = dir.DebugHud;
                        TouchBuild007(dir, cam, rt, 0, 1);
                        PauseBuild007(dir, cam, rt, 0, 1);
                        hudRef = null; cam.targetTexture = rt;
                    }
                    if (filter != null && filter.Contains("tablet")) TabletTour(dir, cam);
                    if (Want("look")) { LookBuild007(dir, cam); Lap("look"); }
                    if (Want("create")) { StageBuild007(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("create"); }
                    if (Want("first")) { dir.DebugAttachHud(); hudRef = dir.DebugHud; FirstPictureBuild007(dir, cam, rt); PicturesBuild007(dir); hudRef = null; Lap("first"); }
                    if (Want("lists")) { dir.DebugAttachHud(); hudRef = dir.DebugHud; ListBuild007(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("lists"); }
                    if (filter != null && filter.Contains("letters")) { LettersBuild007(dir, cam); hudRef = null; cam.targetTexture = rt; dir.DebugAttachHud(); Lap("letters"); }
                    if (Want("session")) { SessionBuild007(dir); Lap("session"); }
                    if (filter != null && filter.Contains("poses")) PosePictures(dir);
                    if (Want("venue")) VenueLab(dir, cam, rt);
                    if (Want("walkout"))
                    {
                        dir.DebugStartFight(0, 0, 1, true);
                        dir.DebugAttachHud(); hudRef = dir.DebugHud;
                        if (dir.DebugWalkPart >= 0) RampWalkoutLab(dir, cam, rt, "walkout_");
                        else Fail("walkout lab: no ramp walkout (venue missing?)");
                        hudRef = null;
                        WalkStrips(dir, cam, rt, 0, 1);
                    }
                    cam.targetTexture = null;
                    rt.Release();
                }
                finally { desktop?.Invoke(); OctagonHud.DebugSafeArea = null; FightSim.DebugNoDoctor = false; BroadcastLook.CaptureStills = false; UnityEngine.Object.DestroyImmediate(go); }
            }
            catch (Exception e) { Fail("labs: " + e); }
            TextsRead();
            PlayerSettings.productName = name;
            Finish(Application.isBatchMode);
        }

        /// <summary>The house of the captures: in its seats, or on its feet for a walkout. (Until Build 009 the crowd was drawn anew for every picture, and batch mode never
        /// ends a frame: thousands of crowds filled the graphics memory. Now the people are one mesh in the scene.)</summary>
        static void OneCrowd(OctagonFightDirector dir, bool cheering = false)
        {
            var stands = dir.DebugArena.crowd; stands.Hold = false;
            if (cheering) stands.Excite(1.2f);
            stands.Render(.11f, 7f);
        }

        // ------------------------------------------------------------ the finish and its replay
        static readonly HumanBodyBones[] SeenBones =
        {
            HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        };

        /// <summary>How much of a fighter the viewer really sees: inside the picture (between the black bars) and not behind the other fighter.</summary>
        static bool Seen(OctagonFightDirector dir, Camera cam, int who, int other, int need, out string note)
        {
            int inside = 0, open = 0; bool head = false;
            Vector3 eye = cam.transform.position;
            foreach (var b in SeenBones)
            {
                var t = dir.Views[who].Bone(b);
                if (t == null) continue;
                Vector3 v = cam.WorldToViewportPoint(t.position);
                if (v.z <= .2f || v.x < .03f || v.x > .97f || v.y < .11f || v.y > .91f) continue;
                inside++;
                bool hidden = false;
                foreach (var (p, q, r) in ReplayScout.Solid)
                {
                    var ta = dir.Views[other].Bone(p); var tb = dir.Views[other].Bone(q);
                    if (ta != null && tb != null && CombatGeometry.SegmentSegmentDistance(eye, Vector3.Lerp(eye, t.position, .94f), ta.position, tb.position) < r) { hidden = true; break; }
                }
                if (hidden) continue;
                open++;
                if (b == HumanBodyBones.Head) head = true;
            }
            note = $"{(who == 0 ? "red" : "blue")}: {inside}/{SeenBones.Length} in the picture, {open} in plain view, head {(head ? "seen" : "hidden")}";
            return head && open >= need;
        }

        /// <summary>How many moments of the second replay camera show the beaten fighter's face and most of the body.</summary>
        static int SecondCamera(OctagonFightDirector dir, Camera cam, int w, int need, out int looks, out string worst, Action picture = null)
        {
            int seen = 0; looks = 0; worst = "";
            for (int at = 0; at <= 72; at += 12)
            {
                for (int k = 0; k < (at == 0 ? 24 : 6); k++) dir.DebugReplay(1, at - 2 + k * .1f, 1f / 30);
                looks++;
                if (Seen(dir, cam, 1 - w, w, need, out string note)) seen++; else worst = $" · {at} ticks after the blow {note}";
                if (at == 36) picture?.Invoke();
            }
            return seen;
        }

        /// <summary>"-labMoves replays": the second replay camera over 36 finishes (four knockout blows and two stoppages on the mat, by either
        /// fighter, in the middle and by the fence), without pictures, for a few weights of the face.</summary>
        static void ReplaysLab(OctagonFightDirector dir, Camera cam)
        {
            var weights = new[] { 10f, 16f }; var bad = new int[weights.Length]; var hid = new int[weights.Length]; int n = 0;
            foreach (string how in new[] { "cross", "hook", "uppercut", "head kick", "guard", "mount" })
                for (int w = 0; w < 2; w++)
                    foreach (var at in new[] { Vector3.zero, new Vector3(w == 0 ? 3.1f : -3.1f, 0, .7f), new Vector3(.6f, 0, 3f) })
                    {
                        dir.DebugSeed = 40 + n++; dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud; dir.DebugSeed = 0;
                        var sim = dir.Sim; FighterState a = sim.f[w], b = sim.f[1 - w]; bool mat = how == "guard" || how == "mount"; float dist = how == "head kick" ? 1.15f : .9f;
                        Settle(dir, dist);
                        if (at != Vector3.zero) { Vector3 d = at.normalized; b.pos = at; a.pos = at - d * dist; a.yaw = Mathf.Atan2(d.x, d.z); b.yaw = a.yaw + Mathf.PI; }
                        for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); }
                        if (mat)
                        {
                            sim.DebugStartTakedown(w); Drive(dir, 110, t => default, null);
                            if (sim.ground != null && how == "mount") { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; Drive(dir, 30, t => default, null); }
                        }
                        b.hp = 1;
                        var hit = how == "hook" ? new FighterCommand { hook = true } : how == "uppercut" ? new FighterCommand { uppercut = true } : how == "head kick" ? new FighterCommand { kick = true, level = true } : new FighterCommand { cross = true };
                        for (int t = 0; t < 260 && sim.phase != FightPhase.Over; t++)
                        {
                            bool go = t % (mat ? 16 : 60) == 0; b.hp = Mathf.Min(b.hp, 1);
                            sim.Tick(go && w == 0 ? hit : default, go && w == 1 ? hit : default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                        }
                        if (sim.phase != FightPhase.Over || sim.result.winner != w) { Info($"replays: {how} by {w} at {at}: no finish"); continue; }
                        for (int k = 0; k < 100 && dir.DebugPostFight(1f / 30); k++) { }
                        int need = sim.result.method == FightMethod.TKO ? 4 : 6; string line = "";
                        for (int i = 0; i < weights.Length; i++)
                        {
                            dir.DebugScout.FaceWeight = weights[i];
                            for (int t = i == 0 ? -57 : 90; t <= 90; t += t < 4 ? 1 : 2) dir.DebugReplay(0, t, 1f / 30); // the bodies are noted once
                            int seen = SecondCamera(dir, cam, w, need, out int looks, out string worst);
                            int low = looks - (sim.result.method == FightMethod.TKO ? 2 : 1); // on the mat the winner sits in the way for a moment
                            if (seen < low) bad[i]++;
                            hid[i] += looks - seen; line += $"  {weights[i]:0}: {seen} of {looks} ({dir.DebugScout.Seen * 100f:0} %){(seen < low ? worst : "")}";
                        }
                        Info($"replays: {how} by {w} at ({at.x:0.0}, {at.z:0.0}):{line}");
                    }
            dir.DebugScout.FaceWeight = weights[1];
            Check(bad[1] <= 1, $"replays: the second camera shows the beaten fighter in {n - bad[1]} of {n} finishes ({string.Join(", ", weights.Select((v, i) => $"face {v:0}: {bad[i]} poor, {hid[i]} hidden moments"))})");
        }

        /// <summary>Build 007: the finish is shown twice, from the side and then from behind the winner as the other one goes down. (Before, the
        /// second camera stood so close behind fighter A that a celebrating winner filled the picture.)</summary>
        static void ReplayBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, string first, string second)
        {
            if (dir.Sim.result == null || dir.Sim.result.winner < 0) { Fail("KO replay: no winner to show"); return; }
            int w = dir.Sim.result.winner, l = 1 - w;
            int need = dir.Sim.result.method == FightMethod.TKO ? 4 : 6; // on the ground the two cover each other
            for (int k = 0; k < 60; k++) dir.DebugReplay(0, -57 + k, 1f / 30); // the first pass, as it plays: the second camera is picked from it
            Check(dir.DebugReplayActive && dir.DebugHud.LetterboxAmount > .9f, "KO replay: letterboxed slow-motion replay with REPLAY tag");
            bool seenL = Seen(dir, cam, l, w, need, out string noteL), seenW = Seen(dir, cam, w, l, need, out string noteW);
            Check(seenL && seenW, $"KO replay, first camera: both fighters are in the picture for the blow ({noteL} · {noteW})");
            Shot(cam, rt, first);
            for (int at = 4; at <= 90; at += 2) dir.DebugReplay(0, at, 1f / 30);
            int seen = SecondCamera(dir, cam, w, need, out int looks, out string worst, () => Shot(cam, rt, second));
            Check(seen >= looks - (dir.Sim.result.method == FightMethod.TKO ? 2 : 1), $"KO replay, second camera: the fighter going down stays in view past the winner ({seen} of {looks} moments{worst}; picked from {dir.DebugScout.Moments} moments, sees {dir.DebugScout.Seen:0%})");
            Check(dir.DebugTapReplay(1f), "KO replay: a tap skips it");
            float secs = dir.DebugPlayReplay();
            // Build 014: "and the winner" (the referee raises the winner's hand) comes between the replay and the results
            bool verdict = dir.DebugInVerdict;
            for (float v = 0f; dir.DebugInVerdict && v < OctagonFightDirector.VerdictSeconds + 1f; v += 1f / 30) dir.DebugPlayFrame(1f / 30);
            Check(secs > 5f && secs < 13f && verdict && dir.DebugHud.CurrentScreen == "results",
                  $"KO replay: runs through both cameras ({secs:0.0} s), then the winner's hand goes up ({verdict}) and the results show ({dir.DebugHud.CurrentScreen})");
        }

        /// <summary>"-labMoves finish": the hit flash, the clinch knee and a knockout by each corner with both replay cameras.</summary>
        static void FinishLab(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            foreach (var (name, cmd, dist) in new[]
            {
                ("cross", new FighterCommand { cross = true }, .95f), ("hook", new FighterCommand { hook = true }, .85f),
                ("uppercut", new FighterCommand { uppercut = true }, .8f), ("kick", new FighterCommand { kick = true }, 1.05f),
            })
            {
                Settle(dir, dist);
                bool landed = false;
                for (int t = 0; t < 60 && !landed; t++)
                {
                    dir.Sim.Tick(t == 0 ? cmd : default, default);
                    foreach (var e in dir.Sim.events) landed |= e.type == FightEventType.Hit || e.type == FightEventType.Counter;
                    dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                }
                if (!landed) { Fail("finish lab: the " + name + " did not land"); continue; }
                dir.DebugRender(1f / 60);
                ReadScene(cam, rt); Shot(cam, rt, "finish_hit_" + name);
            }
            Settle(dir, .85f);
            dir.Sim.DebugStartClinch(0);
            Drive(dir, 30, t => default, null);
            Drive(dir, 20, t => t == 2 ? new FighterCommand { kick = true } : default, null);
            dir.DebugRender(1f / 30); ReadScene(cam, rt); Shot(cam, rt, "finish_clinch_knee");
            for (int side = 0; side < 2; side++)
            {
                int me = side;
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); } // the replay needs some fight before the blow
                sim.f[1 - me].hp = 1;
                var punch = new FighterCommand { cross = true };
                for (int k = 0; k < 200 && sim.result == null; k++) { sim.Tick(me == 0 && k == 0 ? punch : default, me == 1 && k == 0 ? punch : default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                if (sim.result == null) { Fail("finish lab: no knockout by corner " + me); continue; }
                var start = new List<Color32[]>(); var shown = new List<Color32[]>();
                Vector3 spot = (sim.f[0].pos + sim.f[1].pos) * .5f;
                for (int k = 0; k < 100 && dir.DebugPostFight(1f / 30); k++)
                {
                    if (me == 0 && k < 24 && k % 2 == 0) start.Add(SideView(cam, rt, spot, sim.f[1 - me].Right * -2.7f));
                    if (k % 9 == 0) { ReadScene(cam, rt); shown.Add(ReadScene(cam, rt)); }
                    if (k == 45) { ReadScene(cam, rt); Shot(cam, rt, $"finish_{me}_orbit"); }
                }
                if (me == 0) WriteTiles("finish_ko_start", start, rt.width, rt.height, 4);
                WriteTiles($"finish_{me}_film", shown, rt.width, rt.height, 4);
                ReplayBuild007(dir, cam, rt, $"finish_{me}_replay1", $"finish_{me}_replay2");
            }

            StoppageBuild007(dir, cam, rt, true);
            FallsBuild007(dir, cam, rt, true);
            BreakBuild007(dir, cam, rt, true);
            WipeBuild007(dir, cam, rt, true);
            LateReplayBuild007(dir);
            LandingBuild007(dir);
        }

        static readonly (HumanBodyBones bone, string part)[] SkinParts =
        {
            (HumanBodyBones.Hips, "hips"), (HumanBodyBones.Spine, "back"), (HumanBodyBones.Chest, "back"), (HumanBodyBones.UpperChest, "back"), (HumanBodyBones.LeftShoulder, "back"), (HumanBodyBones.RightShoulder, "back"),
            (HumanBodyBones.Neck, "neck"), (HumanBodyBones.Head, "head"), (HumanBodyBones.LeftUpperArm, "arms"), (HumanBodyBones.RightUpperArm, "arms"), (HumanBodyBones.LeftLowerArm, "arms"), (HumanBodyBones.RightLowerArm, "arms"),
            (HumanBodyBones.LeftHand, "hands"), (HumanBodyBones.RightHand, "hands"), (HumanBodyBones.LeftUpperLeg, "thighs"), (HumanBodyBones.RightUpperLeg, "thighs"), (HumanBodyBones.LeftLowerLeg, "shins"), (HumanBodyBones.RightLowerLeg, "shins"),
            (HumanBodyBones.LeftFoot, "feet"), (HumanBodyBones.RightFoot, "feet")
        };

        /// <summary>How high over the mat the skin of each part of a fighter is at its lowest (the lowest hundredth: a stray vertex doesn't count).</summary>
        static Dictionary<string, float> SkinHeights(FighterView v)
        {
            var part = new Dictionary<Transform, string>();
            foreach (var (bone, name) in SkinParts) { var t = v.Bone(bone); if (t != null && !part.ContainsKey(t)) part[t] = name; }
            string Of(Transform t) { for (; t != null; t = t.parent) if (part.TryGetValue(t, out var n)) return n; return ""; }
            var all = new Dictionary<string, List<float>>();
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null || !smr.bones.Any(b => b != null && part.ContainsKey(b))) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var verts = mesh.vertices; var weights = smr.sharedMesh.boneWeights; var m = smr.transform.localToWorldMatrix;
                var names = smr.bones.Select(b => b == null ? "" : Of(b)).ToArray();
                for (int i = 0; i < verts.Length && i < weights.Length; i++)
                {
                    string n = names[weights[i].boneIndex0];
                    if (!all.TryGetValue(n, out var l)) all[n] = l = new List<float>();
                    l.Add(m.MultiplyPoint3x4(verts[i]).y);
                }
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            return all.ToDictionary(e => e.Key, e => { e.Value.Sort(); return e.Value[e.Value.Count / 100]; });
        }

        /// <summary>How high over the mat each foot of a fighter is at its lowest, measured on the skin.</summary>
        static (float left, float right) Soles(FighterView v)
        {
            Transform l = v.Bone(HumanBodyBones.LeftFoot), r = v.Bone(HumanBodyBones.RightFoot);
            var ys = new[] { new List<float>(), new List<float>() };
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                var side = smr.bones.Select(b => b == null ? -1 : b.IsChildOf(l) ? 0 : b.IsChildOf(r) ? 1 : -1).ToArray();
                if (side.All(k => k < 0)) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var verts = mesh.vertices; var weights = smr.sharedMesh.boneWeights; var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length && i < weights.Length; i++)
                    if (side[weights[i].boneIndex0] >= 0) ys[side[weights[i].boneIndex0]].Add(m.MultiplyPoint3x4(verts[i]).y);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            float Low(List<float> y) { if (y.Count == 0) return 9f; y.Sort(); return y[y.Count / 100]; }
            return (Low(ys[0]), Low(ys[1]));
        }

        /// <summary>Build 007: everybody stands on the mat. (Nobody had measured it: the soles of most fighters were 3 to 4 cm inside it in their stance, and
        /// 5 to 11 cm in a clinch, where the ankles disappeared.) Every fighter as drawn, on the skin: in the stance, stepping, under a jab and a kick, in
        /// both parts of the tie, and walking down the ramp.</summary>
        static void FeetBuild007(OctagonFightDirector dir, bool film)
        {
            var stands = dir.DebugArena.crowd; bool held = stands.Hold; stands.Hold = true; // nothing is filmed here
            int n = dir.Data.fighters.Length;
            var names = new[] { "in the stance", "stepping", "under a jab", "under a kick", "in the tie", "walking out" };
            int m = names.Length; var low = new float[m]; var high = new float[m]; var lowWho = new string[m]; var highWho = new string[m];
            for (int k = 0; k < m; k++) { low[k] = 9f; high[k] = -9f; }
            void Note(int k, float down, float up, string who)
            {
                if (down < low[k]) { low[k] = down; lowWho[k] = who; }
                if (up > high[k]) { high[k] = up; highWho[k] = who; }
            }
            for (int i = 0; i < n; i++)
            {
                int a = i, b = (i + 3) % n;
                dir.DebugStartFight(0, a, b); Settle(dir, 1.6f);
                var sim = dir.Sim; var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                var of = new float[5, 2]; for (int k = 0; k < 5; k++) { of[k, 0] = 9; of[k, 1] = -9; }
                // both: both feet belong on the mat; otherwise the one that carries the body
                void Look(int k, FighterView v, string who, bool both)
                {
                    var (l, r) = Soles(v); float down = Mathf.Min(l, r), up = both ? Mathf.Max(l, r) : down;
                    of[k, 0] = Mathf.Min(of[k, 0], down); of[k, 1] = Mathf.Max(of[k, 1], up); Note(k, down, up, who);
                }
                string A = dir.Data.fighters[a].model, B = dir.Data.fighters[b].model;
                Drive(dir, 30, t => default, t => default);
                for (int k = 0; k < 3; k++) { Look(0, v0, A, true); Drive(dir, 13, t => default, t => default); }
                for (int d = 0; d < 4; d++)
                {
                    // Build 010: the stick all the way forward rushes in, so the step forward walks just under it (a rush brought him into the
                    // tie from elsewhere, and he was still stepping into it when the feet were looked at)
                    Vector2 go = d == 0 ? new Vector2(0, -1) : d == 1 ? new Vector2(1, 0) : d == 2 ? new Vector2(0, PlayerInput.KeyWalk) : new Vector2(-1, 0);
                    for (int k = 0; k < 3; k++) { Drive(dir, 9, t => new FighterCommand { move = go }, t => default); Look(1, v0, A, false); }
                }
                Drive(dir, 30, t => default, t => default);
                for (int k = 0; k < 4; k++) { Drive(dir, 5, t => k == 0 && t == 0 ? new FighterCommand { jab = true } : default, t => default); Look(2, v0, A, false); }
                Drive(dir, 40, t => default, t => default);
                for (int k = 0; k < 6; k++) { Drive(dir, 6, t => k == 0 && t == 0 ? new FighterCommand { kick = true } : default, t => default); Look(3, v0, A, false); }
                Drive(dir, 60, t => default, t => default);
                sim.f[0].stamina = sim.f[1].stamina = sim.f[0].hp = sim.f[1].hp = 100;
                sim.DebugStartClinch(0); Drive(dir, 50, t => default, t => default);
                for (int k = 0; k < 3 && sim.clinch != null; k++) { Look(4, v0, A + " (in control)", true); Look(4, v1, B + " (held)", true); Drive(dir, 11, t => default, t => default); }
                if (film) Info($"feet: {A}: the stance clip sinks {v0.rig.StanceSink * 100:0.0} cm;" + string.Concat(Enumerable.Range(0, 5).Select(k => $" {names[k]} {of[k, 0] * 100:0.0} to {of[k, 1] * 100:0.0};")));
            }
            // the walk down the ramp: one foot is always on the ground
            for (int i = 0; i < n; i++)
            {
                dir.DebugStartFight(0, i, (i + 1) % n, true);
                if (dir.DebugWalkPart < 0) { Info("feet: no ramps, no walkout"); low[5] = high[5] = 0; break; }
                var v = dir.DebugView(0); float from = 9, to = -9;
                for (int k = 0; k < 64; k++)
                {
                    dir.DebugRampWalkout(0, 1f + k / 30f, 1f / 30);
                    if (k < 10 || k % 5 != 0) continue;
                    var (l, r) = Soles(v); float down = Mathf.Min(l, r) - v.root.position.y;
                    from = Mathf.Min(from, down); to = Mathf.Max(to, down); Note(5, down, down, dir.Data.fighters[i].model);
                }
                if (film) Info($"feet: {dir.Data.fighters[i].model}: walking out {from * 100:0.0} to {to * 100:0.0}");
            }
            for (int k = 0; k < m; k++)
                // under a kick the foot pivots on its ball, heel up: the skin round the toes is a little higher than the sole
                Check(low[k] > -.02f && high[k] < (k == 0 || k == 4 ? .02f : k == 3 ? .045f : .035f), $"feet on the mat {names[k]}: every sole is on it ({low[k] * 100:0.0} cm, {lowWho[k]}, to {high[k] * 100:0.0} cm, {highWho[k]})");
            stands.Hold = held;
        }

        /// <summary>Build 007: what a phone shows. Every capture here used to be made with the desktop's render profile and QUALITY, while phones ran their own
        /// profile on PERFORMANCE (30 fps, no shadows): nobody had looked at what the owner saw. Checks the preset a device starts with, the step down when
        /// it is too slow, the shade under the bodies, and the picture with the phone's profile next to the desktop's.</summary>
        static void PhoneBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool list = false)
        {
            QualityPreset Start(bool phone, bool apple, int mb, int picked, int before) => OctagonFightDirector.StartQuality(phone, apple, mb, picked, before);
            Check(Start(true, true, 5500, -1, 0) == QualityPreset.Balanced && Start(true, true, 3700, -1, -1) == QualityPreset.Balanced && Start(true, false, 7400, -1, -1) == QualityPreset.Balanced
                && Start(true, true, 1900, -1, -1) == QualityPreset.Performance && Start(true, false, 3700, -1, 0) == QualityPreset.Performance,
                "phone: a recent phone starts on BALANCED (60 fps, shadows, bloom), also when an older build saved PERFORMANCE; a small one on PERFORMANCE");
            Check(Start(true, true, 5500, 0, 2) == QualityPreset.Performance && Start(true, true, 1900, 2, 0) == QualityPreset.Quality && Start(true, true, 1900, -1, 2) == QualityPreset.Quality
                && Start(false, false, 16000, -1, -1) == QualityPreset.Quality && Start(false, false, 16000, -1, 1) == QualityPreset.Balanced, "phone: the preset picked by hand stays; a computer starts on QUALITY");
            float Slow(Func<float, float> fps, int target) { float s = 0; for (float t = 0; t < 30f; t += .02f) if (OctagonFightDirector.TooSlow(ref s, fps(t), target, .02f)) return t; return -1; }
            float at = Slow(t => 35, 60), hitch = Slow(t => t % 4f < 1f ? 20 : 58, 60), fine = Slow(t => 28, 30), fast = Slow(t => 70, 120);
            Check(at > 4.5f && at < 6f && hitch < 0 && fine < 0 && fast < 0, $"phone: 35 of 60 fps for {at:0.0} s steps down a preset; hitches, a steady 28 of 30 and 70 of 120 fps don't");

            // the stands (Build 009: pictures of people in one mesh): there, light, all of them turned to the lens, and the arms go up with the excitement
            var stands = dir.DebugArena.crowd;
            stands.Render(.11f, 1f);
            Vector3 lens = cam.transform.position; int shown = 0, away = 0;
            var cp = stands.Drawn.vertices; var ct = stands.Drawn.triangles;
            for (int i = 0; i < ct.Length; i += 3)
            {
                Vector3 a = cp[ct[i]], b = cp[ct[i + 1]], c = cp[ct[i + 2]], face = Vector3.Cross(b - a, c - a);
                if (face.sqrMagnitude < 1e-8f) continue;
                shown++; if (Vector3.Dot(face, lens - (a + b + c) / 3f) <= 0) away++;
            }
            Check(stands.DrawnBy.enabled && shown == stands.Visible * 4 && away == 0 && cp.Length < 65000,
                $"stands: {stands.Visible} people in one mesh, four triangles each ({shown} drawn, {away} turned away from the lens)");
            for (int i = 0; i < 60; i++) stands.Render(.1f, i * .1f);
            int calm = stands.Cheering; stands.Excite(1.2f); stands.Render(.11f, 7f); int wild = stands.Cheering;
            Check(stands.Visible > 100 && calm < stands.Visible / 20 && wild > stands.Visible / 12, $"stands: {stands.Visible} spectators, {calm} with the arms up in a quiet moment, {wild} after a big one");
            for (int i = 0; i < 60; i++) stands.Render(.1f, i * .1f);

            Action back = null;
            List<Vector3[]> Baked()
            {
                var all = new List<Vector3[]>();
                foreach (var v in dir.Views)
                    foreach (var smr in v.root.GetComponentsInChildren<SkinnedMeshRenderer>()) { var mesh = new Mesh(); smr.BakeMesh(mesh, true); all.Add(mesh.vertices); UnityEngine.Object.DestroyImmediate(mesh); }
                return all;
            }
            float Apart(List<Vector3[]> a, List<Vector3[]> b) { float d = 0; for (int k = 0; k < a.Count; k++) for (int i = 0; i < a[k].Length; i++) d = Mathf.Max(d, (a[k][i] - b[k][i]).magnitude); return d; }
            float Mean(Color32[] px) { double all = 0; for (int i = 0; i < px.Length; i += 5) all += px[i].r * .3f + px[i].g * .6f + px[i].b * .1f; return (float)(all / (px.Length / 5)); }
            if (list)
            {
                // what two bones a point did to each body in the stance
                string line = ""; var level = QualitySettings.skinWeights;
                for (int i = 0; i < dir.Data.fighters.Length; i += 2)
                {
                    int j = Mathf.Min(i + 1, dir.Data.fighters.Length - 1); dir.DebugStartFight(0, i, j); Settle(dir, 1.6f);
                    for (int c = 0; c < 2; c++)
                    {
                        var smrs = dir.Views[c].root.GetComponentsInChildren<SkinnedMeshRenderer>(); int points = 0, far = 0; float most = 0; var mesh = new Mesh();
                        foreach (var smr in smrs)
                        {
                            QualitySettings.skinWeights = SkinWeights.FourBones; smr.BakeMesh(mesh, true); var four = mesh.vertices;
                            QualitySettings.skinWeights = SkinWeights.TwoBones; smr.BakeMesh(mesh, true); var two = mesh.vertices;
                            for (int k = 0; k < four.Length; k++) { float d = (four[k] - two[k]).magnitude; points++; if (d > .01f) far++; most = Mathf.Max(most, d); }
                        }
                        QualitySettings.skinWeights = level; UnityEngine.Object.DestroyImmediate(mesh);
                        line += $"{dir.Data.fighters[c == 0 ? i : j].model} {most * 100:0.0} cm ({far * 100f / Mathf.Max(1, points):0.0} % over 1 cm); ";
                    }
                }
                Info("phone: with two bones a point the skin was off by up to " + line);
            }
            try
            {
                foreach (bool ground in new[] { false, true })
                {
                    FightScene(dir, sim => { if (ground) { sim.DebugStartTakedown(0); Drive(dir, 110, t => default, null); } });
                    dir.DebugSetQuality(QualityPreset.Balanced); dir.DebugRender(1f / 60);
                    ReadScene(cam, rt); float desktop = Mean(ReadScene(cam, rt));
                    var skin = Baked();
                    back = AsPhone(dir);
                    if (!ground)
                    {
                        // the phone's quality level let only two bones move a point of the skin (torn armpits, spikes at the waist), whatever the renderers ask for
                        var bones = QualitySettings.skinWeights; float apart = Apart(skin, Baked());
                        QualitySettings.skinWeights = SkinWeights.TwoBones; float two = Apart(skin, Baked()); QualitySettings.skinWeights = bones;
                        Check(apart < .001f && two > .01f, $"phone: the skin bends as on a desktop ({apart * 100:0.0} cm off at most, {bones}; with two bones a point it was {two * 100:0.0} cm)");
                    }
                    dir.DebugHud.ShowTouchControls = true; dir.DebugHud.Device = PromptDevice.Touch; dir.DebugHud.ShowScreen("fight");
                    dir.DebugRender(1f / 60); ReadScene(cam, rt);
                    var on = ReadScene(cam, rt);
                    Shot(cam, rt, ground ? "27b_phone_ground" : "27_phone_fight");
                    var shade = dir.DebugFx.ContactShade;
                    if (shade != null) shade.enabled = false;
                    ReadScene(cam, rt); var off = ReadScene(cam, rt);
                    if (shade != null) shade.enabled = true;
                    int darker = 0, brighter = 0;
                    for (int i = 0; i < on.Length; i++) { int d = off[i].g - on[i].g; if (d > 10) darker++; else if (d < -10) brighter++; }
                    float share = darker * 100f / on.Length, phoneMean = Mean(on);
                    Check(shade != null && share > (ground ? .4f : .05f) && share < 4f && brighter < on.Length / 2000, $"phone, {(ground ? "on the mat" : "standing")}: bodies darken the mat where they touch it ({share:0.00} % of the picture, no brighter spots)");
                    Check(phoneMean > desktop * .85f && phoneMean < desktop * 1.15f, $"phone, {(ground ? "on the mat" : "standing")}: the picture is as bright as on a desktop ({phoneMean:0} against {desktop:0})");
                    back(); back = null;
                    dir.DebugHud.ShowTouchControls = false; dir.DebugHud.Device = PromptDevice.Keyboard;
                }
            }
            finally
            {
                back?.Invoke();
                dir.DebugSetQuality(QualityPreset.Quality);
            }
        }

        /// <summary>Build 007: blood on the canvas darkens and reddens the mat under it, and nothing else: in a shadow each stain used to show the
        /// pale square it is drawn on. On the desktop's profile and the phone's, in the light and in the fighters' shadows.</summary>
        static void StainBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            Info($"stains: {(dir.DebugFx.LocalStains > 0 ? $"the owner's own splatter pack ({dir.DebugFx.LocalStains} textures, a local build)" : "drawn by the game (no local pack)")}"); // Build 008
            foreach (bool phone in new[] { false, true })
            {
                dir.DebugStartFight(0, 0, 4); Settle(dir, 1.2f); Drive(dir, 20, t => default, null);
                Action back = phone ? AsPhone(dir) : null;
                try
                {
                    Vector3 mid = CombatGeometry.Flat(dir.Sim.f[0].pos + dir.Sim.f[1].pos) * .5f;
                    Color32[] View() => SideView(cam, rt, mid, new Vector3(0, 0, -2.4f), 1.7f, .05f, 44);
                    dir.DebugFx.ClearCanvas(); dir.DebugRender(1f / 60);
                    View(); var clean = View();
                    for (int i = 0; i < 12; i++)
                        dir.DebugFx.Stain(mid + new Vector3(Mathf.Sin(i * .5236f), 0, Mathf.Cos(i * .5236f)) * (i % 2 == 0 ? .42f : .85f), .26f);
                    View(); var stained = View();
                    int darker = 0, brighter = 0; float red = 0, green = 0;
                    for (int i = 0; i < clean.Length; i++)
                    {
                        int d = clean[i].g - stained[i].g;
                        if (d < -8) brighter++;
                        if (d <= 8) continue;
                        darker++; red += stained[i].r / Mathf.Max(1f, clean[i].r); green += stained[i].g / Mathf.Max(1f, clean[i].g);
                    }
                    red /= Mathf.Max(1, darker); green /= Mathf.Max(1, darker);
                    Check(darker > clean.Length / 400 && brighter < clean.Length / 10000 && red > green + .1f,
                        $"stains{(phone ? " on a phone" : "")}: blood darkens and reddens the mat and no pale square shows ({darker * 100f / clean.Length:0.0} % of the picture darker, {brighter} points brighter, keeps {red * 100:0} % of the red and {green * 100:0} % of the green)");
                    if (film) WriteTiles("stains" + (phone ? "_phone" : ""), new List<Color32[]> { clean, stained }, rt.width, rt.height, 1);
                    dir.DebugFx.ClearCanvas();
                }
                finally { if (back != null) { back(); dir.DebugSetQuality(QualityPreset.Quality); } }
            }
        }

        /// <summary>Build 007: Unity leaves every post effect out of a phone build that no saved profile uses. Until now no phone got the lens kick of a hard hit,
        /// the colour fringe and the film grain, and no test in the editor can see that. So this asks Unity's own rule about the game's profiles alone.</summary>
        static void EffectsBuild007()
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var rule = typeof(UnityEditor.BaseShaderGUI).Assembly.GetType("UnityEditor.Rendering.Universal.ShaderBuildPreprocessor"); // in URP's editor assembly
            var ask = rule?.GetMethods(any).FirstOrDefault(m => m.Name == "GetSupportedFeaturesFromVolumes" && m.GetParameters().Length == 2);
            var on = rule?.GetField("s_StripUnusedPostProcessingVariants", any);
            if (ask == null || on == null) { Fail("effects: Unity's rule for phone builds was not found"); return; }
            var profiles = AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/TBC/Octagon" }).Select(g => AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            object was = on.GetValue(null); string kept;
            try
            {
                on.SetValue(null, true);
                var args = new object[] { profiles, Activator.CreateInstance(ask.GetParameters()[1].ParameterType.GetElementType()) };
                ask.Invoke(null, args); kept = args[1].ToString();
            }
            finally { on.SetValue(null, was); }
            var all = kept.Split(',').Select(x => x.Trim()).ToArray();
            string lost = string.Join(", ", new[] { "ToneMapping", "BloomLQ", "BloomHQ", "DepthOfField", "CameraMotionBlur", "LensDistortion", "ChromaticAberration", "FilmGrain" }.Where(x => !all.Contains(x)));
            Check(lost == "", $"phone builds keep every effect the game uses ({kept}{(lost == "" ? "" : "; LOST: " + lost)})");
        }

        /// <summary>From here on everything is drawn with the phone's render profile on BALANCED, as a recent phone shows it (lab switch "as_phone").
        /// Gives back what puts the desktop's profile in place again.</summary>
        static Action AsPhone(OctagonFightDirector dir)
        {
            int was = QualitySettings.GetQualityLevel(), mobile = Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile < 0) { Info("no quality level named Mobile in this project: the desktop's profile is used"); return () => { }; }
            QualitySettings.SetQualityLevel(mobile, true);
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            float far = rp != null ? rp.shadowDistance : 0;
            OctagonFightDirector.PhoneProfile(rp);
            dir.DebugSetQuality(QualityPreset.Balanced);
            return () => { if (rp != null) rp.shadowDistance = far; QualitySettings.SetQualityLevel(was, true); };
        }

        /// <summary>Build 007: whoever is on their back lies on the mat, whatever the build of the body: shoulder blades in the guard, the whole back in
        /// the mount and after a stoppage, knees of the top fighter down too. (Every fighter used to hover: 12 to 17 cm up in the guard.)</summary>
        static void MatBuild007(OctagonFightDirector dir, bool list)
        {
            var stands = dir.DebugArena.crowd; bool held = stands.Hold; stands.Hold = true; // nothing is filmed here
            var worst = new Dictionary<string, (float lo, float hi, string who)>();
            void Note(string what, string who, float y)
            {
                if (!worst.TryGetValue(what, out var w)) w = (9, -9, "");
                if (y < w.lo || y > w.hi) w.who = who;
                worst[what] = (Mathf.Min(w.lo, y), Mathf.Max(w.hi, y), w.who);
            }
            string Cm(Dictionary<string, float> h, params string[] parts) => string.Join("  ", parts.Where(h.ContainsKey).Select(n => $"{n} {h[n] * 100:0.0}"));
            for (int b = 0; b < dir.Data.fighters.Length; b++)
            {
                string who = dir.Data.fighters[b].id + " / " + dir.Data.fighters[b].model;
                float locs = LocsUnder015(dir.Data.fighters[b].model); // Build 015: hair under the back counts as back (it is skinned to the chest)
                dir.DebugStartFight(0, b, b); Settle(dir, 1f);
                var sim = dir.Sim; sim.DebugStartTakedown(0);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null || dir.DebugView(0)?.rig == null || dir.DebugView(1)?.rig == null) { Fail($"on the mat: {who} is not on the ground"); continue; }
                foreach (bool mount in new[] { false, true })
                {
                    if (mount) { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; }
                    sim.ground.lastStrike = sim.ground.timer; Drive(dir, mount ? 30 : 6, t => default, null);
                    var bot = SkinHeights(dir.DebugView(1)); var top = SkinHeights(dir.DebugView(0));
                    string at = mount ? "mount" : "guard";
                    Note(at + " back", who, bot["back"] + locs); Note(at + " seat", who, Mathf.Min(bot["hips"], bot["thighs"])); Note(at + " knees", who, Mathf.Min(top["shins"], top["feet"]));
                    if (list) Info($"mat: {who} {at}: under, cm over the mat: {Cm(bot, "hips", "thighs", "back", "neck", "head", "arms")} feet {bot["feet"] * 100:0.0} · on top: {Cm(top, "shins", "feet", "thighs", "hands")}");
                }
                sim.ground.position = GroundPosition.Guard; sim.f[1].hp = 1;
                for (int t = 0; t < 240 && sim.result == null; t++) { sim.Tick(t % 16 == 0 ? new FighterCommand { cross = true } : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                Drive(dir, 70, t => default, null);
                var limp = SkinHeights(dir.DebugView(1));
                Note("stopped back", who, limp["back"] + locs); Note("stopped seat", who, Mathf.Min(limp["hips"], limp["thighs"])); Note("stopped head", who, limp["head"]);
                if (list) Info($"mat: {who} stopped ({sim.f[1].mode}): {Cm(limp, "hips", "thighs", "back", "neck", "head", "arms", "hands", "shins", "feet")}");
                if (!list) continue;
                // the falls come from clips: for the record
                foreach (bool ko in new[] { false, true })
                {
                    dir.DebugStartFight(0, b, b); Settle(dir, 1f); sim = dir.Sim;
                    if (ko) sim.f[1].hp = 1; else sim.f[1].daze = 99;
                    Drive(dir, ko ? 170 : 70, t => t == 0 ? new FighterCommand { cross = true } : default, null);
                    var fall = SkinHeights(dir.DebugView(1));
                    Info($"mat: {who} {sim.f[1].mode} from standing: {Cm(fall, "hips", "thighs", "back", "neck", "head", "arms", "hands", "shins", "feet")}");
                }
            }
            string Span(string what) => worst.TryGetValue(what, out var w) ? $"{w.lo * 100:0.0} to {w.hi * 100:0.0} cm over the mat, {w.who}" : "not measured";
            bool In(string what, float lo, float hi) => worst.TryGetValue(what, out var w) && w.lo > lo && w.hi < hi;
            Check(In("guard back", -.035f, .035f), $"on the mat: in the guard everybody's shoulder blades rest on it ({Span("guard back")})");
            Check(In("guard seat", -.035f, .08f), $"on the mat: in the guard everybody's seat is on it or just up on the other one's thighs ({Span("guard seat")})");
            Check(In("mount back", -.035f, .04f) && In("mount seat", -.035f, .04f), $"on the mat: under the mount everybody lies flat (back {Span("mount back")}; seat {Span("mount seat")})");
            Check(In("stopped back", -.035f, .04f) && In("stopped seat", -.035f, .04f) && In("stopped head", -.035f, .05f), $"on the mat: after a stoppage everybody lies flat (back {Span("stopped back")}; seat {Span("stopped seat")}; head {Span("stopped head")})");
            Check(In("guard knees", -.05f, .04f) && In("mount knees", -.05f, .04f), $"on the mat: the top fighter kneels on it (guard {Span("guard knees")}; mount {Span("mount knees")})");
            stands.Hold = held;
        }

        /// <summary>The end of a fight on the mat: stopped in the guard, in the mount and by a shot off the back, and the final bell. The
        /// beaten fighter stays down (until Build 007 they were back on their feet for a moment and fell over), the winner gets up, steps
        /// clear and celebrates. The lab films each one from the side and looks at the replays too.</summary>
        static void StoppageBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            foreach (var (name, mount, loser, bell) in new[] { ("guard", false, 1, false), ("mount", true, 1, false), ("off_back", false, 0, false), ("bell", true, 1, true) })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                sim.DebugStartTakedown(0);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null) { Fail($"stoppage ({name}): the takedown did not reach the ground"); continue; }
                if (mount) { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; Drive(dir, 30, t => default, null); }
                if (bell) { sim.round = sim.config.rounds; sim.clock = .05f; }
                else sim.f[loser].hp = 1;
                var hit = new FighterCommand { cross = true };
                for (int t = 0; t < 240 && sim.result == null; t++)
                {
                    bool go = !bell && t % 16 == 0;
                    sim.Tick(go && loser == 1 ? hit : default, go && loser == 0 ? hit : default);
                    dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                }
                if (sim.result == null) { Fail($"stoppage ({name}): the fight did not end"); continue; }
                int w = bell ? Mathf.Max(0, sim.result.winner) : 1 - loser, l = 1 - w;
                var vl = dir.DebugView(l); var vw = dir.DebugView(w);
                if (vl?.Bone(HumanBodyBones.Head) == null || vw?.Bone(HumanBodyBones.Head) == null) { Fail("stoppage: no fighter models"); return; }
                float high = 0, hips = 0, upAfter = -1, partyAfter = -1, startHead = vl.Bone(HumanBodyBones.Head).position.y;
                var tiles = new List<Color32[]>();
                Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f, from = sim.f[l].Right;
                for (int t = 1; t <= 132; t++)
                {
                    sim.Tick(default, default); dir.DebugProcessEvents();
                    if (t % 2 == 0) dir.DebugFinish(.05f + t / 60f, 1f / 30);
                    float hl = vl.Bone(HumanBodyBones.Head).position.y, hw = vw.Bone(HumanBodyBones.Head).position.y;
                    if (t >= 4) { high = Mathf.Max(high, hl); hips = Mathf.Max(hips, vl.Bone(HumanBodyBones.Hips).position.y); }
                    if (upAfter < 0 && hw > 1.4f * sim.f[w].Scale) upAfter = t / 60f;
                    if (partyAfter < 0 && sim.f[w].mode == FighterMode.Victory) partyAfter = t / 60f;
                    if (t == 40 && !film && name == "guard") { ReadScene(cam, rt); Shot(cam, rt, "10h_ground_stoppage"); }
                    if (!film || t != 1 && t % 12 != 0) continue;
                    var eye = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    cam.transform.position = mid + from * 2.7f + Vector3.up * 1.35f; cam.transform.LookAt(mid + Vector3.up * .62f); cam.fieldOfView = 46;
                    ReadScene(cam, rt); tiles.Add(ReadScene(cam, rt));
                    (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = eye;
                }
                if (film) WriteTiles("finish_stop_" + name, tiles, rt.width, rt.height, 4);
                float apart = CombatGeometry.Flat(vw.Bone(HumanBodyBones.Hips).position - vl.Bone(HumanBodyBones.Hips).position).magnitude;
                if (bell)
                    Check(sim.f[0].mode != FighterMode.Ground && vl.Bone(HumanBodyBones.Head).position.y > 1.3f && upAfter > .25f && upAfter < 1.9f,
                        $"final bell on the mat: both get up instead of popping to their feet (winner up after {upAfter:0.0} s, the other one's head at {vl.Bone(HumanBodyBones.Head).position.y:0.00} m, {sim.f[w].mode}/{sim.f[l].mode})");
                else
                    Check(high < Mathf.Max(.62f, startHead + .06f) && hips < Mathf.Max(.45f, sim.f[l].Scale * .62f) && vl.Bone(HumanBodyBones.Head).position.y < .34f && upAfter > .12f && upAfter < 1.9f && partyAfter > 0 && apart > .6f,
                        $"stoppage ({name}): the beaten fighter stays down (head never over {high:0.00} m, now {vl.Bone(HumanBodyBones.Head).position.y:0.00}), the winner is up after {upAfter:0.0} s, {apart:0.00} m clear, and celebrates after {partyAfter:0.0} s");
                if (bell) continue;
                if (film) { ReadScene(cam, rt); Shot(cam, rt, $"finish_{name}_orbit"); ReplayBuild007(dir, cam, rt, $"finish_{name}_replay1", $"finish_{name}_replay2"); }
            }
        }

        /// <summary>What the player sees, with the HUD.</summary>
        static Color32[] PlayerView(Camera cam, RenderTexture rt)
        {
            var px = ReadScene(cam, rt);
            if (ReadHud(cam, rt, out var uiB, out var uiW)) Overlay(px, uiB, uiW);
            return px;
        }

        /// <summary>Build 007: a knockout as the game plays it: the slow motion, then the broadcast wipe, and the replay starts while the
        /// wipe hides the picture.</summary>
        static void WipeBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            FightScene(dir, sim => { for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); } sim.f[1].hp = 1; });
            for (int k = 0; k < 180 && dir.Sim.result == null; k++) { dir.Sim.Tick(k == 0 ? new FighterCommand { cross = true } : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
            if (dir.Sim.result == null) { Fail("broadcast wipe: no knockout"); return; }
            var h = dir.DebugHud; var tiles = new List<Color32[]>(); float started = -1, covered = -1, gloves = 0, soles = 1, loser = 1; int frames = 0;
            while (frames < 240 && dir.DebugPostFight(1f / 60))
            {
                frames++;
                if (!h.WipeRunning && frames >= 90)
                {
                    float Y(int who, HumanBodyBones b) => cam.WorldToViewportPoint(dir.Views[who].Bone(b).position).y;
                    gloves = Mathf.Max(gloves, Mathf.Max(Y(0, HumanBodyBones.LeftHand), Y(0, HumanBodyBones.RightHand)));
                    soles = Mathf.Min(soles, Mathf.Min(Y(0, HumanBodyBones.LeftFoot), Y(0, HumanBodyBones.RightFoot)));
                    loser = Mathf.Min(loser, Mathf.Min(Y(1, HumanBodyBones.Head), Y(1, HumanBodyBones.Hips)));
                }
                if (!h.WipeRunning) continue;
                if (started < 0) started = frames / 60f;
                if (h.WipeCovers && covered < 0)
                {
                    covered = frames / 60f;
                    var px = PlayerView(cam, rt); int bright = 0, n = 0;
                    for (int i = 0; i < px.Length; i += 97) { n++; if (px[i].r > 150 && px[i].g > 140 && px[i].b > 110) bright++; } // the lit mat shows through any gap
                    Info($"broadcast wipe: covers after {covered - started:0.00} s ({bright * 100f / n:0.0} % bright)");
                    if (!film) Shot(cam, rt, "10j_broadcast_wipe");
                }
                if (film && (frames - Mathf.RoundToInt(started * 60f)) % 6 == 0) tiles.Add(PlayerView(cam, rt));
            }
            bool behind = h.WipeCovers && dir.DebugReplayActive;
            for (int k = 1; k <= 30 && dir.DebugStepReplay(1f / 60); k++) if (film && k % 6 == 0) tiles.Add(PlayerView(cam, rt));
            Check(started > 3.2f && started < 3.7f && behind && !h.WipeRunning, $"broadcast wipe: the replay starts while the wipe hides the picture (it starts {started:0.0} s after the knockout, covers at {covered:0.0} s)");
            const float Bar = 74f / 760f; // the black bars
            Check(gloves < 1f - Bar && gloves > .55f && soles > Bar && loser > Bar, $"finish: the winner is in the picture from the feet to the raised gloves, and the beaten fighter too (gloves {gloves:0.00}, feet {soles:0.00}, the other one {loser:0.00}; bars to {Bar:0.00} and from {1f - Bar:0.00})");
            if (film) WriteTiles("finish_wipe", tiles, rt.width, rt.height, 4);
        }

        /// <summary>Build 007: the finish shot, for knockouts and stoppages by both corners, in the middle and by the fence. Heads stay under
        /// "KNOCKOUT!" while it shows, everything between the black bars, the lens keeps its distance from the winner, and it ends on the winner's
        /// face with the beaten fighter in plain view.</summary>
        static void KoCameraBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            const float Bar = 74f / 760f, Plate = 147f / 760f;
            int n = 0, good = 0; string bad = "";
            foreach (var (name, how, w, at, d) in new[]
            {
                ("cross_red", "cross", 0, new Vector3(0, 0, .3f), Vector3.right), ("hook_blue", "hook", 1, new Vector3(0, 0, .3f), Vector3.left),
                ("fence_red", "cross", 0, new Vector3(3.1f, 0, .7f), Vector3.right), ("fence_blue", "uppercut", 1, new Vector3(-3.1f, 0, .7f), Vector3.left),
                ("back_to_fence", "cross", 0, new Vector3(-2.5f, 0, .6f), Vector3.right), ("head_kick", "head kick", 0, new Vector3(.6f, 0, -3f), Vector3.back),
                ("guard", "guard", 0, new Vector3(0, 0, .3f), Vector3.right), ("mount", "mount", 1, new Vector3(.4f, 0, 2.4f), Vector3.forward),
            })
            {
                n++;
                dir.DebugSeed = 70 + n; dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud; dir.DebugSeed = 0;
                var sim = dir.Sim; FighterState a = sim.f[w], b = sim.f[1 - w]; bool mat = how == "guard" || how == "mount"; float dist = how == "head kick" ? 1.15f : .9f;
                Settle(dir, dist);
                b.pos = at; a.pos = at - d * dist; a.yaw = Mathf.Atan2(d.x, d.z); b.yaw = a.yaw + Mathf.PI;
                for (int k = 0; k < 100; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                if (mat)
                {
                    sim.DebugStartTakedown(w); Drive(dir, 110, t => default, null);
                    if (sim.ground != null && how == "mount") { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; Drive(dir, 30, t => default, null); }
                }
                var hit = how == "hook" ? new FighterCommand { hook = true } : how == "uppercut" ? new FighterCommand { uppercut = true } : how == "head kick" ? new FighterCommand { kick = true, level = true } : new FighterCommand { cross = true };
                for (int t = 0; t < 260 && sim.phase != FightPhase.Over; t++)
                {
                    bool go = t % (mat ? 16 : 60) == 0; b.hp = Mathf.Min(b.hp, 1);
                    sim.Tick(go && w == 0 ? hit : default, go && w == 1 ? hit : default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                }
                if (sim.phase != FightPhase.Over || sim.result.winner != w) { bad += $" {name}: no finish;"; continue; }
                var vw = dir.DebugView(w); var vl = dir.DebugView(1 - w); var tiles = new List<Color32[]>();
                float high = 0, gloves = 0, soles = 1, low = 1, side = 0, near = 9, late = 0; int frames = 0;
                while (frames < 230 && !dir.DebugHud.WipeRunning && dir.DebugPostFight(1f / 60))
                {
                    float t = ++frames / 60f;
                    float Y(FighterView v, HumanBodyBones bone, float up = 0) => cam.WorldToViewportPoint(v.Bone(bone).position + Vector3.up * up).y;
                    float top = Mathf.Max(Y(vw, HumanBodyBones.Head, .16f), Y(vl, HumanBodyBones.Head, t < .6f ? .16f : 0));
                    if (t < 1f) high = Mathf.Max(high, top);
                    gloves = Mathf.Max(gloves, Mathf.Max(top, Mathf.Max(Y(vw, HumanBodyBones.LeftHand, .08f), Y(vw, HumanBodyBones.RightHand, .08f))));
                    soles = Mathf.Min(soles, Mathf.Min(Y(vw, HumanBodyBones.LeftFoot), Y(vw, HumanBodyBones.RightFoot)));
                    foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                    {
                        Vector3 p = cam.WorldToViewportPoint(vl.Bone(bone).position);
                        low = Mathf.Min(low, p.y); side = Mathf.Max(side, Mathf.Abs(p.x - .5f));
                    }
                    near = Mathf.Min(near, Vector3.Distance(cam.transform.position, vw.Bone(HumanBodyBones.Hips).position));
                    if (film && (frames == 2 || frames % 18 == 0)) tiles.Add(PlayerView(cam, rt));
                }
                late = Vector3.Dot(sim.f[w].Forward, CombatGeometry.Flat(cam.transform.position - vw.Bone(HumanBodyBones.Hips).position).normalized);
                bool seen = Seen(dir, cam, 1 - w, w, 5, out string note);
                bool ok = high < 1f - Plate + .012f && gloves < 1f - Bar + .005f && soles > Bar - .005f && low > Bar - .03f && side < .49f && near > 1.9f && late > (name == "mount" ? -.1f : .15f) && seen; // (in front of that one is the fence)
                Info($"finish camera {name}: heads to {high:0.00} under the callout (from {1f - Plate:0.00}), gloves to {gloves:0.00}, winner's feet {soles:0.00}, the other one {low:0.00} and {side:0.00} from the middle, lens {near:0.0} m from the winner, faces it {late:0.00}; {note}");
                if (ok) good++; else bad += " " + name + ";";
                if (film) WriteTiles("kocam_" + name, tiles, rt.width, rt.height, 4);
            }
            Check(good == n, $"finish camera: between the black bars, under the callout, clear of the winner and ending on their face in {good} of {n} finishes{bad}");
        }

        /// <summary>Fighter i wins by knockout and celebrates for a while.</summary>
        static bool Celebrate(OctagonFightDirector dir, int i, float until)
        {
            dir.DebugSeed = 90; dir.DebugStartFight(0, i, i == 1 ? 2 : 1); dir.DebugAttachHud(); hudRef = dir.DebugHud; dir.DebugSeed = 0;
            var sim = dir.Sim; var w = sim.f[0];
            Settle(dir, .9f);
            for (int t = 0; t < 300 && sim.phase != FightPhase.Over; t++)
            {
                sim.f[1].hp = Mathf.Min(sim.f[1].hp, 1);
                sim.Tick(t % 60 == 0 ? new FighterCommand { cross = true } : default, default); dir.DebugProcessEvents();
            }
            for (int t = 0; t < 500 && !(w.mode == FighterMode.Victory && w.modeTime > until); t++)
            {
                sim.Tick(default, default); dir.DebugProcessEvents();
                if (w.mode == FighterMode.Victory || t % 4 == 0) dir.DebugRender(FightSim.Dt);
            }
            return w.mode == FighterMode.Victory;
        }

        /// <summary>"-labMoves waists": the outline of every fighter's waist in the celebration, for ChampionBelt.Waist: the farthest skin from the hip bone
        /// every 10 degrees (0 = the front, 90 = their right), as high as the belt covers there, in centimetres at scale 1.</summary>
        static void WaistsBuild007(OctagonFightDirector dir)
        {
            for (int i = 0; i < dir.Data.fighters.Length; i++)
            {
                if (!Celebrate(dir, i, 1.2f)) { Fail($"waists: {dir.Data.fighters[i].id} never celebrated"); continue; }
                var v = dir.DebugView(0); var w = dir.Sim.f[0]; float k = w.Scale;
                if (!ChampionBelt.Pelvis(v, out var o, out var up, out var f)) { Fail("waists: no fighter models"); return; }
                Vector3 right = Vector3.Cross(up, f);
                var far = new float[36]; var skin = Skin(v);
                foreach (var part in new[] { "hips", "back", "thighs" })
                    if (skin.TryGetValue(part, out var pts))
                        foreach (var q in pts)
                        {
                            Vector3 d = (q - o) / k; float h = Vector3.Dot(d, up) - .07f, x = Vector3.Dot(d, right), z = Vector3.Dot(d, f);
                            float ang = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
                            if (Mathf.Abs(h) > (Mathf.Abs(ang) < 55f ? .13f : .055f)) continue;
                            int bin = Mathf.RoundToInt(Mathf.Repeat(ang, 360f) / 10f) % 36;
                            far[bin] = Mathf.Max(far[bin], Mathf.Sqrt(x * x + z * z));
                        }
                Info($"waist {v.ModelKey}: scale {k:0.000}, tilt {Vector3.Angle(up, Vector3.up):0}, turned {Vector3.SignedAngle(w.Forward, f, Vector3.up):0}:" + string.Concat(far.Select(q => $" {q * 100:0.0}")));
            }
        }

        /// <summary>"-labMoves shapes": how wide and how deep every body is in its stance, on the skin, for AnimatedFighterRig.ShapeOf.</summary>
        static void ShapesBuild007(OctagonFightDirector dir)
        {
            float Share(List<float> l, float q) { if (l.Count == 0) return 0; l.Sort(); return l[Mathf.Clamp((int)(l.Count * q), 0, l.Count - 1)]; }
            for (int i = 0; i < dir.Data.fighters.Length; i++)
            {
                dir.DebugStartFight(0, i, (i + 1) % dir.Data.fighters.Length); Settle(dir, 2f);
                var v = dir.DebugView(0); float k = dir.Sim.f[0].Scale;
                if (v?.rig == null) { Fail("shapes: no fighter models"); return; }
                var skin = Skin(v); var cm = new List<float>();
                List<Vector3> Of(params string[] parts) { var all = new List<Vector3>(); foreach (var p in parts) if (skin.TryGetValue(p, out var l)) all.AddRange(l); return all; }
                for (int at = 0; at < 4; at++)
                {
                    var trunk = at == 0 ? Of("hips", "back", "thighs") : Of("hips", "back"); // the skin at the leg joints hangs on the thighs
                    v.rig.Trunk(at, out var o, out var right, out var up, out var front);
                    var wide = new List<float>(); var fore = new List<float>(); var aft = new List<float>();
                    foreach (var q in trunk) { Vector3 d = (q - o) / k; if (Mathf.Abs(Vector3.Dot(d, up)) < .035f) wide.Add(Mathf.Abs(Vector3.Dot(d, right))); }
                    float w = Share(wide, .96f);
                    foreach (var q in trunk)
                    {
                        Vector3 d = (q - o) / k; if (Mathf.Abs(Vector3.Dot(d, up)) > .035f || Mathf.Abs(Vector3.Dot(d, right)) > w * .55f) continue;
                        float z = Vector3.Dot(d, front); (z > 0 ? fore : aft).Add(Mathf.Abs(z));
                    }
                    cm.Add(w); cm.Add(Share(fore, .8f)); cm.Add(Share(aft, .8f));
                }
                float Limb(string part, HumanBodyBones la, HumanBodyBones lb, HumanBodyBones ra, HumanBodyBones rb, float q, bool outer)
                {
                    var r = new List<float>(); var pts = Of(part);
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 a = v.Bone(side == 0 ? la : ra).position, b = v.Bone(side == 0 ? lb : rb).position, up = (b - a).normalized, o = Vector3.Lerp(a, b, q);
                        Vector3 far = v.Bone(side == 0 ? ra : la).position - a;
                        Vector3 away = outer ? -Vector3.ProjectOnPlane(far, up).normalized : Vector3.ProjectOnPlane(v.rig.BodyForward, up).normalized;
                        foreach (var p in pts)
                        {
                            Vector3 d = (p - o) / k; float h = Vector3.Dot(d, up); if (Mathf.Abs(h) > .03f) continue;
                            d -= up * h; if (d.magnitude < .17f && Vector3.Angle(d, away) < 55f) r.Add(d.magnitude);
                        }
                    }
                    return Share(r, .5f);
                }
                foreach (float q in new[] { .12f, .5f, .9f }) cm.Add(Limb("thighs", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, q, true));
                foreach (float q in new[] { .12f, .5f, .9f }) cm.Add(Limb("shins", HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, q, false));
                {
                    Vector3 o = v.rig.Skull, up = v.Bone(HumanBodyBones.Head).position; up = (o - up).normalized; var r = new List<float>();
                    Vector3 face = Vector3.ProjectOnPlane(v.rig.BodyForward, up).normalized, right = Vector3.Cross(up, face);
                    foreach (var p in Of("head")) { Vector3 d = (p - o) / k; float h = Vector3.Dot(d, up); if (Mathf.Abs(h) < .05f && Mathf.Abs(Vector3.Dot(d - up * h, right)) > .75f * (d - up * h).magnitude) r.Add((d - up * h).magnitude); }
                    cm.Add(Share(r, .6f));
                }
                // and how well the model in the rig fits: how many centimetres the skin sticks out of it (a tenth less, half, a tenth more than that)
                v.rig.Model();
                string Fit(IEnumerable<Vector3> pts) { var l = pts.Select(p => v.rig.SticksOut(p) / k * 100f).ToList(); return $"{Share(l, .1f):0}/{Share(l, .5f):0}/{Share(l, .9f):0}"; }
                var fit = new System.Text.StringBuilder();
                foreach (string part in new[] { "thighs", "shins", "neck", "head" }) fit.Append($"{part} {Fit(Of(part))}  ");
                for (int at = 0; at < 4; at++)
                {
                    v.rig.Trunk(at, out var o, out var right, out var up, out var front);
                    var slab = Of("hips", "back").Where(p => Mathf.Abs(Vector3.Dot(p - o, up)) < .05f * k).ToList();
                    float Round(Vector3 p) => Mathf.Atan2(Mathf.Abs(Vector3.Dot(p - o, right)), Vector3.Dot(p - o, front)) * Mathf.Rad2Deg;
                    fit.Append($"| {new[] { "hips", "belly", "chest", "shoulders" }[at]}");
                    for (int way = 0; way < 5; way++) { float lo = way * 36f; fit.Append($" {new[] { "front", "corner", "side", "corner", "back" }[way]} {Fit(slab.Where(p => Round(p) >= lo && Round(p) < lo + 36f))}"); }
                }
                Info($"fit {v.ModelKey}: {fit}");
                Info($"shape case \"{v.ModelKey}\": return new[] {{ {string.Join(", ", cm.Select((c, j) => (c * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "f"))} }};");
            }
        }

        /// <summary>Build 007: the belt of a new champion goes round the waist of every body: on the skin, neither in it nor off it, while they celebrate.
        /// (It was a stiff board across the chest with the ends of the strap in the air.)</summary>
        static void BeltBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            var tiles = new List<Color32[]>(); int count = 0, good = 0; string bad = ""; float most = 0, loose = 0, lean = 0; string mostWho = "", looseWho = "", leanWho = "";
            for (int i = 0; i < dir.Data.fighters.Length; i++)
            {
                count++;
                string who = dir.Data.fighters[i].model;
                if (!Celebrate(dir, i, .4f)) { bad += $" {who}: never celebrated;"; continue; }
                dir.DebugCeremony(false, true, 0);
                var belt = dir.DebugBelt; var v = dir.DebugView(0); var w = dir.Sim.f[0];
                if (belt == null) { bad += $" {who}: no belt;"; continue; }
                var mf = belt.GetComponent<MeshFilter>(); var pts = mf.sharedMesh.vertices; Transform hips = v.Bone(HumanBodyBones.Hips);
                float sunk = 0, off = 0, tilt = 0;
                foreach (float until in new[] { .5f, 1.4f, 2.4f })
                {
                    for (int t = 0; t < 200 && w.modeTime < until; t++) { dir.Sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                    // the farthest skin in every direction and height round the belt, against the inside of the belt there
                    var skin = new float[36, 24]; var inner = new float[36, 24]; var m = belt.transform; float k = w.Scale;
                    (int a, int h) Cell(Vector3 q) => (Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg, 360f) / 10f) % 36, Mathf.FloorToInt((q.y + .24f) / .02f));
                    var parts = Skin(v);
                    foreach (var part in new[] { "hips", "back", "thighs" })
                        if (parts.TryGetValue(part, out var body))
                            foreach (var world in body)
                            {
                                var q = m.InverseTransformPoint(world); var (a, h) = Cell(q);
                                if (h >= 0 && h < 24) skin[a, h] = Mathf.Max(skin[a, h], new Vector2(q.x, q.z).magnitude);
                            }
                    int under = 0, cells = 0; float gap = 0;
                    foreach (var q in pts)
                    {
                        var (a, h) = Cell(q); float d = new Vector2(q.x, q.z).magnitude;
                        if (h >= 0 && h < 24 && (inner[a, h] == 0 || d < inner[a, h])) inner[a, h] = d;
                    }
                    foreach (var q in pts) { var (a, h) = Cell(q); if (h >= 0 && h < 24 && skin[a, h] > new Vector2(q.x, q.z).magnitude + .004f) under++; }
                    for (int a = 0; a < 36; a++)
                    {
                        float near = 9; // where it lies on the body in this direction: a waist is narrower over the hips than at them
                        for (int h = 0; h < 24; h++) if (inner[a, h] > 0 && skin[a, h] > 0) near = Mathf.Min(near, Mathf.Max(0, inner[a, h] - skin[a, h]));
                        if (near < 9) { cells++; gap += near; }
                    }
                    sunk = Mathf.Max(sunk, under / (float)pts.Length); off = Mathf.Max(off, gap / Mathf.Max(1, cells)); tilt = Mathf.Max(tilt, Vector3.Angle(m.up, Vector3.up));
                    if (film && until > 1f && until < 2f)
                        foreach (var (f, s) in new[] { (1.5f, .35f), (.3f, 1.5f), (-1.5f, .3f) })
                            tiles.Add(SideView(cam, rt, CombatGeometry.Flat(hips.position), w.Forward * f + w.Right * s, 1.25f, 1.12f, 44));
                }
                Info($"belt {who}: {sunk * 100:0} % of it under the skin, {off * 100:0.0} cm off it on average, tilted {tilt:0}");
                if (sunk > most) { most = sunk; mostWho = who; }
                if (off > loose) { loose = off; looseWho = who; }
                if (tilt > lean) { lean = tilt; leanWho = who; }
                if (sunk < .05f && off < .02f && tilt < 14f) good++; else bad += $" {who}: {sunk * 100:0} % under the skin, {off * 100:0.0} cm off, tilted {tilt:0};";
            }
            dir.DebugClearCeremony();
            if (film && tiles.Count > 0) WriteTiles("belt", tiles, rt.width, rt.height, 6);
            Check(good == count, $"title belt: round the waist of {good} of {count} bodies, on the skin while they celebrate (at most {most * 100:0} % under it: {mostWho}; {loose * 100:0.0} cm off: {looseWho}; tilted {lean:0}: {leanWho}){bad}");
        }

        /// <summary>Lab only: the skin of every fighter from close up: the face, the front, and the back from both sides.</summary>
        static void BodiesBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var tiles = new List<Color32[]>(); int sheet = 0, n = dir.Data.fighters.Length;
            for (int i = 0; i < n; i++)
            {
                dir.DebugStartFight(0, i, (i + 1) % n); Settle(dir, 3.2f); Drive(dir, 20, t => default, t => default);
                var s = dir.Sim.f[0]; var v = dir.DebugView(0); float sc = s.Scale;
                Vector3 at = CombatGeometry.Flat(s.pos), head = v.Bone(HumanBodyBones.Head).position, face = CombatGeometry.Flat(head);
                tiles.Add(SideView(cam, rt, face, (s.Forward * .62f + s.Right * -.42f) * sc, head.y + .06f, head.y + .05f, 30));
                foreach (var (f, r) in new[] { (1.2f, -.9f), (-1.1f, -.9f), (-1.1f, .9f) }) tiles.Add(SideView(cam, rt, at, (s.Forward * f + s.Right * r) * sc, 1.45f * sc, 1.18f * sc, 46));
                if (tiles.Count < 20 && i < n - 1) continue;
                WriteTiles($"bodies_{++sheet}", tiles, rt.width, rt.height, 4); tiles.Clear();
            }
        }

        /// <summary>Build 007: reversals on the mat: the hip bump out of the guard and the bridge and roll out of the mount, with the bigger fighter on
        /// top and the other way round. Nobody gets up on the way, the pair stays together and the former bottom fighter ends up in the
        /// other one's guard. The lab films each one from the side and from the front.</summary>
        static void ReversalBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            foreach (var (name, mount, first) in new[] { ("sweep", false, 1), ("roll", true, 1), ("sweep_big", false, 0), ("roll_big", true, 0) })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                sim.DebugStartTakedown(first);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null) { Fail($"reversal ({name}): the takedown did not reach the ground"); continue; }
                if (mount) { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; Drive(dir, 30, t => default, null); }
                int up = 1 - sim.ground.top;
                var vu = dir.DebugView(up); var vd = dir.DebugView(1 - up);
                if (vu?.Bone(HumanBodyBones.Head) == null || vd?.Bone(HumanBodyBones.Head) == null) { Fail("reversal: no fighter models"); return; }
                sim.DebugReverse();
                var watch = new[] { vu.Bone(HumanBodyBones.Head), vd.Bone(HumanBodyBones.Head), vu.Bone(HumanBodyBones.Hips), vd.Bone(HumanBodyBones.Hips) };
                var was = new Vector3[4]; for (int i = 0; i < 4; i++) was[i] = watch[i].position;
                float high = 0, hips = 0, apart = 0, fast = 0, low = 9, done = -1;
                Vector3 mid = (watch[2].position + watch[3].position) * .5f, side = CombatGeometry.RightOf(sim.ground.axis);
                var tiles = new List<Color32[]>(); var tiles2 = new List<Color32[]>();
                for (int t = 1; t <= 90; t++)
                {
                    sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                    for (int i = 0; i < 4; i++) { if (t > 4) fast = Mathf.Max(fast, (watch[i].position - was[i]).magnitude * 60f); was[i] = watch[i].position; }
                    high = Mathf.Max(high, Mathf.Max(watch[0].position.y / sim.f[up].Scale, watch[1].position.y / sim.f[1 - up].Scale));
                    hips = Mathf.Max(hips, Mathf.Max(watch[2].position.y, watch[3].position.y));
                    apart = Mathf.Max(apart, CombatGeometry.Flat(watch[2].position - watch[3].position).magnitude);
                    foreach (var v in new[] { vu, vd })
                        foreach (var b in SeenBones) { var bone = v.Bone(b); if (bone != null) low = Mathf.Min(low, bone.position.y); }
                    if (done < 0 && sim.f[up].mode == FighterMode.Ground) done = t / 60f;
                    if (film && (t == 1 || t % 5 == 0) && t <= 75)
                    {
                        tiles.Add(SideView(cam, rt, mid, side * 2.5f, .95f, .42f, 40));
                        tiles2.Add(SideView(cam, rt, mid, (sim.ground.axis * .85f - side * .5f).normalized * 2.5f, 1.15f, .42f, 40));
                    }
                    if (!film && name == "sweep" && t == 24) { ReadScene(cam, rt); Shot(cam, rt, "09d_sweep"); }
                }
                if (film) { WriteTiles("sweep_" + name + "_side", tiles, rt.width, rt.height, 4); WriteTiles("sweep_" + name + "_front", tiles2, rt.width, rt.height, 4); }
                bool ends = sim.ground != null && sim.ground.top == up && sim.f[up].mode == FighterMode.Ground && watch[2].position.y > watch[3].position.y + .1f;
                Check(ends && high < 1.30f && hips < .85f && apart < .85f && fast < 7f && low > -.05f,
                    $"reversal ({name}): the bottom fighter comes out on top without anybody standing up (heads up to {high:0.00} m, hips {hips:0.00} m, {apart:0.00} m apart, fastest {fast:0.0} m/s, lowest joint {low:0.00} m, done after {done:0.0} s)");
            }
        }

        /// <summary>Build 007: the takedown, from a shot and out of the clinch, in the open and by the fence, both ways round, and a shot that
        /// is sprawled on. The attacker goes into the legs and never through the other fighter (they landed a metre and a half behind),
        /// the other one is carried down instead of dropping flat within a tenth of a second, and nothing jumps.</summary>
        static void TakedownBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            foreach (var (name, top, where, trip) in new[] { ("shot", 0, Vector3.zero, false), ("shot_big", 1, Vector3.zero, false), ("fence", 0, new Vector3(2.7f, 0, 1f), false), ("trip", 0, Vector3.zero, true), ("sprawl", 0, Vector3.zero, false) })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim; FighterState a = sim.f[top], b = sim.f[1 - top];
                void Step(FighterCommand mine, FighterCommand theirs = default)
                {
                    sim.Tick(top == 0 ? mine : theirs, top == 0 ? theirs : mine);
                    dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                }
                var shoot = new FighterCommand { grapple = true, level = !trip };
                FighterCommand Answer(int t) => name == "sprawl" && t == 11 ? new FighterCommand { grapple = true } : default; // as late as a quick player would
                Settle(dir, 1.5f);
                if (where != Vector3.zero)
                {
                    Vector3 n = where.normalized; a.pos = where; b.pos = where + n * 1.25f; a.yaw = Mathf.Atan2(n.x, n.z); b.yaw = a.yaw + Mathf.PI;
                    for (int t = 0; t < 30; t++) Step(default);
                }
                if (trip) { sim.DebugStartClinch(top); for (int t = 0; t < 50; t++) Step(default); }
                sim.DebugLuckyRoll(); // a shot, a trip and a sprawl have a chance, not a guarantee
                Step(shoot);
                if (a.mode != (trip ? FighterMode.Takedown : FighterMode.Shoot)) { Fail($"takedown ({name}): it never started ({a.mode})"); continue; }
                var va = dir.DebugView(a.index); var vb = dir.DebugView(b.index);
                Transform ha = va?.Bone(HumanBodyBones.Hips), hb = vb?.Bone(HumanBodyBones.Hips), head = vb?.Bone(HumanBodyBones.Head);
                if (ha == null || hb == null || head == null) { Fail("takedown: no fighter models"); return; }
                var tiles = new List<Color32[]>(); var game = new List<Color32[]>(); float tops = 0, stood = head.position.y; string curve = "";
                Vector3 pa = ha.position, pb = hb.position, axis = CombatGeometry.Flat(b.pos - a.pos).normalized, side = CombatGeometry.RightOf(axis) * (Vector3.Dot(CombatGeometry.RightOf(axis), where) > 0 ? -1f : 1f);
                float nearest = 9, jump = 0, grip = 9, fell = -1, landed = -1, standing = hb.position.y; int took = trip ? 0 : -1, jumpAt = 0; string ends = "";
                for (int t = 1; t <= 110; t++)
                {
                    Step(default, Answer(t));
                    if (took < 0 && a.mode == FighterMode.Takedown) took = t;
                    if (ends == "" && took < 0 && a.mode != FighterMode.Shoot) ends = a.mode.ToString();
                    Vector3 qa = ha.position, qb = hb.position;
                    float ja = (qa - pa).magnitude, jb = (qb - pb).magnitude;
                    if (Mathf.Max(ja, jb) > jump) { jump = Mathf.Max(ja, jb); jumpAt = t; }
                    pa = qa; pb = qb;
                    nearest = Mathf.Min(nearest, Vector3.Dot(qb - qa, axis));
                    if (took >= 0)
                    {
                        if (fell < 0 && qb.y < standing * .85f) fell = t;
                        if (landed < 0 && qb.y < .30f * b.Scale) landed = t;
                        float k = a.mode == FighterMode.Takedown ? a.modeTime / Mathf.Max(.01f, a.modeDuration) : 1f;
                        if (k > .25f && k < .6f)
                            foreach (var (hip, knee) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg) })
                                foreach (var hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                                {
                                    Vector3 p0 = vb.Bone(hip).position, p1 = vb.Bone(knee).position, h = va.Bone(hand).position;
                                    float u = Mathf.Clamp01(Vector3.Dot(h - p0, p1 - p0) / (p1 - p0).sqrMagnitude);
                                    grip = Mathf.Min(grip, (h - Vector3.Lerp(p0, p1, u)).magnitude);
                                }
                    }
                    if (!film && name == "shot" && took >= 0 && t == took + 26) { ReadScene(cam, rt); Shot(cam, rt, "05b_takedown"); }
                    if (took >= 0 && t < took + 60)
                    {
                        tops = Mathf.Max(tops, cam.WorldToViewportPoint(head.position + Vector3.up * (.20f * b.Scale)).y);
                        if ((t - took) % 4 == 0 && b.mode == FighterMode.Takedown) curve += $" {b.modeTime / Mathf.Max(.1f, b.modeDuration):0.00}:{head.position.y / stood:0.00}({1f - cam.WorldToViewportPoint(head.position + Vector3.up * (.20f * b.Scale)).y:0.00})";
                    }
                    if (film && took >= 0 && (t - took) % 6 == 0 && game.Count < 12) { if (game.Count == 0) PlayerView(cam, rt); game.Add(PlayerView(cam, rt)); }
                    if (film && t % 3 == 0 && tiles.Count < 30) tiles.Add(SideView(cam, rt, (CombatGeometry.Flat(qa) + CombatGeometry.Flat(qb)) * .5f, side * -2.5f, 1.2f, .6f, 48));
                }
                if (film) WriteTiles("takedown_" + name, tiles, rt.width, rt.height, 6);
                if (film && game.Count > 0) WriteTiles("takedown_game_" + name, game, rt.width, rt.height, 4);
                string moves = $"at most {jump * 60f:0.0} m/s, at {jumpAt / 60f:0.00} s";
                if (name == "sprawl") { Check(took < 0 && ends == "Stuffed" && nearest > .1f && jump < .13f, $"takedown (sprawl): the shot is stuffed in front of the other fighter, and neither pops up afterwards ({ends}, hips never closer than {nearest:0.00} m, {moves})"); continue; }
                if (took < 0) { Fail($"takedown ({name}): the shot was defended ({ends})"); continue; }
                Check(nearest > -.06f && a.mode == FighterMode.Ground && sim.ground != null && sim.ground.top == a.index,
                    $"takedown ({name}): the attacker stays in front of the other fighter, all the way into the guard (hips never closer than {nearest:0.00} m)");
                Check(grip < .30f, $"takedown ({name}): the hands get to the legs ({grip:0.00} m)");
                Info($"takedown ({name}): share of the move : head height (place in the picture):{curve}");
                Check(tops < .72f, $"takedown ({name}): the camera keeps the head of the one who goes down under the callout (its top at {1f - tops:0.00} of the height from the top)");
                Check(fell > 0 && landed > fell && (landed - fell) / 60f is > .14f and < .9f && jump < .16f, $"takedown ({name}): the other one is carried down ({(landed - fell) / 60f:0.00} s from losing their feet to the mat; {moves})");
            }
            {
                // a grab for the clinch while the other one steps back: the arms go out and come back, on both feet (they dropped to their knees for a moment)
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim; var a = sim.f[0]; Settle(dir, .98f);
                var v = dir.DebugView(0); Transform hips = v?.Bone(HumanBodyBones.Hips), neck = v?.Bone(HumanBodyBones.Neck), hand = v?.Bone(HumanBodyBones.LeftHand);
                if (hips == null || neck == null || hand == null) { Fail("takedown: no fighter models"); return; }
                var tiles = new List<Color32[]>(); float stood = hips.position.y, low = stood, out0 = CombatGeometry.Flat(hand.position - neck.position).magnitude, reach = 0; bool missed = false;
                for (int t = 0; t < 54; t++)
                {
                    if (t > 0 && t < 16) sim.f[1].pos += CombatGeometry.Flat(sim.f[1].pos - a.pos).normalized * .025f;
                    sim.Tick(t == 0 ? new FighterCommand { grapple = true } : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                    missed |= a.mode == FighterMode.Stuffed; low = Mathf.Min(low, hips.position.y); reach = Mathf.Max(reach, CombatGeometry.Flat(hand.position - neck.position).magnitude);
                    if (film && t % 3 == 0) tiles.Add(SideView(cam, rt, (CombatGeometry.Flat(hips.position) + CombatGeometry.Flat(sim.f[1].pos)) * .5f, new Vector3(0, 0, -2.6f), 1.3f, .95f, 48));
                }
                if (film) WriteTiles("takedown_grab", tiles, rt.width, rt.height, 6);
                Check(missed && low > stood * .88f && reach > out0 + .08f, $"takedown (grab): a grab that misses reaches out and stays on its feet (hips {low / stood:0.00} of standing, hand {out0:0.00} m out, then {reach:0.00} m)");
            }
        }

        /// <summary>Build 007: nobody pops. Two CPU fighters, frame by frame: the hips and the head of neither move further in one frame than a
        /// body can, whatever they go from and to. (After a sprawl both were upright again in a single frame.)</summary>
        static void PopsBuild007(OctagonFightDirector dir, int fights, int ticks, bool list)
        {
            var pairs = new[] { (0, 4), (1, 7), (10, 5), (8, 9) };
            var found = new Dictionary<string, (int n, float hips, float head, string first)>();
            float worst = 0, whip = 0, low = 9; string where = "", whipAt = "", lowAt = ""; int frames = 0;
            var eye = dir.FightCam; int seen = 0, cut = 0; float footLow = 1, headHigh = 0, lens = 0, widest = 0; string cutAt = ""; // what the broadcast camera shows of them
            // only bones are measured: without skin and crowd the test doesn't fill the graphics memory (batch mode never ends a frame)
            bool held = dir.DebugArena.crowd.Hold;
            void Draw(bool on) { dir.DebugArena.crowd.Hold = held || !on; foreach (var v in dir.Views) foreach (var smr in v.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.enabled = on; }
            for (int n = 0; n < fights; n++)
            {
                var (ia, ib) = pairs[n % pairs.Length];
                dir.DebugSeed = 700 + n; dir.DebugStartFight(0, ia, ib); dir.DebugAttachHud(); hudRef = dir.DebugHud; dir.DebugSeed = 0;
                var sim = dir.Sim; var ba = new CpuBrain(0, Difficulty.Hard, 71 + n); var bb = new CpuBrain(1, Difficulty.Hard, 91 + n);
                var hips = new[] { dir.DebugView(0)?.Bone(HumanBodyBones.Hips), dir.DebugView(1)?.Bone(HumanBodyBones.Hips) };
                var head = new[] { dir.DebugView(0)?.Bone(HumanBodyBones.Head), dir.DebugView(1)?.Bone(HumanBodyBones.Head) };
                if (hips[0] == null || hips[1] == null || head[0] == null || head[1] == null) { Fail("pops: no fighter models"); return; }
                Draw(false);
                var p = new Vector3[2]; var q = new Vector3[2]; var at = new Vector3[2]; var since = new int[2]; var serial = new int[2]; var from = new[] { "", "" }; var name = new[] { "", "" }; bool ready = false;
                for (int t = 0; t < ticks && sim.phase != FightPhase.Over; t++)
                {
                    sim.Tick(ba.Finalize(ba.Think(sim)), bb.Finalize(bb.Think(sim))); ba.PostTick(sim); bb.PostTick(sim);
                    dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                    if (list && n == 1 && (t == 3840 || t == 3900 || t == 3960 || t == 3984)) { Draw(true); PlayerView(eye, eye.targetTexture); ReadScene(eye, eye.targetTexture); Shot(eye, eye.targetTexture, $"squeezed_{t}"); Draw(false); } // both of them by the fence on the camera's side
                    if (sim.phase != FightPhase.Fighting) { ready = false; continue; }
                    seen++; lens += eye.fieldOfView; widest = Mathf.Max(widest, eye.fieldOfView);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 top = eye.WorldToViewportPoint(head[i].position + Vector3.up * (.16f * sim.f[i].Scale));
                        Vector3 l = eye.WorldToViewportPoint(dir.DebugView(i).Bone(HumanBodyBones.LeftFoot).position), r = eye.WorldToViewportPoint(dir.DebugView(i).Bone(HumanBodyBones.RightFoot).position);
                        float foot = Mathf.Min(l.y, r.y), side = Mathf.Max(Mathf.Abs(top.x - .5f), Mathf.Max(Mathf.Abs(l.x - .5f), Mathf.Abs(r.x - .5f)));
                        if (foot < footLow) { footLow = foot; cutAt = $"fight {n}, {t / 60f:0.0} s, {sim.f[i].mode} {sim.f[i].role}, lens {eye.fieldOfView:0}"; }
                        headHigh = Mathf.Max(headHigh, top.y);
                        if (foot < .01f || top.y > .99f || side > .49f)
                        {
                            cut++;
                            if (list && cut % 6 == 1)
                            {
                                Vector3 c = eye.transform.position, A = sim.f[0].pos, B = sim.f[1].pos, mid = (A + B) * .5f, ax = CombatGeometry.Flat(B - A).normalized, to = CombatGeometry.Flat(c - mid);
                                Info($"camera: cut in fight {n} at {t / 60f:0.00} s: foot {foot:0.00}, head {top.y:0.00}, side {side:0.00}; lens {eye.fieldOfView:0}; camera {to.magnitude:0.0} m away at {c.y:0.0} m height, {Vector3.Angle(to, ax):0} degrees to their line; they stand {CombatGeometry.Flat(mid).magnitude:0.0} m from the middle of the cage, {CombatGeometry.Flat(B - A).magnitude:0.0} m apart, camera {CombatGeometry.Flat(c).magnitude:0.0} m; {sim.f[0].mode}, {sim.f[1].mode}");
                            }
                            break;
                        }
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        var s = sim.f[i]; Vector3 a = hips[i].position, b = head[i].position;
                        if (ready && (s.pos - at[i]).magnitude < .3f)
                        {
                            frames++;
                            float dh = (a - p[i]).magnitude, dd = (b - q[i]).magnitude;
                            string now = s.mode == FighterMode.Attack && s.move != null ? "Attack " + s.move.id : s.mode.ToString();
                            if (s.mode == FighterMode.Takedown || s.mode == FighterMode.Ground || s.mode == FighterMode.Clinch) now += " " + s.role;
                            if (now != name[i] || s.mode == FighterMode.Attack && s.moveInstance != serial[i]) { from[i] = name[i]; name[i] = now; since[i] = t; serial[i] = s.moveInstance; }
                            if (dh > worst) { worst = dh; where = $"{from[i]} > {now}, {t - since[i]} frames in"; }
                            if (dd > whip) { whip = dd; whipAt = $"{from[i]} > {now}, {t - since[i]} frames in"; }
                            // a fighter on their feet is drawn on their feet
                            bool up = s.mode == FighterMode.Neutral || s.mode == FighterMode.Attack && s.move != null && s.move.Context != MoveContext.Ground || s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun || s.mode == FighterMode.Slip || s.mode == FighterMode.Check || s.mode == FighterMode.Clinch;
                            if (up && t - since[i] > 12 && a.y / s.Scale < low) { low = a.y / s.Scale; lowAt = $"{now}, fight {n}, {t / 60f:0.0} s, {s.def.id}"; }
                            if (dh > .09f || dd > .20f)
                            {
                                // named after the change it follows
                                int into = t - since[i]; string key = into < 12 ? $"{from[i]} > {now}, {into} frames in" : $"{now}, {into / 6 * .1f:0.0} s in";
                                found.TryGetValue(key, out var e);
                                found[key] = (e.n + 1, Mathf.Max(e.hips, dh), Mathf.Max(e.head, dd), e.first ?? $"fight {n}, {t / 60f:0.0} s, {s.def.id}");
                            }
                        }
                        p[i] = a; q[i] = b; at[i] = s.pos;
                    }
                    ready = true;
                }
                Draw(true);
            }
            if (list) foreach (var e in found.OrderByDescending(e => Mathf.Max(e.Value.hips, e.Value.head * .5f)).Take(60)) Info($"pops: {e.Key}: {e.Value.n} times, hips {e.Value.hips:0.00} m, head {e.Value.head:0.00} m in a frame ({e.Value.first})");
            Check(frames > 1000 && worst < .16f, $"pops: in {frames / 120f:0} s of fighting nobody's hips move more than {worst:0.00} m in a frame ({where})");
            Check(frames > 1000 && whip < .22f, $"pops: nobody's head moves more than {whip:0.00} m in a frame ({whipAt})");
            Check(seen > 500 && cut == 0, $"camera: in {seen / 60f:0} s of fighting no head and no foot leaves the picture (the lowest foot {footLow:0.00} above the lower edge: {cutAt}; the highest head {1 - headHigh:0.00} below the upper one; cut in {100f * cut / Mathf.Max(1, seen):0.0}% of the frames; lens {lens / Mathf.Max(1, seen):0} on average, {widest:0} at most)");
            Check(frames > 1000 && low > .62f, $"pops: a fighter on their feet is drawn on their feet (hips never under {low:0.00} m: {lowAt})");
        }

        /// <summary>Build 007: a head kick that hurts but doesn't drop them: they fold and come up again (they used to sink almost to the mat and
        /// pop up again), and a kick straight out of a slip. Films "rocked" and "slip_kick".</summary>
        static void RockedBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            foreach (bool slip in new[] { false, true })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud; Settle(dir, 1.2f);
                var sim = dir.Sim; int who = slip ? 0 : 1; var s = sim.f[who]; var hips = dir.DebugView(who)?.Bone(HumanBodyBones.Hips);
                if (hips == null) { Fail("rocked: no fighter model"); return; }
                if (!slip) s.daze = 55;
                var tiles = new List<Color32[]>(); float low = 9, jump = 0; int from = -1; Vector3 last = hips.position;
                for (int t = 0; t < 130; t++)
                {
                    var c = default(FighterCommand);
                    if (slip) { if (t == 1) { c.slip = true; c.slipSide = -1; } else if (t == 22) c.kick = true; } else if (t == 1) { c.kick = true; c.level = true; }
                    sim.Tick(c, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                    if (from < 0 && (slip ? s.mode == FighterMode.Slip : s.mode == FighterMode.Hitstun)) from = t;
                    if (from >= 0) { low = Mathf.Min(low, hips.position.y / s.Scale); if (t > from) jump = Mathf.Max(jump, (hips.position - last).magnitude); }
                    last = hips.position;
                    if (film && from >= 0 && (t - from) % (slip ? 3 : 4) == 0 && tiles.Count < 18)
                        tiles.Add(SideView(cam, rt, (CombatGeometry.Flat(sim.f[0].pos) + CombatGeometry.Flat(sim.f[1].pos)) * .5f, new Vector3(.2f, 0, -3.1f), 1.3f, .95f, 46));
                }
                if (film) WriteTiles(slip ? "slip_kick" : "rocked", tiles, rt.width, rt.height, 6);
                string what = slip ? "a kick straight out of a slip" : "a fighter rocked by a head kick stays on their feet";
                Check(from >= 0 && low > .62f && jump < .13f, $"pops: {what} (hips never under {low:0.00} m, at most {jump:0.00} m in a frame{(from < 0 ? ", it never happened" : "")})");
            }
        }

        /// <summary>Build 007: the thud and the dust of a fall come when the hips reach the mat, for a knockdown, a body shot, a knockout, a takedown
        /// and a sweep (they came with the blow), and only once.</summary>
        static void LandingBuild007(OctagonFightDirector dir)
        {
            foreach (string name in new[] { "knockdown", "body shot", "knockout", "takedown", "sweep", "roll" })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim; int down = 1;
                Settle(dir, .95f);
                void Step(FighterCommand c) { sim.Tick(c, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                if (name == "takedown") sim.DebugStartTakedown(0);
                else if (name == "sweep" || name == "roll")
                {
                    sim.DebugStartTakedown(0);
                    for (int t = 0; t < 110; t++) Step(default);
                    if (name == "roll" && sim.ground != null) { sim.ground.position = GroundPosition.Mount; sim.ground.passTime = -1; for (int t = 0; t < 20; t++) Step(default); }
                    down = 0; sim.DebugReverse();
                }
                else
                {
                    var s = sim.f[1];
                    if (name == "knockdown") s.daze = 99; else if (name == "knockout") s.hp = 1; else { s.bodyDamage = 80; s.stamina = 4; }
                    for (int t = 0; t < 80 && s.mode != FighterMode.Knockdown && s.mode != FighterMode.KO; t++) { if (name == "body shot") s.stamina = Mathf.Min(s.stamina, 4); Step(t == 0 ? name == "body shot" ? new FighterCommand { kick = true } : new FighterCommand { cross = true } : default); }
                }
                var hips = dir.DebugView(down)?.Bone(HumanBodyBones.Hips);
                if (hips == null) { Fail("landing: no fighter models"); return; }
                int count = dir.DebugLandings, at = -1; var height = new List<float>();
                for (int t = 0; t < 100; t++) { Step(default); height.Add(hips.position.y); if (at < 0 && dir.DebugLandings > count) at = t; }
                float low = height.Take(90).Min(); int there = height.FindIndex(h => h < low + .07f);
                Check(dir.DebugLandings == count + 1 && at >= 0 && Mathf.Abs(at - there) <= 10, $"landing ({name}): the mat sounds once, when the body gets there (sound after {at / 60f:0.00} s with the hips at {(at >= 0 ? height[at] : -1):0.00} m, down at {low:0.00} m after {there / 60f:0.00} s, {dir.DebugLandings - count} sounds)");
            }
        }

        /// <summary>Build 007: in the fight shot every head stays under the callouts and every foot in the picture: in the middle, by the fence,
        /// over a fallen fighter, in the clinch and on the mat. By the fence the callouts lay across the faces.</summary>
        static void FramingBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            var tiles = new List<Color32[]>();
            foreach (var (name, at, turn, what) in new[]
            {
                ("middle", Vector3.zero, 0f, 0), ("left fence", new Vector3(-3.1f, 0, .6f), 0f, 0), ("right corner", new Vector3(2.4f, 0, 2.2f), 40f, 0),
                ("near fence", new Vector3(.4f, 0, -3.1f), 90f, 0), ("far fence", new Vector3(.2f, 0, 3.2f), 180f, 0), ("knockdown", new Vector3(-1.2f, 0, -1f), 30f, 1),
                ("knockdown by the fence", new Vector3(2.7f, 0, 1f), 0f, 1), ("clinch by the fence", new Vector3(0, 0, 2.9f), 0f, 2), ("guard by the fence", new Vector3(-2.6f, 0, 1.4f), 60f, 3),
            })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                void Step(FighterCommand c) { sim.Tick(c, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                Settle(dir, .95f);
                var d = Quaternion.Euler(0, turn, 0) * Vector3.right;
                for (int i = 0; i < 2; i++) { var f = sim.f[i]; f.pos = at + d * (i == 0 ? -.46f : .46f); f.vel = Vector3.zero; f.yaw = Mathf.Atan2(i == 0 ? d.x : -d.x, i == 0 ? d.z : -d.z); }
                for (int t = 0; t < 120; t++) Step(default);
                if (what == 1) { sim.f[1].daze = 99; Step(new FighterCommand { cross = true }); for (int t = 0; t < 70; t++) Step(default); }
                if (what == 2) { sim.DebugStartClinch(0); for (int t = 0; t < 100; t++) Step(default); }
                if (what == 3) { sim.DebugStartTakedown(0); for (int t = 0; t < 150; t++) Step(default); }
                dir.DebugHud.Callout("COUNTER LEAD HOOK!", new Color(1f, .9f, .55f));
                float head = 0, foot = 1;
                for (int t = 0; t < 16; t++)
                {
                    Step(default);
                    for (int i = 0; i < 2; i++)
                    {
                        var v = dir.DebugView(i);
                        Transform h = v?.Bone(HumanBodyBones.Head), l = v?.Bone(HumanBodyBones.LeftFoot), r = v?.Bone(HumanBodyBones.RightFoot);
                        if (h == null || l == null || r == null) { Fail("framing: no fighter models"); return; }
                        head = Mathf.Max(head, cam.WorldToViewportPoint(h.position + Vector3.up * (.20f * sim.f[i].Scale)).y);
                        foot = Mathf.Min(foot, cam.WorldToViewportPoint(l.position).y, cam.WorldToViewportPoint(r.position).y);
                    }
                }
                Check(head < .72f && foot > .03f, $"framing ({name}): heads under the callouts, feet in the picture (head top at {1f - head:0.00} of the height from the top, feet at {1f - foot:0.00}, fov {dir.DebugFightCamera.FramingFov:0})");
                if (film) { PlayerView(cam, rt); tiles.Add(PlayerView(cam, rt)); }
            }
            if (film) WriteTiles("framing", tiles, rt.width, rt.height, 3);
        }

        /// <summary>Build 007: a knockout in round two replays that knockout. The marker for the finish used to be set by the first score card,
        /// so the replay of every finish after round one showed some other moment.</summary>
        static void LateReplayBuild007(OctagonFightDirector dir)
        {
            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var sim = dir.Sim;
            void Wait(int ticks, Func<bool> until = null) { for (int k = 0; k < ticks && (until == null || !until()); k++) { sim.Tick(default, default); dir.DebugProcessEvents(); } }
            Settle(dir, 1f); Wait(60);
            sim.clock = .05f; // the bell of round one
            Wait(60 * 14, () => sim.round == 2 && sim.phase == FightPhase.Fighting);
            if (sim.round != 2 || sim.phase != FightPhase.Fighting) { Fail($"replay after round one: round two did not start ({sim.round}, {sim.phase})"); return; }
            Settle(dir, 1f); Wait(170);
            sim.f[1].hp = 1;
            for (int k = 0; k < 180 && sim.phase != FightPhase.Over; k++) { sim.Tick(k == 0 ? new FighterCommand { cross = true } : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
            if (sim.phase != FightPhase.Over) { Fail("replay after round one: no knockout"); return; }
            for (int k = 0; k < 400 && dir.DebugPostFight(1f / 60); k++) { }
            dir.DebugReplay(0, -4, 1f / 60); var before = dir.DebugShown(1).mode;
            dir.DebugReplay(0, 3, 1f / 60); var after = dir.DebugShown(1).mode;
            Check(sim.result.round == 2 && before != FighterMode.KO && after == FighterMode.KO, $"replay after round one: it shows the knockout itself (the beaten fighter just before the blow: {before}, just after: {after})");
        }

        static void FightScene(OctagonFightDirector dir, Action<FightSim> play)
        {
            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 1f);
            play(dir.Sim);
        }

        /// <summary>A picture from a fixed place beside the scene, without moving the game's camera.</summary>
        static Color32[] SideView(Camera cam, RenderTexture rt, Vector3 at, Vector3 from, float height = 1.35f, float aim = .62f, float fov = 46)
        {
            var eye = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            cam.transform.position = at + from + Vector3.up * height; cam.transform.LookAt(at + Vector3.up * aim); cam.fieldOfView = fov;
            ReadScene(cam, rt); // the first picture after a jump is a dark one
            var px = ReadScene(cam, rt);
            (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = eye;
            return px;
        }

        /// <summary>Build 007: knockdowns to the head and the body, the pounce, and a knockout, in the open and with the back to the fence.
        /// The body is drawn where the simulation has it (it fell a metre and a half away from there and slid back to get up), it ends
        /// inside the cage, and it gets up from where it lies. The lab films each one from the side.</summary>
        static void FallsBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            foreach (var (name, body, ko, pounce, fence) in new[]
            {
                ("head", false, false, false, false), ("body", true, false, false, false), ("pounce", false, false, true, false), ("head_fence", false, false, false, true),
                ("ko", false, true, false, false), ("ko_fence", false, true, false, true),
            })
            {
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim; var s = sim.f[1]; var o = sim.f[0];
                Settle(dir, .95f);
                if (fence) { o.pos = new Vector3(2.35f, 0, .2f); s.pos = new Vector3(3.3f, 0, .2f); for (int k = 0; k < 12; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); } }
                var want = ko ? FighterMode.KO : FighterMode.Knockdown;
                FighterCommand hit = body ? new FighterCommand { kick = true } : new FighterCommand { cross = true };
                for (int t = 0; t < 70 && s.mode != want; t++)
                {
                    if (t == 0) { if (ko) s.hp = 1; else if (body) { s.bodyDamage = 80; s.stamina = 4; } else s.daze = 99; }
                    if (body) s.stamina = Mathf.Min(s.stamina, 4);
                    sim.Tick(t == 0 ? hit : default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt);
                }
                if (s.mode != want) { Fail($"falls ({name}): the shot did not put them down ({s.mode})"); continue; }
                var v = dir.DebugView(1); var vo = dir.DebugView(0);
                Transform hips = v?.Bone(HumanBodyBones.Hips), head = v?.Bone(HumanBodyBones.Head);
                if (hips == null || head == null) { Fail("falls: no fighter models"); return; }
                var tiles = new List<Color32[]>();
                Vector3 start = s.pos, mid = (s.pos + o.pos) * .5f + s.Forward * -.5f, from = s.Right * -3.3f;
                if (fence) { from = CombatGeometry.Flat(-mid).normalized * 1.2f + s.Right * -3f; }
                float away = 0, slide = 0, low = 9, outside = -9, overlap = 9, stood = -1, downAt = -1, through = 0, party = -1; Vector3 was = hips.position; bool pounced = false;
                int ticks = ko ? 132 : 252;
                for (int t = 1; t <= ticks; t++)
                {
                    var c = new FighterCommand();
                    if (pounce && t == 78) c.grapple = true;
                    else if (!pounce && !ko && t > 20 && t < 110) c.move = new Vector2(0, 1); // the other one walks up to the body
                    sim.Tick(c, default); dir.DebugProcessEvents();
                    if (o.mode == FighterMode.Attack) through = t / 60f;
                    if (party < 0 && o.mode == FighterMode.Victory) party = t / 60f;
                    if (t % 2 == 1) continue;
                    if (ko) dir.DebugFinish(.05f + t / 60f, 1f / 30); else dir.DebugRender(1f / 30);
                    Vector3 hp = hips.position, hd = head.position;
                    low = Mathf.Min(low, hd.y);
                    if (downAt < 0 && hd.y < (body ? .80f : .45f) * s.Scale) downAt = t / 60f; // a body shot drops them on a knee, folded over it
                    if (t > 12 && s.mode != FighterMode.Takedown && s.mode != FighterMode.Ground) away = Mathf.Max(away, CombatGeometry.Flat(hp - s.pos).magnitude);
                    if (s.mode == FighterMode.GetUp || s.mode == FighterMode.Knockdown && t > 78) slide = Mathf.Max(slide, CombatGeometry.Flat(hp - was).magnitude * 30f);
                    if (hd.y < 1.1f) outside = Mathf.Max(outside, -FightSim.WallDistance(hd, 4.45f));
                    if (!pounced && s.IsDown && t > 70) overlap = Mathf.Min(overlap, CombatGeometry.Flat(o.pos - s.pos).magnitude);
                    if (stood < 0 && downAt > 0 && hd.y > 1.4f * s.Scale) stood = t / 60f;
                    pounced |= s.mode == FighterMode.Takedown || s.mode == FighterMode.Ground;
                    was = hp;
                    if (film && (t == 2 || t % (ko ? 12 : 18) == 0)) tiles.Add(SideView(cam, rt, mid, from));
                    if (!film && name == "head" && t == 96) { ReadScene(cam, rt); Shot(cam, rt, "10i_knockdown"); }
                }
                if (film) WriteTiles("finish_fall_" + name, tiles, rt.width, rt.height, 4);
                float moved = CombatGeometry.Flat(s.pos - start).magnitude;
                string facts = $"moved {moved:0.00} m, drawn up to {away:0.00} m from the simulation, slides {slide:0.00} m/s, head down to {low:0.00} m after {downAt:0.0} s, up after {stood:0.0} s, {-outside:0.00} m inside the fence, other fighter {overlap:0.00} m";
                bool inside = outside < -.06f, inPlace = away < .4f;
                if (pounce) Check(pounced && s.mode == FighterMode.Ground && o.role == GrappleRole.Top && inside, $"falls ({name}): the other fighter goes down to the body ({facts}, {o.mode}/{s.mode})");
                else if (ko)
                {
                    Check(s.mode == FighterMode.KO && head.position.y < .34f && inside && inPlace, $"falls ({name}): knocked out and lying inside the cage ({facts})");
                    Check(through > .1f && party > through + .15f && party < 1.3f, $"falls ({name}): the winning punch follows through before the celebration (punch to {through:0.00} s, arms up from {party:0.00} s)");
                }
                else Check(s.mode == FighterMode.Neutral && stood > 2f && stood < 4f && inside && inPlace && slide < 1.6f && overlap > .75f, $"falls ({name}): down, and up again from the same spot ({facts}, {s.mode})");
            }
        }

        /// <summary>Build 007: a real round break. At the bell the fighters walk to their corners and rest (they stood frozen for six seconds), the
        /// ring girl carries the card for the next round round the far side, and the stats come up when the corners are reached.</summary>
        static void BreakBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var sim = dir.Sim;
            if (sim.config.rounds < 2) { Fail("round break: the fight has only one round"); return; }
            Settle(dir, 1f);
            for (int i = 0; i < 2; i++) { sim.f[i].pos += new Vector3(.9f, 0, 1.1f); }
            Drive(dir, 80, t => t % 24 == 0 ? new FighterCommand { jab = true } : default, t => t % 40 == 9 ? new FighterCommand { cross = true } : default);
            sim.clock = .02f;
            int round = sim.round; float closest = 9, girlNear = 9, girlLens = 9; bool girlSeen = false, cardSeen = false, statsLate = true, statsSeen = false, hidden = false; var strides = new float[2];
            var tiles = new List<Color32[]>(); var gait = new GaitMeter(); var feet = new[] { new GaitMeter(), new GaitMeter() };
            var arrived = new[] { -1f, -1f }; var hand = new Vector3[2]; float restless = 0; int restN = 0;
            float len = dir.Data.rules.breakSeconds;
            var hud = dir.DebugHud; var device = hud.Device; hud.Device = PromptDevice.Touch; int words = 0; float covered = 0; bool buttons = false; string bell = "";
            for (int t = 2; t < (len + 1.5f) * 60 && sim.round == round; t += 2)
            {
                dir.DebugFightFrame(2, 1f / 30);
                if (sim.phase != FightPhase.RoundBreak) continue;
                float into = len - sim.phaseTimer;
                var girl = dir.DebugCardGirl;
                // "END OF ROUND 1" used to lie over her sign, and the touch buttons over her
                buttons |= hud.TouchControlsVisible;
                Rect line = hud.DebugCallout;
                if (line.width > 0 && dir.DebugRoundCard != null)
                {
                    Vector2 low = Vector2.one * 9, high = -low;
                    foreach (var r in dir.DebugRoundCard.GetComponentsInChildren<Renderer>())
                        for (int c = 0; c < 8; c++)
                        {
                            Vector3 p = cam.WorldToViewportPoint(r.bounds.center + Vector3.Scale(r.bounds.extents, new Vector3(c % 2 * 2 - 1, c / 2 % 2 * 2 - 1, c / 4 * 2 - 1)));
                            low = Vector2.Min(low, p); high = Vector2.Max(high, p);
                        }
                    words++; float wide = Mathf.Min(high.x, line.xMax) - Mathf.Max(low.x, line.xMin), tall = Mathf.Min(high.y, line.yMax) - Mathf.Max(low.y, line.yMin);
                    if (wide > 0 && tall > 0) covered = Mathf.Max(covered, tall / (high.y - low.y));
                    bell = $"words at {line.yMin:0.00}-{line.yMax:0.00} of the height, the card at {low.y:0.00}-{high.y:0.00}";
                    if (words == 13) { ReadScene(cam, rt); Shot(cam, rt, "10f_round_bell"); } // the broadcast wipe has gone by then
                }
                for (int i = 0; i < 2; i++)
                {
                    var v = dir.DebugView(i); var h = v.Bone(HumanBodyBones.Hips); if (h == null) { Fail("round break: no fighter models"); return; }
                    float speed = CombatGeometry.Flat(sim.f[i].vel).magnitude;
                    bool there = CombatGeometry.Flat(sim.f[i].pos - FightSim.CornerSpot(i)).magnitude < .3f;
                    if (there && arrived[i] < 0) arrived[i] = into;
                    strides[i] = speed > .9f ? strides[i] + 1f / 30 : 0;
                    if (strides[i] > .3f) feet[i].Add(v.Bone, v.root, 1f / 30); // once they are under way
                    var hd = v.Bone(HumanBodyBones.LeftHand).position;
                    if (there && speed < .05f && hand[i] != Vector3.zero) { restless += (hd - hand[i]).magnitude * 30f; restN++; }
                    hand[i] = hd;
                    if (girl != null && girl.Valid) girlNear = Mathf.Min(girlNear, CombatGeometry.Flat(girl.instance.transform.position - h.position).magnitude);
                }
                closest = Mathf.Min(closest, CombatGeometry.Flat(sim.f[0].pos - sim.f[1].pos).magnitude);
                if (girl != null && girl.Valid)
                {
                    if (!girlSeen) hidden = dir.DebugHud.WipeCovers;
                    girlSeen = true; cardSeen |= dir.DebugRoundCard != null;
                    gait.Add(girl.animator.GetBoneTransform, girl.instance.transform, 1f / 30);
                    girlLens = Mathf.Min(girlLens, (girl.instance.transform.position + Vector3.up * 1.2f - cam.transform.position).magnitude);
                }
                bool panel = dir.DebugHud.CurrentScreen == "break";
                statsSeen |= panel; if (panel && into < 1.9f) statsLate = false;
                int frame = Mathf.RoundToInt(into * 30f);
                if (!film && frame == 54) { ReadScene(cam, rt); Shot(cam, rt, "10c_ring_card_girl"); }
                if (!film && frame == 120) { ReadScene(cam, rt); Shot(cam, rt, "10e_round_break_stats"); }
                if (film && (frame == 2 || frame % 15 == 0))
                {
                    tiles.Add(SideView(cam, rt, Vector3.zero, new Vector3(0, 0, cam.transform.position.z > 0 ? 6.6f : -6.6f), 2.6f, .75f, 50));
                    if (frame % 45 == 0) { ReadScene(cam, rt); Shot(cam, rt, $"finish_break_{frame / 30f:0.0}s"); }
                    if (frame == 54 || frame == 60) { var c = dir.DebugCardGirl; if (c != null && c.Valid) tiles.Add(SideView(cam, rt, c.instance.transform.position, c.instance.transform.forward * 2.2f + Vector3.right * .8f, 1.5f, 1.15f, 40)); }
                }
            }
            hud.Device = device;
            if (film) WriteTiles("finish_break_film", tiles, rt.width, rt.height, 4);
            Check(covered == 0 && !buttons, $"round break: nothing lies over the ring girl's card ({words} pictures with the bell's words and the card together, {covered:0%} of it covered; {bell}; touch buttons {(buttons ? "in the way" : "away")})");
            Check(sim.round == round + 1 && arrived[0] > 0 && arrived[1] > 0 && Mathf.Max(arrived[0], arrived[1]) < len - .6f && closest > .45f,
                $"round break: both fighters walk back to their corners (there after {arrived[0]:0.0} and {arrived[1]:0.0} s of {len:0}, never closer than {closest:0.00} m)");
            Check(feet[0].Slide < .45f * feet[0].Pace && feet[1].Slide < .45f * feet[1].Pace && feet[0].Steps + feet[1].Steps >= 3, $"round break: their feet step instead of sliding ({feet[0]}; {feet[1]})");
            Check(restN > 10 && restless / restN > .002f, $"round break: they breathe in the corner instead of standing frozen (hands move {(restN > 0 ? restless / restN : 0):0.000} m/s)");
            Check(girlSeen && cardSeen && girlNear > .55f && girlLens > 1.2f, $"round break: the ring girl carries the card for the next round and stays clear of everybody ({girlNear:0.00} m from a fighter, {girlLens:0.0} m from the camera)");
            Check(hidden, "round break: the ring girl comes on while the broadcast wipe hides the picture");
            Check(gait.Walks, "round break: the ring card girl's feet step and grip the canvas (" + gait + ")");
            Check(statsSeen && statsLate, "round break: the stats come up after the walk to the corners");
        }

        // ------------------------------------------------------------ the reel
        /// <summary>One scene of the film: a stretch of the CPU against CPU fight with this seed (end = the tick it is over, 0 = not a knockout).</summary>
        sealed class ReelScene { public int a, b, seed, from, to, end; public float score, hp; public string note = ""; }

        static float Interest(FightEventType e)
        {
            switch (e)
            {
                case FightEventType.Hit: return 1f;
                case FightEventType.Counter: case FightEventType.Parry: return 2.5f;
                case FightEventType.Evaded: case FightEventType.Checked: case FightEventType.PowerShot: return 1.5f;
                case FightEventType.Knockdown: case FightEventType.TakedownLanded: return 3f;
                case FightEventType.Blocked: return .4f;
                default: return 0f;
            }
        }

        /// <summary>The stretch of a fight with the most going on, on the feet (0), in the clinch (1) or on the ground (2).</summary>
        static (int from, float score) Busiest(List<float> score, List<int> where, int want, int length, int last)
        {
            float sum = 0; int inside = 0; var best = (from: -1, score: 0f);
            for (int t = 0; t < Mathf.Min(score.Count, last); t++)
            {
                sum += score[t]; if (where[t] == want) inside++;
                if (t >= length) { sum -= score[t - length]; if (where[t - length] == want) inside--; }
                if (t >= length - 1 && inside >= length * .85f && sum > best.score + 1e-3f) best = (t - length + 1, sum);
            }
            return best;
        }

        /// <summary>Plays CPU against CPU fights without drawing them and finds the best stretch on the feet (0), in the clinch (1) or on the
        /// ground (2), or the best exchange that ends in a knockout on the feet (3).</summary>
        static ReelScene ScoutScene(CombatData data, FightConfig like, int kind, int fa, int fb, int length, float seconds)
        {
            var best = new ReelScene(); var lap = System.Diagnostics.Stopwatch.StartNew(); int tried = 0;
            var score = new List<float>(); var where = new List<int>(); var hp = new List<float>();
            for (int seed = 1; seed < 5000 && lap.Elapsed.TotalSeconds < seconds; seed++)
            {
                var sim = new FightSim(data, new FightConfig { fighterA = data.fighters[fa].id, fighterB = data.fighters[fb].id, rounds = like.rounds, roundSeconds = like.roundSeconds, difficulty = like.difficulty, seed = seed });
                sim.phase = FightPhase.Fighting; tried++;
                var a = new CpuBrain(0, Difficulty.Hard, seed + 1); var b = new CpuBrain(1, Difficulty.Hard, seed + 2);
                score.Clear(); where.Clear(); hp.Clear();
                bool onFeet = false;
                int bell = 0; // a knockout may come in any round, the other scenes from the first
                for (int t = 0; kind == 3 ? sim.phase != FightPhase.Over && t < 60 * 600 : t < 60 * 85 && sim.phase == FightPhase.Fighting; t++)
                {
                    if (sim.phase != FightPhase.Fighting) bell = t;
                    sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                    a.PostTick(sim); b.PostTick(sim);
                    float s = 0; foreach (var e in sim.events) s += Interest(e.type);
                    sim.events.Clear();
                    onFeet = sim.ground == null && sim.clinch == null;
                    score.Add(s); where.Add(sim.ground != null ? 2 : sim.clinch != null ? 1 : 0); hp.Add(sim.f[0].hp + sim.f[1].hp);
                }
                (int from, float score) pick;
                if (kind == 3)
                {
                    if (sim.phase != FightPhase.Over || sim.result.method != FightMethod.KO || sim.f[1 - sim.result.winner].offMat != GrappleRole.None || score.Count < bell + length + 60) continue;
                    pick = (score.Count - length, 0); bool feet = true;
                    for (int t = pick.from; t < score.Count; t++) { pick.score += score[t]; feet &= where[t] == 0 || t < score.Count - 90; }
                    if (!feet) continue;
                }
                else pick = Busiest(score, where, kind, length, score.Count - 60);
                if (pick.from < 0 || pick.score <= best.score) continue;
                best = new ReelScene { a = fa, b = fb, seed = seed, from = pick.from, to = pick.from + length, end = kind == 3 ? score.Count : 0, score = pick.score, hp = hp[Mathf.Min(hp.Count - 1, pick.from + length - 1)] };
            }
            best.note = $"{new[] { "on the feet", "clinch", "ground", "knockout" }[kind]}: {data.fighters[fa].name} and {data.fighters[fb].name}, seed {best.seed}, {best.from / 60f:0} s in, score {best.score:0.0} ({tried} fights)";
            return best;
        }

        /// <summary>"-labMoves reel": the frames of a short film (reel_a and reel_b, 30 a second): both walkouts, the tale of the tape and the
        /// create screen; then the best moments of a few CPU against CPU fights, and a knockout with its replay. "reel_a" or "reel_b" makes
        /// one half. Put them together with: ffmpeg -framerate 30 -i reel_a/%04d.jpg -pix_fmt yuv420p a.mp4</summary>
        static void ReelLab(OctagonFightDirector dir, Camera cam, bool first, bool second)
        {
            const int FW = 1280, FH = 590;
            const float F = 1f / 30;
            var h = dir.DebugHud; var data = dir.Data;
            int ben = Array.FindIndex(data.fighters, f => f.id == "ben"); if (ben < 0) ben = 1;
            var rt = new RenderTexture(FW, FH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(FW, FH, TextureFormat.RGB24, false);
            string folder = ""; int frame = 0; Color32[] uiB = null, uiW = null;
            void Begin(string name)
            {
                folder = Path.Combine(OutDir, name); frame = 0; uiB = null;
                Directory.CreateDirectory(folder); // emptied, not deleted: a folder somebody is looking at would vanish a moment later
                foreach (string old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
            }
            void Take()
            {
                var px = ReadScene(cam, rt);
                if (uiB == null || frame % 2 == 0) ReadHud(cam, rt, out uiB, out uiW); // the HUD changes slowly: every other frame will do
                if (uiB != null) Overlay(px, uiB, uiW);
                tex.SetPixels32(px); tex.Apply(false);
                File.WriteAllBytes(Path.Combine(folder, $"{frame++:0000}.jpg"), tex.EncodeToJPG(93));
            }
            try
            {
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render(); hudRef = h;
                h.ShowTouchControls = false; dir.DebugDevice(PromptDevice.Touch);
                var lap = System.Diagnostics.Stopwatch.StartNew();
                if (first)
                {
                    Begin("reel_a");
                    dir.DebugFrontEnd("main", 0, ben, true);
                    dir.DebugStartFight(0, 0, ben, true); dir.DebugAttachHud();
                    if (dir.DebugWalkPart >= 0)
                    {
                        OneCrowd(dir, true);
                        void Walk(int part, float from, float to) { for (float t = from; t < to; t += F) { dir.DebugRampWalkout(part, t, F); Take(); } }
                        dir.DebugRampWalkout(0, .3f, F); ReadScene(cam, rt); // the first picture after a jump is a dark one
                        Walk(0, .35f, 1.9f); Walk(0, 2.15f, 4.1f);
                        Walk(1, .35f, 1.7f); Walk(1, 2.15f, 3.9f);
                        Walk(2, .1f, 2.7f);
                    }
                    CareerEngine.SavePathOverride = CareerTestSave;
                    CareerEngine.DeleteSave();
                    dir.DebugFrontEnd("main", 0, 1); dir.DebugAttachHud(); dir.DebugCareerOpen();
                    dir.DebugCreateBody(0); dir.DebugCreateLook(1, 0, 0, 3, 1);
                    int Row(string id) { for (int i = 0; i < dir.DebugCareerIds.Count; i++) if (dir.DebugCareerIds[i] == id) return i; return 0; }
                    void Try(string row, int steps) { dir.DebugCareerFocus(Row(row)); for (int k = 0; k < steps * 14; k++) { if (k > 0 && k % 14 == 0) dir.DebugCareerAdjust(1); dir.DebugRender(F); if (k > 3) Take(); } }
                    for (int k = 0; k < 40; k++) dir.DebugRender(F);
                    ReadScene(cam, rt);
                    Try("hair", 6); Try("haircolor", 3); Try("shorts", 5);
                    Pass($"reel: {frame} frames of the walkouts and the create screen in {lap.Elapsed.TotalSeconds:0} s");
                }
                if (second)
                {
                    lap.Restart();
                    int Who(string id, int or) { int i = Array.FindIndex(data.fighters, f => f.id == id); return i < 0 ? or : i; }
                    dir.DebugStartFight(0, 0, ben);
                    var like = dir.Sim.config;
                    var scenes = new[]
                    {
                        ScoutScene(data, like, 0, 0, ben, 330, 5), ScoutScene(data, like, 1, Who("tp", 2), Who("joseph", 3), 180, 5),
                        ScoutScene(data, like, 2, Who("justus", 4), Who("shane", 5), 300, 5), ScoutScene(data, like, 3, 0, Who("blake", 6), 210, 5),
                    };
                    Begin("reel_b");
                    foreach (var scene in scenes)
                    {
                        Info("reel: " + scene.note);
                        if (scene.seed == 0) { Fail("reel: no scene found: " + scene.note); continue; }
                        dir.DebugSeed = scene.seed;
                        dir.DebugFrontEnd("main", scene.a, scene.b, true); dir.DebugStartFight(0, scene.a, scene.b); dir.DebugAttachHud(); h.ShowScreen("fight");
                        dir.DebugSeed = 0;
                        var sim = dir.Sim;
                        var a = new CpuBrain(0, Difficulty.Hard, scene.seed + 1); var b = new CpuBrain(1, Difficulty.Hard, scene.seed + 2);
                        bool was = false;
                        for (int tick = 0; tick < scene.to && sim.phase != FightPhase.Over;)
                        {
                            for (int k = 0; k < 2 && sim.phase != FightPhase.Over; k++)
                            {
                                sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                                a.PostTick(sim); b.PostTick(sim);
                                dir.DebugProcessEvents(); tick++;
                            }
                            if (tick < scene.from - 120) { h.ClearCallouts(); continue; } // two seconds of run-up for the animation and the camera
                            dir.DebugRender(F);
                            bool on = tick >= scene.from;
                            if (on && !was) ReadScene(cam, rt);
                            if (on) Take();
                            was = on;
                        }
                        Check(Mathf.Abs(sim.f[0].hp + sim.f[1].hp - scene.hp) < .01f && sim.phase == FightPhase.Over == scene.end > 0, $"reel: the filmed fight is the one that was picked ({scene.note})");
                        if (sim.phase != FightPhase.Over) continue;
                        while (dir.DebugPostFight(F)) Take();
                        for (int k = 0; k < 400 && dir.DebugStepReplay(F); k++) Take();
                    }
                    Pass($"reel: {frame} frames of the fights, the finish and the replay in {lap.Elapsed.TotalSeconds:0} s");
                }
            }
            catch (Exception e) { Fail("reel: " + e); }
            finally
            {
                if (CareerEngine.SavePathOverride != null) { CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null; }
                dir.DebugDevice(PromptDevice.Keyboard); hudRef = null;
                cam.targetTexture = null; rt.Release();
                UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>"-labMoves poses": full-body pictures of the roster fighters without a photo from the owner (their own model in the
        /// fight stance, cut out). They go to pose_&lt;key&gt;.png in the CI folder; copy them to Resources/Octagon/UI/Poses.</summary>
        static void PosePictures(OctagonFightDirector dir)
        {
            // the create-a-fighter bodies only: the roster's pictures are the owner's photos (Build 008: Clepto's too). Build 014 renders
            // them again with the gloves of Build 010 (the Build 007 pictures still had the old blocky boxing gloves)
            foreach (var id in new[] { "sparring_mt", "sparring_wr", "sparring_ath", "sparring_mid", "sparring_fem" })
            {
                int i = Array.FindIndex(dir.Data.fighters, f => f.id == id);
                if (i < 0) { Fail("pose pictures: no fighter " + id); continue; }
                var d = dir.Data.fighters[i];
                dir.DebugStartFight(0, i, i == 0 ? 1 : 0);
                Settle(dir, 1f);
                var picture = dir.DebugPosePicture(0);
                string key = d.portrait;
                if (picture == null) { Fail("pose pictures: " + key); continue; }
                File.WriteAllBytes(Path.Combine(OutDir, "pose_" + key + ".png"), picture.EncodeToPNG());
                var (body, edge) = CutOut(picture);
                UnityEngine.Object.DestroyImmediate(picture);
                Check(body && edge, $"pose picture: {key} (solid body: {body}, nothing cut off: {edge})");
            }
        }

        /// <summary>A fighter's cut-out picture: the body in the middle is solid, and no edge of the frame cuts it.</summary>
        static (bool solid, bool whole) CutOut(Texture2D t)
        {
            var px = t.GetPixels32(); int w = t.width, h = t.height, hits = 0, full = 0;
            bool whole = true;
            for (int y = 0; y < h; y++)
            {
                if (px[y * w].a > 8 || px[y * w + w - 1].a > 8) whole = false;
                for (int x = w * 2 / 5; x < w * 3 / 5 && y > h * 45 / 100 && y < h * 75 / 100; x++) { hits++; if (px[y * w + x].a > 250) full++; }
            }
            for (int x = 0; x < w; x++) if (px[x].a > 8 || px[(h - 1) * w + x].a > 8) whole = false;
            return (full > hits * 9 / 10, whole);
        }

        /// <summary>How high over the mat a part of a body is at its lowest (the lowest hundredth: a stray vertex doesn't count).</summary>
        static float Low(Dictionary<string, List<Vector3>> skin, string part) =>
            skin.TryGetValue(part, out var l) && l.Count > 0 ? l.Select(v => v.y).OrderBy(y => y).ElementAt(l.Count / 100) : 9f;

        /// <summary>The skin of one fighter in the world, by the part of the body it belongs to (names as in SkinParts).</summary>
        static Dictionary<string, List<Vector3>> Skin(FighterView v)
        {
            var part = new Dictionary<Transform, string>();
            foreach (var (bone, name) in SkinParts) { var t = v.Bone(bone); if (t != null && !part.ContainsKey(t)) part[t] = name; }
            string Of(Transform t) { for (; t != null; t = t.parent) if (part.TryGetValue(t, out var n)) return n; return ""; }
            var all = new Dictionary<string, List<Vector3>>();
            var top = v.Bone(HumanBodyBones.Hips);
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null || !smr.bones.Any(b => b != null && (b == top || b.IsChildOf(top)))) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var verts = mesh.vertices; var weights = smr.sharedMesh.boneWeights; var m = smr.transform.localToWorldMatrix;
                var names = smr.bones.Select(b => b == null ? "" : Of(b)).ToArray();
                for (int i = 0; i < verts.Length && i < weights.Length; i++)
                {
                    string n = names[weights[i].boneIndex0];
                    if (!all.TryGetValue(n, out var l)) all[n] = l = new List<Vector3>();
                    l.Add(m.MultiplyPoint3x4(verts[i]));
                }
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            return all;
        }

        /// <summary>Build 007: a knee from the clinch lands on the belly, for every pair of bodies. Measured on the skin: how far the front of the kneecap is
        /// sunk into the belly, and how much of the body is still behind it. (The old check took the distance to the spine, so a knee that came out of the
        /// held fighter's back passed.) The lab films some pairs from both sides.</summary>
        static void KneeBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            int n = dir.Data.fighters.Length;
            float sunk = -9, gap = -9, left = 9, up = 9; string sunkWho = "", gapWho = "", leftWho = "", upWho = "";
            var pairs = new List<(int, int)>();
            for (int i = 0; i < n; i++) { pairs.Add((i, (i + 1) % n)); if (film) pairs.Add((i, (i + 5) % n)); }
            var filmed = new[] { ("clepto", "tp"), ("tp", "clepto"), ("sparring_fem", "sparring_wr"), ("sparring_wr", "sparring_fem") };
            foreach (var (a, b) in filmed) { var pair = (Array.FindIndex(dir.Data.fighters, f => f.id == a), Array.FindIndex(dir.Data.fighters, f => f.id == b)); pairs.Remove(pair); pairs.Insert(0, pair); }
            for (int p = 0; p < pairs.Count; p++)
            {
                var (a, b) = pairs[p];
                string who = dir.Data.fighters[a].id + " on " + dir.Data.fighters[b].id;
                dir.DebugStartFight(0, a, b); Settle(dir, .8f);
                var sim = dir.Sim; sim.DebugStartClinch(0);
                Drive(dir, 50, t => default, t => default);
                var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                if (sim.clinch == null || v0?.rig == null || v1?.rig == null) { Fail($"clinch knee: {who} is not in the clinch"); continue; }
                sim.f[0].stamina = sim.f[1].stamina = sim.f[1].hp = 100; sim.f[1].daze = 0;
                bool show = film && p < filmed.Length;
                var tiles = new List<Color32[]>();
                float worst = -9, behind = 9, high = 0; int hit = -1;
                for (int t = 0; t < 40; t++)
                {
                    sim.Tick(t == 0 ? new FighterCommand { kick = true } : default, default);
                    if (hit < 0 && sim.events.Any(e => e.type == FightEventType.Hit)) hit = t;
                    dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt);
                    if (sim.clinch == null) { Fail($"clinch knee: {who}: the clinch broke at tick {t}"); break; }
                    Vector3 axis = CombatGeometry.Flat(sim.f[1].pos - sim.f[0].pos).normalized, side = CombatGeometry.RightOf(axis);
                    if (hit >= 0 && (t == hit || t == hit + 2 || t == hit + 5))
                    {
                        Transform kl = v0.Bone(HumanBodyBones.LeftLowerLeg), kr = v0.Bone(HumanBodyBones.RightLowerLeg), knee = kl.position.y > kr.position.y ? kl : kr;
                        Vector3 hips = v1.Bone(HumanBodyBones.Hips).position, spine = v1.Bone(HumanBodyBones.Neck).position - hips;
                        Vector3 into = Vector3.Cross(side, spine).normalized; if (Vector3.Dot(into, axis) < 0) into = -into; // from the belly to the back
                        float cap = -9, belly = 9, back = -9, line = Vector3.Dot(hips - knee.position, into), along = Vector3.Dot(knee.position - hips, spine) / spine.sqrMagnitude;
                        var leg = Skin(v0); var body = Skin(v1);
                        foreach (string part in new[] { "thighs", "shins" })
                            if (leg.TryGetValue(part, out var l)) foreach (var at in l) if ((at - knee.position).sqrMagnitude < .0196f) cap = Mathf.Max(cap, Vector3.Dot(at - knee.position, into));
                        foreach (string part in new[] { "hips", "back" })
                            if (body.TryGetValue(part, out var l)) foreach (var at in l)
                            {
                                Vector3 d = at - knee.position; float deep = Vector3.Dot(d, into);
                                if ((d - into * deep).sqrMagnitude > .0036f) continue;
                                belly = Mathf.Min(belly, deep); back = Mathf.Max(back, deep);
                            }
                        high = Mathf.Max(high, knee.position.y / Mathf.Min(sim.f[0].Scale, sim.f[1].Scale)); // a short fighter can't be lifted to a tall one's hips
                        if (back > -9) { worst = Mathf.Max(worst, cap - belly); behind = Mathf.Min(behind, back - cap); }
                        if (film) Info($"knee: {who} +{t - hit}: {(cap - belly) * 100:0.0} cm in the belly, {(back - cap) * 100:0.0} cm of body behind it; kneecap {cap / sim.f[0].Scale:0.000}, belly {(line - belly) / sim.f[1].Scale:0.000} ({dir.Data.fighters[b].model}) at {along:0.00} of the spine, knee {knee.position.y:0.00} m up; feet {Low(leg, "feet") * 100:0.0} / {Low(body, "feet") * 100:0.0} cm over the mat");
                    }
                    if (show && (t < 24 ? t % 3 == 0 : t % 4 == 0))
                    {
                        var eye = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                        Vector3 focus = (sim.f[0].pos + sim.f[1].pos) * .5f + Vector3.up * 1.0f;
                        float s = p == 0 || p == n ? 1f : -1f;
                        cam.fieldOfView = 36; cam.transform.position = focus + side * (2.7f * s) + Vector3.up * .25f; cam.transform.LookAt(focus);
                        if (tiles.Count == 0) ReadScene(cam, rt);
                        tiles.Add(ReadScene(cam, rt));
                        (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = eye;
                    }
                }
                if (show) WriteTiles($"knee_{dir.Data.fighters[a].id}_{dir.Data.fighters[b].id}", tiles, rt.width, rt.height, 4);
                if (hit < 0 || worst < -8) { Fail($"clinch knee: {who}: it did not land"); continue; }
                if (worst > sunk) { sunk = worst; sunkWho = who; }
                if (-worst > gap) { gap = -worst; gapWho = who; }
                if (behind < left) { left = behind; leftWho = who; }
                if (high < up) { up = high; upWho = who; }
            }
            Check(left > .08f && sunk < .09f, $"clinch knee: it never goes through anybody (at most {sunk * 100:0.0} cm into the belly, {sunkWho}; at least {left * 100:0.0} cm of body behind it, {leftWho})");
            Check(gap < .03f, $"clinch knee: the kneecap reaches the belly of every fighter (at worst {gap * 100:0.0} cm short, {gapWho})");
            Check(up > .80f, $"clinch knee: the knee comes up to the hips (at least {up:0.00} m at scale 1, {upWho})");
        }

        /// <summary>A body as a solid: is a point inside it, and how far is it to the nearest skin then? (It counts the surfaces along one line, so shorts over
        /// skin don't confuse it.) Without the arms, a point whose nearest skin is an arm's counts as outside.</summary>
        sealed class Solid
        {
            const float Cell = .02f;
            readonly Vector3 dir, u, v;
            readonly List<(Vector3 a, Vector3 b, Vector3 c)> tris = new List<(Vector3, Vector3, Vector3)>();
            readonly Dictionary<(int, int), List<int>> cells = new Dictionary<(int, int), List<int>>();
            readonly List<(float at, int turn)> hits = new List<(float, int)>();
            public readonly List<Vector3> Points = new List<Vector3>();
            readonly List<(Vector3 at, Vector3 outward, bool arm, Transform bone)> skin = new List<(Vector3, Vector3, bool, Transform)>();
            public string Where = ""; // the bone under the skin nearest to the last point that was inside
            const float Room = .04f;
            readonly Dictionary<(int, int, int), List<int>> rooms = new Dictionary<(int, int, int), List<int>>();

            public Solid(FighterView who, Vector3 along, bool arms)
            {
                dir = along.normalized; u = Vector3.Cross(Vector3.up, dir).normalized; v = Vector3.Cross(dir, u);
                Transform armL = who.Bone(HumanBodyBones.LeftUpperArm), armR = who.Bone(HumanBodyBones.RightUpperArm);
                foreach (var (verts, index, weights, bones) in Baked(who))
                {
                    var off = bones.Select(b => !arms && b != null && (b == armL || b == armR || b.IsChildOf(armL) || b.IsChildOf(armR))).ToArray();
                    bool Arm(int vert) => !arms && vert < weights.Length && off[weights[vert].boneIndex0];
                    var normals = new Vector3[verts.Length];
                    for (int i = 0; i + 2 < index.Length; i += 3)
                    {
                        Vector3 n = Vector3.Cross(verts[index[i + 1]] - verts[index[i]], verts[index[i + 2]] - verts[index[i]]);
                        normals[index[i]] += n; normals[index[i + 1]] += n; normals[index[i + 2]] += n;
                    }
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var room = InRoom(verts[i]); bool arm = Arm(i);
                        if (!rooms.TryGetValue(room, out var l)) rooms[room] = l = new List<int>();
                        l.Add(skin.Count); skin.Add((verts[i], normals[i], arm, i < weights.Length ? bones[weights[i].boneIndex0] : null));
                        if (!arm) Points.Add(verts[i]);
                    }
                    for (int i = 0; i + 2 < index.Length; i += 3)
                    {
                        Vector3 a = Local(verts[index[i]]), b = Local(verts[index[i + 1]]), c = Local(verts[index[i + 2]]);
                        int n = tris.Count; tris.Add((a, b, c));
                        int x0 = Grid(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Grid(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                        int y0 = Grid(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Grid(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                        for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++) { if (!cells.TryGetValue((x, y), out var l)) cells[(x, y)] = l = new List<int>(); l.Add(n); }
                    }
                }
            }
            static int Grid(float x) => Mathf.FloorToInt(x / Cell);
            Vector3 Local(Vector3 p) => new Vector3(Vector3.Dot(p, u), Vector3.Dot(p, v), Vector3.Dot(p, dir));

            static (int, int, int) InRoom(Vector3 p) => (Mathf.FloorToInt(p.x / Room), Mathf.FloorToInt(p.y / Room), Mathf.FloorToInt(p.z / Room));

            /// <summary>How far under the skin the point is; 0: it is outside.</summary>
            public float Deep(Vector3 world)
            {
                if (Back(world) <= 0) return 0;
                var (x0, y0, z0) = InRoom(world); float best = 99; int at = -1;
                for (int r = 0; r <= 5 && best > (r - 1) * Room; r++)
                    for (int x = -r; x <= r; x++)
                    for (int y = -r; y <= r; y++)
                    for (int z = -r; z <= r; z++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Max(Mathf.Abs(y), Mathf.Abs(z))) != r || !rooms.TryGetValue((x0 + x, y0 + y, z0 + z), out var l)) continue;
                        foreach (int n in l) { float d = (skin[n].at - world).magnitude; if (d < best) { best = d; at = n; } }
                    }
                if (at >= 0 && skin[at].bone != null) Where = skin[at].bone.name;
                return at < 0 ? 5 * Room : skin[at].arm || Vector3.Dot(world - skin[at].at, skin[at].outward) >= 0 ? 0 : best;
            }

            /// <summary>How far the point has to go back against the direction to be outside; 0: it is outside.</summary>
            float Back(Vector3 world)
            {
                var p = Local(world);
                if (!cells.TryGetValue((Grid(p.x), Grid(p.y)), out var l)) return 0;
                hits.Clear(); int inside = 0;
                foreach (int n in l)
                {
                    var (a, b, c) = tris[n];
                    float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                    if (Mathf.Abs(area) < 1e-10f) continue;
                    float w1 = ((p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y)) / area, w2 = ((b.x - a.x) * (p.y - a.y) - (p.x - a.x) * (b.y - a.y)) / area;
                    if (w1 < 0 || w2 < 0 || w1 + w2 > 1) continue;
                    float z = a.z + (b.z - a.z) * w1 + (c.z - a.z) * w2;
                    int turn = area > 0 ? 1 : -1;
                    if (z >= p.z) inside += turn; else hits.Add((p.z - z, turn));
                }
                inside = Mathf.Abs(inside);
                if (inside == 0) return 0;
                hits.Sort((x, y) => x.at.CompareTo(y.at));
                // the way back: every surface on it is either the end of a body or the start of the next one
                int sign = 0; foreach (var h in hits) sign += h.turn;
                sign = sign > 0 ? 1 : -1;
                foreach (var h in hits) { inside -= h.turn * sign; if (inside <= 0) return h.at; }
                return hits.Count > 0 ? hits[hits.Count - 1].at : 0;
            }
        }

        /// <summary>The meshes of one fighter as they are drawn now, in the world.</summary>
        static IEnumerable<(Vector3[] verts, int[] index, BoneWeight[] weights, Transform[] bones)> Baked(FighterView who)
        {
            var top = who.Bone(HumanBodyBones.Hips);
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null || !smr.bones.Any(b => b != null && (b == top || b.IsChildOf(top)))) continue;
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                var verts = mesh.vertices; var index = mesh.triangles; var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++) verts[i] = m.MultiplyPoint3x4(verts[i]);
                UnityEngine.Object.DestroyImmediate(mesh);
                yield return (verts, index, smr.sharedMesh.boneWeights, smr.bones);
            }
        }

        /// <summary>The skin that hangs on one bone and everything under it.</summary>
        static List<Vector3> SkinUnder(FighterView who, HumanBodyBones bone)
        {
            var root = who.Bone(bone); var all = new List<Vector3>();
            foreach (var (verts, _, weights, bones) in Baked(who))
            {
                var mine = bones.Select(b => b != null && (b == root || b.IsChildOf(root))).ToArray();
                for (int i = 0; i < verts.Length && i < weights.Length; i++) if (mine[weights[i].boneIndex0] && weights[i].weight0 > .6f) all.Add(verts[i]);
            }
            return all;
        }

        static readonly (string id, FighterCommand cmd, FighterCommand defend, string name)[] Kicks =
        {
            ("low_kick", new FighterCommand { lowKick = true }, default, "low kick"),
            ("body_kick", new FighterCommand { kick = true }, default, "body kick"),
            ("head_kick", new FighterCommand { kick = true, level = true }, default, "head kick"),
            ("low_kick_checked", new FighterCommand { lowKick = true }, new FighterCommand { block = true, lowKick = true }, "checked low kick"),
            ("body_kick_blocked", new FighterCommand { kick = true }, new FighterCommand { block = true, level = true }, "blocked body kick"),
            ("head_kick_blocked", new FighterCommand { kick = true, level = true }, new FighterCommand { block = true }, "blocked head kick"),
        };

        /// <summary>Build 007: a kick lands on the body and stops there. Measured on the skin of both fighters, for every body that kicks and every body that is
        /// kicked: how far the shin and the foot would have to go back the way they came to be out of the other one, and how far they are from the skin when the
        /// kick lands. The lab films some of them from the fight camera's side and from above.</summary>
        static void KickBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            int n = dir.Data.fighters.Length;
            int Who(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
            var pairs = new List<(int a, int b)>();
            for (int i = 0; i < n; i++) pairs.Add((i, (i + 1) % n));
            var filmed = new[] { (Who("clepto"), Who("tp")), (Who("tp"), Who("clepto")), (Who("sparring_fem"), Who("sparring_wr")), (Who("sparring_wr"), Who("sparring_fem")), (Who("tp"), Who("sparring_mt")) };
            foreach (var p in filmed) { pairs.Remove(p); pairs.Insert(0, p); }
            for (int k = 0; k < Kicks.Length; k++)
            {
                var kick = Kicks[k]; bool open = k < 3;
                var filter = LabFilter(); // "kicks_low" or "kicks_head" film only those
                if (KickOnly015 != null) { if (kick.id != KickOnly015) continue; } // Build 015: takes015 films one kick, once per take
                else if (film && filter != null && !filter.Contains("kicks") && !filter.Contains("kicks_" + kick.id.Split('_')[0])) continue;
                float sunk = -1, gap = -1; string sunkWho = "", gapWho = ""; int landed = 0, thrown = 0;
                for (int p = 0; p < pairs.Count; p++)
                {
                    var (a, b) = pairs[p];
                    bool show = film && p < filmed.Length;
                    if (!open && p >= filmed.Length) continue;
                    string who = dir.Data.fighters[a].id + " on " + dir.Data.fighters[b].id;
                    dir.DebugStartFight(0, a, b); Settle(dir, k == 0 || k == 3 ? 1.15f : 1.1f);
                    var sim = dir.Sim; var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                    if (v0?.rig == null || v1?.rig == null) continue;
                    Drive(dir, 20, t => default, t => kick.defend);
                    var tiles = new List<Color32[]>(); var above = new List<Color32[]>();
                    float worst = 0, near = 9; int hit = -1, worstAt = 0, inside = 0; float worstY = 0; string worstOn = ""; var line = new System.Text.StringBuilder();
                    thrown++;
                    for (int t = 0; t < 60; t++)
                    {
                        sim.Tick(t == 0 ? kick.cmd : default, kick.defend);
                        if (hit < 0 && sim.events.Any(e => e.type == FightEventType.Hit || e.type == FightEventType.Blocked || e.type == FightEventType.Checked)) hit = t;
                        dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt);
                        var s = sim.f[0]; bool live = s.mode == FighterMode.Attack && s.move != null;
                        if (live && t % 2 == 0 && s.moveTime > s.Startup * .4f || t == hit)
                        {
                            float side = CombatGeometry.LimbSide(s, Limb.RearLeg);
                            Vector3 axis = CombatGeometry.Flat(sim.f[1].pos - s.pos).normalized, outward = CombatGeometry.RightOf(axis) * side;
                            var solid = new Solid(v1, -outward, !open); // a kick that lands has found its way past the arms, a blocked one ends on them
                            var leg = SkinUnder(v0, side < 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                            float deep = 0, at = 0; string on = ""; Vector3 worstPoint = default;
                            Vector3 knee = v0.Bone(side < 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position, ankle = v0.Bone(side < 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                            for (int i = 0; i < leg.Count; i += 3)
                            {
                                float d = solid.Deep(leg[i]); if (d <= deep) continue;
                                deep = d; at = leg[i].y;
                                on = $"{Vector3.Dot(leg[i] - knee, (ankle - knee).normalized) / (ankle - knee).magnitude * 100:0}% down the shin in {solid.Where}";
                                worstPoint = leg[i];
                            }
                            if (film && deep > worst) // which of the two models in the rig is wrong there: the one of the body or the one of the leg
                            {
                                v1.rig.Model();
                                on += $"; by the rig's model of the body {-v1.rig.SticksOut(worstPoint) * 100:0} cm in, and {v0.rig.LegSticksOut(worstPoint) * 100:0} cm outside its model of the leg";
                            }
                            if (deep > .03f) inside++;
                            if (deep > worst) { worst = deep; worstAt = t; worstY = at; worstOn = on; }
                            if (hit >= 0 && t <= hit + 2)
                            {
                                float least = deep > 0 ? 0 : 9;
                                if (least > 0) for (int i = 0; i < leg.Count; i += 6) for (int j = 0; j < solid.Points.Count; j += 4) least = Mathf.Min(least, (leg[i] - solid.Points[j]).sqrMagnitude);
                                near = Mathf.Min(near, deep > 0 ? 0 : Mathf.Sqrt(least));
                            }
                            if (film) line.Append($" {t - (hit < 0 ? 99 : hit):+0;-0;0}:{deep * 100:0}");
                        }
                        if (show && t >= 4 && t % 3 == 1 && tiles.Count < 12)
                        {
                            Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f;
                            tiles.Add(SideView(cam, rt, mid, Vector3.back * 3.0f, 1.25f, .95f, 34));
                            above.Add(SideView(cam, rt, mid, new Vector3(.02f, 0, -.5f), 4.4f, .95f, 30));
                        }
                    }
                    if (film) Info($"{kick.name}: {who}: {(hit < 0 ? "DID NOT LAND" : "lands at " + hit)}, {worst * 100:0.0} cm through the body at {worstAt - hit:+0;-0;0} ({worstY:0.00} m up, {worstOn}), {inside} pictures inside, {near * 100:0.0} cm off |{line}");
                    if (show) { WriteTiles($"kick_{kick.id}_{dir.Data.fighters[a].id}_{dir.Data.fighters[b].id}", tiles, rt.width, rt.height, 4); WriteTiles($"kicktop_{kick.id}_{dir.Data.fighters[a].id}_{dir.Data.fighters[b].id}", above, rt.width, rt.height, 4); }
                    if (hit < 0) continue;
                    landed++;
                    if (worst > sunk) { sunk = worst; sunkWho = who; }
                    if (near > gap) { gap = near; gapWho = who; }
                }
                Check(landed > 0 && sunk < .06f, $"{kick.name}: the leg never goes through the body ({landed} of {thrown} landed; at most {sunk * 100:0.0} cm in, {sunkWho})");
                Check(landed > 0 && gap < .05f, $"{kick.name}: the leg touches the body when it lands (at worst {gap * 100:0.0} cm off, {gapWho})");
            }
        }

        static readonly (string id, FighterCommand cmd, FighterCommand defend, float far, float near, string name)[] Punches =
        {
            ("jab", new FighterCommand { jab = true }, default, .95f, .80f, "jab"),
            ("cross", new FighterCommand { cross = true }, default, .95f, .80f, "cross"),
            ("hook", new FighterCommand { hook = true }, default, .84f, .74f, "hook"),
            ("uppercut", new FighterCommand { uppercut = true }, default, .80f, .72f, "uppercut"),
            ("body_jab", new FighterCommand { jab = true, level = true }, default, .95f, .80f, "jab to the body"),
            ("body_cross", new FighterCommand { cross = true, level = true }, default, .95f, .80f, "cross to the body"),
            ("body_hook", new FighterCommand { hook = true, level = true }, default, .84f, .74f, "hook to the body"),
            ("cross_blocked", new FighterCommand { cross = true }, new FighterCommand { block = true }, .95f, .80f, "blocked cross"),
            ("hook_blocked", new FighterCommand { hook = true }, new FighterCommand { block = true }, .84f, .74f, "blocked hook"),
            ("body_cross_blocked", new FighterCommand { cross = true, level = true }, new FighterCommand { block = true, level = true }, .95f, .80f, "blocked cross to the body"),
        };

        /// <summary>Build 007: a punch lands with the front of the glove on the skin, or on the guard. Measured on the glove and on the skin of the one it hits, for
        /// every body against the next one on the roster, at arm's length and close in: how far it is off, how deep it is in, and how much of it is out of sight.
        /// (A jab stopped up to 14 cm before the face, and on a body shot the whole glove went into the belly.)</summary>
        static void PunchBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, bool film)
        {
            int n = dir.Data.fighters.Length;
            int Who(string id) => Array.FindIndex(dir.Data.fighters, f => f.id == id);
            var filmed = new[] { (Who("clepto"), Who("tp"), true), (Who("tp"), Who("clepto"), false), (Who("sparring_fem"), Who("sparring_wr"), true), (Who("hayden"), Who("joseph"), true) };
            var pairs = new List<(int a, int b, bool far)>(filmed);
            for (int i = 0; i < n; i++)
            for (int k = 0; k < (film || i < 4 ? 2 : 1); k++) if (!pairs.Contains((i, (i + 1) % n, k == 0))) pairs.Add((i, (i + 1) % n, k == 0));
            foreach (var punch in Punches)
            {
                bool blocked = punch.defend.block;
                float sunk = -1, gap = -1, hidden = -1; string sunkWho = "", gapWho = "", hiddenWho = ""; int landed = 0, thrown = 0;
                var tiles = new List<Color32[]>();
                for (int p = 0; p < pairs.Count; p++)
                {
                    var (a, b, distant) = pairs[p]; bool show = film && p < filmed.Length;
                    if (blocked && p >= 8) break;
                    string who = dir.Data.fighters[a].id + " on " + dir.Data.fighters[b].id + (distant ? "" : " close in");
                    dir.DebugStartFight(0, a, b); Settle(dir, distant ? punch.far : punch.near);
                    var sim = dir.Sim; var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                    if (v0?.rig == null || v1?.rig == null) continue;
                    Drive(dir, 10, t => default, t => punch.defend);
                    int hit = -1; float deep = 0, off = 9, lost = 0; thrown++; string deepAt = "";
                    for (int t = 0; t < 50 && (hit < 0 || t <= hit + 6); t++)
                    {
                        sim.Tick(t == 0 ? punch.cmd : default, punch.defend);
                        if (hit < 0 && sim.events.Any(e => e.type == (blocked ? FightEventType.Blocked : FightEventType.Hit))) hit = t;
                        dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt);
                        var s = sim.f[0];
                        if (hit < 0 || t > hit + 1 || s.move == null) continue;
                        var hand = v0.Bone(CombatGeometry.LimbSide(s, s.move.Limb) < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        var pts = Glove(hand);
                        if (pts.Count == 0) { Fail("punch: no glove on the hand"); return; }
                        var solid = new Solid(v1, -CombatGeometry.Flat(sim.f[1].pos - s.pos).normalized, false);
                        int inside = 0; float worst = 0, least = 9;
                        string worstAt = "";
                        for (int i = 0; i < pts.Count; i += 2) { float d = solid.Deep(pts[i]); if (d > 0) inside++; if (d > worst) { worst = d; worstAt = solid.Where; } }
                        if (worst <= 0)
                        {
                            var skin = new List<Vector3>(solid.Points);
                            if (blocked) foreach (var arm in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) { skin.AddRange(SkinUnder(v1, arm)); skin.AddRange(Glove(v1.Bone(arm))); }
                            for (int i = 0; i < pts.Count; i += 4) for (int j = 0; j < skin.Count; j += 3) least = Mathf.Min(least, (pts[i] - skin[j]).sqrMagnitude);
                            least = Mathf.Sqrt(least);
                        }
                        else least = 0;
                        if (worst > deep) deepAt = worstAt;
                        deep = Mathf.Max(deep, worst); off = Mathf.Min(off, least); lost = Mathf.Max(lost, inside * 2f / pts.Count);
                        if (show && t == hit)
                        {
                            Vector3 at = hand.position; at.y = 0;
                            tiles.Add(SideView(cam, rt, at, new Vector3(-.15f, 0, -1.7f), hand.position.y + .05f, hand.position.y - .1f, 40));
                            tiles.Add(SideView(cam, rt, at, new Vector3(-.75f, 0, -1.3f), hand.position.y + .35f, hand.position.y - .1f, 40));
                        }
                    }
                    if (film) Info($"{punch.name}: {who}: {(hit < 0 ? "does not land" : $"lands at {hit}, {deep * 100:0.0} cm in{(deep > 0 ? $" (by {deepAt})" : "")}, {off * 100:0.0} cm off, {lost * 100:0} % of the glove inside")}");
                    if (hit < 0) continue;
                    landed++;
                    if (deep > sunk) { sunk = deep; sunkWho = who; }
                    if (off > gap) { gap = off; gapWho = who; }
                    if (lost > hidden) { hidden = lost; hiddenWho = who; }
                }
                if (film && tiles.Count > 0) WriteTiles($"punch_{punch.id}", tiles, rt.width, rt.height, 4);
                Check(landed >= thrown / 2 && sunk < .06f && hidden < .5f, $"{punch.name}: the glove stays on the skin ({landed} of {thrown} land; at most {sunk * 100:0.0} cm in, {sunkWho}; {hidden * 100:0} % of it out of sight, {hiddenWho})");
                Check(landed > 0 && gap < .05f, $"{punch.name}: the glove touches {(blocked ? "the guard" : "the skin")} (at worst {gap * 100:0.0} cm off, {gapWho})");
            }
        }

        /// <summary>The glove on a hand, as it is drawn now.</summary>
        static List<Vector3> Glove(Transform arm)
        {
            var glove = arm.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.name.StartsWith("Glove"));
            if (glove != null) return glove.sharedMesh.vertices.Select(q => glove.transform.TransformPoint(q)).ToList();
            // Build 010: the glove is skinned to the hand's own bones, so its points are where the closed fist puts them
            var skinned = arm.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.name.StartsWith("Glove") && r.enabled);
            if (skinned == null) return new List<Vector3>();
            var mesh = new Mesh(); skinned.BakeMesh(mesh, true);
            var m = skinned.transform.localToWorldMatrix;
            var pts = mesh.vertices.Select(q => m.MultiplyPoint3x4(q)).ToList();
            UnityEngine.Object.DestroyImmediate(mesh);
            return pts;
        }

        static readonly (string id, int striker, FighterCommand cmd, bool block, bool cage)[] ClinchScenes =
        {
            ("clinch_tie", -1, default, false, false),
            ("clinch_knee", 0, new FighterCommand { kick = true }, false, false),
            ("clinch_elbow", 0, new FighterCommand { hook = true }, false, false),
            ("clinch_short", 0, new FighterCommand { cross = true }, false, false),
            ("clinch_ctl_elbow", 1, new FighterCommand { hook = true }, false, false),
            ("clinch_frame", -1, default, true, false),
            ("clinch_cage", 0, new FighterCommand { kick = true }, false, true),
        };

        /// <summary>The Build 007 clinch: collar tie with the head tucked, knees from the tie, elbows and short punches both ways,
        /// the controlled fighter framing, and the press against the fence. Clepto controls, TP is held.</summary>
        static void ClinchLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, string domId, string ctlId)
        {
            int id0 = Array.FindIndex(dir.Data.fighters, f => f.id == domId), id1 = Array.FindIndex(dir.Data.fighters, f => f.id == ctlId);
            if (id0 < 0 || id1 < 0) { Fail($"clinch lab: roster ids missing {domId} / {ctlId}"); return; }
            var filter = LabFilter();
            int filmed = 0;
            foreach (var (id, striker, cmd, block, cage) in ClinchScenes)
            {
                if (filter != null && !filter.Contains(id) && !filter.Contains("clinch")) continue;
                dir.DebugStartFight(0, id0, id1);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, .8f);
                var sim = dir.Sim;
                if (cage)
                {
                    // square to a fence panel (the octagon's flat sides face 22.5 + 45k degrees), walked back into it
                    Vector3 n = FightSim.WallNormal(1);
                    float x = FightSim.CageApothem;
                    sim.f[0].pos = n * (x - 1.05f); sim.f[1].pos = n * (x - .45f);
                    sim.f[0].yaw = Mathf.Atan2(n.x, n.z); sim.f[1].yaw = sim.f[0].yaw + Mathf.PI;
                }
                sim.DebugStartClinch(0);
                Drive(dir, 50, t => default, t => new FighterCommand { block = block });
                if (sim.clinch == null) { Fail($"clinch lab {id}: the clinch did not hold ({sim.f[0].mode}/{sim.f[1].mode})"); continue; }
                for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; }
                var frames = new SortedSet<int>();
                int total, impact = -1;
                if (striker >= 0)
                {
                    var probe = sim.data.Move(cmd.kick ? "clinch_knee" : cmd.hook ? "clinch_elbow" : "short_punch");
                    int su = Mathf.RoundToInt(probe.startup * 60f);
                    total = Mathf.CeilToInt((probe.startup + probe.active + probe.recovery) * 60f) + 6;
                    impact = su;
                    frames.Add(1); frames.Add(Mathf.Max(2, su / 2)); frames.Add(su); frames.Add(total - 2);
                }
                else { total = 80; frames.Add(10); frames.Add(45); frames.Add(79); }
                var bones = new System.Text.StringBuilder();
                var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                float kneeErr = -1, kneeY = 0, elbowErr = -1, fistErr = -1;
                int shot = 0;
                for (int k = 0; k < total; k++)
                {
                    FighterCommand c0 = default, c1 = new FighterCommand { block = block };
                    if (k == 0 && striker == 0) c0 = cmd;
                    if (k == 0 && striker == 1) c1 = cmd;
                    sim.Tick(c0, c1);
                    dir.DebugProcessEvents(); sim.events.Clear();
                    if (sim.clinch == null) { Fail($"clinch lab {id}: the clinch broke at tick {k}"); break; }
                    dir.DebugRender(FightSim.Dt);
                    LogBones(bones, k, sim.f[0], sim.f[1], v0, v1);
                    if (v0?.rig == null || v1?.rig == null) continue;
                    if (k == impact)
                    {
                        var att = striker == 0 ? v0 : v1; var def = striker == 0 ? v1 : v0;
                        var attS = sim.f[striker];
                        int hs = attS.strikeHand != 0 ? attS.strikeHand : (int)attS.LeadSide;
                        Vector3 head = def.Bone(HumanBodyBones.Head).position;
                        if (cmd.kick)
                        {
                            var kneeL = att.Bone(HumanBodyBones.LeftLowerLeg).position; var kneeR = att.Bone(HumanBodyBones.RightLowerLeg).position;
                            var knee = kneeL.y > kneeR.y ? kneeL : kneeR;
                            Vector3 belly = Vector3.Lerp(def.Bone(HumanBodyBones.Hips).position, def.Bone(HumanBodyBones.Neck)?.position ?? head, .35f);
                            kneeErr = Vector3.Distance(knee, belly); kneeY = knee.y;
                        }
                        else if (cmd.hook) elbowErr = Vector3.Distance(att.Bone(hs < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position, head);
                        else fistErr = Vector3.Distance(att.Bone(hs < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position, head);
                    }
                    if (frames.Contains(k)) ClinchShots(dir, cam, rt, $"cl_{id}", shot++);
                }
                File.WriteAllText(Path.Combine(OutDir, $"cl_{id}_bones.txt"), bones.ToString());
                filmed++;
                if (v0?.rig == null || v1?.rig == null) { Info($"clinch lab {id}: no rigs, checks skipped"); continue; }
                Vector3 h0 = v0.Bone(HumanBodyBones.Head).position, h1 = v1.Bone(HumanBodyBones.Head).position;
                Vector3 hl = v0.Bone(HumanBodyBones.LeftHand).position, hr = v0.Bone(HumanBodyBones.RightHand).position;
                Vector3 p0 = v0.Bone(HumanBodyBones.Hips).position, p1 = v1.Bone(HumanBodyBones.Hips).position;
                Info($"clinch lab {id}: heads {Vector3.Distance(h0, h1):0.00} m apart, dominant hands {Vector3.Distance(hl, h1):0.00} / {Vector3.Distance(hr, h1):0.00} m from the held head, hips {Vector3.Distance(p0, p1):0.00} m");
                if (striker < 0)
                {
                    Check(Vector3.Distance(hl, h1) < .30f && Vector3.Distance(hr, h1) < .30f, $"clinch lab {id}: collar tie, both of the dominant fighter's hands on the held head ({Vector3.Distance(hl, h1):0.00} / {Vector3.Distance(hr, h1):0.00} m)");
                    Check(Vector3.Distance(h0, h1) < .45f, $"clinch lab {id}: heads together in the tie ({Vector3.Distance(h0, h1):0.00} m)");
                    // who is in control must read at a glance: the dominant fighter tall, the held man bent with his head down
                    // (the first Build 007 cut had it the other way round on screen: the dominant fighter stooped to the head)
                    // measured on the spines, not head heights: TP (1.93 m) held by Clepto (1.80 m) keeps his bowed head level with
                    // Clepto's even bent 40 degrees over
                    Vector3 n0 = v0.Bone(HumanBodyBones.Neck).position, n1 = v1.Bone(HumanBodyBones.Neck).position;
                    float lean0 = Vector3.Angle(n0 - p0, Vector3.up), lean1 = Vector3.Angle(n1 - p1, Vector3.up);
                    Check(lean0 < 20f && lean1 > lean0 + 15f, $"clinch lab {id}: the dominant fighter stands tall and the held man is bent over (spines {lean0:0} / {lean1:0} degrees from upright)");
                    float headCap = sim.f[1].pos.y + 1.45f * sim.f[1].Scale;
                    Check(h1.y < headCap, $"clinch lab {id}: the held man's posture is broken, head down ({h1.y:0.00} m, under {headCap:0.00})");
                }
                Check(Vector3.Distance(p0, p1) > .22f, $"clinch lab {id}: the bodies do not merge (hips {Vector3.Distance(p0, p1):0.00} m apart)");
                if (kneeErr >= 0) Check(kneeErr < .36f && kneeY > .50f, $"clinch lab {id}: the knee drives up into the body ({kneeErr:0.00} m from the belly, knee {kneeY:0.00} m up)");
                if (elbowErr >= 0) Check(elbowErr < .32f, $"clinch lab {id}: the elbow lands on the head ({elbowErr:0.00} m)");
                if (fistErr >= 0) Check(fistErr < .30f, $"clinch lab {id}: the short punch lands on the head ({fistErr:0.00} m)");
                if (cage) Check(sim.clinch.pressCage > .4f, $"clinch lab {id}: pressed against the fence (press {sim.clinch.pressCage:0.00})");
            }
            Pass($"clinch lab: filmed {filmed} clinch scenes");
        }

        static void ClinchShots(OctagonFightDirector dir, Camera cam, RenderTexture rt, string name, int n)
        {
            var sim = dir.Sim;
            Vector3 a = sim.f[0].pos, b = sim.f[1].pos;
            Vector3 axis = CombatGeometry.Flat(b - a).normalized, side = CombatGeometry.RightOf(axis);
            Vector3 focus = (a + b) * .5f + Vector3.up * 1.15f;
            Shot(cam, rt, $"{name}_tv{n:00}");
            float fov = cam.fieldOfView;
            cam.fieldOfView = 34f;
            cam.transform.position = focus + side * 2.6f + Vector3.up * .15f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_R{n:00}");
            cam.transform.position = focus - side * 2.6f + Vector3.up * .15f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_L{n:00}");
            cam.transform.position = a - axis * 1.6f + side * .9f + Vector3.up * 1.6f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_F{n:00}");
            cam.fieldOfView = fov;
        }

        enum GroundSceneKind { Idle, TopStrike, BottomStrike, Pass, Bridge }

        static readonly (string id, bool mount, GroundSceneKind kind, FighterCommand cmd, bool cover)[] GroundScenes =
        {
            ("guard_idle", false, GroundSceneKind.Idle, default, false),
            ("guard_punch_lead", false, GroundSceneKind.TopStrike, new FighterCommand { jab = true }, false),
            ("guard_punch_rear", false, GroundSceneKind.TopStrike, new FighterCommand { cross = true }, false),
            ("guard_body", false, GroundSceneKind.TopStrike, new FighterCommand { cross = true, level = true }, false),
            ("guard_elbow", false, GroundSceneKind.TopStrike, new FighterCommand { hook = true }, false),
            ("guard_cover", false, GroundSceneKind.TopStrike, new FighterCommand { cross = true }, true),
            ("guard_up_elbow", false, GroundSceneKind.BottomStrike, new FighterCommand { hook = true }, false),
            ("guard_up_punch", false, GroundSceneKind.BottomStrike, new FighterCommand { cross = true }, false),
            ("pass", true, GroundSceneKind.Pass, default, false),
            ("mount_idle", true, GroundSceneKind.Idle, default, false),
            ("mount_punch", true, GroundSceneKind.TopStrike, new FighterCommand { cross = true }, false),
            ("mount_elbow", true, GroundSceneKind.TopStrike, new FighterCommand { uppercut = true }, false),
            ("mount_bridge", true, GroundSceneKind.Bridge, new FighterCommand { slip = true }, false),
        };

        static void GroundLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, string topId, string botId, string key = "")
        {
            int it = Array.FindIndex(dir.Data.fighters, f => f.id == topId), ib = Array.FindIndex(dir.Data.fighters, f => f.id == botId);
            if (it < 0 || ib < 0) { Fail($"ground lab: roster ids missing {topId} / {botId}"); return; }
            var filter = LabFilter();
            int filmed = 0;
            foreach (var (sceneId, mount, kind, cmd, cover) in GroundScenes)
            {
                string id = key + sceneId;
                if (filter != null && !filter.Contains(id)) continue;
                dir.DebugStartFight(0, it, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 1.0f);
                var sim = dir.Sim;
                sim.DebugStartTakedown(0);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null) { Fail($"ground lab {id}: the takedown did not reach the ground ({sim.f[0].mode}/{sim.f[1].mode})"); continue; }
                var g = sim.ground;
                for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; }
                if (mount && kind != GroundSceneKind.Pass) { g.position = GroundPosition.Mount; g.passTime = -1; Drive(dir, 30, t => default, null); }
                // stop the posture timer from leaning him in during the idle shots (strikes posture him up anyway)
                if (kind == GroundSceneKind.Idle) g.lastStrike = g.timer;
                FighterCommand Bot(int t) => new FighterCommand { block = cover };
                if (cover) Drive(dir, 6, t => default, Bot);

                int total, impact = -1;
                var frames = new SortedSet<int>();
                if (kind == GroundSceneKind.TopStrike || kind == GroundSceneKind.BottomStrike)
                {
                    var probe = kind == GroundSceneKind.TopStrike
                        ? sim.data.Move(cmd.hook || cmd.uppercut ? "ground_elbow" : "ground_punch")
                        : sim.data.Move(cmd.hook || cmd.uppercut ? "clinch_elbow" : "short_punch");
                    float speed = 1f; // the lab fighters are fresh: no speed scaling worth modelling here
                    int su = Mathf.RoundToInt(probe.startup * 60f / speed);
                    total = Mathf.CeilToInt((probe.startup + probe.active + probe.recovery) * 60f) + 6;
                    impact = su;
                    frames.Add(1); frames.Add(Mathf.Max(2, su / 2)); frames.Add(su - 2); frames.Add(su); frames.Add(su + Mathf.RoundToInt(probe.active * 60f) + 4); frames.Add(total - 2);
                }
                else if (kind == GroundSceneKind.Pass)
                {
                    g.position = GroundPosition.Mount; g.passTime = g.timer;
                    total = Mathf.CeilToInt(FighterPoser.PassSeconds * 60f) + 12;
                    foreach (int f in new[] { 0, 6, 12, 18, 24, total - 1 }) frames.Add(f);
                }
                else if (kind == GroundSceneKind.Bridge) { total = 30; frames.Add(2); frames.Add(6); frames.Add(12); frames.Add(24); }
                else { total = 20; frames.Add(19); }

                var bones = new System.Text.StringBuilder();
                float maxHandY = 0, impactErr = -1, elbowErr = -1;
                int shot = 0;
                var top = sim.f[g.top]; var bot = sim.f[1 - g.top];
                var vt = dir.DebugView(g.top); var vb = dir.DebugView(1 - g.top);
                for (int k = 0; k < total; k++)
                {
                    FighterCommand tc = default, bc = new FighterCommand { block = cover };
                    if (k == 0 && kind == GroundSceneKind.TopStrike) tc = cmd;
                    if (k == 0 && (kind == GroundSceneKind.BottomStrike || kind == GroundSceneKind.Bridge)) bc = cmd;
                    sim.Tick(g.top == 0 ? tc : bc, g.top == 0 ? bc : tc);
                    dir.DebugProcessEvents(); sim.events.Clear();
                    if (sim.ground == null) { Fail($"ground lab {id}: the ground position ended at tick {k}"); break; }
                    dir.DebugRender(FightSim.Dt);
                    LogBones(bones, k, top, bot, vt, vb);
                    if (vt?.rig == null || vb?.rig == null) continue;
                    if (kind == GroundSceneKind.TopStrike)
                    {
                        int hs = top.strikeHand != 0 ? top.strikeHand : 1;
                        var hand = vt.Bone(hs < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                        maxHandY = Mathf.Max(maxHandY, hand.y);
                        if (k == impact)
                        {
                            bool elbow = cmd.hook || cmd.uppercut;
                            Vector3 head = vb.Bone(HumanBodyBones.Head).position;
                            Vector3 ribs = Vector3.Lerp(vb.Bone(HumanBodyBones.Hips).position, vb.Bone(HumanBodyBones.Neck)?.position ?? head, .55f);
                            if (elbow) elbowErr = Vector3.Distance(vt.Bone(hs < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position, head);
                            else impactErr = Vector3.Distance(hand, cmd.level ? ribs : head);
                        }
                    }
                    else if (kind == GroundSceneKind.BottomStrike && k == impact)
                    {
                        int hs = bot.strikeHand != 0 ? bot.strikeHand : 1;
                        var hand = vb.Bone(hs < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                        impactErr = Vector3.Distance(hand, vt.Bone(HumanBodyBones.Head).position);
                    }
                    if (!frames.Contains(k)) continue;
                    GroundShots(dir, cam, rt, $"gl_{id}", shot++, g);
                }
                File.WriteAllText(Path.Combine(OutDir, $"gl_{id}_bones.txt"), bones.ToString());
                filmed++;

                if (vt?.rig == null || vb?.rig == null) { Info($"ground lab {id}: no rigs (fallback bodies), checks skipped"); continue; }
                // ---- checks on the final pose of the scene
                Vector3 hipsT = vt.Bone(HumanBodyBones.Hips).position, hipsB = vb.Bone(HumanBodyBones.Hips).position;
                Vector3 headB = vb.Bone(HumanBodyBones.Head).position, headT = vt.Bone(HumanBodyBones.Head).position;
                Vector3 kneeTL = vt.Bone(HumanBodyBones.LeftLowerLeg).position, kneeTR = vt.Bone(HumanBodyBones.RightLowerLeg).position;
                Vector3 footBL = vb.Bone(HumanBodyBones.LeftFoot).position, footBR = vb.Bone(HumanBodyBones.RightFoot).position;
                string F(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";
                Info($"ground lab {id}: top hips {F(hipsT)} head {F(headT)} knees {F(kneeTL)} {F(kneeTR)} · bottom hips {F(hipsB)} head {F(headB)} feet {F(footBL)} {F(footBR)}");
                bool inGuard = g.position == GroundPosition.Guard;
                if (inGuard)
                {
                    float wrap = Mathf.Max(Vector3.Distance(footBL, hipsT), Vector3.Distance(footBR, hipsT));
                    Check(wrap < .42f, $"ground lab {id}: closed guard, both of the bottom fighter's feet wrap the top fighter's waist (farthest {wrap:0.00} m from his hips)");
                    Check(kneeTL.y < .24f && kneeTR.y < .24f, $"ground lab {id}: the top fighter kneels (knees {kneeTL.y:0.00} / {kneeTR.y:0.00} m)");
                    Check(headB.y > .16f && headB.y < .55f, $"ground lab {id}: the bottom fighter's head is up off the mat, not flat ({headB.y:0.00} m)");
                }
                else
                {
                    float sit = Vector3.Distance(CombatGeometry.Flat(hipsT), CombatGeometry.Flat(Vector3.Lerp(hipsB, headB, .35f)));
                    Check(sit < .38f && hipsT.y < .70f, $"ground lab {id}: mount, the top fighter sits on the bottom fighter's belly ({sit:0.00} m off, hips {hipsT.y:0.00} m up)");
                }
                if (kind == GroundSceneKind.TopStrike)
                {
                    Check(maxHandY < 1.32f, $"ground lab {id}: the striking hand stays in a ground-and-pound arc (highest {maxHandY:0.00} m; Build 006 threw it straight up to ~1.8 m)");
                    if (impactErr >= 0) Check(impactErr < .27f, $"ground lab {id}: at impact the fist is on the target ({impactErr:0.00} m)");
                    if (elbowErr >= 0) Check(elbowErr < .32f, $"ground lab {id}: at impact the point of the elbow is on the face ({elbowErr:0.00} m)");
                }
                if (kind == GroundSceneKind.BottomStrike && impactErr >= 0)
                    Check(impactErr < .34f, $"ground lab {id}: the strike off the back reaches the top fighter's head ({impactErr:0.00} m)");
            }
            Pass($"ground lab: filmed {filmed} ground scenes");
        }

        /// <summary>Four views of the ground position: both sides, from behind the bottom fighter's head (the top fighter's
        /// face), and the game's own broadcast camera.</summary>
        static void GroundShots(OctagonFightDirector dir, Camera cam, RenderTexture rt, string name, int n, GroundState g)
        {
            var sim = dir.Sim;
            var top = sim.f[g.top]; var bot = sim.f[1 - g.top];
            Vector3 axis = g.axis, side = CombatGeometry.RightOf(axis);
            Shot(cam, rt, $"{name}_tv{n:00}");
            Vector3 focus = (top.pos + bot.pos) * .5f + axis * .12f + Vector3.up * .45f;
            float fov = cam.fieldOfView;
            cam.fieldOfView = 34f;
            cam.transform.position = focus + side * 2.7f + Vector3.up * .45f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_R{n:00}");
            cam.transform.position = focus - side * 2.7f + Vector3.up * .45f; cam.transform.LookAt(focus);
            Shot(cam, rt, $"{name}_L{n:00}");
            cam.transform.position = bot.pos + axis * 2.2f + Vector3.up * 1.05f; cam.transform.LookAt(focus + Vector3.up * .15f);
            Shot(cam, rt, $"{name}_F{n:00}");
            cam.fieldOfView = fov;
        }

        // ------------------------------------------------------------------ Build 007: checks and captures
        static void CaptureBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int ia = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), ib = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (ia < 0 || ib < 0) { Fail("build 007: roster ids clepto / tp missing"); return; }
            Check(OctagonFightDirector.BuildNumber == OctagonTools.BuildNumber.ToString("000"), $"the screens say BUILD {OctagonFightDirector.BuildNumber} (the player is build {OctagonTools.BuildNumber})");
            Check(dir.DebugBuildLabel.EndsWith(" " + OctagonTools.Version), $"Settings and the tester say version {OctagonTools.Version} ({dir.DebugBuildLabel})"); // Build 010: Build 009's said 0.8.0
            SimBuild007(); Lap("Build 007 rules");
            TouchBuild007(dir, cam, rt, ia, ib); Lap("touch layouts");
            PauseBuild007(dir, cam, rt, ia, ib); Lap("pause and controls");
            LookBuild007(dir, cam); Lap("hair and shorts");
            StageBuild007(dir, cam, rt); Lap("create a fighter");
            ListBuild007(dir, cam, rt); Lap("career lists");
            FirstPictureBuild007(dir, cam, rt); PicturesBuild007(dir); Lap("first pictures");
            RosterBuild009(dir, cam, rt); Lap("roster (Build 009)");
            ClassRulesBuild009(dir.Data); ClassLab(dir, cam, rt); Lap("submission class (Build 009)");
            SessionBuild007(dir); Lap("long session");
            try
            {
                // ---- the sparring camera frames both fighters head to toe (Build 006 cut the heads off on a phone)
                foreach (int mode in new[] { 1, 0 })
                foreach (float dist in new[] { 1.0f, 1.6f, 2.6f })
                {
                    dir.DebugStartFight(mode, ia, ib);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, dist);
                    for (int k = 0; k < 90; k++) { dir.Sim.Tick(default, default); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                    float top = 0, bottom = 1, left = 1, right = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        var v = dir.DebugView(i);
                        if (v?.Bone(HumanBodyBones.Head) == null) continue;
                        foreach (var p in new[] { v.Bone(HumanBodyBones.Head).position + Vector3.up * .14f, v.Bone(HumanBodyBones.LeftFoot).position, v.Bone(HumanBodyBones.RightFoot).position })
                        {
                            var vp = cam.WorldToViewportPoint(p);
                            top = Mathf.Max(top, vp.y); bottom = Mathf.Min(bottom, vp.y); left = Mathf.Min(left, vp.x); right = Mathf.Max(right, vp.x);
                        }
                    }
                    // the broadcast HUD bars sit over the top ~13% of the screen on a phone
                    Check(top < .87f && bottom > .02f && left > .02f && right < .98f,
                        $"camera ({(mode == 1 ? "sparring" : "fight")}, {dist:0.0} m apart): both fighters head to toe in frame (top {top:0.00}, feet {bottom:0.00}, x {left:0.00}–{right:0.00}, fov {dir.DebugFightCamera.FramingFov:0.0})");
                    if (dist == 1.6f) Shot(cam, rt, $"20_camera_{(mode == 1 ? "sparring" : "fight")}");
                }

                // ---- the arena's lit panels stay lit in the player: URP drops _EMISSION from a material that only carries the
                // realtime GI flag the next time it saves it, so the captures glowed and the phone builds could have been dark
                var arena = dir.DebugArena;
                var glow = arena != null && arena.venue != null && arena.venue.arena != null ? arena.venue.arena.sharedMaterial : null;
                Check(glow != null && glow.IsKeywordEnabled("_EMISSION") && (glow.globalIlluminationFlags & MaterialGlobalIlluminationFlags.RealtimeDirectEmission) != 0,
                    "venue: the arena's lit panels keep their glow (" + (glow != null ? glow.globalIlluminationFlags.ToString() : "no material") + ")");

                // ---- the printed canvas: the centre logo is ink on canvas, not a solid black disc
                if (arena != null && arena.matTexture != null)
                {
                    Check(arena.ownsMatTexture, $"mat: centre logo printed into the canvas ({arena.matTexture.width} px, owned copy)");
                    dir.DebugStartFight(1, ia, ib);
                    Settle(dir, 1.4f);
                    cam.transform.position = new Vector3(0, 6.5f, -3.2f); cam.transform.LookAt(Vector3.zero);
                    Shot(cam, rt, "20b_mat_print");
                }
            }
            catch (Exception e) { Fail("build 007 captures: " + e); }
            Lap("camera and arena");
        }

        /// <summary>A long career session: walkouts, fights, ceremonies, the create screen and the menus one after another must not
        /// leave textures, meshes, materials or objects behind (a phone would run out of memory after some evenings).</summary>
        static void SessionBuild007(OctagonFightDirector dir)
        {
            try
            {
                string[] kinds = { "materials", "meshes", "textures", "render textures", "clips", "objects" };
                int[] Count() => new[]
                {
                    Resources.FindObjectsOfTypeAll<Material>().Length, Resources.FindObjectsOfTypeAll<Mesh>().Length, Resources.FindObjectsOfTypeAll<Texture2D>().Length,
                    Resources.FindObjectsOfTypeAll<RenderTexture>().Length, Resources.FindObjectsOfTypeAll<AnimationClip>().Length, Resources.FindObjectsOfTypeAll<GameObject>().Length,
                };
                var watch = new System.Diagnostics.Stopwatch();
                var spent = new Dictionary<string, double>();
                int evenings = 0, champ = Mathf.Max(1, Array.FindIndex(dir.Data.fighters, f => f.champion)); // who walks out with the belt on
                void Time(string what, Action act) { watch.Restart(); act(); spent[what] = (spent.TryGetValue(what, out double v) ? v : 0) + watch.Elapsed.TotalMilliseconds; }
                void Evening()
                {
                    Time("fight with walkouts built", () => dir.DebugStartFight(0, 0, champ, true));
                    Time("walkouts", () => { if (dir.DebugWalkPart >= 0) for (int part = 0; part < 3; part++) for (int k = 0; k < 4; k++) dir.DebugRampWalkout(part, 1.2f + k / 30f, 1f / 30); });
                    Time("fight built", () => dir.DebugStartFight(0, 1, 0));
                    Time("20 ticks", () => { Settle(dir, 1.1f); for (int k = 0; k < 20; k++) { dir.Sim.Tick(new FighterCommand { jab = k == 2 }, default); dir.DebugProcessEvents(); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); } });
                    Time("ceremony", () => { dir.DebugCeremony(true, true, .5f); dir.DebugClearCeremony(); });
                    Time("create screen", () => { dir.DebugCreateBody(0); dir.DebugCreateLook(5, 2, 1, 3, 1); dir.DebugRender(1f / 30); dir.DebugCreateBody(1); dir.DebugCreateLook(8, 4, 4, 0, 2); dir.DebugRender(1f / 30); });
                    Time("back to the menu", () => { dir.DebugFrontEnd("main", 0, 1); dir.DebugRender(1f / 30); });
                    evenings++;
                }
                for (int k = 0; k < 2; k++) Evening(); // loads what stays loaded
                var a = Count();
                spent.Clear(); evenings = 0;
                for (int k = 0; k < 3; k++) Evening();
                var b = Count();
                Info("a long session, ms per evening: " + string.Join(", ", spent.Select(p => $"{p.Key} {p.Value / evenings:0}")));
                var grew = new List<string>();
                for (int i = 0; i < kinds.Length; i++) if (b[i] - a[i] > 2) grew.Add($"{b[i] - a[i]} {kinds[i]}");
                Check(grew.Count == 0, $"a long session: three more evenings leave nothing behind ({string.Join(", ", kinds.Select((n, i) => a[i] + " " + n))}" + (grew.Count > 0 ? "; left over: " + string.Join(", ", grew) : "") + ")");
            }
            catch (Exception e) { Fail("build 007 session: " + e); }
        }

        /// <summary>Build 007 sim: power punches, parries, slip steering, CPU circling and power shots.</summary>
        static void SimBuild007()
        {
            try
            {
                // ---- hold the punch button to load a power shot; a tap keeps its normal speed
                float CrossHit(int holdTicks, out bool power, out int hitTick)
                {
                    var r = new Rig(dist: .95f, seed: 11);
                    power = false; hitTick = -1; float dmg = 0;
                    for (int t = 0; t < 100; t++)
                    {
                        int n0 = r.log.Count;
                        r.Step(new FighterCommand { cross = t == 0, crossHeld = t < holdTicks }, default);
                        for (int k = n0; k < r.log.Count; k++)
                        {
                            var e = r.log[k];
                            if (e.type == FightEventType.PowerShot && e.attacker == 0) power = true;
                            if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.attacker == 0 && hitTick < 0) { hitTick = t; dmg = e.damage; }
                        }
                    }
                    return dmg;
                }
                float tap = CrossHit(1, out bool tapPower, out int tapTick);
                float held = CrossHit(40, out bool heldPower, out int heldTick);
                Check(tap > 0 && !tapPower && tapTick >= 0 && tapTick <= 10, $"power punch: a tapped cross lands at normal speed, no power (tick {tapTick}, {tap:0.0} dmg)");
                Check(heldPower && held > tap * 1.4f && heldTick > 38, $"power punch: holding CROSS loads it and releasing lands a power shot ({held:0.0} vs {tap:0.0} dmg, lands tick {heldTick})");

                // ---- parry: a block pressed just before the punch lands knocks it away; a held or very late block only blocks
                (bool parry, bool blocked, bool hit) Defend(int pressTick, bool heldBefore)
                {
                    var r = new Rig(dist: .9f, seed: 12);
                    r.Run(30, heldBefore ? t => new FighterCommand { block = true } : (Func<int, FighterCommand>)null);
                    int n0 = r.log.Count;
                    r.Run(50, t => new FighterCommand { block = heldBefore || t >= pressTick }, t => new FighterCommand { jab = t == 0 });
                    bool p = false, b = false, h = false;
                    for (int k = n0; k < r.log.Count; k++)
                    {
                        var e = r.log[k];
                        if (e.type == FightEventType.Parry) p = true;
                        if (e.type == FightEventType.Blocked && e.attacker == 1) b = true;
                        if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.attacker == 1) h = true;
                    }
                    return (p, b, h);
                }
                var timed = Defend(2, false);
                var early = Defend(0, true);
                Check(timed.parry && !timed.hit, $"parry: BLOCK pressed just before the jab lands parries it (parry {timed.parry}, hit {timed.hit})");
                Check(!early.parry && early.blocked && !early.hit, $"parry: a block held from before is a plain block (parry {early.parry}, blocked {early.blocked})");

                // ---- lights out: a head kick or a loaded punch ends it in round one when the other one is badly hurt, and only then
                string Finisher(FighterCommand press, int holdTicks, float daze, float hp, float legs = 0)
                {
                    var r = new Rig(dist: .98f, seed: 14);
                    var o = r.sim.f[1]; o.daze = daze; o.hp = hp; o.legDamage = legs;
                    for (int t = 0; t < 110 && r.sim.phase != FightPhase.Over && o.mode != FighterMode.Knockdown; t++)
                    {
                        if (t < 60 && o.mode == FighterMode.Neutral) o.daze = daze; // it wears off while the punch loads
                        var c = t == 0 ? press : default; c.crossHeld = press.cross && t < holdTicks;
                        r.Step(c, default);
                    }
                    return r.sim.phase == FightPhase.Over ? r.sim.result.method + " " + r.sim.result.detail + " in round " + r.sim.result.round : o.mode.ToString();
                }
                var headKick = new FighterCommand { kick = true, level = true };
                string hurt = Finisher(headKick, 0, 90, 70), fresh = Finisher(headKick, 0, 0, 70), strong = Finisher(headKick, 0, 90, 96);
                string loadedCross = Finisher(new FighterCommand { cross = true }, 44, 88, 70), tapped = Finisher(new FighterCommand { cross = true }, 1, 96, 70);
                Check(hurt.StartsWith("KO") && hurt.EndsWith("round 1") && loadedCross.StartsWith("KO"), $"lights out: a head kick or a loaded cross on a badly hurt fighter ends it in round one ({hurt}; {loadedCross})");
                Check(!fresh.StartsWith("KO") && strong == "Knockdown" && tapped == "Knockdown", $"lights out: not on a fresh fighter, not early in a fight and not with a quick punch ({fresh}; {strong}; {tapped})");
                string legs = Finisher(new FighterCommand { lowKick = true }, 0, 0, .5f, 80);
                Check(legs.StartsWith("TKO") && legs.Contains("LEG KICKS"), $"finish: low kicks end a fight as a TKO ({legs})");

                // ---- sway: a flick steers a slip in its first frames
                {
                    var r = new Rig(dist: 1.3f, seed: 13);
                    r.Step(new FighterCommand { slip = true, slipSide = -1 }, default);
                    r.Step(new FighterCommand { slipSteer = 2 }, default);
                    var s0 = r.sim.f[0];
                    Check(s0.mode == FighterMode.Slip && s0.slipSide == 2, $"sway: a flick turns a slip into a pull back ({s0.mode}, side {s0.slipSide})");
                }

                // ---- CPU vs CPU: they circle (the line between them turns and they swap sides) and load power shots
                {
                    var r = new Rig(dist: 2.6f, seed: 21, rounds: 1, roundSeconds: 300f, diff: Difficulty.Hard);
                    var a = new CpuBrain(0, Difficulty.Hard, 22); var b = new CpuBrain(1, Difficulty.Hard, 23);
                    float startAng = 0, maxTurn = 0, prevAng = 0, unwrapped = 0; int power = 0; bool first = true;
                    int attempts = 0, holdTicks = 0, loaded = 0; string lastA = "", lastB = "";
                    for (int t = 0; t < 60 * 90 && r.sim.phase != FightPhase.Over; t++)
                    {
                        int n0 = r.log.Count;
                        var ca = a.Finalize(a.Think(r.sim)); var cb = b.Finalize(b.Think(r.sim));
                        if (a.LastIntent != lastA && a.LastIntent != null && a.LastIntent.StartsWith("power")) attempts++;
                        if (b.LastIntent != lastB && b.LastIntent != null && b.LastIntent.StartsWith("power")) attempts++;
                        lastA = a.LastIntent; lastB = b.LastIntent;
                        if (ca.jabHeld || ca.crossHeld || ca.hookHeld || ca.uppercutHeld || cb.jabHeld || cb.crossHeld || cb.hookHeld || cb.uppercutHeld) holdTicks++;
                        r.Step(ca, cb);
                        if (r.sim.f[0].Charging || r.sim.f[1].Charging) loaded++;
                        a.PostTick(r.sim); b.PostTick(r.sim);
                        for (int k = n0; k < r.log.Count; k++) if (r.log[k].type == FightEventType.PowerShot) power++;
                        var d = r.sim.f[1].pos - r.sim.f[0].pos;
                        float ang = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
                        if (first) { startAng = prevAng = ang; first = false; }
                        unwrapped += Mathf.DeltaAngle(prevAng, ang); prevAng = ang;
                        maxTurn = Mathf.Max(maxTurn, Mathf.Abs(unwrapped));
                    }
                    Check(maxTurn > 100f, $"circling: CPU fighters circle each other (the line between them turned up to {maxTurn:0} degrees in 90 s)");
                    Info($"CPU power shots: {attempts} decisions to load, {holdTicks} ticks holding a punch button, {loaded} ticks loaded, {power} thrown, fight {r.sim.phase} at {r.sim.clock:0} s");
                    // Build 019: one seeded fight can end early or go without one; two more fights before calling it
                    int tries = 1;
                    for (int seed = 31; power == 0 && seed < 33; seed++, tries++)
                    {
                        var r2 = new Rig(dist: 2.6f, seed: seed, rounds: 1, roundSeconds: 300f, diff: Difficulty.Hard);
                        var a2 = new CpuBrain(0, Difficulty.Hard, seed + 1); var b2 = new CpuBrain(1, Difficulty.Hard, seed + 2);
                        for (int t = 0; t < 60 * 90 && r2.sim.phase != FightPhase.Over; t++)
                        {
                            int n0 = r2.log.Count;
                            var ca = a2.Finalize(a2.Think(r2.sim)); var cb = b2.Finalize(b2.Think(r2.sim));
                            r2.Step(ca, cb); a2.PostTick(r2.sim); b2.PostTick(r2.sim);
                            for (int k = n0; k < r2.log.Count; k++) if (r2.log[k].type == FightEventType.PowerShot) power++;
                        }
                    }
                    Check(power >= 1, $"power punch: the CPU loads power shots too ({power} in {tries} fights of up to 90 s)");
                }
            }
            catch (Exception e) { Fail("build 007 sim: " + e); }
        }

        // ------------------------------------------------------------------ Build 007: venue and ramp walkouts
        static bool Near(Vector3 a, Vector3 b, float tol) => Mathf.Abs(a.x - b.x) < tol && Mathf.Abs(a.y - b.y) < tol && Mathf.Abs(a.z - b.z) < tol;

        static float MeanLuma(Color32[] px)
        {
            double sum = 0;
            for (int i = 0; i < px.Length; i += 7) sum += .2126 * px[i].r + .7152 * px[i].g + .0722 * px[i].b;
            return (float)(sum / Math.Max(1, (px.Length + 6) / 7));
        }

        /// <summary>A still from a fixed camera. One frame is rendered first: the first render after the camera is moved by
        /// hand (no frames in between, unlike the game) comes out dark round the cage.</summary>
        static void Still(Camera cam, RenderTexture rt, string name, Vector3 pos, Vector3 at, float fov)
        {
            cam.transform.position = pos; cam.transform.LookAt(at); cam.fieldOfView = fov;
            ReadScene(cam, rt);
            Shot(cam, rt, name);
        }

        /// <summary>The owner's arena and cage: placement (the axes of the Blender export), the walkout paths on the ramps, and
        /// stills of the arena, the ramps, the fence base and a post.</summary>
        static void VenueLab(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var v = dir.DebugArena != null ? dir.DebugArena.venue : null;
            Check(v != null, "venue: the owner's arena and cage load from Resources/Octagon/Venue");
            if (v == null) return;
            Bounds ab = v.arena.bounds, cb = v.cage.bounds;
            Info($"venue bounds: arena {ab.min:F2} .. {ab.max:F2}; cage {cb.min:F2} .. {cb.max:F2}");
            Check(Near(ab.min, new Vector3(-11.33f, -2.25f, -10.07f), .2f) && Near(ab.max, new Vector3(11.34f, 4.32f, 12.78f), .2f),
                "venue: the arena sits as exported (screen stages and ramps behind the cage, +Z)");
            Check(Mathf.Abs(cb.max.y - 2.14f) < .1f && Mathf.Abs(cb.min.y + .70f) < .1f, "venue: the cage stands on the arena stage with its rail over the fence line");
            var mf = v.arena.GetComponent<MeshFilter>();
            var probe = new GameObject("venue probe") { hideFlags = HideFlags.DontSave };
            try
            {
                probe.transform.SetPositionAndRotation(v.arena.transform.position, v.arena.transform.rotation);
                probe.transform.localScale = v.arena.transform.lossyScale;
                var mc = probe.AddComponent<MeshCollider>(); mc.sharedMesh = mf != null ? mf.sharedMesh : null;
                Physics.SyncTransforms();
                for (int r = 0; r < 2; r++)
                {
                    float worst = 0; int miss = 0;
                    foreach (var p in Venue.Walk[r])
                        if (mc.sharedMesh != null && mc.Raycast(new Ray(p + Vector3.up * 1.5f, Vector3.down), out var hit, 3f)) worst = Mathf.Max(worst, Mathf.Abs(hit.point.y - p.y));
                        else miss++;
                    Check(miss == 0 && worst < .1f, $"venue: the {(r == 0 ? "red" : "blue")} walkout path follows its ramp (worst {worst:0.000} m off the surface, {miss} misses)");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            dir.DebugStartFight(0, 0, 1);
            Settle(dir, 2f);
            dir.DebugRender(1f / 30);
            Still(cam, rt, "venue_1_wide", new Vector3(0, 8.5f, -15f), new Vector3(0, 0, 2.5f), 52);
            Still(cam, rt, "venue_2_ramps", new Vector3(0, 2.8f, -3.4f), new Vector3(0, .1f, 9f), 62);
            Still(cam, rt, "venue_3_fence_base", new Vector3(.6f, 1.0f, -2.0f), new Vector3(1.70f, .25f, -4.11f), 50);
            Still(cam, rt, "venue_4_outside", new Vector3(-4.8f, 1.5f, -9.0f), new Vector3(0, .5f, 0), 45);
            Still(cam, rt, "venue_5_post", new Vector3(1.0f, 1.3f, -2.9f), new Vector3(0, 1.0f, -4.82f), 45);
        }

        /// <summary>Watches a walker's feet frame by frame: how often the front foot changes, and how fast the planted foot slides
        /// over the ground. A fighter moved along in his stance takes no steps and slides at the full walking speed.</summary>
        sealed class GaitMeter
        {
            Vector3 l0, r0, p0;
            bool has, leftDown0;
            int side, planted;
            float slide, travel, time;
            public int Steps { get; private set; }
            public float Slide => planted == 0 ? 99f : slide / planted;
            public float Pace => time <= 0 ? 0 : travel / time;

            public void Add(Func<HumanBodyBones, Transform> bone, Transform root, float dt)
            {
                var lt = bone(HumanBodyBones.LeftToes) ?? bone(HumanBodyBones.LeftFoot);
                var rt = bone(HumanBodyBones.RightToes) ?? bone(HumanBodyBones.RightFoot);
                if (lt == null || rt == null) return;
                Vector3 l = lt.position, r = rt.position, p = root.position;
                float ahead = Vector3.Dot(l - r, root.forward);
                int s = ahead > .08f ? 1 : ahead < -.08f ? -1 : 0;
                if (s != 0 && side != 0 && s != side) Steps++;
                if (s != 0) side = s;
                bool leftDown = l.y < r.y;
                if (has)
                {
                    travel += Vector3.ProjectOnPlane(p - p0, Vector3.up).magnitude; time += dt;
                    if (leftDown == leftDown0) { slide += Vector3.ProjectOnPlane(leftDown ? l - l0 : r - r0, Vector3.up).magnitude / dt; planted++; }
                }
                l0 = l; r0 = r; p0 = p; leftDown0 = leftDown; has = true;
            }

            public bool Walks => Steps >= 3 && Pace > .8f && Slide < .3f * Pace;
            public override string ToString() => $"{Steps} steps at {Pace:0.00} m/s, planted foot slides {Slide:0.00} m/s";
        }

        /// <summary>Half-size frames in rows, first frame top-left.</summary>
        static void WriteTiles(string name, List<Color32[]> shots, int srcW, int srcH, int cols)
        {
            int rows = (shots.Count + cols - 1) / cols, w = srcW / 2, h = srcH / 2;
            var px = new Color32[w * cols * h * rows];
            for (int k = 0; k < shots.Count; k++)
            {
                int ox = (k % cols) * w, oy = (rows - 1 - k / cols) * h;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[(oy + y) * w * cols + ox + x] = x == 0 || y == 0 ? new Color32(0, 0, 0, 255) : shots[k][(y * 2) * srcW + x * 2];
            }
            var tex = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Lab only: the walk and the gestures filmed from beside the ramp, a frame every 0.2 s, and the ring card girl's lap.</summary>
        static void WalkStrips(OctagonFightDirector dir, Camera cam, RenderTexture rt, int ia, int ib)
        {
            var hud = hudRef; hudRef = null;
            for (int c = 0; c < 2; c++)
            {
                dir.DebugStartFight(0, ia, ib, true);
                var shots = new List<Color32[]>();
                for (int k = 1; k <= 162; k++)
                {
                    dir.DebugRampWalkout(c, k / 30f, 1f / 30);
                    if (k % 9 != 0) continue;
                    var root = dir.Views[c].root;
                    cam.transform.position = root.position + root.forward * 2.3f + root.right * (c == 0 ? -1.5f : 1.5f) + Vector3.up * 1.35f;
                    cam.transform.LookAt(root.position + Vector3.up * 1.05f);
                    cam.fieldOfView = 52;
                    ReadScene(cam, rt); // the first render after a camera jump is dark
                    shots.Add(ReadScene(cam, rt));
                }
                WriteTiles(c == 0 ? "walkout_f_strip_red" : "walkout_g_strip_blue", shots, rt.width, rt.height, 6);
            }
            dir.DebugStartFight(0, ia, ib);
            Settle(dir, 2.4f);
            var girl = new List<Color32[]>();
            for (int k = 1; k <= 60; k++)
            {
                dir.DebugCeremony(true, false, 1f / 30);
                if (dir.DebugCardGirl == null || k % 10 != 0) continue;
                var root = dir.DebugCardGirl.instance.transform;
                cam.transform.position = root.position + root.forward * 2.4f - root.right * 1.4f + Vector3.up * 1.3f;
                cam.transform.LookAt(root.position + Vector3.up * .95f);
                cam.fieldOfView = 48;
                ReadScene(cam, rt);
                girl.Add(ReadScene(cam, rt));
            }
            if (girl.Count > 0) WriteTiles("walkout_h_ring_girl", girl, rt.width, rt.height, 6);
            dir.DebugClearCeremony();
            hudRef = hud;
        }

        /// <summary>Ramp walkout: each corner down their ramp (wide shot, then the leading camera), the tale of the tape, then
        /// the fight. Frames go to &lt;prefix&gt;a..e.png with the HUD.</summary>
        static void RampWalkoutLab(OctagonFightDirector dir, Camera cam, RenderTexture rt, string prefix)
        {
            OneCrowd(dir, true);
            var fc = dir.DebugFightCamera;
            // HUD units (760 high) between the event title's lower edge and the highest of head and gloves while the title is up
            float clear = float.MaxValue; string closest = "";
            void Title(int c, float t)
            {
                if (t < .25f || t > OctagonFightDirector.WideShot - .12f) return;
                var v = dir.Views[c]; float s = dir.Sim.f[c].Scale;
                foreach (var (bone, over) in new[] { (HumanBodyBones.Head, .2f), (HumanBodyBones.LeftHand, .14f), (HumanBodyBones.RightHand, .14f) })
                {
                    var b = v.Bone(bone); if (b == null) continue;
                    float gap = (1f - cam.WorldToViewportPoint(b.position + Vector3.up * over * s).y) * 760f - 158f;
                    if (gap < clear) { clear = gap; closest = $"{dir.Sim.f[c].def.name}'s {bone} at {t:0.0} s"; }
                }
            }
            Info($"walkout pace: red {dir.DebugWalkPace(0):0.00} m/s, blue {dir.DebugWalkPace(1):0.00} m/s (the walk clip's stride on each body)");
            int c0 = fc.Cuts;
            for (int k = 0; k <= 30; k++) { dir.DebugRampWalkout(0, .1f + k / 30f, 1f / 30); Title(0, .1f + k / 30f); }
            var rig = dir.Views[0].rig;
            Check(rig == null || rig.OverrideClip == AnimatedFighterRig.WalkClip, "ramp walkout: the red corner walks out (" + (rig != null ? rig.OverrideClip : "procedural") + ")");
            Check(dir.Views[1].Hidden, "ramp walkout: the blue corner waits backstage");
            Check(dir.DebugHud.LetterboxAmount > .9f, "ramp walkout: cinematic letterbox");
            Info($"red wide: camera {cam.transform.position:F2} looking {cam.transform.forward:F2} fov {cam.fieldOfView:0}; red at {dir.Views[0].root.position:F2}");
            Shot(cam, rt, prefix + "a_red_wide");
            var gait = new GaitMeter();
            for (int k = 0; k <= 84; k++) { dir.DebugRampWalkout(0, 1.2f + k / 30f, 1f / 30); Title(0, 1.2f + k / 30f); gait.Add(dir.Views[0].Bone, dir.Views[0].root, 1f / 30); }
            Check(rig == null || gait.Walks, "ramp walkout: the red corner's feet step and grip the ramp (" + gait + ")");
            var p0 = dir.Views[0].root.position;
            Check(p0.x < -4.3f && p0.z > 3.5f && p0.y < -.55f && p0.y > -.9f, $"ramp walkout: red walks down the red ramp ({p0.x:0.00}, {p0.y:0.00}, {p0.z:0.00})");
            Info($"red track: camera {cam.transform.position:F2} looking {cam.transform.forward:F2} fov {cam.fieldOfView:0}; red at {p0:F2} facing {dir.Views[0].root.forward:F2}");
            Shot(cam, rt, prefix + "b_red_track");
            int c1 = fc.Cuts;
            // the frame right after the cut, rendered straight after a frame of the red corner's shot (as the game does)
            ReadScene(cam, rt);
            dir.DebugRampWalkout(1, 1f / 30, 1f / 30);
            float lumCut = MeanLuma(ReadScene(cam, rt));
            dir.DebugRampWalkout(1, 2f / 30, 1f / 30);
            float lumNext = MeanLuma(ReadScene(cam, rt));
            Check(Mathf.Abs(lumCut - lumNext) < .15f * Mathf.Max(lumNext, 1f), $"ramp walkout: the first frame after a cut is lit like the next (mean {lumCut:0.0} vs {lumNext:0.0})");
            for (int k = 0; k <= 30; k++) { dir.DebugRampWalkout(1, .1f + k / 30f, 1f / 30); Title(1, .1f + k / 30f); }
            Check(!dir.Views[0].Hidden && !dir.Views[1].Hidden, "ramp walkout: both fighters shown once blue walks out");
            Shot(cam, rt, prefix + "c_blue_wide");
            gait = new GaitMeter();
            for (int k = 0; k <= 84; k++) { dir.DebugRampWalkout(1, 1.2f + k / 30f, 1f / 30); Title(1, 1.2f + k / 30f); gait.Add(dir.Views[1].Bone, dir.Views[1].root, 1f / 30); }
            Check(dir.Views[1].rig == null || gait.Walks, "ramp walkout: the blue corner's feet step and grip the ramp (" + gait + ")");
            var p1 = dir.Views[1].root.position;
            Check(p1.x > 4.3f && p1.z > 3.3f && p1.y < -.55f && p1.y > -.9f, $"ramp walkout: blue walks down the blue ramp ({p1.x:0.00}, {p1.y:0.00}, {p1.z:0.00})");
            Shot(cam, rt, prefix + "d_blue_track");
            Check(clear > -2f, $"ramp walkout: the event title never covers a head or a raised glove (closest {clear:0} units under it: {closest})");
            int c2 = fc.Cuts;
            for (int k = 0; k <= 45; k++) dir.DebugRampWalkout(2, .1f + k / 30f, 1f / 30);
            Check(dir.DebugHud.TapeVisible, "ramp walkout: full tale of the tape (pose photos, record, measurements, ratings)");
            Check(dir.Views[0].Hidden && dir.Views[1].Hidden && dir.DebugFx.ShadeOf(0) == 0 && dir.DebugFx.ShadeOf(1) == 0,
                $"ramp walkout: the cage is empty behind the tale of the tape, down to the shade on the mat (darkest {Mathf.Max(dir.DebugFx.ShadeOf(0), dir.DebugFx.ShadeOf(1))} of 255)");
            var bust = dir.Data.fighters.Where(f => !(dir.DebugHud.Pose(f)?.rect.height > 900f)).Select(f => f.id).ToArray();
            Check(bust.Length == 0, "tale of the tape: every roster fighter has a full-body picture" + (bust.Length > 0 ? " (missing: " + string.Join(", ", bust) + ")" : ""));
            Shot(cam, rt, prefix + "e_tale");
            int c3 = fc.Cuts;
            Info($"walkout cuts: red {c1 - c0}, blue {c2 - c1}, tale {c3 - c2}");
            Check(c1 - c0 >= 1 && c2 - c1 >= 1 && c3 - c2 >= 1 && c3 - c0 <= 6, "ramp walkout: hard cuts between the parts, no swoops");
            dir.DebugRampWalkout(2, 4.79f, 1f / 30); dir.DebugRampWalkout(2, 4.83f, 1f / 30); // the tale runs out
            // Build 014: the face-off comes between the walkout and the fight
            Check((dir.DebugInFaceOff || !dir.DebugInWalkout) && !dir.Views[0].Hidden && !dir.Views[1].Hidden,
                  $"ramp walkout: then the face-off, with both fighters in the cage (face-off {dir.DebugInFaceOff}, walkout {dir.DebugInWalkout})");
            // the reigning champion of the roster walks out with the belt on, and takes it off for the fight; the challenger has none
            int champ = Array.FindIndex(dir.Data.fighters, f => f.champion);
            if (champ <= 0) return;
            dir.DebugStartFight(0, 0, champ, true); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            for (int k = 0; k < 12; k++) dir.DebugRampWalkout(0, 1f + k / 30f, 1f / 30);
            bool none = dir.DebugBelt == null;
            for (int k = 0; k <= 32; k++) dir.DebugRampWalkout(1, .1f + k / 30f, 1f / 30);
            ReadScene(cam, rt); Shot(cam, rt, prefix + "h_champion_wide");
            for (int k = 0; k <= 60; k++) dir.DebugRampWalkout(1, 1.2f + k / 30f, 1f / 30);
            ReadScene(cam, rt); Shot(cam, rt, prefix + "i_champion_track");
            var worn = dir.DebugBelt;
            bool on = worn != null && worn.transform.IsChildOf(dir.Views[1].root);
            dir.DebugRampWalkout(2, .5f, 1f / 30); bool off = dir.DebugBelt == null;
            Check(none && on && off, $"ramp walkout: {dir.Data.fighters[champ].name}, the champion, walks out with the belt round the waist (challenger without: {none}, worn: {on}, off before the fight: {off})");
        }

        /// <summary>Build 007 create-a-fighter look: every hair style fitted on the created bodies, shorts colours and patterns.
        /// Close-ups go to look_*.png (no HUD), framed on the preview fighter's head and hips.</summary>
        static void LookBuild007(OctagonFightDirector dir, Camera cam)
        {
            var hrt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prevTarget = cam.targetTexture; float prevFov = cam.fieldOfView;
            var hud0 = hudRef; // these pictures have no HUD, and rebuilding it for each of them took most of the time
            if (hud0 != null) { hud0.RootCanvas.renderMode = RenderMode.ScreenSpaceOverlay; hudRef = null; }
            try
            {
                dir.DebugFrontEnd("main", 0, 1);
                int hairOk = 0, shortsOk = 0, tests = 0, heaviest = 0, most = 0;
                Color32[] Look(HumanBodyBones bone, float dist, float yaw, float lift)
                {
                    var v = dir.DebugView(0);
                    var t = v?.Bone(bone);
                    if (t == null) return null;
                    var f = Quaternion.AngleAxis(yaw, Vector3.up) * v.root.forward; // the stage turns the fighter, not the sim
                    var target = t.position + Vector3.up * (bone == HumanBodyBones.Head ? .125f : 0f); // the tallest hair in frame
                    cam.transform.position = target + f * dist + Vector3.up * lift;
                    cam.transform.LookAt(target);
                    cam.fieldOfView = 30f;
                    dir.DebugLook.Update(10f, target, false); // focus on the close-up, not on the stage's own lens distance
                    cam.targetTexture = hrt;
                    ReadScene(cam, hrt); // warm-up frame (see Still)
                    return ReadScene(cam, hrt);
                }
                void Close(string name, HumanBodyBones bone, float dist, float yaw, float lift)
                {
                    var px = Look(bone, dist, yaw, lift); if (px == null) return;
                    var tex = new Texture2D(hrt.width, hrt.height, TextureFormat.RGB24, false);
                    tex.SetPixels32(px); tex.Apply();
                    File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                void Pose()
                {
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, 2.4f);
                    for (int k = 0; k < 30; k++) { dir.Sim.Tick(default, default); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                }
                // every hair style on the athletic body, colours rotating; two angles each
                dir.DebugCreateBody(0);
                var tap = new System.Diagnostics.Stopwatch();
                double slowest = 0, all = 0;
                for (int style = 1; style < FighterLook.HairStyles.Length; style++)
                {
                    tap.Restart();
                    dir.DebugCreateLook(style, style % FighterLook.HairColors.Length, style % FighterLook.ShortsColors.Length, (style + 3) % FighterLook.ShortsColors.Length, style % 4);
                    if (style > 1) { slowest = Math.Max(slowest, tap.Elapsed.TotalMilliseconds); all += tap.Elapsed.TotalMilliseconds; } // the first one measures the body's maps
                    Pose();
                    var rig = dir.DebugPreviewRig;
                    tests++;
                    if (rig != null && rig.Hair != null) hairOk++;
                    if (rig != null && rig.Hair != null)
                    {
                        int verts = 0, draws = 0;
                        foreach (var mf in rig.Hair.GetComponentsInChildren<MeshFilter>()) verts += mf.sharedMesh.vertexCount;
                        foreach (var mr in rig.Hair.GetComponentsInChildren<MeshRenderer>()) draws += mr.sharedMaterials.Length;
                        heaviest = Mathf.Max(heaviest, verts); most = Mathf.Max(most, draws);
                    }
                    Close($"look_hair_{style}_{FighterLook.HairStyles[style].Replace(' ', '_').ToLowerInvariant()}_front", HumanBodyBones.Head, .84f, 30f, .06f);
                    Close($"look_hair_{style}_{FighterLook.HairStyles[style].Replace(' ', '_').ToLowerInvariant()}_back", HumanBodyBones.Head, .84f, 160f, .10f);
                }
                // in black, from as far as the create screen shows the whole fighter: a hard edge or a flat tone shows there first
                var far = new List<Color32[]>();
                for (int style = 1; style < FighterLook.HairStyles.Length; style++)
                {
                    dir.DebugCreateLook(style, 0, 0, 3, 1); dir.DebugRender(1f / 30);
                    foreach (float yaw in new[] { 35f, 90f }) { var px = Look(HumanBodyBones.Head, 1.7f, yaw, .02f); if (px != null) far.Add(px); }
                }
                WriteTiles("look_hair_black", far, hrt.width, hrt.height, 6);
                Info($"create a fighter: one tap on a hair or shorts row takes {all / (tests - 1):0} ms on this PC in the editor (slowest {slowest:0} ms)");
                Check(hairOk == tests, $"create a fighter: all {tests} hair styles build on the athletic body ({hairOk} built)");
                Check(heaviest > 1000 && heaviest < 30000 && most <= 16, $"create a fighter: hair stays light enough for phones (at most {heaviest} vertices in {most} draws a fighter)");
                // every body with a different hair style and a shorts pattern
                for (int body = 0; body < CareerData.Bodies.Length; body++)
                {
                    dir.DebugCreateBody(body);
                    int hs = new[] { 3, 5, 6, 7, 8 }[body];
                    dir.DebugCreateLook(hs, body + 1, body + 1, 3, body % 4 == 0 ? 1 : body % 4);
                    Pose();
                    var rig = dir.DebugPreviewRig;
                    if (rig != null && rig.Hair != null && rig.ShortsPainted) shortsOk++;
                    Close($"look_body_{CareerData.Bodies[body]}_head", HumanBodyBones.Head, .84f, 25f, .06f);
                    Close($"look_body_{CareerData.Bodies[body]}_shorts", HumanBodyBones.Hips, 1.25f, 20f, .05f);
                }
                Check(shortsOk == CareerData.Bodies.Length, $"create a fighter: hair and painted shorts on all {CareerData.Bodies.Length} bodies ({shortsOk})");
                // generated career opponents get a stable look from their id
                CareerEngine.LookFor("gen_12", false, out int h1, out int c1, out int s1, out int t1, out int y1);
                CareerEngine.LookFor("gen_12", false, out int h2, out int c2, out int s2, out int t2, out int y2);
                Check(h1 == h2 && c1 == c2 && s1 == s2 && t1 == t2 && y1 == y2 && s1 != t1, "create a fighter: generated opponents get a stable look from their id (no draws on the career's random stream)");
                dir.DebugFrontEnd("main", 0, 1);
            }
            catch (Exception e) { Fail("build 007 look: " + e); }
            finally
            {
                cam.targetTexture = prevTarget; cam.fieldOfView = prevFov; hrt.Release(); UnityEngine.Object.DestroyImmediate(hrt);
                if (hud0 != null) { hudRef = hud0; hud0.AttachToCamera(cam); }
            }
        }

        /// <summary>The create-a-fighter stage: the fighter wearing the choices stands in the open part of the screen, the lens goes
        /// to the head for the hair rows and the waist for the shorts rows, the sparring partner stays out of it, a turn by hand
        /// holds; on a 4:3 tablet too. Then the pictures career mode makes of created fighters.</summary>
        static void StageBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var h = dir.DebugHud;
            RenderTexture tablet = null;
            CareerEngine.SavePathOverride = CareerTestSave;
            CareerEngine.DeleteSave();
            try
            {
                cam.targetTexture = rt;
                dir.DebugFrontEnd("main", 0, 1);
                dir.DebugAttachHud(); hudRef = h;
                cam.Render(); // the canvas learns the shape of this picture when its camera draws
                dir.DebugCareerOpen();
                Check(dir.DebugCareerScreen == "Create" && dir.DebugStageOn && h.CareerStageOn && !h.CoversWorld, "create stage: the fighter being made is on screen (no picture over the 3D view)");
                dir.DebugCreateBody(0);
                dir.DebugCreateLook(4, 4, 2, 4, 2); // a blonde mohawk, royal blue trunks with gold trim
                int Row(string id) { for (int i = 0; i < dir.DebugCareerIds.Count; i++) if (dir.DebugCareerIds[i] == id) return i; return 0; }
                void Run(float seconds) { for (int k = 0; k < Mathf.CeilToInt(seconds * 30f); k++) dir.DebugRender(1f / 30); }
                void Go(string id, float seconds) { dir.DebugCareerFocus(Row(id)); Run(seconds); }
                Vector3 At(Vector3 world) => cam.WorldToViewportPoint(world);
                // crown, soles, hips and head size in the picture, against the open part of the screen
                (float crown, float soles, float hips, float head) Frame()
                {
                    var v = dir.DebugView(0);
                    Vector3 hd = v.Bone(HumanBodyBones.Head).position, l = v.Bone(HumanBodyBones.LeftFoot).position, r = v.Bone(HumanBodyBones.RightFoot).position;
                    return (At(hd + Vector3.up * .2f).y, Mathf.Min(At(l - Vector3.up * .08f).y, At(r - Vector3.up * .08f).y), At(v.Bone(HumanBodyBones.Hips).position).x, At(hd + Vector3.up * .2f).y - At(hd).y);
                }

                void Snap(RenderTexture target, string name) { ReadScene(cam, target); Shot(cam, target, name); } // the first frame after a jump is a dark one (see Still)
                // a canvas learns the new screen shape when its camera draws
                void Reshape(RenderTexture target) { cam.targetTexture = target; h.AttachToCamera(cam); cam.Render(); }
                // the detail panel against the column the fighter stands in
                bool SideCard(Rect panel) => panel.xMin > .6f && panel.yMax > .6f; // on a tablet it is a strip under the fighter
                bool PanelClear((float crown, float soles, float hips, float head) f) => !h.DebugCareerPanel.Overlaps(Rect.MinMaxRect(f.hips - .06f, f.soles, f.hips + .06f, f.crown));
                Go("first", 1.5f);
                Rect open = dir.DebugStageArea;
                var full = Frame();
                Check(full.crown < open.yMax && full.soles > open.yMin && Mathf.Abs(full.hips - open.center.x) < .04f,
                    $"create stage: head to toe in the open part of the screen (crown {full.crown:0.00} < {open.yMax:0.00}, soles {full.soles:0.00} > {open.yMin:0.00}, hips at {full.hips:0.00} of {open.xMin:0.00}-{open.xMax:0.00})");
                Check(PanelClear(full), $"create stage: the details stay clear of the fighter (panel from {h.DebugCareerPanel.xMin:0.00})");
                Check(dir.DebugView(1).Hidden, "create stage: the sparring partner waits out of sight");
                Snap(rt, "26a_create_fighter");
                Check(dir.DebugFx.ShadeOf(0) > 100 && dir.DebugFx.ShadeOf(1) == 0, $"create: only the fighter on the screen shades the mat ({dir.DebugFx.ShadeOf(0)} and {dir.DebugFx.ShadeOf(1)} of 255)");
                Go("hair", 1.6f);
                var hair = Frame();
                Check(hair.crown < open.yMax && hair.head > full.head * 1.8f && Mathf.Abs(hair.hips - open.center.x) < .06f, $"create stage: HAIR moves in on the head ({hair.head / full.head:0.0}x larger, crown at {hair.crown:0.00})");
                Shot(cam, rt, "26b_create_hair");
                int cuts = dir.DebugFightCamera.Cuts;
                var rig0 = dir.DebugPreviewRig; var hair0 = rig0.Hair;
                dir.DebugCareerAdjust(1);
                Run(.1f);
                Check(dir.DebugFightCamera.Cuts == cuts && dir.DebugPreviewRig == rig0 && hair0 == null && rig0.Hair != null && dir.DebugStageOn, "create stage: the next hair style appears on the same fighter, without a camera cut");
                Run(.6f);
                dir.DebugStageTurn(150f);
                float turned = dir.DebugStageYaw;
                Run(1.5f);
                Check(Mathf.Abs(Mathf.DeltaAngle(turned, dir.DebugStageYaw)) < .5f, "create stage: a fighter turned by hand stays that way");
                Shot(cam, rt, "26c_create_hair_turned");
                Go("shorts", 1.6f);
                Check(Mathf.Abs(Mathf.DeltaAngle(turned, dir.DebugStageYaw)) > 1f, "create stage: looking at something else starts the slow turn again");
                var hipsAt = At(dir.DebugView(0).Bone(HumanBodyBones.Hips).position);
                Check(hipsAt.y > .3f && hipsAt.y < .85f && dir.DebugPreviewRig.ShortsPainted, $"create stage: SHORTS goes to the waist (hips at {hipsAt.y:0.00})");
                Shot(cam, rt, "26d_create_shorts");
                Go("stance", 1.6f);
                Shot(cam, rt, "26e_create_stance");

                // a 4:3 tablet has no room for the card: the details go into a strip and the fighter keeps the space
                tablet = new RenderTexture(1066, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                Reshape(tablet);
                Go("first", 1.5f);
                var tab = Frame(); var tabOpen = dir.DebugStageArea;
                Check(PanelClear(tab) && h.DebugCareerPanel.yMax < .25f, $"create stage, 4:3 tablet: the details move to a strip under the fighter when the screen changes shape (top edge at {h.DebugCareerPanel.yMax:0.00})");
                Check(tab.crown < tabOpen.yMax && tab.soles > tabOpen.yMin && Mathf.Abs(tab.hips - tabOpen.center.x) < .05f, $"create stage, 4:3 tablet: head to toe in the open part (crown {tab.crown:0.00}, soles {tab.soles:0.00}, hips {tab.hips:0.00} of {tabOpen.xMin:0.00}-{tabOpen.xMax:0.00})");
                Snap(tablet, "26f_create_tablet");
                Reshape(rt);
                Run(.1f);
                Check(SideCard(h.DebugCareerPanel), $"create stage: back on a wide screen the details return to the side (panel from {h.DebugCareerPanel.xMin:0.00})");

                // ---- the finished fighter: photographed for the career screens, saved, and back after a restart
                dir.DebugCreateLook(4, 4, 2, 4, 2);
                dir.DebugCareerShow("Attributes", 0);
                Run(1.2f);
                Check(dir.DebugStageOn && SideCard(h.DebugCareerPanel), "create stage: the fighter stays on screen for the skills step");
                Snap(rt, "26g_create_skills");
                dir.DebugCareerFocus(Row("start"));
                dir.DebugCareerActivate();
                string me = OctagonFightDirector.CareerMeId;
                bool made = dir.DebugCareer != null && h.HasPortrait(me) && File.Exists(CareerEngine.PortraitPath);
                Check(made, "career: the finished fighter is photographed and the picture is saved with the career");
                if (made)
                {
                    var bytes = File.ReadAllBytes(CareerEngine.PortraitPath);
                    File.WriteAllBytes(Path.Combine(OutDir, "26_career_picture.png"), bytes);
                    var t = new Texture2D(2, 2);
                    t.LoadImage(bytes);
                    var px = t.GetPixels32();
                    int solid = 0; double lum = 0;
                    foreach (var p in px) if (p.a > 200) { solid++; lum += (p.r * .3 + p.g * .59 + p.b * .11) / 255.0; }
                    float cover = solid / (float)px.Length, bright = (float)(lum / Math.Max(1, solid));
                    bool clear = px[px.Length - 1].a < 8 && px[px.Length - t.width].a < 8; // the top corners
                    Check(t.width == PortraitBooth.Width && cover > .3f && cover < .85f && clear && bright > .22f && bright < .78f,
                        $"career: the picture is the fighter on a clear background ({cover:P0} of the frame, brightness {bright:0.00}, top corners clear: {clear})");
                    UnityEngine.Object.DestroyImmediate(t);
                }
                dir.DebugCareerShow("Hub", 0);
                Run(.3f);
                Shot(cam, rt, "26h_career_hub");
                h.SetPortrait(me, null);
                dir.DebugFrontEnd("main", 0, 1);
                dir.DebugCareerOpen();
                Check(dir.DebugCareerScreen == "Start" && h.HasPortrait(me), "career: the picture comes back with the saved career");

                // the tale of the tape: both created fighters as they look in the cage
                var c = dir.DebugCareer;
                while (c != null && !c.FightWeek && c.S.hasFight) { c.S.pendingEvent = ""; c.EndWeek(); }
                dir.DebugCareerStartFight();
                var d0 = dir.Sim.f[0].def; var d1 = dir.Sim.f[1].def;
                Check(d0.portrait == me && (!d1.paintShorts || d1.portrait == OctagonFightDirector.CareerOppId && h.HasPortrait(OctagonFightDirector.CareerOppId)), $"career fight: the tape uses pictures of the created fighters ({d0.portrait} vs {d1.portrait})");
                Check(h.HasPose(me) && (!d1.paintShorts || h.HasPose(OctagonFightDirector.CareerOppId)), "career fight: full-body pictures for the tale of the tape");
                Check(!d1.paintShorts || d1.hairStyle != d0.hairStyle && d1.shorts != d0.shorts, $"career fight: the opponent is not the player's twin (hair {FighterLook.HairStyles[d0.hairStyle]} vs {FighterLook.HairStyles[d1.hairStyle]}, shorts {d0.shorts} vs {d1.shorts})");
                if (h.HasPose(me)) { var (body, edge) = CutOut(h.Pose(d0).texture); Check(body && edge, $"career fight: the full-body picture is solid and whole ({body}, {edge})"); }
                if (dir.DebugWalkPart >= 0) { dir.DebugRampWalkout(2, 2.4f, 1f / 30); for (int k = 0; k < 12; k++) dir.DebugRampWalkout(2, 2.4f + k / 30f, 1f / 30); }
                Shot(cam, rt, "26i_career_tape");
                dir.DebugFrontEnd("main", 0, 1);
                Check(!dir.DebugView(1).Hidden && !dir.DebugStageOn, "create stage: the main menu gets its two fighters back");

                // ---- CHANGE LOOK in a running career; first a save from before Build 007, which knows no hair or shorts
                string save = File.ReadAllText(CareerEngine.SavePath);
                string plain = System.Text.RegularExpressions.Regex.Replace(save, ",\"(hair|hairColor|shorts|trim|shortsStyle)\":\\d+", "");
                File.WriteAllText(CareerEngine.SavePath, plain);
                CareerEngine.DeletePortrait();
                dir.DebugCareerOpen();
                var old = dir.DebugCareer;
                Check(plain.Length < save.Length && old != null && old.Me.hair == 0 && !h.HasPortrait(me), "career: a save from Build 006 still loads (shaved head, stock picture)");
                void Open(string id) { dir.DebugCareerFocus(Row(id)); dir.DebugCareerActivate(); }
                old.S.pendingEvent = "";
                dir.DebugCareerShow("Hub", 0);
                Open("look");
                bool stage = dir.DebugCareerScreen == "Look" && dir.DebugStageOn;
                dir.DebugCareerFocus(Row("hair"));
                for (int k = 0; k < 4; k++) dir.DebugCareerAdjust(1);
                Open("back");
                Check(stage && dir.DebugCareerScreen == "Hub" && dir.DebugCareer.Me.hair == 0, "career: CHANGE LOOK shows the fighter on the stage, and BACK keeps the old look");
                Open("look");
                dir.DebugCareerFocus(Row("hair"));
                for (int k = 0; k < 9; k++) dir.DebugCareerAdjust(1); // an afro
                dir.DebugCareerFocus(Row("shorts"));
                for (int k = 0; k < 4; k++) dir.DebugCareerAdjust(1);
                Go("hair", 1.6f);
                Snap(rt, "26j_change_look");
                Open("save");
                var again = CareerEngine.Load();
                Check(dir.DebugCareerScreen == "Hub" && again != null && again.Me.hair == 9 && again.Me.shorts == 4 && h.HasPortrait(me) && File.Exists(CareerEngine.PortraitPath),
                    $"career: SAVE THIS LOOK keeps the new hair and shorts with the career and takes a new picture ({(again != null ? FighterLook.HairStyles[again.Me.hair] : "no save")})");
                Run(.3f);
                Snap(rt, "26k_hub_new_look");
                dir.DebugFrontEnd("main", 0, 1);

                // ---- in the game a choice is worked out beside the running picture: a tap never stops it
                CareerEngine.DeleteSave();
                dir.DebugLookLive = true;
                dir.DebugCareerOpen();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double Passed() { double ms = clock.Elapsed.TotalMilliseconds; clock.Restart(); return ms; }
                void Wait(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); while (!dir.DebugLookReady && w.ElapsedMilliseconds < ms) System.Threading.Thread.Sleep(1); }
                bool bare = dir.DebugView(0).rig.Hair == null;
                dir.DebugRender(1f / 60); bool away = dir.DebugView(0).Hidden;
                Wait(8000); dir.DebugRender(1f / 60);
                Check(bare && away && !dir.DebugView(0).Hidden && dir.DebugView(0).rig.Hair != null && dir.DebugView(0).rig.ShortsPainted, "create stage: the fighter comes on once their hair and shorts are on, not before");
                double taps = 0, works = 0, puts = 0, most = 0; int n = 0, wrong = 0; string named = "";
                foreach (string row in new[] { "hair", "shorts", "haircolor", "hair", "shortsstyle", "trim", "hair" })
                {
                    dir.DebugCareerFocus(Row(row)); dir.DebugRender(1f / 60);
                    var was = dir.DebugView(0).rig.Hair; var def = dir.Sim.f[0].def;
                    Passed(); dir.DebugCareerAdjust(1); double tap = Passed();
                    if (dir.Sim.f[0].def != def || dir.DebugView(0).rig.Hair != was) wrong++; // the old look stays until the new one is ready
                    Wait(8000); double work = Passed();
                    dir.DebugTakeLook(); double put = Passed();
                    var spec = dir.DebugCareerSpec; var now = dir.Sim.f[0].def;
                    if (now == def || now.hairStyle != spec.hair || now.shortsStyle != spec.shortsStyle || now.shorts != FighterLook.ShortsColors[spec.shorts]) wrong++;
                    taps += tap; works += work; puts += put; n++;
                    if (Math.Max(tap, put) > most) { most = Math.Max(tap, put); named = row; }
                }
                Info($"create a fighter, one choice on this PC in the editor: {taps / n:0} ms for the tap, {works / n:0} ms beside the picture, {puts / n:0} ms to put it on (longest stop {most:0} ms, {named})");
                Check(wrong == 0, $"create stage: hair and shorts are worked out while the picture goes on, then put on ({wrong} wrong of {n})");
                // fast fingers: only the newest choice counts
                int made0 = dir.DebugLooksMade; dir.DebugCareerFocus(Row("hair"));
                for (int k = 0; k < 12; k++) { dir.DebugCareerAdjust(1); if (k % 3 == 2) dir.DebugRender(1f / 60); }
                int tries = 0;
                for (; tries < 20 && dir.DebugLookBusy; tries++) { Wait(8000); dir.DebugRender(1f / 60); }
                int built = dir.DebugLooksMade - made0;
                Check(!dir.DebugLookBusy && dir.Sim.f[0].def.hairStyle == dir.DebugCareerSpec.hair && built < 12, $"create stage: twelve quick taps on HAIR end on the last one, with {built} of them worked out");
                // another stance changes the fighter, not what they wear
                made0 = dir.DebugLooksMade; var rig1 = dir.DebugView(0).rig; var hair1 = rig1.Hair; string stance = dir.Sim.f[0].def.stance;
                dir.DebugCareerFocus(Row("stance")); dir.DebugCareerAdjust(1); dir.DebugRender(1f / 60);
                Check(dir.DebugLooksMade == made0 && dir.DebugView(0).rig == rig1 && rig1.Hair == hair1 && dir.Sim.f[0].def.stance != stance, "create stage: another stance needs no new look");
                // gone before the look is ready: nobody wears it, and it doesn't stay behind
                dir.DebugCareerFocus(Row("hair")); dir.DebugCareerAdjust(1);
                dir.DebugFrontEnd("main", 0, 1);
                Wait(8000); dir.DebugRender(1f / 60);
                int Painted() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name.EndsWith(" (look)"));
                int left = Painted();
                Check(!dir.DebugLookBusy && left == 0 && !FighterLook.KeepBare, $"create stage: leaving in the middle of a change leaves nothing behind ({left} textures)");

                // ---- in fight week both looks are worked out on the career pages, so the fight begins without a pause for them
                dir.DebugCareerCreate(new CareerCreateSpec { first = "Ray", last = "Novak", hair = 5, hairColor = 3, shorts = 2, trim = 4, shortsStyle = 1 }, 11);
                var week = dir.DebugCareer;
                while (!week.FightWeek && week.S.hasFight) { week.S.pendingEvent = ""; week.EndWeek(); }
                week.S.pendingEvent = "";
                int painted = week.ToDef(week.Opponent, "x", dir.Data, true).paintShorts ? 2 : 1; // a roster fighter comes as they are
                double[] start = new double[2]; int[] spot = new int[2]; bool dressed = true;
                for (int pass = 0; pass < 2; pass++)
                {
                    dir.DebugFrontEnd("main", 0, 1); dir.DebugCareerShow("Hub");
                    if (pass == 1) // the player reads the page for a moment
                        for (int k = 0; k < 400 && dir.DebugLooksAhead.ready < painted; k++) { dir.DebugRender(1f / 60); System.Threading.Thread.Sleep(5); }
                    int begun = FighterLook.Begun;
                    Passed(); dir.DebugCareerStartFight(); start[pass] = Passed(); spot[pass] = FighterLook.Begun - begun;
                    for (int i = 0; i < 2; i++)
                    {
                        var d = dir.Sim.f[i].def; var rig = dir.DebugView(i).rig; bool black = d.shortsStyle == 0 && d.shorts == FighterLook.ShortsColors[0];
                        dressed &= !d.paintShorts || rig.ShortsPainted != black && (rig.Hair != null) == (d.hairStyle > 0);
                    }
                }
                Info($"career fight: the start takes {start[0]:0} ms when both looks are made on the spot, {start[1]:0} ms when they lie ready (on this PC in the editor, with the pictures for the tape)");
                Check(dressed && spot[0] == painted && spot[1] == 0 && dir.DebugLooksAhead == (0, false), $"career: in fight week both looks are ready before the fight begins ({spot[0]} made on the spot without it, {spot[1]} with it)");
                dir.DebugFrontEnd("main", 0, 1); dir.DebugCareerShow("Hub"); dir.DebugRender(1f / 60);
                dir.DebugFrontEnd("main", 0, 1);
                for (int k = 0; k < 400 && (dir.DebugLooksAhead.ready > 0 || dir.DebugLooksAhead.busy); k++) { dir.DebugRender(1f / 60); System.Threading.Thread.Sleep(5); }
                left = Painted();
                Check(left == 0 && dir.DebugLooksAhead == (0, false), $"career: looks made ahead go when the player leaves the career ({left} textures)");
            }
            catch (Exception e) { Fail("build 007 create stage: " + e); }
            finally
            {
                dir.DebugLookLive = false;
                CareerEngine.DeleteSave();
                CareerEngine.SavePathOverride = null;
                cam.targetTexture = rt;
                if (tablet != null) { tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet); }
            }
        }

        /// <summary>No picture is read from disk in the middle of a fight, or when a fighter is picked: all of them are read behind the start screen, one by one.</summary>
        static void PicturesBuild007(OctagonFightDirector dir)
        {
            try
            {
                var h = dir.DebugHud; h.ReadAhead(true);
                var late = new List<string>(); int looked = 0;
                void Look(string what, UnityEngine.Object picture) { looked++; if (!h.DebugHeld(picture)) late.Add(what); }
                foreach (var f in dir.Data.fighters)
                {
                    Look(f.name + ", portrait", h.Portrait(f)); Look(f.name + ", full body", h.Pose(f));
                }
                for (int round = 2; round <= 5; round++) Look("the card for round " + round, Resources.Load<Texture2D>("Octagon/UI/Cards/card_" + round));
                Check(late.Count == 0 && looked >= 32, $"all {looked} pictures of the fighters and the round cards are read ahead, none in the middle of a fight" + (late.Count > 0 ? " (missing: " + string.Join("; ", late) + ")" : ""));
            }
            catch (Exception e) { Fail("build 007 pictures: " + e); }
        }

        /// <summary>The frame in which the versus screen turns into the walkout, or into training, shows the fighters in their first pose. (They stood there for a frame
        /// with their arms stretched out, the way they were modelled. The tests had only ever looked at the frames after it; a robot playing the app saw it.)</summary>
        static void FirstPictureBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            try
            {
                foreach (var (mode, words) in new[] { (0, "walkout"), (1, "training") })
                {
                    dir.DebugFrontEnd("vs", 0, 1); dir.DebugVersusOver(mode);
                    string bad = "";
                    for (int i = 0; i < 2; i++)
                    {
                        var v = dir.DebugView(i);
                        Vector3 l = v.Bone(HumanBodyBones.LeftHand).position - v.Bone(HumanBodyBones.LeftUpperArm).position, r = v.Bone(HumanBodyBones.RightHand).position - v.Bone(HumanBodyBones.RightUpperArm).position;
                        if (Vector3.Dot(l.normalized, r.normalized) < -.9f && Mathf.Abs(l.normalized.y) < .3f) bad += $"fighter {i} has the arms stretched out; ";
                    }
                    bool on = mode == 0 ? dir.DebugInWalkout && dir.DebugWalkPart == 0 && CombatGeometry.Flat(dir.DebugView(0).root.position).magnitude > 5f : dir.DebugFrontEndScreen == "" && !dir.DebugInWalkout;
                    string texts = dir.DebugHud.DebugTextProblems();
                    Check(on && bad.Length == 0 && texts.Length == 0, $"the very first picture after the versus screen ({words}): everybody in their pose and place ({bad}{texts}red corner {CombatGeometry.Flat(dir.DebugView(0).root.position).magnitude:0.0} m from the middle of the cage)");
                    ReadScene(cam, rt); Shot(cam, rt, "13f_first_" + words);
                }
            }
            catch (Exception e) { Fail("build 007 first picture: " + e); }
            finally { dir.DebugFrontEnd("main", 0, 1); }
        }

        /// <summary>Letters are drawn when a size is used for the first time, into one picture per font; when that is full, all of them are drawn again in a larger one, and the
        /// game stands still meanwhile. A walk through the screens at an iPhone's resolution counts how often that happens and what it costs.</summary>
        static void LettersBuild007(OctagonFightDirector dir, Camera cam)
        {
            var phone = new RenderTexture(2556, 1179, 24, RenderTextureFormat.ARGB32);
            int again = 0; var said = new List<string>(); double all = 0, worst = 0;
            Action<Font> count = _ => again++;
            string Size(Font f) { var t = f.material.mainTexture; return t != null ? t.width + " x " + t.height : "none"; }
            CareerEngine.SavePathOverride = CareerTestSave; CareerEngine.DeleteSave();
            Font.textureRebuilt += count;
            try
            {
                cam.targetTexture = phone; dir.DebugAttachHud(); cam.Render();
                Info($"letters: the canvas draws {dir.DebugHud.RootCanvas.scaleFactor:0.00} pixels a unit; after the start: titles {Size(OctagonFonts.Display)}, text {Size(OctagonFonts.Body)}");
                var clock = new System.Diagnostics.Stopwatch();
                void Show(string name, Action act)
                {
                    int n = again; clock.Restart(); act(); double set = clock.Elapsed.TotalMilliseconds;
                    Canvas.ForceUpdateCanvases(); double ms = clock.Elapsed.TotalMilliseconds - set; all += ms; worst = Math.Max(worst, ms);
                    said.Add($"{name} {set:0} + {ms:0} ms{(again > n ? " (" + (again - n) + " x drawn again)" : "")}");
                }
                for (int round = 0; round < 2; round++)
                {
                    said.Clear(); all = worst = 0; int before = again;
                    Show("title", () => dir.DebugFrontEnd("title", 0, 1));
                    Show("menu", () => dir.DebugFrontEnd("main", 0, 1));
                    Show("settings", () => dir.DebugHudAction("settings"));
                    Show("select", () => dir.DebugFrontEnd("select", 0, 1));
                    for (int k = 0; k < dir.Data.fighters.Length; k++) { int f = k; Show("pick " + f, () => { dir.DebugHudAction("pick-" + f); dir.DebugHudAction("side"); }); }
                    Show("versus", () => dir.DebugFrontEnd("vs", 0, 1));
                    Show("versus 2", () => dir.DebugFrontEnd("vs", 3, 5));
                    Show("walkout", () => { dir.DebugStartFight(0, 0, 1, true); if (dir.DebugWalkPart >= 0) dir.DebugRampWalkout(0, 2f, 1f / 30); });
                    Show("tape", () => { if (dir.DebugWalkPart >= 0) dir.DebugRampWalkout(2, 2.4f, 1f / 30); });
                    Show("fight", () => { dir.DebugStartFight(0, 0, 1); dir.DebugRender(1f / 30); });
                    foreach (string shout in new[] { "JAB", "COUNTER!", "ROCKED!", "KNOCKDOWN", "TAKEDOWN" }) Show(shout, () => { dir.DebugHud.Callout(shout, Color.white); dir.DebugRender(1f / 30); });
                    Show("training", () => { dir.DebugStartFight(1, 0, 1); dir.DebugRender(1f / 30); });
                    Show("pause", () => dir.DebugPause());
                    CareerEngine.DeleteSave();
                    Show("create", () => { dir.DebugFrontEnd("main", 0, 1); dir.DebugCareerOpen(); });
                    Show("skills", () => dir.DebugCareerShow("Attributes"));
                    Show("career", () => dir.DebugCareerCreate(new CareerCreateSpec { first = "Ray", last = "Novak" }, 11));
                    foreach (string page in new[] { "Hub", "Train", "Rankings", "Skills", "News" }) Show(page.ToLowerInvariant(), () => dir.DebugCareerShow(page));
                    dir.DebugFrontEnd("main", 0, 1);
                    Info($"letters, walk {round + 1}: {all:0} ms for the canvases, the longest {worst:0} ms, {again - before} times all letters again; titles {Size(OctagonFonts.Display)}, text {Size(OctagonFonts.Body)}: " + string.Join(", ", said));
                }
            }
            catch (Exception e) { Fail("build 007 letters: " + e); }
            finally
            {
                Font.textureRebuilt -= count;
                CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null;
                dir.DebugFrontEnd("main", 0, 1);
                cam.targetTexture = null; phone.Release(); UnityEngine.Object.DestroyImmediate(phone);
            }
        }

        /// <summary>The long lists of career mode under a thumb, on an iPhone with a notch (room for nine or ten rows): a swipe scrolls and presses nothing, the list rolls
        /// out and settles on a row, every row can be reached, a tap still presses, and BACK and the button that goes on never leave the screen. (There were only
        /// two small buttons to scroll with, and hair, shorts and BACK were out of sight.)</summary>
        static void ListBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var h = dir.DebugHud; var canvas = h.RootCanvas; var area = OctagonHud.DebugSafeArea; var device = h.Device;
            CareerEngine.SavePathOverride = CareerTestSave; CareerEngine.DeleteSave();
            void Finger(Vector2 p, int phase) { h.DebugFingers = new List<(int, Vector2, int)> { (7, p, phase) }; h.ProcessPointers(); }
            void Away() { h.DebugFingers = new List<(int, Vector2, int)>(); h.ProcessPointers(); }
            int RowOf(string words) => Array.FindIndex(h.DebugCareerRows(), r => r.StartsWith(words));
            string Choices() => JsonUtility.ToJson(dir.DebugCareerSpec);
            try
            {
                OctagonHud.DebugSafeArea = _ => NotchArea(2.2f); h.Device = PromptDevice.Touch;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.ForceUpdateCanvases(); h.UpdateSafeArea(true);
                dir.DebugCareerCreate(new CareerCreateSpec { first = "Ray", last = "Novak" }, 11);
                // the main page of a career has ten rows: all of them on one screen
                dir.DebugCareerShow("Hub"); h.UpdateCareer(.02f);
                {
                    float unit = h.DebugCanvasScale, step = (h.DebugCareerRowAt(0).y - h.DebugCareerRowAt(1).y) / unit; string[] rows = h.DebugCareerRows();
                    Check(rows.Length == dir.DebugCareerIds.Count && step >= 46f, $"career: the whole week fits on an iPhone with a notch ({rows.Length} of {dir.DebugCareerIds.Count} rows, {step:0.0} units apart, the last one {rows[rows.Length - 1]})");
                }
                foreach (var (page, on) in new[] { ("Create", "NEXT: "), ("Attributes", "START "), ("Train", ""), ("Skills", "") })
                {
                    dir.DebugCareerShow(page); h.UpdateCareer(.02f);
                    int all = dir.DebugCareerIds.Count, first = h.DebugCareerRows().Length; var seen = new HashSet<string>(); string before = Choices(), bad = ""; float row = 50f * h.DebugCanvasScale;
                    if (page == "Create") Check(RowOf("HAIR") >= 0 && RowOf("SHORTS") >= 0, "create a fighter (iPhone with a notch): hair and shorts are in view without scrolling (" + string.Join(", ", h.DebugCareerRows()) + ")");
                    void Look()
                    {
                        var rows = h.DebugCareerRows(); foreach (var r in rows) seen.Add(r);
                        if (rows.Length != first || !rows[rows.Length - 1].StartsWith("BACK") || !rows[rows.Length - 2].StartsWith(on)) bad = "lost the way out: " + string.Join(", ", rows);
                        if (dir.DebugCareerScreen != page) bad = "a swipe pressed something: " + dir.DebugCareerScreen;
                    }
                    void Swipe(float rows)
                    {
                        Vector2 at = h.DebugCareerRowAt(rows > 0 ? 5 : 1); Finger(at, 0); Look();
                        for (int s = 1; s <= 12; s++) { Finger(at + new Vector2(s, rows * row * s / 12f), 1); Look(); }
                        Finger(at + new Vector2(12, rows * row), 2); Away(); Look();
                        for (int k = 0; k < 120; k++) { h.UpdateCareer(1f / 60); Look(); }
                        if (Mathf.Abs(h.DebugCareerScrollAt - Mathf.Round(h.DebugCareerScrollAt)) > .001f || Mathf.RoundToInt(h.DebugCareerScrollAt) != h.CareerFirstRow) bad = $"stands between two rows ({h.DebugCareerScrollAt:0.00})";
                    }
                    Look(); Swipe(3.4f);
                    bool moved = h.CareerFirstRow > 0;
                    for (int k = 0; k < 5; k++) Swipe(4f);
                    bool down = h.CareerFirstRow == all - first;
                    for (int k = 0; k < 6; k++) Swipe(-4f);
                    bool up = h.CareerFirstRow == 0;
                    if (Choices() != before) bad = "a swipe changed a choice";
                    Check(first < all && moved && down && up && seen.Count == all && bad.Length == 0, $"career list ({page}): {first} of {all} rows on the screen, a swipe brings the others and presses nothing, BACK stays ({seen.Count} seen{(bad.Length > 0 ? "; " + bad : "")}{(moved && down && up ? "" : $"; moved {moved}, to the end {down}, and back {up}")})");
                }
                // a quick flick rolls on when the thumb has left, and a thumb on the rolling list stops it without pressing anything
                dir.DebugCareerShow("Create"); h.UpdateCareer(.02f);
                {
                    string before = Choices(); float row = 50f * h.DebugCanvasScale; Vector2 at = h.DebugCareerRowAt(5);
                    void Flick() { Finger(at, 0); for (int s = 1; s <= 8; s++) Finger(at + new Vector2(0, s * row * .25f), 1); Finger(at + new Vector2(0, 2f * row), 2); Away(); }
                    Flick(); float left = h.DebugCareerScrollAt; for (int k = 0; k < 120; k++) { h.UpdateCareer(1f / 60); Away(); }
                    float rolled = h.DebugCareerScrollAt; int focus = h.CareerFocus;
                    Check(left < 2f && rolled >= left + 2f && focus == 0, $"career list: a flick rolls on when the thumb has left (from row {left:0.0} to {rolled:0.0}), and the choice in red stays the one (row {focus})");
                    for (int s = 0; s < 4; s++) { Finger(at - new Vector2(0, 3 * row), 0); for (int k = 1; k <= 8; k++) Finger(at - new Vector2(0, (3 + k * .5f) * row), 1); Finger(at - new Vector2(0, 7 * row), 2); Away(); for (int k = 0; k < 90; k++) h.UpdateCareer(1f / 60); }
                    Flick(); for (int k = 0; k < 4; k++) h.UpdateCareer(1f / 60);
                    float rolling = h.DebugCareerScrollAt; Finger(at, 0); Finger(at, 1); for (int k = 0; k < 20; k++) h.UpdateCareer(1f / 60); float held = h.DebugCareerScrollAt; Finger(at, 2); Away(); for (int k = 0; k < 60; k++) h.UpdateCareer(1f / 60);
                    Check(Mathf.Abs(held - rolling) < .01f && Mathf.Abs(h.DebugCareerScrollAt - held) <= .51f && h.CareerFocus == 0 && Choices() == before && dir.DebugCareerScreen == "Create",
                        $"career list: a thumb on the rolling list stops it and presses nothing (at {rolling:0.0}, held at {held:0.0}, rests at {h.DebugCareerScrollAt:0.0})");
                }
                // keys still bring the row they are on into view
                dir.DebugCareerNav(1); bool there = false; foreach (var r in h.DebugCareerRows()) there |= r == "BACK"; dir.DebugCareerNav(-1); dir.DebugCareerNav(-1);
                Check(there && h.CareerFirstRow == 0 && h.CareerFocus == 1, $"career list: the keys bring their row into view (row {h.CareerFocus}, the list from {h.CareerFirstRow})");
                // and a tap is still a tap
                dir.DebugCareerShow("Train"); h.UpdateCareer(.02f);
                Vector2 back = h.DebugCareerRowAt(RowOf("BACK")); Finger(back, 0); Finger(back + new Vector2(2, 4) * h.DebugCanvasScale, 1); Finger(back + new Vector2(2, 4) * h.DebugCanvasScale, 2); Away();
                Check(dir.DebugCareerScreen == "Hub", $"career list: a tap on BACK goes back ({dir.DebugCareerScreen})");
                // a look at it, with the fighter beside the list: at rest, and in the middle of a swipe
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render(); dir.DebugCareerShow("Hub"); dir.DebugRender(1f / 30); dir.DebugRender(1f / 30);
                ReadScene(cam, rt); Shot(cam, rt, "26n_hub_iphone");
                CareerEngine.DeleteSave(); dir.DebugFrontEnd("main", 0, 1); dir.DebugCareerOpen();
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                for (int k = 0; k < 45; k++) dir.DebugRender(1f / 30);
                Check(dir.DebugCareerScreen == "Create" && dir.DebugStageOn, "create a fighter (iPhone with a notch): the fighter stands beside the list");
                ReadScene(cam, rt); Shot(cam, rt, "26l_create_iphone");
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.ForceUpdateCanvases(); h.UpdateSafeArea(true);
                { Vector2 at = h.DebugCareerRowAt(6); float row = 50f * h.DebugCanvasScale; Finger(at, 0); for (int s = 1; s <= 10; s++) Finger(at + new Vector2(0, s * row * .24f), 1); }
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render(); dir.DebugRender(1f / 30);
                ReadScene(cam, rt); Shot(cam, rt, "26m_create_swipe");
                Away();
            }
            catch (Exception e) { Fail("build 007 career lists: " + e); }
            finally
            {
                h.DebugFingers = null; h.Device = device; OctagonHud.DebugSafeArea = area;
                cam.targetTexture = rt; h.AttachToCamera(cam);
                CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null;
                dir.DebugFrontEnd("main", 0, 1);
            }
        }

        /// <summary>The free part of an iPhone held sideways (59 of its 852 points on either side belong to the notch and the round corners, 21 of 393 to the
        /// home bar) and of an iPad (no notch; the home bar takes 20 of 834).</summary>
        static Rect NotchArea(float aspect) => aspect > 1.9f ? Rect.MinMaxRect(59f / 852f, 21f / 393f, 1f - 59f / 852f, 1f) : Rect.MinMaxRect(0f, 20f / 834f, 1f, 1f);

        /// <summary>"-labMoves tablet": the main screens on a 4:3 tablet, to look at (tablet_*.png).</summary>
        static void TabletTour(OctagonFightDirector dir, Camera cam)
        {
            var h = dir.DebugHud;
            var tablet = new RenderTexture(1066, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            try
            {
                cam.targetTexture = tablet; h.AttachToCamera(cam); cam.Render(); hudRef = h;
                void Take(string name, int frames = 20)
                {
                    for (int k = 0; k < frames; k++) dir.DebugRender(1f / 30);
                    h.AttachToCamera(cam); cam.Render(); ReadScene(cam, tablet); Shot(cam, tablet, "tablet_" + name);
                }
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch;
                foreach (var screen in new[] { "main", "select", "vs" }) { dir.DebugFrontEnd(screen, 0, 1); Take(screen); }
                dir.DebugStartFight(0, 0, 1, true);
                if (dir.DebugWalkPart >= 0)
                {
                    for (int k = 0; k < 20; k++) dir.DebugRampWalkout(0, 1.2f + k / 30f, 1f / 30);
                    h.AttachToCamera(cam); cam.Render(); ReadScene(cam, tablet); Shot(cam, tablet, "tablet_walkout");
                    for (int k = 0; k < 20; k++) dir.DebugRampWalkout(2, 1.6f + k / 30f, 1f / 30);
                    h.AttachToCamera(cam); cam.Render(); ReadScene(cam, tablet); Shot(cam, tablet, "tablet_tape");
                }
                dir.DebugStartFight(0, 0, 1); h.ShowScreen("fight"); Settle(dir, 1.4f);
                for (int k = 0; k < 40; k++) { dir.Sim.Tick(default, default); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                h.UpdateFight(dir.Sim, 1f / 30, false, "");
                Take("fight", 2);
                dir.DebugHudAction("layout"); Take("layout", 4);
                h.CancelTouchLayout();
                Pass("tablet tour: pictures taken");
            }
            catch (Exception e) { Fail("tablet tour: " + e); }
            finally { h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard; hudRef = null; cam.targetTexture = null; tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet); }
        }

        /// <summary>Build 007 pause screen and what surrounds it: the CONTROLS button, the help for each device on a phone and on a
        /// 4:3 tablet, the app going to the background, the training tips, and the ground state a replay gets.</summary>
        static void PauseBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, int ia, int ib)
        {
            var h = dir.DebugHud;
            string prevTouch = PlayerPrefs.GetString("octagon.touch", "");
            RenderTexture tablet = null, oldPhone = null;
            try
            {
                PlayerPrefs.DeleteKey("octagon.touch");
                h.DebugReloadTouchLayout();
                dir.DebugStartFight(1, ia, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch;
                h.ShowScreen("fight");
                Settle(dir, 1.4f);

                // CONTROLS in the settings and the pause menu: it flipped between two layouts, so one tap lost the Strike Wheel
                var seen = new List<string>();
                for (int k = 0; k < OctagonHud.Schemes.Length; k++) { dir.DebugHudAction("controls"); seen.Add(h.SchemeId); }
                Check(seen.Distinct().Count() == OctagonHud.Schemes.Length && h.SchemeId == "wheel", "controls: the CONTROLS button goes through all four layouts and back (" + string.Join(", ", seen) + ")");
                h.DebugLatchLevel();
                dir.DebugStartFight(1, ia, ib);
                Check(!h.LevelLatched, "controls: a new fight starts with LEVEL off");
                Settle(dir, 1.4f);

                // training shows what to try
                for (int k = 0; k < 3; k++) { dir.DebugRender(1f / 30); h.UpdateFight(dir.Sim, 1f / 30, true, dir.DebugTrainingText); }
                Check(dir.DebugTrainingText.Contains("TRY THIS") && !dir.DebugTrainingText.Contains("R = reset"), "training: a tip on the new moves, and no keyboard keys on a phone");
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render(); ReadScene(cam, rt);
                Shot(cam, rt, "12g_training_tip");

                // watching two CPU fighters on a phone: nothing to press, so nothing over the picture
                dir.DebugStartFight(4, ia, ib); h.ShowScreen("fight");
                bool bare = !h.TouchControlsVisible;
                dir.Sim.DebugStartTakedown(0);
                for (int k = 0; k < 130; k++) { dir.Sim.Tick(default, default); dir.Sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                Check(bare && h.HelpPlateWidth == 0 && dir.Sim.f[0].mode == FighterMode.Ground, "watching CPU against CPU: no touch buttons and no help line over the fight");
                ReadScene(cam, rt); Shot(cam, rt, "12j_watching");
                dir.DebugStartFight(1, ia, ib); h.ShowScreen("fight");
                Check(h.TouchControlsVisible, "a fight of your own has the touch buttons back");
                Settle(dir, 1.4f);

                // a phone call in the middle of a fight
                dir.DebugAppToBackground();
                bool waits = h.CurrentScreen == "pause";
                dir.DebugHudAction("resume");
                Check(waits && h.CurrentScreen == "fight", "phone: the fight waits on the pause screen when the app goes to the background, and RESUME goes on");

                // the pause screen in every device's words, on a phone and on a 4:3 tablet
                tablet = new RenderTexture(1066, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                foreach (var (device, target, scheme, name) in new[]
                {
                    (PromptDevice.Touch, rt, "wheel", "12c_pause_touch"), (PromptDevice.Touch, rt, "swipe", "12c_pause_swipe"), (PromptDevice.Gamepad, rt, "wheel", "12d_pause_gamepad"),
                    (PromptDevice.Keyboard, rt, "wheel", "12_pause_keyboard"), (PromptDevice.Touch, tablet, "wheel", "12e_pause_tablet"), (PromptDevice.Keyboard, tablet, "wheel", "12f_pause_tablet_keyboard"),
                })
                {
                    h.SetScheme(scheme); h.Device = device;
                    cam.targetTexture = target; h.AttachToCamera(cam); cam.Render();
                    dir.DebugPause();
                    dir.DebugRender(1f / 30);
                    string bad = h.DebugPauseProblems();
                    Check(bad.Length == 0, $"pause screen ({device}, {scheme}, {(target == tablet ? "4:3 tablet" : "phone")}): menu and help side by side inside the screen" + (bad.Length > 0 ? " (" + bad + ")" : ""));
                    ReadScene(cam, target); Shot(cam, target, name);
                }
                h.SetScheme("wheel");

                // the fight bars and fighter select keep clear of each other on every shape
                oldPhone = new RenderTexture(1422, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                foreach (var target in new[] { tablet, oldPhone, rt })
                {
                    string shape = target == tablet ? "4:3 tablet" : target == oldPhone ? "16:9 phone" : "phone";
                    cam.targetTexture = target; h.AttachToCamera(cam); cam.Render();
                    dir.DebugStartFight(0, ia, ib); dir.DebugRender(1f / 30);
                    string bad = h.DebugLayoutProblems();
                    Check(bad.Length == 0, $"fight screen ({shape}): the bars and the clock keep clear of each other" + (bad.Length > 0 ? " (" + bad + ")" : ""));
                    dir.DebugFrontEnd("select", ia, ib); dir.DebugRender(1f / 30);
                    bad = h.DebugLayoutProblems();
                    Check(bad.Length == 0, $"fighter select ({shape}): panels, photos and buttons keep clear of each other" + (bad.Length > 0 ? " (" + bad + ")" : ""));
                    string end = target == tablet ? "tablet" : target == oldPhone ? "16_9" : "phone";
                    ReadScene(cam, target); Shot(cam, target, "12h_select_" + end);
                    foreach (var (id, words) in new[] { ("main", "main menu"), ("vs", "versus screen") })
                    {
                        dir.DebugFrontEnd(id, ia, Array.FindIndex(dir.Data.fighters, f => f.id == "ben"), id == "vs");
                        var lens = dir.DebugFightCamera; lens.menuTurn = .5f; lens.Snap();
                        for (int k = 0; k < 30; k++) dir.DebugRender(1f / 30, id == "main");
                        bad = h.DebugLayoutProblems();
                        Check(bad.Length == 0, $"{words} ({shape}): nothing lies over anything else" + (bad.Length > 0 ? " (" + bad + ")" : ""));
                        ReadScene(cam, target); Shot(cam, target, $"12i_{id}_{end}");
                        if (id != "main") continue;

                        // wherever the camera swings, both fighters stand in the part of the screen the menu leaves free
                        Rect open = h.MenuStageArea(cam.aspect); float left = 9f, right = -9f, up = -9f, low = 9f;
                        for (int k = 0; k < 12; k++)
                        {
                            lens.menuTurn = k * Mathf.PI / 6f; lens.Snap(); dir.DebugRender(1f / 30, true);
                            if (target == rt && k % 3 == 0) { ReadScene(cam, target); Shot(cam, target, "12l_menu_swing_" + k / 3); }
                            foreach (var v in dir.Views)
                                foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                                {
                                    Vector3 p = cam.WorldToViewportPoint(v.Bone(bone).position);
                                    left = Mathf.Min(left, p.x); right = Mathf.Max(right, p.x); low = Mathf.Min(low, p.y);
                                    if (bone == HumanBodyBones.Head) up = Mathf.Max(up, p.y);
                                }
                        }
                        Check(left > open.xMin && right < open.xMax && low > .03f && up < .74f,
                            $"main menu ({shape}): both fighters stand clear of the menu and the main event wherever the camera swings (across {left:0.00}-{right:0.00} of {open.xMin:0.00}-{open.xMax:0.00}, feet {low:0.00}, heads {up:0.00} under 0.74)");
                        // however the two of them circle, neither one hides the other
                        var pair = dir.Sim.f; Vector3 pa = pair[0].pos, pb = pair[1].pos; float apart = 180f, far = 0f;
                        for (int k = 0; k < 24; k++)
                        {
                            var to = Quaternion.AngleAxis(k * 15f, Vector3.up) * Vector3.right * 1.1f;
                            pair[0].pos = -to; pair[1].pos = to;
                            lens.menuTurn = k * 2.4f; lens.Snap(); dir.DebugRender(1f / 30, true);
                            Vector3 at = cam.transform.position, da = CombatGeometry.Flat(pair[0].pos - at), db = CombatGeometry.Flat(pair[1].pos - at);
                            apart = Mathf.Min(apart, Vector3.Angle(da, db)); far = Mathf.Max(far, Vector3.Angle(CombatGeometry.Flat(at), Vector3.back));
                        }
                        pair[0].pos = pa; pair[1].pos = pb;
                        Check(apart > 14f && far < 95f, $"main menu ({shape}): neither fighter hides the other, whichever way they stand (at least {apart:0} degrees apart, the camera at most {far:0} degrees from the front)");
                        dir.DebugHudAction("settings"); dir.DebugRender(1f / 30, true);
                        bad = h.DebugLayoutProblems();
                        Check(dir.DebugSettingsOpen && bad.Length == 0, $"settings ({shape}): they lie over no button of the menu" + (bad.Length > 0 ? " (" + bad + ")" : ""));
                        ReadScene(cam, target); Shot(cam, target, $"12k_settings_{end}");
                        dir.DebugHudAction("settings");
                    }
                    NamesFit(dir, h, shape, () => { ReadScene(cam, target); Shot(cam, target, "12m_name_card_" + end); });
                }
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();

                // a replay moves like the fight did
                h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard;
                dir.DebugStartFight(0, ib, ia);
                Settle(dir, 1.0f);
                var sim = dir.Sim;
                sim.DebugStartTakedown(0);
                Drive(dir, 110, t => default, null);
                if (sim.ground == null) Fail("replay: the takedown did not reach the ground");
                else
                {
                    var g = sim.ground;
                    g.position = GroundPosition.Mount; g.passTime = g.timer; g.effort = .8f;
                    dir.DebugProcessEvents();
                    var rec = dir.DebugRecordedGround;
                    Check(rec != null && rec != g && rec.position == g.position && rec.timer == g.timer && rec.passTime == g.passTime && rec.effort == g.effort && rec.lastStrike == g.lastStrike,
                        "replay: the recording keeps the bridges, the escapes and the pass to mount");
                }
            }
            catch (Exception e) { Fail("build 007 pause: " + e); }
            finally
            {
                if (string.IsNullOrEmpty(prevTouch)) PlayerPrefs.DeleteKey("octagon.touch"); else PlayerPrefs.SetString("octagon.touch", prevTouch);
                h.DebugReloadTouchLayout();
                h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard;
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                if (tablet != null) { tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet); }
                if (oldPhone != null) { oldPhone.Release(); UnityEngine.Object.DestroyImmediate(oldPhone); }
            }
        }

        /// <summary>Every name in every place that shows one: the whole roster in both corners, and the longest name a player can type (16 letters each for
        /// the first and the last name). A long one has to get smaller letters, not a second line over the words below it.</summary>
        static void NamesFit(OctagonFightDirector dir, OctagonHud h, string shape, Action picture)
        {
            var bad = new StringBuilder(); int looks = 0;
            void Look(string where) { looks++; string b = h.DebugTextProblems(); if (b.Length > 0 && bad.Length < 700) bad.Append(where).Append(": ").Append(b); }
            var roster = dir.Data.fighters;
            FighterDef Typed(FighterDef from, string first, string last)
            {
                var d = JsonUtility.FromJson<FighterDef>(JsonUtility.ToJson(from)); d.Style = from.Style; d.Stance = from.Stance;
                d.name = last; d.fullName = first + " " + last; d.nickname = "THE UNSTOPPABLE"; d.weightClass = "Women's Strawweight"; d.record = "20-10-1";
                return d;
            }
            var all = roster.Concat(new[] { Typed(roster[0], "MAXIMILIAN-JAMES", "WASHINGTON-SMITH"), Typed(roster[1], "CHRISTOPHER-JOHN", "MONTGOMERY-BROWN") }).ToArray();
            var stats = new[] { new OctagonHud.Stat("HEAD · BODY · LEG", "101·102·103", "101·102·103", 1, 1), new OctagonHud.Stat("CONTROL TIME", "200s", "200s", 1, 1) };
            for (int i = 0; i < roster.Length; i++)
            {
                dir.DebugFrontEnd("select", i, (i + 1) % roster.Length); dir.DebugRender(1f / 30); h.DebugLayoutProblems(); Look("select, " + roster[i].name);
                dir.DebugFrontEnd("main", i, (i + 1) % roster.Length); dir.DebugRender(1f / 30, true); Look("main menu, " + roster[i].name);
            }
            dir.DebugStartFight(0, 0, 1);
            FighterDef was0 = dir.Sim.f[0].def, was1 = dir.Sim.f[1].def;
            for (int i = 0; i < all.Length; i++)
            {
                FighterDef red = all[i], blue = all[(i + 1) % all.Length];
                string who = red.name + " vs " + blue.name;
                h.SetVersus(red, blue, "MAIN EVENT", "McMORRAN ARENA\nPORT HURON, MICHIGAN\nFIGHT NIGHT · 3 ROUNDS"); h.ShowScreen("vs"); h.DebugLayoutProblems(); Look("versus, " + who);
                h.SetTale(red, blue, "MOTOR CITY MMA  ·  FIGHT NIGHT  ·  McMORRAN ARENA, PORT HURON", "OPEN WEIGHT MAIN EVENT  ·  3 ROUNDS"); h.ShowScreen("tale");
                for (int part = 0; part < 3; part++)
                {
                    h.UpdateWalkout(part, 2.2f, 4.4f); Look((part == 2 ? "tale of the tape, " : "walkout card, ") + who);
                    if (part == 1 && blue.id == "justus") picture();
                }
                dir.Sim.f[0].def = red; dir.Sim.f[1].def = blue;
                h.ShowScreen("fight"); h.UpdateFight(dir.Sim, 1f / 30, false, ""); Look("fight bars, " + who);
                h.SetBreakStats("END OF ROUND 1", red.name, blue.name, stats, "JUDGES' CARDS THIS ROUND   10-9  ·  10-9  ·  9-10", "ROUND 2 IN 5"); h.ShowScreen("break"); Look("round break, " + who);
                h.SetResultsRich(red, null, red.name + " WINS", "SUBMISSION · REAR NAKED CHOKE  ·  ROUND 3  ·  1:29", red.name, blue.name, stats, ""); h.SetResultButtons("REMATCH", "rematch", "FIGHTER SELECT", "select");
                h.ShowScreen("results"); Look("results, " + who);
            }
            dir.Sim.f[0].def = was0; dir.Sim.f[1].def = was1;
            // training has a text of its own below the bars, where the hit counter and the fighter's state go too
            dir.DebugStartFight(1, 0, 1);
            h.ShowScreen("fight");
            foreach (bool gassed in new[] { false, true })
            {
                if (gassed) dir.Sim.f[0].stamina = dir.Sim.f[1].stamina = 0;
                h.Combo(0, 12); h.Combo(1, 12); h.UpdateFight(dir.Sim, 1f / 30, true, dir.DebugTrainingText); Look("training, a combo" + (gassed ? " while gassed" : ""));
            }
            h.Combo(0, 0); h.Combo(1, 0);
            Check(bad.Length == 0, $"names ({shape}): {all.Length} fighters in {looks} places, also the longest ones a player can type, and no words over other words" + (bad.Length > 0 ? " (" + bad + ")" : ""));
        }

        /// <summary>Build 007 touch: the Strike Wheel default, four presets without overlaps, the customizer, charge ring, counter glow.</summary>
        static bool Says(TouchState t, string id)
        {
            switch (id)
            {
                case "block": return t.block;
                case "jab": return t.jab;
                case "cross": return t.cross;
                case "hook": return t.hook;
                case "upper": return t.uppercut;
                case "kick": return t.kick;
                case "low": return t.lowKick;
                case "grab": return t.grapple;
                case "slip": return t.slip;
                case "level": return t.level;
            }
            return false;
        }

        /// <summary>Fingers on the glass, through the same code as on a phone: every button of every layout (both hands), the gaps between
        /// buttons, the stick, the sway pad, the body switch, holding a punch, dragging and pinching in the customizer, and the taps that
        /// skip. (The replay's "tap to skip" had never worked, and no test could notice.)</summary>
        static void FingerBuild007(OctagonHud h)
        {
            var canvas = h.RootCanvas;
            var mode = canvas.renderMode;
            float w = UnityEngine.Screen.width, ht = UnityEngine.Screen.height;
            void Touch(Vector2 p, int phase, int id = 7) { h.DebugFingers = new List<(int, Vector2, int)> { (id, p, phase) }; h.ProcessPointers(); }
            void Lift(Vector2 p) { Touch(p, 2); h.ReleaseLevel(); h.DebugFingers = new List<(int, Vector2, int)>(); h.ProcessPointers(); } // a tap on LEVEL stays on by design
            bool Any(TouchState t) { foreach (var id in OctagonHud.TouchIds) if (Says(t, id)) return true; return false; }
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                h.ShowScreen("fight");
                Canvas.ForceUpdateCanvases(); h.UpdateSafeArea(true); // this window has a shape of its own
                foreach (bool lefty in new[] { false, true })
                {
                    var wrong = new List<string>(); int presses = 0, gaps = 0;
                    foreach (var scheme in OctagonHud.Schemes)
                    {
                        h.SetScheme(scheme); h.DebugSetLefty(lefty); h.ReleaseLevel();
                        Canvas.ForceUpdateCanvases();
                        var at = new List<(string id, Vector2 c, float r)>();
                        foreach (var id in OctagonHud.TouchIds) if (h.DebugButton(id, out var c, out float r)) at.Add((id, c, r));
                        foreach (var b in at)
                        {
                            Touch(b.c, 0); presses++;
                            if (!Says(h.Touch, b.id)) wrong.Add($"{scheme}: {b.id} did not answer");
                            foreach (var o in at) if (o.id != b.id && Says(h.Touch, o.id)) wrong.Add($"{scheme}: {b.id} also pressed {o.id}");
                            Touch(b.c, 1);
                            if (b.id == "block" && !h.Touch.block || b.id == "jab" && (!h.Touch.jabHeld || h.Touch.jab)) wrong.Add($"{scheme}: holding {b.id} is not a hold");
                            Lift(b.c);
                            if (Any(h.Touch)) wrong.Add($"{scheme}: {b.id} stays down after the finger lifts");
                        }
                        if (scheme == "swipe") continue;
                        for (int i = 0; i < at.Count; i++)
                            for (int j = i + 1; j < at.Count; j++)
                            {
                                Vector2 d = at[j].c - at[i].c; float gap = d.magnitude - at[i].r - at[j].r;
                                if (gap < 1f || gap > 36f * h.DebugCanvasScale) continue;
                                Vector2 p = at[i].c + d.normalized * (at[i].r + gap * .5f);
                                if (lefty ? p.x > w * .58f : p.x < w * .42f) continue; // that side is the stick's
                                Touch(p, 0); gaps++;
                                if (!Any(h.Touch)) wrong.Add($"{scheme}: nothing between {at[i].id} and {at[j].id}");
                                Lift(p);
                            }
                    }
                    Check(wrong.Count == 0 && presses >= 30 && gaps >= 8, $"fingers, {(lefty ? "left" : "right")}-handed: {presses} button presses in four layouts and {gaps} touches between two buttons all land" + (wrong.Count > 0 ? " (" + string.Join("; ", wrong.GetRange(0, Mathf.Min(8, wrong.Count))) + ")" : ""));
                }
                h.SetScheme("wheel"); h.DebugSetLefty(false); Canvas.ForceUpdateCanvases();

                // the floating stick, then a flick on the sway pad, the body switch, and an empty part of the screen
                var thumb = new Vector2(w * .16f, ht * .3f);
                Touch(thumb, 0); Touch(thumb + new Vector2(70f * h.DebugCanvasScale, 0), 1);
                float push = h.Touch.stick.x; Lift(thumb);
                h.DebugButton("slip", out var slip, out _);
                int Flick(Vector2 d) { Touch(slip, 0); bool started = h.Touch.slip; Touch(slip + d * h.DebugCanvasScale, 1); int s = h.Touch.slipSteer; Lift(slip); return started ? s : 99; }
                int left = Flick(new Vector2(-40, 0)), right = Flick(new Vector2(40, 0)), pull = Flick(new Vector2(0, -40));
                h.DebugButton("level", out var lev, out _);
                Touch(lev, 0); Touch(lev, 2); h.DebugFingers = new List<(int, Vector2, int)>(); h.ProcessPointers();
                bool latched = h.LevelLatched && h.Touch.level; h.ReleaseLevel();
                Touch(new Vector2(w * .55f, ht * .62f), 0); bool nothing = !Any(h.Touch); Lift(new Vector2(w * .55f, ht * .62f));
                Check(push > .6f && left == -1 && right == 1 && pull == 2 && latched && nothing,
                    $"fingers: the stick ({push:0.00}), SLIP flicked left, right and down ({left}, {right}, {pull}), a tap on LEVEL stays on ({latched}), an empty spot does nothing ({nothing})");

                // the swipe pad: its how-to makes way while the name of a punch pops up under the finger, and comes back after it
                h.SetScheme("swipe"); h.ShowScreen("fight"); Canvas.ForceUpdateCanvases();
                var pad = h.DebugSwipePad(1f / 60); float howTo = pad.howTo;
                Touch(pad.at, 0); Touch(pad.at, 2); bool threw = h.Touch.jab;
                pad = h.DebugSwipePad(1f / 60); string over = h.DebugTextProblems(); float back = pad.howTo, named = pad.punch;
                for (int k = 0; k < 50; k++) pad = h.DebugSwipePad(1f / 60);
                Check(howTo > .8f && threw && named > .8f && back < .1f && over.Length == 0 && pad.howTo > .8f && pad.punch <= 0,
                    $"fingers: a tap on the swipe pad throws a jab ({threw}); its name ({named:0.0}) is not written over the how-to ({howTo:0.0}, {back:0.0}, {pad.howTo:0.0} afterwards{(over.Length > 0 ? "; " + over : "")})");
                h.SetScheme("wheel");

                // customizer: drag a button with one finger, pinch it with two
                h.ShowScreen("layout"); Canvas.ForceUpdateCanvases();
                h.DebugButton("jab", out var jab, out _);
                Vector2 was = h.TouchPosition("jab"); float size = h.TouchSize("jab");
                Touch(jab, 0); Touch(jab + new Vector2(-60, 40) * h.DebugCanvasScale, 1);
                Vector2 moved = h.TouchPosition("jab") - was; Touch(jab, 2);
                h.DebugButton("jab", out jab, out _);
                Vector2 two = jab + new Vector2(0, 160) * h.DebugCanvasScale;
                h.DebugFingers = new List<(int, Vector2, int)> { (7, jab, 0) }; h.ProcessPointers();
                h.DebugFingers = new List<(int, Vector2, int)> { (7, jab, 1), (8, two, 0) }; h.ProcessPointers();
                h.DebugFingers = new List<(int, Vector2, int)> { (7, jab, 1), (8, jab + new Vector2(0, 208) * h.DebugCanvasScale, 1) }; h.ProcessPointers();
                float grown = h.TouchSize("jab") / size;
                h.DebugFingers = new List<(int, Vector2, int)>(); h.ProcessPointers();
                h.ResetTouchLayout(); h.SaveTouchLayout();
                Check(Vector2.Distance(moved, new Vector2(-60, 40)) < 16f && grown > 1.2f && grown < 1.4f, $"fingers: the customizer drags a button ({moved}) and a pinch resizes it (x{grown:0.00})");

                // the walkout: a tap goes on, SKIP leaves
                h.ShowScreen("tale"); Canvas.ForceUpdateCanvases();
                Touch(new Vector2(w * .5f, ht * .4f), 0); bool tap = h.Touch.tap && !h.Touch.skipAll; Touch(new Vector2(w * .5f, ht * .4f), 2);
                bool there = h.DebugButton("skip", out var skip, out _);
                Touch(skip, 0); bool quiet = !h.Touch.tap; Touch(skip, 2); bool skips = h.Touch.skipAll;
                Check(tap && there && quiet && skips, $"fingers: on the walkout a tap goes to the next part ({tap}) and SKIP leaves ({skips})");
            }
            finally { h.DebugFingers = null; canvas.renderMode = mode; Canvas.ForceUpdateCanvases(); h.UpdateSafeArea(true); h.ShowScreen("fight"); }
        }

        static void TouchBuild007(OctagonFightDirector dir, Camera cam, RenderTexture rt, int ia, int ib)
        {
            var h = dir.DebugHud;
            string prevTouch = PlayerPrefs.GetString("octagon.touch", "");
            try
            {
                PlayerPrefs.DeleteKey("octagon.touch");
                h.DebugReloadTouchLayout();
                dir.DebugStartFight(1, ia, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch;
                h.ShowScreen("fight");
                Check(h.SchemeId == "wheel" && h.WheelPadVisible && h.TouchAnchor("level") == new Vector2(0, 0),
                    $"controls: a fresh install starts on the STRIKE WHEEL (scheme {h.SchemeId}, wheel pad {h.WheelPadVisible}, LEVEL on the stick side {h.TouchAnchor("level")})");

                // an older save moves to the new default once
                var old = new TouchLayoutData { version = 2, scheme = "swipe", scale = 1.1f, opacity = .8f };
                PlayerPrefs.SetString("octagon.touch", JsonUtility.ToJson(old));
                h.DebugReloadTouchLayout();
                Check(h.SchemeId == "wheel" && Mathf.Abs(h.Layout.scale - 1.1f) < .01f && Mathf.Abs(h.Layout.opacity - .8f) < .01f,
                    $"controls: an older save switches to the Strike Wheel once and keeps size and opacity ({h.SchemeId}, {h.Layout.scale:0.00}, {h.Layout.opacity:0.00})");
                PlayerPrefs.DeleteKey("octagon.touch");
                h.DebugReloadTouchLayout();

                Settle(dir, 1.5f);
                foreach (var scheme in OctagonHud.Schemes)
                {
                    h.SetScheme(scheme);
                    var bad = h.DebugTouchOverlaps();
                    Check(bad.Count == 0, $"controls: {OctagonHud.SchemeName(scheme)} preset has no overlapping or off-screen buttons" + (bad.Count > 0 ? " (" + string.Join("; ", bad) + ")" : ""));
                    for (int k = 0; k < 20; k++) dir.DebugRender(1f / 30);
                    ReadScene(cam, rt); // the first picture after a new scene is a dark one
                    Shot(cam, rt, "21_layout_" + scheme);
                }
                h.SetScheme("wheel");

                FingerBuild007(h);

                // charge ring and counter glow
                var sim = dir.Sim;
                Settle(dir, .95f);
                sim.Tick(new FighterCommand { cross = true, crossHeld = true }, default); sim.events.Clear();
                for (int k = 0; k < 20; k++) { sim.Tick(new FighterCommand { crossHeld = true }, default); sim.events.Clear(); h.UpdateFight(sim, FightSim.Dt, false, ""); dir.DebugRender(FightSim.Dt); }
                Check(sim.f[0].Charging && h.ChargeRingFill > .2f, $"controls: holding a punch fills a charge ring round its button (fill {h.ChargeRingFill:0.00}, charging {sim.f[0].Charging})");
                h.DebugHoldTouch("cross", true);
                Shot(cam, rt, "21b_charge_ring");
                h.DebugHoldTouch("cross", false);
                for (int k = 0; k < 40; k++) { sim.Tick(default, default); sim.events.Clear(); }
                Settle(dir, 1.4f);
                sim.f[0].counterWindow = .45f;
                for (int k = 0; k < 6; k++) h.UpdateFight(sim, 1f / 60, false, "");
                Check(h.CounterGlow > .9f, $"controls: the punch buttons glow gold in a counter window ({h.CounterGlow:0.00})");
                dir.DebugRender(1f / 30);
                Shot(cam, rt, "21c_counter_glow");
                sim.f[0].counterWindow = 0;

                // on the mat the help line names the buttons, on its own plate between the stick and the punches
                sim.DebugStartTakedown(0);
                for (int k = 0; k < 130; k++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                h.UpdateFight(sim, 1f / 60, false, "");
                Check(h.HelpLine.Contains("PASS") && h.HelpLine.Contains("ARMBAR") && h.HelpPlateWidth > 200f && h.HelpPlateWidth < 700f, $"controls: on the mat the help line adds what the buttons don't say ({h.HelpPlateWidth:0} units wide: {h.HelpLine})");
                ReadScene(cam, rt); Shot(cam, rt, "21e_touch_on_the_mat");
                string runsInto = "";
                for (int by = 0; by < 2; by++) // on top, then underneath
                {
                    if (by == 1) { Settle(dir, 1.4f); sim.DebugStartTakedown(1); for (int k = 0; k < 130; k++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(FightSim.Dt); } }
                    foreach (bool lefty in new[] { false, true })
                        foreach (var scheme in OctagonHud.Schemes)
                        {
                            h.SetScheme(scheme); h.DebugSetLefty(lefty); h.UpdateFight(sim, 1f / 60, false, "");
                            string hits = h.DebugHelpProblems();
                            if (hits != "") runsInto += $"{scheme}{(lefty ? " left-handed" : "")} \"{h.HelpLine}\": {hits}";
                            if (!lefty && by == 0 && scheme == "buttons") { dir.DebugRender(1f / 60); Shot(cam, rt, "21f_pro_arc_on_the_mat"); }
                        }
                    h.DebugSetLefty(false);
                }
                h.SetScheme("wheel");
                Check(runsInto == "", "controls: on the mat the help line keeps clear of the buttons in all four layouts, right- and left-handed" + (runsInto == "" ? "" : " (" + runsInto + ")"));
                HelpLines012(dir, h, cam, rt); // Build 012: half guard, side control, the fence and the back
                Settle(dir, 1.4f);

                // the customizer
                dir.DebugHudAction("layout");
                for (int k = 0; k < 4; k++) dir.DebugRender(1f / 30);
                Check(h.LayoutEditorVisible, "controls: the layout customizer opens with presets, size, opacity, left-handed, grid snap, haptics, reset, cancel and save");
                Shot(cam, rt, "21d_layout_customizer");
                h.SelectTouchButton(1);
                Vector2 before = h.TouchPosition("jab");
                h.MoveTouchButton(1, new Vector2(-60, 0));
                h.CancelTouchLayout();
                Check(Vector2.Distance(h.TouchPosition("jab"), before) < .5f && h.CurrentScreen != "layout", $"controls: CANCEL throws away the edit ({before} -> {h.TouchPosition("jab")})");
                h.ShowTouchControls = false; h.Device = PromptDevice.Keyboard;
            }
            catch (Exception e) { Fail("build 007 touch: " + e); }
            finally
            {
                if (string.IsNullOrEmpty(prevTouch)) PlayerPrefs.DeleteKey("octagon.touch"); else PlayerPrefs.SetString("octagon.touch", prevTouch);
                h.DebugReloadTouchLayout();
            }
        }
    }
}
