using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 018: finish him, Ground School

        /// <summary>Batch: build the fighters and the animation library (the living idle from Art/Animations/Local in it), then the labs.</summary>
        public static void BuildArtAndLabs018()
        {
            Debug.Log("Octagon art: " + OctagonArtPipeline.Build());
            OctagonAnimLibrary.ClearCache();
            RunLabs007();
        }

        static void Labs018(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("finish018")) { Finish018(dir.Data); Lap("finish018"); }
            if (want("grip018")) { Grip018(dir.Data); Lap("grip018"); }
            if (want("griphud018")) { GripHud018(dir, cam, rt); Lap("griphud018"); }
            if (want("school018")) { School018(dir.Data); Lap("school018"); }
            if (want("schoolhud018")) { SchoolHud018(dir, cam, rt); Lap("schoolhud018"); }
            if (want("idle018")) { Idle018(dir, cam, rt); Lap("idle018"); }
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
        // ---- the four grip battles

        static FightSim Hold018(CombatData data, int seed, SubStyle style, int attacker, SubHold h)
        {
            var sim = new FightSim(data, new FightConfig { fighterA = data.fighters[0].id, fighterB = data.fighters[1].id, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = seed, subStyle = style });
            sim.DebugStartHold(attacker, h);
            return sim;
        }

        /// <summary>What a good player does with the player's gauge this tick. skill 1 = every move right; 0 = nothing.</summary>
        static FighterCommand Play018(FightSim sim, int tick, float skill, System.Random rng)
        {
            var c = new FighterCommand();
            var hs = sim.hold; if (hs == null) return c;
            var g = hs.gauge[0];
            bool act = rng.NextDouble() < skill;
            switch (g.style)
            {
                case SubStyle.Needle:
                {
                    // a good player taps as the needle crosses the middle of the gold; a bad one now and then, anywhere; an idle one never
                    float ahead = g.needle + g.dir * g.speed * FightSim.Dt;
                    if (skill <= 0f) break;
                    if (act) { if (g.lockout <= 0f && Mathf.Abs(ahead - g.gold) < g.width * .3f && tick % 6 == 0) c.jab = true; }
                    else c.jab = tick % 9 == 0;
                    break;
                }
                case SubStyle.Roll:
                {
                    // the thumb follows the gold round the ring (a human is a little behind)
                    float aim = act ? g.gold : g.gold + .3f;
                    float a = aim * 2f * Mathf.PI;
                    c.move = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    break;
                }
                case SubStyle.Trace:
                    if (tick % 14 == 0) c.flick = act ? g.path[g.pathAt] : 1 + (g.path[g.pathAt] % 4);
                    break;
                case SubStyle.Pressure:
                    c.block = g.pressure < g.gold - (act ? .02f : .3f);
                    if (g.prompt >= 0 && g.promptLeft < .6f)
                    {
                        int k = act ? g.prompt : (g.prompt + 1) % 4;
                        c.jab = k == 0; c.cross = k == 1; c.hook = k == 2; c.uppercut = k == 3;
                    }
                    break;
            }
            return c;
        }

        /// <summary>"-labMoves grip018": each battle can be won by playing it well, inside the same five seconds as the needle, is lost by doing
        /// nothing or by playing it badly, and works on defence too (the escape bar). The CPU fights back with its own needle.</summary>
        static void Grip018(CombatData data)
        {
            var styles = new[] { SubStyle.Needle, SubStyle.Roll, SubStyle.Trace, SubStyle.Pressure };
            var need = new float[4];
            for (int si = 0; si < 4; si++)
            {
                var style = styles[si];
                int won = 0, idleWon = 0, badWon = 0, escaped = 0; float fast = 0f; int n = 0;
                for (int seed = 0; seed < 12; seed++)
                {
                    foreach (var mode in new[] { 0, 1, 2, 3 }) // 0 good attack, 1 idle attack, 2 bad attack, 3 good defence
                    {
                        int attacker = mode == 3 ? 1 : 0;
                        var sim = Hold018(data, 100 + seed, style, attacker, mode == 3 ? SubHold.RearNaked : SubHold.Armbar);
                        if (sim.hold == null) { Check(false, $"grip018: {style} the hold went on"); continue; }
                        Check(sim.hold.gauge[0].style == style && sim.hold.gauge[1].style == SubStyle.Needle, $"grip018: {style} is the player's battle, the needle the CPU's");
                        var cpu = new CpuBrain(1, Difficulty.Normal, seed + 7);
                        var rng = new System.Random(seed * 31 + si);
                        float skill = mode == 1 ? 0f : mode == 2 ? .15f : .97f;
                        float t0 = sim.time; bool tapped = false, out0 = false;
                        for (int t = 0; t < 60 * 7 && sim.hold != null && sim.hold.tapAt < 0f && sim.result == null; t++)
                        {
                            var me = Play018(sim, t, skill, rng);
                            sim.Tick(me, cpu.Think(sim)); sim.events.Clear();
                        }
                        var hs = sim.hold;
                        tapped = sim.result != null && sim.result.method == FightMethod.Submission && sim.result.winner == 0;
                        out0 = mode == 3 && (sim.result == null || sim.result.winner != 1);
                        if (mode == 0 && tapped) { won++; fast += sim.time - t0; n++; }
                        if (mode == 1 && tapped) idleWon++;
                        if (mode == 2 && tapped) badWon++;
                        if (out0) escaped++;
                    }
                }
                need[si] = n > 0 ? fast / n : 99f;
                Info($"grip018: {FightSim.SubStyleName(style)}: good play taps him {won}/12 (in {need[si]:0.0} s), idle {idleWon}/12, bad {badWon}/12; good defence survives the choke {escaped}/12");
                Check(won >= 8, $"grip018: {style}: good play wins the hold ({won}/12)");
                Check(idleWon == 0, $"grip018: {style}: doing nothing never taps him ({idleWon}/12)");
                Check(badWon <= 2, $"grip018: {style}: bad play rarely taps him ({badWon}/12)");
                Check(escaped >= 6, $"grip018: {style}: good defence gets out of a rear-naked choke ({escaped}/12)");
            }
            for (int si = 1; si < 4; si++)
                Check(need[si] > need[0] * .55f && need[si] < need[0] * 1.7f, $"grip018: {styles[si]} takes about as long as the needle ({need[si]:0.0} s against {need[0]:0.0} s)");
            Check(FightSim.DefaultSubStyle("wheel") == SubStyle.Roll && FightSim.DefaultSubStyle("buttons") == SubStyle.Needle
                  && FightSim.DefaultSubStyle("swipe") == SubStyle.Trace && FightSim.DefaultSubStyle("diamond") == SubStyle.Pressure,
                  "grip018: each layout has its own battle (wheel: roll, pro arc: needle, swipe: trace, diamond: pressure)");
        }

        /// <summary>"-labMoves griphud018": the panel shows each battle (ring, arrows, pressure with the popped button), on a phone screen, off
        /// every button, and the Settings row walks AUTO and the four.</summary>
        static void GripHud018(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            const string key = "octagon.substyle";
            int kept = PlayerPrefs.GetInt(key, int.MinValue);
            try
            {
                int fa = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), fb = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var hud = dir.DebugHud;
                cam.targetTexture = rt; hud.AttachToCamera(cam); cam.Render();
                hud.ShowTouchControls = true; hud.Device = PromptDevice.Touch;
                foreach (var style in new[] { SubStyle.Roll, SubStyle.Trace, SubStyle.Pressure, SubStyle.Needle })
                {
                    PlayerPrefs.SetInt(key, (int)style);
                    dir.DebugStartFight(0, Mathf.Max(0, fa), Mathf.Max(1, fb));
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, .9f);
                    var sim = dir.Sim;
                    Check(sim.config.subStyle == style, $"griphud018: the fight takes the battle picked in Settings ({sim.config.subStyle} for {style})");
                    void Frames(int count) { for (int k = 0; k < count; k++) { for (int q = 0; q < 2; q++) { sim.Tick(default, default); dir.DebugProcessEvents(); sim.events.Clear(); } dir.DebugRender(2 * FightSim.Dt); } }
                    Frames(30);
                    sim.DebugStartTakedown(0); Frames(20);
                    sim.DebugPosition(GroundPosition.Mount); Frames(25);
                    sim.DebugHoldHere(0, SubHold.Armbar);
                    for (int k = 0; k < 60 && sim.hold != null; k++) { Frames(1); if (k > 8 && (style != SubStyle.Pressure || sim.hold.gauge[0].prompt >= 0)) break; }
                    string s = hud.DebugHoldStyle, bad = hud.DebugHoldProblems();
                    Info($"griphud018: {style}: {s}");
                    Check(s != "hidden", $"griphud018: {style}: the panel is up");
                    if (style == SubStyle.Roll) Check(s.Contains("ring on") && s.Contains("ROLL"), $"griphud018: ROLL & LOCK shows the ring ({s})");
                    if (style == SubStyle.Trace) Check(s.Contains("arrows 3") && s.Contains("SWIPE"), $"griphud018: TRACE shows three arrows to begin with ({s})");
                    if (style == SubStyle.Pressure) Check(s.Contains("HIT ") || s.Contains("HOLD"), $"griphud018: GRIP PRESSURE says what to do ({s})");
                    if (style == SubStyle.Needle) Check(s.Contains("ring off") && s.Contains("arrows 0"), $"griphud018: the needle as before ({s})");
                    Check(bad == "", $"griphud018: {style}: the panel is clear of the buttons ({bad})");
                    Shot(cam, rt, "griphud018_" + style.ToString().ToLowerInvariant());
                }
                PlayerPrefs.SetInt(key, -1);
                var seen = new System.Collections.Generic.List<string>();
                for (int k = 0; k < 5; k++) { seen.Add(hud.SubStyleLabel); hud.NextSubStyle(); }
                Info("griphud018: Settings walks " + string.Join(" → ", seen));
                Check(seen.Distinct().Count() == 5 && seen[0].Contains("AUTO") && hud.SubStyleLabel == seen[0], $"griphud018: the SUBMIT row walks AUTO and the four battles and comes round ({string.Join(", ", seen)})");
            }
            finally { hudRef = null; if (kept != int.MinValue) PlayerPrefs.SetInt(key, kept); else PlayerPrefs.DeleteKey(key); }
        }
        // ---- Ground School

        static FightSim School018(CombatData data, int seed, int from)
        {
            FightSim.DebugSchoolStart = from;
            try
            {
                return new FightSim(data, new FightConfig { fighterA = data.fighters[0].id, fighterB = data.fighters[1].id, rounds = 1, roundSeconds = data.rules.roundSeconds,
                                                             seed = seed, training = true, drill = TrainingDrill.School });
            }
            finally { FightSim.DebugSchoolStart = -1; }
        }

        /// <summary>A player who does what the lesson says (a little late, like a person).</summary>
        static FighterCommand Student018(FightSim sim, int t, System.Random rng)
        {
            var c = new FighterCommand(); var me = sim.f[0]; var sc = sim.school; var g = sim.ground;
            if (sim.hold != null) return Play018(sim, t, .97f, rng);
            bool every(int n) => t % n == 0;
            switch (sc.at)
            {
                case 0:
                    if (me.mode == FighterMode.Clinch) { c.grapple = every(25); break; }
                    if (g == null && me.mode == FighterMode.Neutral) { if (sim.Distance > 1.15f) c.move = new Vector2(0, 1); else c.grapple = every(20); }
                    break;
                case 1: case 2: if (g != null && g.top == 0) c.grapple = every(30); break;
                case 3: if (g != null && g.top == 0) { c.jab = every(40); c.cross = t % 40 == 20; } break;
                case 4: if (g != null && g.top == 0 && g.turnAway >= 0f) c.grapple = every(12); break;
                case 6:
                    if (g != null && g.top == 1 && sc.count >= sc.Needed) { c.grapple = every(30); c.slip = t % 30 == 15; }
                    break;
            }
            return c;
        }

        /// <summary>"-labMoves school018": each lesson can be passed by doing what it says, in good time, and the school moves on; the partner goes
        /// along; doing nothing passes nothing; GRADUATION is won by making him tap.</summary>
        static void School018(CombatData data)
        {
            var limit = new[] { 40f, 40f, 40f, 40f, 40f, 0f, 80f, 0f };
            for (int lessonAt = 0; lessonAt < GroundSchool.Count; lessonAt++)
            {
                if (limit[lessonAt] <= 0f) continue;
                int passed = 0; float slowest = 0f;
                for (int seed = 0; seed < 4; seed++)
                {
                    var sim = School018(data, 300 + seed * 11 + lessonAt, lessonAt);
                    var brain = new CpuBrain(1, Difficulty.Normal, seed + 3) { drill = TrainingDrill.School };
                    var rng = new System.Random(seed + 77);
                    float t0 = sim.time;
                    for (int t = 0; t < 60 * limit[lessonAt] && sim.school.at == lessonAt; t++) { sim.Tick(Student018(sim, t, rng), brain.Think(sim)); sim.events.Clear(); }
                    if (sim.school.at > lessonAt) { passed++; slowest = Mathf.Max(slowest, sim.time - t0); }
                    else Info($"school018: lesson {lessonAt + 1} {GroundSchool.Titles[lessonAt]} seed {seed} not passed: {sim.school.count}/{sim.school.Needed} (ground {sim.ground?.position}, top {sim.ground?.top}, hold {sim.hold?.hold})");
                }
                Info($"school018: lesson {lessonAt + 1} {GroundSchool.Titles[lessonAt]}: passed {passed}/4 (slowest {slowest:0} s)");
                Check(passed >= 3, $"school018: lesson {lessonAt + 1} {GroundSchool.Titles[lessonAt]} can be passed by doing what it says ({passed}/4)");
                // doing nothing passes nothing
                {
                    var sim = School018(data, 900 + lessonAt, lessonAt);
                    var brain = new CpuBrain(1, Difficulty.Normal, 5) { drill = TrainingDrill.School };
                    for (int t = 0; t < 60 * 15; t++) { sim.Tick(default, brain.Think(sim)); sim.events.Clear(); }
                    Check(sim.school.at == lessonAt, $"school018: lesson {lessonAt + 1}: standing there does not pass it (at {sim.school.at})");
                }
            }
            // the submission class is lesson 6, with the class's own partner
            {
                var sim = School018(data, 5, 5);
                Check(sim.lesson != null && !sim.lesson.Done && sim.school.at == 5, "school018: lesson 6 is the submission class (seven holds)");
                sim.DebugSchoolSkip();
                Check(sim.lesson == null && sim.school.at == 6 && sim.ground != null && sim.ground.top == 1, $"school018: after it, BOTTOM GAME starts underneath ({sim.ground?.position}, top {sim.ground?.top})");
            }
            // GRADUATION: make him tap (he fights back)
            {
                var sim = School018(data, 7, 7);
                Check(sim.school.at == 7 && !sim.school.Teaching, "school018: GRADUATION: the partner fights back");
                var brain = new CpuBrain(1, Difficulty.Normal, 9) { drill = TrainingDrill.School };
                bool grad = false; var rng = new System.Random(3);
                for (int tries = 0; tries < 6 && !sim.school.Done; tries++)
                {
                    if (sim.hold == null) sim.DebugStartHold(0, SubHold.Armbar);
                    for (int t = 0; t < 60 * 8 && !sim.school.Done; t++)
                    {
                        sim.Tick(Play018(sim, t, .97f, rng), brain.Think(sim));
                        grad |= sim.events.Any(e => e.type == FightEventType.Callout && e.text == "YOU GRADUATED!");
                        sim.events.Clear();
                        if (sim.hold == null && !grad) break;
                    }
                }
                Check(grad && sim.school.Done, $"school018: a tap in GRADUATION finishes the school (graduated {grad}, done {sim.school.Done})");
            }
            Check(GroundSchool.Titles.Length == 8 && GroundSchool.Goals.Length == 8 && GroundSchool.Need.Length == 8, "school018: eight lessons, each with a goal");
        }

        /// <summary>"-labMoves schoolhud018": Ground School in the game: the mode in the Training Camp, the lesson panel, the line at the bottom, the
        /// position map on the mat (off every button), the MOVES pages in the pause menu, and the progress kept.</summary>
        static void SchoolHud018(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            const string key = "octagon.school";
            int kept = PlayerPrefs.GetInt(key, int.MinValue);
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var hud = dir.DebugHud; var device = hud.Device; bool shown = hud.ShowTouchControls;
            try
            {
                cam.targetTexture = rt; hud.AttachToCamera(cam); cam.Render();
                hud.ShowTouchControls = true; hud.Device = PromptDevice.Touch;
                PlayerPrefs.SetInt(key, 1); // lesson 1 passed: the school starts at THE MAP
                dir.DebugStartFight(6, 0, 1);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                var sim = dir.Sim;
                Check(dir.DebugModeName.EndsWith("GROUND SCHOOL") && sim.school != null && sim.school.at == 1, $"schoolhud018: GROUND SCHOOL starts at the first lesson not passed ({dir.DebugModeName}, at {sim.school?.at})");
                void Frames(int count, Func<FighterCommand> red = null) { for (int k = 0; k < count; k++) { for (int q = 0; q < 2; q++) { sim.Tick(red != null ? red() : default, default); dir.DebugProcessEvents(); sim.events.Clear(); } dir.DebugRender(2 * FightSim.Dt); } }
                Frames(40);
                string panel = dir.DebugTrainingText, line = hud.DebugHelpLine, map = hud.DebugMap, bad = hud.DebugMapProblems();
                Info($"schoolhud018: panel '{panel.Replace('\n', '|')}'");
                Info($"schoolhud018: line '{line}', map '{map}'");
                Check(panel.Contains("GROUND SCHOOL") && panel.Contains("» THE MAP") && panel.Contains("<b>2</b>"), "schoolhud018: the lesson panel shows the eight lessons, the one in hand in gold by name");
                Check(line.Contains("GUARD") && line.Contains("PASS"), $"schoolhud018: the line at the bottom says what to press ({line})");
                Check(map.Contains("ON TOP") && map.Contains("GUARD → HALF GUARD"), $"schoolhud018: the position map lights GUARD and points to HALF GUARD ({map})");
                Check(bad == "", $"schoolhud018: the map is clear of the buttons ({bad})");
                Shot(cam, rt, "schoolhud018_map_guard");
                int t = 0; Frames(220, () => new FighterCommand { grapple = ++t % 30 == 0 });
                Info($"schoolhud018: after passing: map '{hud.DebugMap}', line '{hud.DebugHelpLine}', count {sim.school.count}, at {sim.school.at}");
                Check(sim.school.at >= 2 || sim.school.count >= 3, $"schoolhud018: passing lights the rungs one by one (count {sim.school.count})");
                Shot(cam, rt, "schoolhud018_map_later");
                Check(PlayerPrefs.GetInt(key, 0) >= sim.school.at, $"schoolhud018: the lesson reached is kept ({PlayerPrefs.GetInt(key, 0)})");
                // the MOVES pages
                dir.DebugPause();
                var pages = new List<string>();
                for (int k = 0; k < 5; k++)
                {
                    dir.DebugRender(1f / 30, true);
                    string probs = hud.DebugTextProblems();
                    pages.Add($"{hud.DebugPausePage}:{probs.Length}");
                    if (k == 1) Shot(cam, rt, "schoolhud018_moves_top");
                    if (k == 3) Shot(cam, rt, "schoolhud018_moves_subs");
                    Check(probs.Length == 0, $"schoolhud018: pause page {k} reads clean ({probs})");
                    dir.DebugHudAction("pause-page");
                }
                Check(hud.DebugPausePage == 0, $"schoolhud018: the MOVES pages come round to HOW TO FIGHT ({string.Join(" ", pages)})");
                dir.DebugHudAction("resume");
            }
            catch (Exception e) { Fail("schoolhud018: " + e); }
            finally
            {
                hudRef = null; hud.ShowTouchControls = shown; hud.Device = device;
                if (kept != int.MinValue) PlayerPrefs.SetInt(key, kept); else PlayerPrefs.DeleteKey(key);
                dir.DebugFrontEnd("main", 0, 1);
            }
        }
        // ---- the living idle, and the feet (the owner's Build 016 finding: "when I move character forward his legs just slide")

        /// <summary>"-labMoves idle018": the stance loops on the living idle where the game has it (pictures of both stances), and a planted foot
        /// stays put: walking forward and back, how far a foot on the mat moves while it carries weight, on Clepto and TP.</summary>
        static void Idle018(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int clepto = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), tp = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            var lib = OctagonAnimLibrary.Load();
            bool have = lib != null && lib.Clip(AnimatedFighterRig.LiveIdle) != null;
            Info($"idle018: the game has the living idle: {have}");
            foreach (bool live in new[] { true, false })
            {
                if (live && !have) continue;
                AnimatedFighterRig.DebugNoLiveIdle = !live;
                try
                {
                    dir.DebugStartFight(0, Mathf.Max(0, clepto), Mathf.Max(1, tp));
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, 2.2f);
                    var v0 = dir.DebugView(0); var v1 = dir.DebugView(1);
                    Info($"idle018: {(live ? "living idle" : "Build 017 stance")}: Clepto loops on {v0.rig?.StanceClipName}, TP on {v1.rig?.StanceClipName}");
                    if (live) Check(v0.rig != null && v0.rig.StanceClipName == AnimatedFighterRig.LiveIdle, $"idle018: the stance loops on the living idle ({v0.rig?.StanceClipName})");
                    for (int k = 0; k < 3; k++) { Drive(dir, 25, t => default, t => default); Shot(cam, rt, $"idle018_{(live ? "live" : "old")}_{k}"); }
                    // the soles on the mat in the stance (as the Build 007 feet lab)
                    float lowest = 9f, highest = -9f;
                    for (int k = 0; k < 6; k++) { Drive(dir, 10, t => default, t => default); var (l, r) = Soles(v0); lowest = Mathf.Min(lowest, Mathf.Min(l, r)); highest = Mathf.Max(highest, Mathf.Max(l, r)); }
                    Info($"idle018: {(live ? "living idle" : "Build 017 stance")}: soles {lowest * 100:0.0} to {highest * 100:0.0} cm over the mat");
                    if (live) Check(lowest > -.025f && highest < .04f, $"idle018: in the living idle both feet stay on the mat ({lowest * 100:0.0} to {highest * 100:0.0} cm)");
                    // walking: a foot that carries weight (the lower one, near the mat) does not slide
                    foreach (var (name, go) in new[] { ("forward", new Vector2(0, PlayerInput.KeyWalk)), ("back", new Vector2(0, -PlayerInput.KeyWalk)) })
                    {
                        Settle(dir, 2.6f);
                        Transform[] feet = { v0.Bone(HumanBodyBones.LeftFoot), v0.Bone(HumanBodyBones.RightFoot) };
                        var was = new Vector3[2]; var planted = new bool[2]; var slide = new float[2]; float worst = 0f; int plants = 0;
                        for (int t = 0; t < 150; t++)
                        {
                            Drive(dir, 1, _ => new FighterCommand { move = go }, _ => default);
                            float floorY = Mathf.Min(feet[0].position.y, feet[1].position.y);
                            for (int s = 0; s < 2; s++)
                            {
                                var p = feet[s].position;
                                // a foot the footwork (Build 017) has planted: it is not in a step and stands on the mat
                                bool down = v0.rig != null && !v0.rig.Stepping(s) && p.y < floorY + .03f;
                                if (down && planted[s]) slide[s] += Vector2.Distance(new Vector2(p.x, p.z), new Vector2(was[s].x, was[s].z));
                                if (!down && planted[s]) { worst = Mathf.Max(worst, slide[s]); plants++; slide[s] = 0f; }
                                if (down && !planted[s]) slide[s] = 0f;
                                planted[s] = down; was[s] = p;
                            }
                        }
                        worst = Mathf.Max(worst, Mathf.Max(slide[0], slide[1]));
                        float moved = Vector3.Distance(dir.Sim.f[0].pos, new Vector3(-1.3f, 0, .3f));
                        Info($"idle018: {(live ? "living idle" : "Build 017 stance")}: walking {name} {moved:0.00} m in 2.5 s: the planted foot slides at most {worst * 100:0.0} cm ({plants} steps)");
                        if (live || !have) Check(worst < .08f, $"idle018: walking {name}, a planted foot slides at most {worst * 100:0.0} cm (under 8)");
                    }
                }
                finally { AnimatedFighterRig.DebugNoLiveIdle = false; }
            }
        }
    }
}
