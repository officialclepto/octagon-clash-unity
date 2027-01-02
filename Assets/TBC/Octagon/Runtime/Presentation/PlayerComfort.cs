using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 019: the player's own sound mix. Four buses (music, hits, crowd, announcer), each in five steps from full to off, kept on the
    /// phone; the crowd and the music dip under the announcer so a call is never lost in the room. SOUND (mute) in Settings still silences
    /// everything at once. The four sound players multiply their own levels by these gains; at full volume nothing changes.
    /// </summary>
    public static class SoundMix
    {
        public enum Bus { Music, Hits, Crowd, Voice }
        public const int Steps = 4; // 4 = 100%, 0 = off
        static readonly string[] Keys = { "octagon.vol.music", "octagon.vol.hits", "octagon.vol.crowd", "octagon.vol.voice" };
        static readonly string[] Names = { "MUSIC", "HITS", "CROWD", "ANNOUNCER" };
        static readonly int[] step = { Steps, Steps, Steps, Steps };
        /// <summary>How far the crowd and the music dip while the announcer speaks (gain during a call).</summary>
        public const float DuckTo = .45f;
        static float duck = 1f;

        public static int Step(Bus b) => step[(int)b];
        /// <summary>Loudness as a gain. The steps follow the ear rather than the meter: 75% sounds like three quarters.</summary>
        public static float Gain(Bus b) { float k = step[(int)b] / (float)Steps; return k * k; }
        public static float Music => Gain(Bus.Music) * duck;
        public static float Hits => Gain(Bus.Hits);
        public static float Crowd => Gain(Bus.Crowd) * duck;
        public static float Voice => Gain(Bus.Voice);
        public static float Duck => duck;

        public static void Load()
        {
            for (int i = 0; i < Keys.Length; i++) step[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], Steps), 0, Steps);
            duck = 1f;
        }

        /// <summary>Next step down, from off back to full (a tap on the Settings line).</summary>
        public static void Next(Bus b)
        {
            int i = (int)b;
            step[i] = step[i] == 0 ? Steps : step[i] - 1;
            PlayerPrefs.SetInt(Keys[i], step[i]);
        }

        /// <summary>Tests: set a bus directly.</summary>
        public static void Set(Bus b, int s) { step[(int)b] = Mathf.Clamp(s, 0, Steps); PlayerPrefs.SetInt(Keys[(int)b], step[(int)b]); }

        public static string Label(Bus b) => Names[(int)b] + ": " + (step[(int)b] == 0 ? "OFF" : step[(int)b] * 25 + "%");

        /// <summary>Every frame: dip fast when a call starts (the first word must be heard), come back slowly when it ends.</summary>
        public static void UpdateDuck(bool speaking, float dt)
        {
            float to = speaking && Voice > 0f ? DuckTo : 1f;
            duck = Mathf.MoveTowards(duck, to, dt * (to < duck ? 4f : .45f)); // down in a blink, back up over about a second after he stops (a broadcast's release)
        }
    }

    /// <summary>
    /// Build 019: comfort settings. Screen shake (full, low, off), flashes (on, reduced), bigger text, and the corner coach's tips.
    /// Kept on the phone. Gameplay never changes with them: only how much the picture moves and flashes.
    /// </summary>
    public static class Comfort
    {
        public static int ShakeLevel;        // 0 full, 1 low, 2 off
        public static bool ReduceFlashes;
        public static bool LargeText;
        public static bool Tips = true;
        public static int CameraLevel = 1;   // 0 close, 1 normal, 2 wide (Build 019: on a phone the fighters are small in the normal shot)

        public static float ShakeGain => ShakeLevel == 0 ? 1f : ShakeLevel == 1 ? .4f : 0f;
        /// <summary>Full-screen flashes and exposure spikes: reduced to a third, and no crowd camera-flash storm.</summary>
        public static float FlashGain => ReduceFlashes ? .3f : 1f;
        /// <summary>How far the fight camera stands, against the normal shot. It still keeps heads and feet in the picture (the lens opens).</summary>
        public static float CameraScale => CameraLevel == 0 ? .80f : CameraLevel == 2 ? 1.14f : 1f;

        public static void Load()
        {
            ShakeLevel = Mathf.Clamp(PlayerPrefs.GetInt("octagon.shake", 0), 0, 2);
            ReduceFlashes = PlayerPrefs.GetInt("octagon.flashes", 0) == 1;
            LargeText = PlayerPrefs.GetInt("octagon.largetext", 0) == 1;
            Tips = PlayerPrefs.GetInt("octagon.tips", 1) == 1;
            CameraLevel = Mathf.Clamp(PlayerPrefs.GetInt("octagon.camera", 1), 0, 2);
        }

        public static void NextShake() { ShakeLevel = (ShakeLevel + 1) % 3; PlayerPrefs.SetInt("octagon.shake", ShakeLevel); }
        public static void ToggleFlashes() { ReduceFlashes = !ReduceFlashes; PlayerPrefs.SetInt("octagon.flashes", ReduceFlashes ? 1 : 0); }
        public static void ToggleLargeText() { LargeText = !LargeText; PlayerPrefs.SetInt("octagon.largetext", LargeText ? 1 : 0); }
        public static void NextCamera() { CameraLevel = (CameraLevel + 2) % 3; PlayerPrefs.SetInt("octagon.camera", CameraLevel); } // normal, close, wide
        public static void ToggleTips() { Tips = !Tips; PlayerPrefs.SetInt("octagon.tips", Tips ? 1 : 0); }

        public static string ShakeLabel => "SCREEN SHAKE: " + (ShakeLevel == 0 ? "FULL" : ShakeLevel == 1 ? "LOW" : "OFF");
        public static string FlashLabel => "FLASHES: " + (ReduceFlashes ? "REDUCED" : "ON");
        public static string TextLabel => "TEXT: " + (LargeText ? "LARGE" : "NORMAL");
        public static string TipsLabel => "COACH TIPS: " + (Tips ? "ON" : "OFF");
        public static string CameraLabel => "CAMERA: " + (CameraLevel == 0 ? "CLOSE" : CameraLevel == 2 ? "WIDE" : "NORMAL");
    }
}
