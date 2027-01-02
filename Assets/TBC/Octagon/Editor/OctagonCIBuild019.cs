using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 019: the overhaul

        static void Labs019(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("feet019")) { Feet019(dir, cam, rt); Lap("feet019"); }
            if (want("comfort019")) { Comfort019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("comfort019"); }
            if (want("save019")) { Save019(dir.Data); Lap("save019"); }
            if (want("danger019")) { Danger019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("danger019"); }
            if (want("warm019")) { Warm019(dir); Lap("warm019"); }
            if (want("coach019")) { Coach019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("coach019"); }
            if (want("teep019")) { Teep019(dir, cam, rt); Lap("teep019"); }
            if (want("qmark019")) { QuestionMark019(dir, cam, rt); Lap("qmark019"); }
            if (want("final019")) { Final019(dir, cam, rt); Lap("final019"); }
            if (want("camera019")) { Camera019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("camera019"); }
        }

        /// <summary>"-labMoves camera019": CAMERA close, normal, wide. The fighters get bigger in the picture as the camera comes in, and in every
        /// setting and at every distance apart the heads stay under the health bars and the feet in the picture (the tallest pair, TP and Justus).</summary>
        static void Camera019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var kept = KeepComfort();
            try
            {
                var data = dir.Data;
                int tp = Array.FindIndex(data.fighters, f => f.id == "tp"), justus = Array.FindIndex(data.fighters, f => f.id == "justus");
                var tall = new float[3]; bool inside = true; string how = "";
                foreach (int level in new[] { 0, 1, 2 })
                {
                    PlayerPrefs.SetInt("octagon.camera", level); Comfort.Load();
                    foreach (float apart in new[] { 1.1f, 2.0f, 3.2f })
                    {
                        dir.DebugStartFight(0, tp, justus);
                        foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                        dir.DebugAttachHud(); hudRef = dir.DebugHud;
                        Settle(dir, apart);
                        for (int k = 0; k < 75; k++) { Drive(dir, 1, _ => default, _ => default); dir.DebugRender(1f / 30); }
                        float top = 0f, bottom = 1f, height = 0f;
                        for (int i = 0; i < 2; i++)
                        {
                            var v = dir.DebugView(i);
                            var head = cam.WorldToViewportPoint(v.Bone(HumanBodyBones.Head).position + Vector3.up * .14f);
                            float feet = Mathf.Min(cam.WorldToViewportPoint(v.Bone(HumanBodyBones.LeftToes).position).y, cam.WorldToViewportPoint(v.Bone(HumanBodyBones.RightToes).position).y);
                            top = Mathf.Max(top, head.y); bottom = Mathf.Min(bottom, feet); height = Mathf.Max(height, head.y - feet);
                        }
                        bool ok = top < .86f && bottom > .0f;
                        inside &= ok;
                        if (apart == 2.0f) tall[level] = height;
                        how += $" [{Comfort.CameraLabel.Replace("CAMERA: ", "")} {apart:0.0} m: {height * 100:0}% tall, head at {top * 100:0}%, feet at {bottom * 100:0}%{(ok ? "" : " OUT")}]";
                        if (apart == 2.0f) Shot(cam, rt, "camera019_" + Comfort.CameraLabel.Replace("CAMERA: ", "").ToLowerInvariant());
                    }
                }
                Info("camera019:" + how);
                Check(tall[0] > tall[1] * 1.06f && tall[1] > tall[2] * 1.06f, $"camera019: CLOSE makes the fighters bigger and WIDE smaller (up close all three fill the frame to the health bars) (2 m apart: {tall[0] * 100:0}%, {tall[1] * 100:0}%, {tall[2] * 100:0}% of the picture's height)");
                Check(inside, "camera019: in every setting the heads stay under the health bars and the feet in the picture");
            }
            finally { RestoreComfort(kept); }
        }

        /// <summary>"-labMoves final019": the final round's grade: off in round 1, full two seconds into the last round, off in training.</summary>
        static void Final019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1);
            var sim = dir.Sim;
            Settle(dir, 2f);
            for (int k = 0; k < 90; k++) dir.DebugRender(1f / 30);
            float one = dir.DebugLook.FinalRoundNow;
            Shot(cam, rt, "final019_round1");
            sim.round = sim.config.rounds;
            for (int k = 0; k < 90; k++) dir.DebugRender(1f / 30);
            float last = dir.DebugLook.FinalRoundNow;
            Shot(cam, rt, "final019_final");
            Info($"final019: the grade in round 1 {one:0.00}, three seconds into round {sim.config.rounds} of {sim.config.rounds} {last:0.00}");
            Check(one < .01f && last > .99f, $"final019: the arena tightens up in the last round only ({one:0.00} then {last:0.00})");
            sim.round = 1;
            for (int k = 0; k < 150; k++) dir.DebugRender(1f / 30);
            Check(dir.DebugLook.FinalRoundNow < .01f, $"final019: and lets go in a new fight ({dir.DebugLook.FinalRoundNow:0.00})");

            // each fighter's own taunt and win pose
            var ids = dir.Data.fighters.Where(f => !f.trainingPartner).Select(f => f.id).ToArray();
            var taunts = ids.Select(AnimatedFighterRig.TauntOf).Distinct().Count();
            var wins = ids.Select(AnimatedFighterRig.WinOf).Distinct().Count();
            Info("final019: taunts and wins: " + string.Join(", ", ids.Select(i => i + " " + AnimatedFighterRig.TauntOf(i) + "/" + AnimatedFighterRig.WinOf(i))));
            Check(taunts == AnimatedFighterRig.Taunts.Length && wins == AnimatedFighterRig.Wins.Length, $"final019: the roster uses every taunt ({taunts}) and every win pose ({wins})");
            int who = Array.FindIndex(dir.Data.fighters, f => !f.trainingPartner && AnimatedFighterRig.WinOf(f.id) == "Victory__2");
            dir.DebugStartFight(0, who, who == 0 ? 1 : 0);
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
            Settle(dir, 2f);
            dir.Sim.f[0].mode = FighterMode.Victory; dir.Sim.f[0].modeTime = 0f;
            float lowest = 9f;
            var v = dir.DebugView(0);
            for (int k = 0; k < 60; k++)
            {
                dir.Sim.f[0].modeTime += 1f / 30; dir.DebugRender(1f / 30);
                lowest = Mathf.Min(lowest, v.Bone(HumanBodyBones.Hips).position.y);
                if (k == 40) Shot(cam, rt, "final019_win_" + dir.Data.fighters[who].id);
            }
            Check(lowest > .55f, $"final019: {dir.Data.fighters[who].id}'s win pose (Victory__2) plays standing, hips at least {lowest:0.00} m up (no collapsed pose)");
        }

        /// <summary>"-labMoves qmark019": the question mark kick. A feint and then KICK throws it (KICK alone or too late doesn't); for the first
        /// 60% of its windup it looks like the body kick to the CPU and to the eye; against CPU defenders it lands more often than the plain head
        /// kick; the CPU throws it after its own feints; and the shin stops on the head of every fighter.</summary>
        static void QuestionMark019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            string Thrown(Rig r, int who) => r.sim.f[who].move != null ? r.sim.f[who].move.id : "nothing";
            // feint a cross: CROSS, then BLOCK two ticks in (the feint), then KICK
            void Feint(Rig r) { r.Step(new FighterCommand { cross = true }, default); r.Step(default, default); r.Step(new FighterCommand { block = true }, default); r.Step(default, default); }
            {
                var r = new Rig(dist: 1.35f);
                Feint(r);
                Check(r.sim.f[0].mode == FighterMode.Neutral && r.sim.f[0].feintWindow > 0f, $"qmark019: the feint cancels the cross and opens the window ({r.sim.f[0].mode}, {r.sim.f[0].feintWindow:0.00} s)");
                r.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(r, 0) == "question_mark_kick", $"qmark019: feint, then KICK: the question mark kick ({Thrown(r, 0)})");
                bool early = false, late = false; float su = r.sim.f[0].Startup;
                for (int t = 0; t < 30 && r.sim.f[0].move != null; t++)
                {
                    if (r.sim.f[0].moveTime < su * .5f) early |= FightSim.Disguised(r.sim.f[0]);
                    if (r.sim.f[0].moveTime > su * .7f && r.sim.f[0].moveTime < su) late |= FightSim.Disguised(r.sim.f[0]);
                    r.Step(default, default);
                }
                Check(early && !late, $"qmark019: it looks like the body kick in the first half of the windup and like a head kick at the end (early {early}, late {late})");
                var plain = new Rig(dist: 1.35f);
                plain.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(plain, 0) == "body_kick", $"qmark019: KICK without a feint is still the body kick ({Thrown(plain, 0)})");
                var slow = new Rig(dist: 1.35f);
                Feint(slow); slow.Run(40);
                slow.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(slow, 0) == "body_kick", $"qmark019: KICK two thirds of a second after the feint is the body kick again ({Thrown(slow, 0)})");
                Violations(r, "qmark019");
            }
            // against CPU defenders: the same fighters and seeds, the question mark kick against the plain head kick
            {
                int qmLand = 0, hkLand = 0, qmLow = 0, n = 0;
                foreach (var diff in new[] { Difficulty.Normal, Difficulty.Hard })
                    for (int seed = 1; seed <= 40; seed++)
                    {
                        n++;
                        for (int kind = 0; kind < 2; kind++)
                        {
                            var r = new Rig(dist: 1.35f, seed: seed, diff: diff);
                            var b = new CpuBrain(1, diff, seed * 7 + 3);
                            FighterCommand B() { var c = b.Finalize(b.Think(r.sim)); return c; }
                            bool low = false;
                            if (kind == 0) { r.Step(new FighterCommand { cross = true }, B()); b.PostTick(r.sim); r.Step(default, B()); b.PostTick(r.sim); r.Step(new FighterCommand { block = true }, B()); b.PostTick(r.sim); r.Step(default, B()); b.PostTick(r.sim); r.Step(new FighterCommand { kick = true }, B()); }
                            else r.Step(new FighterCommand { kick = true, level = true }, B());
                            b.PostTick(r.sim);
                            for (int t = 0; t < 40; t++) { r.Step(default, B()); b.PostTick(r.sim); low |= r.sim.f[1].guard == GuardLevel.Low; }
                            bool hit = r.log.Any(e => (e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.attacker == 0 && e.move != null && (e.move.id == "question_mark_kick" || e.move.id == "head_kick"));
                            if (kind == 0) { if (hit) qmLand++; if (low) qmLow++; } else if (hit) hkLand++;
                        }
                    }
                Info($"qmark019: against Normal and Hard CPUs ({n} tries each): question mark kick lands {qmLand}, head kick {hkLand}; the CPU guarded low against the question mark kick {qmLow} times");
                Check(qmLand > hkLand && qmLow > 0, $"qmark019: the disguise works: it lands more often than the plain head kick ({qmLand} to {hkLand} of {n})");
                Check(qmLand < n * .9f, $"qmark019: and it is still defended now and then ({qmLand} of {n})");
            }
            // the CPU throws it
            {
                var data = CombatData.Load();
                int thrown = 0, fights = 0;
                foreach (var pair in new[] { ("shane", "ben"), ("clepto", "joseph"), ("blake", "shane") })
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var sim = new FightSim(data, new FightConfig { fighterA = pair.Item1, fighterB = pair.Item2, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = seed, difficulty = Difficulty.Hard });
                        sim.phase = FightPhase.Fighting;
                        var a = new CpuBrain(0, Difficulty.Hard, seed * 31 + 1); var b = new CpuBrain(1, Difficulty.Hard, seed * 31 + 2);
                        var seen = new int[] { -1, -1 };
                        for (int tick = 0; tick < 60 * 60 * 16 && sim.phase != FightPhase.Over; tick++)
                        {
                            sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                            a.PostTick(sim); b.PostTick(sim);
                            for (int i = 0; i < 2; i++)
                                if (sim.f[i].move != null && sim.f[i].move.id == "question_mark_kick" && sim.f[i].moveInstance != seen[i]) { seen[i] = sim.f[i].moveInstance; thrown++; }
                            sim.events.Clear();
                        }
                        fights++;
                    }
                Info($"qmark019: Hard CPU against Hard CPU, {fights} fights: {thrown} question mark kicks");
                Check(thrown >= 2 && thrown <= fights * 15, $"qmark019: the CPU throws it after its feints now and then ({thrown} in {fights} fights)");
            }
            // on the body: the shin lands on the head of every fighter, and the chamber is at body height
            {
                var data = dir.Data;
                float worst = 0f; string worstWho = "", all = "";
                int opp = Array.FindIndex(data.fighters, f => f.id == "tp");
                for (int who = 0; who < data.fighters.Length; who++)
                {
                    if (data.fighters[who].trainingPartner) continue;
                    int other = who == opp ? Array.FindIndex(data.fighters, f => f.id == "clepto") : opp;
                    dir.DebugStartFight(0, other, who);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                    if (v0.rig == null || v1.rig == null) { Info($"qmark019: {data.fighters[who].id} has no animated body"); continue; }
                    Settle(dir, 1.15f);
                    Drive(dir, 20, _ => default, _ => default);
                    Drive(dir, 1, _ => new FighterCommand { cross = true }, _ => default);
                    Drive(dir, 1, _ => default, _ => default);
                    Drive(dir, 1, _ => new FighterCommand { block = true }, _ => default);
                    Drive(dir, 1, _ => default, _ => default);
                    Drive(dir, 1, _ => new FighterCommand { kick = true }, _ => default);
                    float least = 9f, apartAt = 0f; bool chamber = false, contact = false, landed = false;
                    for (int t = 0; t < 40; t++)
                    {
                        Drive(dir, 1, _ => default, _ => default);
                        var s0 = dir.Sim.f[0];
                        if (s0.move == null || s0.move.id != "question_mark_kick") continue;
                        bool left = CombatGeometry.LimbSide(s0, s0.move.Limb) < 0;
                        var knee = v0.Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position;
                        var ankle = v0.Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                        if (s0.InActive)
                        {
                            // the skin of the shin and the instep (the bones run through the middle: about 4.5 cm of shin and 3.5 of foot round them)
                            var toes = v0.Bone(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes).position;
                            float sc = dir.Sim.f[0].Scale;
                            for (int k = 0; k <= 8; k++) least = Mathf.Min(least, v1.rig.SticksOut(Vector3.Lerp(knee, ankle, k / 8f)) - .045f * sc);
                            for (int k = 1; k <= 4; k++) least = Mathf.Min(least, v1.rig.SticksOut(Vector3.Lerp(ankle, toes, k / 4f)) - .035f * sc);
                            if (!landed && s0.moveContact) apartAt = dir.Sim.Distance;
                            landed |= s0.moveContact;
                            if (!contact && who % 3 == 0) { Shot(cam, rt, "qmark019_hit_" + data.fighters[who].id); contact = true; }
                        }
                        else if (!chamber && who % 3 == 0 && s0.moveTime > s0.Startup * .35f && FightSim.Disguised(s0)) { Shot(cam, rt, "qmark019_chamber_" + data.fighters[who].id); chamber = true; }
                    }
                    all += $" {data.fighters[who].id} {least * 100:0.0}{(landed ? $" at {apartAt:0.00} m" : " (missed)")}";
                    float bad = landed ? Mathf.Abs(least) : 0f;
                    if (least > 8f) bad = 9f;
                    if (bad > worst) { worst = bad; worstWho = data.fighters[who].id; }
                }
                Info("qmark019: the nearest point of the shin's or the instep's skin to his while it lands (cm, below 0 inside):" + all);
                Check(worst < .05f, $"qmark019: on every body the shin lands on the skin, within 5 cm (worst {worst * 100:0.0} cm, {worstWho})");
            }
        }

        /// <summary>"-labMoves teep019": the teep. Stick back + KICK throws it (KICK alone doesn't); it pushes a man who stands there back to
        /// kicking range; it stops a shot, a rush and a flying knee ("TEEP STOPS HIM!") and never knocks anyone out; the CPU uses it; and on
        /// every fighter's body the sole lands on the belly, not in it and not short of it.</summary>
        static void Teep019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var back = new Vector2(0, -1);
            string Thrown(Rig r, int who) => r.sim.f[who].move != null ? r.sim.f[who].move.id : "nothing";
            bool Stopped(Rig r) => r.log.Any(e => e.text == "TEEP STOPS HIM!");
            // the button
            {
                var r = new Rig(dist: 1.3f);
                r.Step(new FighterCommand { move = back, kick = true }, default);
                Check(Thrown(r, 0) == "teep", $"teep019: stick back + KICK throws the teep ({Thrown(r, 0)})");
                var plain = new Rig(dist: 1.3f);
                plain.Step(new FighterCommand { kick = true }, default);
                Check(Thrown(plain, 0) != "teep", $"teep019: KICK alone is still the kick ({Thrown(plain, 0)})");
                var rushing = new Rig(dist: 2.8f);
                rushing.Run(20, _ => new FighterCommand { move = new Vector2(0, 1) });
                rushing.Step(new FighterCommand { move = new Vector2(0, 1), kick = true }, default);
                Check(Thrown(rushing, 0) == "flying_knee", $"teep019: the flying knee is still the rush + KICK ({Thrown(rushing, 0)})");
            }
            // a man who stands there: it lands, and he ends up at kicking range
            {
                var r = new Rig(dist: 1.2f);
                float d0 = r.sim.Distance;
                r.Step(new FighterCommand { move = back, kick = true }, default);
                r.Run(40);
                Info($"teep019: on a man who stands there: landed {r.Landed(0)}, {d0:0.00} m to {r.sim.Distance:0.00} m");
                Check(r.Landed(0) == 1 && r.sim.Distance > d0 + .35f, $"teep019: it lands and pushes him back to kicking range ({d0:0.00} m to {r.sim.Distance:0.00} m, landed {r.Landed(0)})");
                Check(!Stopped(r), "teep019: and it isn't called a stop when he wasn't coming");
                Violations(r, "teep019 standing");
            }
            // the shot: he shoots from a step and a half away, the teep goes with it
            {
                int stopped = 0; string how = "";
                foreach (int wait in new[] { 0, 3, 6, 9 })
                {
                    var r = new Rig(dist: 1.5f);
                    r.Step(default, new FighterCommand { grapple = true });
                    if (r.sim.f[1].mode != FighterMode.Shoot) { how += $" [wait {wait}: no shot, {r.sim.f[1].mode}]"; continue; }
                    r.Run(wait);
                    r.Step(new FighterCommand { move = back, kick = true }, default);
                    bool teep = Thrown(r, 0) == "teep";
                    r.Run(60);
                    bool ok = teep && r.Landed(0) > 0 && r.sim.ground == null && Stopped(r);
                    if (ok) stopped++;
                    how += $" [wait {wait}: {(teep ? "teep" : "no teep")}, landed {r.Landed(0)}, ground {(r.sim.ground != null ? "yes" : "no")}, {r.sim.Distance:0.00} m]";
                    Violations(r, "teep019 shot " + wait);
                }
                Info("teep019: into a shot:" + how);
                Check(stopped >= 2, $"teep019: thrown as he shoots, the teep stops the takedown ({stopped} of 4 timings)");
            }
            // the rush, and the flying knee at the end of it
            {
                var r = new Rig(dist: 3.2f);
                int t = 0;
                while (t++ < 60 && r.sim.Distance > 1.7f) r.Step(default, new FighterCommand { move = new Vector2(0, 1) });
                float rush = r.sim.f[1].rush;
                r.Step(new FighterCommand { move = back, kick = true }, new FighterCommand { move = new Vector2(0, 1) });
                r.Run(40, null, _ => new FighterCommand { move = new Vector2(0, 1) });
                Info($"teep019: into a rush (rush {rush:0.00} at {1.7f} m): landed {r.Landed(0)}, rush after {r.sim.f[1].rush:0.00}, {r.sim.Distance:0.00} m");
                Check(r.Landed(0) > 0 && Stopped(r) && r.sim.Distance > 1.0f, $"teep019: it stops a rush dead ({r.sim.Distance:0.00} m apart after, called {Stopped(r)})");
                Violations(r, "teep019 rush");

                var k = new Rig(dist: 3.2f);
                t = 0;
                while (t++ < 60 && k.sim.Distance > 2.1f) k.Step(default, new FighterCommand { move = new Vector2(0, 1) });
                k.Step(new FighterCommand { move = back, kick = true }, new FighterCommand { move = new Vector2(0, 1), kick = true });
                string leap = Thrown(k, 1);
                k.Run(50);
                Info($"teep019: into a flying knee ({leap}): teep landed {k.Landed(0)}, knee landed {k.Landed(1)}");
                Check(leap == "flying_knee" && k.Landed(0) > 0 && k.Landed(1) == 0 && Stopped(k), $"teep019: thrown with his leap, the teep stops the flying knee (teep {k.Landed(0)}, knee {k.Landed(1)})");
                Violations(k, "teep019 flying knee");
            }
            // it never switches the lights off: a dozen on a hurt, dazed man
            {
                int downs = 0;
                for (int i = 0; i < 12; i++)
                {
                    var r = new Rig(dist: 1.2f, seed: 100 + i);
                    r.sim.f[1].hp = 8f; r.sim.f[1].daze = 100f; r.sim.f[1].stamina = 5f;
                    r.Step(new FighterCommand { move = back, kick = true }, default);
                    r.Run(40);
                    if (r.sim.f[1].mode == FighterMode.KO || r.sim.f[1].mode == FighterMode.Knockdown || r.Any(FightEventType.Knockdown, 0)) downs++;
                }
                Check(downs == 0, $"teep019: twelve teeps on a hurt, dazed man knock him down {downs} times (a push, not a finisher)");
            }
            // the CPU uses it
            {
                var data = CombatData.Load();
                int thrown = 0, stops = 0, fights = 0;
                foreach (var pair in new[] { ("shane", "ben"), ("tp", "hayden"), ("clepto", "joseph"), ("james", "blake") })
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var sim = new FightSim(data, new FightConfig { fighterA = pair.Item1, fighterB = pair.Item2, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = seed, difficulty = Difficulty.Normal });
                        sim.phase = FightPhase.Fighting;
                        var a = new CpuBrain(0, Difficulty.Normal, seed * 31 + 1); var b = new CpuBrain(1, Difficulty.Normal, seed * 31 + 2);
                        var seen = new int[] { -1, -1 };
                        for (int tick = 0; tick < 60 * 60 * 16 && sim.phase != FightPhase.Over; tick++)
                        {
                            sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                            a.PostTick(sim); b.PostTick(sim);
                            for (int i = 0; i < 2; i++)
                                if (sim.f[i].move != null && sim.f[i].move.id == "teep" && sim.f[i].moveInstance != seen[i]) { seen[i] = sim.f[i].moveInstance; thrown++; }
                            sim.events.Clear();
                        }
                        stops += sim.f[0].stats.teepStops + sim.f[1].stats.teepStops; fights++;
                    }
                Info($"teep019: CPU against CPU, {fights} fights: {thrown} teeps thrown, {stops} of them stopped a rush, a leap or a shot");
                Check(thrown >= fights && thrown <= fights * 40, $"teep019: the CPU teeps now and then ({(float)thrown / fights:0.0} a fight; goal 1 to 40)");
            }
            // on the body: the sole lands on the belly of every fighter
            {
                var data = dir.Data;
                float worst = 0f; string worstWho = "", all = "";
                int opp = Array.FindIndex(data.fighters, f => f.id == "tp");
                for (int who = 0; who < data.fighters.Length; who++)
                {
                    if (data.fighters[who].trainingPartner) continue;
                    int other = who == opp ? Array.FindIndex(data.fighters, f => f.id == "clepto") : opp;
                    dir.DebugStartFight(0, other, who); // the kicked one is the fighter measured (it is his skin the sole stops on)
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    var v0 = dir.DebugView(0);
                    if (v0.rig == null) { Info($"teep019: {data.fighters[who].id} has no animated body"); continue; }
                    Settle(dir, 1.15f);
                    Drive(dir, 20, _ => default, _ => default);
                    float least = 9f, most = -9f; bool shot = false;
                    Drive(dir, 1, _ => new FighterCommand { move = back, kick = true }, _ => default);
                    for (int t = 0; t < 40; t++)
                    {
                        Drive(dir, 1, _ => default, _ => default);
                        var s0 = dir.Sim.f[0];
                        if (s0.move != null && s0.move.id == "teep" && s0.InActive)
                        {
                            float g = v0.rig.DebugTeepGap;
                            least = Mathf.Min(least, g); most = Mathf.Max(most, g);
                            if (!shot && (who % 3 == 0)) { Shot(cam, rt, "teep019_" + data.fighters[who].id); shot = true; }
                        }
                    }
                    all += $" {data.fighters[who].id} {least * 100:0.0}..{most * 100:0.0}";
                    float bad = Mathf.Max(Mathf.Abs(Mathf.Min(0f, least)), Mathf.Max(0f, most));
                    if (least > 8f) bad = 9f;
                    if (bad > worst) { worst = bad; worstWho = data.fighters[who].id; }
                }
                Info("teep019: the sole's gap to the belly while it lands (cm, below 0 inside):" + all);
                Check(worst < .05f, $"teep019: on every body the sole lands within 5 cm of the skin (worst {worst * 100:0.0} cm, {worstWho})");
            }
        }

        static readonly string[] ComfortKeys = { "octagon.vol.music", "octagon.vol.hits", "octagon.vol.crowd", "octagon.vol.voice", "octagon.shake", "octagon.flashes", "octagon.largetext", "octagon.tips", "octagon.camera" };

        /// <summary>The player's own sound and comfort settings, put back after a lab that changes them.</summary>
        static Dictionary<string, int> KeepComfort() => ComfortKeys.Where(PlayerPrefs.HasKey).ToDictionary(k => k, k => PlayerPrefs.GetInt(k));
        static void RestoreComfort(Dictionary<string, int> kept)
        {
            foreach (var k in ComfortKeys) { if (kept.TryGetValue(k, out var v)) PlayerPrefs.SetInt(k, v); else PlayerPrefs.DeleteKey(k); }
            SoundMix.Load(); Comfort.Load();
        }

        /// <summary>"-labMoves comfort019": SOUND &amp; COMFORT. The four volumes step down and off and back to full, the music and the crowd duck
        /// under the announcer and come back, the shake is trauma (a big hit is not made small by a little one after it) and follows SCREEN SHAKE,
        /// the flashes follow FLASHES, TEXT: LARGE makes the help and the stats bigger, and the second page of SETTINGS opens, fits and goes back.</summary>
        static void Comfort019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var kept = KeepComfort();
            try
            {
                foreach (var k in ComfortKeys) PlayerPrefs.DeleteKey(k);
                SoundMix.Load(); Comfort.Load();
                Check(SoundMix.Music == 1f && SoundMix.Hits == 1f && SoundMix.Crowd == 1f && SoundMix.Voice == 1f, "comfort019: a new phone has every volume at full");
                Check(Comfort.ShakeGain == 1f && Comfort.FlashGain == 1f && !Comfort.LargeText && Comfort.Tips, "comfort019: and full shake, full flashes, normal text, tips on");
                var seen = new List<string>();
                for (int i = 0; i < 5; i++) { SoundMix.Next(SoundMix.Bus.Music); seen.Add(SoundMix.Label(SoundMix.Bus.Music)); }
                Info("comfort019: MUSIC steps " + string.Join(" > ", seen));
                Check(seen[0] == "MUSIC: 75%" && seen[3] == "MUSIC: OFF" && seen[4] == "MUSIC: 100%", "comfort019: MUSIC steps 75, 50, 25, OFF and back to 100 (" + string.Join(", ", seen) + ")");
                SoundMix.Set(SoundMix.Bus.Hits, 2);
                Check(Mathf.Abs(SoundMix.Hits - .25f) < 1e-4f, $"comfort019: HITS at 50% plays at a quarter of the power (the ear hears it about half as loud): {SoundMix.Hits:0.00}");
                SoundMix.Load();
                Check(SoundMix.Step(SoundMix.Bus.Hits) == 2, "comfort019: the volumes are kept on the phone");
                for (int i = 0; i < 60; i++) SoundMix.UpdateDuck(true, 1f / 60);
                float down = SoundMix.Duck;
                for (int i = 0; i < 30; i++) SoundMix.UpdateDuck(false, 1f / 60);
                float half = SoundMix.Duck;
                for (int i = 0; i < 150; i++) SoundMix.UpdateDuck(false, 1f / 60);
                Info($"comfort019: under the announcer the music and crowd go to {down:0.00} in a second, {half:0.00} half a second after he stops, {SoundMix.Duck:0.00} after three");
                Check(Mathf.Abs(down - SoundMix.DuckTo) < .02f && half < .9f && SoundMix.Duck > .99f, "comfort019: the music and the crowd duck quickly under the announcer and come back slowly");

                var fcam = dir.DebugFightCamera;
                fcam.Shake(FightCamera.ShakeFull); float big = fcam.ShakeNow;
                fcam.Shake(.02f); float after = fcam.ShakeNow;
                Check(Mathf.Abs(big - FightCamera.ShakeMax) < 1e-4f && after >= big - 1e-4f, $"comfort019: a KO shakes the most ({big:0.000} m) and a jab right after does not make it smaller ({after:0.000})");
                fcam.Shake(0f);
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: LOW" && Comfort.ShakeGain < .5f, "comfort019: SCREEN SHAKE: LOW");
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: OFF" && Comfort.ShakeGain == 0f, "comfort019: SCREEN SHAKE: OFF");
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: FULL", "comfort019: and back to FULL");
                Comfort.ToggleFlashes(); Check(Comfort.FlashGain < .5f && Comfort.FlashLabel == "FLASHES: REDUCED", "comfort019: FLASHES: REDUCED");
                Comfort.ToggleFlashes();

                dir.DebugFrontEnd("main", 0, 1);
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var hud = dir.DebugHud;
                dir.DebugHudAction("settings");
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Shot(cam, rt, "comfort019_settings");
                dir.DebugHudAction("settings-more");
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Check(hud.SettingsPage == 1 && hud.CurrentSettingsIds[0] == "vol-music", "comfort019: SOUND & COMFORT opens the second page of SETTINGS");
                Shot(cam, rt, "comfort019_comfort");
                int before = hud.DebugReadableSize(0);
                dir.DebugHudAction("textsize");
                int large = hud.DebugReadableSize(0);
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Shot(cam, rt, "comfort019_comfort_large");
                Check(Comfort.LargeText && large > before, $"comfort019: TEXT: LARGE makes the help text bigger ({before} to {large})");
                dir.DebugHudAction("textsize");
                Check(hud.DebugReadableSize(0) == before, "comfort019: and NORMAL puts it back");
                dir.DebugHudAction("settings-more");
                Check(hud.SettingsPage == 0, "comfort019: BACK TO SETTINGS goes back to the first page");
            }
            finally { RestoreComfort(kept); }
        }

        /// <summary>"-labMoves save019": the career save keeps a backup of the last good save. A save damaged later (cut short, empty) loads the
        /// backup instead of losing the career; with every file damaged it says there is no career rather than crash; DELETE removes them all.</summary>
        static void Save019(CombatData data)
        {
            CareerEngine.SavePathOverride = CareerTestSave;
            try
            {
                CareerEngine.DeleteSave();
                var c = CareerEngine.Create(TestSpec(), 1234, data.fighters);
                Check(c.Save(), "save019: a new career saves");
                Check(!File.Exists(CareerTestSave + ".bak"), "save019: the first save has nothing to back up");
                string name = c.S.me.nickname;
                c.S.me.nickname = name + " II";
                Check(c.Save() && File.Exists(CareerTestSave + ".bak"), "save019: the second save keeps the first one as a backup");
                string good = File.ReadAllText(CareerTestSave);
                File.WriteAllText(CareerTestSave, good.Substring(0, good.Length / 2)); // the phone died half way through writing
                var back = CareerEngine.Load();
                Check(back != null && CareerEngine.LoadedFromBackup && back.S.me.nickname == name, $"save019: a save cut in half loads the backup (name {back?.S.me.nickname}, from backup {CareerEngine.LoadedFromBackup})");
                File.WriteAllText(CareerTestSave, "");
                Check(CareerEngine.Load() != null, "save019: an empty save loads the backup too");
                File.WriteAllText(CareerTestSave + ".bak", "{");
                Check(CareerEngine.Load() == null, "save019: with the save and its backup both damaged there is no career (and no crash)");
                File.WriteAllText(CareerTestSave, good);
                var ok = CareerEngine.Load();
                Check(ok != null && !CareerEngine.LoadedFromBackup && ok.S.me.nickname == name + " II", "save019: a good save loads itself, not the backup");
                CareerEngine.DeleteSave();
                Check(!CareerEngine.HasSave && !File.Exists(CareerTestSave + ".bak") && !File.Exists(CareerTestSave + ".tmp"), "save019: DELETE removes the save, the backup and a half-written one");
            }
            finally { CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null; }
        }

        /// <summary>"-labMoves danger019": the heartbeat. It starts at 30 health or 70 daze and stops only past 36 and under 55 (no flicker at the
        /// edge), beats faster the worse it gets, lights the red edge of the screen, and is not there in a CPU-vs-CPU fight.</summary>
        static void Danger019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            bool on = false; var trace = new List<string>();
            foreach (var hp in new[] { 50f, 31f, 30f, 33f, 35f, 36f, 31f, 29f })
            {
                on = OctagonFightDirector.DangerNext(on, hp, 0f); trace.Add($"{hp:0}:{(on ? "ON" : "off")}");
            }
            Info("danger019: health trace " + string.Join(" ", trace));
            Check(trace[2] == "30:ON" && trace[3] == "33:ON" && trace[4] == "35:ON" && trace[5] == "36:off" && trace[6] == "31:off" && trace[7] == "29:ON",
                "danger019: on at 30 health, stays on up to 35, off at 36, back on under 30 (" + string.Join(" ", trace) + ")");
            Check(OctagonFightDirector.DangerNext(false, 80f, 70f) && OctagonFightDirector.DangerNext(true, 80f, 60f) && !OctagonFightDirector.DangerNext(true, 80f, 55f),
                "danger019: a daze of 70 starts it too, and it lasts until the daze is down to 55");

            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 2.4f);
            var sim = dir.Sim;
            int beats0 = dir.DebugBeats;
            for (int t = 0; t < 180; t++) { sim.f[0].hp = 24f; Drive(dir, 1, _ => default, _ => default); }
            int slow = dir.DebugBeats - beats0;
            Shot(cam, rt, "danger019_hurt");
            Info("danger019: edge " + dir.DebugHud.DebugDangerEdge());
            beats0 = dir.DebugBeats;
            for (int t = 0; t < 180; t++) { sim.f[0].hp = 9f; Drive(dir, 1, _ => default, _ => default); }
            int fast = dir.DebugBeats - beats0;
            Info($"danger019: in 3 s at 24 health {slow} beats, at 9 health {fast}; edge {dir.DebugHud.DangerNow:0.00}");
            Check(dir.DebugDanger && slow >= 2 && fast > slow, $"danger019: hurt, the heart beats ({slow} in 3 s) and faster when nearly out ({fast})");
            Check(dir.DebugHud.DangerNow > .5f, $"danger019: the red edge is up ({dir.DebugHud.DangerNow:0.00})");
            for (int t = 0; t < 120; t++) { sim.f[0].hp = 80f; sim.f[0].daze = 0f; Drive(dir, 1, _ => default, _ => default); }
            Check(!dir.DebugDanger && dir.DebugHud.DangerNow < .05f, $"danger019: healthy again, it stops and the edge fades ({dir.DebugHud.DangerNow:0.00})");
            sim.f[0].hp = 100f;
        }

        /// <summary>"-labMoves warm019": the title screen draws each fight effect once (behind the title picture) and leaves the grade as it was.</summary>
        static void Warm019(OctagonFightDirector dir)
        {
            dir.DebugFrontEnd("title", 0, 1);
            float rocked = dir.DebugWarmUp();
            Check(dir.DebugWarmed >= OctagonFightDirector.WarmFrames, $"warm019: the title screen warms the fight effects ({dir.DebugWarmed} frames)");
            Check(rocked == 0f, $"warm019: and puts the picture back (rocked {rocked})");
        }

        static FightEvent Ev(FightEventType type, int attacker, int defender, MoveDef move = null) => new FightEvent { type = type, attacker = attacker, defender = defender, move = move };

        /// <summary>"-labMoves coach019": the corner coach. Each stuck sign gives its tip once the action calms down, one tip at a time, two in a
        /// fight at most, never while a hold is on, never again on this phone; defending stops the BLOCK tip; and the card reads and fits.</summary>
        static void Coach019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            CornerCoach.DebugForget = true;
            try
            {
                var jab = data.Move("jab"); var low = data.Move("low_kick");
                FightSim Calm() { var s = New017(data, 7); s.phase = FightPhase.Fighting; return s; }
                string Run(Action<CornerCoach> feed, FightSim sim = null, float seconds = 2f)
                {
                    var c = new CornerCoach(); sim ??= Calm(); feed(c);
                    for (float t = 0; t < seconds; t += FightSim.Dt) if (c.Tick(sim, FightSim.Dt)) return c.Showing;
                    return c.Showing ?? "";
                }
                Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "block", "coach019: six head shots taken without defending: KEEP YOUR HANDS UP");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.Blocked, 1, 0, jab)); for (int i = 0; i < 8; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "", "coach019: a player who blocks gets no block tip");
                Check(Run(c => { for (int i = 0; i < 2; i++) c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0)); }) == "sprawl", "coach019: taken down twice: STOP THE TAKEDOWN");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.SubTap, 1, 0)); c.OnEvent(Ev(FightEventType.SubEscape, 0, 1)); }) == "grip", "coach019: a tap and a hold escaped: WIN THE GRIP BATTLE");
                Check(Run(c => { for (int i = 0; i < 4; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, low)); }) == "check", "coach019: four low kicks taken unchecked: CHECK THE LOW KICKS");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.RoundEnd, 0, 0)); c.OnEvent(Ev(FightEventType.RoundStart, 0, 0)); }) == "clinch", "coach019: a round without a clinch: TRY THE CLINCH");
                {
                    var sim = New017(data, 8); Square016(sim, .8f);
                    sim.Tick(new FighterCommand(), new FighterCommand()); sim.phase = FightPhase.Fighting;
                    sim.ground = new GroundState(); sim.f[0].role = GrappleRole.Bottom;
                    var c = new CornerCoach(); string got = "";
                    for (float t = 0; t < CornerCoach.BottomStuck + 2f; t += FightSim.Dt) if (c.Tick(sim, FightSim.Dt)) got = c.Showing;
                    Check(got == "bottom", "coach019: fifteen seconds stuck underneath: GET OUT FROM UNDER (" + got + ")");
                }
                {
                    var c = new CornerCoach(); var sim = Calm();
                    for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab));
                    bool early = false;
                    for (int k = 0; k < 20; k++) { c.OnEvent(Ev(FightEventType.Hit, 0, 1, jab)); early |= c.Tick(sim, .05f); } // a flurry
                    Check(!early, "coach019: no tip in the middle of a flurry");
                    bool later = false; for (float t = 0; t < 2f && !later; t += FightSim.Dt) later = c.Tick(sim, FightSim.Dt);
                    Check(later && c.Showing == "block", "coach019: it comes once the action calms down");
                    c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0)); c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0));
                    for (float t = 0; t < 3f; t += FightSim.Dt) c.Tick(sim, FightSim.Dt);
                    Check(c.Showing == "block", "coach019: one tip at a time: the next waits");
                    c.OnEvent(Ev(FightEventType.SubTap, 1, 0)); c.OnEvent(Ev(FightEventType.SubTap, 1, 0));
                    for (float t = 0; t < 20f; t += FightSim.Dt) c.Tick(sim, FightSim.Dt);
                    Check(c.ShownThisFight == CornerCoach.PerFight, $"coach019: two tips in a fight at most ({c.ShownThisFight})");
                }
                CornerCoach.DebugForget = false;
                var kept = KeepComfort();
                var seenKeys = CornerCoach.Ids.Where(id => PlayerPrefs.HasKey("octagon.coach." + id)).ToDictionary(id => id, id => PlayerPrefs.GetInt("octagon.coach." + id));
                try
                {
                    CornerCoach.ForgetAll();
                    Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "block", "coach019: a phone that never saw the block tip gets it");
                    Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "", "coach019: and never again");

                    // the card, on the fight screen, on touch, then with TEXT: LARGE
                    CornerCoach.ForgetAll();
                    dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                    Settle(dir, 2.4f);
                    var hud = dir.DebugHud; var device = hud.Device;
                    hud.Device = PromptDevice.Touch; // the phone's words
                    foreach (var id in CornerCoach.Ids)
                    {
                        hud.CoachShow(id);
                        for (int f = 0; f < 20; f++) dir.DebugRender(1f / 30);
                        Info("coach019: " + hud.DebugCoach);
                        if (id == "grip" || id == "bottom") Shot(cam, rt, "coach019_" + id);
                    }
                    if (!Comfort.LargeText) Comfort.ToggleLargeText();
                    hud.ApplyTextSize(); hud.CoachShow("bottom");
                    for (int f = 0; f < 20; f++) dir.DebugRender(1f / 30);
                    Shot(cam, rt, "coach019_bottom_large");
                    hud.CoachHide(); hud.Device = device;
                    // the whole loop in a fight: a player who only eats jabs hears from the corner
                    Comfort.Tips = true;
                    dir.DebugStartFight(0, 0, 1);
                    Settle(dir, 1.0f);
                    var coach = dir.DebugCoach; string shown = null;
                    var sim = dir.Sim; float secs = 0f;
                    for (int t = 0; t < 60 * 60 && shown == null; t++)
                    {
                        // the CPU fights, the player stands there (kept on his feet so the fight goes on)
                        sim.f[0].hp = 100f; sim.f[0].daze = 0f;
                        dir.DebugPlayFrame(FightSim.Dt); secs += FightSim.Dt;
                        if (coach.Showing != null) shown = coach.Showing;
                    }
                    Info($"coach019: a player who does nothing hears from the corner after {secs:0} s: {dir.DebugHud.DebugCoach}");
                    Check(shown != null && dir.DebugHud.DebugCoach.StartsWith(shown), $"coach019: in a real fight the corner speaks up to a player who does nothing (tip {shown})");
                }
                finally
                {
                    foreach (var id in CornerCoach.Ids) { if (seenKeys.TryGetValue(id, out var v)) PlayerPrefs.SetInt("octagon.coach." + id, v); else PlayerPrefs.DeleteKey("octagon.coach." + id); }
                    RestoreComfort(kept);
                    dir.DebugHud.ApplyTextSize();
                }
            }
            finally { CornerCoach.DebugForget = false; }
        }

        /// <summary>"-labMoves feet019": a planted foot's slide, walking forward and back, on every fighter the game draws with a body (the
        /// octagon-mma-fighting bar: no worse than Build 018's 3.9 cm; the goal is under 2). For the worst plant it says why: the other foot in a
        /// step, the leg at full stretch, or the footwork easing in or out.</summary>
        static void Feet019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            float worstAll = 0f; string worstWho = "";
            int opp = Array.FindIndex(data.fighters, f => f.id == "tp");
            for (int who = 0; who < data.fighters.Length; who++)
            {
                if (data.fighters[who].trainingPartner) continue;
                dir.DebugStartFight(0, who, who == opp ? Array.FindIndex(data.fighters, f => f.id == "clepto") : opp);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                var v0 = dir.DebugView(0);
                if (v0.rig == null) { Info($"feet019: {data.fighters[who].id} has no animated body"); continue; }
                foreach (var (name, go) in new[] { ("forward", new Vector2(0, PlayerInput.KeyWalk)), ("back", new Vector2(0, -PlayerInput.KeyWalk)) })
                {
                    Settle(dir, 2.6f);
                    Drive(dir, 30, _ => default, _ => default);
                    Transform[] feet = { v0.Bone(HumanBodyBones.LeftFoot), v0.Bone(HumanBodyBones.RightFoot) };
                    Transform[] hips = { v0.Bone(HumanBodyBones.LeftUpperLeg), v0.Bone(HumanBodyBones.RightUpperLeg) };
                    Transform[] knees = { v0.Bone(HumanBodyBones.LeftLowerLeg), v0.Bone(HumanBodyBones.RightLowerLeg) };
                    var was = new Vector3[2]; var planted = new bool[2]; var slide = new float[2];
                    var why = new StringBuilder[2] { new StringBuilder(), new StringBuilder() };
                    float worst = 0f; string worstWhy = ""; int plants = 0;
                    for (int t = 0; t < 150; t++)
                    {
                        Drive(dir, 1, _ => new FighterCommand { move = go }, _ => default);
                        float floorY = Mathf.Min(feet[0].position.y, feet[1].position.y);
                        for (int s = 0; s < 2; s++)
                        {
                            var p = feet[s].position;
                            bool down = !v0.rig.Stepping(s) && p.y < floorY + .03f;
                            if (down && planted[s])
                            {
                                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(was[s].x, was[s].z));
                                slide[s] += d;
                                if (d > .002f)
                                {
                                    float leg = Vector3.Distance(hips[s].position, knees[s].position) + Vector3.Distance(knees[s].position, p);
                                    float reach = Vector3.Distance(hips[s].position, v0.rig.PlantOf(s)) / Mathf.Max(.01f, leg);
                                    why[s].Append($"[t{t} {d * 100:0.0}cm w{v0.rig.FootworkWeight:0.00} {v0.rig.FootworkWhy} other{(v0.rig.Stepping(1 - s) ? "Step" : "Down")} reach{reach:0.00}]");
                                }
                            }
                            if (!down && planted[s]) { if (slide[s] > worst) { worst = slide[s]; worstWhy = (s == 0 ? "L " : "R ") + why[s]; } plants++; slide[s] = 0f; why[s].Clear(); }
                            if (down && !planted[s]) { slide[s] = 0f; why[s].Clear(); }
                            planted[s] = down; was[s] = p;
                        }
                    }
                    for (int s = 0; s < 2; s++) if (slide[s] > worst) { worst = slide[s]; worstWhy = (s == 0 ? "L " : "R ") + why[s]; }
                    Info($"feet019: {data.fighters[who].id} {name}: worst planted slide {worst * 100:0.0} cm ({plants} plants) {worstWhy}");
                    if (worst > worstAll) { worstAll = worst; worstWho = data.fighters[who].id + " " + name; }
                }
            }
            Check(worstAll < .02f, $"feet019: on every fighter, walking forward and back, a planted foot slides at most {worstAll * 100:0.0} cm (goal under 2; Build 018: 3.9; worst {worstWho})");
        }
            // ------------------------------------------------------------------ Build 019: the fairness audit
        /// <summary>Batch: CPU against CPU on the shipped FightSim and CpuBrain, nothing drawn, logged for the combat-balance-audit tool
        /// (Docs/Balance/intent-019.json). "-balanceSeeds N" fights per ordered pairing, "-balanceLineups par,weak,hard", "-balanceOut FILE".
        /// par: every roster fighter against every other from both corners, Normal CPUs. weak: a copy of each fighter with power, speed, chin
        /// and cardio at 70% against the rest (he should lose). hard: the same fighters, a Hard CPU against an Easy one.</summary>
        public static void RunBalance019()
        {
            var data = CombatData.Load();
            string outPath = Arg("-balanceOut"); if (string.IsNullOrEmpty(outPath)) outPath = Path.Combine(OutDir, "balance019.jsonl");
            int seeds = int.TryParse(Arg("-balanceSeeds"), out var n) ? n : 4;
            string lineups = Arg("-balanceLineups"); if (string.IsNullOrEmpty(lineups)) lineups = "par";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            var roster = data.fighters.Where(f => !f.trainingPartner).ToArray();
            var lap = System.Diagnostics.Stopwatch.StartNew(); int battles = 0; long ticks = 0;
            using (var w = new StreamWriter(outPath, false, new UTF8Encoding(false)))
            {
                void Fight(string lineup, FighterDef fa, FighterDef fb, Difficulty da, Difficulty db, int seed, string weakSeat)
                {
                    int id = ++battles;
                    var sim = new FightSim(data, new FightConfig { fighterA = fa.id, fighterB = fb.id, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = seed, difficulty = Difficulty.Normal });
                    sim.phase = FightPhase.Fighting;
                    var a = new CpuBrain(0, da, seed * 31 + 1); var b = new CpuBrain(1, db, seed * 31 + 2);
                    string sa = data.Fighter(fa.id).style, sb = data.Fighter(fb.id).style;
                    w.WriteLine($"{{\"type\":\"start\",\"battle\":{id},\"lineup\":\"{lineup}\",\"seed\":{seed},\"source\":\"game\",\"build\":\"019\",\"a\":\"{Base(fa.id)}\",\"b\":\"{Base(fb.id)}\",\"a_style\":\"{sa}\",\"b_style\":\"{sb}\",\"a_cpu\":\"{da}\",\"b_cpu\":\"{db}\",\"weak_seat\":\"{weakSeat}\"}}");
                    w.WriteLine($"{{\"type\":\"spawn\",\"battle\":{id},\"unit\":\"A\",\"side\":\"a\",\"max_hp\":100,\"role\":\"{sa}\",\"name\":\"{fa.id}\"}}");
                    w.WriteLine($"{{\"type\":\"spawn\",\"battle\":{id},\"unit\":\"B\",\"side\":\"b\",\"max_hp\":100,\"role\":\"{sb}\",\"name\":\"{fb.id}\"}}");
                    int t = 0;
                    for (; sim.phase != FightPhase.Over && t < 60 * 420; t++)
                    {
                        sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                        a.PostTick(sim); b.PostTick(sim);
                        foreach (var e in sim.events)
                        {
                            if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.attacker >= 0 && e.defender >= 0)
                                w.WriteLine($"{{\"type\":\"hit\",\"battle\":{id},\"t\":{(float)sim.time:0.00},\"src\":\"{(e.attacker == 0 ? "A" : "B")}\",\"dst\":\"{(e.defender == 0 ? "A" : "B")}\",\"damage\":{e.damage:0.00},\"skill\":\"{e.move?.id ?? "?"}\"{(e.counter ? ",\"counter\":1" : "")}}}");
                        }
                        sim.events.Clear();
                    }
                    ticks += t;
                    var r = sim.result;
                    string method = r == null ? "Unfinished" : r.method.ToString(), winner = r == null || r.winner < 0 ? "draw" : r.winner == 0 ? "a" : "b";
                    float secs = r != null ? ((r.round - 1) * data.rules.roundSeconds + r.time) : t * FightSim.Dt;
                    if (r != null && r.winner >= 0 && (r.method == FightMethod.KO || r.method == FightMethod.TKO || r.method == FightMethod.Submission))
                        w.WriteLine($"{{\"type\":\"death\",\"battle\":{id},\"t\":{secs:0.00},\"unit\":\"{(r.winner == 0 ? "B" : "A")}\",\"by\":\"{(r.winner == 0 ? "A" : "B")}\",\"cause\":\"{method}\"}}");
                    float hpLeft = r != null && r.winner >= 0 ? Mathf.Clamp01(sim.f[r.winner].hp / 100f) : 0f;
                    w.WriteLine($"{{\"type\":\"end\",\"battle\":{id},\"t\":{secs:0.00},\"winner\":\"{winner}\",\"hp_left\":{hpLeft:0.000},\"method\":\"{method}\",\"round\":{r?.round ?? 0},\"flash\":{(r != null && r.flash ? 1 : 0)},\"finish\":\"{(r?.finish ?? "").Replace("\"", "")}\"}}");
                }
                string Base(string id) => id.StartsWith("weak_") ? id.Substring(5) + "(weak)" : id;
                var lines = lineups.Split(',');
                if (lines.Contains("par"))
                    for (int s = 1; s <= seeds; s++)
                        for (int i = 0; i < roster.Length; i++)
                            for (int j = 0; j < roster.Length; j++)
                                if (i != j) Fight("par", roster[i], roster[j], Difficulty.Normal, Difficulty.Normal, s, "");
                if (lines.Contains("weak"))
                    for (int i = 0; i < roster.Length; i++)
                    {
                        var weak = JsonUtility.FromJson<FighterDef>(JsonUtility.ToJson(roster[i]));
                        weak.id = "weak_" + roster[i].id; weak.power *= .7f; weak.speed *= .7f; weak.chin *= .7f; weak.cardio *= .7f;
                        data.SetRuntimeFighter(weak, data.Style(roster[i].style));
                        for (int s = 1; s <= seeds; s++)
                            for (int j = 0; j < roster.Length; j++)
                                if (i != j) { if ((s + j) % 2 == 0) Fight("weak", weak, roster[j], Difficulty.Normal, Difficulty.Normal, s, "a"); else Fight("weak", roster[j], weak, Difficulty.Normal, Difficulty.Normal, s, "b"); }
                    }
                if (lines.Contains("hard"))
                    for (int s = 1; s <= seeds; s++)
                        for (int i = 0; i < roster.Length; i++)
                        {
                            int j = (i + s) % roster.Length; if (j == i) j = (j + 1) % roster.Length;
                            if (s % 2 == 0) Fight("hard", roster[i], roster[j], Difficulty.Hard, Difficulty.Easy, s, "a"); else Fight("hard", roster[j], roster[i], Difficulty.Easy, Difficulty.Hard, s, "b"); // weak_seat here: the Hard CPU
                        }
            }
            string msg = $"balance019: {battles} fights, {ticks / 60f / 60f:0} minutes of fighting in {lap.Elapsed.TotalSeconds:0} s -> {outPath}";
            Debug.Log(msg); File.WriteAllText(Path.Combine(OutDir, "balance019.txt"), msg);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
