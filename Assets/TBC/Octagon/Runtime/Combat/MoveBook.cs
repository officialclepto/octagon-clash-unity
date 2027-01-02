using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013: the moves a career fighter learns in camp, one level at a time (1 to 3), and what a level does in a fight: a leap, a
    /// spin or a kick hits harder and puts the lights out more often at level 3 than at level 1, and a hold's gold is wider. Who has
    /// not learned a move cannot throw it: the buttons do what they did before the move was added (a plain kick, a plain hook), and
    /// SUB does nothing in that position. Every fighter outside a career knows them all at level 2, which is how they fought before.
    /// The armbar from the mount and the choke from the back are fundamentals: everyone knows them.
    /// </summary>
    public static class MoveBook
    {
        public sealed class Entry
        {
            public string id, name, how, needsName;
            public CareerAttr needs;
            public int needsValue;
            public bool hold;
            public SubHold sub;
        }

        /// <summary>The order is the order of the levels in a save: new moves go at the end.</summary>
        public static readonly Entry[] All =
        {
            new Entry { id = "flying_knee", name = "FLYING KNEE", needs = CareerAttr.Kicking, needsValue = 55,
                how = "Hold forward to rush in, then KICK from a step or two away: you leap knee first." },
            new Entry { id = "superman_punch", name = "SUPERMAN PUNCH", needs = CareerAttr.Punching, needsValue = 55,
                how = "Hold forward to rush in, then throw the CROSS from a step or two away: a hop off the back foot into a long straight." },
            new Entry { id = "spinning_backfist", name = "SPINNING BACK FIST", needs = CareerAttr.HandSpeed, needsValue = 55,
                how = "When a kick or a hook misses, throw a HOOK straight away: you spin on through with the back of the fist." },
            new Entry { id = "shot_knee", name = "KNEE INTO THE SHOT", needs = CareerAttr.Clinch, needsValue = 50,
                how = "KICK the moment they shoot or duck in low: the knee meets the head on its way in." },
            new Entry { id = "up_kick", name = "UP-KICK", needs = CareerAttr.Ground, needsValue = 50,
                how = "On your back with them standing over you, KICK when they lean in or dive." },
            new Entry { id = "triangle", name = "TRIANGLE CHOKE", needs = CareerAttr.Submissions, needsValue = 50, hold = true, sub = SubHold.Triangle,
                how = "Off your back in the guard, SUB: the legs lock round the head and one arm." },
            new Entry { id = "kimura", name = "KIMURA", needs = CareerAttr.Submissions, needsValue = 55, hold = true, sub = SubHold.Kimura,
                how = "Off your back, hold LEVEL and press SUB (in half guard just SUB): the shoulder lock on the arm they post with." },
            new Entry { id = "guillotine", name = "GUILLOTINE", needs = CareerAttr.Submissions, needsValue = 50, hold = true, sub = SubHold.Guillotine,
                how = "SUB when their head comes in low and you stop the shot, or in the clinch when they tie you up." },
            new Entry { id = "americana", name = "AMERICANA", needs = CareerAttr.Submissions, needsValue = 55, hold = true, sub = SubHold.Americana,
                how = "In side control, SUB: the arm bent back on the mat." },
            new Entry { id = "arm_triangle", name = "ARM-TRIANGLE", needs = CareerAttr.Submissions, needsValue = 60, hold = true, sub = SubHold.ArmTriangle,
                how = "From half guard SUB, or in side control hold LEVEL and press SUB: the head and one arm in a choke." },
            // Build 016: two more moves (new ones go at the end: a save's levels are in this order)
            new Entry { id = "spinning_back_kick", name = "SPINNING BACK KICK", needs = CareerAttr.Kicking, needsValue = 60,
                how = "When a punch or a kick misses, KICK straight away: you turn your back and drive the heel into the body." },
            new Entry { id = "calf_kick", name = "CALF KICK", needs = CareerAttr.Kicking, needsValue = 45,
                how = "Hold LEVEL and press LOW KICK: a short kick to the calf. Hard to check, and a few of them take the leg away." },
            new Entry { id = "darce", name = "D'ARCE CHOKE", needs = CareerAttr.Submissions, needsValue = 60, hold = true, sub = SubHold.Darce,
                how = "When you stop their shot and the head is there, hold LEVEL and press SUB: your arm goes under theirs and round the neck." },
            new Entry { id = "brabo", name = "BRABO CHOKE", needs = CareerAttr.Submissions, needsValue = 65, hold = true, sub = SubHold.Brabo,
                how = "On top in half guard, hold LEVEL and press SUB: the head and the arm squeezed together." },
            // Build 019 (at the end: a save's levels are in this order)
            new Entry { id = "question_mark_kick", name = "QUESTION MARK KICK", needs = CareerAttr.Kicking, needsValue = 60,
                how = "Feint (tap BLOCK as a strike starts), then KICK at once: it starts like the body kick and turns over to the head. A low guard doesn't stop it." },
        };

        public const int MaxLevel = 3;
        /// <summary>Outside a career every move is known at this level (as every fighter fought before Build 013).</summary>
        public const int Standard = 2;

        public static int Count => All.Length;

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i;
            return -1;
        }

        public static Entry Get(string id) { int i = IndexOf(id); return i < 0 ? null : All[i]; }

        /// <summary>The entry of a hold; -1 for a fundamental (the armbar, the choke) or none.</summary>
        public static int IndexOf(SubHold h)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].hold && All[i].sub == h) return i;
            return -1;
        }

        /// <summary>A fighter's level of a move (0 = not learned). A fighter without a book knows them all at <see cref="Standard"/>; a
        /// move that is not in the book (a jab, the armbar) is always known.</summary>
        public static int Level(FighterDef def, int index)
        {
            if (index < 0) return Standard;
            var lv = def?.moveLevels;
            if (lv == null) return Standard;
            return index < lv.Length ? Mathf.Clamp(lv[index], 0, MaxLevel) : 0;
        }

        public static int Level(FighterDef def, string id) => Level(def, IndexOf(id));
        public static int Level(FighterDef def, SubHold h) => h == SubHold.None ? 0 : Level(def, IndexOf(h));

        /// <summary>How hard a learned strike lands at its level (level 2 = as before Build 013).</summary>
        public static float Power(int level) => level <= 1 ? .88f : level == 2 ? 1f : 1.12f;
        /// <summary>The odds of a flash knockout from a learned strike at its level.</summary>
        public static float Flash(int level) => level <= 1 ? .6f : level == 2 ? 1f : 1.4f;
        /// <summary>The attacker's gold in the grip battle of a learned hold at its level.</summary>
        public static float Gold(int level) => level <= 1 ? .86f : level == 2 ? 1f : 1.14f;

        /// <summary>"LV 2" (the fonts have no dots to draw a level with).</summary>
        public static string Label(int level) => level <= 0 ? "NOT LEARNED" : "LV " + Mathf.Clamp(level, 1, MaxLevel);
    }
}
