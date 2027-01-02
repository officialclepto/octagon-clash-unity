using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 019: the corner coach. It watches the fight for the signs of a player who is stuck on something the game can teach, and then,
    /// once the action calms down, shows one short tip that names the move and the control on the player's own layout:
    /// <list type="bullet">
    /// <item>BLOCK: six clean head shots taken in a round without a block, parry or slip.</item>
    /// <item>SPRAWL: taken down twice.</item>
    /// <item>GRIP BATTLE: two grip battles lost (tapped, or the hold escaped).</item>
    /// <item>UNDERNEATH: fifteen seconds on the bottom on the mat in one go.</item>
    /// <item>CHECK: four low kicks taken without a check.</item>
    /// <item>CLINCH: a whole round gone with no clinch and no takedown, at the start of the second.</item>
    /// </list>
    /// Each tip is shown once on this phone (the player knows it from then on), at most two in one fight, one at a time, never over a hold,
    /// a knockdown or a flurry (a second without a landed blow first). COACH TIPS in SOUND &amp; COMFORT turns it off. It runs on the
    /// fight's own clock, so a paused fight pauses it.
    /// </summary>
    public sealed class CornerCoach
    {
        public const float CalmNeeded = 1f, ShowFor = 6.5f, BottomStuck = 15f;
        public const int HeadHitsNoDefence = 6, TakedownsAgainst = 2, GripsLost = 2, LowKicksNoCheck = 4, PerFight = 2;
        public static readonly string[] Ids = { "block", "sprawl", "grip", "bottom", "check", "clinch" };
        /// <summary>Tests: forget which tips this phone has seen.</summary>
        public static bool DebugForget;

        int headTaken, defended, takedowns, gripsLost, lowTaken, checks, shown;
        bool clinched, roundOneOver;
        float bottomFor, calm, showLeft;
        readonly System.Collections.Generic.List<string> pending = new System.Collections.Generic.List<string>();
        public string Showing { get; private set; }
        public float ShowLeft => showLeft;
        public int ShownThisFight => shown;

        static string Key(string id) => "octagon.coach." + id;
        public static bool Seen(string id) => !DebugForget && PlayerPrefs.GetInt(Key(id), 0) == 1;
        public static void ForgetAll() { foreach (var id in Ids) PlayerPrefs.DeleteKey(Key(id)); }

        public void Reset()
        {
            headTaken = defended = takedowns = gripsLost = lowTaken = checks = shown = 0;
            clinched = roundOneOver = false;
            bottomFor = calm = showLeft = 0f;
            pending.Clear(); Showing = null;
        }

        void Want(string id)
        {
            if (shown + pending.Count >= PerFight || Seen(id) || id == Showing || pending.Contains(id)) return;
            pending.Add(id); // one at a time: a second one waits for the first to go
        }

        /// <summary>Every event of the fight (the player is corner 0).</summary>
        public void OnEvent(FightEvent e)
        {
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                    calm = 0f;
                    if (e.defender == 0 && e.move != null)
                    {
                        if (e.move.Level == StrikeLevel.Head && ++headTaken >= HeadHitsNoDefence && defended == 0) Want("block");
                        if (e.move.id == "low_kick" || e.move.id == "calf_kick") { if (++lowTaken >= LowKicksNoCheck && checks == 0) Want("check"); }
                    }
                    break;
                case FightEventType.Blocked: case FightEventType.Parry: case FightEventType.Evaded:
                    if (e.defender == 0) defended++;
                    break;
                case FightEventType.Checked:
                    if (e.defender == 0) checks++;
                    break;
                case FightEventType.TakedownLanded:
                    calm = 0f;
                    if (e.defender == 0 && ++takedowns >= TakedownsAgainst) Want("sprawl");
                    if (e.attacker == 0) clinched = true;
                    break;
                case FightEventType.ClinchStart:
                    if (e.attacker == 0 || e.defender == 0) clinched = true;
                    break;
                case FightEventType.SubTap:
                    if (e.defender == 0 && ++gripsLost >= GripsLost) Want("grip");
                    break;
                case FightEventType.SubEscape:
                    if (e.attacker == 0 && ++gripsLost >= GripsLost) Want("grip");
                    break;
                case FightEventType.Knockdown: case FightEventType.SubAttempt:
                    calm = 0f;
                    break;
                case FightEventType.RoundStart:
                    headTaken = defended = 0;
                    if (roundOneOver && !clinched) Want("clinch");
                    break;
                case FightEventType.RoundEnd:
                    roundOneOver = true;
                    break;
            }
        }

        /// <summary>Every tick of the fight. Returns true on the tick a tip starts showing.</summary>
        public bool Tick(FightSim sim, float dt)
        {
            var me = sim.f[0];
            bool bottom = sim.ground != null && me.role == GrappleRole.Bottom;
            bottomFor = bottom ? bottomFor + dt : 0f;
            if (bottomFor >= BottomStuck) Want("bottom");
            if (Showing != null)
            {
                showLeft -= dt;
                if (showLeft <= 0f) Showing = null;
                return false;
            }
            bool quiet = sim.phase == FightPhase.Fighting && sim.hold == null && me.mode != FighterMode.Knockdown && sim.f[1].mode != FighterMode.Knockdown;
            calm = quiet ? calm + dt : 0f;
            if (pending.Count == 0 || calm < CalmNeeded) return false;
            Showing = pending[0]; pending.RemoveAt(0); showLeft = ShowFor; shown++;
            if (!DebugForget) PlayerPrefs.SetInt(Key(Showing), 1);
            return true;
        }

        /// <summary>Put away at once (the fight ended, a pause, a replay).</summary>
        public void Hide() { Showing = null; showLeft = 0f; }
    }
}
