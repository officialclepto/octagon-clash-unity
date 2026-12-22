using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 011: the face. Clean shots to the head mark it where they land (<see cref="FaceDamage"/>): the side a punch, kick, knee
    /// or elbow arrives on, and the zones its path reaches (a straight finds the nose and the eye, a hook the cheek and the eye, an
    /// uppercut the mouth and the nose, a knee the middle of the face). Cuts open now and then, more often from elbows and knees and
    /// on skin that is already swollen, and bleed down the face. An eye that is closing (or has blood running into it) misses shots
    /// from its side: a quarter of the guards and slips on that side fail with the eye shut. Between rounds the cutman goes to work.
    /// The face has dice of its own, so the rest of a fight rolls as it did before the face was added.
    /// </summary>
    public sealed partial class FightSim
    {
        /// <summary>How much of a shot's damage goes into the face (zone units per point of damage, before the spread).</summary>
        public const float FaceRate = .0056f; // CPU fights: a swollen eye in about a third, an eye nearly shut in few (.014 swelled one in 85% of fights)
        /// <summary>The share of guards and slips on the side of a shut eye that fail.</summary>
        public const float BlindMiss = .25f;
        /// <summary>How fast a cut bleeds (blood units per second for a cut of depth 1).</summary>
        public const float BleedRate = .05f;

        System.Random faceRng;
        float FaceRand => (float)(faceRng ??= new System.Random(unchecked(config.seed * 31 + 7))).NextDouble();

        /// <summary>The striking limb's side in the striker's own frame (-1 left, +1 right).</summary>
        public static float LimbX(FighterState s, MoveDef m) => m != null && (m.Limb == Limb.LeadHand || m.Limb == Limb.LeadLeg) ? s.LeadSide : -s.LeadSide;

        /// <summary>The side of o's face (o's own: -1 left, +1 right) that a strike from s with the limb on limbX arrives on: face to face,
        /// the left hand lands on the right side of the face.</summary>
        public static int ArrivesOn(FighterState s, FighterState o, float limbX) => Vector3.Dot(s.Right * limbX, o.Right) >= 0f ? 1 : -1;

        /// <summary>A clean shot to the head marks the face.</summary>
        void MarkFace(FighterState s, FighterState o, MoveDef m, float dmg, float pw, bool counter, float limbX)
        {
            var face = o.face;
            if (face == null || Training || m == null) return;
            int side = ArrivesOn(s, o, limbX);
            float k = dmg * FaceRate * DebugFaceScale * (1f + .4f * pw) * (counter ? 1.2f : 1f);
            float eye = 0, eyeFar = 0, cheek = 0, nose = 0, mouth = 0;
            switch (m.Path)
            {
                case StrikePath.Straight: nose = .42f; eye = .30f; eyeFar = .08f; cheek = .10f; mouth = .10f; break;
                case StrikePath.Hook: case StrikePath.Spin: cheek = .42f; eye = .33f; mouth = .12f; nose = .05f; break;
                case StrikePath.Roundhouse: cheek = .45f; eye = .30f; mouth = .08f; break;
                case StrikePath.Uppercut: mouth = .40f; nose = .32f; cheek = .10f; eye = .06f; break;
                case StrikePath.Knee: nose = .40f; eye = .22f; eyeFar = .22f; mouth = .10f; break;
                case StrikePath.Elbow: case StrikePath.GroundElbow: eye = .40f; cheek = .35f; nose = .10f; break;
                default: cheek = .32f; eye = .28f; nose = .22f; mouth = .12f; break; // short punches in the clinch, punches on the ground
            }
            Mark(face, FaceDamage.EyeOf(side), eye * k);
            Mark(face, FaceDamage.EyeOf(-side), eyeFar * k);
            Mark(face, FaceDamage.CheekOf(side), cheek * k);
            Mark(face, FaceDamage.Nose, nose * k);
            Mark(face, FaceDamage.Mouth, mouth * k);

            // a cut: where this kind of shot opens one, how likely (damaged skin splits sooner), or one that is there opens up more
            int spot = CutSpot(m, side, FaceRand);
            float odds = CutOdds(m) * DebugCutScale * Mathf.Clamp(dmg / 9f, .3f, 2f) * (1f + pw) * (counter ? 1.3f : 1f) * (1f + 1.6f * SpotWear(face, spot));
            if (face.scar[spot] > 0f) odds *= 1f + 1.5f * face.scar[spot]; // Build 013: old scar tissue splits sooner
            float roll = FaceRand;
            if (face.cut[spot] <= 0f && face.fragile[spot] > 0f)
            {
                // Build 013: a cut from the last fight that had not healed yet: a clean shot on it opens it again (the same die as a new cut)
                float reopen = Mathf.Min(.65f, (.18f + .3f * face.fragile[spot]) * Mathf.Clamp(dmg / 9f, .5f, 1.6f) * (1f + pw)) * DebugCutScale;
                if (roll < Mathf.Max(odds, reopen))
                {
                    face.cut[spot] = Mathf.Min(1f, .35f + .35f * face.fragile[spot] + .15f * FaceRand);
                    face.blood[spot] = Mathf.Max(face.blood[spot], .12f);
                    face.fragile[spot] = 0f;
                    face.cutsOpened++; face.reopened++;
                    Emit(FightEventType.Cut, s.index, o.index, m, 0, CombatGeometry.HeadCenter(o), text: spot == FaceDamage.Bridge ? "THE CUT ON THE NOSE REOPENS!" : "THE CUT " + FaceDamage.SpotName(spot) + " REOPENS!");
                }
            }
            else if (face.cut[spot] > 0f)
            {
                if (roll < Mathf.Min(1f, odds * 6f)) { face.cut[spot] = Mathf.Min(1f, face.cut[spot] + .06f + .08f * Mathf.Clamp(dmg / 9f, .3f, 2f)); face.blood[spot] = Mathf.Min(1f, face.blood[spot] + .12f); }
            }
            else if (roll < odds)
            {
                face.cut[spot] = .25f + .35f * FaceRand;
                face.blood[spot] = Mathf.Max(face.blood[spot], .08f);
                face.cutsOpened++;
                Emit(FightEventType.Cut, s.index, o.index, m, 0, CombatGeometry.HeadCenter(o), text: spot == FaceDamage.Bridge ? "CUT ON THE NOSE!" : "CUT " + FaceDamage.SpotName(spot) + "!");
            }
            face.version++;
        }

        static void Mark(FaceDamage face, int z, float amount)
        {
            if (amount <= 0f) return;
            face.zone[z] = Mathf.Min(1f, face.zone[z] + amount * (1.1f - .35f * face.zone[z]));
            face.fresh[z] = Mathf.Min(1f, face.fresh[z] + amount * 4f);
        }

        /// <summary>How likely a clean shot of this kind is to open a cut (before the damage, the power and the wear).</summary>
        static float CutOdds(MoveDef m) => m.Path switch
        {
            StrikePath.Elbow or StrikePath.GroundElbow => .06f, // the cutters
            StrikePath.Knee => .025f,
            StrikePath.Roundhouse => .016f,
            StrikePath.Spin => .012f,
            StrikePath.Hook => .006f,
            StrikePath.Straight => m.Limb == Limb.LeadHand ? .0022f : .0055f,
            StrikePath.Uppercut => .004f,
            _ => .004f, // (Build 011's first rates opened a cut in 88% of CPU fights)
        };

        /// <summary>Where a shot of this kind cuts (roll 0..1): mostly the brow on the side it lands, then under that eye or on the bridge.</summary>
        static int CutSpot(MoveDef m, int side, float roll)
        {
            switch (m.Path)
            {
                case StrikePath.Straight: return roll < .4f ? FaceDamage.BrowOf(side) : roll < .8f ? FaceDamage.Bridge : FaceDamage.UnderOf(side);
                case StrikePath.Knee: return roll < .4f ? FaceDamage.Bridge : roll < .7f ? FaceDamage.BrowOf(side) : FaceDamage.BrowOf(-side);
                case StrikePath.Uppercut: return roll < .6f ? FaceDamage.Bridge : FaceDamage.UnderOf(side);
                default: return roll < .6f ? FaceDamage.BrowOf(side) : roll < .85f ? FaceDamage.UnderOf(side) : FaceDamage.Bridge;
            }
        }

        /// <summary>How beaten up the skin around a cut spot already is.</summary>
        static float SpotWear(FaceDamage face, int spot) => spot switch
        {
            FaceDamage.BrowL or FaceDamage.UnderL => Mathf.Max(face.zone[FaceDamage.EyeL], spot == FaceDamage.UnderL ? face.zone[FaceDamage.CheekL] : 0f),
            FaceDamage.BrowR or FaceDamage.UnderR => Mathf.Max(face.zone[FaceDamage.EyeR], spot == FaceDamage.UnderR ? face.zone[FaceDamage.CheekR] : 0f),
            _ => face.zone[FaceDamage.Nose],
        };

        /// <summary>A guard against a shot from the side of a closing eye fails now and then.</summary>
        bool BlindGuard(FighterState s, FighterState o, MoveDef m)
        {
            if (o.face == null || m.Level != StrikeLevel.Head) return false;
            float blind = o.face.Blind(ArrivesOn(s, o, LimbX(s, m)));
            return blind > 0f && FaceRand < BlindMiss * blind;
        }

        /// <summary>A slip against a shot from the side of a closing eye starts late now and then: the head moves a third of the way.</summary>
        float SlipReach(FighterState s, FighterState o)
        {
            if (s.face == null || o.mode != FighterMode.Attack || o.move == null || o.move.Level != StrikeLevel.Head || o.move.Context != MoveContext.Stand) return 1f;
            float blind = s.face.Blind(ArrivesOn(o, s, LimbX(o, o.move)));
            return blind > 0f && FaceRand < BlindMiss * blind ? .3f : 1f;
        }

        /// <summary>Every tick of the fight: the cuts, the nose and the lip bleed, the flush of the last shots fades.</summary>
        void FaceTick()
        {
            for (int i = 0; i < 2; i++)
            {
                var face = f[i].face;
                if (face == null) continue;
                bool moved = false;
                for (int k = 0; k < FaceDamage.Spots; k++)
                    if (face.cut[k] > 0f && face.blood[k] < 1f) { face.blood[k] = Mathf.Min(1f, face.blood[k] + face.cut[k] * BleedRate * Dt); moved = true; }
                float nose = face.zone[FaceDamage.Nose] - .35f, lip = face.zone[FaceDamage.Mouth] - .45f;
                if (nose > 0f && face.blood[FaceDamage.NoseBleed] < 1f) { face.blood[FaceDamage.NoseBleed] = Mathf.Min(1f, face.blood[FaceDamage.NoseBleed] + nose * .06f * Dt); moved = true; }
                if (lip > 0f && face.blood[FaceDamage.MouthBleed] < 1f) { face.blood[FaceDamage.MouthBleed] = Mathf.Min(1f, face.blood[FaceDamage.MouthBleed] + lip * .05f * Dt); moved = true; }
                for (int z = 0; z < FaceDamage.Zones; z++)
                    if (face.fresh[z] > 0f) { face.fresh[z] = Mathf.Max(0f, face.fresh[z] - .22f * Dt); moved = true; }
                if (moved) face.version++;
            }
        }

        /// <summary>Tests: fights without the face (as Build 010 fought), to compare.</summary>
        public static bool DebugNoFace;
        /// <summary>Tests: how much faster the face marks and the cuts come than the game's own rates (1 = as shipped).</summary>
        public static float DebugFaceScale = 1f, DebugCutScale = 1f;

        /// <summary>Tests: does a guard against this strike from the attacker fail for the eye on its side?</summary>
        public bool DebugBlindGuard(int attacker, string moveId) { var m = data.Move(moveId); return m != null && BlindGuard(f[attacker], f[1 - attacker], m); }

        /// <summary>Tests: the marks as they are (a picture lab sets a face up without fighting for it).</summary>
        public void DebugMarkFace(int attacker, string moveId, float dmg, float pw = 0f, bool counter = false)
        {
            var s = f[attacker]; var o = f[1 - attacker];
            var m = data.Move(moveId);
            if (m == null) return;
            MarkFace(s, o, m, dmg, pw, counter, LimbX(s, m));
        }
    }
}
