using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 012, the ground game. Two positions between the guard and the mount: half guard (the top fighter's leg caught between the other
    /// one's legs) and side control (across the chest at a right angle). PASS goes one step at a time: guard, half guard, side control, mount.
    /// From underneath every escape is one step back: out from under the mount to half guard, from under side control back to the guard (the
    /// shrimp), from half guard to the full guard, and out of the guard back to the feet: up the fence if his back is against it (the wall-walk,
    /// which ends in a clinch against the cage), a technical stand-up in the open. While he gets up the one on top can drag him back down.
    /// Standing up out of the guard leaves the other one on his back with the feet up: he up-kicks anyone who walks or dives in, or stands up.
    /// Strikes by position: half guard hits a little harder than the closed guard, side control harder still, and LOW KICK there is a knee to
    /// the body. Technique only, from how these positions work in real fights; nothing copied.
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>Seconds to walk up the fence; seconds in which the one getting up in the open can be dragged back down; seconds on the back
        /// before the referee has him get up; how far a standing fighter dives in from; how far an up-kick reaches (hips to hips, scale 1);
        /// how fast he scoots to the fence on his back (m/s).</summary>
        public const float WallWalkSeconds = 1.5f, DragWindow = .5f, OnBackSeconds = 3.2f, DiveRange = 2.1f, UpKickReach = 1.22f, ScootSpeed = .10f;
        /// <summary>The fence as the bodies meet it (the mat edge, Arena.FenceApothem), and how far from it a back counts as against it.</summary>
        public const float FenceLine = 4.45f, WallWalkFrom = 1.12f;

        /// <summary>Build 012: who may drag the other one back down (-1 nobody) and for how much longer.</summary>
        int dragBy = -1;
        float dragLeft;

        /// <summary>How hard the top fighter's strikes land from each position (the closed guard holds the posture down).</summary>
        static float TopPower(GroundPosition p) => p switch
        {
            GroundPosition.Mount => 1.25f, GroundPosition.Back => 1.05f, GroundPosition.SideControl => 1.12f, GroundPosition.HalfGuard => .9f, _ => .75f
        };

        /// <summary>How quickly escape effort adds up underneath each position.</summary>
        static float EscapeRate(GroundPosition p) => p switch
        {
            GroundPosition.Mount => .5f, GroundPosition.Back => .55f, GroundPosition.SideControl => .62f, GroundPosition.HalfGuard => .85f, _ => 1f
        };

        public static string PositionName(GroundPosition p, bool top) => p switch
        {
            GroundPosition.Mount => top ? "FULL MOUNT" : "MOUNTED",
            GroundPosition.Back => top ? "BACK CONTROL" : "BACK TAKEN",
            GroundPosition.HalfGuard => top ? "HALF GUARD" : "HALF GUARD",
            GroundPosition.SideControl => top ? "SIDE CONTROL" : "UNDER SIDE CONTROL",
            GroundPosition.WallWalk => top ? "AGAINST THE FENCE" : "WALKING UP",
            _ => top ? "TOP · GUARD" : "ON BACK"
        };

        /// <summary>The pair goes to another position: the poses go from the old one into it, and the referee lets a fresh position work.</summary>
        void Shift(GroundPosition p)
        {
            var g = ground;
            g.was = g.position; g.position = p; g.posTime = g.timer; g.lastStrike = g.timer; g.turnAway = -1f;
            if (p == GroundPosition.Mount) g.passTime = g.timer;
        }

        /// <summary>The side of the one underneath with more room (toward the middle of the cage).</summary>
        static int RoomySide(GroundState g) => Vector3.Dot(CombatGeometry.RightOf(g.axis), -g.mid) >= 0f ? 1 : -1;

        /// <summary>PASS: one step on, guard to half guard to side control to the mount.</summary>
        void Pass(FighterState s, FighterState o)
        {
            var g = ground;
            s.grappleCooldown = 1.3f;
            s.stamina = Mathf.Max(0, s.stamina - 7);
            float ratio = s.style.ground / Mathf.Max(.4f, o.style.ground);
            float odds = g.position == GroundPosition.Guard ? .45f : g.position == GroundPosition.HalfGuard ? .38f : .40f;
            float chance = odds * ratio + (o.daze > 50 ? .25f : 0f) + (o.stamina < 20 ? .12f : 0f);
            if (!Teaching && Rand >= chance) { Emit(FightEventType.Callout, o.index, text: "PASS BLOCKED"); return; }
            g.escape = Mathf.Min(g.escape, 0f);
            switch (g.position)
            {
                case GroundPosition.Guard:
                    g.side = RoomySide(g);
                    Shift(GroundPosition.HalfGuard);
                    Emit(FightEventType.GroundPass, s.index, o.index, text: "HALF GUARD");
                    break;
                case GroundPosition.HalfGuard:
                    Shift(GroundPosition.SideControl);
                    Emit(FightEventType.GroundPass, s.index, o.index, text: "SIDE CONTROL!");
                    break;
                default:
                    Shift(GroundPosition.Mount);
                    Emit(FightEventType.GroundPass, s.index, o.index, text: "FULL MOUNT!");
                    break;
            }
        }

        /// <summary>The escape bar is full: one step back toward the guard, and out of the guard back to the feet.</summary>
        void BottomEscapes(FighterState s, FighterState o)
        {
            var g = ground;
            switch (g.position)
            {
                case GroundPosition.Mount:
                    g.escape = 0f; Shift(GroundPosition.HalfGuard);
                    Emit(FightEventType.Recover, s.index, o.index, text: "ESCAPES TO HALF GUARD");
                    break;
                case GroundPosition.SideControl:
                    g.escape = 0f; Shift(GroundPosition.Guard);
                    Emit(FightEventType.Recover, s.index, o.index, text: "SHRIMPS BACK TO GUARD");
                    break;
                case GroundPosition.HalfGuard:
                    g.escape = 0f; Shift(GroundPosition.Guard);
                    Emit(FightEventType.Recover, s.index, o.index, text: "BACK TO FULL GUARD");
                    break;
                case GroundPosition.Back:
                    EndGround("ESCAPED THE BACK");
                    break;
                default:
                    if (FenceBehind(g, s, out Vector3 n)) StartWallWalk(s, o, n);
                    else StandUpAndOut(s, o, "TECHNICAL STAND-UP");
                    break;
            }
        }

        // ------------------------------------------------------------------ getting up

        /// <summary>His back is against the fence: the face he lies with his head toward, close enough to sit up against it.</summary>
        public static bool FenceBehind(GroundState g, FighterState bot, out Vector3 normal)
        {
            normal = Vector3.zero;
            float best = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var n = WallNormal(i);
                float facing = Vector3.Dot(g.axis, n);
                if (facing < .55f) continue;
                float far = (FenceLine - Vector3.Dot(CombatGeometry.Flat(bot.pos), n)) / facing; // along the body to the fence
                if (far < best) { best = far; normal = n; }
            }
            return best < WallWalkFrom;
        }

        /// <summary>In the open: he posts a hand, lifts the hips, swings the leg through and stands up out of reach. For a moment the one on top,
        /// still on his knees, can grab a leg and drag him back down.</summary>
        void StandUpAndOut(FighterState bot, FighterState top, string text)
        {
            var g = ground;
            ground = null;
            SetMode(top, FighterMode.GetUp, .75f);
            SetMode(bot, FighterMode.GetUp, 1.0f);
            top.role = GrappleRole.None; bot.role = GrappleRole.None; // after SetMode, which notes how they lay
            bot.vel = g.axis * 1.2f; top.vel = -g.axis * .25f; // he makes the space, the other one is left on his knees
            dragBy = top.index; dragLeft = DragWindow;
            Emit(FightEventType.StandUp, bot.index, top.index, text: text);
        }

        /// <summary>The one on top may drag the other one back down: both still getting up, close, in the moment after the stand-up.</summary>
        public bool CanDrag(FighterState s) => dragLeft > 0f && dragBy == s.index && s.grappleCooldown <= 0f && Other(s).mode == FighterMode.GetUp && Distance < 1.9f && phase == FightPhase.Fighting;

        /// <summary>GRAB as he gets up: a leg, and back into the guard (or he pulls free).</summary>
        void DragDown(FighterState s, FighterState o)
        {
            dragLeft = 0f;
            s.grappleCooldown = 1.2f;
            s.stamina = Mathf.Max(0, s.stamina - 6);
            float chance = .50f * s.style.ground / Mathf.Max(.4f, o.style.ground) + (o.stamina < 25 ? .15f : 0f);
            if (Teaching || Rand < chance)
            {
                StartTakedown(s, o, false, 0f, true, "DRAGGED BACK DOWN!", lying: true);
                s.stats.takedowns++; s.roundTakedowns++;
                return;
            }
            Emit(FightEventType.Callout, o.index, text: "PULLS FREE");
        }

        /// <summary>Up the fence: he sits up with his back on it, walks his feet in and slides up it. The one on top holds on and ends up pressing
        /// him into the cage. Pinned there he gets no other way up.</summary>
        void StartWallWalk(FighterState bot, FighterState top, Vector3 n)
        {
            var g = ground;
            g.escape = 0f; g.fence = n;
            Shift(GroundPosition.WallWalk);
            Emit(FightEventType.Recover, bot.index, top.index, text: "WALL-WALKS UP THE FENCE");
        }

        /// <summary>GRAB while he walks up the fence: drag him off it and back into the guard (it gets harder the higher he gets).</summary>
        void DragOffFence(FighterState s, FighterState o)
        {
            var g = ground;
            s.grappleCooldown = 1.2f;
            s.stamina = Mathf.Max(0, s.stamina - 6);
            float up = Mathf.Clamp01((g.timer - g.posTime) / WallWalkSeconds);
            float chance = (.55f - .45f * up) * s.style.ground / Mathf.Max(.4f, o.style.ground) + (o.stamina < 25 ? .12f : 0f);
            if (Teaching || Rand < chance)
            {
                g.was = GroundPosition.WallWalk; g.position = GroundPosition.Guard; g.posTime = g.timer; g.lastStrike = g.timer; g.escape = 25f;
                s.upright = o.upright = 0f;
                Emit(FightEventType.TakedownLanded, s.index, o.index, text: "DRAGGED BACK DOWN!");
                s.stats.takedowns++; s.roundTakedowns++;
                return;
            }
            Emit(FightEventType.Callout, o.index, text: "STAYS UP");
        }

        /// <summary>Where the two are on the way up the fence (k 0..1): he slides his hips back to it and up it, the other one comes up with him.</summary>
        static void WallSpots(GroundState g, FighterState top, FighterState bot, float k, out Vector3 botAt, out Vector3 topAt)
        {
            Vector3 n = g.fence, lying = g.mid + g.axis * .30f;
            float sit = CombatGeometry.Smooth(k / .35f), rise = CombatGeometry.Smooth((k - .30f) / .70f);
            Vector3 onFence = lying + n * (CageApothem + .12f - Vector3.Dot(lying, n)); // sat up, the seat close to the fence
            Vector3 stood = lying + n * (CageApothem - .02f - Vector3.Dot(lying, n));  // on his feet, pressed to it
            botAt = Vector3.Lerp(Vector3.Lerp(lying, onFence, sit), stood, rise);
            // kneeling in the legs, then up on his feet in front of him, chest to chest (as in the clinch)
            topAt = botAt - n * Mathf.Lerp(.56f * bot.Scale, .58f, rise);
        }

        /// <summary>One tick of the wall-walk: the bodies move up the fence; at the top it is a clinch against the cage, the one who was on top in control.</summary>
        void WallWalkStep(GroundState g, FighterState top, FighterState bot)
        {
            float k = Mathf.Clamp01((g.timer - g.posTime) / WallWalkSeconds);
            top.upright = bot.upright = CombatGeometry.Smooth((k - .30f) / .70f);
            WallSpots(g, top, bot, k, out Vector3 botAt, out Vector3 topAt);
            float follow = 1f - Mathf.Exp(-14f * Dt);
            bot.pos = Vector3.Lerp(bot.pos, botAt, follow); top.pos = Vector3.Lerp(top.pos, topAt, follow);
            top.vel = bot.vel = Vector3.zero;
            float yawIn = Mathf.Atan2(g.fence.x, g.fence.z);
            top.yaw = Mathf.LerpAngle(top.yaw * Mathf.Rad2Deg, yawIn * Mathf.Rad2Deg, follow) * Mathf.Deg2Rad;
            bot.yaw = Mathf.LerpAngle(bot.yaw * Mathf.Rad2Deg, yawIn * Mathf.Rad2Deg + 180f, follow) * Mathf.Deg2Rad;
            if (k < 1f) return;
            ground = null;
            top.role = bot.role = GrappleRole.None; top.upright = bot.upright = 0f;
            StartClinch(top, bot);
            clinch.pressCage = 1f;
            Emit(FightEventType.Recover, bot.index, top.index, text: "BACK ON HIS FEET");
        }

        // ------------------------------------------------------------------ on the back, the other one standing

        /// <summary>He stands up out of the guard (or off the mount or side control): he steps back out of the legs, the other one stays down with
        /// the feet up toward him.</summary>
        void StandOver(FighterState top, FighterState bot)
        {
            var g = ground;
            ground = null;
            SetMode(top, FighterMode.GetUp, .6f);
            SetMode(bot, FighterMode.OnBack, OnBackSeconds);
            top.role = GrappleRole.None; bot.role = GrappleRole.None;
            top.vel = -g.axis * 1.4f; bot.vel = Vector3.zero;
            Emit(FightEventType.StandUp, top.index, bot.index, text: "STANDS UP");
        }

        /// <summary>On the back with the feet up: KICK up-kicks, SLIP or GRAB stands up, and after a few seconds the referee has him stand. He turns
        /// on his back to keep the feet to the other one.</summary>
        void OnBackInput(FighterState s, in FighterCommand c, FighterState o)
        {
            s.vel = Vector3.zero;
            FaceOpponent(s, 220f);
            if (s.move != null)
            {
                float prev = s.moveTime;
                s.moveTime += Dt;
                if (!s.hitConsumed && prev < s.Startup && s.moveTime >= s.Startup) UpKick(s, o);
                if (s.moveTime >= s.TotalTime) { s.move = null; s.tipValid = false; }
                return;
            }
            if (phase != FightPhase.Fighting) return;
            if ((c.kick || c.lowKick) && StartUpKick(s, o)) return;
            bool timeUp = s.modeTime >= s.modeDuration;
            if (c.slip || c.grapple || timeUp) StandFromBack(s, o, timeUp ? "REFEREE: UP!" : "STANDS UP");
        }

        void StandFromBack(FighterState s, FighterState o, string text)
        {
            SetMode(s, FighterMode.GetUp, 1.0f);
            s.offMat = GrappleRole.Bottom; // off the back (the clip)
            s.vel = -CombatGeometry.Flat(o.pos - s.pos).normalized * .5f;
            Emit(FightEventType.StandUp, s.index, o.index, text: text);
        }

        bool StartUpKick(FighterState s, FighterState o)
        {
            var m = data.Move("up_kick");
            if (m == null || s.stamina < m.stamina * .5f || !Knows(s, "up_kick")) return false; // Build 013: a career fighter learns it first
            s.stamina = Mathf.Max(0, s.stamina - m.stamina);
            s.move = m; s.moveTime = 0; s.moveScale = 1f / SpeedMult(s, true); s.hitConsumed = false; s.moveContact = false; s.moveInstance++;
            s.aimDir = CombatGeometry.Flat(o.pos - s.pos).normalized; s.aimHeight = .6f;
            s.strikeHand = -(int)s.LeadSide; // the rear leg
            s.strikeBody = false;
            s.stats.thrown++;
            if (lessonMove == m.id) s.stats.lessonThrown++; // Build 013
            return true;
        }

        /// <summary>The up-kick lands as the windup ends, if he is close enough: in the face of one who dives or leans in (with the odds of a flash
        /// knockout: he runs onto it), in the belly of one standing over him. Further off it kicks air.</summary>
        void UpKick(FighterState s, FighterState o)
        {
            var m = s.move;
            s.hitConsumed = true;
            // a man diving in has his head out in front of his feet: the kick meets it sooner (his feet are where his position is)
            float d = Distance, reach = UpKickReach * Mathf.Lerp(1f, s.Scale, .5f) + (o.mode == FighterMode.Shoot ? .30f : 0f);
            if (d > reach || !StandingHittable(o) || phase != FightPhase.Fighting) { Emit(FightEventType.Whiff, s.index, o.index, m); return; }
            s.moveContact = true;
            bool diving = o.mode == FighterMode.Shoot;
            bool head = diving || o.mode == FighterMode.Attack && d < reach * .85f || o.mode == FighterMode.ClinchEntry;
            bool covering = !diving && LastBlockHeld(o);
            var level = head ? StrikeLevel.Head : StrikeLevel.Body;
            float dmg = m.damage * PowerMult(s, m) * KoBoost * (head ? 1f : .55f);
            if (head) dmg /= Chin(o);
            if (covering) dmg *= head ? .45f : .7f;
            o.hp = Mathf.Max(Training ? 1 : 0, o.hp - dmg * data.rules.damageScale);
            Vector3 away = CombatGeometry.Flat(o.pos - s.pos).normalized;
            o.hitReactYaw = Mathf.Atan2(-away.x, -away.z);
            o.lastHitTime = time; o.lastHitLevel = level; o.lastHitBlocked = covering;
            if (!covering) { s.stats.landed++; s.roundSigLanded++; if (head) s.stats.headLanded++; else s.stats.bodyLanded++; if (lessonMove == m.id) s.stats.lessonLanded++; } else o.stats.blocked++;
            s.stats.damage += dmg; s.roundDamageDealt += dmg;
            if (head && !covering)
            {
                o.daze += m.daze / Chin(o) * KoBoost;
                MarkFace(s, o, m, dmg, 0f, false, s.strikeHand);
            }
            if (level == StrikeLevel.Body) { o.bodyDamage += dmg; o.stamina = Mathf.Max(0, o.stamina - dmg); o.maxStamina = Mathf.Max(55f, 100f - o.bodyDamage * .35f); }
            hitstopTicks = Mathf.Max(hitstopTicks, covering ? 3 : head ? 7 : 4);
            Vector3 point = head ? CombatGeometry.HeadCenter(o) : o.pos + Vector3.up * (.95f * o.Scale);
            Emit(covering ? FightEventType.Blocked : FightEventType.Hit, s.index, o.index, m, dmg, point, text: covering ? null : diving ? "UP-KICK AS HE DIVES IN!" : "UP-KICK!");
            if (o.hp <= 0) { KnockOut(s, o, FightMethod.KO); return; }
            // he ran onto it: the odds of a flash knockout (and the same again of a flash knockdown)
            if (head && !covering && FlashRoll(s, o, m, 1f, diving, 0)) return;
            if (head && !covering && o.daze >= 100f) { Knockdown(s, o, "KNOCKDOWN!"); return; }
            SetMode(o, FighterMode.Hitstun, head ? .45f : .30f);
            o.vel = away * (head ? 2.0f : 1.5f);
        }

        /// <summary>GRAB at one on his back with the feet up: he dives in past the legs (the up-kick can meet him on the way).</summary>
        bool Dive(FighterState s, FighterState o)
        {
            if (s.stamina < 8) return false;
            s.stamina = Mathf.Max(0, s.stamina - 6);
            SetMode(s, FighterMode.Shoot, .48f);
            s.aimDir = CombatGeometry.Flat(o.pos - s.pos).normalized;
            return true;
        }

        // ------------------------------------------------------------------ where they are on the mat

        /// <summary>Build 012: where the top fighter kneels for each position, from the bottom fighter's hips (the head lies along +axis).</summary>
        static Vector3 TopSpot(GroundState g, Vector3 botAt, GroundPosition p)
        {
            Vector3 side = CombatGeometry.RightOf(g.axis) * g.side;
            switch (p)
            {
                case GroundPosition.Mount: return botAt + g.axis * .10f;
                case GroundPosition.Back: return botAt + g.axis * .14f;
                case GroundPosition.HalfGuard: return botAt - g.axis * .12f + side * .10f;
                case GroundPosition.SideControl: return botAt + g.axis * .20f + side * .46f;
                default: return botAt - g.axis * .22f;
            }
        }

        /// <summary>The way the top fighter faces: along the body, or across it in side control.</summary>
        static Vector3 TopFacing(GroundState g, GroundPosition p) => p == GroundPosition.SideControl ? -CombatGeometry.RightOf(g.axis) * g.side : g.axis;

        // ------------------------------------------------------------------ tests
        /// <summary>Tests: the pair on the mat changes to this position as a pass or an escape would (the poses go from one into the other).</summary>
        public void DebugShift(GroundPosition p, int side = 0)
        {
            if (ground == null) return;
            if (side != 0) ground.side = side;
            else if (ground.position == GroundPosition.Guard && p != GroundPosition.Guard) ground.side = RoomySide(ground);
            ground.escape = 0f; ground.driven = false;
            Shift(p);
        }
        /// <summary>Build 016, FIRST NIGHT: the coach passes the guard for a player on top (there is no hold from inside the full guard).</summary>
        public void CoachPass(int top)
        {
            if (ground == null || ground.top != top || ground.position != GroundPosition.Guard || hold != null) return;
            ground.side = RoomySide(ground); ground.escape = 0f; ground.driven = false;
            Shift(GroundPosition.SideControl);
        }
        /// <summary>Tests: start the wall-walk now (the fence behind him, or the nearest face if none).</summary>
        public void DebugWallWalk()
        {
            if (ground == null) return;
            var bot = f[1 - ground.top];
            if (!FenceBehind(ground, bot, out Vector3 n)) n = WallNormal(0);
            StartWallWalk(bot, f[ground.top], n);
        }
        /// <summary>Tests: the escape bar of the one underneath is full now.</summary>
        public void DebugEscape() { if (ground != null) BottomEscapes(f[1 - ground.top], f[ground.top]); }
        /// <summary>Tests: the top fighter stands up out of the position now (the other one stays on his back).</summary>
        public void DebugStandOver() { if (ground != null) StandOver(f[ground.top], f[1 - ground.top]); }
        public float DragLeft => dragLeft;
        public int DragBy => dragBy;
    }
}
