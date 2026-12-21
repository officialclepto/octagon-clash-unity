using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 006: closed fists in padded 4 oz MMA gloves.
    ///
    /// The owner's fighter models have open, flat hands skinned to a single hand bone (no finger bones), so every guard and punch
    /// read as slap-boxing. Each hand bone is scaled down toward the wrist, which folds the open hand away, and a glove built in
    /// code is drawn over it: a padded fist with the thumb tucked along its underside on the hand bone, and a wrist cuff with a
    /// strap in the fighter's colour on the forearm. Because the cuff follows the forearm and the fist follows the hand, a bent
    /// wrist slides the fist inside the cuff instead of pushing the forearm out through it.
    ///
    /// Sizes come from each model's wrist, measured from its FBX in units of its forearm length (which the rig can measure from
    /// the bones at runtime), so the cuff sits snugly on slim and heavy arms alike.
    ///
    /// Build 008: real MMA gloves. The fist is modelled in Blender by Tools/make_mma_glove.py and read from
    /// Resources/Octagon/Gloves/mma_glove.bytes: a padded knuckle pad with its seams, the bare fingers curled out from under it in the
    /// fighter's own skin colour, the free thumb across them in its leather sleeve, and the grip bar in the palm. Its front is where
    /// the old fist's was, so <see cref="Ball"/> still holds.
    ///
    /// Build 009: the owner's own glove. Their MMA glove model (black leather, a wrap round the wrist) is made into a fist by
    /// Tools/fit_owner_glove.py and read from the same file, now with its colour, normal and smoothness maps: the padded knuckles and
    /// their stitching on the hand bone, the bare fingers curled tight out of the loops into the palm in the fighter's own skin colour,
    /// the thumb across them, and the wrap with its rims on the forearm, tinted in the fighter's colour (Clepto red, TP blue, as in the
    /// owner's reference picture). Its front is still where the old fist's was. Clepto's "Cash" and "Out" patches of Build 008 are gone
    /// (the owner's call). Without the file the code-built fist of Build 006 is used.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // the mesh cache is null-checked and rebuilt
    public sealed class FighterGloves
    {
        /// <summary>Hand bone scale under the glove: small enough that the open hand fits inside the fist.</summary>
        public const float HandShrink = .25f;

        /// <summary>Wrist radius / forearm length per model: the widest forearm section 5-35% of the way from the wrist to the
        /// elbow, measured in Blender from Art/Fighters/&lt;key&gt;/&lt;key&gt;.fbx (both arms).</summary>
        static readonly Dictionary<string, float> WristRadius = new Dictionary<string, float>
        {
            { "ben", .19f }, { "blake", .19f }, { "cf_ath", .18f }, { "cf_fem", .17f }, { "cf_heavy", .24f }, { "cf_lean", .17f },
            { "cf_mid", .20f }, { "clepto", .18f }, { "hayden", .17f }, { "james", .18f }, { "joseph", .16f },
            { "justus", .22f }, { "shane", .14f }, { "tp", .21f },
        };
        const float DefaultWristRadius = .19f;

        /// <summary>Build 008: the skin of each model's arms (sRGB), the median of its albedo there, measured by Tools/glove_skin_tone.py,
        /// for the bare fingers.</summary>
        static readonly Dictionary<string, Color> SkinTone = new Dictionary<string, Color>
        {
            { "ben", new Color(.808f, .580f, .471f) }, { "blake", new Color(.792f, .584f, .467f) }, { "cf_ath", new Color(.694f, .506f, .408f) },
            { "cf_fem", new Color(.741f, .525f, .416f) }, { "cf_heavy", new Color(.698f, .502f, .412f) }, { "cf_lean", new Color(.698f, .518f, .424f) },
            { "cf_mid", new Color(.718f, .506f, .408f) }, { "clepto", new Color(.851f, .608f, .463f) }, { "courtney", new Color(.851f, .596f, .439f) },
            { "hayden", new Color(.875f, .678f, .557f) }, { "james", new Color(.804f, .573f, .459f) }, { "joseph", new Color(.776f, .549f, .427f) },
            { "justus", new Color(.682f, .455f, .286f) }, { "shane", new Color(.847f, .624f, .525f) }, { "tp", new Color(.475f, .286f, .157f) },
        };
        static readonly Color DefaultSkinTone = new Color(.78f, .56f, .44f);

        static Mesh fist, fistMirrored, cuff;

        struct Hand
        {
            public Transform hand, fore;
            public Quaternion fistRot, cuffRot; // glove space -> bone space
            public Vector3 cuffPos;             // wrist in forearm space
            public float radius;                // wrist radius, world units
            public bool mirrored;               // thumb on -X of the glove frame
            public Vector3 restScale;
        }

        readonly Hand[] hands = new Hand[2];
        readonly Material sourceMaterial;
        readonly string modelKey;
        readonly List<Object> owned = new List<Object>();
        public bool Attached { get; private set; }

        /// <summary>Measures both hands. Call in the bind (T) pose, before any clip is evaluated: palms face down and the
        /// thumbs point along <paramref name="bindForward"/>.</summary>
        public FighterGloves(Animator animator, string modelKey, Vector3 bindForward, Material source)
        {
            sourceMaterial = source;
            this.modelKey = modelKey;
            float ratio = modelKey != null && WristRadius.TryGetValue(modelKey, out float r) ? r : DefaultWristRadius;
            for (int s = 0; s < 2; s++)
            {
                var hand = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var fore = animator.GetBoneTransform(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Vector3 axis = hand.position - fore.position;
                float forearm = axis.magnitude;
                axis /= Mathf.Max(1e-5f, forearm);
                Vector3 back = Vector3.ProjectOnPlane(Vector3.up, axis).normalized; // palms down in the T pose
                Quaternion frame = Quaternion.LookRotation(axis, back);           // +Z knuckles, +Y back of the hand
                hands[s] = new Hand
                {
                    hand = hand, fore = fore,
                    fistRot = Quaternion.Inverse(hand.rotation) * frame,
                    cuffRot = Quaternion.Inverse(fore.rotation) * frame,
                    cuffPos = fore.InverseTransformPoint(hand.position),
                    radius = forearm * ratio,
                    mirrored = Vector3.Dot(frame * Vector3.right, bindForward) < 0,
                    restScale = hand.localScale,
                };
            }
        }

        /// <summary>The front of the fist as a ball (0 left, 1 right): how far its middle is from the wrist, and how big it is.</summary>
        public void Ball(int hand, out float ahead, out float size) { ahead = hands[hand].radius * 1.5f; size = hands[hand].radius * 1.22f; }

        /// <summary>Where the knuckles of a glove point: the fist follows the hand, not the forearm.</summary>
        public Vector3 Knuckles(int hand) => hands[hand].hand.rotation * hands[hand].fistRot * Vector3.forward;

        /// <summary>Folds the hands away and puts the gloves on: leather in <paramref name="leather"/> (the code-built glove; the owner's is
        /// black), the wrap in <paramref name="strap"/>.</summary>
        public void Attach(Color leather, Color strap)
        {
            if (Attached || sourceMaterial == null) return;
            Attached = true;
            bool modelled = Modelled.Load();
            Material glove, fingers = null;
            if (modelled)
            {
                glove = Textured(Color.white, "Glove leather");
                band = Textured(StrapColour(strap), "Glove wrap");
                var skin = SkinTone.TryGetValue(modelKey ?? "", out var tone) ? tone : DefaultSkinTone;
                if (sourceMaterial.HasProperty("_BaseColor")) skin *= sourceMaterial.GetColor("_BaseColor"); // the arm's tint too
                skin.a = 1;
                // matte: the fingers are short tubes, nearly all of them seen at a grazing angle, and with a sheen they mirrored the lit cage white
                fingers = Leather(skin * .95f, .14f, "Glove fingers");
            }
            else
            {
                glove = Leather(leather, .52f, "Glove leather");
                band = Leather(StrapColour(strap), .40f, "Glove strap");
            }
            for (int s = 0; s < 2; s++)
            {
                var h = hands[s];
                h.hand.localScale = h.restScale * HandShrink;
                GameObject f, c;
                if (modelled)
                {
                    f = Part(s == 0 ? "Glove L" : "Glove R", h.hand, Vector3.zero, h.fistRot, h.radius, Modelled.Fist(h.mirrored), true,
                        Modelled.FistParts.Select(p => p == "skin" ? fingers : glove).ToArray());
                    c = Part(s == 0 ? "Cuff L" : "Cuff R", h.fore, h.cuffPos, h.cuffRot, h.radius, Modelled.Cuff(h.mirrored), true,
                        Modelled.CuffParts.Select(p => p == "strap" ? band : glove).ToArray());
                }
                else
                {
                    f = Part(s == 0 ? "Glove L" : "Glove R", h.hand, Vector3.zero, h.fistRot, h.radius, Fist(h.mirrored), true, glove);
                    c = Part(s == 0 ? "Cuff L" : "Cuff R", h.fore, h.cuffPos, h.cuffRot, h.radius, Cuff(), true, glove, band);
                }
                owned.Add(f); owned.Add(c);
            }
        }

        Material band;
        /// <summary>The wrap's colour for a fighter colour (the CI checks it).</summary>
        public static Color StrapColour(Color c) => Color.Lerp(c, Color.white, .08f);
        /// <summary>Straps in another colour (a created fighter's match the shorts).</summary>
        public void Strap(Color c)
        {
            if (band == null) return;
            if (band.HasProperty("_BaseColor")) band.SetColor("_BaseColor", StrapColour(c));
            if (band.HasProperty("_Color")) band.SetColor("_Color", StrapColour(c));
        }

        public void Destroy()
        {
            foreach (var o in owned) OctagonUtil.Kill(o);
            owned.Clear();
            for (int s = 0; s < 2; s++) if (hands[s].hand != null) hands[s].hand.localScale = hands[s].restScale;
            Attached = false;
        }

        GameObject Part(string name, Transform bone, Vector3 pos, Quaternion rot, float size, Mesh mesh, bool shadows, params Material[] mats)
        {
            var go = new GameObject(name);
            go.layer = bone.gameObject.layer;
            var t = go.transform;
            t.SetParent(bone, false);
            t.localPosition = pos;
            t.localRotation = rot;
            Vector3 ls = bone.lossyScale;
            t.localScale = Vector3.one * size / Mathf.Max(1e-5f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            return go;
        }

        /// <summary>A copy of the fighter's own URP Lit material with its maps neutralised, so the glove uses a shader variant that
        /// is certainly in the build (the keywords are unchanged) while showing a plain, glossy leather.</summary>
        Material Leather(Color c, float smoothness, string name)
        {
            var m = new Material(sourceMaterial) { name = name };
            owned.Add(m);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0);
            if (m.HasProperty("_MetallicGlossMap"))
            {
                var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = name + " gloss" };
                t.SetPixel(0, 0, new Color(0, 0, 0, 1)); // metallic 0, smoothness from _Smoothness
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

        /// <summary>Build 009: the owner's glove leather (or its wrap, tinted): a copy of the fighter's own URP Lit material with the glove's
        /// maps in place of the fighter's. The fighter's material draws a colour, a normal and a metallic-smoothness map too, so this is the
        /// same shader variant, certainly in the build.</summary>
        Material Textured(Color tint, string name)
        {
            var m = new Material(sourceMaterial) { name = name };
            owned.Add(m); // the maps are shared by every glove, not owned
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Modelled.Albedo);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Modelled.Albedo);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", Modelled.Normal);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
            if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", Modelled.MetalSmooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", LeatherGloss); // the map holds the model's own (from its roughness)
            if (m.HasProperty("_OcclusionMap")) m.SetTexture("_OcclusionMap", Texture2D.whiteTexture);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        /// <summary>Build 009: how much of the owner's model's own sheen the leather keeps.</summary>
        public const float LeatherGloss = .95f;

        // ------------------------------------------------------------------ meshes
        // Glove space, in units of the wrist radius: +Z from the wrist joint toward the knuckles, +Y the back of the hand,
        // +X the thumb side (mirrored for the other hand).

        /// <summary>Build 009: the owner's glove (Tools/fit_owner_glove.py), read once and shared by every fighter. The file: "OCGL", version 2,
        /// a count of meshes ("fist" on the hand bone, "cuff" on the forearm), then for each its name, its vertices, normals, uvs and
        /// tangents in glove space, and its triangles per part ("leather", "skin" or "strap"), all little-endian. Its maps sit beside it.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // the meshes are null-checked and read again if they are gone
        static class Modelled
        {
            const string Folder = "Octagon/Gloves/";
            static bool failed;
            static Mesh fist, fistMirrored, cuff, cuffMirrored;
            public static string[] FistParts = new string[0], CuffParts = new string[0];
            public static Texture2D Albedo, Normal, MetalSmooth;

            public static bool Load()
            {
                if (fist != null && fistMirrored != null && cuff != null && cuffMirrored != null && Albedo != null && Normal != null && MetalSmooth != null) return true;
                if (failed) return false;
                failed = true; // until it is read
                Albedo = Resources.Load<Texture2D>(Folder + "mma_glove_albedo");
                Normal = Resources.Load<Texture2D>(Folder + "mma_glove_normal");
                MetalSmooth = Resources.Load<Texture2D>(Folder + "mma_glove_metal_smooth");
                var asset = Resources.Load<TextAsset>(Folder + "mma_glove");
                if (asset == null || Albedo == null || Normal == null || MetalSmooth == null) return false;
                try
                {
                    using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(asset.bytes)))
                    {
                        var magic = r.ReadBytes(4);
                        if (magic.Length != 4 || magic[0] != 'O' || magic[1] != 'C' || magic[2] != 'G' || magic[3] != 'L' || r.ReadInt32() != 2) return false;
                        int meshes = r.ReadInt32();
                        for (int m = 0; m < meshes; m++)
                        {
                            string name = Text(r);
                            int n = r.ReadInt32();
                            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n]; var tg = new Vector4[n];
                            for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                            for (int i = 0; i < n; i++) nm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                            for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                            for (int i = 0; i < n; i++) tg[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                            int subCount = r.ReadInt32();
                            var names = new string[subCount]; var tris = new int[subCount][];
                            for (int k = 0; k < subCount; k++)
                            {
                                names[k] = Text(r);
                                int c = r.ReadInt32();
                                tris[k] = new int[c];
                                for (int i = 0; i < c; i++) tris[k][i] = r.ReadInt32();
                            }
                            if (name == "fist")
                            {
                                FistParts = names;
                                fist = Make("Glove fist (MMA)", v, nm, uv, tg, tris, false);
                                fistMirrored = Make("Glove fist (MMA, mirrored)", v, nm, uv, tg, tris, true);
                            }
                            else if (name == "cuff")
                            {
                                CuffParts = names;
                                cuff = Make("Glove cuff (MMA)", v, nm, uv, tg, tris, false);
                                cuffMirrored = Make("Glove cuff (MMA, mirrored)", v, nm, uv, tg, tris, true);
                            }
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Octagon] the owner's glove could not be read, using the built one: " + e.Message);
                    fist = fistMirrored = cuff = cuffMirrored = null;
                }
                finally { Resources.UnloadAsset(asset); }
                failed = fist == null || cuff == null;
                return !failed;
            }

            public static Mesh Fist(bool mirrored) => mirrored ? fistMirrored : fist;
            public static Mesh Cuff(bool mirrored) => mirrored ? cuffMirrored : cuff;

            static string Text(System.IO.BinaryReader r) => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));

            /// <summary>The other hand's glove is the mirror image: X turned over, and with it the winding of every triangle and the side
            /// of every tangent frame (w).</summary>
            static Mesh Make(string name, Vector3[] v, Vector3[] n, Vector2[] uv, Vector4[] t, int[][] tris, bool mirrored)
            {
                var mesh = new Mesh { name = name };
                if (mirrored)
                {
                    v = v.Select(p => new Vector3(-p.x, p.y, p.z)).ToArray();
                    n = n.Select(p => new Vector3(-p.x, p.y, p.z)).ToArray();
                    t = t.Select(p => new Vector4(-p.x, p.y, p.z, -p.w)).ToArray();
                }
                if (v.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetTangents(t);
                mesh.subMeshCount = tris.Length;
                for (int k = 0; k < tris.Length; k++)
                {
                    var tri = tris[k];
                    if (mirrored) { tri = (int[])tri.Clone(); for (int i = 0; i < tri.Length; i += 3) { int x = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = x; } }
                    mesh.SetTriangles(tri, k, false);
                }
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        static Mesh Fist(bool mirrored)
        {
            if (mirrored) { if (fistMirrored == null) fistMirrored = BuildFist(true); return fistMirrored; }
            if (fist == null) fist = BuildFist(false);
            return fist;
        }

        static Mesh Cuff()
        {
            if (cuff == null) cuff = BuildCuff();
            return cuff;
        }

        static Mesh BuildFist(bool mirrored)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            // padded knuckle block: a rounded box narrowing toward the wrist, poles on the sides so the knuckles stay smooth
            Vector3 c = new Vector3(0, -.06f, 1.30f), r = new Vector3(1.26f, 1.04f, 1.45f);
            const float e = .55f;
            const int around = 28, along = 18;
            int start = v.Count;
            for (int j = 0; j <= along; j++)
            {
                float th = Mathf.PI * j / along, cx = Mathf.Cos(th), sx = Mathf.Sin(th);
                for (int i = 0; i <= around; i++)
                {
                    float ph = 2 * Mathf.PI * i / around;
                    float x = r.x * Sp(cx, e), y = r.y * Sp(sx, e) * Sp(Mathf.Cos(ph), e), z = r.z * Sp(sx, e) * Sp(Mathf.Sin(ph), e);
                    float back = Mathf.Clamp01(-z / r.z), k = 1 - .22f * back * back;  // narrower at the wrist
                    float knuckle = Mathf.Clamp01(z / r.z) * Mathf.Clamp01(y / r.y);    // the knuckle pad stands a little proud
                    v.Add(c + new Vector3(x * k * (1 + .05f * knuckle), y * k * (1 + .06f * knuckle), z * (1 + .03f * knuckle)));
                }
            }
            Grid(t, start, along, around);
            Orient(v, t, start, t.Count, p => p - c);
            // thumb, folded along the underside across the front of the fingers
            Vector3 a = new Vector3(.98f, -.46f, .70f), b = new Vector3(.34f, -.80f, 1.98f);
            int ts = t.Count;
            Capsule(v, t, a, b, .40f, 16, 5);
            Orient(v, t, ts, t.Count, p => p - ClosestOnSegment(p, a, b));
            if (mirrored)
            {
                for (int i = 0; i < v.Count; i++) v[i] = new Vector3(-v[i].x, v[i].y, v[i].z);
                for (int i = 0; i < t.Count; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            }
            return Finish(mirrored ? "Glove fist (mirrored)" : "Glove fist", v, new[] { t });
        }

        static Mesh BuildCuff()
        {
            var v = new List<Vector3>();
            var cuffTris = new List<int>();
            var bandTris = new List<int>();
            // wrist cuff: a short padded tube with rolled rims, (z, radius) from the elbow end to the knuckle end
            Vector2[] profile =
            {
                new Vector2(-1.84f, .97f), new Vector2(-1.93f, 1.03f), new Vector2(-1.94f, 1.10f), new Vector2(-1.88f, 1.15f),
                new Vector2(-1.70f, 1.16f), new Vector2(-1.00f, 1.13f), new Vector2(-.40f, 1.10f), new Vector2(-.05f, 1.08f),
                new Vector2(.08f, 1.04f), new Vector2(.14f, .97f), new Vector2(.14f, .90f),
            };
            Lathe(v, cuffTris, profile, 28);
            // strap: a raised band round the middle of the cuff, in the fighter's colour
            Vector2[] strap =
            {
                new Vector2(-1.50f, 1.10f), new Vector2(-1.47f, 1.185f), new Vector2(-1.40f, 1.20f),
                new Vector2(-.66f, 1.18f), new Vector2(-.60f, 1.165f), new Vector2(-.57f, 1.09f),
            };
            Lathe(v, bandTris, strap, 28);
            return Finish("Glove cuff", v, new[] { cuffTris, bandTris });
        }

        static float Sp(float c, float e) => Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e);

        static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        }

        /// <summary>Triangles for a (rows+1) x (cols+1) vertex grid starting at <paramref name="start"/>.</summary>
        static void Grid(List<int> t, int start, int rows, int cols)
        {
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int a = start + j * (cols + 1) + i, b = a + 1, c = a + cols + 1, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
        }

        /// <summary>Turns every triangle in [from, to) to face along <paramref name="outward"/> (Unity's winding: the
        /// normal Cross(b - a, c - a) faces the viewer).</summary>
        static void Orient(List<Vector3> v, List<int> t, int from, int to, System.Func<Vector3, Vector3> outward)
        {
            for (int i = from; i < to; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, outward((a + b + c) / 3f)) < 0) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            }
        }

        static void Capsule(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float radius, int around, int capRings)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(axis, u);
            var rings = new List<(Vector3 c, float r)>();
            for (int k = 0; k <= capRings; k++) // back cap, pole first
            {
                float ang = Mathf.PI * .5f * (1 - (float)k / capRings);
                rings.Add((a - axis * radius * Mathf.Sin(ang), radius * Mathf.Cos(ang)));
            }
            for (int k = 0; k <= capRings; k++) // front cap, ending on the pole
            {
                float ang = Mathf.PI * .5f * k / capRings;
                rings.Add((b + axis * radius * Mathf.Sin(ang), radius * Mathf.Cos(ang)));
            }
            int start = v.Count;
            foreach (var (c, r) in rings)
                for (int i = 0; i <= around; i++)
                {
                    float ph = 2 * Mathf.PI * i / around;
                    v.Add(c + (u * Mathf.Cos(ph) + w * Mathf.Sin(ph)) * r);
                }
            Grid(t, start, rings.Count - 1, around);
        }

        /// <summary>A surface of revolution about +Z from (z, radius) pairs; faces outward (away from the axis).</summary>
        static void Lathe(List<Vector3> v, List<int> t, Vector2[] profile, int around)
        {
            int start = v.Count, ts = t.Count;
            foreach (var p in profile)
                for (int i = 0; i <= around; i++)
                {
                    float ph = 2 * Mathf.PI * i / around;
                    v.Add(new Vector3(Mathf.Cos(ph) * p.y, Mathf.Sin(ph) * p.y, p.x));
                }
            Grid(t, start, profile.Length - 1, around);
            Orient(v, t, ts, t.Count, p => new Vector3(p.x, p.y, 0));
        }

        /// <summary>Builds the mesh with smooth normals averaged across seams and poles (vertices at the same position).</summary>
        static Mesh Finish(string name, List<Vector3> v, List<int>[] subs)
        {
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000), Mathf.RoundToInt(p.y * 2000), Mathf.RoundToInt(p.z * 2000));
            var normals = new Vector3[v.Count];
            foreach (var t in subs)
            {
                var part = new Dictionary<Vector3Int, Vector3>(); // weld within a part only, so the strap keeps its own edges
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    foreach (var p in new[] { a, b, c })
                    {
                        var k = Key(p);
                        part[k] = part.TryGetValue(k, out var s) ? s + n : n;
                    }
                }
                for (int i = 0; i < t.Count; i++)
                {
                    var k = Key(v[t[i]]);
                    normals[t[i]] = part[k].normalized;
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
