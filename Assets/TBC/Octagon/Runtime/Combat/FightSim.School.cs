using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 018: how far Ground School has come. Eight lessons, one after the other, with a partner who goes along (the last one
    /// fights back for real). The owner: "I want a better tutorial and how to, so I know how to activate submissions, how to mount and move to
    /// different mounts like side mount, and how to submit someone."</summary>
    public sealed class GroundSchool
    {
        public static readonly string[] Titles = { "GETTING THERE", "THE MAP", "PASSING", "STAYING ON TOP", "TAKING THE BACK", "SUBMISSIONS", "BOTTOM GAME", "GRADUATION" };
        public static readonly string[] Goals =
        {
            "Take him down 3 times: clinch and trip, or shoot from further out.",
            "Reach every position on top: guard, half guard, side control and mount.",
            "Pass all the way from his guard to the mount, twice.",
            "Stay in the mount for 10 seconds and land 6 shots while he tries to bridge out.",
            "From the mount, wait for him to turn away and take his back, twice.",
            "Put on all seven holds, each from the right position.",
            "Get out of 3 holds he puts on you, then sweep him or get back up once.",
            "A real round: he fights back. Take him down and make him tap."
        };
        public static readonly int[] Need = { 3, 4, 2, 1, 2, 7, 3, 1 };
        public const int Count = 8;

        public int at;            // the lesson being played; Count = school finished
        public int count;         // done in this lesson (takedowns, positions, passes, back takes, escapes...)
        public int visited;       // THE MAP: bits of the positions reached
        public float wait;        // a breath after a step before the next set-up
        public float timer;       // STAYING ON TOP: seconds in the mount; the partner's rhythm
        public int strikes;       // STAYING ON TOP: shots landed from the mount
        public bool swept;        // BOTTOM GAME: the sweep or the stand-up
        public bool setUp;        // the current step has been set up
        public bool wasOnTop;     // GETTING THERE: the player was on top last tick
        public float holdIn;      // BOTTOM GAME: seconds until the partner puts the next hold on
        public int holdsTried;
        public bool Done => at >= Count;
        public string Title => Done ? "GROUND SCHOOL" : Titles[at];
        public int Needed => Done ? 0 : Need[at];
        /// <summary>The partner goes along; in GRADUATION he fights.</summary>
        public bool Teaching => at < Count - 1;
    }

    public sealed partial class FightSim
    {
        /// <summary>Ground School; null in every other fight and drill.</summary>
        public GroundSchool school;
        /// <summary>Tests: start at this lesson instead of the first.</summary>
        public static int DebugSchoolStart = -1;

        void StartSchool(int from)
        {
            school = new GroundSchool { at = Mathf.Clamp(from, 0, GroundSchool.Count - 1) };
            SchoolSetUp();
        }

        /// <summary>Puts the two where the lesson starts.</summary>
        void SchoolSetUp()
        {
            var sc = school;
            sc.setUp = true; sc.timer = 0f; sc.wasOnTop = false;
            lesson = null;
            if (hold != null) { ClearHold(f[0]); ClearHold(f[1]); hold = null; }
            ground = null; clinch = null; // straight out of wherever they were
            for (int i = 0; i < 2; i++)
            {
                f[i].hp = 100f; f[i].stamina = 100f; f[i].daze = 0f; f[i].subCooldown = 0f; f[i].grappleCooldown = 0f;
                SetMode(f[i], FighterMode.Neutral); f[i].move = null;
            }
            switch (sc.at)
            {
                case 0: case 7: SchoolSquare(sc.at == 7 ? 2.6f : 2.0f); break;
                case 1: case 2: SchoolGround(0, GroundPosition.Guard); break;
                case 3: case 4: SchoolGround(0, GroundPosition.Mount); break;
                case 5: SchoolSquare(2.0f); lesson = new SubLesson(); break;
                case 6: SchoolGround(1, GroundPosition.Guard); sc.holdIn = 1.2f; break;
            }
        }

        void SchoolSquare(float dist)
        {
            Vector3 mid = Vector3.zero, axis = Vector3.forward;
            f[0].pos = mid - axis * (dist * .5f); f[1].pos = mid + axis * (dist * .5f);
            f[0].vel = f[1].vel = Vector3.zero;
            f[0].yaw = 0f; f[1].yaw = Mathf.PI;
        }

        void SchoolGround(int top, GroundPosition p)
        {
            SchoolSquare(1f);
            PlaceOnMat(f[top], f[1 - top], p); // straight to the mat: no takedown to watch again
        }

        /// <summary>The partner: what he does in a lesson (in GRADUATION the CPU's own brain fights).</summary>
        public bool SchoolPartner(ref FighterCommand c)
        {
            var sc = school;
            if (sc == null || !sc.Teaching || sc.at == 5) return false; // the submission class has its own partner (CpuBrain.Teach)
            c = default;
            // STAYING ON TOP: now and then he bridges
            if (sc.at == 3 && ground != null && ground.top == 0 && Mathf.Repeat(sc.timer, 2.2f) < Dt) c.slip = true;
            return true;
        }

        /// <summary>One tick of the school.</summary>
        void SchoolStep()
        {
            var sc = school;
            if (sc == null || sc.Done || phase != FightPhase.Fighting) return;
            if (sc.wait > 0f)
            {
                sc.wait -= Dt;
                if (sc.wait <= 0f) { if (sc.count >= sc.Needed) NextSchoolLesson(); else SchoolSetUp(); }
                return;
            }
            var me = f[0];
            bool onTop = ground != null && ground.top == 0;
            sc.timer += Dt;
            switch (sc.at)
            {
                case 0: // GETTING THERE: a takedown that puts the player on top
                    if (onTop && !sc.wasOnTop && me.mode == FighterMode.Ground) SchoolStepDone("TAKEDOWN!");
                    sc.wasOnTop = onTop && me.mode == FighterMode.Ground;
                    if (ground != null && !onTop) SchoolRedo("HE ENDED UP ON TOP — AGAIN");
                    break;
                case 1: // THE MAP
                    if (ground == null || !onTop) { SchoolRedo("BACK TO THE GUARD"); break; }
                    int bit = 1 << (int)ground.position;
                    if ((sc.visited & bit) == 0 && (ground.position == GroundPosition.Guard || ground.position == GroundPosition.HalfGuard
                        || ground.position == GroundPosition.SideControl || ground.position == GroundPosition.Mount))
                    {
                        sc.visited |= bit; sc.count++;
                        Emit(FightEventType.Callout, 0, text: PositionName(ground.position) + "!");
                        if (sc.count >= sc.Needed) { sc.wait = 1.4f; Emit(FightEventType.Callout, 0, text: "YOU KNOW THE MAP!"); }
                    }
                    break;
                case 2: // PASSING
                    if (ground == null || !onTop) { SchoolRedo("BACK TO THE GUARD"); break; }
                    if (ground.position == GroundPosition.Mount) SchoolStepDone("FULL MOUNT!");
                    break;
                case 3: // STAYING ON TOP
                    if (ground == null || !onTop || ground.position != GroundPosition.Mount)
                    { sc.strikes = 0; SchoolRedo("HE GOT OUT — STAY HEAVY, KEEP HITTING"); break; }
                    if (sc.timer >= 10f && sc.strikes >= 6) SchoolStepDone("YOU KEPT THE MOUNT!");
                    break;
                case 4: // TAKING THE BACK
                    if (ground == null || !onTop) { SchoolRedo("BACK TO THE MOUNT"); break; }
                    if (ground.position == GroundPosition.Back) { SchoolStepDone("BACK TAKEN!"); break; }
                    if (ground.position == GroundPosition.Mount && ground.turnAway < 0f && sc.timer > 1.6f && me.move == null)
                    {
                        ground.turnAway = ground.timer;
                        Emit(FightEventType.TurnAway, 1, 0, text: "TURNS AWAY!");
                    }
                    if (ground.position == GroundPosition.Mount && ground.turnAway >= 0f && ground.timer - ground.turnAway > LessonTurnWindow) { ground.turnAway = -1f; sc.timer = 0f; }
                    break;
                case 5: // SUBMISSIONS: the class (FightSim.Lesson)
                    if (lesson != null && lesson.Done) { sc.count = sc.Needed; sc.wait = 1.6f; }
                    else if (lesson != null) sc.count = lesson.at;
                    break;
                case 6: // BOTTOM GAME
                    if (hold != null) break;
                    if (sc.count >= sc.Needed)
                    {
                        if (ground == null) { if (!sc.swept) { sc.swept = true; SchoolStepDone("BACK ON YOUR FEET!"); } break; }
                        if (ground.top == 0) { if (!sc.swept) { sc.swept = true; SchoolStepDone("SWEPT HIM!"); } break; }
                        break;
                    }
                    if (ground == null || ground.top != 1) { SchoolSetUp(); break; }
                    sc.holdIn -= Dt;
                    if (sc.holdIn <= 0f)
                    {
                        var p = sc.holdsTried % 3 == 0 ? GroundPosition.Mount : sc.holdsTried % 3 == 1 ? GroundPosition.Back : GroundPosition.SideControl;
                        var h = p == GroundPosition.Mount ? SubHold.Armbar : p == GroundPosition.Back ? SubHold.RearNaked : SubHold.Americana;
                        PlaceOnMat(f[1], f[0], p);
                        StartHold(f[1], f[0], h, true);
                        if (hold != null) SchoolEasyGrip(hold);
                        sc.holdsTried++;
                        sc.holdIn = 2.2f;
                    }
                    break;
            }
        }

        /// <summary>BOTTOM GAME: the partner's grip is loose (the player is learning the escape, not fighting for his life).</summary>
        void SchoolEasyGrip(SubmissionState hs)
        {
            var gg = hs.gauge[hs.attacker];
            gg.width = .07f; gg.speed = 1.6f;
            hs.limit = 12f;
        }

        void SchoolStepDone(string text)
        {
            var sc = school;
            sc.count++;
            Emit(FightEventType.Callout, 0, text: sc.count >= sc.Needed ? "LESSON DONE!" : text + $" {sc.count} OF {sc.Needed}");
            sc.wait = 1.4f;
        }

        void SchoolRedo(string text)
        {
            var sc = school;
            if (sc.wait > 0f) return;
            Emit(FightEventType.Callout, 0, text: text);
            sc.wait = 1.0f;
        }

        void NextSchoolLesson()
        {
            var sc = school;
            sc.at++; sc.count = 0; sc.visited = 0; sc.strikes = 0; sc.swept = false; sc.holdsTried = 0;
            if (sc.Done) { lesson = null; Emit(FightEventType.Callout, 0, text: "GROUND SCHOOL DONE!"); return; }
            Emit(FightEventType.Callout, 0, text: "LESSON " + (sc.at + 1) + ": " + sc.Title);
            SchoolSetUp();
        }

        /// <summary>A hold ended without a tap. BOTTOM GAME counts the player's escapes (that he fought: some good moves).</summary>
        void SchoolEscaped(SubmissionState hs)
        {
            var sc = school;
            if (sc == null || sc.at != 6 || hs.attacker != 1 || sc.wait > 0f) return;
            if (hs.gauge[0].good == 0) return;
            sc.count++;
            Emit(FightEventType.Callout, 0, text: sc.count >= sc.Needed ? "NOW SWEEP HIM OR GET UP!" : $"ESCAPED! {sc.count} OF {sc.Needed}");
            sc.holdIn = 1.6f;
        }

        /// <summary>A tap in training. GRADUATION: the player made him tap.</summary>
        void SchoolTapped(SubmissionState hs)
        {
            var sc = school;
            if (sc == null) return;
            if (sc.at == 6 && hs.attacker == 1) sc.holdIn = 1.6f; // tapped to the partner: again
            if (sc.at == 7 && hs.attacker == 0) { sc.count = 1; sc.wait = 2.2f; Emit(FightEventType.Callout, 0, text: "YOU GRADUATED!"); }
        }

        /// <summary>A shot landed on the mat.</summary>
        void SchoolGroundHit(FighterState att)
        {
            var sc = school;
            if (sc != null && sc.at == 3 && att.index == 0 && ground != null && ground.position == GroundPosition.Mount) sc.strikes++;
        }

        public static string PositionName(GroundPosition p) => p switch
        {
            GroundPosition.Guard => "GUARD", GroundPosition.HalfGuard => "HALF GUARD", GroundPosition.SideControl => "SIDE CONTROL",
            GroundPosition.Mount => "FULL MOUNT", GroundPosition.Back => "BACK TAKEN", GroundPosition.WallWalk => "UP THE FENCE", _ => p.ToString().ToUpperInvariant()
        };

        /// <summary>Tests: finish the current lesson at once.</summary>
        public void DebugSchoolSkip() { if (school != null && !school.Done) { school.count = school.Needed; NextSchoolLesson(); } }
    }
}
