using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 009: what is next in the submission class. The HUD has a line for each, and the button for it beats in gold.</summary>
    public enum LessonCue
    {
        None, WalkUp, Grab, Trip, Pass, Armbar, WaitForTurn, TakeBack, Choke, LetHimShoot, Triangle, LevelOff, LevelOn, Kimura, LetHimClinch, Guillotine, Good,
        Americana, ArmTriangle, PassToSide // Build 012: the two holds from side control, and the passes that get there
    }

    /// <summary>Build 009: how far a submission class has come.</summary>
    public sealed class SubLesson
    {
        public static readonly SubHold[] Order = { SubHold.Armbar, SubHold.RearNaked, SubHold.Americana, SubHold.ArmTriangle, SubHold.Triangle, SubHold.Kimura, SubHold.Guillotine };
        /// <summary>Build 012: the holds before this one are put on from on top.</summary>
        public const int OnTop = 4;
        public int at;                    // the hold that is being learned; Order.Length = all of them have been
        public float wait;                // a breath after a tap, before the next one begins
        public float lost, still;         // seconds in a position this hold does not start from; seconds under the mount
        public float said;                // seconds the class has been waiting for him to shoot or to tie up: long enough to read the line first
        public int taps;                  // taps in the class; the roll after it counts from there
        public bool Done => at >= Order.Length;
        public SubHold Hold => Done ? SubHold.None : Order[at];
        public bool FromTop => at < OnTop;
    }

    /// <summary>
    /// Build 009: the submission class of the Training Camp (the owner played a whole evening and could not find a submission). Five holds (Build 012:
    /// seven, with the americana and the arm-triangle from side control), one after
    /// the other, with a partner who goes along: the takedown, the trip and the pass always work; he turns his back when the choke is due, takes the
    /// player down for the holds off the back and leans in for the guillotine. The gold is wide, the needle slower, and the five seconds do not count.
    /// After the fifth tap the rules of a fight are back and he rolls for real. Outside the class (<see cref="lesson"/> is null) nothing changes.
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>The submission class; null in every fight and in the other drills.</summary>
        public SubLesson lesson;
        const float LessonTurnWindow = 8f;

        /// <summary>The partner goes along (until the last hold has been learned).</summary>
        bool Teaching => lesson != null && !lesson.Done;

        /// <summary>For the holds off the back and the guillotine the partner brings the player there: GRAB would shoot, sprawl, sweep or pummel out of it.</summary>
        void LessonCommand(FighterState s, ref FighterCommand c)
        {
            if (Teaching && s.index == 0 && !lesson.FromTop && s.mode != FighterMode.Submission) c.grapple = false;
        }

        void LessonGauge(SubmissionState hs)
        {
            if (!Teaching || hs.attacker != 0) return;
            hs.limit = 60f;
            var gg = hs.gauge[0];
            gg.width = Mathf.Max(gg.width, .28f); gg.speed = .72f + .05f * lesson.at;
            gg.gold = Mathf.Clamp(gg.gold, gg.width * .5f + .03f, 1f - gg.width * .5f - .03f);
        }

        /// <summary>He tapped and the hold is off: the next one.</summary>
        void LessonTapped(SubmissionState hs)
        {
            if (!Teaching || hs.attacker != 0) return;
            f[0].subCooldown = .8f;
            lesson.lost = lesson.still = 0f;
            if (hs.hold != lesson.Hold) return;
            lesson.at++; lesson.wait = 1.6f;
            if (lesson.Done) { lesson.taps = f[0].stats.subs; Emit(FightEventType.Callout, 0, text: "CLASS DONE!"); }
        }

        /// <summary>One tick of the class outside a hold: out of a position the hold does not start from, and he turns his back when the choke is due.</summary>
        void LessonStep()
        {
            if (!Teaching || hold != null) return;
            if (lesson.wait > 0f) { lesson.wait -= Dt; lesson.said = 0f; return; }
            var next = Cue(false);
            lesson.said = next == LessonCue.LetHimShoot || next == LessonCue.LetHimClinch ? lesson.said + Dt : 0f;
            bool onTop = lesson.FromTop, mat = ground != null && f[0].mode == FighterMode.Ground && f[1].mode == FighterMode.Ground, wrong = false;
            bool side = lesson.Hold == SubHold.Americana || lesson.Hold == SubHold.ArmTriangle; // Build 012: from side control (past it is too far)
            if (mat) wrong = onTop ? ground.top != 0 || ground.position == GroundPosition.Back && (lesson.Hold == SubHold.Armbar || side) || side && ground.position == GroundPosition.Mount
                                   : ground.top != 1 || ground.position != GroundPosition.Guard || lesson.Hold == SubHold.Guillotine;
            else if (clinch != null) wrong = onTop ? clinch.dominant != 0 : clinch.dominant != 1 || lesson.Hold != SubHold.Guillotine;
            lesson.lost = wrong ? lesson.lost + Dt : 0f;
            if (lesson.lost > .5f)
            {
                lesson.lost = 0f;
                if (ground != null) EndGround("BACK TO THE FEET"); else EndClinch("BREAK");
                return;
            }
            bool under = mat && lesson.Hold == SubHold.RearNaked && ground.position == GroundPosition.Mount && ground.turnAway < 0f && f[0].move == null;
            lesson.still = under ? lesson.still + Dt : 0f;
            if (lesson.still < 1.3f) return;
            lesson.still = 0f; ground.turnAway = ground.timer;
            Emit(FightEventType.TurnAway, 1, 0, text: "TURNS AWAY!");
        }

        /// <summary>What the player has to do now. <paramref name="level"/>: LEVEL is on.</summary>
        public LessonCue Cue(bool level)
        {
            if (!Teaching || phase != FightPhase.Fighting) return LessonCue.None;
            var me = f[0];
            if (me.mode == FighterMode.Submission) return LessonCue.None; // the grip battle has its own line
            if (lesson.wait > 0f) return lesson.at > 0 ? LessonCue.Good : LessonCue.None;
            bool onTop = lesson.FromTop;
            if (me.mode == FighterMode.Clinch) return onTop ? me.role == GrappleRole.Dominant ? LessonCue.Trip : LessonCue.None : me.role == GrappleRole.Controlled ? LessonCue.Guillotine : LessonCue.None;
            if (me.mode == FighterMode.Ground && ground != null)
            {
                if (lesson.lost > 0f) return LessonCue.None;
                if (onTop)
                {
                    // Build 012: PASS one step at a time; the americana and the arm-triangle from side control
                    bool side = lesson.Hold == SubHold.Americana || lesson.Hold == SubHold.ArmTriangle;
                    if (ground.position == GroundPosition.Guard || ground.position == GroundPosition.HalfGuard) return side ? LessonCue.PassToSide : LessonCue.Pass;
                    if (ground.position == GroundPosition.SideControl)
                        return lesson.Hold == SubHold.Americana ? (level ? LessonCue.LevelOff : LessonCue.Americana)
                             : lesson.Hold == SubHold.ArmTriangle ? (level ? LessonCue.ArmTriangle : LessonCue.LevelOn) : LessonCue.Pass;
                    return ground.position == GroundPosition.Back ? LessonCue.Choke
                         : lesson.Hold == SubHold.Armbar ? LessonCue.Armbar : ground.turnAway >= 0f ? LessonCue.TakeBack : LessonCue.WaitForTurn;
                }
                return lesson.Hold == SubHold.Triangle ? level ? LessonCue.LevelOff : LessonCue.Triangle : level ? LessonCue.Kimura : LessonCue.LevelOn;
            }
            switch (me.mode)
            {
                case FighterMode.Takedown: case FighterMode.GetUp: case FighterMode.Shoot: case FighterMode.ClinchEntry: case FighterMode.Knockdown: return LessonCue.None;
            }
            return onTop ? Distance > 1.9f ? LessonCue.WalkUp : LessonCue.Grab : lesson.Hold == SubHold.Guillotine ? LessonCue.LetHimClinch : LessonCue.LetHimShoot;
        }
    }
}
