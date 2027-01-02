using System;
using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    public enum FightPhase { Intro, Fighting, RoundBreak, Over, Doctor } // Build 014: Doctor, the clock stopped for the ringside doctor
    public enum FightMethod { None, KO, TKO, Decision, Draw, Submission }
    public enum TrainingDrill { None, Sparring, Defense, Pads, Grappling, Submissions, School } // Build 008: Grappling = the jiu-jitsu roll of the career camp; Build 009: Submissions = the class (FightSim.Lesson)
    public enum Difficulty { Easy, Normal, Hard }

    [Serializable]
    public sealed class FightConfig
    {
        public string fighterA = "clepto", fighterB = "tp";
        public int rounds = 3;
        public float roundSeconds = 90f;
        public bool training;
        public TrainingDrill drill = TrainingDrill.None;
        // Build 010 presets: KO MODE (every shot hurts more and flash knockouts come twice as easily) and STAND & BANG (no clinch, no takedowns)
        public bool koMode, standAndBang;
        public Difficulty difficulty = Difficulty.Normal;
        public int seed = 20261217;
        /// <summary>Build 018: the player's grip battle (corner 0); the CPU always plays the needle.</summary>
        public SubStyle subStyle = SubStyle.Needle;
        /// <summary>Build 018: Ground School starts at this lesson (the first one not yet passed).</summary>
        public int schoolFrom;
    }

    public sealed class FightResult
    {
        public int winner = -1;               // -1 = draw
        public FightMethod method;
        public string detail = "";
        public int round;
        public float time;
        public readonly List<int[]> roundCards = new List<int[]>(); // per round: judge0 A,B, judge1 A,B, judge2 A,B
        public int[] totals = new int[6];
        // Build 010: the knockout came out of nowhere (a flash knockout), and the name of the finishing blow for the screen ("FLYING KNEE KO")
        public bool flash;
        public string finish = "";
        /// <summary>Build 014: stopped by the ringside doctor (a TKO).</summary>
        public bool doctor;
    }

    public sealed class ClinchState
    {
        public int dominant;
        public float timer, breakMeter, lastStrike, pressCage;
        // Build 017, the cage (FightSim.Cage): the underhooks of the one in control (1 over-under, 2 double underhooks), when they last changed,
        // the last pummel, how many there were; a cage shot in the air (timer when it started, -1 none) and whether it was whizzered;
        // a switch on the fence turning the pair round (time into it, -1 none); leaning on him; circling along the fence (+1/-1, 0 not)
        public int domHooks = 1, pummels;
        public float hookTime, lastPummel = -9f, shotTime = -1f, switchT = -1f, leanCall = -9f, circle;
        public bool whizzer, leaning;
        public Vector3 switchMid, switchFrom;
    }

    // Build 008: Back = rear mount, both face the same way, the bottom one face down. Build 012: half guard (the top fighter's leg caught between
    // the other one's legs), side control (across the chest, at a right angle) and the wall-walk (back on his feet up the fence, the other one
    // holding on: it ends in a clinch against the cage)
    public enum GroundPosition { Guard, Mount, Back, HalfGuard, SideControl, WallWalk }

    public sealed class GroundState
    {
        public int top;
        public GroundPosition position;
        public Vector3 axis, mid;
        public float timer, escape, lastStrike;
        public bool fromKnockdown;
        /// <summary>Build 018: seconds left in which the referee stops it early (he jumped on a downed fighter).</summary>
        public float finishLeft;
        // Build 007 presentation hints: the bottom fighter's last burst of effort (bridge, shrimp, sweep try; 1 → 0) and
        // when the top fighter passed to mount (timer value, -1 = never), so the pass and the escapes can be animated.
        public float effort;
        public float passTime = -1;
        /// <summary>A pounce: how fast the top fighter covers the ground to the one lying there (m/s; 0 = a takedown).</summary>
        public float rush;
        // Build 007 reversal (mode Takedown with rolling set): where the pair came from, so the turn can be drawn from one ground
        // position into the next. oldBot = where the new top fighter's hips were; turnTo = the side they go over to.
        public GroundPosition turnedFrom;
        public Vector3 oldAxis, oldBot, turnTo;
        // Build 007 takedown: the pair moves along the paths of the two recorded animations. drivenFrom = where the one taken down stood,
        // drivenOff = how far the attacker was from their place in the recording at the grip, drivenAt = where in it they started (0..1).
        public bool driven;
        public Vector3 drivenFrom, drivenOff;
        public float drivenAt;
        /// <summary>Build 008: when (timer) the mounted fighter turned away to escape (-1 = not now): for a moment the back is there to take.
        /// backTime = when the back was taken (-1 = never), so the change can be drawn.</summary>
        public float turnAway = -1, backTime = -1;
        /// <summary>Build 012: the side of the one underneath the top fighter has gone to in half guard and side control (+1 = the side
        /// RightOf(axis) points to, -1 the other), when the position last changed (timer, -1 = never) and what it was before, so the poses
        /// can go from the one into the other. In the wall-walk: the way out through the fence behind him.</summary>
        public int side = 1;
        public float posTime = -1;
        public GroundPosition was;
        public Vector3 fence;
        /// <summary>Build 012: in a sweep, the side the half guard was on before it (the pose starts from it).</summary>
        public int oldSide = 1;
        /// <summary>Build 017: when the fence behind his head was last called.</summary>
        public float fenceCall = -99f;

        /// <summary>For the replay.</summary>
        public GroundState Copy() => (GroundState)MemberwiseClone();
    }

    /// <summary>
    /// Deterministic fixed-step fight simulation (60 Hz). No Unity scene objects: presentation reads the state,
    /// the director feeds commands. This is the native C# fixed/render separation the preview build relies on.
    /// </summary>
    public sealed partial class FightSim
    {
        public const float Dt = 1f / 60f;
        public const float CageApothem = 4.05f;   // fighter centre limit (mat edge apothem is ~4.45 m)
        // Build 007 power punches: a punch whose button is still held at ChargeGate of its windup stops there and loads.
        // Held under PowerThreshold it is an ordinary punch (the windup it borrowed is paid back, so a tap lands on time);
        // held longer it carries power .35..1 (full at MaxCharge), costs stamina, and whiffs slow.
        public const float ChargeGate = .55f, PowerThreshold = .20f, MaxCharge = .70f;
        // Build 007 parry: a block pressed between ParryMinLead and ParryWindow seconds before the punch lands knocks it away
        // (a press in the last few hundredths is a plain block: a reflex that late only gets the arms up)
        public const float ParryWindow = .16f, ParryMinLead = .04f;

        public readonly CombatData data;
        public readonly FightConfig config;
        public readonly FighterState[] f = { new FighterState(), new FighterState() };
        public readonly List<FightEvent> events = new List<FightEvent>();
        public ClinchState clinch;
        public GroundState ground;
        public FightPhase phase;
        public FightResult result;
        public int round;
        public float clock, phaseTimer, time;
        public int hitstopTicks;
        /// <summary>The last tick was part of an impact freeze: nothing moved (the replay leaves these out).</summary>
        public bool Frozen { get; private set; }
        public long tick;

        System.Random rng;
        readonly bool[] blockPrev = new bool[2];
        readonly bool[] lowGuardPrev = new bool[2];
        readonly float[] guardStart = new float[2];
        // Build 007 parry timing: when the block button was last pressed and released. A parry needs a fresh press (not a guard
        // held through a combo) after the button was up for a moment (not mashing).
        readonly float[] blockPressed = { -10f, -10f }, blockReleased = { -10f, -10f };
        readonly bool[] parryArmed = new bool[2];
        readonly float[] retreatHeld = new float[2];
        readonly string[] comboSeq = { "", "" };
        // Build 010: where the last strike at each fighter went (head or body) and when: shots that switch between them wear the guard down
        readonly StrikeLevel[] lastAtLevel = { StrikeLevel.Leg, StrikeLevel.Leg };
        readonly float[] lastAtTime = { -10f, -10f };
        /// <summary>Build 010: how long the stick has to be held full forward before KICK and CROSS leap (the flying knee, the superman punch).</summary>
        public const float RushMin = .20f;
        readonly float[] judgeBias = new float[3];

        public FightSim(CombatData data, FightConfig config)
        {
            this.data = data;
            this.config = config;
            rng = new System.Random(config.seed);
            for (int j = 0; j < 3; j++) judgeBias[j] = (float)(rng.NextDouble() - .5) * 2f;
            Setup(f[0], 0, data.Fighter(config.fighterA));
            Setup(f[1], 1, data.Fighter(config.fighterB));
            if (config.training && config.drill == TrainingDrill.Submissions) lesson = new SubLesson();
            StartRound(1);
            if (config.training && config.drill == TrainingDrill.School) StartSchool(DebugSchoolStart >= 0 ? DebugSchoolStart : config.schoolFrom); // Build 018
        }

        void Setup(FighterState s, int index, FighterDef def)
        {
            s.index = index; s.def = def; s.style = def.Style; s.stance = def.Stance;
            s.hp = 100; s.stamina = s.maxStamina = 100;
            s.stats = new FightStats();
            s.face = DebugNoFace ? null : new FaceDamage(); // Build 011
            if (s.face != null && def.startFace != null) { s.face.CopyFrom(def.startFace); s.face.cutsOpened = 0; } // Build 013: a career's marks come along
        }

        /// <summary>Build 013: a fighter's level of a learnable move (<see cref="MoveBook"/>): 0 = not learned; 2 outside a career.</summary>
        public static int MoveLevel(FighterState s, string id) => MoveBook.Level(s?.def, id);
        public static bool Knows(FighterState s, string id) => MoveLevel(s, id) > 0;

        /// <summary>Build 013: the move the career's lesson is about (null in every other fight); its throws and landings are counted in the
        /// stats of fighter 0.</summary>
        public string lessonMove;

        public FighterState Other(FighterState s) => f[1 - s.index];
        public float Distance => CombatGeometry.Flat(f[1].pos - f[0].pos).magnitude;
        float Rand => (float)rng.NextDouble();
        bool Training => config.training;

        void Emit(FightEventType type, int attacker = -1, int defender = -1, MoveDef move = null, float damage = 0, Vector3 point = default, bool counter = false, string text = null)
        {
            events.Add(new FightEvent { type = type, attacker = attacker, defender = defender, move = move, damage = damage, point = point, counter = counter, text = text });
        }

        // ------------------------------------------------------------------ rounds
        void StartRound(int n)
        {
            round = n;
            clock = Training ? 0 : config.roundSeconds;
            phase = FightPhase.Intro;
            phaseTimer = n == 1 ? 1.8f : 1.4f;
            clinch = null; ground = null;
            doctorFor = -1; doctorBetween = false; doctorWaiting = false; // Build 014
            for (int i = 0; i < 2; i++)
            {
                var s = f[i];
                s.pos = new Vector3(i == 0 ? -1.45f : 1.45f, 0, 0);
                s.vel = Vector3.zero;
                s.yaw = i == 0 ? Mathf.PI / 2 : -Mathf.PI / 2;
                if (n > 1) s.hp = Mathf.Min(100, s.hp + 10);
                s.stamina = s.maxStamina;
                s.daze = 0; s.knockdownsThisRound = 0;
                SetMode(s, FighterMode.Neutral);
                s.role = GrappleRole.None; s.buffer = ActionRequest.None; s.guard = GuardLevel.None;
                s.roundDamageDealt = 0; s.roundSigLanded = 0; s.roundKnockdownsScored = 0; s.roundTakedowns = 0; s.roundControl = 0;
                s.groundUnanswered = 0; comboSeq[i] = "";
            }
            Emit(FightEventType.RoundStart, text: Training ? "TRAINING" : (n == config.rounds && n > 1 ? "FINAL ROUND" : "ROUND " + n));
        }

        void EndRound()
        {
            Emit(FightEventType.Bell);
            Emit(FightEventType.RoundEnd, text: "END OF ROUND " + round);
            ScoreRound();
            if (round >= config.rounds) { Decision(); return; }
            phase = FightPhase.RoundBreak; phaseTimer = data.rules.breakSeconds;
            var g = ground; clinch = null; ground = null; hold = null;
            for (int i = 0; i < 2; i++) StandDown(f[i], g);
            if (!Training) DoctorAtTheBell(); // Build 014: the doctor looks at a bad cut before the cutman works on it
            if (!Training) for (int i = 0; i < 2; i++) f[i].face?.Treat(); // Build 011: the cutman
        }

        void ScoreRound()
        {
            var card = new int[6];
            for (int j = 0; j < 3; j++)
            {
                float[] sc = new float[2];
                for (int i = 0; i < 2; i++)
                {
                    var s = f[i];
                    float strikeW = 1f + .12f * j, grappleW = 1f + .15f * (2 - j);
                    sc[i] = s.roundDamageDealt * strikeW + s.roundSigLanded * .55f + s.roundKnockdownsScored * 15f
                            + s.roundTakedowns * 4.5f * grappleW + s.roundControl * .35f * grappleW;
                }
                float diff = sc[0] - sc[1] + judgeBias[j] * 1.6f + (Rand - .5f) * 2.4f;
                int kdDiff = f[0].roundKnockdownsScored - f[1].roundKnockdownsScored;
                int a = 10, b = 10;
                if (diff > 1.5f) b = (diff > 38f || kdDiff >= 2) ? 8 : 9;
                else if (diff < -1.5f) a = (diff < -38f || kdDiff <= -2) ? 8 : 9;
                card[j * 2] = a; card[j * 2 + 1] = b;
            }
            result ??= new FightResult();
            result.roundCards.Add(card);
            for (int k = 0; k < 6; k++) result.totals[k] += card[k];
        }

        void Decision()
        {
            result ??= new FightResult();
            int winsA = 0, winsB = 0;
            for (int j = 0; j < 3; j++)
            {
                int a = result.totals[j * 2], b = result.totals[j * 2 + 1];
                if (a > b) winsA++; else if (b > a) winsB++;
            }
            int draws = 3 - winsA - winsB;
            if (winsA >= 2 || winsB >= 2)
            {
                int w = winsA >= 2 ? 0 : 1;
                int wj = Mathf.Max(winsA, winsB);
                string type = wj == 3 ? "UNANIMOUS DECISION" : draws == 1 ? "MAJORITY DECISION" : "SPLIT DECISION";
                Finish(w, FightMethod.Decision, type);
            }
            else Finish(-1, FightMethod.Draw, draws == 3 ? "UNANIMOUS DRAW" : "DRAW");
        }

        void Finish(int winner, FightMethod method, string detail)
        {
            if (phase == FightPhase.Over) return;
            result ??= new FightResult();
            result.winner = winner; result.method = method; result.detail = detail;
            result.round = round; result.time = config.roundSeconds - clock;
            phase = FightPhase.Over; phaseTimer = 0;
            var g = ground;
            clinch = null;
            // Build 008: after a tap the hold stays on for a moment (AfterTap lets go); any other end lets go of a hold at once
            bool tapped = method == FightMethod.Submission && hold != null;
            if (!tapped) { ground = null; hold = null; }
            // Build 007: nobody pops from the mat onto their feet any more. Whoever is down when it ends gets up first (WalkOff) and
            // a beaten fighter stays where the last shot left them.
            for (int i = 0; i < 2; i++)
            {
                var s = f[i];
                stepOff[i] = false;
                if (tapped && s.mode == FighterMode.Submission) continue; // both stay in the hold until AfterTap lets go
                if (Stopped && i != winner || s.mode == FighterMode.KO) { s.role = GrappleRole.None; continue; }
                if (Stopped && s.mode == FighterMode.Attack && s.move != null) { s.role = GrappleRole.None; continue; } // the winning shot follows through first (WalkOff)
                StandDown(s, g);
                if (Stopped && i == winner && s.mode == FighterMode.Neutral) SetMode(s, FighterMode.Victory);
            }
            Emit(FightEventType.FightEnd, winner, winner >= 0 ? 1 - winner : -1, text: detail);
        }

        // ------------------------------------------------------------------ between the rounds and after the fight
        /// <summary>Build 007: where a corner waits out the break, in front of its own side of the fence.</summary>
        public static Vector3 CornerSpot(int corner) => new Vector3(corner == 0 ? -2.85f : 2.85f, 0, 0);
        readonly bool[] stepOff = new bool[2];
        readonly Vector3[] offTo = new Vector3[2];
        bool Stopped => result != null && (result.method == FightMethod.KO || result.method == FightMethod.TKO || result.method == FightMethod.Submission);

        /// <summary>The bell: a punch in the air is let go, and whoever is on the mat gets up, the top fighter first.</summary>
        void StandDown(FighterState s, GroundState g)
        {
            stepOff[s.index] = false;
            if (s.mode == FighterMode.Submission) { LetGo(s, g); return; } // Build 008: the bell ends a hold
            bool mat = s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown, top = s.role == GrappleRole.Top;
            if (s.mode == FighterMode.Knockdown) { s.role = GrappleRole.None; return; } // saved by the bell: they finish the fall, then get up (WalkOff)
            if (s.mode == FighterMode.OnBack) { SetMode(s, FighterMode.GetUp, 1.2f); s.offMat = GrappleRole.Bottom; s.role = GrappleRole.None; return; } // Build 012: off the back
            if (mat)
            {
                SetMode(s, FighterMode.GetUp, top ? .8f : 1.5f);
                if (g != null && (top || Stopped)) StepClear(s, g);
                else if (!top) s.modeTime = -.5f; // the other one has to get off first
            }
            else if (s.mode != FighterMode.GetUp) SetMode(s, FighterMode.Neutral);
            s.role = GrappleRole.None;
        }

        /// <summary>Off the fighter on the mat: back out of the guard, or sideways off the mount, whichever has the room.</summary>
        void StepClear(FighterState w, GroundState g)
        {
            Vector3 axis = g.axis, side = CombatGeometry.RightOf(axis);
            bool top = g.top == w.index, mount = g.position == GroundPosition.Mount;
            // where they could go (from the bottom fighter's hips; the head lies along +axis) and how much it costs in looks
            Vector3 hips = f[1 - g.top].pos;
            var spots = top ? new[] { (p: -axis * 1.15f, cost: mount ? .5f : 0f), (p: side * .95f - axis * .15f, cost: mount ? 0f : .3f), (p: -side * .95f - axis * .15f, cost: mount ? 0f : .3f) }
                            : new[] { (p: axis * .95f, cost: 0f), (p: axis * .55f + side * .75f, cost: .2f), (p: axis * .55f - side * .75f, cost: .2f) };
            float best = float.MinValue;
            foreach (var (p, cost) in spots)
            {
                float score = Mathf.Min(WallDistance(hips + p), 1.1f) - cost;
                if (score > best) { best = score; offTo[w.index] = ClampInside(hips + p, CageApothem - .1f); }
            }
            stepOff[w.index] = true;
        }

        /// <summary>Where a fighter who is getting off the mat will stand (the finish camera plans for it).</summary>
        public Vector3 StepsTo(int i) => stepOff[i] ? offTo[i] : f[i].pos;

        /// <summary>One tick of a round break, or after the fight: whoever was on the mat gets up and steps clear of the other one. Then they
        /// walk back to their corners; a winner celebrates instead. (They stood frozen in their last pose until the next round.)</summary>
        void WalkOff(FighterState s)
        {
            var o = Other(s);
            s.modeTime += Dt;
            if (s.mode == FighterMode.Submission) return; // Build 008: still in the hold after the tap (AfterTap lets go)
            if (s.IsDown)
            {
                Integrate(s, Vector3.zero, Dt); Fall(s);
                if (s.mode == FighterMode.Knockdown && !Stopped && s.modeTime > 1.7f) SetMode(s, FighterMode.GetUp, 1.2f);
                return;
            }
            if (s.mode == FighterMode.Attack)
            {
                // the arm used to drop the moment the shot had landed, in the middle of the slow motion
                s.moveTime += Dt; Integrate(s, Vector3.zero, Dt);
                if (s.move == null || s.moveTime >= s.TotalTime) SetMode(s, FighterMode.Neutral);
                return;
            }
            bool rising = s.mode == FighterMode.GetUp, won = phase == FightPhase.Over && result != null && result.winner == s.index;
            Vector3 go = Vector3.zero;
            if (stepOff[s.index])
            {
                Vector3 d = CombatGeometry.Flat(offTo[s.index] - s.pos);
                if (d.magnitude < .1f) stepOff[s.index] = false;
                else if (!rising || s.modeTime > s.modeDuration * .45f) go = d.normalized * Mathf.Min(1.25f, .25f + d.magnitude * 4f);
            }
            else if (s.mode == FighterMode.Neutral && !won && !Stopped) go = ToCorner(s, o);
            Integrate(s, go, Dt);
            if (rising && s.modeTime >= s.modeDuration) SetMode(s, FighterMode.Neutral);
            else if (won && !stepOff[s.index] && s.mode == FighterMode.Neutral &&
                     (Stopped ? s.modeTime > .2f : s.modeTime > 1.2f || CombatGeometry.Flat(o.pos - s.pos).magnitude > 1.25f)) SetMode(s, FighterMode.Victory);
        }

        /// <summary>The walk to the corner: round the other fighter, not through them, and never faster than they already face the way they go.
        /// There they turn to the middle of the cage.</summary>
        Vector3 ToCorner(FighterState s, FighterState o)
        {
            Vector3 d = CombatGeometry.Flat(CornerSpot(s.index) - s.pos);
            float left = d.magnitude;
            bool there = left < .12f;
            Vector3 dir = there ? -s.pos.normalized : d / left;
            Vector3 other = CombatGeometry.Flat(o.pos - s.pos);
            if (!there && other.magnitude < 1.3f && Vector3.Dot(other, dir) > 0f) dir = (dir + CombatGeometry.RightOf(dir) * ((1.3f - other.magnitude) * 2f)).normalized;
            s.yaw = Mathf.MoveTowardsAngle(s.yaw * Mathf.Rad2Deg, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 270f * Dt) * Mathf.Deg2Rad;
            if (there) return Vector3.zero;
            return dir * (Mathf.Min(1.35f, .3f + left * 2.4f) * Mathf.Clamp01(Vector3.Dot(s.Forward, dir) + .25f));
        }

        // ------------------------------------------------------------------ tick
        public void Tick(FighterCommand ca, FighterCommand cb)
        {
            tick++; Frozen = false;
            if (phase == FightPhase.Over)
            {
                AfterTap();
                for (int i = 0; i < 2; i++) WalkOff(f[i]);
                return;
            }
            if (hitstopTicks > 0) { hitstopTicks--; Frozen = true; return; }
            time += Dt;

            if (phase == FightPhase.Intro)
            {
                phaseTimer -= Dt;
                for (int i = 0; i < 2; i++) { f[i].modeTime += Dt; FaceOpponent(f[i], 720); }
                if (phaseTimer <= 0) { phase = FightPhase.Fighting; Emit(FightEventType.Bell); Emit(FightEventType.Callout, text: "FIGHT!"); }
                return;
            }
            if (phase == FightPhase.RoundBreak)
            {
                phaseTimer -= Dt;
                for (int i = 0; i < 2; i++) WalkOff(f[i]);
                DoctorBreakTick(); // Build 014: the doctor in the corner
                if (phase == FightPhase.Over) return;
                if (phaseTimer <= 0 && !DoctorHoldsBreak) StartRound(round + 1);
                return;
            }
            if (phase == FightPhase.Doctor) { DoctorTick(); return; } // Build 014: time out for the doctor

            if (!Training)
            {
                clock -= Dt;
                if (clock <= 0) { clock = 0; EndRound(); return; }
            }
            else clock += Dt;

            Step(f[0], ca, f[1]);
            Step(f[1], cb, f[0]);
            LessonStep();
            SchoolStep(); // Build 018
            if (dragLeft > 0f) dragLeft -= Dt; // Build 012: the moment in which the one getting up can be dragged back down

            if (hold != null) HoldStep();
            else if (clinch != null) ClinchStep();
            else if (ground != null) GroundStep();
            else
            {
                Separate();
                for (int i = 0; i < 2; i++) ClampToCage(f[i]);
            }

            // Both traces are evaluated before either hit is applied, so true trades are possible and order never matters.
            Vector3 pa = default, pb = default;
            bool hitA = TraceStrike(f[0], f[1], ref pa);
            bool hitB = TraceStrike(f[1], f[0], ref pb);
            if (hitA) ApplyStrike(f[0], f[1], pa);
            if (hitB) ApplyStrike(f[1], f[0], pb);
            if (!Training) FaceTick(); // Build 011: cuts bleed, the flush of the last shots fades

            CheckFinish();
            DoctorWatch(); // Build 014: a bad cut or a shut eye: the referee calls time at the next break in the action
            blockPrev[0] = ca.block; blockPrev[1] = cb.block;
            lowGuardPrev[0] = ca.block && ca.level; lowGuardPrev[1] = cb.block && cb.level;
        }

        void SetMode(FighterState s, FighterMode m, float duration = 0)
        {
            bool mat = s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown && (s.rolling || s.modeTime > s.modeDuration * .6f);
            s.offMat = mat && (m == FighterMode.KO || m == FighterMode.GetUp) ? s.role : GrappleRole.None;
            s.downed = s.rolling = false;
            s.mode = m; s.modeTime = 0; s.modeDuration = duration;
            if (m != FighterMode.Attack) { s.move = null; s.tipValid = false; }
            if (m != FighterMode.Neutral) s.guard = GuardLevel.None;
        }

        void Step(FighterState s, FighterCommand c, FighterState o)
        {
            if (config.standAndBang) c.grapple = false; // Build 010: STAND & BANG, no clinch and no takedowns
            LessonCommand(s, ref c);
            s.modeTime += Dt;
            s.blockHeld = c.block;
            s.strikeHeldNow = HeldFor(c, s.moveButton);
            s.counterWindow = Mathf.Max(0, s.counterWindow - Dt);
            s.grappleCooldown = Mathf.Max(0, s.grappleCooldown - Dt);
            s.comboWindow = Mathf.Max(0, s.comboWindow - Dt);
            s.subCooldown = Mathf.Max(0, s.subCooldown - Dt); neckWindow[s.index] = Mathf.Max(0, neckWindow[s.index] - Dt);
            if (s.bufferTime > 0) { s.bufferTime -= Dt; if (s.bufferTime <= 0) s.buffer = ActionRequest.None; }
            if (s.mode != FighterMode.Hitstun) s.daze = Mathf.Max(0, s.daze - 7f * Dt);
            s.feintWindow = Mathf.Max(0f, s.feintWindow - Dt); // Build 019
            if (s.groundUnansweredTimer > 0) { s.groundUnansweredTimer -= Dt; if (s.groundUnansweredTimer <= 0) s.groundUnanswered = 0; }
            if (s.comboWindow <= 0 && s.stats.combo > 0) { s.stats.combo = 0; comboSeq[s.index] = ""; }

            // stamina
            float regen = s.mode == FighterMode.Neutral ? (s.guard != GuardLevel.None ? 4.5f : 11f) : 2.5f;
            if (Training && config.drill != TrainingDrill.Sparring) regen *= 1.8f;
            s.stamina = Mathf.Min(s.maxStamina, s.stamina + regen * (s.def != null ? s.def.cardio : 1f) * Dt);
            if (Training)
            {
                s.hp = Mathf.Min(100, s.hp + (config.drill == TrainingDrill.Sparring ? 1.5f : 6f) * Dt);
                s.maxStamina = Mathf.Min(100, s.maxStamina + 2f * Dt);
            }

            if (c.move.y < -.5f) retreatHeld[s.index] += Dt; else retreatHeld[s.index] = 0;
            // Build 010: rushing in (the stick full forward), the level dip (LEVEL held on its own, in range), the moment after a miss
            // when HOOK spins, the guard worn down by shots that switch levels, and the body coming down from a leap that was cut short
            bool rushing = c.move.y > .82f && Mathf.Abs(c.move.x) < .55f && s.mode == FighterMode.Neutral && !c.block;
            // the rush holds for .15 s once the stick comes back, so KICK or CROSS pressed as it is let go still leaps (the CPU let go in the
            // same tick it pressed, and the rush had run out before the button was read: no CPU ever leapt), then runs out quickly
            if (rushing) { s.rush += Dt; s.rushHold = .15f; }
            else if (s.rushHold > 0f && s.mode == FighterMode.Neutral) s.rushHold -= Dt;
            else { s.rush = Mathf.Max(0f, s.rush - 3f * Dt); s.rushHold = 0f; }
            bool dipping = c.dip && !c.block && s.mode == FighterMode.Neutral && Distance < 2.4f;
            s.crouch = Mathf.MoveTowards(s.crouch, dipping ? 1f : 0f, Dt / .12f);
            s.spinWindow = Mathf.Max(0f, s.spinWindow - Dt);
            s.guardWear = Mathf.Max(0f, s.guardWear - .45f * Dt);
            if (s.mode != FighterMode.Attack) s.air = Mathf.MoveTowards(s.air, 0f, 2.5f * Dt);

            UpdateMode(s, o);
            if (hold != null && s.mode == FighterMode.Submission) { HoldInput(s, c, o); return; }
            if (clinch != null && (s.mode == FighterMode.Clinch)) { ClinchInput(s, c, o); return; }
            if (ground != null && (s.mode == FighterMode.Ground)) { GroundInput(s, c, o); return; }
            if (s.mode == FighterMode.OnBack) { OnBackInput(s, c, o); return; } // Build 012
            if (s.mode == FighterMode.GetUp && c.grapple && CanDrag(s)) { DragDown(s, o); return; } // Build 012: he is getting up: GRAB drags him back down
            if (s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO || s.mode == FighterMode.Takedown ||
                s.mode == FighterMode.GetUp || s.mode == FighterMode.Victory || s.mode == FighterMode.Submission)
            {
                Integrate(s, Vector3.zero, Dt);
                if (s.IsDown) Fall(s);
                return;
            }

            if (FollowUp(s, c, o)) return; // Build 018: a punch at a downed fighter jumps on him
            HandleCommand(s, c, o);
            Locomotion(s, c, o);
        }

        void UpdateMode(FighterState s, FighterState o)
        {
            switch (s.mode)
            {
                case FighterMode.Attack:
                    UpdateAttack(s, o);
                    break;
                case FighterMode.Slip:
                case FighterMode.Check:
                case FighterMode.Hitstun:
                case FighterMode.Blockstun:
                case FighterMode.Stuffed:
                case FighterMode.GetUp:
                    if (s.modeTime >= s.modeDuration) SetMode(s, FighterMode.Neutral);
                    break;
                case FighterMode.Sprawl:
                    if (s.modeTime >= s.modeDuration) SetMode(s, FighterMode.Neutral);
                    break;
                case FighterMode.ClinchEntry:
                    if (s.modeTime >= s.modeDuration) ResolveClinchEntry(s, o);
                    break;
                case FighterMode.Shoot:
                    UpdateShoot(s, o);
                    break;
                case FighterMode.Takedown:
                    if (s.modeTime >= s.modeDuration) SetMode(s, FighterMode.Ground);
                    break;
                case FighterMode.Knockdown:
                    if (s.modeTime >= s.modeDuration) { SetMode(s, FighterMode.GetUp, .85f); s.daze = 35; }
                    break;
            }
        }

        // ------------------------------------------------------------------ commands
        static ActionRequest Translate(in FighterCommand c)
        {
            if (c.lowKick && c.block) return ActionRequest.Check;
            if (c.grapple) return ActionRequest.Grapple;
            if (c.jab) return ActionRequest.Jab;
            if (c.cross) return ActionRequest.Cross;
            if (c.hook) return ActionRequest.Hook;
            if (c.uppercut) return ActionRequest.Uppercut;
            if (c.kick) return ActionRequest.Kick;
            if (c.lowKick) return ActionRequest.LowKick;
            if (c.slip) return ActionRequest.Slip;
            return ActionRequest.None;
        }

        public MoveDef ResolveMove(ActionRequest r, bool level)
        {
            switch (r)
            {
                case ActionRequest.Jab: return data.Move(level ? "body_jab" : "jab");
                case ActionRequest.Cross: return data.Move(level ? "body_cross" : "cross");
                case ActionRequest.Hook: return data.Move(level ? "body_hook" : "hook");
                case ActionRequest.Uppercut: return data.Move(level ? "rear_body_hook" : "uppercut");
                case ActionRequest.Kick: return data.Move(level ? "head_kick" : "body_kick");
                case ActionRequest.LowKick: return data.Move("low_kick");
            }
            return null;
        }

        /// <summary>Build 016: LEVEL + LOW KICK: the calf kick, for who has learned it.</summary>
        bool CalfKick(FighterState s, ActionRequest req, bool level) => !DebugNo016 && req == ActionRequest.LowKick && level && Knows(s, "calf_kick") && data.Move("calf_kick") != null;

        void HandleCommand(FighterState s, in FighterCommand c, FighterState o)
        {
            int i = s.index;
            bool blockEdge = c.block && !blockPrev[i];
            bool lowGuardEdge = c.block && c.level && !lowGuardPrev[i];
            if (blockEdge) { parryArmed[i] = time - blockReleased[i] > .22f; blockPressed[i] = time; }
            if (!c.block && blockPrev[i]) blockReleased[i] = time;
            // a slip can still be steered for its first few frames (a flick on the SLIP button picks the side after the press)
            if (c.slipSteer != 0 && s.mode == FighterMode.Slip && s.modeTime < .09f) s.slipSide = c.slipSteer;
            PivotStep(s); // Build 017: off the fence

            if (c.switchStance && s.mode == FighterMode.Neutral)
            {
                s.stance = s.stance == Stance.Orthodox ? Stance.Southpaw : Stance.Orthodox;
                Emit(FightEventType.StanceSwitch, i, text: s.stance == Stance.Orthodox ? "ORTHODOX" : "SOUTHPAW");
            }

            // Feint: tap block during the first part of a strike's windup to cancel it.
            if (s.mode == FighterMode.Attack && blockEdge && s.move != null && s.move.Context == MoveContext.Stand && s.moveTime < s.Startup * .65f)
            {
                s.stamina = Mathf.Min(s.maxStamina, s.stamina + s.move.stamina * .5f);
                s.stats.feints++;
                s.stats.thrown = Mathf.Max(0, s.stats.thrown - 1);
                Emit(FightEventType.Feint, i, o.index, s.move);
                SetMode(s, FighterMode.Neutral);
                s.feintWindow = FeintWindow; // Build 019: KICK now is the question mark kick
            }

            // Build 008: SUB (the kick) on a head that came in low and was stopped: the guillotine
            // Build 016: with LEVEL held it is the D'Arce (the same front headlock, the arm threaded under his)
            if (c.kick) { var neck = SubFor(s, c.level); if (Shape(neck) == SubHold.Guillotine && neck != SubHold.None) { StartHold(s, o, neck, true); return; } }

            // Sprawl reacts to a visible level change.
            if (o.mode == FighterMode.Shoot && (c.grapple || lowGuardEdge) && CanReact(s))
            {
                SetMode(s, FighterMode.Sprawl, .62f);
                s.stamina = Mathf.Max(0, s.stamina - 5);
                return;
            }

            var req = Translate(c);
            bool level = c.level;
            if (req != ActionRequest.None)
            {
                if (!TryExecute(s, o, req, level, c))
                {
                    if (IsBufferable(s)) { s.buffer = req; s.bufferLevel = level; s.bufferTime = .22f; }
                }
            }
            else if (s.buffer != ActionRequest.None)
            {
                var b = s.buffer;
                if (TryExecute(s, o, b, s.bufferLevel, c)) s.buffer = ActionRequest.None;
            }

            if (s.mode == FighterMode.Neutral)
            {
                var g = c.block ? (c.level ? GuardLevel.Low : GuardLevel.High) : GuardLevel.None;
                if (g != GuardLevel.None && s.guard == GuardLevel.None) guardStart[i] = time;
                s.guard = g;
            }
        }

        static bool CanReact(FighterState s)
            => s.mode == FighterMode.Neutral || (s.mode == FighterMode.Attack && s.InRecovery);

        static bool IsBufferable(FighterState s)
            => s.mode == FighterMode.Attack || s.mode == FighterMode.Slip || s.mode == FighterMode.Check ||
               s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun || s.mode == FighterMode.GetUp;

        bool TryExecute(FighterState s, FighterState o, ActionRequest req, bool level, in FighterCommand c)
        {
            bool neutral = s.mode == FighterMode.Neutral;
            switch (req)
            {
                case ActionRequest.Slip:
                    if (!neutral) return false;
                    int side = c.slipSide != 0 ? c.slipSide : (c.move.y < -.4f ? 2 : (Mathf.Abs(c.move.x) > .3f ? (int)Mathf.Sign(c.move.x) : (int)s.LeadSide));
                    s.slipSide = side;
                    SetMode(s, FighterMode.Slip, .36f / SpeedMult(s, false));
                    StartPivot(s, o, side); // Build 017: backed onto the fence, a slip to the side pivots off it
                    s.slipReach = SlipReach(s, o); // Build 011: late against a shot from the side of a closing eye, now and then
                    s.stamina = Mathf.Max(0, s.stamina - 3.5f);
                    return true;
                case ActionRequest.Check:
                    if (!neutral) return false;
                    SetMode(s, FighterMode.Check, .44f);
                    s.stamina = Mathf.Max(0, s.stamina - 3f);
                    return true;
                case ActionRequest.Grapple:
                    if (!neutral) return false;
                    return StartGrapple(s, o, level);
            }

            // Build 010: the leaps, the knee into the shot and the spin come before the ordinary strike the button means
            var special = Special(s, o, req, level, neutral);
            if (special != null) { s.moveButton = req; return StartMove(s, o, special); }
            var move = CalfKick(s, req, level) ? data.Move("calf_kick") : ResolveMove(req, level); // Build 016
            if (move == null) return false;
            if (neutral) { s.moveButton = req; return StartMove(s, o, move); }
            // Combo route: cancel recovery into a listed follow-up. On contact it is immediate; on a whiff only late in recovery.
            if (s.mode == FighterMode.Attack && s.move != null && s.InRecovery && Array.IndexOf(s.move.chainsTo, move.id == "calf_kick" ? "low_kick" : move.id) >= 0)
            {
                float recT = (s.moveTime - s.ActiveEnd) / Mathf.Max(.001f, s.TotalTime - s.ActiveEnd);
                bool landed = s.moveContact;
                if (landed || recT > .7f)
                {
                    s.moveButton = req;
                    if (!StartMove(s, o, move)) return false;
                    if (landed && !Off(Debug010.FastFollow)) s.moveScale *= .88f; // Build 010: a follow-up off a punch that landed comes faster
                    return true;
                }
            }
            return false;
        }

        /// <summary>Build 010: the strikes that are not on a button of their own (null = none of them now). Rushing in (the stick held full forward
        /// for RushMin): KICK is the flying knee, CROSS the superman punch. KICK as the other one shoots, or dips for it, in range: a knee into it.
        /// HOOK straight after a kick or a hook missed, even out of the recovery: the spinning back fist.</summary>
        MoveDef Special(FighterState s, FighterState o, ActionRequest req, bool level, bool neutral)
        {
            float d = Distance;
            // Build 019: KICK with the stick held back: the teep (it meets a shot, a rush or a leap before the knee would)
            if (req == ActionRequest.Kick && !level && neutral && retreatHeld[s.index] > 0f && d > .7f && d < 2.2f && Knows(s, "teep")) return data.Move("teep");
            // Build 019: KICK straight after a feint: the question mark kick (it looks like the body kick until it turns over)
            if (req == ActionRequest.Kick && !level && neutral && s.feintWindow > 0f && s.rush < RushMin && Knows(s, "question_mark_kick")) { s.feintWindow = 0f; return data.Move("question_mark_kick"); }
            if (req == ActionRequest.Kick && !level && neutral)
            {
                bool shot = o.mode == FighterMode.Shoot && o.modeTime < .45f || o.mode == FighterMode.Neutral && o.crouch > .55f;
                if (shot && d < 1.6f && Knows(s, "shot_knee")) return data.Move("shot_knee"); // Build 013: only the moves the fighter has learned
                if (s.rush >= RushMin && d > .95f && d < 2.6f && Knows(s, "flying_knee")) return data.Move("flying_knee");
            }
            if (req == ActionRequest.Cross && !level && neutral && s.rush >= RushMin && d > 1.0f && d < 2.4f && Knows(s, "superman_punch")) return data.Move("superman_punch");
            if (req == ActionRequest.Hook && !level && s.spinWindow > 0f && d < 1.9f && Knows(s, "spinning_backfist") &&
                (neutral || s.mode == FighterMode.Attack && s.move != null && s.InRecovery && !s.moveContact && s.move.Path != StrikePath.Spin))
                return data.Move("spinning_backfist");
            // Build 016: KICK straight after a miss: the spinning back kick
            if (!DebugNo016 && req == ActionRequest.Kick && !level && s.spinWindow > 0f && d < 2.0f && Knows(s, "spinning_back_kick") &&
                (neutral || s.mode == FighterMode.Attack && s.move != null && s.InRecovery && !s.moveContact && s.move.id != "spinning_back_kick" && s.move.Path != StrikePath.Spin))
                return data.Move("spinning_back_kick");
            return null;
        }

        /// <summary>Tests: scales every flash roll (0 = none happen, while their odds are still added up in <see cref="DebugFlashOdds"/>).</summary>
        public static float DebugFlashScale = 1f;
        /// <summary>Tests: the odds of all flash rolls so far, added up (the expected number of flash knockouts), and by kind of shot:
        /// 0 timed to perfection (a knee into the shot, a perfect counter, a leap or spin), 1 a loaded punch, 2 (not used since the plain
        /// counters stopped rolling), 3 the knee to the head in the clinch.</summary>
        public float DebugFlashOdds;
        public readonly float[] DebugFlashOddsBy = new float[4];

        /// <summary>Build 010: the flash roll of a clean head shot (tier: how well timed it was, 0 = not at all). True if it ended the
        /// exchange: knocked out, or a flash knockdown at the same odds.</summary>
        bool FlashRoll(FighterState s, FighterState o, MoveDef m, float tier, bool intoShot, int kind)
        {
            float p = tier > 0f ? FlashChance(o, m, true, intoShot, tier) : 0f;
            if (p <= 0f) return false;
            int learned = MoveBook.IndexOf(m.id);
            if (learned >= 0) p *= MoveBook.Flash(MoveBook.Level(s.def, learned)); // Build 013: a level 3 knee puts them out more often than a level 1
            DebugFlashOdds += p; DebugFlashOddsBy[kind] += p;
            p *= DebugFlashScale;
            float roll = Rand;
            if (roll < p) { KnockOut(s, o, FightMethod.KO, true); return true; }
            if (roll < 2f * p) { s.stats.flashDowns++; Knockdown(s, o, "FLASH KNOCKDOWN!"); return true; }
            return false;
        }

        /// <summary>Build 010: the strikes Special throws.</summary>
        public static bool IsSpecial(MoveDef m) =>
            m != null && (m.id == "flying_knee" || m.id == "superman_punch" || m.id == "spinning_backfist" || m.id == "shot_knee" || m.id == "spinning_back_kick");

        /// <summary>Build 010: how close a leap carries the one who throws it (m at scale 1; 0 = not a leap).</summary>
        static float LeapStop(MoveDef m) => m == null ? 0f : m.id == "flying_knee" ? .62f : m.id == "superman_punch" ? .80f : 0f;

        /// <summary>Build 010: the chin, weaker after every knockdown (down to 55% of what it was).</summary>
        float Chin(FighterState o) => (o.def != null ? o.def.chin : 1f) * (Off(Debug010.Chin) ? 1f : Mathf.Max(.6f, 1f - .10f * o.knockdownsTotal));

        /// <summary>Tests: parts of Build 010's harder hitting that can be switched off, to measure what each one does to how fights end.</summary>
        // ---- Build 016: weight in the hits
        /// <summary>Tests: Build 016's rules off (the planted bonus, the leg that goes, the rocked call), to compare with Build 015.</summary>
        public static bool DebugNo016;
        /// <summary>Build 019: a teep that meets him coming in: how long he is stood up, and the extra shove back (m/s).</summary>
        /// <summary>Build 019: how long after a feint KICK is the question mark kick, and how far into its windup it still looks like the body kick.</summary>
        public const float FeintWindow = .45f, QuestionMarkTurn = .6f;
        public static bool Disguised(FighterState s) => s.move != null && s.move.id == "question_mark_kick" && s.moveTime < s.Startup * QuestionMarkTurn;
        public const float TeepStopStun = .55f, TeepStopPush = 1.6f, TeepPush = 2.1f;
        public const float RockedAt = 62f, LegGoneAt = 70f;
        readonly float[] rockCalledAt = { -99f, -99f };
        bool legGone;
        /// <summary>Build 016: a stand-up strike thrown with the feet planted hits 8% harder; one thrown on the run (over 1.4 m/s) 7% softer.
        /// The leaps and spins are thrown on the move by design and keep their own numbers.</summary>
        public float Planted(FighterState s, MoveDef m)
        {
            if (DebugNo016 || m == null || m.Context != MoveContext.Stand || IsSpecial(m)) return 1f;
            float speed = CombatGeometry.Flat(s.vel).magnitude;
            return speed < .35f ? 1.08f : speed > 1.4f ? .93f : 1f;
        }

        [System.Flags] public enum Debug010 { None = 0, ComboDaze = 1, Chin = 2, GuardWear = 4, Bonuses = 8, FastFollow = 16, All = 31 }
        public static Debug010 DebugOff;
        static bool Off(Debug010 part) => (DebugOff & part) != 0;

        /// <summary>Build 010: KO MODE makes every shot hurt more.</summary>
        float KoBoost => config.koMode ? 1.35f : 1f;

        /// <summary>Build 010: what a clean head shot does to the daze for its place in a run of clean hits: the third finishes the combo
        /// (+40%), after the fourth they run out of steam.</summary>
        static float ComboDaze(int n) => n == 2 ? 1.05f : n == 3 ? 1.3f : n == 4 ? 1.1f : n == 5 ? .85f : n >= 6 ? .70f : 1f;

        /// <summary>Build 010 flash knockout: the chance this clean shot to the head ends the fight on the spot (0 if it was not well timed).
        /// The same chance again is a flash knockdown.</summary>
        public float FlashChance(FighterState o, MoveDef m, bool timed, bool intoShot, float scale = 1f)
        {
            if (Training || m == null || m.Level != StrikeLevel.Head || !timed) return 0f;
            var r = data.rules;
            bool knee = m.Path == StrikePath.Knee;
            float p = intoShot && knee ? r.flashShotKnee : m.id == "up_kick" ? (intoShot ? r.flashUpKick : r.flashUpKick * .3f) // Build 012: he dived onto it
                    : IsSpecial(m) ? r.flashSpecial : m.IsKick || knee ? r.flashKick : r.flashPunch;
            if (m.id == "jab" || m.id == "short_punch") p *= .35f; // a jab hardly ever switches the lights off
            p *= scale;
            p *= 1f + .8f * (1f - o.stamina / Mathf.Max(1f, o.maxStamina)); // tired fighters go out easier
            p *= 1f + .5f * Mathf.Clamp01(o.daze / 100f);                   // and hurt ones
            p *= 1f + .35f * o.knockdownsTotal;                             // and those who have been down
            if (config.koMode) p *= 1.6f;
            return Mathf.Min(p, r.flashCap * (config.koMode ? 1.4f : 1f));
        }

        float SpeedMult(FighterState s, bool kick)
        {
            float m = s.def != null ? s.def.speed : 1;
            m *= kick ? s.style.kickSpeed : s.style.punchSpeed;
            if (s.stamina < 15) m /= 1.22f;
            if (kick && s.legDamage > 50) m /= 1.1f;
            return Mathf.Max(.5f, m);
        }

        bool StartMove(FighterState s, FighterState o, MoveDef m)
        {
            if (s.stamina < m.stamina * .5f) { if (s.index == 0) Emit(FightEventType.Callout, 0, text: "GASSED"); return false; }
            s.stamina = Mathf.Max(0, s.stamina - m.stamina);
            s.move = m; s.moveTime = 0; s.moveScale = 1f / SpeedMult(s, m.IsKick);
            s.hitConsumed = false; s.moveContact = false; s.tipValid = false; s.moveInstance++;
            s.mode = FighterMode.Attack; s.modeTime = 0; s.modeDuration = s.TotalTime; s.guard = GuardLevel.None;
            s.power = 0; s.chargeLag = 0;
            s.chargeHold = m.Context == MoveContext.Stand && !m.IsKick ? 0f : -1f;
            s.repeatMult = 1f; s.stumbling = false;
            if (IsSpecial(m))
            {
                s.chargeHold = -1f; // Build 010: leaps and spins are thrown, not loaded
                s.stats.specials++;
                if (m.id == "flying_knee")
                {
                    if (time - s.lastKneeTime < 2.5f) { s.moveScale *= 1.3f; s.repeatMult = .7f; } // a second one straight after: slower and weaker
                    s.lastKneeTime = time;
                }
            }
            if (m.Context == MoveContext.Stand) AimAt(s, o, 1f);
            s.stats.thrown++;
            if (lessonMove != null && m.id == lessonMove) s.stats.lessonThrown++; // Build 013
            return true;
        }

        /// <summary>Aim toward the hurtbox for the move's level, limited to a cone in front of the attacker.</summary>
        void AimAt(FighterState s, FighterState o, float blend)
        {
            var m = s.move;
            Vector3 target = CombatGeometry.TargetPoint(o, m.Level);
            float side = CombatGeometry.LimbSide(s, m.Limb);
            Vector3 origin = m.IsKick ? CombatGeometry.Hip(s, side) : CombatGeometry.Shoulder(s, side);
            Vector3 dir = CombatGeometry.Flat(target - origin);
            if (m.Path == StrikePath.Hook || m.Path == StrikePath.Roundhouse || m.Path == StrikePath.LowKick || m.Path == StrikePath.Spin) // arcs aim from the hips; straights and uppercuts from the shoulder
                dir = CombatGeometry.Flat(target - s.pos);
            if (dir.sqrMagnitude < 1e-4f) dir = s.Forward;
            dir.Normalize();
            float ang = Vector3.SignedAngle(s.Forward, dir, Vector3.up);
            dir = CombatGeometry.Rotate(s.Forward, Mathf.Clamp(ang, -30f, 30f));
            // Close targets cap the extension so the fist stops on the target (jammed shot) instead of passing through it.
            bool arc = m.Path != StrikePath.Straight && m.Path != StrikePath.ShortPunch;
            float surface = (m.Level == StrikeLevel.Head ? CombatGeometry.HeadRadius : m.Level == StrikeLevel.Body ? CombatGeometry.ChestRadius : CombatGeometry.LegRadius) * o.Scale * .55f;
            float limit = (arc ? CombatGeometry.Flat(target - origin).magnitude + .04f : (target - origin).magnitude) - surface;
            s.reachLimit = Mathf.Max(.25f, limit);
            if (blend >= 1f || s.aimDir.sqrMagnitude < .01f) { s.aimDir = dir; s.aimHeight = target.y; }
            else
            {
                s.aimDir = Vector3.RotateTowards(s.aimDir, dir, blend, 0).normalized;
                s.aimHeight = Mathf.MoveTowards(s.aimHeight, target.y, 1.3f * Dt);
            }
        }

        void UpdateAttack(FighterState s, FighterState o)
        {
            if (s.move == null) { SetMode(s, FighterMode.Neutral); return; }
            float prev = s.moveTime;
            s.moveTime += ChargeStep(s, o);
            // Build 010: a leap leaves the mat a third of the way into the windup, is highest as it lands and comes down early in the recovery
            float jump = s.move.id == "flying_knee" ? .40f : s.move.id == "superman_punch" ? .14f : 0f;
            if (jump > 0f)
            {
                float su = Mathf.Max(.02f, s.Startup), t0 = .30f * su, t1 = 1.75f * su;
                s.air = jump * s.Scale * Mathf.Sin(Mathf.Clamp01((s.moveTime - t0) / (t1 - t0)) * Mathf.PI);
            }
            else s.air = Mathf.MoveTowards(s.air, 0f, 2.5f * Dt);
            if (s.move.Context == MoveContext.Stand && s.moveTime < s.Startup)
                AimAt(s, o, 40f * Mathf.Deg2Rad * Dt); // limited tracking: slipping during windup still makes it miss
            if (prev < s.ActiveEnd && s.moveTime >= s.ActiveEnd && !s.hitConsumed && s.move.Context == MoveContext.Stand)
            {
                if (s.power > 0f) s.chargeLag = -(s.TotalTime - s.ActiveEnd) * .55f * s.power; // a loaded miss leaves him hanging
                if (o.mode == FighterMode.Slip)
                {
                    o.stats.evaded++; o.counterWindow = .45f;
                    Emit(FightEventType.Evaded, s.index, o.index, s.move, text: o.slipSide == 2 ? "PULLED BACK" : "SLIPPED");
                }
                else Emit(FightEventType.Whiff, s.index, o.index, s.move);
                s.stats.combo = 0; comboSeq[s.index] = "";
                // Build 010: a leap that misses leaves him stumbling, open; a kick or hook that misses can spin on into the back fist
                if (LeapStop(s.move) > 0f) { s.chargeLag = -(s.TotalTime - s.ActiveEnd) * .7f; s.stumbling = true; }
                if (s.move.IsKick && s.move.Path != StrikePath.Knee || s.move.Path == StrikePath.Hook) s.spinWindow = .6f;
            }
            if (s.moveTime >= s.TotalTime)
            {
                s.lastMove = s.move;
                s.comboWindow = .5f;
                SetMode(s, FighterMode.Neutral);
            }
        }

        static bool HeldFor(in FighterCommand c, ActionRequest r) => r switch
        {
            ActionRequest.Jab => c.jabHeld, ActionRequest.Cross => c.crossHeld,
            ActionRequest.Hook => c.hookHeld, ActionRequest.Uppercut => c.uppercutHeld,
            _ => false
        };

        public static float PowerOf(float hold) => Mathf.Lerp(.35f, 1f, Mathf.Clamp01((hold - PowerThreshold) / (MaxCharge - PowerThreshold)));

        /// <summary>How far the move clock advances this tick: hold-to-charge (creep, then hold the cocked punch), the
        /// windup a tapped punch borrowed paid back at double speed, and the drag of a loaded punch that missed.</summary>
        float ChargeStep(FighterState s, FighterState o)
        {
            if (s.chargeHold < 0f)
            {
                if (s.chargeLag > 0f && s.moveTime < s.Startup) { float pay = Mathf.Min(s.chargeLag, Dt); s.chargeLag -= pay; return Dt + pay; }
                if (s.chargeLag < 0f && s.moveTime >= s.ActiveEnd) { s.chargeLag = Mathf.Min(0f, s.chargeLag + Dt * .55f); return Dt * .45f; }
                return Dt;
            }
            if (s.strikeHeldNow && s.chargeHold < MaxCharge)
            {
                s.chargeHold += Dt;
                if (s.moveTime < s.Startup * ChargeGate) return Dt;              // still winding up normally
                if (s.chargeHold < PowerThreshold) { s.chargeLag += Dt * .75f; return Dt * .25f; } // a tap or a hold? creep
                s.power = PowerOf(s.chargeHold);
                return 0f;                                                        // loaded: hold the cocked punch
            }
            bool loaded = s.chargeHold >= PowerThreshold;
            s.chargeHold = -1f;
            if (!loaded) { s.power = 0f; return Dt; }
            s.chargeLag = 0f;
            s.power = Mathf.Max(s.power, PowerOf(PowerThreshold));
            s.stamina = Mathf.Max(0, s.stamina - s.move.stamina * .9f * s.power);
            Emit(FightEventType.PowerShot, s.index, o.index, s.move, s.power);
            return Dt;
        }

        // ------------------------------------------------------------------ movement
        void Locomotion(FighterState s, in FighterCommand c, FighterState o)
        {
            Vector3 toward = CombatGeometry.Flat(o.pos - s.pos);
            if (toward.sqrMagnitude < 1e-4f) toward = s.Forward;
            toward.Normalize();
            Vector3 side = CombatGeometry.RightOf(toward);
            float legPenalty = 1f - Mathf.Clamp01(s.legDamage / 100f) * .40f;
            float foot = s.style.footSpeed * legPenalty;
            Vector3 desired = Vector3.zero;
            bool canWalk = s.mode == FighterMode.Neutral || (s.mode == FighterMode.Attack && s.move != null);
            if (canWalk)
            {
                Vector2 mv = Vector2.ClampMagnitude(c.move, 1);
                float fwd = mv.y >= 0 ? 1.95f : 1.55f;
                if (s.rush > .08f && mv.y > .82f && s.mode == FighterMode.Neutral) { fwd = 2.6f; s.stamina = Mathf.Max(0f, s.stamina - 2f * Dt); } // Build 010: rushing in
                desired = (toward * (mv.y * fwd) + side * (mv.x * 1.75f)) * foot;
                if (s.mode == FighterMode.Neutral && s.guard != GuardLevel.None) desired *= .62f;
                if (s.mode == FighterMode.Attack) desired *= .28f;
            }
            if (s.mode == FighterMode.Shoot) desired = Vector3.zero; // shoot drives itself
            Integrate(s, desired, Dt);

            // strike lunge
            if (s.mode == FighterMode.Attack && s.move != null && s.moveTime < s.Startup && s.move.Context == MoveContext.Stand)
            {
                float d = CombatGeometry.Flat(o.pos - s.pos).magnitude, stop = LeapStop(s.move) * s.Scale;
                if (stop > 0f)
                {
                    // Build 010: a leap closes the distance itself, arriving with the strike (at most 5.5 m/s: about 1.7 m in a flying knee)
                    float left = Mathf.Max(Dt, s.Startup - s.moveTime), go = Mathf.Min((d - stop) * Dt / left, 5.5f * s.Scale * Dt);
                    if (go > 0f) s.pos += s.aimDir * go;
                }
                else if (d > .70f) s.pos += s.aimDir * (s.move.lunge / Mathf.Max(.02f, s.Startup)) * Dt;
            }

            float turn;
            switch (s.mode)
            {
                case FighterMode.Neutral: turn = s.guard != GuardLevel.None ? 420 : 720; break;
                case FighterMode.Attack: turn = s.InStartup ? 160 : 80; break;
                case FighterMode.Hitstun: turn = 140; break;
                case FighterMode.Shoot: turn = 120; break;
                default: turn = 300; break;
            }
            FaceOpponent(s, turn);
        }

        void Integrate(FighterState s, Vector3 desired, float dt)
        {
            float rate = desired.sqrMagnitude > s.vel.sqrMagnitude ? 11f : 15f;
            s.vel = Vector3.MoveTowards(s.vel, desired, rate * dt);
            s.pos += s.vel * dt;
            s.pos.y = 0;
        }

        void FaceOpponent(FighterState s, float degPerSec)
        {
            var o = Other(s);
            Vector3 d = CombatGeometry.Flat(o.pos - s.pos);
            if (d.sqrMagnitude < 1e-4f) return;
            float target = Mathf.Atan2(d.x, d.z);
            s.yaw = Mathf.MoveTowardsAngle(s.yaw * Mathf.Rad2Deg, target * Mathf.Rad2Deg, degPerSec * Dt) * Mathf.Deg2Rad;
        }

        void Separate()
        {
            var a = f[0]; var b = f[1];
            Vector3 d = CombatGeometry.Flat(b.pos - a.pos);
            float dist = d.magnitude, min = .60f * (a.Scale + b.Scale) * .5f;
            bool aDown = a.IsDown || a.mode == FighterMode.OnBack, bDown = b.IsDown || b.mode == FighterMode.OnBack; // Build 012: on his back, feet up
            bool down = aDown != bDown;
            if (down) min *= a.mode == FighterMode.OnBack || b.mode == FighterMode.OnBack ? 1.85f : 1.6f; // Build 007: the one standing stays off the legs of the one lying there, who doesn't slide (Build 012: in front of the raised feet)
            if (dist < min)
            {
                Vector3 n = dist > 1e-4f ? d / dist : a.Forward;
                float push = Mathf.Min((min - dist) * .5f, (down ? .9f : 3f) * Dt); // soft: never snaps bodies apart (and off a fallen fighter's legs at a step's pace, not a shove of 30 cm)
                a.pos -= n * (down ? aDown ? 0 : push * 2 : push); b.pos += n * (down ? bDown ? 0 : push * 2 : push);
                float va = Vector3.Dot(a.vel, n), vb = Vector3.Dot(b.vel, n);
                if (va > 0) a.vel -= n * va;
                if (vb < 0) b.vel -= n * vb;
            }
        }

        public static Vector3 WallNormal(int i)
        {
            float ang = (i + .5f) * Mathf.PI / 4f;
            return new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang));
        }

        public static float WallDistance(Vector3 p, float apothem = CageApothem)
        {
            float best = float.MaxValue;
            for (int i = 0; i < 8; i++) best = Mathf.Min(best, apothem - Vector3.Dot(CombatGeometry.Flat(p), WallNormal(i)));
            return best;
        }

        public static Vector3 ClampInside(Vector3 p, float apothem)
        {
            p.y = 0;
            for (int i = 0; i < 8; i++)
            {
                var n = WallNormal(i);
                float over = Vector3.Dot(p, n) - apothem;
                if (over > 0) p -= n * over;
            }
            return p;
        }

        void ClampToCage(FighterState s)
        {
            for (int i = 0; i < 8; i++)
            {
                var n = WallNormal(i);
                float over = Vector3.Dot(s.pos, n) - CageApothem;
                if (over > 0)
                {
                    s.pos -= n * over;
                    float v = Vector3.Dot(s.vel, n);
                    if (v > 0) s.vel -= n * v;
                }
            }
        }

        public bool AgainstCage(FighterState s) => WallDistance(s.pos) < .35f;

        // ------------------------------------------------------------------ strikes
        static bool StandingHittable(FighterState t)
        {
            switch (t.mode)
            {
                case FighterMode.Neutral: case FighterMode.Attack: case FighterMode.Slip: case FighterMode.Check:
                case FighterMode.Hitstun: case FighterMode.Blockstun: case FighterMode.ClinchEntry: case FighterMode.Shoot:
                case FighterMode.Sprawl: case FighterMode.Stuffed:
                    return true;
            }
            return false;
        }

        bool TraceStrike(FighterState s, FighterState o, ref Vector3 point)
        {
            if (s.mode != FighterMode.Attack || s.move == null || s.move.Context != MoveContext.Stand) return false;
            Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
            Vector3 from = s.tipValid ? s.tipPrev : tip;
            s.tipPrev = tip; s.tipValid = true;
            if (s.hitConsumed || !s.InActive) return false;
            if (!StandingHittable(o)) return false;
            return CombatGeometry.TraceHit(s, o, from, tip, out point);
        }

        float PowerMult(FighterState s, MoveDef m)
        {
            float p = s.def != null ? s.def.power : 1;
            p *= m.IsKick || m.Path == StrikePath.Knee ? s.style.kickPower : s.style.punchPower;
            if (s.stamina < 15) p *= .75f;
            int learned = MoveBook.IndexOf(m.id);
            if (learned >= 0) p *= MoveBook.Power(MoveBook.Level(s.def, learned)); // Build 013: the level of a learned move
            return p;
        }

        bool IsCounterState(FighterState t)
            => (t.mode == FighterMode.Attack && t.move != null && (t.InStartup || t.InRecovery)) ||
               (t.mode == FighterMode.Shoot && t.modeTime < .30f) || t.mode == FighterMode.ClinchEntry || t.mode == FighterMode.Stuffed;

        void ApplyStrike(FighterState s, FighterState o, Vector3 point)
        {
            var m = s.move;
            if (m == null || s.hitConsumed) return;
            s.hitConsumed = true; s.moveContact = true;   // one hit window per committed strike
            int i = s.index;
            // Build 019: the teep meets him coming in: rushing, in the windup of a leap, or shooting for the legs
            bool teep = m.Path == StrikePath.Push;
            bool caughtComing = teep && (o.rush >= RushMin || o.mode == FighterMode.Shoot ||
                                         o.mode == FighterMode.Attack && o.move != null && LeapStop(o.move) > 0f && o.InStartup);
            Vector3 toAtt = CombatGeometry.Flat(s.pos - o.pos).normalized;
            float facing = Vector3.Dot(o.Forward, toAtt);
            bool squared = facing > .42f;
            bool counter = IsCounterState(o) || s.counterWindow > 0 || o.mode == FighterMode.Shoot && m.Path == StrikePath.Knee; // Build 010: a knee meets the whole drive
            // Build 010: caught spinning (his back turned), and a counter timed into the very start of his strike or straight off a slip, a
            // parry or a block (perfect)
            bool turned = o.mode == FighterMode.Attack && o.move != null && o.move.Path == StrikePath.Spin && o.InStartup && o.moveTime > o.Startup * .25f;
            bool perfect = counter && (o.mode == FighterMode.Attack && o.move != null && o.InStartup && o.moveTime < o.Startup * .6f || s.counterWindow > .25f);
            bool special = IsSpecial(m);
            float pw = s.power; // Build 007: a loaded punch (hold the button) hits harder, rocks more and drives him back
            float dmg = m.damage * PowerMult(s, m) * (1f + .75f * pw) * s.repeatMult * KoBoost;
            float feet = Planted(s, m); // Build 016: thrown with the feet under him, or on the run
            dmg *= feet;
            if (counter) dmg *= m.counterMult;
            if (turned) dmg *= 1.25f;
            if (!squared) dmg *= 1.15f;
            if (m.Level == StrikeLevel.Head) dmg /= Chin(o);
            o.hitReactYaw = Mathf.Atan2(-toAtt.x, -toAtt.z);
            o.lastHitTime = time; o.lastHitLevel = m.Level;

            // check kick
            if (m.Level == StrikeLevel.Leg && o.mode == FighterMode.Check && squared && !(m.id == "calf_kick" && Rand < .5f)) // Build 016: half the calf kicks slip under it
            {
                float back = m.damage * .6f;
                s.hp = Mathf.Max(Training ? 1 : 0, s.hp - back * data.rules.damageScale);
                s.legDamage += 15; s.lastHitLevel = StrikeLevel.Leg; // it is the shin that hurts, not the head
                SetMode(s, FighterMode.Hitstun, .38f);
                o.counterWindow = .45f; o.stats.checks++;
                o.lastHitBlocked = true;
                hitstopTicks = 5;
                Emit(FightEventType.Checked, o.index, i, m, back, point, text: "CHECKED!");
                return;
            }

            float blockMult = 0;
            if (o.mode == FighterMode.Neutral && o.guard != GuardLevel.None && squared)
            {
                if (m.Level == StrikeLevel.Head && o.guard == GuardLevel.High) blockMult = m.Path == StrikePath.Hook || m.Path == StrikePath.Roundhouse ? .30f : .12f;
                else if (m.Level == StrikeLevel.Body && o.guard == GuardLevel.Low) blockMult = m.IsKick ? .30f : .15f;
                else if (m.Level == StrikeLevel.Body && o.guard == GuardLevel.High) dmg *= .78f;
                else if (m.Level == StrikeLevel.Head && o.guard == GuardLevel.Low) dmg *= .92f;
            }
            else if (o.mode == FighterMode.Check && m.Level == StrikeLevel.Body && m.IsKick && squared) blockMult = .35f;

            // Build 010: shots that switch between head and body wear the guard down; worn through, a punch to the head gets in
            bool switched = m.Level != StrikeLevel.Leg && lastAtLevel[o.index] != StrikeLevel.Leg && lastAtLevel[o.index] != m.Level && time - lastAtTime[o.index] < .9f;
            lastAtLevel[o.index] = m.Level; lastAtTime[o.index] = time;
            if (Off(Debug010.GuardWear)) switched = false;
            if (blockMult > 0 && switched) o.guardWear = Mathf.Min(1f, o.guardWear + .4f);
            if (blockMult > 0 && m.Level == StrikeLevel.Head && !m.IsKick && o.guardWear >= .75f)
            {
                blockMult = 0; o.guardWear = 0;
                Emit(FightEventType.Callout, i, text: "THROUGH THE GUARD!");
            }
            // Build 011: a closing eye (or blood running into it) misses a shot from its side now and then
            if (blockMult > 0 && BlindGuard(s, o, m))
            {
                blockMult = 0;
                Emit(FightEventType.Callout, i, text: "DIDN'T SEE IT!");
            }

            if (blockMult > 0)
            {
                // Build 007 parry: the guard came up just before the punch landed (not held all along). The punch is knocked
                // away, no damage, the defender is ready almost at once and the attacker is left open for the counter.
                float lead = time - blockPressed[o.index];
                bool parry = lead >= ParryMinLead && lead < ParryWindow && parryArmed[o.index] && !m.IsKick;
                if (parry)
                {
                    o.lastHitBlocked = true; o.stats.blocked++;
                    SetMode(o, FighterMode.Blockstun, m.blockstun * .35f);
                    o.counterWindow = .55f;
                    SetMode(s, FighterMode.Blockstun, .30f + .18f * pw);
                    s.vel += toAtt * .9f;
                    hitstopTicks = Mathf.Max(hitstopTicks, 4);
                    s.stats.combo = 0;
                    Emit(FightEventType.Parry, o.index, i, m, 0, point, text: "PARRY!");
                    return;
                }
                float chip = dmg * blockMult * (1f + pw) * (1f + o.guardWear);
                o.hp = Mathf.Max(Training ? 1 : 0, o.hp - chip * data.rules.damageScale);
                o.stamina = Mathf.Max(0, o.stamina - m.stamina * .65f * (counter ? 1.3f : 1f) * (1f + .8f * pw));
                o.lastHitBlocked = true;
                o.stats.blocked++;
                bool perfectBlock = time - guardStart[o.index] < .32f;
                if (o.stamina <= 0)
                {
                    SetMode(o, FighterMode.Hitstun, m.hitstun);
                    Emit(FightEventType.Callout, o.index, text: "GUARD BROKEN");
                }
                else
                {
                    SetMode(o, FighterMode.Blockstun, m.blockstun);
                    if (perfectBlock) { o.counterWindow = .45f; Emit(FightEventType.Callout, o.index, text: "PERFECT BLOCK"); }
                }
                o.vel += -toAtt * m.push * 2.2f;
                hitstopTicks = Mathf.Max(hitstopTicks, 2);
                s.stats.combo = 0;
                Emit(FightEventType.Blocked, i, o.index, m, chip, point);
                return;
            }

            // clean hit
            int n = s.stats.combo + 1; // Build 010: its place in a run of clean hits (1 = the first)
            var sig = Signature(s);
            bool signature = sig.seq != null && n >= sig.seq.Length && SeqWith(s, m).EndsWith(sig.seq);
            dmg *= n >= 6 ? .70f : n == 5 ? .85f : 1f; // Build 010: a flurry runs out of steam after the fourth
            o.lastHitBlocked = false;
            o.hp = Mathf.Max(0, o.hp - dmg * data.rules.damageScale);
            bool rocked = o.daze >= data.rules.lightsOutDaze;
            switch (m.Level)
            {
                case StrikeLevel.Head:
                    bool bonus = !Off(Debug010.Bonuses);
                    o.daze += m.daze * (counter ? 1.55f : 1f) * (1f + 1.2f * pw) / Chin(o) * (Off(Debug010.ComboDaze) ? 1f : ComboDaze(n)) *
                              (perfect && bonus ? 1.25f : 1f) * (switched ? 1.2f : 1f) * (signature && bonus ? 1.3f : 1f) * (turned && bonus ? 1.4f : 1f) * s.repeatMult * KoBoost * feet;
                    s.stats.headLanded++;
                    MarkFace(s, o, m, dmg, pw, counter, LimbX(s, m)); // Build 011
                    break;
                case StrikeLevel.Body:
                    o.bodyDamage += dmg; o.maxStamina = Mathf.Max(55f, 100f - o.bodyDamage * .35f);
                    o.stamina = Mathf.Max(0, o.stamina - dmg * 1.25f); s.stats.bodyLanded++; break;
                case StrikeLevel.Leg:
                {
                    float leg = dmg * (m.id == "calf_kick" ? 3.4f : 2.3f); // Build 016: the calf kick takes the leg sooner
                    legGone = !DebugNo016 && o.legDamage < LegGoneAt && o.legDamage + leg >= LegGoneAt; // Build 016
                    o.legDamage = Mathf.Min(100, o.legDamage + leg); s.stats.legLanded++; break;
                }
            }
            // Build 016: the moment a fighter is hurt is called (once in a while, not on every shot while he is)
            if (!DebugNo016 && m.Level == StrikeLevel.Head && !rocked && o.daze >= RockedAt && o.daze < 100f && time - rockCalledAt[o.index] > 8f && !Training)
            {
                rockCalledAt[o.index] = (float)time;
                Emit(FightEventType.Callout, i, o.index, text: o.def.name + " IS ROCKED!");
            }
            bool wasShooting = o.mode == FighterMode.Shoot;
            SetMode(o, FighterMode.Hitstun, m.hitstun * (counter ? 1.4f : 1f) * (1f + .5f * pw));
            o.buffer = ActionRequest.None;
            o.vel += -toAtt * m.push * 3f * (1f + .8f * pw);
            if (teep)
            {
                o.rush = 0f; o.rushHold = 0f;
                o.vel += -toAtt * TeepPush; // the sole shoves him back to kicking range (a hit man slows at 15 m/s²: 3.4 m/s carries about 40 cm)
                if (caughtComing) { o.modeDuration = Mathf.Max(o.modeDuration, TeepStopStun); o.vel += -toAtt * TeepStopPush; s.stats.teepStops++; hitstopTicks = Mathf.Max(hitstopTicks, 8); } // the stop freezes a moment longer, so it reads
            }
            if (legGone) // Build 016: the leg gives way: a long stumble, the step taken out of him
            {
                o.modeDuration = Mathf.Max(o.modeDuration, .8f); o.vel *= .3f; s.stats.legsGone++;
                Emit(FightEventType.Callout, i, o.index, text: "THE LEG IS GONE!");
                legGone = false;
            }
            s.stats.landed++; s.stats.damage += dmg; s.roundDamageDealt += dmg; s.roundSigLanded++;
            if (counter) s.stats.counters++;
            s.stats.combo++; s.stats.bestCombo = Mathf.Max(s.stats.bestCombo, s.stats.combo);
            s.comboWindow = .9f;
            if (special) s.stats.specialsLanded++;
            if (lessonMove != null && m.id == lessonMove) s.stats.lessonLanded++; // Build 013
            hitstopTicks = Mathf.Max(hitstopTicks, (m.damage >= 9 ? 6 : 4) + (counter ? 2 : 0) + (pw > .5f ? 2 : 0) + (special ? 2 : 0));
            string said = teep && caughtComing ? "TEEP STOPS HIM!" : turned ? "CAUGHT SPINNING!"
                : counter ? (wasShooting ? (m.Path == StrikePath.Knee ? "KNEE INTO THE SHOT!" : "COUNTER " + m.name + "!") : perfect ? "PERFECT COUNTER!" : "COUNTER " + m.name + "!")
                : special ? m.name + "!" : pw >= .6f ? "POWER " + m.name + "!" : null;
            Emit(counter ? FightEventType.Counter : FightEventType.Hit, i, o.index, m, dmg, point, counter, said);
            ComboCallout(s, m, signature ? sig.name : null);

            if (o.hp <= 0) { KnockOut(s, o, FightMethod.KO); return; }
            // Build 010: a shot timed to perfection can switch the lights off on the spot, or drop him: a knee into the shot, a counter into
            // the very start of his strike (or straight off a slip, parry or block), a leap or spin that lands; a loaded punch at half the
            // odds. Other counters and the third shot of a combo daze more instead (they were most of the rolls, and every other fight
            // ended in a flash knockout).
            bool intoShot = wasShooting || m.id == "shot_knee";
            float tier = teep ? 0f : intoShot || perfect || special ? 1f : pw >= .6f ? .5f : 0f; // Build 019: a push never switches the lights off
            if (FlashRoll(s, o, m, tier, intoShot, tier >= 1f ? 0 : 1)) return;
            bool liver = m.Level == StrikeLevel.Body && dmg >= 8 && o.stamina < 8 && o.bodyDamage > 35;
            if (m.Level == StrikeLevel.Head && o.daze >= 100 && o.hp < 22 && !Training) { KnockOut(s, o, FightMethod.KO); return; } // hurt and out on their feet
            // Build 007: lights out. The right shot on a rocked fighter ends it in any round: a hard counter, a loaded punch or a head kick
            bool big = counter && m.damage >= data.rules.lightsOutCounter || pw >= .6f || m.IsKick;
            if (m.Level == StrikeLevel.Head && rocked && big && o.daze >= 100 && o.hp < data.rules.lightsOutHp && !Training) { KnockOut(s, o, FightMethod.KO); return; }
            if ((m.Level == StrikeLevel.Head && o.daze >= 100) || liver) Knockdown(s, o, liver ? "BODY SHOT DOWN!" : "KNOCKDOWN!");
        }

        static string Letter(MoveDef m) => m.id switch
        {
            "jab" => "1", "cross" => "2", "hook" => "3", "uppercut" => "6", "body_hook" => "B", "rear_body_hook" => "B",
            "body_jab" => "b", "body_cross" => "b", "low_kick" => "L", "body_kick" => "K", "head_kick" => "H",
            "superman_punch" => "S", "spinning_backfist" => "F", "flying_knee" => "N", "shot_knee" => "N", // Build 010
            "calf_kick" => "L", "spinning_back_kick" => "K", // Build 016
            "teep" => "T", "question_mark_kick" => "H", _ => "x" // Build 019
        };

        /// <summary>The last four strikes of this run with m added (1 jab, 2 cross, 3 hook, 6 uppercut, B body hook, b body punch, L low kick,
        /// K body kick, H head kick, S superman punch, F spinning back fist, N knee).</summary>
        string SeqWith(FighterState s, MoveDef m)
        {
            var seq = comboSeq[s.index] + Letter(m);
            return seq.Length > 4 ? seq.Substring(seq.Length - 4) : seq;
        }

        /// <summary>Build 010: every fighter's own combo, landed clean from first to last: the last shot rocks 30% more. (Training partners have none;
        /// a career fighter has the one of his style.)</summary>
        public static (string seq, string name) Signature(FighterState s)
        {
            if (s.def == null || s.def.trainingPartner) return (null, null);
            switch (s.def.id)
            {
                case "clepto": return ("1B3", "JAB · LIVER · HOOK");
                case "tp": return ("236", "CROSS · HOOK · UPPERCUT");
                case "ben": return ("12K", "ONE-TWO · BODY KICK");
                case "shane": return ("12H", "ONE-TWO · HEAD KICK");
                case "hayden": return ("1232", "ONE-TWO-THREE-TWO");
                case "joseph": return ("B36", "BODY · HOOK · UPPERCUT");
                case "blake": return ("362", "HOOK · UPPERCUT · CROSS");
                case "james": return ("323", "HOOK · CROSS · HOOK");
                case "justus": return ("623", "UPPERCUT · CROSS · HOOK");
            }
            switch (s.style != null ? s.style.id : "")
            {
                case "boxer": return ("2B3", "CROSS · BODY · HOOK");
                case "muaythai": return ("1L2", "JAB · LOW KICK · CROSS");
                case "wrestler": return ("136", "JAB · HOOK · UPPERCUT");
                default: return ("12K", "ONE-TWO · BODY KICK");
            }
        }

        void ComboCallout(FighterState s, MoveDef m, string signature = null)
        {
            var seq = SeqWith(s, m);
            comboSeq[s.index] = seq;
            string name = signature != null ? "SIGNATURE · " + signature : null; // Build 010: his own combo
            if (signature != null) s.stats.signatures++;
            else if (seq.EndsWith("123")) name = "ONE-TWO-THREE";
            else if (seq.EndsWith("12L")) name = "ONE-TWO-LOW KICK";
            else if (seq.EndsWith("2H")) name = "CROSS TO HEAD KICK";
            else if (seq.EndsWith("B3")) name = "BODY-HEAD HOOK";
            else if (seq.EndsWith("36")) name = "HOOK-UPPERCUT";
            else if (seq.EndsWith("12")) name = s.stats.combo >= 2 ? "ONE-TWO" : null;
            if (name == null && s.stats.combo >= 3) name = s.stats.combo + "-HIT COMBO";
            if (name != null) Emit(FightEventType.Callout, s.index, text: name);
        }

        void Knockdown(FighterState att, FighterState o, string text)
        {
            if (Training && config.drill != TrainingDrill.Sparring) { o.daze = 30; return; }
            clinch = null;
            if (att.mode == FighterMode.Clinch) SetMode(att, FighterMode.Neutral); // Build 010: dropped in the clinch, the other one lets go (he stayed in the clinch with nobody)
            SetMode(o, FighterMode.Knockdown, data.rules.knockdownSeconds);
            o.daze = 55;
            o.knockdownsThisRound++; o.knockdownsTotal++;
            o.role = GrappleRole.None; att.role = GrappleRole.None;
            att.stats.knockdowns++; att.roundKnockdownsScored++;
            hitstopTicks = Mathf.Max(hitstopTicks, 9);
            Emit(FightEventType.Knockdown, att.index, o.index, att.move, 0, CombatGeometry.HeadCenter(o), text: text);
            if (!Training && o.knockdownsThisRound >= data.rules.knockdownsForTko) KnockOut(att, o, FightMethod.TKO);
            else if (att.index == 0 && !config.standAndBang) Emit(FightEventType.Callout, 0, text: "HE'S DOWN! PUNCH OR GRAB TO FINISH HIM!"); // Build 018 (not in STAND & BANG)
        }

        // Build 007: the fall clips carry the body a metre and more from where it was hit (1.6 m back for a knockdown, 1.2 m back and .9 m to
        // the rear-hand side for a knockout). The simulation moves the fighter along and the rig plays the clips in place: the other one
        // goes to where the body really lies, nobody slides back to get up, and the fence stops a fall (bodies went through it).
        // Metres for a 1.8 m fighter, every tenth of a second of the fall, measured from the clips.
        static readonly float[] DownBack = { 0, .02f, .07f, .20f, .39f, .63f, .87f, 1.19f, 1.43f, 1.54f, 1.56f };
        static readonly float[] DownSide = { 0, -.03f, -.03f, .07f, .13f, .17f, .23f, .25f, .24f, .30f, .32f };
        static readonly float[] OutBack = { 0, .05f, .13f, .22f, .32f, .43f, .55f, .68f, .84f, 1.01f, 1.16f, 1.23f, 1.26f, 1.24f, 1.22f, 1.20f };
        static readonly float[] OutSide = { 0, .07f, .14f, .21f, .29f, .37f, .47f, .60f, .75f, .88f, .92f, .93f, .94f };

        static float FallAt(float[] curve, float t)
        {
            t = Mathf.Clamp(t * 10f, 0, curve.Length - 1.001f);
            int k = (int)t;
            return Mathf.Lerp(curve[k], curve[k + 1], t - k);
        }

        void Fall(FighterState s)
        {
            bool ko = s.mode == FighterMode.KO;
            if (s.offMat != GrappleRole.None || !ko && s.lastHitLevel == StrikeLevel.Body) return; // stopped on the mat; a body shot folds them on the spot
            float t = s.modeTime, side = s.stance == Stance.Southpaw ? -1f : 1f;
            float[] back = ko ? OutBack : DownBack, across = ko ? OutSide : DownSide;
            Vector3 B = -s.Forward, A = s.Right * side;
            s.pos += (B * (FallAt(back, t) - FallAt(back, t - Dt)) + A * (FallAt(across, t) - FallAt(across, t - Dt))) * s.Scale;
            // near the fence the feet slide forward and the body goes down in front of it
            float lying = CombatGeometry.Smooth(Mathf.Clamp01(t / .9f));
            Vector3 head = s.pos + (ko ? B * .42f + A * .56f : B * .58f - A * .36f) * (s.Scale * lying);
            s.pos += ClampInside(head, CageApothem + .16f) - head;
            s.pos = ClampInside(s.pos, CageApothem - .45f * lying);
        }

        /// <summary>Where a beaten fighter comes to lie once the fall has played out: the hips, and the head (the finish camera plans for it).</summary>
        public static Vector3 FallsTo(FighterState s, out Vector3 head)
        {
            Vector3 B = -s.Forward, A = s.Right * (s.stance == Stance.Southpaw ? -1f : 1f), at = s.pos;
            if (s.offMat != GrappleRole.None) { head = at + B * (.69f * s.Scale); return at; } // stopped on the mat: they lie where they are
            bool ko = s.mode == FighterMode.KO;
            float[] back = ko ? OutBack : DownBack, across = ko ? OutSide : DownSide;
            at += (B * (FallAt(back, 9f) - FallAt(back, s.modeTime)) + A * (FallAt(across, 9f) - FallAt(across, s.modeTime))) * s.Scale;
            Vector3 lies = (ko ? B * .42f + A * .56f : B * .58f - A * .36f) * s.Scale;
            at += ClampInside(at + lies, CageApothem + .16f) - (at + lies);
            at = ClampInside(at, CageApothem - .45f);
            head = at + lies;
            return at;
        }

        /// <param name="flash">Build 010: a flash knockout (the roll in ApplyStrike), not one that was coming.</param>
        void KnockOut(FighterState att, FighterState o, FightMethod method, bool flash = false)
        {
            if (Training) { o.hp = 25; o.daze = 0; if (o.mode == FighterMode.Hitstun) o.modeDuration = .6f; return; }
            string finisher = att.move != null ? att.move.name : "STRIKES";
            if (method == FightMethod.KO)
            {
                SetMode(o, FighterMode.KO);
                hitstopTicks = Mathf.Max(hitstopTicks, flash || IsSpecial(att.move) ? 22 : 12); // Build 010: a flash or a flying finish freezes longer
                bool legs = att.move != null && att.move.Level == StrikeLevel.Leg; // nobody is knocked out by a low kick
                Emit(FightEventType.KO, att.index, o.index, att.move, 0, CombatGeometry.HeadCenter(o), text: legs ? "LEG KICKS! IT'S OVER!" : flash ? "FLASH KNOCKOUT!" : "KNOCKOUT!");
                Finish(att.index, legs ? FightMethod.TKO : FightMethod.KO, legs ? "TKO · LEG KICKS" : "KO · " + finisher);
                result.flash = flash && !legs;
                result.finish = legs ? "" : finisher + " KO"; // Build 010: the finish named on the screen ("FLYING KNEE KO")
            }
            else
            {
                Emit(FightEventType.TKO, att.index, o.index, text: "REFEREE STOPPAGE!");
                if (o.mode != FighterMode.Knockdown) SetMode(o, FighterMode.KO);
                Finish(att.index, FightMethod.TKO, "TKO · REFEREE STOPPAGE");
            }
        }

        void CheckFinish()
        {
            if (phase != FightPhase.Fighting) return;
            for (int i = 0; i < 2; i++)
                if (f[i].hp <= 0 && f[i].mode != FighterMode.KO && !Training) { KnockOut(f[1 - i], f[i], FightMethod.KO); return; }
        }

        // ------------------------------------------------------------------ grappling entry
        /// <summary>From here a fighter can jump on one who was knocked down (they land up to 1.6 m further away).</summary>
        public const float PounceRange = 2.9f;

        bool StartGrapple(FighterState s, FighterState o, bool level)
        {
            float d = Distance;
            if (o.mode == FighterMode.Knockdown && d < PounceRange && !config.standAndBang)
            {
                Pounce(s, o, "POUNCES!"); // Build 018: and the referee watches for the finish
                return true;
            }
            if (o.mode == FighterMode.OnBack) return d < DiveRange && Dive(s, o); // Build 012: on his back with the feet up: dive in past them
            if (d < 1.05f && !level)
            {
                if (s.stamina < 6) return false;
                s.stamina = Mathf.Max(0, s.stamina - 6);
                SetMode(s, FighterMode.ClinchEntry, .26f);
                return true;
            }
            if (d < 2.1f)
            {
                if (s.stamina < 12) { if (s.index == 0) Emit(FightEventType.Callout, 0, text: "TOO TIRED TO SHOOT"); return false; }
                s.stamina = Mathf.Max(0, s.stamina - 15); // allowed from 12: a tired shot empties the tank (it went to -3)
                SetMode(s, FighterMode.Shoot, .56f);
                s.aimDir = CombatGeometry.Flat(o.pos - s.pos).normalized;
                s.stats.takedownAttempts++;
                Emit(FightEventType.TakedownAttempt, s.index, o.index, text: "LEVEL CHANGE");
                return true;
            }
            return false;
        }

        void ResolveClinchEntry(FighterState s, FighterState o)
        {
            float d = Distance;
            bool grabbable = o.mode == FighterMode.Neutral || o.mode == FighterMode.Attack || o.mode == FighterMode.Blockstun ||
                             o.mode == FighterMode.Hitstun || o.mode == FighterMode.Slip || o.mode == FighterMode.Check;
            if (d > 1.15f || !grabbable) { SetMode(s, FighterMode.Stuffed, .32f); Emit(FightEventType.Whiff, s.index, o.index, text: "CLINCH MISSED"); return; }
            float chance = .55f + (s.style.clinch - o.style.clinch) * .3f;
            if (o.mode == FighterMode.Blockstun || o.mode == FighterMode.Hitstun) chance += .3f;
            if (o.mode == FighterMode.Attack && o.InRecovery) chance += .2f;
            if (o.vel.magnitude > 1f && Vector3.Dot(o.vel, (o.pos - s.pos).normalized) > .5f) chance -= .25f;
            if (Teaching || Rand < Mathf.Clamp(chance, .2f, .95f)) StartClinch(s, o);
            else { SetMode(s, FighterMode.Stuffed, .30f); Emit(FightEventType.Callout, o.index, text: "CLINCH DENIED"); }
        }

        /// <summary>Tests/captures only: put the fighters straight into a clinch or a completed takedown.</summary>
        public void DebugStartClinch(int dominant) => StartClinch(f[dominant], f[1 - dominant]);
        public void DebugStartTakedown(int top) => StartTakedown(f[top], f[1 - top], false, 0, false, "TAKEDOWN");
        /// <summary>For the tests: the next roll of the dice comes out below 0.02, so whatever is tried next works.</summary>
        public void DebugLuckyRoll() { int seed = 1; while (new System.Random(seed).NextDouble() >= .02) seed++; rng = new System.Random(seed); }

        /// <summary>Build 016, FIRST NIGHT: the coach gives this fighter the dominant tie (there the KICK is a knee, not the guillotine).</summary>
        public void CoachTie(int dominant)
        {
            if (clinch == null || hold != null || clinch.dominant == dominant) return;
            clinch.dominant = dominant;
            f[dominant].role = GrappleRole.Dominant; f[1 - dominant].role = GrappleRole.Controlled;
        }

        void StartClinch(FighterState dom, FighterState other)
        {
            clinch = new ClinchState { dominant = dom.index };
            SetMode(dom, FighterMode.Clinch); SetMode(other, FighterMode.Clinch);
            dom.role = GrappleRole.Dominant; other.role = GrappleRole.Controlled;
            Emit(FightEventType.ClinchStart, dom.index, other.index, text: "CLINCH");
        }

        void EndClinch(string text, float pushSpeed = 1.6f)
        {
            if (clinch == null) return;
            clinch = null;
            var a = f[0]; var b = f[1];
            Vector3 n = CombatGeometry.Flat(b.pos - a.pos).normalized;
            for (int i = 0; i < 2; i++)
            {
                var s = f[i];
                s.role = GrappleRole.None;
                s.clinchHooks = 0; s.cageLean = s.cageShot = false; // Build 017
                if (s.mode == FighterMode.Clinch) SetMode(s, FighterMode.Blockstun, .18f);
            }
            a.vel = -n * pushSpeed; b.vel = n * pushSpeed;
            Emit(FightEventType.ClinchBreak, text: text);
        }

        void ClinchInput(FighterState s, in FighterCommand c, FighterState o)
        {
            var cl = clinch;
            bool dom = s.index == cl.dominant;
            bool blockEdge = c.block && !blockPrev[s.index];
            // Build 017: a cage shot goes in after a beat; the one on the fence whizzers it with a BLOCK in time
            if (cl.shotTime >= 0f)
            {
                if (dom) { if (cl.timer - cl.shotTime >= WhizzerWindow) ResolveCageShot(s, o); }
                else if (blockEdge && !cl.whizzer) cl.whizzer = true;
                return;
            }
            if (cl.switchT >= 0f) return;
            if (dom) ControlTick(s, c, o);
            else cl.circle = 0f;
            if (s.move != null)
            {
                float prev = s.moveTime;
                s.moveTime += Dt;
                if (!s.hitConsumed && prev < s.Startup && s.moveTime >= s.Startup) ResolveAutoStrike(s, o, c, dom ? 1f : .8f);
                if (s.moveTime >= s.TotalTime) { s.move = null; s.tipValid = false; }
                return;
            }
            // Build 008: the controlled fighter's SUB (the kick) wraps the head: a guillotine, tight if the other one just ducked for a trip
            if (!dom && (c.kick || c.lowKick) && SubFor(s, c.level) == SubHold.Guillotine) { StartHold(s, o, SubHold.Guillotine, neckWindow[s.index] > 0); return; }
            // Build 010: KICK is the knee (with LEVEL, to the head: both hands pull it down onto the knee), UPPER the uppercut inside the tie
            MoveDef m = null;
            if (c.lowKick) m = dom ? data.Move("clinch_thigh_knee") : null; // Build 017: LOW is the knee to the thigh
            else if (c.kick) m = dom ? data.Move(c.level ? "clinch_head_knee" : "clinch_knee") : null;
            else if (c.uppercut) m = data.Move("clinch_uppercut");
            else if (c.hook) m = data.Move("clinch_elbow");
            else if (c.jab || c.cross) m = data.Move("short_punch");
            if (m != null && s.stamina >= m.stamina * .5f)
            {
                s.stamina = Mathf.Max(0, s.stamina - m.stamina);
                s.move = m; s.moveTime = 0; s.moveScale = 1f / SpeedMult(s, false); s.hitConsumed = false; s.moveInstance++;
                s.aimDir = CombatGeometry.Flat(o.pos - s.pos).normalized;
                s.aimHeight = m.Level == StrikeLevel.Head ? CombatGeometry.HeadCenter(o).y : 1.15f * o.Scale;
                s.stats.thrown++;
                return;
            }
            if (c.grapple && s.grappleCooldown <= 0)
            {
                s.grappleCooldown = 1.1f;
                if (dom && c.level && Pinned(cl)) StartCageShot(s, o); // Build 017: the double leg against the cage
                else if (dom) TryTrip(s, o);
                else Pummel(s, o); // Build 017: the fight for the underhooks
                return;
            }
            if (dom)
            {
                if (c.slip) { EndClinch("LET GO", 1.2f); }
            }
            else
            {
                float ratio = s.style.clinch / Mathf.Max(.3f, o.style.clinch);
                float gain = 0;
                if (blockEdge) gain += 15;
                if (c.slip) gain += 21;
                if (c.block && c.move.y < -.4f) gain += 11 * Dt;
                // Build 017: on the fence he gets away sideways along it, not straight back through it
                bool circling = Pinned(cl) && Mathf.Abs(c.move.x) > .5f && (c.block || c.slip || gain > 0f);
                if (circling) { cl.circle = Mathf.Sign(c.move.x); if (c.block) gain += 9 * Dt; }
                cl.breakMeter += gain * ratio * (circling ? 1.5f : cl.pressCage > .5f ? .7f : 1f);
                s.stamina = Mathf.Max(0, s.stamina - gain * .08f);
                if (cl.breakMeter >= 100)
                {
                    Vector3 along = CombatGeometry.RightOf(CombatGeometry.Flat(s.pos - o.pos).normalized) * cl.circle;
                    EndClinch(circling ? "CIRCLES OFF THE FENCE" : "BROKE FREE");
                    if (circling) s.vel += along * 1.8f; // he comes off it sideways, along the cage
                }
            }
        }

        void ResolveAutoStrike(FighterState s, FighterState o, in FighterCommand c, float mult)
        {
            var m = s.move;
            s.hitConsumed = true; s.moveContact = true;
            // Build 007: a ground body shot (LEVEL held) uses the body rules; the cover only shells the head
            var level = ground != null && s.strikeBody ? StrikeLevel.Body : m.Level;
            bool covering = ground != null ? (o.role == GrappleRole.Bottom && LastBlockHeld(o) && level == StrikeLevel.Head) : LastBlockHeld(o);
            float dmg = m.damage * PowerMult(s, m) * mult * KoBoost;
            if (ground != null && s.role == GrappleRole.Top) dmg *= TopPower(ground.position); // closed guard limits posture; Build 012: half guard and side control in between
            if (ground != null && s.role == GrappleRole.Bottom) dmg *= .45f; // no base to punch from off the back
            if (ground != null && s.role == GrappleRole.Top) dmg *= AgainstFenceMult(o); // Build 017: the fence behind his head
            if (level == StrikeLevel.Head) dmg /= Chin(o);
            if (covering) dmg *= level == StrikeLevel.Head ? .45f : .7f;
            o.hp = Mathf.Max(Training ? 1 : 0, o.hp - dmg * data.rules.damageScale);
            if (level == StrikeLevel.Head && !covering) o.daze += m.daze / Chin(o) * (s.role == GrappleRole.Bottom ? .5f : 1f) * KoBoost;
            if (level == StrikeLevel.Head && !covering) MarkFace(s, o, m, dmg, 0f, false, ground != null ? s.strikeHand : LimbX(s, m)); // Build 011
            if (level == StrikeLevel.Leg) o.legDamage = Mathf.Min(100f, o.legDamage + dmg * 1.5f); // Build 017: the knee to the thigh
            if (level == StrikeLevel.Body) { o.bodyDamage += dmg; o.stamina = Mathf.Max(0, o.stamina - dmg * (ground != null ? 1.6f : 1f)); o.maxStamina = Mathf.Max(55f, 100f - o.bodyDamage * .35f); }
            o.lastHitTime = time; o.lastHitLevel = level; o.lastHitBlocked = covering;
            Vector3 toAtt = CombatGeometry.Flat(s.pos - o.pos).normalized;
            o.hitReactYaw = Mathf.Atan2(-toAtt.x, -toAtt.z);
            if (!covering) { s.stats.landed++; s.roundSigLanded++; } else o.stats.blocked++;
            s.stats.damage += dmg; s.roundDamageDealt += dmg;
            if (clinch != null) { s.stats.clinchStrikes++; clinch.lastStrike = clinch.timer; }
            if (ground != null)
            {
                s.stats.groundStrikes++;
                if (s.role == GrappleRole.Top) ground.lastStrike = ground.timer; // drives the top fighter's posture (poser)
                else s.groundUnanswered = 0; // fighting back off the back answers the pound (the referee lets it go on)
                if (!covering && o.role == GrappleRole.Bottom) { o.groundUnanswered++; o.groundUnansweredTimer = 4f; }
                if (!covering) SchoolGroundHit(s); // Build 018
            }
            hitstopTicks = Mathf.Max(hitstopTicks, covering ? 2 : 4);
            Vector3 point = m.Level == StrikeLevel.Head ? CombatGeometry.HeadCenter(o) : o.pos + Vector3.up * 1.1f;
            if (ground != null)
            {
                // where the Build 007 ground poses put the target: the bottom fighter's face or ribs, or the top fighter's head
                if (o.role == GrappleRole.Bottom)
                    point = level == StrikeLevel.Body ? o.pos + ground.axis * (.24f * o.Scale) + Vector3.up * .33f : o.pos + ground.axis * (.58f * o.Scale) + Vector3.up * .40f;
                else point = o.pos + ground.axis * (.16f * o.Scale) + Vector3.up * (.88f * o.Scale); // head pulled down into the strike
            }
            Emit(covering ? FightEventType.Blocked : FightEventType.Hit, s.index, o.index, m, dmg, point);
            if (o.hp <= 0)
            {
                if (ground != null) KnockOut(s, o, FightMethod.TKO);
                else KnockOut(s, o, FightMethod.KO);
                return;
            }
            // Build 010: a knee to the head in the clinch can end it at once (half a standing knee's chance: it was not timed, it was pulled down)
            if (clinch != null && m.id == "clinch_head_knee" && !covering && FlashRoll(s, o, m, .5f, false, 3)) return;
            if (clinch != null && o.daze >= 100) { Knockdown(s, o, "DROPPED IN THE CLINCH!"); return; }
            if (RefereeStops(o)) KnockOut(s, o, FightMethod.TKO); // Build 018: sooner straight after a knockdown
        }

        readonly bool[] lastBlock = new bool[2];
        bool LastBlockHeld(FighterState s) => lastBlock[s.index];

        void TryTrip(FighterState s, FighterState o)
        {
            if (s.stamina < 10) return;
            s.stamina = Mathf.Max(0, s.stamina - 12);
            s.stats.takedownAttempts++;
            float chance = .32f * s.style.takedown / Mathf.Max(.4f, o.style.sprawl) + (o.stamina < 25 ? .2f : 0) + (clinch.pressCage > .5f ? .1f : 0) + (clinch.domHooks >= 2 ? .1f : 0f);
            if (time - o.lastHitTime < .6f && !o.lastHitBlocked) chance += .15f;
            if (Teaching || Rand < Mathf.Clamp(chance, .1f, .85f))
            {
                clinch = null; StartTakedown(s, o, true, 0f, false, "TRIP TAKEDOWN!", .25f);
                if (Teaching) s.grappleCooldown = 0f; // Build 012: in the class PASS is ready (and gold) the moment they are down
            }
            else { clinch.breakMeter += 25; neckWindow[o.index] = 1.1f; Emit(FightEventType.Callout, o.index, text: "TRIP DEFENDED"); } // his head came down: the neck is there
        }

        void UpdateShoot(FighterState s, FighterState o)
        {
            const float levelChange = .22f;
            float d = Distance;
            // Build 007: the drive builds up out of the level change (they stood still for .22 s and then shot off at 3.3 m/s; same reach)
            Vector3 dir = CombatGeometry.Flat(o.pos - s.pos).normalized;
            if (d > .70f) s.pos += dir * (2.75f * CombatGeometry.Smooth(s.modeTime / .30f) * Dt);
            if (s.modeTime > levelChange) s.aimDir = dir;
            if (s.modeTime >= s.modeDuration || (s.modeTime > levelChange && d <= .72f)) ResolveShoot(s, o, d);
        }

        void ResolveShoot(FighterState s, FighterState o, float d)
        {
            if (o.mode == FighterMode.OnBack && d < 1.6f) { StartTakedown(s, o, false, 0f, true, "DIVES IN!", lying: true); return; } // Build 012: past the feet, into the guard
            if (o.mode == FighterMode.Sprawl)
            {
                float stuff = .55f + .25f * (o.style.sprawl - s.style.takedown) + (o.modeTime < .25f ? .15f : 0f);
                if (Rand < Mathf.Clamp(stuff, .25f, .92f))
                {
                    SetMode(s, FighterMode.Stuffed, .88f);
                    o.modeDuration = Mathf.Max(o.modeDuration, o.modeTime + .36f); // an early sprawl was on its way up again when the shot arrived
                    o.stats.sprawls++; o.counterWindow = .5f; neckWindow[o.index] = .95f; // Build 008: the head is under his chest: guillotine
                    Emit(FightEventType.Sprawled, o.index, s.index, text: "SPRAWL!");
                    return;
                }
            }
            if (!StandingHittable(o) || d > .95f)
            {
                SetMode(s, FighterMode.Stuffed, .5f);
                Emit(FightEventType.Whiff, s.index, o.index, text: "SHOT MISSED");
                return;
            }
            float chance = .70f + .20f * (s.style.takedown - o.style.sprawl);
            if (o.mode == FighterMode.Hitstun || (o.mode == FighterMode.Attack && o.InRecovery)) chance += .15f;
            if (o.mode == FighterMode.Neutral && o.guard == GuardLevel.Low) chance -= .30f; // low guard = partial sprawl
            if (o.stamina > 60) chance -= .05f;
            bool fence = ShotIntoFence(s, o); // Build 017: no room to sprawl back
            if (fence) chance += .12f;
            if (Teaching || Rand < Mathf.Clamp(chance, .30f, .95f)) StartTakedown(s, o, true, 0f, false, fence ? "DRIVES HIM INTO THE FENCE!" : "TAKEDOWN!");
            else
            {
                SetMode(s, FighterMode.Stuffed, .55f); neckWindow[o.index] = .7f;
                Emit(FightEventType.Sprawled, o.index, s.index, text: "TAKEDOWN DEFENDED");
            }
        }

        // Build 007: a takedown is one recording of two people (a double leg), played 1.4 times as fast as it was recorded. The simulation moves
        // both along the paths measured from it, and the rig plays the clips in place. Until now each clip was squeezed into .62 s: the attacker
        // flew through the other one and landed a metre and a half behind, and the other one dropped flat within a tenth of a second.
        // In tenths of the takedown: how far the one taken down has gone back (1 = all the way), the distance between the two in metres (a little
        // more than recorded in the middle: these fighters are broader than the two in the suits, and the head went through a hip), and how far
        // the attacker is to their own right, so both arms go round the legs.
        public const float DriveSeconds = .90f, DriveLength = 1.31f;
        static readonly float[] DriveBack = { 0, .015f, .07f, .19f, .316f, .448f, .594f, .74f, .878f, .97f, 1f };
        static readonly float[] DriveGap = { .72f, .62f, .58f, .58f, .58f, .57f, .54f, .46f, .35f, .26f, .22f };
        static readonly float[] DriveSide = { 0, .06f, .14f, .20f, .20f, .20f, .18f, .12f, .06f, .02f, 0 };

        static Vector3 DrivenSpot(GroundState g, FighterState top, Vector3 bottom, float t) =>
            bottom - g.axis * (FallAt(DriveGap, t) * Mathf.Lerp(top.Scale, 1f, t)) +
            CombatGeometry.RightOf(g.axis) * (FallAt(DriveSide, t) * top.Scale * (top.stance == Stance.Southpaw ? -1f : 1f));

        /// <param name="grip">Where in the recording the takedown starts (0..1): out of the clinch they are already holding on.</param>
        /// <param name="turning">A reversal on the mat: nobody is taken down.</param>
        /// <param name="lying">Build 012: the one taken down is already lying there (on the back with the feet up, or only just getting up).</param>
        void StartTakedown(FighterState top, FighterState bottom, bool slam, float escapeStart, bool fromKnockdown, string text, float grip = 0f, bool turning = false, bool lying = false)
        {
            Vector3 axis = CombatGeometry.Flat(bottom.pos - top.pos);
            if (axis.sqrMagnitude < 1e-4f) axis = top.Forward;
            axis.Normalize();
            Vector3 mid = (top.pos + bottom.pos) * .5f;
            float lasts = .62f, rush = 0, far = Distance;
            bool driven = !fromKnockdown && !turning;
            if (driven) { lasts = DriveSeconds; mid = bottom.pos + axis * (DriveLength * bottom.Scale - .30f); }
            bool lies = lying || fromKnockdown && bottom.modeTime > .35f; // already going down: straight into the guard from there
            if (fromKnockdown)
            {
                // Build 007: the top fighter goes to the body, not the other way round. The head points away from where the blow came from.
                if (lies && Vector3.Dot(-bottom.Forward, axis) > .25f) axis = -bottom.Forward;
                mid = bottom.pos - axis * .30f;
                lasts = Mathf.Clamp(.45f + (far - 1.2f) * .2f, .45f, .8f);
                rush = Mathf.Max(0, far - .2f) / (lasts * .8f);
                if (!lies) lasts /= .7f; // still falling: both join the recording where the legs give way
            }
            mid = ClampInside(mid, CageApothem - .95f);
            ground = new GroundState { top = top.index, axis = axis, mid = mid, position = GroundPosition.Guard, fromKnockdown = fromKnockdown, escape = escapeStart, rush = rush };
            clinch = null;
            SetMode(top, FighterMode.Takedown, lasts);
            SetMode(bottom, FighterMode.Takedown, lasts);
            if (driven)
            {
                float back = FallAt(DriveBack, grip);
                ground.driven = true; ground.drivenAt = grip; ground.drivenOff = top.pos - DrivenSpot(ground, top, bottom.pos, grip);
                ground.drivenFrom = (bottom.pos - (mid + axis * .30f) * back) / (1f - back);
                top.modeTime = bottom.modeTime = grip * lasts;
            }
            else if (fromKnockdown && !lies) top.modeTime = bottom.modeTime = .3f * lasts;
            bottom.downed = lies;
            top.role = GrappleRole.Top; bottom.role = GrappleRole.Bottom;
            if (slam)
            {
                float dmg = 3f * top.style.takedown;
                bottom.hp = Mathf.Max(1, bottom.hp - dmg);
                top.stats.takedowns++; top.roundTakedowns++;
                top.roundDamageDealt += dmg;
            }
            hitstopTicks = Mathf.Max(hitstopTicks, 3);
            if (text != null) Emit(FightEventType.TakedownLanded, top.index, bottom.index, text: text);
        }

        /// <summary>Build 007: the bottom fighter turns it round without anybody getting up: a hip bump sweep out of the guard (sits up,
        /// bumps the other one over backwards and follows on top), or a bridge and roll out of the mount (over one shoulder, towards the
        /// middle of the cage). Both end in the other one's guard. (A standing takedown played here before: both were on their feet for
        /// a moment and fell down again.)</summary>
        void Reverse(FighterState s, FighterState o)
        {
            bool roll = ground.position == GroundPosition.Mount;
            bool half = ground.position == GroundPosition.HalfGuard; int oldSide = ground.side; // Build 012: a sweep from half guard
            Vector3 axis = ground.axis, side = CombatGeometry.RightOf(axis), from = s.pos;
            Emit(FightEventType.Sweep, s.index, o.index, text: roll ? "BRIDGE AND ROLL!" : "SWEEP!");
            StartTakedown(s, o, false, 0f, false, null, 0f, true);
            var g = ground;
            g.turnedFrom = roll ? GroundPosition.Mount : half ? GroundPosition.HalfGuard : GroundPosition.Guard;
            g.oldSide = oldSide;
            g.oldAxis = axis; g.oldBot = from;
            g.turnTo = side * (Vector3.Dot(side, from) > 0 ? -1f : 1f);
            g.axis = roll ? axis : -axis; // bumped over backwards the head points the other way, rolled over the side it does not
            if (roll) g.mid = ClampInside(g.mid + g.turnTo * .35f, CageApothem - .95f);
            s.modeDuration = o.modeDuration = roll ? .95f : .85f;
            s.rolling = o.rolling = true;
        }

        public void DebugReverse() { if (ground != null) Reverse(f[1 - ground.top], f[ground.top]); }

        /// <summary>Build 016: the tutorial puts both back on their feet between steps.</summary>
        public void BackToTheFeet()
        {
            if (hold != null) return;
            if (ground != null) EndGround("BACK TO THE FEET");
            else if (clinch != null) EndClinch("BREAK");
        }

        void EndGround(string text)
        {
            if (ground == null) return;
            var g = ground;
            ground = null;
            var top = f[g.top]; var bot = f[1 - g.top];
            // no snapping: both rise where they are and drift apart along the ground axis
            SetMode(top, FighterMode.GetUp, .6f);
            SetMode(bot, FighterMode.GetUp, .9f); // Build 007: .15 s longer for both, so it reads as getting up
            top.role = GrappleRole.None; bot.role = GrappleRole.None; // after SetMode, which notes who was on top
            top.vel = -g.axis * 1.1f; bot.vel = g.axis * 1.1f;
            Emit(FightEventType.StandUp, text: text);
        }

        void GroundInput(FighterState s, in FighterCommand c, FighterState o)
        {
            var g = ground;
            bool top = s.index == g.top;
            if (s.move != null)
            {
                float prev = s.moveTime;
                s.moveTime += Dt;
                if (!s.hitConsumed && prev < s.Startup && s.moveTime >= s.Startup) ResolveAutoStrike(s, o, c, 1f);
                if (s.moveTime >= s.TotalTime) { s.move = null; s.tipValid = false; }
                return;
            }
            // Build 012: walking up the fence nobody strikes; the one on top can only try to drag him back down
            if (g.position == GroundPosition.WallWalk)
            {
                if (top && c.grapple && s.grappleCooldown <= 0f)
                {
                    // Build 017: GRAB with LEVEL from halfway up takes the back
                    if (c.level && g.timer - g.posTime > WallWalkSeconds * .4f) TakeBackOnFence(s, o);
                    else DragOffFence(s, o);
                }
                return;
            }
            if (top)
            {
                // Build 007: punches and elbows come off either hand (jab/hook = lead, cross/uppercut = rear), so ground and pound
                // reads left-right like the real thing; holding LEVEL sends punches to the body (stamina, not the head).
                // Build 012: from side control LOW KICK is a knee to the body
                MoveDef m = null; int hand = 0;
                bool knee = c.lowKick && g.position == GroundPosition.SideControl;
                if (c.jab || c.cross) { m = data.Move("ground_punch"); hand = c.jab ? (int)s.LeadSide : -(int)s.LeadSide; }
                else if (c.hook || c.uppercut) { m = data.Move("ground_elbow"); hand = c.hook ? (int)s.LeadSide : -(int)s.LeadSide; }
                else if (knee) m = data.Move("ground_knee");
                if (m != null && StartGroundStrike(s, m, hand, knee || c.level && m.Path == StrikePath.GroundPunch, g)) return;
                // Build 008: SUB (the kick): the armbar from the mount, the rear-naked choke from the back; Build 012: the americana from side
                // control (with LEVEL the arm-triangle), the arm-triangle from half guard
                if ((c.kick || c.lowKick && !knee) && TrySub(s, o, c.level)) return;
                // Build 008: the mounted fighter turned away to escape: GRAB now takes the back
                if (c.grapple && g.position == GroundPosition.Mount && g.turnAway >= 0) { TakeBack(s, o); return; }
                // Build 012: PASS one step at a time: guard, half guard, side control, mount
                if (c.grapple && s.grappleCooldown <= 0 && (g.position == GroundPosition.Guard || g.position == GroundPosition.HalfGuard || g.position == GroundPosition.SideControl))
                {
                    Pass(s, o);
                    return;
                }
                if (c.slip)
                {
                    // Build 012: he stands up out of it; the one underneath stays down with the feet up (from the back both get up)
                    if (g.position == GroundPosition.Back) EndGround("STANDS UP"); else StandOver(s, o);
                    return;
                }
            }
            else
            {
                // Build 007: fight off the back. From closed guard the bottom fighter can throw short punches and elbows up at
                // the top fighter (a fraction of their standing power: no base to punch from), which also stalls the pound.
                // Build 008: SUB (the kick) off the back: the triangle, or with LEVEL held the kimura (Build 012: from half guard the kimura)
                if ((c.kick || c.lowKick) && TrySub(s, o, c.level)) return;
                if ((g.position == GroundPosition.Guard || g.position == GroundPosition.HalfGuard) && (c.jab || c.cross || c.hook || c.uppercut))
                {
                    bool elbow = c.hook || c.uppercut;
                    var m = data.Move(elbow ? "clinch_elbow" : "short_punch");
                    int hand = c.jab || c.hook ? (int)s.LeadSide : -(int)s.LeadSide;
                    if (m != null && StartGroundStrike(s, m, hand, false, g)) return;
                }
                float ratio = s.style.ground / Mathf.Max(.4f, o.style.ground);
                float posMult = EscapeRate(g.position);
                if (c.slip)
                {
                    g.escape += 13f * ratio * posMult; g.effort = 1f;
                    // Build 008: half way out of the mount he turns to his knees: for a moment his back is there to take
                    if (g.position == GroundPosition.Mount && g.turnAway < 0 && g.escape > 45f && Rand < (s.daze > 30f ? .3f : .12f))
                    {
                        g.turnAway = g.timer;
                        Emit(FightEventType.TurnAway, s.index, o.index, text: "TURNS AWAY!");
                    }
                }
                if (c.move.y < -.5f)
                {
                    g.escape += 7f * ratio * posMult * Dt;
                    // Build 012: in the guard he scoots on his back toward the fence behind him, to walk up it
                    if (g.position == GroundPosition.Guard || g.position == GroundPosition.HalfGuard) g.mid = ClampInside(g.mid + g.axis * (ScootSpeed * Dt), CageApothem - .95f);
                }
                if (c.grapple && s.grappleCooldown <= 0 && (g.position == GroundPosition.Back || g.position == GroundPosition.SideControl))
                {
                    // from under the back there is no sweep: GRAB is a hard burst to turn in and get out (Build 012: under side control, a frame
                    // on the neck and a shrimp)
                    s.grappleCooldown = 1.2f;
                    s.stamina = Mathf.Max(0, s.stamina - 7);
                    g.escape += 18f * ratio * (g.position == GroundPosition.SideControl ? .85f : 1f); g.effort = 1f;
                }
                else if (c.grapple && s.grappleCooldown <= 0)
                {
                    s.grappleCooldown = 1.6f;
                    s.stamina = Mathf.Max(0, s.stamina - 8);
                    g.effort = 1f;
                    float chance = (g.position == GroundPosition.Guard ? .22f : g.position == GroundPosition.HalfGuard ? .20f : .12f) * ratio + (o.stamina < 20 ? .15f : 0);
                    if (Rand < chance)
                    {
                        Reverse(s, o);
                        return;
                    }
                }
                if (g.escape >= 100) BottomEscapes(s, o);
            }
        }

        /// <summary>Begin a ground strike (top or bottom). It resolves automatically when the windup ends.</summary>
        bool StartGroundStrike(FighterState s, MoveDef m, int hand, bool body, GroundState g)
        {
            if (s.stamina < m.stamina * .5f) return false;
            s.stamina = Mathf.Max(0, s.stamina - m.stamina);
            s.move = m; s.moveTime = 0; s.moveScale = 1f / SpeedMult(s, false); s.hitConsumed = false; s.moveInstance++;
            s.aimDir = s.index == g.top ? g.axis : -g.axis; s.aimHeight = .22f;
            s.strikeHand = hand != 0 ? hand : (int)s.LeadSide;
            s.strikeBody = body;
            s.stats.thrown++;
            return true;
        }

        void ClinchStep()
        {
            var cl = clinch;
            cl.timer += Dt;
            cl.breakMeter = Mathf.Max(0, cl.breakMeter - 6f * Dt);
            var dom = f[cl.dominant]; var other = f[1 - cl.dominant];
            lastBlock[0] = blockPrev[0]; lastBlock[1] = blockPrev[1];
            dom.clinchHooks = cl.domHooks; other.clinchHooks = 2 - cl.domHooks; // Build 017: for the poses
            dom.cageLean = cl.leaning; other.cageLean = false;
            dom.cageShot = other.cageShot = cl.shotTime >= 0f;
            if (SwitchStep(cl, dom, other)) return; // Build 017
            Vector3 axis = CombatGeometry.Flat(other.pos - dom.pos);
            if (axis.sqrMagnitude < 1e-4f) axis = dom.Forward;
            axis.Normalize();
            Vector3 mid = (dom.pos + other.pos) * .5f;
            // the dominant fighter walks the pair toward the fence
            float wall = WallDistance(mid);
            cl.pressCage = Mathf.Clamp01(1f - (wall - .35f) / .6f);
            mid += axis * (cl.domHooks >= 2 ? .65f : .45f) * Dt; // Build 017: with both underhooks he walks him back faster
            if (cl.circle != 0f) mid += CombatGeometry.RightOf(axis) * (cl.circle * .7f * Dt); // and the one on the fence slides along it
            mid = ClampInside(mid, CageApothem - .30f);
            float k = 1f - Mathf.Exp(-10f * Dt);
            dom.pos = Vector3.Lerp(dom.pos, mid - axis * .29f, k);
            other.pos = Vector3.Lerp(other.pos, mid + axis * .29f, k);
            dom.vel = other.vel = Vector3.zero;
            FaceOpponent(dom, 600); FaceOpponent(other, 600);
            dom.roundControl += Dt * .5f; dom.stats.controlTime += Dt * .5f;
            if (cl.timer > data.rules.clinchRefBreak && cl.timer - cl.lastStrike > 4f && !Teaching) EndClinch("REFEREE: BREAK!");
        }

        void GroundStep()
        {
            var g = ground;
            g.timer += Dt;
            g.effort = Mathf.Max(0, g.effort - 2.6f * Dt);
            g.finishLeft = Mathf.Max(0f, g.finishLeft - Dt); // Build 018
            // Build 008: the back was there and nobody took it: the turn carries him most of the way out
            if (g.turnAway >= 0 && g.timer - g.turnAway > (Teaching ? LessonTurnWindow : TurnAwayWindow))
            {
                g.turnAway = -1;
                if (g.position == GroundPosition.Mount && !Teaching) g.escape += 30f;
                if (g.escape >= 100) { BottomEscapes(f[1 - g.top], f[g.top]); return; } // Build 012: out from under the mount to half guard
            }
            g.escape = Mathf.Max(g.fromKnockdown ? -25 : 0, g.escape - 4f * Dt);
            if (!g.fromKnockdown && g.escape < 0) g.escape = Mathf.Min(0, g.escape + 10f * Dt);
            lastBlock[0] = blockPrev[0]; lastBlock[1] = blockPrev[1];
            var top = f[g.top]; var bot = f[1 - g.top];
            if (g.position != GroundPosition.WallWalk) top.upright = bot.upright = 0f;
            else
            {
                // Build 012: up the fence (it ends in the clinch)
                if (top.mode == FighterMode.Ground) { top.roundControl += Dt; top.stats.controlTime += Dt; }
                WallWalkStep(g, top, bot);
                return;
            }
            Vector3 botTarget = g.mid + g.axis * .30f;
            // Build 007: in closed guard the top fighter kneels right in the bottom fighter's hips (was .44 m back, which left
            // the legs unable to wrap and the top fighter looking like he knelt beside the man, not in his guard). Build 012: half guard a
            // little to the side, side control beside the chest (TopSpot)
            Vector3 topTarget = TopSpot(g, botTarget, g.position);
            float k = 1f - Mathf.Exp(-(top.mode == FighterMode.Takedown ? 7f : 12f) * Dt);
            if (g.driven && top.mode == FighterMode.Takedown)
            {
                float t = Mathf.Clamp01(top.modeTime / Mathf.Max(.1f, top.modeDuration));
                bot.pos = Vector3.Lerp(g.drivenFrom, botTarget, FallAt(DriveBack, t));
                top.pos = DrivenSpot(g, top, bot.pos, t) + g.drivenOff * (1f - CombatGeometry.Smooth((t - g.drivenAt) / .35f));
            }
            else
            {
                top.pos = g.rush > 0 && top.mode == FighterMode.Takedown ? Vector3.MoveTowards(top.pos, topTarget, g.rush * Dt) : Vector3.Lerp(top.pos, topTarget, k);
                bot.pos = Vector3.Lerp(bot.pos, botTarget, k);
            }
            top.vel = bot.vel = Vector3.zero;
            float yawTop = Mathf.Atan2(g.axis.x, g.axis.z);
            Vector3 faces = TopFacing(g, g.position); // Build 012: across the body in side control
            top.yaw = Mathf.LerpAngle(top.yaw * Mathf.Rad2Deg, Mathf.Atan2(faces.x, faces.z) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
            bot.yaw = Mathf.LerpAngle(bot.yaw * Mathf.Rad2Deg, (yawTop + (g.position == GroundPosition.Back ? 0f : Mathf.PI)) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad; // Build 008: face down under the back, both face the same way
            if (top.mode == FighterMode.Ground) { top.roundControl += Dt; top.stats.controlTime += Dt; }
            if (g.timer - g.lastStrike > data.rules.groundRefStandUp && top.mode == FighterMode.Ground && !Teaching) EndGround("REFEREE STANDS THEM UP");
        }
    }
}
