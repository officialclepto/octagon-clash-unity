using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 017: footwork. The step clips cover a quarter of the ground the simulation moves a fighter over (Step_Forward's feet grip at
    /// .27 m/s, a fighter in his guard walks at 1.2), so the feet skated over the mat. Now each foot stands where it was put down until the
    /// stance has moved off it, then steps to where the stance will be. The foot on the side he moves to goes first and the other one is
    /// dragged up after it, as fighters move: forward the lead foot steps and the rear one follows, back the rear foot goes first, to the side
    /// the near foot opens and the far one closes. One foot moves at a time, so there is always one on the mat. Standing still, a foot that
    /// has been left out of its stance comes back with a small step.
    /// </summary>
    public sealed partial class AnimatedFighterRig
    {
        // the stance in the root's frame, from the idle (MeasureStance): [mirrored, foot] with foot 0 the left one
        readonly Vector3[,] stanceFoot = new Vector3[2, 2];
        readonly Quaternion[,] stanceTurn = new Quaternion[2, 2]; // the feet's turn in the root's frame (flat on the mat, toes out as in the stance)
        bool stanceKnown;
        readonly Vector3[] plant = new Vector3[2];
        readonly Vector3[] stepFrom = new Vector3[2];
        readonly bool[] moving = new bool[2];
        readonly float[] stepT = new float[2], stepDur = new float[2], stepLift = new float[2];
        bool planted;
        int lastStep = -1;
        float footworkW, settle;

        /// <summary>Feet off their plants and steps taken (labs).</summary>
        public int StepsTaken { get; private set; }
        /// <summary>How far each foot is from where it was put down, as the mat sees it (labs: 0 while it stands).</summary>
        public float FootworkWeight => footworkW;
        public bool Stepping(int f) => moving[f];
        public Vector3 PlantOf(int f) => plant[f];
        public string FootworkWhy { get; private set; } = "";
        /// <summary>Labs: the left foot this frame as the clips put it, after the footwork, and where the stance wants it.</summary>
        public Vector3 DbgClip, DbgAfter, DbgHome;
        public int DbgResets;
        /// <summary>Labs: the feet as they were before Build 017 (for the before-and-after).</summary>
        public static bool FootworkOff;

        void MeasureFootStance(int mirrored)
        {
            stanceFoot[mirrored, 0] = root.InverseTransformPoint(footL.position);
            stanceFoot[mirrored, 1] = root.InverseTransformPoint(footR.position);
            stanceTurn[mirrored, 0] = Quaternion.Inverse(root.rotation) * footL.rotation;
            stanceTurn[mirrored, 1] = Quaternion.Inverse(root.rotation) * footR.rotation;
            stanceKnown = true;
        }

        Vector3 StanceHome(int foot, Vector3 ahead)
        {
            Vector3 a = stanceFoot[0, foot], b = stanceFoot[1, foot];
            // at the stance's own ankle height on the mat (the stance was measured with the soles StanceSink under the root): the step clips lift the feet
            return root.TransformPoint(Vector3.Lerp(a, b, mirrorBlend)) + ahead + Vector3.up * StanceSink;
        }

        static bool FootworkMode(FighterState s) =>
            s.mode == FighterMode.Neutral || s.mode == FighterMode.Blockstun || s.mode == FighterMode.Slip || s.mode == FighterMode.Check;

        /// <summary>Plants and steps the feet. v: the fighter's ground velocity; w: how much of the stance shows (clips, not code poses).</summary>
        void Footwork(FighterState s, Vector3 v, float dt, float w)
        {
            bool want = !FootworkOff && stanceKnown && FootworkMode(s) && !walkingNow && !standingNow && !idlingNow && s.air < .01f;
            FootworkWhy = want ? (w < .95f ? "clipW" : "on") : !stanceKnown ? "nostance" : !FootworkMode(s) ? s.mode.ToString() : walkingNow ? "walk" : standingNow ? "stand" : idlingNow ? "idle" : "air";
            footworkW = Mathf.MoveTowards(footworkW, want ? w : 0f, dt / .15f);
            if (footworkW <= .001f || dt <= 0f) { planted = false; moving[0] = moving[1] = false; return; }

            float sc = s.Scale;
            Transform[] foot = { footL, footR }, up = { uLegL, uLegR }, low = { lLegL, lLegR };
            Quaternion[] rest = { footRestL, footRestR };
            v.y = 0f;
            float speed = v.magnitude;
            Vector3 dir = speed > .05f ? v / speed : Vector3.zero;
            // short quick steps (a fighter's shuffle): the faster he goes, the quicker they come
            // Build 019: from a standstill the first step is quick too: the body is already moving, and a slow first step left the planted leg at full
            // stretch, dragging its foot 4 cm over the canvas (feet019)
            float dur = speed > .05f ? Mathf.Clamp(.12f - speed * .02f, .095f, .12f) : .15f;
            Vector3 ahead = v * (dur * .6f); // where the stance will be when a step started now lands
            Vector3[] home = { StanceHome(0, ahead), StanceHome(1, ahead) };
            if (!planted)
            {
                for (int f = 0; f < 2; f++) { plant[f] = foot[f].position; plant[f].y = home[f].y; moving[f] = false; }
                planted = true;
            }

            // a foot pulled too far away (a teleport, a long lunge, a code pose ending) is put back under the body at once
            for (int f = 0; f < 2; f++)
            {
                Vector3 now = foot[f].position; now.y = home[f].y;
                if (CombatGeometry.Flat(plant[f] - now).magnitude > .55f * sc) { plant[f] = now; moving[f] = false; DbgResets++; }
            }

            DbgClip = foot[0].position; DbgHome = home[0];
            float[] far = { CombatGeometry.Flat(plant[0] - home[0]).magnitude, CombatGeometry.Flat(plant[1] - home[1]).magnitude };
            float go = (speed > .05f ? .05f : .10f) * sc; // Build 019: a fighter who sets off steps at once (it waited for 10 cm below .15 m/s)
            settle = speed < .1f && !moving[0] && !moving[1] && Mathf.Max(far[0], far[1]) > .035f * sc ? settle + dt : 0f;
            // the foot on the side he moves to leads; the other one may follow once the first is most of the way there
            Vector3 mid = (home[0] + home[1]) * .5f;
            int lead = Vector3.Dot(home[0] - mid, dir) >= Vector3.Dot(home[1] - mid, dir) ? 0 : 1;
            for (int n = 0; n < 2; n++)
            {
                int f = n == 0 ? lead : 1 - lead, o = 1 - f;
                if (moving[f]) continue;
                bool otherDown = !moving[o] || stepT[o] > .88f;
                bool need = far[f] > go || settle > .25f && far[f] >= far[o];
                if (!need || !otherDown) continue;
                if (f != lead && far[lead] > go && !moving[lead]) continue; // the lead foot goes first
                moving[f] = true; stepT[f] = 0f; stepFrom[f] = plant[f]; stepDur[f] = dur;
                bool drag = lastStep >= 0 && f != lastStep && speed > .15f;
                stepLift[f] = (drag ? .022f : .04f) * sc * Mathf.Clamp01(far[f] / (.06f * sc));
                settle = 0f;
            }

            float[] lift = { 0f, 0f };
            for (int f = 0; f < 2; f++)
            {
                if (!moving[f]) continue;
                stepT[f] += dt / stepDur[f];
                // the foot comes off the mat first and goes down last: it lifts, travels, and sets down (no skimming over the canvas)
                float k = CombatGeometry.Smooth(Mathf.Clamp01((stepT[f] - .12f) / .76f));
                plant[f] = Vector3.Lerp(stepFrom[f], home[f], k);
                lift[f] = stepLift[f] * Mathf.Pow(Mathf.Max(0f, CombatGeometry.Bell(stepT[f])), .6f); // sin(pi) is a hair under 0 in floats: Pow of it is NaN
                if (stepT[f] >= 1f) { plant[f] = home[f]; lastStep = f; moving[f] = false; StepsTaken++; }
            }

            for (int f = 0; f < 2; f++)
            {
                Vector3 to = plant[f] + Vector3.up * lift[f];
                // the foot flat as it stands in the stance (the step clips roll it heel to toe); a step tips the toes up a little as it lifts
                Quaternion turn = root.rotation * Quaternion.Slerp(stanceTurn[0, f], stanceTurn[1, f], mirrorBlend);
                Vector3 fwd = (turn * Quaternion.Inverse(rest[f])) * Vector3.forward;
                LegIk(up[f], low[f], foot[f], to, turn, fwd, 0f, 0f, footworkW);
                if (f == 0) DbgAfter = foot[0].position;
            }
        }
    }
}
