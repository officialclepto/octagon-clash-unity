using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 017: Cage Wars (footwork, the cage)

        static void Labs017(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("footwork017")) { Footwork017(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("footwork017"); }
            if (want("rules017")) { Rules017(dir.Data); Lap("rules017"); }
            if (want("wall017")) { Wall017(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("wall017"); }
            if (want("broadcast017")) { Broadcast017(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("broadcast017"); }
            if (want("cage017")) { Cage017(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("cage017"); }
        }

        /// <summary>"-labMoves wall017": up the fence from the mat, and the back taken on the way up (forced in the lab so it is always filmed): the
        /// frames of the climb and of the turn into back control, two bodies, side on along the fence.</summary>
        static void Wall017(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var tiles = new List<Color32[]>();
            int[] whos = { 0, 3 };
            float worstJump = 0f;
            foreach (int who in whos)
            {
                int other = (who + 1) % dir.Data.fighters.Length;
                dir.DebugStartFight(0, other, who, false);
                var sim = dir.Sim;
                Settle(dir, 1f);
                Unfreeze014();
                Vector3 n = FightSim.WallNormal(0), along = CombatGeometry.RightOf(n);
                sim.f[0].pos = n * 2.6f; sim.f[1].pos = n * 3.3f;
                sim.DebugStartTakedown(0);
                for (int t = 0; t < 120; t++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
                if (sim.ground == null) { Info($"wall017 {dir.Data.fighters[who].id}: no ground"); continue; }
                sim.ground.fence = n; sim.ground.position = GroundPosition.WallWalk; sim.ground.posTime = sim.ground.timer;
                int walk = Mathf.RoundToInt(FightSim.WallWalkSeconds * .55f / FightSim.Dt);
                var hips = dir.DebugView(1).Bone(HumanBodyBones.Hips);
                Vector3 lastHips = hips.position;
                for (int t = 0; t < walk + 50; t++)
                {
                    sim.Tick(default, default); sim.events.Clear();
                    if (t == walk && sim.ground != null)
                    {
                        var g = sim.ground; // the back take, forced
                        g.was = GroundPosition.WallWalk; g.position = GroundPosition.Back; g.posTime = g.timer; g.lastStrike = g.timer; g.escape = 10f; g.backTime = g.timer; g.turnAway = -1;
                        sim.f[0].upright = sim.f[1].upright = 0f;
                    }
                    dir.DebugRender(FightSim.Dt);
                    if (t > 0) worstJump = Mathf.Max(worstJump, (hips.position - lastHips).magnitude / FightSim.Dt);
                    lastHips = hips.position;
                    if (t == walk / 4 || t == walk / 2 || t == walk - 1 || t == walk + 4 || t == walk + 12 || t == walk + 24 || t == walk + 45)
                    {
                        Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f;
                        tiles.Add(SideView(cam, rt, mid, along * 2.6f - n * .7f, .7f, .6f, 44));
                    }
                }
            }
            if (tiles.Count > 0) WriteTiles("wall017", tiles, rt.width, rt.height, 7);
            Info($"wall017: the held man's hips move at most {worstJump:0.0} m/s in a frame");
            Check(worstJump < 6f, $"wall017: no jump of the body up the fence or into the back take ({worstJump:0.0} m/s at worst)");
        }

        /// <summary>"-labMoves broadcast017": a man pinned on the fence through the game's own camera (it comes down low by the cage), the
        /// announcer's cage calls, and the frames as a player sees them.</summary>
        static void Broadcast017(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var voice = dir.DebugVoice; var said = voice.Said;
            dir.DebugStartFight(0, 0, 1, false);
            var sim = dir.Sim;
            Settle(dir, 3.0f);
            Unfreeze014();
            Vector3 n = FightSim.WallNormal(1);
            sim.f[0].pos = n * 3.30f; sim.f[1].pos = n * 3.88f;
            said.Clear();
            sim.DebugStartClinch(0);
            var tiles = new List<Color32[]>();
            float low0 = dir.DebugFightCamera.CageLow;
            for (int t = 0; t < 200; t++)
            {
                sim.Tick(t > 90 && t < 150 ? new FighterCommand { move = new Vector2(0, 1) } : default, default);
                dir.DebugProcessEvents(); sim.events.Clear();
                dir.DebugRender(FightSim.Dt);
                if (sim.clinch == null) break;
                if (t == 2 || t == 60 || t == 130 || t == 190) tiles.Add(ReadScene(cam, rt));
            }
            float low = dir.DebugFightCamera.CageLow;
            if (tiles.Count > 0) WriteTiles("broadcast017", tiles, rt.width, rt.height, 4);
            Info($"broadcast017: low cage camera {low0:0.00} -> {low:0.00}; said {string.Join(", ", said)}");
            Check(low > .9f, $"broadcast017: pinned on the fence the camera comes down by the cage ({low:0.00})");
            Check(said.Contains(Announcer.CagePinned), "broadcast017: the announcer calls the man pinned on the fence");
            var wrong = new List<string>();
            foreach (var (type, text, line) in new[] { (FightEventType.ClinchReversal, "SWITCHES! HIS BACK IS ON THE FENCE", Announcer.CageReversal),
                         (FightEventType.TakedownLanded, "DRIVES HIM INTO THE FENCE!", Announcer.CageSlam), (FightEventType.Callout, "TAKES HIS BACK ON THE FENCE!", Announcer.CageBack),
                         (FightEventType.TakedownLanded, "TAKEDOWN!", Announcer.Takedown) })
            {
                said.Clear(); dir.DebugVoiceEvent(type, 0, text);
                if (said.Count == 0 || said[0] != line) wrong.Add($"{text}: {(said.Count > 0 ? said[0] : "nothing")}");
            }
            Check(wrong.Count == 0, "broadcast017: the cage calls (a switch, a slam, the back on the fence) " + (wrong.Count == 0 ? "are made" : string.Join("; ", wrong)));
        }

        /// <summary>"-labMoves cage017": every body pinned on the fence by the next one: the held man's back on the chain-link, the fence pushed out
        /// behind him, the lean, the double leg; filmed side on along the fence and from the middle of the cage.</summary>
        static void Cage017(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int count = dir.Data.fighters.Length;
            var tiles = new List<Color32[]>();
            float worstBack = 0f, leastBulge = 9f; int slams0 = 0; string worstWho = "";
            var lookedAt = new HashSet<int> { 0, 1, 3, 6 };
            for (int who = 0; who < count; who++)
            {
                int dom = (who + 1) % count;
                dir.DebugStartFight(0, dom, who, false);
                var sim = dir.Sim;
                Settle(dir, 3.0f);
                Unfreeze014();
                Vector3 n = FightSim.WallNormal(0);
                sim.f[0].pos = n * 3.30f; sim.f[1].pos = n * 3.88f;
                sim.f[0].yaw = Mathf.Atan2(n.x, n.z); sim.f[1].yaw = Mathf.Atan2(-n.x, -n.z);
                slams0 = dir.FenceSlams;
                sim.DebugStartClinch(0);
                var held = dir.DebugView(1); var hips = held.Bone(HumanBodyBones.Hips); var chest = held.Bone(HumanBodyBones.UpperChest) ?? held.Bone(HumanBodyBones.Chest);
                float bulge = 0f, back = 9f, chestBack = 9f;
                bool film = lookedAt.Contains(who);
                for (int t = 0; t < 150; t++)
                {
                    // hold the tie still for a second (no breaks, no strikes); then lean; then the double leg
                    var a = t >= 60 && t < 110 ? new FighterCommand { move = new Vector2(0, 1) } : t == 115 ? new FighterCommand { grapple = true, level = true } : default;
                    sim.Tick(a, default);
                    dir.DebugProcessEvents(); sim.events.Clear();
                    dir.DebugRender(FightSim.Dt);
                    if (sim.clinch == null && t < 115) break;
                    if (t > 40 && t < 110)
                    {
                        float dh = Arena.FenceApothem - Vector3.Dot(CombatGeometry.Flat(hips.position), n), dc = chest != null ? Arena.FenceApothem - Vector3.Dot(CombatGeometry.Flat(chest.position), n) : dh;
                        back = Mathf.Min(back, Mathf.Max(dh, dc)); chestBack = Mathf.Min(chestBack, dc);
                        bulge = Mathf.Max(bulge, dir.DebugFence != null ? dir.DebugFence.Biggest : 0f);
                    }
                    if (film && (t == 50 || t == 100 || t == 122 || t == 132))
                    {
                        Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f, along = CombatGeometry.RightOf(n);
                        tiles.Add(SideView(cam, rt, mid, along * 2.7f - n * .4f, .9f, .95f, 42));
                        if (t == 100) tiles.Add(SideView(cam, rt, mid, -n * 3.0f + along * .8f, .6f, 1.0f, 44));
                    }
                }
                Info($"cage017 {dir.Data.fighters[who].id} pinned by {dir.Data.fighters[dom].id}: his back {back * 100f:0} cm off the fence (chest {chestBack * 100f:0}), the fence out {bulge * 100f:0.0} cm, {dir.FenceSlams - slams0} slams");
                if (back > worstBack) { worstBack = back; worstWho = dir.Data.fighters[who].id; }
                leastBulge = Mathf.Min(leastBulge, bulge);
            }
            if (tiles.Count > 0) WriteTiles("cage017", tiles, rt.width, rt.height, 5);
            Check(worstBack < .34f, $"cage017: a pinned back is on the fence (the worst, {worstWho}, {worstBack * 100f:0} cm from it, hips or chest)");
            Check(leastBulge > .02f, $"cage017: the fence gives behind a pinned back (at least {leastBulge * 100f:0.0} cm)");
        }

        struct FootRun { public float slide, slideHi, planted, airBoth, speed; public int steps; }

        /// <summary>One fighter moves forward, back, left and right in his guard and out of it; the feet are watched.
        /// slide: how fast a foot that is down on the mat moves over it (the mean, and the share of planted frames over .25 m/s).</summary>
        static FootRun FootRun017(OctagonFightDirector dir, Camera cam, RenderTexture rt, int who, bool film, string tag)
        {
            dir.DebugStartFight(0, who, (who + 1) % Math.Max(2, dir.Data.fighters.Length), false);
            var sim = dir.Sim;
            Settle(dir, 3.6f);
            Unfreeze014();
            var view = dir.DebugView(0);
            var rig = view?.rig;
            var feet = new[] { view.Bone(HumanBodyBones.LeftFoot), view.Bone(HumanBodyBones.RightFoot) };
            var toes = new[] { view.Bone(HumanBodyBones.LeftToes) ?? feet[0], view.Bone(HumanBodyBones.RightToes) ?? feet[1] };
            var at = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
            var low = new List<float>[] { new List<float>(), new List<float>() };
            var body = new List<Vector3>();
            var shots = new List<Color32[]>();
            int steps0 = rig != null ? rig.StepsTaken : 0;
            Vector2[] legs = { new Vector2(0, 1), new Vector2(0, -1), new Vector2(-1, 0), new Vector2(1, 0), new Vector2(.7f, .7f), new Vector2(0, .35f) };
            int frame = 0, held = 0; float ikErr = 0f, ikMax = 0f, plantMove = 0f, footMove = 0f;
            var why = new Dictionary<string, int>();
            var lastPlant = new Vector3[2]; var lastFoot = new Vector3[2]; bool haveLast = false;
            foreach (var mv in legs)
                for (int guard = 0; guard < 2; guard++)
                    for (int k = 0; k < 50; k++, frame++)
                    {
                        // keep them apart: pull back to the start distance between legs
                        if (k == 0) { float d = CombatGeometry.Flat(sim.f[1].pos - sim.f[0].pos).magnitude; if (d < 2.4f || d > 4.4f) Settle(dir, 3.6f); }
                        sim.Tick(new FighterCommand { move = mv, block = guard == 1 }, default);
                        sim.events.Clear();
                        dir.DebugRender(FightSim.Dt);
                        for (int f = 0; f < 2; f++)
                        {
                            Vector3 p = feet[f].position; at[f].Add(p);
                            low[f].Add(Mathf.Min(p.y, toes[f].position.y));
                        }
                        body.Add(sim.f[0].pos);
                        if (rig != null && tag == "after" && frame < 0)
                            Info($"fw t{frame} mv{mv} spd {sim.f[0].vel.magnitude:0.00} pos {sim.f[0].pos.x:0.000},{sim.f[0].pos.z:0.000} home {rig.DbgHome.x:0.000},{rig.DbgHome.z:0.000} plant {rig.PlantOf(0).x:0.000},{rig.PlantOf(0).z:0.000} " +
                                 $"clip {rig.DbgClip.x:0.000},{rig.DbgClip.z:0.000} afterIK {rig.DbgAfter.x:0.000},{rig.DbgAfter.z:0.000} final {feet[0].position.x:0.000},{feet[0].position.y:0.000},{feet[0].position.z:0.000} step {rig.Stepping(0)} resets {rig.DbgResets}");
                        if (rig != null) { why.TryGetValue(rig.FootworkWhy, out int wn); why[rig.FootworkWhy] = wn + 1; }
                        if (rig != null && rig.FootworkWeight > .95f)
                        {
                            for (int f = 0; f < 2; f++)
                            {
                                if (rig.Stepping(f)) continue;
                                Vector3 pl = rig.PlantOf(f), fp = feet[f].position;
                                float e = CombatGeometry.Flat(fp - pl).magnitude; ikErr += e; ikMax = Mathf.Max(ikMax, e); held++;
                                if (haveLast) { plantMove += CombatGeometry.Flat(pl - lastPlant[f]).magnitude; footMove += CombatGeometry.Flat(fp - lastFoot[f]).magnitude; }
                            }
                            for (int f = 0; f < 2; f++) { lastPlant[f] = rig.PlantOf(f); lastFoot[f] = feet[f].position; }
                            haveLast = true;
                        }
                        else haveLast = false;
                        if (film && mv.y > .9f && guard == 0 && k % 4 == 0 && shots.Count < 12) shots.Add(SideView(cam, rt, sim.f[0].pos, sim.f[0].Right * 2.6f, 1.0f, .45f, 40));
                    }
            if (film && shots.Count > 0) WriteTiles("footwork017_" + tag, shots, rt.width, rt.height, 4);

            var r = new FootRun();
            int planted = 0, fast = 0, both = 0, n = body.Count; float slide = 0f, moved = 0f;
            float Floor(List<float> l) { var o = l.OrderBy(x => x).ToList(); return o[o.Count / 10]; } // the mat under a planted foot (the lowest tenth: not one dip)
            float floor0 = Floor(low[0]), floor1 = Floor(low[1]);
            for (int i = 1; i < n; i++)
            {
                bool up0 = low[0][i] > floor0 + .03f, up1 = low[1][i] > floor1 + .03f;
                if (up0 && up1) both++;
                moved += CombatGeometry.Flat(body[i] - body[i - 1]).magnitude;
                for (int f = 0; f < 2; f++)
                {
                    float fl = f == 0 ? floor0 : floor1;
                    if (low[f][i] > fl + .012f || low[f][i - 1] > fl + .012f) continue;
                    if (CombatGeometry.Flat(body[i] - body[i - 1]).magnitude > .2f) continue; // a reset between legs
                    float v = CombatGeometry.Flat(at[f][i] - at[f][i - 1]).magnitude / FightSim.Dt;
                    planted++; slide += v; if (v > .25f) fast++;
                }
            }
            r.slide = planted > 0 ? slide / planted : 0f;
            r.slideHi = planted > 0 ? (float)fast / planted : 0f;
            r.planted = n > 0 ? planted / (2f * n) : 0f;
            r.airBoth = n > 0 ? (float)both / n : 0f;
            r.speed = n > 0 ? moved / (n * FightSim.Dt) : 0f;
            r.steps = rig != null ? rig.StepsTaken - steps0 : 0;
            Info($"footwork017 {tag} footwork state: " + string.Join(", ", why.Select(kv => kv.Key + " " + kv.Value)));
            if (held > 0) Info($"footwork017 {tag} planted feet: IK miss {ikErr / held * 100f:0.0} cm average, {ikMax * 100f:0.0} cm worst; the plant moves {plantMove / held / FightSim.Dt:0.00} m/s, the foot bone {footMove / held / FightSim.Dt:0.00} m/s ({held} foot-frames)");
            return r;
        }

        /// <summary>"-labMoves footwork017": the feet stand on the mat while the fighter moves, on every body, against the feet of Build 016.</summary>
        static void Footwork017(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int count = dir.Data.fighters.Length;
            AnimatedFighterRig.FootworkOff = true;
            var before = FootRun017(dir, cam, rt, 0, true, "before");
            AnimatedFighterRig.FootworkOff = false;
            Info($"footwork017 before (Build 016 feet, {dir.Data.fighters[0].id}): planted feet slide {before.slide:0.00} m/s on average, {before.slideHi:P0} of planted frames over .25 m/s, " +
                 $"body {before.speed:0.00} m/s, feet down {before.planted:P0}");
            for (int who = 0; who < count; who++)
            {
                string id = dir.Data.fighters[who].id;
                var r = FootRun017(dir, cam, rt, who, who == 0, who == 0 ? "after" : id);
                Info($"footwork017 {id}: planted feet slide {r.slide:0.00} m/s ({r.slideHi:P0} over .25), body {r.speed:0.00} m/s, feet down {r.planted:P0}, both feet up {r.airBoth:P0}, {r.steps} steps");
                Check(r.steps > 20, $"footwork017 {id}: the feet step as he moves ({r.steps} steps)");
                Check(r.slide < Mathf.Max(.12f, before.slide * .45f) && r.slideHi < .15f,
                    $"footwork017 {id}: a foot on the mat stays put ({r.slide:0.00} m/s, {r.slideHi:P0} of planted frames over .25 m/s; Build 016 {before.slide:0.00} m/s, {before.slideHi:P0})");
                Check(r.airBoth < .12f, $"footwork017 {id}: the feet are on the mat, both up only in a quick shuffle ({r.airBoth:P0} of frames)");
            }
        }

        // ------------------------------------------------------------------ the cage rules

        static FightSim New017(CombatData data, int seed) =>
            new FightSim(data, new FightConfig { fighterA = data.fighters[0].id, fighterB = data.fighters[1].id, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = seed, difficulty = Difficulty.Normal });

        /// <summary>A clinch, corner dom in control; on the fence (the other one's back against it) or in the middle.</summary>
        static FightSim Clinch017(CombatData data, int seed, int dom, bool fence)
        {
            var sim = New017(data, seed); Square016(sim, 1f);
            Vector3 n = FightSim.WallNormal(0);
            Vector3 other = fence ? n * 3.88f : n * .29f, mine = fence ? n * 3.30f : -n * .29f;
            sim.f[dom].pos = mine; sim.f[1 - dom].pos = other;
            sim.DebugStartClinch(dom);
            for (int t = 0; t < 30; t++) { sim.Tick(default, default); sim.events.Clear(); }
            return sim;
        }

        static FighterCommand Cmd(int who, int me, FighterCommand c) => who == me ? c : default;

        /// <summary>"-labMoves rules017": the pummel, the fence, leaning, the double leg and the whizzer, circling out, the switch, the knee to the
        /// thigh, the back taken on the way up the fence, the fence behind a head on the mat; and the CPU using all of it.</summary>
        static void Rules017(CombatData data)
        {
            Check(CombatData.CurrentVersion >= 8 && data.version == CombatData.CurrentVersion && data.Move("clinch_thigh_knee") != null, // (Build 019: version 10)
                $"rules017: the data is version {data.version} (code {CombatData.CurrentVersion}) and has the knee to the thigh");

            // the fence: a clinch walked to it is pinned, one in the middle is not
            {
                var fence = Clinch017(data, 1, 0, true); var mid = Clinch017(data, 1, 0, false);
                Check(FightSim.Pinned(fence.clinch) && !FightSim.Pinned(mid.clinch),
                    $"rules017: a clinch against the fence is pinned ({fence.clinch?.pressCage:0.00}), one in the middle is not ({mid.clinch?.pressCage:0.00})");
            }

            // the pummel: GRAB for the one held wins underhooks; two of them win the position. Inside a strike it works far more often.
            {
                int won = 0, wonBusy = 0, tries = 0, triesBusy = 0, reversed = 0;
                for (int seed = 0; seed < 60; seed++)
                    for (int busy = 0; busy < 2; busy++)
                    {
                        var sim = Clinch017(data, 100 + seed, 0, false);
                        var cl = sim.clinch; int hooks = cl.domHooks;
                        // the one in control throws a knee on the first tick; the one held pummels a few ticks later (inside it) or with nothing going on
                        for (int t = 0; t < 12 && sim.clinch != null; t++)
                        {
                            var a = busy == 1 && t == 0 ? new FighterCommand { kick = true } : default;
                            var b = t == 4 ? new FighterCommand { grapple = true } : default;
                            sim.Tick(a, b); sim.events.Clear();
                        }
                        if (sim.clinch == null) continue;
                        bool w = sim.clinch.domHooks < hooks || sim.clinch.dominant == 1;
                        if (busy == 1) { triesBusy++; if (w) wonBusy++; } else { tries++; if (w) won++; }
                    }
                for (int seed = 0; seed < 20; seed++)
                {
                    var sim = Clinch017(data, 300 + seed, 0, false);
                    for (int t = 0; t < 60 * 8 && sim.clinch != null && sim.clinch.dominant == 0; t++) { sim.Tick(default, new FighterCommand { grapple = t % 30 == 0 }); sim.events.Clear(); }
                    if (sim.clinch != null && sim.clinch.dominant == 1) reversed++;
                }
                float rate = tries > 0 ? (float)won / tries : 0f, rateBusy = triesBusy > 0 ? (float)wonBusy / triesBusy : 0f;
                Info($"rules017 pummel: {won}/{tries} won with nothing going on, {wonBusy}/{triesBusy} inside his knee; {reversed}/20 reversed within 8 s of pummelling");
                Check(rateBusy > rate + .15f, $"rules017: a pummel inside his strike goes in more often ({rateBusy:P0} against {rate:P0})");
                Check(reversed >= 8, $"rules017: two underhooks win the position ({reversed}/20 within 8 s)");
            }

            // leaning on him on the fence drains the one pinned
            {
                var lean = Clinch017(data, 7, 0, true); var still = Clinch017(data, 7, 0, true);
                for (int t = 0; t < 180; t++)
                {
                    if (lean.clinch != null) { lean.Tick(new FighterCommand { move = new Vector2(0, 1) }, default); lean.events.Clear(); }
                    if (still.clinch != null) { still.Tick(default, default); still.events.Clear(); }
                }
                float a = lean.f[1].stamina, b = still.f[1].stamina;
                Check(a < b - 4f, $"rules017: leaning on him on the fence drains him ({a:0} stamina against {b:0} in 3 s)");
            }

            // the double leg on the fence, and the whizzer
            {
                int landed = 0, landedW = 0, n = 0;
                for (int seed = 0; seed < 50; seed++)
                    for (int wz = 0; wz < 2; wz++)
                    {
                        var sim = Clinch017(data, 500 + seed, 0, true);
                        if (!FightSim.Pinned(sim.clinch)) continue;
                        bool started = false, down = false;
                        for (int t = 0; t < 60; t++)
                        {
                            var a = t == 0 ? new FighterCommand { grapple = true, level = true } : default;
                            var b = wz == 1 && t == 8 ? new FighterCommand { block = true } : default;
                            sim.Tick(a, b);
                            if (sim.clinch != null && sim.clinch.shotTime >= 0f) started = true;
                            foreach (var e in sim.events) if (e.text == "DOUBLE LEG ON THE FENCE!") down = true;
                            sim.events.Clear();
                        }
                        if (!started) continue;
                        if (wz == 0) { n++; if (down) landed++; } else if (down) landedW++;
                    }
                Info($"rules017 double leg: {landed}/{n} land, {landedW}/{n} through a whizzer");
                Check(n >= 40 && landed > 0, $"rules017: LEVEL + GRAB on the fence shoots the double leg ({landed}/{n} land)");
                Check(landedW < landed * .6f, $"rules017: the whizzer in time stuffs most of them ({landedW} land against {landed})");
            }

            // circling off the fence: BREAK with the stick sideways gets out sooner than straight back, and slides along the fence
            {
                int Ticks(bool side, out float along)
                {
                    var sim = Clinch017(data, 9, 0, true);
                    Vector3 start = sim.f[1].pos; int t = 0;
                    for (; t < 60 * 20 && sim.clinch != null; t++)
                    {
                        sim.Tick(default, new FighterCommand { slip = t % 8 == 0, block = t % 8 < 4, move = side ? new Vector2(1, 0) : new Vector2(0, -1) });
                        sim.events.Clear();
                    }
                    for (int k = 0; k < 20; k++) { sim.Tick(default, default); sim.events.Clear(); }
                    Vector3 nrm = FightSim.WallNormal(0);
                    along = CombatGeometry.Flat(Vector3.ProjectOnPlane(sim.f[1].pos - start, nrm)).magnitude; // along the fence, not away from it
                    return t;
                }
                int straight = Ticks(false, out float a0), sideways = Ticks(true, out float a1);
                Check(sideways < straight * .8f && a1 > a0, $"rules017: circling off the fence is quicker than backing into it ({sideways} ticks against {straight}; moved {a1:0.00} m along against {a0:0.00})");
            }

            // the switch: winning the position on the fence turns the pair round
            {
                bool turned = false; float before = 0f, after = 0f;
                for (int seed = 0; seed < 40 && !turned; seed++)
                {
                    var sim = Clinch017(data, 700 + seed, 0, true);
                    before = FightSim.WallDistance(sim.f[1].pos);
                    for (int t = 0; t < 60 * 10 && sim.clinch != null; t++)
                    {
                        sim.Tick(default, new FighterCommand { grapple = t % 30 == 0 });
                        bool sw = sim.events.Any(e => e.text != null && e.text.Contains("SWITCHES"));
                        sim.events.Clear();
                        if (sw)
                        {
                            for (int k = 0; k < 40 && sim.clinch != null; k++) { sim.Tick(default, default); sim.events.Clear(); }
                            after = FightSim.WallDistance(sim.f[0].pos); turned = true; break;
                        }
                    }
                }
                Check(turned && after < .6f, $"rules017: a switch on the fence puts the other one's back on it (corner 1 was {before:0.00} m from it, now corner 0 is {after:0.00} m)");
            }

            // the knee to the thigh
            {
                var sim = Clinch017(data, 11, 0, false);
                float leg0 = sim.f[1].legDamage; string thrown = null;
                for (int t = 0; t < 40; t++) { sim.Tick(t == 0 ? new FighterCommand { lowKick = true } : default, default); if (sim.f[0].move != null) thrown = sim.f[0].move.id; sim.events.Clear(); }
                Check(thrown == "clinch_thigh_knee" && sim.f[1].legDamage > leg0, $"rules017: LOW in control is the knee to the thigh ({thrown}, leg {leg0:0.0} → {sim.f[1].legDamage:0.0})");
            }

            // the back taken on the way up the fence
            {
                int taken = 0, tries = 0;
                for (int seed = 0; seed < 30; seed++)
                {
                    var sim = New017(data, 900 + seed); Square016(sim, 1f);
                    Vector3 n = FightSim.WallNormal(0);
                    sim.f[0].pos = n * 2.6f; sim.f[1].pos = n * 3.3f;
                    sim.DebugStartTakedown(0);
                    for (int t = 0; t < 120; t++) { sim.Tick(default, default); sim.events.Clear(); }
                    if (sim.ground == null) continue;
                    sim.ground.fence = n; sim.ground.position = GroundPosition.WallWalk; sim.ground.posTime = sim.ground.timer;
                    for (int t = 0; t < 70; t++) { sim.Tick(t == 60 ? new FighterCommand { grapple = true, level = true } : default, default); sim.events.Clear(); }
                    if (sim.ground == null) continue;
                    tries++; if (sim.ground.position == GroundPosition.Back) taken++;
                }
                Check(tries > 20 && taken > 0, $"rules017: LEVEL + GRAB halfway up the fence takes his back ({taken}/{tries})");
            }

            // the fence behind his head on the mat
            {
                float Punch(bool fence)
                {
                    var sim = New017(data, 13); Square016(sim, 1f);
                    sim.DebugStartTakedown(0);
                    for (int t = 0; t < 150; t++) { sim.Tick(default, default); sim.events.Clear(); }
                    var g = sim.ground; if (g == null) return 0f;
                    Vector3 n = FightSim.WallNormal(0);
                    g.position = GroundPosition.Guard; g.axis = n; g.mid = fence ? n * 3.2f : Vector3.zero;
                    for (int t = 0; t < 20; t++) { sim.Tick(default, default); sim.events.Clear(); }
                    float hp = sim.f[1].hp;
                    for (int t = 0; t < 50; t++) { sim.Tick(t == 0 ? new FighterCommand { cross = true } : default, default); sim.events.Clear(); }
                    return hp - sim.f[1].hp;
                }
                float open = Punch(false), fenced = Punch(true);
                Check(fenced > open * 1.1f && open > 0f, $"rules017: ground and pound lands harder with the fence behind his head ({fenced:0.0} against {open:0.0})");
            }

            // backed onto the fence a slip to the side pivots along it and out; in the open it is a slip
            {
                float Pivot(bool fence, out float off)
                {
                    var sim = New017(data, 3); Square016(sim, 1.3f);
                    Vector3 n = FightSim.WallNormal(2);
                    Vector3 back = fence ? n * 3.95f : n * .65f;
                    sim.f[1].pos = back; sim.f[0].pos = back - n * 1.3f;
                    sim.f[1].yaw = Mathf.Atan2(-n.x, -n.z); sim.f[0].yaw = Mathf.Atan2(n.x, n.z);
                    float w0 = FightSim.WallDistance(sim.f[1].pos);
                    for (int t = 0; t < 30; t++) { sim.Tick(default, t == 0 ? new FighterCommand { slip = true, slipSide = 1 } : default); sim.events.Clear(); }
                    off = FightSim.WallDistance(sim.f[1].pos) - w0;
                    return Mathf.Abs(Vector3.Dot(sim.f[1].pos - back, CombatGeometry.RightOf(n)));
                }
                float onFence = Pivot(true, out float offFence), open = Pivot(false, out _);
                Info($"rules017 pivot: {onFence:0.00} m along the fence ({offFence:+0.00;-0.00} m off it), {open:0.00} m for a slip in the open");
                Check(onFence > .45f && offFence > .05f && open < .3f, $"rules017: SLIP backed onto the fence pivots off it ({onFence:0.00} m along, {offFence:+0.00;-0.00} m out; {open:0.00} m in the open)");
            }

            // a shot that drives a man back into the fence lands more often (no room to sprawl back)
            {
                int Shots(bool fence)
                {
                    int down = 0;
                    for (int seed = 0; seed < 80; seed++)
                    {
                        var sim = New017(data, 700 + seed); Square016(sim, 1.25f);
                        Vector3 n = FightSim.WallNormal(4);
                        Vector3 back = fence ? n * 3.85f : n * .6f;
                        sim.f[1].pos = back; sim.f[0].pos = back - n * 1.25f;
                        sim.f[1].yaw = Mathf.Atan2(-n.x, -n.z); sim.f[0].yaw = Mathf.Atan2(n.x, n.z);
                        for (int t = 0; t < 70; t++)
                        {
                            sim.Tick(t == 0 ? new FighterCommand { grapple = true, level = true } : default, default);
                            foreach (var e in sim.events) if (e.type == FightEventType.TakedownLanded || e.text == "TAKEDOWN!" || e.text == "DRIVES HIM INTO THE FENCE!") { down++; goto next; }
                            sim.events.Clear();
                        }
                        next:;
                    }
                    return down;
                }
                int fenced = Shots(true), mid = Shots(false);
                Info($"rules017 shots: {fenced}/80 land into the fence, {mid}/80 in the open");
                Check(fenced > mid, $"rules017: a shot into the fence lands more often ({fenced}/80 against {mid}/80)");
            }

            // the CPU fights at the fence: over a run of CPU against CPU fights it uses the new things
            {
                var seen = new Dictionary<string, int>(); float clinchT = 0f, pinnedT = 0f; var intents = new Dictionary<string, int>();
                string[] keys = { "LEANS ON HIM", "DROPS FOR THE DOUBLE LEG", "WHIZZER", "PUMMELS INSIDE", "WINS THE UNDERHOOK", "SWITCHES", "CIRCLES OFF THE FENCE", "TAKES HIS BACK ON THE FENCE", "DOUBLE UNDERHOOKS", "PIVOTS OFF THE FENCE", "DRIVES HIM INTO THE FENCE" };
                for (int fight = 0; fight < 16; fight++)
                {
                    var sim = New017(data, 2000 + fight);
                    var a = new CpuBrain(0, Difficulty.Hard, 31 + fight); var b = new CpuBrain(1, Difficulty.Hard, 77 + fight);
                    for (int t = 0; t < 60 * 60 * 9 && sim.phase != FightPhase.Over; t++)
                    {
                        sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim))); a.PostTick(sim); b.PostTick(sim);
                        if (sim.clinch != null) { clinchT += FightSim.Dt; if (FightSim.Pinned(sim.clinch)) { pinnedT += FightSim.Dt; var br = sim.clinch.dominant == 0 ? a : b; intents.TryGetValue(br.LastIntent ?? "", out int ic); intents[br.LastIntent ?? ""] = ic + 1; } }
                        foreach (var e in sim.events)
                            if (e.text != null) foreach (var k in keys) if (e.text.Contains(k)) { seen.TryGetValue(k, out int c); seen[k] = c + 1; }
                        sim.events.Clear();
                    }
                }
                Info($"rules017 CPU against CPU, 16 fights ({clinchT:0} s in the clinch, {pinnedT:0} s of it on the fence): " + string.Join(", ", keys.Select(k => $"{k} {(seen.TryGetValue(k, out int c) ? c : 0)}")));
                Info("rules017 the one in control on the fence: " + string.Join(", ", intents.OrderByDescending(kv => kv.Value).Take(10).Select(kv => kv.Key + " " + kv.Value)));
                int kinds = keys.Count(k => seen.ContainsKey(k));
                Check(kinds >= 7, $"rules017: the CPU fights at the fence ({kinds} of {keys.Length} cage moves seen in 16 fights)");
            }
        }
    }
}
