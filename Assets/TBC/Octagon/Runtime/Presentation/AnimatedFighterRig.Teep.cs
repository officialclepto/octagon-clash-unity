using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 019: the teep, posed over the stance (no clip: the game has no front kick, and a roundhouse clip swung the leg in from the side).
    /// The weight goes onto the rear foot, which stays where the stance put it, the body leans back, the lead knee comes up with the foot tucked
    /// under it, and the sole drives straight out at the belly, toes up. When it lands the sole stops on the skin (the simulation's point is in
    /// the middle of the body); when it falls short it stays short. Over the first half of the recovery the leg comes back into the stance.
    /// </summary>
    public sealed partial class AnimatedFighterRig
    {
        /// <summary>Labs: the sole's distance from the other one's skin while the teep is landing (m; below 0 it is inside), and the sole itself.</summary>
        public float DebugTeepGap { get; private set; } = 9f;
        public Vector3 DebugTeepSole { get; private set; }

        void TeepIk(FighterState s, FighterState o, float weight, float dt)
        {
            if (!IsStandingStrike(s) || s.move.Path != StrikePath.Push || weight <= .001f) return;
            bool left = CombatGeometry.LimbSide(s, s.move.Limb) < 0;
            float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, rc = Mathf.Max(.001f, s.TotalTime - ae), sc = s.Scale;
            // up over the windup, out while it lands, back into the stance over the first part of the recovery
            float ext = s.moveTime < su ? CombatGeometry.Smooth(s.moveTime / su) : s.moveTime < ae ? 1f : 1f - CombatGeometry.Smooth((s.moveTime - ae) / (rc * .6f));
            float k = ext * weight;
            if (k <= .001f) return;
            Transform up = left ? uLegL : uLegR, low = left ? lLegL : lLegR, foot = left ? footL : footR;
            Transform sUp = left ? uLegR : uLegL, sLow = left ? lLegR : lLegL, sFoot = left ? footR : footL;
            Vector3 F = s.aimDir.sqrMagnitude > .01f ? CombatGeometry.Flat(s.aimDir).normalized : s.Forward;

            Vector3 standAt = sFoot.position; Quaternion standRot = sFoot.rotation;
            // where the sole goes: the simulation's path (chamber, then straight out), and at full stretch the skin of his belly if it reaches
            Vector3 goal = CombatGeometry.StrikeTip(s, s.moveTime);
            bool other = Opponent != null && Opponent.Valid && o != null;
            if (other)
            {
                Opponent.KickTarget(o, StrikeLevel.Body, out var at, out var simAt);
                float near = 1f - CombatGeometry.Smooth((Vector3.Distance(CombatGeometry.StrikeTip(s, Mathf.Max(0f, ae - 1e-4f)), simAt) - .30f * sc) / (.40f * sc));
                if (near > 0f)
                {
                    Opponent.BuildTubes(o.guard != GuardLevel.None || o.mode == FighterMode.Blockstun);
                    float lo = 0f, hi = .5f;
                    for (int i = 0; i < 8; i++) { float m = (lo + hi) * .5f; if (Opponent.Depth(at - F * m, 0f) > 0f) lo = m; else hi = m; }
                    Vector3 skin = at - F * hi + F * (.006f * sc); // pressed in a little
                    float out_ = CombatGeometry.Smooth((CombatGeometry.Extension(s, s.moveTime) - .45f) / .37f);
                    goal = Vector3.Lerp(goal, skin, near * out_);
                }
            }

            // the foot turns sole first as the knee comes up: toes up, the top of the foot back toward himself
            Quaternion want = FootLook((Vector3.up * .9f + F * .3f).normalized, -F) * (left ? footRestL : footRestR);
            float turn = CombatGeometry.Smooth(ext * 1.6f) * weight;
            foot.rotation = Quaternion.Slerp(foot.rotation, want, turn);
            var sole = left ? soleL : soleR;
            Vector3 mid = Vector3.Lerp(sole.foot.TransformPoint(sole.heel), sole.foot.TransformPoint(sole.ball), .55f);
            Vector3 ankle = goal - (mid - foot.position);

            // the weight over the rear foot, which stays on the mat where it was. The upper body leans back; the hips go back too, unless the
            // belly is further than the leg reaches: then they drive in behind the foot (as a real teep does), up to 20 cm
            float leg = (low.position - up.position).magnitude + (foot.position - low.position).magnitude;
            float lean = -.07f * bodyScale * k;
            float need = Vector3.Distance(up.position + F * lean, ankle) - leg * .97f;
            float drive = need > 0f ? Mathf.Min(need, .20f * bodyScale) : 0f;
            hips.position += F * (lean + drive) + Vector3.up * (.015f * bodyScale * k);
            StandOn(sUp, sLow, sFoot, standAt, standRot, Vector3.zero);
            Rot(spine, root.right, -8f * k);
            if (chest != null && chest != spine) Rot(chest, root.right, -4f * k);
            Vector3 pole = up.position + F * (.6f * sc) + Vector3.up * (.35f * sc); // the knee up and forward, over the foot
            Quaternion keep = foot.rotation;
            TwoBonePole(up, low, foot, ankle, pole, k);
            foot.rotation = Quaternion.Slerp(foot.rotation, keep, weight);

            if (other && s.InActive)
            {
                DebugTeepSole = Vector3.Lerp(sole.foot.TransformPoint(sole.heel), sole.foot.TransformPoint(sole.ball), .55f);
                DebugTeepGap = -Opponent.Depth(DebugTeepSole, 0f);
            }
        }
    }
}
