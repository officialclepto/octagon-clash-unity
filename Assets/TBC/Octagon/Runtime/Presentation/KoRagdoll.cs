using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 016: the knockout fall with weight. At the blow that ends it the body is handed to physics: eleven bodies on the humanoid
    /// bones (hips, chest, head, the upper and lower arms and legs) joined with limits, pushed along the blow. For a moment the joints
    /// hold the pose they had (the stiff instant of a clean knockout), then the muscle goes out of them and the body folds and falls
    /// onto the canvas, against the fence if it is there. After a few seconds it is still and stays as it lies.
    /// Every frame of the fall is kept (the bones' local rotations, by time since the knockout), so the knockout replay, the highlights
    /// and the SHARE clip show the same fall. Physics runs only here and only by hand (<see cref="Physics.Simulate"/>), so nothing
    /// else in the game is affected. Presentation only: the fight simulation never sees it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // the static canvas and fence colliders, made once
    public sealed class KoRagdoll
    {
        /// <summary>Tests: no physics knockouts (the Build 015 clip instead).</summary>
        public static bool DebugOff;
        public const float StiffFor = .22f, LimpBy = .55f, SettleAfter = 3.2f;
        const float Step = 1f / 120f;

        sealed class Part
        {
            public Transform bone;
            public Rigidbody body;
            public ConfigurableJoint joint;
            public Collider collider;
            public float spring;
        }

        readonly List<Part> parts = new List<Part>();
        readonly List<Component> added = new List<Component>();
        readonly Transform root;
        float time;
        bool settled;
        public bool Settled => settled;
        /// <summary>The hips have reached the canvas (the thud, the dust and the shake go with it).</summary>
        public bool Landed { get; private set; }
        bool fellFast;
        public float Time => time;

        // ------------------------------------------------------------ the static world: the canvas and the fence
        static GameObject world;
        static void EnsureWorld()
        {
            if (world != null) return;
            world = new GameObject("KO physics (canvas and fence)") { hideFlags = HideFlags.DontSave };
            var floor = world.AddComponent<BoxCollider>();
            floor.center = new Vector3(0, -.25f, 0); floor.size = new Vector3(14f, .5f, 14f); // its top is the canvas (y = 0)
            float apothem = Arena.FenceApothem, side = 2f * apothem * Mathf.Tan(Mathf.PI / 8f) + .4f;
            for (int i = 0; i < 8; i++)
            {
                float ang = (i + .5f) * Mathf.PI / 4f; // as ArenaBuilder's octagon
                var n = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang));
                var go = new GameObject("Fence " + i) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(world.transform, false);
                go.transform.position = n * (apothem + .12f) + Vector3.up * 1.5f;
                go.transform.rotation = Quaternion.LookRotation(n, Vector3.up);
                var b = go.AddComponent<BoxCollider>();
                b.size = new Vector3(side, 3f, .24f);
            }
        }

        // ------------------------------------------------------------ the body
        static readonly (HumanBodyBones bone, HumanBodyBones parent, HumanBodyBones child, float mass, float radius)[] Layout =
        {
            (HumanBodyBones.Hips, HumanBodyBones.LastBone, HumanBodyBones.Spine, 12f, .13f),
            (HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.Neck, 16f, .15f),
            (HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.LastBone, 5f, .105f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.Chest, HumanBodyBones.LeftLowerArm, 3f, .055f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 2.2f, .05f),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, HumanBodyBones.RightLowerArm, 3f, .055f),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 2.2f, .05f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, 9f, .085f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 5f, .06f),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, HumanBodyBones.RightLowerLeg, 9f, .085f),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 5f, .06f),
        };

        /// <summary>Hands the body to physics. <paramref name="push"/> is the direction of the blow (flat, away from the puncher),
        /// <paramref name="head"/> whether it landed on the head; <paramref name="carry"/> the body's own speed. Null when a bone is missing.</summary>
        public static KoRagdoll Start(Animator animator, Transform root, Vector3 push, bool head, Vector3 carry, float power)
        {
            if (DebugOff || animator == null || !animator.isHuman) return null;
            var doll = new KoRagdoll(root);
            if (!doll.Build(animator, push, head, carry, power)) { doll.Dispose(); return null; }
            return doll;
        }

        KoRagdoll(Transform root) { this.root = root; anchor = root != null ? root.position : Vector3.zero; }

        /// <summary>Where the fight has the fighter now (the fight slides a knocked-out fighter on after the blow). The hips are held within
        /// <see cref="Tether"/> of it, so the body lies where the camera, the referee and the winner expect it.</summary>
        Vector3 anchor;
        public const float Tether = .3f;

        bool Build(Animator a, Vector3 push, bool head, Vector3 carry, float power)
        {
            EnsureWorld();
            if (Physics.simulationMode != SimulationMode.Script) Physics.simulationMode = SimulationMode.Script;
            var byBone = new Dictionary<HumanBodyBones, Part>();
            Vector3 fwd = root != null ? root.forward : Vector3.forward, right = root != null ? root.right : Vector3.right, up = Vector3.up;
            foreach (var l in Layout)
            {
                var t = a.GetBoneTransform(l.bone);
                if (t == null && l.bone == HumanBodyBones.Chest) t = a.GetBoneTransform(HumanBodyBones.Spine);
                if (t == null) return false;
                var p = new Part { bone = t };
                float scale = Mathf.Max(1e-4f, t.lossyScale.x);
                // the collider, in the bone's own space
                var childT = l.child != HumanBodyBones.LastBone ? a.GetBoneTransform(l.child) : null;
                if (l.bone == HumanBodyBones.Chest && childT == null) childT = a.GetBoneTransform(HumanBodyBones.Head);
                if (l.bone == HumanBodyBones.Head || l.bone == HumanBodyBones.Hips || childT == null)
                {
                    var sc = t.gameObject.AddComponent<SphereCollider>();
                    sc.radius = l.radius / scale;
                    sc.center = l.bone == HumanBodyBones.Head ? t.InverseTransformPoint(t.position + up * .07f) : Vector3.zero;
                    p.collider = sc;
                }
                else
                {
                    Vector3 end = childT.position;
                    if (l.child == HumanBodyBones.LeftFoot || l.child == HumanBodyBones.RightFoot) end += (end - t.position).normalized * .06f; // the foot too
                    Vector3 local = t.InverseTransformPoint(end);
                    var cc = t.gameObject.AddComponent<CapsuleCollider>();
                    int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                    cc.direction = axis;
                    cc.center = local * .5f;
                    float r = (l.bone == HumanBodyBones.Chest ? l.radius : l.radius) / scale;
                    cc.radius = r;
                    cc.height = local.magnitude + r * (l.bone == HumanBodyBones.Chest ? 1.2f : 1.6f);
                    p.collider = cc;
                }
                added.Add(p.collider);
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = l.mass;
                rb.linearDamping = .05f; rb.angularDamping = .6f;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 12; rb.solverVelocityIterations = 4;
                rb.maxAngularVelocity = 30f;
                p.body = rb; added.Add(rb);
                if (l.parent != HumanBodyBones.LastBone && byBone.TryGetValue(l.parent, out var parent))
                {
                    var j = t.gameObject.AddComponent<ConfigurableJoint>();
                    j.connectedBody = parent.body;
                    j.autoConfigureConnectedAnchor = true;
                    j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                    j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
                    // the twist axis (x) and the swing axes, from the body's frame at the blow
                    Vector3 twist, swing;
                    float lo, hi, s1, s2;
                    switch (l.bone)
                    {
                        case HumanBodyBones.LeftLowerLeg: case HumanBodyBones.RightLowerLeg: twist = right; swing = fwd; lo = -95f; hi = 8f; s1 = 4f; s2 = 4f; break;   // the knee bends one way
                        case HumanBodyBones.LeftLowerArm: case HumanBodyBones.RightLowerArm: twist = up; swing = fwd; lo = -110f; hi = 8f; s1 = 6f; s2 = 6f; break;   // the elbow
                        case HumanBodyBones.LeftUpperLeg: case HumanBodyBones.RightUpperLeg: twist = right; swing = fwd; lo = -35f; hi = 85f; s1 = 30f; s2 = 12f; break;
                        case HumanBodyBones.LeftUpperArm: case HumanBodyBones.RightUpperArm: twist = fwd; swing = up; lo = -70f; hi = 70f; s1 = 60f; s2 = 30f; break;
                        case HumanBodyBones.Head: twist = right; swing = fwd; lo = -40f; hi = 30f; s1 = 25f; s2 = 30f; break;
                        default: twist = right; swing = fwd; lo = -25f; hi = 30f; s1 = 15f; s2 = 15f; break;                                                         // the waist
                    }
                    j.axis = t.InverseTransformDirection(twist).normalized;
                    j.secondaryAxis = t.InverseTransformDirection(swing).normalized;
                    j.lowAngularXLimit = new SoftJointLimit { limit = lo };
                    j.highAngularXLimit = new SoftJointLimit { limit = hi };
                    j.angularYLimit = new SoftJointLimit { limit = s1 };
                    j.angularZLimit = new SoftJointLimit { limit = s2 };
                    j.rotationDriveMode = RotationDriveMode.Slerp;
                    j.targetRotation = Quaternion.identity; // the pose at the blow
                    p.spring = l.mass * 260f;
                    j.slerpDrive = new JointDrive { positionSpring = p.spring, positionDamper = l.mass * 6f, maximumForce = float.MaxValue };
                    j.projectionMode = JointProjectionMode.PositionAndRotation;
                    j.projectionDistance = .02f; j.projectionAngle = 5f;
                    j.enableCollision = false;
                    p.joint = j; added.Add(j);
                }
                byBone[l.bone] = p;
                parts.Add(p);
            }
            // one body does not knock itself apart (the guard overlaps the chest)
            for (int i = 0; i < parts.Count; i++)
                for (int k = i + 1; k < parts.Count; k++)
                    Physics.IgnoreCollision(parts[i].collider, parts[k].collider, true);
            // the blow: the head (or the body) is driven along it, the legs give
            push = new Vector3(push.x, 0, push.z).normalized;
            float hit = Mathf.Lerp(2.6f, 4.2f, Mathf.Clamp01(power));
            foreach (var p in parts) p.body.linearVelocity = carry;
            if (head)
            {
                byBone[HumanBodyBones.Head].body.linearVelocity += push * hit + up * .4f;
                byBone[HumanBodyBones.Chest].body.linearVelocity += push * hit * .45f;
            }
            else
            {
                byBone[HumanBodyBones.Chest].body.linearVelocity += push * hit * .55f;
                byBone[HumanBodyBones.Hips].body.linearVelocity += push * hit * .25f;
            }
            byBone[HumanBodyBones.Hips].body.linearVelocity += Vector3.down * .6f;
            return true;
        }

        /// <summary>One frame of the fall. The muscle goes out of the joints after <see cref="StiffFor"/>; after <see cref="SettleAfter"/>
        /// (or once still) the body stops.</summary>
        public void Tick(float dt, Vector3 at)
        {
            anchor = at;
            if (settled || parts.Count == 0 || dt <= 0f) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / Step), 1, 10);
            float h = Mathf.Min(dt, Step * 10f) / steps;
            for (int i = 0; i < steps; i++)
            {
                time += h;
                float tone = time < StiffFor ? 1f : Mathf.Lerp(1f, .015f, Mathf.SmoothStep(0f, 1f, (time - StiffFor) / (LimpBy - StiffFor)));
                foreach (var p in parts)
                    if (p.joint != null)
                    {
                        var d = p.joint.slerpDrive; d.positionSpring = p.spring * tone; p.joint.slerpDrive = d;
                    }
                Physics.Simulate(h);
                HoldNear();
                // Build 018: the hips under 24 cm, or the fall stopped near the mat: a body that comes to rest on an arm or against the fence
                // lay higher, and the thud came half a second late or not at all (the landing (knockout) test since Build 016)
                var hipsBody = parts[0].body;
                if (hipsBody.linearVelocity.y < -1f) fellFast = true;
                if (!Landed && (hipsBody.position.y < .24f || fellFast && hipsBody.position.y < .55f && hipsBody.linearVelocity.y > -.25f)) Landed = true;
            }
            float fastest = 0f;
            foreach (var p in parts) fastest = Mathf.Max(fastest, p.body.linearVelocity.magnitude);
            if (time > SettleAfter || time > 1.6f && fastest < .05f) Settle();
        }

        /// <summary>A soft tether: past <see cref="Tether"/> the whole body loses the speed that takes it further and drifts back.</summary>
        void HoldNear()
        {
            if (parts.Count == 0 || parts[0].body == null) return;
            Vector3 off = parts[0].body.position - anchor; off.y = 0f;
            float m = off.magnitude, over = m - Tether;
            if (over <= 0f) return;
            var dir = off / m;
            foreach (var p in parts)
            {
                float outward = Vector3.Dot(p.body.linearVelocity, dir), want = -Mathf.Min(over * 4f, 1.2f); // drawn back, never faster than 1.2 m/s
                if (outward > want) p.body.linearVelocity += dir * (want - outward);
            }
        }

        /// <summary>Still: the bodies stop being simulated and the body keeps the pose it fell into.</summary>
        void Settle()
        {
            settled = true;
            foreach (var p in parts) { p.body.linearVelocity = Vector3.zero; p.body.angularVelocity = Vector3.zero; p.body.isKinematic = true; }
        }

        /// <summary>Takes the physics off the bones (the next animated frame poses them again).</summary>
        public void Dispose()
        {
            // The joints go first and at once: a Rigidbody that a joint still holds cannot be removed (the robot's Build 016 run: ten
            // "Can't remove Rigidbody because ConfigurableJoint depends on it", and the bodies stayed on the bones for the next knockout).
            for (int i = added.Count - 1; i >= 0; i--) if (added[i] is Joint) Object.DestroyImmediate(added[i]);
            for (int i = added.Count - 1; i >= 0; i--) if (added[i] is Rigidbody) Object.DestroyImmediate(added[i]);
            for (int i = added.Count - 1; i >= 0; i--) if (added[i] != null) Object.DestroyImmediate(added[i]);
            added.Clear(); parts.Clear();
        }

        /// <summary>Lowest point of the body above the canvas (tests).</summary>
        public float Lowest()
        {
            float y = float.MaxValue;
            foreach (var p in parts) y = Mathf.Min(y, p.collider.bounds.min.y);
            return y;
        }
        public Vector3 HeadPosition => parts.Count > 2 ? parts[2].bone.position : Vector3.zero;
        public float FastestNow { get { float f = 0; foreach (var p in parts) f = Mathf.Max(f, p.body.linearVelocity.magnitude); return f; } }
    }

    /// <summary>Build 016: the knockout fall, kept frame by frame for the replays (every humanoid bone but the fingers, local
    /// rotations, and the hips' local position).</summary>
    public sealed class KoRecording
    {
        readonly List<Transform> bones = new List<Transform>();
        readonly List<float> times = new List<float>();
        readonly List<Quaternion[]> rots = new List<Quaternion[]>();
        readonly List<Vector3> hipsAt = new List<Vector3>();
        Transform hips;
        public int Frames => times.Count;
        public float Length => times.Count > 0 ? times[times.Count - 1] : 0f;

        public KoRecording(Animator a)
        {
            for (int b = 0; b < (int)HumanBodyBones.LastBone; b++)
            {
                if (b >= (int)HumanBodyBones.LeftThumbProximal && b <= (int)HumanBodyBones.RightLittleDistal) continue;
                var t = a.GetBoneTransform((HumanBodyBones)b);
                if (t != null) bones.Add(t);
            }
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
        }

        public void Keep(float t)
        {
            if (times.Count > 0 && t <= times[times.Count - 1] + 1e-4f) return;
            if (times.Count >= 900) return; // 15 s at 60 frames a second is far more than any replay shows
            var r = new Quaternion[bones.Count];
            for (int i = 0; i < r.Length; i++) r[i] = bones[i].localRotation;
            times.Add(t); rots.Add(r); hipsAt.Add(hips != null ? hips.localPosition : Vector3.zero);
        }

        /// <summary>Poses the body as it was <paramref name="t"/> seconds after the knockout (the last frame after the end).</summary>
        public void Pose(float t)
        {
            if (times.Count == 0) return;
            int k = times.BinarySearch(t);
            if (k < 0) k = ~k;
            int a = Mathf.Clamp(k - 1, 0, times.Count - 1), b = Mathf.Clamp(k, 0, times.Count - 1);
            float u = b == a ? 0f : Mathf.Clamp01((t - times[a]) / Mathf.Max(1e-4f, times[b] - times[a]));
            if (t <= times[0]) { a = b = 0; u = 0; }
            var ra = rots[a]; var rb = rots[b];
            for (int i = 0; i < bones.Count; i++) bones[i].localRotation = Quaternion.Slerp(ra[i], rb[i], u);
            if (hips != null) hips.localPosition = Vector3.Lerp(hipsAt[a], hipsAt[b], u);
        }
    }
}
