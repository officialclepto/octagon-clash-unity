using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>Build 013: a finished career in the Hall of Fame book.</summary>
    [Serializable]
    public sealed class HallEntry
    {
        public string id = "", name = "", nickname = "", division = "", record = "", model = "cf_ath";
        public int finishes, titleWins, defenses, legacy, age, years, bestStreak, longestReign;
        public bool inducted, firstBallot, champion;
    }

    [Serializable]
    public sealed class HallBook
    {
        public int version = 1;
        public List<HallEntry> careers = new List<HallEntry>();
    }

    /// <summary>
    /// Build 013: every career that ends goes into one book next to the career save (a new career leaves it alone, and taking a fighter out of
    /// FIGHTER SELECT does not take them out of it). The good ones are inducted into the Hall of Fame: a legacy of 450, two titles, or a title
    /// defended twice; 900 is a first-ballot induction.
    /// </summary>
    public static class CareerHall
    {
        static string Stem => Path.Combine(Path.GetDirectoryName(CareerEngine.SavePath) ?? "", Path.GetFileNameWithoutExtension(CareerEngine.SavePath));
        public static string BookPath => Stem + "_hall.json";

        public static HallBook Read()
        {
            try
            {
                string path = File.Exists(BookPath) ? BookPath : BookPath + ".tmp";
                if (File.Exists(path))
                {
                    var b = JsonUtility.FromJson<HallBook>(File.ReadAllText(path));
                    if (b != null && b.careers != null) { b.careers.RemoveAll(e => e == null || string.IsNullOrEmpty(e.id)); return b; }
                }
            }
            catch (Exception e) { Debug.LogWarning("Octagon hall of fame: could not be read: " + e.Message); }
            return new HallBook();
        }

        static void Write(HallBook b)
        {
            try
            {
                string path = BookPath, tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(b));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { Debug.LogWarning("Octagon hall of fame: could not be saved: " + e.Message); }
        }

        /// <summary>A retired career goes into the book, once (added: this time). Null while it is still running.</summary>
        public static HallEntry Add(CareerEngine c, out bool added)
        {
            added = false;
            var s = c?.S;
            if (s == null || s.me == null || s.phase != CareerPhase.Retired) return null;
            var book = Read(); string id = CareerLegends.IdOf(s);
            var e = book.careers.Find(x => x.id == id);
            if (e != null) return e;
            added = true;
            e = new HallEntry
            {
                id = id, name = s.me.FullName, nickname = s.me.nickname ?? "", division = c.Division, record = s.me.Record, model = s.me.model,
                finishes = s.me.finishes, titleWins = s.titleWins, defenses = s.defenses, legacy = s.legacy, age = s.me.age, years = Mathf.Max(1, s.week / 52 + 1),
                bestStreak = Mathf.Max(s.bestStreak, s.me.streak), longestReign = c.LongestReign, champion = s.champion,
                inducted = CareerEngine.HallWorthy(s), firstBallot = CareerEngine.HallWorthy(s) && CareerEngine.FirstBallot(s),
            };
            book.careers.Add(e);
            book.careers.Sort((a, b) => a.inducted != b.inducted ? (a.inducted ? -1 : 1) : b.legacy.CompareTo(a.legacy));
            Write(book);
            return e;
        }

        /// <summary>Tests: an empty book.</summary>
        public static void DeleteAll()
        {
            try { File.Delete(BookPath); File.Delete(BookPath + ".tmp"); } catch (Exception) { }
        }

        public static string Honor(HallEntry e) => e.inducted ? (e.firstBallot ? "HALL OF FAME · FIRST BALLOT" : "HALL OF FAME") : "NOT INDUCTED";
    }
}
