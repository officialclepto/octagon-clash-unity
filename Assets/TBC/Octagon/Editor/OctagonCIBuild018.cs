using System;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 018: finish him, Ground School

        static void Labs018(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("finish018")) { Finish018(dir.Data); Lap("finish018"); }
        }

        /// <summary>A fight with the CPU (corner 1) just knocked down, the player standing <paramref name="dist"/> metres away.</summary>
        static FightSim Downed018(CombatData data, int seed, float dist)
        {
            var sim = New017(data, seed); Square016(sim, dist);
            sim.events.Clear();
            sim.DebugKnockdown(1);
            for (int t = 0; t < 30 && sim.hitstopTicks > 0; t++) sim.Tick(default, default); // the freeze on the knockdown
            return sim;
        }

        /// <summary>"-labMoves finish018": the owner's Build 017 finding. A punch at a downed fighter jumps on him (GRAB still does), the buttons
        /// light, the referee stops unanswered shots inside the finish window, covering up stops the count, and nothing happens out of reach.</summary>
        static void Finish018(CombatData data)
        {
            {
                var sim = Downed018(data, 1, 1.6f);
                bool said = sim.events.Any(e => e.type == FightEventType.Callout && e.text != null && e.text.StartsWith("HE'S DOWN"));
                Check(said, "finish018: a knockdown tells the player what to do (HE'S DOWN…)");
                Check(sim.CanFinish(sim.f[0]), "finish018: a fighter down in reach can be finished (the buttons light)");
                sim.Tick(new FighterCommand { jab = true }, default); sim.events.Clear();
                Check(sim.ground != null && sim.f[0].role == GrappleRole.Top && sim.ground.finishLeft > 0f,
                    $"finish018: a JAB at the downed fighter jumps on him (ground {sim.ground != null}, role {sim.f[0].role})");
                Check(!sim.CanFinish(sim.f[0]), "finish018: once on him, the finish buttons stop glowing");
            }
            {
                var sim = Downed018(data, 2, 1.6f);
                sim.Tick(new FighterCommand { grapple = true }, default);
                Check(sim.ground != null && sim.ground.finishLeft > 0f, "finish018: GRAB still pounces, and opens the finish window too");
            }
            {
                var sim = Downed018(data, 3, FightSim.PounceRange + .6f);
                sim.Tick(new FighterCommand { jab = true }, default);
                Check(sim.ground == null && !sim.CanFinish(sim.f[0]), "finish018: out of reach a punch does not jump on him");
            }
            // unanswered punches: the referee stops it; covered up, he survives longer
            int stopped = 0, survived = 0; float worst = 0f;
            for (int seed = 0; seed < 10; seed++)
                for (int cover = 0; cover < 2; cover++)
                {
                    var sim = Downed018(data, 40 + seed, 1.4f);
                    sim.Tick(new FighterCommand { jab = true }, default);
                    float t0 = sim.time;
                    for (int t = 0; t < 60 * 7 && sim.result == null; t++)
                    {
                        sim.Tick(new FighterCommand { jab = t % 20 == 0, cross = t % 20 == 10 }, new FighterCommand { block = cover == 1 });
                        sim.events.Clear();
                    }
                    bool tko = sim.result != null && sim.result.method == FightMethod.TKO;
                    if (cover == 0 && tko) { stopped++; worst = Mathf.Max(worst, sim.time - t0); }
                    if (cover == 1 && !tko) survived++;
                }
            Info($"finish018: {stopped}/10 stopped by the referee within 7 s (slowest {worst:0.0} s); {survived}/10 who covered up survived 7 s");
            Check(stopped >= 9, $"finish018: unanswered punches on a downed fighter get the referee stoppage ({stopped}/10)");
            Check(survived >= 7, $"finish018: covering up stops the count ({survived}/10 survived)");
        }
    }
}
