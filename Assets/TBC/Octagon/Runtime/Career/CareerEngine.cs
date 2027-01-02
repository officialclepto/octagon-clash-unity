using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Anyone in the career world: the player, Fight House cast, division and regional opponents.</summary>
    [Serializable]
    public sealed class CareerFighter
    {
        public string id = "", first = "", last = "", nickname = "", hometown = "", model = "cf_ath", style = "balanced", stance = "Orthodox";
        public string rosterId = "";            // the owner's roster fighter this entry stands for (empty = invented)
        public int[] a = new int[CareerData.AttrCount];
        public int wins, losses, draws, finishes, streak, age = 25;
        public float height = 1.8f;
        // Build 007 look (the player's own choices; everyone else's look comes from their id, see CareerEngine.LookFor)
        public int hair, hairColor, shorts, trim = 3, shortsStyle;
        public int skin; // Build 016: FighterLook.SkinTones (0: the body's own light skin)
        // Build 013: the level of each learnable move (MoveBook order). The player's has one entry for every move; everyone else's is empty
        // and worked out from their style and skills (CareerEngine.MovesOf)
        public int[] moves = new int[0];

        public string FullName => (first + " " + last).Trim();
        public string LastName => string.IsNullOrEmpty(last) ? first : last;
        public string Record => wins + "-" + losses + (draws > 0 ? "-" + draws : "");
        public int Overall => CareerData.Overall(a);
        public int Get(CareerAttr x) => a[(int)x];
    }

    [Serializable]
    public sealed class CareerOffer
    {
        public string opp = "", billing = "";
        public int purse, winBonus, rounds = 3, campWeeks = 4;
        public bool title, house, regional, rival;
        // Build 013: fight week
        public bool rematch;                    // against the rival again, after they met
        public int approach;                    // the press conference: 0 none (yet), 1 respect, 2 trash talk, 3 walked off
        public bool weighed;                    // the weigh-in is done (once a fight)
        public float myWeight, oppWeight;       // on the scales, lb
    }

    /// <summary>The whole career in one JSON file (Application.persistentDataPath/octagon_career.json).</summary>
    [Serializable]
    public sealed class CareerSave
    {
        public int version = 3; // 2 = Build 008: twelve attributes (SUBMISSIONS); 3 = Build 013: moves, the face, rivals, the record book
        public int seed, rng = 1;
        public CareerFighter me = new CareerFighter();
        public string weightClass = "Lightweight";
        public bool women;
        public CareerPhase phase;
        public int week;
        public int money, followers, points, energy = 3;
        public float hype = 10, fatigue, weightGap, xpBoost;
        public int injuryWeeks;
        public string injury = "";
        public float[] xp = new float[CareerData.AttrCount];
        public List<CareerFighter> world = new List<CareerFighter>();
        public List<string> ranking = new List<string>();     // [0] = champion, 1..15 ranked, the rest unranked
        public List<string> house = new List<string>();       // Fight House bracket, still alive, in bracket order
        public int houseRound;                                // 0 entry fight, 1 quarterfinal, 2 semifinal, 3 final, 4 done
        public string coach = "";
        public int regionalWins, generated;
        public bool hasFight, missedWeight;
        public CareerOffer fight = new CareerOffer();
        public int campLeft;
        public int restWeeks;                                 // pro: weeks off after a fight before new offers arrive
        public List<CareerOffer> offers = new List<CareerOffer>();
        public string rival = "";
        public bool champion;
        public int defenses, titleWins, legacy;
        public bool leftRoster;                               // Build 009: over, and the player took the fighter out of FIGHTER SELECT again
        public string pendingEvent = "";
        public List<string> seen = new List<string>();
        public List<string> news = new List<string>();
        public List<string> report = new List<string>();      // last fight's summary lines
        public string headline = "";
        // Build 013
        public float[] moveXp = new float[MoveBook.Count];  // lessons towards the next level of each move
        public CareerWounds wounds = new CareerWounds();     // the face between fights
        public int aux = 1;                                  // the second random stream (the face, the rival's callouts): the first plays out as before
        public float rivalHeat;                              // 0..100: how hot the rivalry is (callouts in the news heat it up, time cools it)
        public int rivalWins, rivalLosses;                   // against the rival of the moment
        public List<CareerBout> history = new List<CareerBout>();
        public int bestStreak, reignStart = -1, longestReign; // weeks
        public string recordHolder = ""; public int recordDefenses; public bool recordBroken; // the division's record for title defenses
        public bool inducted;                                // retired into the Hall of Fame
    }

    /// <summary>Build 013: the face between fights. A swelling goes down week by week; a cut is stitched and takes weeks to heal (fight
    /// before then and a clean shot opens it again); every cut leaves scar tissue that splits sooner.</summary>
    [Serializable]
    public sealed class CareerWounds
    {
        public float[] zone = new float[FaceDamage.Zones];   // the swelling and bruising left (0..1, as in a fight)
        public float[] cut = new float[FaceDamage.Spots];    // a cut still healing, 0..1 (0 = healed)
        public float[] scar = new float[FaceDamage.Spots];   // scar tissue, 0..1
        public int cuts, reopened;                           // over the whole career
    }

    /// <summary>Build 013: one fight of the career, for the record book.</summary>
    [Serializable]
    public sealed class CareerBout
    {
        public int week, result;                             // result: 1 win, 0 draw, -1 loss
        public string oppId = "", opp = "", oppRecord = "", rank = "", billing = "", method = "";
        public int round, landed, thrown, knockdowns, takedowns, pay;
        public float time;
        public bool title, rival, played, finish;
        /// <summary>Build 014: the file of its highlights on the device (empty: none kept).</summary>
        public string reel = "";
    }

    public sealed class CareerCreateSpec
    {
        public string first = "", last = "", nickname = "", hometown = "Port Huron, MI";
        public string model = "cf_ath", weightClass = "Lightweight", style = "balanced", stance = "Orthodox";
        public int[] alloc = new int[CareerData.AttrCount];
        public int hair, hairColor, shorts, trim = 3, shortsStyle; // Build 007 look
        public int skin; // Build 016
        public int Spent { get { int n = 0; foreach (var v in alloc) n += v; return n; } }
    }

    /// <summary>Result of a career fight, played in the fight engine or simulated.</summary>
    public struct CareerOutcome
    {
        public int winner;            // 0 = the player, 1 = opponent, -1 = draw
        public FightMethod method;
        public int round;
        public float time;
        public bool played;
        public int landed, thrown, knockdowns, takedowns;
        public FaceDamage face;        // Build 013: the player's face when it was over (null: a simulated fight, worked out from the result)
    }

    /// <summary>
    /// Career rules: Fight House (an 8-fighter reality-show tournament for a contract), the regional circuit, then the pro
    /// division with rankings that move every week, fight offers, weight cuts, training camps, hype, followers and money.
    /// Pure C# on top of a serialisable <see cref="CareerSave"/>; its random numbers live in the save so tests are repeatable.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // SavePathOverride is CI-only and reset in a finally block
    public sealed partial class CareerEngine
    {
        public const string MeId = "me";
        public readonly CareerSave S;
        public static string SavePathOverride;
        public static string SavePath => !string.IsNullOrEmpty(SavePathOverride) ? SavePathOverride : Path.Combine(Application.persistentDataPath, "octagon_career.json");
        public const string Promotion = "MOTOR CITY MMA";
        public const string HouseShow = "MOTOR CITY FIGHT HOUSE";
        public const string Regional = "GREAT LAKES FIGHT LEAGUE";

        public CareerEngine(CareerSave s) { S = s; }

        // ------------------------------------------------------------ random (state saved with the career)
        public float Rand()
        {
            uint x = unchecked((uint)S.rng);
            if (x == 0) x = 2463534242u;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            S.rng = unchecked((int)x);
            return (x >> 8) / 16777216f;
        }
        public int RandInt(int min, int maxExclusive) => maxExclusive <= min ? min : min + Mathf.Min(maxExclusive - min - 1, (int)(Rand() * (maxExclusive - min)));
        public float Range(float a, float b) => a + (b - a) * Rand();
        T Pick<T>(IList<T> list) => list[RandInt(0, list.Count)];

        // ------------------------------------------------------------ queries
        public CareerFighter Me => S.me;
        public CareerFighter Find(string id)
        {
            if (id == MeId) return S.me;
            foreach (var f in S.world) if (f.id == id) return f;
            return null;
        }
        public CareerFighter Opponent => S.hasFight ? Find(S.fight.opp) : null;
        public int RankOf(string id) { int i = S.ranking.IndexOf(id); return i < 0 ? 99 : i; }
        public string RankLabel(string id)
        {
            int r = RankOf(id);
            return r == 0 ? "C" : r <= 15 ? "#" + r : "NR";
        }
        public bool FightWeek => S.hasFight && S.campLeft <= 0;
        public bool Retired => S.phase == CareerPhase.Retired;
        public int LimitLbs => CareerData.LimitLbs(S.weightClass, S.women);
        public string Division => CareerData.DivisionName(S.weightClass, S.women);
        public string Date => "WEEK " + (S.week % 52 + 1) + " · YEAR " + (S.week / 52 + 1);
        public string Stardom => CareerData.Stardom(S.followers);

        public string PhaseLabel
        {
            get
            {
                switch (S.phase)
                {
                    case CareerPhase.HouseEntry: return HouseShow + " · ENTRY FIGHT";
                    case CareerPhase.House: return HouseShow + " · " + HouseRoundName(S.houseRound);
                    case CareerPhase.Regional: return Regional + " · " + S.regionalWins + "/2 WINS FOR A CONTRACT";
                    case CareerPhase.Retired: return "RETIRED · LEGACY " + S.legacy;
                    default:
                        if (S.champion) return Division + " CHAMPION";
                        int r = RankOf(MeId);
                        return (r <= 15 ? "#" + r + " " : "UNRANKED ") + Division;
                }
            }
        }

        public static string HouseRoundName(int r) => r <= 0 ? "ENTRY FIGHT" : r == 1 ? "QUARTERFINAL" : r == 2 ? "SEMIFINAL" : "FINAL";

        public void News(string line)
        {
            S.news.Insert(0, Date + " · " + line);
            while (S.news.Count > 40) S.news.RemoveAt(S.news.Count - 1);
        }

        // ------------------------------------------------------------ creation
        /// <param name="roster">The owner's fighters; those in the chosen class join the division (the champion flag makes one champion).</param>
        public static CareerEngine Create(CareerCreateSpec spec, int seed, FighterDef[] roster)
        {
            var s = new CareerSave { seed = seed, rng = seed == 0 ? 1 : seed };
            var e = new CareerEngine(s);
            s.women = CareerData.IsWomen(spec.model);
            var classes = CareerData.Classes(s.women);
            s.weightClass = Array.Exists(classes, c => string.Equals(c, spec.weightClass, StringComparison.OrdinalIgnoreCase)) ? spec.weightClass : classes[s.women ? 1 : 3];
            var me = s.me;
            me.id = MeId; me.first = spec.first.Trim(); me.last = spec.last.Trim(); me.nickname = spec.nickname.Trim();
            me.hometown = spec.hometown; me.model = spec.model; me.style = spec.style; me.stance = spec.stance;
            me.age = 22; me.height = CareerData.BodyHeight(spec.model);
            me.hair = spec.hair; me.hairColor = spec.hairColor; me.shorts = spec.shorts; me.trim = spec.trim; me.shortsStyle = spec.shortsStyle;
            me.skin = spec.skin;
            me.moves = StarterMoves(spec.style); // Build 013: the move of the style; the rest are learned in camp
            s.aux = seed ^ 0x5bd1e995;
            var t = CareerData.Template(spec.style);
            int budget = CareerData.CreatePoints;
            for (int i = 0; i < CareerData.AttrCount; i++)
            {
                int add = Mathf.Clamp(spec.alloc != null && i < spec.alloc.Length ? spec.alloc[i] : 0, 0, Mathf.Min(CareerData.CreateMaxPerAttr, budget));
                budget -= add;
                me.a[i] = Mathf.Clamp(t[i] + add, 1, CareerData.MaxAttr);
            }
            s.money = 2500; s.hype = 8; s.followers = 1200; s.energy = 3;
            e.BuildWorld(roster);
            SetDivisionRecord(s);
            e.News("Casting is open for season one of the " + HouseShow + ". Win your entry fight to move in.");
            e.BookHouseEntry();
            return e;
        }

        CareerFighter Gen(string id, float rating)
        {
            var f = new CareerFighter { id = id };
            f.style = Pick(CareerData.Styles);
            f.stance = Rand() < .22f ? "Southpaw" : "Orthodox";
            bool unique = false;
            for (int tries = 0; tries < 12 && !unique; tries++)
            {
                f.first = S.women ? Pick(CareerData.WomenFirst) : Pick(CareerData.FirstNames);
                f.last = Pick(CareerData.LastNames);
                unique = true;
                if (f.FullName == S.me.FullName) unique = false;
                foreach (var o in S.world) if (o.FullName == f.FullName) { unique = false; break; }
            }
            f.nickname = Rand() < .55f ? Pick(CareerData.Nicknames) : "";
            f.hometown = Pick(CareerData.Hometowns);
            if (S.women) f.model = "cf_fem";
            else
            {
                int ci = Array.IndexOf(CareerData.MenClasses, S.weightClass);
                f.model = ci >= 6 ? (Rand() < .7f ? "cf_heavy" : "cf_ath") : ci <= 1 ? (Rand() < .6f ? "cf_lean" : "cf_mid") : Pick(new[] { "cf_ath", "cf_lean", "cf_mid", "cf_heavy" });
            }
            f.height = CareerData.BodyHeight(f.model) + Range(-.05f, .05f);
            f.age = RandInt(22, 35);
            var t = CareerData.Template(f.style);
            float shift = rating - CareerData.Overall(t);
            for (int i = 0; i < CareerData.AttrCount; i++) f.a[i] = Mathf.Clamp(Mathf.RoundToInt(t[i] + shift + Range(-4f, 4f)), 25, 96);
            f.wins = Mathf.Max(1, Mathf.RoundToInt((rating - 45) * .45f + Range(0, 5)));
            f.losses = RandInt(0, 5);
            f.finishes = Mathf.RoundToInt(f.wins * Range(.3f, .7f));
            return f;
        }

        CareerFighter FromRoster(FighterDef d, string id, float rating)
        {
            var st = d.Style ?? new StyleDef();
            var f = new CareerFighter
            {
                id = id, rosterId = d.id, nickname = d.nickname ?? "", hometown = string.IsNullOrEmpty(d.hometown) ? "Port Huron, MI" : d.hometown,
                model = d.model, style = d.style, stance = d.stance, height = d.height, age = RandInt(24, 33)
            };
            var full = string.IsNullOrEmpty(d.fullName) ? d.name : d.fullName;
            int sp = full.IndexOf(' ');
            f.first = sp > 0 ? Title(full.Substring(0, sp)) : Title(full);
            f.last = sp > 0 ? Title(full.Substring(sp + 1)) : "";
            float pp = d.power * st.punchPower, kp = d.power * st.kickPower;
            int[] v =
            {
                CareerData.FromMult(pp), CareerData.FromMult(d.speed * st.punchSpeed), CareerData.FromMult(kp), CareerData.FromMult(d.speed * st.kickSpeed),
                CareerData.FromMult(st.footSpeed), CareerData.FromMult(st.clinch), CareerData.FromMult(st.takedown), CareerData.FromMult(st.sprawl),
                CareerData.FromMult(st.ground), CareerData.FromMult(d.cardio), CareerData.FromMult(d.chin), CareerData.FromMult(st.submission)
            };
            int shift = Mathf.RoundToInt(rating - CareerData.Overall(v));
            for (int i = 0; i < CareerData.AttrCount; i++) f.a[i] = Mathf.Clamp(v[i] + shift, 25, 96);
            ParseRecord(d.record, f);
            if (f.wins == 0) { f.wins = Mathf.RoundToInt((rating - 45) * .45f) + 2; f.losses = RandInt(0, 4); }
            f.finishes = Mathf.RoundToInt(f.wins * .55f);
            return f;
        }

        static string Title(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        static void ParseRecord(string rec, CareerFighter f)
        {
            if (string.IsNullOrEmpty(rec)) return;
            var parts = rec.Split('-');
            if (parts.Length >= 2 && int.TryParse(parts[0].Trim(), out int w) && int.TryParse(parts[1].Trim().Split(' ')[0], out int l))
            {
                f.wins = w; f.losses = l;
                if (parts.Length >= 3) int.TryParse(parts[2].Trim().Split(' ')[0], out f.draws);
            }
        }

        void BuildWorld(FighterDef[] roster)
        {
            S.world.Clear(); S.ranking.Clear(); S.house.Clear();
            // division: champion + 15 ranked + 4 unranked prospects; the owner's fighters in this class take some spots
            var mine = new List<FighterDef>();
            if (roster != null && !S.women)
                foreach (var d in roster)
                    if (d != null && !d.trainingPartner && !d.fromCareer && string.Equals(d.weightClass, S.weightClass, StringComparison.OrdinalIgnoreCase)) mine.Add(d);
            mine.Sort((x, y) => y.champion.CompareTo(x.champion));
            var slots = new string[20];
            int nextRosterSlot = 4;
            foreach (var d in mine)
            {
                int slot = d.champion && slots[0] == null ? 0 : Mathf.Min(nextRosterSlot, 15);
                if (slots[slot] != null) continue;
                var f = FromRoster(d, "r_" + d.id, RatingForRank(slot));
                S.world.Add(f); slots[slot] = f.id;
                if (slot != 0) nextRosterSlot += 3;
            }
            for (int k = 0; k < slots.Length; k++)
            {
                if (slots[k] != null) continue;
                var f = Gen("d" + k, RatingForRank(k));
                S.world.Add(f); slots[k] = f.id;
            }
            S.ranking.AddRange(slots);
            // Fight House cast (the player is seeded first in the bracket) and the entry-fight opponent
            S.house.Add(MeId);
            for (int i = 1; i <= 7; i++) { var h = Gen("h" + i, Range(48, 58)); S.world.Add(h); S.house.Add(h.id); }
            S.world.Add(Gen("h_entry", Range(46, 52)));
        }

        static float RatingForRank(int k) => k < 16 ? 86f - k * 1.15f : 62f - (k - 16) * 1.2f;

        // ------------------------------------------------------------ booking
        void Book(CareerOffer o)
        {
            S.fight = o; S.hasFight = true; S.campLeft = Mathf.Max(1, o.campWeeks);
            S.weightGap = Range(2.4f, 4.4f); // kg above the limit when camp starts
            S.missedWeight = false; S.xpBoost = 0;
            S.offers.Clear();
            var opp = Find(o.opp);
            News("Booked: " + (opp != null ? opp.FullName : "?") + " · " + o.billing + " · fight in " + S.campLeft + " week" + (S.campLeft > 1 ? "s" : ""));
        }

        void BookHouseEntry()
        {
            Book(new CareerOffer { opp = "h_entry", house = true, rounds = 2, campWeeks = 2, billing = HouseShow + " · ENTRY FIGHT" });
        }

        void BookHouseRound()
        {
            string opp = S.house.Count > 1 ? S.house[1] : S.house[0];
            bool final = S.houseRound >= 3;
            Book(new CareerOffer
            {
                opp = opp, house = true, rounds = final ? 3 : 2, campWeeks = 2, purse = final ? 10000 : 0, winBonus = final ? 10000 : 0,
                billing = HouseShow + " · " + HouseRoundName(S.houseRound)
            });
        }

        void BookRegional()
        {
            float target = Mathf.Clamp(S.me.Overall - 5 + S.regionalWins * 3 + Range(-3, 3), 40, 80);
            var f = Gen("g" + (++S.generated), target);
            S.world.Add(f);
            Book(new CareerOffer { opp = f.id, regional = true, rounds = 3, campWeeks = 3, purse = 1500, winBonus = 1500, billing = Regional + " · MAIN CARD" });
        }

        int PurseFor(int oppRank, bool title)
        {
            int b = title ? (S.champion ? 250000 : 150000) : oppRank <= 5 ? 50000 : oppRank <= 10 ? 32000 : oppRank <= 15 ? 20000 : 12000;
            return Mathf.RoundToInt(b * (1f + S.hype / 150f) / 500f) * 500;
        }

        CareerOffer OfferAgainst(string oppId, bool title)
        {
            int r = RankOf(oppId);
            int purse = PurseFor(r, title);
            int myRank = RankOf(MeId);
            // Build 013: a fight with the rival is a main event with a bigger purse (the hotter the rivalry, the bigger), THE REMATCH once they met
            bool rival = !string.IsNullOrEmpty(S.rival) && oppId == S.rival, rematch = rival && Met(oppId);
            bool main = title || (r <= 5 && myRank <= 5) || rival && S.phase == CareerPhase.Pro;
            if (rival) purse = Mathf.RoundToInt(purse * (1.25f + S.rivalHeat / 250f) / 500f) * 500;
            var opp = Find(oppId);
            string billing = title ? Division + " TITLE FIGHT" + (S.champion ? " · DEFENSE #" + (S.defenses + 1) : "")
                                   : (main ? "MAIN EVENT" : "MAIN CARD") + " · " + RankLabel(oppId) + " " + (opp != null ? opp.LastName.ToUpperInvariant() : "");
            return new CareerOffer
            {
                opp = oppId, title = title, rounds = main ? 5 : 3, campWeeks = title ? RandInt(7, 11) : RandInt(5, 9), purse = purse, winBonus = title ? purse / 2 : purse,
                rival = rival, rematch = rematch, billing = (rematch ? "THE REMATCH · " : rival ? "GRUDGE MATCH · " : "") + billing
            };
        }

        /// <summary>Two or three fight offers for the pro division (title shots and rival grudge matches included when earned).</summary>
        public void MakeOffers()
        {
            S.offers.Clear();
            if (S.phase != CareerPhase.Pro) return;
            int me = RankOf(MeId);
            var used = new HashSet<string> { MeId };
            void Add(string id, bool title)
            {
                if (string.IsNullOrEmpty(id) || used.Contains(id) || Find(id) == null) return;
                used.Add(id); S.offers.Add(OfferAgainst(id, title));
            }
            if (S.champion)
            {
                for (int k = 1; k <= 5 && S.offers.Count < 3; k++) if (k < S.ranking.Count && (k == 1 || Rand() < .5f)) Add(S.ranking[k], true);
            }
            else
            {
                if (me <= 3 && S.me.streak >= 1 && (S.hype >= 45 || S.me.streak >= 2)) Add(S.ranking[0], true); // win your way back after a loss
                if (!string.IsNullOrEmpty(S.rival) && (RankOf(S.rival) != 0 || me <= 3)) Add(S.rival, RankOf(S.rival) == 0);
                // a step up, someone close and a safer fight, from the fighters around the player's spot
                var above = new List<int>(); var below = new List<int>(); var near = new List<int>();
                for (int k = Mathf.Max(1, me - 4); k <= Mathf.Min(S.ranking.Count - 1, me + 3); k++)
                {
                    if (k == me) continue;
                    near.Add(k);
                    if (k < me) above.Add(k); else below.Add(k);
                }
                if (above.Count > 0) Add(S.ranking[Pick(above)], false);
                if (near.Count > 0) Add(S.ranking[Pick(near)], false);
                if (below.Count > 0) Add(S.ranking[Pick(below)], false);
                for (int tries = 0; tries < 8 && S.offers.Count < 3 && near.Count > 0; tries++) Add(S.ranking[Pick(near)], false);
            }
            if (S.offers.Count == 0) Add(S.ranking[Mathf.Clamp(me - 1, 1, S.ranking.Count - 1)], false);
        }

        public void Accept(int i)
        {
            if (i < 0 || i >= S.offers.Count || S.hasFight) return;
            Book(S.offers[i]);
        }

        // ------------------------------------------------------------ training
        public bool CanTrain(CareerSession s, out string why)
        {
            var d = CareerData.Session(s);
            why = "";
            if (Retired) { why = "Retired"; return false; }
            if (S.energy <= 0) { why = "No sessions left this week. End the week."; return false; }
            if (d.contact && S.injuryWeeks > 0) { why = "Injured (" + S.injury + "). No contact training for " + S.injuryWeeks + " week" + (S.injuryWeeks > 1 ? "s" : "") + "."; return false; }
            if (s == CareerSession.WeightCut && !S.hasFight) { why = "Weight cutting only with a fight booked."; return false; }
            if (s == CareerSession.WeightCut && S.fight.weighed) { why = "You have weighed in already."; return false; } // Build 013
            if (FightWeek && s != CareerSession.WeightCut && s != CareerSession.Recovery && s != CareerSession.Media) { why = "Fight week: only weight cut, recovery or media."; return false; }
            return true;
        }

        /// <summary>XP for the next point: cheap while raw, steep near the top (85+ and 92+), so a fighter peaks around 30.</summary>
        public float CostFor(int value) => 100f * (1f + Mathf.Max(0, value - 60) / 10f) * (value >= 85 ? 2f : 1f) * (value >= 92 ? 2.2f : 1f);
        /// <summary>Global training pace (tuned with the CI career autopilot: a good player peaks around 88-92 near 30-32).</summary>
        public const float TrainingRate = .6f;

        bool Grappling(CareerAttr a) => a == CareerAttr.Takedowns || a == CareerAttr.TakedownDefense || a == CareerAttr.Ground || a == CareerAttr.Clinch;

        /// <summary>One training session. performance: 0..1.5 from a played drill, negative for a quick (simulated) session.</summary>
        public List<string> Train(CareerSession sid, float performance = -1f)
        {
            var lines = new List<string>();
            if (!CanTrain(sid, out string why)) { lines.Add(why); return lines; }
            var d = CareerData.Session(sid);
            bool played = performance >= 0;
            float quality = played ? Mathf.Lerp(.6f, 1.35f, Mathf.Clamp01(performance / 1.2f)) : .85f;
            float fatigueF = 1f - S.fatigue / 200f;
            float ageF = Mathf.Max(.25f, 1f - Mathf.Max(0, S.me.age - 29) * .08f); // gains fade from 30: about half at 35
            for (int i = 0; i < d.attrs.Length; i++)
            {
                var a = d.attrs[i];
                float coach = S.coach == "grappling" && Grappling(a) || S.coach == "striking" && !Grappling(a) && a != CareerAttr.Cardio ? 1.15f : 1f;
                float gain = d.xp[i] * TrainingRate * quality * fatigueF * ageF * coach * (1f + S.xpBoost);
                int before = S.me.a[(int)a];
                AddXp(a, gain);
                int after = S.me.a[(int)a];
                lines.Add(after > before ? $"{CareerData.AttrNames[(int)a]} {before} » {after}" : $"+{gain:0} XP {CareerData.AttrNames[(int)a]}");
            }
            switch (sid)
            {
                case CareerSession.Recovery:
                    S.fatigue = Mathf.Max(0, S.fatigue - 35);
                    if (S.injuryWeeks > 1 && Rand() < .5f) { S.injuryWeeks--; lines.Add("Injury healing faster"); }
                    lines.Add("Fatigue −35");
                    if (HealWeeks > 0) { Heal(false, .08f); lines.Add("Ice and rest: the face heals faster"); } // Build 013
                    break;
                case CareerSession.Media:
                {
                    float h = 5 + (played ? 0 : 0);
                    int fol = Mathf.RoundToInt(1500 + S.hype * 90 + S.followers * .01f);
                    S.hype = Mathf.Clamp(S.hype + h, 0, 100); S.followers += fol;
                    lines.Add($"Hype +{h:0} · followers +{CareerData.Followers(fol)}");
                    break;
                }
                case CareerSession.WeightCut:
                    S.weightGap = Mathf.Max(0, S.weightGap - 1.4f);
                    lines.Add(S.weightGap <= .8f ? "On track to make weight" : $"{S.weightGap * 2.2046f:0.0} lb still to cut");
                    break;
            }
            if (d.fatigue > 0) S.fatigue = Mathf.Min(100, S.fatigue + d.fatigue);
            S.energy--;
            float injuryChance = d.injury * (1f + S.fatigue / 60f) * (played ? .6f : 1f);
            if (injuryChance > 0 && Rand() < injuryChance) lines.Add(Injure(RandInt(1, 4)));
            return lines;
        }

        void AddXp(CareerAttr a, float xp)
        {
            int i = (int)a;
            S.xp[i] += xp;
            while (S.me.a[i] < CareerData.MaxAttr && S.xp[i] >= CostFor(S.me.a[i])) { S.xp[i] -= CostFor(S.me.a[i]); S.me.a[i]++; }
            if (S.me.a[i] >= CareerData.MaxAttr) S.xp[i] = 0;
        }

        static readonly string[] Injuries = { "sprained ankle", "bruised ribs", "cut over the eye", "tweaked knee", "jammed thumb", "sore shoulder" };
        string Injure(int weeks)
        {
            S.injuryWeeks = Mathf.Max(S.injuryWeeks, weeks);
            S.injury = Pick(Injuries);
            News("Injury: " + S.injury + ", out of contact training for " + S.injuryWeeks + " week" + (S.injuryWeeks > 1 ? "s" : ""));
            return "INJURY: " + S.injury.ToUpperInvariant() + " (" + S.injuryWeeks + " WK)";
        }

        /// <summary>Spend skill points (1 per point below 80, 2 above).</summary>
        public int PointCost(CareerAttr a) => S.me.a[(int)a] >= 90 ? 3 : S.me.a[(int)a] >= 80 ? 2 : 1;
        public bool Spend(CareerAttr a)
        {
            int c = PointCost(a), i = (int)a;
            if (S.points < c || S.me.a[i] >= CareerData.MaxAttr) return false;
            S.points -= c; S.me.a[i]++;
            return true;
        }

        public int EliteCampCost => S.phase == CareerPhase.Pro ? 10000 : 1500;
        /// <summary>Hire specialist coaches for this camp: +25 % training XP until fight night.</summary>
        public bool BuyEliteCamp()
        {
            if (!S.hasFight || S.xpBoost > 0 || S.money < EliteCampCost) return false;
            S.money -= EliteCampCost; S.xpBoost = .25f;
            News("Hired specialist coaches for this camp (+25% training XP)");
            return true;
        }

        // ------------------------------------------------------------ the week
        public void EndWeek()
        {
            if (FightWeek || Retired || !string.IsNullOrEmpty(S.pendingEvent)) return;
            S.week++;
            S.fatigue = Mathf.Max(0, S.fatigue - 14);
            if (S.injuryWeeks > 0) { S.injuryWeeks--; if (S.injuryWeeks == 0) News("Cleared by the doctor: " + S.injury + " healed"); }
            Heal(true); // Build 013: the face
            S.energy = S.injuryWeeks > 0 ? 2 : 3;
            if (S.hasFight && S.campLeft > 0) { S.campLeft--; S.weightGap = Mathf.Max(0, S.weightGap - .25f); }
            if (S.restWeeks > 0) S.restWeeks--;
            if (S.week % 52 == 0) AgeUp();
            SimWorldWeek();
            RivalWeek(); // Build 013: callouts in the news
            if (S.phase == CareerPhase.Pro && !S.hasFight && S.offers.Count == 0 && S.restWeeks <= 0) MakeOffers();
            MaybeEvent();
        }

        void AgeUp()
        {
            S.me.age++;
            int age = S.me.age;
            if (age >= 33)
            {
                // speed, cardio and chin go first; after 36 it comes twice as fast
                for (int k = 0, steps = age >= 36 ? 2 : 1; k < steps; k++)
                {
                    Decline(CareerAttr.HandSpeed, 1, 3); Decline(CareerAttr.KickSpeed, 1, 3); Decline(CareerAttr.Footwork, 1, 2);
                    Decline(CareerAttr.Cardio, 1, 2); Decline(CareerAttr.Chin, 0, 2);
                    Decline((CareerAttr)RandInt(0, CareerData.AttrCount), 0, 1);
                    Decline((CareerAttr)RandInt(0, CareerData.AttrCount), 0, 1);
                }
                News("Another year older (" + age + "). Speed, cardio and chin are starting to fade.");
            }
            else News("Happy birthday: " + age + " years old");
            DevelopWorld();
        }

        void Decline(CareerAttr a, int min, int max) { int i = (int)a; S.me.a[i] = Mathf.Max(30, S.me.a[i] - RandInt(min, max + 1)); }

        /// <summary>Once a year the division moves on: young fighters improve, veterans fade and retire, prospects sign.</summary>
        void DevelopWorld()
        {
            foreach (var f in S.world)
            {
                if (f == S.me) continue;
                f.age++;
                float growth = f.age <= 26 ? 2.5f : f.age <= 30 ? 1f : f.age <= 33 ? -1.5f : -3f;
                for (int i = 0; i < CareerData.AttrCount; i++) f.a[i] = Mathf.Clamp(Mathf.RoundToInt(f.a[i] + growth + Range(-1.2f, 1.2f)), 25, 93);
            }
            if (S.ranking.Count < 4) return;
            var gone = new List<string>();
            for (int r = 1; r < S.ranking.Count; r++)
            {
                var f = Find(S.ranking[r]);
                if (f == null || f == S.me || S.hasFight && f.id == S.fight.opp) continue;
                if ((f.age >= 37 || f.age >= 34 && f.streak <= -3) && Rand() < .55f) gone.Add(f.id);
            }
            foreach (var id in gone)
            {
                var f = Find(id);
                S.ranking.Remove(id);
                if (S.rival == id) S.rival = "";
                News(f.FullName + " retires at " + f.age + " (" + f.Record + ")");
                var p = Gen("np" + S.generated++, Rand() < .12f ? Range(74f, 79f) : Range(64f, 76f)); // now and then a blue-chip prospect
                p.age = RandInt(21, 26);
                p.wins = RandInt(4, 10); p.losses = RandInt(0, 2); p.draws = 0; p.streak = RandInt(1, 5);
                S.world.Add(p);
                int slot = p.Overall >= 72 ? RandInt(11, 16) : S.ranking.Count;
                S.ranking.Insert(Mathf.Clamp(slot, 1, S.ranking.Count), p.id);
                News("Prospect " + p.FullName + " (" + p.age + ", " + p.Record + ") signs with " + Promotion);
            }
        }

        /// <summary>Which session a simulated camp picks: recovery when worn down, the weight cut late in camp, otherwise the
        /// session that trains the weakest attributes.</summary>
        public CareerSession AutoSession()
        {
            if (S.fatigue > 55) return CareerSession.Recovery;
            if (S.hasFight && S.campLeft <= 2 && S.weightGap > .8f) return CareerSession.WeightCut;
            var options = new[] { CareerSession.Boxing, CareerSession.Kickboxing, CareerSession.Defense, CareerSession.Wrestling, CareerSession.JiuJitsu, CareerSession.Conditioning };
            CareerSession best = CareerSession.Conditioning; float bestScore = float.MaxValue;
            foreach (var o in options)
            {
                if (!CanTrain(o, out _)) continue;
                var d = CareerData.Session(o);
                float sum = 0; foreach (var at in d.attrs) sum += S.me.a[(int)at];
                float score = sum / Mathf.Max(1, d.attrs.Length) + Rand() * 3f;
                if (score < bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        /// <summary>Simulates whole weeks of quick training until fight week, a story event, an injury, or (between pro
        /// fights) until new offers arrive. Returns a short summary for the screen.</summary>
        public List<string> AutoCamp(int maxWeeks = 16)
        {
            var lines = new List<string>();
            var before = (int[])S.me.a.Clone();
            int weeks = 0;
            while (weeks < maxWeeks && !Retired && string.IsNullOrEmpty(S.pendingEvent) && !FightWeek)
            {
                if (!S.hasFight && (S.phase != CareerPhase.Pro || S.offers.Count > 0)) break;
                for (int k = 0; k < 4 && S.energy > 0; k++)
                {
                    var s = AutoSession();
                    if (!CanTrain(s, out _)) { if (CanTrain(CareerSession.Recovery, out _)) s = CareerSession.Recovery; else break; }
                    Train(s);
                }
                EndWeek();
                weeks++;
            }
            lines.Add(weeks + " week" + (weeks == 1 ? "" : "s") + " of camp · " + Date);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < CareerData.AttrCount; i++)
                if (S.me.a[i] != before[i]) sb.Append(sb.Length > 0 ? " · " : "").Append(CareerData.AttrNames[i]).Append(S.me.a[i] > before[i] ? " +" : " ").Append(S.me.a[i] - before[i]);
            lines.Add(sb.Length > 0 ? sb.ToString() : "No attribute changes");
            if (FightWeek) lines.Add("IT'S FIGHT WEEK" + (S.weightGap > .8f ? " · still " + (S.weightGap * 2.2046f).ToString("0.0") + " lb to cut" : ""));
            else if (!string.IsNullOrEmpty(S.pendingEvent)) lines.Add("Something came up: a story needs your decision");
            else if (S.phase == CareerPhase.Pro && !S.hasFight && S.offers.Count > 0) lines.Add(S.offers.Count + " fight offers are waiting");
            if (S.injuryWeeks > 0) lines.Add("Injured: " + S.injury + " (" + S.injuryWeeks + " wk)");
            return lines;
        }

        /// <summary>Other fights in the division this week; the rankings move whether or not the player fights.</summary>
        void SimWorldWeek()
        {
            if (S.ranking.Count < 4) return;
            int fights = (Rand() < .6f ? 1 : 0) + (Rand() < .25f ? 1 : 0);
            string busy = S.hasFight ? S.fight.opp : "";
            for (int n = 0; n < fights; n++)
            {
                int ai = RandInt(1, S.ranking.Count);
                int bi = Mathf.Clamp(ai + (Rand() < .5f ? -1 : 1) * RandInt(1, 4), 1, S.ranking.Count - 1);
                string a = S.ranking[ai], b = S.ranking[bi];
                if (a == b || a == MeId || b == MeId || a == busy || b == busy) continue;
                WorldFight(a, b, false);
            }
            // the champion defends now and then (unless the player holds the belt or is booked against them)
            if (S.week % 11 == 0 && !S.champion && S.ranking.Count > 3)
            {
                string champ = S.ranking[0], chal = S.ranking[RandInt(1, 4)];
                if (champ != busy && chal != busy && chal != MeId) WorldFight(chal, champ, true);
            }
        }

        void WorldFight(string aId, string bId, bool title)
        {
            var a = Find(aId); var b = Find(bId);
            if (a == null || b == null) return;
            int ra = RankOf(aId), rb = RankOf(bId);
            float pa = 1f / (1f + Mathf.Exp(-(a.Overall - b.Overall) / 6f));
            bool aWins = Rand() < pa;
            var w = aWins ? a : b; var l = aWins ? b : a;
            bool finish = Rand() < .45f;
            w.wins++; l.losses++; if (finish) w.finishes++;
            w.streak = Mathf.Max(1, w.streak + 1); l.streak = Mathf.Min(-1, l.streak - 1);
            RankAfterFight(w.id, l.id, title);
            // Build 008: some finishes are submissions, more of them for a grappler against a weak ground game (the same one roll as before)
            float subShare = Mathf.Clamp(.12f + (w.Get(CareerAttr.Submissions) - l.Get(CareerAttr.Ground)) / 120f, .04f, .4f), how1 = Rand();
            string how = finish ? (how1 < subShare ? "submission" : how1 < subShare + (1f - subShare) * .6f ? "KO" : "TKO") + " R" + RandInt(1, title ? 6 : 4) : "decision";
            News((title ? "TITLE FIGHT: " : "") + Label(aWins ? ra : rb) + w.FullName + " def. " + Label(aWins ? rb : ra) + l.FullName + " by " + how);
        }

        static string Label(int r) => r == 0 ? "C " : r <= 15 ? "#" + r + " " : "";

        /// <summary>Winner takes the loser's spot when ranked lower; the loser slips one more place. Titles change hands at [0].</summary>
        void RankAfterFight(string winner, string loser, bool title)
        {
            int w = S.ranking.IndexOf(winner), l = S.ranking.IndexOf(loser);
            if (w < 0 || l < 0) return;
            if (title && l == 0)
            {
                S.ranking.RemoveAt(w); S.ranking.Insert(0, winner);
                int ol = S.ranking.IndexOf(loser); S.ranking.RemoveAt(ol); S.ranking.Insert(Mathf.Min(2, S.ranking.Count), loser);
                return;
            }
            if (w > l) { S.ranking.RemoveAt(w); S.ranking.Insert(l, winner); }
            l = S.ranking.IndexOf(loser);
            if (l > 0 && l < S.ranking.Count - 1) { S.ranking.RemoveAt(l); S.ranking.Insert(l + 1, loser); }
        }

        // ------------------------------------------------------------ fight night
        /// <summary>Overall used for quick results: fatigue, injury and a missed weight cut all cost something on fight night.</summary>
        public float FightRating(CareerFighter f)
        {
            float r = f.Overall;
            if (f == S.me)
            {
                r -= S.fatigue * .08f;
                if (S.injuryWeeks > 0) r -= 4;
                if (S.missedWeight) r -= 2;
                r -= 6f * Mathf.Max(0f, WorstSwelling - FaceDamage.SwellFrom) + (CutWeeks > 0 ? 1f : 0f); // Build 013: a swollen eye, a cut that has not healed
            }
            return r;
        }

        /// <summary>Quick result without playing (ratings plus luck).</summary>
        public CareerOutcome SimulateFight()
        {
            var opp = Opponent;
            var r = new CareerOutcome { played = false, round = 1 };
            if (opp == null) { r.winner = 0; r.method = FightMethod.Decision; return r; }
            float p = 1f / (1f + Mathf.Exp(-(FightRating(S.me) - FightRating(opp)) / 6f));
            float roll = Rand();
            int rounds = Mathf.Max(1, S.fight.rounds);
            if (roll < .03f) { r.winner = -1; r.method = FightMethod.Draw; r.round = rounds; r.time = 90; return r; }
            r.winner = Rand() < p ? 0 : 1;
            var w = r.winner == 0 ? S.me : opp; var l = r.winner == 0 ? opp : S.me;
            float finishChance = .25f + (w.Get(CareerAttr.Punching) + w.Get(CareerAttr.Kicking) - 2 * l.Get(CareerAttr.Chin)) / 300f
                               + Mathf.Max(0, w.Get(CareerAttr.Submissions) - l.Get(CareerAttr.Ground)) / 250f; // Build 008: a grappler finishes too
            if (Rand() < Mathf.Clamp(finishChance, .1f, .7f))
            {
                float subShare = Mathf.Clamp(.12f + (w.Get(CareerAttr.Submissions) - l.Get(CareerAttr.Ground)) / 120f, .04f, .45f), m = Rand();
                r.method = m < subShare ? FightMethod.Submission : m < subShare + (1f - subShare) * .55f ? FightMethod.KO : FightMethod.TKO;
                r.round = RandInt(1, rounds + 1); r.time = Range(10, 88);
            }
            else { r.method = FightMethod.Decision; r.round = rounds; r.time = 90; }
            return r;
        }

        /// <summary>Records a fight (played or simulated), pays out, moves the rankings and books what comes next.</summary>
        public void ApplyResult(CareerOutcome r)
        {
            if (!S.hasFight) return;
            var o = S.fight;
            var opp = Find(o.opp);
            var me = S.me;
            int rankBefore = RankOf(MeId);
            string oppRecord = opp != null ? opp.Record : "", oppRank = opp != null ? RankLabel(opp.id) : ""; // Build 013: for the record book
            bool won = r.winner == 0, draw = r.winner < 0;
            bool finish = r.method == FightMethod.KO || r.method == FightMethod.TKO || r.method == FightMethod.Submission;
            S.report.Clear();
            string how = draw ? "DRAW" : (finish ? (r.method == FightMethod.Submission ? "SUBMISSION" : r.method.ToString()) + " · ROUND " + r.round : "DECISION");
            S.headline = (won ? "WIN" : draw ? "DRAW" : "LOSS") + " · " + how + (opp != null ? " · vs " + opp.FullName.ToUpperInvariant() : "");

            // records
            if (won) { me.wins++; me.streak = Mathf.Max(1, me.streak + 1); if (finish) me.finishes++; if (opp != null) { opp.losses++; opp.streak = Mathf.Min(-1, opp.streak - 1); } }
            else if (draw) { me.draws++; if (opp != null) opp.draws++; }
            else { me.losses++; me.streak = Mathf.Min(-1, me.streak - 1); if (opp != null) { opp.wins++; opp.streak = Mathf.Max(1, opp.streak + 1); if (finish) opp.finishes++; } }

            // money
            int purse = o.purse, bonus = won ? o.winBonus : 0;
            if (S.missedWeight) { purse = Mathf.RoundToInt(purse * .8f); S.report.Add("Missed weight: 20% of the purse forfeited"); }
            int perf = won && finish && S.phase == CareerPhase.Pro ? 25000 : 0;
            int pay = purse + bonus + perf;
            S.money += pay;
            Log(r, o, opp, oppRecord, oppRank, pay); // Build 013
            if (pay > 0) S.report.Add("Paid " + CareerData.Money(pay) + (bonus > 0 ? " (incl. win bonus " + CareerData.Money(bonus) + ")" : "") + (perf > 0 ? " · PERFORMANCE BONUS " + CareerData.Money(perf) : ""));

            // hype, followers, skill points
            float hype = won ? 6 + (finish ? 5 : 0) + (o.title ? 8 : 0) + (o.rival ? 5 : 0) : draw ? 1 : -9;
            S.hype = Mathf.Clamp(S.hype + hype, 0, 100);
            float tv = o.house ? 1.6f : o.regional ? .5f : 1f;
            int fol = won ? Mathf.RoundToInt((3000 + S.hype * 500) * (finish ? 1.6f : 1f) * (o.title ? 3f : 1f) * tv) : Mathf.RoundToInt(400 * tv);
            S.followers += fol;
            int pts = won ? 2 + (finish ? 1 : 0) + (o.title ? 1 : 0) + (opp != null && RankOf(opp.id) < rankBefore ? 1 : 0) : 1;
            S.points += pts;
            S.report.Add($"Hype {(hype >= 0 ? "+" : "")}{hype:0} · followers +{CareerData.Followers(fol)} · {pts} skill points to spend");

            // rivalries (Build 013: the score between them, a bonus for settling a hot one, and a rival who wins again makes it hotter)
            bool vsRival = opp != null && S.rival == opp.id;
            if (vsRival) { if (won) S.rivalWins++; else if (!draw) S.rivalLosses++; }
            if (!won && !draw && opp != null && !vsRival) { SetRival(opp.id, 55f); S.rivalLosses = 1; S.report.Add(opp.FullName + " is now your rival"); }
            else if (vsRival && won)
            {
                float heat = S.rivalHeat;
                int bonusFans = Mathf.RoundToInt(heat * 900f);
                S.hype = Mathf.Clamp(S.hype + 4 + heat / 12f, 0, 100); S.followers += bonusFans;
                S.report.Add("RIVALRY SETTLED " + S.rivalWins + "-" + S.rivalLosses + " · hype +" + (4 + heat / 12f).ToString("0") + " · followers +" + CareerData.Followers(bonusFans));
                News("Settled the rivalry with " + opp.FullName + " (" + S.rivalWins + "-" + S.rivalLosses + ")");
                S.rival = ""; S.rivalHeat = 0f; S.rivalWins = S.rivalLosses = 0;
            }
            else if (vsRival && !draw) { S.rivalHeat = Mathf.Min(100f, S.rivalHeat + 20f); S.report.Add(opp.FullName + " beat you again (" + S.rivalWins + "-" + S.rivalLosses + "): the rivalry gets hotter"); }

            // what the result means
            switch (S.phase)
            {
                case CareerPhase.HouseEntry:
                    if (won)
                    {
                        S.phase = CareerPhase.House; S.houseRound = 1;
                        S.report.Add("You're in the " + HouseShow + "!");
                        News("Won the entry fight. Moving into the " + HouseShow);
                        S.pendingEvent = "coach_pick";
                    }
                    else ToRegional(0, "Didn't make the house. Time to grind on the " + Regional);
                    break;
                case CareerPhase.House:
                    SimHouseRound(won);
                    if (won && S.houseRound >= 3)
                    {
                        S.phase = CareerPhase.Pro; S.houseRound = 4;
                        S.hype = Mathf.Min(100, S.hype + 15); S.followers += 25000;
                        S.ranking.Add(MeId);
                        S.report.Add("FIGHT HOUSE CHAMPION · signed to " + Promotion);
                        News("Won the " + HouseShow + " final and signed with " + Promotion);
                    }
                    else if (won) { S.houseRound++; S.report.Add("Through to the " + HouseRoundName(S.houseRound).ToLowerInvariant()); }
                    else ToRegional(S.houseRound >= 2 ? 1 : 0, "Eliminated from the house in the " + HouseRoundName(S.houseRound).ToLowerInvariant() + ". The " + Regional + " is calling");
                    break;
                case CareerPhase.Regional:
                    if (won) S.regionalWins++;
                    if (S.regionalWins >= 2)
                    {
                        S.phase = CareerPhase.Pro; S.ranking.Add(MeId);
                        S.hype = Mathf.Min(100, S.hype + 8);
                        S.report.Add("Two regional wins: " + Promotion + " offers you a contract");
                        News("Signed with " + Promotion + " after two " + Regional + " wins");
                    }
                    break;
                case CareerPhase.Pro:
                    if (!draw && opp != null)
                    {
                        bool wasChamp = S.champion;
                        if (won) RankAfterFight(MeId, opp.id, o.title); else RankAfterFight(opp.id, MeId, o.title);
                        if (o.title && won)
                        {
                            S.champion = true;
                            if (wasChamp)
                            {
                                S.defenses++; S.report.Add("Title defense #" + S.defenses + " · reign " + Weeks(ReignWeeks));
                                SetDivisionRecord(S);
                                if (!S.recordBroken && S.defenses > S.recordDefenses)
                                {
                                    S.recordBroken = true;
                                    S.report.Add("NEW DIVISION RECORD: " + S.defenses + " TITLE DEFENSES (passing " + S.recordHolder + ")");
                                    News("New division record: " + S.defenses + " title defenses, passing " + S.recordHolder);
                                }
                            }
                            else { S.titleWins++; S.reignStart = S.week; S.report.Add("AND NEW " + Division + " CHAMPION!"); News("Won the " + Division + " title"); }
                        }
                        else if (o.title && !won && wasChamp)
                        {
                            S.longestReign = LongestReign; S.reignStart = -1;
                            S.champion = false; S.report.Add("Lost the title"); News("Lost the " + Division + " title to " + opp.FullName);
                        }
                    }
                    int rankAfter = RankOf(MeId);
                    if (rankAfter != rankBefore) S.report.Add("Ranking: " + RankName(rankBefore) + " » " + RankName(rankAfter));
                    break;
            }

            // Build 013: the face goes into the career (a played fight's as it ended, a simulated one's worked out from the result)
            CarryFace(r.face ?? SimFace(r));
            foreach (var line in WoundLines(false)) if (line.StartsWith("Cut") || line.Contains("swollen")) S.report.Add("DOCTOR: " + line);

            // aftermath: injury from a knockout loss, fatigue resets, camp extras end
            if (!won && finish && Rand() < .35f) S.report.Add(Injure(RandInt(2, 5)));
            if (!won && !draw && finish)
            {
                int ci = (int)CareerAttr.Chin;
                S.me.a[ci] = Mathf.Max(30, S.me.a[ci] - 2);
                S.report.Add("Knockout losses add up: CHIN -2");
            }
            S.fatigue = 30; S.xpBoost = 0; S.missedWeight = false; S.hasFight = false;
            S.legacy = LegacyScore();
            News((won ? "Beat " : draw ? "Drew with " : "Lost to ") + (opp != null ? opp.FullName : "?") + " · " + how);

            if (S.phase == CareerPhase.House && S.houseRound <= 3) BookHouseRound();
            else if (S.phase == CareerPhase.Regional) BookRegional();
            else if (S.phase == CareerPhase.Pro)
            {
                // time off (a medical suspension after a knockout) before the next offers arrive
                S.restWeeks = won ? (finish ? 5 : 6) : draw ? 6 : (finish ? 12 : 8);
                S.offers.Clear();
                S.report.Add("Time off: new offers in " + S.restWeeks + " weeks" + (!won && finish ? " (medical suspension)" : ""));
            }
            S.week++;
            S.energy = S.injuryWeeks > 0 ? 2 : 3;
            if (S.me.age >= 40 && S.phase == CareerPhase.Pro && string.IsNullOrEmpty(S.pendingEvent)) S.pendingEvent = "retire_call";
        }

        static string RankName(int r) => r == 0 ? "CHAMPION" : r <= 15 ? "#" + r : "UNRANKED";

        void ToRegional(int wins, string news)
        {
            S.phase = CareerPhase.Regional; S.regionalWins = wins;
            S.report.Add(news);
            News(news);
        }

        /// <summary>The rest of the Fight House bracket after the player's fight in this round.</summary>
        void SimHouseRound(bool playerWon)
        {
            var next = new List<string>();
            for (int i = 0; i + 1 < S.house.Count; i += 2)
            {
                string a = S.house[i], b = S.house[i + 1];
                if (a == MeId || b == MeId) { next.Add(playerWon ? MeId : (a == MeId ? b : a)); continue; }
                var fa = Find(a); var fb = Find(b);
                float pa = 1f / (1f + Mathf.Exp(-(fa.Overall - fb.Overall) / 6f));
                bool aw = Rand() < pa;
                (aw ? fa : fb).wins++; (aw ? fb : fa).losses++;
                next.Add(aw ? a : b);
                News(HouseShow + ": " + (aw ? fa : fb).FullName + " def. " + (aw ? fb : fa).FullName);
            }
            S.house = next;
            // the player is always first in the bracket while still alive
            int me = S.house.IndexOf(MeId);
            if (me > 0) { S.house.RemoveAt(me); S.house.Insert(0, MeId); }
        }

        public int LegacyScore() => S.me.wins * 10 + S.me.finishes * 5 + S.titleWins * 60 + S.defenses * 35 + (S.champion ? 25 : 0) + S.followers / 20000
                                    + (S.recordBroken ? 40 : 0); // Build 013

        public void Retire()
        {
            S.longestReign = LongestReign; // Build 013
            S.phase = CareerPhase.Retired; S.hasFight = false; S.offers.Clear(); S.pendingEvent = "";
            S.legacy = LegacyScore();
            S.inducted = HallWorthy(S);
            News("Retired with a record of " + S.me.Record + " · legacy " + S.legacy);
            if (S.inducted) News((FirstBallot(S) ? "First-ballot " : "") + "Hall of Fame: " + S.me.FullName + " is inducted into the " + Promotion + " Hall of Fame");
        }

        /// <summary>Build 013: have they fought before (in the record book)?</summary>
        public bool Met(string oppId)
        {
            if (S.history == null || string.IsNullOrEmpty(oppId)) return false;
            foreach (var b in S.history) if (b.oppId == oppId) return true;
            return false;
        }

        // ------------------------------------------------------------ events
        void MaybeEvent()
        {
            if (!string.IsNullOrEmpty(S.pendingEvent) || Rand() > .45f) return;
            var pool = new List<CareerEventDef>();
            foreach (var e in CareerEvents.All)
                if (!e.special && (!e.once || !S.seen.Contains(e.id)) && (e.when == null || e.when(this))) pool.Add(e);
            if (pool.Count == 0) return;
            S.pendingEvent = Pick(pool).id;
        }

        public CareerEventDef PendingEvent => string.IsNullOrEmpty(S.pendingEvent) ? null : CareerEvents.Get(S.pendingEvent);

        public string Fill(string text)
        {
            var opp = Opponent; var rival = string.IsNullOrEmpty(S.rival) ? null : Find(S.rival);
            var champ = S.ranking.Count > 0 ? Find(S.ranking[0]) : null;
            return text.Replace("{opp}", opp != null ? opp.FullName : "your next opponent")
                .Replace("{rival}", rival != null ? rival.FullName : "a rival")
                .Replace("{champ}", champ != null && champ != S.me ? champ.FullName : "the champion")
                .Replace("{me}", S.me.FullName).Replace("{gap}", (S.weightGap * 2.2046f).ToString("0.0"))
                .Replace("{show}", HouseShow).Replace("{promo}", Promotion);
        }

        /// <summary>Applies a choice of the pending event and returns its news line.</summary>
        public string Choose(int choice)
        {
            var e = PendingEvent;
            if (e == null) return "";
            S.pendingEvent = "";
            if (!S.seen.Contains(e.id)) S.seen.Add(e.id);
            if (choice < 0 || choice >= e.choices.Length) choice = 0;
            var c = e.choices[choice];
            S.hype = Mathf.Clamp(S.hype + c.hype, 0, 100);
            S.followers = Mathf.Max(0, S.followers + c.followers);
            S.money = Mathf.Max(0, S.money + c.money);
            S.fatigue = Mathf.Clamp(S.fatigue + c.fatigue, 0, 100);
            S.energy = Mathf.Clamp(S.energy + c.energy, 0, 4);
            S.weightGap = Mathf.Max(0, S.weightGap + c.weight);
            S.points += c.points;
            if (c.xp > 0) AddXp(c.xpAttr, c.xp);
            if (!string.IsNullOrEmpty(c.coach)) S.coach = c.coach;
            if (c.rival)
            {
                var target = S.hasFight ? S.fight.opp : S.ranking.Count > 3 ? S.ranking[Mathf.Clamp(RankOf(MeId) - 2, 1, S.ranking.Count - 1)] : "";
                if (!string.IsNullOrEmpty(target) && target != MeId) SetRival(target, 35f);
            }
            string line = Fill(c.result);
            if (c.injuryChance > 0 && Rand() < c.injuryChance) line += " · " + Injure(RandInt(1, 3));
            if (c.retire) { Retire(); return line; }
            if (!string.IsNullOrEmpty(line)) News(line);
            if (S.phase == CareerPhase.Pro && !S.hasFight && S.offers.Count == 0 && S.restWeeks <= 0) MakeOffers();
            return line;
        }

        // ------------------------------------------------------------ fight engine bridge
        /// <summary>Fight-engine definition for a career fighter (attributes become the sim's multipliers).</summary>
        public FighterDef ToDef(CareerFighter c, string id, CombatData data, bool forFight)
        {
            FighterDef baseDef = !string.IsNullOrEmpty(c.rosterId) ? data.Fighter(c.rosterId) : null;
            var def = baseDef != null ? JsonUtility.FromJson<FighterDef>(JsonUtility.ToJson(baseDef)) : new FighterDef();
            def.id = id;
            def.name = c.LastName.ToUpperInvariant();
            def.nickname = c.nickname;
            def.stance = c.stance;
            def.model = c.model;
            if (baseDef == null) def.portrait = c.model;
            def.height = c.height;
            def.power = 1; def.speed = 1;
            bool me = c == S.me;
            def.chin = CareerData.Mult(c.Get(CareerAttr.Chin)) * (me && forFight && S.injuryWeeks > 0 ? .94f : 1f);
            def.cardio = CareerData.Mult(c.Get(CareerAttr.Cardio)) * (me && forFight ? 1f - S.fatigue / 250f : 1f) * (me && forFight && S.missedWeight ? .95f : 1f);
            def.reach = 1f + (c.height - 1.8f) * .3f;
            def.fullName = c.FullName.ToUpperInvariant();
            def.hometown = c.hometown;
            def.record = c.Record;
            def.weightClass = (S.women ? "Women's " : "") + S.weightClass;
            int inches = Mathf.RoundToInt(c.height / .0254f);
            def.heightText = (inches / 12) + "'" + (inches % 12) + "\"";
            def.weightText = LimitLbs + " LB";
            def.champion = c == S.me ? S.champion : RankOf(c.id) == 0 && S.phase == CareerPhase.Pro;
            def.trainingPartner = false;
            def.placeholderIdentity = baseDef == null || baseDef.placeholderIdentity;
            def.moveLevels = MovesOf(c); // Build 013: what they have learned (everyone else: their style's set)
            if (me && forFight) def.startFace = StartFace(); // the face from the last fight, if it has not healed
            // Build 007 look: invented fighters only (roster fighters keep the owner's art)
            if (baseDef == null)
            {
                int hs, hc, sc, tc, ss, sk;
                if (me) { hs = c.hair; hc = c.hairColor; sc = c.shorts; tc = c.trim; ss = c.shortsStyle; sk = c.skin; }
                else
                {
                    LookFor(c.id, S.women, out hs, out hc, out sc, out tc, out ss);
                    sk = SkinFor(c.id); // Build 016: the world's fighters in every skin tone
                    // the bodies have much the same face, so an opponent with the player's hair would look like a twin, and two pairs
                    // of the same shorts are hard to tell apart in a scramble
                    if (hs == S.me.hair) hs = S.women ? (hs == 6 ? 8 : 6) : (hs == 3 ? 2 : 3);
                    if (sc == S.me.shorts) { sc = tc; tc = S.me.shorts; }
                }
                ApplyLook(def, hs, hc, sc, tc, ss, sk);
            }
            return def;
        }

        /// <summary>Copies a look (palette indices) onto a fight definition.</summary>
        public static void ApplyLook(FighterDef def, int hair, int hairColor, int shorts, int trim, int shortsStyle, int skin = 0)
        {
            def.skinTone = Mathf.Clamp(skin, 0, FighterLook.SkinTones.Length - 1);
            def.hairStyle = Mathf.Clamp(hair, 0, FighterLook.HairStyles.Length - 1);
            def.hair = FighterLook.Pick(FighterLook.HairColors, hairColor);
            def.shorts = FighterLook.Pick(FighterLook.ShortsColors, shorts);
            def.shortsTrim = FighterLook.Pick(FighterLook.ShortsColors, trim);
            def.shortsStyle = Mathf.Clamp(shortsStyle, 0, FighterLook.ShortsStyles.Length - 1);
            def.paintShorts = true;
        }

        /// <summary>Build 016: a generated fighter's skin tone from their id (its own hash: LookFor's choices stay as they were).</summary>
        public static int SkinFor(string id)
        {
            uint h = 2654435761;
            foreach (char ch in id ?? "") { h ^= ch; h *= 16777619; }
            h ^= h >> 15; h *= 0x2c1b3c6d; h ^= h >> 12;
            int[] pool = { 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5 };
            return pool[h % (uint)pool.Length];
        }

        /// <summary>A generated fighter's look from their id: stable across saves and loads, and it never draws on the career's
        /// random stream (so seeded careers play out exactly as before).</summary>
        public static void LookFor(string id, bool women, out int hair, out int hairColor, out int shorts, out int trim, out int shortsStyle)
        {
            uint h = 2166136261;
            foreach (char ch in id ?? "") { h ^= ch; h *= 16777619; }
            uint Next() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return h; }
            int[] menHair = { 0, 0, 1, 1, 2, 2, 3, 3, 5, 6, 7, 4, 9, 10 }, womenHair = { 8, 8, 6, 6, 7, 10, 5, 1 };
            int[] natural = { 0, 0, 0, 0, 1, 1, 1, 2, 2, 3, 4, 5, 6, 7, 8 };
            var pool = women ? womenHair : menHair;
            hair = pool[Next() % (uint)pool.Length];
            hairColor = natural[Next() % (uint)natural.Length];
            shorts = (int)(Next() % (uint)FighterLook.ShortsColors.Length);
            trim = (shorts + 1 + (int)(Next() % (uint)(FighterLook.ShortsColors.Length - 1))) % FighterLook.ShortsColors.Length;
            shortsStyle = (int)(Next() % (uint)FighterLook.ShortsStyles.Length);
        }

        public StyleDef ToStyle(CareerFighter c, string id, CombatData data)
        {
            var b = data.Style(c.style);
            var s = JsonUtility.FromJson<StyleDef>(JsonUtility.ToJson(b));
            s.id = id;
            s.punchPower = CareerData.Mult(c.Get(CareerAttr.Punching));
            s.kickPower = CareerData.Mult(c.Get(CareerAttr.Kicking));
            s.punchSpeed = CareerData.SpeedMult(c.Get(CareerAttr.HandSpeed));
            s.kickSpeed = CareerData.SpeedMult(c.Get(CareerAttr.KickSpeed));
            s.footSpeed = CareerData.SpeedMult(c.Get(CareerAttr.Footwork));
            s.clinch = CareerData.Mult(c.Get(CareerAttr.Clinch));
            s.takedown = CareerData.Mult(c.Get(CareerAttr.Takedowns));
            s.sprawl = CareerData.Mult(c.Get(CareerAttr.TakedownDefense));
            s.ground = CareerData.Mult(c.Get(CareerAttr.Ground));
            // Build 008: holds. The skill widens the gold; how often a CPU goes for one follows the skill around its style
            s.submission = CareerData.Mult(c.Get(CareerAttr.Submissions));
            s.subBias = Mathf.Clamp01(b.subBias * Mathf.Lerp(.6f, 1.5f, Mathf.InverseLerp(30f, 90f, c.Get(CareerAttr.Submissions))));
            return s;
        }

        /// <summary>Registers the player and opponent with the fight data under fixed ids (they never appear in fighter select).</summary>
        public void RegisterForFight(CombatData data, string meId, string oppId)
        {
            data.SetRuntimeFighter(ToDef(S.me, meId, data, true), ToStyle(S.me, meId + "_style", data));
            var opp = Opponent;
            if (opp == null) return;
            var d = ToDef(opp, oppId, data, true); var st = ToStyle(opp, oppId + "_style", data);
            Approach(S.fight.approach, d, st); // Build 013: how the press conference left them
            data.SetRuntimeFighter(d, st);
        }

        /// <summary>Build 014: the two of them for the record book's highlights (the opponent of that fight, as they are now).</summary>
        public void RegisterForBook(CombatData data, string meId, string oppId, CareerFighter opp)
        {
            data.SetRuntimeFighter(ToDef(S.me, meId, data, true), ToStyle(S.me, meId + "_style", data));
            if (opp != null) data.SetRuntimeFighter(ToDef(opp, oppId, data, true), ToStyle(opp, oppId + "_style", data));
        }

        // ------------------------------------------------------------ save / load
        public bool Save()
        {
            try
            {
                string path = SavePath, tmp = path + ".tmp", bak = path + ".bak";
                File.WriteAllText(tmp, JsonUtility.ToJson(S));
                // Build 019: the last good save stays as a backup, so a file damaged later (the phone died while writing, a full disk)
                // costs one fight at most instead of the career
                if (File.Exists(path)) { if (Read(path) != null) File.Copy(path, bak, true); File.Delete(path); }
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Octagon career: save failed: " + e.Message); return false; }
        }

        public static bool HasSave => File.Exists(SavePath) || File.Exists(SavePath + ".tmp") || File.Exists(SavePath + ".bak");
        /// <summary>Build 019: the last load came from the backup (or the half-written save) because the save itself was damaged.</summary>
        public static bool LoadedFromBackup { get; private set; }

        /// <summary>Build 007: new hair or shorts for the fighter of a running career.</summary>
        public void SetLook(CareerCreateSpec s)
        {
            var me = Me;
            me.hair = s.hair; me.hairColor = s.hairColor; me.shorts = s.shorts; me.trim = s.trim; me.shortsStyle = s.shortsStyle;
            me.skin = s.skin;
        }

        /// <summary>Build 007: the picture of the created fighter, next to the save.</summary>
        public static string PortraitPath => Path.ChangeExtension(SavePath, ".png");
        public static void DeletePortrait()
        {
            try { if (File.Exists(PortraitPath)) File.Delete(PortraitPath); } catch (Exception) { }
        }

        /// <summary>One save file read and checked, or null when it is missing, cut short or not a career.</summary>
        static CareerSave Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var s = JsonUtility.FromJson<CareerSave>(File.ReadAllText(path));
                return s == null || s.me == null || s.me.a == null || s.me.a.Length < 11 ? null : s;
            }
            catch (Exception) { return null; }
        }

        public static CareerEngine Load()
        {
            try
            {
                // Build 016: the game ended between the two steps of Save (the old save deleted, the new one not yet renamed).
                // Build 019: a damaged save falls back to the half-written one, then to the backup of the last good save; the career is never
                // treated as gone while one of them reads.
                LoadedFromBackup = false;
                var s = Read(SavePath);
                if (s == null) { s = Read(SavePath + ".tmp") ?? Read(SavePath + ".bak"); LoadedFromBackup = s != null && File.Exists(SavePath); }
                if (s == null) return null;
                s.world ??= new List<CareerFighter>(); s.ranking ??= new List<string>(); s.house ??= new List<string>();
                Migrate(s);
                s.offers ??= new List<CareerOffer>(); s.seen ??= new List<string>(); s.news ??= new List<string>(); s.report ??= new List<string>();
                if (s.xp == null || s.xp.Length != CareerData.AttrCount) s.xp = new float[CareerData.AttrCount];
                s.fight ??= new CareerOffer();
                return new CareerEngine(s);
            }
            catch (Exception e) { Debug.LogWarning("Octagon career: save could not be read: " + e.Message); return null; }
        }

        /// <summary>Build 008: a save from Build 007 has eleven attributes. Everyone gets SUBMISSIONS from their ground game and style
        /// (a wrestler a little less, a boxer much less), and the XP for it starts at nothing. The career goes on where it was.</summary>
        public static void Migrate(CareerSave s)
        {
            void Pad(CareerFighter f)
            {
                if (f == null || f.a == null || f.a.Length >= CareerData.AttrCount) return;
                var a = new int[CareerData.AttrCount];
                Array.Copy(f.a, a, f.a.Length);
                int ground = f.a.Length > (int)CareerAttr.Ground ? f.a[(int)CareerAttr.Ground] : 45;
                int off = f.style == "boxer" ? -10 : f.style == "muaythai" ? -6 : f.style == "wrestler" ? -4 : 0;
                for (int i = f.a.Length; i < a.Length; i++) a[i] = Mathf.Clamp(ground + off, 25, 96);
                f.a = a;
            }
            Pad(s.me);
            foreach (var f in s.world) Pad(f);
            if (s.xp == null) s.xp = new float[CareerData.AttrCount];
            else if (s.xp.Length != CareerData.AttrCount) { var x = new float[CareerData.AttrCount]; Array.Copy(s.xp, x, Mathf.Min(s.xp.Length, x.Length)); s.xp = x; }
            if (s.version < 2) s.version = 2;
            // Build 013: a save from before keeps the special moves its skills are good enough for, starts the record book now, and its face
            // is clean
            if (s.version < 3 || s.me.moves == null || s.me.moves.Length == 0) GrandfatherMoves(s); // (a legend from an older book, too)
            if (s.version < 3) { s.aux = s.seed ^ 0x5bd1e995; s.version = 3; }
            new CareerEngine(s).EnsureMoves();
            s.wounds ??= new CareerWounds();
            s.history ??= new List<CareerBout>();
            if (s.aux == 0) s.aux = s.seed ^ 0x5bd1e995;
            if (s.champion && s.reignStart < 0) s.reignStart = s.week;
            SetDivisionRecord(s);
        }

        public static void DeleteSave()
        {
            try { foreach (var f in new[] { SavePath, SavePath + ".tmp", SavePath + ".bak" }) if (File.Exists(f)) File.Delete(f); } catch (Exception) { } // Build 019: the backup too
            DeletePortrait();
        }
    }
}
