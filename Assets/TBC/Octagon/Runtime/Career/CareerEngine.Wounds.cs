using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013: damage that lasts. The face a fight leaves (<see cref="FaceDamage"/>) goes into the career: a swelling goes down about a
    /// fifth a week (a shut eye takes five), a cut is stitched and needs weeks to heal, and every cut leaves scar tissue that splits sooner
    /// in the fights to come. Fight before a cut has healed and a clean shot on it opens it again. RECOVERY sessions heal a little faster.
    /// A simulated fight leaves marks worked out from its result. The face draws on its own random stream, so the rest of a career plays
    /// out as it did before.
    /// </summary>
    public sealed partial class CareerEngine
    {
        public const float SwellHeal = .2f, CutHeal = .16f;
        /// <summary>A zone below this shows nothing worth a line.</summary>
        public const float MarkShows = .15f;

        /// <summary>The second random stream (the face, the rival's callouts).</summary>
        public float Aux()
        {
            uint x = unchecked((uint)S.aux);
            if (x == 0) x = 0x9E3779B9u;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            S.aux = unchecked((int)x);
            return (x >> 8) / 16777216f;
        }
        float AuxRange(float a, float b) => a + (b - a) * Aux();

        CareerWounds W
        {
            get
            {
                var w = S.wounds ??= new CareerWounds();
                if (w.zone == null || w.zone.Length != FaceDamage.Zones) w.zone = new float[FaceDamage.Zones];
                if (w.cut == null || w.cut.Length != FaceDamage.Spots) w.cut = new float[FaceDamage.Spots];
                if (w.scar == null || w.scar.Length != FaceDamage.Spots) w.scar = new float[FaceDamage.Spots];
                return w;
            }
        }

        /// <summary>The marks the fighter takes into a fight: what is left of the swelling, cuts still healing (fragile), the scar tissue.
        /// Null when the face is clean.</summary>
        public FaceDamage StartFace()
        {
            var w = W; var f = new FaceDamage();
            for (int z = 0; z < FaceDamage.Zones; z++) f.zone[z] = Mathf.Clamp01(w.zone[z]);
            for (int k = 0; k < FaceDamage.Spots; k++)
            {
                f.scar[k] = Mathf.Clamp01(w.scar[k]);
                f.fragile[k] = w.cut[k] > 0f ? Mathf.Clamp01(.35f + w.cut[k]) : 0f;
            }
            return f.Marked ? f : null;
        }

        /// <summary>After a fight: the face as it was when it ended goes into the career (it began with what was left, so it has it all).</summary>
        public void CarryFace(FaceDamage end)
        {
            if (end == null) return;
            var w = W;
            for (int z = 0; z < FaceDamage.Zones; z++) w.zone[z] = Mathf.Clamp01(end.zone[z]);
            for (int k = 0; k < FaceDamage.Spots; k++)
            {
                if (end.cut[k] <= 0f) continue; // a healing cut that held stays as it was
                w.cut[k] = Mathf.Clamp(Mathf.Max(w.cut[k], end.cut[k] + .3f), .35f, 1f); // stitched: weeks to heal
                w.scar[k] = Mathf.Min(1f, w.scar[k] + .1f + .2f * end.cut[k]);
            }
            w.cuts += end.cutsOpened; w.reopened += end.reopened;
        }

        /// <summary>The marks of a fight that was not played: worse for a loss and a long fight, a cut now and then (sooner on scar tissue),
        /// and a cut that had not healed opens again more often than not.</summary>
        FaceDamage SimFace(CareerOutcome r)
        {
            var f = StartFace() ?? new FaceDamage();
            bool finish = r.method == FightMethod.KO || r.method == FightMethod.TKO || r.method == FightMethod.Submission;
            float beat = r.winner == 1 ? (finish && r.method != FightMethod.Submission ? .95f : .7f) : r.winner < 0 ? .6f : finish ? .3f : .5f;
            beat *= Mathf.Lerp(.8f, 1.25f, Mathf.InverseLerp(1f, 5f, Mathf.Max(1, r.round)));
            int side = Aux() < .5f ? -1 : 1;
            void Add(int z, float v) => f.zone[z] = Mathf.Min(1f, f.zone[z] + v);
            Add(FaceDamage.EyeOf(side), beat * AuxRange(.25f, .85f)); Add(FaceDamage.EyeOf(-side), beat * AuxRange(.05f, .4f));
            Add(FaceDamage.CheekOf(side), beat * AuxRange(.2f, .6f)); Add(FaceDamage.CheekOf(-side), beat * AuxRange(0f, .35f));
            Add(FaceDamage.Nose, beat * AuxRange(.1f, .55f)); Add(FaceDamage.Mouth, beat * AuxRange(.05f, .4f));
            for (int k = 0; k < FaceDamage.Spots; k++)
                if (f.fragile[k] > 0f && Aux() < .35f + .4f * beat) { f.cut[k] = .3f + .3f * Aux(); f.fragile[k] = 0f; f.reopened++; f.cutsOpened++; }
            int spot = Mathf.Min(FaceDamage.Spots - 1, (int)(Aux() * FaceDamage.Spots));
            if (f.cut[spot] <= 0f && Aux() < (.12f + .3f * beat) * (1f + 1.5f * f.scar[spot])) { f.cut[spot] = .2f + .45f * Aux(); f.cutsOpened++; }
            return f;
        }

        /// <summary>A week goes by (week: the swelling goes down a fifth, the stitches do a week's work), plus extra (a RECOVERY session's bit more).</summary>
        void Heal(bool week, float extra = 0f)
        {
            var w = W;
            for (int z = 0; z < FaceDamage.Zones; z++) w.zone[z] = Mathf.Max(0f, w.zone[z] - (week ? SwellHeal : 0f) - extra);
            for (int k = 0; k < FaceDamage.Spots; k++)
            {
                if (w.cut[k] <= 0f) continue;
                w.cut[k] = Mathf.Max(0f, w.cut[k] - (week ? CutHeal : 0f) - extra * .8f);
                if (w.cut[k] <= 0f) News("The cut " + FaceDamage.SpotName(k).ToLowerInvariant() + " has healed" + (w.scar[k] >= .3f ? ", leaving scar tissue" : ""));
            }
        }

        static int WeeksFor(float v, float rate, float floor) => v <= floor ? 0 : Mathf.CeilToInt((v - floor) / rate - .001f);

        /// <summary>Weeks until the face is healed (0 = healed; scars stay for good).</summary>
        public int HealWeeks
        {
            get
            {
                var w = W; int weeks = 0;
                for (int z = 0; z < FaceDamage.Zones; z++) weeks = Mathf.Max(weeks, WeeksFor(w.zone[z], SwellHeal, MarkShows));
                for (int k = 0; k < FaceDamage.Spots; k++) weeks = Mathf.Max(weeks, WeeksFor(w.cut[k], CutHeal, 0f));
                return weeks;
            }
        }

        /// <summary>Weeks until the cuts have healed (0 = none open).</summary>
        public int CutWeeks { get { var w = W; int weeks = 0; for (int k = 0; k < FaceDamage.Spots; k++) weeks = Mathf.Max(weeks, WeeksFor(w.cut[k], CutHeal, 0f)); return weeks; } }

        static readonly string[] ZoneNames = { "left eye", "right eye", "left cheek", "right cheek", "nose", "lip" };

        /// <summary>The face, one line a mark: "Cut over the left eye · 4 weeks", "Left eye swollen · 2 weeks", "Scar tissue over the right eye".</summary>
        public List<string> WoundLines(bool scars = true)
        {
            var w = W; var lines = new List<string>();
            for (int k = 0; k < FaceDamage.Spots; k++)
                if (w.cut[k] > 0f) { int n = WeeksFor(w.cut[k], CutHeal, 0f); lines.Add("Cut " + FaceDamage.SpotName(k).ToLowerInvariant() + " · stitched, " + n + " week" + (n == 1 ? "" : "s") + " to heal"); }
            for (int z = 0; z < FaceDamage.Zones; z++)
            {
                float v = w.zone[z];
                if (v < MarkShows) continue;
                bool eye = z <= FaceDamage.EyeR;
                string how = eye && v >= .8f ? "swollen shut" : v >= FaceDamage.SwellFrom ? "swollen" : v >= .3f ? "bruised" : "a little marked";
                int n = WeeksFor(v, SwellHeal, MarkShows);
                string name = ZoneNames[z];
                lines.Add(char.ToUpperInvariant(name[0]) + name.Substring(1) + " " + how + " · " + n + " week" + (n == 1 ? "" : "s"));
            }
            if (scars)
                for (int k = 0; k < FaceDamage.Spots; k++)
                    if (w.scar[k] >= .1f && w.cut[k] <= 0f) lines.Add("Scar tissue " + FaceDamage.SpotName(k).ToLowerInvariant() + (w.scar[k] >= .5f ? " (heavy: cuts open easily there)" : " (cuts open sooner there)"));
            return lines;
        }

        /// <summary>One short line for the week page ("" when the face is clean and unscarred).</summary>
        public string WoundSummary()
        {
            int weeks = HealWeeks, cuts = 0, scars = 0;
            var w = W;
            for (int k = 0; k < FaceDamage.Spots; k++) { if (w.cut[k] > 0f) cuts++; if (w.scar[k] >= .1f) scars++; }
            if (weeks == 0) return scars > 0 ? "Healed · scar tissue at " + scars + " spot" + (scars == 1 ? "" : "s") : "";
            var sb = new StringBuilder();
            sb.Append(cuts > 0 ? cuts + " cut" + (cuts == 1 ? "" : "s") + " healing" : "Swelling going down").Append(" · ").Append(weeks).Append(" week").Append(weeks == 1 ? "" : "s");
            return sb.ToString();
        }

        /// <summary>The doctor's word on a fight in so many weeks ("" when the face will be fine by then).</summary>
        public string DoctorFor(int weeks)
        {
            int cut = CutWeeks;
            if (cut > weeks) return "Your cut needs " + cut + " more week" + (cut == 1 ? "" : "s") + ": fight sooner and a clean shot can open it again.";
            var w = W;
            for (int side = -1; side <= 1; side += 2)
            {
                float left = w.zone[FaceDamage.EyeOf(side)] - SwellHeal * weeks;
                if (left >= FaceDamage.SwellFrom) return "Your " + (side < 0 ? "left" : "right") + " eye will still be swollen: you will see less from that side.";
            }
            return "";
        }

        /// <summary>The worst swelling now (0..1).</summary>
        public float WorstSwelling { get { var w = W; float m = 0f; foreach (var v in w.zone) m = Mathf.Max(m, v); return m; } }
    }
}
