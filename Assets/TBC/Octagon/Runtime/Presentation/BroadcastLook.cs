using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TBC.Octagon
{
    /// <summary>
    /// TV-broadcast picture for the fight camera, all built from URP's own features (no extra packages):
    /// ACES tone mapping, bloom on the lighting rig and sweat highlights, a warm grade with cool shadows, vignette,
    /// film grain, camera anti-aliasing and depth of field for intros, replays and finishes. It also owns a
    /// camera-relative rim light (the back light every MMA broadcast uses to cut fighters out of a dark arena) and a
    /// one-off reflection capture of the lit arena so skin, gloves and the canvas pick up the rig.
    /// Big hits pulse chromatic aberration and lens distortion; finishes go slow, desaturated and shallow-focus.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // CaptureStills is CI-only and reset in a finally block
    public sealed class BroadcastLook
    {
        public const string ProfileResource = "Octagon/Look/BroadcastProfile";

        readonly Camera cam;
        readonly GameObject root;
        public readonly Volume volume;
        readonly VolumeProfile profile;
        readonly Tonemapping tone;
        readonly Bloom bloom;
        readonly ColorAdjustments color;
        readonly ShadowsMidtonesHighlights smh;
        readonly WhiteBalance white;
        readonly Vignette vignette;
        readonly ChromaticAberration chroma;
        readonly FilmGrain grain;
        readonly DepthOfField dof;
        readonly LensDistortion lens;
        readonly ScreenSpaceLensFlare flare;
        readonly MotionBlur blur;
        int cutFrames;
        /// <summary>CI stills: a one-off render has no valid motion history, so motion blur stays off.</summary>
        public static bool CaptureStills;
        /// <summary>Build 010, CI: depth of field on or off (the hand close-ups are half a metre from the lens).</summary>
        public bool DebugDepthOfField { get => dof.active; set => dof.active = value; }
        public bool FlareOn => flare.active && flare.intensity.value > 0;
        public bool MotionBlurOn => blur.active;
        public float MotionBlurAmount => blur.active ? blur.intensity.value : 0f;
        public readonly Light rim;
        /// <summary>Soft key from the camera side for close-ups (walkout, replay, finish); low in the broadcast shot.</summary>
        public readonly Light fill;
        public readonly ReflectionProbe probe;

        QualityPreset quality = QualityPreset.Quality;
        float hit, flash, finish, finishTarget, cine, baseVignette = .3f;
        int probeRender = -1;

        /// <summary>True once the arena reflection capture has finished.</summary>
        public bool ReflectionsReady => probe != null && probe.texture != null;
        public bool ProfileFromAsset { get; private set; }
        public float Cinematic => cine;
        public float Finish => finish;

        public BroadcastLook(Transform parent, Camera camera)
        {
            cam = camera;
            root = new GameObject("Broadcast look (post, rim, reflections)");
            root.transform.SetParent(parent, false);

            // the generated asset keeps every effect's shader variants in device builds; a runtime copy is mutated per frame. Copied effect by effect:
            // Instantiate(asset) shares the effects with the asset, so playing in the Editor changed the strengths the next phone build went by
            var asset = Resources.Load<VolumeProfile>(ProfileResource);
            ProfileFromAsset = asset != null;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Broadcast profile (runtime copy)";
            if (asset != null)
                foreach (var effect in asset.components)
                {
                    if (effect == null) continue;
                    var own = Object.Instantiate(effect); own.name = effect.name;
                    profile.components.Add(own);
                }
            volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50;
            volume.weight = 1;
            volume.sharedProfile = profile;

            tone = Get<Tonemapping>(); bloom = Get<Bloom>(); color = Get<ColorAdjustments>(); smh = Get<ShadowsMidtonesHighlights>();
            white = Get<WhiteBalance>(); vignette = Get<Vignette>(); chroma = Get<ChromaticAberration>(); grain = Get<FilmGrain>();
            dof = Get<DepthOfField>(); lens = Get<LensDistortion>();
            flare = Get<ScreenSpaceLensFlare>(); blur = Get<MotionBlur>();

            var rimGo = new GameObject("Broadcast rim light (follows camera)");
            rimGo.transform.SetParent(root.transform, false);
            rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.range = 9f; rim.spotAngle = 56f; rim.innerSpotAngle = 26f;
            rim.color = new Color(.74f, .84f, 1f);
            rim.intensity = 11f;
            rim.shadows = LightShadows.None;
            rim.renderMode = LightRenderMode.ForcePixel;

            var fillGo = new GameObject("Broadcast fill light (camera side)");
            fillGo.transform.SetParent(root.transform, false);
            fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Spot;
            fill.range = 8f; fill.spotAngle = 44f; fill.innerSpotAngle = 20f;
            fill.color = new Color(1f, .955f, .90f);
            fill.intensity = 0f;
            fill.shadows = LightShadows.None;
            fill.renderMode = LightRenderMode.ForcePixel;

            var probeGo = new GameObject("Arena reflection capture");
            probeGo.transform.SetParent(root.transform, false);
            probeGo.transform.position = new Vector3(0, 1.7f, 0);
            probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(44, 24, 44);
            probe.center = Vector3.zero;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = camera.backgroundColor;
            probe.nearClipPlane = .4f; probe.farClipPlane = 60f;
            probe.importance = 1;
            ApplyQuality(quality);
        }

        T Get<T>() where T : VolumeComponent
        {
            if (!profile.TryGet(out T c)) c = profile.Add<T>(false);
            c.active = true;
            return c;
        }

        /// <summary>Capture the lit arena once (call after the arena is built, before fighters spawn).</summary>
        public void CaptureReflections()
        {
            if (probe == null) return;
            probe.resolution = quality == QualityPreset.Quality ? 256 : 128;
            probeRender = probe.RenderProbe();
        }

        public bool ReflectionCaptureFinished => probe != null && probeRender >= 0 && probe.IsFinishedRendering(probeRender);

        public void ApplyQuality(QualityPreset q)
        {
            quality = q;
            bool hi = q == QualityPreset.Quality, mid = q == QualityPreset.Balanced, low = q == QualityPreset.Performance;

            tone.mode.Override(TonemappingMode.ACES);
            color.postExposure.Override(.55f);
            // Build 009 (the owner's reference picture): a white canvas and true skin tones; the warm filter made the canvas cream and
            // the skin orange. A little more contrast for deeper blacks.
            color.contrast.Override(BaseContrast);
            color.saturation.Override(BaseSaturation);
            color.colorFilter.Override(new Color(1f, .992f, .978f));
            white.temperature.Override(0f);
            white.tint.Override(0f);
            smh.shadows.Override(new Vector4(.93f, .98f, 1.09f, -.03f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.03f, 1.0f, .97f, .02f));

            baseVignette = low ? .24f : .30f;
            vignette.intensity.Override(baseVignette);
            vignette.smoothness.Override(.42f);
            vignette.color.Override(Color.black);
            vignette.rounded.Override(false);

            bloom.active = !low;
            bloom.threshold.Override(.95f);
            bloom.intensity.Override(hi ? .62f : .5f);
            bloom.scatter.Override(.64f);
            bloom.tint.Override(new Color(1f, .93f, .84f));
            bloom.highQualityFiltering.Override(hi);

            chroma.active = !low;
            chroma.intensity.Override(.04f);
            lens.active = !low;
            lens.intensity.Override(0f);

            grain.active = hi;
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(.12f);
            grain.response.Override(.8f);

            dof.active = !low;
            dof.mode.Override(hi ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Gaussian);
            dof.focalLength.Override(70f);
            dof.aperture.Override(16f);
            dof.bladeCount.Override(7);
            dof.bladeCurvature.Override(1f);
            dof.gaussianStart.Override(40f);
            dof.gaussianEnd.Override(60f);
            dof.gaussianMaxRadius.Override(1.2f);
            dof.highQualitySampling.Override(mid);

            // arena lights streak like a broadcast lens; strikes smear with object motion blur (Quality only: both cost on phones)
            flare.active = hi;
            flare.intensity.Override(hi ? .42f : 0f);
            flare.tintColor.Override(new Color(1f, .86f, .7f));
            flare.bloomMip.Override(1);
            flare.firstFlareIntensity.Override(.5f);
            flare.secondaryFlareIntensity.Override(.28f);
            flare.warpedFlareIntensity.Override(.22f);
            flare.vignetteEffect.Override(1f);
            flare.streaksIntensity.Override(.7f);
            flare.streaksLength.Override(.4f);
            flare.streaksOrientation.Override(0f);
            flare.streaksThreshold.Override(.3f);
            flare.resolution.Override(ScreenSpaceLensFlareResolution.Quarter);
            flare.chromaticAberrationIntensity.Override(.4f);
            blur.active = hi;
            blur.mode.Override(MotionBlurMode.CameraAndObjects);
            blur.quality.Override(MotionBlurQuality.Medium);
            blur.intensity.Override(0f);
            blur.clamp.Override(.03f);

            var ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null)
            {
                ucd.renderPostProcessing = true;
                ucd.antialiasing = low ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                ucd.antialiasingQuality = hi ? AntialiasingQuality.High : AntialiasingQuality.Medium;
                ucd.dithering = true;
            }
            cam.allowHDR = true;
            rim.intensity = low ? 7f : 11f;
            if (probe != null) probe.resolution = hi ? 256 : 128;
        }

        /// <summary>Clean hit: chromatic and lens punch scaled by damage (0..1).</summary>
        public void Hit(float strength) { hit = Mathf.Max(hit, Mathf.Clamp01(strength)); }
        /// <summary>Knockdown / KO flash (exposure spike).</summary>
        public void Flash(float amount) { flash = Mathf.Max(flash, amount * Comfort.FlashGain); } // Build 019: FLASHES: REDUCED
        /// <summary>Finish treatment: desaturate, heavier vignette, shallow focus (0 = off, 1 = full).</summary>
        public void SetFinish(float amount) { finishTarget = Mathf.Clamp01(amount); }
        /// <summary>Hard camera cut: no motion blur for two frames (the motion history spans the cut).</summary>
        public void CameraCut() { cutFrames = 2; }
        /// <summary>Build 010: the player is rocked (0..1): the picture darkens at the edges, loses its colour and swims with the pulse.</summary>
        public void Rocked(float amount) { rockedTarget = Mathf.Clamp01(amount); }
        float rockedTarget, rocked, rockClock;
        /// <summary>Build 019: the last round (0..1): the arena tightens up: a little more contrast, warmth and vignette, as a broadcast
        /// grades the championship rounds.</summary>
        public void FinalRound(bool on) { finalTarget = on ? 1f : 0f; }
        float finalTarget, finalRound;
        public float FinalRoundNow => finalRound;
        Vector3 lastFocusPoint;
        float lastAperture = 2.8f;

        /// <summary>The depth of field's focus for a lens at this point (the broadcast camera's own each frame; Build 014's SHARE lens
        /// stands further back and borrows it for its frame, then gives it back).</summary>
        public void FocusFrom(Vector3 eye, float aperture = -1f)
        {
            if (aperture > 0f) lastAperture = aperture;
            if (dof == null || !dof.active) return;
            float focus = Mathf.Max(.5f, Vector3.Distance(eye, lastFocusPoint));
            // Build 009: the broadcast shot, like the owner's reference picture: a long lens keeps the pair sharp and leaves the stands soft
            // (it was sharp to 40 m, and the crowd over the far fence was a row of hard cut-outs)
            if (dof.mode.value == DepthOfFieldMode.Bokeh)
            {
                dof.focusDistance.Override(focus);
                dof.aperture.Override(Mathf.Lerp(BroadcastStop, lastAperture, cine));
            }
            else
            {
                dof.gaussianStart.Override(Mathf.Lerp(focus + SoftFrom, focus + 1.2f, cine));
                dof.gaussianEnd.Override(Mathf.Lerp(focus + SoftFull, focus + 7f, cine));
            }
        }

        /// <summary>Tests: how rocked the picture is now.</summary>
        public float RockedNow => rocked;
        public float RockedTarget => rockedTarget; // Build 019: the warm-up lab

        /// <summary>Per frame. cinematic: intro, replay, menu and finish shots get shallow depth of field.</summary>
        /// <summary>aperture: the f-stop of the close-up shots (a low number melts everything but the face; the create-a-fighter
        /// stage keeps the whole figure sharp).</summary>
        public void Update(float dt, Vector3 focusPoint, bool cinematic, float aperture = 2.8f)
        {
            lastFocusPoint = focusPoint;
            hit = Mathf.MoveTowards(hit, 0, dt * 3.2f);
            flash = Mathf.MoveTowards(flash, 0, dt * 2.2f);
            finish = Mathf.MoveTowards(finish, finishTarget, dt * (finishTarget > finish ? 2.5f : .8f));
            cine = Mathf.MoveTowards(cine, cinematic || finish > .2f ? 1f : 0f, dt * 2.2f);
            rocked = Mathf.MoveTowards(rocked, rockedTarget, dt * (rockedTarget > rocked ? 4f : .9f));
            finalRound = Mathf.MoveTowards(finalRound, finalTarget, dt * .5f); // over two seconds, never a jump
            rockClock += dt;
            float pulse = rocked * (.55f + .45f * Mathf.Sin(rockClock * 7.4f)); // about 70 a minute, two beats in each

            color.postExposure.Override(.55f + flash * 1.4f);
            color.saturation.Override(BaseSaturation - finish * 14f - rocked * 22f + finalRound * 4f); // a little calmer in the finish, still warm (it was nearly black and white)
            color.contrast.Override(BaseContrast + finish * 6f + finalRound * 5f);
            vignette.intensity.Override(baseVignette + hit * .10f + finish * .10f + pulse * .20f + finalRound * .06f);
            vignette.color.Override(Color.Lerp(Color.black, new Color(.32f, .02f, .02f), rocked * .8f));
            if (chroma.active) chroma.intensity.Override(.04f + hit * .55f + finish * .12f + pulse * .35f);
            if (lens.active) lens.intensity.Override(-hit * .16f);
            if (cutFrames > 0) cutFrames--;
            if (blur.active) blur.intensity.Override(cutFrames > 0 || CaptureStills ? 0f : .3f + finish * .25f);
            if (flare.active) flare.intensity.Override(.42f + flash * .9f);

            FocusFrom(cam.transform.position, aperture);

            // back light: behind the fighters relative to the lens, at head height, aimed back toward the camera
            Vector3 away = CombatGeometry.Flat(focusPoint - cam.transform.position);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
            away.Normalize();
            Vector3 side = CombatGeometry.RightOf(away);
            rim.transform.position = new Vector3(focusPoint.x, 0, focusPoint.z) + away * 2.7f + side * .9f + Vector3.up * 2.15f;
            rim.transform.rotation = Quaternion.LookRotation(new Vector3(focusPoint.x, 1.25f, focusPoint.z) - rim.transform.position);
            // fill: above and to the right of the lens, aimed at the subject
            // (Build 009: in the fight on the side the key light does not come from, so both sides of a body have a shape)
            var ct = cam.transform;
            Vector3 sun = Key != null ? CombatGeometry.Flat(Key.transform.forward) : Vector3.zero;
            float close = cine * (1f - finish); // close-ups get a soft fill; a finish has two people to light, like the fight
            float beside = Mathf.Clamp(Vector3.Dot(ct.right, sun.normalized) * 3.2f, -1.7f, 1.7f);
            fill.transform.position = ct.position + ct.right * Mathf.Lerp(beside, .7f, close) + Vector3.up * .55f;
            Vector3 aim = focusPoint - fill.transform.position;
            if (aim.sqrMagnitude > 1e-4f) fill.transform.rotation = Quaternion.LookRotation(aim);
            // The arena's lights hang over the middle and the key light comes from one side: by the fence, or with the lens on the far side
            // of that light, the fighters were dark shapes. There the light beside the lens makes up for it (a little of it everywhere: faces under the rig are in their own shade).
            float shaded = sun.sqrMagnitude > 1e-4f ? Mathf.Clamp01(.55f - Vector3.Dot(sun.normalized, away)) : 0f;
            float edge = Mathf.InverseLerp(1.2f, 3.2f, CombatGeometry.Flat(focusPoint).magnitude);
            float want = Mathf.Clamp01(.38f + shaded * .6f + edge * .4f), reach = Mathf.Min(aim.sqrMagnitude, 49f);
            lift = cutFrames > 0 || dt <= 0 ? want : Mathf.MoveTowards(lift, want, dt * .9f); // no jump when the camera swings round
            fill.range = Mathf.Lerp(13f, 8f, close);
            fill.intensity = Mathf.Lerp(.5f + fillGain * lift * reach, 3.2f, close);
        }
        /// <summary>Build 009: in the broadcast shot the background starts to soften this far behind the focus and is fully soft this far
        /// behind it (the Gaussian blur of the BALANCED preset); the QUALITY preset's lens stops down to this f-number.</summary>
        public const float SoftFrom = 3f, SoftFull = 13f, BroadcastStop = 12f;
        /// <summary>Build 009: the grade's contrast (18 before) and saturation (12 before: next to the owner's reference picture the skin was orange).</summary>
        public const float BaseContrast = 23f, BaseSaturation = 2f;
        /// <summary>The arena's shadowed key light (the director sets it when the arena is built).</summary>
        public Light Key;
        /// <summary>How much light the lens side gets in the shade, per square metre of distance.</summary>
        public float fillGain = .8f;
        float lift;

        public void Dispose()
        {
            if (profile != null) { foreach (var own in profile.components) if (own != null) OctagonUtil.Kill(own); OctagonUtil.Kill(profile); }
            if (root != null) OctagonUtil.Kill(root);
        }
    }
}
