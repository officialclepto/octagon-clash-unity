using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the officials' clothes, made from the body they are worn on. A create-a-fighter body comes bare-chested in black shorts;
    /// its own mesh is cut by what each triangle is skinned to and where it is in the bind pose: the torso, the upper arms to half way
    /// (short sleeves) and the bottom of the neck are the shirt, the hips under the belt line and the legs the trousers, the feet the
    /// shoes, the rest stays skin (the hands get the nitrile gloves, <see cref="FighterGloves.AttachBare"/>). The clothes stand off the
    /// skin a little, along the normals (welded by position, so no seam opens), and a patch across the upper back carries the lettering
    /// (Resources/Octagon/Officials/&lt;role&gt;_back.png, whose background is the shirt's own colour). Every material is a copy of the
    /// body's own URP Lit material with its maps neutralised (as the gloves'), so it is a shader variant that is certainly in the build.
    /// </summary>
    public static class OfficialOutfit
    {
        public enum Part { Skin, Shirt, Trousers, Shoes }

        /// <summary>sRGB; Tools/officials_print.py draws the lettering's background in the same shirt colours.</summary>
        public static readonly Color RefereeShirt = new Color32(20, 20, 23, 255), DoctorShirt = new Color32(24, 38, 74, 255);
        public static readonly Color RefereeTrousers = new Color32(17, 17, 19, 255), DoctorTrousers = new Color32(34, 35, 40, 255);
        public static readonly Color ShoeLeather = new Color32(9, 9, 10, 255);
        public static readonly Color Nitrile = new Color32(7, 7, 9, 255);

        /// <summary>How far each part stands off the skin, metres for a 1.8 m body.</summary>
        const float ShirtOff = .013f, SleeveOff = .010f, TrouserOff = .017f, ShoeOff = .011f;

        /// <summary>What was made (tests): triangles per part, and in the lettering patch.</summary>
        /// <summary>Triangles of each part (splits: triangles cut along the edges of the cloth).</summary>
        public sealed class Report { public int skin, shirt, trousers, shoes, print, splits; public string note = ""; }

        /// <summary>Dresses the body: a new mesh on the renderer, with one submesh per part (and the lettering), and its materials.</summary>
        /// <param name="owned">Everything made here, for the caller to destroy.</param>
        public static Report Dress(SkinnedMeshRenderer smr, Animator animator, bool doctor, List<Object> owned)
        {
            var report = new Report();
            var src = smr != null ? smr.sharedMesh : null;
            if (src == null || animator == null || !src.isReadable) { report.note = "no readable body mesh"; return report; }
            var verts = src.vertices; var normals = src.normals; var uvs = src.uv; var tangents = src.tangents;
            var weights = src.boneWeights; var binds = src.bindposes;
            if (weights.Length != verts.Length || normals.Length != verts.Length || binds.Length != smr.bones.Length) { report.note = "unexpected body mesh"; return report; }
            if (uvs.Length != verts.Length) uvs = new Vector2[verts.Length];
            if (tangents.Length != verts.Length) tangents = new Vector4[verts.Length];

            // which humanoid bone each skin bone is, and where the joints are in the bind pose (mesh space)
            var human = new Dictionary<Transform, HumanBodyBones>();
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++) { var t = animator.GetBoneTransform(b); if (t != null && !human.ContainsKey(t)) human[t] = b; }
            var boneOf = new HumanBodyBones[smr.bones.Length];
            var jointAt = new Dictionary<HumanBodyBones, Vector3>();
            for (int i = 0; i < smr.bones.Length; i++)
            {
                var t = smr.bones[i];
                boneOf[i] = t != null && human.TryGetValue(t, out var hb) ? hb : HumanBodyBones.LastBone;
                if (boneOf[i] != HumanBodyBones.LastBone) jointAt[boneOf[i]] = binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
            }
            Vector3 J(HumanBodyBones b, Vector3 fallback) => jointAt.TryGetValue(b, out var p) ? p : fallback;
            if (!jointAt.ContainsKey(HumanBodyBones.Hips) || !jointAt.ContainsKey(HumanBodyBones.Head)) { report.note = "no hips or head"; return report; }
            Vector3 hips = J(HumanBodyBones.Hips, Vector3.zero), head = J(HumanBodyBones.Head, Vector3.up);
            Vector3 up = (head - hips).normalized;
            Vector3 legL = J(HumanBodyBones.LeftUpperLeg, hips), legR = J(HumanBodyBones.RightUpperLeg, hips);
            Vector3 right = Vector3.ProjectOnPlane(legR - legL, up).normalized;
            Vector3 fwd = Vector3.Cross(right, up).normalized; // the way the body faces (Unity: right x up = forward)
            float scale = Vector3.Distance(head, hips) / .62f; // mesh units per metre-ish of a 1.8 m body (hips to head about 0.62 m)
            Vector3 neck = J(HumanBodyBones.Neck, Vector3.Lerp(hips, head, .85f));
            float belt = Vector3.Dot(hips, up) + .045f * scale;

            // where the cloth ends, as planes (an edge cut along whole triangles came out as a row of teeth): the neckline, lower in
            // front like a crew neck; each sleeve half way down the upper arm; the belt
            // the neckline: a crew neck, lower in front (at the neck bone itself the shirt left the tops of the shoulders bare, like a
            // boat neck)
            Vector3 collarAt = neck + up * (.045f * scale), collarN = (up + fwd * .55f).normalized;
            float Collar(Vector3 p) => Vector3.Dot(p - collarAt, collarN);
            Vector3 shL = J(HumanBodyBones.LeftUpperArm, hips), shR = J(HumanBodyBones.RightUpperArm, hips);
            Vector3 elL = J(HumanBodyBones.LeftLowerArm, shL - right * (.3f * scale)), elR = J(HumanBodyBones.RightLowerArm, shR + right * (.3f * scale));
            float Along(Vector3 p, bool left) { Vector3 a = left ? shL : shR, e = left ? elL : elR; return Vector3.Dot(p - a, e - a) / Mathf.Max(1e-6f, (e - a).sqrMagnitude); }
            float SleeveL(Vector3 p) => (Along(p, true) - .52f) * Vector3.Distance(shL, elL);
            float SleeveR(Vector3 p) => (Along(p, false) - .52f) * Vector3.Distance(shR, elR);
            float Belt(Vector3 p) => Vector3.Dot(p, up) - belt;

            Part PartOf(HumanBodyBones b, Vector3 p, out float off)
            {
                off = 0;
                switch (b)
                {
                    case HumanBodyBones.Hips:
                        if (Belt(p) > 0) { off = ShirtOff; return Part.Shirt; }
                        off = TrouserOff; return Part.Trousers;
                    case HumanBodyBones.Spine:
                        if (Belt(p) < 0) { off = TrouserOff; return Part.Trousers; }
                        off = ShirtOff; return Part.Shirt;
                    case HumanBodyBones.Chest: case HumanBodyBones.UpperChest:
                    case HumanBodyBones.LeftShoulder: case HumanBodyBones.RightShoulder:
                        if (Collar(p) > 0) return Part.Skin;
                        off = ShirtOff; return Part.Shirt;
                    case HumanBodyBones.Neck:
                        if (Collar(p) < 0) { off = ShirtOff * .7f; return Part.Shirt; }
                        return Part.Skin;
                    case HumanBodyBones.LeftUpperArm: case HumanBodyBones.RightUpperArm:
                        if ((b == HumanBodyBones.LeftUpperArm ? SleeveL(p) : SleeveR(p)) < 0) { off = SleeveOff; return Part.Shirt; }
                        return Part.Skin;
                    case HumanBodyBones.LeftUpperLeg: case HumanBodyBones.RightUpperLeg:
                        if (Belt(p) > 0) { off = ShirtOff; return Part.Shirt; }
                        off = TrouserOff; return Part.Trousers;
                    case HumanBodyBones.LeftLowerLeg: case HumanBodyBones.RightLowerLeg:
                        off = TrouserOff; return Part.Trousers;
                    case HumanBodyBones.LeftFoot: case HumanBodyBones.RightFoot: case HumanBodyBones.LeftToes: case HumanBodyBones.RightToes:
                        off = ShoeOff; return Part.Shoes;
                    default: return Part.Skin;
                }
            }

            // the mesh as lists that can grow: a triangle across one of the planes is cut in three along it, the new corners blended
            int subs = src.subMeshCount;
            var V = new List<Vector3>(verts); var N = new List<Vector3>(normals); var UV = new List<Vector2>(uvs);
            var TG = new List<Vector4>(tangents); var W = new List<BoneWeight>(weights);
            var tri = new List<(int a, int b, int c, int sub)>();
            for (int k = 0; k < subs; k++) { var t = src.GetTriangles(k); for (int i = 0; i + 2 < t.Length; i += 3) tri.Add((t[i], t[i + 1], t[i + 2], k)); }
            var weightSum = new float[smr.bones.Length];
            void Add(BoneWeight w) { weightSum[w.boneIndex0] += w.weight0; weightSum[w.boneIndex1] += w.weight1; weightSum[w.boneIndex2] += w.weight2; weightSum[w.boneIndex3] += w.weight3; }
            HumanBodyBones Dominant(int a, int b, int c)
            {
                System.Array.Clear(weightSum, 0, weightSum.Length);
                Add(W[a]); Add(W[b]); Add(W[c]);
                int best = 0; for (int x = 1; x < weightSum.Length; x++) if (weightSum[x] > weightSum[best]) best = x;
                return boneOf[best];
            }
            var cutAt = new Dictionary<(int, int, int), int>();
            int Mid(int i, int j, float gi, float gj, int plane)
            {
                var key = i < j ? (i, j, plane) : (j, i, plane);
                if (cutAt.TryGetValue(key, out int m)) return m;
                float t = gi / (gi - gj);
                V.Add(Vector3.Lerp(V[i], V[j], t)); N.Add(Vector3.Lerp(N[i], N[j], t).normalized); UV.Add(Vector2.Lerp(UV[i], UV[j], t));
                TG.Add(Vector4.Lerp(TG[i], TG[j], t)); W.Add(Blend(W[i], W[j], t));
                cutAt[key] = V.Count - 1;
                return V.Count - 1;
            }
            int splits = 0;
            void Split(int plane, System.Func<Vector3, float> g, System.Func<HumanBodyBones, Vector3, bool> near)
            {
                var next = new List<(int, int, int, int)>(tri.Count + 256);
                foreach (var (a, b, c, sub) in tri)
                {
                    Vector3 m = (V[a] + V[b] + V[c]) / 3f;
                    if (!near(Dominant(a, b, c), m)) { next.Add((a, b, c, sub)); continue; }
                    float ga = g(V[a]), gb = g(V[b]), gc = g(V[c]);
                    const float eps = 1e-6f;
                    if (Mathf.Abs(ga) < eps) ga = eps; if (Mathf.Abs(gb) < eps) gb = eps; if (Mathf.Abs(gc) < eps) gc = eps;
                    bool pa = ga > 0, pb = gb > 0, pc = gc > 0;
                    if (pa == pb && pb == pc) { next.Add((a, b, c, sub)); continue; }
                    // the corner alone on its side first, the winding kept
                    int x, y, z; float gx, gy, gz;
                    if (pa == pb) { x = c; y = a; z = b; gx = gc; gy = ga; gz = gb; }
                    else if (pa == pc) { x = b; y = c; z = a; gx = gb; gy = gc; gz = ga; }
                    else { x = a; y = b; z = c; gx = ga; gy = gb; gz = gc; }
                    int xy = Mid(x, y, gx, gy, plane), xz = Mid(x, z, gx, gz, plane);
                    next.Add((x, xy, xz, sub)); next.Add((xy, y, z, sub)); next.Add((xy, z, xz, sub));
                    splits++;
                }
                tri = next;
            }
            float reach = .17f * scale;
            Split(0, Collar, (b, m) => (b == HumanBodyBones.Neck || b == HumanBodyBones.Head || b == HumanBodyBones.UpperChest || b == HumanBodyBones.Chest
                                        || b == HumanBodyBones.LeftShoulder || b == HumanBodyBones.RightShoulder) && Vector3.Distance(m, collarAt) < reach);
            Split(1, SleeveL, (b, m) => (b == HumanBodyBones.LeftUpperArm || b == HumanBodyBones.LeftLowerArm) && Mathf.Abs(Along(m, true) - .52f) < .3f);
            Split(2, SleeveR, (b, m) => (b == HumanBodyBones.RightUpperArm || b == HumanBodyBones.RightLowerArm) && Mathf.Abs(Along(m, false) - .52f) < .3f);
            Split(3, Belt, (b, m) => (b == HumanBodyBones.Hips || b == HumanBodyBones.Spine || b == HumanBodyBones.LeftUpperLeg || b == HumanBodyBones.RightUpperLeg)
                                     && Mathf.Abs(Belt(m)) < .12f * scale);
            report.splits = splits;

            // each triangle's part, by the bone that carries most of its three corners, at its middle
            var partTris = new List<int>[4]; for (int p = 0; p < 4; p++) partTris[p] = new List<int>();
            var skinTris = new List<int>[subs]; for (int k = 0; k < subs; k++) skinTris[k] = new List<int>();
            var push = new float[V.Count];
            foreach (var (a, b, c, sub) in tri)
            {
                Vector3 mid = (V[a] + V[b] + V[c]) / 3f;
                var part = PartOf(Dominant(a, b, c), mid, out float off);
                if (part == Part.Skin) { skinTris[sub].Add(a); skinTris[sub].Add(b); skinTris[sub].Add(c); continue; }
                partTris[(int)part].Add(a); partTris[(int)part].Add(b); partTris[(int)part].Add(c);
                push[a] = Mathf.Max(push[a], off * scale); push[b] = Mathf.Max(push[b], off * scale); push[c] = Mathf.Max(push[c], off * scale);
            }
            verts = V.ToArray(); normals = N.ToArray(); uvs = UV.ToArray(); tangents = TG.ToArray(); weights = W.ToArray();

            // stand the clothes off the skin: one push and one direction per position, so the copies of a vertex on a seam move together
            var weld = new Dictionary<Vector3Int, (float push, Vector3 n)>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 20000f / scale), Mathf.RoundToInt(p.y * 20000f / scale), Mathf.RoundToInt(p.z * 20000f / scale));
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Key(verts[i]);
                weld.TryGetValue(key, out var w);
                weld[key] = (Mathf.Max(w.push, push[i]), w.n + normals[i]);
            }
            var moved = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var w = weld[Key(verts[i])];
                moved[i] = w.push > 0 ? verts[i] + w.n.normalized * w.push : verts[i];
            }

            // the lettering: the shirt across the upper back, between the shoulder blades, laid flat from behind
            float across = .34f * scale, tall = .085f * scale;
            Vector3 centre = neck - up * (.115f * scale);
            var printTris = new List<int>();
            var shirt = partTris[(int)Part.Shirt];
            var keepShirt = new List<int>(shirt.Count);
            var extraV = new List<Vector3>(); var extraN = new List<Vector3>(); var extraUv = new List<Vector2>(); var extraT = new List<Vector4>(); var extraW = new List<BoneWeight>();
            var copy = new Dictionary<int, int>();
            for (int i = 0; i + 2 < shirt.Count; i += 3)
            {
                int a = shirt[i], b = shirt[i + 1], c = shirt[i + 2];
                Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                bool inside = false;
                for (int q = 0; q < 3; q++)
                {
                    Vector3 d = verts[shirt[i + q]] - centre;
                    if (Mathf.Abs(Vector3.Dot(d, right)) < across * .5f && Mathf.Abs(Vector3.Dot(d, up)) < tall * .5f) inside = true;
                }
                if (!inside || Vector3.Dot(n.normalized, -fwd) < .35f) { keepShirt.Add(a); keepShirt.Add(b); keepShirt.Add(c); continue; }
                for (int q = 0; q < 3; q++)
                {
                    int v = shirt[i + q];
                    if (!copy.TryGetValue(v, out int nv))
                    {
                        nv = verts.Length + extraV.Count;
                        copy[v] = nv;
                        Vector3 d = verts[v] - centre;
                        // seen from behind, the body's right is on the right of the picture too
                        extraUv.Add(new Vector2(.5f + Vector3.Dot(d, right) / across, .5f + Vector3.Dot(d, up) / tall));
                        extraV.Add(moved[v]); extraN.Add(normals[v]); extraT.Add(tangents[v]); extraW.Add(weights[v]);
                    }
                    printTris.Add(nv);
                }
            }
            partTris[(int)Part.Shirt] = keepShirt;

            var mesh = new Mesh { name = src.name + (doctor ? " (doctor)" : " (referee)") };
            int total = verts.Length + extraV.Count;
            if (total > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var allV = new List<Vector3>(moved); allV.AddRange(extraV);
            var allN = new List<Vector3>(normals); allN.AddRange(extraN);
            var allUv = new List<Vector2>(uvs); allUv.AddRange(extraUv);
            var allT = new List<Vector4>(tangents); allT.AddRange(extraT);
            var allW = new List<BoneWeight>(weights); allW.AddRange(extraW);
            mesh.SetVertices(allV); mesh.SetNormals(allN); mesh.SetUVs(0, allUv); mesh.SetTangents(allT);
            mesh.boneWeights = allW.ToArray();
            mesh.bindposes = binds;
            var lists = new List<List<int>>();
            for (int k = 0; k < subs; k++) lists.Add(skinTris[k]);
            lists.Add(partTris[(int)Part.Shirt]); lists.Add(partTris[(int)Part.Trousers]); lists.Add(partTris[(int)Part.Shoes]); lists.Add(printTris);
            mesh.subMeshCount = lists.Count;
            for (int k = 0; k < lists.Count; k++) mesh.SetTriangles(lists[k], k, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            owned.Add(mesh);

            var source = smr.sharedMaterials;
            var mats = new Material[lists.Count];
            for (int k = 0; k < subs; k++) mats[k] = source[Mathf.Min(k, source.Length - 1)];
            var body = source[0];
            mats[subs] = Cloth(body, doctor ? DoctorShirt : RefereeShirt, .16f, doctor ? "Doctor shirt" : "Referee shirt", null, owned);
            mats[subs + 1] = Cloth(body, doctor ? DoctorTrousers : RefereeTrousers, .12f, "Trousers", null, owned);
            mats[subs + 2] = Cloth(body, ShoeLeather, .55f, "Shoes", null, owned);
            var print = Resources.Load<Texture2D>("Octagon/Officials/" + (doctor ? "doctor" : "referee") + "_back");
            mats[subs + 3] = Cloth(body, Color.white, .16f, "Back lettering", print, owned);
            smr.sharedMesh = mesh;
            smr.sharedMaterials = mats;
            report.skin = 0; for (int k = 0; k < subs; k++) report.skin += skinTris[k].Count / 3;
            report.shirt = partTris[(int)Part.Shirt].Count / 3; report.trousers = partTris[(int)Part.Trousers].Count / 3;
            report.shoes = partTris[(int)Part.Shoes].Count / 3; report.print = printTris.Count / 3;
            if (print == null) report.note = "no lettering picture";
            return report;
        }

        /// <summary>Two corners' skinning, mixed: the four strongest bones of both, weighed by where between them the new corner is.</summary>
        static BoneWeight Blend(BoneWeight p, BoneWeight q, float t)
        {
            var idx = new int[8]; var w = new float[8]; int n = 0;
            void Put(int i, float v)
            {
                if (v <= 0f) return;
                for (int k = 0; k < n; k++) if (idx[k] == i) { w[k] += v; return; }
                idx[n] = i; w[n] = v; n++;
            }
            Put(p.boneIndex0, p.weight0 * (1 - t)); Put(p.boneIndex1, p.weight1 * (1 - t)); Put(p.boneIndex2, p.weight2 * (1 - t)); Put(p.boneIndex3, p.weight3 * (1 - t));
            Put(q.boneIndex0, q.weight0 * t); Put(q.boneIndex1, q.weight1 * t); Put(q.boneIndex2, q.weight2 * t); Put(q.boneIndex3, q.weight3 * t);
            for (int a = 0; a < n; a++) for (int b = a + 1; b < n; b++) if (w[b] > w[a]) { (w[a], w[b]) = (w[b], w[a]); (idx[a], idx[b]) = (idx[b], idx[a]); }
            int m = Mathf.Min(4, n); float sum = 0f; for (int k = 0; k < m; k++) sum += w[k];
            if (sum <= 0f) return p;
            var r = new BoneWeight();
            if (m > 0) { r.boneIndex0 = idx[0]; r.weight0 = w[0] / sum; }
            if (m > 1) { r.boneIndex1 = idx[1]; r.weight1 = w[1] / sum; }
            if (m > 2) { r.boneIndex2 = idx[2]; r.weight2 = w[2] / sum; }
            if (m > 3) { r.boneIndex3 = idx[3]; r.weight3 = w[3] / sum; }
            return r;
        }

        /// <summary>A copy of the body's own material: a flat colour (or a picture), no normal map, metallic 0.</summary>
        public static Material Cloth(Material body, Color colour, float smoothness, string name, Texture2D picture, List<Object> owned)
        {
            var m = new Material(body) { name = name };
            owned.Add(m);
            var tex = picture != null ? picture : Texture2D.whiteTexture;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0);
            if (m.HasProperty("_MetallicGlossMap"))
            {
                var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = name + " gloss" };
                t.SetPixel(0, 0, new Color(0, 0, 0, 1));
                t.Apply(false, true);
                owned.Add(t);
                m.SetTexture("_MetallicGlossMap", t);
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_OcclusionMap")) m.SetTexture("_OcclusionMap", Texture2D.whiteTexture);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }
    }
}
