using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TBC.Octagon
{
    /// <summary>
    /// Drives one of the owner's skinned fighters with the owner's Mixamo clips.
    ///
    /// The fight is a deterministic 60 Hz simulation, so animation never decides timing: every frame the sim state picks a clip
    /// and the clip *time* is computed from the move clock (windup → measured impact frame → recovery), then the graph is
    /// evaluated manually. Hitstop, slow motion and replays therefore stay in sync for free.
    ///
    /// On top of the clip pose:
    /// - the spine is aimed so the visual head sits on the sim's head hurtbox (slips, level changes, leans read correctly);
    /// - two-bone IK pulls the striking hand/foot onto the sim's strike path around impact, so a punch that lands visibly lands;
    /// - clinch and ground positions (no paired clips in the library yet) are posed by the procedural solver and cross-faded.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class AnimatedFighterRig
    {
        public bool Valid { get; private set; }
        public string Note { get; private set; } = "";

        readonly OctagonAnimLibrary lib;
        readonly GameObject instance;
        readonly Animator animator;
        readonly Transform root;
        PlayableGraph graph;
        AnimationMixerPlayable loco, act, top, over;
        AnimationLayerMixerPlayable layers;

        // locomotion: idle, forward, back, left, right  × (normal, mirrored)
        readonly OctagonAnimLibrary.ClipInfo[] locoInfo = new OctagonAnimLibrary.ClipInfo[5];
        readonly AnimationClipPlayable[] locoP = new AnimationClipPlayable[10];
        readonly float[] locoW = new float[5];
        float locoTime, mirrorBlend;
        // actions: every non-locomotion clip, normal + mirrored, each its own mixer input
        readonly Dictionary<(string, bool), int> actIndex = new Dictionary<(string, bool), int>();
        readonly List<AnimationClipPlayable> actP = new List<AnimationClipPlayable>();
        (string, bool) cur = (null, false), prev = (null, false);
        float curTime, prevTime, fade = 1, fadeDur = .1f, actionW;
        int lastMoveInstance = -1;
        // guard overlay (upper body)
        readonly int[] overIdx = { -1, -1, -1, -1, -1, -1 }; // high, high mirrored, body, body mirrored, stance guard, stance guard mirrored
        OctagonAnimLibrary.ClipInfo stanceGuard;
        float stanceT;
        readonly List<AnimationClipPlayable> overP = new List<AnimationClipPlayable>();
        // Build 004: hit reactions play on the head and arms only (the Mixamo recoils lift a leg); legs keep the stance
        AnimationMixerPlayable hitMix;
        readonly Dictionary<(string, bool), int> hitIdx = new Dictionary<(string, bool), int>();
        readonly Dictionary<(string, bool), AnimationClipPlayable> hitPl = new Dictionary<(string, bool), AnimationClipPlayable>();
        string hitName; bool hitMirror; float hitTime, hitWant, hitW;
        /// <summary>Weight of the upper-body hit layer (tests).</summary>
        public float HitLayerWeight => hitW;
        /// <summary>Procedural (clinch/ground) blend weight (tests).</summary>
        public float ProceduralWeight => procW;
        float guardW, guardBody;

        // bones
        readonly Transform hips, spine, chest, neck, head, uArmL, lArmL, handL, uArmR, lArmR, handR, uLegL, lLegL, footL, uLegR, lLegR, footR;
        readonly Transform[] blendBones;
        readonly Quaternion[] savedRot;
        Vector3 savedHipsPos;
        readonly Quaternion hipsRest, headRest, footRestL, footRestR;
        public Proportions Measured;
        /// <summary>Yaw of the model's bind pose relative to the root (0 = faces +Z). Diagnostics only.</summary>
        public float BindFacingDegrees { get; private set; }
        /// <summary>The model's current facing from its legs (for tests).</summary>
        public Vector3 BodyForward => Vector3.ProjectOnPlane(Vector3.Cross(uLegR.position - uLegL.position, Vector3.up), Vector3.up).normalized;
        float procW;
        string pinnedClip;
        bool wasPouncing;
        GrappleRole lastRole;
        int heldInstance;
        float pinW, kneltAt = -1f;
        bool pouncing;
        // Build 007: the takedown is one recording of two people. The one taken down stands 1.7 m away and their clip runs .6 s behind. In seconds
        // of the attacker's clip: the level change, the grip, both on the mat.
        const float ShotFrom = .35f, ShotGrip = 1.03f, ShotEnd = 2.30f, VictimLag = .60f;
        float shotT;
        Vector3 shotFrom;
        /// <summary>Build 007, seconds into the clips: flat on the back at the end of a knockdown; the part of "Getting Up" that gets up; the
        /// part of "Crouch To Stand" that stands up. (The clips go on standing about, and that used to be most of what was shown.)</summary>
        const float OnTheBack = 1.40f, RiseFrom = .42f, RiseTo = 1.80f, KneesFrom = .75f, KneesTo = 2.0f, FoldedUp = 2.35f;
        Vector3 lastPos;
        bool hasLast;

        // ---- Build 004: physical reactions (additive springs over the clips), breathing, fatigue, daze, sweat
        Vector3 reactOff, reactVel;   // world tilt: direction the head is thrown, magnitude in radians
        float twistOff, twistVel;     // head/torso yaw snap from hooks and round kicks (radians, + = turn right)
        float foldOff, foldVel;       // body-shot crunch (radians)
        float chinOff, chinVel;       // head thrown back by uppercuts (radians)
        Vector3 bendOff, bendVel;     // Build 007, a body kick: the shoulders fold down over it, the hips are knocked the other way (radians)
        Vector3 buckleOff, buckleVel; // Build 007, a low kick: the lead leg gives in the direction of the kick
        float breathPhase, wobbleT;
        readonly List<Material> skinMats = new List<Material>();
        readonly List<float> skinBase = new List<float>();
        /// <summary>Current size of the additive reaction (radians), for tests.</summary>
        public float ReactionAmount => reactOff.magnitude + Mathf.Abs(twistOff) + Mathf.Abs(foldOff) + Mathf.Abs(chinOff) + bendOff.magnitude + buckleOff.magnitude;
        public float Wetness { get; private set; }
        /// <summary>Build 019: every fighter has a taunt and a win pose of his own (it was the red corner's taunt, the blue corner's taunt and one
        /// win for everybody). Picked from the id, so it never changes between fights; a created fighter gets one the same way.</summary>
        public static readonly string[] Taunts = { "Taunt", "Taunt_2", "Cheering" }, Wins = { "Victory", "Victory__2" };
        static int Pick(string id, int salt, int n)
        {
            unchecked { int h = 17 + salt; foreach (char ch in id ?? "") h = h * 31 + ch; return (int)((uint)h % (uint)n); }
        }
        public static string TauntOf(string id) => Taunts[Pick(id, 3, Taunts.Length)];
        public static string WinOf(string id) => Wins[Pick(id, 11, Wins.Length)];
        /// <summary>A title belt is round his waist (set by the director).</summary>
        public bool BeltOn;

        /// <summary>Presentation override (walkout taunts, celebrations): plays this clip at OverrideTime instead of the sim's choice.</summary>
        public string OverrideClip;
        public float OverrideTime;

        // ---- Build 007: the walk (ramp walkouts, ring card girl)
        /// <summary>A full stride on the spot, from the owner's Clepto model (its Meshy "Walking" animation). The Mixamo clip
        /// called "Walking" is a weave with both feet planted: a fighter moved along under it glides in his stance. Build 015: the walk
        /// that came with the rebuilt Clepto (Tools/meshy_rig_to_fbx.py put it on the spot): the same pace, and it moves the fingers.</summary>
        public const string WalkClip = "Walk_Stride";
        /// <summary>What a walker does on top of the walk: gloves knocked together, fists raised to the crowd (0..1), and the
        /// head turned to the stands (degrees, + right).</summary>
        public struct WalkAct { public float tap, tapGap, fistL, fistR, glance; }
        public WalkAct Act;
        bool walkingNow, standingNow, idlingNow;
        /// <summary>Relaxed: arms down, weight shifting (create-a-fighter, career pictures).</summary>
        public const string StandClip = "Breathing_Idle";
        /// <summary>Build 015: the owner's idles (Tools/meshy_rig_to_fbx.py): looking about with a gesture or two on the menu stage, a
        /// casual one while the fighters get their breath back between rounds. Like StandClip the head does not turn to the other one,
        /// and the gloves follow the clip's fingers.</summary>
        public const string GestureIdle = "Idle_Gesture", CasualIdle = "Idle_Casual";
        /// <summary>Build 015: the owner's flying knee. It opens in the air (no run-up), so it plays where the leap has the fighter:
        /// FightSim moves them and lifts them, and the clip keeps none of its own travel or height (Tools/meshy_rig_to_fbx.py @still).</summary>
        public const string FlyingKneeClip = "Flying_Knee";
        /// <summary>Build 015: the owner's get-up: a backward roll off the back up to the feet.</summary>
        public const string KipUpClip = "Kip_Up";
        /// <summary>Where the roll starts in Kip_Up (it lies still before it), and the health a fighter needs to roll up.</summary>
        const float KipFrom = .30f, KipHp = 35f;
        /// <summary>Tests: true rolls up off the back every time, false never (null: the game's choice).</summary>
        public static bool? DebugKipUp;
        /// <summary>Tests: which take of a strike plays (-1: they rotate with each strike thrown).</summary>
        public static int DebugStrikeTake = -1;
        /// <summary>This model has the clip in its mixer (an override of a clip it lacks would fall through to the fight stance).</summary>
        public bool HasClip(string name) { var c = lib != null ? lib.Clip(name) : null; return c != null && actIndex.ContainsKey((c.name, false)); }
        /// <summary>Size of this body against the avatar's unit scale: the pace of a walk clip times this is metres per second.</summary>
        public float PaceScale => animator != null ? animator.humanScale * instance.transform.lossyScale.y : 1f;
        /// <summary>The next frame shows the override at full weight: a cut to a fighter who is already walking.</summary>
        public void SnapOverride() { cur = (null, false); prev = (null, false); fade = 1; actionW = 1; haveLast = false; inertAge = 9; sinkNow = float.NaN; }

        public AnimatedFighterRig(OctagonAnimLibrary library, OctagonAnimLibrary.CharacterInfo character, Transform parent, float height)
        {
            lib = library;
            root = parent;
            instance = Object.Instantiate(character.prefab, parent);
            instance.name = character.key + " (owner model)";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            float scale = height / Mathf.Max(.5f, character.height);
            instance.transform.localScale = Vector3.one * scale;
            bodyScale = height / 1.80f;
            animator = instance.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) { Note = "model has no humanoid avatar"; return; }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.updateWhenOffscreen = true;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
                foreach (var m in r.materials) // per-fighter instances so sweat builds independently
                    if (m != null && m.HasProperty("_Smoothness")) { skinMats.Add(m); skinBase.Add(m.GetFloat("_Smoothness")); }
            }

            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips); spine = B(HumanBodyBones.Spine);
            chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? spine;
            neck = B(HumanBodyBones.Neck); head = B(HumanBodyBones.Head);
            uArmL = B(HumanBodyBones.LeftUpperArm); lArmL = B(HumanBodyBones.LeftLowerArm); handL = B(HumanBodyBones.LeftHand);
            uArmR = B(HumanBodyBones.RightUpperArm); lArmR = B(HumanBodyBones.RightLowerArm); handR = B(HumanBodyBones.RightHand);
            uLegL = B(HumanBodyBones.LeftUpperLeg); lLegL = B(HumanBodyBones.LeftLowerLeg); footL = B(HumanBodyBones.LeftFoot);
            uLegR = B(HumanBodyBones.RightUpperLeg); lLegR = B(HumanBodyBones.RightLowerLeg); footR = B(HumanBodyBones.RightFoot);
            if (hips == null || spine == null || head == null || uArmL == null || lArmL == null || handL == null || uArmR == null || lArmR == null ||
                handR == null || uLegL == null || lLegL == null || footL == null || uLegR == null || lLegR == null || footR == null)
            { Note = "humanoid avatar is missing required bones"; return; }

            var list = new List<Transform> { hips, spine };
            if (chest != spine) list.Add(chest);
            if (neck != null) list.Add(neck);
            list.AddRange(new[] { head, uArmL, lArmL, handL, uArmR, lArmR, handR, uLegL, lLegL, footL, uLegR, lLegR, footR });
            blendBones = list.ToArray();
            savedRot = new Quaternion[blendBones.Length];

            // Rest rotations are stored as if the model faced the root's +Z. The converted Babylon models face the other way in
            // their bind pose, so measure the model's own facing (legs' right axis x up) and rotate it onto the root's forward.
            Vector3 bindRight = uLegR.position - uLegL.position;
            Vector3 bindFwd = Vector3.ProjectOnPlane(Vector3.Cross(bindRight, root.up), root.up);
            Quaternion facing = bindFwd.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(bindFwd.normalized, root.forward) : Quaternion.identity;
            BindFacingDegrees = Vector3.SignedAngle(root.forward, bindFwd, root.up);
            Quaternion inv = Quaternion.Inverse(root.rotation) * facing;
            hipsRest = inv * hips.rotation; headRest = inv * head.rotation;
            // Build 007: bind-pose frames for the created-fighter look (hair is fitted in this pose, then rides the head bone)
            charKey = character.key;
            bindHeadPos = head.position; bindHeadRot = head.rotation; bindHeadScale = head.lossyScale; bindHipsPos = hips.position;
            bindFwdW = bindFwd.sqrMagnitude > 1e-6f ? bindFwd.normalized : root.forward; bindUpW = root.up;
            footRestL = inv * footL.rotation; footRestR = inv * footR.rotation;
            InitStrikes(); // reads the hand frames from the bind (T) pose, before any clip is evaluated
            Material skin = null;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.sharedMaterial != null) { skin = r.sharedMaterial; break; }
            gloves = new FighterGloves(animator, character.key, bindFwd, skin); // measured in the bind pose too
            Measure();
            if (!BuildGraph()) return;
            MeasureStance();
            Valid = true;
            Note = "owner model + Mixamo clips (" + character.key + ")";
        }

        void Measure()
        {
            float handLen = Vector3.Distance(lArmL.position, handL.position) * .30f;
            Vector3 rp = root.position;
            Measured = new Proportions
            {
                upperArm = Vector3.Distance(uArmL.position, lArmL.position),
                foreArm = Vector3.Distance(lArmL.position, handL.position) + handLen,
                thigh = Vector3.Distance(uLegL.position, lLegL.position),
                shin = Vector3.Distance(lLegL.position, footL.position),
                shoulderHalf = Vector3.Distance(uArmL.position, uArmR.position) * .5f,
                hipHalf = Vector3.Distance(uLegL.position, uLegR.position) * .5f,
                pelvisHeight = hips.position.y - rp.y,
                spine = ((uArmL.position + uArmR.position) * .5f).y - hips.position.y,
                neck = Mathf.Max(.06f, head.position.y - ((uArmL.position + uArmR.position) * .5f).y),
                footLength = .24f,
                hipDrop = Mathf.Max(0f, hips.position.y - (uLegL.position.y + uLegR.position.y) * .5f),
                ankle = Mathf.Clamp((footL.position.y + footR.position.y) * .5f - rp.y, .02f, .16f)
            };
            soleL = SoleOf(footL, toesL); soleR = SoleOf(footR, toesR);
        }

        // ------------------------------------------------------------------ Build 007: feet on the mat
        /// <summary>Three points of a sole, taken in the bind pose: heel and ball ride the foot bone, the tip rides the toes.</summary>
        struct Sole { public Transform foot, toes; public Vector3 heel, ball, tip; }
        Sole soleL, soleR;
        /// <summary>How far the soles of this body are under the mat in the stance clip (the clips were made on another skeleton).</summary>
        public float StanceSink { get; private set; }
        /// <summary>Build 018: the upper chest and the collarbones as the Build 017 stance holds them. The code poses (clinch, mat) don't set those
        /// bones, so the living idle's shrug stayed under them (a man on his back in the guard lay 3.7 cm off the mat on his shoulder blades),
        /// standing, the living idle keeps its own (taking half of it out left a blocked head kick 5.4 cm off the arm).</summary>
        Transform[] shrugBones = System.Array.Empty<Transform>();
        Quaternion[] oldShrug = System.Array.Empty<Quaternion>(), oldShrugM = System.Array.Empty<Quaternion>();
        public const float ShrugKeep = 1f;
        /// <summary>Build 015: the same for the clips that play on their own with straight legs: the walk, the stand and the owner's idles. Lifted
        /// as far as the bent-legged stance, their legs couldn't reach back down, and the feet floated over the mat (the idles 2 to 5 cm on the
        /// rebuilt Clepto and TP, the new walk up to 4.9 cm on four bodies, on which it stands a little high by itself and comes down).</summary>
        readonly Dictionary<string, float> clipSink = new Dictionary<string, float>();
        float sinkNow = float.NaN; // the sink the hips are lifted by now: it follows the clip over its fade
        public float SinkOf(string clip) => clipSink.TryGetValue(clip, out var v) ? v : StanceSink;

        Sole SoleOf(Transform foot, Transform toes)
        {
            float floor = root.position.y;
            Vector3 under = foot.position, ball = toes != null ? toes.position : foot.position + root.forward * (.13f * Measured.pelvisHeight);
            under.y = ball.y = floor;
            Vector3 along = ball - under;
            if (toes == null) toes = foot;
            return new Sole { foot = foot, toes = toes, heel = foot.InverseTransformPoint(under - along * .35f), ball = foot.InverseTransformPoint(ball), tip = toes.InverseTransformPoint(ball + along * .4f) };
        }

        static float Lowest(in Sole s) =>
            Mathf.Min(Mathf.Min(s.foot.TransformPoint(s.heel).y, s.foot.TransformPoint(s.ball).y), s.toes.TransformPoint(s.tip).y);

        /// <summary>Reads the stance clip once, before the first frame, and puts the bind pose back.</summary>
        void MeasureStance()
        {
            var bones = instance.GetComponentsInChildren<Transform>();
            var at = new Vector3[bones.Length]; var turn = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { at[i] = bones[i].localPosition; turn[i] = bones[i].localRotation; }
            loco.SetInputWeight(0, 1); top.SetInputWeight(0, 1); top.SetInputWeight(1, 0);
            layers.SetInputWeight(1, 0); layers.SetInputWeight(2, 0);
            locoP[0].SetTime(0); graph.Evaluate(0);
            StanceSink = Mathf.Clamp(root.position.y - Mathf.Min(Lowest(soleL), Lowest(soleR)), 0f, .07f);
            MeasureFootStance(0); // Build 017: where the feet stand, for the footwork
            loco.SetInputWeight(0, 0); loco.SetInputWeight(5, 1); locoP[5].SetTime(0); graph.Evaluate(0);
            MeasureFootStance(1);
            loco.SetInputWeight(5, 0); loco.SetInputWeight(0, 1);
            // Build 015: each clip that plays on its own, through its length (the middle of the lowest sole's heights: a walk rolls heel to toe)
            top.SetInputWeight(0, 0); top.SetInputWeight(1, 1);
            foreach (var name in new[] { WalkClip, StandClip, GestureIdle, CasualIdle })
            {
                var info = lib.Clip(name);
                if (info == null || !actIndex.TryGetValue((info.name, false), out int k)) continue;
                for (int i = 0; i < act.GetInputCount(); i++) act.SetInputWeight(i, i == k ? 1f : 0f);
                var under = new List<float>();
                for (int i = 0; i < 16; i++) { actP[k].SetTime(info.length * i / 16f); graph.Evaluate(0); under.Add(root.position.y - Mathf.Min(Lowest(soleL), Lowest(soleR))); }
                under.Sort();
                clipSink[info.name] = Mathf.Clamp(under[under.Count / 2], -.05f, .07f);
            }
            // Build 018: the collarbones of the Build 017 stance, both ways round (see shrugBones)
            var old = locoInfo[0] != null && locoInfo[0].name == LiveIdle ? lib.Clip("Mma_Idle") : null;
            if (old != null && actIndex.TryGetValue((old.name, false), out int ko))
            {
                for (int i = 0; i < act.GetInputCount(); i++) act.SetInputWeight(i, i == ko ? 1f : 0f);
                actP[ko].SetTime(0); graph.Evaluate(0);
                var sb = new List<Transform>();
                foreach (var hb in new[] { HumanBodyBones.UpperChest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
                { var bt = animator.GetBoneTransform(hb); if (bt != null) sb.Add(bt); }
                shrugBones = sb.ToArray(); oldShrug = new Quaternion[shrugBones.Length];
                for (int i = 0; i < shrugBones.Length; i++) oldShrug[i] = shrugBones[i].localRotation;
                oldShrugM = (Quaternion[])oldShrug.Clone();
                if (actIndex.TryGetValue((old.name, true), out int km))
                {
                    for (int i = 0; i < act.GetInputCount(); i++) act.SetInputWeight(i, i == km ? 1f : 0f);
                    actP[km].SetTime(0); graph.Evaluate(0);
                    for (int i = 0; i < shrugBones.Length; i++) oldShrugM[i] = shrugBones[i].localRotation;
                }
            }
            for (int i = 0; i < act.GetInputCount(); i++) act.SetInputWeight(i, 0f);
            top.SetInputWeight(0, 1); top.SetInputWeight(1, 0);
            for (int i = 0; i < bones.Length; i++) { bones[i].localPosition = at[i]; bones[i].localRotation = turn[i]; }
        }

        /// <summary>How upright the body is: feet are only put on the mat while somebody stands on them.</summary>
        float Upright() => CombatGeometry.Smooth(((hips.position.y - root.position.y) / Measured.pelvisHeight - .55f) / .20f);

        float bearsL, bearsR, standsW = 1f; // bears: this foot carries a kick; stands: not down on the mat with the other one

        /// <summary>Puts the soles on the mat. lift: how far the hips have been raised for the stance; a foot that was on or under the mat before that
        /// goes exactly onto it, one that steps keeps its height, one in the air (a kick) is left alone, and the one under a kick stays down.</summary>
        void GroundFeet(FighterState s, float lift, float dt)
        {
            float kicks = s.mode == FighterMode.Attack && s.move != null && s.move.IsKick ? CombatGeometry.LimbSide(s, s.move.Limb) : 0f;
            bearsL = Mathf.MoveTowards(bearsL, kicks > 0f ? 1f : 0f, dt / .12f); bearsR = Mathf.MoveTowards(bearsR, kicks < 0f ? 1f : 0f, dt / .12f);
            bool matHold = s.mode == FighterMode.Submission && s.hold != SubHold.Guillotine; // Build 008: only the guillotine is done on the feet
            standsW = Mathf.MoveTowards(standsW, s.mode == FighterMode.Ground || s.mode == FighterMode.Takedown || s.mode == FighterMode.OnBack || matHold ? 0f : 1f, dt / .12f);
            float k = Upright() * standsW;
            if (k <= 0f) return;
            // Build 017: a foot in the middle of a step is off the mat on purpose
            if (!moving[0]) GroundFoot(soleL, uLegL, lLegL, lift, k, bearsL);
            if (!moving[1]) GroundFoot(soleR, uLegR, lLegR, lift, k, bearsR);
        }

        void GroundFoot(in Sole sole, Transform upper, Transform lower, float lift, float k, float bears)
        {
            float high = Lowest(sole) - root.position.y, before = high - lift;
            float by = before <= 0f ? -high : Mathf.Lerp(-lift * (1f - CombatGeometry.Smooth((before - .02f) / .10f)), -high, bears);
            by = Mathf.Clamp(by, -.08f, .12f) * k;
            if (Mathf.Abs(by) < .0005f) return;
            Vector3 hip = upper.position, knee = lower.position, ankle = sole.foot.position, to = ankle + Vector3.up * by;
            Quaternion flat = sole.foot.rotation;
            float a = (knee - hip).magnitude, b = (ankle - knee).magnitude;
            Vector3 bend = Vector3.ProjectOnPlane(knee - (hip + ankle) * .5f, ankle - hip);
            if (bend.magnitude < .01f) bend = root.forward; // a straight leg bends forwards
            Vector3 at = FighterPoser.SolveIK(hip, ref to, a, b, bend);
            Aim(upper, lower, at); Aim(lower, sole.foot, to);
            sole.foot.rotation = flat;
        }

        // ------------------------------------------------------------------ graph
        // Mma_Idle keeps both hands near the chin; Fight_Idle (fallback) holds a long, extended lead hand
        static readonly string[] LocoNames = { "Mma_Idle", "Step_Forward", "Step_Backward", "Step_Left", "Step_Right" };
        public const string LiveIdle = "Fight_Idle_Live";
        /// <summary>Tests: leave the living idle out (the Build 017 stance), to compare.</summary>
        public static bool DebugNoLiveIdle;
        /// <summary>Tests: the clip the stance loops on.</summary>
        public string StanceClipName => locoInfo[0] != null ? locoInfo[0].name : "";
        static readonly HashSet<string> NotActions = new HashSet<string> { "Step_Forward", "Step_Backward", "Step_Left", "Step_Right", "Walking", "Walking_Backwards" };

        bool BuildGraph()
        {
            graph = PlayableGraph.Create("Octagon fighter " + instance.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Fighter", animator);

            loco = AnimationMixerPlayable.Create(graph, 10);
            for (int i = 0; i < 5; i++)
            {
                // Build 018: the living fight idle (the owner's Cascadeur take: breathing, the weight moving, the feet alive) where the game has it
                locoInfo[i] = (i == 0 && !DebugNoLiveIdle ? lib.Clip(LiveIdle) : null) ?? lib.Clip(LocoNames[i]) ?? lib.Clip("Fight_Idle");
                if (locoInfo[i] == null) { Note = "animation library has no Fight_Idle"; return false; }
                for (int m = 0; m < 2; m++)
                {
                    var clip = m == 1 && locoInfo[i].mirror != null ? locoInfo[i].mirror : locoInfo[i].clip;
                    var p = AnimationClipPlayable.Create(graph, clip);
                    p.SetApplyFootIK(true);
                    graph.Connect(p, 0, loco, i + m * 5);
                    locoP[i + m * 5] = p;
                }
            }

            act = AnimationMixerPlayable.Create(graph, 0);
            foreach (var info in lib.clips)
            {
                if (info == null || info.clip == null || NotActions.Contains(info.name)) continue;
                for (int m = 0; m < 2; m++)
                {
                    var clip = m == 1 ? info.mirror : info.clip;
                    if (clip == null) continue;
                    var p = AnimationClipPlayable.Create(graph, clip);
                    p.SetApplyFootIK(info.name == WalkClip); // a walker's feet follow the clip's footprints
                    int idx = act.AddInput(p, 0, 0f);
                    actIndex[(info.name, m == 1)] = idx;
                    actP.Add(p);
                }
            }

            top = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(loco, 0, top, 0);
            graph.Connect(act, 0, top, 1);

            over = AnimationMixerPlayable.Create(graph, 0);
            string[] overNames = { "Center_Block", "Body_Block", "Mma_Idle" };
            stanceGuard = lib.Clip("Mma_Idle");
            for (int k = 0; k < 3; k++)
            {
                var info = lib.Clip(overNames[k]);
                if (info == null) continue;
                for (int m = 0; m < 2; m++)
                {
                    var clip = m == 1 && info.mirror != null ? info.mirror : info.clip;
                    var p = AnimationClipPlayable.Create(graph, clip);
                    p.SetApplyFootIK(false);
                    p.SetTime(k < 2 ? info.impact : 0);
                    overIdx[k * 2 + m] = over.AddInput(p, 0, 0f);
                    overP.Add(p);
                }
            }

            hitMix = AnimationMixerPlayable.Create(graph, 0);
            foreach (var hn in new[] { "Head_Hit", "Hit_To_Body" })
            {
                var info = lib.Clip(hn);
                if (info == null) continue;
                for (int m = 0; m < 2; m++)
                {
                    if (m == 1 && info.mirror == null) continue;
                    var p = AnimationClipPlayable.Create(graph, m == 1 ? info.mirror : info.clip);
                    p.SetApplyFootIK(false);
                    hitIdx[(hn, m == 1)] = hitMix.AddInput(p, 0, 0f);
                    hitPl[(hn, m == 1)] = p;
                }
            }

            layers = AnimationLayerMixerPlayable.Create(graph, 3);
            graph.Connect(top, 0, layers, 0);
            graph.Connect(over, 0, layers, 1);
            graph.Connect(hitMix, 0, layers, 2);
            layers.SetInputWeight(0, 1);
            layers.SetInputWeight(1, 0);
            layers.SetInputWeight(2, 0);
            layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
            layers.SetLayerMaskFromAvatarMask(2, UpperBodyMask());
            output.SetSourcePlayable(layers);
            return true;
        }

        AvatarMask upperMask;
        AvatarMask UpperBodyMask()
        {
            if (upperMask != null) return upperMask;
            upperMask = new AvatarMask { name = "Upper body (guard overlay)" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) upperMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, false);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            upperMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            return upperMask;
        }

        // ------------------------------------------------------------------ clip selection
        struct Choice { public string name; public float time; public bool mirror; public float fade; public bool valid; }

        static bool ClipIsLeft(OctagonAnimLibrary.ClipInfo c) =>
            c.effector == OctagonAnimLibrary.Effector.LeftHand || c.effector == OctagonAnimLibrary.Effector.LeftFoot || c.effector == OctagonAnimLibrary.Effector.LeftKnee;

        bool StanceMirror(FighterState s, OctagonAnimLibrary.ClipInfo c) => (s.stance == Stance.Southpaw) == c.leftLead;

        bool LimbMirror(FighterState s, OctagonAnimLibrary.ClipInfo c, Limb limb)
        {
            if (c.effector == OctagonAnimLibrary.Effector.None) return StanceMirror(s, c);
            bool wantLeft = CombatGeometry.LimbSide(s, limb) < 0;
            return wantLeft != ClipIsLeft(c);
        }

        Choice Hold(FighterState s, string name, float t, float fadeTime = .12f, Limb? limb = null)
        {
            var c = lib.Clip(name);
            if (c == null) return default;
            bool m = limb.HasValue ? LimbMirror(s, c, limb.Value) : StanceMirror(s, c);
            if (m && c.mirror == null) m = false;
            return new Choice { name = name, time = Mathf.Clamp(t, 0, c.length - .001f), mirror = m, fade = fadeTime, valid = true };
        }

        /// <summary>Windup maps onto [start, impact], the active frames hold the impact pose, recovery maps onto [impact, end]. Build 007: a kick that hits
        /// something comes back the way it went; only one that misses swings on through (the clips kick the air).</summary>
        static float StrikeTime(FighterState s, OctagonAnimLibrary.ClipInfo c)
        {
            float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, tot = Mathf.Max(ae + .001f, s.TotalTime);
            if (s.moveTime < su) return Mathf.Lerp(c.start, c.impact, s.moveTime / su);
            if (s.moveTime < ae) return c.impact;
            float back = (s.moveTime - ae) / (tot - ae);
            // Build 015: the owner's flying knee hangs in the air longer than the leap does (FightSim lands it a third of the way into the
            // recovery): its legs reach for the mat first, then it settles
            if (c.name == FlyingKneeClip) return Mathf.Lerp(c.impact, c.end, Mathf.Sqrt(Mathf.Clamp01(back)));
            // a spinning kick that lands goes on round (turning back the way it came looked like a rewind)
            return s.moveContact && IsStandingKick(s) && !Spins(c) ? Mathf.Lerp(c.impact, c.start, CombatGeometry.Smooth(back)) : Mathf.Lerp(c.impact, c.end, back);
        }

        /// <summary>Build 015: a take of a kick that turns the fighter right round ("Roundhouse_Kick__spin").</summary>
        static bool Spins(OctagonAnimLibrary.ClipInfo c) => c.name.EndsWith(OctagonAnimLibrary.VariantMark + "spin", System.StringComparison.Ordinal);

        static string StrikeClip(MoveDef m)
        {
            switch (m.Path)
            {
                case StrikePath.Straight: return m.Limb == Limb.LeadHand ? "Lead_Jab" : "Cross_Punch";
                case StrikePath.Hook: return "Hook";
                case StrikePath.Uppercut: return "Uppercut";
                case StrikePath.LowKick: return "Mma_Kick";
                case StrikePath.Roundhouse: return m.Level == StrikeLevel.Head ? "Roundhouse_Kick" : "Mma_Kick_2";
                case StrikePath.Knee: return m.Context != MoveContext.Stand ? "Clinch_Knee" : m.id == "flying_knee" ? FlyingKneeClip : "Knee_Kick_Lead"; // Build 010: the flying knee, the knee into a shot (Build 015: the owner's flying knee)
                case StrikePath.Elbow: return "Clinch_Elbow";
                case StrikePath.ShortPunch: return "Elbow_Punch";
                default: return null; // ground strikes are posed procedurally
            }
        }

        // which take of a reaction plays: picked when the mode starts and kept until it ends (drop-in mocap variants rotate)
        FighterMode variantMode = FighterMode.Neutral;
        int variantSeq;

        Choice Pick(FighterState s, out float wantProc)
        {
            wantProc = 0;
            walkingNow = standingNow = idlingNow = false;
            if (s.mode != variantMode) { variantMode = s.mode; variantSeq++; kneltAt = cur.Item1 == "Livershot_Knockdown" ? curTime : -1f; }
            // an override needs its clip in the action mixer (an empty slot would play the zero pose: hips on the floor)
            if (!string.IsNullOrEmpty(OverrideClip) && lib.Clip(OverrideClip) != null && actIndex.ContainsKey((lib.Clip(OverrideClip).name, false)))
            {
                var oc = lib.Clip(OverrideClip);
                walkingNow = oc.name == WalkClip; idlingNow = oc.name == GestureIdle || oc.name == CasualIdle; standingNow = oc.name == StandClip || idlingNow;
                return Hold(s, oc.name, oc.loop ? OverrideTime % Mathf.Max(.1f, oc.length) : Mathf.Min(OverrideTime, oc.length - .01f), .3f);
            }
            // rocked and standing still: the dizzy idle (hands low, unsteady) replaces the fight stance
            if (s.mode == FighterMode.Neutral && s.daze > 62f && s.vel.magnitude < .35f && lib.Clip("Dizzy_Idle") != null)
            {
                var dz = lib.Clip("Dizzy_Idle");
                return Hold(s, dz.name, (s.modeTime + .3f) % Mathf.Max(.1f, dz.length), .3f);
            }
            switch (s.mode)
            {
                case FighterMode.Attack:
                {
                    if (s.move == null) return default;
                    if (s.move.Context == MoveContext.Ground) { wantProc = 1; return default; }
                    if (IsProceduralPunch(s.move)) return default; // Build 006: body mechanics + IK over the stance (Strikes.cs)
                    if (s.move.Path == StrikePath.Push) return default; // Build 019: the teep is posed over the stance (Teep.cs)
                    string n = StrikeClip(s.move);
                    var c = n != null ? lib.Variant(n, DebugStrikeTake >= 0 ? DebugStrikeTake : s.moveInstance) : null;
                    if (c == null && n == FlyingKneeClip) c = lib.Variant("Knee_Kick_Lead", s.moveInstance); // a library from before Build 015
                    if (s.move.id == "spinning_back_kick") c = lib.Clip("Roundhouse_Kick" + OctagonAnimLibrary.VariantMark + "spin") ?? lib.Variant("Mma_Kick_2", s.moveInstance); // Build 016: the take that turns right round
                    if (c == null) { wantProc = 1; return default; }
                    var ch = Hold(s, c.name, StrikeTime(s, c), .07f, s.move.Limb);
                    return ch;
                }
                case FighterMode.Check: return default; // the stance, with the shin up (LiftShin)
                case FighterMode.Hitstun:
                {
                    bool body = s.lastHitLevel != StrikeLevel.Head;
                    // Build 007: a low kick takes the leg from under them (the buckle in the springs), the guard stays where it is (it threw the head back)
                    if (s.lastHitLevel == StrikeLevel.Leg) return default;
                    if (s.daze > 70 && s.modeDuration > .5f)
                    {
                        // Build 007: rocked: the whole body takes it. The head snaps back, the knees give, they fold over and come up again.
                        // ("Stunned", played here before, ends flat on the back: a hurt fighter who was still on his feet sank almost to the mat
                        // and then popped upright to throw a punch.)
                        return Hold(s, "Head_Hit", Mathf.Lerp(.13f, 1.02f, Mathf.Clamp01(s.modeTime / s.modeDuration)), .08f);
                    }
                    // head and arms take the recoil clip on the upper-body layer; the legs stay in the stance and step
                    // back with the knockback, and the spine bend comes from the reaction springs
                    var hc = lib.Variant(body ? "Hit_To_Body" : "Head_Hit", variantSeq);
                    if (hc != null)
                    {
                        hitName = hc.name;
                        hitMirror = StanceMirror(s, hc) && hc.mirror != null;
                        hitTime = Mathf.Min(hc.start + s.modeTime * 1.5f, hc.end);
                        hitWant = 1;
                    }
                    return default;
                }
                case FighterMode.Knockdown:
                {
                    // start where the motion starts (the Mixamo clips open with ~0.5 s of standing still)
                    bool body = s.lastHitLevel == StrikeLevel.Body;
                    var kc = lib.Variant(body ? "Livershot_Knockdown" : "Knocked_Down", variantSeq);
                    if (kc == null) return default;
                    float t0 = Mathf.Max(0, kc.start - .1f), t = s.modeTime;
                    // Build 007: a body shot folds them onto their knees until they get up (the clip stood up by itself, sat down and got up again)
                    if (body) return Hold(s, kc.name, t < 1f ? t0 + t * 1.1f : t0 + 1.1f + (t - 1f) * .25f, .08f);
                    // a shot to the head puts them on their back, and they prop themselves up on their hands (the clip rolled over face down,
                    // and to get up they flipped round in the air)
                    var prop = kc.name == "Knocked_Down" ? lib.Clip("Getting_Up") : null;
                    if (prop != null && t0 + t * 1.1f > OnTheBack) return Hold(s, prop.name, Mathf.Lerp(0, RiseFrom, (t - .95f) / 1.6f), .6f);
                    return Hold(s, kc.name, t0 + t * 1.1f, .08f);
                }
                case FighterMode.KO:
                {
                    if (s.offMat != GrappleRole.None) { wantProc = 1; return default; } // stopped on the mat: limp where they are (PoseSolver.Ground)
                    var kc = lib.Variant("Knocked_Out", variantSeq);
                    if (kc == null) return default;
                    float t0 = Mathf.Max(0, kc.start - .1f); // the clip stands for 1.2 s before the fall
                    return Hold(s, kc.name, t0 + s.modeTime * 1.15f, .08f);
                }
                case FighterMode.GetUp:
                {
                    // Build 007: the whole way up from where the body is: off the knees, unfolding from a body shot, or off the back.
                    // (It began half way up and then stood about, so every knockdown ended with a pop.)
                    bool knees = s.offMat == GrappleRole.Top, folded = !knees && s.offMat == GrappleRole.None && kneltAt >= 0;
                    // Build 015: off the back, every other time and not when badly hurt, the owner's backward roll up to the feet
                    var kip = !knees && !folded && (DebugKipUp ?? ((variantSeq & 1) == 1 && s.hp > KipHp)) ? lib.Clip(KipUpClip) : null;
                    if (kip != null && actIndex.ContainsKey((kip.name, false)))
                    {
                        float kk = s.modeTime / Mathf.Max(.01f, s.modeDuration);
                        return Hold(s, kip.name, Mathf.Lerp(KipFrom, kip.length - .02f, kk), .25f);
                    }
                    var g = lib.Clip(knees ? "Crouch_To_Stand" : folded ? "Livershot_Knockdown" : "Getting_Up");
                    if (g == null) return default;
                    float k = s.modeTime / Mathf.Max(.01f, s.modeDuration);
                    return Hold(s, g.name, Mathf.Lerp(knees ? KneesFrom : folded ? kneltAt : RiseFrom, knees ? KneesTo : folded ? FoldedUp : RiseTo, k), .2f);
                }
                case FighterMode.Shoot:
                {
                    var c = lib.Clip("Takedown_Attacker");
                    if (c == null) { wantProc = 1; return default; }
                    return Hold(s, c.name, shotT, .1f);
                }
                case FighterMode.Takedown:
                {
                    if (s.downed || s.rolling) { wantProc = 1; return default; } // Build 007: already lying there (the other one comes to them), or turning over on the mat
                    bool topRole = s.role == GrappleRole.Top;
                    var c = lib.Clip(topRole ? "Takedown_Attacker" : "Takedown_Victim");
                    if (c == null) { wantProc = 1; return default; }
                    float k = s.modeTime / Mathf.Max(.01f, s.modeDuration);
                    if (pouncing)
                    {
                        // onto a body that is already down: the dive, then they drop into the guard
                        wantProc = Mathf.Clamp01((k - .55f) / .25f);
                        return Hold(s, c.name, Mathf.Lerp(1.15f, ShotEnd, k), .2f);
                    }
                    // once both are on the mat it blends into the procedural ground pose
                    wantProc = Mathf.Clamp01((k - .74f) / .2f);
                    return Hold(s, c.name, topRole ? shotT : shotT - VictimLag, .1f);
                }
                case FighterMode.Victory:
                {
                    var c = (BeltOn ? null : lib.Clip(WinOf(s.def != null ? s.def.id : charKey))) ?? lib.Clip("Victory"); // Build 019: each fighter his own (with a belt on, the pose it fits)
                    if (c == null) return default;
                    float t = s.modeTime < c.length ? s.modeTime : c.length - .01f;
                    var ch = lib.Clip("Cheering");
                    if (s.modeTime > c.length && ch != null) return Hold(s, ch.name, (s.modeTime - c.length) % ch.length, .3f);
                    return Hold(s, c.name, t, .2f);
                }
                case FighterMode.Clinch:
                case FighterMode.ClinchEntry:
                case FighterMode.Ground:
                case FighterMode.Sprawl:
                case FighterMode.Stuffed:
                case FighterMode.Submission: // Build 008: holds are posed in code
                case FighterMode.OnBack:     // Build 012: on the back with the feet up, the up-kick
                    wantProc = 1;
                    return default;
            }
            return default; // Neutral, Slip, Blockstun: locomotion (+ guard overlay, + spine lean)
        }

        /// <summary>Where the two are in the recording of the takedown: in the shot as far as the ground they have covered, then from the grip
        /// to the mat. (It plays in place: the simulation moves the fighters along the same paths.)</summary>
        void UpdateShot(FighterState s, float dt)
        {
            bool shoot = s.mode == FighterMode.Shoot;
            if (!shoot && (s.mode != FighterMode.Takedown || s.rolling)) { shotT = 0; return; }
            float want;
            if (shoot)
            {
                if (shotT <= 0) shotFrom = s.pos;
                float gone = CombatGeometry.Flat(s.pos - shotFrom).magnitude / Mathf.Max(.5f, s.Scale);
                want = Mathf.Max(Mathf.Lerp(ShotFrom, .62f, s.modeTime / .22f), Mathf.Min(ShotGrip, ShotFrom + .72f * Mathf.Pow(gone, .6f)));
            }
            else want = Mathf.Lerp(ShotGrip, ShotEnd, s.modeTime / Mathf.Max(.01f, s.modeDuration));
            shotT = shotT <= 0 ? want : Mathf.MoveTowards(shotT, want, dt * 3.5f);
        }

        // ------------------------------------------------------------------ per frame
        public void Render(FighterState s, FighterState other, Pose proc, FighterPoser poser, float dt)
        {
            if (!Valid) return;
            if (KoPhysics(s, other)) return; // Build 016: a knockout falls with physics (and its replays show the same fall)
            pouncing = s.mode == FighterMode.Takedown && s.role == GrappleRole.Top && other.downed;
            UpdateShot(s, dt);
            Vector3 v = Vector3.zero;
            if (hasLast && dt > 1e-4f) v = (s.pos - lastPos) / dt;
            lastPos = s.pos; hasLast = true;
            if (v.magnitude > 8f) { v = Vector3.zero; haveLast = false; inertAge = 9; } // teleports (round reset, replay jumps)
            UpdateStrikeState(s, other, dt);
            if (s.mode != lastMode) { Inertialize(s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun ? .09f : .14f); lastMode = s.mode; }
            // Build 007: in the clinch and on the mat a strike or a swap of who is in control changes the pose without a new mode
            else if ((s.mode == FighterMode.Clinch || s.mode == FighterMode.Ground) && (s.role != lastRole || s.moveInstance != heldInstance)) Inertialize(.10f, s.move != null ? Mathf.Max(.10f, s.Startup * .7f) : .30f);
            lastRole = s.role; heldInstance = s.moveInstance;
            v *= 1 - strikeW; // a punch keeps the stance under it: the rear foot plants, the lead foot rides the lunge

            // ---- locomotion weights from velocity in the fighter's frame
            float vx = Vector3.Dot(v, s.Right), vz = Vector3.Dot(v, s.Forward);
            float speed = Mathf.Sqrt(vx * vx + vz * vz);
            float moving = Mathf.Clamp01(speed / .55f);
            float[] w = { 1 - moving, 0, 0, 0, 0 };
            if (speed > .01f)
            {
                float fx = vx / speed, fz = vz / speed;
                w[1] = Mathf.Max(0, fz) * moving; w[2] = Mathf.Max(0, -fz) * moving;
                w[3] = Mathf.Max(0, -fx) * moving; w[4] = Mathf.Max(0, fx) * moving;
            }
            float sum = 0; for (int i = 0; i < 5; i++) { locoW[i] = Mathf.Lerp(locoW[i], w[i], 1 - Mathf.Exp(-dt * 12f)); sum += locoW[i]; }
            if (sum < 1e-4f) { locoW[0] = 1; sum = 1; }
            float targetMirror = s.stance == Stance.Southpaw == locoInfo[0].leftLead ? 1 : 0;
            mirrorBlend = Mathf.MoveTowards(mirrorBlend, targetMirror, dt * 4f);
            locoTime += dt * (1f + moving * .35f);
            for (int i = 0; i < 5; i++)
            {
                float len = Mathf.Max(.1f, locoInfo[i].length);
                double t = locoTime % len;
                locoP[i].SetTime(t); locoP[i + 5].SetTime(t);
                loco.SetInputWeight(i, locoW[i] / sum * (1 - mirrorBlend));
                loco.SetInputWeight(i + 5, locoW[i] / sum * mirrorBlend);
            }

            // ---- action choice and cross-fade
            hitWant = 0;
            bool grows = false;
            var ch = Pick(s, out float wantProc);
            if (ch.valid)
            {
                var key = (ch.name, ch.mirror);
                bool restart = s.mode == FighterMode.Attack && s.moveInstance != lastMoveInstance;
                if (key != cur || restart && cur.Item1 != null)
                {
                    if (key != cur) { prev = cur; prevTime = curTime; fade = cur.Item1 == null ? 1 : 0; }
                    cur = key; fadeDur = Mathf.Max(.02f, ch.fade);
                }
                curTime = ch.time;
                actionW = Mathf.MoveTowards(actionW, 1, dt / Mathf.Max(.02f, ch.fade));
                // Build 007: a kick grows out of the pose that was drawn last (a four-frame cross-fade out of a slip jerked the body 10 cm a frame), and
                // so does the dive onto a fallen fighter (the fade ended at full speed: the head stopped dead from 14 m/s)
                grows = restart || pouncing && !wasPouncing;
                if (grows) { actionW = 1; fade = 1; Inertialize(.14f, restart ? Mathf.Max(.14f, s.Startup * .8f) : .35f); }
                // out of a procedural pose straight into the clip: the fight stance showed through and lifted the body for a moment
                if (procW > .95f) { actionW = 1; fade = 1; }
            }
            else if (wantProc > .5f && procW < .95f) { } // and the last clip stays under the pose that fades in
            else actionW = Mathf.MoveTowards(actionW, 0, dt / .14f);
            if (s.mode == FighterMode.Attack) lastMoveInstance = s.moveInstance;
            wasPouncing = pouncing;
            fade = Mathf.MoveTowards(fade, 1, dt / fadeDur);
            for (int i = 0; i < act.GetInputCount(); i++) act.SetInputWeight(i, 0);
            if (cur.Item1 != null && actIndex.TryGetValue(cur, out int ci))
            {
                actP[ci].SetTime(curTime);
                act.SetInputWeight(ci, prev.Item1 != null && actIndex.ContainsKey(prev) ? fade : 1);
            }
            if (prev.Item1 != null && fade < 1 && actIndex.TryGetValue(prev, out int pi) && prev != cur)
            {
                actP[pi].SetTime(prevTime);
                act.SetInputWeight(pi, 1 - fade);
            }
            top.SetInputWeight(0, 1 - actionW);
            top.SetInputWeight(1, actionW);

            // ---- guard overlay on the upper body while moving
            bool guarding = (s.mode == FighterMode.Neutral && s.guard != GuardLevel.None) || s.mode == FighterMode.Blockstun;
            guardW = Mathf.MoveTowards(guardW, guarding ? 1 : 0, dt * 9f);
            guardBody = Mathf.MoveTowards(guardBody, s.guard == GuardLevel.Low ? 1 : 0, dt * 9f);
            float mir = s.stance == Stance.Southpaw ? 1 : 0;
            // tight MMA guard on the upper body while stepping (the step clips carry a long guard), blocks on top of it
            if (stanceGuard != null)
            {
                stanceT = (stanceT + dt) % stanceGuard.length;
                for (int m = 0; m < 2; m++) if (overIdx[4 + m] >= 0) over.GetInput(overIdx[4 + m]).SetTime(stanceT);
            }
            bool tight = s.mode == FighterMode.Neutral || s.mode == FighterMode.Blockstun || s.mode == FighterMode.Slip || s.mode == FighterMode.Check || strikeW > 0;
            for (int k = 0; k < 6; k++)
            {
                if (overIdx[k] < 0) continue;
                float lvl = k < 2 ? (1 - guardBody) * guardW : k < 4 ? guardBody * guardW : 1 - guardW;
                float side = k % 2 == 1 ? mir : 1 - mir;
                over.SetInputWeight(overIdx[k], lvl * side);
            }
            float layerW = stanceGuard != null && tight ? Mathf.Max(guardW, .8f) : guardW;
            layers.SetInputWeight(1, layerW * (1 - actionW));
            // upper-body hit layer: snaps in, eases out (keeps the last recoil pose while it fades)
            hitW = Mathf.MoveTowards(hitW, hitWant, dt / (hitWant > hitW ? .05f : .2f));
            foreach (var kv in hitIdx) hitMix.SetInputWeight(kv.Value, 0);
            if (hitName != null && hitIdx.TryGetValue((hitName, hitMirror), out int hi))
            {
                hitPl[(hitName, hitMirror)].SetTime(hitTime);
                hitMix.SetInputWeight(hi, 1);
            }
            layers.SetInputWeight(2, hitW * (1 - actionW));

            graph.Evaluate(0);

            // ---- Build 007: falls, get-ups and takedowns play in place (the clips carry the hips up to 3 m away; the simulation moves the fighter instead)
            bool inPlace = s.mode == FighterMode.GetUp || s.mode == FighterMode.Shoot || s.mode == FighterMode.Takedown || s.IsDown && s.offMat == GrappleRole.None;
            // and they stay in place for as long as the clip still shows: a punch straight after a get-up pulled the hips 85 cm in five frames
            if (inPlace) pinnedClip = cur.Item1;
            bool shows = pinnedClip != null && actionW > .01f && (cur.Item1 == pinnedClip || fade < 1 && prev.Item1 == pinnedClip);
            pinW = grows && inPlace ? 1 : Mathf.MoveTowards(pinW, inPlace || shows ? 1 : 0, dt / (inPlace ? .12f : .25f));
            if (pinW > 0) { Vector3 off = hips.position - root.position; off.y = 0; hips.position -= off * pinW; }

            // ---- Build 007: the stance stands on the mat, not in it (the hips come up here, so that everything after this aims from the right height)
            // Build 015: a walk, a stand or an idle by its own sink, which may take the hips down
            float sinkWant = (walkingNow || standingNow) && cur.Item1 != null && clipSink.TryGetValue(cur.Item1, out var ownSink) ? ownSink : StanceSink;
            sinkNow = float.IsNaN(sinkNow) ? sinkWant : Mathf.MoveTowards(sinkNow, sinkWant, dt * .15f);
            float raised = sinkNow * Upright();
            if (raised != 0f) hips.position += Vector3.up * raised;
            // Build 010: a leap (the flying knee, the superman punch) lifts the whole body as high as the simulation carries it
            if (s.air > 0f) hips.position += Vector3.up * s.air;

            // ---- procedural blend (clinch, ground, sprawl)
            procW = Mathf.MoveTowards(procW, wantProc, dt / .18f);
            if (shrugBones.Length > 0)
            {
                float back = Mathf.Lerp(1f - ShrugKeep, 1f, procW);
                for (int i = 0; i < shrugBones.Length; i++) shrugBones[i].localRotation = Quaternion.Slerp(shrugBones[i].localRotation, Quaternion.Slerp(oldShrug[i], oldShrugM[i], mirrorBlend), back);
            }
            if (procW > .001f && proc != null)
            {
                for (int i = 0; i < blendBones.Length; i++) savedRot[i] = blendBones[i].localRotation;
                savedHipsPos = hips.localPosition;
                ApplyProcedural(proc);
                if (procW < .999f)
                {
                    for (int i = 0; i < blendBones.Length; i++) blendBones[i].localRotation = Quaternion.Slerp(savedRot[i], blendBones[i].localRotation, procW);
                    hips.localPosition = Vector3.Lerp(savedHipsPos, hips.localPosition, procW);
                }
            }

            // Build 008: the choking forearm on the other one's drawn neck
            if (procW > .001f && s.HoldAttacker && (s.hold == SubHold.RearNaked || s.hold == SubHold.Guillotine))
                ChokeContact(s, other, poser, procW * CombatGeometry.Smooth(Mathf.Clamp01(s.modeTime / .5f)));

            float clipW = 1 - procW;
            holdW = 0f;
            if (clipW > .01f && Standing(s))
            {
                if (strikeW < 1 && !walkingNow && !standingNow) AimHead(s, clipW * (1 - strikeW)); // a walker's head rides the walk
                if (strikeW > 0) ApplyStrike(s, other, strikeW * clipW * SpinBody());
                StrikeIk(s, other, clipW);
                KickIk(s, other, clipW, dt);
                TeepIk(s, other, clipW, dt); // Build 019
                LiftShin(s, clipW, dt);
                Condition(s, dt, clipW);
                Limp(s, dt, clipW); // Build 016
                if (walkingNow) ApplyWalkAct();
            }
            ApplyReactions(dt);
            if (Standing(s)) KeepChinDown(s, dt, clipW);
            ApplyInertialization(dt);
            Footwork(s, v, dt, Standing(s) ? clipW : 0f); // Build 017: the feet stand on the mat and step (after every layer that moves the legs)
            if (s.air < .01f) GroundFeet(s, Mathf.Max(0f, raised) * clipW, dt); // Build 010: in a leap the feet are off the mat; Build 015: hips taken down aren't put back up
            // Build 010: last of all, the hands' own finger bones (never the Animator's)
            hands?.Drive(s, dt, walkingNow || idlingNow, walkingNow ? Act.fistL : 0f, walkingNow ? Act.fistR : 0f, walkingNow ? Act.tap : 0f); // Build 015: an idle's hands are its own
        }

        // ------------------------------------------------------------------ Build 004: reactions and condition
        /// <summary>Physical reaction to a hit or a block, layered over whatever clip is playing.
        /// dir: world direction the head is thrown; strength: peak bend (radians); twist: yaw snap (signed radians);
        /// fold: body-shot crunch; chin: head thrown back; bend: the side the shoulders fold to over a body kick;
        /// buckle: the way a low kick takes the lead leg.</summary>
        public void React(Vector3 dir, float strength, float twist = 0, float fold = 0, float chin = 0, Vector3 bend = default, Vector3 buckle = default)
        {
            const float Kick = 20f; // impulse → peak ≈ 0.05·v for the springs below
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (dir.sqrMagnitude > 1e-6f) reactVel += dir.normalized * strength * Kick;
            twistVel += twist * Kick; foldVel += fold * Kick; chinVel += chin * Kick;
            bendVel += bend * Kick; buckleVel += buckle * Kick;
        }

        static void Spring(ref float x, ref float v, float k, float c, float h) { v += (-k * x - c * v) * h; x += v * h; }
        static void Spring(ref Vector3 x, ref Vector3 v, float k, float c, float h) { v += (-k * x - c * v) * h; x += v * h; }
        static void Rot(Transform t, Vector3 worldAxis, float deg) { if (t != null) t.rotation = Quaternion.AngleAxis(deg, worldAxis) * t.rotation; }

        void ApplyReactions(float dt)
        {
            if (dt <= 0) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / .017f), 1, 6);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                Spring(ref reactOff, ref reactVel, 130f, 12f, h);   // snappy, one small overshoot
                Spring(ref twistOff, ref twistVel, 110f, 11f, h);
                Spring(ref foldOff, ref foldVel, 85f, 10f, h);
                Spring(ref chinOff, ref chinVel, 120f, 12f, h);
                Spring(ref bendOff, ref bendVel, 80f, 10f, h);
                Spring(ref buckleOff, ref buckleVel, 95f, 11f, h);
            }
            reactOff = Vector3.ClampMagnitude(reactOff, .75f);
            twistOff = Mathf.Clamp(twistOff, -.85f, .85f);
            foldOff = Mathf.Clamp(foldOff, -.25f, .65f);
            chinOff = Mathf.Clamp(chinOff, -.25f, .75f);
            float tilt = reactOff.magnitude;
            if (tilt > 1e-4f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, reactOff / tilt); // tips the body toward the throw direction
                float deg = tilt * Mathf.Rad2Deg;
                Rot(spine, axis, deg * .16f); if (chest != spine) Rot(chest, axis, deg * .26f);
                if (neck != null) Rot(neck, axis, deg * .22f);
                Rot(head, axis, deg * .36f);
                hips.position += reactOff * .05f;
            }
            if (Mathf.Abs(twistOff) > 1e-4f)
            {
                float deg = twistOff * Mathf.Rad2Deg;
                if (chest != spine) Rot(chest, Vector3.up, deg * .22f);
                if (neck != null) Rot(neck, Vector3.up, deg * .3f);
                Rot(head, Vector3.up, deg * .48f);
            }
            if (Mathf.Abs(foldOff) > 1e-4f)
            {
                float deg = foldOff * Mathf.Rad2Deg;
                Rot(spine, root.right, deg * .45f); if (chest != spine) Rot(chest, root.right, deg * .35f);
                Rot(head, root.right, -deg * .25f);
                hips.position -= root.forward * foldOff * .07f + Vector3.up * foldOff * .03f;
            }
            if (Mathf.Abs(chinOff) > 1e-4f)
            {
                float deg = -chinOff * Mathf.Rad2Deg;
                if (chest != spine) Rot(chest, root.right, deg * .15f);
                if (neck != null) Rot(neck, root.right, deg * .38f);
                Rot(head, root.right, deg * .55f);
            }
            bendOff = Vector3.ClampMagnitude(bendOff, .6f); buckleOff = Vector3.ClampMagnitude(buckleOff, 1f);
            float bent = bendOff.magnitude, gives = buckleOff.magnitude;
            if (bent > 1e-3f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, bendOff / bent); float deg = bent * Mathf.Rad2Deg;
                Rot(spine, axis, deg * .45f); if (chest != spine) Rot(chest, axis, deg * .40f);
                if (neck != null) Rot(neck, axis, -deg * .25f);
                Rot(head, axis, -deg * .30f); // the eyes stay on the other one
            }
            if (bent > 1e-3f || gives > 1e-3f) OffTheirFeet(bendOff * -.14f + buckleOff * .05f + Vector3.down * (gives * .06f), buckleOff);
        }

        /// <summary>Knocks the hips over while the feet stay where they are. push: the way the knee of the lead leg is kicked.</summary>
        void OffTheirFeet(Vector3 by, Vector3 push)
        {
            Vector3 l = footL.position, r = footR.position; Quaternion lq = footL.rotation, rq = footR.rotation;
            bool leadLeft = leadSide < 0;
            hips.position += by * bodyScale;
            StandOn(uLegL, lLegL, footL, l + push * (leadLeft ? .05f : 0f), lq, leadLeft ? push : Vector3.zero);
            StandOn(uLegR, lLegR, footR, r + push * (leadLeft ? 0f : .05f), rq, leadLeft ? Vector3.zero : push);
        }

        void StandOn(Transform upper, Transform lower, Transform foot, Vector3 at, Quaternion flat, Vector3 push)
        {
            Vector3 hip = upper.position, knee = lower.position, ankle = foot.position;
            float a = (knee - hip).magnitude, b = (ankle - knee).magnitude;
            Vector3 bend = Vector3.ProjectOnPlane(knee - (hip + ankle) * .5f, ankle - hip);
            if (bend.magnitude < .01f) bend = root.forward * .01f;
            Vector3 mid = FighterPoser.SolveIK(hip, ref at, a, b, bend.normalized * Mathf.Max(bend.magnitude, .06f) + push * .12f);
            Aim(upper, lower, mid); Aim(lower, foot, at);
            foot.rotation = flat;
        }

        float chinDown, leadSide = -1f;

        /// <summary>Build 007: a blow to the body or the leg doesn't throw the head back. (The recoil clip bends at the hips and looks up out of it. Played on the
        /// upper body alone it left them staring at the ceiling.) They keep their eyes on the other one, chin down.</summary>
        void KeepChinDown(FighterState s, float dt, float weight)
        {
            leadSide = s.LeadSide;
            bool low = (s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun) && s.lastHitLevel != StrikeLevel.Head;
            chinDown = Mathf.MoveTowards(chinDown, low ? 1f : 0f, dt / (low ? .05f : .25f));
            if (chinDown <= 0f || weight <= 0f) return;
            Vector3 face = (head.rotation * Quaternion.Inverse(headRest)) * Vector3.forward;
            float over = Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg + 6f;
            Vector3 axis = Vector3.Cross(face, Vector3.down);
            if (over <= 0f || axis.sqrMagnitude < 1e-4f) return;
            axis.Normalize(); over *= chinDown * weight;
            if (neck != null) Rot(neck, axis, over * .4f);
            Rot(head, axis, neck != null ? over * .6f : over);
        }

        /// <summary>Breathing (faster and deeper when tired), hands dropping as the gas tank empties, and an unsteady
        /// sway with buckling knees when rocked.</summary>
        void Condition(FighterState s, float dt, float weight)
        {
            float tired = Mathf.Clamp01((60f - s.stamina) / 60f) * weight;
            breathPhase += dt * Mathf.PI * 2f * Mathf.Lerp(.32f, .8f, tired);
            float breath = Mathf.Sin(breathPhase);
            if (chest != spine) Rot(chest, root.right, -breath * (.7f + tired * 2.2f));
            if (neck != null) Rot(neck, root.right, breath * (.4f + tired * 1.0f));
            bool guardMode = s.mode == FighterMode.Neutral || s.mode == FighterMode.Slip || s.mode == FighterMode.Blockstun;
            if (guardMode && tired > .01f && !s.blockHeld)
            {
                // exhausted: forearms sag forward and down, shoulders round, head drops
                Rot(lArmL, root.right, tired * 26f); Rot(lArmR, root.right, tired * 26f);
                Rot(uArmL, root.right, -tired * 7f); Rot(uArmR, root.right, -tired * 7f);
                Rot(spine, root.right, tired * 5f);
                Rot(head, root.right, tired * 6f);
            }
            float rocked = Mathf.Clamp01((s.daze - 40f) / 55f) * weight;
            if (rocked > .01f && s.mode != FighterMode.Attack)
            {
                wobbleT += dt;
                float a = Mathf.Sin(wobbleT * 1.7f), b = Mathf.Sin(wobbleT * 1.1f + 1.3f), c = Mathf.Sin(wobbleT * 2.3f + .4f);
                Rot(spine, root.forward, a * rocked * 6f);
                Rot(spine, root.right, b * rocked * 3.5f);
                Rot(head, root.forward, c * rocked * 9f);
                hips.position += Vector3.down * rocked * (.035f + .02f * (1 + b) * .5f) + root.right * a * rocked * .03f;
            }
        }

        // ---- Build 016: the knockout fall with weight (KoRagdoll), and the same fall in the replays (KoRecording)
        /// <summary>Set by the director: a replay is showing (the bones of a knockout come from the recording, not from physics).</summary>
        public static bool Replaying;
        KoRagdoll doll; KoRecording koRec; float dollSimTime;
        /// <summary>Tests: the fall in progress, and the one kept.</summary>
        public KoRagdoll Doll => doll;
        public KoRecording KoFall => koRec;

        bool KoPhysics(FighterState s, FighterState other)
        {
            if (s.mode != FighterMode.KO || s.offMat != GrappleRole.None || KoRagdoll.DebugOff)
            {
                if (doll != null) { doll.Dispose(); doll = null; }
                return false;
            }
            if (Replaying)
            {
                if (doll != null) { doll.Dispose(); doll = null; } // the replay rewinds; the fall is posed from what was kept
                if (koRec == null || koRec.Frames == 0) return false;
                koRec.Pose(s.modeTime);
                return true;
            }
            if (doll == null)
            {
                if (koRec != null && koRec.Frames > 1) { koRec.Pose(s.modeTime); return true; } // back from a replay: as it lay
                var push = new Vector3(Mathf.Sin(s.hitReactYaw), 0f, Mathf.Cos(s.hitReactYaw));
                float power = other != null ? Mathf.Clamp01(other.power + .35f) : .5f;
                doll = KoRagdoll.Start(animator, root, push, s.lastHitLevel == StrikeLevel.Head, CombatGeometry.Flat(s.vel) * .5f, power);
                if (doll == null) return false;
                koRec = new KoRecording(animator);
                koRec.Keep(0f);
                dollSimTime = s.modeTime;
            }
            // the fall runs on the fight's clock: still in the hit freeze, slow in slow motion
            float step = s.modeTime - dollSimTime; dollSimTime = s.modeTime;
            if (step > 0f) { doll.Tick(step, s.pos); koRec.Keep(s.modeTime); }
            return true;
        }

        /// <summary>A fall from another fight must not be posed (a reel from the record book).</summary>
        public void ForgetKo() { if (doll != null) doll.Dispose(); doll = null; koRec = null; }

        /// <summary>Build 016: a hurt lead leg (the low kicks land on it). Standing, the weight comes off it: the hips sit over the good
        /// leg and the body leans that way. Moving, the hips drop each time the hurt leg takes the weight. The feet stay planted
        /// (GroundFeet), so the knees do the bending.</summary>
        void Limp(FighterState s, float dt, float weight)
        {
            float hurt = Mathf.Clamp01((s.legDamage - 30f) / 50f) * weight;
            LimpNow = hurt;
            if (hurt < .01f || s.mode == FighterMode.Attack) return;
            float lead = s.LeadSide; // the lead leg's side in local x
            float speed = CombatGeometry.Flat(s.vel).magnitude;
            limpPhase += dt * Mathf.PI * 2f * Mathf.Lerp(.9f, 1.9f, Mathf.Clamp01(speed / 1.6f));
            float moving = Mathf.Clamp01(speed / .5f);
            float onHurt = Mathf.Max(0f, Mathf.Sin(limpPhase)); // half of each stride is on the hurt leg
            hips.position += root.right * (-lead) * hurt * .035f * (1f - .5f * moving)          // the weight on the good leg
                + Vector3.down * hurt * (.012f + moving * .045f * onHurt);                          // the dip on the hurt one
            Rot(spine, root.forward, lead * hurt * (5f + moving * 6f * onHurt));                   // the shoulders lean over the good leg
            if (head != null) Rot(head, root.forward, -lead * hurt * 3f);                           // and the head stays level
        }
        float limpPhase;
        /// <summary>Tests: how much the fighter limps now (0..1).</summary>
        public float LimpNow { get; private set; }

        /// <summary>0 = dry (fight start) .. 1 = soaked (late rounds, gassed). Raises skin smoothness for a sweat sheen.</summary>
        public void SetSweat(float wet)
        {
            wet = Mathf.Clamp01(wet);
            if (Mathf.Abs(wet - Wetness) < .005f && Wetness > 0) return;
            Wetness = wet;
            for (int i = 0; i < skinMats.Count; i++)
                if (skinMats[i] != null) skinMats[i].SetFloat("_Smoothness", Mathf.Clamp01(skinBase[i] * Mathf.Lerp(.84f, 1.28f, wet))); // Build 009: x1.0 at the first bell, x1.28 soaked
        }

        static bool Standing(FighterState s) =>
            s.mode == FighterMode.Neutral || s.mode == FighterMode.Attack || s.mode == FighterMode.Slip || s.mode == FighterMode.Check ||
            s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun;

        /// <summary>Lean the spine so the rendered head sits on the sim's head hurtbox (slips, ducks, level changes).</summary>
        void AimHead(FighterState s, float weight)
        {
            if (s.mode == FighterMode.Attack && s.move != null && s.move.Context != MoveContext.Stand) return;
            Vector3 want = CombatGeometry.HeadCenter(s);
            var posture = CombatGeometry.GetPosture(s);
            // the vertical part comes from the hips so the legs bend instead of the back folding
            float dip = Mathf.Clamp(posture.dip + s.air, -.1f, .5f); // Build 010: a leap has lifted the hips already (Render)
            hips.position += Vector3.down * dip * .55f * weight;
            Vector3 headNow = head.position;
            Vector3 pivot = spine.position;
            Vector3 a = headNow - pivot, b = want - pivot;
            if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f) return;
            float k = s.mode == FighterMode.Slip ? .9f : .45f;
            var q = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, b), k * weight);
            // split the bend between spine and chest so it reads as a torso lean, not a hinge
            var half = Quaternion.Slerp(Quaternion.identity, q, .5f);
            spine.rotation = half * spine.rotation;
            if (chest != spine) chest.rotation = half * chest.rotation;
        }

        /// <summary>Pull the striking limb onto the sim's strike path around the impact frames.</summary>
        void StrikeIk(FighterState s, FighterState o, float weight)
        {
            if (s.mode != FighterMode.Attack || s.move == null || s.move.Context != MoveContext.Stand || s.move.IsKick || IsProceduralPunch(s.move)) return;
            float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, rc = Mathf.Max(.001f, s.TotalTime - ae);
            float k;
            if (s.moveTime < su) k = CombatGeometry.Smooth((s.moveTime / su - .45f) / .55f);
            else if (s.moveTime < ae) k = 1;
            else k = 1 - CombatGeometry.Smooth((s.moveTime - ae) / (rc * .55f));
            if (k <= .001f) return;
            Vector3 tip = VisualStrikePoint(s, o, CombatGeometry.StrikeTip(s, s.moveTime));
            bool left = CombatGeometry.LimbSide(s, s.move.Limb) < 0;
            TwoBone(left ? uArmL : uArmR, left ? lArmL : lArmR, left ? handL : handR, tip, k * .85f * weight);
        }

        /// <summary>Build 007: the walker's arms and head over the walk clip (see <see cref="WalkAct"/>).</summary>
        void ApplyWalkAct()
        {
            Vector3 f = root.forward, r = root.right, u = Vector3.up;
            float arm = Measured.upperArm + Measured.foreArm;
            if (Act.tap > .001f)
            {
                Vector3 mid = (uArmL.position + uArmR.position) * .5f + f * (.50f * arm) - u * (.20f * arm);
                TwoBone(uArmL, lArmL, handL, mid - r * Act.tapGap, Act.tap);
                TwoBone(uArmR, lArmR, handR, mid + r * Act.tapGap, Act.tap);
            }
            RaiseFist(uArmL, lArmL, handL, -r, f, arm, Act.fistL);
            RaiseFist(uArmR, lArmR, handR, r, f, arm, Act.fistR);
            if (Mathf.Abs(Act.glance) > .1f)
            {
                if (neck != null) Rot(neck, u, Act.glance * .4f);
                Rot(head, u, Act.glance * (neck != null ? .6f : 1f));
            }
        }

        /// <summary>Swings a hanging arm up in two quarter turns, out in front and then overhead. One half turn from down to
        /// up has no defined axis, and the elbow would flip.</summary>
        static void RaiseFist(Transform upper, Transform lower, Transform hand, Vector3 side, Vector3 f, float arm, float w)
        {
            if (w <= .001f) return;
            Vector3 s = upper.position;
            Vector3 front = s + f * (.62f * arm) + side * (.14f * arm) + Vector3.up * (.05f * arm);
            Vector3 over = s + Vector3.up * (.80f * arm) + side * (.16f * arm) + f * (.10f * arm);
            float a = Mathf.Clamp01(w * 2f), b = Mathf.Clamp01(w * 2f - 1f);
            TwoBone(upper, lower, hand, Vector3.Lerp(hand.position, front, a), 1);
            if (b > 0) TwoBone(upper, lower, hand, Vector3.Lerp(front, over, b) + f * (.20f * arm * Mathf.Sin(b * Mathf.PI)), 1);
        }

        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, float w)
        {
            if (w <= 0) return;
            Vector3 aP = a.position, bP = b.position, cP = c.position;
            Vector3 t = Vector3.Lerp(cP, target, Mathf.Clamp01(w));
            float lab = (bP - aP).magnitude, lbc = (cP - bP).magnitude;
            if (lab < 1e-4f || lbc < 1e-4f) return;
            float lat = Mathf.Clamp((t - aP).magnitude, Mathf.Abs(lab - lbc) + .01f, lab + lbc - .002f);
            Vector3 ba = aP - bP, bc = cP - bP;
            float cur = Vector3.Angle(ba, bc);
            float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2 * lab * lbc), -1, 1)) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(bc, ba);
            if (axis.sqrMagnitude > 1e-8f) b.rotation = Quaternion.AngleAxis(cur - want, axis.normalized) * b.rotation;
            cP = c.position;
            Vector3 from = cP - aP, to = t - aP;
            if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f) a.rotation = Quaternion.FromToRotation(from, to) * a.rotation;
        }

        static void Aim(Transform bone, Transform child, Vector3 target)
        {
            Vector3 cur = child.position - bone.position, want = target - bone.position;
            if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
        }

        void ApplyProcedural(Pose p)
        {
            hips.position = p.pelvis;
            hips.rotation = p.pelvisRot * hipsRest;
            // Build 007: spread the bend over the spine (half) and the chest (the rest) so a lean reads as a curved back, not a plank
            Transform topBone = neck != null ? neck : head;
            if (chest != null && chest != spine)
            {
                Vector3 cur = topBone.position - spine.position, want = p.neck - spine.position;
                if (cur.sqrMagnitude > 1e-8f && want.sqrMagnitude > 1e-8f)
                    spine.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), .55f) * spine.rotation;
                Aim(chest, topBone, p.neck);
            }
            else Aim(spine, topBone, p.neck);
            if (chest != null)
            {
                Vector3 c = uArmR.position - uArmL.position, want = p.shoulderR - p.shoulderL;
                if (c.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f) chest.rotation = Quaternion.FromToRotation(c, want) * chest.rotation;
            }
            if (neck != null) Aim(neck, head, p.head - (p.headRot * Vector3.up) * .06f);
            head.rotation = p.headRot * headRest;
            AimLimb(uArmL, lArmL, handL, p.elbowL, p.handL);
            AimLimb(uArmR, lArmR, handR, p.elbowR, p.handR);
            AimLimb(uLegL, lLegL, footL, p.kneeL, p.ankleL);
            AimLimb(uLegR, lLegR, footR, p.kneeR, p.ankleR);
            footL.rotation = FootLook(p.footFwdL, p.footUpL) * footRestL;
            footR.rotation = FootLook(p.footFwdR, p.footUpR) * footRestR;
        }

        /// <summary>Build 008: the holds are posed against an average body, so on some pairs the choking forearm went through the other
        /// one's drawn neck and on others it closed a hand's width off it. Once the pose is drawn, this lays the forearm (elbow to wrist)
        /// on the throat side of his real neck, 7.5 to 11 cm from the middle of it at his size, and aims the arm again from the drawn
        /// shoulder with the drawn arm's lengths.</summary>
        /// <summary>For the hold labs: what the last choke pass found (null when it is off).</summary>
        public static bool NoteChokes;
        public string ChokeNote { get; private set; }

        void ChokeContact(FighterState s, FighterState o, FighterPoser poser, float w)
        {
            if (w <= .001f || o == null || poser == null || Opponent == null || !Opponent.Valid) return;
            Transform on = Opponent.Bone(HumanBodyBones.Neck), oh = Opponent.Bone(HumanBodyBones.Head);
            Vector3 t = poser.ChokeThroat;
            if (oh == null || t.sqrMagnitude < .5f) return;
            Vector3 mid = on != null ? (on.position + oh.position) * .5f : oh.position;
            bool right = s.holdSide >= 0;
            Transform u = right ? uArmR : uArmL, l = right ? lArmR : lArmL, h = right ? handR : handL;
            if (u == null || l == null || h == null) return;
            float U = Vector3.Distance(u.position, l.position), F = Vector3.Distance(l.position, h.position);
            float lo = .075f * o.Scale, hi = .11f * o.Scale;
            Vector3 handWas = h.position;
            for (int it = 0; it < 4; it++)
            {
                Vector3 e = l.position, seg = h.position - e;
                float k = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(mid - e, seg) / seg.sqrMagnitude) : 0f;
                Vector3 off = e + seg * k - mid;
                float front = Vector3.Dot(off, t);
                Vector3 lat = off - t * front;
                float f2 = Mathf.Clamp(front, lo, hi), latMax = Mathf.Sqrt(Mathf.Max(0f, hi * hi - f2 * f2));
                Vector3 want = t * f2 + (lat.magnitude > latMax ? lat.normalized * latMax : lat);
                Vector3 shift = (want - off) * w;
                if (NoteChokes && it == 0) { Vector3 miss = root.InverseTransformDirection(mid - poser.ChokeNeck); ChokeNote = $"guess off by ({miss.x * 100:0} right, {miss.y * 100:0} up, {miss.z * 100:0} ahead) cm; spine {Opponent.Measured.spine / Mathf.Max(.01f, o.Scale):0.00} neck {Opponent.Measured.neck / Mathf.Max(.01f, o.Scale):0.00} | "; }
                if (NoteChokes) ChokeNote = ChokeNote + (it == 0 ? "" : " | ") + $"it{it} front {front * 100:0} lat {lat.magnitude * 100:0} k {k:0.00} want {want.magnitude * 100:0} reach {(h.position + shift - u.position).magnitude / (U + F):0.00} w {w:0.00}";
                if (shift.sqrMagnitude < 1e-6f) break;
                Vector3 tip = h.position + shift, bend = e + shift;
                Vector3 elbow = FighterPoser.SolveIK(u.position, ref tip, U, F, bend - (u.position + tip) * .5f);
                AimLimb(u, l, h, elbow, tip);
            }
            // the other hand holds on to it (the clasp, the grip behind the head) and goes where it went
            Vector3 moved = h.position - handWas;
            Transform u2 = right ? uArmL : uArmR, l2 = right ? lArmL : lArmR, h2 = right ? handL : handR;
            if (moved.sqrMagnitude > 1e-6f && u2 != null && l2 != null && h2 != null)
            {
                float U2 = Vector3.Distance(u2.position, l2.position), F2 = Vector3.Distance(l2.position, h2.position);
                Vector3 tip2 = h2.position + moved, bend2 = l2.position + moved;
                Vector3 elbow2 = FighterPoser.SolveIK(u2.position, ref tip2, U2, F2, bend2 - (u2.position + tip2) * .5f);
                AimLimb(u2, l2, h2, elbow2, tip2);
            }
        }

        /// <summary>Point the upper bone at the solved elbow/knee, roll it so the joint bends as a hinge in the plane of the
        /// solved triangle (a plain aim can leave the forearm or shin bent sideways), then point the lower bone at the end.</summary>
        static void AimLimb(Transform upper, Transform lower, Transform end, Vector3 mid, Vector3 tip)
        {
            Aim(upper, lower, mid);
            Vector3 axis = lower.position - upper.position;
            if (axis.sqrMagnitude > 1e-8f)
            {
                axis.Normalize();
                Vector3 curBend = Vector3.ProjectOnPlane(end.position - lower.position, axis);
                Vector3 wantBend = Vector3.ProjectOnPlane(tip - lower.position, axis);
                float curLen = (end.position - lower.position).magnitude, wantLen = (tip - lower.position).magnitude;
                // only when both the clip's joint and the solved joint are clearly bent (a straight limb has no hinge plane)
                if (curBend.magnitude > curLen * .14f && wantBend.magnitude > wantLen * .14f)
                    upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(curBend, wantBend, axis), axis) * upper.rotation;
            }
            Aim(lower, end, tip);
        }

        static Quaternion FootLook(Vector3 fwd, Vector3 up)
        {
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            if (up.sqrMagnitude < 1e-6f || Vector3.Cross(fwd, up).sqrMagnitude < 1e-4f) up = Mathf.Abs(fwd.y) > .9f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(fwd, up);
        }

        public Transform Bone(HumanBodyBones b) => animator != null ? animator.GetBoneTransform(b) : null;
        /// <summary>Build 011: the model's own root (the face layer measures the head in its frame).</summary>
        public GameObject ModelRoot => instance;

        FighterGloves gloves;
        FighterHandPose hands;

        /// <summary>Build 006: folds the open hands into gloved fists (leather and strap colours from the roster). Build 010: the
        /// gloves have hands with finger bones, posed by <see cref="Hands"/>.</summary>
        public void PutOnGloves(Color leather, Color strap)
        {
            if (gloves == null || gloves.Attached) return;
            gloves.Attach(leather, strap);
            hands = gloves.Skinned ? new FighterHandPose(gloves, charKey) : null;
        }

        /// <summary>Build 010: the hand poses (null with Build 009's rigid gloves).</summary>
        public FighterHandPose Hands => hands;
        public FighterGloves Gloves => gloves;

        /// <summary>Build 010: a parry knocks the punch away with an open hand: the hand on the side the punch came in on.</summary>
        public void Parried(MoveDef m, FighterState puncher)
        {
            if (hands == null || m == null || puncher == null) return;
            float theirSide = m.Limb == Limb.LeadHand ? puncher.LeadSide : -puncher.LeadSide; // their left comes in on my right
            hands.Flash(theirSide < 0 ? 1 : 0, HandPose.Parry, .32f);
        }
        public void StrapColour(Color c) => gloves?.Strap(c);

        // ---- Build 007 created-fighter look
        string charKey = "";
        Vector3 bindHeadPos, bindHeadScale = Vector3.one, bindHipsPos, bindFwdW = Vector3.forward, bindUpW = Vector3.up;
        Quaternion bindHeadRot = Quaternion.identity;
        readonly List<Object> lookOwned = new List<Object>();
        public GameObject Hair { get; private set; }
        public bool ShortsPainted { get; private set; }

        /// <summary>Which of the bodies this is.</summary>
        public string Body => charKey;
        Texture bareSkin; Material skinMat;
        readonly List<Material> skinWears = new List<Material>(); // the materials that show the body's own texture

        /// <summary>The texture a body's skin comes with, as <see cref="FighterLook.Begin"/> wants it.</summary>
        public static Texture SkinOf(OctagonAnimLibrary.CharacterInfo character)
        {
            foreach (var r in character.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return m.GetTexture("_BaseMap");
            return null;
        }

        /// <summary>Hair and shorts for created and career fighters (bodies with a measured scalp and a shorts mask). A look that has been worked out
        /// already (<paramref name="ready"/>) is only put on; without one it is made here and now. Again for the next choice: the fighter stays,
        /// what they wear changes.</summary>
        public void ApplyLook(FighterDef def, FighterLook.Making ready = null)
        {
            if (!Valid || def == null) { ready?.Drop(); return; }
            if (bareSkin == null)
                foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r.name.StartsWith("Glove ")) continue; // Build 010: the gloves are skinned too; their leather is not the body's skin
                    foreach (var m in r.materials)
                    {
                        if (m == null || !m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null) continue;
                        if (bareSkin == null) { bareSkin = m.GetTexture("_BaseMap"); skinMat = m; }
                        if (m.GetTexture("_BaseMap") == bareSkin) skinWears.Add(m);
                    }
                }
            gloves?.SetSkin(FighterLook.FingerSkin(def.skinTone)); // Build 016
            if (ready == null) { ready = FighterLook.Begin(bareSkin, charKey, def); ready?.Work(); }
            if (Hair != null) { Hair.SetActive(false); OctagonUtil.Kill(Hair); Hair = null; }
            foreach (var m in skinWears) m.SetTexture("_BaseMap", bareSkin);
            foreach (var o in lookOwned) OctagonUtil.Kill(o);
            lookOwned.Clear();
            ShortsPainted = false;
            if (ready == null) return;
            var tex = ready.Finish();
            if (tex != null)
            {
                lookOwned.Add(tex);
                foreach (var m in skinWears) m.SetTexture("_BaseMap", tex);
                ShortsPainted = ready.Shorts;
            }
            Hair = FighterHair.Attach(ready.Hair, head, bindHeadPos, bindHeadRot, bindHeadScale, bindHipsPos, bindFwdW, bindUpW, skinMat, lookOwned);
        }
        public bool WearingGloves => gloves != null && gloves.Attached;

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            gloves?.Destroy();
            hands = null;
            foreach (var o in lookOwned) OctagonUtil.Kill(o);
            lookOwned.Clear();
            foreach (var m in skinMats) OctagonUtil.Kill(m);
            skinMats.Clear();
            if (instance != null) OctagonUtil.Kill(instance);
        }
    }

    /// <summary>One clip on one character, time set by the caller (ring card girl, menu poses, results celebrations).</summary>
    public sealed class SimpleClipPlayer
    {
        PlayableGraph graph;
        AnimationClipPlayable p;
        public readonly GameObject instance;
        public readonly Animator animator;
        public bool Valid => graph.IsValid();

        public SimpleClipPlayer(GameObject prefab, Transform parent, float scale)
        {
            instance = Object.Instantiate(prefab, parent);
            instance.transform.localScale = Vector3.one * scale;
            animator = instance.GetComponentInChildren<Animator>();
            if (animator == null) return;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
            graph = PlayableGraph.Create("Octagon simple clip");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        }

        /// <summary>Metres per second for a clip's ground pace of 1 (see <see cref="OctagonAnimLibrary.ClipInfo.groundPace"/>).</summary>
        public float PaceScale => animator != null ? animator.humanScale * instance.transform.lossyScale.y : 1f;

        public void Play(AnimationClip clip, double time, bool footIk = false)
        {
            if (!graph.IsValid() || clip == null) return;
            if (!p.IsValid() || p.GetAnimationClip() != clip)
            {
                if (p.IsValid()) p.Destroy();
                p = AnimationClipPlayable.Create(graph, clip);
                var output = graph.GetOutputCount() > 0 ? (AnimationPlayableOutput)graph.GetOutput(0) : AnimationPlayableOutput.Create(graph, "Clip", animator);
                output.SetSourcePlayable(p);
                p.SetApplyFootIK(footIk);
            }
            p.SetTime(time);
            graph.Evaluate(0);
        }

        /// <summary>Build 007: over the clip, both hands hold a card up by its lower edge above the head, turned as far toward a point (the
        /// camera) as the arms go.</summary>
        public void HoldUp(Transform card, float width, float height, Vector3 toward)
        {
            if (animator == null || card == null) return;
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            Transform head = B(HumanBodyBones.Head), armL = B(HumanBodyBones.LeftUpperArm), armR = B(HumanBodyBones.RightUpperArm);
            Transform foreL = B(HumanBodyBones.LeftLowerArm), foreR = B(HumanBodyBones.RightLowerArm), handL = B(HumanBodyBones.LeftHand), handR = B(HumanBodyBones.RightHand);
            if (head == null || armL == null || armR == null || foreL == null || foreR == null || handL == null || handR == null) return;
            float s = animator.humanScale * instance.transform.lossyScale.y;
            Vector3 up = Vector3.up, f = instance.transform.forward, r = instance.transform.right, to = CombatGeometry.Flat(toward - head.position);
            float turn = to.sqrMagnitude > .01f ? Mathf.Clamp(Vector3.SignedAngle(f, to, up), -62f, 62f) : 0f;
            Vector3 face = Quaternion.AngleAxis(turn, up) * f, across = CombatGeometry.RightOf(face);
            Vector3 edge = head.position + up * (.27f * s) + f * (.03f * s); // the lower edge of the card, just over the hair
            AnimatedFighterRig.TwoBonePole(armL, foreL, handL, edge - across * (width * .40f) - up * (.06f * s), armL.position - r * .6f + f * .2f, 1);
            AnimatedFighterRig.TwoBonePole(armR, foreR, handR, edge + across * (width * .40f) - up * (.06f * s), armR.position + r * .6f + f * .2f, 1);
            card.SetPositionAndRotation(edge + up * (height * .5f), Quaternion.LookRotation(-face, up));
        }

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (instance != null) OctagonUtil.Kill(instance);
        }
    }
}
