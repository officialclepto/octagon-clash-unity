using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    public static class OctagonUtil
    {
        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material mat, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }
    }

    /// <summary>How a fighter is displayed. Order of preference: owner's model with a compatible Animator Controller,
    /// owner's humanoid model driven procedurally, then the labelled mannequin placeholder.</summary>
    public enum ViewMode { Mannequin, ImportedAnimator, ImportedProcedural, Animated }

    public sealed class FighterView
    {
        public readonly Transform root;
        public readonly FighterPoser poser;
        public ViewMode Mode { get; private set; }
        public string ModelNote { get; private set; } = "";
        /// <summary>Which of the fighter models this is ("" for the mannequin).</summary>
        public string ModelKey { get; private set; } = "";
        readonly MannequinRig mannequin;
        readonly HumanoidBinding binding;
        public readonly AnimatedFighterRig rig;

        /// <param name="look">A created fighter's look that has been worked out already; without it, it is made here.</param>
        public FighterView(Transform parent, FighterDef def, MaterialLibrary mats, bool shadows, FighterLook.Making look = null)
        {
            root = new GameObject("Fighter " + def.name).transform;
            root.SetParent(parent, false);
            // 1) owner's fighter model + Mixamo clips from the generated animation library
            var lib = OctagonAnimLibrary.Load();
            string key = def.model; // Build 008: Clepto has one look (the cap and the locs); the "chris" model is gone
            var ch = lib != null && lib.HasCoreClips ? lib.Character(key) : null;
            if (ch != null)
            {
                rig = new AnimatedFighterRig(lib, ch, root, def.height);
                if (rig.Valid)
                {
                    rig.PutOnGloves(def.gloves, def.shorts);
                    rig.ApplyLook(def, look); // Build 007: created-fighter hair and shorts
                    Mode = ViewMode.Animated;
                    ModelKey = key;
                    ModelNote = rig.Note;
                    poser = new FighterPoser(rig.Measured);
                    return;
                }
                ModelNote = rig.Note;
                rig.Destroy();
                rig = null;
            }
            else if (lib == null) ModelNote = "animation library not generated";
            look?.Drop();
            var prefab = string.IsNullOrEmpty(def.resource) ? null : Resources.Load<GameObject>(def.resource);
            float scale = def.height / 1.80f;
            if (prefab != null && rig == null)
            {
                binding = HumanoidBinding.Create(prefab, root);
                if (binding != null && binding.Valid)
                {
                    Mode = binding.AnimatorDriven ? ViewMode.ImportedAnimator : ViewMode.ImportedProcedural;
                    ModelNote = binding.Note;
                    poser = new FighterPoser(binding.Measured);
                    return;
                }
                ModelNote = binding != null ? binding.Note : "prefab has no humanoid Animator";
                binding?.Destroy();
                binding = null;
            }
            Mode = ViewMode.Mannequin;
            ModelNote = "placeholder mannequin (" + (string.IsNullOrEmpty(ModelNote) ? "no Resources/" + def.resource + ".prefab" : ModelNote) + ")";
            poser = new FighterPoser(Proportions.Default(scale));
            mannequin = new MannequinRig(root, def, mats, shadows);
        }

        FighterFace face;
        /// <summary>Build 011: the marks of the fight on the face (null until <see cref="PrepareFace"/>, and for a body without a face layer).</summary>
        public FighterFace Face => face;
        /// <summary>Build 011: the face layer for a fight, made before the first bell (a body's face is worked out once and shared).</summary>
        public void PrepareFace(MaterialLibrary mats)
        {
            if (face != null || rig == null || !rig.Valid || Mode != ViewMode.Animated) return;
            face = FighterFace.Make(rig, ModelKey, mats);
        }

        public void Render(FighterState view, FighterState other, GroundState ground, float dt)
        {
            face?.Update(view.face, dt); // Build 011
            root.position = view.pos;
            root.rotation = Quaternion.Euler(0, view.yaw * Mathf.Rad2Deg, 0);
            if (Mode == ViewMode.ImportedAnimator) { binding.DriveAnimator(view, dt); return; }
            poser.Update(view, other, ground, dt);
            if (Mode == ViewMode.Animated) { rig.Render(view, other, poser.pose, poser, dt); return; }
            if (Mode == ViewMode.ImportedProcedural) binding.ApplyPose(poser.pose, view);
            else mannequin.Apply(poser.pose);
        }

        /// <summary>Jump to a state: runs the pose blends out before the next frame is drawn, so a cut back in time doesn't show the
        /// fighters sliding from one pose into the other.</summary>
        public void Settle(FighterState view, FighterState other, GroundState ground)
        {
            poser.Snap();
            for (int k = 0; k < 10; k++) Render(view, other, ground, .04f);
        }

        /// <summary>The same fighter in another look (create-a-fighter).</summary>
        public void Relook(FighterDef def, FighterLook.Making look)
        {
            if (rig == null) { look?.Drop(); return; }
            rig.StrapColour(def.shorts);
            rig.ApplyLook(def, look);
        }

        public void SetVisible(bool v) => root.gameObject.SetActive(v);

        Renderer[] hideable;
        bool[] hideWasOn;
        bool hidden;
        public bool Hidden => hidden;
        /// <summary>Build 007: hide the fighter's renderers but keep the rig running (the blue corner waits backstage while
        /// the red corner walks out; deactivating the object would stop its animation graph). Showing again restores each
        /// renderer as it was (some are off on purpose).</summary>
        public void SetHidden(bool h)
        {
            if (h == hidden) return;
            hidden = h;
            if (h)
            {
                hideable = root.GetComponentsInChildren<Renderer>(true);
                hideWasOn = new bool[hideable.Length];
                for (int i = 0; i < hideable.Length; i++) { hideWasOn[i] = hideable[i].enabled; hideable[i].enabled = false; }
            }
            else if (hideable != null)
            {
                for (int i = 0; i < hideable.Length; i++) if (hideable[i] != null) hideable[i].enabled = hideWasOn[i];
                hideable = null;
            }
        }

        /// <summary>Physical hit/block reaction. Owner models get the spring layer; the fallback poser gets an impulse.</summary>
        public void React(Vector3 dir, float strength, float twist, float fold, float chin, Vector3 bend = default, Vector3 buckle = default)
        {
            if (rig != null) rig.React(dir, strength, twist, fold, chin, bend, buckle);
            poser?.AddImpulse(dir.normalized * strength * 1.4f + Vector3.up * chin * .3f);
        }

        public void SetSweat(float wet) => rig?.SetSweat(wet);
        /// <summary>Build 016: forget the knockout fall kept for the replays.</summary>
        public void ForgetKo() => rig?.ForgetKo();

        /// <summary>Walkout / celebration clip override (null clears). Only owner models with the clip respond.</summary>
        public void Override(string clip, float time) { if (rig != null) { rig.OverrideClip = clip; rig.OverrideTime = time; } }
        /// <summary>Build 007: plays the walk at this time with these arms. snap = already walking on the first frame of the shot.</summary>
        public void Walk(float time, AnimatedFighterRig.WalkAct act, bool snap)
        {
            if (rig == null) return;
            Override(AnimatedFighterRig.WalkClip, time);
            rig.Act = act;
            if (snap) rig.SnapOverride();
        }
        /// <summary>Build 007: stands relaxed, arms down. snap = already standing on the first frame. Build 015: idle = one of the
        /// owner's idles (AnimatedFighterRig.GestureIdle, CasualIdle) where this model has it.</summary>
        public void Stand(float time, bool snap, string idle = null)
        {
            if (rig == null) return;
            Override(idle != null && rig.HasClip(idle) ? idle : AnimatedFighterRig.StandClip, time);
            if (snap) rig.SnapOverride();
        }
        /// <summary>How fast this fighter has to move for the feet of a walk clip to grip the ground (0 = no clip body).</summary>
        public float WalkPace(OctagonAnimLibrary.ClipInfo walk) => rig != null && rig.Valid && walk != null ? walk.groundPace * rig.PaceScale : 0f;
        public void Destroy() { face?.Destroy(); face = null; rig?.Destroy(); binding?.Destroy(); OctagonUtil.Kill(root.gameObject); }
        public Transform Bone(HumanBodyBones b) => rig?.Bone(b);
    }

    /// <summary>Primitive mannequin with jointed segments positioned from the solved pose every frame.
    /// Explicitly a development placeholder; it exists so combat can be judged before final fighter art.</summary>
    public sealed class MannequinRig
    {
        sealed class Seg { public Transform t; public float radius; }
        readonly List<Transform> all = new List<Transform>();
        readonly Seg upperArmL, upperArmR, foreArmL, foreArmR, thighL, thighR, shinL, shinR, shortsL, shortsR, neck, inkL, inkR;
        readonly Transform torso, pelvis, head, gloveL, gloveR, footL, footR, beanie, beard;
        readonly List<Transform> locs = new List<Transform>();
        readonly List<Transform> locTips = new List<Transform>();
        readonly FighterDef def;

        public MannequinRig(Transform parent, FighterDef def, MaterialLibrary mats, bool shadows)
        {
            this.def = def;
            var holder = new GameObject("Mannequin (placeholder)").transform;
            holder.SetParent(parent, false);
            var skin = mats.Lit(def.skin, .38f);
            var shorts = mats.Lit(def.shorts, .2f);
            var gloves = mats.Lit(def.gloves, .45f);
            Transform P(PrimitiveType t, string n, Material m) { var go = OctagonUtil.Primitive(t, n, holder, m, shadows); all.Add(go.transform); return go.transform; }
            Seg S(string n, Material m, float r) => new Seg { t = P(PrimitiveType.Capsule, n, m), radius = r };

            float s = def.height / 1.8f;
            torso = P(PrimitiveType.Capsule, "Torso", skin);
            pelvis = P(PrimitiveType.Cube, "Shorts", shorts);
            head = P(PrimitiveType.Sphere, "Head", skin);
            neck = S("Neck", skin, .055f * s);
            upperArmL = S("Upper arm L", skin, .052f * s); upperArmR = S("Upper arm R", skin, .052f * s);
            foreArmL = S("Forearm L", skin, .045f * s); foreArmR = S("Forearm R", skin, .045f * s);
            thighL = S("Thigh L", skin, .075f * s); thighR = S("Thigh R", skin, .075f * s);
            shortsL = S("Shorts leg L", shorts, .085f * s); shortsR = S("Shorts leg R", shorts, .085f * s);
            shinL = S("Shin L", skin, .055f * s); shinR = S("Shin R", skin, .055f * s);
            gloveL = P(PrimitiveType.Sphere, "Glove L", gloves); gloveR = P(PrimitiveType.Sphere, "Glove R", gloves);
            footL = P(PrimitiveType.Cube, "Foot L", skin); footR = P(PrimitiveType.Cube, "Foot R", skin);
            if (def.cleptoLook)
            {
                // Clepto's identity cues (beanie, beard, blonde-tipped locs, arm ink) on the placeholder only.
                var dark = mats.Lit(new Color(.06f, .06f, .07f), .15f);
                var hair = mats.Lit(new Color(.09f, .07f, .05f), .2f);
                var blonde = mats.Lit(new Color(.86f, .70f, .38f), .25f);
                var ink = mats.Lit(new Color(def.skin.r * .55f, def.skin.g * .5f, def.skin.b * .55f), .3f);
                beanie = P(PrimitiveType.Sphere, "Beanie", dark);
                beard = P(PrimitiveType.Sphere, "Beard", hair);
                for (int i = 0; i < 8; i++)
                {
                    locs.Add(P(PrimitiveType.Capsule, "Loc", hair));
                    locTips.Add(P(PrimitiveType.Sphere, "Loc tip", blonde));
                }
                inkL = S("Ink L", ink, .057f * s); inkR = S("Ink R", ink, .057f * s);
            }
        }

        static void Place(Seg seg, Vector3 a, Vector3 b, float lengthFraction = 1f)
        {
            Vector3 d = b - a;
            float len = d.magnitude * lengthFraction;
            if (len < 1e-4f) { seg.t.localScale = Vector3.zero; return; }
            Vector3 dir = d.normalized;
            seg.t.position = a + dir * (len * .5f);
            seg.t.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            float r = seg.radius;
            seg.t.localScale = new Vector3(r * 2, Mathf.Max(len * .5f + r * .5f, r), r * 2);
        }

        public void Apply(Pose p)
        {
            float s = def.height / 1.8f;
            Vector3 chestUp = p.chestRot * Vector3.up;
            torso.position = Vector3.Lerp(p.pelvis, p.chest, .52f);
            torso.rotation = p.chestRot;
            torso.localScale = new Vector3(.36f * s, (p.chest - p.pelvis).magnitude * .62f, .23f * s);
            pelvis.position = p.pelvis + (p.pelvisRot * Vector3.up) * .02f;
            pelvis.rotation = p.pelvisRot;
            pelvis.localScale = new Vector3(.33f * s, .20f * s, .22f * s);
            head.position = p.head;
            head.rotation = p.headRot;
            head.localScale = new Vector3(.21f, .25f, .23f) * s;
            Place(neck, p.chest - chestUp * .02f, p.head);
            Place(upperArmL, p.shoulderL, p.elbowL); Place(upperArmR, p.shoulderR, p.elbowR);
            Place(foreArmL, p.elbowL, p.handL); Place(foreArmR, p.elbowR, p.handR);
            Place(thighL, p.hipL, p.kneeL); Place(thighR, p.hipR, p.kneeR);
            Place(shortsL, p.hipL, p.kneeL, .45f); Place(shortsR, p.hipR, p.kneeR, .45f);
            Place(shinL, p.kneeL, p.ankleL); Place(shinR, p.kneeR, p.ankleR);
            gloveL.position = p.handL; gloveR.position = p.handR;
            gloveL.localScale = gloveR.localScale = new Vector3(.105f, .10f, .12f) * s;
            gloveL.rotation = Quaternion.LookRotation((p.handL - p.elbowL).normalized + Vector3.up * .001f);
            gloveR.rotation = Quaternion.LookRotation((p.handR - p.elbowR).normalized + Vector3.up * .001f);
            Foot(footL, p.ankleL, p.footFwdL, s); Foot(footR, p.ankleR, p.footFwdR, s);
            if (beanie != null)
            {
                Vector3 hu = p.headRot * Vector3.up, hf = p.headRot * Vector3.forward, hr = p.headRot * Vector3.right;
                beanie.position = p.head + hu * .085f * s - hf * .01f;
                beanie.rotation = p.headRot;
                beanie.localScale = new Vector3(.225f, .15f, .24f) * s;
                beard.position = p.head - hu * .085f * s + hf * .075f * s;
                beard.rotation = p.headRot;
                beard.localScale = new Vector3(.16f, .11f, .10f) * s;
                for (int i = 0; i < locs.Count; i++)
                {
                    float ang = Mathf.Lerp(-110f, 110f, i / (float)(locs.Count - 1));
                    Vector3 around = Quaternion.AngleAxis(ang + 180f, hu) * hf;
                    Vector3 a = p.head + around * .10f * s + hu * .02f * s;
                    Vector3 b = a - chestUp * .20f * s + around * .03f * s;
                    var seg = new Seg { t = locs[i], radius = .016f * s };
                    Place(seg, a, b);
                    locTips[i].position = b;
                    locTips[i].localScale = Vector3.one * .036f * s;
                }
                Place(inkL, Vector3.Lerp(p.elbowL, p.handL, .1f), Vector3.Lerp(p.elbowL, p.handL, .62f));
                Place(inkR, Vector3.Lerp(p.elbowR, p.handR, .1f), Vector3.Lerp(p.elbowR, p.handR, .62f));
            }
        }

        static void Foot(Transform t, Vector3 ankle, Vector3 fwd, float s)
        {
            t.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            t.position = ankle + fwd * .06f * s - Vector3.up * .035f;
            t.localScale = new Vector3(.09f, .06f, .24f) * s;
        }
    }

    /// <summary>
    /// Binds an owner-provided prefab. Animator parameter hashes are looked up once (Build001 looked them up on
    /// every pose call). If the controller exposes the Build001 parameters the Animator plays the owner's clips;
    /// otherwise a humanoid avatar is driven by the procedural pose so the model can be judged in motion.
    /// </summary>
    public sealed class HumanoidBinding
    {
        public bool Valid { get; private set; }
        public bool AnimatorDriven { get; private set; }
        public string Note { get; private set; } = "";
        public Proportions Measured;
        GameObject instance;
        Animator animator;
        Transform root;
        Transform hips, spine, chest, neck, head, uArmL, lArmL, handL, uArmR, lArmR, handR, uLegL, lLegL, footL, uLegR, lLegR, footR;
        Quaternion hipsRest, headRest, footRestL, footRestR;
        int hSpeed, hAttack, hPhase, hGuard, hDown, hMoveX, hMoveY, hMode, hStance;
        bool pSpeed, pAttack, pPhase, pGuard, pDown, pMoveX, pMoveY, pMode, pStance;
        Vector3 lastPos;

        public static HumanoidBinding Create(GameObject prefab, Transform parent)
        {
            var b = new HumanoidBinding { root = parent };
            b.instance = Object.Instantiate(prefab, parent);
            b.instance.name = prefab.name + " (owner model)";
            b.instance.transform.localPosition = Vector3.zero;
            b.instance.transform.localRotation = Quaternion.identity;
            foreach (var c in b.instance.GetComponentsInChildren<Collider>()) c.enabled = false;
            b.animator = b.instance.GetComponentInChildren<Animator>();
            if (b.animator == null) { b.Note = "no Animator on prefab"; return b; }
            b.animator.applyRootMotion = false;
            b.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (b.animator.runtimeAnimatorController != null)
            {
                b.Cache("Speed", AnimatorControllerParameterType.Float, out b.hSpeed, out b.pSpeed);
                b.Cache("Attack", AnimatorControllerParameterType.Float, out b.hAttack, out b.pAttack);
                b.Cache("AttackPhase", AnimatorControllerParameterType.Float, out b.hPhase, out b.pPhase);
                b.Cache("Guard", AnimatorControllerParameterType.Bool, out b.hGuard, out b.pGuard);
                b.Cache("Down", AnimatorControllerParameterType.Bool, out b.hDown, out b.pDown);
                b.Cache("MoveX", AnimatorControllerParameterType.Float, out b.hMoveX, out b.pMoveX);
                b.Cache("MoveY", AnimatorControllerParameterType.Float, out b.hMoveY, out b.pMoveY);
                b.Cache("Mode", AnimatorControllerParameterType.Int, out b.hMode, out b.pMode);
                b.Cache("Stance", AnimatorControllerParameterType.Float, out b.hStance, out b.pStance);
                if (b.pAttack && b.pSpeed)
                {
                    b.AnimatorDriven = true; b.Valid = true;
                    b.Note = "owner Animator Controller (" + b.animator.runtimeAnimatorController.name + ")";
                    b.Measured = Proportions.Default();
                    return b;
                }
            }
            if (!b.animator.isHuman || b.animator.avatar == null) { b.Note = "Animator is not Humanoid and has no Build001 parameters"; return b; }
            b.BindBones();
            return b;
        }

        void Cache(string name, AnimatorControllerParameterType type, out int hash, out bool present)
        {
            hash = Animator.StringToHash(name); present = false;
            foreach (var p in animator.parameters) if (p.nameHash == hash && p.type == type) { present = true; break; }
        }

        void BindBones()
        {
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
            animator.enabled = false; // procedural mode owns the bones
            Quaternion inv = Quaternion.Inverse(root.rotation);
            hipsRest = inv * hips.rotation; headRest = inv * head.rotation;
            footRestL = inv * footL.rotation; footRestR = inv * footR.rotation;
            float handLen = Vector3.Distance(lArmL.position, handL.position) * .30f;
            Measured = new Proportions
            {
                upperArm = Vector3.Distance(uArmL.position, lArmL.position),
                foreArm = Vector3.Distance(lArmL.position, handL.position) + handLen,
                thigh = Vector3.Distance(uLegL.position, lLegL.position),
                shin = Vector3.Distance(lLegL.position, footL.position),
                shoulderHalf = Vector3.Distance(uArmL.position, uArmR.position) * .5f,
                hipHalf = Vector3.Distance(uLegL.position, uLegR.position) * .5f,
                pelvisHeight = hips.position.y - root.position.y,
                spine = ((uArmL.position + uArmR.position) * .5f).y - hips.position.y,
                neck = Mathf.Max(.06f, head.position.y - ((uArmL.position + uArmR.position) * .5f).y),
                footLength = .24f,
                hipDrop = Mathf.Max(0f, hips.position.y - (uLegL.position.y + uLegR.position.y) * .5f),
                ankle = Mathf.Clamp((footL.position.y + footR.position.y) * .5f - root.position.y, .02f, .16f)
            };
            if (Measured.pelvisHeight < .5f || Measured.pelvisHeight > 1.4f)
                Note = "model scale looks wrong (hips at " + Measured.pelvisHeight.ToString("0.00") + " m); calibrate to 1 unit = 1 m";
            else Note = "owner humanoid model, procedural pose (no compatible controller)";
            Valid = true;
        }

        static void Aim(Transform bone, Transform child, Vector3 target)
        {
            Vector3 cur = child.position - bone.position, want = target - bone.position;
            if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
        }

        public void ApplyPose(Pose p, FighterState s)
        {
            if (!Valid || AnimatorDriven) return;
            hips.position = p.pelvis;
            hips.rotation = p.pelvisRot * hipsRest;
            Aim(spine, neck != null ? neck : head, p.neck);
            if (chest != null)
            {
                Vector3 cur = uArmR.position - uArmL.position, want = p.shoulderR - p.shoulderL;
                if (cur.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f) chest.rotation = Quaternion.FromToRotation(cur, want) * chest.rotation;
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

        public void DriveAnimator(FighterState s, float dt)
        {
            Vector3 v = dt > 0 ? (s.pos - lastPos) / dt : Vector3.zero;
            lastPos = s.pos;
            int legacy = -1;
            if (s.mode == FighterMode.Attack && s.move != null)
            {
                switch (s.move.Path)
                {
                    case StrikePath.Straight: legacy = s.move.Limb == Limb.LeadHand ? 0 : 1; break;
                    case StrikePath.Hook: legacy = 2; break;
                    case StrikePath.Uppercut: legacy = 3; break;
                    default: legacy = s.move.IsKick ? 4 : 0; break;
                }
            }
            if (pSpeed) animator.SetFloat(hSpeed, Mathf.Clamp01(v.magnitude / 2f));
            if (pAttack) animator.SetFloat(hAttack, legacy);
            if (pPhase) animator.SetFloat(hPhase, s.MoveProgress);
            if (pGuard) animator.SetBool(hGuard, s.guard != GuardLevel.None || s.mode == FighterMode.Blockstun);
            if (pDown) animator.SetBool(hDown, s.IsDown || s.role == GrappleRole.Bottom);
            if (pMoveX) animator.SetFloat(hMoveX, Vector3.Dot(v, s.Right));
            if (pMoveY) animator.SetFloat(hMoveY, Vector3.Dot(v, s.Forward));
            if (pMode) animator.SetInteger(hMode, (int)s.mode);
            if (pStance) animator.SetFloat(hStance, s.stance == Stance.Orthodox ? 0 : 1);
        }

        public void Destroy() { if (instance != null) OctagonUtil.Kill(instance); }
    }
}
