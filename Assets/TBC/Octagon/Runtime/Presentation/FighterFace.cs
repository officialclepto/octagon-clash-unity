using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 011: where a body's eyes, nose, mouth and chin are, in its face frame: x to the fighter's own right, y up, z forward, from
    /// the head bone, in metres at the model's own size. Resources/Octagon/Look/FaceMarks.json holds them for every body (found by the
    /// Face Damage Tool, Octagon Clash > Face Damage Tool, which can move them by hand); a body that isn't in it gets a guess from its mesh.
    /// </summary>
    [Serializable]
    public sealed class FaceMarks
    {
        public string body;
        public Vector3 eyeL, eyeR, nose, mouth, chin;
        /// <summary>Moved by hand in the tool: finding them again leaves this body alone.</summary>
        public bool manual;

        /// <summary>The size of this face against an adult's (eyes 6.4 cm apart).</summary>
        public float Scale => Mathf.Clamp((eyeR - eyeL).magnitude / .064f, .6f, 1.6f);
        public Vector3 Eye(int side) => side < 0 ? eyeL : eyeR;
        public float EyeLine => (eyeL.y + eyeR.y) * .5f;
        /// <summary>The middle of the brow over an eye (cuts open here).</summary>
        public Vector3 Brow(int side) { float k = Scale; return Eye(side) + new Vector3(side * .004f * k, .019f * k, .007f * k); }
        /// <summary>Under an eye, on the top of the cheekbone.</summary>
        public Vector3 Under(int side) { float k = Scale; return Eye(side) + new Vector3(side * .005f * k, -.016f * k, .002f * k); }
        /// <summary>The cheekbone.</summary>
        public Vector3 Cheek(int side) { float k = Scale; return Eye(side) + new Vector3(side * .013f * k, -.028f * k, -.004f * k); }
        /// <summary>The bridge of the nose between the eyes.</summary>
        public Vector3 Bridge { get { float k = Scale; var m = (eyeL + eyeR) * .5f; return new Vector3(m.x, m.y - .008f * k, Mathf.Max(m.z, nose.z - .014f * k)); } }

        public FaceMarks Copy() => (FaceMarks)MemberwiseClone();
    }

    [Serializable]
    public sealed class FaceMarkSet
    {
        public List<FaceMarks> bodies = new List<FaceMarks>();
        public FaceMarks Of(string body) => bodies.Find(b => b.body == body);
    }

    /// <summary>Build 015: the vertices of a body's model that sit on its face but are not skin (the rebuilt TP's glasses). The face layer
    /// leaves them out, so cuts and blood are not painted on them and the swelling does not bend them. The facemarks015 lab finds them in
    /// the albedo; the list is only used while the model has the vertex count it was found on.</summary>
    [Serializable]
    public sealed class FaceKeepOut
    {
        public string body;
        public int vertices;
        public string off;     // vertex numbers and runs of them: "12,15-19"
        [NonSerialized] List<int> list;

        public List<int> Indices()
        {
            if (list != null) return list;
            list = new List<int>();
            foreach (var part in (off ?? "").Split(','))
            {
                int dash = part.IndexOf('-');
                if (dash > 0 && int.TryParse(part.Substring(0, dash), out int a) && int.TryParse(part.Substring(dash + 1), out int b)) { for (int v = a; v <= b; v++) list.Add(v); }
                else if (int.TryParse(part, out int one)) list.Add(one);
            }
            return list;
        }
    }

    [Serializable]
    public sealed class FaceKeepOutSet
    {
        public List<FaceKeepOut> bodies = new List<FaceKeepOut>();
        public FaceKeepOut Of(string body) => bodies.Find(b => b.body == body);
    }

    /// <summary>Build 011: mesh space to a body's face frame (see <see cref="FaceMarks"/>).</summary>
    public struct FaceFrame
    {
        public Vector3 origin, right, up, fwd;
        /// <summary>Metres per mesh unit, at the model's own size.</summary>
        public float metres;

        public Vector3 ToFace(Vector3 p) { var d = p - origin; return new Vector3(Vector3.Dot(d, right), Vector3.Dot(d, up), Vector3.Dot(d, fwd)) * metres; }
        public Vector3 DirToFace(Vector3 v) => new Vector3(Vector3.Dot(v, right), Vector3.Dot(v, up), Vector3.Dot(v, fwd));
        public Vector3 DirToMesh(Vector3 v) => right * v.x + up * v.y + fwd * v.z;
        public Vector3 ToMesh(Vector3 face) => origin + DirToMesh(face / metres);

        /// <summary>The frame of a body: the head bone where it was bound, the model's up, and the way it faced when it was bound (from its
        /// legs, as the rig measures it: some models face backwards in their bind pose).</summary>
        public static bool Of(SkinnedMeshRenderer smr, Transform head, Transform legL, Transform legR, Transform model, out FaceFrame fr)
        {
            fr = default;
            var mesh = smr != null ? smr.sharedMesh : null;
            int hb = mesh != null && head != null ? Array.IndexOf(smr.bones, head) : -1;
            if (hb < 0 || hb >= mesh.bindposes.Length) return false;
            var t = smr.transform;
            var bp = mesh.bindposes;
            fr.origin = bp[hb].inverse.MultiplyPoint3x4(Vector3.zero);
            fr.up = t.InverseTransformDirection(model.up).normalized;
            int l = legL != null ? Array.IndexOf(smr.bones, legL) : -1, r = legR != null ? Array.IndexOf(smr.bones, legR) : -1;
            Vector3 across = l >= 0 && r >= 0 && l < bp.Length && r < bp.Length ? bp[r].inverse.MultiplyPoint3x4(Vector3.zero) - bp[l].inverse.MultiplyPoint3x4(Vector3.zero) : Vector3.zero;
            Vector3 fwd = Vector3.ProjectOnPlane(Vector3.Cross(across, fr.up), fr.up);
            fr.fwd = fwd.sqrMagnitude > 1e-10f ? fwd.normalized : t.InverseTransformDirection(model.forward).normalized;
            fr.right = Vector3.Cross(fr.up, fr.fwd).normalized;
            float ms = Mathf.Abs(model.lossyScale.x);
            fr.metres = Mathf.Abs(t.lossyScale.x) / Mathf.Max(1e-6f, ms);
            return fr.metres > 0f;
        }
    }

    /// <summary>
    /// Build 011: the marks of the fight on one fighter's face, from <see cref="FaceDamage"/>. The body's mesh gets a second layer over its face
    /// (the same skin, so it moves with every expression of the head) with texture coordinates of its own: the face seen from the front, 256
    /// texels across, sharper than the photo atlas of the skin. Redness, bruises, cuts and blood are painted into it and multiplied over the
    /// skin (they darken every skin tone the way they would on it), and wet blood gets a shine on a third pass. Swelling is in the mesh:
    /// shapes that puff the eyes, the cheekbones, the nose and the lip out along the skin. A body's face is worked out once and shared.
    /// </summary>
    public sealed class FighterFace
    {
        public const int Size = 128; // 1.3 mm a texel on a face: a repaint costs a quarter of 256's
        public const int Shapes = 6; // eye L, eye R, cheek L, cheek R, nose, lip

        sealed class Shape
        {
            public Mesh source, mesh;
            public FaceMarks marks;
            public FaceFrame frame;
            public Vector2 lo, hi;     // the face plane the layer's texture covers (face frame x and y, metres)
            public int first;          // the blend shape index of the first swelling (eye L)
            public int users;
            public bool guessed;
            public float[] mask;       // how far inside the layer each texel is (0 at its edge .. 1)
        }
        static readonly List<Shape> shapes = new List<Shape>();
        static FaceMarkSet markSet;

        /// <summary>The marks of every body (Resources/Octagon/Look/FaceMarks.json).</summary>
        public static FaceMarkSet MarkSet
        {
            get
            {
                if (markSet != null) return markSet;
                var ta = Resources.Load<TextAsset>("Octagon/Look/FaceMarks");
                try { markSet = ta != null ? JsonUtility.FromJson<FaceMarkSet>(ta.text) : null; } catch (Exception) { markSet = null; }
                return markSet ??= new FaceMarkSet();
            }
        }
        /// <summary>The tool: marks moved by hand, used from the next face that is made (the shapes already made are dropped).</summary>
        public static void UseMarks(FaceMarkSet set)
        {
            markSet = set;
            for (int i = shapes.Count - 1; i >= 0; i--) if (shapes[i].users == 0) { Kill(shapes[i].mesh); shapes.RemoveAt(i); }
        }

        static FaceKeepOutSet keepOut;
        /// <summary>Build 015: what is on each face but not skin (Resources/Octagon/Look/FaceKeepOut.json).</summary>
        public static FaceKeepOutSet KeepOut
        {
            get
            {
                if (keepOut != null) return keepOut;
                var ta = Resources.Load<TextAsset>("Octagon/Look/FaceKeepOut");
                try { keepOut = ta != null ? JsonUtility.FromJson<FaceKeepOutSet>(ta.text) : null; } catch (Exception) { keepOut = null; }
                return keepOut ??= new FaceKeepOutSet();
            }
        }
        /// <summary>The lab: a new keep-out list, used from the next face that is made (like <see cref="UseMarks"/>).</summary>
        public static void UseKeepOut(FaceKeepOutSet set)
        {
            keepOut = set;
            for (int i = shapes.Count - 1; i >= 0; i--) if (shapes[i].users == 0) { Kill(shapes[i].mesh); shapes.RemoveAt(i); }
        }

        readonly SkinnedMeshRenderer smr;
        readonly Shape shape;
        readonly Mesh before;
        readonly Material[] plain, marked;
        readonly Material multiply, gloss;
        readonly MaterialLibrary lib; // the library that made them, to hand them back
        readonly Texture2D tint, wet;
        readonly float[] weight = new float[Shapes];
        int paintedVersion = -1;
        float sincePaint = 9f;
        bool showing;
        public bool Valid { get; private set; }
        public string Note { get; private set; } = "";
        /// <summary>Tests: the marks as last painted (rgb multiplied over the skin) and the shine of the blood (alpha).</summary>
        public Texture2D Tint => tint;
        public Texture2D Wet => wet;
        public FaceMarks Marks => shape?.marks;
        public bool Guessed => shape != null && shape.guessed;
        public int Paints { get; private set; }
        /// <summary>The tool and the tests: the body's face frame, the skin it is drawn on, the face layer's triangles and the rectangle of
        /// the face plane its texture covers.</summary>
        public FaceFrame Frame => shape.frame;
        Transform headBone;
        Matrix4x4 headBind;
        /// <summary>A point of the face frame where it is now in the world (with the head: the marks ride it).</summary>
        public Vector3 World(Vector3 face) => headBone.localToWorldMatrix.MultiplyPoint3x4(headBind.MultiplyPoint3x4(shape.frame.ToMesh(face)));
        /// <summary>A direction of the face frame in the world now.</summary>
        public Vector3 WorldDir(Vector3 face) => headBone.localToWorldMatrix.MultiplyVector(headBind.MultiplyVector(shape.frame.DirToMesh(face))).normalized;
        public SkinnedMeshRenderer Renderer => smr;
        public int LayerTriangles => shape != null ? (int)shape.mesh.GetIndexCount(shape.mesh.subMeshCount - 1) / 3 : 0;
        public Vector2 PlaneLo => shape.lo;
        public Vector2 PlaneHi => shape.hi;
        /// <summary>How far each swelling shape is out now (0..100).</summary>
        public float Weight(int s) => weight[s];
        /// <summary>A point of the face frame in the world, as the model stands in its bind pose (the tool's model does).</summary>
        public Vector3 BindWorld(Vector3 face) => smr.transform.TransformPoint(shape.frame.ToMesh(face));

        public static FighterFace Make(AnimatedFighterRig rig, string body, MaterialLibrary mats)
        {
            if (rig == null || !rig.Valid || mats == null) return null;
            var f = new FighterFace(rig.ModelRoot, rig.Bone(HumanBodyBones.Head), rig.Bone(HumanBodyBones.LeftUpperLeg), rig.Bone(HumanBodyBones.RightUpperLeg), body, mats);
            return f.Valid ? f : null;
        }

        /// <summary>The Face Damage Tool: a face on a model of its own (Note says why when it is not Valid).</summary>
        public static FighterFace Make(Animator animator, string body, MaterialLibrary mats)
        {
            if (animator == null || mats == null) return null;
            return new FighterFace(animator.gameObject, animator.GetBoneTransform(HumanBodyBones.Head), animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                                   animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), body, mats);
        }

        FighterFace(GameObject model, Transform head, Transform legL, Transform legR, string body, MaterialLibrary mats)
        {
            if (head == null || model == null) { Note = "no head"; return; }
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && Array.IndexOf(r.bones, head) >= 0 && (smr == null || r.sharedMesh.vertexCount > smr.sharedMesh.vertexCount)) smr = r;
            if (smr == null) { Note = "no skin on the head"; return; }
            if (!smr.sharedMesh.isReadable) { Note = "the body's mesh is not readable"; return; }
            try { shape = ShapeOf(smr, head, legL, legR, model.transform, body); }
            catch (Exception e) { Note = "face: " + e.Message; shape = null; }
            if (shape == null) { if (Note == "") Note = "no face found"; return; }
            shape.users++;
            headBone = head; headBind = smr.sharedMesh.bindposes[Array.IndexOf(smr.bones, head)];
            before = smr.sharedMesh;
            plain = smr.sharedMaterials;
            // the marks are a multiplier (linear: a gamma texture would darken them), the blood a colour
            tint = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = body + " face marks", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            wet = new Texture2D(Size, Size, TextureFormat.RGBA32, true, false) { name = body + " face blood", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            lib = mats;
            multiply = mats.Get(MaterialLibrary.Kind.Multiply, Color.white, 0f, tint);
            gloss = mats.Get(MaterialLibrary.Kind.Wet, Color.white, .6f, wet); // wet, but a broad sheen (sharper made white lines along the blood)
            gloss.renderQueue = multiply.renderQueue + 1; // the shine over the marks
            // the body's own parts as they were, the marks on the face layer (the last part), and the shine drawn over it again
            int subs = shape.mesh.subMeshCount - 1;
            marked = new Material[subs + 2];
            for (int i = 0; i < subs; i++) marked[i] = plain.Length > 0 ? plain[Mathf.Min(i, plain.Length - 1)] : multiply;
            marked[subs] = multiply; marked[subs + 1] = gloss;
            smr.sharedMesh = shape.mesh;
            Clean();
            Valid = true;
        }

        /// <summary>The marks and the swelling of a fighter's face this frame.</summary>
        /// <summary>CI: what the layer shows now.</summary>
        public string DebugState => $"showing {showing}, painted v{paintedVersion}, swell {string.Join("/", System.Array.ConvertAll(weight, w => w.ToString("0")))}, " +
            $"mesh {(smr != null && smr.sharedMesh != null ? smr.sharedMesh.name + " (" + smr.sharedMesh.blendShapeCount + " shapes, first " + shape.first + ")" : "none")}, " +
            $"set {(smr != null && smr.sharedMesh != null && shape.first < smr.sharedMesh.blendShapeCount ? smr.GetBlendShapeWeight(shape.first).ToString("0") : "-")}";

        public void Update(FaceDamage face, float dt)
        {
            if (!Valid) return;
            bool on = face != null && face.Marked;
            if (on != showing) { smr.sharedMaterials = on ? marked : plain; showing = on; }
            float rate = 40f * Mathf.Max(dt, 0f);
            for (int s = 0; s < Shapes; s++)
            {
                float want = on ? SwellOf(face, s) * 100f : 0f;
                float w = dt <= 0f ? want : Mathf.MoveTowards(weight[s], want, rate + Mathf.Abs(want - weight[s]) * 2f * dt);
                if (Mathf.Abs(w - weight[s]) > .01f || w == 0f && weight[s] != 0f) { weight[s] = w; smr.SetBlendShapeWeight(shape.first + s, w); }
            }
            if (!on) return;
            sincePaint += dt;
            if (face.version != paintedVersion && (sincePaint >= .25f || paintedVersion < 0 || dt <= 0f)) Paint(face);
        }

        /// <summary>How far each swelling shape is out (0..1) for a face.</summary>
        static float SwellOf(FaceDamage face, int s)
        {
            float z = face.zone[s]; // the shapes are in the order of the zones
            float from = s == FaceDamage.Nose ? .4f : FaceDamage.SwellFrom;
            float t = Mathf.Clamp01((z - from) / (1f - from));
            return t * t * (3f - 2f * t) * (s >= FaceDamage.CheekL && s <= FaceDamage.CheekR ? .9f : 1f);
        }

        public void Destroy()
        {
            if (smr != null && before != null) { smr.sharedMesh = before; smr.sharedMaterials = plain; }
            if (shape != null) shape.users--;
            Kill(tint); Kill(wet);
            lib?.Release(multiply); lib?.Release(gloss); // (a long session left two materials behind for each face it had made)
            Valid = false;
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ the face of a body

        static Shape ShapeOf(SkinnedMeshRenderer smr, Transform head, Transform legL, Transform legR, Transform model, string body)
        {
            var src = smr.sharedMesh;
            foreach (var s in shapes) if (s.source == src) return s;
            if (!FaceFrame.Of(smr, head, legL, legR, model, out var frame)) return null;
            var shape = Build(src, smr.bones, head, smr.bones.Length > 0 ? Array.IndexOf(smr.bones, head) : -1, frame, body);
            if (shape == null) return null;
            for (int i = 0; i < shapes.Count && shapes.Count >= 4; i++)
                if (shapes[i].users == 0) { Kill(shapes[i].mesh); shapes.RemoveAt(i); i--; }
            shapes.Add(shape);
            return shape;
        }

        /// <summary>Where every vertex of a body is in its face frame, and how much of it the head carries.</summary>
        public static void Measure(Mesh src, int headBone, int neckBone, FaceFrame frame, out Vector3[] fp, out float[] onHead)
        {
            var verts = src.vertices;
            int n = verts.Length;
            fp = new Vector3[n]; onHead = new float[n];
            for (int i = 0; i < n; i++) fp[i] = frame.ToFace(verts[i]);
            var bpv = src.GetBonesPerVertex();
            var bw = src.GetAllBoneWeights();
            int at = 0;
            for (int i = 0; i < n && i < bpv.Length; i++)
            {
                int c = bpv[i];
                for (int j = 0; j < c; j++)
                {
                    var w = bw[at + j];
                    if (w.boneIndex == headBone) onHead[i] += w.weight;
                    else if (w.boneIndex == neckBone) onHead[i] += w.weight * .5f;
                }
                at += c;
            }
        }

        /// <summary>A guess at the marks from the shape of the head alone: the nose is its most forward point, the chin the lowest one in
        /// front, and the rest sits where it does on an adult's face.</summary>
        public static FaceMarks Guess(Vector3[] fp, float[] onHead, string body)
        {
            float crown = float.MinValue;
            int noseI = -1;
            for (int i = 0; i < fp.Length; i++)
            {
                if (onHead[i] < .5f) continue;
                if (fp[i].y > crown) crown = fp[i].y;
            }
            for (int i = 0; i < fp.Length; i++)
            {
                var p = fp[i];
                if (onHead[i] < .5f || Mathf.Abs(p.x) > .02f || p.y < crown - .2f || p.y > crown - .08f) continue;
                if (noseI < 0 || p.z > fp[noseI].z) noseI = i;
            }
            if (noseI < 0) return null;
            var nose = fp[noseI];
            float chin = nose.y;
            for (int i = 0; i < fp.Length; i++)
            {
                var p = fp[i];
                if (onHead[i] < .3f || Mathf.Abs(p.x) > .025f || p.z < nose.z - .045f || p.y > nose.y) continue;
                chin = Mathf.Min(chin, p.y);
            }
            float k = Mathf.Clamp((crown - nose.y) / .155f, .7f, 1.4f);
            var m = new FaceMarks { body = body, nose = nose };
            m.chin = new Vector3(0f, chin, Surface(fp, 0f, chin + .008f * k, nose.z - .03f * k));
            float eyeY = nose.y + .034f * k;
            m.eyeL = new Vector3(-.032f * k, eyeY, Surface(fp, -.032f * k, eyeY, nose.z - .02f * k));
            m.eyeR = new Vector3(.032f * k, eyeY, Surface(fp, .032f * k, eyeY, nose.z - .02f * k));
            float mouthY = nose.y - .032f * k;
            m.mouth = new Vector3(0f, mouthY, Surface(fp, 0f, mouthY, nose.z - .015f * k));
            return m;
        }

        /// <summary>The front of the face at (x, y): the most forward point within 6 mm (or a fallback depth).</summary>
        public static float Surface(Vector3[] fp, float x, float y, float fallback)
        {
            float best = float.MinValue;
            for (int i = 0; i < fp.Length; i++)
            {
                var p = fp[i];
                if (Mathf.Abs(p.x - x) > .006f || Mathf.Abs(p.y - y) > .006f) continue;
                if (p.z > best) best = p.z;
            }
            return best > float.MinValue ? best : fallback;
        }

        /// <summary>The rectangle of the face plane the layer covers (from below the chin to the forehead, cheekbone to cheekbone).</summary>
        public static void Plane(FaceMarks m, out Vector2 lo, out Vector2 hi)
        {
            float k = m.Scale, cx = (m.eyeL.x + m.eyeR.x) * .5f;
            lo = new Vector2(cx - .082f * k, m.chin.y - .014f * k);
            hi = new Vector2(cx + .082f * k, m.EyeLine + .066f * k);
        }

        static Shape Build(Mesh src, Transform[] bones, Transform head, int headBone, FaceFrame frame, string body)
        {
            int neckBone = -1;
            if (head != null && head.parent != null) neckBone = Array.IndexOf(bones, head.parent);
            Measure(src, headBone, neckBone, frame, out var fp, out var onHead);
            var known = MarkSet.Of(body);
            var marks = known != null ? known.Copy() : Guess(fp, onHead, body);
            if (marks == null) return null;
            Plane(marks, out var lo, out var hi);
            float k = marks.Scale;
            float zMin = marks.nose.z - .095f * k;

            // the face's triangles: all three corners in the plane's rectangle, in front of the ears, carried by the head
            int n = src.vertexCount;
            bool[] inFace = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var p = fp[i];
                // the box is the front of the head; the weight only keeps out anything else that stands in it (on some bodies the head
                // bone carries a third of the nose and the mouth, the neck the rest)
                inFace[i] = onHead[i] >= .1f && p.x > lo.x && p.x < hi.x && p.y > lo.y && p.y < hi.y && p.z > zMin;
            }
            // Build 015: what sits on the face but is not skin (TP's glasses) stays out: nothing painted on it, and it doesn't swell
            var keep = KeepOut.Of(body);
            if (keep != null && keep.vertices == n) foreach (int v in keep.Indices()) if (v >= 0 && v < n) inFace[v] = false;
            var layerTris = new List<int>(4096);
            int subs = src.subMeshCount;
            for (int sm = 0; sm < subs; sm++)
            {
                if (src.GetTopology(sm) != MeshTopology.Triangles) continue;
                var tris = src.GetTriangles(sm);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                    if (inFace[tris[t]] && inFace[tris[t + 1]] && inFace[tris[t + 2]]) { layerTris.Add(tris[t]); layerTris.Add(tris[t + 1]); layerTris.Add(tris[t + 2]); }
            }
            if (layerTris.Count < 300) return null; // no face in front (a mask, a helmet, a model facing the other way)

            // the layer's own vertices: copies of the face's, a fifth of a millimetre out, with the face plane as texture coordinates
            var map = new Dictionary<int, int>(layerTris.Count / 2);
            var copyOf = new List<int>(layerTris.Count / 2);
            for (int t = 0; t < layerTris.Count; t++)
            {
                int v = layerTris[t];
                if (!map.TryGetValue(v, out int c)) { c = n + copyOf.Count; map[v] = c; copyOf.Add(v); }
                layerTris[t] = c;
            }
            int m = copyOf.Count, total = n + m;

            var verts = new List<Vector3>(total); src.GetVertices(verts);
            var normals = new List<Vector3>(total); src.GetNormals(normals);
            bool hasNormals = normals.Count == n;
            var tangents = new List<Vector4>(total); src.GetTangents(tangents);
            bool hasTangents = tangents.Count == n;
            var uv0 = new List<Vector2>(total); src.GetUVs(0, uv0);
            bool hasUv = uv0.Count == n;
            float lift = .0002f / frame.metres;
            for (int j = 0; j < m; j++)
            {
                int v = copyOf[j];
                Vector3 nrm = hasNormals ? normals[v] : frame.fwd;
                verts.Add(verts[v] + nrm * lift);
                if (hasNormals) normals.Add(normals[v]);
                if (hasTangents) tangents.Add(tangents[v]);
                var p = fp[v];
                if (hasUv) uv0.Add(new Vector2((p.x - lo.x) / (hi.x - lo.x), (p.y - lo.y) / (hi.y - lo.y)));
            }

            var mesh = new Mesh { name = src.name + " + face" };
            mesh.indexFormat = total > 65535 ? IndexFormat.UInt32 : src.indexFormat;
            mesh.SetVertices(verts);
            if (hasNormals) mesh.SetNormals(normals);
            if (hasTangents) mesh.SetTangents(tangents);
            if (hasUv) mesh.SetUVs(0, uv0);
            for (int ch = 1; ch < 8; ch++)
            {
                if (!src.HasVertexAttribute(VertexAttribute.TexCoord0 + ch)) continue;
                var l = new List<Vector4>(total); src.GetUVs(ch, l);
                if (l.Count != n) continue;
                for (int j = 0; j < m; j++) l.Add(l[copyOf[j]]);
                mesh.SetUVs(ch, l);
            }
            if (src.HasVertexAttribute(VertexAttribute.Color))
            {
                var cols = new List<Color32>(total); src.GetColors(cols);
                if (cols.Count == n) { for (int j = 0; j < m; j++) cols.Add(cols[copyOf[j]]); mesh.SetColors(cols); }
            }
            mesh.bindposes = src.bindposes;
            {
                var bpv = src.GetBonesPerVertex();
                var bw = src.GetAllBoneWeights();
                var starts = new int[n];
                int at = 0;
                for (int i = 0; i < n; i++) { starts[i] = at; at += bpv[i]; }
                int extra = 0;
                for (int j = 0; j < m; j++) extra += bpv[copyOf[j]];
                var bpv2 = new NativeArray<byte>(total, Allocator.Temp);
                var bw2 = new NativeArray<BoneWeight1>(bw.Length + extra, Allocator.Temp);
                NativeArray<byte>.Copy(bpv, bpv2, n);
                NativeArray<BoneWeight1>.Copy(bw, bw2, bw.Length);
                int w = bw.Length;
                for (int j = 0; j < m; j++)
                {
                    int v = copyOf[j];
                    bpv2[n + j] = bpv[v];
                    for (int q = 0; q < bpv[v]; q++) bw2[w++] = bw[starts[v] + q];
                }
                mesh.SetBoneWeights(bpv2, bw2);
                bpv2.Dispose(); bw2.Dispose();
            }
            mesh.subMeshCount = subs + 1;
            for (int sm = 0; sm < subs; sm++) mesh.SetIndices(src.GetIndices(sm), src.GetTopology(sm), sm, false);
            mesh.SetTriangles(layerTris, subs, false);
            var b = src.bounds; b.Expand(.03f / frame.metres); mesh.bounds = b;

            // the body's own shapes, if it has any, then the swelling
            var dv = new Vector3[total]; var dn = new Vector3[total]; var dt = new Vector3[total];
            var sv = new Vector3[n]; var sn = new Vector3[n]; var st = new Vector3[n];
            for (int s = 0; s < src.blendShapeCount; s++)
                for (int f = 0; f < src.GetBlendShapeFrameCount(s); f++)
                {
                    src.GetBlendShapeFrameVertices(s, f, sv, sn, st);
                    Array.Copy(sv, dv, n); Array.Copy(sn, dn, n); Array.Copy(st, dt, n);
                    for (int j = 0; j < m; j++) { dv[n + j] = sv[copyOf[j]]; dn[n + j] = sn[copyOf[j]]; dt[n + j] = st[copyOf[j]]; }
                    mesh.AddBlendShapeFrame(src.GetBlendShapeName(s), src.GetBlendShapeFrameWeight(s, f), dv, dn, dt);
                }
            int first = mesh.blendShapeCount;
            var faceVerts = new List<int>(m);
            for (int j = 0; j < m; j++) faceVerts.Add(copyOf[j]);
            var weld = Weld(fp, faceVerts);
            var srcVerts = src.vertices; var srcNormals = hasNormals ? src.normals : null;
            for (int s = 0; s < Shapes; s++)
            {
                Swell(s, marks, fp, frame, faceVerts, srcNormals, out var lift3);
                Array.Clear(dv, 0, total); Array.Clear(dn, 0, total);
                bool any = false;
                foreach (var kv in lift3) { dv[kv.Key] = kv.Value; any = true; }
                if (any && hasNormals) NormalDeltas(srcVerts, layerTris, copyOf, n, dv, weld, dn);
                for (int j = 0; j < m; j++) { dv[n + j] = dv[copyOf[j]]; dn[n + j] = dn[copyOf[j]]; }
                mesh.AddBlendShapeFrame(ShapeNames[s], 100f, dv, dn, null);
            }
            mesh.UploadMeshData(false);
            var mask = EdgeMask(fp, layerTris, copyOf, n, lo, hi, 6f);
            return new Shape { source = src, mesh = mesh, marks = marks, frame = frame, lo = lo, hi = hi, first = first, guessed = known == null, mask = mask };
        }

        static readonly string[] ShapeNames = { "swell eye L", "swell eye R", "swell cheek L", "swell cheek R", "swell nose", "swell lip" };

        /// <summary>Where one swelling puffs the face out (face frame centre and radii, metres) and by how much at its middle.</summary>
        public static void SwellArea(int s, FaceMarks mk, out Vector3 centre, out Vector3 radii, out float amount)
        {
            float k = mk.Scale;
            switch (s)
            {
                case 0: case 1:
                {
                    int side = s == 0 ? -1 : 1;
                    centre = mk.Eye(side) + new Vector3(side * .002f * k, .003f * k, .004f * k); // the upper lid more than the lower
                    radii = new Vector3(.022f, .018f, .03f) * k; amount = .0105f * k; break;
                }
                case 2: case 3:
                {
                    int side = s == 2 ? -1 : 1;
                    centre = mk.Cheek(side); radii = new Vector3(.02f, .017f, .03f) * k; amount = .0075f * k; break;
                }
                case 4: centre = mk.nose + new Vector3(0f, .006f * k, -.008f * k); radii = new Vector3(.014f, .022f, .025f) * k; amount = .004f * k; break;
                default: centre = mk.mouth + new Vector3(0f, -.002f * k, 0f); radii = new Vector3(.024f, .011f, .022f) * k; amount = .0045f * k; break;
            }
        }

        /// <summary>One swelling: every face vertex inside its area moves out along the skin, most at the middle.</summary>
        static void Swell(int s, FaceMarks mk, Vector3[] fp, FaceFrame frame, List<int> faceVerts, Vector3[] normals, out Dictionary<int, Vector3> lift)
        {
            SwellArea(s, mk, out var c, out var r, out float a);
            lift = new Dictionary<int, Vector3>();
            foreach (int v in faceVerts)
            {
                var d = fp[v] - c;
                float q = (d.x * d.x) / (r.x * r.x) + (d.y * d.y) / (r.y * r.y) + (d.z * d.z) / (r.z * r.z);
                if (q >= 1f) continue;
                float f = (1f - q) * (1f - q);
                Vector3 nrm = normals != null ? normals[v].normalized : frame.fwd;
                // forward of the face more than to its side (a swelling bulges out of the face, it doesn't slide along it)
                var nf = frame.DirToFace(nrm); nf.z = Mathf.Max(nf.z, .35f); nf.Normalize();
                lift[v] = frame.DirToMesh(nf) * (a * f / frame.metres);
            }
        }

        /// <summary>Vertices at one place (split by the texture's seams) share their normal: a key for each place.</summary>
        static Dictionary<int, int> Weld(Vector3[] fp, List<int> verts)
        {
            var at = new Dictionary<long, int>(verts.Count);
            var group = new Dictionary<int, int>(verts.Count);
            foreach (int v in verts)
            {
                var p = fp[v];
                long key = ((long)Mathf.RoundToInt(p.x * 20000f) & 0x1FFFFF) | (((long)Mathf.RoundToInt(p.y * 20000f) & 0x1FFFFF) << 21) | (((long)Mathf.RoundToInt(p.z * 20000f) & 0x1FFFFF) << 42);
                if (!at.TryGetValue(key, out int g)) { g = at.Count; at[key] = g; }
                group[v] = g;
            }
            return group;
        }

        /// <summary>How the normals turn when a shape is on: the normals of the face worked out with and without it (welded at the seams).</summary>
        static void NormalDeltas(Vector3[] verts, List<int> layerTris, List<int> copyOf, int n, Vector3[] dv, Dictionary<int, int> weld, Vector3[] dn)
        {
            int groups = 0;
            foreach (var g in weld.Values) groups = Mathf.Max(groups, g + 1);
            var a = new Vector3[groups]; var b = new Vector3[groups];
            for (int t = 0; t + 2 < layerTris.Count; t += 3)
            {
                int i0 = copyOf[layerTris[t] - n], i1 = copyOf[layerTris[t + 1] - n], i2 = copyOf[layerTris[t + 2] - n];
                Vector3 p0 = verts[i0], p1 = verts[i1], p2 = verts[i2];
                Vector3 na = Vector3.Cross(p1 - p0, p2 - p0);
                Vector3 q0 = p0 + dv[i0], q1 = p1 + dv[i1], q2 = p2 + dv[i2];
                Vector3 nb = Vector3.Cross(q1 - q0, q2 - q0);
                int g0 = weld[i0], g1 = weld[i1], g2 = weld[i2];
                a[g0] += na; a[g1] += na; a[g2] += na;
                b[g0] += nb; b[g1] += nb; b[g2] += nb;
            }
            foreach (var kv in weld)
            {
                int g = kv.Value;
                if (a[g].sqrMagnitude < 1e-20f || b[g].sqrMagnitude < 1e-20f) continue;
                var d = b[g].normalized - a[g].normalized;
                if (d.sqrMagnitude > 1e-10f) dn[kv.Key] = d;
            }
        }

        // ------------------------------------------------------------------ the marks

        static float[] sRed, sBruise, sBlood, sDark;
        static readonly Color32 White = new Color32(255, 255, 255, 255);

        void Clean()
        {
            var t = tint.GetRawTextureData<Color32>(); var w = wet.GetRawTextureData<Color32>();
            for (int i = 0; i < Size * Size; i++) { t[i] = White; w[i] = default; }
            tint.Apply(true); wet.Apply(true);
        }

        static void EnsureScratch()
        {
            if (sRed != null) return;
            int n = Size * Size;
            sRed = new float[n]; sBruise = new float[n]; sBlood = new float[n]; sDark = new float[n];
        }

        /// <summary>How far inside the face layer a point of the face is: 1 well inside, fading to 0 at the layer's edge (the marks fade
        /// out before it, so the layer never shows as a patch).</summary>
        public float Coverage(Vector3 face)
        {
            if (shape == null) return 0f;
            float u = (face.x - shape.lo.x) / (shape.hi.x - shape.lo.x) * Size - .5f, v = (face.y - shape.lo.y) / (shape.hi.y - shape.lo.y) * Size - .5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, Size - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(v), 0, Size - 1);
            int x1 = Mathf.Min(x0 + 1, Size - 1), y1 = Mathf.Min(y0 + 1, Size - 1);
            float fx = Mathf.Clamp01(u - x0), fy = Mathf.Clamp01(v - y0);
            var m = shape.mask;
            return Mathf.Lerp(Mathf.Lerp(m[y0 * Size + x0], m[y0 * Size + x1], fx), Mathf.Lerp(m[y1 * Size + x0], m[y1 * Size + x1], fx), fy);
        }

        /// <summary>Paints the marks of a face into the layer's textures (no garbage: the scratch layers are shared, the textures written in place).</summary>
        public void Paint(FaceDamage face)
        {
            EnsureScratch();
            Array.Clear(sRed, 0, sRed.Length); Array.Clear(sBruise, 0, sBruise.Length); Array.Clear(sBlood, 0, sBlood.Length); Array.Clear(sDark, 0, sDark.Length);
            var mk = shape.marks;
            float k = mk.Scale;
            painter.Begin(shape.lo, shape.hi);
            for (int side = -1; side <= 1; side += 2)
            {
                int ez = FaceDamage.EyeOf(side), cz = FaceDamage.CheekOf(side);
                var eye = mk.Eye(side);
                // a black eye: round the socket, deepest on the lids and under the eye
                Zone(face, ez, eye.x + side * .002f * k, eye.y - .003f * k, .026f * k, .022f * k);
                Zone(face, cz, mk.Cheek(side).x, mk.Cheek(side).y, .024f * k, .02f * k);
                float shut = face.Shut(side);
                if (shut > .2f)
                {
                    // shut: the lids puffed together over the eye, a crease where they meet
                    // (Build 013: deeper, so an eye swollen shut reads as shut on the week's FACE page too, where the fresh redness has gone)
                    painter.Blob(sBruise, eye.x, eye.y, .018f * k, .012f * k, .8f * shut);
                    painter.Blob(sRed, eye.x, eye.y + .002f * k, .021f * k, .015f * k, .5f * shut);
                    painter.Line(sDark, eye.x - side * .013f * k, eye.y - .0012f * k, eye.x + side * .013f * k, eye.y + .0008f * k, .0014f * k * (.5f + shut), .75f * shut);
                }
            }
            Zone(face, FaceDamage.Nose, mk.nose.x, (mk.nose.y + mk.EyeLine) * .5f - .004f * k, .014f * k, .03f * k);
            Zone(face, FaceDamage.Mouth, mk.mouth.x, mk.mouth.y, .028f * k, .016f * k);

            // cuts, and the blood that runs from them
            for (int c = 0; c < FaceDamage.Spots; c++)
            {
                float depth = face.cut[c];
                if (depth <= 0f && face.blood[c] <= .01f)
                {
                    // Build 013: a cut from an earlier fight, closed but not healed (a dark line in a red rim), or the scar an old one left (a thin pink line)
                    float healing = face.fragile[c], old = face.scar[c];
                    if (healing <= .01f && old <= .01f) continue;
                    CutLine(mk, c, .25f + .35f * Mathf.Max(healing, old * .8f), out var a0, out var b0, out float wh);
                    if (healing > .01f)
                    {
                        // stitched: a dark seam in a swollen red rim, and the stitches across it (they show through an eyebrow)
                        painter.Line(sRed, a0.x, a0.y, b0.x, b0.y, wh * 5f, .55f + .45f * healing);
                        painter.Line(sBruise, a0.x, a0.y, b0.x, b0.y, wh * 3f, .3f * healing);
                        painter.Line(sDark, a0.x, a0.y, b0.x, b0.y, wh * .9f, .35f + .5f * healing);
                        var seamAcross = new Vector2(a0.y - b0.y, b0.x - a0.x).normalized * wh * 2.2f;
                        int seams = 3 + Mathf.RoundToInt(2f * healing);
                        for (int si = 1; si <= seams; si++)
                        {
                            var seamAt = Vector2.Lerp(a0, b0, si / (seams + 1f));
                            painter.Line(sDark, seamAt.x - seamAcross.x, seamAt.y - seamAcross.y, seamAt.x + seamAcross.x, seamAt.y + seamAcross.y, wh * .5f, .5f + .3f * healing);
                        }
                    }
                    else
                    {
                        // scar tissue: a pale pink ridge, wider the heavier it is
                        painter.Line(sRed, a0.x, a0.y, b0.x, b0.y, wh * (1.6f + 1.4f * old), .6f + .4f * old);
                        painter.Line(sDark, a0.x, a0.y, b0.x, b0.y, wh * .4f, .12f + .1f * old);
                    }
                    continue;
                }
                CutLine(mk, c, Mathf.Max(depth, .2f), out var a, out var b, out float width);
                painter.Line(sDark, a.x, a.y, b.x, b.y, width, .75f);
                painter.Line(sRed, a.x, a.y, b.x, b.y, width * 4f, .45f * Mathf.Max(depth, .2f));
                float run = face.blood[c];
                if (run <= .01f) continue;
                int side = c == FaceDamage.BrowL || c == FaceDamage.UnderL ? -1 : c == FaceDamage.Bridge ? 0 : 1;
                var mid = (a + b) * .5f;
                // the blood wells along the cut, then runs down the face: one stream, and a second beside it when it pours
                painter.Blob(sBlood, mid.x, mid.y - width * .5f, Vector2.Distance(a, b) * .6f, width * 2.6f, .45f + .45f * run);
                float len = (c <= FaceDamage.BrowR ? .058f : c == FaceDamage.Bridge ? .034f : .042f) * k * Mathf.Sqrt(run);
                float w0 = (.0034f + .0022f * depth) * k;
                float drift = c <= FaceDamage.BrowR ? side * .2f : c == FaceDamage.Bridge ? .14f : side * .08f;
                Stream(mid.x + side * .002f * k, mid.y - width, len, w0, drift, c * 1.7f + 1f, .6f + .4f * run);
                if (run > .6f) Stream(mid.x - side * .004f * k, mid.y - width, len * .55f, w0 * .7f, drift * 1.6f, c * 2.3f + 4f, .6f * run);
            }
            float nose = face.blood[FaceDamage.NoseBleed];
            if (nose > .01f)
            {
                // from the nostrils over the upper lip, smeared on the lip
                float y0 = mk.nose.y - .011f * k, lipY = mk.mouth.y + .006f * k;
                float len = Mathf.Max(.004f * k, (y0 - lipY) * Mathf.Min(1f, .4f + nose));
                for (int side = -1; side <= 1; side += 2)
                    Stream(mk.nose.x + side * .0055f * k, y0, len * (side < 0 ? 1f : .85f), .0042f * k, side * .04f, side * 1.3f + 7f, .5f + .45f * nose);
                if (nose > .3f)
                {
                    painter.Line(sBlood, mk.mouth.x - .012f * k, lipY, mk.mouth.x + .012f * k, lipY - .001f * k, .004f * k, .55f * nose);
                    painter.Blob(sBlood, mk.mouth.x, lipY, .016f * k, .005f * k, .3f * nose);
                }
                if (nose > .6f) Stream(mk.mouth.x - .004f * k, mk.mouth.y - .007f * k, .022f * k * (nose - .4f), .0036f * k, -.05f, 9f, .45f + .4f * nose);
            }
            float lip = face.blood[FaceDamage.MouthBleed];
            if (lip > .01f)
            {
                int side = face.zone[FaceDamage.CheekL] > face.zone[FaceDamage.CheekR] ? -1 : 1;
                painter.Blob(sBlood, mk.mouth.x + side * .011f * k, mk.mouth.y, .009f * k, .004f * k, .55f * lip);
                Stream(mk.mouth.x + side * .016f * k, mk.mouth.y - .002f * k, .024f * k * Mathf.Sqrt(lip), .003f * k, side * .1f, 11f, .45f + .4f * lip);
            }

            // into colours: multiplied over the skin (white leaves it as it is), and the shine of wet blood; both fade out before the
            // edge of the layer
            var tp = tint.GetRawTextureData<Color32>(); var wp = wet.GetRawTextureData<Color32>();
            var mask = shape.mask;
            for (int i = 0; i < Size * Size; i++)
            {
                float m = mask[i];
                float r = sRed[i], br = sBruise[i], bl = sBlood[i], dk = sDark[i];
                if (m <= 0f || r + br + bl + dk <= 0f) { tp[i] = White; wp[i] = default; continue; }
                if (r > 1f) r = 1f; if (br > 1f) br = 1f; if (bl > 1f) bl = 1f; if (dk > 1f) dk = 1f;
                float cr = 1f, cg = 1f, cb = 1f;
                // (linear values: blood at full multiplies the skin by about .24/.035/.04, which is the dark red of real blood on any skin)
                if (r > 0f) { float t = r * .8f; cg *= 1f - t * .3f; cb *= 1f - t * .32f; }
                if (br > 0f) { cr *= 1f - br * .42f; cg *= 1f - br * .6f; cb *= 1f - br * .38f; }
                if (dk > 0f) { cr *= 1f - dk * .85f; cg *= 1f - dk * .93f; cb *= 1f - dk * .92f; }
                if (bl > 0f) { cr *= 1f - bl * .76f; cg *= 1f - bl * .965f; cb *= 1f - bl * .96f; }
                cr = 1f - (1f - cr) * m; cg = 1f - (1f - cg) * m; cb = 1f - (1f - cb) * m;
                tp[i] = new Color32((byte)(cr * 255f + .5f), (byte)(cg * 255f + .5f), (byte)(cb * 255f + .5f), 255);
                float shine = bl * .42f * m;
                wp[i] = shine > .004f ? new Color32(120, 10, 10, (byte)(shine * 255f)) : default;
            }
            tint.Apply(true); wet.Apply(true);
            paintedVersion = face.version; sincePaint = 0f; Paints++;
        }

        /// <summary>Redness and bruising of one zone.</summary>
        void Zone(FaceDamage face, int z, float cx, float cy, float rx, float ry)
        {
            float dmg = face.zone[z], fresh = face.fresh[z];
            float red = fresh * .6f + Mathf.Min(dmg, .3f) / .3f * .28f;
            float bruise = Mathf.Clamp01((dmg - .22f) / .5f);
            bruise = bruise * bruise * (3f - 2f * bruise);
            if (red > .005f) painter.Blob(sRed, cx, cy, rx, ry, red);
            if (bruise > .005f) painter.Blob(sBruise, cx, cy, rx * .85f, ry * .85f, bruise);
        }

        /// <summary>The line of a cut on the face plane.</summary>
        static void CutLine(FaceMarks mk, int spot, float depth, out Vector2 a, out Vector2 b, out float width)
        {
            float k = mk.Scale;
            Vector3 at; Vector2 dir; float len;
            switch (spot)
            {
                case FaceDamage.BrowL: case FaceDamage.BrowR:
                {
                    int side = spot == FaceDamage.BrowL ? -1 : 1;
                    at = mk.Brow(side); dir = new Vector2(side, .28f).normalized; len = (.010f + .014f * depth) * k; break;
                }
                case FaceDamage.Bridge: at = mk.Bridge; dir = new Vector2(1f, .12f).normalized; len = (.008f + .010f * depth) * k; break;
                default:
                {
                    int side = spot == FaceDamage.UnderL ? -1 : 1;
                    at = mk.Under(side); dir = new Vector2(side, -.35f).normalized; len = (.008f + .012f * depth) * k; break;
                }
            }
            a = new Vector2(at.x, at.y) - dir * len * .5f;
            b = new Vector2(at.x, at.y) + dir * len * .5f;
            width = (.0007f + .0013f * depth) * k;
        }

        /// <summary>Blood running down the face from (x, y): it wanders a little, narrows and fades as it goes, and gathers a little at
        /// its end (a run of blood, not a line drawn with a drop on it).</summary>
        void Stream(float x, float y, float len, float width, float drift, float seed, float amount)
        {
            if (len <= 0f) return;
            float k = shape.marks.Scale;
            int steps = Mathf.Max(3, Mathf.CeilToInt(len / (.0035f * k))); // (3.5 mm a segment follows the sway; shorter ones cost twice the repaint)
            float px = x, py = y;
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps, down = len * t;
                float sway = Mathf.Sin(down / (.011f * k) + seed) * .0022f * k + Mathf.Sin(down / (.0045f * k) + seed * 2.3f) * .0007f * k;
                float nx = x + drift * down + sway * Mathf.Min(1f, t * 3f), ny = y - down;
                float bead = .8f + .2f * Mathf.Sin(down / (.0032f * k) + seed * 3.1f);
                painter.Line(sBlood, px, py, nx, ny, width * 2.4f * (1f - .4f * t), amount * .2f * (1f - t));
                painter.Line(sBlood, px, py, nx, ny, width * bead * (1f - .6f * t), amount * (1f - .55f * t * t));
                px = nx; py = ny;
            }
            painter.Blob(sBlood, px, py, width * .6f, width * .9f, amount * .25f);
        }

        /// <summary>Which texels of the face plane the layer's triangles cover, as a fade from the layer's edge inward (in texels).</summary>
        static float[] EdgeMask(Vector3[] fp, List<int> layerTris, List<int> copyOf, int n, Vector2 lo, Vector2 hi, float fade)
        {
            int N = Size;
            var cover = new bool[N * N];
            float sx = N / (hi.x - lo.x), sy = N / (hi.y - lo.y);
            Vector2 T(int v) { var p = fp[copyOf[v - n]]; return new Vector2((p.x - lo.x) * sx, (p.y - lo.y) * sy); }
            for (int t = 0; t + 2 < layerTris.Count; t += 3)
            {
                Vector2 a = T(layerTris[t]), b = T(layerTris[t + 1]), c = T(layerTris[t + 2]);
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                if (area < 0f) { var s = b; b = c; c = s; }
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - 1)), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - 1)), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1));
                float la = (b - a).magnitude, lb = (c - b).magnitude, lc = (a - c).magnitude;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    // signed distances to the three edges (positive inside), with three quarters of a texel to spare
                    float da = ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x)) / la;
                    float db = ((c.x - b.x) * (py - b.y) - (c.y - b.y) * (px - b.x)) / lb;
                    float dc = ((a.x - c.x) * (py - c.y) - (a.y - c.y) * (px - c.x)) / lc;
                    if (da >= -.75f && db >= -.75f && dc >= -.75f) cover[y * N + x] = true;
                }
            }
            // how far each covered texel is from one that isn't (two passes of a 3-4 chamfer; the border counts as uncovered)
            var d = new int[N * N];
            const int Far = 1 << 20;
            for (int i = 0; i < d.Length; i++) d[i] = cover[i] ? Far : 0;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x;
                if (d[i] == 0) continue;
                int best = d[i];
                best = Math.Min(best, x > 0 ? d[i - 1] + 3 : 3);
                best = Math.Min(best, y > 0 ? d[i - N] + 3 : 3);
                best = Math.Min(best, x > 0 && y > 0 ? d[i - N - 1] + 4 : 4);
                best = Math.Min(best, x < N - 1 && y > 0 ? d[i - N + 1] + 4 : 4);
                d[i] = best;
            }
            for (int y = N - 1; y >= 0; y--)
            for (int x = N - 1; x >= 0; x--)
            {
                int i = y * N + x;
                if (d[i] == 0) continue;
                int best = d[i];
                best = Math.Min(best, x < N - 1 ? d[i + 1] + 3 : 3);
                best = Math.Min(best, y < N - 1 ? d[i + N] + 3 : 3);
                best = Math.Min(best, x < N - 1 && y < N - 1 ? d[i + N + 1] + 4 : 4);
                best = Math.Min(best, x > 0 && y < N - 1 ? d[i + N - 1] + 4 : 4);
                d[i] = best;
            }
            var mask = new float[N * N];
            for (int i = 0; i < mask.Length; i++)
            {
                float t = Mathf.Clamp01((d[i] / 3f - .5f) / fade);
                mask[i] = t * t * (3f - 2f * t);
            }
            return mask;
        }

        readonly Painter painter = new Painter();

        /// <summary>Soft shapes on the face plane, into one of the scratch layers.</summary>
        sealed class Painter
        {
            Vector2 lo, hi; float sx, sy;
            public void Begin(Vector2 lo, Vector2 hi) { this.lo = lo; this.hi = hi; sx = Size / (hi.x - lo.x); sy = Size / (hi.y - lo.y); }

            /// <summary>An elliptical blob, strongest in the middle (adds up).</summary>
            public void Blob(float[] into, float cx, float cy, float rx, float ry, float amount)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - rx - lo.x) * sx)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt((cx + rx - lo.x) * sx));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - ry - lo.y) * sy)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt((cy + ry - lo.y) * sy));
                for (int v = y0; v <= y1; v++)
                {
                    float dy = ((v + .5f) / sy + lo.y - cy) / ry, dy2 = dy * dy;
                    if (dy2 >= 1f) continue;
                    int row = v * Size;
                    for (int u = x0; u <= x1; u++)
                    {
                        float dx = ((u + .5f) / sx + lo.x - cx) / rx, q = dx * dx + dy2;
                        if (q >= 1f) continue;
                        float f = (1f - q) * (1f - q);
                        into[row + u] += amount * f;
                    }
                }
            }

            /// <summary>A line with soft edges (keeps the strongest).</summary>
            public void Line(float[] into, float ax, float ay, float bx, float by, float width, float amount)
            {
                float texel = 1f / Mathf.Min(sx, sy), soft = Mathf.Max(width * .35f, texel * .7f);
                float reach = width * .5f + soft * .5f, reach2 = reach * reach, pad = reach + texel * .5f; // nothing past this is touched
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(ax, bx) - pad - lo.x) * sx)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt((Mathf.Max(ax, bx) + pad - lo.x) * sx));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(ay, by) - pad - lo.y) * sy)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt((Mathf.Max(ay, by) + pad - lo.y) * sy));
                float ex = bx - ax, ey = by - ay, ee = ex * ex + ey * ey;
                for (int v = y0; v <= y1; v++)
                {
                    float py = (v + .5f) / sy + lo.y;
                    int row = v * Size;
                    for (int u = x0; u <= x1; u++)
                    {
                        float px = (u + .5f) / sx + lo.x;
                        float t = ee > 1e-12f ? Mathf.Clamp01(((px - ax) * ex + (py - ay) * ey) / ee) : 0f;
                        float qx = ax + ex * t - px, qy = ay + ey * t - py, d2 = qx * qx + qy * qy;
                        if (d2 >= reach2) continue;
                        float d = Mathf.Sqrt(d2);
                        float f = 1f - Mathf.Clamp01((d - (width * .5f - soft * .5f)) / soft);
                        if (f <= 0f) continue;
                        float val = amount * f;
                        if (val > into[row + u]) into[row + u] = val;
                    }
                }
            }
        }
    }
}
