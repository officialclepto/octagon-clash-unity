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
        Vector3 lastPos;
        bool hasLast;

        // ---- Build 004: physical reactions (additive springs over the clips), breathing, fatigue, daze, sweat
        Vector3 reactOff, reactVel;   // world tilt: direction the head is thrown, magnitude in radians
        float twistOff, twistVel;     // head/torso yaw snap from hooks and round kicks (radians, + = turn right)
        float foldOff, foldVel;       // body-shot crunch (radians)
        float chinOff, chinVel;       // head thrown back by uppercuts (radians)
        float breathPhase, wobbleT;
        readonly List<Material> skinMats = new List<Material>();
        readonly List<float> skinBase = new List<float>();
        /// <summary>Current size of the additive reaction (radians), for tests.</summary>
        public float ReactionAmount => reactOff.magnitude + Mathf.Abs(twistOff) + Mathf.Abs(foldOff) + Mathf.Abs(chinOff);
        public float Wetness { get; private set; }
        /// <summary>Presentation override (walkout taunts, celebrations): plays this clip at OverrideTime instead of the sim's choice.</summary>
        public string OverrideClip;
        public float OverrideTime;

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
            footRestL = inv * footL.rotation; footRestR = inv * footR.rotation;
            InitStrikes(); // reads the hand frames from the bind (T) pose, before any clip is evaluated
            Material skin = null;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.sharedMaterial != null) { skin = r.sharedMaterial; break; }
            gloves = new FighterGloves(animator, character.key, bindFwd, skin); // measured in the bind pose too
            Measure();
            if (!BuildGraph()) return;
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
                footLength = .24f
            };
        }

        // ------------------------------------------------------------------ graph
        // Mma_Idle keeps both hands near the chin; Fight_Idle (fallback) holds a long, extended lead hand
        static readonly string[] LocoNames = { "Mma_Idle", "Step_Forward", "Step_Backward", "Step_Left", "Step_Right" };
        static readonly HashSet<string> NotActions = new HashSet<string> { "Step_Forward", "Step_Backward", "Step_Left", "Step_Right", "Walking", "Walking_Backwards" };

        bool BuildGraph()
        {
            graph = PlayableGraph.Create("Octagon fighter " + instance.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Fighter", animator);

            loco = AnimationMixerPlayable.Create(graph, 10);
            for (int i = 0; i < 5; i++)
            {
                locoInfo[i] = lib.Clip(LocoNames[i]) ?? lib.Clip("Fight_Idle");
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
                    p.SetApplyFootIK(false);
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

        /// <summary>Windup maps onto [start, impact], the active frames hold the impact pose, recovery maps onto [impact, end].</summary>
        static float StrikeTime(FighterState s, OctagonAnimLibrary.ClipInfo c)
        {
            float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, tot = Mathf.Max(ae + .001f, s.TotalTime);
            if (s.moveTime < su) return Mathf.Lerp(c.start, c.impact, s.moveTime / su);
            if (s.moveTime < ae) return c.impact;
            return Mathf.Lerp(c.impact, c.end, (s.moveTime - ae) / (tot - ae));
        }

        static string StrikeClip(MoveDef m)
        {
            switch (m.Path)
            {
                case StrikePath.Straight: return m.Limb == Limb.LeadHand ? "Lead_Jab" : "Cross_Punch";
                case StrikePath.Hook: return "Hook";
                case StrikePath.Uppercut: return "Uppercut";
                case StrikePath.LowKick: return "Mma_Kick";
                case StrikePath.Roundhouse: return m.Level == StrikeLevel.Head ? "Roundhouse_Kick" : "Mma_Kick_2";
                case StrikePath.Knee: return "Clinch_Knee";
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
            if (s.mode != variantMode) { variantMode = s.mode; variantSeq++; }
            if (!string.IsNullOrEmpty(OverrideClip) && lib.Clip(OverrideClip) != null)
            {
                var oc = lib.Clip(OverrideClip);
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
                    string n = StrikeClip(s.move);
                    var c = n != null ? lib.Variant(n, s.moveInstance) : null;
                    if (c == null) { wantProc = 1; return default; }
                    var ch = Hold(s, c.name, StrikeTime(s, c), .07f, s.move.Limb);
                    return ch;
                }
                case FighterMode.Check:
                {
                    var c = lib.Clip("Knee_Kick_Lead");
                    if (c == null) return default;
                    float t = Mathf.Lerp(c.start, c.impact * .85f, Mathf.Clamp01(s.modeTime / .12f));
                    return Hold(s, "Knee_Kick_Lead", t, .06f, Limb.LeadLeg);
                }
                case FighterMode.Hitstun:
                {
                    bool body = s.lastHitLevel != StrikeLevel.Head;
                    if (s.daze > 70 && s.modeDuration > .5f) return Hold(s, "Stunned", s.modeTime + .2f, .12f);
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
                    var kc = lib.Variant(s.lastHitLevel == StrikeLevel.Body ? "Livershot_Knockdown" : "Knocked_Down", variantSeq);
                    if (kc == null) return default;
                    float t0 = Mathf.Max(0, kc.start - .1f);
                    return Hold(s, kc.name, t0 + s.modeTime * 1.1f, .08f);
                }
                case FighterMode.KO:
                {
                    var kc = lib.Variant("Knocked_Out", variantSeq);
                    if (kc == null) return default;
                    float t0 = Mathf.Max(0, kc.start - .1f); // the clip stands for 1.2 s before the fall
                    return Hold(s, kc.name, t0 + s.modeTime * 1.15f, .08f);
                }
                case FighterMode.GetUp:
                {
                    if (s.role == GrappleRole.Top) { var c = lib.Clip("Crouch_To_Stand"); return c == null ? default : Hold(s, c.name, Mathf.Lerp(c.length * .2f, c.length, s.modeTime / Mathf.Max(.01f, s.modeDuration)), .2f); }
                    var g = lib.Clip("Getting_Up");
                    if (g == null) return default;
                    return Hold(s, g.name, Mathf.Lerp(g.length * .45f, g.length, s.modeTime / Mathf.Max(.01f, s.modeDuration)), .2f);
                }
                case FighterMode.Shoot:
                {
                    var c = lib.Clip("Takedown_Attacker");
                    if (c == null) { wantProc = 1; return default; }
                    return Hold(s, c.name, Mathf.Lerp(0, c.length * .42f, s.modeTime / Mathf.Max(.01f, s.modeDuration)), .1f);
                }
                case FighterMode.Takedown:
                {
                    bool topRole = s.role == GrappleRole.Top;
                    var c = lib.Clip(topRole ? "Takedown_Attacker" : "Takedown_Victim");
                    if (c == null) { wantProc = 1; return default; }
                    float k = s.modeTime / Mathf.Max(.01f, s.modeDuration);
                    // tail of the takedown blends into the procedural ground pose
                    wantProc = Mathf.Clamp01((k - .7f) / .3f);
                    return Hold(s, c.name, Mathf.Lerp(c.length * (topRole ? .42f : .30f), c.length, k), .1f);
                }
                case FighterMode.Victory:
                {
                    var c = lib.Clip("Victory");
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
                    wantProc = 1;
                    return default;
            }
            return default; // Neutral, Slip, Blockstun: locomotion (+ guard overlay, + spine lean)
        }

        // ------------------------------------------------------------------ per frame
        public void Render(FighterState s, FighterState other, Pose proc, FighterPoser poser, float dt)
        {
            if (!Valid) return;
            Vector3 v = Vector3.zero;
            if (hasLast && dt > 1e-4f) v = (s.pos - lastPos) / dt;
            lastPos = s.pos; hasLast = true;
            if (v.magnitude > 8f) { v = Vector3.zero; haveLast = false; inertAge = 9; } // teleports (round reset, replay jumps)
            UpdateStrikeState(s, other, dt);
            if (s.mode != lastMode) { Inertialize(s.mode == FighterMode.Hitstun || s.mode == FighterMode.Blockstun ? .09f : .14f); lastMode = s.mode; }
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
            }
            else actionW = Mathf.MoveTowards(actionW, 0, dt / .14f);
            if (s.mode == FighterMode.Attack) lastMoveInstance = s.moveInstance;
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
            bool tight = s.mode == FighterMode.Neutral || s.mode == FighterMode.Blockstun || s.mode == FighterMode.Slip || strikeW > 0;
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

            // ---- procedural blend (clinch, ground, sprawl)
            procW = Mathf.MoveTowards(procW, wantProc, dt / .18f);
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

            float clipW = 1 - procW;
            if (clipW > .01f && Standing(s))
            {
                if (strikeW < 1) AimHead(s, clipW * (1 - strikeW));
                if (strikeW > 0) ApplyStrike(s, other, strikeW * clipW);
                StrikeIk(s, other, clipW);
                Condition(s, dt, clipW);
            }
            ApplyReactions(dt);
            ApplyInertialization(dt);
        }

        // ------------------------------------------------------------------ Build 004: reactions and condition
        /// <summary>Physical reaction to a hit or a block, layered over whatever clip is playing.
        /// dir: world direction the head is thrown; strength: peak bend (radians); twist: yaw snap (signed radians);
        /// fold: body-shot crunch; chin: head thrown back.</summary>
        public void React(Vector3 dir, float strength, float twist = 0, float fold = 0, float chin = 0)
        {
            const float Kick = 20f; // impulse → peak ≈ 0.05·v for the springs below
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (dir.sqrMagnitude > 1e-6f) reactVel += dir.normalized * strength * Kick;
            twistVel += twist * Kick; foldVel += fold * Kick; chinVel += chin * Kick;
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

        /// <summary>0 = dry (fight start) .. 1 = soaked (late rounds, gassed). Raises skin smoothness for a sweat sheen.</summary>
        public void SetSweat(float wet)
        {
            wet = Mathf.Clamp01(wet);
            if (Mathf.Abs(wet - Wetness) < .005f && Wetness > 0) return;
            Wetness = wet;
            for (int i = 0; i < skinMats.Count; i++)
                if (skinMats[i] != null) skinMats[i].SetFloat("_Smoothness", Mathf.Clamp01(skinBase[i] * Mathf.Lerp(.82f, 1.2f, wet)));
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
            float dip = Mathf.Clamp(posture.dip, -.1f, .5f);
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
            if (s.mode != FighterMode.Attack || s.move == null || s.move.Context != MoveContext.Stand || IsProceduralPunch(s.move)) return;
            float su = Mathf.Max(.001f, s.Startup), ae = s.ActiveEnd, rc = Mathf.Max(.001f, s.TotalTime - ae);
            float k;
            if (s.moveTime < su) k = CombatGeometry.Smooth((s.moveTime / su - .45f) / .55f);
            else if (s.moveTime < ae) k = 1;
            else k = 1 - CombatGeometry.Smooth((s.moveTime - ae) / (rc * .55f));
            if (k <= .001f) return;
            Vector3 tip = VisualStrikePoint(s, o, CombatGeometry.StrikeTip(s, s.moveTime));
            bool left = CombatGeometry.LimbSide(s, s.move.Limb) < 0;
            if (s.move.IsKick)
            {
                if (s.move.Path == StrikePath.Knee) return;
                TwoBone(left ? uLegL : uLegR, left ? lLegL : lLegR, left ? footL : footR, tip, k * .55f * weight);
            }
            else TwoBone(left ? uArmL : uArmR, left ? lArmL : lArmR, left ? handL : handR, tip, k * .85f * weight);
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
            Quaternion r = root.rotation;
            hips.position = p.pelvis;
            hips.rotation = p.pelvisRot * hipsRest;
            Aim(spine, neck != null ? neck : head, p.neck);
            if (chest != null)
            {
                Vector3 c = uArmR.position - uArmL.position, want = p.shoulderR - p.shoulderL;
                if (c.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f) chest.rotation = Quaternion.FromToRotation(c, want) * chest.rotation;
            }
            if (neck != null) Aim(neck, head, p.head - (p.headRot * Vector3.up) * .06f);
            head.rotation = p.headRot * headRest;
            Aim(uArmL, lArmL, p.elbowL); Aim(lArmL, handL, p.handL);
            Aim(uArmR, lArmR, p.elbowR); Aim(lArmR, handR, p.handR);
            Aim(uLegL, lLegL, p.kneeL); Aim(lLegL, footL, p.ankleL);
            Aim(uLegR, lLegR, p.kneeR); Aim(lLegR, footR, p.ankleR);
            footL.rotation = Quaternion.LookRotation(p.footFwdL, Vector3.up) * footRestL;
            footR.rotation = Quaternion.LookRotation(p.footFwdR, Vector3.up) * footRestR;
        }

        public Transform Bone(HumanBodyBones b) => animator != null ? animator.GetBoneTransform(b) : null;

        FighterGloves gloves;

        /// <summary>Build 006: folds the open hands into gloved fists (leather and strap colours from the roster).</summary>
        public void PutOnGloves(Color leather, Color strap) => gloves?.Attach(leather, strap);
        public bool WearingGloves => gloves != null && gloves.Attached;

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            gloves?.Destroy();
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

        public void Play(AnimationClip clip, double time)
        {
            if (!graph.IsValid() || clip == null) return;
            if (!p.IsValid() || p.GetAnimationClip() != clip)
            {
                if (p.IsValid()) p.Destroy();
                p = AnimationClipPlayable.Create(graph, clip);
                var output = graph.GetOutputCount() > 0 ? (AnimationPlayableOutput)graph.GetOutput(0) : AnimationPlayableOutput.Create(graph, "Clip", animator);
                output.SetSourcePlayable(p);
            }
            p.SetTime(time);
            graph.Evaluate(0);
        }

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (instance != null) OctagonUtil.Kill(instance);
        }
    }
}
