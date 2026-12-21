using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>The fighter of a finished career, as good as on the last day.</summary>
    [Serializable]
    public sealed class CareerLegend
    {
        public string id = "";       // "legend_" and the seed of the career: one career, one fighter
        public CareerFighter me = new CareerFighter();
        public string weightClass = "Lightweight";
        public bool women, champion; // champion: retired with the belt
        public int titleWins, defenses, legacy;
    }

    [Serializable]
    public sealed class CareerLegendBook
    {
        public int version = 1;
        public List<CareerLegend> fighters = new List<CareerLegend>();
    }

    /// <summary>
    /// Build 009: the fighters the player took through a whole career. FIGHTER SELECT shows the owner's roster and these; the create-a-fighter bodies
    /// themselves are the training partners of the career gym and cannot be picked. They are kept in one JSON file next to the career save, with a
    /// picture for the photo grid and a full-body one for the versus screen and the tape, so starting a new career leaves them alone.
    /// </summary>
    public static class CareerLegends
    {
        public const string Prefix = "legend_";

        public static string IdOf(CareerSave s) => Prefix + unchecked((uint)s.seed);
        static string Stem => Path.Combine(Path.GetDirectoryName(CareerEngine.SavePath) ?? "", Path.GetFileNameWithoutExtension(CareerEngine.SavePath));
        public static string BookPath => Stem + "_roster.json";
        static string PicturePath(string id, bool full) => Stem + "_" + id + (full ? "_pose.png" : ".png");

        // ------------------------------------------------------------ the book
        public static CareerLegendBook Read()
        {
            try
            {
                string path = File.Exists(BookPath) ? BookPath : BookPath + ".tmp"; // the game ended between the two steps of Write
                if (File.Exists(path))
                {
                    var b = JsonUtility.FromJson<CareerLegendBook>(File.ReadAllText(path));
                    if (b != null && b.fighters != null)
                    {
                        b.fighters.RemoveAll(l => l == null || string.IsNullOrEmpty(l.id) || l.me == null || l.me.a == null || l.me.a.Length < 11);
                        return b;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("Octagon roster: the career fighters could not be read: " + e.Message); }
            return new CareerLegendBook();
        }

        static void Write(CareerLegendBook b)
        {
            try
            {
                string path = BookPath, tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(b));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { Debug.LogWarning("Octagon roster: the career fighters could not be saved: " + e.Message); }
        }

        /// <summary>A finished career: its fighter goes into the book, once. Null while the career is still running.</summary>
        public static CareerLegend Add(CareerSave s)
        {
            if (s == null || s.me == null || s.phase != CareerPhase.Retired) return null;
            var book = Read(); string id = IdOf(s);
            var l = book.fighters.Find(x => x.id == id);
            if (l != null) return l;
            l = new CareerLegend
            {
                id = id, me = JsonUtility.FromJson<CareerFighter>(JsonUtility.ToJson(s.me)), weightClass = s.weightClass, women = s.women,
                champion = s.champion, titleWins = s.titleWins, defenses = s.defenses, legacy = s.legacy,
            };
            book.fighters.Add(l);
            Write(book);
            return l;
        }

        public static void Remove(string id)
        {
            var book = Read();
            if (book.fighters.RemoveAll(l => l.id == id) > 0) Write(book);
            foreach (bool full in new[] { false, true })
                try { File.Delete(PicturePath(id, full)); } catch (Exception) { }
        }

        /// <summary>Tests: an empty book.</summary>
        public static void DeleteAll()
        {
            foreach (var l in Read().fighters) Remove(l.id);
            try { File.Delete(BookPath); File.Delete(BookPath + ".tmp"); } catch (Exception) { }
        }

        // ------------------------------------------------------------ the fighter
        /// <summary>Their fight definition: the skills and the look they retired with. The picture is the one of their body until they have their own.</summary>
        public static FighterDef Make(CareerLegend l, CombatData data, out StyleDef style)
        {
            var s = new CareerSave { me = l.me, weightClass = l.weightClass, women = l.women, legacy = l.legacy, phase = CareerPhase.Retired };
            CareerEngine.Migrate(s); // a book from an older build may know fewer skills
            var e = new CareerEngine(s);
            var def = e.ToDef(s.me, l.id, data, false);
            def.fromCareer = true;
            def.honors = (l.champion ? "RETIRED CHAMPION" : l.titleWins > 0 ? "FORMER CHAMPION" : string.IsNullOrEmpty(l.me.nickname) ? "CAREER FIGHTER" : "“" + l.me.nickname + "”")
                + "  ·  LEGACY " + l.legacy;
            if (File.Exists(PicturePath(l.id, false))) def.portrait = l.id;
            style = e.ToStyle(s.me, l.id + "_style", data);
            return def;
        }

        // ------------------------------------------------------------ pictures
        public static bool HasPictures(string id) => File.Exists(PicturePath(id, false)) && File.Exists(PicturePath(id, true));

        public static void SavePicture(string id, bool full, Texture2D picture)
        {
            if (picture == null) return;
            try { File.WriteAllBytes(PicturePath(id, full), picture.EncodeToPNG()); }
            catch (Exception e) { Debug.LogWarning("Octagon roster: picture not saved: " + e.Message); }
        }

        /// <summary>Null when there is none.</summary>
        public static Texture2D Picture(string id, bool full)
        {
            try
            {
                string path = PicturePath(id, full);
                if (!File.Exists(path)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Career fighter", wrapMode = TextureWrapMode.Clamp };
                if (t.LoadImage(File.ReadAllBytes(path))) return t;
                OctagonUtil.Kill(t);
            }
            catch (Exception e) { Debug.LogWarning("Octagon roster: picture could not be read: " + e.Message); }
            return null;
        }
    }
}
