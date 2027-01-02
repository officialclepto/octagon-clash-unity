using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 008: the crowd, from real recordings (Gregor Quendel, "Free Crowd Cheering Sounds", CC BY 4.0; the credit is in CREDITS.txt and on
    /// the credits screen). A low bed under the whole fight that warms up as the fight heats up, a cheer for a big shot, a bigger one for a
    /// knockdown, a roar for a knockout or a tap, and a chant that builds while someone is caught in a hold and through the walkouts.
    /// Quiet by design: the fight is in front, the crowd is the room it happens in. No synthesised noise (Build 005 took that out).
    /// </summary>
    public sealed class CrowdAudio
    {
        public const string Folder = "Octagon/Audio/Crowd/";
        /// <summary>The whole crowd, under the fight effects (<see cref="FightAudio.Master"/>).</summary>
        public const float Level = .34f;
        readonly AudioSource bed, chant;
        readonly AudioSource[] shots = new AudioSource[3];
        int nextShot;
        readonly AudioClip cheer, cheerBig, cheerSoft, roar;
        float heat, wait;
        // Build 016: an exchange: clean shots close together (both ways) lift the room more than the same shots spread out
        float flurryAt = -9f, clock; int flurry;
        public bool Muted;
        /// <summary>Training: the same room, a quieter crowd.</summary>
        public bool Calm;

        public CrowdAudio(Transform parent)
        {
            var go = new GameObject("Crowd audio");
            go.transform.SetParent(parent, false);
            AudioSource Source(bool loop)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0; s.volume = 0; s.priority = 64;
                return s;
            }
            bed = Source(true); chant = Source(true);
            for (int i = 0; i < shots.Length; i++) shots[i] = Source(false);
            bed.clip = Resources.Load<AudioClip>(Folder + "crowd_bed");
            chant.clip = Resources.Load<AudioClip>(Folder + "crowd_chant");
            cheer = Resources.Load<AudioClip>(Folder + "crowd_cheer");
            cheerBig = Resources.Load<AudioClip>(Folder + "crowd_cheer_big");
            cheerSoft = Resources.Load<AudioClip>(Folder + "crowd_cheer_soft");
            roar = Resources.Load<AudioClip>(Folder + "crowd_roar");
        }

        /// <summary>All six recordings are there (CI).</summary>
        public bool Available => bed.clip != null && chant.clip != null && cheer != null && cheerBig != null && cheerSoft != null && roar != null;
        /// <summary>How worked up they are, 0 .. 1: big moments add to it, and it cools over about twenty seconds.</summary>
        public float Heat => heat;
        public float BedVolume => bed.volume;
        public float ChantVolume => chant.volume;

        /// <summary>Every frame. <paramref name="live"/>: a fight or its walkout is on screen; <paramref name="hold"/>: someone is caught in a hold;
        /// <paramref name="paused"/>: the pause menu is up (the room goes on, further away).</summary>
        public void Update(float dt, bool live, bool hold, bool walkout, bool paused)
        {
            clock += dt; // Build 016
            heat = Mathf.MoveTowards(heat * Mathf.Exp(-dt / 7f), 0f, dt * .004f); // a big moment fades over several seconds, the way a room calms
            wait -= dt;
            bool on = live && !Muted;
            float bedTo = on ? (paused ? .35f : 1f) * (Calm ? .6f : 1f) * (.42f + .40f * heat) * Level * SoundMix.Crowd : 0f; // Build 019: the CROWD slider, under the announcer
            float chantTo = on && !paused && (hold || walkout) ? (hold ? .62f : .48f) * Level * SoundMix.Crowd : 0f;
            Fade(bed, bedTo, dt * Level * .9f);
            Fade(chant, chantTo, dt * Level * (chantTo > chant.volume ? .55f : 1.1f));
            if (!on) foreach (var s in shots) if (s.isPlaying) { s.volume = Mathf.MoveTowards(s.volume, 0f, dt * Level * 2f); if (s.volume <= 0f) s.Stop(); }
        }

        static void Fade(AudioSource s, float to, float step)
        {
            if (s.clip == null) return;
            s.volume = Mathf.MoveTowards(s.volume, to, step);
            if (s.volume > 0f && !s.isPlaying)
            {
                // a loop starts somewhere in the middle, so the same moment of the recording doesn't open every fight
                s.time = Random.value * s.clip.length * .9f;
                s.Play();
            }
            else if (s.volume <= 0f && s.isPlaying) s.Pause();
        }

        /// <summary>Build 017: a man stuck on the fence: the room comes up while he is pinned there (to about two thirds, over three seconds).</summary>
        public void Pressure(float dt) { if (heat < .62f) heat = Mathf.Min(.62f, heat + dt * .07f); }

        /// <summary>Build 017: a body slammed into the fence (k 0..1, how hard).</summary>
        public void FenceSlam(float k) { heat = Mathf.Clamp01(heat + .05f + .10f * k); if (k > .55f) Shot(cheerSoft, .45f + .2f * k); }

        /// <summary>The crowd answers what happens in the fight.</summary>
        public void OnEvent(FightEvent e)
        {
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                    if (e.damage >= 9f || e.counter) { heat += .14f; Shot(cheer, .62f); }
                    else heat += .02f;
                    // Build 016: four or more clean shots in two seconds is a war: the room comes up with it
                    flurry = clock - flurryAt < 2f ? flurry + 1 : 1; flurryAt = clock;
                    if (flurry == 4) { heat += .16f; Shot(cheer, .58f); }
                    break;
                case FightEventType.Callout when e.text != null && (e.text.EndsWith(" IS ROCKED!") || e.text == "THE LEG IS GONE!"):
                    heat += .20f; Shot(cheer, .66f); break; // Build 016: the room sees him hurt
                case FightEventType.Parry: heat += .04f; break;
                case FightEventType.ClinchReversal when e.text != null && e.text.Contains("SWITCHES"): heat += .14f; Shot(cheer, .58f); break; // Build 017
                case FightEventType.Callout when e.text == "TAKES HIS BACK ON THE FENCE!" || e.text == "PIVOTS OFF THE FENCE" || e.text == "WHIZZER! SHOT STUFFED": heat += .10f; Shot(cheerSoft, .52f); break;
                case FightEventType.Knockdown: heat += .35f; Shot(cheerBig, .80f, true); break;
                case FightEventType.KO: case FightEventType.TKO: case FightEventType.SubTap: heat = 1f; Shot(roar, .95f, true); break;
                case FightEventType.TakedownLanded: case FightEventType.Sweep: heat += .10f; Shot(cheerSoft, .55f); break;
                case FightEventType.SubAttempt: case FightEventType.BackTake: heat += .10f; Shot(cheerSoft, .50f); break;
                case FightEventType.SubEscape: heat += .16f; Shot(cheer, .60f); break;
            }
            heat = Mathf.Clamp01(heat);
        }

        void Shot(AudioClip c, float vol, bool force = false)
        {
            if (Muted || c == null || (wait > 0f && !force)) return;
            var s = shots[nextShot]; nextShot = (nextShot + 1) % shots.Length;
            s.Stop(); s.clip = c; s.volume = vol * (Calm ? .55f : 1f) * Level * SoundMix.Crowd; s.pitch = .97f + Random.value * .06f; s.Play();
            wait = force ? 2.5f : 1.6f; // one reaction at a time: a flurry is one cheer, not five
        }

        /// <summary>Right away to silence (back to the menus).</summary>
        public void Hush()
        {
            bed.volume = chant.volume = 0f; bed.Pause(); chant.Pause();
            foreach (var s in shots) s.Stop();
            heat = 0f;
        }
    }
}
