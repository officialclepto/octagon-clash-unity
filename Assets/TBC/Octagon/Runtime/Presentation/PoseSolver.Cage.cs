using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 017: the clinch against the cage. The man pinned there stands with his back flat on the chain-link, his hips on it, his head up;
    /// his arms fight the tie (an underhook in under the other's armpit and onto his back, the other arm over the top, or both arms over a
    /// body lock), and when a double leg comes in he sprawls on the head and a hand goes back to the fence. The man who pins him locks his
    /// hands round the back (two underhooks) or takes one underhook and a collar tie, puts his head in the chest and leans his weight in;
    /// when he shoots he drops his level, his head on the hip and his arms round the backs of the legs. All of it eases in and out.
    /// </summary>
    public sealed partial class FighterPoser
    {
        float poseDt = 1f / 60f;
        float cagePin, cageLock, cageLeanW, cageShotW;
        /// <summary>Labs.</summary>
        public float CagePin => cagePin;
        public float CageShotWeight => cageShotW;

        static float Ease(float now, float to, float dt, float rate) => Mathf.MoveTowards(now, to, dt * rate);

        /// <summary>The outward normal of the fence side nearest a point, and where on the fence behind it is (flat).</summary>
        static Vector3 FenceBehind(Vector3 p, out Vector3 n)
        {
            int side = 0; float most = float.MinValue;
            for (int i = 0; i < 8; i++) { float d = Vector3.Dot(CombatGeometry.Flat(p), FightSim.WallNormal(i)); if (d > most) { most = d; side = i; } }
            n = FightSim.WallNormal(side);
            Vector3 f = CombatGeometry.Flat(p);
            return f + n * (Arena.FenceApothem - Vector3.Dot(f, n));
        }

        void CageDominant(FighterState s, FighterState ctl, in ClinchFrame cf, ref Vector3 pelvis, ref Vector3 chest, ref Vector3 head,
            ref Vector3 handL, ref Vector3 handR, ref Vector3 poleL, ref Vector3 poleR)
        {
            float dt = poseDt, sc = s.Scale, cs = ctl.Scale;
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            bool pinned = cf.press > .45f;
            cagePin = Ease(cagePin, pinned ? 1f : 0f, dt, 3f);
            cageLock = Ease(cageLock, s.clinchHooks >= 2 ? 1f : 0f, dt, 4f);
            cageLeanW = Ease(cageLeanW, s.cageLean && pinned ? 1f : 0f, dt, 5f);
            cageShotW = Ease(cageShotW, s.cageShot ? 1f : 0f, dt, 7f);
            if (cagePin <= 0f && cageShotW <= 0f) return;

            // which way is "behind his back": the axis, at the height of his lower ribs
            Vector3 waist = ctl.pos + up * (1.08f * cs) + cf.axis * (.13f * cs);
            // the tie: hands round the back (two underhooks: locked; one: one under the armpit, one on the collar)
            float hands = cagePin * (1f - cf.pull) * (s.move == null ? 1f : .35f);
            Vector3 lockL = waist - R * (.035f * sc) + up * (.03f * sc), lockR = waist + R * (.035f * sc);
            Vector3 underL = waist + up * (.20f * cs) - R * (.16f * cs);
            Vector3 hL = Vector3.Lerp(underL, lockL, cageLock), hR = Vector3.Lerp(handR, lockR, cageLock);
            handL = Vector3.Lerp(handL, hL, hands); handR = Vector3.Lerp(handR, hR, hands);
            Vector3 underPole = -up * .45f - F * .15f;
            poleL = Vector3.Lerp(poleL, underPole - R * .7f, hands); poleR = Vector3.Lerp(poleR, underPole + R * .7f, hands * cageLock);
            // the head in his chest, the weight into him
            float lean = cagePin * (.35f + .65f * cageLeanW);
            pelvis += F * (.07f * lean * sc) - up * (.05f * cageLeanW * sc);
            chest += F * (.06f * lean * sc) - up * (.04f * cageLeanW * sc);
            head = Vector3.Lerp(head, CombatGeometry.Flat(ctl.pos - cf.axis * (.17f * cs)) + up * (1.30f * cs) + cf.side * (.09f * sc), .45f * lean);

            if (cageShotW > 0f)
            {
                // the double leg: down to his hips, head on the hip, arms round the backs of the thighs
                float w = CombatGeometry.Smooth(cageShotW);
                Vector3 hip = ctl.pos + up * (.92f * cs) - cf.axis * (.10f * cs);
                pelvis = Vector3.Lerp(pelvis, s.pos + up * (.62f * sc) - F * (.10f * sc), w);
                chest = Vector3.Lerp(chest, s.pos + up * (.95f * sc) + F * (.28f * sc), w);
                head = Vector3.Lerp(head, hip + cf.side * (.17f * cs) + up * (.05f * cs), w);
                Vector3 thighs = ctl.pos + up * (.55f * cs) + cf.axis * (.10f * cs);
                handL = Vector3.Lerp(handL, thighs - R * (.13f * cs), w); handR = Vector3.Lerp(handR, thighs + R * (.13f * cs), w);
                poleL = Vector3.Lerp(poleL, -R * .8f + up * .2f, w); poleR = Vector3.Lerp(poleR, R * .8f + up * .2f, w);
            }
        }

        void CageHeld(FighterState s, FighterState o, in ClinchFrame cf, ref Vector3 pelvis, ref Vector3 chest, ref Vector3 head,
            ref Vector3 handL, ref Vector3 handR, ref Vector3 poleL, ref Vector3 poleR)
        {
            float dt = poseDt, sc = s.Scale, os = o.Scale;
            Vector3 F = s.Forward, R = s.Right, up = Vector3.up;
            bool pinned = cf.press > .45f;
            cagePin = Ease(cagePin, pinned ? 1f : 0f, dt, 3f);
            cageShotW = Ease(cageShotW, s.cageShot ? 1f : 0f, dt, 7f);
            if (cagePin <= 0f && cageShotW <= 0f) return;
            float pin = CombatGeometry.Smooth(cagePin) * (1f - cf.pull);

            // back flat on the chain-link: hips and shoulders go back onto it, the chest comes up
            Vector3 wall = FenceBehind(s.pos, out var n);
            float gap = Vector3.Dot(wall - CombatGeometry.Flat(s.pos), n); // from where he stands to the fence
            Vector3 hipsOn = CombatGeometry.Flat(s.pos) + n * Mathf.Max(0f, gap - .14f * sc) + up * pelvis.y;
            Vector3 backOn = CombatGeometry.Flat(s.pos) + n * Mathf.Max(0f, gap - .17f * sc) + up * chest.y;
            pelvis = Vector3.Lerp(pelvis, Vector3.Lerp(pelvis, hipsOn, .9f), pin);
            chest = Vector3.Lerp(chest, Vector3.Lerp(chest, backOn, .75f) + up * (.04f * sc), pin);
            head += up * (.03f * pin * sc);

            // the tie he fights: with an underhook (over-under) one hand goes under the armpit onto the shoulder blade, the other over the top on
            // the triceps; with none (a body lock on him) both arms come over the top, forearms across the shoulders
            if (!s.blockHeld && s.move == null)
            {
                Vector3 oBack = o.pos - o.Forward * (.12f * os) + up * (1.30f * os);
                Vector3 shL = CombatGeometry.Shoulder(o, 1), shR = CombatGeometry.Shoulder(o, -1); // the other man's shoulders that face my left and right hands
                Vector3 under = oBack + o.Right * (.10f * os);
                Vector3 over = shR - up * (.10f * os) - o.Forward * (.06f * os);
                Vector3 tieL, tieR;
                if (s.clinchHooks >= 1) { tieL = over + R * 0f; tieR = under; }
                else { tieL = shL + up * (.03f * os) - o.Forward * (.08f * os); tieR = shR + up * (.03f * os) - o.Forward * (.08f * os); }
                handL = Vector3.Lerp(handL, tieL, pin * .85f); handR = Vector3.Lerp(handR, tieR, pin * .85f);
                if (s.clinchHooks >= 1) poleR = Vector3.Lerp(poleR, -up * .6f + R * .5f, pin);
            }

            if (cageShotW > 0f)
            {
                // the double leg comes: hips back into the fence, chest over his head, a hand on the head (the whizzer) and the other back on the fence
                float w = CombatGeometry.Smooth(cageShotW);
                Vector3 oHead = CombatGeometry.HeadCenter(o) - up * (.35f * os);
                handL = Vector3.Lerp(handL, oHead + F * (.08f * os) + up * (.06f * os), w);
                handR = Vector3.Lerp(handR, wall + up * (1.05f * sc) + R * (.30f * sc) - n * .03f, w * (s.blockHeld ? .2f : 1f));
                chest += (F * .10f - up * .06f) * (w * sc);
                poleR = Vector3.Lerp(poleR, R * .8f + n * .2f, w);
            }
        }
    }
}
