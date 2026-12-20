using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: hair for created fighters, made at runtime on the scalp measured for each body (Resources/Octagon/ScalpMaps,
    /// Tools/scalp_map.py) and carried by the head bone.
    /// Short, curly and combed hair is a stack of thin layers: every layer shows only the strands that reach its height, so the
    /// hair has real depth and a soft outline instead of the smooth cap a single shell makes. Cornrows are braids laid along the
    /// scalp, a mohawk is a crest of strand cards, a bun and a ponytail are combed toward their tie. The skin under the hair is
    /// tinted by <see cref="FighterLook.Making"/> with the same hairline, which is what makes edges and fades soft.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // measured shapes and shared strand textures
    public static class FighterHair
    {
        public const int BuzzCut = 1, CrewCut = 2, HighFade = 3, Mohawk = 4, Curls = 5, ManBun = 6, Cornrows = 7, Ponytail = 8, Afro = 9, SlickBack = 10;

        // ------------------------------------------------------------ the scalp
        /// <summary>Distance from the middle of the cranium to the scalp by direction. Directions are head-space vectors:
        /// x = the fighter's right, y = up, z = forward.</summary>
        public sealed class Scalp
        {
            const int Cols = 36, Rows = 25;
            const float El0 = -35f;
            public float up, fwd, hipsHead, front;
            float top;
            readonly float[] r = new float[Cols * Rows];

            public static Scalp Parse(string text)
            {
                var tok = text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length < 5 + Cols * Rows) return null;
                float F(int i) => float.Parse(tok[i], CultureInfo.InvariantCulture);
                var s = new Scalp { up = F(0), fwd = F(1), hipsHead = F(2), top = F(3), front = F(4) };
                for (int i = 0; i < s.r.Length; i++) s.r[i] = F(5 + i) * 1e-4f;
                return s;
            }

            public float Radius(Vector3 d)
            {
                float el = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
                float f = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f) / 10f;
                int a0 = Mathf.FloorToInt(f) % Cols, a1 = (a0 + 1) % Cols;
                f -= Mathf.Floor(f);
                float Row(int e) => Mathf.Lerp(r[e * Cols + a0], r[e * Cols + a1], f);
                if (el >= 85f) return Mathf.Lerp(Row(Rows - 1), top, (el - 85f) / 5f);
                float ef = Mathf.Clamp((el - El0) / 5f, 0f, Rows - 1.001f);
                int e0 = (int)ef;
                return Mathf.Lerp(Row(e0), Row(e0 + 1), ef - e0);
            }
        }

        static readonly Dictionary<string, Scalp> scalps = new Dictionary<string, Scalp>();

        public static bool Knows(string body) => scalps.ContainsKey(body);

        /// <summary>The measured scalp of a created-fighter body, or null (roster fighters wear their own models' hair).</summary>
        public static Scalp For(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            if (scalps.TryGetValue(body, out var s)) return s;
            var t = Resources.Load<TextAsset>("Octagon/ScalpMaps/" + body + "_shape");
            s = t != null ? Scalp.Parse(t.text) : null;
            scalps[body] = s;
            return s;
        }

        // ------------------------------------------------------------ the hairline
        // Elevation of the hairline by azimuth from the middle of the forehead to the nape, as it is painted on the bodies: an M
        // over the temples, sideburns in front of the ears, close round the ears, down to the nape. The first five rows are
        // relative to each body's forehead hairline.
        static readonly float[] LineAz = { 0f, 18f, 34f, 42f, 48f, 53f, 58f, 66f, 73f, 78f, 84f, 92f, 100f, 106f, 113f, 125f, 150f, 180f };
        static readonly float[] LineEl = { -1.5f, 1f, -1f, -8f, -19f, 14f, 1f, -13f, -13f, -2f, 5f, 8f, 6f, -3f, -14f, -23f, -27f, -28f };
        const int LineRelative = 5;

        /// <summary>How far inside the hairline a point of the scalp is (degrees on the head; negative outside).</summary>
        public sealed class Hairline
        {
            readonly Scalp scalp;
            readonly List<Vector3> line = new List<Vector3>(96);

            public Hairline(Scalp s)
            {
                scalp = s;
                for (float az = 0f; az <= 180f; az += .5f)
                {
                    var p = Dir(az, El(az));
                    if (line.Count == 0 || Vector3.Dot(line[line.Count - 1], p) < .9994f) line.Add(p); // one every 2 degrees
                }
            }

            float El(float az)
            {
                int i = 0;
                while (i < LineAz.Length - 2 && az > LineAz[i + 1]) i++;
                float A(int k) => LineEl[k] + (k < LineRelative ? scalp.front : 0f);
                float t = Mathf.InverseLerp(LineAz[i], LineAz[i + 1], az);
                return Mathf.Lerp(A(i), A(i + 1), t * t * (3f - 2f * t));
            }

            /// <param name="rough">With the small irregularities of a real hairline, for painting it. The layers leave them out: they are
            /// finer than the mesh, which turned them into a zigzag edge.</param>
            public float Inside(Vector3 d, bool rough = true)
            {
                var m = new Vector3(Mathf.Abs(d.x), d.y, d.z);
                float best = -1f;
                for (int i = 0; i < line.Count; i++) { float c = line[i].x * m.x + line[i].y * m.y + line[i].z * m.z; if (c > best) best = c; }
                float dist = Mathf.Acos(Mathf.Min(1f, best)) * Mathf.Rad2Deg;
                float el = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, az = Mathf.Atan2(m.x, m.z) * Mathf.Rad2Deg;
                float inside = el > El(az) ? dist : -dist;
                // no barber cuts a perfect line
                return rough ? inside + (Noise(d * 9f + new Vector3(4.2f, 1.7f, 8.8f)) - .5f) * 3.2f + (Noise(d * 26f) - .5f) * 2.2f : inside;
            }
        }

        static Vector3 Dir(float az, float el)
        {
            float a = az * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        public static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xffff) / 65535f;
            }
        }

        /// <summary>Smooth value noise, 0..1.</summary>
        public static float Noise(Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float L(int dx, int dy, int dz) => Hash(x0 + dx, y0 + dy, z0 + dz);
            float a = Mathf.Lerp(Mathf.Lerp(L(0, 0, 0), L(1, 0, 0), fx), Mathf.Lerp(L(0, 1, 0), L(1, 1, 0), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(L(0, 0, 1), L(1, 0, 1), fx), Mathf.Lerp(L(0, 1, 1), L(1, 1, 1), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        /// <summary>0 over the forehead, 1 over the temples, the sides and the back.</summary>
        static float Sides(Vector3 d) => Smooth(20f, 42f, Mathf.Abs(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg));
        static float El(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;

        const float RowStep = 9f; // cornrows: degrees from one row to the next

        /// <summary>How much of the skin the hair's roots cover at a point of the scalp (0 = bare skin, 1 = none to be seen):
        /// the tint FighterLook paints under each style.</summary>
        public static float Roots(int style, Vector3 d, float inside)
        {
            float edge = Smooth(-1.5f, 4.5f, inside), el = El(d);
            switch (style)
            {
                case BuzzCut: return edge * Mathf.Lerp(.62f, .78f, Smooth(2f, 22f, inside));
                case CrewCut: return edge * Mathf.Lerp(.84f, .96f, Smooth(3f, 14f, inside));
                case HighFade: return edge * Mathf.Lerp(.95f, Mathf.Pow(Smooth(2f, 46f, el), 1.5f) * .97f, Sides(d));
                case Mohawk: return edge * Mathf.Lerp(.16f, .97f, 1f - Smooth(.13f, .19f, Mathf.Abs(d.x)));
                case Cornrows:
                {
                    float lateral = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)) * Mathf.Rad2Deg / RowStep;
                    float off = Mathf.Abs(lateral - Mathf.Round(lateral)); // 0 on a row, .5 on a parting
                    float rows = Mathf.Abs(lateral) > 7.5f ? .45f : Mathf.Lerp(.95f, .06f, Smooth(.30f, .42f, off));
                    return edge * rows;
                }
                default: return edge * .96f;
            }
        }

        // ------------------------------------------------------------ building
        // Nothing below touches a Unity object until Attach: the hair of a new choice is worked out on another thread, and a tap on the create
        // screen doesn't stop the picture.
        internal enum Strands { Stubble, Locks, Streaks, Cards, Braid }
        internal sealed class Part { public readonly List<int> tris = new List<int>(); public Strands tex; public Color color; public float cutoff, gloss; public bool twoSided; }

        /// <summary>One mesh in the making: shared vertices, a submesh per material.</summary>
        sealed class Build
        {
            public Scalp s;
            public Hairline line;
            public int style;
            public Color color;
            public readonly List<Vector3> v = new List<Vector3>(16000), n = new List<Vector3>(16000);
            public readonly List<Vector2> uv = new List<Vector2>(16000);
            public readonly List<Part> parts = new List<Part>();

            public int Vert(Vector3 p, Vector3 normal, Vector2 t) { v.Add(p); n.Add(normal); uv.Add(t); return v.Count - 1; }
            /// <summary>Roots to tips: how much brighter the tips of dark hair are drawn, so black hair keeps its strands in a dark arena.</summary>
            public float Lift => Mathf.Lerp(1.9f, 1f, Mathf.Clamp01(color.grayscale / .34f));
            public Part Add(Strands tex, float cutoff, float shade, float gloss, bool twoSided, Color? tint = null)
            {
                var c = (tint ?? color) * shade; c.a = 1f;
                var p = new Part { tex = tex, color = c, cutoff = cutoff, gloss = gloss, twoSided = twoSided };
                parts.Add(p);
                return p;
            }
        }

        /// <summary>The hair of one choice, worked out but not made yet (see <see cref="Work"/>).</summary>
        public sealed class Plan
        {
            internal Scalp s;
            internal int style;
            internal Sheet[] sheets; // the hair that casts shadows, then the thin top layers that only receive them
        }

        internal sealed class Sheet { public Vector3[] v, n; public Vector2[] uv; public int[][] tris; public Part[] parts; }

        /// <summary>Works out the hair of a style for a scalp, and its strand textures. Safe on any thread. Null for SHAVED.</summary>
        public static Plan Work(Scalp s, int style, Color color)
        {
            if (s == null || style <= 0 || style >= FighterLook.HairStyles.Length) return null;
            var b = new Build { s = s, line = new Hairline(s), style = style, color = color };
            int solid; // parts up to here cast shadows; the thin top layers only receive them
            switch (style)
            {
                case Mohawk: solid = BuildMohawk(b); break;
                case Cornrows: solid = BuildCornrows(b); break;
                case ManBun: case Ponytail: case SlickBack: solid = BuildCombed(b); break;
                default: solid = BuildCropped(b); break;
            }
            if (b.v.Count == 0) return null;
            foreach (var p in b.parts) Pixels(p.tex);
            return new Plan { s = s, style = style, sheets = solid < b.parts.Count ? new[] { Cut(b, 0, solid), Cut(b, solid, b.parts.Count) } : new[] { Cut(b, 0, solid) } };
        }

        /// <summary>A range of parts with only the vertices they use.</summary>
        static Sheet Cut(Build b, int from, int to)
        {
            var map = new int[b.v.Count]; // 0: not used yet, else its new place + 1
            var v = new List<Vector3>(b.v.Count); var n = new List<Vector3>(b.v.Count); var uv = new List<Vector2>(b.v.Count);
            var lists = new List<int[]>(); var parts = new List<Part>();
            for (int p = from; p < to; p++)
            {
                var src = b.parts[p].tris;
                var dst = new int[src.Count];
                for (int i = 0; i < dst.Length; i++)
                {
                    int q = src[i];
                    if (map[q] == 0) { v.Add(b.v[q]); n.Add(b.n[q]); uv.Add(b.uv[q]); map[q] = v.Count; }
                    dst[i] = map[q] - 1;
                }
                lists.Add(dst); parts.Add(b.parts[p]);
            }
            return new Sheet { v = v.ToArray(), n = n.ToArray(), uv = uv.ToArray(), tris = lists.ToArray(), parts = parts.ToArray() };
        }

        /// <summary>Puts worked-out hair under the head bone. The bind pose is given in world space: head and hips positions, the head's
        /// rotation and scale, the body's facing and up. Null without hair.</summary>
        public static GameObject Attach(Plan plan, Transform head, Vector3 headPos, Quaternion headRot, Vector3 headScale,
            Vector3 hipsPos, Vector3 fwd, Vector3 up, Material source, List<Object> owned)
        {
            if (plan == null || head == null) return null;
            var s = plan.s;
            fwd = Vector3.ProjectOnPlane(fwd, up).normalized;
            if (fwd.sqrMagnitude < .5f) return null;
            float k = Vector3.Distance(headPos, hipsPos) / s.hipsHead; // this fighter's size against the measured body

            // head space (metres from the middle of the cranium) to the head bone
            var toWorld = Matrix4x4.TRS(headPos + up * (s.up * k) + fwd * (s.fwd * k), Quaternion.LookRotation(fwd, up), Vector3.one * k);
            var m = Matrix4x4.TRS(headPos, headRot, headScale).inverse * toWorld;
            GameObject go = null;
            for (int i = 0; i < plan.sheets.Length; i++)
            {
                var part = Emit(plan.sheets[i], m, i == 0 ? "Hair (" + FighterLook.HairStyles[plan.style].ToLowerInvariant() + ")" : "Strands", i == 0 ? head : go.transform, i == 0, source, owned);
                if (i == 0) go = part;
            }
            return go;
        }

        static GameObject Emit(Sheet sheet, Matrix4x4 m, string name, Transform parent, bool shadows, Material source, List<Object> owned)
        {
            var v = new Vector3[sheet.v.Length]; var n = new Vector3[sheet.v.Length];
            for (int i = 0; i < v.Length; i++) { v[i] = m.MultiplyPoint3x4(sheet.v[i]); n[i] = m.MultiplyVector(sheet.n[i]).normalized; }
            var mesh = new Mesh { name = name };
            if (v.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, sheet.uv);
            mesh.subMeshCount = sheet.tris.Length;
            var mats = new Material[sheet.tris.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                mesh.SetTriangles(sheet.tris[i], i, false);
                var p = sheet.parts[i];
                mats[i] = HairMaterial(source, Tex(p.tex), p.color, p.cutoff, p.gloss, p.twoSided, owned);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------ layers over the scalp
        sealed class Grid
        {
            public int rings, round;
            public Vector3[] dir, normal, along, across; // along and across: the texture's u and v on the scalp (disc only)
            public Vector2[] uv;
            public float[] radius, inside, cover, height;
        }

        /// <summary>Points over the head in rings round a pole. Disc: even strand size everywhere (cropped and curly hair). Polar:
        /// u runs round the pole and v toward it, so strands are combed to the pole (tied-back hair).</summary>
        static Grid Rings(Build b, Vector3 pole, float reach, int rings, int round, float tile, int polar, System.Func<Vector3, float, float> height)
        {
            var g = new Grid { rings = rings, round = round };
            int count = (rings + 1) * (round + 1);
            g.dir = new Vector3[count]; g.normal = new Vector3[count]; g.along = new Vector3[count]; g.across = new Vector3[count]; g.uv = new Vector2[count];
            g.radius = new float[count]; g.inside = new float[count]; g.cover = new float[count]; g.height = new float[count];
            pole.Normalize();
            var e1 = Vector3.right;
            var e2 = Vector3.Cross(e1, pole).normalized; // toward the forehead when the pole is on top of the head
            const float R = .108f;
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= round; i++)
                {
                    int q = j * (round + 1) + i;
                    float th = Mathf.Max(.002f, reach * j / rings) * Mathf.Deg2Rad, ph = i / (float)round * Mathf.PI * 2f;
                    var around = e1 * Mathf.Sin(ph) + e2 * Mathf.Cos(ph);
                    var d = pole * Mathf.Cos(th) + around * Mathf.Sin(th);
                    g.dir[q] = d;
                    g.radius[q] = b.s.Radius(d);
                    g.inside[q] = b.line.Inside(d, false);
                    g.height[q] = height(d, g.inside[q]);
                    // the layers rise out of the skin a little inside the painted hairline: the edge you see is the soft, painted one
                    g.cover[q] = Smooth(.5f, 5.5f, g.inside[q]) * Smooth(.0002f, .0016f, g.height[q]);
                    g.uv[q] = polar > 0 ? new Vector2(i / (float)round * polar, th * R / tile) : new Vector2(Mathf.Sin(ph), Mathf.Cos(ph)) * (th * R / tile);
                    g.normal[q] = SurfaceNormal(b.s, d);
                    var outward = around * Mathf.Cos(th) - pole * Mathf.Sin(th); var round1 = e1 * Mathf.Cos(ph) - e2 * Mathf.Sin(ph);
                    g.along[q] = outward * Mathf.Sin(ph) + round1 * Mathf.Cos(ph);
                    g.across[q] = outward * Mathf.Cos(ph) - round1 * Mathf.Sin(ph);
                }
            return g;
        }

        static Vector3 SurfaceNormal(Scalp s, Vector3 d)
        {
            var t1 = Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.forward : Vector3.up, d).normalized;
            var t2 = Vector3.Cross(d, t1);
            Vector3 P(Vector3 x) { x.Normalize(); return x * s.Radius(x); }
            var n = Vector3.Cross(P(d + t1 * .12f) - P(d - t1 * .12f), P(d + t2 * .12f) - P(d - t2 * .12f)).normalized;
            return Vector3.Dot(n, d) < 0f ? -n : n;
        }

        /// <summary>Stacks the layers. A layer sits at its share of the hair's height and shows the strands whose height (the
        /// texture's alpha) reaches it; roots are shaded darker than tips. Layers dive under the skin outside the hairline.
        /// Strands lean along <paramref name="comb"/>, or wind up in curls of <paramref name="curl"/> texture units: every layer
        /// is moved a step further round a circle and lit as that side of the coil.</summary>
        static void Layers(Build b, Grid g, Strands tex, int layers, float rootShade, float tipShade, float gloss, System.Func<Vector3, Vector3> comb = null, float combed = 0f,
            float curl = 0f, float turns = 0f, bool open = false)
        {
            int W = g.round + 1;
            float[] phase = null;
            if (curl > 0f) { phase = new float[g.dir.Length]; for (int q = 0; q < phase.Length; q++) phase[q] = Noise(g.dir[q] * 6f + Vector3.one * 3.3f) * 14f; }
            var at = new int[g.dir.Length];
            for (int l = 0; l < layers; l++)
            {
                float t = (l + 1f) / layers;
                float lowest = open ? .32f : l == 0 ? .04f : .10f; // open: the skin shows between the strands down to the root
                var part = b.Add(tex, Mathf.Lerp(lowest, .93f, l / (layers - 1f)), Mathf.Lerp(rootShade, tipShade * b.Lift, Mathf.Pow(l / (layers - 1f), .8f)), gloss, false);
                for (int q = 0; q < at.Length; q++) at[q] = -1;
                int Point(int q)
                {
                    if (at[q] >= 0) return at[q];
                    var d = g.dir[q];
                    float rise = Mathf.Lerp(-.0035f, g.height[q] * t, g.cover[q]);
                    var p = d * (g.radius[q] + rise);
                    if (comb != null) p += Vector3.ProjectOnPlane(comb(d), g.normal[q]) * (combed * g.height[q] * t * t * g.cover[q]);
                    if (phase == null) return at[q] = b.Vert(p, g.normal[q], g.uv[q]);
                    float a = t * turns * Mathf.PI * 2f + phase[q], cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    return at[q] = b.Vert(p, (g.normal[q] - (g.along[q] * cx + g.across[q] * cy) * .75f).normalized, g.uv[q] + new Vector2(cx, cy) * curl);
                }
                for (int j = 0; j < g.rings; j++)
                    for (int i = 0; i < g.round; i++)
                    {
                        int a = j * W + i, c = a + W + 1, e = a + 1, f = a + W;
                        if (g.cover[a] + g.cover[c] + g.cover[e] + g.cover[f] <= 0f) continue;
                        Quad(b, part, Point(a), Point(e), Point(c), Point(f), g.dir[a]);
                    }
            }
        }

        /// <summary>Two triangles, wound so that they face the way <paramref name="outward"/> points.</summary>
        static void Quad(Build b, Part p, int a, int e, int c, int f, Vector3 outward)
        {
            var n = Vector3.Cross(b.v[e] - b.v[a], b.v[c] - b.v[a]);
            if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(b.v[c] - b.v[a], b.v[f] - b.v[a]);
            var t = p.tris;
            if (Vector3.Dot(n, outward) >= 0f) { t.Add(a); t.Add(e); t.Add(c); t.Add(a); t.Add(c); t.Add(f); }
            else { t.Add(a); t.Add(c); t.Add(e); t.Add(a); t.Add(f); t.Add(c); }
        }

        // ------------------------------------------------------------ the styles
        static readonly Vector3 Crown = new Vector3(0f, .927f, -.375f); // the pole of cropped hair, a little behind the top of the head

        static int BuildCropped(Build b)
        {
            System.Func<Vector3, float, float> h;
            var tex = Strands.Stubble;
            float tile = .046f, root = .62f, tip = 1.12f, gloss = .26f, combed = 0f, curl = 0f, turns = 0f;
            int layers = 8;
            System.Func<Vector3, Vector3> comb = null;
            switch (b.style)
            {
                case BuzzCut:
                    h = (d, i) => .0032f * Smooth(-1f, 12f, i) + .0006f; layers = 5; tile = .040f; root = .80f; tip = 1.0f; break;
                case CrewCut:
                    h = (d, i) => Mathf.Lerp(.0045f, .0150f, Smooth(30f, 62f, El(d))) * Mathf.Lerp(.55f, 1f, Smooth(0f, 10f, i));
                    comb = d => new Vector3(0f, .6f, 1f); combed = .55f; layers = 9; break;
                case HighFade:
                    h = (d, i) => Mathf.Lerp(.021f * Mathf.Lerp(.7f, 1f, Smooth(0f, 10f, i)), .020f * Smooth(36f, 58f, El(d)), Sides(d));
                    comb = d => new Vector3(0f, .9f, 1f); combed = .40f; layers = 10; tile = .052f; break;
                case Afro:
                    h = (d, i) => (.048f + .010f * Noise(d * 7f + Vector3.one * 2.3f)) * Smooth(-2f, 20f, i) * Mathf.Lerp(.78f, 1f, Smooth(-10f, 50f, El(d)));
                    tex = Strands.Locks; tile = .050f; root = .30f; tip = 1.16f; gloss = .14f; layers = 14; curl = .0017f / tile; turns = 2.6f; break;
                default: // curls
                    h = (d, i) => Mathf.Lerp(.011f, .026f, Smooth(8f, 52f, El(d))) * Mathf.Lerp(.70f, 1.35f, Noise(d * 10f + Vector3.one * 5.1f)) * Mathf.Lerp(.5f, 1f, Smooth(0f, 9f, i));
                    tex = Strands.Locks; tile = .086f; root = .34f; tip = 1.14f; gloss = .24f; layers = 13; curl = .0030f / tile; turns = 1.35f; break;
            }
            Layers(b, Rings(b, Crown, 114f, 34, 56, tile, 0, h), tex, layers, root, tip, gloss, comb, combed, curl, turns, b.style == BuzzCut);
            return 2;
        }

        static int BuildCombed(Build b)
        {
            var tie = b.style == ManBun ? Dir(180f, 40f) : b.style == Ponytail ? Dir(180f, 16f) : Dir(180f, -30f);
            System.Func<Vector3, float, float> h;
            int layers = 5;
            if (b.style == SlickBack)
            {
                // volume over the forehead, flat at the sides
                h = (d, i) => Mathf.Lerp(.0052f, .0165f, Smooth(26f, 60f, El(d)) * Mathf.Lerp(1f, .55f, Smooth(.1f, -.7f, d.z))) * Mathf.Lerp(.45f, 1f, Smooth(0f, 12f, i));
                layers = 8;
            }
            else h = (d, i) => Mathf.Lerp(.0046f, .0072f, Smooth(20f, 65f, El(d))) * Mathf.Lerp(.5f, 1f, Smooth(0f, 8f, i));
            Layers(b, Rings(b, tie, b.style == SlickBack ? 166f : 132f, 42, 60, .075f, 11, h), Strands.Streaks, layers, .74f, 1.10f, .42f);
            int solid = 2;
            if (b.style == SlickBack) return solid;

            float r = b.s.Radius(tie);
            var band = tie * (r + (b.style == ManBun ? .006f : .010f));
            Ring(b, b.Add(Strands.Streaks, .02f, 1f, .25f, false, new Color(.05f, .05f, .055f)), band, tie, .0155f, .0046f);
            if (b.style == ManBun) Ball(b, tie * (r + .030f), tie, .034f, .038f);
            else Tail(b, band, tie);
            return solid;
        }

        /// <summary>The knot: a slightly flattened ball, hair wound round it.</summary>
        static void Ball(Build b, Vector3 centre, Vector3 axis, float along, float across)
        {
            const int NA = 22, NE = 14, L = 4;
            var e1 = Vector3.Cross(axis, Vector3.right).normalized; var e2 = Vector3.Cross(axis, e1);
            for (int l = 0; l < L; l++)
            {
                var part = b.Add(Strands.Streaks, l == 0 ? .04f : Mathf.Lerp(.25f, .85f, l / (L - 1f)), Mathf.Lerp(.56f, 1.12f * b.Lift, l / (L - 1f)), .42f, false);
                int b0 = b.v.Count;
                for (int j = 0; j <= NE; j++)
                    for (int i = 0; i <= NA; i++)
                    {
                        float e = Mathf.Lerp(-90f, 90f, j / (float)NE) * Mathf.Deg2Rad, a = i / (float)NA * Mathf.PI * 2f;
                        var side = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                        float wind = 1f + .05f * Mathf.Sin(a * 3f + e * 4f); // the turns of the knot
                        var p = centre + (side * (Mathf.Cos(e) * across * wind) + axis * (Mathf.Sin(e) * along)) * (1f + .055f * l / (L - 1f));
                        b.Vert(p, (side * (Mathf.Cos(e) / across) + axis * (Mathf.Sin(e) / along)).normalized, new Vector2(j / (float)NE * 1.5f + i / (float)NA, i / (float)NA * 2f));
                    }
                for (int j = 0; j < NE; j++)
                    for (int i = 0; i < NA; i++)
                    {
                        int q = b0 + j * (NA + 1) + i;
                        Quad(b, part, q, q + 1, q + NA + 2, q + NA + 1, b.v[q] + b.v[q + NA + 2] - centre * 2f);
                    }
            }
        }

        static void Ring(Build b, Part part, Vector3 centre, Vector3 axis, float radius, float thick)
        {
            const int NA = 20, NB = 7;
            var e1 = Vector3.Cross(axis, Vector3.right).normalized; var e2 = Vector3.Cross(axis, e1);
            int b0 = b.v.Count;
            for (int i = 0; i <= NA; i++)
                for (int j = 0; j <= NB; j++)
                {
                    float a = i / (float)NA * Mathf.PI * 2f, c = j / (float)NB * Mathf.PI * 2f;
                    var side = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                    var n = side * Mathf.Cos(c) + axis * Mathf.Sin(c);
                    b.Vert(centre + side * radius + n * thick, n, new Vector2(i / (float)NA * 4f, j / (float)NB));
                }
            for (int i = 0; i < NA; i++)
                for (int j = 0; j < NB; j++)
                {
                    int q = b0 + i * (NB + 1) + j;
                    Quad(b, part, q, q + 1, q + NB + 2, q + NB + 1, b.n[q] + b.n[q + NB + 2]);
                }
        }

        /// <summary>The tail: thin at the tie, full a third of the way down, ending in a point. It falls back and down.</summary>
        static void Tail(Build b, Vector3 start, Vector3 axis)
        {
            const int NS = 14, NL = 22, L = 5;
            const float len = .25f;
            var pts = new Vector3[NL + 1];
            for (int i = 0; i <= NL; i++)
            {
                float t = i / (float)NL;
                pts[i] = start + axis * (len * (.32f * t - .10f * t * t)) + Vector3.down * (len * (.16f * t + .72f * t * t));
            }
            for (int l = 0; l < L; l++)
            {
                var part = b.Add(Strands.Streaks, l == 0 ? .04f : Mathf.Lerp(.22f, .88f, l / (L - 1f)), Mathf.Lerp(.50f, 1.12f * b.Lift, l / (L - 1f)), .42f, false);
                int b0 = b.v.Count;
                for (int i = 0; i <= NL; i++)
                {
                    float t = i / (float)NL;
                    var dir = (pts[Mathf.Min(NL, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                    var n1 = Vector3.Cross(dir, Vector3.right).normalized; var n2 = Vector3.Cross(dir, n1);
                    float rad = Mathf.Lerp(.0125f, .0235f, Smooth(0f, .32f, t)) * Mathf.Lerp(1f, .12f, Smooth(.45f, 1f, t)) * Mathf.Lerp(.72f, 1f, l / (L - 1f));
                    for (int j = 0; j <= NS; j++)
                    {
                        float a = j / (float)NS * Mathf.PI * 2f;
                        var n = n1 * Mathf.Cos(a) + n2 * Mathf.Sin(a);
                        b.Vert(pts[i] + n * rad, n, new Vector2(j / (float)NS * 2f, t * len / .075f));
                    }
                }
                for (int i = 0; i < NL; i++)
                    for (int j = 0; j < NS; j++)
                    {
                        int q = b0 + i * (NS + 1) + j;
                        Quad(b, part, q, q + 1, q + NS + 2, q + NS + 1, b.n[q] + b.n[q + NS + 2]);
                    }
            }
        }

        /// <summary>Rows of braids from the forehead over the top to the nape, with bare partings between them.</summary>
        static int BuildCornrows(Build b)
        {
            var part = b.Add(Strands.Braid, .02f, 1.12f * b.Lift, .30f, false);
            const int NS = 8;
            const float stitch = .0105f; // metres of one plait
            for (int row = -7; row <= 7; row++)
            {
                float lam = row * RowStep * Mathf.Deg2Rad;
                Vector3 At(float a) => new Vector3(Mathf.Sin(lam), Mathf.Cos(lam) * Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(lam) * Mathf.Cos(a * Mathf.Deg2Rad));
                // the longest stretch of this row inside the hairline
                float from = 0f, to = 0f, open = float.NaN;
                for (float a = -10f; a <= 215f; a += 1f)
                {
                    bool inside = b.line.Inside(At(a)) > 1.5f;
                    if (inside && float.IsNaN(open)) open = a;
                    if ((!inside || a >= 215f) && !float.IsNaN(open)) { if (a - open > to - from) { from = open; to = a; } open = float.NaN; }
                }
                if (to - from < 20f) continue;
                to += 5f; // the ends hang a little past the nape
                int n = Mathf.Max(8, Mathf.CeilToInt((to - from) * Mathf.Deg2Rad * .11f * Mathf.Cos(lam) / (stitch / 3f)));
                int b0 = b.v.Count;
                float along = 0f;
                Vector3 last = default;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n, a = Mathf.Lerp(from, to, t);
                    var d = At(a);
                    var up = SurfaceNormal(b.s, d);
                    var dir = (At(a + 2f) * b.s.Radius(At(a + 2f)) - At(a - 2f) * b.s.Radius(At(a - 2f))).normalized;
                    var side = Vector3.Cross(up, dir).normalized;
                    float ends = Mathf.Min(Smooth(0f, .05f, t), Mathf.Lerp(.35f, 1f, Smooth(1f, .94f, t)));
                    var c = d * b.s.Radius(d) + up * (.0012f + .002f * ends);
                    if (i > 0) along += (c - last).magnitude;
                    last = c;
                    for (int j = 0; j <= NS; j++)
                    {
                        float u = j / (float)NS, ang = (u - .5f) * Mathf.PI * 2f; // u = .5 on top of the braid
                        float w = Mathf.Abs(u - .5f) * 2f;
                        float plait = Mathf.Sin(Mathf.PI * Mathf.Repeat(along / stitch + w * .55f + (u < .5f ? 0f : .5f), 1f));
                        float rad = Mathf.Lerp(.0012f, .0058f, ends) * (.82f + .24f * plait);
                        var nrm = up * Mathf.Cos(ang) + side * Mathf.Sin(ang);
                        b.Vert(c + up * (Mathf.Cos(ang) * rad * .86f) + side * (Mathf.Sin(ang) * rad), nrm, new Vector2(u, along / stitch));
                    }
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < NS; j++)
                    {
                        int q = b0 + i * (NS + 1) + j;
                        Quad(b, part, q, q + 1, q + NS + 2, q + NS + 1, b.n[q] + b.n[q + NS + 2]);
                    }
            }
            return b.parts.Count;
        }

        /// <summary>A crest from the forehead to the nape: a solid core and strand cards along and across it.</summary>
        static int BuildMohawk(Build b)
        {
            const float A0 = 34f, A1 = 203f; // degrees from straight ahead, over the top, to the nape
            float start = Mathf.Max(A0, b.s.front - 2f);
            const float tall = .056f, half = .0165f;
            Vector3 At(float a) => new Vector3(0f, Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));
            float Height(float a) => tall * Mathf.Lerp(.42f, 1f, Smooth(start, start + 26f, a)) * Mathf.Lerp(1f, .34f, Smooth(128f, A1, a));
            void Frame(float a, out Vector3 root, out Vector3 up, out Vector3 back)
            {
                root = At(a) * (b.s.Radius(At(a)) - .0025f);
                up = SurfaceNormal(b.s, At(a));
                back = (At(a + 2f) * b.s.Radius(At(a + 2f)) - At(a - 2f) * b.s.Radius(At(a - 2f))).normalized;
            }

            // the core: closed, darker, a little lower than the cards
            var core = b.Add(Strands.Streaks, .02f, .74f, .30f, false);
            const int NS = 48, NW = 9;
            int b0 = b.v.Count;
            float run = 0f; Vector3 prev = default;
            for (int i = 0; i <= NS; i++)
            {
                float a = Mathf.Lerp(start - 3f, A1 + 3f, i / (float)NS);
                Frame(a, out var root, out var up, out var back);
                if (i > 0) run += (root - prev).magnitude;
                prev = root;
                float ends = Mathf.Min(Smooth(0f, .05f, i / (float)NS), Smooth(1f, .95f, i / (float)NS));
                float hgt = Height(a) * .70f * ends;
                for (int j = 0; j <= NW; j++)
                {
                    float x = Mathf.Lerp(-1f, 1f, j / (float)NW), rise = Mathf.Pow(1f - x * x, .6f);
                    var p = root + Vector3.right * (x * half * Mathf.Lerp(1f, .62f, rise)) + up * (hgt * rise) + back * (hgt * rise * .12f);
                    b.Vert(p, (Vector3.right * (x * 1.2f) + up * .5f).normalized, new Vector2(run / .06f, rise * hgt / .075f));
                }
            }
            for (int i = 0; i < NS; i++)
                for (int j = 0; j < NW; j++)
                {
                    int q = b0 + i * (NW + 1) + j;
                    Quad(b, core, q, q + 1, q + NW + 2, q + NW + 1, b.n[q] + b.n[q + NW + 2]);
                }

            var cards = b.Add(Strands.Cards, .45f, 1.14f * b.Lift, .34f, true);
            var rnd = new System.Random(411);
            float Rnd(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rnd.NextDouble());
            // along the crest: five fins, leaning together at the top
            for (int fin = -2; fin <= 2; fin++)
            {
                int f0 = b.v.Count;
                float arc = Rnd(0f, 1f), wob = 1f; Vector3 last = default;
                const int N = 52;
                for (int i = 0; i <= N; i++)
                {
                    float a = Mathf.Lerp(start, A1, i / (float)N);
                    Frame(a, out var root, out var up, out var back);
                    if (i > 0) arc += (root - last).magnitude / .052f;
                    last = root;
                    if (i % 3 == 0) wob = Rnd(.88f, 1.08f);
                    float x = fin / 2f, hgt = Height(a) * (1f - .10f * Mathf.Abs(x)) * wob;
                    for (int j = 0; j <= 2; j++)
                    {
                        float t = j / 2f;
                        var p = root + Vector3.right * (x * half * Mathf.Lerp(.92f, .50f, t)) + up * (hgt * t) + back * (hgt * t * t * .22f);
                        b.Vert(p, (Vector3.right * (x * Mathf.Lerp(1.1f, .7f, t)) + up * Mathf.Lerp(.5f, .8f, t) - back * .15f).normalized, new Vector2(arc, t));
                    }
                }
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        int q = f0 + i * 3 + j;
                        Quad(b, cards, q, q + 1, q + 4, q + 3, Vector3.right);
                    }
            }
            // across it: what a fighter coming straight at you shows
            for (float a = start + 1f; a < A1; a += 4.2f)
            {
                Frame(a + Rnd(-1f, 1f), out var root, out var up, out var back);
                float hgt = Height(a) * Rnd(.86f, 1.06f), u0 = Rnd(0f, 1f), yaw = Rnd(-.35f, .35f);
                var across = (Vector3.right + back * yaw).normalized;
                int c0 = b.v.Count;
                for (int j = 0; j <= 2; j++)
                    for (int i = 0; i <= 2; i++)
                    {
                        float t = j / 2f, x = i - 1f;
                        var p = root + across * (x * half * Mathf.Lerp(.95f, .62f, t)) + up * (hgt * t) + back * (hgt * t * t * .22f);
                        b.Vert(p, (Vector3.right * (x * .8f) + up * .75f - back * .3f).normalized, new Vector2(u0 + i * .5f * (2f * half / .052f), t));
                    }
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        int q = c0 + j * 3 + i;
                        Quad(b, cards, q, q + 1, q + 4, q + 3, -back);
                    }
            }
            return b.parts.Count;
        }

        // ------------------------------------------------------------ strand textures
        // Alpha is the strand's height (layers) or its outline (cards); the colour is grey, tinted by the material. All tile.
        const int Px = 256;
        static readonly Color32[][] pixels = new Color32[5][];
        static readonly Texture2D[] textures = new Texture2D[5];

        /// <summary>The pixels of a strand texture, drawn once. Safe on any thread.</summary>
        static Color32[] Pixels(Strands kind)
        {
            lock (pixels)
            {
                if (pixels[(int)kind] != null) return pixels[(int)kind];
                var h = new float[Px * Px]; var c = new float[Px * Px];
                switch (kind)
                {
                    case Strands.Stubble: Stubble(h, c); break;
                    case Strands.Locks: Locks(h, c); break;
                    case Strands.Streaks: Streaks(h, c); break;
                    case Strands.Cards: Cards(h, c); break;
                    default: Braid(h, c); break;
                }
                var px = new Color32[Px * Px];
                for (int i = 0; i < px.Length; i++)
                {
                    byte g = (byte)(Mathf.Clamp01(c[i]) * 255f);
                    px[i] = new Color32(g, g, g, (byte)(Mathf.Clamp01(h[i]) * 255f));
                }
                return pixels[(int)kind] = px;
            }
        }

        static Texture2D Tex(Strands kind)
        {
            if (textures[(int)kind] != null) return textures[(int)kind];
            var t = new Texture2D(Px, Px, TextureFormat.RGBA32, true) { name = "Hair " + kind.ToString().ToLowerInvariant(), wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(Pixels(kind));
            t.Apply(true, true);
            return textures[(int)kind] = t;
        }

        /// <summary>Cropped hair seen end on: a field of strands of different heights.</summary>
        static void Stubble(float[] h, float[] c)
        {
            for (int i = 0; i < h.Length; i++) { h[i] = .24f; c[i] = .52f; }
            var rnd = new System.Random(71);
            const int cells = 50;
            const float cell = Px / (float)cells;
            for (int n = 0; n < cells * cells; n++)
            {
                float cx = (n % cells + .5f + ((float)rnd.NextDouble() - .5f) * .9f) * cell, cy = (n / cells + .5f + ((float)rnd.NextDouble() - .5f) * .9f) * cell;
                float tall = .46f + .54f * Mathf.Pow((float)rnd.NextDouble(), .7f), rad = cell * (.52f + .34f * (float)rnd.NextDouble()), lit = .74f + .34f * (float)rnd.NextDouble();
                Splat(h, c, cx, cy, rad, tall, lit);
            }
            // tufts: from a few metres away the single strands are gone, and a crop in one flat tone looked like a swim cap
            for (int i = 0; i < c.Length; i++) c[i] *= .66f + .42f * Tufts(i % Px, i / Px, 7, 3) + .26f * Tufts(i % Px, i / Px, 17, 5);
        }

        /// <summary>Smooth noise that repeats with the texture, 0..1.</summary>
        static float Tufts(int x, int y, int cells, int seed)
        {
            float u = x * cells / (float)Px, v = y * cells / (float)Px;
            int i = (int)u, j = (int)v;
            float f = u - i, g = v - j;
            f = f * f * (3f - 2f * f); g = g * g * (3f - 2f * g);
            float L(int a, int b) => Hash((i + a) % cells, (j + b) % cells, seed);
            return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), f), Mathf.Lerp(L(0, 1), L(1, 1), f), g);
        }

        static void Splat(float[] h, float[] c, float cx, float cy, float rad, float tall, float lit)
        {
            int x0 = Mathf.FloorToInt(cx - rad), x1 = Mathf.CeilToInt(cx + rad), y0 = Mathf.FloorToInt(cy - rad), y1 = Mathf.CeilToInt(cy + rad);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float q = 1f - ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (rad * rad);
                    if (q <= 0f) continue;
                    float a = Mathf.Lerp(.24f, tall, Mathf.Min(1f, q * 1.5f));
                    int i = (y & (Px - 1)) * Px + (x & (Px - 1));
                    if (a <= h[i]) continue;
                    h[i] = a; c[i] = lit * (.78f + .22f * q);
                }
        }

        /// <summary>Curly hair seen end on: locks of a few strands each. The layers move round in circles on the way up, which
        /// draws every lock out into a corkscrew.</summary>
        static void Locks(float[] h, float[] c)
        {
            for (int i = 0; i < h.Length; i++) { h[i] = .20f; c[i] = .40f; }
            var rnd = new System.Random(505);
            float R(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rnd.NextDouble());
            for (int pass = 0; pass < 2; pass++)
            {
                int cells = pass == 0 ? 23 : 17; // many short locks, fewer long ones on top
                float cell = Px / (float)cells;
                for (int n = 0; n < cells * cells; n++)
                {
                    float cx = (n % cells + .5f + R(-.45f, .45f)) * cell, cy = (n / cells + .5f + R(-.45f, .45f)) * cell;
                    float tall = pass == 0 ? R(.36f, .66f) : R(.60f, 1f), rad = cell * (pass == 0 ? R(.58f, .80f) : R(.36f, .54f)), lit = R(.72f, 1.06f);
                    Splat(h, c, cx, cy, rad, tall, lit);
                }
            }
            for (int i = 0; i < c.Length; i++) c[i] *= .80f + .30f * (float)rnd.NextDouble(); // single strands within a lock
        }

        /// <summary>Combed hair: locks of strands running along v.</summary>
        static void Streaks(float[] h, float[] c)
        {
            var rnd = new System.Random(88);
            float[] Wave(int knots)
            {
                var k = new float[knots]; for (int i = 0; i < knots; i++) k[i] = (float)rnd.NextDouble();
                var w = new float[Px];
                for (int x = 0; x < Px; x++) { float f = x / (float)Px * knots; int a = (int)f; float t = f - a; w[x] = Mathf.Lerp(k[a % knots], k[(a + 1) % knots], t * t * (3f - 2f * t)); }
                return w;
            }
            float[] lock0 = Wave(17), lock1 = Wave(41), fine = Wave(112), hue = Wave(73), bend = Wave(3), slow = Wave(4);
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    int sx = (x + Mathf.RoundToInt((bend[y] - .5f) * 14f) + Px) & (Px - 1);
                    float a = .16f * lock0[sx] + .28f * lock1[(sx + (int)(slow[y] * 5f)) & (Px - 1)] + .56f * fine[sx];
                    h[y * Px + x] = Mathf.Clamp01(.18f + 1.02f * a);
                    c[y * Px + x] = Mathf.Lerp(.58f, 1.04f, Mathf.Clamp01(a * 1.2f)) * Mathf.Lerp(.82f, 1.06f, hue[sx]);
                }
        }

        /// <summary>Standing strands, roots at v = 0: locks that narrow to points of different heights.</summary>
        static void Cards(float[] h, float[] c)
        {
            var rnd = new System.Random(1971);
            float R(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rnd.NextDouble());
            for (int n = 0; n < 46; n++)
            {
                float cx = (n % 23 + R(0f, 1f)) * Px / 23f, wide = R(7f, 13f), tall = (n < 23 ? R(.62f, .84f) : R(.78f, .985f)) * Px, sway = R(-9f, 9f), lit = R(.78f, 1.06f), phase = R(0f, 9f);
                for (int y = 0; y < (int)tall; y++)
                {
                    float t = y / tall, w = wide * Mathf.Pow(1f - t, .62f) + .5f, mid = cx + sway * t * t;
                    for (int x = Mathf.FloorToInt(mid - w - 1f); x <= Mathf.CeilToInt(mid + w + 1f); x++)
                    {
                        float edge = w - Mathf.Abs(x - mid); // pixels inside the lock
                        float a = Mathf.Clamp01(.5f + edge * .5f);
                        int i = y * Px + (x & (Px - 1));
                        if (a < h[i] - .02f) continue;
                        float strand = .5f + .5f * Mathf.Sin((x - mid) * 2.1f + phase) * Mathf.Cos((x - mid) * .9f + phase * 2f);
                        h[i] = Mathf.Max(h[i], a);
                        c[i] = lit * Mathf.Lerp(.46f, 1.04f, Mathf.Pow(t, .55f)) * Mathf.Lerp(.74f, 1.04f, strand) * Mathf.Lerp(.82f, 1f, Mathf.Clamp01(edge * .5f));
                    }
                }
            }
            for (int x = 0; x < Px * 3; x++) h[x] = 1f; // closed at the roots
            for (int x = 0; x < Px; x++) h[(Px - 1) * Px + x] = 0f; // and never at the very top (the texture repeats)
        }

        /// <summary>One stitch of a plait: u round the braid (.5 on top), v along it.</summary>
        static void Braid(float[] h, float[] c)
        {
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    float u = (x + .5f) / Px, v = (y + .5f) / Px, w = Mathf.Abs(u - .5f) * 2f;
                    float p = Mathf.Repeat(v + w * .55f + (u < .5f ? 0f : .5f), 1f), bulge = Mathf.Sin(Mathf.PI * p);
                    float strand = .5f + .5f * Mathf.Sin((v - w * .9f) * Mathf.PI * 2f * 7f);
                    float light = Mathf.Lerp(.22f, 1f, Mathf.Pow(bulge, .7f)) * Mathf.Lerp(.84f, 1f, strand) * Mathf.Lerp(.62f, 1f, Smooth(0f, .14f, w)) * Mathf.Lerp(1f, .5f, Smooth(.55f, 1f, w));
                    h[y * Px + x] = 1f; c[y * Px + x] = light;
                }
        }

        // ------------------------------------------------------------ material
        static Material cutoutTemplate;

        /// <summary>The project's alpha-clipped URP Lit template (kept in builds through Resources, so the cut-out variant ships),
        /// or the fighter's own material if that is missing.</summary>
        static Material HairMaterial(Material source, Texture2D tex, Color c, float cutoff, float gloss, bool twoSided, List<Object> owned)
        {
            if (cutoutTemplate == null) cutoutTemplate = Resources.Load<Material>("Octagon/Materials/OctagonCutout");
            var basis = cutoutTemplate != null ? cutoutTemplate : source;
            var m = basis != null ? new Material(basis) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = "Hair";
            owned.Add(m);
            void F(string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
            void T(string p, Texture t) { if (m.HasProperty(p)) m.SetTexture(p, t); }
            void C(string p, Color v) { if (m.HasProperty(p)) m.SetColor(p, v); }
            F("_Cull", twoSided ? 0f : 2f);
            F("_Cutoff", cutoff);
            F("_Smoothness", gloss);
            F("_Metallic", 0f);
            F("_BumpScale", 0f);
            F("_OcclusionStrength", 0f);
            T("_BumpMap", null);
            T("_BaseMap", tex); T("_MainTex", tex);
            C("_BaseColor", c); C("_Color", c);
            C("_EmissionColor", Color.black);
            return m;
        }
    }
}
