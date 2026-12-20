using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: finds the replay's second camera. While the first camera shows the clip, this notes where both bodies really are;
    /// then it tries spots all the way round them and takes the one that sees the most of the beaten fighter from the blow on, past
    /// the winner and between the black bars. Of spots that see as much it prefers the look over the winner's shoulder, away from
    /// the first camera and with the cage behind it.
    /// </summary>
    public sealed class ReplayScout
    {
        public const float Distance = 2.95f, Height = 1.5f, Fov = 44f;

        static readonly HumanBodyBones[] Points =
        {
            HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        };
        /// <summary>The parts of a body that can stand in the way, as thick lines between joints.</summary>
        public static readonly (HumanBodyBones a, HumanBodyBones b, float r)[] Solid =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Chest, .18f), (HumanBodyBones.Chest, HumanBodyBones.Head, .14f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, .09f), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, .09f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, .07f), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, .07f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, .06f), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, .06f),
        };

        sealed class Moment { public float weight; public Vector3 focus; public readonly Vector3[] points = new Vector3[Points.Length], from = new Vector3[Solid.Length], to = new Vector3[Solid.Length]; }
        readonly List<Moment> moments = new List<Moment>();
        float noted;
        Vector3 behind, firstCamera;
        /// <summary>How much of the beaten fighter the chosen spot sees (0..1), and how many moments it was judged by.</summary>
        public float Seen { get; private set; }
        public int Moments => moments.Count;
        /// <summary>What seeing the face counts for, next to 9 for the rest of the body.</summary>
        public float FaceWeight = 16f;

        public void Clear() { moments.Clear(); noted = float.MinValue; Seen = 0; behind = firstCamera = Vector3.zero; }

        /// <summary>Where the second camera looks: mostly at the beaten fighter, at the height their body is at.</summary>
        public static Vector3 Focus(FighterView down, FighterView up, FighterState downAt, FighterState upAt)
        {
            Transform head = down.Bone(HumanBodyBones.Head), hips = down.Bone(HumanBodyBones.Hips), other = up.Bone(HumanBodyBones.Hips);
            if (head == null || hips == null || other == null)
                return Vector3.Lerp(upAt.pos, downAt.pos, .65f) + Vector3.up * (downAt.IsDown ? .6f : 1.15f);
            Vector3 body = (head.position + hips.position) * .5f;
            Vector3 p = Vector3.Lerp(other.position, body, .65f);
            p.y = Mathf.Clamp(body.y * .75f + .25f, .42f, 1.2f); // a little above a body on the mat: the winner is in the picture too
            var crown = up.Bone(HumanBodyBones.Head);             // and all of them once they are on their feet
            if (crown != null) p.y = Mathf.Max(p.y, Mathf.Min(.9f, p.y + .42f * Mathf.Clamp01((crown.position.y - 1.25f) / .4f)));
            return p;
        }

        public static Vector3 Spot(Vector3 focus, Vector3 dir) => FightCamera.KeepInside(CombatGeometry.Flat(focus) + dir * Distance + Vector3.up * Height);

        /// <summary>First pass: note both bodies every few ticks (the rigs have just been posed for this frame).</summary>
        public void Note(FighterView down, FighterView up, FighterState downAt, FighterState upAt, float tick, float blow, Vector3 cameraAt)
        {
            if (tick - noted < 5f) return;
            noted = tick;
            var m = new Moment { weight = tick < blow - 6f ? .15f : tick < blow + 8f ? 1.5f : 1f, focus = Focus(down, up, downAt, upAt) };
            for (int i = 0; i < Points.Length; i++) { var t = down.Bone(Points[i]); if (t == null) return; m.points[i] = t.position; }
            for (int i = 0; i < Solid.Length; i++)
            {
                var a = up.Bone(Solid[i].a); var b = up.Bone(Solid[i].b);
                if (a == null || b == null) return;
                m.from[i] = a.position; m.to[i] = b.position;
            }
            moments.Add(m);
            if (tick <= blow + 5f)
            {
                behind = CombatGeometry.Flat(upAt.pos - downAt.pos); behind = behind.magnitude > .15f ? behind.normalized : -upAt.Forward;
                firstCamera = CombatGeometry.Flat(cameraAt - m.focus).normalized;
            }
        }

        /// <summary>The direction from the fighters to the best spot.</summary>
        public Vector3 Find(FighterState downAt, FighterState upAt, float aspect)
        {
            if (behind == Vector3.zero) { behind = CombatGeometry.Flat(upAt.pos - downAt.pos); behind = behind.magnitude > .15f ? behind.normalized : -upAt.Forward; }
            Vector3 best = Vector3.zero; float bestScore = float.MinValue;
            float tanV = Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), tanH = tanV * aspect;
            for (int az = 0; az < 360; az += 15)
            {
                Vector3 dir = Quaternion.AngleAxis(az, Vector3.up) * behind;
                float seen = 0, all = 0;
                foreach (var m in moments)
                {
                    Vector3 eye = Spot(m.focus, dir), fwd = (m.focus - eye).normalized, right = Vector3.Cross(Vector3.up, fwd).normalized, upv = Vector3.Cross(fwd, right);
                    for (int i = 0; i < m.points.Length; i++)
                    {
                        float w = m.weight * (i == 0 ? FaceWeight : i < 3 ? 1.5f : 1f); // the face first, then the body
                        all += w;
                        Vector3 d = m.points[i] - eye; float z = Vector3.Dot(d, fwd);
                        if (z < .4f || Mathf.Abs(Vector3.Dot(d, right)) > z * tanH * .92f || Mathf.Abs(Vector3.Dot(d, upv)) > z * tanV * .78f) continue;
                        bool hidden = false;
                        for (int k = 0; k < Solid.Length && !hidden; k++)
                            hidden = CombatGeometry.SegmentSegmentDistance(eye, Vector3.Lerp(eye, m.points[i], .94f), m.from[k], m.to[k]) < Solid[k].r;
                        if (!hidden) seen += w;
                    }
                }
                float share = all > 0 ? seen / all : 0f;
                float off = Mathf.Abs(Mathf.DeltaAngle(0, az));
                float look = -.05f * Mathf.Clamp01(Mathf.Abs(off - 50f) / 90f);                                      // over the winner's shoulder
                if (firstCamera != Vector3.zero && Vector3.Angle(dir, firstCamera) < 50f) look -= .12f;               // not the first camera again
                Vector3 at = moments.Count > 0 ? moments[moments.Count - 1].focus : (downAt.pos + upAt.pos) * .5f;
                look -= .10f * Mathf.Clamp01((CombatGeometry.Flat(at + dir * Distance).magnitude - 4.2f) / 1.5f);    // no room there
                if (moments.Count == 0) look -= Mathf.Abs(off - 50f) * .01f;
                if (share + look > bestScore) { bestScore = share + look; best = dir; Seen = share; }
            }
            return best;
        }
    }
}
