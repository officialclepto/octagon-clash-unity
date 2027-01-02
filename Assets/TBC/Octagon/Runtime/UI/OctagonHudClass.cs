using UnityEngine;
using UnityEngine.UI;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 009: the way to a submission on the screen (the owner played a whole night without finding one). The button that is due turns gold: KICK
    /// while there is a hold to put on (it says ARMBAR, CHOKE, TRIANGLE or GUILLOTINE then), GRAB while his back is there to take, and in the submission
    /// class of the Training Camp whatever comes next. The class also has a line for every step. (Build 008 lit the padlock with a soft glow: on the
    /// white canvas, where the buttons mostly are, nobody could see it.)
    /// </summary>
    public sealed partial class OctagonHud
    {
        const string SubTriedKey = "octagon.subTried"; // whether this player has ever put on a hold
        int subTried = -1; // -1 = not read yet
        int SubTried { get { if (subTried < 0) subTried = PlayerPrefs.GetInt(SubTriedKey, 0); return subTried; } }
        /// <summary>False until the player has put on a hold: the Training Camp opens with the submission class then.</summary>
        public bool KnowsHolds => SubTried != 0;

        readonly float[] beatGlow = new float[7]; // KICK, GRAB, LEVEL, JAB, CROSS (Build 018: the finish), HOOK, UPPER (the grip prompt)
        bool LevelOn => levelLatched || bLevel != null && bLevel.held;

        /// <summary>At the first bell, until the player has put on their first hold, the help line says where submissions start.</summary>
        bool SubHint(FightSim sim)
        {
            if (SubTried != 0 || watching || sim.config.training || sim.phase != FightPhase.Fighting || sim.round != 1 || sim.config.roundSeconds - sim.clock > 8f) return false;
            var mode = sim.f[0].mode;
            return sim.ground == null && sim.clinch == null && sim.hold == null && mode != FighterMode.Knockdown && mode != FighterMode.GetUp;
        }

        /// <summary>The button a step of the class wants: 0 KICK, 1 GRAB, 2 LEVEL, -1 nothing to press.</summary>
        static int CueButton(LessonCue cue)
        {
            switch (cue)
            {
                case LessonCue.Armbar: case LessonCue.Choke: case LessonCue.Triangle: case LessonCue.Kimura: case LessonCue.Guillotine:
                case LessonCue.Americana: case LessonCue.ArmTriangle: return 0; // Build 012
                case LessonCue.Grab: case LessonCue.Trip: case LessonCue.Pass: case LessonCue.PassToSide: case LessonCue.TakeBack: return 1;
                case LessonCue.LevelOn: case LessonCue.LevelOff: return 2;
                default: return -1;
            }
        }

        string CueLine(FightSim sim, LessonCue cue)
        {
            bool touch = Device == PromptDevice.Touch;
            string Do(string word, string key) => touch ? "TAP " + word : word + " [" + Key(key) + "]";
            switch (cue)
            {
                case LessonCue.WalkUp: return "WALK UP TO HIM";
                case LessonCue.Grab: return Do("GRAB", "grab") + " TO TAKE HIM DOWN";
                case LessonCue.Trip: return Do("TRIP", "grab") + " TO GET HIM TO THE MAT";
                case LessonCue.Pass: return Do("PASS", "grab") + " TO GET TO THE MOUNT";
                case LessonCue.PassToSide: return Do("PASS", "grab") + " TO GET TO SIDE CONTROL"; // Build 012
                case LessonCue.Americana: return "HIS ARM IS BENT BY HIS HEAD — " + Do("AMERICANA", "kick") + "!";
                case LessonCue.ArmTriangle: return "ARM ACROSS HIS FACE — " + Do("ARM-TRIANGLE", "kick") + "!";
                case LessonCue.Armbar: return "HIS ARM IS THERE — " + Do("ARMBAR", "kick") + "!";
                case LessonCue.WaitForTurn: return "THE CHOKE — WAIT, HE IS ABOUT TO TURN AWAY";
                case LessonCue.TakeBack: return "HE TURNS AWAY — " + Do("TAKE BACK", "grab") + "!";
                case LessonCue.Choke: return "HIS NECK IS THERE — " + Do("CHOKE", "kick") + "!";
                case LessonCue.LetHimShoot: return "THIS ONE IS OFF YOUR BACK — LET HIM TAKE YOU DOWN";
                case LessonCue.Triangle: return "OFF YOUR BACK — " + Do("TRIANGLE", "kick") + "!";
                case LessonCue.LevelOff: return sim.lesson != null && sim.lesson.Hold == SubHold.Americana ? "TAP LEVEL ONCE MORE, THEN AMERICANA" : "TAP LEVEL ONCE MORE, THEN TRIANGLE";
                case LessonCue.LevelOn: return sim.lesson != null && sim.lesson.Hold == SubHold.ArmTriangle
                        ? (touch ? "NOW THE NECK — TAP LEVEL, THEN ARM-TRIANGLE" : $"NOW THE NECK — ARM-TRIANGLE [{Key("level")}+{Key("kick")}]")
                        : touch ? "NOW THE ARM — TAP LEVEL, THEN KIMURA" : $"NOW THE ARM — KIMURA [{Key("level")}+{Key("kick")}]";
                case LessonCue.Kimura: return "NOW " + Do("KIMURA", "kick") + "!";
                case LessonCue.LetHimClinch: return "LAST ONE — LET HIM TIE YOU UP";
                case LessonCue.Guillotine: return "HIS HEAD IS DOWN — " + Do("GUILLOTINE", "kick") + "!";
                case LessonCue.Good: return "GOOD! NEXT: THE " + FightSim.HoldName(sim.lesson.Hold);
                default: return "";
            }
        }

        void Beats(FightSim sim, float dt)
        {
            var me = sim.f[0];
            if (me.mode == FighterMode.Submission && me.HoldAttacker && SubTried == 0) { subTried = 1; PlayerPrefs.SetInt(SubTriedKey, 1); }
            bool holdThere = me.mode != FighterMode.Submission && sim.SubFor(me, LevelOn) != SubHold.None;
            bool backThere = me.mode == FighterMode.Ground && me.role == GrappleRole.Top && sim.ground != null && sim.ground.position == GroundPosition.Mount && sim.ground.turnAway >= 0f;
            int cue = CueButton(sim.Cue(LevelOn));
            bool teaching = sim.lesson != null && !sim.lesson.Done;
            bool loud = teaching || SubTried == 0; // rings run out from the button until the player has put on a first hold
            Beat(bKick, 0, holdThere && (!teaching || cue == 0), loud, dt);
            bool finish = !teaching && sim.CanFinish(me); // Build 018: he is down and in reach: the punches and GRAB jump on him
            Beat(bGrab, 1, teaching ? cue == 1 && me.grappleCooldown <= 0f : backThere || finish, loud || finish, dt);
            Beat(bLevel, 2, cue == 2, loud, dt);
            // Build 018: GRIP PRESSURE: the button that popped up glows gold for as long as it stands
            var hs = sim.hold; int pop = hs != null && hs.tapAt < 0f && hs.gauge[0].style == SubStyle.Pressure ? hs.gauge[0].prompt : -1;
            Beat(bJab, 3, finish || pop == 0, true, dt);
            Beat(bCross, 4, finish || pop == 1, true, dt);
            Beat(bHook, 5, pop == 2, true, dt);
            Beat(bUpper, 6, pop == 3, true, dt);
        }

        readonly Image[] goldFace = new Image[7], goldRing = new Image[7];
        static readonly Color Ink = new Color(.11f, .06f, .01f, 1f), LabelWhite = new Color(1f, .97f, .92f), IconWhite = new Color(1f, 1f, 1f, .95f);

        /// <summary>The whole face of the button turns gold, its icon and letters dark: that reads on the white canvas and on the dark cage alike.</summary>
        void Beat(Btn b, int k, bool on, bool loud, float dt)
        {
            if (b == null) return;
            float was = beatGlow[k], now = Mathf.MoveTowards(was, on ? 1f : 0f, dt / (on ? .12f : .25f));
            beatGlow[k] = now;
            if (was <= 0f && now <= 0f) return;
            if (goldFace[k] == null)
            {
                goldFace[k] = Img(b.rt, "Gold", Color.clear, circle);
                goldFace[k].rectTransform.anchorMin = Vector2.one * .055f; goldFace[k].rectTransform.anchorMax = Vector2.one * .945f;
                goldFace[k].transform.SetSiblingIndex(b.bg.transform.GetSiblingIndex() + 1);
                goldRing[k] = Img(b.rt, "Gold ring", Color.clear, MakeFillRing());
                goldRing[k].transform.SetAsFirstSibling();
            }
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 7f), run = Mathf.Repeat(Time.unscaledTime * 1.15f, 1f);
            if (!b.held || now <= 0f) b.rt.localScale = Vector3.one * (b.held ? .9f : 1f + (loud ? .1f : .05f) * beat * now);
            var face = Color.Lerp(new Color(1f, .70f, .10f), new Color(1f, .87f, .36f), beat); face.a = now;
            goldFace[k].color = face;
            goldRing[k].color = loud ? new Color(1f, .60f, .04f, now * (1f - run)) : Color.clear;
            goldRing[k].rectTransform.localScale = Vector3.one * (1.08f + .62f * run);
            b.label.color = Color.Lerp(LabelWhite, Ink, now);
            if (b.label.TryGetComponent<Outline>(out var line)) line.effectColor = new Color(0f, 0f, 0f, .7f * (1f - now)); // dark letters need none
            if (b.icon != null) b.icon.color = Color.Lerp(IconWhite, Ink, now);
            if (b.ring != null && !b.held) b.ring.color = Color.Lerp(b.ringColor, new Color(1f, .95f, .75f, 1f), now);
        }

        /// <summary>Tests: how strongly KICK, GRAB and LEVEL beat in gold (0..1).</summary>
        public (float kick, float grab, float level) DebugBeats => (beatGlow[0], beatGlow[1], beatGlow[2]);
        /// <summary>Tests: whether KICK, GRAB and LEVEL look the way they do when nothing is due.</summary>
        public bool DebugButtonsAtRest()
        {
            foreach (var b in new[] { bKick, bGrab, bLevel })
                if ((b.rt.localScale - Vector3.one).sqrMagnitude > 1e-6f || !b.held && b.glow != null && b.glow.color.a > .01f || !b.held && b != bLevel && b.ring != null && b.ring.color != b.ringColor
                    || b.label.color != LabelWhite || b.icon != null && b.icon.color != IconWhite) return false;
            for (int k = 0; k < 3; k++) if (goldFace[k] != null && (goldFace[k].color.a > 0f || goldRing[k].color.a > 0f)) return false;
            return true;
        }
        /// <summary>Tests: the button a step of the class wants ("kick", "grab", "level" or nothing).</summary>
        public static string DebugCueButton(LessonCue cue) { int k = CueButton(cue); return k == 0 ? "kick" : k == 1 ? "grab" : k == 2 ? "level" : ""; }
        public void DebugForgetHolds() { subTried = 0; PlayerPrefs.DeleteKey(SubTriedKey); }
    }
}
