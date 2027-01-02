using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Utility-scored CPU. It perceives the opponent through a delay buffer (reaction time per difficulty), so defence is
    /// readable and beatable: fast strikes thrown inside its reaction window land, telegraphed ones get answered.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // static tuning table is immutable
    public sealed partial class CpuBrain
    {
        struct Seen
        {
            public FighterMode mode;
            public MoveDef move;
            public int moveInstance;
            public float moveTime, startup, activeEnd, modeTime, rush; // Build 019: rush, to meet it with a teep
            public GuardLevel guard;
            public Vector3 pos;
        }

        sealed class Tuning
        {
            public float reaction, guardReaction, decision, defense, combo, punish, feint, aggression, breakRate, escapeRate;
            public float tapAccuracy; // Build 008: how often a tap in the grip battle lands in the gold (for gold of the usual width)
            public float tell;        // Build 010: how long he dips before he shoots (the tell a knee can answer)
        }

        static readonly Tuning[] Tunings =
        {
            new Tuning { reaction = .42f, guardReaction = .26f, decision = .75f, defense = .22f, combo = .25f, punish = .30f, feint = .02f, aggression = .80f, breakRate = 3.5f, escapeRate = 2.5f, tapAccuracy = .55f, tell = .40f },
            new Tuning { reaction = .29f, guardReaction = .17f, decision = .55f, defense = .46f, combo = .42f, punish = .55f, feint = .08f, aggression = 1.00f, breakRate = 5.5f, escapeRate = 4.0f, tapAccuracy = .70f, tell = .30f },
            new Tuning { reaction = .20f, guardReaction = .11f, decision = .40f, defense = .68f, combo = .75f, punish = .80f, feint = .15f, aggression = 1.15f, breakRate = 7.5f, escapeRate = 5.5f, tapAccuracy = .82f, tell = .22f },
        };

        readonly int self;
        readonly Tuning t;
        readonly System.Random rng;
        readonly Seen[] history = new Seen[90];
        int head, filled;
        readonly List<(ActionRequest req, bool level)> plan = new List<(ActionRequest, bool)>();
        int reactedInstance = -1;
        bool reactedShoot;
        bool teepedRush; // Build 019: this rush of his has had its teep (or its chance of one)
        float teepRest;  // Build 019: a teep to keep him off, not one every second
        float decisionTimer = .8f, blockTimer, strafeTimer, strafeDir = 1, strafeSpeed = .6f, tapTimer, drillTimer = 1.5f;
        // Build 007: a loaded punch is held for holdTimer seconds; a charging opponent gets jabbed (a punch in its windup is a counter)
        float holdTimer, holdCharge; ActionRequest holdReq; int holdInstance, chargeSeen = -1;
        bool blockLevel, tapState;
        float slipCooldown;
        // Build 010: a leap he has decided on (he rushes in, then throws it), the dip before a shot, and the miss he has already thought
        // about spinning out of
        float rushTimer, tellTimer;
        ActionRequest rushReq;
        int spinRolled = -1;
        public TrainingDrill drill;
        /// <summary>Build 016: what the FIRST NIGHT partner throws in the defence steps.</summary>
        public enum Tutor { None, Punches, Straights, LowKick, Takedown }
        public Tutor tutor;
        public string LastIntent { get; private set; } = "";

        public CpuBrain(int selfIndex, Difficulty difficulty, int seed)
        {
            self = selfIndex;
            t = Tunings[Mathf.Clamp((int)difficulty, 0, 2)];
            rng = new System.Random(seed * 31 + selfIndex);
        }

        float Rand => (float)rng.NextDouble();

        void Record(FighterState o)
        {
            history[head] = new Seen
            {
                mode = o.mode, move = o.move, moveInstance = o.moveInstance, moveTime = o.moveTime,
                startup = o.Startup, activeEnd = o.ActiveEnd, modeTime = o.modeTime, guard = o.guard, pos = o.pos, rush = o.rush
            };
            head = (head + 1) % history.Length;
            filled = Mathf.Min(filled + 1, history.Length);
        }

        /// <summary>The opponent as this CPU saw them `seconds` ago (default: its decision-making delay).</summary>
        Seen Perceived(float seconds = -1)
        {
            int delay = Mathf.Clamp(Mathf.RoundToInt((seconds < 0 ? t.reaction : seconds) / FightSim.Dt), 1, history.Length - 1);
            delay = Mathf.Min(delay, filled - 1);
            int idx = (head - 1 - delay + history.Length * 2) % history.Length;
            return history[idx];
        }

        public FighterCommand Think(FightSim sim)
        {
            var me = sim.f[self];
            var op = sim.f[1 - self];
            Record(op);
            Learn(sim, me, op); // Build 016: the book on him, and the round's plan
            var cmd = new FighterCommand();
            if (sim.phase != FightPhase.Fighting) return cmd;
            float dt = FightSim.Dt;
            decisionTimer -= dt; blockTimer -= dt; strafeTimer -= dt; tapTimer -= dt; slipCooldown -= dt; drillTimer -= dt;
            if (holdTimer > 0f)
            {
                holdTimer -= dt;
                // the loaded punch is the next move he starts; once it is hit out of him (or thrown) the button is let go
                bool started = me.moveInstance >= holdInstance;
                bool stillLoading = !started || (me.moveInstance == holdInstance && me.mode == FighterMode.Attack && me.move != null);
                // let it go when it is loaded enough, or the moment the opponent commits (the power shot becomes the counter)
                var commit = Perceived(t.guardReaction);
                bool opCommits = commit.mode == FighterMode.Attack && commit.move != null && commit.moveTime < commit.startup;
                if (!stillLoading) holdTimer = 0f;
                else if (me.Charging && (opCommits || me.chargeHold >= holdCharge)) { holdTimer = 0f; if (opCommits) LastIntent = "power counter"; }
                else Hold(ref cmd, holdReq);
            }

            if (sim.lesson != null && !sim.lesson.Done) return Teach(sim, me, op, cmd);
            if (me.mode != FighterMode.Submission && sim.SchoolPartner(ref cmd)) return cmd; // Build 018: Ground School's partner goes along
            if (me.mode == FighterMode.Submission) return Battle(sim, me, op, cmd);
            if (me.mode == FighterMode.Clinch) return Clinch(sim, me, op, cmd);
            if (me.mode == FighterMode.Ground) return Ground(sim, me, op, cmd);
            if (me.mode == FighterMode.OnBack) return OnBack(sim, me, op, cmd); // Build 012
            if (me.mode == FighterMode.GetUp && Drag(sim, me)) { cmd.grapple = true; LastIntent = "drags him back down"; return cmd; }
            if (Guillotine(sim, me, ref cmd)) return cmd;
            if (Rolling) return Roll(me, op, cmd);
            if (drill == TrainingDrill.Pads) return Pads(sim, me, op, cmd);

            var seen = Perceived();
            float dist = CombatGeometry.Flat(op.pos - me.pos).magnitude;

            // Build 010: a leap he has decided on: he rushes in, and once he is rushing and close enough it goes
            if (rushTimer > 0f)
            {
                rushTimer -= dt;
                if (me.mode != FighterMode.Neutral) rushTimer = 0f;
                else if (me.rush >= FightSim.RushMin && (dist < 2.0f || rushTimer <= 0f))
                {
                    cmd.move = new Vector2(0f, 1f); // still driving in as it goes
                    Press(ref cmd, rushReq, false); rushTimer = 0f;
                    LastIntent = rushReq == ActionRequest.Kick ? "flying knee" : "superman punch";
                    return cmd;
                }
                else { cmd.move = new Vector2(0f, 1f); return cmd; }
            }
            // from the edge of range now and then he rushes in for a leap, more of them on a hurt man (about one a round, against one who is
            // fresh: it was only thought of at a decision, and at a decision he was nearly always closer)
            if (!Off(NewMoves.Rush) && KnowsLeap(me) && tellTimer <= 0f && me.mode == FighterMode.Neutral && blockTimer <= 0f && dist > 1.7f && dist < 2.8f && me.stamina > 35f &&
                drill == TrainingDrill.None && Rand < dt * .30f * t.aggression * me.style.aggression * 2f * (op.daze > 40f ? 2.5f : 1f))
            {
                rushTimer = 1.0f; rushReq = Leap(me, Rand < .25f + .7f * me.style.kickBias ? ActionRequest.Kick : ActionRequest.Cross);
                LastIntent = "rushes in"; cmd.move = new Vector2(0f, 1f);
                return cmd;
            }
            // the dip before he shoots: the level drops for a moment (a knee can meet it), then he goes
            if (tellTimer > 0f)
            {
                tellTimer -= dt;
                if (me.mode != FighterMode.Neutral) tellTimer = 0f;
                else if (tellTimer <= 0f) { Press(ref cmd, ActionRequest.Grapple, true); LastIntent = "shoot"; return cmd; }
                else { cmd.dip = true; cmd.move = new Vector2(0f, .3f); return cmd; }
            }

            // --- defence: a trained fighter reads a windup faster than they make plans (guardReaction < reaction).
            // Jabs (0.09 s) stay faster than any CPU reaction, so they can only be slipped on a read; kicks and hooks are readable.
            ReadHabit(me, ref cmd); // Build 016: the habit he was waiting for, seen before his reaction time
            var threat = Perceived(t.guardReaction);
            if (threat.mode == FighterMode.Attack && threat.move != null && threat.moveInstance != reactedInstance && threat.moveTime < threat.startup)
            {
                reactedInstance = threat.moveInstance;
                if (Rand < t.defense * StaminaFactor(me))
                    React(threat.move != null && threat.move.id == "question_mark_kick" && threat.moveTime < threat.startup * FightSim.QuestionMarkTurn ? sim.data.Move("body_kick") : threat.move, me, ref cmd); // Build 019: it looks like the body kick
            }
            if (seen.mode == FighterMode.Shoot && !reactedShoot)
            {
                reactedShoot = true;
                // Build 019: from a step away the teep stops the shot before it gets there (the kickers more)
                if (Teep(me, dist) && Rand < t.defense * (.12f + .30f * me.style.kickBias)) { TeepNow(ref cmd); LastIntent = "teep the shot"; }
                // Build 010: a striker meets the shot with a knee now and then (more of them the more he kicks)
                else if (!Off(NewMoves.ShotKnee) && FightSim.Knows(me, "shot_knee") && dist < 1.6f && Rand < t.defense * (.20f + .35f * me.style.kickBias)) { Press(ref cmd, ActionRequest.Kick, false); LastIntent = "knee into the shot"; }
                else if (Rand < t.defense * Mathf.Clamp(me.style.sprawl, .6f, 1.5f) * SprawlRead) { cmd.grapple = true; LastIntent = "sprawl"; }
            }
            if (seen.mode != FighterMode.Shoot) reactedShoot = false;
            // Build 019: he rushes in: a teep meets him (once a rush); crowded inside his range by a walk forward, now and then a teep to keep him off
            teepRest = Mathf.Max(0f, teepRest - dt);
            if (seen.rush >= FightSim.RushMin * .6f && !teepedRush && me.mode == FighterMode.Neutral && dist < 1.8f) // decided once he is in range
            {
                teepedRush = true;
                if (Teep(me, dist) && Rand < t.defense * (.25f + .45f * me.style.kickBias)) { TeepNow(ref cmd); LastIntent = "teep the rush"; }
            }
            if (seen.rush <= 0f) teepedRush = false;
            if (teepRest <= 0f && me.mode == FighterMode.Neutral && plan.Count == 0 && Teep(me, dist) && dist < me.style.preferredRange - .15f &&
                Vector3.Dot(op.vel, (me.pos - op.pos).normalized) > .4f && Rand < (.010f + .025f * me.style.kickBias) * StaminaFactor(me))
            { TeepNow(ref cmd); LastIntent = "teep to keep him off"; }
            if (teepPressed) { teepPressed = false; return cmd; } // a teep just pressed goes as it is: the stick stays back
            // Build 019: a kicker follows his feint with the question mark kick
            if (questionPending && me.mode == FighterMode.Neutral && me.feintWindow > 0f)
            {
                questionPending = false;
                if (!DebugNoTeep && FightSim.Knows(me, "question_mark_kick") && dist < 1.9f && dist > .9f) { Press(ref cmd, ActionRequest.Kick, false); LastIntent = "question mark kick"; return cmd; }
            }
            if (me.feintWindow <= 0f && me.mode != FighterMode.Attack) questionPending = false; // (the feint itself comes a tick after the plan)

            // Build 007: the opponent is loading a power shot (standing still in a cocked windup): beat it with a jab, or get out
            if (op.Charging && op.moveInstance != chargeSeen && me.mode == FighterMode.Neutral && Perceived(t.guardReaction).moveInstance == op.moveInstance)
            {
                chargeSeen = op.moveInstance;
                if (dist < 1.45f && Rand < t.punish) { Press(ref cmd, ActionRequest.Jab, false); LastIntent = "jab the windup"; }
                else if (Rand < t.defense) { blockTimer = .5f; blockLevel = false; LastIntent = "guard vs power shot"; }
            }

            if (guardAfterExchange && me.mode == FighterMode.Neutral && plan.Count == 0)
            {
                guardAfterExchange = false;
                if (dist < 1.8f && Rand < .3f + t.defense) { blockTimer = .5f + Rand * .5f; blockLevel = false; }
            }
            if (blockTimer > 0 && me.mode == FighterMode.Neutral) { cmd.block = true; cmd.level = blockLevel; }

            // --- pounce on a knockdown
            if (op.mode == FighterMode.Knockdown && dist < FightSim.PounceRange - .15f && me.mode == FighterMode.Neutral && Rand < .02f + me.style.grappleBias * .05f)
            { cmd.grapple = true; LastIntent = "pounce"; }

            // --- Build 012: he is on his back with the feet up: grapplers dive in past the feet, strikers stay out of reach until he stands
            if (op.mode == FighterMode.OnBack && me.mode == FighterMode.Neutral)
            {
                bool diver = me.style.grappleBias + me.style.ground * .15f > .35f;
                if (diver && dist < FightSim.DiveRange - .1f && decisionTimer <= 0f)
                {
                    decisionTimer = t.decision;
                    if (Rand < .45f + me.style.grappleBias) { cmd.grapple = true; LastIntent = "dives in"; return cmd; }
                }
                float want = diver ? FightSim.DiveRange - .3f : 1.9f;
                cmd.move = new Vector2(0f, dist > want + .15f ? .7f : dist < want - .15f ? -.7f : 0f);
                LastIntent = diver ? "looks to dive in" : "waits for him to stand";
                return cmd;
            }

            // --- Build 010: a kick or hook that missed: now and then he spins on into the back fist
            if (!Off(NewMoves.Spin) && FightSim.Knows(me, "spinning_backfist") && me.spinWindow > 0f && me.mode == FighterMode.Attack && me.InRecovery && !me.moveContact && spinRolled != me.moveInstance)
            {
                spinRolled = me.moveInstance;
                // rare, as in a real fight (2.8 a fight at first, and they knocked nearly everybody out)
                if (dist < 1.8f && Rand < .035f * t.combo + .015f) { plan.Clear(); Press(ref cmd, ActionRequest.Hook, false); LastIntent = "spinning back fist"; }
                // Build 016: a kicker spins the other way, into the back kick
                else if (!DebugNoIQ && FightSim.Knows(me, "spinning_back_kick") && dist < 1.9f && Rand < (.02f * t.combo + .008f) * (.5f + me.style.kickBias * 2f))
                { plan.Clear(); Press(ref cmd, ActionRequest.Kick, false); LastIntent = "spinning back kick"; }
            }

            // --- combo continuation on contact
            if (me.mode == FighterMode.Attack && me.InRecovery && plan.Count > 0 && (me.moveContact || Rand < .05f))
            {
                var (req, level) = plan[0];
                plan.RemoveAt(0);
                Press(ref cmd, req, level);
            }
            else if (me.mode == FighterMode.Neutral && plan.Count > 0 && !me.moveContact) plan.Clear();

            // --- punish a seen whiff/recovery
            if (me.mode == FighterMode.Neutral && seen.mode == FighterMode.Attack && seen.move != null && seen.moveTime >= seen.activeEnd &&
                dist < 1.35f && Rand < t.punish * .08f * PlanPunish)
            {
                Press(ref cmd, Rand < .6f ? ActionRequest.Cross : ActionRequest.Hook, false);
                LastIntent = "punish";
            }

            if (drill == TrainingDrill.Defense) DrillAttack(sim, me, op, dist, ref cmd);
            else if (decisionTimer <= 0 && me.mode == FighterMode.Neutral && !cmd.AnyStrike && !cmd.grapple)
            {
                decisionTimer = t.decision * (.7f + Rand * .7f);
                Decide(sim, me, op, seen, dist, ref cmd);
            }

            cmd.move = Footwork(sim, me, op, dist);
            return cmd;
        }

        float StaminaFactor(FighterState me) => Mathf.Lerp(.55f, 1f, me.stamina / 100f);

        void React(MoveDef m, FighterState me, ref FighterCommand cmd)
        {
            if (me.mode != FighterMode.Neutral) return;
            switch (m.Level)
            {
                case StrikeLevel.Leg:
                    if (Rand < .65f + CheckRead) { cmd.block = true; cmd.lowKick = true; LastIntent = "check"; }
                    else { blockTimer = .3f; blockLevel = true; }
                    return;
                case StrikeLevel.Body:
                    blockTimer = .35f + Rand * .2f; blockLevel = Rand < .75f; LastIntent = "body guard";
                    return;
                default:
                    if (m.Path == StrikePath.Straight && slipCooldown <= 0 && Rand < .35f + me.style.counterBias * .4f)
                    {
                        cmd.slip = true; cmd.slipSide = Rand < .5f ? -1 : 1; slipCooldown = .8f;
                        if (FightSim.WallDistance(me.pos) < FightSim.PivotFrom && Rand < .3f + t.defense * .25f) { cmd.slipSide = TowardOpenSide(me); LastIntent = "pivots off the fence"; } // Build 017
                        if (Rand < t.punish) { plan.Clear(); plan.Add((ActionRequest.Cross, false)); }
                        LastIntent = "slip";
                    }
                    else { blockTimer = .32f + Rand * .2f; blockLevel = false; LastIntent = "high guard"; }
                    return;
            }
        }

        /// <summary>Build 019: the teep is there (learned, in range, fresh enough).</summary>
        bool Teep(FighterState me, float dist) => !DebugNoTeep && FightSim.Knows(me, "teep") && dist > .65f && dist < 1.9f && me.stamina > 20f && me.mode == FighterMode.Neutral;
        void TeepNow(ref FighterCommand cmd) { Press(ref cmd, ActionRequest.Kick, false); cmd.move = new Vector2(0f, -1f); teepRest = 2.5f; teepPressed = true; }
        bool teepPressed, questionPending, questionForced;
        /// <summary>Tests: a CPU that never teeps (the fairness audit's before).</summary>
        public static bool DebugNoTeep;

        void Press(ref FighterCommand c, ActionRequest r, bool level)
        {
            // Committing to an attack drops the guard: block + low kick would read as a check, and a later block tap as a feint.
            c.block = false; blockTimer = 0;
            c.level = level;
            switch (r)
            {
                case ActionRequest.Jab: c.jab = true; break;
                case ActionRequest.Cross: c.cross = true; break;
                case ActionRequest.Hook: c.hook = true; break;
                case ActionRequest.Uppercut: c.uppercut = true; break;
                case ActionRequest.Kick: c.kick = true; break;
                case ActionRequest.LowKick: c.lowKick = true; break;
                case ActionRequest.Grapple: c.grapple = true; break;
                case ActionRequest.Slip: c.slip = true; break;
            }
        }

        static void Hold(ref FighterCommand c, ActionRequest r)
        {
            switch (r)
            {
                case ActionRequest.Jab: c.jabHeld = true; break;
                case ActionRequest.Cross: c.crossHeld = true; break;
                case ActionRequest.Hook: c.hookHeld = true; break;
                case ActionRequest.Uppercut: c.uppercutHeld = true; break;
            }
        }

        float Reach(FightSim sim, ActionRequest r, bool level, FighterState me)
        {
            var m = sim.ResolveMove(r, level);
            if (m == null) return 1f;
            return (m.reach + m.lunge) * me.Scale + (m.IsKick ? .32f : .30f);
        }

        void Decide(FightSim sim, FighterState me, FighterState op, Seen seen, float dist, ref FighterCommand cmd)
        {
            var st = me.style;
            float agg = st.aggression * t.aggression * StaminaFactor(me) * PlanAggression;
            if (me.stamina < 18) agg *= .35f;
            else if (me.stamina < 35f && !DebugNoIQ) agg *= .6f; // Build 016: tired, he backs off to breathe
            // Build 010: now and then he rushes in for a leap: a flying knee (the kickers) or a superman punch (the punchers), more of them on a hurt man
            if (!Off(NewMoves.Rush) && KnowsLeap(me) && dist > 1.5f && dist < 3.0f && me.stamina > 35f && Rand < .035f * agg * (op.daze > 40f ? 2f : 1f))
            {
                rushTimer = .9f; rushReq = Leap(me, Rand < .25f + .7f * st.kickBias ? ActionRequest.Kick : ActionRequest.Cross);
                LastIntent = "rushes in"; decisionTimer += 1.2f;
                return;
            }
            // Build 010: his own combo now and then, the first shot to the last (the follow-ups go in on contact, like any combo)
            var sig = FightSim.Signature(me);
            if (!Off(NewMoves.Signature) && sig.seq != null && dist < 1.3f && me.stamina > 25f && Rand < .01f + .025f * t.combo) // about once a fight (twice as often, it cost the fights their submissions)
            {
                var first = SigReq(sig.seq[0]);
                if (first.r != ActionRequest.None)
                {
                    Press(ref cmd, first.r, first.lvl);
                    plan.Clear();
                    for (int k = 1; k < sig.seq.Length; k++) { var q = SigReq(sig.seq[k]); if (q.r == ActionRequest.None) break; plan.Add((q.r, q.lvl)); }
                    LastIntent = "his combo"; decisionTimer += 1.4f + Rand; guardAfterExchange = true;
                    return;
                }
            }
            bool opHigh = seen.guard == GuardLevel.High, opLow = seen.guard == GuardLevel.Low;
            bool opRecover = seen.mode == FighterMode.Attack && seen.moveTime >= seen.activeEnd || seen.mode == FighterMode.Stuffed;

            var options = new List<(ActionRequest r, bool lvl, float u, string why)>(12);
            bool trapped = !DebugNoIQ && FightSim.WallDistance(op.pos) < .6f;
            void Opt(ActionRequest r, bool lvl, float u, string why)
            {
                float reach = Reach(sim, r, lvl, me);
                if (r == ActionRequest.Grapple) reach = lvl ? 2.0f : 1.0f;
                if (dist > reach) u *= .05f;
                else if (dist < reach * .45f && r != ActionRequest.Grapple && (r == ActionRequest.Kick || r == ActionRequest.LowKick)) u *= .3f;
                u *= PlanBias(r, lvl); // Build 016
                if (trapped) u *= r == ActionRequest.Grapple ? (lvl ? 2.6f : 1.6f) : 1.2f; // Build 017: he is backed onto the fence: press him there
                if (u > .001f) options.Add((r, lvl, u, why));
            }
            float punch = 1f - st.kickBias * .5f;
            // Build 011: after the eye that is closing: the shots that land on its side (the jab and the lead hook on one side, the cross,
            // the uppercut and the rear leg's head kick on the other), and fewer to the side that still sees
            float opBlind = 0f; int badEye = 1;
            if (op.face != null) badEye = op.face.WorseEye(out opBlind);
            bool leadFinds = FightSim.ArrivesOn(me, op, me.LeadSide) == badEye;
            float hunt = 1f + 2.2f * opBlind, away = 1f / (1f + .7f * opBlind);
            float leadHunt = leadFinds ? hunt : away, rearHunt = leadFinds ? away : hunt;
            bool hunting = opBlind > .3f;
            Opt(ActionRequest.Jab, false, .55f * punch * (opHigh ? .6f : 1.1f) * leadHunt, hunting && leadFinds ? "jab at the closing eye" : "jab");
            Opt(ActionRequest.Cross, false, .40f * punch * rearHunt, hunting && !leadFinds ? "cross at the closing eye" : "cross");
            Opt(ActionRequest.Hook, false, .30f * punch * (dist < 1.0f ? 1.4f : .7f) * leadHunt, hunting && leadFinds ? "hook at the closing eye" : "hook");
            Opt(ActionRequest.Uppercut, false, .22f * punch * (dist < .9f ? 1.6f : .5f) * rearHunt, "uppercut");
            Opt(ActionRequest.Jab, true, .20f * st.bodyBias * (opHigh ? 2.2f : 1f), "body jab");
            Opt(ActionRequest.Hook, true, .30f * st.bodyBias * (opHigh ? 2.4f : 1f), "liver hook");
            Opt(ActionRequest.LowKick, false, .40f * st.kickBias * (op.legDamage > 30 ? 1.4f : 1f), "low kick");
            if (!DebugNoIQ && FightSim.Knows(me, "calf_kick")) // Build 016: the calf kick, more of them on a leg that is going
                Opt(ActionRequest.LowKick, true, .22f * st.kickBias * (op.legDamage > 30 ? 1.6f : 1f), "calf kick");
            Opt(ActionRequest.Kick, false, .45f * st.kickBias * (opHigh ? 1.6f : 1f), "body kick");
            Opt(ActionRequest.Kick, true, .18f * st.kickBias * (opLow ? 2.5f : 1f) * (me.stamina > 40 ? 1 : .2f) * rearHunt, hunting && !leadFinds ? "head kick at the closing eye" : "head kick");
            if (!sim.config.standAndBang) // Build 010: STAND & BANG has no clinch and no takedowns
            {
                Opt(ActionRequest.Grapple, false, .55f * st.grappleBias * (dist < 1.0f ? 1.5f : 0f) * (FightSim.WallDistance(op.pos) < .9f ? 2f : 1f), FightSim.WallDistance(op.pos) < .9f ? "ties him up on the fence" : "clinch"); // Build 017: a man backed onto the fence gets tied up there
                Opt(ActionRequest.Grapple, true, .60f * st.grappleBias * (opRecover ? 2.2f : 1f) * (dist > .95f && dist < 2.0f ? 1f : 0f) * (me.stamina > 30 ? 1 : 0), "shoot");
            }

            // anticipation: humans cannot react to a jab, they keep a guard up in range
            float threat = dist < 1.5f ? .35f * t.defense * (1.2f - agg * .5f) : 0f;
            float total = threat;
            foreach (var o in options) total += o.u;
            float wait = Mathf.Max(.5f, 2.2f - agg * 1.4f); // most decisions are footwork and feints, not strikes
            if (dist > 2.3f) wait += .6f;
            float roll = Rand * (total + wait);
            if (roll >= total || options.Count == 0)
            {
                // Between exchanges a trained fighter keeps the hands up when in range (mostly high, sometimes the body guard).
                if (dist < 1.7f && Rand < .35f + t.defense * .8f) { blockTimer = .55f + Rand * .7f; blockLevel = Rand < .2f + st.bodyBias * .3f; LastIntent = "guard, reposition"; }
                else LastIntent = "reposition";
                return;
            }
            if (roll < threat) { blockTimer = .45f + Rand * .5f; blockLevel = st.bodyBias > .3f && Rand < .3f; LastIntent = "guard up"; return; }
            roll -= threat;

            foreach (var o in options)
            {
                roll -= o.u;
                if (roll > 0) continue;
                // feint: show the jab, cancel, then attack the reaction
                if (o.r == ActionRequest.Jab && !o.lvl && Rand < t.feint + st.feintBias * .3f)
                {
                    cmd.jab = true; LastIntent = "feint";
                    plan.Clear(); feintPending = true;
                    return;
                }
                // Build 019: a kicker sets up the question mark kick: he shows the jab, and the kick that follows turns over the top
                if (o.r == ActionRequest.Kick && !o.lvl && !DebugNoTeep && FightSim.Knows(me, "question_mark_kick") && dist > .9f && dist < 1.8f && Rand < (t.feint * 2f + .10f) * st.kickBias)
                {
                    cmd.jab = true; LastIntent = "feint for the question mark kick";
                    plan.Clear(); feintPending = true; questionForced = true;
                    return;
                }
                // Build 010: a shot is told by a dip of the level first (the knee's moment)
                if (o.r == ActionRequest.Grapple && o.lvl && !Off(NewMoves.Tell)) { tellTimer = t.tell * (.8f + Rand * .4f); LastIntent = "dips"; plan.Clear(); decisionTimer += 1.1f; return; }
                Press(ref cmd, o.r, o.lvl);
                LastIntent = o.why;
                plan.Clear();
                // Build 007: load up a power shot now and then. In the open the load is quick (power just past the threshold),
                // because a sharp opponent jabs a cocked windup; on a man who can't answer (rocked, recovering from a miss, or
                // shelled up behind his guard) it is held for a full, guard-smashing shot.
                bool punchReq = o.r == ActionRequest.Cross || o.r == ActionRequest.Hook || o.r == ActionRequest.Uppercut || o.r == ActionRequest.Jab;
                bool safe = op.daze > 45f || opRecover || op.blockHeld;
                float loadChance = (safe ? .28f : .06f) + st.aggression * .04f;
                if (punchReq && me.stamina > 35f && Rand < loadChance)
                {
                    holdReq = o.r; holdTimer = 1.2f; holdInstance = me.moveInstance + 1;
                    holdCharge = FightSim.PowerThreshold + (safe ? .18f + Rand * .30f : .02f + Rand * .04f);
                    Hold(ref cmd, holdReq);
                    LastIntent = "power " + o.why;
                    decisionTimer += .4f;
                    return; // a loaded shot is a single, not the start of a combo
                }
                decisionTimer += 1.1f + Rand * 1.3f; // reset between exchanges (pace ~30–40 strikes/min, not a flurry machine)
                guardAfterExchange = true;
                if (o.r != ActionRequest.Grapple && Rand < t.combo)
                {
                    var m = sim.ResolveMove(o.r, o.lvl);
                    int extra = Rand < t.combo * .6f ? 2 : 1;
                    var cur = m;
                    for (int k = 0; k < extra && cur != null && cur.chainsTo.Length > 0; k++)
                    {
                        string next = cur.chainsTo[rng.Next(cur.chainsTo.Length)];
                        // Build 011: hunting a closing eye, a follow-up that lands on the other side gets a second look
                        if (hunting && cur.chainsTo.Length > 1)
                        {
                            var nm = sim.data.Move(next);
                            if (nm != null && nm.Level == StrikeLevel.Head && FightSim.ArrivesOn(me, op, FightSim.LimbX(me, nm)) != badEye)
                                next = cur.chainsTo[rng.Next(cur.chainsTo.Length)];
                        }
                        var (req, lvl) = RequestFor(next);
                        if (req == ActionRequest.None) break;
                        plan.Add((req, lvl));
                        cur = sim.data.Move(next);
                    }
                }
                return;
            }
        }

        bool feintPending, guardAfterExchange;

        /// <summary>Tests: Build 010's CPU moves, each of which can be left out to measure what it does to how fights end.</summary>
        /// <summary>Build 013: a career fighter rushes in only for a leap he has learned, and throws the one he knows.</summary>
        static bool KnowsLeap(FighterState me) => FightSim.Knows(me, "flying_knee") || FightSim.Knows(me, "superman_punch");
        static ActionRequest Leap(FighterState me, ActionRequest want) =>
            want == ActionRequest.Kick ? (FightSim.Knows(me, "flying_knee") ? ActionRequest.Kick : ActionRequest.Cross)
                                       : (FightSim.Knows(me, "superman_punch") ? ActionRequest.Cross : ActionRequest.Kick);

        [System.Flags] public enum NewMoves { None = 0, Rush = 1, ShotKnee = 2, Spin = 4, Signature = 8, Clinch = 16, Tell = 32, All = 63 }
        public static NewMoves DebugMovesOff;
        /// <summary>Tests: a CPU without Build 010's moves (no rush, no own combo, no spin, no knee into the shot, no dip, no clinch
        /// uppercut or head knee), to measure what they do to how fights end.</summary>
        public static bool DebugNoNewMoves { get => DebugMovesOff == NewMoves.All; set => DebugMovesOff = value ? NewMoves.All : NewMoves.None; }
        static bool Off(NewMoves m) => (DebugMovesOff & m) != 0;

        /// <summary>Build 010: a letter of a signature combo (FightSim.Signature) as the button that throws it.</summary>
        static (ActionRequest r, bool lvl) SigReq(char c) => c switch
        {
            '1' => (ActionRequest.Jab, false), '2' => (ActionRequest.Cross, false), '3' => (ActionRequest.Hook, false), '6' => (ActionRequest.Uppercut, false),
            'B' => (ActionRequest.Hook, true), 'b' => (ActionRequest.Cross, true), 'L' => (ActionRequest.LowKick, false), 'K' => (ActionRequest.Kick, false),
            'H' => (ActionRequest.Kick, true), _ => (ActionRequest.None, false)
        };

        public void PostTick(FightSim sim)
        {
            // Cancel a feint jab a few frames in (block edge during early startup).
            var me = sim.f[self];
            if (feintPending && me.mode == FighterMode.Attack && me.moveTime > .012f) { feintPending = false; feintCancel = true; questionPending = questionForced || rng.NextDouble() < .15f + .6f * me.style.kickBias; questionForced = false; } // Build 019
            else if (feintPending && me.mode != FighterMode.Attack) feintPending = false;
        }

        bool feintCancel;

        public FighterCommand Finalize(FighterCommand c)
        {
            if (feintCancel) { c.block = true; feintCancel = false; }
            return c;
        }

        static (ActionRequest, bool) RequestFor(string id)
        {
            switch (id)
            {
                case "jab": return (ActionRequest.Jab, false);
                case "cross": return (ActionRequest.Cross, false);
                case "hook": return (ActionRequest.Hook, false);
                case "uppercut": return (ActionRequest.Uppercut, false);
                case "body_jab": return (ActionRequest.Jab, true);
                case "body_cross": return (ActionRequest.Cross, true);
                case "body_hook": return (ActionRequest.Hook, true);
                case "rear_body_hook": return (ActionRequest.Uppercut, true);
                case "low_kick": return (ActionRequest.LowKick, false);
                case "calf_kick": return (ActionRequest.LowKick, true); // Build 016
                case "body_kick": return (ActionRequest.Kick, false);
                case "head_kick": return (ActionRequest.Kick, true);
            }
            return (ActionRequest.None, false);
        }

        Vector2 Footwork(FightSim sim, FighterState me, FighterState op, float dist)
        {
            float want = me.style.preferredRange + (me.stamina < (DebugNoIQ ? 30f : 35f) ? .7f : 0f) - (op.hp < 35 ? .15f : 0f) + PlanRange; // Build 016
            if (drill == TrainingDrill.Defense) want = 1.25f;
            float fwd = Mathf.Clamp((dist - want) * 2.2f, -1f, 1f);
            if (Mathf.Abs(dist - want) < .12f) fwd = 0;
            // Build 007: fighters circle each other (long arcs that swap sides, not a shuffle on the spot)
            if (strafeTimer <= 0)
            {
                strafeTimer = 1.0f + Rand * 2.0f; strafeDir = Rand < .5f ? -1 : 1;
                strafeSpeed = Rand < .25f + .2f * me.style.footSpeed ? .95f : .6f;
            }
            float lat = strafeDir * strafeSpeed;

            // Cage cutting: when the opponent is near the fence, step to the side that blocks their escape lane.
            if (FightSim.WallDistance(op.pos) < 1.1f)
            {
                Vector3 toOp = CombatGeometry.Flat(op.pos - me.pos).normalized;
                Vector3 right = CombatGeometry.RightOf(toOp);
                Vector3 centre = -CombatGeometry.Flat(op.pos).normalized;
                lat = Vector3.Dot(right, centre) > 0 ? .8f : -.8f;
                fwd = Mathf.Max(fwd, .35f);
            }
            // If I am the one on the fence, circle out instead of backing into it.
            if (FightSim.WallDistance(me.pos) < .7f)
            {
                Vector3 toOp = CombatGeometry.Flat(op.pos - me.pos).normalized;
                Vector3 right = CombatGeometry.RightOf(toOp);
                Vector3 centre = -CombatGeometry.Flat(me.pos).normalized;
                lat = Vector3.Dot(right, centre) > 0 ? 1f : -1f;
                fwd = Mathf.Max(fwd, 0f);
            }
            if (me.mode == FighterMode.Neutral && blockTimer > 0) lat *= .5f;
            return new Vector2(lat, fwd);
        }

        FighterCommand Pads(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            float dist = CombatGeometry.Flat(op.pos - me.pos).magnitude;
            cmd.move = new Vector2(Mathf.Sin(sim.time * .6f) * .35f, Mathf.Clamp((dist - 1.2f) * 1.5f, -.6f, .6f));
            LastIntent = "holding pads";
            return cmd;
        }

        void DrillAttack(FightSim sim, FighterState me, FighterState op, float dist, ref FighterCommand cmd)
        {
            if (drillTimer > 0 || me.mode != FighterMode.Neutral || dist > 1.6f) return;
            drillTimer = 1.4f + Rand * 1.0f;
            float r = Rand;
            // Build 016: the FIRST NIGHT partner throws what the step is about
            switch (tutor)
            {
                case Tutor.Punches: r = Rand * .60f; break;
                case Tutor.Straights: r = Rand * .45f; break;
                case Tutor.LowKick: r = .62f; break;
                case Tutor.Takedown: r = .95f; drillTimer += 1.2f; break;
            }
            if (r < .25f) { cmd.jab = true; LastIntent = "drill: jab — slip or block"; }
            else if (r < .45f) { cmd.cross = true; LastIntent = "drill: cross — slip or block"; }
            else if (r < .60f) { cmd.hook = true; LastIntent = "drill: hook — high guard"; }
            else if (r < .75f) { cmd.lowKick = true; LastIntent = "drill: low kick — check it"; }
            else if (r < .88f) { cmd.kick = true; LastIntent = "drill: body kick — low guard"; }
            else { cmd.grapple = true; cmd.level = true; LastIntent = "drill: takedown — sprawl"; }
        }

        float whizzerSeen = -1f; bool whizzerGo, wallBack;

        /// <summary>Build 017: which way to slip (as seen by me, -1 left / 1 right) to pivot along the fence toward the middle of the cage.</summary>
        static int TowardOpenSide(FighterState me)
        {
            Vector3 centre = -CombatGeometry.Flat(me.pos);
            return Vector3.Dot(me.Right, centre) >= 0f ? 1 : -1;
        }

        FighterCommand Clinch(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            bool dom = me.role == GrappleRole.Dominant;
            var cl = sim.clinch;
            bool pinned = FightSim.Pinned(cl) && !Off(NewMoves.Clinch); // Build 017: the fence
            if (dom)
            {
                if (pinned && cl.shotTime < 0f) cmd.move = new Vector2(0f, Rand < .35f + me.style.grappleBias * .3f ? .9f : 0f); // lean on him
                if (decisionTimer <= 0 && me.move == null)
                {
                    decisionTimer = t.decision * (.9f + Rand * .6f);
                    float r = Rand;
                    float trip = Rolling ? .55f : .12f + me.style.grappleBias * .35f; // Build 012: a roll has no strikes, in the clinch either
                    float cage = pinned && me.grappleCooldown <= 0f && me.stamina >= 14f ? .14f + me.style.grappleBias * .3f : 0f; // only when the shot can go
                    if (pinned && r < cage) { cmd.grapple = true; cmd.level = true; LastIntent = "double leg on the fence"; }
                    else if (pinned && r < cage + .14f && !Rolling) { cmd.lowKick = true; LastIntent = "knee to the thigh"; }
                    else if (r < trip) { cmd.grapple = true; LastIntent = "clinch trip"; }
                    else if (Rolling) LastIntent = "rolling: works the clinch";
                    else if (Off(NewMoves.Clinch)) // Build 009's clinch, for the tests
                    {
                        if (r < trip + .45f) { cmd.kick = true; LastIntent = "knee"; }
                        else if (r < trip + .70f) { cmd.hook = true; LastIntent = "elbow"; }
                        else cmd.jab = true;
                    }
                    else if (r < trip + .42f)
                    {
                        // Build 010: the knee to the head when he can pull it down (more often on a hurt man)
                        cmd.kick = true; cmd.level = Rand < (op.daze > 30f ? .45f : .22f);
                        LastIntent = cmd.level ? "knee to the head" : "knee";
                    }
                    else if (r < trip + .60f) { cmd.hook = true; LastIntent = "elbow"; }
                    else if (r < trip + .78f) { cmd.uppercut = true; LastIntent = "clinch uppercut"; }
                    else cmd.jab = true;
                }
                cmd.block = op.move != null && Rand < t.defense;
            }
            else
            {
                if (tapTimer <= 0) { tapTimer = 1f / t.breakRate; tapState = !tapState; }
                cmd.block = tapState;
                cmd.move = new Vector2(0, -.8f);
                // Build 017: a double leg coming: the whizzer, once he reads it (the button must go down inside the window)
                if (cl != null && cl.shotTime >= 0f)
                {
                    if (whizzerSeen != cl.shotTime) { whizzerSeen = cl.shotTime; whizzerGo = Rand < t.defense * 1.1f; }
                    cmd.block = whizzerGo && cl.timer - cl.shotTime > Mathf.Min(t.reaction * .7f, FightSim.WhizzerWindow - .05f);
                    LastIntent = whizzerGo ? "whizzer" : "caught in the shot";
                    return cmd;
                }
                // on the fence he breaks sideways along it, toward the open side
                if (pinned)
                {
                    Vector3 axis = CombatGeometry.Flat(me.pos - op.pos).normalized, centre = -CombatGeometry.Flat(me.pos).normalized;
                    cmd.move = new Vector2(Vector3.Dot(CombatGeometry.RightOf(-axis), centre) > 0f ? .9f : -.9f, -.2f);
                }
                // his arms are on a strike: pummel inside
                if (pinned && op.move != null && op.moveTime < op.Startup && me.grappleCooldown <= 0f && Rand < .08f + t.defense * .12f) { cmd.grapple = true; LastIntent = "pummels inside"; return cmd; }
                if (decisionTimer <= 0)
                {
                    decisionTimer = t.decision * 1.4f;
                    float r = Rand;
                    // Build 008: the head comes down for a trip that failed: the neck is there (hardly ever when it is not)
                    float neck = (sim.NeckWindow(self) > 0f ? .45f : .05f) * me.style.subBias;
                    if (Rand < neck && sim.SubFor(me, false) == SubHold.Guillotine) { cmd.kick = true; LastIntent = "guillotine"; return cmd; }
                    if (r < (Rolling ? .45f : pinned ? .34f : .24f)) { cmd.grapple = true; LastIntent = "pummel"; }
                    else if (Rolling) LastIntent = "rolling: works the clinch"; // Build 012: no punches in a roll
                    else if (r < .45f) { cmd.jab = true; LastIntent = "short punch"; }
                    else if (r < .53f && !Off(NewMoves.Clinch)) { cmd.uppercut = true; LastIntent = "clinch uppercut"; } // Build 010
                }
            }
            return cmd;
        }

        // Build 007 ground game: strikes come in bursts that alternate hands, then the top fighter postures up and resets.
        int gnpBurst, coverInstance = -1;
        float gnpGap;
        bool gnpRight, covering;

        // Build 008: holds
        /// <summary>The jiu-jitsu roll of the career camp: no strikes, he shoots for the takedown and works on the mat. (And the end of a submission class.)</summary>
        bool Rolling => drill == TrainingDrill.Grappling || drill == TrainingDrill.Submissions;

        /// <summary>Build 009: the partner in the submission class. He walks up and lets things happen; for the holds off the back he shoots, for the guillotine
        /// he ties the player up. On the mat and in a hold he does nothing.</summary>
        FighterCommand Teach(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            LastIntent = "goes along";
            if (me.mode != FighterMode.Neutral) return cmd;
            float dist = CombatGeometry.Flat(op.pos - me.pos).magnitude;
            bool ties = sim.lesson.Hold == SubHold.Guillotine;
            cmd.move = new Vector2(0f, dist > (ties ? .85f : 1.3f) ? .9f : 0f);
            if (sim.lesson.FromTop || sim.lesson.wait > 0f || sim.lesson.said < 1.3f || decisionTimer > 0f || op.mode == FighterMode.GetUp || dist > (ties ? 1.02f : 1.7f)) return cmd;
            decisionTimer = 1.5f;
            cmd.grapple = true; cmd.level = !ties;
            LastIntent = ties ? "ties up" : "shoots";
            return cmd;
        }

        FighterCommand Roll(FighterState me, FighterState op, FighterCommand cmd)
        {
            float dist = CombatGeometry.Flat(op.pos - me.pos).magnitude;
            cmd.move = new Vector2(0f, dist > 1.15f ? .9f : 0f);
            LastIntent = "rolling: looks for the takedown";
            if (me.mode == FighterMode.Neutral && dist < 1.7f && decisionTimer <= 0f)
            {
                decisionTimer = 1.2f + Rand * 1.2f;
                cmd.grapple = true; cmd.level = Rand < .75f; // mostly the shot, sometimes the clinch
                LastIntent = cmd.level ? "shoots" : "ties up";
            }
            return cmd;
        }

        float backSeen = -1f, backAt, neckAt = -1f, aim;
        bool backGo, aimSet;
        // Build 012: the wall-walk he saw start, the drag-down window, the up-kick and when he gets up off his back
        float wallSeen = -1f, wallAt, dragAt = -1f, onBackStand = -1f;
        bool wallGo, dragGo, kickArmed;

        /// <summary>Build 012: the other one is getting up out of the guard right in front of him: grab a leg and drag him back down (once,
        /// after his reaction time, if he is the kind who would).</summary>
        bool Drag(FightSim sim, FighterState me)
        {
            if (!sim.CanDrag(me)) { dragAt = -1f; return false; }
            if (dragAt < 0f) { dragAt = sim.time + t.reaction * (.5f + Rand * .4f); dragGo = Rand < .25f + me.style.grappleBias * .6f + me.style.ground * .1f; }
            return dragGo && sim.time >= dragAt;
        }

        /// <summary>Build 012: on his back, the other one standing: an up-kick at one who dives in or walks into range, else he gets up.</summary>
        FighterCommand OnBack(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            LastIntent = "on his back, feet up";
            if (me.modeTime <= FightSim.Dt * 1.5f || onBackStand < 0f) { onBackStand = .8f + Rand * 1.4f; kickArmed = true; }
            if (me.move != null) return cmd;
            var seen = Perceived(t.guardReaction);
            float dist = CombatGeometry.Flat(seen.pos - me.pos).magnitude;
            bool diving = seen.mode == FighterMode.Shoot;
            bool inRange = dist < FightSim.UpKickReach + (diving ? .45f : .05f);
            if (!inRange) kickArmed = true;
            else if (kickArmed)
            {
                kickArmed = false;
                if (FightSim.Knows(me, "up_kick") && Rand < (diving ? .55f : .35f) + t.defense * .35f) { cmd.kick = true; LastIntent = diving ? "up-kick as he dives" : "up-kick"; return cmd; }
            }
            if (me.modeTime > onBackStand && (dist > 1.5f || me.modeTime > onBackStand + 1f)) { cmd.slip = true; onBackStand = -1f; LastIntent = "stands up"; }
            return cmd;
        }

        /// <summary>A head that came in low and was stopped (a sprawl, a defended shot): sometimes he wraps it, once he has seen it.</summary>
        bool Guillotine(FightSim sim, FighterState me, ref FighterCommand cmd)
        {
            if (sim.NeckWindow(self) <= 0f) { neckAt = -1f; return false; }
            if (neckAt < 0f) neckAt = Rand < .25f * me.style.subBias * 2f ? sim.time + t.reaction * (.7f + Rand * .5f) : float.MaxValue;
            if (sim.time < neckAt || sim.SubFor(me, false) != SubHold.Guillotine) return false;
            neckAt = float.MaxValue;
            // Build 016: a grappler threads the arm under his for the D'Arce now and then
            bool darce = !DebugNoIQ && Rand < .3f + .3f * me.style.grappleBias && sim.SubFor(me, true) == SubHold.Darce;
            cmd.kick = true; cmd.level = darce; LastIntent = darce ? "d'arce" : "guillotine";
            return true;
        }

        /// <summary>The grip battle: the CPU picks a spot on the gauge and taps when the needle gets there. How often the spot is in the
        /// gold goes with the difficulty, the width of the gold (skill, position) and how tired he is.</summary>
        FighterCommand Battle(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            var hs = sim.hold;
            if (hs == null || hs.tapAt >= 0f) return cmd;
            var gg = hs.gauge[self];
            bool att = hs.attacker == self;
            LastIntent = (att ? "cranks the " : "fights the ") + FightSim.HoldName(hs.Named).ToLowerInvariant();
            if (gg.lockout > 0f) { aimSet = false; return cmd; }
            if (!aimSet)
            {
                aimSet = true;
                float acc = Mathf.Clamp(t.tapAccuracy + (gg.width - .17f) * 1.6f, .2f, .95f) * Mathf.Lerp(.8f, 1f, me.stamina / 100f);
                aim = Rand < acc ? gg.gold + (Rand - .5f) * gg.width * .8f
                                 : gg.gold + (Rand < .5f ? -1f : 1f) * (gg.width * .5f + .02f + Rand * .12f);
                aim = Mathf.Clamp(aim, .01f, .99f);
            }
            float next = gg.needle + gg.dir * gg.speed * FightSim.Dt;
            if ((gg.needle - aim) * (next - aim) <= 0f) { cmd.jab = true; aimSet = false; }
            return cmd;
        }

        FighterCommand Ground(FightSim sim, FighterState me, FighterState op, FighterCommand cmd)
        {
            bool top = me.role == GrappleRole.Top;
            var g = sim.ground;
            gnpGap -= FightSim.Dt;
            if (top)
            {
                // Build 012: he is walking up the fence: drag him back off it (once he sees it, if he wants to)
                if (g != null && g.position == GroundPosition.WallWalk)
                {
                    if (wallSeen != g.posTime) { wallSeen = g.posTime; wallAt = sim.time + t.reaction * (.8f + Rand * .8f); wallGo = Rand < .3f + me.style.grappleBias * .5f;
                        // Build 017: or wait until he is halfway up and take his back
                        wallBack = !Off(NewMoves.Clinch) && Rand < .3f + me.style.grappleBias * .3f; if (wallBack) { wallGo = true; wallAt = sim.time + FightSim.WallWalkSeconds * .5f; } }
                    if (wallGo && sim.time >= wallAt && me.grappleCooldown <= 0f)
                    {
                        cmd.grapple = true; wallGo = false;
                        // Build 017: halfway up the fence, his back is there
                        cmd.level = wallBack && g.timer - g.posTime > FightSim.WallWalkSeconds * .4f;
                        LastIntent = cmd.level ? "takes his back on the fence" : "drags him off the fence";
                    }
                    else LastIntent = "holds on as he walks up";
                    return cmd;
                }
                // Build 008: he turned away to get out from under the mount: take the back (once he sees it)
                if (g != null && g.turnAway >= 0f && g.position == GroundPosition.Mount && me.move == null)
                {
                    if (backSeen != g.turnAway) { backSeen = g.turnAway; backAt = sim.time + t.reaction * (.8f + Rand * .6f); backGo = Rand < .5f + me.style.grappleBias * .3f + me.style.subBias * .2f; }
                    if (backGo && sim.time >= backAt) { cmd.grapple = true; LastIntent = "takes the back"; return cmd; }
                }
                if (me.move == null && gnpBurst > 0 && gnpGap <= 0)
                {
                    gnpBurst--; gnpGap = .10f + Rand * .16f;
                    gnpRight = !gnpRight;
                    if (g != null && g.position == GroundPosition.SideControl && Rand < .3f) { cmd.lowKick = true; LastIntent = "knee to the body"; } // Build 012
                    else if (Rand < .28f) { if (gnpRight) cmd.uppercut = true; else cmd.hook = true; LastIntent = "ground elbow"; }
                    else
                    {
                        if (gnpRight) cmd.cross = true; else cmd.jab = true;
                        cmd.level = op.blockHeld && Rand < .55f; // the shell covers the head: go to the body
                        LastIntent = cmd.level ? "ground body shot" : "ground punch";
                    }
                }
                else if (me.move == null && gnpBurst == 0 && decisionTimer <= 0)
                {
                    // posture up between bursts: a burst is 1-3 shots, then he resets his base and looks for the next opening
                    // (Build 007's first cut threw 2-4 shots every half second: 110-200 ground strikes a fight, three times
                    // Build 006, and nearly every CPU fight ended inside the distance)
                    decisionTimer = t.decision * (1.8f + Rand * 1.4f);
                    // Build 008: the armbar from the mount (an arm comes up to cover a hurt man), the choke from the back. Build 012: the americana
                    // from side control (with LEVEL the arm-triangle), the arm-triangle from half guard
                    var pos = g != null ? g.position : GroundPosition.Guard;
                    bool levelSub = (pos == GroundPosition.SideControl || pos == GroundPosition.HalfGuard && !DebugNoIQ) && Rand < .35f; // Build 016: the Brabo from half guard
                    var hold = sim.SubFor(me, levelSub);
                    float sub = hold == SubHold.Armbar ? .10f * me.style.subBias * (op.daze > 40f || op.blockHeld ? 1.6f : 1f)
                              : hold == SubHold.RearNaked ? .35f * (me.style.subBias + .3f)
                              : hold == SubHold.ArmTriangle || hold == SubHold.Brabo ? .16f * (me.style.subBias + .1f) * (op.daze > 40f ? 1.5f : 1f)
                              : hold == SubHold.Americana ? .24f * (me.style.subBias + .15f) : 0f;
                    if (Rand < sub) { cmd.kick = true; cmd.level = levelSub; LastIntent = FightSim.HoldName(hold).ToLowerInvariant(); return cmd; }
                    // PASS one step at a time; a striker who would rather not be down there stands up out of the guard now and then
                    float pass = (pos == GroundPosition.Guard ? .20f : pos == GroundPosition.HalfGuard ? .24f : pos == GroundPosition.SideControl ? .16f : 0f) * me.style.ground;
                    float standUp = pos == GroundPosition.Guard || pos == GroundPosition.HalfGuard ? .06f * (1f - me.style.grappleBias) : 0f;
                    float r = Rand;
                    if (r < pass) { cmd.grapple = true; LastIntent = "pass"; }
                    else if (!Rolling && r < pass + standUp) { cmd.slip = true; LastIntent = "stands up out of it"; }
                    else if (!Rolling) gnpBurst = 1 + (Rand < t.combo ? 2 : Rand < .5f ? 1 : 0); // no strikes in a roll
                }
            }
            else
            {
                // cover once per strike it sees coming (not a coin flip every tick), and hold the shell until it lands
                var seen = Perceived(t.guardReaction);
                if (seen.move != null && seen.moveInstance != coverInstance)
                {
                    coverInstance = seen.moveInstance;
                    covering = Rand < .2f + t.defense;
                }
                if (op.move == null && seen.move == null) covering = false;
                cmd.block = covering;
                if (g != null && g.position == GroundPosition.WallWalk) { LastIntent = "walks up the fence"; return cmd; } // Build 012
                // keep working to escape: an attempt that comes due while covered waits for the shell to open
                if (tapTimer <= 0 && !covering) { tapTimer = 1f / t.escapeRate; cmd.slip = true; }
                cmd.move = new Vector2(0, -1);
                if (decisionTimer <= 0)
                {
                    decisionTimer = t.decision * 2f;
                    float r = Rand;
                    // Build 008: off the back in the guard: the triangle, or the kimura on an arm that posts (Build 012: from half guard the kimura)
                    var pos = g != null ? g.position : GroundPosition.Guard;
                    bool kimura = pos == GroundPosition.HalfGuard || Rand < .4f;
                    if (!covering && Rand < .12f * me.style.subBias && sim.SubFor(me, kimura) != SubHold.None)
                    {
                        cmd.kick = true; cmd.level = kimura; LastIntent = kimura ? "kimura" : "triangle"; return cmd;
                    }
                    if (r < .25f)
                    {
                        cmd.grapple = true;
                        LastIntent = pos == GroundPosition.Back ? "turns in" : pos == GroundPosition.SideControl ? "frames and shrimps" : pos == GroundPosition.Mount ? "bridges" : "sweep";
                    }
                    else if ((pos == GroundPosition.Guard || pos == GroundPosition.HalfGuard) && !covering && r < .45f && !Rolling)
                    {
                        if (Rand < .5f) cmd.hook = true; else cmd.jab = true;
                        LastIntent = "strikes off the back";
                    }
                }
            }
            return cmd;
        }
    }
}
