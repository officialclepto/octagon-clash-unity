using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 006: procedural punches and pose inertialization.
    ///
    /// The Mixamo punch clips sank the body (the jab clip drops the shoulders about 30 cm, so the arm pointed up at the head), and
    /// the mirrored ones (rear uppercut, rear body hook) swapped the feet into the other stance mid-punch, so the fighter spun round.
    /// Punches now keep the stance clip on the legs and the tight guard on the upper body, and the strike is built from body
    /// mechanics: the hips and shoulders turn into the punch, weight moves onto the lead leg, the rear heel pivots, the fist travels
    /// a straight, hook or uppercut path onto the simulation's strike point and turns over at impact, and the other hand stays on
    /// the chin. Timing still comes from the sim's move clock (windup, impact, recovery), so hitstop and replays stay in sync.
    ///
    /// Inertialization: when the state changes (a combo cancels into the next punch, a hit interrupts a strike, a block starts),
    /// the difference between the last rendered pose and the new one is carried as a per-bone offset that decays over ~0.1 s,
    /// so nothing pops and no clip has to cross-fade from a pose it never reached.
    /// </summary>
    public sealed partial class AnimatedFighterRig
    {
        enum ArmPath { Straight, Hook, Uppercut }

        /// <summary>Authoring for one punch. Angles in degrees, lengths in metres for a 1.80 m fighter (scaled by height).</summary>
        sealed class PunchStyle
        {
            public string name;
            public ArmPath path;
            public float hipYaw, torsoYaw, loadYaw;   // + turns the punching shoulder forward; load turns it back first
            public Vector3 shift;                     // hips at impact: x toward the punching side, y up, z forward
            public float lean, bend;                  // torso pitch forward; roll that dips the punching shoulder
            public float loadDrop, loadBend;          // anticipation: hips drop, dip toward the punching side
            public float rearPivot, leadPivot;        // foot yaw at impact (heel out)
            public float heel;                        // rear heel lift
            public float protract, shrug;             // punching clavicle forward / up (shoulder covers the chin)
            public Vector3 pole;                      // elbow hint from the shoulder: x outward, y up, z forward
            public Vector3 palmGuard, palmHit;        // palm normal (x outward, y up, z forward)
            public float wide;                        // hook arc width / uppercut scoop depth
            public float ease = 1.5f;                 // windup exponent: higher = the fist accelerates later and harder
        }

        static readonly Vector3 PalmIn = new Vector3(-1, 0, 0), PalmDown = new Vector3(0, -1, 0);

        static readonly PunchStyle Jab = new PunchStyle
        {
            name = "jab", path = ArmPath.Straight, hipYaw = 5, torsoYaw = 13, shift = new Vector3(.01f, -.015f, .05f), lean = 5, bend = 2,
            protract = 14, shrug = 9, pole = new Vector3(.22f, -.55f, .05f), palmGuard = PalmIn, palmHit = PalmDown, ease = 1.45f
        };
        static readonly PunchStyle Cross = new PunchStyle
        {
            name = "cross", path = ArmPath.Straight, hipYaw = 26, torsoYaw = 24, loadYaw = 5, shift = new Vector3(-.05f, -.025f, .08f), lean = 7, bend = -4,
            loadDrop = .012f, rearPivot = 42, heel = .05f, protract = 16, shrug = 10, pole = new Vector3(.22f, -.5f, .05f),
            palmGuard = PalmIn, palmHit = PalmDown, ease = 1.6f
        };
        static readonly PunchStyle BodyJab = new PunchStyle
        {
            name = "body jab", path = ArmPath.Straight, hipYaw = 6, torsoYaw = 12, shift = new Vector3(.02f, -.13f, .06f), lean = 11, bend = 4,
            loadDrop = .02f, protract = 12, shrug = 6, pole = new Vector3(.25f, -.5f, .0f), palmGuard = PalmIn, palmHit = PalmDown, ease = 1.45f
        };
        static readonly PunchStyle BodyCross = new PunchStyle
        {
            name = "body cross", path = ArmPath.Straight, hipYaw = 24, torsoYaw = 22, loadYaw = 4, shift = new Vector3(-.04f, -.13f, .08f), lean = 12, bend = -2,
            loadDrop = .03f, rearPivot = 38, heel = .045f, protract = 14, shrug = 6, pole = new Vector3(.25f, -.5f, .0f),
            palmGuard = PalmIn, palmHit = PalmDown, ease = 1.6f
        };
        static readonly PunchStyle LeadHook = new PunchStyle
        {
            name = "lead hook", path = ArmPath.Hook, hipYaw = 22, torsoYaw = 32, loadYaw = 12, shift = new Vector3(-.03f, -.03f, .02f), lean = 3, bend = -3,
            loadDrop = .02f, loadBend = 4, leadPivot = 42, protract = 6, shrug = 12, pole = new Vector3(.62f, .42f, -.1f),
            palmGuard = PalmIn, palmHit = PalmDown, wide = .30f, ease = 1.35f
        };
        static readonly PunchStyle RearHook = new PunchStyle
        {
            name = "rear hook", path = ArmPath.Hook, hipYaw = 26, torsoYaw = 30, loadYaw = 7, shift = new Vector3(-.05f, -.03f, .05f), lean = 4, bend = -3,
            loadDrop = .015f, rearPivot = 42, heel = .05f, protract = 8, shrug = 12, pole = new Vector3(.62f, .42f, -.1f),
            palmGuard = PalmIn, palmHit = PalmDown, wide = .32f, ease = 1.35f
        };
        static readonly PunchStyle LiverHook = new PunchStyle
        {
            name = "liver hook", path = ArmPath.Hook, hipYaw = 18, torsoYaw = 24, loadYaw = 9, shift = new Vector3(.03f, -.12f, .03f), lean = 9, bend = 12,
            loadDrop = .03f, loadBend = 6, leadPivot = 32, protract = 4, shrug = 0, pole = new Vector3(.55f, -.35f, -.06f),
            palmGuard = PalmIn, palmHit = new Vector3(-.45f, .9f, 0), wide = .26f, ease = 1.35f
        };
        static readonly PunchStyle RearBodyHook = new PunchStyle
        {
            name = "rear body hook", path = ArmPath.Hook, hipYaw = 24, torsoYaw = 24, loadYaw = 7, shift = new Vector3(-.03f, -.12f, .05f), lean = 9, bend = 10,
            loadDrop = .03f, loadBend = 5, rearPivot = 36, heel = .04f, protract = 6, shrug = 0, pole = new Vector3(.55f, -.35f, -.06f),
            palmGuard = PalmIn, palmHit = new Vector3(-.45f, .9f, 0), wide = .26f, ease = 1.35f
        };
        static readonly PunchStyle RearUppercut = new PunchStyle
        {
            name = "rear uppercut", path = ArmPath.Uppercut, hipYaw = 20, torsoYaw = 18, loadYaw = 10, shift = new Vector3(-.03f, .01f, .04f), lean = 0, bend = -8,
            loadDrop = .075f, loadBend = 12, rearPivot = 32, heel = .05f, protract = 8, shrug = 6, pole = new Vector3(.12f, -.6f, -.22f),
            palmGuard = PalmIn, palmHit = new Vector3(0, 0, -1), wide = .20f, ease = 1.3f
        };
        static readonly PunchStyle LeadUppercut = new PunchStyle
        {
            name = "lead uppercut", path = ArmPath.Uppercut, hipYaw = 14, torsoYaw = 16, loadYaw = 9, shift = new Vector3(-.02f, .01f, .03f), lean = 0, bend = -7,
            loadDrop = .07f, loadBend = 11, leadPivot = 28, protract = 6, shrug = 6, pole = new Vector3(.12f, -.6f, -.22f),
            palmGuard = PalmIn, palmHit = new Vector3(0, 0, -1), wide = .18f, ease = 1.3f
        };

        /// <summary>True for the standing punches the procedural layer animates (kicks, knees and clinch strikes keep their clips).</summary>
        public static bool IsProceduralPunch(MoveDef m) =>
            m != null && m.Context == MoveContext.Stand && !m.IsKick &&
            (m.Path == StrikePath.Straight || m.Path == StrikePath.Hook || m.Path == StrikePath.Uppercut);

        static PunchStyle StyleFor(MoveDef m)
        {
            bool lead = CombatGeometry.IsLead(m.Limb), body = m.Level == StrikeLevel.Body;
            switch (m.Path)
            {
                case StrikePath.Hook: return lead ? (body ? LiverHook : LeadHook) : (body ? RearBodyHook : RearHook);
                case StrikePath.Uppercut: return lead ? LeadUppercut : RearUppercut;
                default: return lead ? (body ? BodyJab : Jab) : (body ? BodyCross : Cross);
            }
        }

        // ---- bones the punch layer adds (clavicles, toes) and the hand frame measured in the bind (T) pose
        Transform clavL, clavR, toesL, toesR;
        Vector3 fingerLocalL, fingerLocalR, palmLocalL, palmLocalR;

        // ---- current strike (kept for a short fade when a hit or a cancel interrupts it)
        PunchStyle strikeStyle;
        int strikeInstance = int.MinValue;
        float strikeW, strikeT, strikeSu, strikeAe, strikeTot, strikeSide, strikeVar, strikeScale = 1, strikeLeadSide = -1;
        Vector3 strikeImpact, strikeF, rearAnchor;
        bool strikeLive;
        /// <summary>Weight of the procedural punch layer (tests).</summary>
        public float StrikeLayerWeight => strikeW;
        /// <summary>Name of the procedural punch style playing, or null (tests).</summary>
        public string StrikeStyleName => strikeW > 0 && strikeStyle != null ? strikeStyle.name : null;
        /// <summary>Where the current punch lands on the opponent's drawn body (tests).</summary>
        public Vector3 StrikeTarget => strikeImpact;

        void InitStrikes()
        {
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            clavL = B(HumanBodyBones.LeftShoulder); clavR = B(HumanBodyBones.RightShoulder);
            toesL = B(HumanBodyBones.LeftToes); toesR = B(HumanBodyBones.RightToes);
            // The converted models are bound in a T-pose with straight wrists and the palms down (Tools/glb_to_fbx.py rebinds the
            // Babylon A-pose, whose palms faced the thighs, by raising the arms about the forward axis).
            fingerLocalL = Quaternion.Inverse(handL.rotation) * (handL.position - lArmL.position).normalized;
            fingerLocalR = Quaternion.Inverse(handR.rotation) * (handR.position - lArmR.position).normalized;
            palmLocalL = Quaternion.Inverse(handL.rotation) * Vector3.down;
            palmLocalR = Quaternion.Inverse(handR.rotation) * Vector3.down;
        }

        /// <summary>The other fighter's rig (set by the director), so strikes land on the head and body you can see.</summary>
        public AnimatedFighterRig Opponent;

        /// <summary>Where the hurtbox the simulation calls <paramref name="level"/> is drawn on this fighter (visual) and where
        /// the simulation keeps it (sim). The sim's body is an upright 1.80 m frame scaled by height; the models stand in a crouched
        /// fight stance, so their heads sit lower than the sim's head sphere.</summary>
        public void VisualHurtbox(FighterState self, StrikeLevel level, out Vector3 visual, out Vector3 sim)
        {
            float sc = self.Scale;
            switch (level)
            {
                case StrikeLevel.Head:
                {
                    Quaternion face = head.rotation * Quaternion.Inverse(headRest);
                    visual = head.position + face * new Vector3(0, .005f * sc, .05f * sc); // the chin, where clean shots land
                    sim = CombatGeometry.HeadCenter(self);
                    break;
                }
                case StrikeLevel.Body:
                {
                    visual = Vector3.Lerp(hips.position, (uArmL.position + uArmR.position) * .5f, .52f);
                    CombatGeometry.ChestSegment(self, out var a, out var b);
                    sim = Vector3.Lerp(a, b, .55f);
                    break;
                }
                default:
                {
                    bool leftLead = self.LeadSide < 0;
                    visual = Vector3.Lerp(leftLead ? lLegL.position : lLegR.position, leftLead ? uLegL.position : uLegR.position, .3f);
                    CombatGeometry.LegSegment(self, true, out var a, out var b);
                    sim = Vector3.Lerp(a, b, .55f);
                    break;
                }
            }
        }

        /// <summary>The sim's strike point moved onto the opponent's rendered target: fully when the strike is at the target
        /// (a landed or blocked shot), not at all when it falls well short (a whiff stays a whiff).</summary>
        Vector3 VisualStrikePoint(FighterState s, FighterState o, Vector3 simTip)
        {
            if (Opponent == null || !Opponent.Valid || o == null || s.move == null) return simTip;
            Opponent.VisualHurtbox(o, s.move.Level, out var visual, out var sim);
            float near = 1 - CombatGeometry.Smooth((Vector3.Distance(simTip, sim) - .30f * s.Scale) / (.40f * s.Scale));
            return simTip + (visual - sim) * near;
        }

        /// <summary>Called at the top of Render: starts, follows or fades the procedural punch.</summary>
        void UpdateStrikeState(FighterState s, FighterState o, float dt)
        {
            strikeLive = s.mode == FighterMode.Attack && IsProceduralPunch(s.move);
            if (strikeLive)
            {
                if (s.moveInstance != strikeInstance)
                {
                    strikeInstance = s.moveInstance;
                    strikeStyle = StyleFor(s.move);
                    strikeSide = CombatGeometry.LimbSide(s, s.move.Limb);
                    strikeLeadSide = s.LeadSide;
                    var rnd = new System.Random(s.moveInstance * 7919 + s.index * 104729);
                    strikeVar = (float)rnd.NextDouble() * 2f - 1f;
                    rearAnchor = (s.LeadSide < 0 ? footR : footL).position;
                    rearAnchor.y = 0;
                    Inertialize(.12f);
                }
                strikeT = s.moveTime; strikeSu = s.Startup; strikeAe = s.ActiveEnd; strikeTot = s.TotalTime; strikeScale = s.Scale;
                strikeImpact = VisualStrikePoint(s, o, CombatGeometry.StrikeTip(s, Mathf.Max(0, s.ActiveEnd - 1e-4f)));
                strikeF = s.aimDir.sqrMagnitude > .01f ? CombatGeometry.Flat(s.aimDir).normalized : s.Forward;
                strikeW = 1;
            }
            else if (strikeW > 0) strikeW = Mathf.MoveTowards(strikeW, 0, dt / .12f);
        }

        static Vector3 Bezier2(Vector3 a, Vector3 b, Vector3 c, float t) { float u = 1 - t; return u * u * a + 2 * u * t * b + t * t * c; }
        static Vector3 Bezier3(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        { float u = 1 - t; return u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d; }

        /// <summary>Body mechanics and arm paths for the current punch, after the graph and before reactions.</summary>
        void ApplyStrike(FighterState s, FighterState o, float w)
        {
            var st = strikeStyle;
            if (st == null || w <= 1e-3f) return;
            float sc = strikeScale, side = strikeSide;
            Vector3 U = Vector3.up, F = strikeF, R = Vector3.Cross(U, F), X = R * side;
            float yawSign = -side; // Unity yaw is clockwise from above: + brings the left shoulder forward

            // ---- phases: windup u (0..1), active, recovery r (0..1)
            float su = Mathf.Max(.001f, strikeSu), ae = Mathf.Max(su, strikeAe), rc = Mathf.Max(.001f, strikeTot - ae), t = strikeT;
            bool windup = t < su, active = !windup && t < ae;
            float u = Mathf.Clamp01(t / su), r = windup || active ? 0 : Mathf.Clamp01((t - ae) / rc);
            float e = windup ? Mathf.Pow(u, st.ease) : active ? 1 : 1 - CombatGeometry.Smooth(r / .78f);
            float hipK = windup ? CombatGeometry.Smooth(u * 1.45f) : active ? 1 : 1 - CombatGeometry.Smooth(r / .85f);
            float torK = windup ? CombatGeometry.Smooth(u * 1.2f) : active ? 1 : 1 - CombatGeometry.Smooth(r / .9f);
            float load = windup && u < .42f ? CombatGeometry.Bell(u / .42f) : 0;
            float snap = active ? CombatGeometry.Bell((t - su) / Mathf.Max(.001f, ae - su)) : 0;
            float var = 1 + strikeVar * .12f;

            // the guard position of the punching hand and the feet, before the body moves
            Transform ua = side < 0 ? uArmL : uArmR, la = side < 0 ? lArmL : lArmR, ha = side < 0 ? handL : handR;
            Transform ug = side < 0 ? uArmR : uArmL, lg = side < 0 ? lArmR : lArmL, hg = side < 0 ? handR : handL;
            Transform clav = side < 0 ? clavL : clavR;
            Vector3 guard = ha.position;
            Vector3 footPL = footL.position, footPR = footR.position;
            Quaternion footQL = footL.rotation, footQR = footR.rotation;
            Vector3 fwdL = (footQL * Quaternion.Inverse(footRestL)) * Vector3.forward, fwdR = (footQR * Quaternion.Inverse(footRestR)) * Vector3.forward;

            // ---- hips: weight shift, level drop, turn (anticipation turns the other way first)
            float hipYaw = yawSign * (st.hipYaw * hipK * var - st.loadYaw * .45f * load);
            Vector3 shift = (X * st.shift.x + U * st.shift.y + F * st.shift.z) * (sc * hipK) - U * (st.loadDrop * sc * load);
            hips.position += shift * w;
            hips.rotation = Quaternion.AngleAxis(hipYaw * w, U) * hips.rotation;

            // ---- torso: turn, lean, dip of the punching shoulder
            float torsoYaw = yawSign * (st.torsoYaw * torK * var - st.loadYaw * .55f * load);
            float lean = st.lean * torK, bend = st.bend * torK + st.loadBend * load;
            Quaternion half = Quaternion.AngleAxis(torsoYaw * .5f * w, U) * Quaternion.AngleAxis(lean * .5f * w, R) * Quaternion.AngleAxis(-side * bend * .5f * w, F);
            spine.rotation = half * spine.rotation;
            if (chest != spine) chest.rotation = half * chest.rotation; else spine.rotation = half * spine.rotation;
            if (clav != null)
                clav.rotation = Quaternion.AngleAxis(-side * st.protract * torK * w, U) * Quaternion.AngleAxis(side * st.shrug * torK * w, F) * clav.rotation;

            // ---- impact point and reach: lean in a little more if the arm cannot get there
            Vector3 shoulder = ua.position;
            float armLen = Vector3.Distance(ua.position, la.position) + Vector3.Distance(la.position, ha.position);
            float knuckle = .095f * sc;
            Vector3 hitDir = st.path == ArmPath.Hook ? -X : st.path == ArmPath.Uppercut ? (U * .8f + F * .2f).normalized : (strikeImpact - shoulder).normalized;
            Vector3 wristHit = strikeImpact - hitDir * knuckle;
            float rise = Mathf.Clamp(wristHit.y - shoulder.y - .10f * sc, 0, .075f * sc) * hipK;
            if (rise > 0) { hips.position += U * (rise * w); shoulder = ua.position; }
            float deficit = Vector3.Distance(wristHit, shoulder) - armLen * .97f;
            if (deficit > 0)
            {
                Vector3 toward = CombatGeometry.Flat(wristHit - shoulder).normalized * Mathf.Min(deficit, .12f * sc) * e;
                hips.position += toward * w;
            }

            // ---- feet: the rear foot stays planted while the punch goes out and drags back in the recovery; both pivot
            bool leftLead = strikeLeadSide < 0;
            Vector3 rearClip = leftLead ? footPR : footPL;
            Vector3 rearPos = rearClip;
            Vector3 planted = new Vector3(rearAnchor.x, rearClip.y, rearAnchor.z);
            if (Vector3.Distance(CombatGeometry.Flat(planted), CombatGeometry.Flat(rearClip)) > .32f * sc) rearAnchor = CombatGeometry.Flat(rearClip);
            else if (windup || active) rearPos = planted;
            else rearPos = Vector3.Lerp(planted, rearClip, CombatGeometry.Smooth(r / .7f)) + U * (.03f * sc * CombatGeometry.Bell(r / .7f) * Mathf.Clamp01(Vector3.Distance(planted, rearClip) / (.05f * sc)));
            float rearYaw = yawSign * st.rearPivot * hipK, leadYaw = yawSign * st.leadPivot * hipK;
            float heel = st.heel * hipK * sc;
            // straights and hooks step in: the lead foot skims forward with the lunge
            Vector3 leadLift = windup && st.path != ArmPath.Uppercut ? U * (.028f * sc * CombatGeometry.Bell(u)) : Vector3.zero;
            if (leftLead)
            {
                LegIk(uLegR, lLegR, footR, rearPos, footQR, fwdR, rearYaw, heel, w);
                LegIk(uLegL, lLegL, footL, footPL + leadLift, footQL, fwdL, leadYaw, 0, w);
            }
            else
            {
                LegIk(uLegL, lLegL, footL, rearPos, footQL, fwdL, rearYaw, heel, w);
                LegIk(uLegR, lLegR, footR, footPR + leadLift, footQR, fwdR, leadYaw, 0, w);
            }

            // ---- head: eyes stay on the opponent, chin down
            if (o != null) LookAtOpponent(CombatGeometry.HeadCenter(o), .85f * w);

            // ---- punching arm: path from the guard to the impact point, elbow placed by the style's pole, fist turns over
            Vector3 P;
            if (windup || active)
            {
                switch (st.path)
                {
                    case ArmPath.Hook:
                    {
                        Vector3 c = Vector3.Lerp(guard, wristHit, .45f) + X * (st.wide * sc * var) + U * (.035f * sc) - F * (.05f * sc);
                        P = Bezier2(guard, c, wristHit, e);
                        break;
                    }
                    case ArmPath.Uppercut:
                    {
                        Vector3 c1 = guard - U * (st.wide * sc) + F * (.03f * sc) + X * (.03f * sc);
                        Vector3 c2 = wristHit - U * (.30f * sc) - F * (.07f * sc);
                        P = Bezier3(guard, c1, c2, wristHit, e);
                        break;
                    }
                    default:
                        P = Vector3.LerpUnclamped(guard, wristHit, e) + U * (.02f * sc * CombatGeometry.Bell(e));
                        break;
                }
                P += hitDir * (.018f * sc * snap);
            }
            else P = Vector3.Lerp(guard, wristHit, e) - U * (.035f * sc * CombatGeometry.Bell(e)); // straight back to the guard
            Vector3 pole = shoulder + (X * st.pole.x + U * st.pole.y + F * st.pole.z) * sc;
            float armW = w * Mathf.Max(CombatGeometry.Smooth(e / .14f), load * .5f);
            TwoBonePole(ua, la, ha, P, pole, armW);
            Vector3 palm = Vector3.Slerp(Frame(st.palmGuard, X, U, F), Frame(st.palmHit, X, U, F), CombatGeometry.Smooth(e));
            OrientFist(ha, la, palm, side < 0 ? fingerLocalL : fingerLocalR, side < 0 ? palmLocalL : palmLocalR, armW);

            // ---- the other hand stays on the chin, elbow tucked
            Vector3 Xg = -X;
            Vector3 chin = head.position + F * (.12f * sc) - U * (.075f * sc) + Xg * (.07f * sc);
            Vector3 gpole = ug.position - U * (.6f * sc) + Xg * (.18f * sc) + F * (.05f * sc);
            float gW = w * .9f;
            TwoBonePole(ug, lg, hg, chin, gpole, gW);
            OrientFist(hg, lg, (X * .7f + F * .3f).normalized, side < 0 ? fingerLocalR : fingerLocalL, side < 0 ? palmLocalR : palmLocalL, gW);
        }

        static Vector3 Frame(Vector3 v, Vector3 x, Vector3 y, Vector3 z) => (x * v.x + y * v.y + z * v.z).normalized;

        /// <summary>Re-plant a foot after the hips moved: two-bone IK to the target with the knee over the toes, then the foot's
        /// own pivot (heel out) and heel lift.</summary>
        void LegIk(Transform up, Transform low, Transform foot, Vector3 target, Quaternion footRot, Vector3 footFwd, float yaw, float heel, float w)
        {
            Vector3 U = Vector3.up;
            Vector3 fwd = Quaternion.AngleAxis(yaw, U) * CombatGeometry.Flat(footFwd);
            if (fwd.sqrMagnitude < 1e-4f) fwd = root.forward;
            fwd.Normalize();
            float pitch = heel > 1e-4f ? Mathf.Asin(Mathf.Clamp01(heel / .19f)) * Mathf.Rad2Deg : 0;
            Vector3 ankle = target + U * (heel * .72f);
            Vector3 pole = (up.position + ankle) * .5f + fwd * .6f + U * .05f;
            TwoBonePole(up, low, foot, ankle, pole, w, .995f);
            Vector3 right = Vector3.Cross(U, fwd);
            Quaternion want = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(yaw, U) * footRot;
            foot.rotation = Quaternion.Slerp(foot.rotation, want, w);
        }

        /// <summary>Turn the neck and head (yaw, a little pitch) so the face points at the opponent's head.</summary>
        void LookAtOpponent(Vector3 target, float w)
        {
            if (w <= 1e-3f) return;
            Vector3 face = (head.rotation * Quaternion.Inverse(headRest)) * Vector3.forward;
            Vector3 want = target - head.position;
            Vector3 f0 = CombatGeometry.Flat(face), f1 = CombatGeometry.Flat(want);
            if (f0.sqrMagnitude < 1e-4f || f1.sqrMagnitude < 1e-4f) return;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(f0, f1, Vector3.up), -70, 70) * w;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(yaw * .4f, Vector3.up) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(yaw * (neck != null ? .6f : 1f), Vector3.up) * head.rotation;
        }

        /// <summary>Straighten the wrist along the forearm and roll the fist so its palm faces <paramref name="palmWant"/>.
        /// Most of the roll goes into the forearm (pronation), the rest into the hand.</summary>
        static void OrientFist(Transform hand, Transform fore, Vector3 palmWant, Vector3 fingerLocal, Vector3 palmLocal, float w)
        {
            if (w <= 1e-3f) return;
            Vector3 axis = hand.position - fore.position;
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();
            Quaternion q = Quaternion.FromToRotation(hand.rotation * fingerLocal, axis) * hand.rotation;
            Vector3 p0 = Vector3.ProjectOnPlane(q * palmLocal, axis), p1 = Vector3.ProjectOnPlane(palmWant, axis);
            if (p0.sqrMagnitude < 1e-6f || p1.sqrMagnitude < 1e-6f) { hand.rotation = Quaternion.Slerp(hand.rotation, q, w); return; }
            float roll = Vector3.SignedAngle(p0, p1, axis) * w;
            fore.rotation = Quaternion.AngleAxis(roll * .55f, axis) * fore.rotation;     // keeps the elbow and wrist where they are
            q = Quaternion.FromToRotation(hand.rotation * fingerLocal, axis) * hand.rotation;
            p0 = Vector3.ProjectOnPlane(q * palmLocal, axis);
            float rest = Vector3.SignedAngle(p0, p1, axis);
            hand.rotation = Quaternion.Slerp(hand.rotation, Quaternion.AngleAxis(rest, axis) * q, w);
        }

        /// <summary>Two-bone IK with a pole: the joint between a and c bends toward <paramref name="pole"/>. The full solution is
        /// blended in by rotation (w), which keeps the in-between poses on a natural arc.</summary>
        static void TwoBonePole(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float w, float maxReach = .985f)
        {
            if (w <= 1e-4f) return;
            Quaternion qa0 = a.rotation, qb0 = b.rotation;
            Vector3 aP = a.position, bP = b.position, cP = c.position;
            float lab = (bP - aP).magnitude, lbc = (cP - bP).magnitude;
            if (lab < 1e-4f || lbc < 1e-4f) return;
            Vector3 toT = target - aP;
            float dist = toT.magnitude;
            if (dist < 1e-4f) return;
            Vector3 dir = toT / dist;
            float lat = Mathf.Clamp(dist, Mathf.Abs(lab - lbc) + .01f, (lab + lbc) * maxReach);
            Vector3 bend = Vector3.ProjectOnPlane(pole - aP, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(bP - aP, dir);
            if (bend.sqrMagnitude < 1e-8f) return;
            bend.Normalize();
            float cosA = Mathf.Clamp((lab * lab + lat * lat - lbc * lbc) / (2 * lab * lat), -1, 1);
            Vector3 elbow = aP + dir * (lab * cosA) + bend * (lab * Mathf.Sqrt(1 - cosA * cosA));
            a.rotation = Quaternion.FromToRotation(bP - aP, elbow - aP) * a.rotation;
            Vector3 b2 = b.position, c2 = c.position, end = aP + dir * lat;
            b.rotation = Quaternion.FromToRotation(c2 - b2, end - b2) * b.rotation;
            if (w < .999f)
            {
                Quaternion qa = a.rotation, qb = b.rotation;
                a.rotation = Quaternion.Slerp(qa0, qa, w);
                b.rotation = Quaternion.Slerp(qb0, qb, w);
            }
        }

        // ------------------------------------------------------------------ inertialization
        Quaternion[] inertOff, lastLocal;
        Vector3 inertHipsOff, lastHipsLocal;
        float inertAge = 9, inertDur = .12f;
        bool inertPending, haveLast;
        FighterMode lastMode;

        /// <summary>Carry the last rendered pose into the next one over <paramref name="duration"/> seconds.</summary>
        void Inertialize(float duration)
        {
            if (!haveLast) return;
            inertDur = inertPending ? Mathf.Min(inertDur, duration) : duration; // two triggers in one frame: the shorter wins
            inertPending = true;
        }

        void ApplyInertialization(float dt)
        {
            if (inertOff == null) { inertOff = new Quaternion[blendBones.Length]; lastLocal = new Quaternion[blendBones.Length]; }
            if (inertPending)
            {
                inertPending = false;
                // offset = what was shown last frame relative to what this frame wants (includes any offset still decaying)
                for (int i = 0; i < blendBones.Length; i++) inertOff[i] = lastLocal[i] * Quaternion.Inverse(blendBones[i].localRotation);
                inertHipsOff = lastHipsLocal - hips.localPosition;
                inertAge = 0;
            }
            else inertAge += dt;
            if (inertAge < inertDur)
            {
                float k = 1 - inertAge / inertDur;
                k = k * k * k;
                for (int i = 0; i < blendBones.Length; i++)
                    blendBones[i].localRotation = Quaternion.Slerp(Quaternion.identity, inertOff[i], k) * blendBones[i].localRotation;
                hips.localPosition += inertHipsOff * k;
            }
            for (int i = 0; i < blendBones.Length; i++) lastLocal[i] = blendBones[i].localRotation;
            lastHipsLocal = hips.localPosition;
            haveLast = true;
        }
    }
}
