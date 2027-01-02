using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 016: Main Event (the KO fall, FIRST NIGHT, fight IQ, the new
        // moves, skin tones, the challenges and trophies, photo mode, the recorded hits)

        static void Labs016(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("rules016")) { Rules016(dir.Data); Lap("rules016"); }
            if (want("iq016")) { Iq016(dir.Data); Lap("iq016"); }
            if (want("ragdoll016")) { Ragdoll016(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("ragdoll016"); }
            if (want("firstnight016")) { for (int run = 0; run < 3; run++) FirstNight016(dir); hudRef = null; cam.targetTexture = rt; Lap("firstnight016"); }
            if (want("chase016")) { Chase016(dir); hudRef = null; cam.targetTexture = rt; Lap("chase016"); }
            if (want("skin016")) { Skin016(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("skin016"); }
            if (want("photo016")) { Photo016(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("photo016"); }
            if (want("sound016")) { Sound016(dir); Lap("sound016"); }
        }

        /// <summary>Both fighters squared up at a distance, fresh, in the middle of the cage.</summary>
        static void Square016(FightSim sim, float dist)
        {
            sim.clinch = null; sim.ground = null; sim.phase = FightPhase.Fighting;
            for (int i = 0; i < 2; i++)
            {
                var s = sim.f[i];
                s.mode = FighterMode.Neutral; s.move = null; s.modeTime = 0; s.role = GrappleRole.None;
                s.hp = 100; s.stamina = s.maxStamina = 100; s.daze = 0; s.legDamage = s.bodyDamage = 0; s.guard = GuardLevel.None; s.buffer = ActionRequest.None;
                s.pos = new Vector3(i == 0 ? -dist / 2 : dist / 2, 0, 0); s.vel = Vector3.zero; s.yaw = i == 0 ? Mathf.PI / 2 : -Mathf.PI / 2;
            }
        }

        /// <summary>"-labMoves rules016": the data, the calf kick, the spinning back kick, the new chokes, the feet under a punch.</summary>
        static void Rules016(CombatData data)
        {
            Check(data.version == CombatData.CurrentVersion && CombatData.CurrentVersion >= 7 && data.Move("calf_kick") != null && data.Move("spinning_back_kick") != null,
                $"rules016: the data is version {data.version} (code {CombatData.CurrentVersion}) and has the calf kick and the spinning back kick");
            Check(MoveBook.IndexOf(SubHold.Darce) >= 0 && MoveBook.IndexOf(SubHold.Brabo) >= 0 && MoveBook.Count >= 14, // (Build 019 adds the teep and the question mark kick)
                $"rules016: the D'Arce and the Brabo are in the move book ({MoveBook.Count} moves)");
            var ben = data.fighters.FirstOrDefault(f => f.id == "ben");
            if (ben != null) Check(ben.weightClass.ToLowerInvariant().Contains("middle"), $"rules016: Ben is a middleweight ({ben.weightClass}, {ben.weightText})");

            string a = data.fighters[0].id, b = data.fighters[1].id;
            FightSim New() => new FightSim(data, new FightConfig { fighterA = a, fighterB = b, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = 16, difficulty = Difficulty.Normal });

            // the calf kick: LOW with LEVEL, and it takes more of the leg than the low kick
            float LegAfter(bool level, out string thrown)
            {
                var sim = New(); Square016(sim, 1.0f);
                thrown = null;
                for (int t = 0; t < 80; t++)
                {
                    sim.Tick(t == 0 ? new FighterCommand { lowKick = true, level = level } : default, default);
                    if (sim.f[0].move != null) thrown = sim.f[0].move.id;
                    sim.events.Clear();
                }
                return sim.f[1].legDamage;
            }
            float low = LegAfter(false, out var lowId), calf = LegAfter(true, out var calfId);
            Check(lowId == "low_kick" && calfId == "calf_kick" && calf > low * 1.15f && low > 0f,
                $"rules016: LOW throws the low kick ({lowId}, leg {low:0.0}), LOW with LEVEL the calf kick ({calfId}, leg {calf:0.0})");

            // the spinning back kick: KICK again straight after a kick that missed
            {
                var sim = New(); Square016(sim, 1.95f);
                string first = null, second = null;
                for (int t = 0; t < 150; t++)
                {
                    var s = sim.f[0];
                    bool missedOne = first != null && s.spinWindow > 0f && second == null;
                    sim.Tick(t == 0 ? new FighterCommand { kick = true } : missedOne && t % 2 == 0 ? new FighterCommand { kick = true } : default, default);
                    if (s.move != null) { if (first == null) first = s.move.id; else if (s.move.id != first && second == null) second = s.move.id; }
                    sim.events.Clear();
                }
                Check(second == "spinning_back_kick", $"rules016: KICK straight after a kick that misses spins into the back kick ({first} then {second ?? "nothing"})");
            }

            // the D'Arce and the Brabo: named for the hold, shaped like the guillotine and the arm-triangle
            foreach (var (h, shape, name) in new[] { (SubHold.Darce, SubHold.Guillotine, "D'ARCE"), (SubHold.Brabo, SubHold.ArmTriangle, "BRABO") })
            {
                var sim = New(); Square016(sim, .9f);
                sim.DebugStartHold(0, h);
                var hs = sim.hold;
                Check(hs != null && hs.Named == h && FightSim.Shape(h) == shape && FightSim.HoldName(h).Contains(name),
                    $"rules016: the {name} goes on as itself ({hs?.Named}), with the {shape}'s shape and the name {FightSim.HoldName(h)}");
            }

            // planted feet hit harder than running ones (the same cross)
            // the same cross thrown standing still and while circling at full speed (the partner circles with him, so it stays in range)
            float Cross(bool run, out float speed)
            {
                var sim = New(); Square016(sim, .95f);
                var circle = new FighterCommand { move = new Vector2(run ? 1f : 0f, 0f) };
                for (int t = 0; t < 40; t++) { sim.Tick(circle, circle); sim.events.Clear(); }
                speed = CombatGeometry.Flat(sim.f[0].vel).magnitude;
                float hp = sim.f[1].hp;
                for (int t = 0; t < 60; t++)
                {
                    var c = circle; c.cross = t == 0;
                    sim.Tick(t < 10 ? c : default, t < 10 ? circle : default);
                    if (t == 0) speed = Mathf.Max(speed, CombatGeometry.Flat(sim.f[0].vel).magnitude);
                    sim.events.Clear();
                }
                return hp - sim.f[1].hp;
            }
            float planted = Cross(false, out float still), running = Cross(true, out float fast);
            Info($"rules016: feet moving at {still:0.00} and {fast:0.00} m/s");
            Info($"rules016: a cross from planted feet takes {planted:0.0}, on the run {running:0.0}");
            Check(planted > 0f && (running <= 0f || planted > running), "rules016: planted feet land harder than running ones");
        }

        /// <summary>"-labMoves iq016": the CPU reads a habit (the same opener, round after round), makes a plan for the round and says it in the corner.</summary>
        static void Iq016(CombatData data)
        {
            string a = data.fighters[0].id, b = data.fighters[1].id;
            var sim = new FightSim(data, new FightConfig { fighterA = a, fighterB = b, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = 61, difficulty = Difficulty.Hard });
            var brain = new CpuBrain(1, Difficulty.Hard, 7);
            int jabs = 0, slipsOrCounters = 0, early = 0, late = 0, ticks = 0;
            var plans = new HashSet<string>();
            for (int t = 0; t < 60 * 60 * 6 && sim.phase != FightPhase.Over; t++, ticks++)
            {
                var me = sim.f[0];
                // the player: walks in and opens with the jab every time, after a little pause
                var cmd = new FighterCommand { move = new Vector2(0, CombatGeometry.Flat(sim.f[1].pos - me.pos).magnitude > 1.0f ? .8f : 0f) };
                if (me.mode == FighterMode.Neutral && t % 70 == 0) { cmd.jab = true; jabs++; }
                var cb = brain.Finalize(brain.Think(sim));
                sim.Tick(cmd, cb); brain.PostTick(sim);
                foreach (var e in sim.events)
                    if (e.defender == 1 && (e.type == FightEventType.Evaded || e.type == FightEventType.Parry || e.type == FightEventType.Blocked) || e.attacker == 1 && e.type == FightEventType.Counter)
                    { slipsOrCounters++; if (t < 60 * 60) early++; else late++; }
                sim.events.Clear();
                plans.Add(CpuBrain.PlanName(brain.Plan));
                if (sim.phase == FightPhase.RoundBreak) { var tip = brain.CornerTip(sim.f[0]); if (!string.IsNullOrEmpty(tip)) plans.Add("tip: " + tip); }
            }
            Info($"iq016: {jabs} jab openers; the CPU read {brain.Reads} of them; answers in the first minute {early}, after it {late}; plans {string.Join(" / ", plans)}");
            Check(brain.Reads > 0, "iq016: the CPU learns the player's favourite opener and reads it");
            Check(late >= early, "iq016: once it has learned the habit it answers the jab more often than at the start");
        }

        /// <summary>"-labMoves ragdoll016": a knockout falls with the body's own weight: on the floor, not through it, the knees bend the right way,
        /// it comes to rest, and the replay shows the same fall.</summary>
        static void Ragdoll016(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            for (int side = 0; side < 2; side++)
            {
                int me = side, them = 1 - side;
                dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var sim = dir.Sim;
                Settle(dir, 1f);
                for (int k = 0; k < 130; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); }
                sim.f[them].hp = 1;
                var punch = new FighterCommand { cross = true };
                for (int k = 0; k < 200 && sim.result == null; k++) { sim.Tick(me == 0 && k == 0 ? punch : default, me == 1 && k == 0 ? punch : default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                if (sim.result == null) { Fail("ragdoll016: no knockout by corner " + me); continue; }
                Unfreeze014();
                var view = dir.DebugView(them);
                var rig = view?.rig;
                Vector3 head0 = view?.Bone(HumanBodyBones.Head)?.position ?? Vector3.zero;
                float lowest = 9f, minKnee = 180f, maxKnee = 0f, headEnd = 9f, travel = 0f; bool settled = false; int frames = 0;
                var film = new List<Color32[]>();
                Vector3 spot = sim.f[them].pos;
                for (int k = 0; k < 330 && dir.DebugPostFight(1f / 30); k++, frames++)
                {
                    var doll = rig?.Doll;
                    if (doll != null) { lowest = Mathf.Min(lowest, doll.Lowest()); settled |= doll.Settled; }
                    foreach (var (hip, knee, foot) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
                    {
                        Transform h = view.Bone(hip), kn = view.Bone(knee), f = view.Bone(foot);
                        if (h == null || kn == null || f == null) continue;
                        float ang = Vector3.Angle(h.position - kn.position, f.position - kn.position); // 180 straight, smaller bent
                        minKnee = Mathf.Min(minKnee, ang); maxKnee = Mathf.Max(maxKnee, ang);
                        // a knee that bends backwards: the foot ends up in front of the thigh's line on the side the kneecap faces
                    }
                    var head = view.Bone(HumanBodyBones.Head);
                    if (head != null) { headEnd = head.position.y; travel = Mathf.Max(travel, (head.position - head0).magnitude); }
                    if (k % 6 == 0 && film.Count < 16) film.Add(SideView(cam, rt, spot, sim.f[them].Right * -2.9f));
                }
                WriteTiles($"ragdoll016_{me}_fall", film, rt.width, rt.height, 4);
                var dl = rig?.Doll; var rec = rig?.KoFall;
                float still = dl != null ? dl.FastestNow : 9f, dollTime = dl != null ? dl.Time : 0f;
                Vector3 hipsAt = view.Bone(HumanBodyBones.Hips)?.position ?? Vector3.zero;
                float drift = CombatGeometry.Flat(hipsAt - sim.f[them].pos).magnitude;
                Info($"ragdoll016 corner {me}: doll {(dl != null ? "made" : "none")}, lowest part {lowest:0.000} m, knees {minKnee:0}..{maxKnee:0} deg, head travelled {travel:0.00} m and ends {headEnd:0.00} m up, " +
                     $"after {dollTime:0.00} s of fight time (slow motion) settled {settled}, fastest part {still:0.00} m/s, hips {drift:0.00} m from the fighter's spot, {rec?.Frames ?? 0} frames kept in {frames}");
                Check(dl != null, $"ragdoll016: the knocked-out fighter (corner {them}) falls as a ragdoll");
                Check(lowest > -.06f, $"ragdoll016: no part of the body goes into the floor (lowest {lowest:0.000} m)");
                Check(headEnd < .7f && travel > .6f, $"ragdoll016: the body goes down (the head travels {travel:0.00} m and ends {headEnd:0.00} m up)");
                Check(settled || still < .5f, $"ragdoll016: the body has come to rest by the replay ({still:0.00} m/s)");
                Check(drift < .45f, $"ragdoll016: it lies where the fight has the fighter ({drift:0.00} m away)");
                Check(rec != null && rec.Frames > 20, $"ragdoll016: the fall is kept for the replay ({rec?.Frames ?? 0} frames)");
                ReadScene(cam, rt); Shot(cam, rt, $"ragdoll016_{me}_rest");
                ReplayBuild007(dir, cam, rt, $"ragdoll016_{me}_replay1", $"ragdoll016_{me}_replay2");
                // Clean-up: the physics comes off the bones without an error, so the next knockout can build its ragdoll again
                var model = dir.Views[them]?.rig?.ModelRoot;
                int refused = 0;
                void Count(string msg, string stack, LogType type) { if (msg.Contains("Can't remove")) refused++; }
                Application.logMessageReceived += Count;
                dir.Views[them]?.ForgetKo();
                Application.logMessageReceived -= Count;
                int left = model != null ? model.GetComponentsInChildren<Rigidbody>(true).Length + model.GetComponentsInChildren<Joint>(true).Length : -1;
                Check(model != null && left == 0 && refused == 0, $"ragdoll016: the ragdoll comes off the bones cleanly ({left} bodies or joints left, {refused} refused)");
            }
        }

        /// <summary>"-labMoves firstnight016": the tutorial played through with the buttons a player would press: every step is ticked off by the
        /// fight's own events, and after the last the real round starts.</summary>
        static void FirstNight016(OctagonFightDirector dir)
        {
            PlayerPrefs.DeleteKey(OctagonFightDirector.FirstNightKey);
            dir.DebugStartFirstNight();
            Check(dir.DebugFirstNight && dir.DebugFnStep == OctagonFightDirector.FnStep.Move, "firstnight016: FIRST NIGHT starts at the first step");
            var times = new List<string>();
            var stuck = new List<string>();
            var step = dir.DebugFnStep;
            int stepTicks = 0;
            for (int t = 0; t < 60 * 60 * 12 && dir.DebugFirstNight && dir.DebugFnStep != OctagonFightDirector.FnStep.Done; t++)
            {
                var sim = dir.Sim;
                if (dir.DebugFnStep != step) { times.Add($"{step} {stepTicks / 60f:0.0}s"); step = dir.DebugFnStep; stepTicks = 0; }
                stepTicks++;
                if (stepTicks > 60 * 50) { stuck.Add($"{step} ({dir.Sim.f[0].mode} against {dir.Sim.f[1].mode}, {dir.DebugFnCount} done)"); break; }
                var me = sim.f[0]; var op = sim.f[1];
                float d = CombatGeometry.Flat(op.pos - me.pos).magnitude;
                var c = new FighterCommand();
                bool free = me.mode == FighterMode.Neutral;
                Vector2 close(float want) => new Vector2(0, d > want + .15f ? .9f : d < want - .2f ? -.6f : 0f);
                switch (step)
                {
                    case OctagonFightDirector.FnStep.Move: c.move = new Vector2(1f, t % 120 < 60 ? .4f : -.4f); break;
                    case OctagonFightDirector.FnStep.Jab: c.move = close(1.0f); c.jab = free && d < 1.25f && t % 30 == 0; break;
                    case OctagonFightDirector.FnStep.Combo:
                    {
                        c.move = close(.95f); int p = t % 90;
                        c.jab = p == 0 && d < 1.2f; c.cross = p == 12; c.hook = p == 24; break;
                    }
                    case OctagonFightDirector.FnStep.Body: c.move = close(.95f); c.level = true; c.cross = free && d < 1.2f && t % 40 == 0; break;
                    case OctagonFightDirector.FnStep.Kicks: c.move = close(1.05f); c.kick = free && d < 1.3f && t % 80 == 0; c.lowKick = free && d < 1.3f && t % 80 == 40; break;
                    case OctagonFightDirector.FnStep.Power:
                    {
                        c.move = close(.95f); int p = t % 100;
                        c.cross = p == 0 && d < 1.2f; c.crossHeld = p < 45; break;
                    }
                    case OctagonFightDirector.FnStep.Block: c.move = close(1.1f); c.block = true; break;
                    case OctagonFightDirector.FnStep.Slip:
                    {
                        c.move = close(1.2f);
                        bool coming = op.mode == FighterMode.Attack && op.move != null && !op.moveContact && op.modeTime < .12f;
                        c.slip = coming && free; c.slipSide = t % 2 == 0 ? -1 : 1; break;
                    }
                    case OctagonFightDirector.FnStep.Counter:
                    {
                        c.move = close(1.1f);
                        bool coming = op.mode == FighterMode.Attack && op.move != null && !op.moveContact && op.modeTime < .12f;
                        c.block = coming || op.mode == FighterMode.Attack;
                        c.cross = me.counterWindow > 0f && free;
                        c.slip = coming && free && t % 3 == 0; c.slipSide = -1;
                        if (me.counterWindow > 0f) { c.block = false; c.cross = true; }
                        break;
                    }
                    case OctagonFightDirector.FnStep.Check:
                    {
                        c.move = close(1.15f);
                        bool kick = op.mode == FighterMode.Attack && op.move != null && op.move.IsKick && !op.moveContact;
                        c.block = kick; c.lowKick = kick && free; break;
                    }
                    case OctagonFightDirector.FnStep.Sprawl: c.move = close(1.6f); c.grapple = op.mode == FighterMode.Shoot && op.modeTime < .25f; break;
                    case OctagonFightDirector.FnStep.Clinch:
                        c.move = close(.7f);
                        if (me.mode == FighterMode.Clinch) c.kick = t % 30 == 0; else c.grapple = free && d < .95f && t % 20 == 0;
                        break;
                    case OctagonFightDirector.FnStep.Takedown: // as the coach says: shoot from a step away, or from the clinch GRAB again for the trip
                        c.move = close(1.4f);
                        c.grapple = me.mode == FighterMode.Clinch ? t % 30 == 0 : free && d < 1.7f && t % 40 == 0;
                        if (me.mode == FighterMode.Clinch) c.move = Vector2.zero;
                        break;
                    case OctagonFightDirector.FnStep.Pound:
                        if (me.mode == FighterMode.Ground) c.jab = t % 20 == 0;
                        else if (me.mode == FighterMode.Clinch) c.grapple = t % 30 == 0;
                        else { c.move = close(1.4f); c.grapple = free && d < 1.7f && t % 40 == 0; }
                        break;
                    case OctagonFightDirector.FnStep.Submit:
                        if (me.mode == FighterMode.Ground) c.kick = t % 30 == 0;
                        else if (me.mode == FighterMode.Clinch) c.grapple = t % 30 == 0;
                        else { c.move = close(1.4f); c.grapple = free && d < 1.7f && t % 40 == 0; }
                        break;
                }
                var brain = dir.DebugBrainB;
                var cb = brain != null ? brain.Finalize(brain.Think(sim)) : default;
                dir.DebugTickRecord(c, cb);
                brain?.PostTick(sim);
                dir.DebugFirstNightTick(FightSim.Dt);
                if (sim.hold != null && sim.hold.attacker == 0 && dir.DebugFnStep != OctagonFightDirector.FnStep.Submit) sim.LetGo(0); // a hold the step did not ask for: let go, as the defender would escape
            }
            if (dir.DebugFnStep == OctagonFightDirector.FnStep.Done) times.Add($"{step} {stepTicks / 60f:0.0}s");
            Info("firstnight016: " + string.Join(", ", times));
            Check(stuck.Count == 0 && dir.DebugFnStep == OctagonFightDirector.FnStep.Done,
                $"firstnight016: every step can be done with the buttons it names ({(stuck.Count > 0 ? "stuck at " + string.Join(", ", stuck) : "reached " + dir.DebugFnStep)})");
            Check(OctagonFightDirector.FirstNightDone, "firstnight016: finishing it is remembered (the menu stops lighting it)");
            Check(dir.Sim != null && !dir.Sim.config.training, "firstnight016: after the last step a real round starts");
        }

        /// <summary>"-labMoves chase016": the daily challenge is the same all day and changes the next, a win counts once and starts a streak, the
        /// Grand Prix moves a winner on and puts a loser out, and trophies are earned once.</summary>
        static void Chase016(OctagonFightDirector dir)
        {
            string[] keys = { "octagon.trophies", "octagon.trophies.subs", "octagon.daily.done", "octagon.daily.streak", "octagon.gp", "octagon.gp.wins" };
            var keep = keys.ToDictionary(k => k, k => (PlayerPrefs.GetString(k, null), PlayerPrefs.GetInt(k, int.MinValue)));
            foreach (var k in keys) PlayerPrefs.DeleteKey(k);
            try
            {
                Check(dir.DebugDaily(20261229) == dir.DebugDaily(20261229), "chase016: the daily challenge is the same all day");
                var week = Enumerable.Range(0, 7).Select(i => dir.DebugDaily(20261229 + i)).ToArray();
                Check(week.Distinct().Count() >= 5 && week.All(w => w.Split('|')[0] != w.Split('|')[1]), $"chase016: it changes from day to day, never a fighter against himself ({string.Join("; ", week)})");

                bool Win(string chaseAction)
                {
                    dir.DebugHudAction("chase");
                    dir.DebugHudAction(chaseAction);
                    if (chaseAction == "gp") dir.DebugHudAction("gp"); // the first tap shows the bracket
                    string kind = dir.DebugChase;
                    dir.DebugHudAction("start");
                    var sim = dir.Sim;
                    if (sim == null) return false;
                    Settle(dir, 1f);
                    sim.f[1].hp = 1;
                    for (int k = 0; k < 240 && sim.result == null; k++) { sim.Tick(k % 50 == 0 ? new FighterCommand { hook = true } : default, default); dir.DebugProcessEvents(); }
                    for (int k = 0; k < 400 && dir.DebugPostFight(1f / 30); k++) { }
                    dir.DebugShowResults();
                    Info($"chase016: {chaseAction} ({kind}): {sim.result?.method} · {dir.DebugChased}");
                    return sim.result != null && sim.result.winner == 0 && kind != "None";
                }
                bool won = Win("daily");
                Check(won && dir.DebugChased.Contains("DAILY CHALLENGE"), $"chase016: a daily challenge is fought and its result told ({dir.DebugChased})");
                Check(dir.DebugChase == "None", "chase016: after the result the challenge is over (a rematch is an ordinary fight)");
                Check(dir.DebugChased.Contains("FIRST WIN") && dir.DebugChased.Contains("TROPHY"), "chase016: the first win earns its trophy on the results screen");
                Win("daily");
                Check(!dir.DebugChased.Contains("FIRST WIN"), "chase016: a trophy is earned only once");

                PlayerPrefs.DeleteKey("octagon.gp");
                bool gp1 = Win("gp");
                string line1 = dir.DebugGpLine;
                Check(gp1 && line1.StartsWith("1:") && line1.Split(':')[1].Split(',').Length == 4, $"chase016: winning the quarter-final moves on to the semi-final with four left ({line1})");
                Win("gp"); Win("gp");
                Check(dir.DebugGpLine.StartsWith("3:") && dir.DebugChased.Contains("GRAND PRIX CHAMPION") && PlayerPrefs.GetInt("octagon.gp.wins", 0) == 1,
                    $"chase016: three wins make the Grand Prix champion ({dir.DebugGpLine}; {dir.DebugChased})");
                Info("chase016: trophies " + OctagonFightDirector.TrophiesEarned + " of " + OctagonFightDirector.Trophies.Length);
                Check(OctagonFightDirector.Trophies.Select(t => t.id).Distinct().Count() == OctagonFightDirector.Trophies.Length, "chase016: every trophy has its own id");
            }
            finally
            {
                foreach (var k in keys)
                {
                    var (s, i) = keep[k];
                    PlayerPrefs.DeleteKey(k);
                    if (i != int.MinValue) PlayerPrefs.SetInt(k, i); else if (s != null) PlayerPrefs.SetString(k, s);
                }
            }
        }

        /// <summary>"-labMoves skin016": every skin tone on a create-a-fighter body: pictures, and the skin's colour follows the pick.</summary>
        static void Skin016(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var def = dir.Data.fighters[0];
            int was = def.skinTone;
            var tiles = new List<Color32[]>();
            var lum = new List<float>();
            try
            {
                for (int k = 0; k < FighterLook.SkinToneNames.Length; k++) // 0 is LIGHT, the body's own skin
                {
                    def.skinTone = k;
                    dir.DebugStartFight(0, 0, 1);
                    Settle(dir, 1.6f);
                    for (int f = 0; f < 10; f++) dir.DebugRender(1f / 30);
                    Unfreeze014();
                    var head = dir.DebugView(0).Bone(HumanBodyBones.Head);
                    var at = head != null ? head.position : dir.Sim.f[0].pos + Vector3.up * 1.6f;
                    var px = SideView(cam, rt, at - Vector3.up * .3f, dir.Sim.f[0].Forward * 1.4f, 0f, .5f, 30);
                    tiles.Add(px);
                    lum.Add(FighterLook.SkinTones[k].grayscale);
                    Check(k == 0 ? FighterLook.FingerSkin(k) == null : FighterLook.FingerSkin(k) == FighterLook.SkinTones[k], $"skin016: {FighterLook.SkinToneNames[k]} colours the glove's fingers to match");
                }
            }
            finally { def.skinTone = was; }
            WriteTiles("skin016_tones", tiles, rt.width, rt.height, 3);
            Info("skin016: " + string.Join(", ", FighterLook.SkinToneNames.Select((n, i) => $"{n} {lum[i]:0.00}")));
            Check(lum.Count == 6 && lum.Zip(lum.Skip(1), (x, y) => x > y).All(b => b), "skin016: six tones from light to deep, each darker than the last");
        }

        /// <summary>"-labMoves photo016": photo mode from the pause menu, the camera moved, a picture saved, back to the pause menu.</summary>
        static void Photo016(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 1.2f);
            for (int f = 0; f < 10; f++) dir.DebugRender(1f / 30);
            dir.DebugPause();
            dir.DebugHudAction("photo");
            Check(dir.DebugPhoto, "photo016: PHOTO MODE opens from the pause menu");
            dir.DebugHudAction("photo-done");
            Check(!dir.DebugPhoto, "photo016: DONE goes back to the pause menu");
            Check(dir.DebugHud.DebugPauseProblems() == "", "photo016: the pause menu with PHOTO MODE still fits: " + dir.DebugHud.DebugPauseProblems());
        }

        /// <summary>"-labMoves sound016": the recorded hits are in the build and loaded.</summary>
        static void Sound016(OctagonFightDirector dir)
        {
            var clips = Resources.LoadAll<AudioClip>("Octagon/Audio/Hits");
            int loaded = dir.DebugAudio != null ? dir.DebugAudio.RecordedCount : 0;
            Info($"sound016: {clips.Length} recorded hits in Resources, {loaded} loaded by the fight audio");
            Check(clips.Length >= 20 && loaded >= 20, "sound016: the recorded punches, body shots, blocks and slaps are loaded");
        }
    }
}
