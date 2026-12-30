using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 017: the fence gives. A back pressed into it bulges the chain-link outward around the body; a body slammed into it (a fighter
    /// driven back onto it, a double leg against it, a knockdown by it) knocks it out and it shudders back, which the rattle sound and a small
    /// camera shake go with. Each fence side is a grid (ArenaBuilder.FencePanel) whose vertices are pushed out along the side's outward normal,
    /// anchored at the posts, the mat and the top rail. A side that is still costs nothing.
    /// </summary>
    public sealed class FenceFlex
    {
        public struct Contact { public Vector3 point; public float press; }

        sealed class Side
        {
            public Mesh mesh;
            public Vector3[] rest, now;
            public Vector3 n, along, p0;
            public float len, y0, h;
            public float amp, vel, target;
            public Vector3 at; // where on the side the push is (world)
            public bool moved;
        }

        readonly List<Side> sides = new List<Side>();
        /// <summary>Labs: the biggest bulge right now (m) and the side it is on.</summary>
        public float Biggest { get; private set; }
        public int BiggestSide { get; private set; } = -1;
        public float BulgeOf(int side) => side >= 0 && side < sides.Count ? sides[side].amp : 0f;
        public int Count => sides.Count;

        /// <summary>How far a pressed back pushes the mesh out (m, at press 1), and the spring that brings it back.</summary>
        const float PushDepth = .06f, Stiff = 700f, Damp = 9f, MaxAmp = .17f;

        public FenceFlex(Arena arena)
        {
            if (arena == null) return;
            for (int i = 0; i < arena.fencePanels.Count; i++)
            {
                var r = arena.fencePanels[i];
                var mf = r != null ? r.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) continue;
                var mesh = Object.Instantiate(mf.sharedMesh); // our own copy to bend
                mesh.name = mf.sharedMesh.name + " (flex)";
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                var v = mesh.vertices;
                var s = new Side { mesh = mesh, rest = v, now = (Vector3[])v.Clone(), n = arena.fenceNormals[i] };
                // the side's run along the mat and its height, from its own corners (local = world: the arena root sits at the origin)
                var t = r.transform;
                Vector3 a = t.TransformPoint(v[0]), b = t.TransformPoint(v[1]);
                float top = float.MinValue, bottom = float.MaxValue;
                foreach (var p in v) { float y = t.TransformPoint(p).y; top = Mathf.Max(top, y); bottom = Mathf.Min(bottom, y); }
                // the two bottom corners furthest apart are the posts
                float far = 0f;
                for (int x = 0; x < v.Length; x++)
                    for (int y = x + 1; y < v.Length; y++)
                    {
                        Vector3 px = t.TransformPoint(v[x]), py = t.TransformPoint(v[y]);
                        if (Mathf.Abs(px.y - bottom) > .01f || Mathf.Abs(py.y - bottom) > .01f) continue;
                        float d = CombatGeometry.Flat(px - py).magnitude;
                        if (d > far) { far = d; a = px; b = py; }
                    }
                s.p0 = CombatGeometry.Flat(a); s.along = CombatGeometry.Flat(b - a).normalized; s.len = far; s.y0 = bottom; s.h = top - bottom;
                // keep the panel's transform out of the maths: rest is local, offsets are applied in local space
                s.n = t.InverseTransformDirection(s.n);
                sides.Add(s);
            }
        }

        static int SideOf(Vector3 p)
        {
            int best = 0; float most = float.MinValue;
            for (int i = 0; i < 8; i++) { float d = Vector3.Dot(CombatGeometry.Flat(p), FightSim.WallNormal(i)); if (d > most) { most = d; best = i; } }
            return best;
        }

        /// <summary>A body hits the fence at p (world) with this speed toward it: the side is knocked out and shudders back.</summary>
        public float Slam(Vector3 p, float speed)
        {
            if (sides.Count == 0) return 0f;
            var s = sides[Mathf.Min(SideOf(p), sides.Count - 1)];
            s.at = p; s.vel += Mathf.Clamp(speed, 0f, 6f) * .55f;
            return s.vel;
        }

        /// <summary>Per frame: the backs pressed into the fence this frame (any number), then the springs.</summary>
        public void Update(float dt, List<Contact> contacts)
        {
            Biggest = 0f; BiggestSide = -1;
            if (sides.Count == 0) return;
            foreach (var s in sides) s.target = 0f;
            if (contacts != null)
                foreach (var c in contacts)
                {
                    if (c.press <= 0f) continue;
                    var s = sides[Mathf.Min(SideOf(c.point), sides.Count - 1)];
                    float want = c.press * PushDepth;
                    if (want > s.target) { s.target = want; s.at = Vector3.Lerp(s.at == Vector3.zero ? c.point : s.at, c.point, Mathf.Clamp01(dt * 12f)); }
                }
            dt = Mathf.Min(dt, 1f / 30f);
            for (int i = 0; i < sides.Count; i++)
            {
                var s = sides[i];
                if (Mathf.Abs(s.amp) < 1e-4f && Mathf.Abs(s.vel) < 1e-3f && s.target <= 0f)
                {
                    if (s.moved) { System.Array.Copy(s.rest, s.now, s.rest.Length); s.mesh.vertices = s.now; s.moved = false; }
                    s.amp = s.vel = 0f;
                    continue;
                }
                // two half steps: a stiff spring at 30 fps
                for (int k = 0; k < 2; k++)
                {
                    float h = dt * .5f;
                    s.vel += (Stiff * (s.target - s.amp) - Damp * s.vel) * h;
                    s.amp = Mathf.Clamp(s.amp + s.vel * h, -MaxAmp * .4f, MaxAmp);
                }
                Bend(s);
                if (Mathf.Abs(s.amp) > Mathf.Abs(Biggest)) { Biggest = s.amp; BiggestSide = i; }
            }
        }

        void Bend(Side s)
        {
            float u0 = Vector3.Dot(CombatGeometry.Flat(s.at) - s.p0, s.along);
            float y0 = Mathf.Clamp(s.at.y, s.y0 + .2f, s.y0 + s.h - .2f);
            for (int i = 0; i < s.rest.Length; i++)
            {
                Vector3 p = s.rest[i];
                float u = Vector3.Dot(CombatGeometry.Flat(p) - s.p0, s.along), y = p.y;
                // held at the posts and along the mat and the top rail
                float pin = Mathf.Sin(Mathf.Clamp01(u / Mathf.Max(.1f, s.len)) * Mathf.PI) * Mathf.Sin(Mathf.Clamp01((y - s.y0) / Mathf.Max(.1f, s.h)) * Mathf.PI);
                float du = (u - u0) / .75f, dy = (y - y0) / .65f;
                float k = Mathf.Exp(-(du * du + dy * dy)) * pin;
                s.now[i] = p + s.n * (s.amp * k);
            }
            s.mesh.vertices = s.now;
            s.mesh.RecalculateBounds();
            s.moved = true;
        }
    }
}
