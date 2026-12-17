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
    /// Build 004: layered arena crowd (murmur bed + cheering band that swells with the action), crowd "ooh" reactions,
    /// separate head, body and kick impacts with stereo placement, a sub boom for walkouts and finishes.</summary>
    public sealed class FightAudio
    {
        const int Rate = 22050;
        readonly AudioSource[] pool = new AudioSource[12];
        readonly AudioSource crowd, cheer;
        int next;
        readonly AudioClip punch, heavy, body, kick, block, whoosh, bell, thud, check, ooh, boom;
        readonly List<AudioClip> clips = new List<AudioClip>();
        float crowdTarget = .10f, cheerTarget = .0f;
        public bool Muted;
        public float CheerLevel => cheer != null ? cheer.volume : 0;

        sealed class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public void BandPass(float f, float q)
            {
                float w = 2 * Mathf.PI * f / Rate, alpha = Mathf.Sin(w) / (2 * q), cs = Mathf.Cos(w), a0 = 1 + alpha;
                b0 = alpha / a0; b1 = 0; b2 = -alpha / a0; a1 = -2 * cs / a0; a2 = (1 - alpha) / a0;
            }
            public void LowPass(float f, float q)
            {
                float w = 2 * Mathf.PI * f / Rate, alpha = Mathf.Sin(w) / (2 * q), cs = Mathf.Cos(w), a0 = 1 + alpha;
                b0 = (1 - cs) * .5f / a0; b1 = (1 - cs) / a0; b2 = b0; a1 = -2 * cs / a0; a2 = (1 - alpha) / a0;
            }
            public float Run(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        }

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
            whoosh = Make("whoosh", .16f, (t, n) => Mathf.Sin(Mathf.PI * t / .16f) * .35f * n(rnd));
            thud = Make("thud", .40f, (t, n) => Mathf.Exp(-t * 9f) * (.35f * n(rnd) * Mathf.Exp(-t * 20f) + Mathf.Sin(2 * Mathf.PI * 52f * t)));
            boom = Make("boom", 1.6f, (t, n) => Mathf.Exp(-t * 2.4f) * (.9f * Mathf.Sin(2 * Mathf.PI * (52f - t * 14f) * t) + .25f * n(rnd) * Mathf.Exp(-t * 12f)));
            bell = Make("bell", 1.8f, (t, n) => Mathf.Exp(-t * 2.2f) * (.55f * Mathf.Sin(2 * Mathf.PI * 880f * t) + .30f * Mathf.Sin(2 * Mathf.PI * 2420f * t) * Mathf.Exp(-t * 3f) + .18f * Mathf.Sin(2 * Mathf.PI * 4750f * t) * Mathf.Exp(-t * 6f)));
            ooh = MakeOoh(rnd);
            crowd = go.AddComponent<AudioSource>();
            crowd.clip = MakeCrowd(rnd); crowd.loop = true; crowd.volume = .1f; crowd.playOnAwake = false;
            cheer = go.AddComponent<AudioSource>();
            cheer.clip = MakeCheer(rnd); cheer.loop = true; cheer.volume = 0f; cheer.playOnAwake = false;
        }

        delegate float Gen(float t, System.Func<System.Random, float> noise);

        AudioClip Make(string name, float seconds, Gen g)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float lp = 0;
            System.Func<System.Random, float> noise = r => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * .35f; return lp * 2.2f; };
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(g(i / (float)Rate, noise), -1, 1);
            return Store(name, data);
        }

        AudioClip Store(string name, float[] data)
        {
            var clip = AudioClip.Create("Octagon " + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

        /// <summary>Low murmur bed: filtered noise with slow swells (seamless loop).</summary>
        AudioClip MakeCrowd(System.Random r)
        {
            int n = Rate * 4;
            var data = new float[n];
            float a = 0, b = 0;
            for (int i = 0; i < n; i++)
            {
                float w = (float)r.NextDouble() * 2 - 1;
                a += (w - a) * .08f; b += (a - b) * .2f;
                float t = i / (float)Rate;
                float swell = .7f + .3f * Mathf.Sin(t * Mathf.PI * .5f) * Mathf.Sin(t * 2.3f);
                float edge = Mathf.Min(1, Mathf.Min(i, n - i) / (Rate * .25f));
                data[i] = b * 3.2f * swell * Mathf.Lerp(.6f, 1f, edge);
            }
            return Store("crowd", data);
        }

        /// <summary>Cheering band: many "voices" (noise through two vocal formant bands) with a fast flutter and slow swells.</summary>
        AudioClip MakeCheer(System.Random r)
        {
            int n = Rate * 6;
            var data = new float[n];
            var f1 = new Biquad(); f1.BandPass(780f, .9f);
            var f2 = new Biquad(); f2.BandPass(1650f, 1.1f);
            var f3 = new Biquad(); f3.BandPass(2900f, 1.6f);
            float flutter = 0, peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = (float)r.NextDouble() * 2 - 1;
                flutter += ((float)r.NextDouble() - flutter) * .004f; // crowd texture: thousands of voices drifting in and out
                float swell = .75f + .25f * Mathf.Sin(t * 2f * Mathf.PI / 6f) * Mathf.Sin(t * 1.7f + .4f);
                float v = (f1.Run(w) * 1.0f + f2.Run(w) * .7f + f3.Run(w) * .3f) * (.6f + flutter * .8f) * swell;
                data[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            int xf = Rate / 2; // crossfade the ends so the loop is seamless
            for (int i = 0; i < xf; i++) { float k = i / (float)xf; data[i] = data[i] * k + data[n - xf + i] * (1 - k); }
            System.Array.Resize(ref data, n - xf);
            for (int i = 0; i < data.Length; i++) data[i] = data[i] / peak * .8f;
            return Store("cheer", data);
        }

        /// <summary>Crowd reaction to a big shot: "ooh" that opens into "ah" (moving vowel formants on noise).</summary>
        AudioClip MakeOoh(System.Random r)
        {
            int n = Mathf.CeilToInt(1.5f * Rate);
            var data = new float[n];
            var a = new Biquad(); var b = new Biquad(); var c = new Biquad();
            float peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (i % 64 == 0)
                {
                    float k = Mathf.Clamp01(t / .9f);
                    a.BandPass(Mathf.Lerp(330f, 720f, k), 3.5f);
                    b.BandPass(Mathf.Lerp(880f, 1150f, k), 4f);
                    c.BandPass(2500f, 3f);
                }
                float w = (float)r.NextDouble() * 2 - 1;
                float env = Mathf.Clamp01(t / .28f) * Mathf.Clamp01((1.5f - t) / .7f);
                float v = (a.Run(w) + b.Run(w) * .6f + c.Run(w) * .15f) * env;
                data[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * .9f;
            return Store("ooh", data);
        }

        void Play(AudioClip c, float vol, float pitch = 1, float pan = 0)
        {
            if (Muted || c == null) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.pitch = pitch * (.94f + Random.value * .12f); s.volume = vol; s.clip = c; s.panStereo = Mathf.Clamp(pan, -.7f, .7f); s.Play();
        }

        public void StartCrowd()
        {
            if (Muted) return;
            if (!crowd.isPlaying) crowd.Play();
            if (!cheer.isPlaying) cheer.Play();
        }

        public void Roar(float amount) { crowdTarget = Mathf.Min(.55f, crowdTarget + amount); cheerTarget = Mathf.Min(.6f, cheerTarget + amount * 1.2f); }
        /// <summary>Walkout / finish sub boom.</summary>
        public void Boom(float vol = .9f) => Play(boom, vol, 1f);
        /// <summary>Stereo position of a world point on screen (-1 left .. 1 right).</summary>
        public static float Pan(Camera cam, Vector3 p) => cam != null ? Mathf.Clamp(cam.WorldToViewportPoint(p).x * 2f - 1f, -1f, 1f) * .6f : 0f;

        public void Update(float dt)
        {
            crowdTarget = Mathf.MoveTowards(crowdTarget, .10f, dt * .08f);
            cheerTarget = Mathf.MoveTowards(cheerTarget, .04f, dt * .09f);
            crowd.volume = Muted ? 0 : Mathf.MoveTowards(crowd.volume, crowdTarget, dt * .6f);
            cheer.volume = Muted ? 0 : Mathf.MoveTowards(cheer.volume, cheerTarget, dt * .8f);
        }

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
                    Play(c, big ? .95f : .75f, isKick ? .9f : 1f, pan);
                    if (big) { Roar(.08f); if (e.damage >= 11 || e.counter) Play(ooh, .32f, 1f, pan * .3f); }
                    break;
                }
                case FightEventType.Blocked: Play(block, .55f, 1, pan); break;
                case FightEventType.Checked: Play(check, .85f, 1, pan); Roar(.06f); break;
                case FightEventType.Whiff: case FightEventType.Evaded: case FightEventType.Feint: Play(whoosh, .35f, 1, pan); break;
                case FightEventType.TakedownLanded: case FightEventType.Sweep: Play(thud, .9f, 1, pan); Roar(.15f); Play(ooh, .28f, .95f); break;
                case FightEventType.Knockdown: Play(heavy, 1f, .8f, pan); Play(thud, .9f, 1, pan); Play(ooh, .5f, .9f); Roar(.35f); break;
                case FightEventType.KO: case FightEventType.TKO: Play(heavy, 1f, .7f, pan); Play(thud, 1f, 1, pan); Play(boom, .8f); Roar(.6f); break;
                case FightEventType.Bell: Play(bell, .7f); break;
                case FightEventType.ClinchStart: Play(block, .35f, .7f, pan); break;
            }
        }

        /// <summary>Clip name and RMS level for every synthesised sound (CI: none silent, none broken).</summary>
        public List<(string name, float rms)> Levels()
        {
            var list = new List<(string, float)>();
            foreach (var c in clips)
            {
                var d = new float[c.samples * c.channels];
                c.GetData(d, 0);
                double sum = 0; bool bad = false;
                foreach (var x in d) { if (float.IsNaN(x) || float.IsInfinity(x)) bad = true; sum += x * x; }
                list.Add((c.name, bad ? -1f : (float)System.Math.Sqrt(sum / System.Math.Max(1, d.Length))));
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
