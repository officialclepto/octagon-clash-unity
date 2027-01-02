using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: a kick lands on the body and stops there. The clips kick the air, so the leg used to swing right through the other fighter: a low kick
    /// through the thigh, a body kick through the hips, a head kick through the chest. Now the shin comes in from its own side at the height of the target,
    /// lies on the skin when it lands, and goes back the way it came. For that every body knows how wide and how deep it is.
    /// </summary>
    public sealed partial class AnimatedFighterRig
    {
        // ------------------------------------------------------------------ how wide and how deep a body is
        /// <summary>In centimetres at scale 1. The trunk at the leg joints, the spine, the chest and the shoulders: half its width, from the bones to the
        /// front, to the back. Then the radius of the thigh (top, middle, over the knee), of the shin (under the knee, middle, over the ankle) and of the
        /// head. Measured on the skin of every fighter in his stance ("-labMoves shapes").</summary>
        static float[] ShapeOf(string model)
        {
            switch (model)
            {
                case "clepto": return new[] { 19.5f, 12.5f, 14.3f, 15.4f, 11.9f, 10.5f, 15.8f, 19.0f, 18.0f, 17.1f, 16.6f, 14.5f, 10.2f, 11.0f, 6.5f, 5.1f, 3.1f, 3.5f, 11.0f }; // Build 015: the rebuilt Clepto and TP
                case "tp": return new[] { 21.5f, 14.7f, 14.7f, 18.0f, 15.8f, 10.5f, 19.3f, 17.3f, 14.4f, 18.1f, 13.9f, 13.4f, 9.9f, 12.9f, 7.0f, 5.4f, 5.2f, 3.8f, 10.1f };
                case "cf_lean": return new[] { 20.8f, 15.7f, 10.8f, 15.2f, 12.2f, 9.7f, 13.8f, 13.2f, 12.8f, 19.5f, 10.1f, 12.4f, 10.8f, 11.8f, 6.3f, 5.7f, 5.0f, 4.1f, 10.1f };
                case "cf_heavy": return new[] { 22.5f, 14.6f, 14.6f, 18.2f, 18.9f, 10.9f, 19.2f, 18.7f, 12.5f, 24.5f, 16.1f, 12.1f, 11.7f, 10.8f, 5.5f, 6.6f, 5.4f, 3.8f, 9.9f };
                case "ben": return new[] { 19.4f, 11.7f, 12.6f, 14.6f, 13.0f, 8.3f, 15.2f, 15.6f, 10.6f, 21.3f, 12.5f, 10.2f, 9.3f, 9.5f, 4.9f, 5.4f, 4.1f, 3.5f, 8.6f };
                case "shane": return new[] { 19.5f, 10.5f, 11.1f, 15.4f, 11.7f, 10.9f, 14.0f, 13.0f, 7.4f, 21.2f, 12.9f, 9.8f, 7.3f, 6.7f, 4.6f, 3.0f, 2.6f, 2.9f, 9.4f };
                case "hayden": return new[] { 20.2f, 14.6f, 10.9f, 13.7f, 13.0f, 6.5f, 17.8f, 10.1f, 11.8f, 18.4f, 8.3f, 11.9f, 9.4f, 10.3f, 7.3f, 3.9f, 2.5f, 2.6f, 8.9f };
                case "joseph": return new[] { 20.0f, 11.9f, 12.3f, 14.8f, 13.4f, 7.5f, 16.9f, 15.3f, 11.8f, 22.4f, 12.0f, 10.6f, 10.3f, 10.1f, 5.4f, 4.7f, 3.6f, 3.2f, 8.9f };
                case "blake": return new[] { 19.8f, 14.8f, 10.8f, 15.0f, 13.7f, 8.2f, 20.4f, 9.4f, 12.7f, 20.0f, 7.8f, 12.8f, 8.0f, 8.5f, 5.5f, 3.7f, 2.5f, 2.6f, 10.8f };
                case "james": return new[] { 20.2f, 15.2f, 11.4f, 14.8f, 14.9f, 9.4f, 17.9f, 14.2f, 10.6f, 22.3f, 11.7f, 12.3f, 9.4f, 10.6f, 5.2f, 3.0f, 2.8f, 3.8f, 8.8f };
                case "justus": return new[] { 23.3f, 15.6f, 15.1f, 19.7f, 19.3f, 11.6f, 19.8f, 21.6f, 12.5f, 22.9f, 18.9f, 12.5f, 11.8f, 10.5f, 6.5f, 6.2f, 4.5f, 3.8f, 10.1f };
                case "cf_ath": return new[] { 21.0f, 13.1f, 13.0f, 15.4f, 13.6f, 9.3f, 16.7f, 14.5f, 11.0f, 21.9f, 12.3f, 11.2f, 10.4f, 10.4f, 5.4f, 5.4f, 3.6f, 3.0f, 9.5f };
                case "cf_mid": return new[] { 22.2f, 14.1f, 14.2f, 16.9f, 15.0f, 10.3f, 18.8f, 16.6f, 12.9f, 22.2f, 13.7f, 12.6f, 11.1f, 10.7f, 5.7f, 5.4f, 4.4f, 3.6f, 9.6f };
                case "cf_fem": return new[] { 20.5f, 13.6f, 12.8f, 14.9f, 13.1f, 8.7f, 16.7f, 17.5f, 10.9f, 19.9f, 13.6f, 10.1f, 10.5f, 10.5f, 6.2f, 4.8f, 3.7f, 3.3f, 9.4f };
                default: return new[] { 17f, 13, 12, 15, 13, 10, 17, 13, 11, 19, 9, 11, 10, 9, 7, 6, 5, 4, 9 };
            }
        }

        float[] shape;
        float bodyScale = 1f;

        /// <summary>Where the trunk is measured (0 leg joints, 1 spine, 2 chest, 3 shoulders) and the way it is turned there.</summary>
        public void Trunk(int i, out Vector3 at, out Vector3 right, out Vector3 up, out Vector3 front)
        {
            Vector3 low = (uLegL.position + uLegR.position) * .5f, high = (uArmL.position + uArmR.position) * .5f;
            Vector3 mid = spine.position, top = chest != spine ? chest.position : Vector3.Lerp(mid, high, .45f);
            at = i == 0 ? low : i == 1 ? mid : i == 2 ? top : high;
            up = (i == 0 ? mid - low : i == 1 ? top - low : i == 2 ? high - mid : high - top).normalized;
            right = Vector3.Slerp((uLegR.position - uLegL.position).normalized, (uArmR.position - uArmL.position).normalized, i == 0 ? 0f : i == 1 ? .25f : i == 2 ? .75f : 1f);
            right = Vector3.ProjectOnPlane(right, up).normalized;
            front = Vector3.Cross(right, up);
        }

        /// <summary>The middle of the head: the bone is at the top of the neck.</summary>
        public Vector3 Skull { get { var face = head.rotation * Quaternion.Inverse(headRest); return head.position + face * new Vector3(0, .075f, .015f + SkullForward(charKey)) * bodyScale; } }

        /// <summary>Build 015: how much further forward the middle of the head is on a rebuilt model. The rebuilt TP's nose stood 6.2 cm out of the
        /// ball round his head (the face marks), against 2.3 to 5.7 cm on the others: 2.5 cm puts his face in the ball as far as theirs, and a
        /// glove or a shin that stops on the ball stops on his face.</summary>
        static float SkullForward(string model) => model == "tp" ? .025f : 0f;

        /// <summary>A piece of a body between two bones: half width, front and back at both ends, as square across as a chest is (an oval leaves out the
        /// corners, and the leg cut through them). Arms, legs and the neck are round.</summary>
        struct Tube { public Vector3 a, b, acrossA, acrossB, sizeA, sizeB; public bool round; }
        readonly Tube[] tubes = new Tube[24];
        int tubeCount, headTube; // the trunk and the legs come first, then the head, then the arms

        void Round(Vector3 a, Vector3 b, float ra, float rb)
        {
            tubes[tubeCount++] = new Tube { a = a, b = b, sizeA = Vector3.one * (ra * .01f * bodyScale), sizeB = Vector3.one * (rb * .01f * bodyScale), round = true };
        }

        /// <summary>The body as it stands now. With the arms when they are a guard (a kick that lands has found its way past them).</summary>
        void BuildTubes(bool arms)
        {
            tubeCount = 0; shape ??= ShapeOf(charKey);
            for (int i = 0; i < 3; i++)
            {
                Trunk(i, out var a, out var ra, out _, out _); Trunk(i + 1, out var b, out var rb, out _, out _);
                tubes[tubeCount++] = new Tube
                {
                    a = a, b = b, acrossA = ra, acrossB = rb,
                    sizeA = new Vector3(shape[i * 3], shape[i * 3 + 1], shape[i * 3 + 2]) * (.01f * bodyScale),
                    sizeB = new Vector3(shape[i * 3 + 3], shape[i * 3 + 4], shape[i * 3 + 5]) * (.01f * bodyScale)
                };
            }
            for (int i = 0; i < 2; i++)
            {
                Vector3 hip = (i == 0 ? uLegL : uLegR).position, knee = (i == 0 ? lLegL : lLegR).position, ankle = (i == 0 ? footL : footR).position;
                Vector3 thigh = (hip + knee) * .5f, calf = (knee + ankle) * .5f;
                Round(hip, thigh, shape[12], shape[13]); Round(thigh, knee, shape[13], shape[14]);
                Round(knee, calf, shape[15], shape[16]); Round(calf, ankle, shape[16], shape[17]);
            }
            Trunk(0, out var seat, out _, out _, out _); // the shorts between the legs
            Round(seat, (uLegL.position + uLegR.position) * .30f + (lLegL.position + lLegR.position) * .20f, 10f, 8f);
            // Build 018: the trapezius, from over each shoulder to the side of the neck. The trunk stopped at the shoulder joints, and the living
            // idle raises the shoulders over them: TP's took a head kick 6.7 cm in (the kicks lab). A punch to the head counts only the head and
            // the guard, so this is for the legs (and the hook's way in beside the neck).
            if (neck != null)
                for (int i = 0; i < 2; i++)
                {
                    Vector3 sh = (i == 0 ? uArmL : uArmR).position, nk = neck.position;
                    float big = Mathf.Max(5f, shape[13] * .5f);
                    Round(Vector3.Lerp(sh, nk, .2f), Vector3.Lerp(sh, nk, .85f), big, big * 1.1f);
                }
            headTube = tubeCount;
            Round(neck != null ? neck.position : head.position, Skull, 6f, shape[18]);
            if (!arms) return;
            for (int i = 0; i < 2; i++)
            {
                Vector3 elbow = (i == 0 ? lArmL : lArmR).position, hand = (i == 0 ? handL : handR).position;
                float thick = Mathf.Max(5.5f, shape[13] * .6f), thin = Mathf.Max(4.5f, shape[13] * .48f); // big legs, big arms
                Round((i == 0 ? uArmL : uArmR).position, elbow, thick, thin);
                if (gloves == null || !gloves.Attached) { Round(elbow, hand + (hand - elbow) * .3f, thin, 7f); continue; }
                gloves.Ball(i, out float ahead, out float size); size /= .01f * bodyScale;
                Round(elbow, hand, thin, thin); Round(hand, hand + gloves.Knuckles(i) * ahead, size, size);
            }
        }

        /// <summary>How deep a ball is in this body (below 0: how far it is from it). From headTube on, only the head and the guard count;
        /// up to <paramref name="end"/> (headTube), only the trunk and the legs.</summary>
        float Depth(Vector3 p, float r, int first = 0, int end = -1)
        {
            float most = -9f;
            for (int i = first, last = end < 0 ? tubeCount : end; i < last; i++)
            {
                ref Tube t = ref tubes[i];
                Vector3 ab = t.b - t.a; float len = ab.magnitude;
                if (len < 1e-4f) continue;
                Vector3 up = ab / len; float along = Vector3.Dot(p - t.a, up), q = Mathf.Clamp01(along / len);
                Vector3 d = p - (t.a + ab * q), size = Vector3.Lerp(t.sizeA, t.sizeB, q);
                float dist = d.magnitude, deep;
                if (t.round) deep = size.x + r - dist;
                else if (dist < 1e-4f) deep = size.x + r;
                else
                {
                    Vector3 right = Vector3.ProjectOnPlane(Vector3.Lerp(t.acrossA, t.acrossB, q), up).normalized, front = Vector3.Cross(right, up);
                    float x = Vector3.Dot(d, right), z = Vector3.Dot(d, front), y = Vector3.Dot(d, up), w = size.x + r, h = (z > 0 ? size.y : size.z) + r;
                    float n = z > 0 ? 3f : 6f; // the shoulder blades fill the corners of the back
                    x = Mathf.Abs(x) / w; y = Mathf.Abs(y) / h; z = Mathf.Abs(z) / h;
                    float e = Mathf.Pow(Mathf.Pow(x, n) + Mathf.Pow(y, n) + Mathf.Pow(z, n), 1f / n);
                    deep = dist / Mathf.Max(e, 1e-3f) - dist;
                }
                if (deep > most) most = deep;
            }
            return most;
        }

        /// <summary>From a spot on this body as far towards the camera as it takes to be seen: a blow may land on the far side.</summary>
        public Vector3 InSight(Vector3 spot, Vector3 toCamera)
        {
            float m = .10f;
            if (Valid) { BuildTubes(false); while (m < .8f && Depth(spot + toCamera * m, .06f) > 0f) m += .03f; }
            return spot + toCamera * m;
        }

        /// <summary>For the tests: how far a point of the skin sticks out of this body's model (below 0: how far it is inside).</summary>
        public float SticksOut(Vector3 p) => -Depth(p, 0f);
        public void Model() => BuildTubes(false);
        /// <summary>For the tests: how far a point of the skin sticks out of the model of the kicking leg.</summary>
        public float LegSticksOut(Vector3 p)
        {
            float least = 9f;
            for (int i = 0; i < LegPoints; i++) least = Mathf.Min(least, (legHip + legTurn * legAt[i] - p).magnitude - legThick[i]);
            return least;
        }

        // ------------------------------------------------------------------ the kick
        const int LegPoints = 12;
        readonly Vector3[] legAt = new Vector3[LegPoints];
        readonly float[] legThick = new float[LegPoints];
        Quaternion legTurn = Quaternion.identity;
        Vector3 legHip;
        float kickHold;       // 1 while a kick is on; it lets go of the leg over a moment
        float kickTurn;       // how far the leg is held back on its own side (degrees)
        bool kickLeft, kickWasDisguised;
        Vector3 kickOut, kickAim, kickAt; // the side the kick comes from, the way it goes, and the bones it goes for

        internal static bool IsStandingStrike(FighterState s) => s.mode == FighterMode.Attack && s.move != null && s.move.Context == MoveContext.Stand;
        internal static bool IsStandingKick(FighterState s) => IsStandingStrike(s) && s.move.IsKick && s.move.Path != StrikePath.Knee && s.move.Path != StrikePath.Push; // Build 019: the teep has its own (Teep.cs)

        /// <summary>The bones a kick at this height is aimed at, and where the simulation has the same place.</summary>
        void KickTarget(FighterState self, StrikeLevel level, out Vector3 at, out Vector3 sim)
        {
            VisualHurtbox(self, level, out at, out sim);
            if (level == StrikeLevel.Head) at = Skull;
            else if (level == StrikeLevel.Leg && self.mode == FighterMode.Check)
            {
                bool left = self.LeadSide < 0;
                at = Vector3.Lerp((left ? lLegL : lLegR).position, (left ? footL : footR).position, .3f); // the raised shin
            }
        }

        void KickIk(FighterState s, FighterState o, float weight, float dt)
        {
            bool live = IsStandingKick(s);
            kickHold = live ? 1f : Mathf.MoveTowards(kickHold, 0f, dt / .16f);
            if (kickHold <= 0f) { kickTurn = 0f; return; }
            kickTurn = Mathf.Max(0f, kickTurn - 480f * dt); // it comes back round the other body, not through it from one frame to the next
            bool disguised = live && FightSim.Disguised(s);
            if (kickWasDisguised && !disguised) kickTurn = 0f; // Build 019: the question mark kick turns over the top: the body it went round is below it now
            kickWasDisguised = disguised;
            float sc = s.Scale;
            if (live)
            {
                kickLeft = CombatGeometry.LimbSide(s, s.move.Limb) < 0;
                kickAim = s.aimDir.sqrMagnitude > .01f ? CombatGeometry.Flat(s.aimDir).normalized : s.Forward;
                kickOut = CombatGeometry.RightOf(kickAim) * (kickLeft ? -1f : 1f);
                kickAt = Vector3.zero;
            }
            Transform up = kickLeft ? uLegL : uLegR, low = kickLeft ? lLegL : lLegR, foot = kickLeft ? footL : footR, toes = kickLeft ? toesL : toesR;
            bool other = Opponent != null && Opponent.Valid && o != null;
            Vector3 line = s.Forward; // from the hip to what is kicked
            if (live)
            {
                float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, rc = Mathf.Max(.001f, s.TotalTime - ae), k;
                if (s.moveTime < su) k = CombatGeometry.Smooth((s.moveTime / su - .45f) / .55f);
                else if (s.moveTime < ae) k = 1;
                else k = 1 - CombatGeometry.Smooth((s.moveTime - ae) / (rc * .55f));
                Vector3 goal = CombatGeometry.StrikeTip(s, s.moveTime); float near = 0;
                if (other)
                {
                    Opponent.KickTarget(o, FightSim.Disguised(s) ? StrikeLevel.Body : s.move.Level, out var at, out var sim); kickAt = at; // Build 019: the question mark kick goes for the body first
                    // a kick that will land goes for what you can see, one that falls short stays short
                    near = 1 - CombatGeometry.Smooth((Vector3.Distance(CombatGeometry.StrikeTip(s, Mathf.Max(0, ae - 1e-4f)), sim) - .30f * sc) / (.40f * sc));
                    Vector3 to = at - up.position; float far = to.magnitude, leg = (low.position - up.position).magnitude + (foot.position - low.position).magnitude;
                    line = to / Mathf.Max(far, .01f);
                    goal = Vector3.Lerp(goal, up.position + line * Mathf.Min(leg * .985f, far + .06f * sc), near);
                }
                TwoBone(up, low, foot, goal, k * Mathf.Lerp(.55f, 1f, near) * weight);
                if (toes != null && k > 0f)
                {
                    // the instep in line with the shin
                    Vector3 shin = (foot.position - low.position).normalized, toe = (toes.position - foot.position).normalized;
                    float bend = Vector3.Angle(shin, toe) - 32f;
                    if (bend > 0f) foot.rotation = Quaternion.AngleAxis(bend * k * weight * .8f, Vector3.Cross(toe, shin).normalized) * foot.rotation;
                }
            }
            else if (other) line = (Opponent.hips.position - up.position).normalized;
            if (other) StopLeg(up, low, foot, kickLeft ? soleL : soleR, line, o.guard != GuardLevel.None || o.mode == FighterMode.Blockstun, kickHold * weight);
        }

        /// <summary>Swings the leg in from its own side until it lies on the other body, and no further.</summary>
        void StopLeg(Transform up, Transform low, Transform foot, in Sole sole, Vector3 line, bool arms, float w)
        {
            const float Step = 6f, Widest = 90f, Give = .012f;
            Vector3 axis = Vector3.Cross(line, kickOut);
            if (axis.sqrMagnitude < 1e-4f || w <= 0f) return;
            axis.Normalize();
            Opponent.BuildTubes(arms);
            shape ??= ShapeOf(charKey);
            Vector3 hip = up.position, knee = low.position - hip, ankle = foot.position - hip;
            float cm = .01f * bodyScale;
            for (int i = 0; i < 6; i++)
            {
                float q = i / 5f; legAt[i] = Vector3.Lerp(knee, ankle, q);
                legThick[i] = (q < .5f ? Mathf.Lerp(shape[15], shape[16], q * 2f) : Mathf.Lerp(shape[16], shape[17], q * 2f - 1f)) * cm;
            }
            // the foot: the heel, the instep, and both sides of the ball and of the toes (the shin presses into the skin a little, the toes don't)
            Vector3 heel = sole.foot.TransformPoint(sole.heel) - hip, ball = sole.foot.TransformPoint(sole.ball) - hip, tip = sole.toes.TransformPoint(sole.tip) - hip;
            legAt[6] = Vector3.Lerp(heel, ankle, .35f); legThick[6] = 4f * cm;
            legAt[7] = Vector3.Lerp(ankle, ball, .55f); legThick[7] = 4.6f * cm;
            Vector3 wide = Vector3.Cross(ankle - heel, ball - heel).normalized * (2.5f * cm);
            Vector3 front = Vector3.Lerp(ball, ankle, .15f), toes = tip + (tip - ball) * .5f;
            legAt[8] = front - wide; legAt[9] = front + wide; legThick[8] = legThick[9] = 3.5f * cm;
            legAt[10] = toes - wide; legAt[11] = toes + wide; legThick[10] = legThick[11] = 3f * cm;
            // in from the outside: a leg that has swung past the body must not pop out on its far side
            float open = -1f, shut = -1f;
            for (float a = Widest; a >= 0f; a -= Step)
            {
                if (Inside(hip, axis, a) <= Give * bodyScale) { open = a; continue; }
                if (open < 0f) continue; // it starts inside: too close to swing that wide
                shut = a; break;
            }
            if (open >= 0f && shut >= 0f) // something is in the way
            {
                for (int i = 0; i < 5; i++) { float m = (open + shut) * .5f; if (Inside(hip, axis, m) > Give * bodyScale) shut = m; else open = m; }
                kickTurn = Mathf.Max(kickTurn, open);
            }
            legTurn = Quaternion.AngleAxis(kickTurn * w, axis); legHip = hip;
            if (kickTurn > 0f) up.rotation = legTurn * up.rotation;
        }

        float shinUp;

        /// <summary>The check: weight on the back leg, the lead knee up and turned out, the shin hanging like a fence post, hands at home. (It was a knee strike
        /// that turned them side on and drove the knee into the other one's hip.)</summary>
        void LiftShin(FighterState s, float weight, float dt)
        {
            shinUp = s.mode == FighterMode.Check
                ? CombatGeometry.Smooth(s.modeTime / .10f) * (1f - CombatGeometry.Smooth((s.modeTime - (s.modeDuration - .14f)) / .14f))
                : Mathf.MoveTowards(shinUp, 0f, dt / .10f);
            float w = shinUp * weight;
            if (w <= .001f) return;
            bool left = s.LeadSide < 0;
            Transform up = left ? uLegL : uLegR, low = left ? lLegL : lLegR, foot = left ? footL : footR, stand = left ? footR : footL;
            Vector3 f = s.Forward, aside = s.Right * s.LeadSide, at = stand.position, ankle = foot.position; Quaternion flat = stand.rotation, was = foot.rotation;
            hips.position += (f * -.04f - aside * .05f + Vector3.up * .01f) * (bodyScale * w);
            StandOn(left ? uLegR : uLegL, left ? lLegR : lLegL, stand, at, flat, Vector3.zero);
            Rot(spine, root.right, 5f * w);
            Vector3 hip = up.position, turned = (f * .80f + aside * .52f).normalized;
            Vector3 knee = hip + (turned - Vector3.up * .10f).normalized * (low.position - hip).magnitude;
            Vector3 shin = knee + (Vector3.down + aside * .10f - f * .12f).normalized * (foot.position - low.position).magnitude;
            TwoBonePole(up, low, foot, Vector3.Lerp(ankle, shin, w), Vector3.Lerp(low.position, knee, w), 1f);
            foot.rotation = Quaternion.Slerp(was, FootLook(turned - Vector3.up * .30f, Vector3.up) * (left ? footRestL : footRestR), w); // the toes hang a little
        }

        float Inside(Vector3 hip, Vector3 axis, float angle)
        {
            var turn = Quaternion.AngleAxis(angle, axis); float most = -9f;
            for (int i = 0; i < LegPoints; i++) most = Mathf.Max(most, Opponent.Depth(hip + turn * legAt[i], legThick[i]));
            return most;
        }

        /// <summary>Where this fighter's kick meets the skin of the other one: the flash and the sweat come from there. (The simulation's own point is in
        /// the middle of the body, at the height of a fighter who stands up straight.)</summary>
        public Vector3 KickSpot(bool blocked, Vector3 otherwise)
        {
            if (!Valid || Opponent == null || !Opponent.Valid || kickHold <= 0f || kickAt == Vector3.zero) return otherwise;
            Vector3 from = (kickOut - kickAim * .45f).normalized;
            Opponent.BuildTubes(blocked);
            float lo = 0f, hi = .45f;
            for (int i = 0; i < 7; i++) { float m = (lo + hi) * .5f; if (Opponent.Depth(kickAt + from * m, 0f) > 0f) lo = m; else hi = m; }
            return kickAt + from * (hi + .02f);
        }
    }
}
