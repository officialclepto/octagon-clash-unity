using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Segment lengths in metres. Defaults fit a 1.80 m fighter; imported humanoids supply their own.</summary>
    public struct Proportions
    {
        public float upperArm, foreArm, thigh, shin, shoulderHalf, hipHalf, pelvisHeight, spine, neck, footLength;

        public static Proportions Default(float scale = 1f) => new Proportions
        {
            upperArm = .29f * scale, foreArm = .32f * scale, thigh = .45f * scale, shin = .46f * scale,
            shoulderHalf = .19f * scale, hipHalf = .10f * scale, pelvisHeight = .95f * scale, spine = .48f * scale,
            neck = .11f * scale, footLength = .24f * scale
        };
    }

    public sealed class Pose
    {
        public Vector3 pelvis, chest, neck, head;
        public Vector3 shoulderL, shoulderR, elbowL, elbowR, handL, handR;
        public Vector3 hipL, hipR, kneeL, kneeR, ankleL, ankleR;
        public Quaternion pelvisRot = Quaternion.identity, chestRot = Quaternion.identity, headRot = Quaternion.identity;
        public Vector3 footFwdL = Vector3.forward, footFwdR = Vector3.forward;
        public bool groundContactL = true, groundContactR = true;
    }

    /// <summary>
    /// Procedural pose for one fighter. Labelled development fallback: it is not motion capture. It is used for the
    /// mannequin and, when an imported humanoid has no compatible Animator Controller, to drive that model's bones.
    /// </summary>
    public sealed class FighterPoser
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
        float lying, lyingTarget;
        Vector3 fallDir = Vector3.back;

        Vector3 hitOffset, hitVel;
        float phase;

        public FighterPoser(Proportions p) { P = p; }

        public void AddImpulse(Vector3 v) { hitVel += v; }

        public void Snap() { feetInit = false; smoothInit = false; }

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

        public void Update(FighterState s, FighterState o, GroundState ground, float dt)
        {
            float sc = 1f;
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            phase += dt * (5.2f + s.vel.magnitude * 2f);

            // hit spring (critically damped-ish)
            hitVel += (-160f * hitOffset - 16f * hitVel) * dt;
            hitOffset += hitVel * dt;
            hitOffset = Vector3.ClampMagnitude(hitOffset, .22f);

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
                case FighterMode.Sprawl:
                case FighterMode.Stuffed:
                {
                    bool sprawl = s.mode == FighterMode.Sprawl;
                    float k = Mathf.Clamp01(s.modeTime / .15f);
                    Vector3 p2 = sprawl ? s.pos - F * .30f + up * .46f : s.pos + up * .50f - F * .05f;
                    Vector3 c2 = sprawl ? p2 + F * .46f + up * .22f : p2 + F * .30f + up * .38f;
                    pelvis = Lerp(pelvis, p2, k); chest = Lerp(chest, c2, k);
                    head = Lerp(head, c2 + F * .16f + up * .12f, k);
                    Vector3 hold = sprawl ? CombatGeometry.HeadCenter(o) + up * .02f : s.pos + F * .55f + up * .05f;
                    handL = Lerp(handL, hold - R * .16f, k); handR = Lerp(handR, hold + R * .16f, k);
                    if (sprawl)
                    {
                        plantFeet = false;
                        footL = s.pos - F * .95f - R * .20f; footR = s.pos - F * .95f + R * .20f;
                        poleLegL = poleLegR = -up;
                    }
                    else
                    {
                        plantFeet = false;
                        footL = s.pos - F * .45f - R * .17f; footR = s.pos - F * .45f + R * .17f;
                        poleLegL = F - up * .6f; poleLegR = F - up * .6f;
                    }
                    break;
                }
                case FighterMode.Clinch:
                    ClinchTargets(s, o, ref pelvis, ref chest, ref head, ref handL, ref handR, ref poleArmL, ref poleArmR, ref kickFoot, ref kickTip);
                    break;
                case FighterMode.Victory:
                {
                    float k = Mathf.Clamp01(s.modeTime / .5f);
                    handL = Lerp(handL, head + up * .32f - R * .22f, k); handR = Lerp(handR, head + up * .32f + R * .22f, k);
                    poleArmL = -R + up * .2f; poleArmR = R + up * .2f;
                    break;
                }
            }

            // ---- lying / ground layouts
            bool groundMode = s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown;
            lyingTarget = s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO ? 1f : s.mode == FighterMode.GetUp ? 1f - Mathf.Clamp01(s.modeTime / Mathf.Max(.1f, s.modeDuration)) : 0f;
            if (s.mode == FighterMode.Knockdown || s.mode == FighterMode.KO)
            {
                if (lying < .05f) fallDir = new Vector3(Mathf.Sin(s.hitReactYaw), 0, Mathf.Cos(s.hitReactYaw));
            }
            lying = Mathf.MoveTowards(lying, lyingTarget, dt * (lyingTarget > lying ? 1.9f : 1.6f));

            if (groundMode && ground != null)
            {
                GroundTargets(s, o, ground, out var gp, out var gc, out var gh, out var gl, out var gr, out var fl, out var fr,
                    out var pal, out var par, out var pll, out var plr);
                float k = s.mode == FighterMode.Takedown ? CombatGeometry.Smooth(s.modeTime / Mathf.Max(.1f, s.modeDuration)) : 1f;
                pelvis = Lerp(pelvis, gp, k); chest = Lerp(chest, gc, k); head = Lerp(head, gh, k);
                handL = Lerp(handL, gl, k); handR = Lerp(handR, gr, k);
                footL = fl; footR = fr; plantFeet = false;
                if (k > .5f) { poleArmL = pal; poleArmR = par; poleLegL = pll; poleLegR = plr; }
                kickFoot = -1;
                if (k < 1f && feetInit)
                {
                    footL = Lerp(planted[0], fl, k); footR = Lerp(planted[1], fr, k);
                }
            }
            else if (lying > .001f)
            {
                Vector3 side = CombatGeometry.RightOf(fallDir);
                Vector3 lp = s.pos + fallDir * .62f + up * .13f;
                Vector3 lc = lp + fallDir * .46f + up * .03f;
                Vector3 lh = lc + fallDir * .23f + up * .02f;
                float k = CombatGeometry.Smooth(lying);
                pelvis = Lerp(pelvis, lp, k); chest = Lerp(chest, lc, k); head = Lerp(head, lh, k);
                handL = Lerp(handL, lc - side * .52f + up * -.05f + fallDir * .1f, k);
                handR = Lerp(handR, lc + side * .52f + up * -.05f + fallDir * .1f, k);
                if (feetInit)
                {
                    footL = Lerp(planted[0], s.pos - fallDir * .18f - side * .18f + up * .02f, k);
                    footR = Lerp(planted[1], s.pos - fallDir * .10f + side * .22f + up * .02f, k);
                    plantFeet = k < .02f;
                }
                if (k > .3f) { poleLegL = poleLegR = up; poleArmL = -side + up * .3f; poleArmR = side + up * .3f; }
            }

            // ---- feet
            if (plantFeet) UpdatePlanter(s, dt, out footL, out footR);
            else { planted[0] = footL; planted[1] = footR; stepT[0] = stepT[1] = 1; feetInit = true; }
            if (kickFoot == 0) footL = kickTip; else if (kickFoot == 1) footR = kickTip;

            // hit reaction displaces head and chest
            head += hitOffset; chest += hitOffset * .45f;

            // ---- smoothing (strike tips stay exact so visuals match the hit gate)
            float rate = 1f - Mathf.Exp(-24f * dt);
            if (!smoothInit) { sPelvis = pelvis; sChest = chest; sHead = head; sHandL = handL; sHandR = handR; sFootL = footL; sFootR = footR; smoothInit = true; }
            bool exactL = s.mode == FighterMode.Attack && s.move != null && !s.move.IsKick && CombatGeometry.LimbSide(s, s.move.Limb) < 0;
            bool exactR = s.mode == FighterMode.Attack && s.move != null && !s.move.IsKick && CombatGeometry.LimbSide(s, s.move.Limb) > 0;
            if (groundMode || s.mode == FighterMode.Clinch) { exactL |= s.move != null; exactR |= s.move != null; }
            sPelvis = Lerp(sPelvis, pelvis, rate); sChest = Lerp(sChest, chest, rate); sHead = Lerp(sHead, head, rate);
            sHandL = exactL ? handL : Lerp(sHandL, handL, rate);
            sHandR = exactR ? handR : Lerp(sHandR, handR, rate);
            sFootL = footL; sFootR = footR;

            // the top fighter on the ground kneels over the opponent (faces along the axis); only fighters on their back face up
            bool groundTop = groundMode && ground != null && s.index == ground.top;
            Build(s, o, F, twist, poleArmL, poleArmR, poleLegL, poleLegR, groundMode || lying > .3f, (groundMode && !groundTop) || lying > .3f);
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

        Vector3 FootAt(int i)
        {
            if (stepT[i] >= 1f) return planted[i];
            float t = CombatGeometry.Smooth(stepT[i]);
            return Vector3.Lerp(stepFrom[i], stepTo[i], t) + Vector3.up * (.07f * Mathf.Sin(stepT[i] * Mathf.PI));
        }

        void ClinchTargets(FighterState s, FighterState o, ref Vector3 pelvis, ref Vector3 chest, ref Vector3 head,
            ref Vector3 handL, ref Vector3 handR, ref Vector3 poleL, ref Vector3 poleR, ref int kickFoot, ref Vector3 kickTip)
        {
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            Vector3 oHead = CombatGeometry.HeadCenter(o);
            bool dom = s.role == GrappleRole.Dominant;
            chest += F * .07f; head += F * .06f - up * .04f;
            if (dom)
            {
                Vector3 neck = oHead - o.Forward * .07f - up * .10f;
                handL = neck - o.Right * -.07f; handR = neck + o.Right * -.07f;
                poleL = -up - R * .8f; poleR = -up + R * .8f;
            }
            else
            {
                Vector3 oChest = o.pos + up * 1.30f;
                handL = oChest - o.Right * .17f * -1f + o.Forward * .02f;
                handR = oChest + o.Right * .17f * -1f + o.Forward * .02f;
                poleL = -up - R * .4f; poleR = -up + R * .4f;
            }
            if (s.move != null)
            {
                Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
                float side = CombatGeometry.LimbSide(s, s.move.Limb);
                if (s.move.Path == StrikePath.Knee)
                {
                    kickFoot = side < 0 ? 0 : 1;
                    kickTip = tip - up * .40f - F * .10f;
                }
                else if (side < 0) handL = tip; else handR = tip;
            }
        }

        void GroundTargets(FighterState s, FighterState o, GroundState ground, out Vector3 pelvis, out Vector3 chest, out Vector3 head,
            out Vector3 handL, out Vector3 handR, out Vector3 footL, out Vector3 footR,
            out Vector3 poleArmL, out Vector3 poleArmR, out Vector3 poleLegL, out Vector3 poleLegR)
        {
            var g = ground;
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis);
            bool top = s.index == g.top;
            float breathe = Mathf.Sin(phase * .55f);
            if (!top)
            {
                // bottom: on the back along the axis, head away from the top fighter
                bool cover = s.blockHeld, guard = g.position == GroundPosition.Guard;
                pelvis = s.pos + up * (guard ? .19f : .15f);
                chest = pelvis + axis * .44f + up * (cover ? .15f : .08f + breathe * .01f);
                head = chest + axis * .20f + up * (cover ? .14f : .11f);
                Vector3 topChest = o.pos + up * (guard ? .78f : .86f) + axis * (guard ? .28f : .08f);
                if (cover)
                {
                    // shell: forearms in front of the face, elbows tight
                    handL = head - side * .08f + up * .13f - axis * .10f; handR = head + side * .08f + up * .13f - axis * .10f;
                }
                else if (guard)
                {
                    // closed guard: tying up the head and an arm
                    handL = topChest - side * .16f + up * .06f; handR = topChest + side * .12f + up * .10f + axis * .08f;
                }
                else
                {
                    // under mount: framing on the hips to make space
                    Vector3 topHips = o.pos + up * .38f;
                    handL = topHips - side * .19f + axis * .05f; handR = topHips + side * .19f + axis * .05f;
                }
                if (guard)
                {
                    // legs wrapped round the waist, ankles crossed behind the back
                    Vector3 back = o.pos + up * .42f - axis * .22f;
                    footL = back + side * .05f; footR = back - side * .05f;
                    poleLegL = up * .6f - side; poleLegR = up * .6f + side;
                }
                else
                {
                    // knees up, feet flat on the canvas either side of the top fighter's shins
                    footL = pelvis - axis * .52f - side * .24f; footR = pelvis - axis * .52f + side * .24f;
                    footL.y = .03f; footR.y = .03f;
                    poleLegL = up - side * .25f; poleLegR = up + side * .25f;
                }
                poleArmL = -side - up * .3f; poleArmR = side - up * .3f;
                if (s.move != null)
                {
                    Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
                    if (CombatGeometry.LimbSide(s, s.move.Limb) < 0) handL = tip; else handR = tip;
                }
            }
            else
            {
                bool mount = g.position == GroundPosition.Mount;
                Vector3 botChest = o.pos + up * .22f + axis * .44f;
                if (mount)
                {
                    // sitting on the hips, chest up, knees on the canvas beside the ribs, shins back along the mat
                    pelvis = s.pos + up * (.40f + breathe * .01f);
                    chest = pelvis + axis * .12f + up * .45f;
                    head = chest + axis * .09f + up * .15f;
                    handL = chest + axis * .26f - side * .13f + up * .02f; handR = chest + axis * .26f + side * .13f + up * .02f;
                    footL = s.pos - axis * .36f - side * .30f; footR = s.pos - axis * .36f + side * .30f;
                    poleLegL = axis * .8f - up * .5f - side * .7f; poleLegR = axis * .8f - up * .5f + side * .7f;
                }
                else
                {
                    // in the guard: kneeling, hips over the knees, chest leaning in over the opponent's body
                    pelvis = s.pos + up * (.50f + breathe * .01f) - axis * .04f;
                    chest = pelvis + axis * .30f + up * .32f;
                    head = chest + axis * .16f + up * .08f;
                    handL = botChest - side * .17f + up * .05f; handR = botChest + side * .17f + up * .05f;
                    footL = s.pos - axis * .44f - side * .14f; footR = s.pos - axis * .44f + side * .14f;
                    poleLegL = axis - up * .6f - side * .25f; poleLegR = axis - up * .6f + side * .25f;
                }
                footL.y = .03f; footR.y = .03f;
                poleArmL = -up - side * .5f; poleArmR = -up + side * .5f;
                if (s.move != null)
                {
                    Vector3 tip = CombatGeometry.StrikeTip(s, s.moveTime);
                    if (CombatGeometry.LimbSide(s, s.move.Limb) < 0) handL = tip; else handR = tip;
                    if (s.move.Path == StrikePath.GroundElbow) { poleArmL = up + side * -.3f; poleArmR = up + side * .3f; }
                }
            }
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
            if (Vector3.ProjectOnPlane(facing, spineUp).sqrMagnitude < 1e-4f) facing = Vector3.ProjectOnPlane(F, spineUp);
            if (facing.sqrMagnitude < 1e-4f) facing = F;
            p.pelvisRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, spineUp).normalized, spineUp);
            Vector3 chestFwd = Quaternion.AngleAxis(twist, spineUp) * Vector3.ProjectOnPlane(facing, spineUp).normalized;
            p.chestRot = Quaternion.LookRotation(chestFwd, spineUp);
            p.chest = sPelvis + spineUp * P.spine;
            // keep the measured spine length but follow the solved chest direction
            Vector3 chestRight = p.chestRot * Vector3.right;
            p.shoulderL = p.chest - chestRight * P.shoulderHalf;
            p.shoulderR = p.chest + chestRight * P.shoulderHalf;
            Vector3 headDir = sHead - p.chest;
            if (headDir.sqrMagnitude < 1e-4f) headDir = spineUp;
            p.neck = p.chest + headDir.normalized * P.neck;
            p.head = p.neck + headDir.normalized * (Mathf.Max(.10f, headDir.magnitude - P.neck));
            Vector3 look = (faceUp || !horizontal ? CombatGeometry.HeadCenter(o) : o.pos + up * .25f + (o.pos - s.pos).normalized * .55f) - p.head;
            if (faceUp || look.sqrMagnitude < 1e-4f) look = chestFwd;
            p.headRot = Quaternion.LookRotation(look.normalized, headDir.normalized);

            Vector3 pelvisRight = p.pelvisRot * Vector3.right;
            p.hipL = sPelvis - pelvisRight * P.hipHalf;
            p.hipR = sPelvis + pelvisRight * P.hipHalf;

            // legs: if a planted foot is out of reach, lower the pelvis instead of stretching the leg
            Vector3 ankleL = sFootL + up * .06f, ankleR = sFootR + up * .06f;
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

            Vector3 handL = sHandL, handR = sHandR;
            p.elbowL = SolveIK(p.shoulderL, ref handL, P.upperArm, P.foreArm, poleArmL);
            p.elbowR = SolveIK(p.shoulderR, ref handR, P.upperArm, P.foreArm, poleArmR);
            p.handL = handL; p.handR = handR;
        }
    }
}
