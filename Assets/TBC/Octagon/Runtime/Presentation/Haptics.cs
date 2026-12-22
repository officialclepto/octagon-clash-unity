using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace TBC.Octagon
{
    public enum HapticKind { None, Tick, Light, Medium, Heavy, Knockdown, Knockout, Bell, Win, Squeeze } // Build 008: Squeeze = a tap-out, a buzz that rises

    /// <summary>
    /// Vibration feedback. Android: VibrationEffect one-shots and waveforms with amplitude (API 26+), predefined click effects
    /// (API 29+), plain durations on older phones. iOS: UIImpactFeedbackGenerator / UINotificationFeedbackGenerator through
    /// Plugins/iOS/OctagonHaptics.mm, and a Core Haptics pattern for the squeeze of a tap-out (Build 008). Gamepads: motor rumble. Editor and desktop: recorded only (see <see cref="Last"/>).
    /// Settings: 2 = strong, 1 = light, 0 = off (PlayerPrefs "octagon.haptics").
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // reset by hand in ResetStatics (domain reload is off in this project)
    public static class Haptics
    {
        public static int Level = 2;
        /// <summary>The player is on a gamepad: rumble it as well.</summary>
        public static bool UseGamepad;
        public static HapticKind Last { get; private set; }
        public static int Count { get; private set; }
        static float lastAt = -10f, rumbleLeft, rumbleLow, rumbleHigh;
        static HapticKind lastKind;

        /// <summary>Domain reload is off (Enter Play Mode Options), so statics outlive a Play session in the editor. Without this,
        /// lastAt from a long session stayed ahead of the restarted Time.unscaledTime and throttled every buzz and rumble.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Level = 2; UseGamepad = false; Last = HapticKind.None; Count = 0;
            lastAt = -10f; rumbleLeft = rumbleLow = rumbleHigh = 0; lastKind = HapticKind.None;
        }

        /// <summary>What a fight event feels like for the player (index 0). Pure: the CI checks this table.</summary>
        public static HapticKind ForEvent(FightEventType type, int attacker, int defender, float damage, bool counter, int player = 0, MoveDef move = null)
        {
            bool mine = attacker == player, onMe = defender == player;
            switch (type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                {
                    // Build 010: every strike its own weight: a jab taps, a kick or a knee thumps, a flying knee, a superman punch or a
                    // spinning back fist lands as hard as there is
                    bool leg = move != null && move.IsKick, big = FightSim.IsSpecial(move);
                    bool jab = move != null && !leg && move.Path == StrikePath.Straight && CombatGeometry.IsLead(move.Limb);
                    if (onMe) return damage >= 10f || counter || big || leg && damage >= 6f ? HapticKind.Heavy : HapticKind.Medium;
                    if (mine)
                    {
                        if (big) return HapticKind.Heavy;
                        if (leg) return damage >= 7f ? HapticKind.Heavy : HapticKind.Medium;
                        if (jab && !counter) return HapticKind.Light;
                        return damage >= 12f ? HapticKind.Heavy : damage >= 7f || counter ? HapticKind.Medium : HapticKind.Light;
                    }
                    return HapticKind.None;
                }
                case FightEventType.Blocked: return onMe ? HapticKind.Tick : HapticKind.None;
                case FightEventType.Checked: return mine || onMe ? HapticKind.Medium : HapticKind.None;
                case FightEventType.Evaded: return onMe ? HapticKind.Tick : HapticKind.None;
                case FightEventType.Knockdown: return HapticKind.Knockdown;
                case FightEventType.KO:
                case FightEventType.TKO: return HapticKind.Knockout;
                case FightEventType.TakedownLanded:
                case FightEventType.Sweep: return mine || onMe ? HapticKind.Medium : HapticKind.None;
                case FightEventType.Sprawled: return mine || onMe ? HapticKind.Light : HapticKind.None;
                case FightEventType.Parry: return mine ? HapticKind.Medium : onMe ? HapticKind.Light : HapticKind.None; // attacker = who parried
                case FightEventType.PowerShot: return mine ? HapticKind.Light : HapticKind.None;
                case FightEventType.RoundStart:
                case FightEventType.RoundEnd: return HapticKind.Bell;
                case FightEventType.FightEnd: return attacker == player ? HapticKind.Win : HapticKind.None;
                // Build 008 holds: your tap in the gold clicks, the other one's ticks; a slip of yours ticks; the tap-out squeezes
                case FightEventType.SubAttempt: return mine || onMe ? HapticKind.Medium : HapticKind.None;
                case FightEventType.SubCrank:
                case FightEventType.SubDefend: return mine ? HapticKind.Light : onMe ? HapticKind.Tick : HapticKind.None;
                case FightEventType.SubSlip: return mine ? HapticKind.Tick : HapticKind.None;
                case FightEventType.SubEscape:
                case FightEventType.BackTake: return mine || onMe ? HapticKind.Medium : HapticKind.None;
                case FightEventType.SubTap: return HapticKind.Squeeze;
            }
            return HapticKind.None;
        }

        static int Rank(HapticKind k) => k == HapticKind.Knockout || k == HapticKind.Squeeze ? 6 : k == HapticKind.Knockdown ? 5 : k == HapticKind.Heavy ? 4 : k == HapticKind.Win || k == HapticKind.Bell ? 3 : k == HapticKind.Medium ? 2 : k == HapticKind.Light ? 1 : 0;

        public static void Play(HapticKind k)
        {
            if (k == HapticKind.None || Level <= 0) return;
            float now = Time.unscaledTime;
            // a burst of events in one tick: keep the strongest, never buzz more than ~20 times a second
            if (now >= lastAt && now - lastAt < .045f && Rank(k) <= Rank(lastKind)) return;
            lastAt = now; lastKind = k; Last = k; Count++;
            float s = Level >= 2 ? 1f : .55f;
            Device(k, s);
            if (UseGamepad) Rumble(k, s);
        }

        /// <summary>Gamepad rumble decay; call once a frame.</summary>
        public static void Update(float dt)
        {
            if (rumbleLeft <= 0) return;
            rumbleLeft -= dt;
            var g = Gamepad.current;
            if (g == null) { rumbleLeft = 0; return; }
            if (rumbleLeft <= 0) g.SetMotorSpeeds(0, 0);
            else g.SetMotorSpeeds(rumbleLow, rumbleHigh);
        }

        public static void Stop()
        {
            rumbleLeft = 0;
            if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0, 0);
        }

        static void Rumble(HapticKind k, float s)
        {
            float low, high, t;
            switch (k)
            {
                case HapticKind.Tick: low = 0; high = .25f; t = .04f; break;
                case HapticKind.Light: low = .1f; high = .35f; t = .06f; break;
                case HapticKind.Medium: low = .35f; high = .55f; t = .09f; break;
                case HapticKind.Heavy: low = .7f; high = .8f; t = .14f; break;
                case HapticKind.Knockdown: low = .9f; high = .9f; t = .35f; break;
                case HapticKind.Knockout: low = 1f; high = 1f; t = .6f; break;
                case HapticKind.Squeeze: low = .75f; high = .45f; t = 1.1f; break;
                default: low = .3f; high = .3f; t = .12f; break;
            }
            rumbleLow = low * s; rumbleHigh = high * s; rumbleLeft = t;
            Gamepad.current?.SetMotorSpeeds(rumbleLow, rumbleHigh);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static int sdk = -1;
        static bool amplitude;

        static bool InitAndroid()
        {
            if (sdk >= 0) return vibrator != null;
            sdk = 0;
            try
            {
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) sdk = ver.GetStatic<int>("SDK_INT");
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator != null && !vibrator.Call<bool>("hasVibrator")) vibrator = null;
                amplitude = vibrator != null && sdk >= 26 && vibrator.Call<bool>("hasAmplitudeControl");
            }
            catch (System.Exception e) { Debug.LogWarning("Octagon haptics: " + e.Message); vibrator = null; }
            if (vibrator == null && sdk < 0) Handheld.Vibrate(); // never runs; the reference makes Unity add the VIBRATE permission
            return vibrator != null;
        }

        static void OneShot(long ms, int amp)
        {
            if (sdk >= 26)
            {
                using (var ve = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var fx = ve.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude ? Mathf.Clamp(amp, 1, 255) : -1))
                    vibrator.Call("vibrate", fx);
            }
            else vibrator.Call("vibrate", ms);
        }

        static void Predefined(int effect, long fallbackMs, int fallbackAmp)
        {
            if (sdk >= 29)
            {
                using (var ve = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var fx = ve.CallStatic<AndroidJavaObject>("createPredefined", effect))
                    vibrator.Call("vibrate", fx);
            }
            else OneShot(fallbackMs, fallbackAmp);
        }

        static void Wave(long[] timings, int[] amps, float s)
        {
            if (sdk >= 26)
            {
                var a = new int[amps.Length];
                for (int i = 0; i < amps.Length; i++) a[i] = amps[i] == 0 ? 0 : amplitude ? Mathf.Clamp(Mathf.RoundToInt(amps[i] * s), 1, 255) : 255;
                using (var ve = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var fx = ve.CallStatic<AndroidJavaObject>("createWaveform", timings, a, -1))
                    vibrator.Call("vibrate", fx);
            }
            else vibrator.Call("vibrate", timings, -1);
        }

        static void Device(HapticKind k, float s)
        {
            if (!InitAndroid()) return;
            try
            {
                int A(float x) => Mathf.RoundToInt(255 * x * s);
                switch (k)
                {
                    case HapticKind.Tick: Predefined(2, 12, A(.35f)); break;          // EFFECT_TICK
                    case HapticKind.Light: Predefined(0, 18, A(.5f)); break;          // EFFECT_CLICK
                    case HapticKind.Medium: OneShot(28, A(.75f)); break;
                    case HapticKind.Heavy: Predefined(5, 45, A(1f)); break;           // EFFECT_HEAVY_CLICK
                    case HapticKind.Bell: Wave(new long[] { 0, 30, 70, 30 }, new[] { 0, 180, 0, 180 }, s); break;
                    case HapticKind.Knockdown: Wave(new long[] { 0, 90, 40, 140 }, new[] { 0, 255, 0, 200 }, s); break;
                    case HapticKind.Knockout: Wave(new long[] { 0, 140, 50, 110, 50, 320 }, new[] { 0, 255, 0, 220, 0, 160 }, s); break;
                    case HapticKind.Win: Wave(new long[] { 0, 40, 60, 40, 60, 90 }, new[] { 0, 160, 0, 200, 0, 255 }, s); break;
                    // a buzz that rises for two thirds of a second, then the three taps of the hand on the mat
                    case HapticKind.Squeeze: Wave(new long[] { 0, 110, 110, 110, 110, 110, 110, 90, 45, 90, 45, 90, 45 }, new[] { 0, 40, 70, 105, 145, 190, 235, 0, 255, 0, 255, 0, 255 }, s); break;
                }
            }
            catch (System.Exception e) { Debug.LogWarning("Octagon haptics: " + e.Message); vibrator = null; }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OctagonHaptics_Impact(int style, float intensity);
        [DllImport("__Internal")] static extern void OctagonHaptics_Notify(int type);
        [DllImport("__Internal")] static extern void OctagonHaptics_Selection();
        [DllImport("__Internal")] static extern void OctagonHaptics_Squeeze(float seconds, float peak);

        static void Device(HapticKind k, float s)
        {
            switch (k)
            {
                case HapticKind.Tick: OctagonHaptics_Selection(); break;
                case HapticKind.Light: OctagonHaptics_Impact(0, .7f * s); break;
                case HapticKind.Medium: OctagonHaptics_Impact(1, .85f * s); break;
                case HapticKind.Heavy: OctagonHaptics_Impact(2, 1f * s); break;
                case HapticKind.Bell: OctagonHaptics_Impact(3, .8f * s); break;               // rigid
                case HapticKind.Knockdown: OctagonHaptics_Notify(1); OctagonHaptics_Impact(2, s); break; // warning + heavy
                case HapticKind.Knockout: OctagonHaptics_Notify(2); OctagonHaptics_Impact(2, s); break;  // error + heavy
                case HapticKind.Win: OctagonHaptics_Notify(0); break;                          // success
                case HapticKind.Squeeze: OctagonHaptics_Squeeze(.75f, s); break;              // Core Haptics: a rising buzz, then three taps
            }
        }
#else
        static void Device(HapticKind k, float s) { }
#endif
    }
}
