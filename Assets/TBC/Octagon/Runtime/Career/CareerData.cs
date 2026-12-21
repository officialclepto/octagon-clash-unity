using System;
using UnityEngine;

namespace TBC.Octagon
{
    public enum CareerPhase { HouseEntry, House, Regional, Pro, Retired }
    public enum CareerAttr { Punching, HandSpeed, Kicking, KickSpeed, Footwork, Clinch, Takedowns, TakedownDefense, Ground, Cardio, Chin, Submissions } // Build 008: Submissions
    public enum CareerSession { Boxing, Kickboxing, Defense, Wrestling, JiuJitsu, Conditioning, Sparring, Recovery, Media, WeightCut }

    /// <summary>
    /// Static tables for career mode: attributes, styles, weight classes, training sessions, name pools.
    /// All names are invented; none is a real fighter. The owner's roster fighters join a division only in their own class.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // static tables are immutable
    public static class CareerData
    {
        public const int AttrCount = 12; // Build 008: 12 with SUBMISSIONS (saves with 11 are padded on load)
        public const int CreatePoints = 15, CreateMaxPerAttr = 10, MaxAttr = 99;

        public static readonly string[] AttrNames =
            { "PUNCHING", "HAND SPEED", "KICKING", "KICK SPEED", "FOOTWORK", "CLINCH", "TAKEDOWNS", "TAKEDOWN DEFENCE", "GROUND GAME", "CARDIO", "CHIN", "SUBMISSIONS" };
        public static readonly string[] AttrHelp =
        {
            "Punch damage", "How fast punches land", "Kick damage", "How fast kicks land", "Movement speed",
            "Wins clinch exchanges and trips", "Takedown success", "Sprawls and stuffs takedowns", "Top control, passes, sweeps and escapes",
            "Stamina recovery", "Resists head damage and knockdowns", "Armbars, chokes and the grip battle"
        };
        static readonly float[] Weights = { 1.2f, 1f, 1f, .8f, .9f, .7f, .9f, 1f, .9f, 1f, 1f, .8f };

        public static int Overall(int[] a)
        {
            if (a == null || a.Length < AttrCount) return 0;
            float s = 0, w = 0;
            for (int i = 0; i < AttrCount; i++) { s += a[i] * Weights[i]; w += Weights[i]; }
            return Mathf.RoundToInt(s / w);
        }

        // ---- weight classes
        public static readonly string[] MenClasses = { "Flyweight", "Bantamweight", "Featherweight", "Lightweight", "Welterweight", "Middleweight", "Light Heavyweight", "Heavyweight" };
        static readonly int[] MenLimits = { 125, 135, 145, 155, 170, 185, 205, 265 };
        public static readonly string[] WomenClasses = { "Strawweight", "Flyweight", "Bantamweight" };
        static readonly int[] WomenLimits = { 115, 125, 135 };
        public static string[] Classes(bool women) => women ? WomenClasses : MenClasses;
        public static int LimitLbs(string cls, bool women)
        {
            var names = Classes(women); var lim = women ? WomenLimits : MenLimits;
            for (int i = 0; i < names.Length; i++) if (string.Equals(names[i], cls, StringComparison.OrdinalIgnoreCase)) return lim[i];
            return 155;
        }
        public static string DivisionName(string cls, bool women) => (women ? "WOMEN'S " : "") + (cls ?? "").ToUpperInvariant();

        // ---- styles (starting attributes before the player's points)
        public static readonly string[] Styles = { "balanced", "boxer", "muaythai", "wrestler" };
        public static readonly string[] StyleNames = { "BALANCED", "BOXER", "MUAY THAI", "WRESTLER" };
        public static int[] Template(string style)
        {
            switch (style)
            {
                //                          PUN HSP KIC KSP FTW CLI TKD TDD GRD CAR CHN SUB
                case "boxer":    return new[] { 60, 58, 40, 42, 56, 44, 38, 46, 38, 54, 54, 34 };
                case "muaythai": return new[] { 52, 50, 60, 56, 48, 58, 40, 48, 40, 56, 52, 40 };
                case "wrestler": return new[] { 46, 46, 40, 42, 48, 54, 62, 60, 56, 58, 50, 50 };
                default:         return new[] { 52, 52, 50, 50, 52, 48, 46, 50, 46, 54, 52, 50 };
            }
        }

        // ---- bodies: the five create-a-fighter models from the Babylon build (generic, not real people)
        public static readonly string[] Bodies = { "cf_ath", "cf_lean", "cf_mid", "cf_heavy", "cf_fem" };
        public static readonly string[] BodyNames = { "ATHLETIC", "LEAN", "COMPACT", "HEAVY", "WOMEN'S DIVISION" };
        public static bool IsWomen(string model) => model == "cf_fem";
        public static float BodyHeight(string model)
        {
            switch (model)
            {
                case "cf_lean": return 1.80f;
                case "cf_heavy": return 1.78f;
                case "cf_mid": return 1.74f;
                case "cf_fem": return 1.68f;
                default: return 1.83f;
            }
        }

        // ---- invented name pools
        public static readonly string[] FirstNames =
        {
            "Marcus", "Dante", "Tyler", "Andre", "Luis", "Jake", "Kevin", "Omar", "Derek", "Nate", "Isaiah", "Cole", "Victor", "Rafael",
            "Malik", "Trey", "Gavin", "Jordan", "Eli", "Mateo", "Dominic", "Caleb", "Ty", "Brandon", "Darius", "Zane", "Hector", "Sean",
            "Mason", "Rico", "Abdul", "Kenji", "Lukas", "Mikael", "Desmond", "Austin", "Quentin", "Rory", "Tomas", "Wes"
        };
        public static readonly string[] WomenFirst =
        {
            "Aaliyah", "Maria", "Jess", "Tara", "Nina", "Keisha", "Sofia", "Hana", "Brooke", "Lena", "Camila", "Riley", "Dana", "Mia", "Zoe", "Erin"
        };
        public static readonly string[] LastNames =
        {
            "Reyes", "Walker", "Brooks", "Kowalski", "Okafor", "Duarte", "Mitchell", "Haddad", "Lindqvist", "Santana", "Petrov", "Coleman",
            "Novak", "Ortega", "Price", "Jensen", "Bauer", "Morales", "Hayes", "Kane", "Vasquez", "Gallagher", "Moreau", "Tanaka",
            "Delgado", "Whitfield", "Boone", "Archer", "Mendez", "Sokolov", "Abara", "Fischer", "Quinn", "Rowe", "Calloway", "Dunn"
        };
        public static readonly string[] Nicknames =
        {
            "The Hammer", "Blackout", "The Technician", "Ice Cold", "The Shark", "Bulldozer", "Hurricane", "The Surgeon", "Steel",
            "Pitbull", "Venom", "Cyclone", "The Professor", "Smooth", "Diesel", "Thunder", "The Mechanic", "Sniper", "Havoc",
            "The Reaper", "Lone Wolf", "Locksmith", "Anvil", "Riptide", "Juggernaut", "Grinder", "Atlas", "Nightshift", "Blaze", "Granite"
        };
        public static readonly string[] Hometowns =
        {
            "Port Huron, MI", "Detroit, MI", "Flint, MI", "Grand Rapids, MI", "Lansing, MI", "Saginaw, MI", "Ann Arbor, MI", "Toledo, OH",
            "Cleveland, OH", "Chicago, IL", "Milwaukee, WI", "Las Vegas, NV", "Phoenix, AZ", "Denver, CO", "Albuquerque, NM", "Houston, TX",
            "Miami, FL", "Atlanta, GA", "Philadelphia, PA", "Newark, NJ", "Brooklyn, NY", "Boston, MA", "San Diego, CA", "Sacramento, CA",
            "Portland, OR", "Seattle, WA", "Windsor, ON", "Sarnia, ON", "Toronto, ON", "Montreal, QC"
        };

        // ---- training sessions
        public sealed class SessionDef
        {
            public CareerSession id;
            public string name, desc;
            public CareerAttr[] attrs = Array.Empty<CareerAttr>();
            public float[] xp = Array.Empty<float>();
            public float fatigue, injury;
            public TrainingDrill drill;   // None = quick only
            public bool contact;          // not allowed while injured
        }

        static SessionDef S(CareerSession id, string name, string desc, float fatigue, float injury, TrainingDrill drill, bool contact, params (CareerAttr, float)[] gains)
        {
            var d = new SessionDef { id = id, name = name, desc = desc, fatigue = fatigue, injury = injury, drill = drill, contact = contact };
            d.attrs = new CareerAttr[gains.Length]; d.xp = new float[gains.Length];
            for (int i = 0; i < gains.Length; i++) { d.attrs[i] = gains[i].Item1; d.xp[i] = gains[i].Item2; }
            return d;
        }

        public static readonly SessionDef[] Sessions =
        {
            S(CareerSession.Boxing, "BOXING PADS", "Combinations on the pads: punch power and hand speed", 11, .02f, TrainingDrill.Pads, false,
                (CareerAttr.Punching, 70), (CareerAttr.HandSpeed, 60), (CareerAttr.Footwork, 22)),
            S(CareerSession.Kickboxing, "KICKBOXING", "Thai pads and kick drills: kick power and speed", 13, .03f, TrainingDrill.Pads, false,
                (CareerAttr.Kicking, 70), (CareerAttr.KickSpeed, 60), (CareerAttr.Footwork, 22)),
            S(CareerSession.Defense, "DEFENCE DRILL", "Block, slip and check live shots: footwork and chin", 10, .02f, TrainingDrill.Defense, false,
                (CareerAttr.Footwork, 55), (CareerAttr.HandSpeed, 25), (CareerAttr.Chin, 22), (CareerAttr.TakedownDefense, 18)),
            S(CareerSession.Wrestling, "WRESTLING", "Shots, chains and sprawls against the cage", 15, .05f, TrainingDrill.None, true,
                (CareerAttr.Takedowns, 70), (CareerAttr.TakedownDefense, 60), (CareerAttr.Clinch, 30)),
            S(CareerSession.JiuJitsu, "JIU-JITSU", "Rolling: guard work, passing, escapes and submissions", 13, .04f, TrainingDrill.Grappling, true,
                (CareerAttr.Ground, 64), (CareerAttr.Submissions, 60), (CareerAttr.TakedownDefense, 20), (CareerAttr.Clinch, 18)),
            S(CareerSession.Conditioning, "STRENGTH & CONDITIONING", "Sprints, circuits and neck work", 16, .01f, TrainingDrill.None, false,
                (CareerAttr.Cardio, 75), (CareerAttr.Chin, 15), (CareerAttr.Footwork, 18)),
            S(CareerSession.Sparring, "SPARRING", "Live rounds: a bit of everything, and a risk of injury", 18, .07f, TrainingDrill.Sparring, true,
                (CareerAttr.Punching, 25), (CareerAttr.HandSpeed, 20), (CareerAttr.Kicking, 20), (CareerAttr.Footwork, 25),
                (CareerAttr.Clinch, 15), (CareerAttr.TakedownDefense, 15), (CareerAttr.Chin, 22), (CareerAttr.Cardio, 20)),
            S(CareerSession.Recovery, "RECOVERY", "Ice bath, physio and sleep: removes fatigue, heals injuries faster", -35, 0, TrainingDrill.None, false),
            S(CareerSession.Media, "MEDIA & PROMOTION", "Interviews, podcasts and social posts: hype and followers", 4, 0, TrainingDrill.None, false),
            S(CareerSession.WeightCut, "WEIGHT CUT", "Diet and sauna to make weight (only with a fight booked)", 9, 0, TrainingDrill.None, false),
        };

        public static SessionDef Session(CareerSession s)
        {
            foreach (var d in Sessions) if (d.id == s) return d;
            return Sessions[0];
        }

        public static string Stardom(int followers)
        {
            if (followers >= 2000000) return "GLOBAL ICON";
            if (followers >= 500000) return "SUPERSTAR";
            if (followers >= 100000) return "STAR";
            if (followers >= 10000) return "CONTENDER";
            return "PROSPECT";
        }

        /// <summary>Next stardom tier threshold (for the progress bar).</summary>
        public static int NextStardom(int followers)
        {
            if (followers < 10000) return 10000;
            if (followers < 100000) return 100000;
            if (followers < 500000) return 500000;
            if (followers < 2000000) return 2000000;
            return Mathf.Max(followers, 2000000);
        }

        public static string Money(int dollars) => "$" + dollars.ToString("N0");
        public static string Followers(int n) => n >= 1000000 ? (n / 1000000f).ToString("0.0") + "M" : n >= 1000 ? (n / 1000f).ToString("0.#") + "K" : n.ToString();

        /// <summary>Sim multiplier for an attribute: 0 → .80, 50 → 1.01, 99 → 1.22.</summary>
        public static float Mult(int v) => Mathf.Lerp(.80f, 1.22f, Mathf.Clamp01(v / 100f));
        /// <summary>Speed multipliers stay in a narrower band so fights stay readable.</summary>
        public static float SpeedMult(int v) => Mathf.Lerp(.90f, 1.10f, Mathf.Clamp01(v / 100f));
        /// <summary>Inverse of <see cref="Mult"/> for the owner's roster fighters (their data stores multipliers).</summary>
        public static int FromMult(float m) => Mathf.Clamp(Mathf.RoundToInt((m - .80f) / .42f * 100f), 30, 95);
    }
}
