using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007 reversals. The bottom fighter comes out on top without anybody standing up (the standing takedown clips played
    /// here before: both fighters were on their feet for a moment and fell down again).
    ///
    /// Hip bump sweep, out of the guard: the legs open, the bottom fighter sits up with one hand posted behind and one over the
    /// shoulder, drives the hips in and bumps the other one over backwards, follows with a knee down and ends up kneeling in the
    /// other one's guard. Bridge and roll, out of the mount: feet planted, hips up high, over one shoulder, and the fighter who
    /// sat on top lands on the back. Technique only, nothing copied.
    ///
    /// Each turn runs on a smooth curve through four poses: the ground pose they were in, two poses worked out here, and the ground
    /// pose they end in. Both posers work from the simulation state alone, so the bodies stay together.
    /// </summary>
    public sealed partial class FighterPoser
    {
        bool hasFront;
        Vector3 front; // which way the front of the body faces while it turns over

        // parts of a pose that travel on the curve
        const int Hips = 0, Chest = 1, Skull = 2, HandL = 3, HandR = 4, FootL = 5, FootR = 6, ElbowL = 7, ElbowR = 8, KneeL = 9, KneeR = 10,
                  Look = 11, ToeL = 12, ToeR = 13, SoleL = 14, SoleR = 15, Parts = 16;
        readonly Vector3[][] turn = { new Vector3[Parts], new Vector3[Parts], new Vector3[Parts], new Vector3[Parts] };
        readonly float[] turnAt = { 0f, .3f, .62f, 1f };
        readonly GroundState before = new GroundState();

        struct Torso { public Vector3 hips, chest, head; }

        /// <summary>The two poses in between, for the fighter coming out on top (up) and the one going under. B = where the hips of the old
        /// bottom fighter were, a = the way that fighter's head pointed, r = the side they turn to, back = how deep this body is at the shoulder blades.</summary>
        static Torso TurnTorso(bool roll, bool top, int key, Vector3 B, Vector3 a, Vector3 r, float sc, float back)
        {
            Vector3 up = Vector3.up;
            Torso t;
            if (!roll && top)
            {
                if (key == 1) // sitting up into the other one, hips driving in
                {
                    t.hips = B + (-a * .05f + up * .29f) * sc;
                    t.chest = t.hips + (a * .20f + up * .40f + r * .04f) * sc;
                    t.head = t.chest + (-a * .06f + up * .15f + r * .03f) * sc;
                }
                else // up on one knee, leaning over
                {
                    t.hips = B + (-a * .13f + up * .45f + r * .04f) * sc;
                    t.chest = t.hips + (-a * .14f + up * .42f + r * .03f) * sc;
                    t.head = t.chest + (-a * .08f + up * .14f) * sc;
                }
            }
            else if (!roll)
            {
                if (key == 1) // bumped off balance
                {
                    t.hips = B + (-a * .34f + up * .48f + r * .04f) * sc;
                    t.chest = t.hips + (-a * .13f + up * .42f + r * .10f) * sc;
                    t.head = t.chest + (-a * .01f + up * .15f + r * .03f) * sc;
                }
                else // going over backwards, chin tucked
                {
                    t.hips = B + (-a * .42f + up * .22f + r * .05f) * sc;
                    t.chest = t.hips + (-a * .37f + up * .22f + r * .07f) * sc;
                    t.head = t.chest + (-a * .11f + up * .13f) * sc;
                }
            }
            else if (top)
            {
                if (key == 1) // the bridge: hips up high, shoulders on the mat
                {
                    t.hips = B + (up * .45f + r * .05f) * sc;
                    t.chest = B + (a * .42f + up * (back + .02f) + r * .05f) * sc;
                    t.head = t.chest + (a * .17f - up * .03f) * sc;
                }
                else // over the shoulder
                {
                    t.hips = B + (a * .04f + r * .25f + up * .41f) * sc;
                    t.chest = t.hips + (a * .36f + r * .15f + up * .16f) * sc;
                    t.head = t.chest + (a * .13f + r * .05f + up * .10f) * sc;
                }
            }
            else
            {
                if (key == 1) // lifted and tipped
                {
                    t.hips = B + (a * .20f + r * .11f + up * .63f) * sc;
                    t.chest = t.hips + (a * .18f + r * .16f + up * .38f) * sc;
                    t.head = t.chest + (a * .10f + r * .06f + up * .12f) * sc;
                }
                else // on the side, next to the other one
                {
                    t.hips = B + (a * .28f + r * .47f + up * .22f) * sc;
                    t.chest = t.hips + (a * .40f + r * .06f + up * .06f) * sc;
                    t.head = t.chest + (a * .17f + r * .01f + up * .06f) * sc;
                }
            }
            return t;
        }

        void ReversalTargets(FighterState s, FighterState o, GroundState g, float dt, out Vector3 pelvis, out Vector3 chest, out Vector3 head,
            out Vector3 handL, out Vector3 handR, out Vector3 footL, out Vector3 footR,
            out Vector3 poleArmL, out Vector3 poleArmR, out Vector3 poleLegL, out Vector3 poleLegR)
        {
            bool roll = g.turnedFrom == GroundPosition.Mount, top = s.index == g.top;
            Vector3 up = Vector3.up, a = g.oldAxis, r = g.turnTo, B = g.oldBot;
            float k = Mathf.Clamp01(s.modeTime / Mathf.Max(.1f, s.modeDuration)), sc = s.Scale, so = o.Scale;
            turnAt[1] = roll ? .28f : .30f; turnAt[2] = roll ? .60f : .62f;

            // where they come from and where they end up: the ground poses themselves
            before.top = 1 - g.top; before.axis = a; before.position = g.turnedFrom; before.passTime = -1; before.timer = before.lastStrike = 1f; before.effort = 0;
            before.side = g.oldSide; before.posTime = -1f; before.was = g.turnedFrom; // Build 012: from half guard, on the side it was on
            var first = turn[0]; var last = turn[3];
            Fill(first, s, o, before, B, dt);
            Fill(last, s, o, g, (top ? o : s).pos, 0f);
            for (int n = 1; n < 3; n++)
            for (int i = 0; i < Parts; i++) turn[n][i] = Vector3.Lerp(first[i], last[i], turnAt[n]);

            float near = Vector3.Dot(CombatGeometry.RightOf(a), r); // +1: they go over to the right-hand side of a
            BackOf(s.def, out _, out float myBack); BackOf(o.def, out _, out float itsBack);
            for (int n = 1; n < 3; n++)
            {
                var p = turn[n];
                var me = TurnTorso(roll, top, n, B, a, r, sc, myBack);
                var it = TurnTorso(roll, !top, n, B, a, r, so, itsBack);
                p[Hips] = me.hips; p[Chest] = me.chest; p[Skull] = me.head; p[Look] = it.head;
                // the hand, foot and knee on the side they turn to, and the far ones
                bool nearLeft = top ? near > 0 : near < 0; // on the back with the head along a the left side is the right-hand side of a
                int hn = nearLeft ? HandL : HandR, hf = nearLeft ? HandR : HandL, fn = nearLeft ? FootL : FootR, ff = nearLeft ? FootR : FootL;
                int en = nearLeft ? ElbowL : ElbowR, ef = nearLeft ? ElbowR : ElbowL, kn = nearLeft ? KneeL : KneeR, kf = nearLeft ? KneeR : KneeL;
                int tn = nearLeft ? ToeL : ToeR, tf = nearLeft ? ToeR : ToeL, sn = nearLeft ? SoleL : SoleR, sf = nearLeft ? SoleR : SoleL;
                if (!roll && top)
                {
                    if (n == 1)
                    {
                        p[fn] = B + (-a * .44f + r * .30f) * sc + up * .03f; p[ff] = B + (-a * .44f - r * .30f) * sc + up * .03f;
                        p[kn] = up - a * .2f + r * .45f; p[kf] = up - a * .2f - r * .45f;
                        p[hf] = B + (a * .40f - r * .26f) * sc + up * .05f; p[ef] = a * .7f - r * .5f + up * .2f; // posted behind
                        p[hn] = it.chest + (r * .14f + up * .10f - a * .06f) * so; p[en] = r * .9f + up * .3f;     // over the shoulder
                        p[tn] = p[tf] = -a; p[sn] = p[sf] = up;
                    }
                    else
                    {
                        p[fn] = B + (a * .10f + r * .20f) * sc + up * .06f; p[ff] = B + (-a * .34f - r * .34f) * sc + up * .03f;
                        p[kn] = -a * .9f - up * .5f + r * .25f; p[kf] = up * .6f - a * .7f - r * .5f;
                        p[hn] = it.chest + (r * .12f + up * .12f) * so; p[hf] = it.chest + (-r * .12f + up * .12f) * so;
                        p[en] = r * .9f + a * .3f - up * .2f; p[ef] = -r * .9f + a * .3f - up * .2f;
                        p[tn] = (-up * .95f + a * .30f).normalized; p[sn] = -a; p[tf] = -a; p[sf] = up;
                    }
                }
                else if (!roll)
                {
                    if (n == 1)
                    {
                        p[fn] = B + (-a * .54f + r * .21f) * sc + up * .06f; p[ff] = B + (-a * .54f - r * .21f) * sc + up * .06f;
                        p[hn] = me.chest + (-a * .12f + r * .46f - up * .20f) * sc; p[en] = r * .7f + up * .4f - a * .3f;   // reaching for the mat
                        p[hf] = it.chest + (-r * .14f + up * .06f) * so; p[ef] = -r * .9f - up * .3f;
                    }
                    else
                    {
                        p[fn] = B + (-a * .16f + r * .46f) * sc + up * .15f; p[ff] = B + (-a * .16f - r * .46f) * sc + up * .15f;
                        p[kn] = up * .9f + r * .8f; p[kf] = up * .9f - r * .8f;
                        p[hn] = me.chest + (-a * .10f + r * .50f) * sc; p[hn].y = .05f; p[en] = r * .5f + up * .5f + a * .4f;
                        p[hf] = it.chest + (-r * .18f + up * .02f) * so; p[ef] = -r * .9f + up * .2f;
                        p[tn] = (a + r * .5f).normalized; p[tf] = (a - r * .5f).normalized; p[sn] = p[sf] = up;
                    }
                }
                else if (top)
                {
                    if (n == 1)
                    {
                        p[fn] = B + (-a * .40f + r * .20f) * sc + up * .02f; p[ff] = B + (-a * .40f - r * .18f) * sc + up * .02f;
                        p[kn] = up + r * .25f; p[kf] = up - r * .2f;
                        p[hn] = it.chest + (r * .16f - up * .10f) * so; p[hf] = it.chest + (-r * .16f - up * .10f) * so;
                        p[en] = r - up * .2f; p[ef] = -r - up * .2f;
                        p[tn] = p[tf] = -a; p[sn] = p[sf] = up;
                    }
                    else
                    {
                        p[fn] = B + (-a * .42f + r * .14f) * sc + up * .05f; p[ff] = B + (-a * .30f + r * .46f) * sc + up * .30f;
                        p[kn] = r * .8f + a * .4f - up * .1f; p[kf] = r * .6f + a * .5f + up * .5f;
                        p[hn] = me.chest + (r * .34f + a * .16f) * sc; p[hn].y = .05f; p[en] = r * .4f + a * .6f + up * .2f;
                        p[hf] = it.chest + up * (.15f * so); p[ef] = up * .8f + a * .3f;
                        p[tn] = -a; p[sn] = -r; p[tf] = (-a + r * .4f).normalized; p[sf] = up;
                    }
                }
                else
                {
                    if (n == 1)
                    {
                        p[fn] = first[fn] + up * (.18f * sc) + r * (.04f * sc); p[ff] = first[ff] + up * (.14f * sc);
                        p[hf] = B + (a * .72f - r * .26f) * sc + up * .05f; p[ef] = -r * .8f + up * .3f; // posting on the mat
                        p[hn] = it.chest + (r * .12f + up * .16f) * so; p[en] = r * .9f;                 // trapped
                    }
                    else
                    {
                        p[fn] = me.hips + (-a * .46f + r * .06f) * sc; p[fn].y = .09f; p[ff] = me.hips + (-a * .30f - r * .26f + up * .30f) * sc;
                        p[kn] = -r * .7f + a * .5f + up * .1f; p[kf] = up * .8f - r * .6f;
                        p[hn] = me.chest + (r * .30f + a * .26f) * sc; p[hn].y = .05f; p[en] = a * .5f + up * .3f;
                        p[hf] = it.chest + (r * .10f + up * .14f) * so; p[ef] = up * .7f + a * .4f;
                        p[tn] = -a; p[tf] = (-a - r * .5f).normalized; p[sn] = p[sf] = up;
                    }
                }
            }

            pelvis = Along(Hips, k); chest = Along(Chest, k); head = Along(Skull, k);
            handL = Along(HandL, k); handR = Along(HandR, k); footL = Along(FootL, k); footR = Along(FootR, k);
            footL.y = Mathf.Max(.02f, footL.y); footR.y = Mathf.Max(.02f, footR.y); handL.y = Mathf.Max(.04f, handL.y); handR.y = Mathf.Max(.04f, handR.y);
            poleArmL = Along(ElbowL, k); poleArmR = Along(ElbowR, k); poleLegL = Along(KneeL, k); poleLegR = Along(KneeR, k);
            groundTwist = 0;
            hasLook = true; lookAt = Along(Look, k);
            hasFootPose = true;
            footFwdOvL = Along(ToeL, k).normalized; footFwdOvR = Along(ToeR, k).normalized; footUpOvL = Along(SoleL, k).normalized; footUpOvR = Along(SoleR, k).normalized;

            // the front of the body. Over backwards it stays in one plane: from up to forward for the one sitting up, and the other way round for
            // the one falling. Over the side both turn half way round the long axis, belly to belly.
            hasFront = true;
            if (!roll) front = top ? up - a : up + a;
            else
            {
                float half = CombatGeometry.Smooth((k - .12f) / .70f) * Mathf.PI;
                front = (up * Mathf.Cos(half) + r * Mathf.Sin(half)) * (top ? 1f : -1f);
                front += a * (top ? CombatGeometry.Smooth((k - .66f) / .30f) : 1f - CombatGeometry.Smooth(k / .34f)) * .6f; // kneeling or sitting up: straight ahead
            }
        }

        /// <summary>One of the ground poses as a point of the curve.</summary>
        void Fill(Vector3[] p, FighterState s, FighterState o, GroundState g, Vector3 B, float dt)
        {
            GroundTargets(s, o, g, B, dt, out p[Hips], out p[Chest], out p[Skull], out p[HandL], out p[HandR], out p[FootL], out p[FootR],
                out p[ElbowL], out p[ElbowR], out p[KneeL], out p[KneeR]);
            p[Look] = lookAt; p[ToeL] = footFwdOvL; p[ToeR] = footFwdOvR; p[SoleL] = footUpOvL; p[SoleR] = footUpOvR;
        }

        /// <summary>A smooth curve through the four poses that starts and ends at rest.</summary>
        Vector3 Along(int part, float k)
        {
            int i = k < turnAt[1] ? 0 : k < turnAt[2] ? 1 : 2;
            float h = turnAt[i + 1] - turnAt[i], u = Mathf.Clamp01((k - turnAt[i]) / h), u2 = u * u, u3 = u2 * u;
            Vector3 p = turn[i][part], q = turn[i + 1][part];
            Vector3 mp = i == 0 ? Vector3.zero : (q - turn[i - 1][part]) * (h / (turnAt[i + 1] - turnAt[i - 1]));
            Vector3 mq = i == 2 ? Vector3.zero : (turn[i + 2][part] - p) * (h / (turnAt[i + 2] - turnAt[i]));
            return p * (2 * u3 - 3 * u2 + 1) + mp * (u3 - 2 * u2 + u) + q * (3 * u2 - 2 * u3) + mq * (u3 - u2);
        }
    }
}
