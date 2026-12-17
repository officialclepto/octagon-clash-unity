using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Broadcast-style framing that stays on one side of the fighters, tightens for clinch and drops for the ground.</summary>
    public sealed class FightCamera
    {
        public readonly Camera cam;
        Vector3 look, pos;
        float side = 1, shake, fovKick;
        bool init;

        public enum Shot { Broadcast, ReplayLow, ReplayHigh, ReplayShoulder, Intro, Menu, WalkoutA, WalkoutB, Finish }
        float sway;

        public FightCamera(Camera c) { cam = c; }
        Shot lastShot = Shot.Broadcast;
        /// <summary>Hard cuts so far (tests).</summary>
        public int Cuts { get; private set; }
        /// <summary>The last Update jumped the camera (a cut or a snap).</summary>
        public bool JustCut { get; private set; }
        float lastShotTime;
        /// <summary>Where the shot is looking (depth-of-field focus).</summary>
        public Vector3 Focus => look;

        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }
        public void Punch(float fov) { fovKick = Mathf.Max(fovKick, fov); }
        public void Snap() { init = false; }

        public void Update(FighterState a, FighterState b, GroundState ground, float dt, Shot shot, float shotTime = 0)
        {
            Vector3 pa = a.pos, pb = b.pos;
            Vector3 mid = (pa + pb) * .5f;
            Vector3 axis = CombatGeometry.Flat(pb - pa);
            float sep = axis.magnitude;
            if (sep < .05f) axis = a.Forward; else axis /= sep;
            Vector3 perp = CombatGeometry.RightOf(axis);
            if (init)
            {
                float cur = Vector3.Dot(CombatGeometry.Flat(pos - mid), perp);
                if (Mathf.Abs(cur) > .4f) side = Mathf.Sign(cur);
            }
            else side = 1f; // fighter A (the player, left HUD bar) starts on screen-left

            bool grounded = ground != null || a.mode == FighterMode.Takedown || b.mode == FighterMode.Takedown;
            bool clinch = a.mode == FighterMode.Clinch;
            bool down = a.IsDown || b.IsDown;
            float dist = Mathf.Clamp(2.7f + sep * .85f, 2.9f, 5.2f);
            float height = 1.55f, lookY = 1.12f;
            if (clinch) { dist = 2.6f; height = 1.5f; }
            if (grounded) { dist = 2.8f; height = 1.85f; lookY = .38f; }
            if (down) { lookY = .7f; }

            Vector3 targetLook = mid + Vector3.up * lookY;
            Vector3 target = mid + perp * (side * dist) + Vector3.up * height - axis * .15f;
            float fov = 42f;
            switch (shot)
            {
                case Shot.Menu:
                {
                    float t = Time.realtimeSinceStartup * .12f;
                    target = new Vector3(Mathf.Sin(t) * 3.9f, 2.5f, Mathf.Cos(t) * 3.9f);
                    targetLook = new Vector3(0, .9f, 0);
                    fov = 46;
                    break;
                }
                case Shot.Intro:
                {
                    // crane sweep round both fighters while the referee brings them together
                    float k = CombatGeometry.Smooth(Mathf.Clamp01(shotTime / 1.8f));
                    Vector3 from = Quaternion.AngleAxis(-20f * side, Vector3.up) * (perp * side);
                    Vector3 dirTo = Vector3.Slerp(from, perp * side, k);
                    target = mid + dirTo * (dist + 1.5f - k * 1.5f) + Vector3.up * Mathf.Lerp(2.15f, height, k);
                    targetLook = mid + Vector3.up * Mathf.Lerp(1.25f, lookY, k);
                    fov = Mathf.Lerp(46f, 42f, k);
                    break;
                }
                case Shot.WalkoutA:
                case Shot.WalkoutB:
                {
                    // slow push-in on one fighter from in front, low and a little off-axis
                    var f = shot == Shot.WalkoutA ? a : b;
                    var o = shot == Shot.WalkoutA ? b : a;
                    Vector3 face = CombatGeometry.Flat(o.pos - f.pos).normalized;
                    if (face.sqrMagnitude < .5f) face = f.Forward;
                    Vector3 off = CombatGeometry.RightOf(face) * (shot == Shot.WalkoutA ? .55f : -.55f);
                    float k = Mathf.Clamp01(shotTime / 2.3f);
                    target = f.pos + face * Mathf.Lerp(2.3f, 1.55f, k) + off + Vector3.up * Mathf.Lerp(1.15f, 1.35f, k);
                    targetLook = f.pos + Vector3.up * 1.42f;
                    fov = 36;
                    break;
                }
                case Shot.Finish:
                {
                    // low orbit on the finish while it plays in slow motion
                    Vector3 dirTo = Quaternion.AngleAxis((25f + shotTime * 14f) * side, Vector3.up) * (perp * side);
                    target = mid + dirTo * 3.1f + Vector3.up * .55f;
                    targetLook = mid + Vector3.up * .95f;
                    fov = 40;
                    break;
                }
                case Shot.ReplayLow:
                    target = mid + perp * (side * 2.3f) + axis * .9f + Vector3.up * .55f;
                    targetLook = mid + Vector3.up * 1.05f; fov = 36;
                    break;
                case Shot.ReplayHigh:
                    target = mid - perp * (side * 2.6f) + Vector3.up * 3.3f;
                    targetLook = mid + Vector3.up * .6f; fov = 40;
                    break;
                case Shot.ReplayShoulder:
                    target = pa - axis * 1.25f + CombatGeometry.RightOf(axis) * .45f + Vector3.up * 1.7f;
                    targetLook = pb + Vector3.up * 1.2f; fov = 38;
                    break;
            }
            // Stay inside the fence (posts are at ~4.8 m): the camera works inside the octagon like a modern MMA broadcast rig.
            // When the fighters are near the fence the camera rises instead of backing out through the cage.
            const float MaxRadius = 4.0f;
            Vector3 flat = CombatGeometry.Flat(target);
            if (flat.magnitude > MaxRadius)
            {
                float excess = flat.magnitude - MaxRadius;
                target = flat.normalized * MaxRadius + Vector3.up * (target.y + Mathf.Min(excess * .55f, 1.4f));
            }
            target.y = Mathf.Max(.35f, target.y);

            // hard cut into every cinematic shot and whenever a shot restarts (frame-rate independent: the first frame of
            // a shot can already be 0.03 s in at 30 fps); the broadcast and menu cameras glide back instead
            bool restarted = shot == lastShot && shotTime + 1e-4f < lastShotTime;
            bool cut = shot != Shot.Broadcast && shot != Shot.Menu && (shot != lastShot || restarted);
            lastShot = shot; lastShotTime = shotTime;
            JustCut = !init || cut;
            if (!init || cut) { pos = target; look = targetLook; init = true; if (cut) Cuts++; }
            float kp = 1f - Mathf.Exp(-(shot == Shot.Broadcast ? 4.5f : 2.5f) * dt), kl = 1f - Mathf.Exp(-8f * dt);
            pos = Vector3.Lerp(pos, target, kp);
            look = Vector3.Lerp(look, targetLook, kl);
            shake = Mathf.MoveTowards(shake, 0, dt * .5f);
            fovKick = Mathf.MoveTowards(fovKick, 0, dt * 18f);
            Vector3 jitter = shake > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 37f, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 41f) - .5f, 0) * shake : Vector3.zero;
            // operator sway: a hand-held broadcast camera is never perfectly still (tiny, slow, never during the menu orbit)
            sway += dt;
            float op = shot == Shot.Menu ? 0f : 1f;
            Vector3 drift = new Vector3(Mathf.PerlinNoise(sway * .35f, 3.1f) - .5f, Mathf.PerlinNoise(7.7f, sway * .3f) - .5f, 0) * .045f * op;
            Vector3 aimDrift = new Vector3(Mathf.PerlinNoise(sway * .5f, 11f) - .5f, Mathf.PerlinNoise(13f, sway * .45f) - .5f, 0) * .03f * op;
            cam.transform.rotation = Quaternion.LookRotation(look + cam.transform.rotation * aimDrift - pos);
            cam.transform.position = pos + cam.transform.rotation * (jitter + drift);
            cam.fieldOfView = fov - fovKick;
        }
    }

    /// <summary>All sounds are synthesised at startup: original, small, no licensed samples.
    /// Build 005 fix: the noise beds (crowd murmur, cheering band, "ooh" reactions) and the whiff whoosh sounded like wind and
    /// were removed. Every clip is peak-normalised (the old ones clipped at full scale) and the whole mix sits lower
    /// (<see cref="Master"/>). The menu theme is <see cref="MenuMusic"/>.</summary>
    public sealed class FightAudio
    {
        const int Rate = 22050;
        /// <summary>Overall level of the fight sound effects.</summary>
        public const float Master = .6f;
        readonly AudioSource[] pool = new AudioSource[12];
        int next;
        readonly AudioClip punch, heavy, body, kick, block, bell, thud, check, boom;
        readonly List<AudioClip> clips = new List<AudioClip>();
        public bool Muted;

        public FightAudio(Transform parent)
        {
            var go = new GameObject("Fight audio");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < pool.Length; i++) { pool[i] = go.AddComponent<AudioSource>(); pool[i].playOnAwake = false; pool[i].spatialBlend = 0; }
            var rnd = new System.Random(7);
            punch = Make("punch", .13f, (t, n) => Mathf.Exp(-t * 38f) * (.55f * n(rnd) * Mathf.Exp(-t * 60f) + .8f * Mathf.Sin(2 * Mathf.PI * 95f * t * (1 - t * 2))));
            heavy = Make("heavy", .24f, (t, n) => Mathf.Exp(-t * 20f) * (.5f * n(rnd) * Mathf.Exp(-t * 45f) + .95f * Mathf.Sin(2 * Mathf.PI * 64f * t * (1 - t * 1.5f))));
            body = Make("body", .22f, (t, n) => Mathf.Exp(-t * 17f) * (.35f * n(rnd) * Mathf.Exp(-t * 30f) + 1.0f * Mathf.Sin(2 * Mathf.PI * 48f * t * (1 - t)) + .25f * Mathf.Sin(2 * Mathf.PI * 130f * t) * Mathf.Exp(-t * 40f)));
            kick = Make("kick", .2f, (t, n) => Mathf.Exp(-t * 26f) * (.9f * n(rnd) * Mathf.Exp(-t * 80f) + .7f * Mathf.Sin(2 * Mathf.PI * 82f * t * (1 - t * 2))));
            block = Make("block", .09f, (t, n) => Mathf.Exp(-t * 55f) * (.75f * n(rnd) + .25f * Mathf.Sin(2 * Mathf.PI * 240f * t)));
            check = Make("check", .14f, (t, n) => Mathf.Exp(-t * 35f) * (.5f * n(rnd) + .6f * Mathf.Sin(2 * Mathf.PI * 140f * t)));
            thud = Make("thud", .40f, (t, n) => Mathf.Exp(-t * 9f) * (.35f * n(rnd) * Mathf.Exp(-t * 20f) + Mathf.Sin(2 * Mathf.PI * 52f * t)));
            boom = Make("boom", 1.6f, (t, n) => Mathf.Exp(-t * 2.4f) * (.9f * Mathf.Sin(2 * Mathf.PI * (52f - t * 14f) * t) + .25f * n(rnd) * Mathf.Exp(-t * 12f)));
            bell = Make("bell", 1.8f, (t, n) => Mathf.Exp(-t * 2.2f) * (.55f * Mathf.Sin(2 * Mathf.PI * 880f * t) + .30f * Mathf.Sin(2 * Mathf.PI * 2420f * t) * Mathf.Exp(-t * 3f) + .18f * Mathf.Sin(2 * Mathf.PI * 4750f * t) * Mathf.Exp(-t * 6f)));
        }

        delegate float Gen(float t, System.Func<System.Random, float> noise);

        AudioClip Make(string name, float seconds, Gen g)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float lp = 0;
            System.Func<System.Random, float> noise = r => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * .35f; return lp * 2.2f; };
            for (int i = 0; i < n; i++) data[i] = g(i / (float)Rate, noise);
            return Store(name, data);
        }

        /// <summary>Peak-normalises to 0.9 (no clipped, distorted hits) and keeps the clip for <see cref="Levels"/>.</summary>
        AudioClip Store(string name, float[] data)
        {
            float peak = 1e-4f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float k = .9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
            var clip = AudioClip.Create("Octagon " + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

        void Play(AudioClip c, float vol, float pitch = 1, float pan = 0)
        {
            if (Muted || c == null) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.pitch = pitch * (.94f + Random.value * .12f); s.volume = vol * Master; s.clip = c; s.panStereo = Mathf.Clamp(pan, -.7f, .7f); s.Play();
        }

        /// <summary>Walkout / finish sub boom.</summary>
        public void Boom(float vol = .7f) => Play(boom, vol, 1f);
        /// <summary>Stereo position of a world point on screen (-1 left .. 1 right).</summary>
        public static float Pan(Camera cam, Vector3 p) => cam != null ? Mathf.Clamp(cam.WorldToViewportPoint(p).x * 2f - 1f, -1f, 1f) * .6f : 0f;

        public void OnEvent(FightEvent e, float pan = 0)
        {
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                {
                    bool big = e.damage >= 8 || e.counter;
                    bool isKick = e.move != null && e.move.IsKick;
                    bool toBody = e.move != null && e.move.Level == StrikeLevel.Body;
                    var c = isKick ? kick : toBody ? body : big ? heavy : punch;
                    Play(c, big ? .9f : .65f, isKick ? .9f : 1f, pan);
                    break;
                }
                case FightEventType.Blocked: Play(block, .45f, 1, pan); break;
                case FightEventType.Checked: Play(check, .7f, 1, pan); break;
                case FightEventType.TakedownLanded: case FightEventType.Sweep: Play(thud, .75f, 1, pan); break;
                case FightEventType.Knockdown: Play(heavy, .95f, .8f, pan); Play(thud, .75f, 1, pan); break;
                case FightEventType.KO: case FightEventType.TKO: Play(heavy, 1f, .7f, pan); Play(thud, .85f, 1, pan); Play(boom, .7f); break;
                case FightEventType.Bell: Play(bell, .6f); break;
                case FightEventType.ClinchStart: Play(block, .3f, .7f, pan); break;
            }
        }

        /// <summary>Clip name, RMS and peak for every synthesised sound (CI: none silent, broken or clipped).</summary>
        public List<(string name, float rms, float peak)> Levels()
        {
            var list = new List<(string, float, float)>();
            foreach (var c in clips)
            {
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                double sum = 0; bool bad = false; float peak = 0;
                foreach (var x in d) { if (float.IsNaN(x) || float.IsInfinity(x)) bad = true; sum += x * x; peak = Mathf.Max(peak, Mathf.Abs(x)); }
                list.Add((c.name, bad ? -1f : (float)System.Math.Sqrt(sum / System.Math.Max(1, d.Length)), peak));
            }
            return list;
        }

        public void Dispose() { foreach (var c in clips) OctagonUtil.Kill(c); }
    }

    /// <summary>Short additive flashes at contact points. Pooled; no permanent post effects.</summary>
    public sealed class ImpactFx
    {
        sealed class Flash { public Transform t; public Material m; public float age = 1, life, size; public Color c; }
        readonly List<Flash> pool = new List<Flash>();
        int next;

        public ImpactFx(Transform parent, MaterialLibrary mats)
        {
            for (int i = 0; i < 8; i++)
            {
                var m = mats.Get(MaterialLibrary.Kind.Additive, Color.white, 0, null);
                var flash = new Material(m);
                mats.Own(flash);
                var go = OctagonUtil.Primitive(PrimitiveType.Sphere, "Impact flash", parent, flash, false);
                go.SetActive(false);
                pool.Add(new Flash { t = go.transform, m = flash });
            }
        }

        public void Spawn(Vector3 p, float strength, Color c)
        {
            var f = pool[next]; next = (next + 1) % pool.Count;
            f.t.position = p; f.age = 0; f.life = .10f + strength * .06f; f.size = .10f + strength * .18f; f.c = c;
            f.t.gameObject.SetActive(true);
        }

        public void Update(float dt)
        {
            foreach (var f in pool)
            {
                if (f.age >= 1) continue;
                f.age += dt / f.life;
                if (f.age >= 1) { f.t.gameObject.SetActive(false); continue; }
                float k = 1 - f.age;
                f.t.localScale = Vector3.one * f.size * (.6f + f.age * .9f);
                var col = f.c * k; col.a = k;
                if (f.m.HasProperty("_BaseColor")) f.m.SetColor("_BaseColor", col);
            }
        }
    }
}
