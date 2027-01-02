using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 005 fix: the owner's theme ("Holiday Havoc", instrumental) on the front end. It streams from
    /// Resources/Octagon/Audio/theme (Vorbis, see OctagonAudioImport), fades in on the title, menus and career screens,
    /// fades out for walkouts and fights, and pauses while silent so it costs nothing during a fight. It picks up where
    /// it left off when the menus come back.
    /// </summary>
    public sealed class MenuMusic
    {
        public const string ClipPath = "Octagon/Audio/theme";
        /// <summary>Music level on the menus (the fight effects have their own, <see cref="FightAudio.Master"/>).</summary>
        public const float MenuVolume = .5f;
        const float FadeIn = .35f, FadeOut = 1.1f; // volume per second

        readonly AudioSource src;
        bool started;
        public bool Muted;

        public MenuMusic(Transform parent)
        {
            var go = new GameObject("Menu music");
            go.transform.SetParent(parent, false);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0; src.volume = 0; src.priority = 0;
            src.clip = Resources.Load<AudioClip>(ClipPath);
        }

        public bool Available => src.clip != null;
        public float ClipLength => src.clip != null ? src.clip.length : 0;
        public float Volume => src.volume;
        /// <summary>True while the source is meant to be sounding (playing, not paused).</summary>
        public bool Active { get; private set; }

        /// <summary>Call every frame; <paramref name="menu"/> is true while a front-end screen shows.</summary>
        public void Update(bool menu, float dt)
        {
            if (src.clip == null) return;
            float target = menu && !Muted ? MenuVolume * SoundMix.Music : 0f; // Build 019: the MUSIC slider
            src.volume = Mathf.MoveTowards(src.volume, target, dt * (target > src.volume ? FadeIn : FadeOut));
            if (target > 0 && !Active)
            {
                if (started) src.UnPause(); else { src.Play(); started = true; }
                Active = true;
            }
            else if (target <= 0 && Active && src.volume <= 0)
            {
                src.Pause();
                Active = false;
            }
        }
    }
}
