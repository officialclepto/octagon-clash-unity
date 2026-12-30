using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013: the moves a career fighter learns in camp (<see cref="MoveBook"/>). A lesson is one of the week's sessions: played (the
    /// coach sets it up and the player lands it for real) or quick. Each level needs a skill: the move's own number for level 1, eight more
    /// for level 2 and sixteen more for level 3. A new career starts with the move of its style; everyone else in the career world has a
    /// set of their own, worked out from their style and skills.
    /// </summary>
    public sealed partial class CareerEngine
    {
        /// <summary>The skill a level of a move needs.</summary>
        public static int Needs(MoveBook.Entry e, int level) => e.needsValue + 8 * (Mathf.Clamp(level, 1, MoveBook.MaxLevel) - 1);
        /// <summary>Lesson XP from a level to the next (100 to learn a move, 150 for level 2, 200 for level 3).</summary>
        public static float LessonCost(int level) => 100f + 50f * Mathf.Clamp(level, 0, MoveBook.MaxLevel);
        /// <summary>What a quick lesson is worth at the normal rate: about three of them to learn a move, a good played one does it in two.</summary>
        public const float LessonXp = 42f;

        public int MoveLevel(int i) { var m = S.me.moves; return m != null && i >= 0 && i < m.Length ? Mathf.Clamp(m[i], 0, MoveBook.MaxLevel) : 0; }
        public float MoveProgress(int i) => MoveLevel(i) >= MoveBook.MaxLevel || S.moveXp == null || i < 0 || i >= S.moveXp.Length ? 0f : S.moveXp[i] / LessonCost(MoveLevel(i));

        public bool CanLearn(int i, out string why)
        {
            why = "";
            if (i < 0 || i >= MoveBook.Count) { why = "Not a move"; return false; }
            var e = MoveBook.All[i]; int lv = MoveLevel(i);
            if (Retired) { why = "Retired"; return false; }
            if (lv >= MoveBook.MaxLevel) { why = e.name + " is mastered (LV 3)"; return false; }
            int need = Needs(e, lv + 1), have = S.me.a[(int)e.needs];
            if (have < need) { why = "LV " + (lv + 1) + " needs " + CareerData.AttrNames[(int)e.needs] + " " + need + " (you have " + have + ")"; return false; }
            if (S.energy <= 0) { why = "No sessions left this week. End the week."; return false; }
            if (S.injuryWeeks > 0) { why = "Injured (" + S.injury + "): no lessons for " + S.injuryWeeks + " week" + (S.injuryWeeks > 1 ? "s" : ""); return false; }
            if (FightWeek) { why = "Fight week: only weight cut, recovery or media."; return false; }
            return true;
        }

        /// <summary>One lesson. performance: 0..1.5 from a played lesson, negative for a quick one.</summary>
        public List<string> Learn(int i, float performance = -1f)
        {
            var lines = new List<string>();
            if (!CanLearn(i, out string why)) { lines.Add(why); return lines; }
            EnsureMoves();
            var e = MoveBook.All[i];
            bool played = performance >= 0f;
            float quality = played ? Mathf.Lerp(.5f, 1.7f, Mathf.Clamp01(performance / 1.2f)) : .8f;
            int lv = MoveLevel(i), have = S.me.a[(int)e.needs];
            float talent = Mathf.Clamp(1f + (have - Needs(e, lv + 1)) / 40f, .85f, 1.5f);
            bool grappling = e.hold || e.id == "up_kick";
            float coach = S.coach == "grappling" && grappling || S.coach == "striking" && !grappling ? 1.15f : 1f;
            float gain = LessonXp * quality * talent * coach * (1f + S.xpBoost) * (1f - S.fatigue / 200f);
            S.moveXp[i] += gain;
            float cost = LessonCost(lv);
            if (S.moveXp[i] >= cost)
            {
                S.moveXp[i] = 0f; S.me.moves[i] = lv + 1;
                lines.Add(lv == 0 ? e.name + " LEARNED · LV 1" : e.name + " · LV " + lv + " » " + (lv + 1));
                News((lv == 0 ? "Learned the " : "Sharpened the ") + Lower(e.name) + " in camp (level " + (lv + 1) + ")");
            }
            else lines.Add(e.name + ": " + Mathf.FloorToInt(S.moveXp[i]) + "/" + cost.ToString("0") + " to LV " + (lv + 1));
            AddXp(e.needs, gain * .35f);
            lines.Add("+" + (gain * .35f).ToString("0") + " XP " + CareerData.AttrNames[(int)e.needs]);
            S.fatigue = Mathf.Min(100, S.fatigue + (grappling ? 9f : 8f));
            S.energy--;
            return lines;
        }

        static string Lower(string name) => name.ToLowerInvariant();

        void EnsureMoves()
        {
            if (S.me.moves == null || S.me.moves.Length < MoveBook.Count)
            {
                var m = new int[MoveBook.Count];
                if (S.me.moves != null) System.Array.Copy(S.me.moves, m, Mathf.Min(S.me.moves.Length, m.Length));
                S.me.moves = m;
            }
            if (S.moveXp == null || S.moveXp.Length < MoveBook.Count)
            {
                var x = new float[MoveBook.Count];
                if (S.moveXp != null) System.Array.Copy(S.moveXp, x, Mathf.Min(S.moveXp.Length, x.Length));
                S.moveXp = x;
            }
        }

        /// <summary>The move a style brings into a new career.</summary>
        public static string Starter(string style) => style switch
        {
            "boxer" => "superman_punch", "muaythai" => "flying_knee", "wrestler" => "guillotine", _ => "spinning_backfist"
        };

        /// <summary>A new career: the move of the style at level 1, nothing else yet.</summary>
        static int[] StarterMoves(string style)
        {
            var m = new int[MoveBook.Count];
            int i = MoveBook.IndexOf(Starter(style));
            if (i >= 0) m[i] = 1;
            return m;
        }

        /// <summary>The levels a fighter fights with: the player's own (and a legend's), and for everyone else what their style and skills say.</summary>
        public int[] MovesOf(CareerFighter c)
        {
            if (c == S.me || c.moves != null && c.moves.Length > 0)
            {
                var lv = new int[MoveBook.Count];
                if (c.moves != null) System.Array.Copy(c.moves, lv, Mathf.Min(c.moves.Length, lv.Length));
                return lv;
            }
            return Derived(c);
        }

        // how likely each style is to know each move (balanced, boxer, muay thai, wrestler), in MoveBook order
        static readonly float[,] Affinity =
        {
            { .45f, .10f, .85f, .15f }, // flying knee
            { .45f, .60f, .40f, .25f }, // superman punch
            { .35f, .30f, .50f, .10f }, // spinning back fist
            { .40f, .20f, .75f, .20f }, // knee into the shot
            { .45f, .15f, .30f, .50f }, // up-kick
            { .45f, .10f, .20f, .55f }, // triangle
            { .45f, .10f, .20f, .60f }, // kimura
            { .45f, .15f, .30f, .65f }, // guillotine
            { .40f, .10f, .20f, .60f }, // americana
            { .35f, .05f, .15f, .60f }, // arm-triangle
            { .30f, .05f, .55f, .05f }, // spinning back kick (Build 016)
            { .55f, .25f, .80f, .30f }, // calf kick
            { .30f, .05f, .10f, .55f }, // D'Arce
            { .25f, .05f, .10f, .45f }, // Brabo
        };

        /// <summary>Someone else's moves, from their id: the same opponent always has the same set, and the career's random numbers are not
        /// touched. The better the skill a move needs, the likelier they know it and the higher the level.</summary>
        public static int[] Derived(CareerFighter c)
        {
            var lv = new int[MoveBook.Count];
            int st = Mathf.Max(0, System.Array.IndexOf(CareerData.Styles, c.style));
            for (int i = 0; i < MoveBook.Count && i < Affinity.GetLength(0); i++)
            {
                var e = MoveBook.All[i];
                int have = c.a != null && (int)e.needs < c.a.Length ? c.a[(int)e.needs] : 50;
                if (have < e.needsValue - 10) continue;
                float p = Affinity[i, st] * Mathf.Lerp(.6f, 1.35f, Mathf.InverseLerp(40f, 85f, have));
                if (Hash01(c.id, e.id) >= p) continue;
                int level = 1;
                if (have >= Needs(e, 2)) level++;
                if (have >= Needs(e, 3) && Hash01(c.id, e.id + "+") < .6f) level++;
                lv[i] = level;
            }
            return lv;
        }

        static float Hash01(string a, string b)
        {
            uint h = 2166136261;
            foreach (char ch in a ?? "") { h ^= ch; h *= 16777619; }
            h ^= 0x2F; h *= 16777619;
            foreach (char ch in b ?? "") { h ^= ch; h *= 16777619; }
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }

        /// <summary>A career from before Build 013 fought with every move: it keeps level 1 of each one its skills are good enough for (and
        /// its style's own).</summary>
        static void GrandfatherMoves(CareerSave s)
        {
            var m = new int[MoveBook.Count];
            if (s.me.moves != null) System.Array.Copy(s.me.moves, m, Mathf.Min(s.me.moves.Length, m.Length));
            for (int i = 0; i < MoveBook.Count; i++)
            {
                var e = MoveBook.All[i];
                if (s.me.a[(int)e.needs] >= e.needsValue || e.id == Starter(s.me.style)) m[i] = Mathf.Max(m[i], 1);
            }
            s.me.moves = m;
        }

        /// <summary>The moves a fighter knows, for a card: "FLYING KNEE LV2 · TRIANGLE LV1" (empty if none).</summary>
        public string MovesLine(CareerFighter c, int max = 4)
        {
            var lv = MovesOf(c);
            var sb = new System.Text.StringBuilder();
            int n = 0;
            for (int pass = MoveBook.MaxLevel; pass >= 1 && n < max; pass--)
                for (int i = 0; i < lv.Length && n < max; i++)
                    if (lv[i] == pass) { sb.Append(n++ > 0 ? " · " : "").Append(MoveBook.All[i].name).Append(" LV").Append(pass); }
            int more = 0; foreach (var v in lv) if (v > 0) more++;
            if (more > n) sb.Append(" +").Append(more - n);
            return sb.ToString();
        }
    }
}
