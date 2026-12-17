using System;
using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    public enum FightPhase { Intro, Fighting, RoundBreak, Over }
    public enum FightMethod { None, KO, TKO, Decision, Draw }
    public enum TrainingDrill { None, Sparring, Defense, Pads }
    public enum Difficulty { Easy, Normal, Hard }

    [Serializable]
    public sealed class FightConfig
    {
        public string fighterA = "clepto", fighterB = "tp";
        public int rounds = 3;
        public float roundSeconds = 90f;
        public bool training;
        public TrainingDrill drill = TrainingDrill.None;
        public Difficulty difficulty = Difficulty.Normal;
        public int seed = 20261217;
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
    }

    public sealed class ClinchState
    {
        public int dominant;
        public float timer, breakMeter, lastStrike, pressCage;
    }

    public enum GroundPosition { Guard, Mount }

    public sealed class GroundState
    {
        public int top;
        public GroundPosition position;
        public Vector3 axis, mid;
        public float timer, escape, lastStrike;
        public bool fromKnockdown;
    }

    /// <summary>
    /// Deterministic fixed-step fight simulation (60 Hz). No Unity scene objects: presentation reads the state,
    /// the director feeds commands. This is the native C# fixed/render separation the preview build relies on.
    /// </summary>
    public sealed class FightSim
    {
        public const float Dt = 1f / 60f;
        public const float CageApothem = 4.05f;   // fighter centre limit (mat edge apothem is ~4.45 m)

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
        public long tick;

        readonly System.Random rng;
        readonly bool[] blockPrev = new bool[2];
        readonly bool[] lowGuardPrev = new bool[2];
        readonly float[] guardStart = new float[2];
        readonly float[] retreatHeld = new float[2];
        readonly string[] comboSeq = { "", "" };
        readonly float[] judgeBias = new float[3];

        public FightSim(CombatData data, FightConfig config)
        {
            this.data = data;
            this.config = config;
            rng = new System.Random(config.seed);
            for (int j = 0; j < 3; j++) judgeBias[j] = (float)(rng.NextDouble() - .5) * 2f;
            Setup(f[0], 0, data.Fighter(config.fighterA));
            Setup(f[1], 1, data.Fighter(config.fighterB));
            StartRound(1);
        }

        void Setup(FighterState s, int index, FighterDef def)
        {
            s.index = index; s.def = def; s.style = def.Style; s.stance = def.Stance;
            s.hp = 100; s.stamina = s.maxStamina = 100;
            s.stats = new FightStats();
        }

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
            if (round >= config.rounds) Decision();
            else { phase = FightPhase.RoundBreak; phaseTimer = data.rules.breakSeconds; }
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
            clinch = null;
            if (ground != null && method != FightMethod.TKO) ground = null;
            // The bell can end a fight mid-clinch or on the mat: release both fighters so nobody is left in a grapple with no partner.
            for (int i = 0; i < 2; i++)
            {
                var s = f[i];
                bool grappling = s.mode == FighterMode.Clinch || s.mode == FighterMode.ClinchEntry || s.mode == FighterMode.Shoot ||
                                 s.mode == FighterMode.Sprawl || s.mode == FighterMode.Stuffed || s.mode == FighterMode.Takedown || s.mode == FighterMode.Ground;
                if (grappling && !(ground != null && s.mode == FighterMode.Ground)) { SetMode(s, FighterMode.Neutral); s.role = GrappleRole.None; }
            }
            if (winner >= 0 && f[winner].mode != FighterMode.KO) SetMode(f[winner], FighterMode.Victory);
            Emit(FightEventType.FightEnd, winner, winner >= 0 ? 1 - winner : -1, text: detail);
        }

        // ------------------------------------------------------------------ tick
        public void Tick(FighterCommand ca, FighterCommand cb)
        {
            tick++;
            if (phase == FightPhase.Over)
            {
                for (int i = 0; i < 2; i++) { f[i].modeTime += Dt; Integrate(f[i], Vector3.zero, Dt); }
                return;
            }
            if (hitstopTicks > 0) { hitstopTicks--; return; }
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
                if (phaseTimer <= 0) StartRound(round + 1);
                return;
            }

            if (!Training)
            {
                clock -= Dt;
                if (clock <= 0) { clock = 0; EndRound(); return; }
            }
            else clock += Dt;

            Step(f[0], ca, f[1]);
            Step(f[1], cb, f[0]);

            if (clinch != null) ClinchStep();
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

            CheckFinish();
            blockPrev[0] = ca.block; blockPrev[1] = cb.block;
            lowGuardPrev[0] = ca.block && ca.level; lowGuardPrev[1] = cb.block && cb.level;
        }

        void SetMode(FighterState s, FighterMode m, float duration = 0)
        {
            s.mode = m; s.modeTime = 0; s.modeDuration = duration;
            if (m != FighterMode.Attack) { s.move = null; s.tipValid = false; }
            if (m != FighterMode.Neutral) s.guard = GuardLevel.None;
        }

        void Step(FighterState s, FighterCommand c, FighterState o)
        {
            s.modeTime += Dt;
            s.blockHeld = c.block;
            s.counterWindow = Mathf.Max(0, s.counterWindow - Dt);
            s.grappleCooldown = Mathf.Max(0, s.grappleCooldown - Dt);
            s.comboWindow = Mathf.Max(0, s.comboWindow - Dt);
            if (s.bufferTime > 0) { s.bufferTime -= Dt; if (s.bufferTime <= 0) s.buffer = ActionRequest.None; }
            if (s.mode != FighterMode.Hitstun) s.daze = Mathf.Max(0, s.daze - 7f * Dt);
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

            UpdateMode(s, o);
            if (clinch != null && (s.mode == FighterMode.Clinch)) { ClinchInput(s, c, o); return; }
            if (ground != null && (s.mode == FighterMode.Ground)) { GroundInput(s, c, o); return; }
            if (s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO || s.mode == FighterMode.Takedown ||
                s.mode == FighterMode.GetUp || s.mode == FighterMode.Victory)
            {
                Integrate(s, Vector3.zero, Dt);
                return;
            }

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

        void HandleCommand(FighterState s, in FighterCommand c, FighterState o)
        {
            int i = s.index;
            bool blockEdge = c.block && !blockPrev[i];
            bool lowGuardEdge = c.block && c.level && !lowGuardPrev[i];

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
            }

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

            var move = ResolveMove(req, level);
            if (move == null) return false;
            if (neutral) return StartMove(s, o, move);
            // Combo route: cancel recovery into a listed follow-up. On contact it is immediate; on a whiff only late in recovery.
            if (s.mode == FighterMode.Attack && s.move != null && s.InRecovery && Array.IndexOf(s.move.chainsTo, move.id) >= 0)
            {
                float recT = (s.moveTime - s.ActiveEnd) / Mathf.Max(.001f, s.TotalTime - s.ActiveEnd);
                if (s.moveContact || recT > .7f) return StartMove(s, o, move);
            }
            return false;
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
            if (m.Context == MoveContext.Stand) AimAt(s, o, 1f);
            s.stats.thrown++;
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
            if (m.Path == StrikePath.Hook || m.Path == StrikePath.Roundhouse || m.Path == StrikePath.LowKick) // arcs aim from the hips; straights and uppercuts from the shoulder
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
            s.moveTime += Dt;
            if (s.move.Context == MoveContext.Stand && s.moveTime < s.Startup)
                AimAt(s, o, 40f * Mathf.Deg2Rad * Dt); // limited tracking: slipping during windup still makes it miss
            if (prev < s.ActiveEnd && s.moveTime >= s.ActiveEnd && !s.hitConsumed && s.move.Context == MoveContext.Stand)
            {
                if (o.mode == FighterMode.Slip)
                {
                    o.stats.evaded++; o.counterWindow = .45f;
                    Emit(FightEventType.Evaded, s.index, o.index, s.move, text: o.slipSide == 2 ? "PULLED BACK" : "SLIPPED");
                }
                else Emit(FightEventType.Whiff, s.index, o.index, s.move);
                s.stats.combo = 0; comboSeq[s.index] = "";
            }
            if (s.moveTime >= s.TotalTime)
            {
                s.lastMove = s.move;
                s.comboWindow = .5f;
                SetMode(s, FighterMode.Neutral);
            }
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
                desired = (toward * (mv.y * fwd) + side * (mv.x * 1.75f)) * foot;
                if (s.mode == FighterMode.Neutral && s.guard != GuardLevel.None) desired *= .62f;
                if (s.mode == FighterMode.Attack) desired *= .28f;
            }
            if (s.mode == FighterMode.Shoot) desired = Vector3.zero; // shoot drives itself
            Integrate(s, desired, Dt);

            // strike lunge
            if (s.mode == FighterMode.Attack && s.move != null && s.moveTime < s.Startup && s.move.Context == MoveContext.Stand)
            {
                float d = CombatGeometry.Flat(o.pos - s.pos).magnitude;
                if (d > .70f) s.pos += s.aimDir * (s.move.lunge / Mathf.Max(.02f, s.Startup)) * Dt;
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
            if (dist < min)
            {
                Vector3 n = dist > 1e-4f ? d / dist : a.Forward;
                float push = Mathf.Min((min - dist) * .5f, 3f * Dt); // soft: never snaps bodies apart
                a.pos -= n * push; b.pos += n * push;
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
            Vector3 toAtt = CombatGeometry.Flat(s.pos - o.pos).normalized;
            float facing = Vector3.Dot(o.Forward, toAtt);
            bool squared = facing > .42f;
            bool counter = IsCounterState(o) || s.counterWindow > 0;
            float dmg = m.damage * PowerMult(s, m);
            if (counter) dmg *= m.counterMult;
            if (!squared) dmg *= 1.15f;
            if (m.Level == StrikeLevel.Head && o.def != null) dmg /= o.def.chin;
            o.hitReactYaw = Mathf.Atan2(-toAtt.x, -toAtt.z);
            o.lastHitTime = time; o.lastHitLevel = m.Level;

            // check kick
            if (m.Level == StrikeLevel.Leg && o.mode == FighterMode.Check && squared)
            {
                float back = m.damage * .6f;
                s.hp = Mathf.Max(Training ? 1 : 0, s.hp - back * data.rules.damageScale);
                s.legDamage += 15;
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

            if (blockMult > 0)
            {
                float chip = dmg * blockMult;
                o.hp = Mathf.Max(Training ? 1 : 0, o.hp - chip * data.rules.damageScale);
                o.stamina = Mathf.Max(0, o.stamina - m.stamina * .65f * (counter ? 1.3f : 1f));
                o.lastHitBlocked = true;
                o.stats.blocked++;
                bool perfect = time - guardStart[o.index] < .20f;
                if (o.stamina <= 0)
                {
                    SetMode(o, FighterMode.Hitstun, m.hitstun);
                    Emit(FightEventType.Callout, o.index, text: "GUARD BROKEN");
                }
                else
                {
                    SetMode(o, FighterMode.Blockstun, m.blockstun);
                    if (perfect) { o.counterWindow = .45f; Emit(FightEventType.Callout, o.index, text: "PERFECT BLOCK"); }
                }
                o.vel += -toAtt * m.push * 2.2f;
                hitstopTicks = Mathf.Max(hitstopTicks, 2);
                s.stats.combo = 0;
                Emit(FightEventType.Blocked, i, o.index, m, chip, point);
                return;
            }

            // clean hit
            o.lastHitBlocked = false;
            o.hp = Mathf.Max(0, o.hp - dmg * data.rules.damageScale);
            switch (m.Level)
            {
                case StrikeLevel.Head: o.daze += m.daze * (counter ? 1.55f : 1f) / (o.def != null ? o.def.chin : 1f); s.stats.headLanded++; break;
                case StrikeLevel.Body:
                    o.bodyDamage += dmg; o.maxStamina = Mathf.Max(55f, 100f - o.bodyDamage * .35f);
                    o.stamina = Mathf.Max(0, o.stamina - dmg * 1.25f); s.stats.bodyLanded++; break;
                case StrikeLevel.Leg: o.legDamage = Mathf.Min(100, o.legDamage + dmg * 2.3f); s.stats.legLanded++; break;
            }
            bool wasShooting = o.mode == FighterMode.Shoot;
            SetMode(o, FighterMode.Hitstun, m.hitstun * (counter ? 1.4f : 1f));
            o.buffer = ActionRequest.None;
            o.vel += -toAtt * m.push * 3f;
            s.stats.landed++; s.stats.damage += dmg; s.roundDamageDealt += dmg; s.roundSigLanded++;
            if (counter) s.stats.counters++;
            s.stats.combo++; s.stats.bestCombo = Mathf.Max(s.stats.bestCombo, s.stats.combo);
            s.comboWindow = .9f;
            hitstopTicks = Mathf.Max(hitstopTicks, (m.damage >= 9 ? 6 : 4) + (counter ? 2 : 0));
            Emit(counter ? FightEventType.Counter : FightEventType.Hit, i, o.index, m, dmg, point, counter,
                counter ? (wasShooting ? "KNEE COUNTER!" : "COUNTER " + m.name + "!") : null);
            ComboCallout(s, m);

            if (o.hp <= 0) { KnockOut(s, o, FightMethod.KO); return; }
            bool liver = m.Level == StrikeLevel.Body && dmg >= 8 && o.stamina < 8 && o.bodyDamage > 35;
            if (m.Level == StrikeLevel.Head && o.daze >= 100 && o.hp < 22 && !Training) { KnockOut(s, o, FightMethod.KO); return; } // hurt and out on their feet
            if ((m.Level == StrikeLevel.Head && o.daze >= 100) || liver) Knockdown(s, o, liver ? "BODY SHOT DOWN!" : "KNOCKDOWN!");
        }

        void ComboCallout(FighterState s, MoveDef m)
        {
            string letter = m.id switch
            {
                "jab" => "1", "cross" => "2", "hook" => "3", "uppercut" => "6", "body_hook" => "B", "rear_body_hook" => "B",
                "body_jab" => "b", "body_cross" => "b", "low_kick" => "L", "body_kick" => "K", "head_kick" => "H", _ => "x"
            };
            var seq = (comboSeq[s.index] + letter);
            if (seq.Length > 4) seq = seq.Substring(seq.Length - 4);
            comboSeq[s.index] = seq;
            string name = null;
            if (seq.EndsWith("123")) name = "ONE-TWO-THREE";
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
            SetMode(o, FighterMode.Knockdown, data.rules.knockdownSeconds);
            o.daze = 55;
            o.knockdownsThisRound++; o.knockdownsTotal++;
            o.role = GrappleRole.None; att.role = GrappleRole.None;
            att.stats.knockdowns++; att.roundKnockdownsScored++;
            hitstopTicks = Mathf.Max(hitstopTicks, 9);
            Emit(FightEventType.Knockdown, att.index, o.index, att.move, 0, CombatGeometry.HeadCenter(o), text: text);
            if (!Training && o.knockdownsThisRound >= data.rules.knockdownsForTko) KnockOut(att, o, FightMethod.TKO);
        }

        void KnockOut(FighterState att, FighterState o, FightMethod method)
        {
            if (Training) { o.hp = 25; o.daze = 0; if (o.mode == FighterMode.Hitstun) o.modeDuration = .6f; return; }
            string finisher = att.move != null ? att.move.name : "STRIKES";
            if (method == FightMethod.KO)
            {
                clinch = null; ground = null;
                SetMode(o, FighterMode.KO);
                o.role = GrappleRole.None; att.role = GrappleRole.None;
                if (att.mode != FighterMode.KO) SetMode(att, FighterMode.Victory);
                hitstopTicks = Mathf.Max(hitstopTicks, 12);
                Emit(FightEventType.KO, att.index, o.index, att.move, 0, CombatGeometry.HeadCenter(o), text: "KNOCKOUT!");
                Finish(att.index, FightMethod.KO, "KO · " + finisher);
            }
            else
            {
                Emit(FightEventType.TKO, att.index, o.index, text: "REFEREE STOPPAGE!");
                if (ground != null) { ground = null; }
                if (o.mode != FighterMode.Knockdown) SetMode(o, FighterMode.KO);
                o.role = GrappleRole.None; att.role = GrappleRole.None;
                SetMode(att, FighterMode.Victory);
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
        bool StartGrapple(FighterState s, FighterState o, bool level)
        {
            float d = Distance;
            if (o.mode == FighterMode.Knockdown && d < 1.9f)
            {
                StartTakedown(s, o, false, -25f, true, "POUNCES!");
                return true;
            }
            if (d < 1.05f && !level)
            {
                if (s.stamina < 6) return false;
                s.stamina -= 6;
                SetMode(s, FighterMode.ClinchEntry, .26f);
                return true;
            }
            if (d < 2.1f)
            {
                if (s.stamina < 12) { if (s.index == 0) Emit(FightEventType.Callout, 0, text: "TOO TIRED TO SHOOT"); return false; }
                s.stamina -= 15;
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
            if (Rand < Mathf.Clamp(chance, .2f, .95f)) StartClinch(s, o);
            else { SetMode(s, FighterMode.Stuffed, .30f); Emit(FightEventType.Callout, o.index, text: "CLINCH DENIED"); }
        }

        /// <summary>Tests/captures only: put the fighters straight into a clinch or a completed takedown.</summary>
        public void DebugStartClinch(int dominant) => StartClinch(f[dominant], f[1 - dominant]);
        public void DebugStartTakedown(int top) => StartTakedown(f[top], f[1 - top], false, 0, false, "TAKEDOWN");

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
            if (s.move != null)
            {
                float prev = s.moveTime;
                s.moveTime += Dt;
                if (!s.hitConsumed && prev < s.Startup && s.moveTime >= s.Startup) ResolveAutoStrike(s, o, c, dom ? 1f : .8f);
                if (s.moveTime >= s.TotalTime) { s.move = null; s.tipValid = false; }
                return;
            }
            MoveDef m = null;
            if (c.kick || c.lowKick) m = dom ? data.Move("clinch_knee") : null;
            else if (c.hook || c.uppercut) m = data.Move("clinch_elbow");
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
                if (dom) TryTrip(s, o);
                else
                {
                    float chance = .30f * (s.style.clinch / Mathf.Max(.3f, o.style.clinch)) + (o.stamina < 20 ? .2f : 0);
                    if (Rand < chance)
                    {
                        cl.dominant = s.index; s.role = GrappleRole.Dominant; o.role = GrappleRole.Controlled; cl.breakMeter = 0;
                        Emit(FightEventType.ClinchReversal, s.index, o.index, text: "POSITION REVERSED");
                    }
                    else s.stamina = Mathf.Max(0, s.stamina - 5);
                }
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
                cl.breakMeter += gain * ratio * (cl.pressCage > .5f ? .7f : 1f);
                s.stamina = Mathf.Max(0, s.stamina - gain * .08f);
                if (cl.breakMeter >= 100) EndClinch("BROKE FREE");
            }
        }

        void ResolveAutoStrike(FighterState s, FighterState o, in FighterCommand c, float mult)
        {
            var m = s.move;
            s.hitConsumed = true; s.moveContact = true;
            bool covering = ground != null ? (o.role == GrappleRole.Bottom && LastBlockHeld(o)) : LastBlockHeld(o);
            float dmg = m.damage * PowerMult(s, m) * mult;
            if (ground != null && s.role == GrappleRole.Top) dmg *= ground.position == GroundPosition.Mount ? 1.25f : .75f; // closed guard limits posture
            if (m.Level == StrikeLevel.Head && o.def != null) dmg /= o.def.chin;
            if (covering) dmg *= m.Level == StrikeLevel.Head ? .45f : .7f;
            o.hp = Mathf.Max(Training ? 1 : 0, o.hp - dmg * data.rules.damageScale);
            if (m.Level == StrikeLevel.Head && !covering) o.daze += m.daze / (o.def != null ? o.def.chin : 1f);
            if (m.Level == StrikeLevel.Body) { o.bodyDamage += dmg; o.stamina = Mathf.Max(0, o.stamina - dmg); o.maxStamina = Mathf.Max(55f, 100f - o.bodyDamage * .35f); }
            o.lastHitTime = time; o.lastHitLevel = m.Level; o.lastHitBlocked = covering;
            Vector3 toAtt = CombatGeometry.Flat(s.pos - o.pos).normalized;
            o.hitReactYaw = Mathf.Atan2(-toAtt.x, -toAtt.z);
            if (!covering) { s.stats.landed++; s.roundSigLanded++; } else o.stats.blocked++;
            s.stats.damage += dmg; s.roundDamageDealt += dmg;
            if (clinch != null) { s.stats.clinchStrikes++; clinch.lastStrike = clinch.timer; }
            if (ground != null)
            {
                s.stats.groundStrikes++; ground.lastStrike = ground.timer;
                if (!covering) { o.groundUnanswered++; o.groundUnansweredTimer = 4f; }
            }
            hitstopTicks = Mathf.Max(hitstopTicks, covering ? 2 : 4);
            Vector3 point = m.Level == StrikeLevel.Head ? CombatGeometry.HeadCenter(o) : o.pos + Vector3.up * 1.1f;
            if (ground != null) point = o.pos + Vector3.up * .25f + ground.axis * .55f;
            Emit(covering ? FightEventType.Blocked : FightEventType.Hit, s.index, o.index, m, dmg, point);
            if (o.hp <= 0)
            {
                if (ground != null) KnockOut(s, o, FightMethod.TKO);
                else KnockOut(s, o, FightMethod.KO);
                return;
            }
            if (clinch != null && o.daze >= 100) { Knockdown(s, o, "DROPPED IN THE CLINCH!"); return; }
            if (ground != null && o.groundUnanswered >= data.rules.groundUnansweredForTko && (o.daze > 60 || o.hp < 20)) KnockOut(s, o, FightMethod.TKO);
        }

        readonly bool[] lastBlock = new bool[2];
        bool LastBlockHeld(FighterState s) => lastBlock[s.index];

        void TryTrip(FighterState s, FighterState o)
        {
            if (s.stamina < 10) return;
            s.stamina -= 12;
            s.stats.takedownAttempts++;
            float chance = .32f * s.style.takedown / Mathf.Max(.4f, o.style.sprawl) + (o.stamina < 25 ? .2f : 0) + (clinch.pressCage > .5f ? .1f : 0);
            if (time - o.lastHitTime < .6f && !o.lastHitBlocked) chance += .15f;
            if (Rand < Mathf.Clamp(chance, .1f, .85f)) { clinch = null; StartTakedown(s, o, true, 0f, false, "TRIP TAKEDOWN!"); }
            else { clinch.breakMeter += 25; Emit(FightEventType.Callout, o.index, text: "TRIP DEFENDED"); }
        }

        void UpdateShoot(FighterState s, FighterState o)
        {
            const float levelChange = .22f;
            float d = Distance;
            if (s.modeTime > levelChange)
            {
                Vector3 dir = CombatGeometry.Flat(o.pos - s.pos).normalized;
                if (d > .70f) s.pos += dir * 3.3f * Dt;
                s.aimDir = dir;
            }
            if (s.modeTime >= s.modeDuration || (s.modeTime > levelChange && d <= .72f)) ResolveShoot(s, o, d);
        }

        void ResolveShoot(FighterState s, FighterState o, float d)
        {
            if (o.mode == FighterMode.Sprawl)
            {
                float stuff = .55f + .25f * (o.style.sprawl - s.style.takedown) + (o.modeTime < .25f ? .15f : 0f);
                if (Rand < Mathf.Clamp(stuff, .25f, .92f))
                {
                    SetMode(s, FighterMode.Stuffed, .80f);
                    o.stats.sprawls++; o.counterWindow = .5f;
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
            if (Rand < Mathf.Clamp(chance, .30f, .95f)) StartTakedown(s, o, true, 0f, false, "TAKEDOWN!");
            else
            {
                SetMode(s, FighterMode.Stuffed, .55f);
                Emit(FightEventType.Sprawled, o.index, s.index, text: "TAKEDOWN DEFENDED");
            }
        }

        void StartTakedown(FighterState top, FighterState bottom, bool slam, float escapeStart, bool fromKnockdown, string text)
        {
            Vector3 axis = CombatGeometry.Flat(bottom.pos - top.pos);
            if (axis.sqrMagnitude < 1e-4f) axis = top.Forward;
            axis.Normalize();
            Vector3 mid = (top.pos + bottom.pos) * .5f;
            mid = ClampInside(mid, CageApothem - .95f);
            ground = new GroundState { top = top.index, axis = axis, mid = mid, position = GroundPosition.Guard, fromKnockdown = fromKnockdown, escape = escapeStart };
            clinch = null;
            SetMode(top, FighterMode.Takedown, fromKnockdown ? .45f : .62f);
            SetMode(bottom, FighterMode.Takedown, fromKnockdown ? .45f : .62f);
            top.role = GrappleRole.Top; bottom.role = GrappleRole.Bottom;
            if (slam)
            {
                float dmg = 3f * top.style.takedown;
                bottom.hp = Mathf.Max(1, bottom.hp - dmg);
                top.stats.takedowns++; top.roundTakedowns++;
                top.roundDamageDealt += dmg;
            }
            hitstopTicks = Mathf.Max(hitstopTicks, 3);
            Emit(FightEventType.TakedownLanded, top.index, bottom.index, text: text);
        }

        void EndGround(string text)
        {
            if (ground == null) return;
            var g = ground;
            ground = null;
            var top = f[g.top]; var bot = f[1 - g.top];
            top.role = GrappleRole.None; bot.role = GrappleRole.None;
            // no snapping: both rise where they are and drift apart along the ground axis
            SetMode(top, FighterMode.GetUp, .45f);
            SetMode(bot, FighterMode.GetUp, .75f);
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
            if (top)
            {
                MoveDef m = null;
                if (c.jab || c.cross) m = data.Move("ground_punch");
                else if (c.hook || c.uppercut) m = data.Move("ground_elbow");
                if (m != null && s.stamina >= m.stamina * .5f)
                {
                    s.stamina = Mathf.Max(0, s.stamina - m.stamina);
                    s.move = m; s.moveTime = 0; s.moveScale = 1f / SpeedMult(s, false); s.hitConsumed = false; s.moveInstance++;
                    s.aimDir = g.axis; s.aimHeight = .22f;
                    s.stats.thrown++;
                    return;
                }
                if (c.grapple && s.grappleCooldown <= 0 && g.position == GroundPosition.Guard)
                {
                    s.grappleCooldown = 1.5f;
                    s.stamina = Mathf.Max(0, s.stamina - 8);
                    float chance = .35f * s.style.ground / Mathf.Max(.4f, o.style.ground) + (o.daze > 50 ? .25f : 0);
                    if (Rand < chance) { g.position = GroundPosition.Mount; g.escape = Mathf.Min(g.escape, 0); Emit(FightEventType.GroundPass, s.index, o.index, text: "FULL MOUNT!"); }
                    else Emit(FightEventType.Callout, o.index, text: "PASS BLOCKED");
                    return;
                }
                if (c.slip) { EndGround("STANDS UP"); return; }
            }
            else
            {
                float ratio = s.style.ground / Mathf.Max(.4f, o.style.ground);
                float posMult = g.position == GroundPosition.Mount ? .5f : 1f;
                if (c.slip) g.escape += 13f * ratio * posMult;
                if (c.move.y < -.5f) g.escape += 7f * ratio * posMult * Dt;
                if (c.grapple && s.grappleCooldown <= 0)
                {
                    s.grappleCooldown = 1.6f;
                    s.stamina = Mathf.Max(0, s.stamina - 8);
                    float chance = (g.position == GroundPosition.Guard ? .22f : .12f) * ratio + (o.stamina < 20 ? .15f : 0);
                    if (Rand < chance)
                    {
                        Emit(FightEventType.Sweep, s.index, o.index, text: g.position == GroundPosition.Guard ? "SWEEP!" : "BRIDGE AND ROLL!");
                        var newTop = s; var newBottom = o;
                        StartTakedown(newTop, newBottom, false, 0f, false, "REVERSAL");
                        return;
                    }
                }
                if (g.escape >= 100) EndGround(g.position == GroundPosition.Mount ? "ESCAPED THE MOUNT" : "BACK TO THE FEET");
            }
        }

        void ClinchStep()
        {
            var cl = clinch;
            cl.timer += Dt;
            cl.breakMeter = Mathf.Max(0, cl.breakMeter - 6f * Dt);
            var dom = f[cl.dominant]; var other = f[1 - cl.dominant];
            lastBlock[0] = blockPrev[0]; lastBlock[1] = blockPrev[1];
            Vector3 axis = CombatGeometry.Flat(other.pos - dom.pos);
            if (axis.sqrMagnitude < 1e-4f) axis = dom.Forward;
            axis.Normalize();
            Vector3 mid = (dom.pos + other.pos) * .5f;
            // the dominant fighter walks the pair toward the fence
            float wall = WallDistance(mid);
            cl.pressCage = Mathf.Clamp01(1f - (wall - .35f) / .6f);
            mid += axis * .25f * Dt;
            mid = ClampInside(mid, CageApothem - .30f);
            float k = 1f - Mathf.Exp(-10f * Dt);
            dom.pos = Vector3.Lerp(dom.pos, mid - axis * .29f, k);
            other.pos = Vector3.Lerp(other.pos, mid + axis * .29f, k);
            dom.vel = other.vel = Vector3.zero;
            FaceOpponent(dom, 600); FaceOpponent(other, 600);
            dom.roundControl += Dt * .5f; dom.stats.controlTime += Dt * .5f;
            if (cl.timer > data.rules.clinchRefBreak && cl.timer - cl.lastStrike > 4f) EndClinch("REFEREE: BREAK!");
        }

        void GroundStep()
        {
            var g = ground;
            g.timer += Dt;
            g.escape = Mathf.Max(g.fromKnockdown ? -25 : 0, g.escape - 4f * Dt);
            if (!g.fromKnockdown && g.escape < 0) g.escape = Mathf.Min(0, g.escape + 10f * Dt);
            lastBlock[0] = blockPrev[0]; lastBlock[1] = blockPrev[1];
            var top = f[g.top]; var bot = f[1 - g.top];
            Vector3 botTarget = g.mid + g.axis * .30f;
            Vector3 topTarget = g.position == GroundPosition.Mount ? botTarget + g.axis * .10f : botTarget - g.axis * .44f;
            float k = 1f - Mathf.Exp(-(top.mode == FighterMode.Takedown ? 7f : 12f) * Dt);
            top.pos = Vector3.Lerp(top.pos, topTarget, k);
            bot.pos = Vector3.Lerp(bot.pos, botTarget, k);
            top.vel = bot.vel = Vector3.zero;
            float yawTop = Mathf.Atan2(g.axis.x, g.axis.z);
            top.yaw = Mathf.LerpAngle(top.yaw * Mathf.Rad2Deg, yawTop * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
            bot.yaw = Mathf.LerpAngle(bot.yaw * Mathf.Rad2Deg, (yawTop + Mathf.PI) * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
            if (top.mode == FighterMode.Ground) { top.roundControl += Dt; top.stats.controlTime += Dt; }
            if (g.timer - g.lastStrike > data.rules.groundRefStandUp && top.mode == FighterMode.Ground) EndGround("REFEREE STANDS THEM UP");
        }
    }
}
