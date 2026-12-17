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

        public enum Shot { Broadcast, ReplayLow, ReplayHigh, ReplayShoulder, Intro, Menu }

        public FightCamera(Camera c) { cam = c; }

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
                    target = mid + perp * (side * (dist + 1.2f - shotTime * .6f)) + Vector3.up * (2.2f - shotTime * .3f);
                    break;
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

            bool cut = shot != Shot.Broadcast && shot != Shot.Menu && shotTime < .02f;
            if (!init || cut) { pos = target; look = targetLook; init = true; }
            float kp = 1f - Mathf.Exp(-(shot == Shot.Broadcast ? 4.5f : 2.5f) * dt), kl = 1f - Mathf.Exp(-8f * dt);
            pos = Vector3.Lerp(pos, target, kp);
            look = Vector3.Lerp(look, targetLook, kl);
            shake = Mathf.MoveTowards(shake, 0, dt * .5f);
            fovKick = Mathf.MoveTowards(fovKick, 0, dt * 18f);
            Vector3 jitter = shake > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 37f, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 41f) - .5f, 0) * shake : Vector3.zero;
            cam.transform.position = pos + cam.transform.rotation * jitter;
            cam.transform.rotation = Quaternion.LookRotation(look - pos);
            cam.fieldOfView = fov - fovKick;
        }
    }

    /// <summary>All sounds are synthesised at startup: original, small, no licensed samples.</summary>
    public sealed class FightAudio
    {
        const int Rate = 22050;
        readonly AudioSource[] pool = new AudioSource[8];
        readonly AudioSource crowd;
        int next;
        readonly AudioClip punch, heavy, block, whoosh, bell, thud, check;
        readonly List<AudioClip> clips = new List<AudioClip>();
        float crowdTarget = .10f;
        public bool Muted;

        public FightAudio(Transform parent)
        {
            var go = new GameObject("Fight audio");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < pool.Length; i++) { pool[i] = go.AddComponent<AudioSource>(); pool[i].playOnAwake = false; pool[i].spatialBlend = 0; }
            var rnd = new System.Random(7);
            punch = Make("punch", .13f, (t, n) => Mathf.Exp(-t * 38f) * (.55f * n(rnd) * Mathf.Exp(-t * 60f) + .8f * Mathf.Sin(2 * Mathf.PI * 95f * t * (1 - t * 2))));
            heavy = Make("heavy", .22f, (t, n) => Mathf.Exp(-t * 22f) * (.45f * n(rnd) * Mathf.Exp(-t * 40f) + .95f * Mathf.Sin(2 * Mathf.PI * 68f * t * (1 - t * 1.5f))));
            block = Make("block", .09f, (t, n) => Mathf.Exp(-t * 55f) * (.75f * n(rnd) + .25f * Mathf.Sin(2 * Mathf.PI * 240f * t)));
            check = Make("check", .14f, (t, n) => Mathf.Exp(-t * 35f) * (.5f * n(rnd) + .6f * Mathf.Sin(2 * Mathf.PI * 140f * t)));
            whoosh = Make("whoosh", .16f, (t, n) => Mathf.Sin(Mathf.PI * t / .16f) * .35f * n(rnd));
            thud = Make("thud", .40f, (t, n) => Mathf.Exp(-t * 9f) * (.35f * n(rnd) * Mathf.Exp(-t * 20f) + Mathf.Sin(2 * Mathf.PI * 52f * t)));
            bell = Make("bell", 1.8f, (t, n) => Mathf.Exp(-t * 2.2f) * (.55f * Mathf.Sin(2 * Mathf.PI * 880f * t) + .30f * Mathf.Sin(2 * Mathf.PI * 2420f * t) * Mathf.Exp(-t * 3f) + .18f * Mathf.Sin(2 * Mathf.PI * 4750f * t) * Mathf.Exp(-t * 6f)));
            var crowdClip = MakeCrowd(rnd);
            crowd = go.AddComponent<AudioSource>();
            crowd.clip = crowdClip; crowd.loop = true; crowd.volume = .1f; crowd.playOnAwake = false;
        }

        delegate float Gen(float t, System.Func<System.Random, float> noise);

        AudioClip Make(string name, float seconds, Gen g)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float lp = 0;
            System.Func<System.Random, float> noise = r => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * .35f; return lp * 2.2f; };
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(g(i / (float)Rate, noise), -1, 1);
            var clip = AudioClip.Create("Octagon " + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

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
            var clip = AudioClip.Create("Octagon crowd", n, 1, Rate, false);
            clip.SetData(data, 0);
            clips.Add(clip);
            return clip;
        }

        void Play(AudioClip c, float vol, float pitch = 1)
        {
            if (Muted || c == null) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.pitch = pitch * (.94f + Random.value * .12f); s.volume = vol; s.clip = c; s.Play();
        }

        public void StartCrowd() { if (!crowd.isPlaying && !Muted) crowd.Play(); }
        public void Roar(float amount) { crowdTarget = Mathf.Min(.55f, crowdTarget + amount); }

        public void Update(float dt)
        {
            crowdTarget = Mathf.MoveTowards(crowdTarget, .10f, dt * .08f);
            crowd.volume = Muted ? 0 : Mathf.MoveTowards(crowd.volume, crowdTarget, dt * .6f);
        }

        public void OnEvent(FightEvent e)
        {
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                    bool big = e.damage >= 8 || e.counter;
                    Play(big ? heavy : punch, big ? .95f : .75f, e.move != null && e.move.IsKick ? .85f : 1f);
                    if (big) Roar(.08f);
                    break;
                case FightEventType.Blocked: Play(block, .55f); break;
                case FightEventType.Checked: Play(check, .85f); Roar(.06f); break;
                case FightEventType.Whiff: case FightEventType.Evaded: case FightEventType.Feint: Play(whoosh, .35f); break;
                case FightEventType.TakedownLanded: case FightEventType.Sweep: Play(thud, .9f); Roar(.15f); break;
                case FightEventType.Knockdown: Play(heavy, 1f, .8f); Play(thud, .9f); Roar(.35f); break;
                case FightEventType.KO: case FightEventType.TKO: Play(heavy, 1f, .7f); Play(thud, 1f); Roar(.5f); break;
                case FightEventType.Bell: Play(bell, .7f); break;
                case FightEventType.ClinchStart: Play(block, .35f, .7f); break;
            }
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
