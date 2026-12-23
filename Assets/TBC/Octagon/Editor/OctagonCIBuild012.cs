using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 012: the ground game

        static bool Said(Rig r, FightEventType type, string text) => r.log.Any(e => e.type == type && e.text != null && e.text.Contains(text));
        static int Count(Rig r, FightEventType type, string text) => r.log.Count(e => e.type == type && e.text != null && e.text.Contains(text));

        /// <summary>The pair on the mat in the guard with the one underneath lying with his head toward wall `w`, as near to it as the guard goes.</summary>
        /// <summary>Build 012: on the mat the help line says what to do in every new position (half guard, side control, up the fence, on the back
        /// and standing over him), on top and underneath, and keeps clear of the buttons in all four layouts, right- and left-handed.</summary>
        static void HelpLines012(OctagonFightDirector dir, OctagonHud h, Camera cam, RenderTexture rt)
        {
            var sim = dir.Sim; var wrong = new List<string>(); string runsInto = "";
            void Run(int ticks, bool draw = false) { for (int k = 0; k < ticks; k++) { sim.Tick(default, default); sim.events.Clear(); if (draw) dir.DebugRender(FightSim.Dt); } }
            void Mat(int top) { Settle(dir, 1.4f); sim.DebugStartTakedown(top); Run(130, true); }
            void Fence() { sim.DebugPosition(GroundPosition.Guard); ToTheFence(sim); Run(50); sim.DebugWallWalk(); Run(20); }
            void Look(string where, string shot, params string[] words)
            {
                Run(4); h.UpdateFight(sim, 1f / 60, false, "");
                string line = h.HelpLine;
                if (words.Any(w => !line.Contains(w)) || h.HelpPlateWidth < 150f || h.HelpPlateWidth > 820f) wrong.Add($"{where}: \"{line}\" ({h.HelpPlateWidth:0} units)");
                else Info($"      help line, {where}: \"{line}\" ({h.HelpPlateWidth:0} units)");
                if (shot != null) { Run(24, true); h.UpdateFight(sim, 1f / 60, false, ""); dir.DebugRender(1f / 60); ReadScene(cam, rt); Shot(cam, rt, shot); }
                foreach (bool lefty in new[] { false, true })
                    foreach (var scheme in OctagonHud.Schemes)
                    {
                        h.SetScheme(scheme); h.DebugSetLefty(lefty); h.UpdateFight(sim, 1f / 60, false, "");
                        string hits = h.DebugHelpProblems();
                        if (hits != "") runsInto += $"{where}, {scheme}{(lefty ? " left-handed" : "")} \"{h.HelpLine}\": {hits}; ";
                    }
                h.DebugSetLefty(false); h.SetScheme("wheel"); h.UpdateFight(sim, 1f / 60, false, "");
            }
            Mat(0);
            sim.DebugPosition(GroundPosition.HalfGuard); Look("half guard on top", null, "HALF GUARD", "ARM", "PASS");
            sim.DebugPosition(GroundPosition.SideControl); Look("side control on top", "21g_help_side_control", "SIDE CONTROL", "AMERICANA", "PASS");
            Fence(); Look("at the fence on top", null, "FENCE", "DRAG");
            Mat(0); sim.DebugStandOver(); Run(45); Look("standing over him on his back", null, "ON HIS BACK", "DIVE IN");
            Mat(1);
            sim.DebugPosition(GroundPosition.HalfGuard); Look("half guard underneath", null, "HALF GUARD", "KIMURA", "SWEEP");
            sim.DebugPosition(GroundPosition.SideControl); Look("under side control", "21h_help_under_side_control", "UNDER SIDE CONTROL", "SHRIMP", "ESCAPE");
            Fence(); Look("walking up the fence", null, "UP THE FENCE");
            Mat(1); sim.DebugStandOver(); Run(45); Look("on his back with the feet up", null, "ON YOUR BACK", "KICK");
            Check(wrong.Count == 0, "controls (Build 012): the help line says what to do in half guard, side control, up the fence and on the back, on top and underneath"
                  + (wrong.Count == 0 ? "" : " (" + string.Join("; ", wrong) + ")"));
            Check(runsInto == "", "controls (Build 012): those help lines keep clear of the buttons in all four layouts, right- and left-handed" + (runsInto == "" ? "" : " (" + runsInto + ")"));

            // the robot found a title fight's two long names under KICK as a round began, with the buttons made bigger: the names under ROUND 1
            // now fit between the buttons in every layout, right- and left-handed, at the normal size and the biggest, all through the banner
            Settle(dir, 1.4f); Run(30, true);
            const string names = "TITLE FIGHT  ·  ALEXANDER MONTGOMERY  vs  MAXIMILIAN WOODSWORTH  ·  5 ROUNDS";
            string over = ""; int smallest = 22;
            foreach (float size in new[] { 1f, 1.6f })
                foreach (bool lefty in new[] { false, true })
                    foreach (var scheme in OctagonHud.Schemes)
                    {
                        h.SetScheme(scheme); h.DebugSetLefty(lefty); h.DebugSetButtonScale(size); h.UpdateFight(sim, 1f / 60, false, "");
                        h.RoundBanner("ROUND 1", names); smallest = Mathf.Min(smallest, h.DebugRoundNamesSize);
                        for (int k = 0; k < 36; k++)
                        {
                            h.UpdateFight(sim, .05f, false, "");
                            if (k % 3 != 1) continue;
                            var hits = h.DebugTextProblems().Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Contains("TITLE FIGHT")).ToList();
                            if (hits.Count > 0) { over += $"{scheme}{(lefty ? " left-handed" : "")} at {size:0.0}x, {k * .05f:0.00} s: {hits[0]}; "; break; }
                        }
                        if (scheme == "wheel" && !lefty && size > 1.5f) { h.RoundBanner("ROUND 1", names); h.UpdateFight(sim, .4f, false, ""); dir.DebugRender(1f / 60); ReadScene(cam, rt); Shot(cam, rt, "21i_round_names_big_buttons"); }
                    }
            h.DebugSetButtonScale(1f); h.DebugSetLefty(false); h.SetScheme("wheel"); h.UpdateFight(sim, 2f, false, "");
            Check(over == "", $"controls (Build 012): the names under ROUND 1 keep clear of the buttons in all four layouts, right- and left-handed, normal and biggest (smallest letters {smallest})"
                  + (over == "" ? "" : " (" + over + ")"));
        }

        static void ToTheFence(FightSim sim, int w = 0)
        {
            var g = sim.ground; if (g == null) return;
            Vector3 n = FightSim.WallNormal(w);
            g.axis = n; g.mid = n * (FightSim.CageApothem - .95f);
        }

        /// <summary>"-labMoves rules012" (and the full lab run): the ground game by its rules, in the simulation alone. PASS goes one step at a time
        /// (guard, half guard, side control, mount) and the one underneath gets back one step at a time; from the guard he walks up the fence when it
        /// is behind him (and comes up into the clinch), or stands up in the open, where the one on top has half a second to drag him back down.
        /// The one on top can stand up out of it and leave him on his back with the feet up: up-kicks for whoever walks in, a dive to get back on
        /// top. The americana and the arm-triangle from side control (and the arm-triangle from half guard), the knee to the body, the power of the
        /// punches by position, the class of seven holds, and the CPU fighters using all of it.</summary>
        static void RulesLab012(CombatData data)
        {
            // ---- PASS, one step at a time
            {
                var r = OnTheMat(0, GroundPosition.Guard);
                var sim = r.sim; var steps = new List<string>(); int tries = 0;
                foreach (var want in new[] { GroundPosition.HalfGuard, GroundPosition.SideControl, GroundPosition.Mount })
                {
                    for (int k = 0; k < 60 && sim.ground != null && sim.ground.position != want; k++)
                    {
                        sim.f[0].stamina = 100; sim.f[0].grappleCooldown = 0; tries++;
                        r.Step(new FighterCommand { grapple = true }, default);
                        r.Run(20);
                    }
                    steps.Add(sim.ground != null ? sim.ground.position.ToString() : "standing");
                }
                Check(string.Join(" ", steps) == "HalfGuard SideControl Mount" && Said(r, FightEventType.GroundPass, "HALF GUARD") && Said(r, FightEventType.GroundPass, "SIDE CONTROL")
                      && Said(r, FightEventType.GroundPass, "FULL MOUNT"),
                      $"rules012: GRAB on top passes one step at a time: {string.Join(" → ", steps)} in {tries} tries, with HALF GUARD, SIDE CONTROL! and FULL MOUNT! called");

                // where they are in side control: across him, beside the chest, facing across
                r = OnTheMat(0, GroundPosition.SideControl); sim = r.sim;
                var g = sim.ground; var top = sim.f[0]; var bot = sim.f[1];
                Vector3 S = CombatGeometry.RightOf(g.axis) * g.side;
                float out_ = Vector3.Dot(top.pos - bot.pos, S), along = Vector3.Dot(top.pos - bot.pos, g.axis), faces = Vector3.Dot(top.Forward, -S);
                Info($"rules012: side control: the top fighter {out_:0.00} m to the side, {along:0.00} m toward the head, facing across {faces:0.00}");
                Check(out_ > .38f && out_ < .55f && along > .1f && along < .3f && faces > .9f, $"rules012: in side control the top fighter kneels beside his chest, facing across him ({out_:0.00} m out, {along:0.00} m up, facing {faces:0.00})");
                // the roomy side: toward the middle of the cage
                Check(Vector3.Dot(S, -g.mid) >= -1e-3f, "rules012: he passes to the side with room (toward the middle of the cage)");
            }

            // ---- how often a pass goes (the bottom fighter does nothing)
            {
                var r = OnTheMat(0, GroundPosition.Guard, seed: 120); var sim = r.sim;
                var rates = new List<string>(); bool ok = true;
                foreach (var from in new[] { GroundPosition.Guard, GroundPosition.HalfGuard, GroundPosition.SideControl })
                {
                    int went = 0; const int N = 160;
                    for (int k = 0; k < N; k++)
                    {
                        if (sim.ground == null) { sim.DebugStartTakedown(0); r.Run(150); }
                        sim.DebugPosition(from); sim.f[0].grappleCooldown = 0; sim.f[0].stamina = 100; sim.f[1].stamina = 100; sim.f[0].daze = sim.f[1].daze = 0;
                        r.Step(new FighterCommand { grapple = true }, default);
                        if (sim.ground != null && sim.ground.position != from) went++;
                    }
                    float rate = went / (float)N; rates.Add($"{from} {rate:P0}");
                    ok &= rate > .15f && rate < .75f;
                }
                Check(ok, "rules012: a pass goes now and then against a fresh fighter (Clepto on TP): " + string.Join(", ", rates));
            }

            // ---- the way back: one step at a time, slower from under the mount than from half guard
            {
                var r = OnTheMat(0, GroundPosition.Mount, seed: 31); var sim = r.sim;
                var path = new List<string>(); var taps = new List<int>();
                foreach (var want in new[] { GroundPosition.HalfGuard, GroundPosition.Guard })
                {
                    int n = 0;
                    for (; n < 300 && sim.ground != null && sim.ground.position != want; n++)
                    {
                        sim.f[1].stamina = 100;
                        r.Step(default, new FighterCommand { slip = true }); r.Run(5);
                    }
                    path.Add(sim.ground != null ? sim.ground.position.ToString() : "standing"); taps.Add(n);
                }
                Check(string.Join(" ", path) == "HalfGuard Guard" && Said(r, FightEventType.Recover, "HALF GUARD") && Said(r, FightEventType.Recover, "FULL GUARD"),
                      $"rules012: SLIP underneath gets back one step at a time: {string.Join(" → ", path)} ({taps[0]} taps out from under the mount, {taps[1]} more from half guard)");
                Check(taps[0] > taps[1], $"rules012: the mount is harder to get out of than half guard ({taps[0]} taps against {taps[1]})");
                r = OnTheMat(0, GroundPosition.SideControl, seed: 32); sim = r.sim;
                int bursts = 0;
                for (; bursts < 40 && sim.ground != null && sim.ground.position == GroundPosition.SideControl; bursts++)
                {
                    sim.f[1].stamina = 100; sim.f[1].grappleCooldown = 0;
                    r.Step(default, new FighterCommand { grapple = true }); r.Run(20);
                }
                Check(sim.ground != null && sim.ground.position == GroundPosition.Guard && Said(r, FightEventType.Recover, "SHRIMPS BACK TO GUARD"),
                      $"rules012: under side control GRAB frames and shrimps back to the guard ({bursts} bursts, now {sim.ground?.position})");
            }

            // ---- the fence: behind him he walks up it and comes up into the clinch, his back on the fence
            {
                var probe = OnTheMat(0, GroundPosition.Guard); var ps = probe.sim; var pg = ps.ground; var pb = ps.f[1];
                Vector3 n0 = FightSim.WallNormal(0);
                pg.axis = n0; pb.pos = n0 * 3.40f; bool near = FightSim.FenceBehind(pg, pb, out Vector3 got);
                pb.pos = Vector3.zero; bool middle = FightSim.FenceBehind(pg, pb, out _);
                pg.axis = -n0; pb.pos = n0 * 3.40f; bool away = FightSim.FenceBehind(pg, pb, out _);
                Check(near && !middle && !away && Vector3.Dot(got, n0) > .99f, $"rules012: the fence is behind him only with his head to it and near it (near {near}, middle {middle}, facing away {away})");

                var r = OnTheMat(0, GroundPosition.Guard, seed: 41); var sim = r.sim;
                ToTheFence(sim); r.Run(40);
                int n = 0;
                for (; n < 400 && sim.ground != null && sim.ground.position == GroundPosition.Guard; n++)
                {
                    sim.f[1].stamina = 100;
                    r.Step(default, new FighterCommand { slip = true, move = new Vector2(0, -1) });
                    r.Run(5, null, t => new FighterCommand { move = new Vector2(0, -1) });
                }
                bool walking = sim.ground != null && sim.ground.position == GroundPosition.WallWalk && Said(r, FightEventType.Recover, "WALL-WALKS");
                float at = sim.f[1].upright; r.Run(Mathf.CeilToInt(FightSim.WallWalkSeconds * .6f / FightSim.Dt)); float mid = sim.f[1].upright;
                r.Run(Mathf.CeilToInt(FightSim.WallWalkSeconds * .6f / FightSim.Dt));
                var cl = sim.clinch; var top = sim.f[0]; var bot = sim.f[1];
                bool up = sim.ground == null && cl != null && top.mode == FighterMode.Clinch && bot.mode == FighterMode.Clinch && cl.pressCage > .5f && Said(r, FightEventType.Recover, "BACK ON HIS FEET");
                Check(walking && up && Vector3.Dot(bot.pos, n0) > Vector3.Dot(top.pos, n0) && mid > at,
                      $"rules012: with his head to the fence he walks up it ({n} taps, rising {at:0.00} → {mid:0.00}) into the clinch with his back on the fence (clinch {cl != null}, pressed {cl?.pressCage:0.0}, {top.mode}/{bot.mode})");
                Check(bot.upright == 0f && top.upright == 0f, "rules012: once up the fence nobody is still half way up it");

                // dragged back off it: early it works more often than late
                var drag = OnTheMat(0, GroundPosition.Guard, seed: 42); sim = drag.sim;
                int early = 0, late = 0; const int N = 60;
                foreach (bool isLate in new[] { false, true })
                    for (int k = 0; k < N; k++)
                    {
                        if (sim.ground == null) { sim.DebugStartTakedown(0); drag.Run(150); if (sim.ground == null) continue; }
                        sim.DebugPosition(GroundPosition.Guard); ToTheFence(sim); drag.Run(10);
                        sim.DebugWallWalk(); drag.Run(isLate ? 60 : 9);
                        sim.f[0].grappleCooldown = 0; sim.f[0].stamina = 100;
                        drag.Step(new FighterCommand { grapple = true }, default);
                        if (sim.ground != null && sim.ground.position == GroundPosition.Guard) { if (isLate) late++; else early++; }
                    }
                Check(early > late && early > N / 6 && Said(drag, FightEventType.TakedownLanded, "DRAGGED BACK DOWN") && Said(drag, FightEventType.Callout, "STAYS UP"),
                      $"rules012: GRAB on top drags him back off the fence, more often before he is up it ({early} of {N}) than half way up ({late} of {N})");
            }

            // ---- in the open: the technical stand-up, and half a second to drag him back down
            {
                var r = OnTheMat(0, GroundPosition.Guard, seed: 51); var sim = r.sim;
                sim.events.Clear(); sim.DebugEscape();
                bool out_ = sim.ground == null && sim.f[0].mode == FighterMode.GetUp && sim.f[1].mode == FighterMode.GetUp && sim.DragBy == 0 && sim.DragLeft > .4f
                            && sim.events.Any(e => e.type == FightEventType.StandUp && e.text != null && e.text.Contains("TECHNICAL STAND-UP"));
                Check(out_, $"rules012: out of the guard in the open he stands up (modes {sim.f[0].mode}/{sim.f[1].mode}, the one on top may drag for {sim.DragLeft:0.00} s)");
                int downs = 0, tries = 0, lateDowns = 0; const int N = 60;
                for (int k = 0; k < N; k++)
                {
                    if (sim.ground == null) { sim.DebugStartTakedown(0); r.Run(150); }
                    if (sim.ground == null) continue;
                    sim.DebugPosition(GroundPosition.Guard); sim.f[0].grappleCooldown = 0; sim.f[0].stamina = 100; sim.f[1].stamina = 100;
                    sim.DebugEscape(); tries++;
                    r.Step(new FighterCommand { grapple = true }, default);
                    if (sim.ground != null || sim.f[0].mode == FighterMode.Takedown) downs++;
                    r.Run(80);
                }
                // after the half second GRAB does not drag
                for (int k = 0; k < 10; k++)
                {
                    if (sim.ground == null) { sim.DebugStartTakedown(0); r.Run(150); }
                    if (sim.ground == null) continue;
                    sim.DebugPosition(GroundPosition.Guard); sim.DebugEscape(); r.Run(36);
                    sim.f[0].grappleCooldown = 0;
                    r.Step(new FighterCommand { grapple = true }, default);
                    if (sim.ground != null || sim.f[0].mode == FighterMode.Takedown) lateDowns++;
                    r.Run(80);
                }
                Check(downs > tries / 6 && downs < tries * 5 / 6 && lateDowns == 0 && Said(r, FightEventType.Callout, "PULLS FREE"),
                      $"rules012: GRAB in the half second drags him back down {downs} times of {tries} (sometimes he pulls free), never once it has gone ({lateDowns} of 10)");
            }

            // ---- standing over him: up-kicks, the dive, getting up
            {
                var r = OnTheMat(0, GroundPosition.Guard, seed: 61); var sim = r.sim;
                r.Step(new FighterCommand { slip = true }, default);
                bool over = sim.ground == null && sim.f[1].mode == FighterMode.OnBack && sim.f[0].mode == FighterMode.GetUp && Said(r, FightEventType.StandUp, "STANDS UP");
                Check(over, $"rules012: SLIP on top stands up out of it and leaves him on his back ({sim.f[0].mode}/{sim.f[1].mode})");
                r.Run(45);
                void Stand(float d)
                {
                    var a = sim.f[0]; var b = sim.f[1];
                    Vector3 way = CombatGeometry.Flat(a.pos - b.pos); if (way.sqrMagnitude < 1e-4f) way = Vector3.right; way.Normalize();
                    a.pos = b.pos + way * d; a.vel = Vector3.zero; a.yaw = Mathf.Atan2(-way.x, -way.z); a.mode = FighterMode.Neutral; a.move = null;
                    b.modeTime = 0f; // a fresh wait on his back
                }
                Stand(1.0f); r.Run(10);
                float hp = sim.f[0].hp; int hitsBefore = r.log.Count(e => e.type == FightEventType.Hit && e.move != null && e.move.id == "up_kick");
                r.Step(default, new FighterCommand { kick = true }); r.Run(30);
                bool kicked = r.log.Count(e => (e.type == FightEventType.Hit || e.type == FightEventType.Blocked) && e.move != null && e.move.id == "up_kick") > hitsBefore;
                Check(kicked && sim.f[0].hp < hp && Said(r, FightEventType.Hit, "UP-KICK"), $"rules012: on his back KICK lands an up-kick on a man standing in range ({hp:0.0} → {sim.f[0].hp:0.0} hp, to the body)");
                if (sim.f[1].mode != FighterMode.OnBack) { r.Step(new FighterCommand { slip = true }, default); }
                Stand(1.9f); r.Run(5);
                int whiffs = r.log.Count(e => e.type == FightEventType.Hit && e.move != null && e.move.id == "up_kick");
                if (sim.f[1].mode == FighterMode.OnBack) { r.Step(default, new FighterCommand { kick = true }); r.Run(30); }
                Check(r.log.Count(e => e.type == FightEventType.Hit && e.move != null && e.move.id == "up_kick") == whiffs, "rules012: an up-kick does not reach a man two metres away");

                // the dive
                var dv = OnTheMat(0, GroundPosition.Guard, seed: 62); sim = dv.sim;
                dv.Step(new FighterCommand { slip = true }, default); dv.Run(45);
                { var a = sim.f[0]; var b = sim.f[1]; Vector3 way = CombatGeometry.Flat(a.pos - b.pos).normalized; a.pos = b.pos + way * 1.6f; a.yaw = Mathf.Atan2(-way.x, -way.z); a.vel = Vector3.zero; b.modeTime = 0f; }
                dv.Step(new FighterCommand { grapple = true }, default); dv.Run(80);
                Check(sim.ground != null && sim.ground.top == 0 && Said(dv, FightEventType.TakedownLanded, "DIVES IN"), $"rules012: GRAB at a man on his back dives in on top of him (ground {sim.ground?.position}, top {sim.ground?.top})");

                // the referee stands him up when nothing happens
                var w = OnTheMat(0, GroundPosition.Guard, seed: 63); sim = w.sim;
                w.Step(new FighterCommand { slip = true }, default);
                { var a = sim.f[0]; var b = sim.f[1]; w.Run(40); Vector3 way = CombatGeometry.Flat(a.pos - b.pos).normalized; a.pos = b.pos + way * 2.6f; }
                w.Run(Mathf.CeilToInt((FightSim.OnBackSeconds + .3f) / FightSim.Dt), t => new FighterCommand { move = new Vector2(0, -1) });
                Check(sim.f[1].mode != FighterMode.OnBack && Said(w, FightEventType.StandUp, "REFEREE"), $"rules012: left on his back with nobody near, the referee stands him up ({sim.f[1].mode})");
                w = OnTheMat(0, GroundPosition.Guard, seed: 64); sim = w.sim;
                w.Step(new FighterCommand { slip = true }, default); w.Run(20);
                w.Step(default, new FighterCommand { slip = true });
                Check(sim.f[1].mode == FighterMode.GetUp && sim.f[1].offMat == GrappleRole.Bottom, $"rules012: SLIP on his back gets him up ({sim.f[1].mode}, {sim.f[1].offMat})");

                // into the dive: up-kicks to the head, and now and then the lights go out
                int hits = 0, kos = 0, downs = 0, runs = 0;
                for (int k = 0; k < 240; k++)
                {
                    var u = OnTheMat(0, GroundPosition.Guard, seed: 700 + k); sim = u.sim;
                    u.Step(new FighterCommand { slip = true }, default); u.Run(45);
                    if (sim.f[1].mode != FighterMode.OnBack) continue;
                    var a = sim.f[0]; var b = sim.f[1]; Vector3 way = CombatGeometry.Flat(a.pos - b.pos).normalized; a.pos = b.pos + way * 1.75f; a.yaw = Mathf.Atan2(-way.x, -way.z); a.vel = Vector3.zero; b.modeTime = 0f;
                    runs++;
                    u.Run(14, t => t == 0 ? new FighterCommand { grapple = true } : default, t => t == 10 ? new FighterCommand { kick = true } : default);
                    u.Run(40);
                    if (Said(u, FightEventType.Hit, "AS HE DIVES IN")) hits++;
                    if (sim.result != null && sim.result.winner == 1) kos++;
                    else if (u.log.Any(e => e.type == FightEventType.Knockdown && e.attacker == 1)) downs++;
                }
                Info($"rules012: up-kicks into a dive: {hits} of {runs} land as he dives in; {kos} knock him out, {downs} more drop him");
                Check(hits > runs / 2 && kos > 0 && kos < hits / 2, $"rules012: an up-kick into a dive lands to the head ({hits} of {runs}) and now and then switches the lights off ({kos} knockouts, {downs} knockdowns)");
            }

            // ---- the holds from side control and half guard, their escape back to half guard, and a finish
            {
                var lines = new List<string>(); bool ok = true;
                foreach (var (from, level, want) in new[] { (GroundPosition.SideControl, false, SubHold.Americana), (GroundPosition.SideControl, true, SubHold.ArmTriangle), (GroundPosition.HalfGuard, false, SubHold.ArmTriangle) })
                {
                    var r = OnTheMat(0, from, seed: 80); var sim = r.sim;
                    sim.ground.lastStrike = sim.ground.timer; sim.f[0].subCooldown = 0;
                    r.Step(new FighterCommand { kick = true, level = level }, default);
                    bool on = sim.hold != null && sim.hold.hold == want && Said(r, FightEventType.SubAttempt, FightSim.HoldName(want));
                    for (int k = 0; k < 60 * 30 && sim.hold != null; k++) r.Step(default, GoodTaps(sim, 1));
                    bool back = sim.hold == null && sim.ground != null && sim.ground.position == GroundPosition.HalfGuard && sim.result == null && Said(r, FightEventType.Recover, "BACK TO HALF GUARD");
                    lines.Add($"{from}{(level ? " with LEVEL" : "")}: {(on ? want.ToString() : "no " + want)}, fought off: {(back ? "back to half guard" : sim.ground?.position.ToString() ?? "standing")}");
                    ok &= on && back;
                }
                Check(ok, "rules012: SUB on top: " + string.Join("; ", lines));
                foreach (var (level, want) in new[] { (false, SubHold.Americana), (true, SubHold.ArmTriangle) })
                {
                    var r = OnTheMat(0, GroundPosition.SideControl, seed: 81); var sim = r.sim;
                    sim.ground.lastStrike = sim.ground.timer; sim.f[0].subCooldown = 0;
                    r.Step(new FighterCommand { kick = true, level = level }, default);
                    for (int k = 0; k < 60 * 30 && sim.result == null; k++) r.Step(GoodTaps(sim, 0), default);
                    Check(sim.result != null && sim.result.winner == 0 && sim.result.method == FightMethod.Submission && Said(r, FightEventType.SubTap, FightSim.HoldName(want)),
                          $"rules012: the {FightSim.HoldName(want).ToLowerInvariant()} makes him tap ({sim.result?.method} {sim.result?.detail})");
                }
            }

            // ---- ground and pound by position, and the knee to the body
            {
                var r = OnTheMat(0, GroundPosition.Guard, seed: 90); var sim = r.sim;
                var power = new Dictionary<GroundPosition, float>();
                foreach (var p in new[] { GroundPosition.Guard, GroundPosition.HalfGuard, GroundPosition.SideControl, GroundPosition.Mount })
                {
                    float sum = 0; int n = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        sim.DebugPosition(p); sim.f[1].hp = 100; sim.f[1].daze = 0; sim.f[0].stamina = 100; sim.f[1].stamina = 100;
                        int at = r.log.Count;
                        r.Step(new FighterCommand { cross = true }, default); r.Run(40);
                        foreach (var e in r.log.Skip(at)) if (e.type == FightEventType.Hit && e.attacker == 0 && e.move != null && e.move.id == "ground_punch") { sum += e.damage; n++; }
                        if (sim.ground == null) { sim.DebugStartTakedown(0); r.Run(150); }
                    }
                    power[p] = n > 0 ? sum / n : 0f;
                }
                string Pw(GroundPosition p) => $"{p} {power[p]:0.0}";
                Check(power[GroundPosition.Mount] > power[GroundPosition.SideControl] && power[GroundPosition.SideControl] > power[GroundPosition.HalfGuard] && power[GroundPosition.HalfGuard] > power[GroundPosition.Guard],
                      "rules012: a ground punch hits harder the better the position: " + string.Join(", ", new[] { GroundPosition.Guard, GroundPosition.HalfGuard, GroundPosition.SideControl, GroundPosition.Mount }.Select(Pw)));

                if (sim.ground == null) { sim.DebugStartTakedown(0); r.Run(150); }
                sim.DebugPosition(GroundPosition.SideControl); sim.f[1].hp = 100; sim.f[1].stamina = 100;
                int at2 = r.log.Count; float st = sim.f[1].stamina;
                r.Step(new FighterCommand { lowKick = true }, default);
                string moving = sim.f[0].move?.id;
                r.Run(40);
                var knee = r.log.Skip(at2).FirstOrDefault(e => (e.type == FightEventType.Hit || e.type == FightEventType.Blocked) && e.move != null && e.move.id == "ground_knee");
                Check(moving == "ground_knee" && knee.move != null && knee.point.y < .5f && sim.f[1].stamina < st,
                      $"rules012: LOW KICK in side control is a knee to the body ({moving}; lands at {knee.point.y:0.00} m, his stamina {st:0} → {sim.f[1].stamina:0})");
            }

            // ---- the class: seven holds, the first four from on top
            {
                var order = string.Join(" ", SubLesson.Order);
                Check(order == "Armbar RearNaked Americana ArmTriangle Triangle Kimura Guillotine" && SubLesson.OnTop == 4,
                      $"rules012: the submission class teaches seven holds, four from on top: {order}");
            }

            // ---- the CPU fighters use all of it
            CpuGround012();
        }

        /// <summary>CPU against CPU (Normal) on the mat: every new piece of the ground game turns up in their fights.</summary>
        static void CpuGround012()
        {
            var pairs = new[] { ("sparring_wr", "clepto"), ("clepto", "sparring_wr"), ("ben", "tp"), ("sparring_wr", "sparring_mt"), ("tp", "sparring_wr"), ("clepto", "ben"), ("sparring_wr", "tp"), ("blake", "sparring_wr") };
            var all = new List<Rig>(); int fights = 0, seconds = 0;
            foreach (var (a, b) in pairs)
                for (int seed = 0; seed < 4; seed++)
                {
                    var r = Soak(a, b, 1200 + seed * 17 + fights, 60 * 300, out _);
                    all.Add(r); fights++; seconds += r.ticks / 60;
                }
            int Sum(Func<Rig, int> f) => all.Sum(f);
            var tally = new (string what, int n, bool must)[]
            {
                ("passes to half guard", Sum(r => Count(r, FightEventType.GroundPass, "HALF GUARD")), true),
                ("passes to side control", Sum(r => Count(r, FightEventType.GroundPass, "SIDE CONTROL")), true),
                ("passes to the mount", Sum(r => Count(r, FightEventType.GroundPass, "FULL MOUNT")), true),
                ("escapes from the mount to half guard", Sum(r => Count(r, FightEventType.Recover, "ESCAPES TO HALF GUARD")), false),
                ("shrimps back to the guard", Sum(r => Count(r, FightEventType.Recover, "SHRIMPS BACK")), false),
                ("back to full guard", Sum(r => Count(r, FightEventType.Recover, "BACK TO FULL GUARD")), false),
                ("ways back (any)", Sum(r => Count(r, FightEventType.Recover, "HALF GUARD") + Count(r, FightEventType.Recover, "GUARD")), true),
                ("wall-walks", Sum(r => Count(r, FightEventType.Recover, "WALL-WALKS")), false),
                ("technical stand-ups", Sum(r => Count(r, FightEventType.StandUp, "TECHNICAL STAND-UP")), false),
                ("drags back down", Sum(r => Count(r, FightEventType.TakedownLanded, "DRAGGED BACK DOWN")), false),
                ("stands over him", Sum(r => Count(r, FightEventType.StandUp, "STANDS UP")), true),
                ("up-kicks", Sum(r => r.log.Count(e => (e.type == FightEventType.Hit || e.type == FightEventType.Blocked || e.type == FightEventType.Whiff) && e.move != null && e.move.id == "up_kick")), true),
                ("dives in", Sum(r => Count(r, FightEventType.TakedownLanded, "DIVES IN")), false),
                ("knees to the body", Sum(r => r.log.Count(e => (e.type == FightEventType.Hit || e.type == FightEventType.Blocked) && e.move != null && e.move.id == "ground_knee")), true),
                ("americanas", Sum(r => Count(r, FightEventType.SubAttempt, "AMERICANA")), false),
                ("arm-triangles", Sum(r => Count(r, FightEventType.SubAttempt, "ARM-TRIANGLE")), false),
                ("the new holds (any)", Sum(r => Count(r, FightEventType.SubAttempt, "AMERICANA") + Count(r, FightEventType.SubAttempt, "ARM-TRIANGLE")), true),
                ("sweeps", Sum(r => r.log.Count(e => e.type == FightEventType.Sweep)), false),
            };
            string list = string.Join(", ", tally.Select(t => $"{t.what} {t.n}"));
            Info($"cpu012: {fights} CPU fights ({seconds / 60} min): {list}");
            int Ended(FightMethod m) => all.Count(r => r.sim.phase == FightPhase.Over && r.sim.result != null && r.sim.result.method == m);
            int newTaps = all.Count(r => r.sim.phase == FightPhase.Over && r.sim.result != null && r.sim.result.method == FightMethod.Submission
                                         && (r.sim.result.detail.Contains("AMERICANA") || r.sim.result.detail.Contains("ARM-TRIANGLE")));
            Info($"cpu012: how they ended: {Ended(FightMethod.KO)} knockouts, {Ended(FightMethod.TKO)} TKOs, {Ended(FightMethod.Submission)} submissions ({newTaps} with the new holds), "
                 + $"{Ended(FightMethod.Decision)} decisions, {Ended(FightMethod.Draw)} draws, {all.Count(r => r.sim.phase != FightPhase.Over)} still going after five minutes");
            var missing = tally.Where(t => t.must && t.n == 0).Select(t => t.what).ToList();
            Check(missing.Count == 0, $"cpu012: the CPU fighters use the new ground game in {fights} fights" + (missing.Count > 0 ? ": never " + string.Join(", ", missing) : ""));
            int tooMany = all.Count(r => r.log.Count(e => e.type == FightEventType.GroundPass) > 40);
            Check(tooMany == 0, $"cpu012: nobody passes back and forth without end ({tooMany} fights with over 40 passes)");
        }

        // ------------------------------------------------------------------ on every skin

        static readonly (string name, HumanBodyBones a, HumanBodyBones b, float r, bool arm)[] Capsules012 =
        {
            ("torso", HumanBodyBones.Hips, HumanBodyBones.Neck, .095f, false), ("head", HumanBodyBones.Head, HumanBodyBones.Head, .085f, false),
            ("left thigh", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, .06f, false), ("right thigh", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, .06f, false),
            ("left shin", HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, .045f, false), ("right shin", HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, .045f, false),
            ("left arm", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, .042f, true), ("right arm", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, .042f, true),
            ("left forearm", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, .036f, true), ("right forearm", HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, .036f, true),
        };

        /// <summary>How far the two bodies go into each other, as capsules round the bones (torso, head, thighs, shins, arms; arm against arm is
        /// left out, they hold each other): the deepest overlap and where. Bodies pressed together overlap a centimetre or two.</summary>
        static (float depth, string where) Overlap012(OctagonFightDirector dir)
        {
            float worst = -9f; string where = "";
            var seg = new (Vector3 p, Vector3 q, float r, string n, bool arm)[2][];
            for (int i = 0; i < 2; i++)
            {
                float sc = dir.Sim.f[i].Scale;
                var list = new List<(Vector3, Vector3, float, string, bool)>();
                foreach (var c in Capsules12())
                {
                    Vector3 p = BoneAt(dir, i, c.a), q = BoneAt(dir, i, c.b);
                    if (float.IsNaN(p.x) || float.IsNaN(q.x)) continue;
                    if (c.a == HumanBodyBones.Head)
                    {
                        Vector3 neck = BoneAt(dir, i, HumanBodyBones.Neck);
                        Vector3 upn = float.IsNaN(neck.x) ? Vector3.up : (p - neck).normalized;
                        p += upn * (.03f * sc); q = p + upn * (.10f * sc);
                    }
                    list.Add((p, q, c.r * sc, c.name, c.arm));
                }
                seg[i] = list.ToArray();
            }
            foreach (var x in seg[0])
                foreach (var y in seg[1])
                {
                    if (x.arm && y.arm) continue;
                    float d = CombatGeometry.SegmentSegmentDistance(x.p, x.q, y.p, y.q), depth = x.r + y.r - d;
                    if (depth > worst) { worst = depth; where = $"red's {x.n} in blue's {y.n}"; }
                }
            return (worst, where);
        }

        static IEnumerable<(string name, HumanBodyBones a, HumanBodyBones b, float r, bool arm)> Capsules12() => Capsules012;

        /// <summary>Build 012, "-labMoves ground012" (and the full lab run): every new position on every body. Each fighter of the roster is on top
        /// of the next one (the last one on the first) in half guard (still and punching), side control (still, an elbow, the knee to the body),
        /// half way up the fence, and standing over him on his back (still and the up-kick landing). The skin of both is measured against the mat
        /// (nothing through it, both on it or standing on it), the bodies against each other (nothing through the other), and a picture of each
        /// goes on one sheet per scene (g12_half.png ...), in roster order.</summary>
        static void Ground012(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var roster = dir.Data.fighters; int n = roster.Length;
            string[] scenes = { "half", "half_rest", "half_punch", "side", "side_rest", "side_elbow", "side_knee", "wall", "on_back", "up_kick" };
            var shots = scenes.ToDictionary(s => s, s => new List<Color32[]>());
            var bad = scenes.ToDictionary(s => s, s => new List<string>());
            var notes = scenes.ToDictionary(s => s, s => new List<string>());
            var deep = scenes.ToDictionary(s => s, s => (lo: 9f, hi: -9f, over: -9f));
            Info("ground012 on every skin: each sheet runs " + string.Join(", ", Enumerable.Range(0, n).Select(i => roster[i].id + " on " + roster[(i + 1) % n].id)));
            for (int ia = 0; ia < n; ia++)
            {
                int ib = (ia + 1) % n; string pair = roster[ia].id + " on " + roster[ib].id;
                dir.DebugStartFight(0, ia, ib);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 1.0f);
                var sim = dir.Sim;
                void Tick(FighterCommand a = default, FighterCommand b = default) { sim.Tick(a, b); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                void Ticks(int k) { for (int t = 0; t < k; t++) Tick(); }
                void ToContact(int who) { var s = sim.f[who]; for (int t = 0; t < 40 && s.move != null && s.moveTime < s.Startup - .5f * FightSim.Dt; t++) Tick(); }
                void Fresh() { for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; sim.f[i].subCooldown = 0; } }
                void Down()
                {
                    sim.DebugStartTakedown(0);
                    for (int t = 0; t < 200 && !(sim.f[0].mode == FighterMode.Ground && sim.f[1].mode == FighterMode.Ground); t++) Tick();
                    Fresh();
                }
                void Look(string scene, Vector3 focus, Vector3 from, float dist, float upBy, bool mat)
                {
                    var s0 = SkinHeights(dir.DebugView(0)); var s1 = SkinHeights(dir.DebugView(1));
                    var (over, where) = Overlap012(dir);
                    // Build 015: Clepto's locs hang below his back and are skinned to his chest: under him they count as back (LocsUnder015)
                    float locs0 = LocsUnder015(roster[ia].model), locs1 = LocsUnder015(roster[ib].model);
                    float Lifted(KeyValuePair<string, float> e, float locs) => e.Value + (e.Key == "back" ? locs : 0f);
                    float lo0 = s0.Min(e => Lifted(e, locs0)), lo1 = s1.Min(e => Lifted(e, locs1));
                    string Low(Dictionary<string, float> h) { var e = h.OrderBy(x => x.Value).First(); return $"{e.Key} {e.Value * 100:0.0}"; }
                    string Cm(Dictionary<string, float> h, params string[] parts) => string.Join(" ", parts.Where(h.ContainsKey).Select(p => $"{p} {h[p] * 100:0.0}"));
                    notes[scene].Add($"{pair}: lowest skin {roster[ia].id} {Low(s0)} cm, {roster[ib].id} {Low(s1)} cm; overlap {over * 100:0.0} cm ({where}); under: {Cm(s1, "back", "hips", "head", "feet")}; on top: {Cm(s0, "shins", "feet", "hips")}");
                    foreach (var (who, skin, locs) in new[] { (roster[ia].id, s0, locs0), (roster[ib].id, s1, locs1) })
                        foreach (var e in skin)
                            if (Lifted(e, locs) < (e.Key == "shins" ? -.05f : -.035f)) bad[scene].Add($"{pair}: {who}'s {e.Key} {e.Value * -100:0.0} cm into the mat");
                    if (mat && Mathf.Max(lo0, lo1) > .05f) bad[scene].Add($"{pair}: {(lo0 > lo1 ? roster[ia].id : roster[ib].id)} {Mathf.Max(lo0, lo1) * 100:0.0} cm over the mat");
                    if (over > .06f) bad[scene].Add($"{pair}: {over * 100:0.0} cm through each other ({where})");
                    var d = deep[scene]; deep[scene] = (Mathf.Min(d.lo, Mathf.Min(lo0, lo1)), Mathf.Max(d.hi, Mathf.Max(lo0, lo1)), Mathf.Max(d.over, over));
                    if ((scene.StartsWith("half") || scene == "side_elbow") && sim.ground != null)
                    {
                        // where the legs are (cm from the hips of the one underneath: along him toward his head, to the side passed, up)
                        Vector3 ax = sim.ground.axis, ps = CombatGeometry.RightOf(ax) * sim.ground.side;
                        Vector3 o = (BoneAt(dir, 1, HumanBodyBones.LeftUpperLeg) + BoneAt(dir, 1, HumanBodyBones.RightUpperLeg)) * .5f;
                        string J(int i, HumanBodyBones bn) { var v = BoneAt(dir, i, bn) - o; return $"({Vector3.Dot(v, ax) * 100:0} {Vector3.Dot(v, ps) * 100:0} {v.y * 100:0})"; }
                        Info($"      {scene} {pair} legs: red hips L{J(0, HumanBodyBones.LeftUpperLeg)} R{J(0, HumanBodyBones.RightUpperLeg)} knees L{J(0, HumanBodyBones.LeftLowerLeg)} R{J(0, HumanBodyBones.RightLowerLeg)} ankles L{J(0, HumanBodyBones.LeftFoot)} R{J(0, HumanBodyBones.RightFoot)}; blue hips L{J(1, HumanBodyBones.LeftUpperLeg)} R{J(1, HumanBodyBones.RightUpperLeg)} knees L{J(1, HumanBodyBones.LeftLowerLeg)} R{J(1, HumanBodyBones.RightLowerLeg)} ankles L{J(1, HumanBodyBones.LeftFoot)} R{J(1, HumanBodyBones.RightFoot)}");
                    }
                    float fov = cam.fieldOfView; Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
                    cam.fieldOfView = 34f; cam.transform.position = focus + from.normalized * dist + Vector3.up * upBy; cam.transform.LookAt(focus);
                    ReadScene(cam, rt); shots[scene].Add(ReadScene(cam, rt));
                    cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
                }
                Vector3 Mid(float h) => (sim.f[0].pos + sim.f[1].pos) * .5f + Vector3.up * h;
                Down();
                if (sim.ground == null) { foreach (var s in scenes) bad[s].Add($"{pair}: the takedown did not reach the mat"); continue; }

                // half guard: still, then a punch landing
                sim.DebugPosition(GroundPosition.HalfGuard); sim.ground.lastStrike = sim.ground.timer; Ticks(45);
                Vector3 side = CombatGeometry.RightOf(sim.ground.axis);
                Look("half", Mid(.45f), side, 2.7f, .45f, true);
                sim.ground.lastStrike = sim.ground.timer - 3f; Ticks(45); // settled: the chest down on him
                Look("half_rest", Mid(.45f), side, 2.7f, .45f, true);
                Fresh(); Tick(new FighterCommand { cross = true }); ToContact(0);
                Look("half_punch", Mid(.45f), side, 2.7f, .45f, true);
                Ticks(30);

                // side control: still, an elbow, the knee (filmed from the far side, the top fighter facing the camera across the other one)
                sim.DebugPosition(GroundPosition.SideControl); sim.ground.lastStrike = sim.ground.timer; Ticks(45);
                Vector3 S = CombatGeometry.RightOf(sim.ground.axis) * sim.ground.side;
                Look("side", Mid(.40f), -S, 2.6f, .55f, true);
                sim.ground.lastStrike = sim.ground.timer - 3f; Ticks(45); // settled: chest on chest
                Look("side_rest", Mid(.40f), -S, 2.6f, .55f, true);
                Fresh(); Tick(new FighterCommand { hook = true }); ToContact(0);
                Look("side_elbow", Mid(.40f), -S, 2.6f, .55f, true);
                Ticks(36);
                Fresh(); Tick(new FighterCommand { lowKick = true }); ToContact(0);
                Look("side_knee", Mid(.40f), -S, 2.6f, .55f, true);
                Ticks(36);

                // half way up the fence (sat up against it, starting to rise)
                sim.DebugPosition(GroundPosition.Guard); ToTheFence(sim); Ticks(50);
                sim.DebugWallWalk(); Ticks(Mathf.RoundToInt(FightSim.WallWalkSeconds * .45f / FightSim.Dt));
                if (sim.ground == null || sim.ground.position != GroundPosition.WallWalk) bad["wall"].Add($"{pair}: no wall-walk ({sim.ground?.position})");
                else
                {
                    Vector3 nn = sim.ground.fence;
                    Look("wall", Mid(.55f), CombatGeometry.RightOf(nn), 3.0f, .35f, true);
                }
                for (int t = 0; t < 120 && sim.ground != null; t++) Tick();

                // on his back with the other one standing over him: still, then the up-kick landing
                Settle(dir, 1.0f); Down();
                if (sim.ground == null) { bad["on_back"].Add($"{pair}: the second takedown did not reach the mat"); continue; }
                sim.DebugStandOver(); Ticks(45);
                if (sim.f[1].mode != FighterMode.OnBack) { bad["on_back"].Add($"{pair}: not on his back ({sim.f[1].mode})"); continue; }
                {
                    var a = sim.f[0]; var b = sim.f[1];
                    Vector3 way = CombatGeometry.Flat(a.pos - b.pos); if (way.sqrMagnitude < 1e-4f) way = Vector3.right; way.Normalize();
                    a.pos = b.pos + way * 1.05f; a.vel = Vector3.zero; a.yaw = Mathf.Atan2(-way.x, -way.z); b.modeTime = 0f;
                }
                Ticks(24);
                Vector3 line = CombatGeometry.Flat(sim.f[0].pos - sim.f[1].pos).normalized;
                Look("on_back", Mid(.60f), CombatGeometry.RightOf(line), 3.0f, .30f, true);
                sim.f[1].modeTime = 0f; Tick(default, new FighterCommand { kick = true }); ToContact(1);
                Look("up_kick", Mid(.60f), CombatGeometry.RightOf(line), 3.0f, .30f, true);
            }
            foreach (var s in scenes)
            {
                foreach (var l in notes[s]) Info($"g12_{s} {l}");
                if (shots[s].Count > 0) WriteTiles("g12_" + s, shots[s], rt.width, rt.height, 4);
                var d = deep[s];
                Check(bad[s].Count == 0 && notes[s].Count == n,
                      $"ground012 {s.Replace('_', ' ')} on every skin ({notes[s].Count} of {n}): nothing in the mat (lowest skin {d.lo * 100:0.0} cm), both on it or standing on it (highest of the lowest {d.hi * 100:0.0} cm, at most 5), not through each other (deepest {d.over * 100:0.0} cm, at most 6)"
                      + (bad[s].Count > 0 ? ":\n      " + string.Join("\n      ", bad[s].Take(14)) : ""));
            }
        }

        /// <summary>Build 012, "-labMoves film012": the new ground game filmed in sheets of frames from the side (f12_*.png), Clepto on TP: the pass
        /// from guard to half guard, side control and the mount; the escapes back; ground and pound from side control (punch, elbow, knee); the
        /// wall-walk into the clinch; the technical stand-up and the drag; standing over him, the up-kick and the dive; the americana and the
        /// arm-triangle going on and being finished.</summary>
        static void Film012(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("film012: roster ids missing"); return; }
            FightSim sim = null;
            var frames = new List<Color32[]>();
            void Fresh()
            {
                dir.DebugStartFight(0, a, b);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) smr.forceMatrixRecalculationPerRender = true;
                Settle(dir, 1.0f); sim = dir.Sim;
            }
            void Tick(FighterCommand ca = default, FighterCommand cb = default) { sim.Tick(ca, cb); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
            void Down()
            {
                sim.DebugStartTakedown(0);
                for (int t = 0; t < 200 && !(sim.f[0].mode == FighterMode.Ground && sim.f[1].mode == FighterMode.Ground); t++) Tick();
                for (int i = 0; i < 2; i++) { sim.f[i].hp = 100; sim.f[i].stamina = 100; sim.f[i].daze = 0; }
            }
            Vector3 view = Vector3.right; float high = .45f, far = 2.8f;
            void Frame()
            {
                Vector3 focus = (sim.f[0].pos + sim.f[1].pos) * .5f + Vector3.up * high;
                float fov = cam.fieldOfView; Vector3 was = cam.transform.position; Quaternion turn = cam.transform.rotation;
                cam.fieldOfView = 34f; cam.transform.position = focus + view.normalized * far + Vector3.up * .45f; cam.transform.LookAt(focus);
                ReadScene(cam, rt); frames.Add(ReadScene(cam, rt));
                cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(was, turn);
            }
            void Film(int ticks, int every, Func<int, FighterCommand> ca = null, Func<int, FighterCommand> cb = null)
            {
                for (int k = 0; k < ticks; k++) { Tick(ca != null ? ca(k) : default, cb != null ? cb(k) : default); if (k % every == every - 1) Frame(); }
            }
            void Sheet(string name) { if (frames.Count > 0) WriteTiles("f12_" + name, frames, rt.width, rt.height, 6); Info($"film012 {name}: {frames.Count} frames"); frames.Clear(); }
            try
            {
                // the pass ladder and the way back
                Fresh(); Down();
                if (sim.ground == null) { Fail("film012: no takedown"); return; }
                view = CombatGeometry.RightOf(sim.ground.axis); high = .45f;
                Film(12, 6);
                foreach (var p in new[] { GroundPosition.HalfGuard, GroundPosition.SideControl, GroundPosition.Mount }) { sim.DebugShift(p); Film(42, 6); }
                Sheet("pass");
                for (int k = 0; k < 2; k++) { sim.DebugEscape(); Film(42, 6); }
                sim.DebugShift(GroundPosition.HalfGuard); Film(36, 6); sim.DebugShift(GroundPosition.SideControl); Film(36, 6);
                sim.DebugEscape(); Film(42, 6);
                Sheet("escape");
                // ground and pound from side control
                sim.DebugShift(GroundPosition.HalfGuard); Film(30, 10); sim.DebugShift(GroundPosition.SideControl); Film(36, 12);
                view = -CombatGeometry.RightOf(sim.ground.axis) * sim.ground.side; high = .40f;
                foreach (var c in new[] { new FighterCommand { cross = true }, new FighterCommand { hook = true }, new FighterCommand { lowKick = true }, new FighterCommand { jab = true, level = true } })
                    Film(36, 3, k => k == 0 ? c : default);
                Sheet("side_gnp");
                // the wall-walk into the clinch
                sim.DebugShift(GroundPosition.Guard); ToTheFence(sim); for (int k = 0; k < 50; k++) Tick();
                view = (CombatGeometry.RightOf(sim.ground.axis) - sim.ground.axis * .8f).normalized; high = .55f; far = 3.1f; // from inside the cage, three-quarter on
                sim.DebugWallWalk(); Film(Mathf.RoundToInt(FightSim.WallWalkSeconds / FightSim.Dt) + 30, 6);
                Sheet("wall_walk");
                // the technical stand-up, and the drag
                Fresh(); Down(); view = CombatGeometry.RightOf(sim.ground.axis); high = .6f; far = 3.2f;
                Film(6, 6); sim.DebugEscape(); Film(60, 4);
                Fresh(); Down(); Film(6, 6); sim.DebugEscape(); sim.f[0].grappleCooldown = 0;
                Film(70, 4, k => k == 2 ? new FighterCommand { grapple = true } : default);
                Sheet("stand_up");
                // standing over him: the up-kick and the dive
                Fresh(); Down(); view = CombatGeometry.RightOf(sim.ground.axis); high = .6f; far = 3.2f;
                Film(6, 6, k => k == 0 ? new FighterCommand { slip = true } : default); Film(40, 5);
                {
                    var x = sim.f[0]; var y = sim.f[1];
                    Vector3 way = CombatGeometry.Flat(x.pos - y.pos); if (way.sqrMagnitude < 1e-4f) way = Vector3.right; way.Normalize();
                    x.pos = y.pos + way * 1.05f; x.vel = Vector3.zero; x.yaw = Mathf.Atan2(-way.x, -way.z); y.modeTime = 0f;
                    view = CombatGeometry.RightOf(way);
                }
                Film(12, 6);
                Film(40, 2, null, k => k == 0 ? new FighterCommand { kick = true } : default);
                {
                    var x = sim.f[0]; var y = sim.f[1];
                    if (y.mode == FighterMode.OnBack)
                    {
                        Vector3 way = CombatGeometry.Flat(x.pos - y.pos).normalized; x.pos = y.pos + way * 1.6f; x.mode = FighterMode.Neutral; x.move = null; y.modeTime = 0f;
                        Film(60, 3, k => k == 0 ? new FighterCommand { grapple = true } : default);
                    }
                }
                Sheet("on_back");
                // the holds from side control
                foreach (bool level in new[] { false, true })
                {
                    Fresh(); Down(); sim.DebugPosition(GroundPosition.SideControl); for (int k = 0; k < 40; k++) Tick();
                    view = -CombatGeometry.RightOf(sim.ground.axis) * sim.ground.side; high = .40f; far = 2.6f;
                    sim.ground.lastStrike = sim.ground.timer; sim.f[0].subCooldown = 0;
                    Film(6, 6, k => k == 0 ? new FighterCommand { kick = true, level = level } : default);
                    sim.DebugHoldLimit(60f);
                    Film(150, 8, k => GoodTaps(sim, 0));
                    Film(60, 10);
                    Sheet(level ? "arm_triangle" : "americana");
                }
            }
            catch (Exception e) { Fail("film012: " + e); }
        }
    }
}
