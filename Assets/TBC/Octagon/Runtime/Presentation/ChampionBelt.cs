using UnityEngine;
using UnityEngine.Rendering;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 007: the championship belt, worn round the waist. The prop is modelled flat (x along it, y up, z its front); this bends a copy round
    /// the waist of the fighter who won it. It used to be slung across the chest as a stiff board with the ends of the strap in the air. The
    /// finish camera of Build 006 only ever showed that from the side.
    /// </summary>
    public static class ChampionBelt
    {
        /// <summary>Points on half the waist line, and slices along the belt to find its back.</summary>
        const int Steps = 96, Slices = 40;
        /// <summary>From this share of the belt's length outwards (from the middle) it is plain strap, which stretches to meet at the back.</summary>
        const float PlateEnd = .25f;
        /// <summary>Over the skin, and the middle of the belt over the hip bone (metres at scale 1).</summary>
        const float Clear = .006f, High = .07f;

        /// <summary>The waist in the celebration at scale 1: half its width, and from the hip bone to the front and to the back (metres).
        /// Measured on the skin ("-labMoves waists") and fitted to the line that Bend draws.</summary>
        static Vector3 Waist(string model)
        {
            switch (model)
            {
                case "clepto": return new Vector3(.150f, .140f, .093f);
                case "chris": return new Vector3(.165f, .126f, .110f); // by the small of the back: the shorts flare out below it
                case "tp": return new Vector3(.186f, .169f, .110f);
                case "ben": return new Vector3(.172f, .145f, .106f);
                case "shane": return new Vector3(.160f, .130f, .118f);
                case "hayden": return new Vector3(.153f, .145f, .063f);
                case "joseph": return new Vector3(.166f, .140f, .104f);
                case "blake": return new Vector3(.164f, .155f, .072f);
                case "james": return new Vector3(.178f, .133f, .132f);
                case "justus": return new Vector3(.206f, .221f, .131f);
                case "cf_ath": return new Vector3(.183f, .147f, .120f);
                case "cf_lean": return new Vector3(.188f, .158f, .115f);
                case "cf_mid": return new Vector3(.194f, .159f, .140f);
                case "cf_heavy": return new Vector3(.208f, .202f, .137f);
                case "cf_fem": return new Vector3(.176f, .139f, .112f);
                default: return new Vector3(.180f, .150f, .120f);
            }
        }

        /// <summary>How the pelvis of a winner stands. From the leg joints to the spine, not from the hip bone, which sits 2 cm ahead of the spine in some
        /// rigs (a belt by that line leaned 19 degrees on James); and halfway to upright, because a winner stands straight.</summary>
        public static bool Pelvis(FighterView view, out Vector3 at, out Vector3 up, out Vector3 front)
        {
            Transform hips = view?.Bone(HumanBodyBones.Hips), spine = view?.Bone(HumanBodyBones.Spine), l = view?.Bone(HumanBodyBones.LeftUpperLeg), r = view?.Bone(HumanBodyBones.RightUpperLeg);
            at = up = front = Vector3.zero;
            if (hips == null || spine == null || l == null || r == null) return false;
            at = hips.position; up = ((spine.position - (l.position + r.position) * .5f).normalized + Vector3.up).normalized;
            front = Vector3.Cross(r.position - l.position, up).normalized;
            return front.sqrMagnitude > .5f;
        }

        /// <summary>The belt on the fighter, or null without a model. The caller owns the object and its mesh.</summary>
        public static GameObject Wear(GameObject prop, FighterView view, FighterState s, out Mesh bent)
        {
            bent = null;
            var flat = prop != null ? prop.GetComponentInChildren<MeshFilter>() : null;
            if (flat == null || flat.sharedMesh == null || !flat.sharedMesh.isReadable || !Pelvis(view, out var at, out var up, out var front)) return null;
            Vector3 waist = Waist(view.ModelKey) * s.Scale;
            bent = Bend(flat.sharedMesh, waist.x, waist.y, waist.z);
            var go = new GameObject("Championship belt", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = bent;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterials = flat.GetComponent<MeshRenderer>().sharedMaterials;
            mr.shadowCastingMode = ShadowCastingMode.On;
            go.transform.SetPositionAndRotation(at + up * (High * s.Scale), Quaternion.LookRotation(front, up));
            go.transform.SetParent(view.Bone(HumanBodyBones.Hips), true);
            return go;
        }

        /// <summary>A copy of the flat belt bent round a waist: the plate keeps its shape, the strap behind it stretches until its ends meet.</summary>
        static Mesh Bend(Mesh flat, float wide, float front, float back)
        {
            // the waist line from the front round the right side to the back: points, the way out from each, and the length up to it
            var line = new Vector2[Steps + 1]; var outward = new Vector2[Steps + 1]; var run = new float[Steps + 1];
            float mid = (front - back) * .5f, deep = (front + back) * .5f;
            for (int i = 0; i <= Steps; i++)
            {
                float a = i / (float)Steps * Mathf.PI;
                line[i] = new Vector2(wide * Squarish(Mathf.Sin(a)), mid + deep * Squarish(Mathf.Cos(a)));
                if (i > 0) run[i] = run[i - 1] + (line[i] - line[i - 1]).magnitude;
            }
            outward[0] = Vector2.up; outward[Steps] = Vector2.down;
            for (int i = 1; i < Steps; i++) { Vector2 t = line[i + 1] - line[i - 1]; outward[i] = new Vector2(-t.y, t.x).normalized; }
            float half = run[Steps];

            Bounds b = flat.bounds;
            float length = b.size.x, k = half * 2f * .80f / length, plate = PlateEnd * length, strap = (half - plate * k) / (length * .5f - plate);
            Vector3[] p = flat.vertices, n = flat.normals; Vector4[] g = flat.tangents;

            // the plate is modelled with a curve of its own: how far back the belt reaches along its length is what lies on the skin
            var skin = new float[Slices];
            for (int i = 0; i < Slices; i++) skin[i] = float.MaxValue;
            foreach (var v in p) { int i = Mathf.Clamp((int)((v.x - b.min.x) / length * Slices), 0, Slices - 1); skin[i] = Mathf.Min(skin[i], v.z); }
            for (int i = 0; i < Slices; i++) if (skin[i] == float.MaxValue) skin[i] = i > 0 ? skin[i - 1] : b.min.z;

            int step = 1;
            for (int i = 0; i < p.Length; i++)
            {
                float x = p[i].x - b.center.x, far = Mathf.Abs(x), side = x < 0 ? -1f : 1f;
                float s = Mathf.Min(half, far <= plate ? far * k : plate * k + (far - plate) * strap);
                while (step > 1 && run[step - 1] > s) step--;
                while (step < Steps && run[step] < s) step++;
                float u = Mathf.InverseLerp(run[step - 1], run[step], s);
                Vector2 q = Vector2.Lerp(line[step - 1], line[step], u), o = Vector2.Lerp(outward[step - 1], outward[step], u).normalized;

                float slice = Mathf.Clamp((p[i].x - b.min.x) / length * Slices - .5f, 0, Slices - 1.001f); int low = (int)slice;
                float off = (p[i].z - Mathf.Lerp(skin[low], skin[low + 1], slice - low)) * k + Clear;
                p[i] = new Vector3(side * (q.x + o.x * off), (p[i].y - b.center.y) * k, q.y + o.y * off);

                // along the waist, up, and away from the body
                Vector3 Turn(Vector3 d) { float along = d.x * side; return new Vector3(side * (o.y * along + o.x * d.z), d.y, -o.x * along + o.y * d.z); }
                if (i < n.Length) n[i] = Turn(n[i]);
                if (i < g.Length) { Vector3 d = Turn(g[i]); g[i] = new Vector4(d.x, d.y, d.z, g[i].w); }
            }
            var mesh = Object.Instantiate(flat);
            mesh.name = "Belt round the waist";
            mesh.vertices = p; mesh.normals = n;
            if (g.Length == p.Length) mesh.tangents = g;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A waist is between an ellipse and a box.</summary>
        static float Squarish(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 2f / 2.6f);
    }
}
