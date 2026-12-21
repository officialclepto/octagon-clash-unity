using System.Collections.Generic;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 009: who is in FIGHTER SELECT: the owner's fighters, and after them the fighters of finished careers (<see cref="CareerLegends"/>). The
    /// training partners are the create-a-fighter bodies; they work in the career gym and cannot be picked.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        const string PlayerKey = "octagon.playerId", RivalKey = "octagon.cpuId"; // ids: the place of a career fighter can change
        readonly List<int> roster = new List<int>();                   // places in Data.fighters
        readonly List<FighterDef> rosterDefs = new List<FighterDef>(); // the same ones, for the photo grid

        int PlaceOf(string id) => System.Array.FindIndex(Data.fighters, f => f.id == id);

        void ReadRoster()
        {
            roster.Clear(); rosterDefs.Clear();
            for (int i = 0; i < Data.fighters.Length; i++)
                if (!Data.fighters[i].trainingPartner) { roster.Add(i); rosterDefs.Add(Data.fighters[i]); }
        }

        /// <summary>At the start of the game: the fighters of every finished career, also of one that ended in an earlier build.</summary>
        void CallUp()
        {
            var last = CareerEngine.Load();
            if (last != null && last.Retired && !last.S.leftRoster) CareerLegends.Add(last.S);
            foreach (var l in CareerLegends.Read().fighters) Sign(l);
            ReadRoster();
            pIdx = SavedPick(PlayerKey, "octagon.player", 0);
            cIdx = SavedPick(RivalKey, "octagon.cpu", 1);
            if (cIdx == pIdx) cIdx = Cycle(pIdx, 1, pIdx);
        }

        void Sign(CareerLegend l) => Data.SignFighter(CareerLegends.Make(l, Data, out var style), style);

        /// <param name="old">Builds before 009 kept the place in the list; a training partner picked there gives way to the first fighters.</param>
        int SavedPick(string key, string old, int or)
        {
            string id = PlayerPrefs.GetString(key, "");
            return PickOr(id.Length > 0 ? PlaceOf(id) : PlayerPrefs.GetInt(old, or), or);
        }

        int PickOr(int place, int or) => roster.Contains(place) ? place : roster[Mathf.Min(or, roster.Count - 1)];

        void SavePicks() { PlayerPrefs.SetString(PlayerKey, Data.fighters[pIdx].id); PlayerPrefs.SetString(RivalKey, Data.fighters[cIdx].id); }

        /// <summary>The next one in the photo grid (dir 1 or -1), passing over the other corner's pick.</summary>
        int Cycle(int i, int dir, int avoid)
        {
            int n = roster.Count, at = roster.IndexOf(i);
            if (at < 0) at = dir > 0 ? -1 : 0;
            do at = (at + dir + n) % n; while (roster[at] == avoid);
            return roster[at];
        }

        void PickAnyone()
        {
            int r = roster[Random.Range(0, roster.Count)], other = pickingOpp ? pIdx : cIdx;
            if (r == other) r = Cycle(r, 1, other);
            if (pickingOpp) cIdx = r; else pIdx = r;
        }

        /// <summary>Keyboard and gamepad: a step through the grid, five to a row.</summary>
        void MovePick(Vector2 nav)
        {
            int n = roster.Count, other = roster.IndexOf(pickingOpp ? pIdx : cIdx), at = Mathf.Max(0, roster.IndexOf(pickingOpp ? cIdx : pIdx));
            at = ((at + (int)nav.x - (int)nav.y * 5) % n + n) % n;
            if (at == other) at = (at + (int)Mathf.Sign(nav.x + nav.y * -5) + n) % n;
            if (pickingOpp) cIdx = roster[at]; else pIdx = roster[at];
        }

        // ------------------------------------------------------------ a career ends
        /// <summary>The fighter of the finished career on screen joins fighter select. True if they are new there.</summary>
        bool JoinRoster()
        {
            if (career == null || !career.Retired || career.S.leftRoster) return false;
            var l = CareerLegends.Add(career.S);
            if (l == null) return false;
            bool isNew = PlaceOf(l.id) < 0;
            if (isNew) { Sign(l); ReadRoster(); }
            LegendPictures();
            return isNew;
        }

        bool MineInRoster => career != null && PlaceOf(CareerLegends.IdOf(career.S)) >= 0;

        /// <summary>CAREER OVER screen: take the fighter out of fighter select, or bring them back.</summary>
        void ToggleRoster()
        {
            string id = CareerLegends.IdOf(career.S);
            career.S.leftRoster = PlaceOf(id) >= 0;
            if (career.S.leftRoster) Release(id); else JoinRoster();
            career.Save();
            RefreshCareer();
        }

        void Release(string id)
        {
            string p = Data.fighters[pIdx].id, c = Data.fighters[cIdx].id;
            CareerLegends.Remove(id); Data.ReleaseFighter(id);
            hud.SetPortrait(id, null); hud.SetPose(id, null);
            ReadRoster();
            pIdx = PickOr(PlaceOf(p), 0); cIdx = PickOr(PlaceOf(c), 1); // everyone after them moved up
            if (cIdx == pIdx) cIdx = Cycle(pIdx, 1, pIdx);
            attractP = attractC = -1;
        }

        /// <summary>CAREER OVER screen: straight to fighter select with them in the red corner.</summary>
        void PickMine()
        {
            int i = PlaceOf(CareerLegends.IdOf(career.S));
            if (i < 0) return;
            pIdx = i; if (cIdx == pIdx) cIdx = Cycle(pIdx, 1, pIdx);
            OnHudAction("fightnight");
            pickingOpp = true; RefreshMenu(); // only the opponent is left to choose
        }

        /// <summary>Career fighters without pictures (they have just finished, or did so in an earlier build) go to the photo booth: one picture for the
        /// photo grid, a full-body one for the versus screen and the tape. On screens that cover the cage, where it is not seen.</summary>
        void LegendPictures()
        {
            foreach (var def in rosterDefs)
            {
                if (!def.fromCareer || CareerLegends.HasPictures(def.id) || hud.HasPortrait(def.id) && hud.HasPose(def.id)) continue;
                var c = MakeConfig(true);
                c.fighterA = def.id; c.fighterB = Data.fighters[0].id;
                BuildFight(c, true);
                attractP = attractC = -1; // the main menu builds its own pair again
                var face = Photograph(0);
                if (face == null) return;
                var full = Photograph(0, true);
                CareerLegends.SavePicture(def.id, false, face); CareerLegends.SavePicture(def.id, true, full);
                hud.SetPortrait(def.id, face); hud.SetPose(def.id, full);
                def.portrait = def.id;
            }
        }

        /// <summary>On the versus screen: the looks of two created fighters are painted beside the picture, so the walkout does not wait for them.</summary>
        void WantPicks()
        {
            foreach (int i in new[] { pIdx, cIdx })
            {
                var d = Data.fighters[i];
                if (d.paintShorts || d.hairStyle > 0) wanted.Add((d, Outfit(d)));
            }
        }

        // ------------------------------------------------------------ tests
        public IReadOnlyList<FighterDef> DebugRoster => rosterDefs;
        public (string player, string rival) DebugPicks => (Data.fighters[pIdx].id, Data.fighters[cIdx].id);
        public void DebugRandom(bool opponent) { pickingOpp = opponent; PickAnyone(); }
        public void DebugMovePick(bool opponent, Vector2 nav) { pickingOpp = opponent; MovePick(nav); }
        /// <summary>Tests: what the start of the game does about finished careers.</summary>
        public void DebugCallUp() { Data = CombatData.Load(); CallUp(); }
    }
}
