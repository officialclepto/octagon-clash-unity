using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 016: fight IQ. The CPU keeps a book on the man in front of it and fights to a plan.
    /// - Habits: the strike he opens with, how often he shoots, how often he kicks the leg. A habit it has seen enough of is read
    ///   earlier than its reaction time allows (it is waiting for it): the favourite opener gets slipped and countered, a wrestler
    ///   gets sprawled on sooner, the leg kicker gets checked. Mixing it up beats it.
    /// - A plan for each round, from how the fight is going: PRESSURE a tired or hurt man, CHOP THE LEG that is going, BODY WORK on
    ///   a body that is hurt, TAKE HIM DOWN when the stand-up is going badly for a grappler, COUNTER when it is the one hurt.
    /// - Under 35% stamina it backs out of range to breathe instead of trading.
    /// The corner tells the player what changed (<see cref="CornerTip"/>).
    /// </summary>
    public sealed partial class CpuBrain
    {
        /// <summary>Tests: no fight IQ (Build 015's CPU).</summary>
        public static bool DebugNoIQ;

        public enum GamePlan { Balanced, Pressure, ChopLeg, BodyWork, TakeDown, Counter }
        public GamePlan Plan { get; private set; } = GamePlan.Balanced;
        public static string PlanName(GamePlan p) => p switch
        {
            GamePlan.Pressure => "PRESSURE", GamePlan.ChopLeg => "CHOP THE LEG", GamePlan.BodyWork => "BODY WORK",
            GamePlan.TakeDown => "TAKE HIM DOWN", GamePlan.Counter => "COUNTER", _ => "BALANCED",
        };

        // the book on him (counts that fade as new ones come in, so a habit dropped is forgotten)
        readonly Dictionary<string, float> openers = new Dictionary<string, float>();
        float openerTotal, shootHabit, lowKickHabit;
        int lastSeenInstance = -1; FighterMode lastOpMode = FighterMode.Neutral; float sinceExchange = 9f;
        int planRound = -1;
        float roundLandedMe, roundLandedOp; int roundStartLandedMe, roundStartLandedOp;
        /// <summary>Tests and the corner: times a habit was read.</summary>
        public int Reads { get; private set; }

        /// <summary>How much a habit can be read at this difficulty (0 easy .. bigger on hard).</summary>
        float ReadSkill => DebugNoIQ ? 0f : Mathf.Lerp(.10f, .42f, Mathf.InverseLerp(.22f, .68f, t.defense));

        /// <summary>The strike he opens with most, and its share of his openers (null until there are enough of them).</summary>
        public string FavouriteOpener(out float share)
        {
            share = 0f; string best = null; float n = 0f;
            foreach (var kv in openers) if (kv.Value > n) { n = kv.Value; best = kv.Key; }
            if (openerTotal < 4f || best == null) return null;
            share = n / openerTotal;
            return best;
        }
        public float ShootHabit => shootHabit;
        public float LowKickHabit => lowKickHabit;

        /// <summary>Every tick: what he just did goes in the book.</summary>
        void Learn(FightSim sim, FighterState me, FighterState op)
        {
            if (DebugNoIQ) return;
            sinceExchange += FightSim.Dt;
            if (op.mode == FighterMode.Attack && op.move != null && op.moveInstance != lastSeenInstance)
            {
                lastSeenInstance = op.moveInstance;
                bool opener = sinceExchange > .8f; // the first strike after a pause, not a follow-up
                if (opener)
                {
                    foreach (var k in new List<string>(openers.Keys)) openers[k] *= .9f;
                    openerTotal = openerTotal * .9f + 1f;
                    openers.TryGetValue(op.move.id, out float c); openers[op.move.id] = c + 1f;
                }
                if (op.move.Level == StrikeLevel.Leg) lowKickHabit = lowKickHabit * .85f + .15f;
                else lowKickHabit *= .97f;
                sinceExchange = 0f;
            }
            if (op.mode == FighterMode.Shoot && lastOpMode != FighterMode.Shoot) shootHabit = shootHabit * .8f + .2f;
            lastOpMode = op.mode;
            int next = sim.phase == FightPhase.RoundBreak ? sim.round + 1 : sim.round; // between rounds his corner plans the next one
            if (next != planRound) NewRoundPlan(sim, me, op, next);
        }

        /// <summary>A habit he has shown, seen early: true when this strike is the favourite opener (and he is waiting for it).</summary>
        bool Expects(Seen early)
        {
            if (DebugNoIQ || early.move == null || early.mode != FighterMode.Attack || sinceExchange < .8f && early.moveInstance != lastSeenInstance) return false;
            string fav = FavouriteOpener(out float share);
            return fav != null && share >= .40f && early.move.id == fav;
        }

        /// <summary>The habit read: called with the opponent seen sooner than the CPU could react. A read is slipped or checked and answered.</summary>
        void ReadHabit(FighterState me, ref FighterCommand cmd)
        {
            if (DebugNoIQ || me.mode != FighterMode.Neutral) return;
            var early = Perceived(Mathf.Max(FightSim.Dt, t.guardReaction * .45f));
            if (early.moveInstance == reactedInstance || early.move == null || early.moveTime >= early.startup) return;
            if (!Expects(early)) return;
            reactedInstance = early.moveInstance;
            if (Rand >= ReadSkill * 1.6f) return;
            Reads++;
            var m = early.move;
            if (m.Level == StrikeLevel.Leg) { cmd.block = true; cmd.lowKick = true; LastIntent = "reads the low kick: check"; return; }
            if (m.Path == StrikePath.Straight && slipCooldown <= 0f)
            {
                cmd.slip = true; cmd.slipSide = Rand < .5f ? -1 : 1; slipCooldown = .8f;
                plan.Clear(); plan.Add((Rand < .5f ? ActionRequest.Cross : ActionRequest.Hook, false));
                LastIntent = "reads the " + m.name.ToLowerInvariant() + ": slip and counter";
                return;
            }
            blockTimer = .35f; blockLevel = m.Level == StrikeLevel.Body; plan.Clear(); plan.Add((ActionRequest.Cross, false));
            LastIntent = "reads the " + m.name.ToLowerInvariant() + ": block and answer";
        }

        /// <summary>The sprawl is ready sooner against a man who keeps shooting.</summary>
        float SprawlRead => DebugNoIQ ? 1f : 1f + shootHabit * ReadSkill * 2.2f;
        /// <summary>The check is ready sooner against a man who keeps kicking the leg.</summary>
        float CheckRead => DebugNoIQ ? 0f : lowKickHabit * ReadSkill;

        void NewRoundPlan(FightSim sim, FighterState me, FighterState op, int round)
        {
            planRound = round;
            roundLandedMe = me.stats.landed - roundStartLandedMe; roundLandedOp = op.stats.landed - roundStartLandedOp;
            roundStartLandedMe = me.stats.landed; roundStartLandedOp = op.stats.landed;
            if (round <= 1 || sim.config.training) { Plan = GamePlan.Balanced; return; }
            var st = me.style;
            bool losingFeet = roundLandedOp > roundLandedMe * 1.25f + 3f;
            if (me.hp < 45f || me.daze > 45f) Plan = GamePlan.Counter;
            else if (op.stamina < 45f || op.hp < 45f) Plan = GamePlan.Pressure;
            else if (op.legDamage > 35f && st.kickBias > .2f) Plan = GamePlan.ChopLeg;
            else if (losingFeet && st.grappleBias > .3f && !sim.config.standAndBang) Plan = GamePlan.TakeDown;
            else if (op.bodyDamage > 25f && st.bodyBias > .2f) Plan = GamePlan.BodyWork;
            else Plan = GamePlan.Balanced;
        }

        /// <summary>How much more (or less) a strike is wanted for the plan.</summary>
        float PlanBias(ActionRequest r, bool lvl)
        {
            if (DebugNoIQ) return 1f;
            switch (Plan)
            {
                case GamePlan.ChopLeg: return r == ActionRequest.LowKick ? 2.2f : 1f;
                case GamePlan.BodyWork: return lvl && (r == ActionRequest.Jab || r == ActionRequest.Hook) || r == ActionRequest.Kick && !lvl ? 1.8f : 1f;
                case GamePlan.TakeDown: return r == ActionRequest.Grapple ? 1.9f : 1f;
                case GamePlan.Pressure: return r == ActionRequest.Hook || r == ActionRequest.Uppercut ? 1.3f : 1f;
                default: return 1f;
            }
        }
        float PlanAggression => DebugNoIQ ? 1f : Plan == GamePlan.Pressure ? 1.3f : Plan == GamePlan.Counter ? .75f : 1f;
        float PlanRange => DebugNoIQ ? 0f : Plan == GamePlan.Pressure ? -.2f : Plan == GamePlan.Counter ? .25f : 0f;
        float PlanPunish => DebugNoIQ ? 1f : Plan == GamePlan.Counter ? 1.4f : 1f;

        /// <summary>The player's corner between rounds: one thing that would help most now. Null when there is nothing to say.</summary>
        public string CornerTip(FighterState player)
        {
            if (DebugNoIQ) return null;
            string fav = FavouriteOpener(out float share);
            if (fav != null && share >= .45f && Reads > 0) return "He's waiting for your " + NameOf(fav) + ". Open with something else.";
            if (Plan == GamePlan.ChopLeg || player.legDamage > 45f) return "He's chopping your lead leg. Check the kick (BLOCK as it comes) or switch stance.";
            if (Plan == GamePlan.TakeDown) return "He wants it on the mat. Sprawl (GRAPPLE as he shoots) and keep your distance.";
            if (player.stamina < 40f) return "You're breathing hard. Pick your shots and let your hands come back.";
            if (Plan == GamePlan.Counter) return "He's hurt and waiting to counter. Feint first, then let your hands go.";
            if (Plan == GamePlan.Pressure) return "He's coming forward. Circle off the fence and make him miss.";
            if (shootHabit > .5f && ReadSkill > .2f) return "He's ready for your shot now. Set it up with strikes first.";
            return null;
        }

        static string NameOf(string id) => id switch
        {
            "jab" => "jab", "cross" => "cross", "hook" => "hook", "uppercut" => "uppercut", "low_kick" => "low kick", "body_kick" => "body kick",
            "head_kick" => "head kick", "body_jab" => "body jab", "body_hook" => "body hook", "body_cross" => "body cross", _ => id.Replace('_', ' '),
        };
    }
}
