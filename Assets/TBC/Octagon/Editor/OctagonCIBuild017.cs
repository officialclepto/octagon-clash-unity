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
    }
}
