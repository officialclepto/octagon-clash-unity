using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 018: finishing a fighter who is down. The owner dropped the CPU to a knee and "wasn't able to do anything to try and finish them off":
    /// only GRAB pounced, a small line said so, and he was up again in two seconds. Now any punch jumps on him too (follow-up punches on a downed
    /// fighter are legal under the unified rules), the buttons that do it glow gold, and for a few seconds after the pounce the referee stops it
    /// sooner: <see cref="FinishUnanswered"/> unanswered shots on the mat, instead of the ten a fresh fighter takes. Covering up (BLOCK on the mat)
    /// stops the count, as it always has.
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>Seconds after jumping on a downed fighter in which the referee stops it early.</summary>
        public const float FinishWindow = 8f;
        /// <summary>Unanswered shots on the mat that end it inside <see cref="FinishWindow"/>.</summary>
        public const int FinishUnanswered = 6;

        /// <summary>The other fighter is down and close enough to jump on: a punch or GRAB finishes the job (the HUD lights those buttons).</summary>
        public bool CanFinish(FighterState s)
        {
            var o = Other(s);
            return phase == FightPhase.Fighting && !Stopped && !config.standAndBang && o.mode == FighterMode.Knockdown && s.mode == FighterMode.Neutral // Build 019: STAND & BANG has no ground: he gets up
                   && ground == null && hold == null && Distance < PounceRange;
        }

        /// <summary>A punch at a fighter who is down: he jumps on him, as GRAB does. True if it was used.</summary>
        bool FollowUp(FighterState s, in FighterCommand c, FighterState o)
        {
            if (!(c.jab || c.cross || c.hook || c.uppercut) || !CanFinish(s)) return false;
            Pounce(s, o, "JUMPS ON HIM!");
            return true;
        }

        void Pounce(FighterState s, FighterState o, string text)
        {
            StartTakedown(s, o, false, -25f, true, text);
            if (ground != null) ground.finishLeft = FinishWindow;
        }

        /// <summary>The referee steps in: the shots on the mat have gone unanswered for long enough.</summary>
        bool RefereeStops(FighterState o)
        {
            if (ground == null || o.role != GrappleRole.Bottom) return false;
            if (ground.finishLeft > 0f && o.groundUnanswered >= FinishUnanswered) return true;
            return o.groundUnanswered >= data.rules.groundUnansweredForTko && (o.daze > 60 || o.hp < 20);
        }

        /// <summary>Tests: knock fighter <paramref name="victim"/> down, as a clean head shot would.</summary>
        public void DebugKnockdown(int victim) => Knockdown(f[1 - victim], f[victim], "KNOCKDOWN!");
    }
}
