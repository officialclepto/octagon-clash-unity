using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: an official in the cage, the referee or the ringside doctor: never a fighter, never selectable. A create-a-fighter body
    /// (the heavy one for the referee, the lean one for the doctor) dressed by <see cref="OfficialOutfit"/> (black shirt with REFEREE on the
    /// back, or navy with DOCTOR; dark trousers and shoes), the officials' nitrile gloves with real fingers on the Build 010 hand rig
    /// (<see cref="FighterGloves.AttachBare"/>), and the owner's clips on a two-slot mixer that cross-fades between them. On top of the
    /// clip: an arm can reach for a point (two-bone IK, a hand's open or relaxed pose, its palm turned toward something), and the head
    /// turns toward what the official watches. The director decides where they stand and what they do
    /// (OctagonFightDirector.Officials.cs).
    /// </summary>
    public sealed class Official
    {
        public enum Role { Referee, Doctor }
        public readonly Role role;
        public readonly GameObject instance;
        readonly Animator animator;
        readonly FighterGloves gloves;
        readonly FighterHandPose hands;
        readonly List<Object> owned = new List<Object>();
        readonly Renderer[] renderers;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] slot = new AnimationClipPlayable[2];
        readonly AnimationClip[] slotClip = new AnimationClip[2];
        int front;
        float fade = 1f, fadeTime = .25f;
        readonly Transform head, neck, chest;
        readonly Transform[] upper = new Transform[2], lower = new Transform[2], hand = new Transform[2];
        public readonly OfficialOutfit.Report Outfit;
        public bool Valid => graph.IsValid();
        public bool Shown { get; private set; } = true;
        /// <summary>Metres per second for a clip's ground pace of 1.</summary>
        public float PaceScale => animator != null ? animator.humanScale * instance.transform.lossyScale.y : 1f;
        public bool Gloved => gloves != null && gloves.Attached;
        public Transform Bone(HumanBodyBones b) => animator != null ? animator.GetBoneTransform(b) : null;

        // what the arms and the head do this frame (cleared after each Pose)
        readonly bool[] reach = new bool[2];
        readonly Vector3[] reachAt = new Vector3[2], reachPole = new Vector3[2], palmTo = new Vector3[2], fingersTo = new Vector3[2];
        readonly float[] reachW = new float[2], reachShown = new float[2];
        Vector3 lookAt; float lookW, lookShown;

        public static string BodyOf(Role r) => r == Role.Referee ? "cf_heavy" : "cf_lean";
        public static float HeightOf(Role r) => r == Role.Referee ? 1.82f : 1.77f;

        /// <summary>The official, ready in the bind pose, or null without the body or the clips.</summary>
        public static Official Make(Role role, Transform parent)
        {
            var lib = OctagonAnimLibrary.Load();
            var ch = lib != null ? lib.Character(BodyOf(role)) : null;
            if (ch == null || ch.prefab == null) return null;
            var o = new Official(role, ch, parent);
            if (!o.Valid) { o.Destroy(); return null; }
            return o;
        }

        Official(Role role, OctagonAnimLibrary.CharacterInfo ch, Transform parent)
        {
            this.role = role;
            instance = Object.Instantiate(ch.prefab, parent);
            instance.name = role == Role.Referee ? "Referee" : "Ringside doctor";
            instance.transform.localScale = Vector3.one * (HeightOf(role) / Mathf.Max(.5f, ch.height));
            animator = instance.GetComponentInChildren<Animator>();
            if (animator == null) return;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            SkinnedMeshRenderer body = null;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen = true;
                if (body == null || r.sharedMesh != null && body.sharedMesh != null && r.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = r;
            }
            head = Bone(HumanBodyBones.Head); neck = Bone(HumanBodyBones.Neck); chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            for (int s = 0; s < 2; s++)
            {
                upper[s] = Bone(s == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                lower[s] = Bone(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                hand[s] = Bone(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            }
            // in the bind (T) pose, before any clip: the gloves measure the hands, the clothes the body
            if (body != null)
            {
                var legL = Bone(HumanBodyBones.LeftUpperLeg); var legR = Bone(HumanBodyBones.RightUpperLeg);
                Vector3 fwd = legL != null && legR != null ? Vector3.Cross(legR.position - legL.position, Vector3.up).normalized : instance.transform.forward;
                gloves = new FighterGloves(animator, BodyOf(role), fwd, body.sharedMaterial);
                if (gloves.AttachBare(OfficialOutfit.Nitrile, .62f))
                {
                    hands = new FighterHandPose(gloves, "official");
                    hands.Set(0, HandPose.Relaxed); hands.Set(1, HandPose.Relaxed); hands.Snap();
                }
                var skin = body.sharedMaterial; // (the body's own, before the clothes take the other slots)
                Outfit = OfficialOutfit.Dress(body, animator, role == Role.Doctor, owned);
                if (role == Role.Doctor && head != null) Hair(fwd, skin);
            }
            renderers = instance.GetComponentsInChildren<Renderer>(true);
            graph = PlayableGraph.Create(role == Role.Referee ? "Octagon referee" : "Octagon doctor");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            var output = AnimationPlayableOutput.Create(graph, "Official", animator);
            output.SetSourcePlayable(mixer);
        }

        /// <summary>The doctor's short silver hair (the referee stays bald).</summary>
        void Hair(Vector3 fwd, Material mat)
        {
            var scalp = FighterHair.For(BodyOf(role));
            if (scalp == null) return;
            var plan = FighterHair.Work(scalp, 2, FighterLook.HairColors[Mathf.Min(7, FighterLook.HairColors.Length - 1)]); // CREW CUT, SILVER
            var hips = Bone(HumanBodyBones.Hips);
            if (plan == null || hips == null || mat == null) return;
            FighterHair.Attach(plan, head, head.position, head.rotation, head.lossyScale, hips.position, fwd, Vector3.up, mat, owned);
        }

        public void Place(Vector3 pos, float yawDegrees) => instance.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yawDegrees, 0));

        /// <summary>Plays a clip at a time; a new clip cross-fades in over <paramref name="fadeSeconds"/>.</summary>
        public void Play(AnimationClip clip, double time, float fadeSeconds = .25f)
        {
            if (!graph.IsValid() || clip == null) return;
            if (slotClip[front] != clip)
            {
                int next = 1 - front;
                if (slotClip[next] != clip)
                {
                    if (slot[next].IsValid()) { graph.Disconnect(mixer, next); slot[next].Destroy(); }
                    slot[next] = AnimationClipPlayable.Create(graph, clip);
                    slot[next].SetApplyFootIK(true);
                    graph.Connect(slot[next], 0, mixer, next);
                    slotClip[next] = clip;
                }
                bool first = slotClip[front] == null;
                front = next;
                fade = first ? 1f : 0f; fadeTime = Mathf.Max(.01f, fadeSeconds);
            }
            slot[front].SetTime(time);
        }

        /// <summary>This frame, an arm reaches for a point (the elbow bends toward the pole) with the palm turned toward palmToward
        /// (zero: as the clip has it).</summary>
        /// <param name="fingers">Where the fingers point (default: on along the forearm).</param>
        public void Reach(int side, Vector3 at, Vector3 pole, float weight, Vector3 palmToward = default, Vector3 fingers = default)
        {
            reach[side] = true; reachAt[side] = at; reachPole[side] = pole; reachW[side] = Mathf.Clamp01(weight); palmTo[side] = palmToward; fingersTo[side] = fingers;
        }

        public void Look(Vector3 at, float weight) { lookAt = at; lookW = Mathf.Clamp01(weight); }

        public void Hands(HandPose left, HandPose right, float rate = 10f)
        {
            if (hands == null) return;
            hands.Set(0, left, rate); hands.Set(1, right, rate);
        }

        /// <summary>Evaluates the clips, then the reaches, the head and the fingers. dt moves the blends.</summary>
        public void Pose(float dt)
        {
            if (!graph.IsValid()) return;
            fade = Mathf.Min(1f, fade + dt / fadeTime);
            float back = slot[1 - front].IsValid() ? 1f - fade : 0f;
            mixer.SetInputWeight(front, slot[1 - front].IsValid() ? fade : 1f);
            if (slot[1 - front].IsValid()) mixer.SetInputWeight(1 - front, back);
            graph.Evaluate(0);
            for (int s = 0; s < 2; s++)
            {
                // the reach comes and goes smoothly (a quarter of a second)
                reachShown[s] = Mathf.MoveTowards(reachShown[s], reach[s] ? reachW[s] : 0f, dt * 4f);
                if (reachShown[s] > 1e-3f && upper[s] != null && lower[s] != null && hand[s] != null)
                {
                    AnimatedFighterRig.TwoBonePole(upper[s], lower[s], hand[s], reachAt[s], reachPole[s], reachShown[s]);
                    if (palmTo[s].sqrMagnitude > 1e-4f && gloves != null && gloves.Frame(s, out Vector3 wrist, out Quaternion rot, out _, out _))
                    {
                        // the knuckles along the forearm (or where asked), the palm (-Y of the glove) toward the mark
                        Vector3 along = fingersTo[s].sqrMagnitude > 1e-4f ? fingersTo[s].normalized : (hand[s].position - lower[s].position).normalized;
                        Vector3 palm = Vector3.ProjectOnPlane(palmTo[s], along);
                        if (palm.sqrMagnitude > 1e-4f)
                        {
                            var want = Quaternion.LookRotation(along, -palm.normalized);
                            hand[s].rotation = Quaternion.Slerp(Quaternion.identity, want * Quaternion.Inverse(rot), reachShown[s]) * hand[s].rotation;
                        }
                    }
                }
                reach[s] = false;
            }
            lookShown = Mathf.MoveTowards(lookShown, lookW, dt * 3f);
            if (lookShown > 1e-3f && head != null)
            {
                Vector3 face = instance.transform.forward, to = CombatGeometry.Flat(lookAt - head.position);
                if (to.sqrMagnitude > 1e-4f)
                {
                    float turn = Mathf.Clamp(Vector3.SignedAngle(face, to, Vector3.up), -60f, 60f) * lookShown;
                    float tilt = Mathf.Clamp(-Mathf.Atan2(lookAt.y - head.position.y, to.magnitude) * Mathf.Rad2Deg, -25f, 30f) * lookShown;
                    var side = instance.transform.right;
                    if (neck != null) neck.rotation = Quaternion.AngleAxis(turn * .35f, Vector3.up) * Quaternion.AngleAxis(tilt * .3f, side) * neck.rotation;
                    head.rotation = Quaternion.AngleAxis(turn * .65f, Vector3.up) * Quaternion.AngleAxis(tilt * .7f, Quaternion.AngleAxis(turn, Vector3.up) * side) * head.rotation;
                }
            }
            lookW = 0;
            hands?.Apply(dt);
        }

        public void Show(bool on)
        {
            if (on == Shown) return;
            Shown = on;
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }

        /// <summary>Does the official stand in the way of a line of sight (a capsule round the body against the segment)?</summary>
        public bool Blocks(Vector3 eye, Vector3 target)
        {
            Vector3 p = instance.transform.position;
            float top = HeightOf(role) - .12f;
            for (float h = .35f; h <= top; h += .3f)
            {
                Vector3 c = p + Vector3.up * h;
                Vector3 d = target - eye;
                float t = Mathf.Clamp01(Vector3.Dot(c - eye, d) / Mathf.Max(1e-5f, d.sqrMagnitude));
                if (t > .02f && t < .97f && (eye + d * t - c).sqrMagnitude < .26f * .26f) return true;
            }
            return false;
        }

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            gloves?.Destroy();
            foreach (var o in owned) OctagonUtil.Kill(o);
            owned.Clear();
            if (instance != null) OctagonUtil.Kill(instance);
        }

        /// <summary>Tests: what the official is wearing and holding.</summary>
        public string DebugState =>
            $"{instance.name}: outfit skin {Outfit?.skin} shirt {Outfit?.shirt} trousers {Outfit?.trousers} shoes {Outfit?.shoes} lettering {Outfit?.print} cut edges {Outfit?.splits}{(string.IsNullOrEmpty(Outfit?.note) ? "" : " (" + Outfit.note + ")")}, " +
            $"nitrile gloves {(Gloved ? "on" : "off")}, clip {(slotClip[front] != null ? slotClip[front].name : "none")}, shown {Shown}";
    }
}
