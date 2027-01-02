using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    /// <summary>Build 009: the graphics upgrade, measured against the owner's reference picture.</summary>
    public static partial class OctagonCI
    {
        /// <summary>Build 009: the fight as the owner's reference picture shows it: Clepto against TP in round 1, gloves up a step apart, the touch
        /// buttons on, on an iPhone's screen at the picture's own size (1999 x 924), to set the two side by side. Then the same at the bell, a closer
        /// look at the skin, the gloves and the shorts, and the arena behind them (no HUD on those two).</summary>
        static void LookLab(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("look: roster ids missing clepto / tp"); return; }
            Texture2D Pic(string name) => Resources.Load<Texture2D>("Octagon/Arena/" + name);
            Check(Pic("people") != null && Pic("bowl") != null && Pic("canvas_wear") != null && Pic("bowl").wrapModeU == TextureWrapMode.Repeat, "look: the arena's pictures are there (the people, the painted decks, the wear on the canvas)");
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var h = dir.DebugHud;
            var device = h.Device; bool shown = h.ShowTouchControls;
            var phone = new RenderTexture(1999, 924, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            try
            {
                cam.targetTexture = phone; h.AttachToCamera(cam); cam.Render();
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch; // before the fight starts: its screen shows the buttons then
                foreach (var (name, sep) in new[] { ("look_ref", 1.35f), ("look_bell", 2.6f) })
                {
                    hudRef = h;
                    dir.DebugStartFight(0, a, b);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    Settle(dir, sep);
                    var sim = dir.Sim;
                    for (int k = 0; k < 45; k++) // a second and a half: the bell and the round card are gone, the camera has settled
                    {
                        for (int t = 0; t < 2; t++) { sim.Tick(default, default); dir.DebugProcessEvents(); sim.events.Clear(); }
                        dir.DebugRender(2 * FightSim.Dt);
                    }
                    Check(h.TouchControlsVisible, $"look ({name}): the touch buttons are up");
                    Shot(cam, phone, name);
                    if (name != "look_ref") // the same picture on PERFORMANCE: soft shadows instead of real ones
                    {
                        var preset = dir.DebugQuality;
                        dir.DebugSetQuality(QualityPreset.Performance); dir.DebugRender(2 * FightSim.Dt);
                        Shot(cam, phone, "look_perf");
                        // no shadow map here: the fighters' soft shadows are in the mesh of the contact shade; that mesh off and on
                        var shade = dir.DebugFx.ContactShade;
                        ReadScene(cam, phone); var on = ReadScene(cam, phone);
                        shade.enabled = false; ReadScene(cam, phone); var off = ReadScene(cam, phone); shade.enabled = true;
                        int darker = 0, brighter = 0;
                        for (int i = 0; i < on.Length; i++) { int d = off[i].g - on[i].g; if (d > 12) darker++; else if (d < -12) brighter++; }
                        float share = darker * 100f / on.Length;
                        Check(dir.DebugFx.CastOf(0) > 100 && dir.DebugFx.CastOf(1) > 100 && share > .4f && brighter < on.Length / 2000,
                            $"look (PERFORMANCE): both fighters cast a soft shadow on the canvas ({share:0.00} % of the picture darker, darkest {dir.DebugFx.CastOf(0)} and {dir.DebugFx.CastOf(1)} of 255)");
                        dir.DebugSetQuality(preset); dir.DebugRender(2 * FightSim.Dt);
                        continue;
                    }

                    // closer: both of them from the waist up, from the camera's side of the pair (where the broadcast camera stands)
                    hudRef = null; h.RootCanvas.enabled = false;
                    void Turn() { dir.DebugArena.crowd.Render(.001f, 9f); dir.DebugFx.Update(.001f, cam); } // the people and the beams turn to the lens, wherever it is put
                    Vector3 mid = (sim.f[0].pos + sim.f[1].pos) * .5f, toCam = CombatGeometry.Flat(cam.transform.position - mid).normalized;
                    var was = (cam.transform.position, cam.transform.rotation, cam.fieldOfView);
                    cam.transform.position = mid + toCam * 2.3f + Vector3.up * 1.45f;
                    cam.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * 1.3f - cam.transform.position);
                    cam.fieldOfView = 34f; Turn();
                    Shot(cam, phone, "look_close");
                    // the arena: from the fence behind the fighters, across the cage, over the stands to the lights
                    cam.transform.position = mid - toCam * 3.6f + Vector3.up * 1.7f;
                    cam.transform.rotation = Quaternion.LookRotation(mid + toCam * 12f + Vector3.up * 3.2f - cam.transform.position);
                    cam.fieldOfView = 58f; Turn();
                    Shot(cam, phone, "look_arena");
                    (cam.transform.position, cam.transform.rotation, cam.fieldOfView) = was; h.RootCanvas.enabled = true;
                }
            }
            catch (Exception e) { Fail("look: " + e); }
            finally
            {
                hudRef = null; h.RootCanvas.enabled = true;
                h.ShowTouchControls = shown; h.Device = device;
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                phone.Release(); UnityEngine.Object.DestroyImmediate(phone);
            }
        }

        /// <summary>A player who does what the screen says and nothing else: the button of the cue once it has been there for a moment; in a hold a tap on the gold.</summary>
        sealed class Follower
        {
            public bool level; public int patience = 24; int seen; LessonCue last;
            /// <summary>The cue has been on the screen long enough: the next command answers it.</summary>
            public bool Ready => seen >= patience;
            public LessonCue Cue => last;
            public FighterCommand Next(FightSim sim)
            {
                if (sim.hold != null) { seen = 0; last = LessonCue.None; return GoodTaps(sim, 0); }
                var c = new FighterCommand { level = level };
                var cue = sim.Cue(level);
                if (cue != last) { last = cue; seen = 0; } else seen++;
                if (cue == LessonCue.WalkUp) c.move = new Vector2(0, 1);
                if (seen <= patience) return c;
                seen = 0;
                switch (OctagonHud.DebugCueButton(cue))
                {
                    case "kick": c.kick = true; break;
                    case "grab": c.grapple = true; break;
                    case "level": level = !level; c.level = level; break;
                }
                return c;
            }
        }

        /// <summary>The submission class by its rules alone. Whoever does what the screen says has all the holds (Build 012: seven) within about two minutes, in their order, with every
        /// fighter; also after fifteen seconds of any buttons at all (the class finds back from wherever that led). Then the partner rolls by the rules of a fight.</summary>
        static void ClassRulesBuild009(CombatData data)
        {
            var ids = data.fighters.Select(f => f.id).ToArray(); var bad = new List<string>(); int runs = 0; float longest = 0, sum = 0;
            for (int i = 0; i < ids.Length; i++)
                foreach (bool mash in new[] { false, true })
                {
                    runs++;
                    string me = ids[i], he = ids[(i + 5) % ids.Length], who = me + " with " + he + (mash ? " after any buttons" : "");
                    var level = (Difficulty)(i % 3);
                    var sim = new FightSim(data, new FightConfig { fighterA = me, fighterB = he, training = true, drill = TrainingDrill.Submissions, difficulty = level, seed = 900 + i });
                    var partner = new CpuBrain(1, level, 40 + i) { drill = TrainingDrill.Submissions };
                    var player = new Follower(); var dice = new System.Random(i); var taps = new List<SubHold>(); int t = 0, cheers = 0, shots = 0;
                    void Tick(FighterCommand c)
                    {
                        sim.Tick(c, partner.Finalize(partner.Think(sim))); partner.PostTick(sim);
                        foreach (var e in sim.events)
                        {
                            if (e.type == FightEventType.SubTap && e.attacker == 0) taps.Add(sim.f[0].hold);
                            // Build 012: a trip in the clinch goes for the takedown too (landed, or stopped)
                            if (sim.lesson.Done && (e.type == FightEventType.TakedownAttempt && e.attacker == 1 || e.type == FightEventType.TakedownLanded && e.attacker == 1
                                                    || e.type == FightEventType.Callout && e.text == "TRIP DEFENDED" && e.attacker == 0)) shots++;
                            if (e.text == "CLASS DONE!") cheers++;
                        }
                        sim.events.Clear();
                    }
                    if (mash)
                        for (; t < 60 * 15; t++)
                        {
                            var c = new FighterCommand { move = new Vector2((float)dice.NextDouble() * 2 - 1, (float)dice.NextDouble() * 2 - 1), level = dice.Next(3) == 0 };
                            switch (dice.Next(40)) { case 0: c.jab = true; break; case 1: c.cross = true; break; case 2: c.hook = true; break; case 3: c.uppercut = true; break; case 4: c.kick = true; break; case 5: c.lowKick = true; break; case 6: c.grapple = true; break; case 7: c.slip = true; break; case 8: c.block = true; break; }
                            Tick(c);
                        }
                    int from = t;
                    for (; t < from + 60 * 180 && !sim.lesson.Done; t++) Tick(player.Next(sim)); // Build 012: seven holds
                    float took = (t - from) / 60f; longest = Mathf.Max(longest, took); sum += took;
                    int at = 0; foreach (var h in taps) if (at < SubLesson.Order.Length && h == SubLesson.Order[at]) at++; // each in its turn (a wrong hold in between is fine)
                    if (!sim.lesson.Done || at < SubLesson.Order.Length || cheers != 1) { bad.Add($"{who}: {sim.lesson.at} of {SubLesson.Order.Length} after {took:0} s, taps {string.Join(" ", taps)}, {sim.f[0].mode}/{sim.f[1].mode} {sim.ground?.position}, cue {sim.Cue(player.level)}"); continue; }
                    // the roll after it
                    sim.DebugStartHold(0, SubHold.Armbar);
                    bool rules = sim.hold.limit == FightSim.HoldLimit && sim.Cue(false) == LessonCue.None && sim.hold.gauge[0].speed > 1f;
                    var seen = new Dictionary<string, int>();
                    for (int k = 0; k < 60 * 30; k++)
                    {
                        Tick(default);
                        if (k % 30 == 0) { string key = $"{sim.f[0].mode}/{sim.f[1].mode} {sim.ground?.position} '{partner.LastIntent}'"; seen[key] = seen.TryGetValue(key, out int v) ? v + 1 : 1; }
                    }
                    if (!rules || shots == 0) bad.Add($"{who}: after the class the rules of a fight {rules}, he went for the takedown {shots} times (each half second: {string.Join("; ", seen.OrderByDescending(e => e.Value).Take(6).Select(e => e.Key + " ×" + e.Value))})");
                }
            Check(bad.Count == 0 && longest < 130f, $"submission class: {runs - bad.Count} of {runs} players who do what the screen says learn all seven holds (on average in {sum / runs:0} s, the slowest in {longest:0} s)" + (bad.Count > 0 ? ": " + string.Join(" | ", bad.Take(4)) : ""));
            var fight = new FightSim(data, new FightConfig { fighterA = ids[0], fighterB = ids[1], training = true, drill = TrainingDrill.Grappling, seed = 5 });
            fight.DebugStartHold(0, SubHold.Armbar);
            for (int k = 0; k < 60 * 12 && fight.hold != null; k++) fight.Tick(GoodTaps(fight, 0), default);
            Check(fight.lesson == null && fight.f[0].stats.subs == 1, $"jiu-jitsu roll of the career: a tap counts for the grade ({fight.f[0].stats.subs})");
        }

        /// <summary>The submission class on the screen: at every step the line says what to do and the button for it beats in gold, on a phone, on a 4:3 tablet and with a
        /// keyboard, with no words over words; a picture of every step on the phone. And in a fight: the line at the first bell (until the first hold, and it does not
        /// flicker when a punch is thrown), KICK beats under the mount, GRAB when he turns away, and nothing is left on the buttons afterwards.</summary>
        static void ClassLab(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            int a = Array.FindIndex(dir.Data.fighters, f => f.id == "clepto"), b = Array.FindIndex(dir.Data.fighters, f => f.id == "tp");
            if (a < 0 || b < 0) { Fail("class: roster ids missing clepto / tp"); return; }
            dir.DebugAttachHud(); hudRef = dir.DebugHud;
            var h = dir.DebugHud; var device = h.Device; bool shown = h.ShowTouchControls;
            var tablet = new RenderTexture(1066, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            try
            {
                foreach (string how in new[] { "phone", "tablet", "keyboard" })
                {
                    var target = how == "tablet" ? tablet : rt; bool touch = how != "keyboard";
                    cam.targetTexture = target; h.AttachToCamera(cam); cam.Render();
                    h.ShowTouchControls = touch; h.Device = touch ? PromptDevice.Touch : PromptDevice.Keyboard;
                    h.DebugForgetHolds(); h.ReleaseLevel();
                    dir.DebugStartFight(5, a, b);
                    foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                    var sim = dir.Sim; var partner = new CpuBrain(1, Difficulty.Normal, 3) { drill = TrainingDrill.Submissions };
                    var player = new Follower { patience = how == "phone" ? 44 : 30 }; var steps = new List<LessonCue>(); var bad = new List<string>(); int n = 0;
                    for (; n < 30 * 180 && !sim.lesson.Done; n++)
                    {
                        for (int t = 0; t < 2; t++)
                        {
                            if (touch) player.level = h.LevelLatched;
                            if (player.Ready && player.Cue != LessonCue.None && !steps.Contains(player.Cue)) // about to press: what does the screen show now?
                            {
                                steps.Add(player.Cue);
                                string line = h.DebugHelpLine, wants = OctagonHud.DebugCueButton(player.Cue); var (kick, grab, lev) = h.DebugBeats;
                                float beat = wants == "kick" ? kick : wants == "grab" ? grab : wants == "level" ? lev : 0f, other = Mathf.Max(wants == "kick" ? 0 : kick, wants == "grab" ? 0 : grab, wants == "level" ? 0 : lev);
                                // (on a keyboard the line names both keys of the kimura, and there are no buttons to turn gold)
                                if (line.Length == 0 || touch && wants.Length > 0 && beat < .99f || touch && other > .01f) bad.Add($"{player.Cue}: line '{line}', {wants} beats {beat:0.0}, others {other:0.0}");
                                if (how == "phone") Shot(cam, rt, $"28_class_{steps.Count:00}_{player.Cue}");
                            }
                            sim.Tick(player.Next(sim), partner.Finalize(partner.Think(sim))); partner.PostTick(sim);
                            if (touch && player.level != h.LevelLatched) { if (player.level) h.DebugLatchLevel(); else h.ReleaseLevel(); }
                            dir.DebugProcessEvents(); sim.events.Clear();
                        }
                        dir.DebugRender(2 * FightSim.Dt);
                        if (n % 4 != 0) continue;
                        string words = h.DebugTextProblems(); if (words.Length > 0 && bad.Count < 6) bad.Add($"{sim.Cue(player.level)}: {words}");
                    }
                    bool every = new[] { LessonCue.Grab, LessonCue.Pass, LessonCue.Armbar, LessonCue.WaitForTurn, LessonCue.TakeBack, LessonCue.Choke, LessonCue.LetHimShoot, LessonCue.Triangle, LessonCue.LevelOn, LessonCue.LetHimClinch, LessonCue.Guillotine, LessonCue.Good,
                                         LessonCue.PassToSide, LessonCue.Americana, LessonCue.ArmTriangle }.All(steps.Contains); // Build 012
                    Check(sim.lesson.Done && every && bad.Count == 0, $"submission class ({how}): all seven holds in {n / 30f:0} s, a line and a gold button at every step ({string.Join(" ", steps)})" + (bad.Count > 0 ? ": " + string.Join(" | ", bad) : ""));
                    for (int k = 0; k < 30; k++) { sim.Tick(default, partner.Finalize(partner.Think(sim))); partner.PostTick(sim); dir.DebugProcessEvents(); sim.events.Clear(); dir.DebugRender(FightSim.Dt * 2); }
                    Check(h.KnowsHolds && h.DebugTextProblems().Length == 0, $"submission class ({how}): the game remembers that this player knows how");
                    if (how == "phone") Shot(cam, rt, "28_class_done");
                }

                // ---- a fight: the line at the first bell and the beat
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                h.ShowTouchControls = true; h.Device = PromptDevice.Touch; h.DebugForgetHolds(); h.ReleaseLevel();
                dir.DebugStartFight(0, a, b); Settle(dir, 1.3f);
                var f = dir.Sim;
                void Frames(int count, Func<FighterCommand> red = null) { for (int k = 0; k < count; k++) { for (int t = 0; t < 2; t++) { f.Tick(red != null ? red() : default, default); dir.DebugProcessEvents(); f.events.Clear(); } dir.DebugRender(2 * FightSim.Dt); } }
                Frames(12);
                bool there = h.DebugHelpLine.Contains("SUBMISSIONS START ON THE MAT"); Shot(cam, rt, "28_first_bell");
                int k0 = 0; bool flicker = false;
                Frames(1, () => new FighterCommand { jab = k0++ == 0 });
                for (int k = 0; k < 24; k++) { Frames(1); flicker |= !h.DebugHelpLine.Contains("SUBMISSIONS START"); }
                f.clock = f.config.roundSeconds - 8.2f; Frames(4);
                Check(there && !flicker && h.DebugHelpLine.Length == 0, $"first bell: the way to a submission is on the screen for eight seconds and does not flicker when a punch flies (there {there}, flicker {flicker}, then '{h.DebugHelpLine}')");
                f.DebugStartTakedown(0); Frames(40); f.DebugPosition(GroundPosition.Mount); Frames(20);
                var under = h.DebugBeats; Shot(cam, rt, "28_fight_mount");
                f.DebugTurnAway(); Frames(9);
                var turned = h.DebugBeats; string say = h.DebugHelpLine; Shot(cam, rt, "28_fight_turned");
                f.ground.turnAway = -1f; Frames(20); var after = h.DebugBeats;
                f.DebugHoldHere(0, SubHold.Armbar); Frames(20);
                Check(under.kick > .99f && under.grab < .01f && turned.grab > .99f && say.Contains("TAKE BACK") && after.grab < .01f && h.DebugBeats.kick < .01f && h.DebugButtonsAtRest() && h.KnowsHolds,
                    $"gold buttons: KICK under the mount ({under.kick:0.0}), GRAB when he turns away ({turned.grab:0.0}, '{say}'), and as they were in the hold ({h.DebugButtonsAtRest()})");

                // ---- the Training Camp opens with the class until the first hold, and the four drills come round
                h.DebugForgetHolds(); dir.DebugHudAction("training"); string first = dir.DebugModeName; var round = new List<string>();
                for (int k = 0; k < 5; k++) { dir.DebugHudAction("rounds"); round.Add(dir.DebugModeName.Replace("MODE: TRAINING · ", "")); }
                dir.DebugRender(1f / 30, true); dir.DebugRender(1f / 30, true);
                string layout = h.DebugLayoutProblems() + h.DebugTextProblems(); Shot(cam, rt, "28_training_select");
                Check(first.EndsWith("GROUND SCHOOL") && string.Join(" ", round) == "SPARRING DEFENSE DRILL PADS SUBMISSIONS GROUND SCHOOL" && layout.Length == 0, $"training camp: Ground School first (Build 018), then {string.Join(", ", round)}{(layout.Length > 0 ? ": " + layout : "")}");
            }
            catch (Exception e) { Fail("build 009 class: " + e); }
            finally
            {
                h.ReleaseLevel(); h.ShowTouchControls = shown; h.Device = device;
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet);
                dir.DebugFrontEnd("main", 0, 1);
            }
        }

        /// <summary>Who can be picked. The training partners cannot, by any way there is. A career played to its end puts its fighter into fighter select, with
        /// the skills, the look and pictures of their own; also after a restart, and for a career that ended before this build. The player can take them out
        /// again, a new career does not meet them, and with more than fifteen places the grid has pages.</summary>
        static void RosterBuild009(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var h = dir.DebugHud;
            string[] keys = { "octagon.playerId", "octagon.cpuId" }, old = { "octagon.player", "octagon.cpu" };
            var kept = keys.Select(k => PlayerPrefs.GetString(k, "")).ToArray(); var keptOld = old.Select(k => PlayerPrefs.GetInt(k, -1)).ToArray();
            CareerEngine.SavePathOverride = CareerTestSave; CareerEngine.DeleteSave(); CareerLegends.DeleteAll();
            RenderTexture tablet = null;
            FighterDef Get(string id) => dir.Data.fighters.FirstOrDefault(f => f.id == id);
            bool Fair() { var (p, c) = dir.DebugPicks; return p != c && dir.DebugRoster.Any(d => d.id == p) && dir.DebugRoster.Any(d => d.id == c); }
            int Row(string id) { for (int i = 0; i < dir.DebugCareerIds.Count; i++) if (dir.DebugCareerIds[i] == id) return i; return -1; }
            bool Open(string id) { int k = Row(id); if (k < 0) return false; dir.DebugCareerFocus(k); dir.DebugCareerActivate(); return true; }
            void Run(int frames) { for (int k = 0; k < frames; k++) dir.DebugRender(1f / 30, true); }
            try
            {
                cam.targetTexture = rt; dir.DebugAttachHud(); hudRef = h; cam.Render();

                // ---- the training partners are out of reach: at the start with picks from Build 008, by chance, and with the arrow keys
                foreach (var k in keys) PlayerPrefs.DeleteKey(k);
                PlayerPrefs.SetInt(old[0], 2); PlayerPrefs.SetInt(old[1], 13); // NAK MUAY against STRIKER
                dir.DebugCallUp();
                bool start = Fair(), chance = true, arrows = true;
                var seen = new HashSet<string>(); var dice = new System.Random(9);
                for (int k = 0; k < 400; k++) { dir.DebugRandom(k % 2 == 0); chance &= Fair(); seen.Add(dir.DebugPicks.player); }
                for (int k = 0; k < 600; k++)
                {
                    dir.DebugMovePick(k % 2 == 0, new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down }[dice.Next(4)]);
                    arrows &= Fair();
                }
                Check(dir.DebugRoster.Count == 9 && !dir.DebugRoster.Any(d => d.trainingPartner) && start && chance && arrows && seen.Count == 9,
                    $"roster: {dir.DebugRoster.Count} fighters to pick from and no training partner (picks saved by Build 008 {start}, RANDOM {chance}, arrow keys {arrows}, RANDOM reached {seen.Count})");
                Check(new[] { "sparring_mt", "sparring_wr", "sparring_ath", "sparring_mid", "sparring_fem" }.All(id => Get(id) != null), "roster: the five partners are still there for the career gym");
                dir.DebugFrontEnd("select", 0, 1); Run(3);
                string bad = h.DebugLayoutProblems() + h.DebugTextProblems();
                var grid = h.DebugGrid;
                Check(grid.Count == 10 && grid.Last() == "YOUR FIGHTER" && bad.Length == 0, $"roster: nine photos and the empty place for a fighter of your own ({string.Join(", ", grid)}){(bad.Length > 0 ? ": " + bad : "")}");
                Shot(cam, rt, "27a_select");

                // ---- a career to its end
                var spec = TestSpec("wrestler", "cf_heavy", "Middleweight");
                spec.first = "Marcus"; spec.last = "Stone"; spec.nickname = "The Anvil"; spec.hair = 4; spec.hairColor = 4; spec.shorts = 2; spec.trim = 4; spec.shortsStyle = 2;
                dir.DebugCareerCreate(spec, 4711);
                var S = dir.DebugCareer.S;
                S.phase = CareerPhase.Pro; S.pendingEvent = ""; S.hasFight = false; S.offers.Clear();
                S.me.wins = 14; S.me.losses = 3; S.me.finishes = 9; S.titleWins = 1; S.defenses = 2; S.champion = true; S.followers = 900000;
                S.me.a[(int)CareerAttr.Takedowns] = 88; S.me.a[(int)CareerAttr.Punching] = 74;
                dir.DebugCareerShow("Hub", 0);
                string id = CareerLegends.IdOf(S);
                bool early = Get(id) != null;
                bool asked = Open("retire") && dir.DebugCareerScreen == "Retire" && Get(id) == null;
                Run(2); Shot(cam, rt, "27b_retire");
                bool over = Open("yes") && dir.DebugCareerScreen == "Retired";
                Run(3); Shot(cam, rt, "27c_career_over");
                var mine = Get(id);
                Check(!early && asked && over && mine != null && dir.DebugRoster.Last() == mine, $"roster: the fighter joins when the career is over, not before (running {early}, asked {asked}, over {over})");
                if (mine == null) return;
                var body = dir.Data.Style("wrestler");
                Check(mine.name == "STONE" && mine.fullName == "MARCUS STONE" && mine.record == "14-3" && mine.model == "cf_heavy" && mine.paintShorts && mine.hairStyle == 4 && !mine.champion && !mine.trainingPartner
                      && mine.Style.takedown > 1.1f && mine.Style.punchPower > 1.05f && Mathf.Approximately(mine.Style.aggression, body.aggression),
                    $"roster: as they retired: {mine.fullName}, {mine.record}, {mine.weightClass}, {mine.honors}, takedowns {mine.Style.takedown:0.00}, hair {FighterLook.HairStyles[mine.hairStyle]}");
                Texture2D face = h.Portrait(mine)?.texture, full = h.Pose(mine)?.texture;
                var (solid, whole) = full != null ? CutOut(full) : (false, false);
                Check(CareerLegends.HasPictures(id) && mine.portrait == id && face != null && face.width == PortraitBooth.Width && full != null && full.width == PortraitBooth.PoseWidth && solid && whole,
                    $"roster: pictures of their own for the grid and the tape (full body solid {solid}, whole {whole})");

                // ---- from there to the fight
                bool offered = Open("fight");
                Run(3);
                grid = h.DebugGrid; bad = h.DebugLayoutProblems() + h.DebugTextProblems();
                Check(offered && dir.DebugFrontEndScreen == "select" && dir.DebugPicks.player == id && Fair() && grid.Contains("STONE") && grid.Last() == "YOUR FIGHTER" && bad.Length == 0,
                    $"roster: FIGHT WITH STONE opens fighter select with them in the red corner ({string.Join(", ", grid)}){(bad.Length > 0 ? ": " + bad : "")}");
                Shot(cam, rt, "27d_select_career");
                dir.DebugHudAction("start"); Run(45);
                bad = h.DebugTextProblems();
                Check(dir.DebugFrontEndScreen == "vs" && bad.Length == 0, "roster: the versus screen" + (bad.Length > 0 ? ": " + bad : ""));
                Shot(cam, rt, "27e_versus_career");
                dir.DebugStartFight(0, Array.IndexOf(dir.Data.fighters, mine), 1); Settle(dir, 1.6f); Run(4);
                Check(dir.Sim.f[0].def == mine && dir.DebugView(0).rig != null && dir.DebugView(0).rig.Body == "cf_heavy", "roster: they walk into the cage in their own body");
                Shot(cam, rt, "27f_fight_career");
                int ended = 0, landed = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var sim = new FightSim(dir.Data, new FightConfig { fighterA = seed % 2 == 0 ? id : "tp", fighterB = seed % 2 == 0 ? "ben" : id, difficulty = Difficulty.Hard, seed = seed });
                    var a = new CpuBrain(0, Difficulty.Hard, seed + 1); var b = new CpuBrain(1, Difficulty.Hard, seed + 2);
                    for (int t = 0; t < 60 * 400 && sim.phase != FightPhase.Over; t++) { sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim))); a.PostTick(sim); b.PostTick(sim); sim.events.Clear(); }
                    if (sim.phase == FightPhase.Over) ended++;
                    landed += sim.f[seed % 2 == 0 ? 0 : 1].stats.landed;
                }
                Check(ended == 6 && landed > 30, $"roster: six whole CPU fights with them come to an end ({ended}, they landed {landed})");

                // ---- the next start of the game
                h.SetPortrait(id, null); h.SetPose(id, null);
                dir.DebugCallUp();
                var back = Get(id);
                Check(back != null && back != mine && back.portrait == id && h.Portrait(back) != null && h.Portrait(back).texture.width == PortraitBooth.Width && h.Pose(back).texture.width == PortraitBooth.PoseWidth
                      && Mathf.Approximately(back.Style.takedown, mine.Style.takedown) && back.shorts == mine.shorts && back.honors == mine.honors && dir.DebugPicks.player == id,
                    $"roster: still there after a restart, with the pictures and the last pick ({(back != null ? back.fullName + ", " + back.honors : "gone")})");
                string World(FighterDef[] list) => JsonUtility.ToJson(CareerEngine.Create(TestSpec("boxer", "cf_ath", "Middleweight"), 77, list).S);
                Check(World(CombatData.Load().fighters) == World(dir.Data.fighters), "roster: a new career in the same weight class goes as it always did, without them");

                // ---- out of the roster and back
                dir.DebugCareerShow("Retired", 0);
                Open("roster"); bool gone = Get(id) == null && Row("fight") < 0;
                dir.DebugCallUp(); gone &= Get(id) == null;
                dir.DebugCareerShow("Retired", 0);
                Open("roster"); bool again = Get(id) != null && CareerLegends.HasPictures(id) && Row("fight") == 0;
                Check(gone && again && Fair(), $"roster: CAREER OVER takes them out ({gone}) and brings them back ({again})");

                // ---- a career that ended in Build 008: its save knows nothing of a roster
                dir.DebugCareer.Save();
                CareerLegends.DeleteAll(); h.SetPortrait(id, null); h.SetPose(id, null);
                File.WriteAllText(CareerEngine.SavePath, File.ReadAllText(CareerEngine.SavePath).Replace(",\"leftRoster\":false", ""));
                dir.DebugCallUp();
                var late = Get(id); bool stock = late != null && late.portrait == "cf_heavy";
                dir.DebugFrontEnd("select", 0, 1);
                Check(late != null && stock && late.portrait == id && CareerLegends.HasPictures(id), $"roster: a career that was over before this build is in too, and fighter select takes the pictures (first the stock picture: {stock})");

                // ---- many careers: pages
                face = h.Portrait(late).texture; full = h.Pose(late).texture;
                string[] more = { "WASHINGTON-SMITH", "OKAFOR", "DELGADO", "KOWALSKI", "BRANNIGAN", "MONTGOMERY-BROWN" };
                for (int k = 0; k < more.Length; k++)
                {
                    var s = JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(S)); s.seed = 100 + k; s.me.last = more[k]; s.champion = false; s.titleWins = k % 2; s.me.nickname = k == 2 ? "" : "The Unstoppable";
                    CareerLegends.Add(s); CareerLegends.SavePicture(CareerLegends.IdOf(s), false, face); CareerLegends.SavePicture(CareerLegends.IdOf(s), true, full);
                }
                dir.DebugCallUp();
                tablet = new RenderTexture(1067, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                foreach (var target in new[] { tablet, rt })
                {
                    string shape = target == tablet ? "4:3 tablet" : "phone";
                    cam.targetTexture = target; h.AttachToCamera(cam); cam.Render();
                    dir.DebugFrontEnd("select", 0, 1); Run(3);
                    var one = h.DebugGrid; bad = h.DebugLayoutProblems() + h.DebugTextProblems();
                    dir.DebugHudAction("page"); Run(2);
                    var two = h.DebugGrid; bad += h.DebugLayoutProblems() + h.DebugTextProblems();
                    if (target == rt) { dir.DebugHudAction("side"); dir.DebugHudAction("pick-" + Array.FindIndex(dir.Data.fighters, f => f.name == more[5])); dir.DebugHudAction("side"); Run(2); Shot(cam, rt, "27g_select_page_2"); }
                    dir.DebugHudAction("page"); Run(1);
                    bool all = dir.DebugRoster.All(d => one.Contains(d.name) != two.Contains(d.name)) && h.DebugGrid.Contains("CLEPTO");
                    Check(dir.DebugRoster.Count == 16 && one.Count == 15 && one.Last() == "PAGE 1 OF 2" && two.Last() == "PAGE 2 OF 2" && two.Contains("YOUR FIGHTER") && all && bad.Length == 0,
                        $"roster ({shape}): sixteen fighters on two pages ({one.Count} + {two.Count} places, everybody on one of them {all}){(bad.Length > 0 ? ": " + bad : "")}");
                }
                Check(dir.DebugPicks.player == CareerLegends.IdOf(new CareerSave { seed = 105 }) || dir.DebugPicks.rival == CareerLegends.IdOf(new CareerSave { seed = 105 }), $"roster: a tap on the second page picks ({dir.DebugPicks.player} against {dir.DebugPicks.rival})");
            }
            catch (Exception e) { Fail("build 009 roster: " + e); }
            finally
            {
                CareerLegends.DeleteAll(); CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null;
                for (int k = 0; k < keys.Length; k++)
                {
                    if (kept[k].Length > 0) PlayerPrefs.SetString(keys[k], kept[k]); else PlayerPrefs.DeleteKey(keys[k]);
                    if (keptOld[k] >= 0) PlayerPrefs.SetInt(old[k], keptOld[k]); else PlayerPrefs.DeleteKey(old[k]);
                }
                dir.DebugCallUp();
                cam.targetTexture = rt; h.AttachToCamera(cam); cam.Render();
                if (tablet != null) { tablet.Release(); UnityEngine.Object.DestroyImmediate(tablet); }
                dir.DebugFrontEnd("main", 0, 1);
            }
        }
    }
}
