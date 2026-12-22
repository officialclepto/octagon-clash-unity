using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013: the record book. Every fight of the career goes in (who, how, when, the purse), and the career's bests come out of it: the
    /// win streak, the fastest finish, the most strikes landed, the title fights and the longest reign. The division has a record for title
    /// defenses held by a champion of old; a champion who passes it is told so. A retired career goes into the Hall of Fame
    /// (<see cref="CareerHall"/>) when it was good enough.
    /// </summary>
    public sealed partial class CareerEngine
    {
        public const int HallLegacy = 450, FirstBallotLegacy = 900;

        public static bool HallWorthy(CareerSave s) => s.legacy >= HallLegacy || s.titleWins >= 2 || s.titleWins >= 1 && s.defenses >= 2;
        public static bool FirstBallot(CareerSave s) => s.legacy >= FirstBallotLegacy;

        public int ReignWeeks => S.champion && S.reignStart >= 0 ? Mathf.Max(0, S.week - S.reignStart) : 0;
        public int LongestReign => Mathf.Max(S.longestReign, ReignWeeks);

        public static string Weeks(int w) => w >= 52 ? (w / 52) + " yr" + (w % 52 > 0 ? " " + (w % 52) + " wk" : "") : w + " wk";
        public static string Clock(int round, float time) { int t = Mathf.Clamp(Mathf.RoundToInt(time), 0, 599); return "R" + Mathf.Max(1, round) + " " + (t / 60) + ":" + (t % 60).ToString("00"); }

        static string MethodName(FightMethod m) => m == FightMethod.Submission ? "SUB" : m == FightMethod.Decision ? "DEC" : m == FightMethod.Draw ? "DRAW" : m.ToString();

        /// <summary>The division's record for title defenses, held by a champion of old (from the career's seed: no dice drawn).</summary>
        static void SetDivisionRecord(CareerSave s)
        {
            if (!string.IsNullOrEmpty(s.recordHolder)) return;
            float a = Hash01("record" + s.seed, s.weightClass), b = Hash01("holder" + s.seed, s.weightClass), c = Hash01("last" + s.seed, s.weightClass);
            var firsts = s.women ? CareerData.WomenFirst : CareerData.FirstNames;
            s.recordHolder = firsts[Mathf.Min(firsts.Length - 1, (int)(b * firsts.Length))] + " " + CareerData.LastNames[Mathf.Min(CareerData.LastNames.Length - 1, (int)(c * CareerData.LastNames.Length))];
            s.recordDefenses = 4 + Mathf.Min(3, (int)(a * 4));
        }

        /// <summary>A fight into the book (the opponent's record as it was before it).</summary>
        void Log(CareerOutcome r, CareerOffer o, CareerFighter opp, string oppRecord, string oppRank, int pay)
        {
            S.history ??= new List<CareerBout>();
            bool won = r.winner == 0, draw = r.winner < 0;
            bool finish = r.method == FightMethod.KO || r.method == FightMethod.TKO || r.method == FightMethod.Submission;
            S.history.Insert(0, new CareerBout
            {
                week = S.week, result = won ? 1 : draw ? 0 : -1, oppId = opp != null ? opp.id : "", opp = opp != null ? opp.FullName : "?", oppRecord = oppRecord, rank = oppRank, billing = o.billing,
                method = draw ? "DRAW" : MethodName(r.method), round = r.round, time = r.time, title = o.title, rival = o.rival, played = r.played, finish = finish && !draw,
                landed = r.landed, thrown = r.thrown, knockdowns = r.knockdowns, takedowns = r.takedowns, pay = pay,
            });
            while (S.history.Count > 200) S.history.RemoveAt(S.history.Count - 1);
            S.bestStreak = Mathf.Max(S.bestStreak, S.me.streak);
        }

        /// <summary>A fight of the book in one line: "W · KO R1 0:38 · vs Name (12-3)".</summary>
        public static string BoutLine(CareerBout b) =>
            (b.result > 0 ? "W" : b.result < 0 ? "L" : "D") + " · " + b.method + (b.method == "DEC" || b.method == "DRAW" ? "" : " " + Clock(b.round, b.time)) + " · vs " + b.opp;

        /// <summary>The career's records, for the record book.</summary>
        public string RecordText()
        {
            var me = S.me; var h = S.history ?? new List<CareerBout>();
            int ko = 0, sub = 0, dec = 0, titleW = 0, titleL = 0, mostLanded = -1, fastest = -1;
            float fastestT = float.MaxValue;
            for (int i = 0; i < h.Count; i++)
            {
                var b = h[i];
                if (b.result > 0) { if (b.method == "SUB") sub++; else if (b.method == "KO" || b.method == "TKO") ko++; else dec++; }
                if (b.title) { if (b.result > 0) titleW++; else if (b.result < 0) titleL++; }
                if (b.played && (mostLanded < 0 || b.landed > h[mostLanded].landed)) mostLanded = i;
                if (b.result > 0 && b.finish)
                {
                    float t = (b.round - 1) * 300f + b.time;
                    if (t < fastestT) { fastestT = t; fastest = i; }
                }
            }
            var sb = new StringBuilder();
            sb.Append("<b>CAREER ").Append(me.Record).Append("</b>  ·  ").Append(me.finishes).Append(me.finishes == 1 ? " finish\n" : " finishes\n");
            int earlier = Mathf.Max(0, me.wins + me.losses + me.draws - h.Count); // a save from before the book (Build 012), or past its 200 fights
            if (earlier > 0) sb.Append(earlier).Append(earlier == 1 ? " earlier fight is" : " earlier fights are").Append(" not in the book\n");
            sb.Append("Wins by KO/TKO ").Append(ko).Append("  ·  submission ").Append(sub).Append("  ·  decision ").Append(dec).Append('\n');
            if (titleW + titleL > 0 || S.titleWins > 0) sb.Append("Title fights ").Append(titleW).Append('-').Append(titleL).Append("  ·  defenses ").Append(S.defenses).Append("  ·  longest reign ").Append(Weeks(LongestReign)).Append('\n');
            sb.Append("Best win streak ").Append(Mathf.Max(S.bestStreak, me.streak)).Append('\n');
            if (fastest >= 0) sb.Append("Fastest finish: ").Append(h[fastest].method).Append(' ').Append(Clock(h[fastest].round, h[fastest].time)).Append(" vs ").Append(h[fastest].opp).Append('\n');
            if (mostLanded >= 0 && h[mostLanded].landed > 0) sb.Append("Most strikes landed: ").Append(h[mostLanded].landed).Append(" vs ").Append(h[mostLanded].opp).Append('\n');
            var w = W;
            if (w.cuts > 0) sb.Append("Cuts ").Append(w.cuts).Append(w.reopened > 0 ? "  ·  " + w.reopened + " opened again" : "").Append('\n');
            SetDivisionRecord(S);
            sb.Append("\n<color=#ffd27a>DIVISION RECORD: ").Append(S.recordBroken ? S.defenses : S.recordDefenses).Append(" TITLE DEFENSES</color>\n");
            sb.Append(S.recordBroken ? "Held by you: you passed " + S.recordHolder + "'s " + S.recordDefenses + "." : "Held by " + S.recordHolder + ", champion of old." + (S.champion ? " You have " + S.defenses + "." : ""));
            if (h.Count == 0) sb.Append("\n\nNo fights in the book yet.");
            return sb.ToString();
        }

        /// <summary>One fight of the book, for its card.</summary>
        public static string BoutText(CareerBout b)
        {
            var sb = new StringBuilder();
            sb.Append("<b>").Append(b.result > 0 ? "WIN" : b.result < 0 ? "LOSS" : "DRAW").Append("</b>  ·  ").Append(b.method == "DEC" ? "DECISION" : b.method == "SUB" ? "SUBMISSION" : b.method);
            if (b.method != "DEC" && b.method != "DRAW") sb.Append("  ·  ").Append(Clock(b.round, b.time));
            sb.Append('\n').Append(b.billing).Append('\n');
            sb.Append("vs ").Append(b.opp).Append(string.IsNullOrEmpty(b.oppRecord) ? "" : " (" + b.oppRecord + ")").Append(string.IsNullOrEmpty(b.rank) || b.rank == "NR" ? "" : "  ·  " + b.rank).Append('\n');
            sb.Append("WEEK ").Append(b.week % 52 + 1).Append(" · YEAR ").Append(b.week / 52 + 1).Append('\n');
            if (b.played) sb.Append("Landed ").Append(b.landed).Append(" of ").Append(b.thrown).Append("  ·  knockdowns ").Append(b.knockdowns).Append("  ·  takedowns ").Append(b.takedowns).Append('\n');
            else sb.Append("Simulated\n");
            if (b.pay > 0) sb.Append("Paid ").Append(CareerData.Money(b.pay)).Append('\n');
            if (b.title) sb.Append("<color=#ffd27a>TITLE FIGHT</color>\n");
            if (b.rival) sb.Append("<color=#ff8070>AGAINST YOUR RIVAL</color>\n");
            if (!string.IsNullOrEmpty(b.reel)) sb.Append("<color=#ffd27a>▶ HIGHLIGHTS: press to watch</color>\n"); // Build 014
            return sb.ToString();
        }
    }
}
