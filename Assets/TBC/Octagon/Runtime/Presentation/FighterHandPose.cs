using System;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 010: the hand poses (FighterHandPose). In this order in the hands file (Tools/hands/hand_rig.py).</summary>
    public enum HandPose { Open, Relaxed, GuardFist, StrikeFist, Parry, ClinchGrip, GrappleGrip, SubmissionGrip, KnockoutRelaxed }

    /// <summary>
    /// Build 010: one fighter's hand calibration, kept in Resources/Octagon/HandProfiles/&lt;key&gt;.json and edited with the Hand Pose
    /// tool (Octagon Clash/Hand Pose Tool). Offsets are added, in degrees, to the joint angles of every pose, in the order of
    /// <see cref="SkinnedHands.Joints"/> (index.mcp, index.pip, index.dip, index.spread, ... thumb.ip). Scale sizes the hand and glove
    /// together (1 = the wrist-measured size); fistCurl adds to the knuckle and middle joints in the two fists only.
    /// </summary>
    [Serializable]
    public sealed class HandProfile
    {
        public string fighter = "";
        public float scale = 1f;
        public float fistCurl;
        public float[] offsets = new float[SkinnedHands.JointCount];

        public const string Folder = "Octagon/HandProfiles/";

        /// <summary>The fighter's profile, or a neutral one (every offset 0) when the fighter has none.</summary>
        public static HandProfile For(string key)
        {
            var p = new HandProfile { fighter = key ?? "" };
            if (string.IsNullOrEmpty(key)) return p;
            var asset = Resources.Load<TextAsset>(Folder + key);
            if (asset == null) return p;
            try { JsonUtility.FromJsonOverwrite(asset.text, p); }
            catch (Exception e) { Debug.LogWarning("[Octagon] hand profile " + key + " could not be read: " + e.Message); }
            if (p.offsets == null || p.offsets.Length != SkinnedHands.JointCount) Array.Resize(ref p.offsets, SkinnedHands.JointCount);
            if (!(p.scale > .5f && p.scale < 2f)) p.scale = 1f;
            return p;
        }
    }

    /// <summary>
    /// Build 010: the anatomical hands in the owner's glove (Tools/hands: glove_leather.py, hand_rig.py), read once and shared.
    ///
    /// No fighter model has finger bones (each has the 28 Mixamo bones; under each hand there is only an end marker, and every hand
    /// vertex is weighted to the one hand bone), so no clip or script could bend a finger, and Builds 006-009 hid the hands and drew a
    /// rigid fist. This hand brings its own skeleton: a root and three bones for each finger and the thumb, children of the glove on
    /// the hand bone, which only <see cref="FighterHandPose"/> moves; the Animator never sees them. The owner's glove is skinned to the
    /// same bones: its finger loops ride the first finger bones, the knuckle pad bends over the knuckles, the sleeve turns with the thumb.
    ///
    /// The file ("OCGL", version 3): the "hand" mesh (leather, skin and nail parts) with its bones, weights, joint names, and nine
    /// poses, each with its joint angles, its bone rotations and a corrective shape (the pose made by dual-quaternion skinning, which
    /// keeps a bent joint's volume, minus what Unity's linear skinning gives); and the "cuff" mesh, rigid on the forearm. Its maps sit
    /// beside it (mma_hands_albedo, _normal, _metal_smooth). Glove space as Build 009's: units of the wrist radius, +Z from the wrist
    /// toward the knuckles, +Y the back of the hand, the thumb on +X; the other hand is its mirror image.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // the meshes are null-checked and read again if they are gone
    public static class SkinnedHands
    {
        public const string Folder = "Octagon/Gloves/", File = "mma_hands";
        public const int PoseCount = 9, JointCount = 21, BoneCount = 16;

        public sealed class BoneDef
        {
            public string name;
            public int parent;
            public Vector3 local, rest;        // rest position in the parent's frame and in the glove's (rest rotations are identity)
            public Vector3 flex, dorsal, along; // rotation axes
        }

        public static BoneDef[] Bones = new BoneDef[0];
        public static string[] Joints = new string[0], PoseNames = new string[0], HandParts = new string[0], CuffParts = new string[0];
        /// <summary>Per pose, its joint angles (degrees) and every bone's local rotation as written.</summary>
        public static float[][] Angles = new float[0][];
        public static Quaternion[][] Rotations = new Quaternion[0][];
        public static Texture2D Albedo, Normal, MetalSmooth;
        static Mesh hand, handMirrored, cuff, cuffMirrored;
        static bool failed;

        /// <summary>Build 014: one hand file's meshes (the rig, its bones and poses, is the gloved file's and shared).</summary>
        public sealed class HandSet
        {
            public Mesh hand, handMirrored, cuff, cuffMirrored;
            public string[] handParts = new string[0], cuffParts = new string[0];
            public Mesh Hand(bool mirrored) => mirrored ? handMirrored : hand;
            public Mesh Cuff(bool mirrored) => mirrored ? cuffMirrored : cuff;
            public bool Ready => hand != null && handMirrored != null && cuff != null && cuffMirrored != null;
        }

        /// <summary>Build 014: the officials' hands (Tools/hands/bare_hand.py): the same fingers, bones and poses on a whole hand, with no MMA
        /// glove, and a thin cuff on the forearm. The referee and the doctor wear them in black nitrile.</summary>
        public const string BareFile = "bare_hands";
        static HandSet bare;
        static bool bareFailed;

        /// <summary>Build 014: the officials' hands, read once (null when the file or the gloved rig is missing).</summary>
        public static HandSet Bare()
        {
            if (bare != null && bare.Ready) return bare;
            if (bareFailed || !Load()) return null;
            bareFailed = true; // until it is read
            var asset = Resources.Load<TextAsset>(Folder + BareFile);
            if (asset == null) return null;
            try
            {
                var set = new HandSet();
                Read(asset.bytes, set, false);
                if (set.Ready) bare = set;
            }
            catch (Exception e) { Debug.LogWarning("[Octagon] the officials' hands could not be read: " + e.Message); }
            finally { Resources.UnloadAsset(asset); }
            bareFailed = bare == null;
            return bare;
        }

        public static Mesh Hand(bool mirrored) => mirrored ? handMirrored : hand;
        public static Mesh Cuff(bool mirrored) => mirrored ? cuffMirrored : cuff;
        public static Vector3 Mirror(Vector3 p, bool m) => m ? new Vector3(-p.x, p.y, p.z) : p;
        /// <summary>A rotation axis seen in the mirror (an axial vector): x kept, y and z turned over.</summary>
        public static Vector3 MirrorAxis(Vector3 a, bool m) => m ? new Vector3(a.x, -a.y, -a.z) : a;
        public static Quaternion MirrorRotation(Quaternion q, bool m) => m ? new Quaternion(q.x, -q.y, -q.z, q.w) : q;

        public static bool Load()
        {
            if (hand != null && handMirrored != null && cuff != null && cuffMirrored != null && Albedo != null && Normal != null && MetalSmooth != null) return true;
            if (failed) return false;
            failed = true; // until it is read
            Albedo = Resources.Load<Texture2D>(Folder + File + "_albedo");
            Normal = Resources.Load<Texture2D>(Folder + File + "_normal");
            MetalSmooth = Resources.Load<Texture2D>(Folder + File + "_metal_smooth");
            var asset = Resources.Load<TextAsset>(Folder + File);
            if (asset == null || Albedo == null || Normal == null || MetalSmooth == null) return false;
            try
            {
                var set = new HandSet();
                Read(asset.bytes, set, true);
                hand = set.hand; handMirrored = set.handMirrored; cuff = set.cuff; cuffMirrored = set.cuffMirrored;
                HandParts = set.handParts; CuffParts = set.cuffParts;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Octagon] the fighter hands could not be read: " + e.Message);
                hand = handMirrored = cuff = cuffMirrored = null;
            }
            finally { Resources.UnloadAsset(asset); }
            failed = hand == null || cuff == null;
            return !failed;
        }

        static string Text(System.IO.BinaryReader r) => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 V3(System.IO.BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        /// <param name="rig">The gloved file: its bones, joints and poses become the rig. Otherwise (Build 014's bare hands) they must be the
        /// same as the rig's, bone for bone.</param>
        static void Read(byte[] bytes, HandSet into, bool rig)
        {
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(bytes)))
            {
                var magic = r.ReadBytes(4);
                if (magic.Length != 4 || magic[0] != 'O' || magic[1] != 'C' || magic[2] != 'G' || magic[3] != 'L' || r.ReadInt32() != 3)
                    throw new Exception("not an OCGL 3 file");
                int meshes = r.ReadInt32();
                for (int m = 0; m < meshes; m++)
                {
                    string name = Text(r);
                    int n = r.ReadInt32();
                    var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n]; var tg = new Vector4[n];
                    for (int i = 0; i < n; i++) v[i] = V3(r);
                    for (int i = 0; i < n; i++) nm[i] = V3(r);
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
                    int boneCount = r.ReadInt32();
                    if (boneCount == 0)
                    {
                        if (name == "cuff")
                        {
                            into.cuffParts = names;
                            into.cuff = Make("Glove cuff (hands)", v, nm, uv, tg, tris, false, null);
                            into.cuffMirrored = Make("Glove cuff (hands, mirrored)", v, nm, uv, tg, tris, true, null);
                        }
                        continue;
                    }
                    var bones = new BoneDef[boneCount];
                    for (int b = 0; b < boneCount; b++)
                    {
                        var d = new BoneDef { name = Text(r), parent = r.ReadInt32() };
                        d.local = V3(r); d.flex = V3(r); d.dorsal = V3(r); d.along = V3(r);
                        d.rest = d.parent >= 0 ? bones[d.parent].rest + d.local : d.local;
                        bones[b] = d;
                    }
                    var bw = new BoneWeight[n];
                    var idx = new int[n * 4];
                    for (int i = 0; i < idx.Length; i++) idx[i] = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        bw[i] = new BoneWeight
                        {
                            boneIndex0 = idx[i * 4], boneIndex1 = idx[i * 4 + 1], boneIndex2 = idx[i * 4 + 2], boneIndex3 = idx[i * 4 + 3],
                            weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle(),
                        };
                    }
                    int jc = r.ReadInt32();
                    var joints = new string[jc];
                    for (int j = 0; j < jc; j++) joints[j] = Text(r);
                    int pc = r.ReadInt32();
                    var poseNames = new string[pc]; var angles = new float[pc][]; var rots = new Quaternion[pc][];
                    var shapes = new (int[] idx, Vector3[] dp, Vector3[] dn, Vector3[] dt)[pc];
                    for (int p = 0; p < pc; p++)
                    {
                        poseNames[p] = Text(r);
                        angles[p] = new float[jc];
                        for (int j = 0; j < jc; j++) angles[p][j] = r.ReadSingle();
                        rots[p] = new Quaternion[boneCount];
                        for (int b = 0; b < boneCount; b++) rots[p][b] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        int moved = r.ReadInt32();
                        var mi = new int[moved]; var dp = new Vector3[moved]; var dn = new Vector3[moved]; var dt = new Vector3[moved];
                        for (int i = 0; i < moved; i++) mi[i] = r.ReadInt32();
                        for (int i = 0; i < moved; i++) dp[i] = V3(r);
                        for (int i = 0; i < moved; i++) dn[i] = V3(r);
                        for (int i = 0; i < moved; i++) dt[i] = V3(r);
                        shapes[p] = (mi, dp, dn, dt);
                    }
                    if (name != "hand") continue;
                    if (boneCount != BoneCount || jc != JointCount || pc != PoseCount) throw new Exception("unexpected hand layout");
                    if (rig) { Bones = bones; Joints = joints; PoseNames = poseNames; Angles = angles; Rotations = rots; }
                    else
                        for (int b = 0; b < boneCount; b++)
                            if (Bones.Length != boneCount || bones[b].name != Bones[b].name || (bones[b].rest - Bones[b].rest).sqrMagnitude > 1e-6f)
                                throw new Exception("its bones are not the gloved hand's (" + bones[b].name + ")");
                    into.handParts = names;
                    var skin = (bw, bones, shapes, poseNames);
                    into.hand = Make(rig ? "Fighter hand" : "Official's hand", v, nm, uv, tg, tris, false, skin);
                    into.handMirrored = Make(rig ? "Fighter hand (mirrored)" : "Official's hand (mirrored)", v, nm, uv, tg, tris, true, skin);
                }
            }
        }

        /// <summary>The other hand is the mirror image: X turned over, and with it the winding of every triangle, the side of every
        /// tangent frame (w), the bones' rest positions and the corrective shapes.</summary>
        static Mesh Make(string name, Vector3[] v, Vector3[] n, Vector2[] uv, Vector4[] t, int[][] tris, bool mirrored,
            (BoneWeight[] bw, BoneDef[] bones, (int[] idx, Vector3[] dp, Vector3[] dn, Vector3[] dt)[] shapes, string[] poses)? skin)
        {
            var mesh = new Mesh { name = name };
            int count = v.Length;
            var vv = new Vector3[count]; var nn = new Vector3[count]; var tt = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                vv[i] = Mirror(v[i], mirrored);
                nn[i] = Mirror(n[i], mirrored);
                tt[i] = mirrored ? new Vector4(-t[i].x, t[i].y, t[i].z, -t[i].w) : t[i];
            }
            if (count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vv);
            mesh.SetNormals(nn);
            mesh.SetUVs(0, uv);
            mesh.SetTangents(tt);
            mesh.subMeshCount = tris.Length;
            for (int k = 0; k < tris.Length; k++)
            {
                var tri = tris[k];
                if (mirrored) { tri = (int[])tri.Clone(); for (int i = 0; i < tri.Length; i += 3) { int x = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = x; } }
                mesh.SetTriangles(tri, k, false);
            }
            if (skin.HasValue)
            {
                var (bw, bones, shapes, poses) = skin.Value;
                mesh.boneWeights = bw;
                var bind = new Matrix4x4[bones.Length];
                for (int b = 0; b < bones.Length; b++) bind[b] = Matrix4x4.Translate(-Mirror(bones[b].rest, mirrored));
                mesh.bindposes = bind;
                var dp = new Vector3[count]; var dn = new Vector3[count]; var dt = new Vector3[count];
                for (int p = 0; p < shapes.Length; p++)
                {
                    Array.Clear(dp, 0, count); Array.Clear(dn, 0, count); Array.Clear(dt, 0, count);
                    var s = shapes[p];
                    for (int i = 0; i < s.idx.Length; i++)
                    {
                        int k = s.idx[i];
                        dp[k] = Mirror(s.dp[i], mirrored); dn[k] = Mirror(s.dn[i], mirrored); dt[k] = Mirror(s.dt[i], mirrored);
                    }
                    mesh.AddBlendShapeFrame("pose:" + poses[p], 100f, dp, dn, dt);
                }
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false); // kept readable: a little memory for skinning on the CPU where a device can't on the GPU, and the CI's checks
            return mesh;
        }

        /// <summary>Every bone's local rotation for joint angles (degrees, in <see cref="Joints"/> order) on one side: the fingers
        /// spread about the back-of-the-hand axis and bend about their own; the thumb's base turns across the palm, in front of it and
        /// about the sleeve. Matches the rotations written by hand_rig.py (the Editor tests check it).</summary>
        public static void JointRotations(float[] a, Vector3[] flex, Vector3[] dorsal, Vector3[] along, Quaternion[] into)
        {
            into[0] = Quaternion.identity;
            for (int f = 0; f < 4; f++)
            {
                int b = 1 + 3 * f, j = 4 * f;
                into[b] = Quaternion.AngleAxis(a[j + 3], dorsal[b]) * Quaternion.AngleAxis(a[j], flex[b]);
                into[b + 1] = Quaternion.AngleAxis(a[j + 1], flex[b + 1]);
                into[b + 2] = Quaternion.AngleAxis(a[j + 2], flex[b + 2]);
            }
            into[13] = Quaternion.AngleAxis(a[16], flex[13]) * Quaternion.AngleAxis(-a[17], dorsal[13]) * Quaternion.AngleAxis(-a[18], along[13]);
            into[14] = Quaternion.AngleAxis(a[19], flex[14]);
            into[15] = Quaternion.AngleAxis(a[20], flex[15]);
        }
    }

    /// <summary>
    /// Build 010: the FighterHandPose system. Each hand blends between the nine poses toward the one the fight calls for (a fist in
    /// guard, clenched as a punch lands, a grip in the clinch and on the mat, open to tap or to push off the canvas, limp when out),
    /// sets its finger bones from the blended joint angles plus the fighter's profile, and the corrective shapes from the blend. It
    /// runs after everything else in <see cref="AnimatedFighterRig.Render"/> and only touches the hand's own bones, so it never fights
    /// the Animator. No allocations per frame.
    /// </summary>
    public sealed class FighterHandPose
    {
        public const int Count = SkinnedHands.PoseCount;
        readonly FighterGloves.HandRig[] rigs = new FighterGloves.HandRig[2];
        readonly float[][] w = { new float[Count], new float[Count] };
        readonly float[][] shown = { new float[Count], new float[Count] };
        readonly HandPose[] target = { HandPose.Relaxed, HandPose.Relaxed };
        readonly float[] rate = { 10f, 10f };
        readonly float[] flashTime = new float[2];
        readonly HandPose[] flashPose = new HandPose[2];
        readonly float[] angles = new float[SkinnedHands.JointCount];
        readonly Quaternion[] rot = new Quaternion[SkinnedHands.BoneCount];
        public HandProfile Profile;
        /// <summary>Build 015: how much of each pose a model with finger bones hands over to its own fingers (the clip's), in
        /// <see cref="HandPose"/> order. The fight's fists and grips stay the glove's own (a punch lands with the fist the glove was made for,
        /// a grip holds what it holds); an open hand, a relaxed one and a limp one move as the clip moves them.</summary>
        public static readonly float[] Follow = { .6f, 1f, 0f, 0f, .3f, 0f, 0f, 0f, .85f };
        readonly FighterGloves gloves;
        readonly float[] clip = new float[SkinnedHands.JointCount];
        readonly float[] shape = new float[Count];
        float curlOpen, curlRelaxed, curlFist;
        /// <summary>Build 015: the gloves follow the model's own fingers (a model with finger bones).</summary>
        public bool FollowsFingers => gloves != null && gloves.HasFingers;
        /// <summary>Build 015: the share of the clip's fingers in each hand's last pose (0 = the fight's pose alone), for tests.</summary>
        public readonly float[] FollowShare = new float[2];
        /// <summary>Build 015: each hand's last joint angles from the model's fingers (degrees, before the blend), for tests.</summary>
        public float[] ClipAngles(int side) { if (gloves == null || !gloves.ReadFingers(side, clip)) return null; return (float[])clip.Clone(); }
        /// <summary>Live offsets on top of the profile's (the Hand Pose tool's sliders).</summary>
        public readonly float[] EditOffsets = new float[SkinnedHands.JointCount];
        /// <summary>One pose for both hands whatever the fight does (the Hand Pose tool, the CI's pictures); null = the fight's.</summary>
        public HandPose? Override;

        public FighterHandPose(FighterGloves gloves, string key)
        {
            this.gloves = gloves;
            curlOpen = Curl(SkinnedHands.Angles[(int)HandPose.Open]);
            curlRelaxed = Curl(SkinnedHands.Angles[(int)HandPose.Relaxed]);
            curlFist = Curl(SkinnedHands.Angles[(int)HandPose.GuardFist]);
            Profile = HandProfile.For(key);
            for (int s = 0; s < 2; s++)
            {
                rigs[s] = gloves.Rig(s);
                w[s][(int)HandPose.Relaxed] = 1;
                for (int p = 0; p < Count; p++) shown[s][p] = -1;
            }
            gloves.Scale(Profile.scale);
            Apply(0);
        }

        public HandPose Target(int side) => flashTime[side] > 0 ? flashPose[side] : target[side];
        public float Weight(int side, HandPose p) => w[side][(int)p];
        public FighterGloves.HandRig Rig(int side) => rigs[side];

        /// <summary>Heads for a pose: rate is how fast (per second) the blend closes on it.</summary>
        public void Set(int side, HandPose pose, float closeRate = 12f) { target[side] = pose; rate[side] = closeRate; }

        /// <summary>A pose held for a moment over whatever the fight calls for (a parry's open hand).</summary>
        public void Flash(int side, HandPose pose, float seconds) { flashPose[side] = pose; flashTime[side] = seconds; }

        /// <summary>Straight to the targets, no blend (a cut, the editor, the CI's pictures).</summary>
        public void Snap()
        {
            for (int s = 0; s < 2; s++)
                for (int p = 0; p < Count; p++) w[s][p] = p == (int)Target(s) ? 1 : 0;
            Apply(0);
        }

        /// <summary>The poses the fight calls for, then the bones. walk: a walker's fists raised to the crowd (0..1 each) and the gloves
        /// touched together (tap), else null.</summary>
        public void Drive(FighterState s, float dt, bool walking, float fistL, float fistR, float tap)
        {
            if (Override.HasValue) { Set(0, Override.Value, 14f); Set(1, Override.Value, 14f); }
            else Choose(s, walking, fistL, fistR, tap);
            Apply(dt);
        }

        void Choose(FighterState s, bool walking, float fistL, float fistR, float tap)
        {
            HandPose l = HandPose.GuardFist, r = HandPose.GuardFist;
            float k = 11f;
            int lead = s.LeadSide < 0 ? 0 : 1, rear = 1 - lead;
            switch (s.mode)
            {
                case FighterMode.KO:
                case FighterMode.Knockdown:
                    l = r = HandPose.KnockoutRelaxed; k = 7f; break;
                case FighterMode.GetUp:
                    l = r = HandPose.Open; break;            // pushing off the canvas
                case FighterMode.Victory:
                    l = r = FollowsFingers ? HandPose.Relaxed : HandPose.StrikeFist; break; // fists up (Build 015: the clip's own hands)
                case FighterMode.Submission:
                    if (s.HoldAttacker) l = r = HandPose.SubmissionGrip;
                    else
                    {
                        l = r = HandPose.GrappleGrip;         // fighting the grip
                        if (s.holdTap >= 0) { if (s.holdSide >= 0) l = HandPose.Open; else r = HandPose.Open; } // the free hand taps
                    }
                    break;
                case FighterMode.Clinch:
                case FighterMode.ClinchEntry:
                    l = r = s.role == GrappleRole.Controlled ? HandPose.GrappleGrip : HandPose.ClinchGrip; break;
                case FighterMode.Shoot:
                case FighterMode.Takedown:
                case FighterMode.Stuffed:
                    l = r = HandPose.GrappleGrip; break;
                case FighterMode.Sprawl:
                    l = r = HandPose.Open; break;            // hands down on the shooter's back
                case FighterMode.Ground:
                    l = r = s.role == GrappleRole.Bottom ? HandPose.GuardFist : HandPose.GrappleGrip; break;
                case FighterMode.OnBack:
                    l = r = HandPose.GuardFist; break;       // Build 012: on the back, hands up by the face
                case FighterMode.Attack:
                {
                    var m = s.move;
                    k = 18f;                                   // a punch clenches fast
                    if (m == null) break;
                    if (m.Context == MoveContext.Ground)
                    {
                        l = r = HandPose.GrappleGrip;          // the other hand posts and holds
                        if (s.strikeHand < 0) l = HandPose.StrikeFist; else r = HandPose.StrikeFist;
                    }
                    else if (m.Context == MoveContext.Clinch)
                    {
                        l = r = HandPose.ClinchGrip;           // the head held for the knee
                        if (!m.IsKick)
                        {
                            var p = m.Path == StrikePath.Elbow ? HandPose.GuardFist : HandPose.StrikeFist;
                            if ((m.Limb == Limb.LeadHand ? lead : rear) == 0) l = p; else r = p;
                        }
                    }
                    else if (!m.IsKick)
                    {
                        if ((m.Limb == Limb.LeadHand ? lead : rear) == 0) l = HandPose.StrikeFist; else r = HandPose.StrikeFist;
                    }
                    break;
                }
                case FighterMode.Hitstun:
                    if (s.daze >= 60) { l = r = HandPose.Relaxed; k = 8f; }
                    break;
                default: // Neutral, Slip, Check, Blockstun: the guard
                    if (s.daze >= 75) { l = r = HandPose.Relaxed; k = 6f; }
                    break;
            }
            if (walking)
            {
                l = fistL > .3f ? HandPose.StrikeFist : tap > .3f ? HandPose.GuardFist : HandPose.Relaxed;
                r = fistR > .3f ? HandPose.StrikeFist : tap > .3f ? HandPose.GuardFist : HandPose.Relaxed;
                k = 8f;
            }
            Set(0, l, k);
            Set(1, r, k);
        }

        /// <summary>Build 015: how far a hand's four fingers curl: the mean of their knuckle and middle joints (degrees).</summary>
        static float Curl(float[] a)
        {
            if (a == null || a.Length < 16) return 0;
            float c = 0;
            for (int f = 0; f < 4; f++) c += a[4 * f] + a[4 * f + 1];
            return c / 8f;
        }

        /// <summary>Moves each hand's blend toward its pose and sets its bones and corrective shapes.</summary>
        public void Apply(float dt)
        {
            for (int s = 0; s < 2; s++)
            {
                var rig = rigs[s];
                if (rig == null || rig.renderer == null) continue;
                if (flashTime[s] > 0) flashTime[s] -= dt;
                int tgt = (int)Target(s);
                var ws = w[s];
                if (dt > 0)
                {
                    float k = 1 - Mathf.Exp(-rate[s] * dt);
                    float sum = 0;
                    for (int p = 0; p < Count; p++) { ws[p] += ((p == tgt ? 1f : 0f) - ws[p]) * k; sum += ws[p]; }
                    if (sum > 1e-4f) for (int p = 0; p < Count; p++) ws[p] /= sum;
                }
                float fist = ws[(int)HandPose.GuardFist] + ws[(int)HandPose.StrikeFist];
                // Build 015: on a model with finger bones the pose hands over to the clip's fingers as far as it allows (Follow)
                float follow = 0;
                if (!Override.HasValue && gloves != null && gloves.ReadFingers(s, clip))
                    for (int p = 0; p < Count; p++) follow += ws[p] * Follow[p];
                FollowShare[s] = follow;
                for (int j = 0; j < angles.Length; j++)
                {
                    float a = 0;
                    for (int p = 0; p < Count; p++) if (ws[p] > 1e-4f) a += ws[p] * SkinnedHands.Angles[p][j];
                    if (follow > 1e-4f) a += (clip[j] - a) * follow;
                    angles[j] = a + Profile.offsets[j] + EditOffsets[j];
                }
                if (Profile.fistCurl != 0)
                    for (int f = 0; f < 4; f++) { angles[4 * f] += Profile.fistCurl * fist; angles[4 * f + 1] += Profile.fistCurl * fist; }
                SkinnedHands.JointRotations(angles, rig.flex, rig.dorsal, rig.along, rot);
                for (int b = 1; b < rot.Length; b++) rig.bones[b].localRotation = rot[b];
                var sh = shown[s];
                // the corrective shapes go with the bend the hand shows: the clip's share by how far its fingers curl (open, relaxed, fist)
                for (int p = 0; p < Count; p++) shape[p] = ws[p] * (1f - follow);
                if (follow > 1e-4f)
                {
                    float c = Curl(clip);
                    if (c <= curlRelaxed)
                    {
                        float k = Mathf.Clamp01((c - curlOpen) / Mathf.Max(1f, curlRelaxed - curlOpen));
                        shape[(int)HandPose.Open] += follow * (1f - k); shape[(int)HandPose.Relaxed] += follow * k;
                    }
                    else
                    {
                        float k = Mathf.Clamp01((c - curlRelaxed) / Mathf.Max(1f, curlFist - curlRelaxed));
                        shape[(int)HandPose.Relaxed] += follow * (1f - k); shape[(int)HandPose.GuardFist] += follow * k;
                    }
                }
                for (int p = 0; p < Count; p++)
                {
                    float v = shape[p] * 100f;
                    if (Mathf.Abs(v - sh[p]) > .25f) { rig.renderer.SetBlendShapeWeight(p, v); sh[p] = v; }
                }
            }
        }
    }
}
