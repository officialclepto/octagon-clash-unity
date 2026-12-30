using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 012 ground poses: side control, the change from one position to the next, the wall-walk up the fence, on the back with the feet up
    /// (and the up-kick), and the arm-triangle and the americana. Half guard is Build 007's guard with one leg past (PoseSolver.Ground).
    ///
    /// Side control: the top fighter kneels beside the other one's chest, across him, knees tight to the ribs and the hip, chest on chest with an
    /// arm under the head and a hand at the far hip; to strike he comes up on his knees and posts a hand on the chest, and the knee to the body comes
    /// in from the hip side. Underneath he lies flat, a forearm framing on the neck and a hand on the hip, knees up to shrimp away. A pass or an
    /// escape is drawn from the old position into the new one, the top fighter coming up off his knees as he steps round. Up the fence: he sits up
    /// with his back on it, plants his feet and slides up it while the other one comes up with him, ending chest to chest. On the back with the
    /// other one standing: shoulders on the mat, chin in, hands up, the feet up toward him; the up-kick chambers the knee, lifts the hips off the
    /// mat and drives the foot into whatever is there. Americana: from side control the far arm bent with the hand by the head, held down by the
    /// wrist with the other arm under the elbow, the hand slid toward the hips. Arm-triangle: the near arm pushed across the face, the head down
    /// on it, the arms locked round head and arm, the hips dropped out wide. Technique only, from how these are done in real fights; nothing copied.
    ///
    /// As everywhere on the mat both posers build the shared points from the simulation alone, so the bodies meet.
    /// </summary>
    public sealed partial class FighterPoser
    {
        /// <summary>Seconds a change of position takes on screen (a pass, an escape a step back).</summary>
        public const float ShiftSeconds = .55f;

        float legRoot = -1f; // legs from the hip bone (0, lying) or from the leg joints (1, standing); below 0 as the mode says
        int faceUpOv = -1;   // lying face up (1) or not (0) whatever the mode says; -1 as the mode says
        bool flatOv;         // a body on the mat outside the ground modes (on the back with the feet up)
        Vector3 levelHips;   // the hips stay level along this (zero: they turn with the spine)

        struct Extras { public bool look, feet, hasFront; public Vector3 lookAt, front, fwdL, fwdR, upL, upR; public float twist; }

        Extras SaveExtras() => new Extras
        {
            look = hasLook, feet = hasFootPose, hasFront = hasFront, lookAt = lookAt, front = front,
            fwdL = footFwdOvL, fwdR = footFwdOvR, upL = footUpOvL, upR = footUpOvR, twist = groundTwist
        };

        void BlendExtras(in Extras a, in Extras b, float k)
        {
            hasLook = a.look || b.look;
            lookAt = Vector3.Lerp(a.look ? a.lookAt : b.lookAt, b.look ? b.lookAt : a.lookAt, k);
            if (a.feet && b.feet)
            {
                hasFootPose = true;
                footFwdOvL = Vector3.Slerp(a.fwdL, b.fwdL, k); footFwdOvR = Vector3.Slerp(a.fwdR, b.fwdR, k);
                footUpOvL = Vector3.Slerp(a.upL, b.upL, k); footUpOvR = Vector3.Slerp(a.upR, b.upR, k);
            }
            else
            {
                var w = k < .5f ? a : b;
                hasFootPose = w.feet; footFwdOvL = w.fwdL; footFwdOvR = w.fwdR; footUpOvL = w.upL; footUpOvR = w.upR;
            }
            if (a.hasFront && b.hasFront) { hasFront = true; front = Vector3.Slerp(a.front, b.front, k); }
            else { var w = k < .5f ? a : b; hasFront = w.hasFront; front = w.front; }
            groundTwist = Mathf.Lerp(a.twist, b.twist, k);
        }

        /// <summary>Which way the top fighter's front faces in a position: along the other one in the guard, the half guard and the mount, across him
        /// and down onto him in side control.</summary>
        static Vector3 TopFront(GroundState g, GroundPosition p) =>
            p == GroundPosition.SideControl ? (-CombatGeometry.RightOf(g.axis) * g.side - Vector3.up * .8f).normalized : g.axis;

        /// <summary>The pose for where the pair is on the mat; for a moment after a pass or an escape it is drawn from the old position into the new one.</summary>
        Limbs PositionTargets(FighterState s, FighterState o, GroundState g, Vector3 B, float dt)
        {
            bool isTop = s.index == g.top;
            var now = PoseOf(s, o, g, B, dt, g.position);
            float t = g.posTime >= 0f ? (g.timer - g.posTime) / ShiftSeconds : 1f;
            bool drawn = t < 1f && g.was != g.position && g.was != GroundPosition.Back && g.position != GroundPosition.Back
                         && g.was != GroundPosition.WallWalk && g.position != GroundPosition.WallWalk
                         && !(g.was == GroundPosition.Guard && g.position == GroundPosition.Mount); // Build 007 draws the pass from the guard to the mount itself
            if (!drawn) return now;
            if (isTop && !hasFront) { hasFront = true; front = TopFront(g, g.position); }
            var nowX = SaveExtras();
            var from = PoseOf(s, o, g, B, dt, g.was);
            if (isTop && !hasFront) { hasFront = true; front = TopFront(g, g.was); }
            var fromX = SaveExtras();
            float k = CombatGeometry.Smooth(Mathf.Clamp01(t)), arc = Mathf.Sin(k * Mathf.PI), sc = s.Scale;
            var L = Limbs.Lerp(from, now, k);
            Vector3 up = Vector3.up;
            if (isTop)
            {
                // he comes up off his knees as he steps round (a pass) or is pushed off (an escape)
                L.pelvis += up * (.10f * arc * sc); L.chest += up * (.06f * arc * sc);
                L.footL += up * (.10f * arc * sc); L.footR += up * (.10f * arc * sc);
            }
            else
            {
                // underneath the knees come in and the hips turn as he makes the space, or as he is passed
                L.pelvis += up * (.04f * arc * sc);
                L.footL += up * (.12f * arc * sc); L.footR += up * (.12f * arc * sc);
            }
            BlendExtras(fromX, nowX, k);
            return L;
        }

        /// <summary>One position's pose (it sets the look, the feet and the front as the ground layouts do).</summary>
        Limbs PoseOf(FighterState s, FighterState o, GroundState g, Vector3 B, float dt, GroundPosition p)
        {
            hasFront = false;
            if (p == GroundPosition.SideControl) return SideControlPose(s, o, g, B);
            var L = new Limbs();
            float mount = p == GroundPosition.Mount ? (g.position == GroundPosition.Mount && g.was == GroundPosition.Guard ? -1f : 1f) : 0f;
            GroundLayout(s, o, g, B, dt, out L.pelvis, out L.chest, out L.head, out L.handL, out L.handR, out L.footL, out L.footR,
                out L.poleArmL, out L.poleArmR, out L.poleLegL, out L.poleLegR, mount, p == GroundPosition.HalfGuard ? 1f : 0f);
            return L;
        }

        // ------------------------------------------------------------------ side control

        struct SideBodies { public BottomBody b; public Vector3 tP, tC, tH, tRest, dL, dR, kL, kR; public float twist, posture; }

        /// <summary>Both bodies in side control, worked out the same way in both posers: flat underneath (shrimping away from him when he works to
        /// escape), across him on top, chest on chest, or up on the knees to strike.</summary>
        static SideBodies SideOf(GroundState g, FighterState top, FighterState bot, Vector3 B, in Proportions PT)
        {
            float spineT = PT.spine, shoulderHalf = PT.shoulderHalf;
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), S = side * g.side, F = -S, R = axis * g.side;
            float sb = bot.Scale, st = top.Scale, cover = bot.blockHeld ? 1f : 0f;
            var w = new SideBodies();
            BackOf(bot.def, out float bh, out float bc);
            var b = new BottomBody();
            b.pelvis = B + up * (bh * sb) - axis * (.02f * sb);
            b.chest = B + axis * (.39f * sb) + up * ((bc + cover * .02f) * sb);
            b.head = b.chest + axis * (.19f * sb) + up * ((.09f + cover * .04f) * sb) + S * (.03f * sb); // turned a little toward him
            if (g.effort > 0f)
            {
                // the shrimp: hips out away from him onto the side, to put a knee back in
                float e = CombatGeometry.Smooth(g.effort);
                b.pelvis -= S * (.13f * e * sb); b.pelvis += up * (.03f * e * sb); b.chest -= S * (.03f * e * sb);
            }
            b.ribs = Vector3.Lerp(b.pelvis, b.chest, .55f) + up * (.09f * sb);
            w.b = b;

            bool knee = top.move != null && top.move.Path == StrikePath.Knee;
            float posture = knee ? .45f : PostureUp(g, top);
            Vector3 seat = B + axis * .20f + S * .46f; // the simulation's spot (FightSim.TopSpot)
            Vector3 pUp = seat + up * (.48f * st), pDown = seat + S * (.02f * st) + up * (.34f * st);
            w.tP = Vector3.Lerp(pDown, pUp, posture);
            w.tRest = w.tP; // the knees stay where they are planted while a strike carries the hips
            Vector3 cDown = b.chest + S * (.08f * sb) - axis * (.02f * sb) + up * (.24f * st), cUp = w.tP + up * (.40f * st) - S * (.14f * st);
            w.tC = Vector3.Lerp(cDown, cUp, posture);
            if (top.move != null && top.role == GrappleRole.Top && !knee)
            {
                // the strike drives the body down onto it, as from the guard
                StrikePhase(top, out float cock, out float drive, out float rec);
                float hs = top.strikeHand != 0 ? top.strikeHand : 1f;
                Vector3 hsW = R * hs;
                bool elbow = top.move.Path == StrikePath.GroundElbow;
                Vector3 target = elbow ? b.head + up * (.09f * sb) + S * (.02f * sb) : top.strikeBody ? b.ribs + S * (.10f * sb) : b.head + up * (.07f * sb) + S * (.03f * sb);
                Vector3 wantShoulder = elbow ? target + up * (.24f * st) + S * (.08f * st) : target + up * (.40f * st) + S * (.22f * st);
                Vector3 chestHit = wantShoulder - hsW * shoulderHalf;
                float lean = drive * (1f - rec);
                Vector3 delta = (chestHit - w.tC) * lean;
                w.tC += delta + up * (.05f * st * cock * (1f - drive));
                // the hips follow the shot toward his head and down, but not over onto him (the knees come with them: the near thigh went into his body)
                Vector3 dp = delta * (elbow ? .55f : .35f);
                float onto = Vector3.Dot(dp, F);
                if (onto > .03f * st) dp -= F * (onto - .03f * st);
                // nor far along him: the knees stay planted, and the hips go only as far as the thighs let them (22 cm toward his head folded the
                // head-side knee into the mat)
                float along = Vector3.Dot(dp, R), most = .08f * st;
                if (Mathf.Abs(along) > most) dp -= R * (along - Mathf.Sign(along) * most);
                w.tP += dp;
                w.twist = hs * (20f * cock * (1f - drive) - 15f * drive) * (1f - rec);
            }
            // the knees stay planted where the hips at rest put them (up on the knees the thighs hang under the hips; chest down they reach out, so
            // they spread along him, by his hip and his shoulder, rather than into him). A strike carries the hips forward over them, but only as
            // low as those knees let them: dropped lower, the legs folded through the mat.
            {
                float T = PT.thigh, kneeUp = .064f * st;
                float hk = Mathf.Clamp01((w.tRest.y - .32f * st) / (.16f * st)), fw = Mathf.Lerp(.50f, .70f, hk), rw = Mathf.Lerp(.86f, .71f, hk);
                w.dL = (F * fw - R * rw).normalized; w.dR = (F * fw + R * rw).normalized;
                Vector3 Knee(Vector3 hip, Vector3 dir)
                {
                    float dy = Mathf.Clamp(hip.y - kneeUp, 0f, T * .985f);
                    return CombatGeometry.Flat(hip) + CombatGeometry.Flat(dir).normalized * Mathf.Sqrt(T * T - dy * dy) + up * kneeUp;
                }
                Vector3 kL = Knee(w.tRest - R * PT.hipHalf, w.dL), kR = Knee(w.tRest + R * PT.hipHalf, w.dR);
                w.kL = kL; w.kR = kR;
                float Over(Vector3 h, Vector3 k) => kneeUp + Mathf.Sqrt(Mathf.Max(.09f * T * T, T * T - CombatGeometry.Flat(h - k).sqrMagnitude));
                // the nearer knee sets the height (the other leg reaches a little straighter); halfway between, the nearer one folded under
                if (!knee) w.tP.y = Mathf.Max(w.tP.y, Mathf.Max(Over(w.tP - R * PT.hipHalf, kL), Over(w.tP + R * PT.hipHalf, kR)));
            }
            // keep the spine its length: the chest where the body can put it
            Vector3 spine = w.tC - w.tP;
            if (spine.sqrMagnitude > 1e-6f) w.tC = w.tP + spine.normalized * spineT;
            w.tH = w.tC + Vector3.Lerp(F * .18f + up * .05f, up * .16f + F * .07f, posture) * st;
            w.posture = posture;
            return w;
        }

        Limbs SideControlPose(FighterState s, FighterState o, GroundState g, Vector3 B)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), S = side * g.side, F = -S, R = axis * g.side;
            bool isTop = s.index == g.top;
            var topF = isTop ? s : o; var botF = isTop ? o : s;
            float sb = botF.Scale, st = topF.Scale, sc = s.Scale;
            var PT = isTop ? P : rival != null ? rival.P : Proportions.Default(st);
            var w = SideOf(g, topF, botF, B, PT);
            var b = w.b;
            var L = new Limbs();
            hasLook = true; hasFootPose = true; groundTwist = 0f;
            if (isTop)
            {
                L.pelvis = w.tP; L.chest = w.tC; L.head = w.tH;
                groundTwist = w.twist;
                levelHips = R; // on his knees the hips stay level as he leans along him to strike (they rolled with the spine, and a knee went into the mat)
                hasFront = true; front = TopFront(g, GroundPosition.SideControl);
                // leaning in: an arm under his head and a hand at his far hip; up on the knees: both hands posted on him
                Vector3 underHead = b.head - S * (.10f * sb) + up * (.03f * sb) + axis * (.02f * sb);
                Vector3 farHip = B - S * (.20f * sb) + up * (.08f * sb) + axis * (.04f * sb);
                Vector3 postHead = b.chest + up * (.19f * sb) + axis * (.10f * sb) + S * (.04f * sb), postHip = b.chest + up * (.17f * sb) - axis * (.14f * sb) + S * (.04f * sb);
                Vector3 headHand = Vector3.Lerp(underHead, postHead, w.posture), hipHand = Vector3.Lerp(farHip, postHip, w.posture);
                bool rightToHead = g.side > 0; // his right points at the head when g.side is +1
                L.handR = rightToHead ? headHand : hipHand; L.handL = rightToHead ? hipHand : headHand;
                Vector3 poleHead = up * .3f + axis * .8f + S * .2f, poleHip = up * .3f - axis * .8f + S * .2f;
                L.poleArmR = rightToHead ? poleHead : poleHip; L.poleArmL = rightToHead ? poleHip : poleHead;
                if (s.move != null && s.move.Path != StrikePath.Knee)
                {
                    StrikePhase(s, out float cock, out float drive, out float rec);
                    float hs = s.strikeHand != 0 ? s.strikeHand : 1f;
                    Vector3 hsW = R * hs, shoulder = w.tC + hsW * P.shoulderHalf;
                    bool elbow = s.move.Path == StrikePath.GroundElbow;
                    Vector3 rest = hs < 0 ? L.handL : L.handR;
                    Vector3 pin = b.chest + up * (.19f * sb) - hsW * (.08f * sb) + S * (.06f * sb); // the other hand holds him down
                    Vector3 hand, pole;
                    if (!elbow)
                    {
                        Vector3 target = s.strikeBody ? b.ribs + S * (.10f * sb) : b.head + up * (.07f * sb) + S * (.03f * sb);
                        Vector3 cocked = shoulder + up * (.18f * sc) + S * (.06f * sc) + hsW * (.05f * sc);
                        Vector3 ctrl = Vector3.Lerp(cocked, target, .4f) + up * (.08f * sc);
                        hand = Vector3.Lerp(Vector3.Lerp(rest, cocked, cock), Bezier(cocked, ctrl, target, drive), drive > 0f ? 1f : 0f);
                        hand = Vector3.Lerp(hand, rest, rec);
                        pole = up * .4f + hsW * .9f + S * .3f;
                    }
                    else
                    {
                        Vector3 target = b.head + up * (.09f * sb) + S * (.02f * sb);
                        Vector3 high = shoulder + up * (.26f * sc) + hsW * (.12f * sc) + S * (.02f * sc);
                        Vector3 tip = Vector3.Lerp(Vector3.Lerp(shoulder + hsW * (.20f * sc) - up * (.10f * sc), high, cock), target, drive);
                        Vector3 folded = shoulder + up * (.10f * sc) + F * (.05f * sc) - hsW * (.03f * sc);
                        hand = Vector3.Lerp(Vector3.Lerp(rest, folded, Mathf.Max(cock, drive)), rest, rec);
                        pole = Vector3.Lerp(tip - shoulder, S * .4f + hsW * .8f - up * .2f, rec);
                    }
                    if (hs < 0) { L.handL = hand; L.poleArmL = pole; L.handR = Vector3.Lerp(L.handR, pin, 1f - rec); }
                    else { L.handR = hand; L.poleArmR = pole; L.handL = Vector3.Lerp(L.handL, pin, 1f - rec); }
                }
                // knees down tight to his side, toes tucked behind
                Vector3 dL = w.dL, dR = w.dR; // (SideOf)
                KneelLegs(w.tRest, R, dL, dR, F, .064f * sc, .10f * sc, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR);
                // the knees bend toward where they are planted, from where the hips are now (a strike moves the hips: bent from the hips at rest,
                // the legs folded through the mat)
                L.poleLegL = w.kL - (w.tP - R * P.hipHalf + L.footL + up * .06f) * .5f; L.poleLegR = w.kR - (w.tP + R * P.hipHalf + L.footR + up * .06f) * .5f;
                footFwdOvL = footFwdOvR = (-up * .70f + S * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f - S * .70f).normalized;
                if (s.move != null && s.move.Path == StrikePath.Knee)
                {
                    // the knee to the body: the knee on his hip side comes off the mat, back and up, and drives into the ribs
                    StrikePhase(s, out float cock, out float drive, out float rec);
                    float leg = g.side > 0 ? -1f : 1f; // his left knee is toward the hips when his right points at the head
                    Vector3 hip = w.tP + R * (leg * P.hipHalf);
                    Vector3 restFoot = leg < 0 ? L.footL : L.footR, restKnee = (leg < 0 ? L.poleLegL : L.poleLegR);
                    Vector3 kneeRest = hip + (leg < 0 ? dL : dR) * (P.thigh * .75f); kneeRest.y = .064f * sc;
                    Vector3 kneeCocked = hip + S * (.10f * sc) - up * (.12f * sc) + R * (leg * .04f * sc); kneeCocked.y = Mathf.Max(kneeCocked.y, .16f * sc);
                    Vector3 target = b.ribs + S * (.16f * sb) - axis * (.08f * sb) - up * (.04f * sb);
                    Vector3 kneeAt = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(kneeRest, kneeCocked, cock), target, drive), kneeRest, rec);
                    // reach: the thigh from the hip
                    Vector3 th = kneeAt - hip; if (th.magnitude > P.thigh * .98f) kneeAt = hip + th.normalized * (P.thigh * .98f);
                    Vector3 ankle = CombatGeometry.Flat(kneeAt) + S * (.36f * sc) + up * Mathf.Max(.09f * sc, kneeAt.y - .14f * sc);
                    Vector3 foot = Vector3.Lerp(ankle - up * .06f, restFoot, rec), pole = kneeAt - (hip + ankle) * .5f;
                    if (leg < 0) { L.footL = foot; L.poleLegL = Vector3.Lerp(pole, restKnee, rec); } else { L.footR = foot; L.poleLegR = Vector3.Lerp(pole, restKnee, rec); }
                    // both hands on him for the base
                    Vector3 onChest = b.chest + up * (.19f * sb) + S * (.05f * sb), onHip = B + up * (.16f * sb) + S * (.02f * sb);
                    float hold = Mathf.Max(cock, drive) * (1f - rec);
                    L.handR = Vector3.Lerp(L.handR, g.side > 0 ? onChest : onHip, hold); L.handL = Vector3.Lerp(L.handL, g.side > 0 ? onHip : onChest, hold);
                }
                lookAt = b.head;
                return L;
            }

            // ---------------- underneath
            L.pelvis = b.pelvis; L.chest = b.chest; L.head = b.head;
            if (hitAge < .55f && !s.lastHitBlocked && s.lastHitLevel == StrikeLevel.Head)
                L.head -= up * (.10f * sc * CombatGeometry.Smooth(Mathf.Clamp01(hitAge / .06f)) * (1f - CombatGeometry.Smooth(Mathf.Clamp01((hitAge - .10f) / .42f))));
            Vector3 Lft = side; // face up with the head along +axis: his left is +side
            // frames: the near hand on his hip, the far forearm across on his neck
            Vector3 nearHand = w.tP + F * (.12f * st) - up * (.06f * st) - axis * (.02f * st);
            Vector3 farHand = Vector3.Lerp(w.tC, w.tH, .45f) - up * (.05f * st) + S * (.02f * st);
            bool leftNear = g.side > 0; // his left is on +side
            L.handL = leftNear ? nearHand : farHand; L.handR = leftNear ? farHand : nearHand;
            // the near elbow tucked in along his side toward the hips (out to the side it went through the thigh by his shoulder)
            Vector3 poleNear = -up * .15f + S * .25f - axis * .80f, poleFar = up * .4f - S * .4f + axis * .3f;
            L.poleArmL = leftNear ? poleNear : poleFar; L.poleArmR = leftNear ? poleFar : poleNear;
            if (s.blockHeld)
            {
                L.handL = b.head + up * (.15f * sc) + Lft * (.06f * sc) - axis * (.04f * sc);
                L.handR = b.head + up * (.15f * sc) - Lft * (.06f * sc) - axis * (.04f * sc);
                L.poleArmL = -axis * .6f + up * .3f + Lft * .4f; L.poleArmR = -axis * .6f + up * .3f - Lft * .4f;
            }
            else if (topF.move != null)
            {
                StrikePhase(topF, out float tc, out float td, out float tr);
                bool kneeIn = topF.move.Path == StrikePath.Knee;
                float flinch = Mathf.Max(tc, td) * (1f - tr) * (kneeIn ? 1f : .5f);
                if (kneeIn)
                {
                    // the knee comes to the ribs: the near arm comes up across the face, off them (tucked there, the shin went through the arm; lifted
                    // toward his head, it went into the thigh by his shoulder)
                    Vector3 lift = up * .4f + axis * .1f - S * .7f;
                    if (leftNear) L.poleArmL = Vector3.Lerp(L.poleArmL, lift, flinch); else L.poleArmR = Vector3.Lerp(L.poleArmR, lift, flinch);
                }
                Vector3 face = b.head + up * (.16f * sc) - axis * (.06f * sc);
                L.handL = Vector3.Lerp(L.handL, face + Lft * (.09f * sc), flinch); L.handR = Vector3.Lerp(L.handR, face - Lft * (.09f * sc), flinch);
            }
            // knees up, feet planted to shrimp; making the space the near knee comes in toward him
            L.footL = B - axis * (.46f * sc) + Lft * (.17f * sc); L.footR = B - axis * (.46f * sc) - Lft * (.17f * sc);
            if (g.effort > 0f)
            {
                float e = CombatGeometry.Smooth(g.effort);
                L.footL -= S * (.08f * e * sc); L.footR -= S * (.08f * e * sc);
            }
            L.footL.y = L.footR.y = .04f;
            float inK = .08f + (g.effort > 0f ? .3f * CombatGeometry.Smooth(g.effort) : 0f); // the near knee comes in toward him to make the space
            L.poleLegL = up + Lft * .25f + S * inK; L.poleLegR = up - Lft * .25f + S * inK;
            footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
            lookAt = w.tH;
            if (hitAge < .45f && !s.lastHitBlocked && s.lastHitLevel == StrikeLevel.Head)
            {
                float snap = 1f - CombatGeometry.Smooth(hitAge / .45f);
                lookAt = Vector3.Lerp(lookAt, b.head - S * .8f + up * .1f, snap);
            }
            return L;
        }

        // ------------------------------------------------------------------ up the fence

        struct WallBodies { public Vector3 tP, tC, tH, bP, bC, bH; public float sit, rise; }

        /// <summary>Both bodies on the way up the fence (k 0..1 of FightSim.WallWalkSeconds): he sits up with his back on it, then slides up it; the
        /// other one kneels up in front of him, then stands with him, chest to chest.</summary>
        static WallBodies WallOf(GroundState g, FighterState top, FighterState bot, in Proportions PT, in Proportions PB, float k)
        {
            Vector3 up = Vector3.up, n = g.fence;
            var w = new WallBodies();
            w.sit = CombatGeometry.Smooth(k / .35f); w.rise = CombatGeometry.Smooth((k - .30f) / .70f);
            float sb = bot.Scale, st = top.Scale;
            BackOf(bot.def, out float bh, out float bc);
            w.bP = bot.pos + up * Mathf.Lerp(Mathf.Lerp((bh + .015f) * sb, .15f * sb, w.sit), PB.pelvisHeight * .95f, w.rise);
            Vector3 lie = (g.axis * .39f + up * (bc - bh)).normalized, sat = (up * .85f + n * .40f).normalized, stood = (up + n * .05f).normalized;
            w.bC = w.bP + Vector3.Slerp(lie, Vector3.Slerp(sat, stood, w.rise), w.sit) * PB.spine;
            w.bH = w.bC + Vector3.Slerp(g.axis * .19f + up * .09f, up * .17f - n * .03f, w.sit) * sb;
            w.tP = top.pos + up * Mathf.Lerp(.47f * st, PT.pelvisHeight * .93f, w.rise);
            w.tC = w.tP + Vector3.Slerp((up * .92f + n * .40f).normalized, (up * .93f + n * .34f).normalized, w.rise) * PT.spine;
            w.tH = w.tC + (up * .15f + n * .05f) * st + CombatGeometry.RightOf(n) * (.09f * w.rise * st); // ear to ear, once they are up
            return w;
        }

        /// <summary>Build 017: how far up the fence they were when it ended (a back take turns him from there).</summary>
        float wallKAt;

        Limbs WallWalkTargets(FighterState s, FighterState o, GroundState g, float kAt = -1f)
        {
            Vector3 up = Vector3.up, n = g.fence;
            bool isTop = s.index == g.top;
            var topF = isTop ? s : o; var botF = isTop ? o : s;
            var PO = rival != null ? rival.P : Proportions.Default(o.Scale);
            float k = kAt >= 0f ? kAt : Mathf.Clamp01((g.timer - g.posTime) / FightSim.WallWalkSeconds), sc = s.Scale;
            if (kAt < 0f) wallKAt = k;
            var w = WallOf(g, topF, botF, isTop ? P : PO, isTop ? PO : P, k);
            var L = new Limbs();
            hasLook = true; hasFootPose = true; groundTwist = 0f;
            legRoot = w.rise;
            if (!isTop)
            {
                Vector3 R = CombatGeometry.RightOf(-n); // he faces in, away from the fence
                L.pelvis = w.bP; L.chest = w.bC; L.head = w.bH;
                faceUpOv = w.sit < .5f ? 1 : 0;
                hasFront = true; front = Vector3.Slerp(up, -n, w.sit);
                // a hand posts on the mat by the hip to push up, the other on his head; up on the feet both fight for the underhooks
                Vector3 post = w.bP + R * (.30f * sc) + n * (.04f * sc); post.y = .04f;
                Vector3 onHead = w.tH + n * (.10f * sc) - R * (.04f * sc) - up * (.02f * sc);
                Vector3 hookL = w.tC - R * (.22f * sc) + up * (.02f * sc) + n * (.06f * sc), hookR = w.tC + R * (.22f * sc) + up * (.02f * sc) + n * (.06f * sc);
                Vector3 lyingL = w.bC + up * (.24f * sc) - g.axis * (.10f * sc) + CombatGeometry.RightOf(g.axis) * (.12f * sc);
                Vector3 lyingR = w.bC + up * (.24f * sc) - g.axis * (.10f * sc) - CombatGeometry.RightOf(g.axis) * (.12f * sc);
                L.handR = Vector3.Lerp(Vector3.Lerp(lyingR, post, w.sit), hookR, w.rise);
                L.handL = Vector3.Lerp(Vector3.Lerp(lyingL, onHead, w.sit), hookL, w.rise);
                L.poleArmR = Vector3.Lerp(-up + R * .5f, R - up * .3f, w.rise); L.poleArmL = Vector3.Lerp(-up - R * .5f + n * .2f, -R - up * .3f, w.rise);
                // the feet: round his waist, planted in front to slide up, then under him one after the other
                Vector3 waist = w.tP - n * (.12f * sc);
                Vector3 inL = waist - R * (.06f * sc) + up * (.02f * sc), inR = waist + R * (.06f * sc) - up * (.02f * sc);
                // planted close to the seat and wide, outside his knees (in front at 0.5 m they were under his knees, and he kneels 0.56 m out);
                // on the mat flat: the ankle at this body's own height over the sole
                Vector3 plantL = botF.pos - n * (.36f * sc) - R * (.27f * sc), plantR = botF.pos - n * (.33f * sc) + R * (.27f * sc);
                plantL.y = plantR.y = Mathf.Max(.035f, (P.ankle - .06f) * (1f - w.rise) + .015f);
                Vector3 underL = botF.pos - n * (.10f * sc) - R * (.14f * sc), underR = botF.pos - n * (.16f * sc) + R * (.14f * sc);
                underL.y = underR.y = 0f;
                float stepL = CombatGeometry.Smooth((w.rise - .15f) / .45f), stepR = CombatGeometry.Smooth((w.rise - .45f) / .45f);
                // out of the guard round his sides, not through him
                Vector3 viaL = Vector3.Lerp(inL, plantL, .5f) - R * (.30f * sc) + up * (.10f * sc), viaR = Vector3.Lerp(inR, plantR, .5f) + R * (.30f * sc) + up * (.10f * sc);
                L.footL = Vector3.Lerp(Bezier(inL, viaL, plantL, w.sit), underL, stepL) + up * (.07f * Mathf.Sin(stepL * Mathf.PI));
                L.footR = Vector3.Lerp(Bezier(inR, viaR, plantR, w.sit), underR, stepR) + up * (.07f * Mathf.Sin(stepR * Mathf.PI));
                L.poleLegL = Vector3.Lerp(Vector3.Lerp(up * .6f - R, up - n * .6f - R * .2f, w.sit), -n + up * .1f, w.rise);
                L.poleLegR = Vector3.Lerp(Vector3.Lerp(up * .6f + R, up - n * .6f + R * .2f, w.sit), -n + up * .1f, w.rise);
                footFwdOvL = footFwdOvR = Vector3.Slerp(-g.axis, -n, w.sit).normalized; footUpOvL = footUpOvR = up;
                hasFootPose = w.sit > .3f;
                lookAt = w.tH;
                return L;
            }
            {
                Vector3 R = CombatGeometry.RightOf(n); // he faces the fence
                L.pelvis = w.tP; L.chest = w.tC; L.head = w.tH;
                faceUpOv = 0;
                // hands on his knees while he sits, then round his waist (the body lock) as they come up
                Vector3 kneeL = w.bP - n * (.30f * sc) + R * (.14f * sc) + up * (.30f * sc), kneeR = w.bP - n * (.30f * sc) - R * (.14f * sc) + up * (.30f * sc);
                Vector3 lockL = w.bP + n * (.10f * sc) - R * (.08f * sc) + up * (.12f * sc), lockR = w.bP + n * (.10f * sc) + R * (.08f * sc) + up * (.12f * sc);
                L.handL = Vector3.Lerp(Vector3.Lerp(w.tC + n * (.30f * sc) - R * (.15f * sc), kneeL, w.sit), lockL, w.rise);
                L.handR = Vector3.Lerp(Vector3.Lerp(w.tC + n * (.30f * sc) + R * (.15f * sc), kneeR, w.sit), lockR, w.rise);
                L.poleArmL = -R * .8f - up * .2f; L.poleArmR = R * .8f - up * .2f;
                // kneeling up, then on his feet, the right one first
                KneelLegs(w.tP, R, n * .65f - R * .76f, n * .65f + R * .76f, n, .064f * sc, .10f * sc, out Vector3 kfL, out Vector3 kfR, out Vector3 kpL, out Vector3 kpR);
                Vector3 standL = topF.pos - R * (.16f * sc) - n * (.22f * sc), standR = topF.pos + R * (.16f * sc) + n * (.02f * sc);
                standL.y = standR.y = 0f;
                float stepR = CombatGeometry.Smooth((w.rise - .10f) / .45f), stepL = CombatGeometry.Smooth((w.rise - .40f) / .45f);
                L.footL = Vector3.Lerp(kfL, standL, stepL) + up * (.08f * Mathf.Sin(stepL * Mathf.PI));
                L.footR = Vector3.Lerp(kfR, standR, stepR) + up * (.08f * Mathf.Sin(stepR * Mathf.PI));
                L.poleLegL = Vector3.Lerp(kpL, n + up * .1f, stepL); L.poleLegR = Vector3.Lerp(kpR, n + up * .1f, stepR);
                Vector3 toes = (-up * .70f - n * .714f).normalized, instep = (-up * .714f + n * .70f).normalized;
                footFwdOvL = Vector3.Slerp(toes, n, stepL); footFwdOvR = Vector3.Slerp(toes, n, stepR);
                footUpOvL = Vector3.Slerp(instep, up, stepL); footUpOvR = Vector3.Slerp(instep, up, stepR);
                lookAt = w.bH;
                return L;
            }
        }

        // ------------------------------------------------------------------ on the back, the other one standing

        float backPedal;

        /// <summary>On the back with the feet up toward the one standing over him: shoulders on the mat, chin in, hands up by the face, the legs
        /// pedalling a little. The up-kick chambers the knee, lifts the hips off the mat onto the shoulders and drives the foot at the head of one
        /// who dives or leans in, at the hips and thighs of one standing.</summary>
        void OnBackTargets(FighterState s, FighterState o, float dt, out Vector3 pelvis, out Vector3 chest, out Vector3 head,
            out Vector3 handL, out Vector3 handR, out Vector3 footL, out Vector3 footR,
            out Vector3 poleArmL, out Vector3 poleArmR, out Vector3 poleLegL, out Vector3 poleLegR)
        {
            Vector3 up = Vector3.up, F = s.Forward, R = s.Right, H = -F; // the head lies away from him; on his back his right is still R
            float sc = s.Scale;
            SeeHits(s, dt);
            backPedal += dt * 2.2f;
            BackOf(s.def, out float backHips, out float backChest);
            pelvis = s.pos + up * ((backHips + .01f) * sc);
            chest = s.pos + H * (.38f * sc) + up * ((backChest + .05f) * sc); // shoulders a little off the mat, chin in to watch him
            head = chest + H * (.15f * sc) + up * (.13f * sc);
            handL = chest + up * (.24f * sc) + F * (.17f * sc) - R * (.12f * sc);
            handR = chest + up * (.24f * sc) + F * (.17f * sc) + R * (.12f * sc);
            poleArmL = -up - R * .6f + H * .3f; poleArmR = -up + R * .6f + H * .3f;
            float pedal = Mathf.Sin(backPedal);
            footL = s.pos + F * (.40f * sc) - R * (.15f * sc) + up * ((.40f + .05f * pedal) * sc);
            footR = s.pos + F * (.34f * sc) + R * (.15f * sc) + up * ((.30f - .05f * pedal) * sc);
            poleLegL = up + F * .5f - R * .3f; poleLegR = up + F * .5f + R * .3f;
            hasLook = true; hasFootPose = true; groundTwist = 0f;
            footFwdOvL = footFwdOvR = (F + up * .3f).normalized; footUpOvL = footUpOvR = (H + up * .2f).normalized; // soles toward him
            lookAt = CombatGeometry.HeadCenter(o);
            if (s.move != null)
            {
                StrikePhase(s, out float cock, out float drive, out float rec);
                float hs = s.strikeHand != 0 ? s.strikeHand : 1f;
                bool high = o.mode == FighterMode.Shoot || o.mode == FighterMode.ClinchEntry || o.mode == FighterMode.Attack;
                float lift = Mathf.Max(cock * .35f, drive) * (1f - rec);
                pelvis += up * (.17f * lift * sc) + F * (.08f * lift * sc); // up onto the shoulders, into it
                chest += up * (.02f * lift * sc);
                // the hands post on the mat beside him to push the hips up
                Vector3 postL = pelvis - R * (.30f * sc) + H * (.08f * sc), postR = pelvis + R * (.30f * sc) + H * (.08f * sc);
                postL.y = postR.y = .04f;
                handL = Vector3.Lerp(handL, postL, lift); handR = Vector3.Lerp(handR, postR, lift);
                Vector3 hip = pelvis + R * (hs * P.hipHalf);
                Vector3 toward = CombatGeometry.Flat(o.pos - s.pos).normalized;
                Vector3 target = high ? CombatGeometry.HeadCenter(o) - toward * (.06f * o.Scale) : o.pos - toward * (.16f * o.Scale) + up * (.78f * o.Scale);
                Vector3 reach = target - hip; float most = (P.thigh + P.shin) * .97f;
                if (reach.magnitude > most) target = hip + reach.normalized * most;
                Vector3 chamber = s.pos + F * (.12f * sc) + R * (hs * .10f * sc) + up * (.42f * sc);
                Vector3 foot = Vector3.Lerp(Vector3.Lerp(hs > 0 ? footR : footL, chamber, cock), target - up * .06f, drive);
                foot = Vector3.Lerp(foot, hs > 0 ? footR : footL, rec);
                Vector3 pole = up + F * .3f;
                // the other foot plants on the mat to drive off
                Vector3 plant = s.pos + F * (.30f * sc) - R * (hs * .16f * sc); plant.y = .03f;
                if (hs > 0) { footR = foot; poleLegR = pole; footL = Vector3.Lerp(footL, plant, lift); poleLegL = up + F * .3f - R * .2f; }
                else { footL = foot; poleLegL = pole; footR = Vector3.Lerp(footR, plant, lift); poleLegR = up + F * .3f + R * .2f; }
                lookAt = target;
            }
            // a clean shot to the head while he lies there: it snaps back onto the mat
            if (hitAge < .5f && !s.lastHitBlocked) head -= up * (.06f * sc * (1f - CombatGeometry.Smooth(hitAge / .5f)));
        }

        // ------------------------------------------------------------------ the holds from side control

        /// <summary>Americana: from side control the far arm bent, the hand by his head palm up and held down by the wrist, the other arm under the
        /// elbow gripping that wrist; cranked, the hand slides toward his hips and the elbow comes up off the mat.</summary>
        Limbs Americana(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), S = side * g.side, F = -S, R = axis * g.side;
            Vector3 arm = -side * hs; // the arm taken (the far one): face up his right is on -side
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = D.pos;
            float sb = D.Scale, st = A.Scale;
            BackOf(D.def, out float dHips, out float dChest);
            Vector3 dP = B + up * (dHips * sb), dC = B + axis * (.39f * sb) + up * ((dChest + .01f) * sb);
            Vector3 dH = dC + axis * (.19f * sb) + up * (.07f * sb) + arm * (.03f * sb);
            Vector3 shoulder = dC + arm * (.19f * sb);
            float crank = CombatGeometry.Smooth(Mathf.Clamp01(d * 1.2f - p * .5f));
            // the top fighter across his chest, reaching to the far arm
            Vector3 aP = B + axis * (.20f * sb) + S * (.46f * sb) + up * (.36f * st);
            Vector3 aC = dC + S * (.04f * sb) + axis * (.04f * sb) + up * (.25f * st);
            Vector3 aH = aC + F * (.16f * st) + up * (.08f * st) + axis * (.06f * st);
            // the bent arm comes in toward him until both his hands reach it (from where the chest at the spine's length puts his shoulders):
            // Clepto's hand stopped 24 cm short of TP's wrist. Both of them work this out the same way, from the attacker's measurements.
            var PA = att ? P : rival != null ? rival.P : Proportions.Default(st);
            Vector3 chestA = aP + (aC - aP).normalized * PA.spine, shHead = chestA + axis * PA.shoulderHalf, shHip = chestA - axis * PA.shoulderHalf;
            float reach = .95f * (PA.upperArm + PA.foreArm), out1 = 1f;
            Vector3 elbow = default, wrist = default, onWrist = default, under = default;
            for (int i = 0; i < 6; i++, out1 -= .08f)
            {
                elbow = shoulder + arm * ((.27f - .04f * crank) * sb * out1) + up * ((.04f + .10f * crank) * sb) - axis * (.02f * sb);
                wrist = elbow + axis * ((.25f - .10f * crank) * sb) + arm * (.02f * sb); wrist.y = .05f * sb;
                wrist = Vector3.Lerp(wrist, shoulder + up * (.18f * sb) + axis * (.10f * sb), p * .45f); // fighting it, he pulls the arm in
                onWrist = wrist + up * (.05f * sb) - axis * (.01f * sb);
                under = Vector3.Lerp(wrist, elbow, .30f) + up * (.07f * sb) - arm * (.02f * sb);
                if (Vector3.Distance(onWrist, shHead) <= reach && Vector3.Distance(under, shHip) <= reach) break;
            }
            var L = new Limbs();
            hasFootPose = true;
            if (!att)
            {
                bodyFront = up;
                L.pelvis = dP; L.chest = dC; L.head = dH;
                // the free hand pushes on his hip, and taps his back
                Vector3 push = aP + F * (.12f * st) - up * (.08f * st);
                if (tap >= 0f) push = Vector3.Lerp(push, aC + up * (.10f * st) + S * (.10f * st) + up * (.10f * sb * TapLift(tap)), CombatGeometry.Smooth(Mathf.Clamp01(tap / .1f)));
                Vector3 pole = elbow - (shoulder + wrist) * .5f;
                if (hs > 0) { L.handR = wrist; L.poleArmR = pole; L.handL = push; L.poleArmL = -up * .4f + S * .6f; }
                else { L.handL = wrist; L.poleArmL = pole; L.handR = push; L.poleArmR = -up * .4f + S * .6f; }
                L.footL = B - axis * (.42f * sb) + side * (.17f * sb); L.footR = B - axis * (.42f * sb) - side * (.17f * sb);
                L.footL.y = L.footR.y = .04f;
                L.poleLegL = up + side * .25f; L.poleLegR = up - side * .25f;
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
                lookAt = Vector3.Lerp(wrist, aH, .4f);
                return L;
            }
            bodyFront = (F - up * .8f).normalized;
            L.pelvis = aP; L.chest = aC; L.head = aH;
            // the head-side hand on the wrist, the other one under the elbow and onto its own wrist (onWrist, under: above)
            bool rightOnWrist = g.side > 0; // his right points at the head when g.side is +1
            Vector3 poleWrist = up * .5f + axis * .6f, poleUnder = elbow - up * (.12f * sb) - (aC + under) * .5f;
            if (rightOnWrist) { L.handR = onWrist; L.poleArmR = poleWrist; L.handL = under; L.poleArmL = poleUnder; }
            else { L.handL = onWrist; L.poleArmL = poleWrist; L.handR = under; L.poleArmR = poleUnder; }
            KneelLegs(aP, R, (F * .70f - R * .71f).normalized, (F * .70f + R * .71f).normalized, F, .064f * st, .10f * st, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR);
            footFwdOvL = footFwdOvR = (-up * .70f + S * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f - S * .70f).normalized;
            lookAt = wrist;
            return L;
        }

        /// <summary>Arm-triangle: from side control the near arm pushed up across his face, the head down on it beside his, the arms locked round head
        /// and arm; squeezing, the hips drop out wide.</summary>
        Limbs ArmTriangle(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), S = side * g.side, F = -S, R = axis * g.side;
            Vector3 arm = -side * hs; // the arm taken (the near one, on his side)
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = D.pos;
            float sb = D.Scale, st = A.Scale;
            BackOf(D.def, out float dHips, out float dChest);
            Vector3 dP = B + up * (dHips * sb), dC = B + axis * (.39f * sb) + up * ((dChest + .01f) * sb);
            Vector3 dH = dC + axis * (.19f * sb) + up * ((.07f + .03f * d) * sb) - arm * (.04f * sb); // the head pushed away, the chin up as it tightens
            Vector3 shoulder = dC + arm * (.19f * sb);
            Vector3 elbow = dH + arm * ((.10f - .04f * d + .06f * p) * sb) + up * (.16f * sb) - axis * (.02f * sb);
            Vector3 wrist = dH - arm * ((.20f - .10f * p) * sb) + up * (.10f * sb) + axis * (.08f * sb);
            // the top fighter's hips out wide and low, his head down on the arm beside his face
            Vector3 aP = B + axis * (.30f * sb) + S * (.52f * sb) + up * ((.34f - .08f * d) * st);
            Vector3 aC = dC + axis * (.10f * sb) + S * (.10f * sb) + up * ((.27f - .03f * d) * st);
            Vector3 aH = dH + arm * (.14f * sb) + up * (.16f * st) - axis * (.03f * sb);
            var L = new Limbs();
            hasFootPose = true;
            if (!att)
            {
                bodyFront = up;
                L.pelvis = dP; L.chest = dC; L.head = dH;
                // the free hand on his own trapped wrist to ease it, and it taps the other one's back
                Vector3 free = wrist + arm * (.04f * sb) - up * (.02f * sb);
                if (tap >= 0f) free = Vector3.Lerp(free, aC + up * (.10f * st) + S * (.10f * st) + up * (.10f * sb * TapLift(tap)), CombatGeometry.Smooth(Mathf.Clamp01(tap / .1f)));
                Vector3 pole = elbow - (shoulder + wrist) * .5f;
                if (hs > 0) { L.handR = wrist; L.poleArmR = pole; L.handL = free; L.poleArmL = up * .3f - arm * .6f; }
                else { L.handL = wrist; L.poleArmL = pole; L.handR = free; L.poleArmR = up * .3f - arm * .6f; }
                L.footL = B - axis * (.42f * sb) + side * (.17f * sb); L.footR = B - axis * (.42f * sb) - side * (.17f * sb);
                L.footL.y = L.footR.y = .04f;
                L.poleLegL = up + side * .25f; L.poleLegR = up - side * .25f;
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
                lookAt = dH - arm * .6f + up * (.30f + .30f * d - .30f * p);
                return L;
            }
            bodyFront = (F - up * .9f).normalized;
            L.pelvis = aP; L.chest = aC; L.head = aH;
            // the head-side arm round the back of his neck, the hand out the far side; the other hand clasps it
            Vector3 wrap = dH - arm * (.14f * sb) + up * (.12f * sb) + axis * (.06f * sb);
            Vector3 clasp = wrap + arm * (.06f * sb) - axis * (.04f * sb) + up * (.04f * sb);
            bool rightRound = g.side > 0;
            Vector3 poleWrap = up * .2f + axis, poleClasp = up * .4f - axis * .6f + arm * .3f;
            if (rightRound) { L.handR = wrap; L.poleArmR = poleWrap; L.handL = clasp; L.poleArmL = poleClasp; }
            else { L.handL = wrap; L.poleArmL = poleWrap; L.handR = clasp; L.poleArmR = poleClasp; }
            KneelLegs(aP, R, (F * .55f - R * .83f).normalized, (F * .55f + R * .83f).normalized, F, .064f * st, .12f * st, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR);
            footFwdOvL = footFwdOvR = (-up * .70f + S * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f - S * .70f).normalized;
            lookAt = dH - arm * .4f;
            return L;
        }
    }
}
