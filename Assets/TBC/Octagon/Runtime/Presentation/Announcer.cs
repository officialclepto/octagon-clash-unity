using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the announcer's voice (and the referee's). Every line the game can say has an ID, listed with its words in
    /// Docs/Announcer-Script.md. A recording dropped into Assets/TBC/Octagon/Resources/Octagon/Voice/ as &lt;ID&gt;.wav (or .ogg / .mp3)
    /// is played whenever the game says that line; more takes of a line (&lt;ID&gt;_2, &lt;ID&gt;_3 ...) are used in turn. Until a line has a
    /// recording it is only shown as text, as before. A fighter's name is the line NAME_&lt;FIGHTER ID&gt; and is queued after the line
    /// that announces them, when there is a recording of it.
    /// </summary>
    public sealed class Announcer
    {
        public const string Folder = "Octagon/Voice/";

        // ---- the lines (see the script for the words)
        public const string RefInstructions = "REF_INSTRUCTIONS", RefFight = "REF_FIGHT", RefTime = "REF_TIME", RefStop = "REF_STOP";
        public const string MainEvent = "ANN_MAIN_EVENT", TitleFight = "ANN_TITLE_FIGHT", IntroRed = "ANN_INTRO_RED", IntroBlue = "ANN_INTRO_BLUE";
        public const string FinalRound = "ANN_FINAL_ROUND", TenSeconds = "ANN_TEN_SECONDS", EndOfRound = "ANN_END_OF_ROUND", FinalBell = "ANN_FINAL_BELL";
        public const string Knockdown = "ANN_DOWN_GOES", Rocked = "ANN_HURT", Takedown = "ANN_TAKEDOWN", SubAttempt = "ANN_SUB_ATTEMPT", Escape = "ANN_ESCAPE";
        public const string KO = "ANN_KO", FlashKO = "ANN_FLASH_KO", TKO = "ANN_TKO", Tap = "ANN_TAP";
        public const string DoctorCheck = "ANN_DOCTOR_CHECK", FightOn = "ANN_FIGHT_ON", DoctorStoppage = "ANN_DOCTOR_STOPPAGE";
        public const string WinnerKO = "ANN_WINNER_KO", WinnerTKO = "ANN_WINNER_TKO", WinnerSub = "ANN_WINNER_SUB", WinnerDoctor = "ANN_WINNER_DOCTOR";
        public const string WinnerUnanimous = "ANN_WINNER_UNANIMOUS", WinnerSplit = "ANN_WINNER_SPLIT", WinnerMajority = "ANN_WINNER_MAJORITY", Draw = "ANN_DRAW";
        public const string AndNew = "ANN_AND_NEW", AndStill = "ANN_AND_STILL", Highlights = "ANN_HIGHLIGHTS";
        // Build 017: the cage
        public const string CagePinned = "ANN_CAGE_PINNED", CageSlam = "ANN_CAGE_SLAM", CageReversal = "ANN_CAGE_REVERSAL", CageBack = "ANN_CAGE_BACK";

        /// <summary>Every line ID above with a round's (ROUND_1 .. ROUND_5): the CI checks the script lists them all.</summary>
        public static IEnumerable<string> AllLines()
        {
            foreach (var f in typeof(Announcer).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                if (f.IsLiteral && f.FieldType == typeof(string) && f.Name != nameof(Folder)) yield return (string)f.GetRawConstantValue();
            for (int n = 1; n <= 5; n++) yield return Round(n, 9);
        }

        readonly AudioSource source;
        readonly Dictionary<string, AudioClip[]> takes = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> turn = new Dictionary<string, int>();
        readonly Queue<AudioClip> queue = new Queue<AudioClip>();
        bool muted;
        public float Volume = 1f;
        /// <summary>Tests: the lines asked for, in order (the lines after a line too), with or without a recording.</summary>
        public readonly List<string> Said = new List<string>();
        public bool Speaking => source != null && source.isPlaying || queue.Count > 0;
        /// <summary>How many lines have a recording (the tester overlay, the CI).</summary>
        public int Recorded { get { int n = 0; foreach (var id in AllLines()) if (Has(id)) n++; return n; } }

        public bool Muted { get => muted; set { muted = value; if (value) Stop(); } }

        public Announcer(Transform parent)
        {
            var go = new GameObject("Announcer");
            go.transform.SetParent(parent, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 0; source.loop = false;
        }

        AudioClip[] Takes(string id)
        {
            if (takes.TryGetValue(id, out var t)) return t;
            var list = new List<AudioClip>();
            var first = Load(id);
            if (first != null) list.Add(first);
            for (int k = 2; k <= 9; k++)
            {
                var c = Load(id + "_" + k);
                if (c == null) break;
                list.Add(c);
            }
            t = list.ToArray();
            takes[id] = t;
            return t;
        }

        public bool Has(string id) => !string.IsNullOrEmpty(id) && Takes(id).Length > 0;

        /// <summary>Tests: recordings that stand in for the owner's (null: the Voice folder).</summary>
        public static System.Func<string, AudioClip> TestLoad;
        static AudioClip Load(string name) => TestLoad != null ? TestLoad(name) : Resources.Load<AudioClip>(Folder + name);
        /// <summary>The line playing now (null when nothing is).</summary>
        public string Playing => source != null && source.isPlaying && source.clip != null ? source.clip.name : null;
        /// <summary>Tests: the recording last put on (whether or not this machine can play sound).</summary>
        public string Current => source != null && source.clip != null ? source.clip.name : null;
        /// <summary>Tests: the recordings waiting their turn.</summary>
        public int Queued => queue.Count;

        AudioClip Pick(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var t = Takes(id);
            if (t.Length == 0) return null;
            turn.TryGetValue(id, out int k);
            turn[id] = k + 1;
            return t[k % t.Length];
        }

        /// <summary>Says a line now, over what was being said, then the lines after it (a name). True when there is a recording.</summary>
        public bool Say(string id, params string[] then)
        {
            if (string.IsNullOrEmpty(id)) return false;
            Said.Add(id);
            foreach (var n in then) if (!string.IsNullOrEmpty(n)) Said.Add(n);
            if (Said.Count > 200) Said.RemoveRange(0, 100);
            var clip = Pick(id);
            if (clip == null || muted) return clip != null;
            queue.Clear();
            source.Stop();
            source.clip = clip; source.volume = Volume * SoundMix.Voice; source.Play();
            foreach (var n in then) { var c = Pick(n); if (c != null) queue.Enqueue(c); }
            return true;
        }

        /// <summary>A line after whatever is being said (at once when nothing is). True when there is a recording.</summary>
        public bool After(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            Said.Add(id);
            var clip = Pick(id);
            if (clip == null || muted) return clip != null;
            if (Speaking) queue.Enqueue(clip);
            else { source.clip = clip; source.volume = Volume * SoundMix.Voice; source.Play(); }
            return true;
        }

        /// <summary>A line only when nothing is being said (the commentary of the fight never talks over itself).</summary>
        public bool Chime(string id, params string[] then) => !Speaking && Say(id, then);

        public void Stop() { queue.Clear(); if (source != null) source.Stop(); }

        /// <summary>Every frame: the next queued line once the last has finished.</summary>
        public void Update()
        {
            if (source == null || muted || source.isPlaying || queue.Count == 0) return;
            source.clip = queue.Dequeue(); source.volume = Volume * SoundMix.Voice; source.Play();
        }

        /// <summary>A fighter's name (NAME_CLEPTO ...).</summary>
        /// <summary>The line of a fighter's name, or null for a fighter the player made (a retired career's fighter in the roster): there can't
        /// be a recording of it, and the line before it plays on its own.</summary>
        public static string Name(FighterDef d) =>
            d == null || string.IsNullOrEmpty(d.id) || d.id.StartsWith(CareerLegends.Prefix, System.StringComparison.Ordinal) ? null : "NAME_" + d.id.ToUpperInvariant();
        /// <summary>"ROUND_2", or the final round's line.</summary>
        public static string Round(int n, int of) => n == of && n > 1 ? FinalRound : "ROUND_" + Mathf.Clamp(n, 1, 5);
    }
}
