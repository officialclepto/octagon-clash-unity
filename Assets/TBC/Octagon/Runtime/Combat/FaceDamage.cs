using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 011: the marks a fight leaves on a face, where the shots landed. Sides are the fighter's own (left = their left).
    /// Each zone reddens under fresh shots, bruises as its damage builds (from .3) and swells (from .45; an eye at 1 is shut).
    /// Cuts open over the brows, on the bridge of the nose and under the eyes and bleed down the face; a beaten nose and a split
    /// lip bleed too. Between rounds the cutman closes the cuts part of the way, wipes the blood and takes some swelling down.
    /// The simulation writes it; the recorded ticks of the replay and the presentation share the one object (like the stats).
    /// </summary>
    public sealed class FaceDamage
    {
        public const int EyeL = 0, EyeR = 1, CheekL = 2, CheekR = 3, Nose = 4, Mouth = 5, Zones = 6;
        public const int BrowL = 0, BrowR = 1, Bridge = 2, UnderL = 3, UnderR = 4, Spots = 5;
        /// <summary>Where blood runs from: the five cut spots, then the nose and the mouth.</summary>
        public const int NoseBleed = 5, MouthBleed = 6, Streams = 7;
        /// <summary>A zone starts to swell here (and an eye to close).</summary>
        public const float SwellFrom = .45f;

        public readonly float[] zone = new float[Zones];   // 0..1: red, bruised from .3, swollen from .45 (an eye at 1 is shut)
        public readonly float[] fresh = new float[Zones];  // the flush of the last shots, fades in seconds
        public readonly float[] cut = new float[Spots];    // how deep each cut is, 0..1 (0 = none); it bleeds in proportion
        public readonly float[] blood = new float[Streams]; // how far the blood has run down the face from each, 0..1
        public int cutsOpened;
        /// <summary>Build 013 (careers): scar tissue at each cut spot, 0..1. A cut opens there sooner, and it shows as a pale line.</summary>
        public readonly float[] scar = new float[Spots];
        /// <summary>Build 013 (careers): a cut that was still healing when the fight began, 0..1 (how fresh). A clean shot there opens it
        /// again; until then it shows as a closed line.</summary>
        public readonly float[] fragile = new float[Spots];
        /// <summary>Build 013: cuts that opened again in this fight.</summary>
        public int reopened;
        /// <summary>What the cutman did at the last break: a line, and a word or two for the round card (both empty if nothing).</summary>
        public string cutman = "", cutmanShort = "";
        /// <summary>Moves on whenever the marks change; the presentation repaints when it has.</summary>
        public int version;

        public static int EyeOf(int side) => side < 0 ? EyeL : EyeR;
        public static int CheekOf(int side) => side < 0 ? CheekL : CheekR;
        public static int BrowOf(int side) => side < 0 ? BrowL : BrowR;
        public static int UnderOf(int side) => side < 0 ? UnderL : UnderR;

        /// <summary>How shut an eye is: 0 open .. 1 swollen shut.</summary>
        public float Shut(int side) => Mathf.Clamp01((zone[EyeOf(side)] - SwellFrom) / (1f - SwellFrom));

        /// <summary>How little the eye on one side sees, 0..1: swelling closing it, and blood from a cut over it running in.</summary>
        public float Blind(int side)
        {
            float shut = Shut(side);
            int brow = BrowOf(side);
            return Mathf.Clamp01(shut * shut * (3f - 2f * shut) * .85f + Mathf.Min(.35f, blood[brow] * cut[brow] * .7f));
        }

        /// <summary>The side that sees less (-1 left, +1 right), and how little.</summary>
        public int WorseEye(out float blind)
        {
            float l = Blind(-1), r = Blind(1);
            blind = Mathf.Max(l, r);
            return l > r ? -1 : 1;
        }

        /// <summary>All the damage on the face (0..6): who is more marked up.</summary>
        public float Total { get { float t = 0f; for (int k = 0; k < Zones; k++) t += zone[k]; return t; } }

        public bool Marked
        {
            get
            {
                for (int k = 0; k < Zones; k++) if (zone[k] > .005f || fresh[k] > .005f) return true;
                for (int k = 0; k < Spots; k++) if (cut[k] > 0f || scar[k] > 0f || fragile[k] > 0f) return true;
                return false;
            }
        }

        public void Clear()
        {
            System.Array.Clear(zone, 0, Zones); System.Array.Clear(fresh, 0, Zones);
            System.Array.Clear(cut, 0, Spots); System.Array.Clear(blood, 0, Streams);
            System.Array.Clear(scar, 0, Spots); System.Array.Clear(fragile, 0, Spots);
            cutsOpened = reopened = 0; cutman = cutmanShort = ""; version++;
        }

        public void CopyFrom(FaceDamage o)
        {
            System.Array.Copy(o.zone, zone, Zones); System.Array.Copy(o.fresh, fresh, Zones);
            System.Array.Copy(o.cut, cut, Spots); System.Array.Copy(o.blood, blood, Streams);
            System.Array.Copy(o.scar, scar, Spots); System.Array.Copy(o.fragile, fragile, Spots);
            cutsOpened = o.cutsOpened; reopened = o.reopened; cutman = o.cutman; cutmanShort = o.cutmanShort; version++;
        }

        static readonly string[] SpotNames = { "OVER THE LEFT EYE", "OVER THE RIGHT EYE", "ON THE BRIDGE OF THE NOSE", "UNDER THE LEFT EYE", "UNDER THE RIGHT EYE" };
        public static string SpotName(int spot) => SpotNames[Mathf.Clamp(spot, 0, Spots - 1)];

        /// <summary>The deepest cut (-1 if there is none).</summary>
        public int WorstCut()
        {
            int worst = -1;
            for (int k = 0; k < Spots; k++) if (cut[k] > 0f && (worst < 0 || cut[k] > cut[worst])) worst = k;
            return worst;
        }

        /// <summary>Between rounds: the cuts closed part of the way (they bleed about half as fast), the blood wiped, the swelling
        /// pressed down a little (it never goes back to nothing). Writes <see cref="cutman"/>.</summary>
        public void Treat()
        {
            int worst = WorstCut();
            float swollen = 0f; int swollenZone = -1;
            for (int z = 0; z < Zones; z++)
                if (zone[z] - SwellFrom > swollen) { swollen = zone[z] - SwellFrom; swollenZone = z; }
            bool bleeding = false;
            for (int k = 0; k < Streams; k++) { if (blood[k] > .05f) bleeding = true; blood[k] *= .12f; }
            for (int k = 0; k < Spots; k++) cut[k] *= .55f;
            for (int z = 0; z < Zones; z++)
            {
                if (zone[z] > SwellFrom) zone[z] -= (zone[z] - SwellFrom) * .3f;
                fresh[z] = 0f;
            }
            string part = swollenZone == Nose ? "NOSE" : swollenZone == Mouth ? "LIP" : swollenZone <= EyeR ? "EYE" : "CHEEK";
            if (worst >= 0) { cutman = "CUT " + SpotName(worst) + " CLOSED"; cutmanShort = "CUT CLOSED"; }
            else if (swollenZone >= 0)
            {
                string where = swollenZone == Nose ? "THE NOSE" : swollenZone == Mouth ? "THE LIP" : "THE " + (swollenZone == EyeL || swollenZone == CheekL ? "LEFT " : "RIGHT ") + part;
                cutman = where + " ICED DOWN"; cutmanShort = part + " ICED";
            }
            else if (bleeding) { cutman = "BLOOD WIPED AWAY"; cutmanShort = "BLOOD WIPED"; }
            else cutman = cutmanShort = "";
            version++;
        }
    }
}
