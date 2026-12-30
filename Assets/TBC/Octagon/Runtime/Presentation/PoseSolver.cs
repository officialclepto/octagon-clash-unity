using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Segment lengths in metres. Defaults fit a 1.80 m fighter; imported humanoids supply their own.</summary>
    public struct Proportions
    {
        public float upperArm, foreArm, thigh, shin, shoulderHalf, hipHalf, pelvisHeight, spine, neck, footLength;
        /// <summary>Build 007: how far the leg joints sit below the hip bone, and the ankle bones above the soles.</summary>
        public float hipDrop, ankle;

        public static Proportions Default(float scale = 1f) => new Proportions
        {
            upperArm = .29f * scale, foreArm = .32f * scale, thigh = .45f * scale, shin = .46f * scale,
            shoulderHalf = .19f * scale, hipHalf = .10f * scale, pelvisHeight = .95f * scale, spine = .48f * scale,
            neck = .11f * scale, footLength = .24f * scale, ankle = .06f
        };
    }

    public sealed class Pose
    {
        public Vector3 pelvis, chest, neck, head;
        public Vector3 shoulderL, shoulderR, elbowL, elbowR, handL, handR;
        public Vector3 hipL, hipR, kneeL, kneeR, ankleL, ankleR;
        public Quaternion pelvisRot = Quaternion.identity, chestRot = Quaternion.identity, headRot = Quaternion.identity;
        public Vector3 footFwdL = Vector3.forward, footFwdR = Vector3.forward;
        public Vector3 footUpL = Vector3.up, footUpR = Vector3.up; // Build 007: kneeling feet tuck their toes, mounted feet hook
        public bool groundContactL = true, groundContactR = true;
    }

    /// <summary>
    /// Procedural pose for one fighter. Labelled development fallback: it is not motion capture. It is used for the
    /// mannequin and, when an imported humanoid has no compatible Animator Controller, to drive that model's bones.
    /// </summary>
    public sealed partial class FighterPoser
    {
        public Proportions P;
        public readonly Pose pose = new Pose();

        // planted feet
        readonly Vector3[] planted = new Vector3[2];
        readonly Vector3[] stepFrom = new Vector3[2];
        readonly Vector3[] stepTo = new Vector3[2];
        readonly float[] stepT = { 1, 1 };
        readonly float[] stepDur = { .18f, .18f };
        bool feetInit;
        int lastStepFoot;

        // smoothed effectors
        Vector3 sPelvis, sChest, sHead, sHandL, sHandR, sFootL, sFootR;
        bool smoothInit;
        Vector3 footNudgeL, footNudgeR, kickPole;
        bool hasKickPole;
        /// <summary>Build 007: the other fighter's solver. In a tie both need the measure of both bodies.</summary>
        public FighterPoser rival;
        FighterMode solvedMode;
        GrappleRole solvedRole;
        float lying, lyingTarget;
        Vector3 fallDir = Vector3.back;

        Vector3 hitOffset, hitVel;
        float phase;

        public FighterPoser(Proportions p) { P = p; }

        public void AddImpulse(Vector3 v) { hitVel += v; }

        public void Snap() { feetInit = false; smoothInit = false; limp = false; backInit = false; }

        static Vector3 Lerp(Vector3 a, Vector3 b, float t) => Vector3.LerpUnclamped(a, b, t);

        /// <summary>Two-bone IK. Never stretches: targets beyond reach are clamped, so joints stay anatomically sane.</summary>
        public static Vector3 SolveIK(Vector3 root, ref Vector3 target, float a, float b, Vector3 pole)
        {
            Vector3 d = target - root;
            float len = d.magnitude;
            float max = (a + b) * .999f, min = Mathf.Abs(a - b) * 1.05f + .01f;
            if (len < 1e-5f) { d = Vector3.down; len = min; }
            float clamped = Mathf.Clamp(len, min, max);
            Vector3 dir = d / len;
            target = root + dir * clamped;
            float cos = Mathf.Clamp((a * a + clamped * clamped - b * b) / (2 * a * clamped), -1f, 1f);
            float along = a * cos, h = a * Mathf.Sqrt(Mathf.Max(0, 1 - cos * cos));
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.up, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            bend.Normalize();
            return root + dir * along + bend * h;
        }

        /// <summary>Build 007: both hands go for the back of the neck, as far as the arms reach. (Until the clinch was there they just stood in
        /// their guard, and a grab that missed dropped to its knees for a moment.)</summary>
        void Grab(FighterState s, FighterState o, float k, Vector3 chest, ref Vector3 handL, ref Vector3 handR, ref Vector3 poleArmL, ref Vector3 poleArmR)
        {
            Vector3 up = Vector3.up, R = s.Right, to = CombatGeometry.HeadCenter(o) - up * (.12f * o.Scale) - chest;
            Vector3 at = chest + to * Mathf.Min(1f, .58f * s.Scale / Mathf.Max(.01f, to.magnitude));
            handL = Lerp(handL, at - R * .13f, k); handR = Lerp(handR, at + R * .13f, k);
            poleArmL = Lerp(poleArmL, -up * .5f - R, k); poleArmR = Lerp(poleArmR, -up * .5f + R, k);
        }

        public void Update(FighterState s, FighterState o, GroundState ground, float dt)
        {
            float sc = 1f;
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            phase += dt * (5.2f + s.vel.magnitude * 2f);
            poseDt = dt; // Build 017: the cage poses ease in and out
            if (s.mode != FighterMode.Clinch) cagePin = cageLock = cageLeanW = cageShotW = 0f;

            // hit spring (critically damped-ish)
            hitVel += (-160f * hitOffset - 16f * hitVel) * dt;
            hitOffset += hitVel * dt;
            hitOffset = Vector3.ClampMagnitude(hitOffset, .22f);

            if (s.mode == FighterMode.KO && s.offMat != GrappleRole.None) { GoLimp(s, o); return; }
            limp = false;
            // getting up off the mat is a clip: the last ground pose stays under it while it fades in
            if (s.mode == FighterMode.GetUp && s.offMat != GrappleRole.None && smoothInit && s.modeTime < .2f) return;

            // target effectors
            Vector3 pelvis, chest, head, handL, handR, footL, footR;
            Vector3 poleArmL, poleArmR, poleLegL, poleLegR;
            bool plantFeet = true;
            float leadSide = s.LeadSide;
            bool leadIsLeft = leadSide < 0;
            var post = CombatGeometry.GetPosture(s);

            // ---- standing baseline
            float bob = (s.mode == FighterMode.Neutral ? Mathf.Sin(phase) * .012f : 0f);
            pelvis = s.pos + up * (P.pelvisHeight - post.dip * .55f + bob) + F * (post.forward * .2f) + R * (post.lateral * .3f);
            chest = (CombatGeometry.Shoulder(s, -1) + CombatGeometry.Shoulder(s, 1)) * .5f + up * bob;
            head = CombatGeometry.HeadCenter(s) + up * bob;
            Vector3 gLead = CombatGeometry.GuardHand(s, true), gRear = CombatGeometry.GuardHand(s, false);
            handL = leadIsLeft ? gLead : gRear;
            handR = leadIsLeft ? gRear : gLead;
            Vector3 elbowOut = -up + F * -.15f;
            poleArmL = elbowOut - R * .55f; poleArmR = elbowOut + R * .55f;
            poleLegL = F + up * .1f - R * .15f; poleLegR = F + up * .1f + R * .15f;
            float twist = 0;
            footNudgeL = footNudgeR = Vector3.zero; hasKickPole = false;
            hasLook = false; hasFootPose = false; hasFront = false; // the clinch and ground layouts below set their own look target / foot pose
            legRoot = -1f; faceUpOv = -1; flatOv = false;          // Build 012: up the fence and on the back with the feet up
            levelHips = Vector3.zero;
            SeeHits(s, dt);
            footL = footR = Vector3.zero;
            int kickFoot = -1; Vector3 kickTip = default;

            switch (s.mode)
            {
                case FighterMode.Attack:
                    if (s.move != null)
                    {
                        Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
                        float e = CombatGeometry.Extension(s, s.moveTime);
                        float side = CombatGeometry.LimbSide(s, s.move.Limb);
                        bool left = side < 0;
                        if (s.move.IsKick)
                        {
                            kickFoot = left ? 0 : 1; kickTip = tip;
                            twist = -side * 38f * e;
                            // opposite arm swings back for balance, striking-side hand stays home
                            Vector3 swing = s.pos + up * (1.12f * sc) - F * .12f + R * (-side * .28f);
                            if (left) handR = Lerp(handR, swing, e); else handL = Lerp(handL, swing, e);
                            if (left) poleLegL = up * .6f + F * .8f + R * (side * .4f); else poleLegR = up * .6f + F * .8f + R * (side * .4f);
                        }
                        else
                        {
                            if (left) handL = tip; else handR = tip;
                            twist = -side * (s.move.Path == StrikePath.Hook ? 30f : 24f) * e;
                            Vector3 pole = s.move.Path == StrikePath.Hook ? up * .25f + R * side * 1.2f
                                         : s.move.Path == StrikePath.Uppercut ? -up + F * .4f + R * side * .3f
                                         : -up * .8f + R * side * .5f;
                            if (left) poleArmL = pole; else poleArmR = pole;
                        }
                    }
                    break;
                case FighterMode.Check:
                {
                    float k = CombatGeometry.Bell(s.modeTime / Mathf.Max(.01f, s.modeDuration) * 1.1f);
                    kickFoot = leadIsLeft ? 0 : 1;
                    kickTip = Lerp(CombatGeometry.FootRest(s, true), CombatGeometry.FootRest(s, true) + up * .42f + F * .10f + R * (leadSide * .06f), k);
                    if (leadIsLeft) poleLegL = F + R * leadSide * .6f; else poleLegR = F + R * leadSide * .6f;
                    break;
                }
                case FighterMode.Shoot:
                {
                    float k = Mathf.Clamp01(s.modeTime / .22f);
                    Vector3 reachL = s.pos + F * .62f + up * .62f - R * .17f, reachR = s.pos + F * .62f + up * .62f + R * .17f;
                    handL = Lerp(handL, reachL, k); handR = Lerp(handR, reachR, k);
                    chest += F * .18f * k;
                    break;
                }
                case FighterMode.ClinchEntry:
                    Grab(s, o, CombatGeometry.Smooth(s.modeTime / .20f), chest, ref handL, ref handR, ref poleArmL, ref poleArmR);
                    break;
                case FighterMode.Stuffed when !CombatGeometry.OnKnees(s):
                    Grab(s, o, 1f - CombatGeometry.Smooth(s.modeTime / Mathf.Max(.01f, s.modeDuration)), chest, ref handL, ref handR, ref poleArmL, ref poleArmR);
                    break;
                case FighterMode.Sprawl:
                case FighterMode.Stuffed:
                {
                    // Build 007: down, held, and up again before the mode ends, with the feet coming back under the body one after the other
                    bool sprawl = s.mode == FighterMode.Sprawl;
                    float left = s.modeDuration - s.modeTime, rise = sprawl ? .24f : .30f;
                    float down = CombatGeometry.Smooth(s.modeTime / (sprawl ? .18f : .15f)), k = down * CombatGeometry.Smooth(left / rise);
                    float kl = down * CombatGeometry.Smooth((left - (leadIsLeft ? .10f : 0f)) / (rise - .08f)), kr = down * CombatGeometry.Smooth((left - (leadIsLeft ? 0f : .10f)) / (rise - .08f));
                    Vector3 p2 = sprawl ? s.pos - F * .30f + up * .46f : s.pos + up * .50f - F * .05f;
                    Vector3 c2 = sprawl ? p2 + F * .46f + up * .22f : p2 + F * .30f + up * .38f;
                    pelvis = Lerp(pelvis, p2, k); chest = Lerp(chest, c2, k);
                    head = Lerp(head, c2 + F * .16f + up * .12f, k);
                    Vector3 hold = sprawl ? CombatGeometry.HeadCenter(o) + up * .02f : s.pos + F * .55f + up * .05f;
                    handL = Lerp(handL, hold - R * .16f, k); handR = Lerp(handR, hold + R * .16f, k);
                    plantFeet = false;
                    Vector3 back = s.pos - F * (sprawl ? .95f : .45f), wide = R * (sprawl ? .20f : .17f), pole = sprawl ? -up : F - up * .6f;
                    footL = Lerp(CombatGeometry.FootRest(s, leadIsLeft), back - wide, kl) + up * (.07f * Mathf.Sin(kl * Mathf.PI));
                    footR = Lerp(CombatGeometry.FootRest(s, !leadIsLeft), back + wide, kr) + up * (.07f * Mathf.Sin(kr * Mathf.PI));
                    poleLegL = Lerp(poleLegL, pole, kl); poleLegR = Lerp(poleLegR, pole, kr);
                    break;
                }
                case FighterMode.Clinch:
                    ClinchTargets(s, o, ref pelvis, ref chest, ref head, ref handL, ref handR, ref poleArmL, ref poleArmR, ref kickFoot, ref kickTip, ref twist);
                    break;
                case FighterMode.Victory:
                {
                    float k = Mathf.Clamp01(s.modeTime / .5f);
                    handL = Lerp(handL, head + up * .32f - R * .22f, k); handR = Lerp(handR, head + up * .32f + R * .22f, k);
                    poleArmL = -R + up * .2f; poleArmR = R + up * .2f;
                    break;
                }
            }

            // ---- Build 008: in a hold
            UpdateBack(s, ground, dt);
            bool holding = s.mode == FighterMode.Submission && s.hold != SubHold.None;
            if (holding)
            {
                var stood = new Limbs { pelvis = pelvis, chest = chest, head = head, handL = handL, handR = handR, footL = CombatGeometry.FootRest(s, leadIsLeft), footR = CombatGeometry.FootRest(s, !leadIsLeft),
                                        poleArmL = poleArmL, poleArmR = poleArmR, poleLegL = poleLegL, poleLegR = poleLegR };
                var held = HoldTargets(s, o, ground, dt, stood, out bool plant);
                pelvis = held.pelvis; chest = held.chest; head = held.head; handL = held.handL; handR = held.handR; footL = held.footL; footR = held.footR;
                poleArmL = held.poleArmL; poleArmR = held.poleArmR; poleLegL = held.poleLegL; poleLegR = held.poleLegR;
                plantFeet = plant; twist = 0f; kickFoot = -1;
            }

            // ---- lying / ground layouts
            bool groundMode = s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown;
            lyingTarget = s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO ? 1f : s.mode == FighterMode.GetUp && s.offMat == GrappleRole.None ? 1f - Mathf.Clamp01(s.modeTime / Mathf.Max(.1f, s.modeDuration)) : 0f;
            if (s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO)
            {
                if (lying < .05f) fallDir = -F; // straight back, like the clips and the simulation
            }
            lying = Mathf.MoveTowards(lying, lyingTarget, dt * (lyingTarget > lying ? 1.9f : 1.6f));

            if (groundMode && ground != null)
            {
                Vector3 gp, gc, gh, gl, gr, fl, fr, pal, par, pll, plr;
                bool turning = s.mode == FighterMode.Takedown && s.rolling;
                if (turning) ReversalTargets(s, o, ground, dt, out gp, out gc, out gh, out gl, out gr, out fl, out fr, out pal, out par, out pll, out plr);
                else GroundTargets(s, o, ground, (s.index == ground.top ? o : s).pos, dt, out gp, out gc, out gh, out gl, out gr, out fl, out fr, out pal, out par, out pll, out plr);
                float k = s.mode == FighterMode.Takedown && !s.downed && !turning ? CombatGeometry.Smooth(s.modeTime / Mathf.Max(.1f, s.modeDuration * .74f)) : 1f; // down by the time the clips hand over
                pelvis = Lerp(pelvis, gp, k); chest = Lerp(chest, gc, k); head = Lerp(head, gh, k);
                handL = Lerp(handL, gl, k); handR = Lerp(handR, gr, k);
                footL = fl; footR = fr; plantFeet = false;
                if (k > .5f) { poleArmL = pal; poleArmR = par; poleLegL = pll; poleLegR = plr; }
                twist = groundTwist * k;
                kickFoot = -1;
                if (k < 1f && feetInit)
                {
                    footL = Lerp(planted[0], fl, k); footR = Lerp(planted[1], fr, k);
                }
            }
            else if (s.mode == FighterMode.OnBack)
            {
                // Build 012: on his back with the feet up, the other one standing over him
                OnBackTargets(s, o, dt, out pelvis, out chest, out head, out handL, out handR, out footL, out footR, out poleArmL, out poleArmR, out poleLegL, out poleLegR);
                plantFeet = false; twist = 0f; kickFoot = -1; flatOv = true;
            }
            else if (lying > .001f)
            {
                Vector3 side = CombatGeometry.RightOf(fallDir);
                Vector3 lp = s.pos + up * .13f; // the simulation moves the body as it falls
                Vector3 lc = lp + fallDir * .46f + up * .03f;
                Vector3 lh = lc + fallDir * .23f + up * .02f;
                float k = CombatGeometry.Smooth(lying);
                pelvis = Lerp(pelvis, lp, k); chest = Lerp(chest, lc, k); head = Lerp(head, lh, k);
                handL = Lerp(handL, lc - side * .52f + up * -.05f + fallDir * .1f, k);
                handR = Lerp(handR, lc + side * .52f + up * -.05f + fallDir * .1f, k);
                if (feetInit)
                {
                    footL = Lerp(planted[0], s.pos - fallDir * .80f - side * .18f + up * .02f, k);
                    footR = Lerp(planted[1], s.pos - fallDir * .72f + side * .22f + up * .02f, k);
                    plantFeet = k < .02f;
                }
                if (k > .3f) { poleLegL = poleLegR = up; poleArmL = -side + up * .3f; poleArmR = side + up * .3f; }
            }

            // ---- feet
            if (plantFeet) UpdatePlanter(s, dt, out footL, out footR);
            else { planted[0] = footL; planted[1] = footR; stepT[0] = stepT[1] = 1; feetInit = true; }
            footL += footNudgeL; footR += footNudgeR; // Build 007: dragged back by a knee in the clinch
            if (kickFoot == 0) footL = kickTip; else if (kickFoot == 1) footR = kickTip;
            if (hasKickPole) { if (kickFoot == 0) poleLegL = kickPole; else if (kickFoot == 1) poleLegR = kickPole; }

            // hit reaction displaces head and chest
            head += hitOffset; chest += hitOffset * .45f;

            // ---- smoothing (strike tips stay exact so visuals match the hit gate)
            bool knee = s.mode == FighterMode.Clinch && (s.move != null && s.move.Path == StrikePath.Knee || o.move != null && o.move.Path == StrikePath.Knee);
            float rate = 1f - Mathf.Exp((knee ? -70f : -24f) * dt); // a knee has its own timing: smoothed, the bodies came late and it landed short
            if (s.mode != solvedMode || s.role != solvedRole)
            {
                // Build 007: the rig carries the old pose into the new one; here a third of the way went in one frame. (Build 008: a hold starts from the pose
                // they were in and works its own way in.)
                if (s.mode != FighterMode.Submission) smoothInit = false;
                solvedMode = s.mode; solvedRole = s.role;
            }
            if (!smoothInit) { sPelvis = pelvis; sChest = chest; sHead = head; sHandL = handL; sHandR = handR; sFootL = footL; sFootR = footR; smoothInit = true; }
            bool exactL = s.mode == FighterMode.Attack && s.move != null && !s.move.IsKick && CombatGeometry.LimbSide(s, s.move.Limb) < 0;
            bool exactR = s.mode == FighterMode.Attack && s.move != null && !s.move.IsKick && CombatGeometry.LimbSide(s, s.move.Limb) > 0;
            if (groundMode || s.mode == FighterMode.Clinch || flatOv) { exactL |= s.move != null; exactR |= s.move != null; }
            sPelvis = Lerp(sPelvis, pelvis, rate); sChest = Lerp(sChest, chest, rate); sHead = Lerp(sHead, head, rate);
            sHandL = exactL ? handL : Lerp(sHandL, handL, rate);
            sHandR = exactR ? handR : Lerp(sHandR, handR, rate);
            sFootL = footL; sFootR = footR;

            // the top fighter on the ground kneels over the opponent (faces along the axis); only fighters on their back face up
            bool groundTop = groundMode && ground != null && s.index == ground.top;
            if (holding) Build(s, o, F, twist, poleArmL, poleArmR, poleLegL, poleLegR, holdFlat, holdUp);
            else
            {
                bool faceUp = (groundMode && !groundTop && turned < .35f) || lying > .3f || flatOv; // Build 008: turned over onto the knees, the face is down
                if (faceUpOv >= 0) faceUp = faceUpOv == 1;
                Build(s, o, F, twist, poleArmL, poleArmR, poleLegL, poleLegR, groundMode || lying > .3f || flatOv, faceUp);
            }
        }

        /// <summary>Build 007: an elbow that would go through the mat swings up round the line from the shoulder to the hand.</summary>
        static Vector3 OffTheMat(Vector3 from, Vector3 joint, Vector3 to, float floor)
        {
            if (joint.y >= floor) return joint;
            Vector3 n = (to - from).normalized, c = from + n * Vector3.Dot(joint - from, n), arm = joint - c, u = Vector3.ProjectOnPlane(Vector3.up, n);
            float r = arm.magnitude, rise = u.magnitude;
            if (r < 1e-3f || rise < .01f) return joint;
            u /= rise;
            Vector3 v = Vector3.Cross(n, u);
            float cos = Mathf.Clamp((floor - c.y) / (r * rise), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos) * (Vector3.Dot(arm, v) < 0 ? -1f : 1f);
            return c + (u * cos + v * sin) * r;
        }

        void UpdatePlanter(FighterState s, float dt, out Vector3 footL, out Vector3 footR)
        {
            Vector3 dl = s.LeadSide < 0 ? CombatGeometry.FootRest(s, true) : CombatGeometry.FootRest(s, false);
            Vector3 dr = s.LeadSide < 0 ? CombatGeometry.FootRest(s, false) : CombatGeometry.FootRest(s, true);
            Vector3 look = s.vel * .11f;
            Vector3[] desired = { dl + look, dr + look };
            if (!feetInit) { planted[0] = desired[0]; planted[1] = desired[1]; stepT[0] = stepT[1] = 1; feetInit = true; }
            for (int i = 0; i < 2; i++)
            {
                if (stepT[i] < 1f)
                {
                    stepT[i] = Mathf.Min(1f, stepT[i] + dt / stepDur[i]);
                    if (stepT[i] >= 1f) planted[i] = stepTo[i];
                }
            }
            bool anyStepping = stepT[0] < 1f || stepT[1] < 1f;
            float e0 = (desired[0] - planted[0]).magnitude, e1 = (desired[1] - planted[1]).magnitude;
            float speed = s.vel.magnitude;
            float threshold = .12f;
            if (!anyStepping && (e0 > threshold || e1 > threshold))
            {
                int foot = e0 > e1 ? 0 : 1;
                if (Mathf.Abs(e0 - e1) < .03f) foot = 1 - lastStepFoot;
                lastStepFoot = foot;
                stepFrom[foot] = planted[foot];
                stepDur[foot] = Mathf.Clamp(.20f - speed * .03f, .11f, .20f);
                stepTo[foot] = desired[foot] + s.vel * stepDur[foot] * .5f;
                stepT[foot] = 0;
            }
            // very large displacement (knockback): let the far foot catch up quickly rather than sliding
            for (int i = 0; i < 2; i++)
                if ((desired[i] - planted[i]).magnitude > .6f && stepT[i] >= 1f) { stepFrom[i] = planted[i]; stepTo[i] = desired[i]; stepT[i] = 0; stepDur[i] = .12f; }
            footL = FootAt(0); footR = FootAt(1);
        }

        /// <summary>Where a foot stands, also straight after a jump in time (a replay), when nothing is planted yet.</summary>
        Vector3 FootNow(FighterState s, int i) => feetInit ? FootAt(i) : CombatGeometry.FootRest(s, (i == 0) == s.LeadSide < 0);

        Vector3 FootAt(int i)
        {
            if (stepT[i] >= 1f) return planted[i];
            float t = CombatGeometry.Smooth(stepT[i]);
            return Vector3.Lerp(stepFrom[i], stepTo[i], t) + Vector3.up * (.07f * Mathf.Sin(stepT[i] * Mathf.PI));
        }

        void Build(FighterState s, FighterState o, Vector3 F, float twist, Vector3 poleArmL, Vector3 poleArmR, Vector3 poleLegL, Vector3 poleLegR, bool horizontal, bool faceUp)
        {
            var p = pose;
            Vector3 up = Vector3.up;
            p.pelvis = sPelvis;
            Vector3 spineUp = sChest - sPelvis;
            if (spineUp.sqrMagnitude < 1e-4f) spineUp = up;
            spineUp.Normalize();
            Vector3 facing = faceUp ? (Vector3.Cross(spineUp, up).sqrMagnitude > .01f ? Vector3.ProjectOnPlane(up, spineUp) : F) : F;
            if (limp) facing = Vector3.Cross(s.Right, spineUp); // on the back or on the face, whichever way they went down
            if (hasFront) facing = front; // turning over on the mat
            if (Vector3.ProjectOnPlane(facing, spineUp).sqrMagnitude < 1e-4f) facing = Vector3.ProjectOnPlane(F, spineUp);
            if (facing.sqrMagnitude < 1e-4f) facing = F;
            Vector3 pelvisUp = spineUp;
            if (levelHips.sqrMagnitude > .5f) // Build 012: kneeling in side control the hips stay level while the body leans along him
            {
                pelvisUp = spineUp - levelHips * Vector3.Dot(spineUp, levelHips);
                pelvisUp = pelvisUp.sqrMagnitude > 1e-4f && Vector3.ProjectOnPlane(facing, pelvisUp).sqrMagnitude > 1e-4f ? pelvisUp.normalized : spineUp;
            }
            p.pelvisRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, pelvisUp).normalized, pelvisUp);
            Vector3 chestFwd = Quaternion.AngleAxis(twist, spineUp) * Vector3.ProjectOnPlane(facing, spineUp).normalized;
            p.chestRot = Quaternion.LookRotation(chestFwd, spineUp);
            p.chest = sPelvis + spineUp * P.spine;
            // keep the measured spine length but follow the solved chest direction
            Vector3 chestRight = p.chestRot * Vector3.right;
            p.shoulderL = p.chest - chestRight * P.shoulderHalf;
            p.shoulderR = p.chest + chestRight * P.shoulderHalf;
            Vector3 headDir = sHead - p.chest;
            // Build 007: the neck leads on from the spine, whatever was asked for: a head wanted at or behind the chest has no direction, and it spun
            float along = Vector3.Dot(headDir, spineUp);
            headDir += spineUp * (Mathf.Max(along, .6f * P.neck) - along);
            p.neck = p.chest + headDir.normalized * P.neck;
            p.head = p.neck + headDir.normalized * (Mathf.Max(.10f, headDir.magnitude - P.neck));
            if (faceUp)
            {
                // Build 007: lying on the back the neck lifts the head and the shoulders stay on the mat (the whole upper back came up with it)
                Vector3 at = p.chest + headDir;
                p.neck = p.chest + (spineUp + headDir.normalized * .25f).normalized * P.neck;
                headDir = at - p.neck;
                along = Vector3.Dot(headDir, spineUp);
                headDir += spineUp * (Mathf.Max(along, .04f) - along);
                p.head = p.neck + headDir.normalized * Mathf.Max(.10f, headDir.magnitude);
            }
            Vector3 look = (faceUp || !horizontal ? CombatGeometry.HeadCenter(o) : o.pos + up * .25f + (o.pos - s.pos).normalized * .55f) - p.head;
            if (faceUp || look.sqrMagnitude < 1e-4f) look = chestFwd;
            if (hasLook && (lookAt - p.head).sqrMagnitude > 1e-4f) look = lookAt - p.head; // Build 007: ground fighters watch each other
            // Build 007: a head turns on a neck: it can't look along it, or behind itself. (Bent right over in a clinch, the neck and the look pointed
            // the same way, so the roll of the head had no answer and it whipped round, 25 cm in a frame.)
            Vector3 neckUp = headDir.normalized, ahead = Quaternion.FromToRotation(spineUp, neckUp) * chestFwd, aside = Vector3.Cross(neckUp, ahead);
            look.Normalize();
            look = ahead * Mathf.Max(.25f, Vector3.Dot(look, ahead)) + aside * Vector3.Dot(look, aside) + neckUp * Mathf.Clamp(Vector3.Dot(look, neckUp), -.75f, .75f);
            p.headRot = Quaternion.LookRotation(look.normalized, neckUp);

            Vector3 pelvisRight = p.pelvisRot * Vector3.right;
            // Build 007: standing legs hang from the leg joints, which sit 5 to 11 cm under the hip bone. (Taken from the hip bone they came up short: the
            // solver lowered the hips to make them reach, and the drawn legs, longer by as much, went through the mat.)
            Vector3 joints = horizontal && !(kneelJoints && s.mode == FighterMode.Submission) ? sPelvis : sPelvis - spineUp * P.hipDrop; // Build 008: kneeling up in a hold
            if (legRoot >= 0f) joints = sPelvis - spineUp * (P.hipDrop * legRoot); // Build 012: getting up the fence, from the mat to the feet
            p.hipL = joints - pelvisRight * P.hipHalf;
            p.hipR = joints + pelvisRight * P.hipHalf;

            // legs: if a planted foot is out of reach, lower the pelvis instead of stretching the leg
            Vector3 sole = up * (legRoot >= 0f ? Mathf.Lerp(.06f, P.ankle, legRoot) : horizontal ? .06f : P.ankle), ankleL = sFootL + sole, ankleR = sFootR + sole;
            if (!horizontal)
            {
                float reach = (P.thigh + P.shin) * .995f;
                float drop = Mathf.Max(0, Mathf.Max((ankleL - p.hipL).magnitude, (ankleR - p.hipR).magnitude) - reach);
                if (drop > 0)
                {
                    float d = Mathf.Min(drop * 1.15f, .25f);
                    p.pelvis -= up * d; p.hipL -= up * d; p.hipR -= up * d;
                    p.chest -= up * d; p.shoulderL -= up * d; p.shoulderR -= up * d; p.neck -= up * d; p.head -= up * d;
                }
            }
            p.kneeL = SolveIK(p.hipL, ref ankleL, P.thigh, P.shin, poleLegL);
            p.kneeR = SolveIK(p.hipR, ref ankleR, P.thigh, P.shin, poleLegR);
            p.ankleL = ankleL; p.ankleR = ankleR;
            p.footFwdL = Vector3.ProjectOnPlane(horizontal ? (sFootL - p.kneeL) : F, up).normalized;
            p.footFwdR = Vector3.ProjectOnPlane(horizontal ? (sFootR - p.kneeR) : F, up).normalized;
            if (p.footFwdL.sqrMagnitude < .5f) p.footFwdL = F;
            if (p.footFwdR.sqrMagnitude < .5f) p.footFwdR = F;
            p.footUpL = p.footUpR = up;
            if (hasFootPose) { p.footFwdL = footFwdOvL; p.footFwdR = footFwdOvR; p.footUpL = footUpOvL; p.footUpR = footUpOvR; }

            Vector3 handL = sHandL, handR = sHandR;
            p.elbowL = SolveIK(p.shoulderL, ref handL, P.upperArm, P.foreArm, poleArmL);
            p.elbowR = SolveIK(p.shoulderR, ref handR, P.upperArm, P.foreArm, poleArmR);
            if (horizontal) { p.elbowL = OffTheMat(p.shoulderL, p.elbowL, handL, .05f * s.Scale); p.elbowR = OffTheMat(p.shoulderR, p.elbowR, handR, .05f * s.Scale); }
            p.handL = handL; p.handR = handR;
        }
    }
}
