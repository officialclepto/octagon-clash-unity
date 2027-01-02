using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 008: one side of a grip battle. A needle sweeps the gauge back and forth; a tap while it is over the gold cranks the hold
    /// (attacker) or peels it (defender), a tap off the gold slips and locks the taps out for a moment (no mashing). The fuller bar wins.</summary>
    public sealed partial class GripGauge
    {
        public float needle, dir = 1f, speed = 1.1f;   // 0..1, ping-pong
        public float gold = .5f, width = .17f;         // the gold window: its centre and width (0..1)
        public float fill;                             // 0..100
        public float lockout;                          // seconds: a slip, taps are not counted
        public float since = 9f;                       // seconds since the last tap (the HUD flashes it)
        public int last;                               // how the last tap went: +1 in the gold, -1 a slip
        public int taps, good;
        public bool InGold => Mathf.Abs(needle - gold) <= width * .5f;
        public GripGauge Copy() { var c = (GripGauge)MemberwiseClone(); c.path = (int[])path.Clone(); return c; }
    }

    /// <summary>Build 008: a hold that is on: who has it, the two gauges, how long it has lasted, and the ground position it went on from
    /// (null for the guillotine on the feet).</summary>
    public sealed class SubmissionState
    {
        public SubHold hold;
        /// <summary>Build 016: the hold's own name when it is one of the family of another (the D'Arce is held as the guillotine is, from the
        /// front headlock; the Brabo as the arm-triangle is): <see cref="hold"/> is the shape, which the bodies, the escapes and the poses follow.</summary>
        public SubHold named;
        public SubHold Named => named != SubHold.None ? named : hold;
        public int attacker;
        public float timer, limit = FightSim.HoldLimit;
        public bool standing, tight;
        public Vector3 axis, mid;                      // the pair on their feet: the attacker looks along axis
        public GripGauge[] gauge = { new GripGauge(), new GripGauge() };
        public float tapAt = -1;                       // timer when the defender tapped (-1 = no tap)
        public GroundState g;
        public SubmissionState Copy()
        {
            var c = (SubmissionState)MemberwiseClone();
            c.gauge = new[] { gauge[0].Copy(), gauge[1].Copy() };
            return c;
        }
    }

    /// <summary>
    /// Build 008 submissions. SUB is the kick wherever it did nothing before: on the mat (the armbar from the mount, the rear-naked choke from
    /// the back, the triangle and with LEVEL the kimura off the back in the guard), the controlled fighter's kick in the clinch, and for a
    /// moment after a stuffed shot (the guillotine on the head that came in low). A hold is a grip battle of three to five seconds, see
    /// <see cref="GripGauge"/>. A full attacker bar is the tap; a full defender bar, or the five seconds, is the escape, and a failed hold
    /// costs stamina and usually the position, so holds cannot be chained. Nothing here draws a ring round the fighters.
    /// </summary>
    public sealed partial class FightSim
    {
        public const float HoldLimit = 5f, SubCooldown = 10f, ReleaseAfter = 1.1f, SubStamina = 15f, TurnAwayWindow = 1.2f;

        /// <summary>The hold that is on (null = none). After a tap it stays until the attacker lets go.</summary>
        public SubmissionState hold;
        /// <summary>Seconds during which this fighter can catch the other one's neck (a shot or a trip that came in low and was stopped).</summary>
        readonly float[] neckWindow = new float[2];

        public static string HoldName(SubHold h) => h switch
        {
            SubHold.RearNaked => "REAR-NAKED CHOKE", SubHold.Armbar => "ARMBAR", SubHold.Triangle => "TRIANGLE CHOKE",
            SubHold.Kimura => "KIMURA", SubHold.Guillotine => "GUILLOTINE",
            SubHold.ArmTriangle => "ARM-TRIANGLE", SubHold.Americana => "AMERICANA", // Build 012
            SubHold.Darce => "D'ARCE CHOKE", SubHold.Brabo => "BRABO CHOKE", _ => "" // Build 016
        };

        /// <summary>Build 016: the hold whose shape a hold takes (the D'Arce from the front headlock is held as the guillotine, the Brabo from
        /// half guard as the arm-triangle). Every other hold is its own shape.</summary>
        public static SubHold Shape(SubHold h) => h switch { SubHold.Darce => SubHold.Guillotine, SubHold.Brabo => SubHold.ArmTriangle, _ => h };

        /// <summary>The word on the SUB button.</summary>
        public static string HoldButton(SubHold h) => h switch
        {
            SubHold.RearNaked => "CHOKE", SubHold.Armbar => "ARMBAR", SubHold.Triangle => "TRIANGLE",
            SubHold.Kimura => "KIMURA", SubHold.Guillotine => "GUILLO-\nTINE",
            SubHold.ArmTriangle => "ARM\nTRIANGLE", SubHold.Americana => "AMERI-\nCANA", // Build 012
            SubHold.Darce => "D'ARCE", SubHold.Brabo => "BRABO", _ => "SUB" // Build 016
        };

        /// <summary>How a fighter lies when a hold ends, for the way they get up: Top = off the knees, Bottom = off the back, None = on the feet.</summary>
        public static GrappleRole HoldLies(SubHold h, bool attacker) => Shape(h) switch
        {
            SubHold.RearNaked => GrappleRole.Top, // both on their knees: they get up off the knees
            SubHold.Armbar => GrappleRole.Bottom,
            SubHold.Triangle or SubHold.Kimura => attacker ? GrappleRole.Bottom : GrappleRole.Top,
            SubHold.ArmTriangle or SubHold.Americana => attacker ? GrappleRole.Top : GrappleRole.Bottom, // Build 012: on top in side control
            _ => GrappleRole.None
        };

        /// <summary>The hold SUB (the kick, LEVEL held for the kimura) would put on now, None if there is none.</summary>
        /// <param name="anyway">For the button's word: ignore the stamina and a hold that just failed.</param>
        public SubHold SubFor(FighterState s, bool level, bool anyway = false)
        {
            if (phase != FightPhase.Fighting || hold != null || s == null) return SubHold.None;
            if (!anyway && (s.subCooldown > 0f || s.stamina < SubStamina)) return SubHold.None;
            var h = HoldHere(s, level, anyway);
            return MoveBook.Level(s.def, h) > 0 ? h : SubHold.None; // Build 013: a career fighter puts on only the holds learned (the armbar and the choke are known to all)
        }

        SubHold HoldHere(FighterState s, bool level, bool anyway)
        {
            var o = Other(s);
            if (ground != null)
            {
                if (s.mode != FighterMode.Ground || o.mode != FighterMode.Ground || !anyway && s.move != null) return SubHold.None;
                // Build 012: the americana from side control (with LEVEL the arm-triangle), the arm-triangle from half guard; underneath half
                // guard the kimura
                if (ground.top == s.index) return ground.position switch
                {
                    GroundPosition.Mount => SubHold.Armbar, GroundPosition.Back => SubHold.RearNaked,
                    GroundPosition.SideControl => level ? SubHold.ArmTriangle : SubHold.Americana,
                    GroundPosition.HalfGuard => level && !DebugNo016 ? SubHold.Brabo : SubHold.ArmTriangle, // Build 016: with LEVEL the Brabo
                    _ => SubHold.None
                };
                return ground.position == GroundPosition.Guard ? (level ? SubHold.Kimura : SubHold.Triangle) : ground.position == GroundPosition.HalfGuard ? SubHold.Kimura : SubHold.None;
            }
            if (clinch != null)
                return s.mode == FighterMode.Clinch && s.role == GrappleRole.Controlled && (anyway || s.move == null) ? SubHold.Guillotine : SubHold.None;
            if (neckWindow[s.index] > 0f && o.mode == FighterMode.Stuffed && (s.mode == FighterMode.Neutral || s.mode == FighterMode.Sprawl) && Distance < 1.25f)
                return level && !DebugNo016 ? SubHold.Darce : SubHold.Guillotine; // Build 016: with LEVEL the arm goes under his and it is the D'Arce
            return SubHold.None;
        }

        /// <summary>Build 013: the hold of a lesson's move (None for a strike).</summary>
        static SubHold LessonHold(string id) { var e = MoveBook.Get(id); return e != null && e.hold ? e.sub : SubHold.None; }

        bool TrySub(FighterState s, FighterState o, bool level)
        {
            var h = SubFor(s, level);
            if (h == SubHold.None)
            {
                if (s.subCooldown > 0f && SubFor(s, level, true) != SubHold.None && s.index == 0) Emit(FightEventType.Callout, s.index, text: "NOT YET");
                else if (s.index == 0 && phase == FightPhase.Fighting && hold == null && s.subCooldown <= 0f && s.stamina >= SubStamina)
                {
                    var unknown = HoldHere(s, level, false); // Build 013: a hold that is there, but the career fighter has not learned it
                    if (unknown != SubHold.None && MoveBook.Level(s.def, unknown) == 0) Emit(FightEventType.Callout, s.index, text: HoldName(unknown) + " NOT LEARNED");
                }
                return false;
            }
            StartHold(s, o, h, Shape(h) != SubHold.Guillotine || neckWindow[s.index] > 0f);
            return true;
        }

        void StartHold(FighterState att, FighterState def, SubHold h, bool tight)
        {
            SubHold named = h; h = Shape(h); // Build 016: the D'Arce and the Brabo are held as the guillotine and the arm-triangle are
            att.stamina = Mathf.Max(0, att.stamina - 8f);
            att.stats.subAttempts++;
            if (lessonMove != null && LessonHold(lessonMove) == named) att.stats.lessonThrown++; // Build 013
            bool standing = h == SubHold.Guillotine;
            var hs = new SubmissionState { hold = h, named = named != h ? named : SubHold.None, attacker = att.index, standing = standing, tight = tight, g = ground };
            if (standing)
            {
                clinch = null;
                Vector3 axis = CombatGeometry.Flat(def.pos - att.pos);
                if (axis.sqrMagnitude < 1e-4f) axis = att.Forward;
                axis.Normalize();
                hs.axis = axis;
                hs.mid = ClampInside((att.pos + def.pos) * .5f, CageApothem - .6f);
                att.role = GrappleRole.Dominant; def.role = GrappleRole.Controlled;
            }
            else ground.turnAway = -1;
            neckWindow[att.index] = 0f;
            hold = hs;
            // the arm: the one nearer the middle of the cage, so the attacker does not fall back into the fence
            int side = 1;
            if (h == SubHold.Americana) side = ground.side;          // Build 012: the far arm, pinned bent by his head
            else if (h == SubHold.ArmTriangle) side = -ground.side; // the near arm, pushed up across his face
            else if (!standing)
            {
                Vector3 defRight = h == SubHold.Armbar ? -CombatGeometry.RightOf(ground.axis) : CombatGeometry.RightOf(ground.axis);
                side = Vector3.Dot(defRight, -def.pos) >= 0f ? 1 : -1;
            }
            foreach (var s in f)
            {
                SetMode(s, FighterMode.Submission);
                s.hold = h; s.holdBy = att.index; s.holdDepth = 0f; s.holdPeel = 0f; s.holdTap = -1f; s.holdSide = side;
                s.buffer = ActionRequest.None;
            }
            SetupGauges(hs, att, def);
            LessonGauge(hs);
            SetupStyle(hs); // Build 018: the player's battle (the needle, the roll, the trace or the squeeze)
            hitstopTicks = Mathf.Max(hitstopTicks, 3);
            Emit(FightEventType.SubAttempt, att.index, def.index, text: HoldName(named) + "!");
        }

        /// <summary>How wide the gold is for each side: submission skill against the other one's ground game, stamina, damage taken, the
        /// position (it widens the attacker's gold), and a fighter who is hurt defends worse. Tuned so that between two CPU fighters of
        /// the same level about one hold in three ends in a tap (in real fights it is fewer than half), and a player who taps on the gold
        /// finishes most of theirs and gets out of most of the CPU's.</summary>
        void SetupGauges(SubmissionState hs, FighterState att, FighterState def)
        {
            float skill = Mathf.Clamp(att.style.submission / Mathf.Max(.4f, def.style.ground), .55f, 1.8f);
            float pos = hs.hold switch
            {
                SubHold.RearNaked => 1.18f, SubHold.Armbar => 1.10f, SubHold.Triangle => 1.0f, SubHold.Kimura => .96f,
                SubHold.ArmTriangle => hs.named == SubHold.Brabo ? 1.10f : 1.06f, SubHold.Americana => .98f, // Build 012; Build 016: the Brabo bites a little deeper
                _ => hs.named == SubHold.Darce ? (hs.tight ? 1.08f : .82f) : hs.tight ? 1.04f : .78f
            };
            float Fit(FighterState s) => Mathf.Lerp(.62f, 1.1f, s.stamina / 100f) * Mathf.Lerp(.72f, 1.05f, s.hp / 100f);
            float a = .17f * Mathf.Pow(skill, .6f) * Fit(att) * pos, d = .17f * Mathf.Pow(1f / skill, .6f) * Fit(def);
            if (def.daze > 40f) { a *= 1.2f; d *= .8f; }
            a *= MoveBook.Gold(MoveBook.Level(att.def, hs.Named)); // Build 013: the level of a learned hold (the armbar and the choke: as before)
            hs.gauge[att.index].width = Mathf.Clamp(a, .07f, .34f);
            hs.gauge[def.index].width = Mathf.Clamp(d, .07f, .34f);
            foreach (var gg in hs.gauge)
            {
                gg.needle = Rand * .15f; gg.dir = 1f; gg.speed = 1.05f + Rand * .12f;
                gg.gold = Mathf.Clamp(.45f + Rand * .35f, gg.width * .5f + .03f, 1f - gg.width * .5f - .03f);
                gg.fill = 0f; gg.lockout = 0f; gg.since = 9f; gg.last = 0; gg.taps = gg.good = 0;
            }
        }

        /// <summary>How hard the position itself works for the attacker (a little fill by itself every second).</summary>
        static float Pressure(SubmissionState hs) => hs.hold switch
        {
            SubHold.RearNaked => 1.3f, SubHold.Armbar => 1.15f, SubHold.Triangle => 1f, SubHold.Kimura => .9f,
            SubHold.ArmTriangle => 1.1f, SubHold.Americana => .95f, _ => hs.tight ? 1f : .7f
        };

        /// <summary>Every button counts as a tap in a grip battle (one a tick).</summary>
        void HoldInput(FighterState s, in FighterCommand c, FighterState o)
        {
            var hs = hold;
            if (StyleInput(s, c, o, hs)) return; // Build 018: a battle that is not the needle
            bool press = c.AnyStrike || c.grapple || c.slip || c.switchStance || c.block && !blockPrev[s.index];
            if (!press || hs.tapAt >= 0f) return;
            var gg = hs.gauge[s.index];
            if (gg.lockout > 0f) return;
            bool att = s.index == hs.attacker;
            gg.taps++; gg.since = 0f;
            if (gg.InGold)
            {
                float centre = 1f - Mathf.Abs(gg.needle - gg.gold) / Mathf.Max(.01f, gg.width * .5f); // 1 right in the middle
                gg.fill = Mathf.Min(100f, gg.fill + (17f + 7f * centre) * (att ? 1f : 1.1f)); // fighting for your life counts a little more
                gg.good++; gg.last = 1;
                var og = hs.gauge[o.index];
                og.fill = Mathf.Max(0f, og.fill - 5f);
                // the gold moves away from the needle, and the needle quickens
                float g;
                int tries = 0;
                do { g = gg.width * .5f + .03f + Rand * (1f - gg.width - .06f); }
                while (Mathf.Abs(g - gg.needle) < .3f && ++tries < 8);
                gg.gold = g;
                gg.speed = Mathf.Min(1.9f, gg.speed + .07f);
                s.stamina = Mathf.Max(0f, s.stamina - 1.5f);
                Emit(att ? FightEventType.SubCrank : FightEventType.SubDefend, s.index, o.index, damage: gg.fill / 100f);
            }
            else
            {
                gg.fill = Mathf.Max(0f, gg.fill - 9f);
                gg.last = -1; gg.lockout = .32f;
                s.stamina = Mathf.Max(0f, s.stamina - 2.5f);
                Emit(FightEventType.SubSlip, s.index, o.index);
            }
        }

        void HoldStep()
        {
            var hs = hold;
            var att = f[hs.attacker]; var def = f[1 - hs.attacker];
            hs.timer += Dt;
            PlaceHold(hs, att, def);
            if (hs.tapAt >= 0f)
            {
                // training: the tap is shown, then he lets go and they carry on from the position
                float since = hs.timer - hs.tapAt;
                att.holdTap = def.holdTap = since;
                if (since >= ReleaseAfter) TrainingRelease(hs, att, def);
                return;
            }
            foreach (var gg in hs.gauge)
            {
                if (gg.style != SubStyle.Needle) continue; // Build 018: the other battles keep their own clocks (StyleInput)
                gg.since += Dt; gg.lockout = Mathf.Max(0f, gg.lockout - Dt);
                gg.needle += gg.dir * gg.speed * Dt;
                if (gg.needle > 1f) { gg.needle = 2f - gg.needle; gg.dir = -1f; }
                if (gg.needle < 0f) { gg.needle = -gg.needle; gg.dir = 1f; }
            }
            var ga = hs.gauge[att.index]; var gd = hs.gauge[def.index];
            ga.fill = Mathf.Min(100f, ga.fill + 2.5f * Pressure(hs) * Dt);
            att.stamina = Mathf.Max(0f, att.stamina - 2.2f * Dt);
            def.stamina = Mathf.Max(0f, def.stamina - 3f * Dt);
            att.holdDepth = def.holdDepth = ga.fill / 100f;
            att.holdPeel = def.holdPeel = gd.fill / 100f;
            att.roundControl += Dt; att.stats.controlTime += Dt;
            if (ga.fill >= 100f) { Tap(hs, att, def); return; }
            if (gd.fill >= 100f) { Escape(hs, att, def, false); return; }
            if (hs.timer >= hs.limit) Escape(hs, att, def, true);
        }

        /// <summary>Where the two are while a hold is on (their hips): locked where it went on, the attacker where the hold puts them.</summary>
        void PlaceHold(SubmissionState hs, FighterState att, FighterState def)
        {
            float k = 1f - Mathf.Exp(-8f * Dt);
            Vector3 aAt, dAt; float aYaw, dYaw;
            if (hs.standing)
            {
                // the head is under his arm: he stands tall, the other one is bent over with the feet back
                aAt = hs.mid - hs.axis * (.22f * att.Scale);
                dAt = hs.mid + hs.axis * (.58f * def.Scale); // bent over at the waist: the head is at his chest, the hips well back
                aYaw = Mathf.Atan2(hs.axis.x, hs.axis.z); dYaw = aYaw + Mathf.PI;
            }
            else
            {
                var g = hs.g ?? ground;
                if (g == null) return;
                Vector3 axis = g.axis, right = CombatGeometry.RightOf(axis);
                var top = f[g.top]; var bot = f[1 - g.top];
                Vector3 hips = g.mid + axis * .30f; // the bottom fighter's hips, as on the mat
                float yawUp = Mathf.Atan2(axis.x, axis.z);
                Vector3 topAt = hips - axis * .22f, botAt = hips; float topYaw = yawUp, botYaw = yawUp + Mathf.PI;
                switch (hs.hold)
                {
                    case SubHold.Armbar:
                    {
                        // he swings off the mount to the side of the arm and sits back beside the shoulder, his legs over the chest
                        Vector3 arm = -right * def.holdSide; // the defender lies face up: his right is the cage's left of the axis
                        topAt = hips + axis * (.40f * bot.Scale) + arm * (.34f * bot.Scale);
                        topYaw = Mathf.Atan2(-arm.x, -arm.z);
                        break;
                    }
                    case SubHold.RearNaked:
                        topAt = hips - axis * (.50f * bot.Scale); botYaw = yawUp; // both on their knees facing the way the head lay, the choker behind
                        break;
                    case SubHold.Triangle:
                        topAt = hips - axis * (.30f * top.Scale); // his head is pulled down between the legs
                        break;
                    case SubHold.Kimura:
                        botAt = hips + right * (.10f * def.holdSide * bot.Scale); // he sits up to the side of the arm
                        break;
                    case SubHold.ArmTriangle:
                    case SubHold.Americana:
                    {
                        // Build 012: across the chest from the side (the arm-triangle with the hips dropped out wide, the head down by his)
                        Vector3 beside = right * g.side, faces = -beside;
                        topAt = hips + axis * ((hs.hold == SubHold.ArmTriangle ? .30f : .20f) * bot.Scale) + beside * ((hs.hold == SubHold.ArmTriangle ? .52f : .46f) * bot.Scale);
                        topYaw = Mathf.Atan2(faces.x, faces.z);
                        break;
                    }
                }
                bool attTop = g.top == att.index;
                aAt = attTop ? topAt : botAt; dAt = attTop ? botAt : topAt;
                aYaw = attTop ? topYaw : botYaw; dYaw = attTop ? botYaw : topYaw;
            }
            att.pos = Vector3.Lerp(att.pos, aAt, k); def.pos = Vector3.Lerp(def.pos, dAt, k);
            att.vel = def.vel = Vector3.zero;
            att.yaw = Mathf.LerpAngle(att.yaw * Mathf.Rad2Deg, aYaw * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
            def.yaw = Mathf.LerpAngle(def.yaw * Mathf.Rad2Deg, dYaw * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
        }

        void Tap(SubmissionState hs, FighterState att, FighterState def)
        {
            hs.tapAt = hs.timer;
            att.holdDepth = def.holdDepth = 1f;
            att.holdTap = def.holdTap = 0f;
            hitstopTicks = Mathf.Max(hitstopTicks, 6);
            att.stats.subs++; // Build 009: in training too (the career's jiu-jitsu roll grades the taps and always counted none)
            if (lessonMove != null && LessonHold(lessonMove) == hs.Named) att.stats.lessonLanded++; // Build 013
            if (Training)
            {
                Emit(FightEventType.SubTap, att.index, def.index, text: "TAPPED! " + HoldName(hs.Named));
                return;
            }
            Emit(FightEventType.SubTap, att.index, def.index, text: "TAP! " + HoldName(hs.Named) + "!");
            Finish(att.index, FightMethod.Submission, "SUBMISSION · " + HoldName(hs.Named));
        }

        static void ClearHold(FighterState s)
        {
            s.hold = SubHold.None; s.holdBy = -1; s.holdDepth = s.holdPeel = 0f; s.holdTap = -1f;
        }

        /// <summary>The defender got out (or lasted the five seconds). The attacker pays for it in stamina, can't go for another hold for a
        /// while, and usually loses the position: out of the choke and the armbar both get up, out of the triangle and the kimura the top
        /// fighter passes straight to the mount, out of the guillotine they come apart.</summary>
        void Escape(SubmissionState hs, FighterState att, FighterState def, bool survived)
        {
            hold = null;
            ClearHold(att); ClearHold(def);
            att.subCooldown = SubCooldown;
            att.stamina = Mathf.Max(0f, att.stamina - 15f);
            Emit(FightEventType.SubEscape, def.index, att.index, text: (survived ? "SURVIVED THE " : "ESCAPED THE ") + HoldName(hs.Named));
            SchoolEscaped(hs); // Build 018
            switch (hs.hold)
            {
                case SubHold.Guillotine:
                    SetMode(att, FighterMode.Blockstun, .30f); SetMode(def, FighterMode.Blockstun, .45f);
                    att.role = def.role = GrappleRole.None;
                    att.vel = -hs.axis * 2.2f; def.vel = hs.axis * 2.6f; // he rips his head out and both stumble back
                    break;
                case SubHold.Triangle:
                case SubHold.Kimura:
                {
                    SetMode(att, FighterMode.Ground); SetMode(def, FighterMode.Ground);
                    var g = ground;
                    g.escape = 0f; Shift(GroundPosition.Mount);
                    Emit(FightEventType.GroundPass, def.index, att.index, text: "PASSES TO MOUNT!");
                    break;
                }
                case SubHold.ArmTriangle:
                case SubHold.Americana:
                {
                    // Build 012: he frees the arm and gets a leg back round the other one's: half guard
                    SetMode(att, FighterMode.Ground); SetMode(def, FighterMode.Ground);
                    ground.escape = 0f; Shift(GroundPosition.HalfGuard);
                    Emit(FightEventType.Recover, def.index, att.index, text: "BACK TO HALF GUARD");
                    break;
                }
                default:
                    // EndGround reads how they lay from the mat mode
                    att.mode = def.mode = FighterMode.Ground;
                    EndGround(null);
                    att.offMat = HoldLies(hs.hold, true); def.offMat = HoldLies(hs.hold, false);
                    break;
            }
        }

        /// <summary>Training: after the tap he lets go and they go on from the position the hold came from.</summary>
        void TrainingRelease(SubmissionState hs, FighterState att, FighterState def)
        {
            hold = null;
            ClearHold(att); ClearHold(def);
            att.subCooldown = 2f;
            LessonTapped(hs);
            SchoolTapped(hs); // Build 018
            if (hs.standing)
            {
                SetMode(att, FighterMode.Blockstun, .25f); SetMode(def, FighterMode.Blockstun, .45f);
                att.role = def.role = GrappleRole.None;
                att.vel = -hs.axis * 2.0f; def.vel = hs.axis * 2.2f;
                return;
            }
            SetMode(att, FighterMode.Ground); SetMode(def, FighterMode.Ground);
            var g = ground;
            if (g != null) { g.lastStrike = g.timer; g.escape = 0f; }
        }

        /// <summary>The bell in the middle of a hold: he lets go, whoever lies on the mat gets up.</summary>
        void LetGo(FighterState s, GroundState g)
        {
            var lie = HoldLies(s.hold, s.HoldAttacker);
            ClearHold(s);
            if (lie == GrappleRole.None) SetMode(s, FighterMode.Neutral);
            else
            {
                SetMode(s, FighterMode.GetUp, lie == GrappleRole.Top ? .8f : 1.5f);
                s.offMat = lie;
                if (g != null && lie == GrappleRole.Top) StepClear(s, g);
                else s.modeTime = -.5f; // the other one has to get off first
            }
            s.role = GrappleRole.None;
        }

        /// <summary>After the tap: the hold stays on for a moment (the referee is on his way), then the attacker lets go and gets up, and the
        /// one who tapped lies there a little longer.</summary>
        void AfterTap()
        {
            var hs = hold;
            if (hs == null || hs.tapAt < 0f) return;
            hs.timer += Dt;
            float since = hs.timer - hs.tapAt;
            var att = f[hs.attacker]; var def = f[1 - hs.attacker];
            if (att.mode == FighterMode.Submission) att.holdTap = since;
            if (def.mode == FighterMode.Submission) def.holdTap = since;
            if (since < ReleaseAfter) { PlaceHold(hs, att, def); return; }
            var g = hs.g ?? ground;
            var la = HoldLies(hs.hold, true); var ld = HoldLies(hs.hold, false);
            ClearHold(att); ClearHold(def);
            if (la == GrappleRole.None) SetMode(att, FighterMode.Neutral);
            else
            {
                SetMode(att, FighterMode.GetUp, la == GrappleRole.Top ? .8f : 1.1f);
                att.offMat = la;
                if (g != null) StepClear(att, g);
            }
            if (ld == GrappleRole.None) SetMode(def, FighterMode.Neutral);
            else
            {
                SetMode(def, FighterMode.GetUp, 1.6f);
                def.offMat = ld;
                def.modeTime = -1.2f; // he lies there a moment, catching his breath
            }
            att.role = def.role = GrappleRole.None;
            hold = null; ground = null;
        }

        /// <summary>The mounted fighter turned away: the top fighter slides to his back, hooks in.</summary>
        void TakeBack(FighterState s, FighterState o)
        {
            var g = ground;
            g.position = GroundPosition.Back; g.turnAway = -1f; g.escape = 0f; g.backTime = g.timer; g.lastStrike = g.timer;
            s.grappleCooldown = 1f;
            s.stamina = Mathf.Max(0f, s.stamina - 5f);
            s.stats.backTakes++; s.roundControl += 2f;
            Emit(FightEventType.BackTake, s.index, o.index, text: "TAKES THE BACK!");
        }

        // ------------------------------------------------------------------ tests
        /// <summary>Tests/captures: put the pair straight into a hold (on the mat in the position it comes from, or on the feet).</summary>
        /// <summary>Build 016, FIRST NIGHT: the sparring partner lets go of a hold (as if it was escaped); the tutorial never finishes the player.</summary>
        public void LetGo(int attacker)
        {
            if (hold == null || hold.attacker != attacker) return;
            Escape(hold, f[attacker], f[1 - attacker], true);
        }

        /// <summary>Who is on top on the mat (-1: nobody is down there).</summary>
        public int TopNow => ground != null ? ground.top : -1;

        public void DebugStartHold(int attacker, SubHold h)
        {
            var a = f[attacker]; var d = f[1 - attacker];
            phase = FightPhase.Fighting; hold = null; clinch = null; ground = null;
            a.subCooldown = d.subCooldown = 0f;
            if (h == SubHold.Guillotine)
            {
                foreach (var s in f) { SetMode(s, FighterMode.Neutral); s.role = GrappleRole.None; }
                StartHold(a, d, h, true);
                return;
            }
            bool attTop = h == SubHold.Armbar || h == SubHold.RearNaked || h == SubHold.ArmTriangle || h == SubHold.Americana;
            var top = attTop ? a : d; var bot = attTop ? d : a;
            PlaceOnMat(top, bot, h == SubHold.Armbar ? GroundPosition.Mount : h == SubHold.RearNaked ? GroundPosition.Back
                       : h == SubHold.ArmTriangle || h == SubHold.Americana ? GroundPosition.SideControl : GroundPosition.Guard);
            StartHold(a, d, h, true);
        }

        /// <summary>The pair straight onto the mat in this position, no takedown to watch (tests; Build 018: Ground School's set-ups).</summary>
        void PlaceOnMat(FighterState top, FighterState bot, GroundPosition p)
        {
            ground = null; clinch = null;
            StartTakedown(top, bot, false, 0f, false, null);
            var g = ground;
            g.driven = false;
            g.position = p; g.was = p; g.posTime = -1f; g.turnAway = -1f; g.escape = 0f;
            if (p == GroundPosition.Back) g.backTime = g.timer;
            if (g.position == GroundPosition.SideControl) g.side = RoomySide(g);
            SetMode(top, FighterMode.Ground); SetMode(bot, FighterMode.Ground);
            top.role = GrappleRole.Top; bot.role = GrappleRole.Bottom;
            bot.pos = g.mid + g.axis * .30f;
            top.pos = TopSpot(g, bot.pos, g.position);
            if (g.position == GroundPosition.SideControl) { var faces = TopFacing(g, g.position); top.yaw = Mathf.Atan2(faces.x, faces.z); bot.yaw = Mathf.Atan2(-g.axis.x, -g.axis.z); }
        }

        /// <summary>Tests (the robot): the hold of the position the pair is in now, where they are, as SUB would start it.</summary>
        public void DebugHoldHere(int attacker, SubHold h) { if (hold == null) StartHold(f[attacker], f[1 - attacker], h, true); }

        /// <summary>Tests: the pair on the mat goes straight to this position (the top fighter stays on top).</summary>
        public void DebugPosition(GroundPosition p)
        {
            if (ground == null) return;
            ground.position = p; ground.driven = false; ground.escape = 0f; ground.turnAway = -1f; ground.lastStrike = ground.timer;
            if (p == GroundPosition.Back) ground.backTime = ground.timer;
            ground.was = p; ground.posTime = -1f; // Build 012: straight there, no change to draw
            if (p == GroundPosition.HalfGuard || p == GroundPosition.SideControl) ground.side = RoomySide(ground);
        }

        /// <summary>Tests: the next hold lasts this long before the defender has survived it.</summary>
        public void DebugHoldLimit(float seconds) { if (hold != null) hold.limit = seconds; }
        /// <summary>Tests: a mounted fighter turns away now.</summary>
        public void DebugTurnAway() { if (ground != null && ground.position == GroundPosition.Mount) { ground.turnAway = ground.timer; Emit(FightEventType.TurnAway, 1 - ground.top, ground.top, text: "TURNS AWAY!"); } }
        public float NeckWindow(int i) => neckWindow[i];
    }
}
