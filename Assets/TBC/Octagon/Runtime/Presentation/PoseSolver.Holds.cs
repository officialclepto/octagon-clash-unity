using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 008: the back and the five submissions, posed in code like the rest of the ground game (there are no paired clips).
    ///
    /// The back: under the mount a fighter who turns away gets onto hands and knees, and the one on top rides along with the chest on
    /// his back; once the back is taken the hooks go in (heels inside the thighs) with a seatbelt grip, one arm over the shoulder and one
    /// under the arm. Rear-naked choke: the one choked is pulled up to sit back on his heels, both on their knees, the choking arm under
    /// the chin and the other hand behind the head, his hands tearing at the forearm. Armbar: off the mount the attacker swings a leg over
    /// the face and lies back across the chest, the wrist held to his own chest, the hips coming up to straighten the arm. Triangle: off
    /// the back, a leg over the shoulder and the shin behind the neck, the other knee locked over the ankle, the head pulled down.
    /// Kimura: off the back, sat up toward the arm, a hand on the wrist and the other arm round it, turning the hand up behind his back.
    /// Guillotine: standing, the head under the arm and the forearm under the throat, hands clasped, the attacker arching back. A fighter
    /// who has had enough taps three times with the free hand, plainly, where everybody can see it.
    ///
    /// The holds tighten with the attacker's bar (holdDepth) and give with the defender's (holdPeel), so every good tap in the grip
    /// battle shows on the bodies. As on the mat, both posers work out the shared points from the simulation alone, so the limbs meet.
    /// Technique only, from how these holds are done; nothing copied.
    /// </summary>
    public sealed partial class FighterPoser
    {
        float turned, hooked;   // under the mount: how far he has turned onto hands and knees; on top: how far the hooks are in

        /// <summary>In a choke: where this pose expects the middle of the other one's drawn neck (for the hold labs).</summary>
        public Vector3 ChokeNeck { get; private set; }
        /// <summary>In a choke, the way the throat of the one choked faces (the rig puts the forearm on that side of his drawn neck).</summary>
        public Vector3 ChokeThroat { get; private set; }
        bool backInit;
        bool holdFlat, holdUp;  // for Build: a body on the mat (legs from the hip bone) and lying on its back
        bool kneelJoints;       // for Build: kneeling up in a hold, the legs hang from the real leg joints under the hip bone

        /// <summary>Seconds between the slaps of a tap.</summary>
        public const float TapEvery = .24f;

        /// <summary>How high the tapping hand is (0 down .. 1 up) this long after the tap: three slaps, then it lies still.</summary>
        public static float TapLift(float since) => since < 0f || since >= TapEvery * 3f ? 0f : Mathf.Abs(Mathf.Sin(since / TapEvery * Mathf.PI));

        /// <summary>How many slaps the hand has made by then (the director plays one sound for each).</summary>
        public static int Taps(float since) => since < 0f ? 0 : Mathf.Min(3, Mathf.FloorToInt(since / TapEvery));

        /// <summary>The side the seatbelt and the choke go to: the hold puts the bottom fighter's right toward the middle of the cage.</summary>
        static float BackSide(GroundState g, FighterState bot) => Vector3.Dot(CombatGeometry.RightOf(g.axis), -bot.pos) >= 0f ? 1f : -1f;

        struct Limbs
        {
            public Vector3 pelvis, chest, head, handL, handR, footL, footR, poleArmL, poleArmR, poleLegL, poleLegR;

            public static Limbs Lerp(in Limbs a, in Limbs b, float k) => new Limbs
            {
                pelvis = Vector3.Lerp(a.pelvis, b.pelvis, k), chest = Vector3.Lerp(a.chest, b.chest, k), head = Vector3.Lerp(a.head, b.head, k),
                handL = Vector3.Lerp(a.handL, b.handL, k), handR = Vector3.Lerp(a.handR, b.handR, k),
                footL = Vector3.Lerp(a.footL, b.footL, k), footR = Vector3.Lerp(a.footR, b.footR, k),
                poleArmL = Vector3.Lerp(a.poleArmL, b.poleArmL, k), poleArmR = Vector3.Lerp(a.poleArmR, b.poleArmR, k),
                poleLegL = Vector3.Lerp(a.poleLegL, b.poleLegL, k), poleLegR = Vector3.Lerp(a.poleLegR, b.poleLegR, k)
            };
        }

        /// <summary>Once a frame: turning onto the knees under the mount, the back taken and the hooks going in.</summary>
        void UpdateBack(FighterState s, GroundState g, float dt)
        {
            bool onMat = g != null && (s.mode == FighterMode.Ground || s.mode == FighterMode.Submission && s.hold == SubHold.RearNaked);
            float wantTurn = onMat && (g.position == GroundPosition.Back || g.position == GroundPosition.Mount && g.turnAway >= 0f) ? 1f : 0f;
            float wantHooks = onMat && g.position == GroundPosition.Back ? 1f : 0f;
            if (!backInit || !smoothInit) { turned = wantTurn; hooked = wantHooks; backInit = true; return; }
            turned = Mathf.MoveTowards(turned, wantTurn, dt / .45f);
            hooked = Mathf.MoveTowards(hooked, wantHooks, dt / .40f);
        }

        /// <summary>Knees on the mat and the shins back along it. From the hip joints (± right) the knees go out along dirL/dirR as far as the
        /// thigh reaches down to knee height, and the ankles lie back along -back. Feet are where Build wants them, 6 cm under the ankles.
        /// With chest (Build 008, kneeling up in a hold) the hip joints are this body's own distance under the hip bone along the spine, as
        /// Build then hangs the legs: taken at the hip bone, the knees of the bodies with low leg joints went 3 cm into the mat.</summary>
        void KneelLegs(Vector3 pelvis, Vector3 right, Vector3 dirL, Vector3 dirR, Vector3 back, float kneeUp, float ankleUp,
            out Vector3 footL, out Vector3 footR, out Vector3 poleL, out Vector3 poleR, Vector3? chest = null)
        {
            Vector3 up = Vector3.up;
            float T = P.thigh, S = P.shin;
            if (chest.HasValue) { Vector3 spine = chest.Value - pelvis; if (spine.sqrMagnitude > 1e-6f) pelvis -= spine.normalized * P.hipDrop; kneelJoints = true; }
            Vector3 hipL = pelvis - right * P.hipHalf, hipR = pelvis + right * P.hipHalf;
            Vector3 Knee(Vector3 hip, Vector3 dir)
            {
                float dy = Mathf.Clamp(hip.y - kneeUp, 0f, T * .985f);
                return CombatGeometry.Flat(hip) + CombatGeometry.Flat(dir).normalized * Mathf.Sqrt(T * T - dy * dy) + up * kneeUp;
            }
            Vector3 kL = Knee(hipL, dirL), kR = Knee(hipR, dirR);
            float shinOut = Mathf.Sqrt(Mathf.Max(.01f, S * S - (kneeUp - ankleUp) * (kneeUp - ankleUp)));
            Vector3 aL = CombatGeometry.Flat(kL) - back * shinOut + up * ankleUp, aR = CombatGeometry.Flat(kR) - back * shinOut + up * ankleUp;
            footL = aL - up * .06f; footR = aR - up * .06f;
            poleL = kL - (hipL + aL) * .5f; poleR = kR - (hipR + aR) * .5f;
        }

        // ------------------------------------------------------------------ the back

        struct Turtle { public Vector3 pelvis, chest, head; }

        /// <summary>On hands and knees: knees under the hips, the back flat, the head tucked. Working to turn in, the hips swing out and the head comes up.</summary>
        static Turtle TurtleOf(Vector3 B, Vector3 axis, Vector3 side, float sb, float effort, float sgn)
        {
            Vector3 up = Vector3.up;
            var t = new Turtle();
            t.pelvis = B - axis * (.02f * sb) + up * (.44f * sb);
            t.chest = t.pelvis + axis * (.47f * sb) - up * (.09f * sb);
            t.head = t.chest + axis * (.13f * sb) - up * (.12f * sb);
            if (effort > 0f)
            {
                float e = CombatGeometry.Smooth(effort);
                t.pelvis -= side * (sgn * .10f * e * sb);
                t.head += up * (.06f * e * sb);
            }
            return t;
        }

        /// <summary>On the back: the one underneath on hands and knees, the other riding on him (knees down beside him, or the hooks in).</summary>
        Limbs BackTargets(FighterState s, FighterState o, GroundState g, Vector3 B, float dt, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis);
            bool isTop = s.index == g.top;
            var topF = isTop ? s : o; var botF = isTop ? o : s;
            float sb = botF.Scale, st = topF.Scale, sc = s.Scale, sgn = BackSide(g, botF);
            var d = TurtleOf(B, axis, side, sb, g.effort, sgn);
            var L = new Limbs();
            bodyFront = -up;
            hasFootPose = true;
            if (!isTop)
            {
                // face down, head along +axis: his right is +side
                L.pelvis = d.pelvis; L.chest = d.chest; L.head = d.head;
                // forearms on the mat by the knees and the hands by the face; covering up, both hands go to the head
                L.handL = B + axis * (.50f * sb) - side * (.10f * sb) + up * (.07f * sb);
                L.handR = B + axis * (.50f * sb) + side * (.10f * sb) + up * (.07f * sb);
                L.poleArmL = -up - axis * .4f - side * .2f; L.poleArmR = -up - axis * .4f + side * .2f;
                if (s.blockHeld)
                {
                    L.handL = d.head + up * (.09f * sb) - side * (.09f * sb) + axis * (.02f * sb);
                    L.handR = d.head + up * (.09f * sb) + side * (.09f * sb) + axis * (.02f * sb);
                    L.poleArmL = -axis - side * .4f; L.poleArmR = -axis + side * .4f;
                }
                // a punch to the side of the head knocks it the other way
                if (hitAge < .45f && !s.lastHitBlocked)
                    L.head -= side * ((topF.strikeHand != 0 ? topF.strikeHand : 1f) * .06f * sb * (1f - CombatGeometry.Smooth(hitAge / .45f)));
                KneelLegs(L.pelvis, side, axis * .85f - side * .35f, axis * .85f + side * .35f, axis, .06f * sb, .08f * sb, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR);
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = -up; // insteps flat on the mat
                lookAt = L.head + axis * .35f - up * .6f;
                return L;
            }

            float hook = CombatGeometry.Smooth(hooked);
            // knees down: hips behind his, chest on his back; hooks in: up on his hips, chest flat on his back
            Vector3 p0 = d.pelvis - axis * (.24f * st) + up * (.06f * st), c0 = d.chest + up * (.24f * st) - axis * (.10f * st);
            Vector3 p1 = d.pelvis + up * (.21f * st) - axis * (.06f * st), c1 = d.chest + up * (.23f * st) - axis * (.05f * st);
            L.pelvis = Vector3.Lerp(p0, p1, hook); L.chest = Vector3.Lerp(c0, c1, hook);
            L.head = d.head + up * (.15f * st) - axis * (.10f * st) + side * (sgn * .14f * st);
            // seatbelt: the arm on his side over the shoulder, the other under the arm, the hands together under his chest. The rider faces down too: his right is +side
            Vector3 grip = d.chest - up * (.13f * sb) + axis * (.02f * sb);
            Vector3 over = grip + side * (sgn * .02f * sb), under = grip - side * (sgn * .03f * sb) - axis * (.03f * sb);
            if (sgn > 0) { L.handR = over; L.poleArmR = side + up * .5f; L.handL = under; L.poleArmL = -side - up * .2f; }
            else { L.handL = over; L.poleArmL = -side + up * .5f; L.handR = under; L.poleArmR = side - up * .2f; }
            if (s.move != null)
            {
                // punches round to the side of the head
                StrikePhase(s, out float cock, out float drive, out float rec);
                float hs = s.strikeHand != 0 ? s.strikeHand : 1f;
                Vector3 hsW = side * hs, shoulder = L.chest + hsW * P.shoulderHalf;
                Vector3 rest = hs > 0 ? L.handR : L.handL;
                Vector3 cocked = shoulder + up * (.16f * sc) + hsW * (.10f * sc) - axis * (.04f * sc);
                Vector3 hand = Vector3.Lerp(Vector3.Lerp(rest, cocked, cock), d.head + hsW * (.11f * sb) + up * (.03f * sb), drive);
                hand = Vector3.Lerp(hand, rest, rec);
                if (hs > 0) { L.handR = hand; L.poleArmR = up * .5f + hsW; } else { L.handL = hand; L.poleArmL = up * .5f + hsW; }
            }
            // legs: kneeling beside his on the toes, or the knees round his hips with the heels inside his thighs
            KneelLegs(L.pelvis, side, axis * .3f - side * .95f, axis * .3f + side * .95f, axis, .06f * st, .10f * st, out Vector3 kfL, out Vector3 kfR, out Vector3 kpL, out Vector3 kpR);
            Vector3 hipL = L.pelvis - side * P.hipHalf, hipR = L.pelvis + side * P.hipHalf;
            Vector3 hookL = d.pelvis + axis * (.16f * sb) - side * (.06f * sb) - up * (.22f * sb), hookR = d.pelvis + axis * (.16f * sb) + side * (.06f * sb) - up * (.22f * sb);
            Vector3 kneeL = d.pelvis - side * (.26f * sb) - up * (.05f * sb) + axis * (.06f * sb), kneeR = d.pelvis + side * (.26f * sb) - up * (.05f * sb) + axis * (.06f * sb);
            L.footL = Vector3.Lerp(kfL, hookL - up * .06f, hook); L.footR = Vector3.Lerp(kfR, hookR - up * .06f, hook);
            L.poleLegL = Vector3.Lerp(kpL, kneeL - (hipL + hookL) * .5f, hook); L.poleLegR = Vector3.Lerp(kpR, kneeR - (hipR + hookR) * .5f, hook);
            Vector3 toes = (-up * .70f - axis * .714f).normalized, instep = (-up * .714f + axis * .70f).normalized;
            footFwdOvL = footFwdOvR = Vector3.Slerp(toes, axis, hook);
            footUpOvL = footUpOvR = Vector3.Slerp(instep, up, hook);
            lookAt = d.head + side * (sgn * .05f * sb);
            return L;
        }

        /// <summary>The ground pose, and on the way to the back or on it, the turn onto hands and knees and the ride.</summary>
        void GroundTargets(FighterState s, FighterState o, GroundState g, Vector3 B, float dt, out Vector3 pelvis, out Vector3 chest, out Vector3 head,
            out Vector3 handL, out Vector3 handR, out Vector3 footL, out Vector3 footR,
            out Vector3 poleArmL, out Vector3 poleArmR, out Vector3 poleLegL, out Vector3 poleLegR)
        {
            // Build 012: up the fence, and the positions with the change from one to the next
            // Build 017: his back taken on the way up the fence: he is turned from where he was on it, not laid flat first
            bool offWall = g.position == GroundPosition.Back && g.was == GroundPosition.WallWalk && turned < 1f;
            var at = g.position == GroundPosition.WallWalk ? WallWalkTargets(s, o, g) : offWall ? WallWalkTargets(s, o, g, wallKAt) : PositionTargets(s, o, g, B, dt);
            Vector3 wallN = g.fence;
            pelvis = at.pelvis; chest = at.chest; head = at.head; handL = at.handL; handR = at.handR; footL = at.footL; footR = at.footR;
            poleArmL = at.poleArmL; poleArmR = at.poleArmR; poleLegL = at.poleLegL; poleLegR = at.poleLegR;
            if (turned <= 0f || g.position == GroundPosition.Guard || g.position == GroundPosition.WallWalk) return;
            Vector3 up = Vector3.up, side = CombatGeometry.RightOf(g.axis);
            bool isTop = s.index == g.top;
            Vector3 lookFrom = lookAt, fwdL = footFwdOvL, fwdR = footFwdOvR, upL = footUpOvL, upR = footUpOvR;
            bool posedFeet = hasFootPose;
            var to = BackTargets(s, o, g, B, dt, out Vector3 bodyFront);
            float k = CombatGeometry.Smooth(turned), arc = Mathf.Sin(k * Mathf.PI), sc = s.Scale;
            pelvis = Vector3.Lerp(pelvis, to.pelvis, k) + up * (.05f * arc * sc);
            chest = Vector3.Lerp(chest, to.chest, k); head = Vector3.Lerp(head, to.head, k);
            float sgn = BackSide(g, isTop ? o : s);
            if (!isTop) chest -= side * (sgn * .12f * arc * sc); // onto his side on the way over
            handL = Vector3.Lerp(handL, to.handL, k); handR = Vector3.Lerp(handR, to.handR, k);
            footL = Vector3.Lerp(footL, to.footL, k); footR = Vector3.Lerp(footR, to.footR, k);
            poleArmL = Vector3.Lerp(poleArmL, to.poleArmL, k); poleArmR = Vector3.Lerp(poleArmR, to.poleArmR, k);
            poleLegL = Vector3.Lerp(poleLegL, to.poleLegL, k); poleLegR = Vector3.Lerp(poleLegR, to.poleLegR, k);
            lookAt = Vector3.Lerp(lookFrom, lookAt, k);
            if (posedFeet)
            {
                footFwdOvL = Vector3.Slerp(fwdL, footFwdOvL, k); footFwdOvR = Vector3.Slerp(fwdR, footFwdOvR, k);
                footUpOvL = Vector3.Slerp(upL, footUpOvL, k); footUpOvR = Vector3.Slerp(upR, footUpOvR, k);
            }
            hasFootPose = posedFeet || k > .5f;
            // the front of the body: from face up over onto the side and down, or for the rider from upright to flat on the other one's back
            hasFront = true;
            if (!isTop && offWall) front = Vector3.Slerp(Vector3.Slerp(up, -wallN, Mathf.Clamp01(wallKAt / .35f)), bodyFront, k); // Build 017: from facing out of the fence, down onto the mat
            else if (!isTop) front = k < .5f ? Vector3.Slerp(up, -side * sgn, k * 2f) : Vector3.Slerp(-side * sgn, bodyFront, k * 2f - 1f);
            else front = Vector3.Slerp(s.Forward, bodyFront, k);
        }

        // ------------------------------------------------------------------ the holds

        /// <summary>The pose in a hold: on the mat it starts from the ground pose they were in, standing from the stance.</summary>
        Limbs HoldTargets(FighterState s, FighterState o, GroundState g, float dt, in Limbs standing, out bool plant)
        {
            bool att = s.holdBy == s.index;
            float d = Mathf.Clamp01(s.holdDepth), p = Mathf.Clamp01(s.holdPeel), tap = s.holdTap, hs = s.holdSide < 0 ? -1f : 1f;
            kneelJoints = false;
            Vector3 up = Vector3.up;
            plant = false;
            groundTwist = 0f;
            hasLook = true;
            if (s.hold == SubHold.Guillotine || g == null)
            {
                hasFootPose = false;
                var gl = Guillotine(s, o, att, d, p, tap, hs);
                plant = true; holdFlat = false; holdUp = false;
                float k = CombatGeometry.Smooth(Mathf.Clamp01(s.modeTime / .32f));
                return Limbs.Lerp(standing, gl, k);
            }

            bool isTop = s.index == g.top;
            GroundTargets(s, o, g, (isTop ? o : s).pos, dt, out Vector3 gp, out Vector3 gc, out Vector3 gh, out Vector3 ghl, out Vector3 ghr, out Vector3 gfl, out Vector3 gfr,
                out Vector3 gpal, out Vector3 gpar, out Vector3 gpll, out Vector3 gplr);
            var from = new Limbs { pelvis = gp, chest = gc, head = gh, handL = ghl, handR = ghr, footL = gfl, footR = gfr, poleArmL = gpal, poleArmR = gpar, poleLegL = gpll, poleLegR = gplr };
            Vector3 frontFrom = hasFront ? front : isTop ? s.Forward : up, lookFrom = lookAt;
            bool feetFrom = hasFootPose;
            Vector3 fwdL = footFwdOvL, fwdR = footFwdOvR, ufL = footUpOvL, ufR = footUpOvR;
            bool upFrom = !isTop && turned < .35f;

            Limbs to; Vector3 frontTo; bool upTo; float enterTime = .45f;
            hasFootPose = false;
            switch (s.hold)
            {
                case SubHold.Armbar: to = Armbar(s, o, g, att, d, p, tap, hs, out frontTo); upTo = true; break;
                case SubHold.Triangle: to = Triangle(s, o, g, att, d, p, tap, hs, out frontTo); upTo = att; break;
                case SubHold.Kimura: to = Kimura(s, o, g, att, d, p, tap, hs, out frontTo); upTo = false; break;
                case SubHold.Americana: to = Americana(s, o, g, att, d, p, tap, hs, out frontTo); upTo = !att; break;     // Build 012
                case SubHold.ArmTriangle: to = ArmTriangle(s, o, g, att, d, p, tap, hs, out frontTo); upTo = !att; break; // Build 012
                default: to = Choke(s, o, g, att, d, p, tap, hs, out frontTo); upTo = false; enterTime = .5f; break;
            }
            float e = CombatGeometry.Smooth(Mathf.Clamp01(s.modeTime / enterTime)), arc = Mathf.Sin(e * Mathf.PI), sc = s.Scale;
            var L = Limbs.Lerp(from, to, e);
            // the way in: off the mount the attacker comes up and swings a leg over the face before he falls back; the triangle's leg goes up over the shoulder
            if (s.hold == SubHold.Armbar && att)
            {
                L.pelvis += up * (.18f * arc * sc);
                Vector3 attRight = Vector3.Cross(-CombatGeometry.RightOf(g.axis) * hs, up).normalized;
                if (Vector3.Dot(attRight, -g.axis) > 0f) L.footL += up * (.42f * arc * sc); else L.footR += up * (.42f * arc * sc);
            }
            if (s.hold == SubHold.Triangle && att)
            {
                Vector3 swing = -CombatGeometry.RightOf(g.axis) * hs * (.22f * arc * sc) + up * (.16f * arc * sc);
                if (hs > 0) L.footR += swing; else L.footL += swing;
            }
            hasFront = true; front = Vector3.Slerp(frontFrom, frontTo, e);
            lookAt = Vector3.Lerp(lookFrom, lookAt, e);
            if (feetFrom && hasFootPose)
            {
                footFwdOvL = Vector3.Slerp(fwdL, footFwdOvL, e); footFwdOvR = Vector3.Slerp(fwdR, footFwdOvR, e);
                footUpOvL = Vector3.Slerp(ufL, footUpOvL, e); footUpOvR = Vector3.Slerp(ufR, footUpOvR, e);
            }
            else if (feetFrom && e < .5f)
            {
                hasFootPose = true; footFwdOvL = fwdL; footFwdOvR = fwdR; footUpOvL = ufL; footUpOvR = ufR;
            }
            holdFlat = true; holdUp = e < .5f ? upFrom : upTo;
            return L;
        }

        /// <summary>Rear-naked choke: both on their knees, the one choked sat back on his heels.</summary>
        Limbs Choke(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), hsW = side * hs; // both face +axis: the right is +side
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = D.pos;
            float sb = D.Scale, st = A.Scale;
            float lean = (.10f + .12f * d - .06f * p) * sb;
            Vector3 dP = B - axis * (.14f * sb) + up * (.32f * sb);
            Vector3 spine = (up * .44f - axis * (lean / sb)).normalized;
            Vector3 dC = dP + spine * (.48f * sb);
            Vector3 dH = dC + up * (.17f * sb) + axis * ((.03f - .04f * d + .05f * p) * sb);
            // the neck where his body really puts it (a chest is about .35 up the spine from the hip bone, the neck .1 on), the throat in front of it
            Vector3 neck = dP + spine * (.45f * sb);
            Vector3 throat = neck + axis * (.07f * sb) - up * (.01f * sb);
            // the choker kneels tight behind, his chest on the other one's back
            Vector3 aP = B - axis * ((.38f + .03f * d) * sb) + up * (.40f * st);
            Vector3 aC = dP + spine * (.30f * sb) - axis * ((.17f + .02f * d) * sb) + up * (.04f * st); // his shoulder close enough for the crook of the elbow to reach the throat
            Vector3 aH = neck + up * (.10f * sb) - axis * (.13f * sb) + hsW * (.12f * sb);
            bodyFront = axis;
            hasFootPose = true;
            var L = new Limbs();
            if (!att)
            {
                L.pelvis = dP; L.chest = dC; L.head = dH;
                // both hands on the forearm across the throat, pulling it down; peeling it, further down
                Vector3 pull = throat + axis * (.05f * sb) - up * ((.05f + .05f * p) * sb);
                L.handL = pull - side * (.07f * sb); L.handR = pull + side * (.07f * sb);
                L.poleArmL = -up + axis * .3f - side * .8f; L.poleArmR = -up + axis * .3f + side * .8f;
                if (tap >= 0f)
                {
                    // the hand away from the choking arm lets go and slaps the other one's thigh
                    Vector3 thigh = B - axis * (.48f * sb) - hsW * (.24f * sb) + up * (.26f * st);
                    Vector3 slap = thigh + up * (.10f * sb * TapLift(tap));
                    float k = CombatGeometry.Smooth(Mathf.Clamp01(tap / .1f));
                    if (hs > 0) { L.handL = Vector3.Lerp(L.handL, slap, k); L.poleArmL = -up - side; }
                    else { L.handR = Vector3.Lerp(L.handR, slap, k); L.poleArmR = -up + side; }
                }
                KneelLegs(dP, side, axis * .95f - side * .3f, axis * .95f + side * .3f, axis, .045f * sb, .08f * sb, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR, dC);
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = -up;
                // the chin is forced up; fighting it, he tucks it
                lookAt = dH + axis * .6f + up * (.25f + .30f * d - .35f * p);
                return L;
            }
            L.pelvis = aP; L.chest = aC; L.head = aH;
            ChokeThroat = axis; ChokeNeck = neck;
            // the crook of the elbow at the front of the throat on his side, the forearm across it, the hand past the far side of the neck
            Vector3 elbow = throat + hsW * (.09f * sb);
            Vector3 choke = neck - hsW * (.12f * sb) - axis * (.01f * sb) + up * (.02f * sb);
            Vector3 behind = neck + up * (.12f * sb) - axis * (.11f * sb) - hsW * (.03f * sb); // the other hand behind the head
            Vector3 pole = elbow - (aC + hsW * P.shoulderHalf + choke) * .5f;
            if (hs > 0) { L.handR = choke; L.poleArmR = pole; L.handL = behind; L.poleArmL = -side + up * .6f; }
            else { L.handL = choke; L.poleArmL = pole; L.handR = behind; L.poleArmR = side + up * .6f; }
            KneelLegs(aP, side, axis * .35f - side * .94f, axis * .35f + side * .94f, axis, .045f * st, .10f * st, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR, aC);
            footFwdOvL = footFwdOvR = (-up * .70f - axis * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f + axis * .70f).normalized;
            lookAt = dH + hsW * (.10f * sb);
            return L;
        }

        /// <summary>Armbar: both on their backs, the attacker across the other one's chest at the shoulder.</summary>
        Limbs Armbar(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), arm = -side * hs; // lying face up his right is on -side
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = D.pos;
            float sb = D.Scale, st = A.Scale;
            BackOf(D.def, out float dHips, out float dChest);
            BackOf(A.def, out float aHips, out float aChest);
            Vector3 dP = B + up * (dHips * sb);
            Vector3 dC = B + axis * (.39f * sb) + up * ((dChest + .012f) * sb) + arm * (.03f * sb);
            Vector3 dH = dC + axis * (.19f * sb) + up * (.09f * sb);
            Vector3 shoulder = dC + arm * (.19f * sb);
            // the wrist: once he has it, straight out of the shoulder and up along the attacker's body; while the other one hangs on to it, bent up over his chest
            Vector3 straight = shoulder + arm * (.52f * sb) + up * (.22f * sb);
            Vector3 bent = shoulder + arm * (.08f * sb) + up * (.30f * sb) + axis * (.02f * sb);
            Vector3 W = Vector3.Lerp(bent, straight, CombatGeometry.Smooth(Mathf.Clamp01(d * 1.3f - p * .6f)));
            Vector3 along = (W - shoulder).normalized;
            // the attacker: the crotch tight to the shoulder and the straight wrist at his chest (a chest is about .3 up from the hip bone)
            Vector3 aP = straight - arm * (.30f * st); aP.y = (aHips + .03f + .09f * d) * st; // the hips come up to straighten it
            Vector3 aC = aP + arm * (.46f * st); aC.y = (aChest + .05f) * st;
            Vector3 aH = aC + arm * (.18f * st) + up * (.10f * st);
            Vector3 attRight = Vector3.Cross(arm, up).normalized; // lying face up with the head away from the other one
            var L = new Limbs();
            hasFootPose = true;
            if (!att)
            {
                bodyFront = (up + arm * .15f).normalized; // rolled a little toward the arm
                L.pelvis = dP; L.chest = dC; L.head = dH;
                // the free hand holds his own wrist until it breaks, then pushes at the leg over his chest (and taps it)
                Vector3 clasp = W - along * (.07f * sb) + axis * (.05f * sb);
                Vector3 legOver = aP - axis * (.12f * st) - arm * (.30f * st) - up * (.02f * st);
                Vector3 free = Vector3.Lerp(clasp, legOver, CombatGeometry.Smooth((d - .25f) / .30f));
                if (tap >= 0f) free = Vector3.Lerp(free, legOver + up * (.10f * sb * TapLift(tap)), CombatGeometry.Smooth(Mathf.Clamp01(tap / .1f)));
                if (hs > 0) { L.handR = W; L.poleArmR = -up + axis * .25f; L.handL = free; L.poleArmL = -up * .3f + side; }
                else { L.handL = W; L.poleArmL = -up + axis * .25f; L.handR = free; L.poleArmR = -up * .3f - side; }
                // knees up, feet planted to bridge into him (face up his left is +side)
                L.footL = B - axis * (.42f * sb) + side * (.17f * sb); L.footR = B - axis * (.42f * sb) - side * (.17f * sb);
                L.footL.y = L.footR.y = .04f;
                L.poleLegL = up + side * .25f; L.poleLegR = up - side * .25f;
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
                lookAt = W;
                return L;
            }
            bodyFront = up;
            L.pelvis = aP; L.chest = aC; L.head = aH;
            Vector3 grip = W - along * (.08f * sb); // both hands round the forearm, short of the wrist
            L.handR = grip + attRight * (.05f * st); L.handL = grip - attRight * (.05f * st);
            L.poleArmR = attRight - up * .3f; L.poleArmL = -attRight - up * .3f;
            // a leg over the body and a leg over the face, knees together round the arm, heels down on the far side
            // (the heels just past his far side, so the knees bend up and the thighs lie on him instead of through him)
            Vector3 overBody = dC - axis * (.22f * sb) - arm * (.32f * sb); overBody.y = .055f;
            Vector3 overFace = dH + axis * (.04f * sb) - arm * (.28f * sb); overFace.y = .055f;
            Vector3 bodyPole = up * 1.6f - axis * .25f - arm * .3f, facePole = up * 1.6f + axis * .25f - arm * .3f;
            if (Vector3.Dot(attRight, -axis) > 0f) { L.footR = overBody; L.poleLegR = bodyPole; L.footL = overFace; L.poleLegL = facePole; }
            else { L.footL = overBody; L.poleLegL = bodyPole; L.footR = overFace; L.poleLegR = facePole; }
            footFwdOvL = footFwdOvR = -arm; footUpOvL = footUpOvR = up;
            lookAt = W;
            return L;
        }

        /// <summary>Triangle: the attacker on his back, the other one on his knees with his head and one arm inside the legs.</summary>
        Limbs Triangle(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), hsW = side * hs; // the kneeling one faces +axis: his arm inside is on hsW
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = A.pos;
            float sb = A.Scale, st = D.Scale;
            BackOf(A.def, out float aHips, out float aChest);
            Vector3 aP = B + up * ((aHips + .07f + .04f * d) * sb);
            Vector3 aC = B + axis * (.38f * sb) + up * ((aChest + .01f) * sb);
            Vector3 aH = aC + axis * (.16f * sb) + up * (.12f * sb);
            // his neck between the legs, pulled down; fighting it he postures back up
            Vector3 dC = B + axis * ((.20f - .05f * p) * sb) + up * ((.46f + .12f * p - .06f * d) * st) - hsW * (.04f * st);
            Vector3 dH = dC + axis * ((.14f - .03f * p) * st) - up * ((.08f - .10f * p) * st);
            Vector3 dP = B - axis * (.18f * sb + .10f * st) + up * (.40f * st);
            // a leg over the shoulder on the free side with the shin behind the neck, the other knee locked over that ankle
            Vector3 k1 = dC - hsW * (.13f * st) + up * (.10f * st) - axis * (.06f * st);
            Vector3 a1 = dC + hsW * (.10f * st) + up * (.12f * st) + axis * (.02f * st);
            Vector3 k2 = a1 + hsW * (.07f * st) + up * (.05f * st) - axis * (.03f * st);
            Vector3 a2 = a1 - hsW * (.22f * st) - axis * (.12f * st) + up * (.02f * st);
            var L = new Limbs();
            hasFootPose = true;
            if (att)
            {
                bodyFront = up;
                L.pelvis = aP; L.chest = aC; L.head = aH;
                // both hands pull the head down (face up his left is +side)
                Vector3 pull = dH - axis * (.03f * st) + up * (.09f * st);
                L.handL = pull + side * (.06f * st); L.handR = pull - side * (.06f * st);
                L.poleArmL = side + up * .2f; L.poleArmR = -side + up * .2f;
                Vector3 hipOver = aP - hsW * P.hipHalf, hipLock = aP + hsW * P.hipHalf;
                Vector3 pOver = k1 - (hipOver + a1) * .5f, pLock = k2 - (hipLock + a2) * .5f;
                if (hs > 0) { L.footR = a1 - up * .06f; L.poleLegR = pOver; L.footL = a2 - up * .06f; L.poleLegL = pLock; }
                else { L.footL = a1 - up * .06f; L.poleLegL = pOver; L.footR = a2 - up * .06f; L.poleLegR = pLock; }
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
                lookAt = dH;
                return L;
            }
            bodyFront = (-up * .85f + axis * .5f).normalized;
            L.pelvis = dP; L.chest = dC; L.head = dH;
            // the arm inside is pinned across onto the other one's chest; the free hand posts on the mat (and taps it)
            Vector3 trapped = aC - hsW * (.12f * sb) + up * (.10f * sb);
            Vector3 post = B - hsW * (.34f * sb) + axis * (.08f * sb) + up * .03f;
            if (tap >= 0f) post += up * (.10f * st * TapLift(tap));
            else post = Vector3.Lerp(post, aP - hsW * (.16f * sb) + up * (.14f * sb), p * .7f); // fighting it: a hand on the hip to push off
            if (hs > 0) { L.handR = trapped; L.poleArmR = -up + side * .4f; L.handL = post; L.poleArmL = -side + up * .3f; }
            else { L.handL = trapped; L.poleArmL = -up - side * .4f; L.handR = post; L.poleArmR = side + up * .3f; }
            KneelLegs(dP, side, axis * .65f - side * .76f, axis * .65f + side * .76f, axis, .045f * st, .10f * st, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR, dC);
            footFwdOvL = footFwdOvR = (-up * .70f - axis * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f + axis * .70f).normalized;
            lookAt = aC;
            return L;
        }

        /// <summary>Kimura: the attacker sat up toward the arm, the other one on his knees with the hand being turned up his back.</summary>
        Limbs Kimura(FighterState s, FighterState o, GroundState g, bool att, float d, float p, float tap, float hs, out Vector3 bodyFront)
        {
            Vector3 up = Vector3.up, axis = g.axis, side = CombatGeometry.RightOf(axis), hsW = side * hs; // the kneeling one's arm is on hsW
            var A = att ? s : o; var D = att ? o : s;
            Vector3 B = A.pos; // the simulation sat him up 10 cm toward the arm
            float sb = A.Scale, st = D.Scale;
            BackOf(A.def, out float aHips, out _);
            float turn = Mathf.Clamp01(d * 1.2f - p * .5f); // how far the hand has gone up his back
            Vector3 dP = B - axis * (.18f * sb + .08f * st) + up * (.42f * st) - hsW * (.10f * sb);
            Vector3 dC = dP + axis * ((.24f + .05f * turn) * st) + up * ((.41f - .08f * turn) * st) + hsW * (.03f * turn * st);
            Vector3 dH = dC + up * (.15f * st) + axis * (.08f * st) - hsW * (.04f * turn * st);
            Vector3 sh = dC + hsW * (.19f * st);
            // the hand: posted on the mat, up in front with the elbow bent, then behind his back
            Vector3 h0 = B + hsW * (.20f * sb) + axis * (.10f * sb) + up * .04f;
            Vector3 h1 = sh + axis * (.25f * st) - up * (.10f * st) + hsW * (.10f * st);
            Vector3 h2 = sh - axis * (.22f * st) - up * (.30f * st) + hsW * (.02f * st);
            Vector3 hand = Bezier(h0, h1, h2, turn);
            Vector3 elbow = Vector3.Lerp(sh + axis * (.10f * st) - up * (.22f * st) + hsW * (.04f * st), sh + hsW * (.14f * st) - up * (.16f * st) + axis * (.04f * st), turn);
            Vector3 aP = B + up * ((aHips + .02f) * sb);
            Vector3 aC = B + axis * (.30f * sb) + up * (.27f * sb) + hsW * (.10f * sb);
            Vector3 aH = aC + axis * (.11f * sb) + up * (.14f * sb) + hsW * (.04f * sb);
            var L = new Limbs();
            hasFootPose = true;
            if (att)
            {
                bodyFront = (up + hsW * .7f).normalized;
                L.pelvis = aP; L.chest = aC; L.head = aH;
                // the hand on that side on the wrist, the other arm over his and on its own wrist (face up his left is +side)
                Vector3 onWrist = hand + (elbow - hand).normalized * (.03f * st);
                Vector3 onOwn = hand + (elbow - hand) * .35f + up * (.04f * st);
                bool leftOnWrist = hs > 0;
                if (leftOnWrist) { L.handL = onWrist; L.poleArmL = -up + side * .5f; L.handR = onOwn; L.poleArmR = up + hsW * .5f + axis * .3f; }
                else { L.handR = onWrist; L.poleArmR = -up - side * .5f; L.handL = onOwn; L.poleArmL = up + hsW * .5f + axis * .3f; }
                // the legs stay round his waist, the ankles crossed behind his back
                Vector3 back = dP - axis * (.15f * st);
                L.footL = back - side * (.05f * sb) + up * (.04f * sb); L.footR = back + side * (.05f * sb) - up * (.01f * sb);
                L.poleLegL = up * .6f + side; L.poleLegR = up * .6f - side;
                footFwdOvL = footFwdOvR = -axis; footUpOvL = footUpOvR = up;
                lookAt = hand;
                return L;
            }
            bodyFront = axis;
            L.pelvis = dP; L.chest = dC; L.head = dH;
            Vector3 post = B - hsW * (.30f * sb) + axis * (.15f * sb) + up * .03f; // the free hand posts on the mat (and taps it)
            if (tap >= 0f) post += up * (.10f * st * TapLift(tap));
            Vector3 pole = elbow - (sh + hand) * .5f;
            if (hs > 0) { L.handR = hand; L.poleArmR = pole; L.handL = post; L.poleArmL = -side + up * .3f; }
            else { L.handL = hand; L.poleArmL = pole; L.handR = post; L.poleArmR = side + up * .3f; }
            KneelLegs(dP, side, axis * .65f - side * .76f, axis * .65f + side * .76f, axis, .045f * st, .10f * st, out L.footL, out L.footR, out L.poleLegL, out L.poleLegR, dC);
            footFwdOvL = footFwdOvR = (-up * .70f - axis * .714f).normalized; footUpOvL = footUpOvR = (-up * .714f + axis * .70f).normalized;
            lookAt = hand;
            return L;
        }

        /// <summary>Guillotine: standing, the head under the arm. The feet stay with the stance (the planter steps them).</summary>
        Limbs Guillotine(FighterState s, FighterState o, bool att, float d, float p, float tap, float hs)
        {
            var A = att ? s : o; var D = att ? o : s;
            Vector3 up = Vector3.up, ax = CombatGeometry.Flat(D.pos - A.pos);
            ax = ax.sqrMagnitude > 1e-4f ? ax.normalized : A.Forward;
            Vector3 rA = CombatGeometry.RightOf(ax), hsW = rA * hs; // the choking arm's side (the attacker faces +ax: his right is rA)
            float st = A.Scale, sd = D.Scale;
            // Build 008: both bodies at the lengths their own rigs have (each pose knows the other one's: rival), so both fighters agree on
            // where his neck is drawn. (Built forward from the attacker, a short fighter's head fell 15 cm short of the arm; built at average
            // lengths, the forearm missed the drawn neck of the long-backed ones by up to 8 cm.)
            Proportions PD = att ? (rival != null ? rival.P : Proportions.Default(sd)) : P, PA = att ? P : (rival != null ? rival.P : Proportions.Default(st));
            // the trapped one from his own hips, bent over at the waist: Build puts the middle of his shoulders his spine length up from them
            Vector3 dP = D.pos + up * (.86f * sd) + ax * (.02f * sd);
            Vector3 bend = (-ax * .86f + up * (.50f - .10f * d + .06f * p)).normalized; // squeezed, he is folded flatter
            Vector3 dC = dP + bend * PD.spine;
            Vector3 hd = (-ax * .85f - up * .25f).normalized; // the neck on from there, the head tucked under the arm, face down
            Vector3 neck = dC + hd * (.6f * PD.neck); // the middle of his drawn neck (between the neck and head bones)
            Vector3 dH = dC + hd * (PD.neck + .03f * sd) + hsW * (.04f * sd);
            // the forearm across under the throat, about 9 cm under the middle of his neck (where the rig lays it, ChokeThroat), the choking
            // hand (the middle of the palm) round past the far side of the neck
            Vector3 throatDir = (-up * .98f - ax * .2f).normalized, under = neck + throatDir * (.09f * sd);
            Vector3 lockAt = under - hsW * (.11f * sd) - throatDir * (.02f * sd);
            // the attacker stands over it with that armpit on the back of the head, sinking his hips to a short one, arching as he squeezes
            Vector3 aC = dH - ax * ((.10f + .03f * d) * st) + up * (.16f * st) - hsW * (.08f * st);
            // Build puts the chest this body's own spine length up from the hips, whatever was asked: so the hips go where that length puts
            // the chest on aC, sunk to at most 6 cm behind the feet and the back no flatter than 45°. (Held .34 under the chest, the chest
            // came 12 cm higher than asked on every rig, and on short arms the forearm could not get under the throat.)
            float spineA = PA.spine, pelvisA = PA.pelvisHeight;
            float fwd = Vector3.Dot(aC - A.pos, ax), lat2 = (CombatGeometry.Flat(aC - A.pos) - ax * fwd).sqrMagnitude;
            float rise = Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, spineA * spineA - lat2 - (fwd + .06f * st) * (fwd + .06f * st))), .70f * spineA);
            float hips = Mathf.Clamp(aC.y - A.pos.y - rise, .62f * pelvisA, .95f * pelvisA);
            rise = aC.y - A.pos.y - hips;
            float run = Mathf.Sqrt(Mathf.Max(0f, spineA * spineA - lat2 - rise * rise));
            Vector3 aP = new Vector3(A.pos.x, A.pos.y + hips, A.pos.z) + ax * (fwd - run);
            Vector3 aH = aC + up * (.13f * st) + ax * (.04f * st) - hsW * (.05f * st);
            var L = new Limbs();
            if (att)
            {
                hasFront = false;
                L.pelvis = aP; L.chest = aC; L.head = aH;
                ChokeThroat = throatDir; ChokeNeck = neck;
                Vector3 elbow = under + hsW * (.13f * sd) - throatDir * (.04f * sd); // beside the neck
                Vector3 clasp = lockAt - hsW * (.05f * sd) + up * (.02f * sd) - ax * (.04f * sd);
                Vector3 pole = elbow - (aC + hsW * P.shoulderHalf + lockAt) * .5f;
                if (hs > 0) { L.handR = lockAt; L.poleArmR = pole; L.handL = clasp; L.poleArmL = -rA + up * .1f - ax * .3f; }
                else { L.handL = lockAt; L.poleArmL = pole; L.handR = clasp; L.poleArmR = rA + up * .1f - ax * .3f; }
                L.footL = L.footR = A.pos; L.poleLegL = L.poleLegR = ax;
                lookAt = dC;
                return L;
            }
            hasFront = true; front = (-up * .9f - ax * .3f).normalized; // bent over: the chest faces the mat
            L.pelvis = dP; L.chest = dC; L.head = dH;
            // one hand pulls at the forearm, the other pushes on his hip; that one taps his back. He faces -ax: his right is -rA
            Vector3 pull = lockAt + hsW * (.08f * sd) - up * (.05f * sd) + ax * (.03f * sd);
            Vector3 push = aP + hsW * (.17f * st) + ax * (.09f * st) - up * (.02f * st);
            if (tap >= 0f) push = aP + hsW * (.16f * st) - ax * (.02f * st) + up * (.12f * st) + (ax * .6f + hsW * .4f) * (.10f * sd * TapLift(tap));
            if (hs > 0) { L.handR = pull; L.poleArmR = -up - hsW * .3f + ax * .2f; L.handL = push; L.poleArmL = -up + hsW * .6f; }
            else { L.handL = pull; L.poleArmL = -up - hsW * .3f + ax * .2f; L.handR = push; L.poleArmR = -up + hsW * .6f; }
            L.footL = L.footR = D.pos; L.poleLegL = L.poleLegR = -ax;
            lookAt = dH - up * .5f - ax * .1f;
            return L;
        }
    }
}
