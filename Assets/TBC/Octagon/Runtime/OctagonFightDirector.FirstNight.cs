using System.Text;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 016: FIRST NIGHT, the tutorial. A coach takes a new fighter through the whole game in one sitting, one thing at a time, with a
    /// sparring partner who helps: he holds still for the strikes, throws the shot to block, slip, counter or check, shoots for the sprawl, and
    /// lets himself be taken down. Each step says what to do in the words of the device in use and is ticked off when it has been done in the
    /// fight itself (from the fight's own events, not a timer). After the last step there is one real round with an easy opponent.
    /// From the main menu at any time (FIRST NIGHT); a player who has never finished it finds it lit on the menu.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        public const string FirstNightKey = "octagon.firstnight";
        /// <summary>The tutorial has been finished once (the menu stops lighting it).</summary>
        public static bool FirstNightDone => PlayerPrefs.GetInt(FirstNightKey, 0) == 1;

        public enum FnStep { Move, Jab, Combo, Body, Kicks, Power, Block, Slip, Counter, Check, Sprawl, Clinch, Takedown, Pound, Submit, Done }
        static readonly string[] FnTitles =
        {
            "MOVE", "THE JAB", "A COMBO", "TO THE BODY", "KICKS", "A LOADED PUNCH", "BLOCK", "SLIP", "COUNTER", "CHECK THE KICK",
            "SPRAWL", "THE CLINCH", "TAKE HIM DOWN", "GROUND AND POUND", "A SUBMISSION", "READY",
        };
        static readonly int[] FnNeed = { 1, 3, 1, 2, 2, 1, 3, 2, 1, 1, 1, 2, 1, 3, 1, 0 };

        bool firstNight, firstNightFight;
        FnStep fnStep;
        int fnCount;
        float fnMoved, fnWait;
        Vector3 fnLast;
        /// <summary>Tests: the tutorial is on, and the step it is at.</summary>
        public bool DebugFirstNight => firstNight;
        public FnStep DebugFnStep => fnStep;
        public int DebugFnCount => fnCount;
        public void DebugStartFirstNight() => StartFirstNight();
        public void DebugFirstNightTick(float dt) => UpdateFirstNight(dt);

        void StartFirstNight()
        {
            careerFight = careerDrill = false; titleFight = false;
            var config = new FightConfig
            {
                fighterA = Data.fighters[pIdx].id, fighterB = "sparring_ath", rounds = 1, roundSeconds = Data.rules.roundSeconds,
                training = true, drill = TrainingDrill.Pads, difficulty = Difficulty.Easy, seed = Random.Range(1, int.MaxValue)
            };
            if (Data.Fighter(config.fighterB).id != config.fighterB) config.fighterB = Data.fighters[cIdx].id;
            BuildFight(config, false);
            firstNight = true; firstNightFight = false;
            fnStep = FnStep.Move; fnCount = 0; fnMoved = 0f; fnWait = 0f; fnLast = Sim.f[0].pos;
            PartnerFor(fnStep);
            attractP = attractC = -1;
            state = AppState.Fight;
            hud.ShowScreen("fight");
            hud.ClearCallouts();
            fcam.Snap();
            hud.Announce("FIRST NIGHT · THE COACH WALKS YOU THROUGH IT");
        }

        /// <summary>What the partner does for a step.</summary>
        void PartnerFor(FnStep s)
        {
            if (brainB == null) return;
            switch (s)
            {
                case FnStep.Block: brainB.drill = TrainingDrill.Defense; brainB.tutor = CpuBrain.Tutor.Punches; break;
                case FnStep.Slip: case FnStep.Counter: brainB.drill = TrainingDrill.Defense; brainB.tutor = CpuBrain.Tutor.Straights; break;
                case FnStep.Check: brainB.drill = TrainingDrill.Defense; brainB.tutor = CpuBrain.Tutor.LowKick; break;
                case FnStep.Sprawl: brainB.drill = TrainingDrill.Defense; brainB.tutor = CpuBrain.Tutor.Takedown; break;
                default: brainB.drill = TrainingDrill.Pads; brainB.tutor = CpuBrain.Tutor.None; break;
            }
        }

        /// <summary>Every event of the fight: does it tick the step off?</summary>
        void FirstNightEvent(FightEvent e)
        {
            if (!firstNight || firstNightFight || fnWait > 0f) return;
            var me = Sim.f[0];
            bool mine = e.attacker == 0, hit = (e.type == FightEventType.Hit || e.type == FightEventType.Counter) && mine && e.move != null;
            bool counts = false;
            switch (fnStep)
            {
                case FnStep.Jab: counts = hit && e.move.id == "jab"; break;
                case FnStep.Body: counts = hit && e.move.Level == StrikeLevel.Body && !e.move.IsKick; break;
                case FnStep.Kicks: counts = hit && e.move.IsKick; break;
                case FnStep.Power: counts = e.type == FightEventType.PowerShot && mine; break;
                case FnStep.Block: counts = e.type == FightEventType.Blocked && e.defender == 0 || e.type == FightEventType.Parry && mine; break;
                case FnStep.Slip: counts = e.type == FightEventType.Evaded && e.defender == 0; break;
                case FnStep.Counter: counts = hit && (e.counter || e.type == FightEventType.Counter); break;
                case FnStep.Check: counts = e.type == FightEventType.Checked && mine; break;
                case FnStep.Sprawl: counts = e.type == FightEventType.Sprawled && mine; break;
                case FnStep.Clinch: counts = hit && me.mode == FighterMode.Clinch && e.move.IsKick; break;
                case FnStep.Takedown: counts = e.type == FightEventType.TakedownLanded && mine; break;
                case FnStep.Pound: counts = hit && me.mode == FighterMode.Ground && me.role == GrappleRole.Top; break;
                case FnStep.Submit: counts = e.type == FightEventType.SubAttempt && mine; break;
            }
            if (counts) FnCount();
        }

        void FnCount()
        {
            fnCount++;
            if (fnCount < FnNeed[(int)fnStep]) { Haptics.Play(HapticKind.Light); return; }
            hud.Callout(fnStep == FnStep.Submit ? "THAT'S THE NIGHT!" : "GOOD!", new Color(1f, .82f, .35f));
            Haptics.Play(HapticKind.Medium);
            fnWait = 1.4f; // a breath to read it before the next one
        }

        /// <summary>Every frame of the tutorial: the steps that are not events (moving, the combo), the move to the next step, and the real round.</summary>
        void UpdateFirstNight(float dt)
        {
            if (!firstNight || Sim == null || state != AppState.Fight) return;
            if (firstNightFight)
            {
                if (Sim.phase == FightPhase.Over && !FirstNightDone) PlayerPrefs.SetInt(FirstNightKey, 1);
                return;
            }
            var me = Sim.f[0];
            // the partner is there to help: he lets go of any hold, and if he ends up on top he lets you back up to try again
            if (Sim.hold != null && Sim.hold.attacker == 1) Sim.LetGo(1);
            if (Sim.TopNow == 1 && Sim.hold == null) { Sim.BackToTheFeet(); hud.Callout("BACK UP · TRY AGAIN", new Color(1f, .82f, .35f)); }
            if (fnStep == FnStep.Clinch) Sim.CoachTie(0); // the knee step: you have the dominant tie (with his, KICK would be the guillotine)
            if (fnWait > 0f)
            {
                fnWait -= dt;
                if (fnWait <= 0f) NextFnStep();
                return;
            }
            if (fnStep == FnStep.Move && me.mode == FighterMode.Neutral)
            {
                fnMoved += CombatGeometry.Flat(me.pos - fnLast).magnitude;
                if (fnMoved >= 4f) FnCount();
            }
            fnLast = me.pos;
            if (fnStep == FnStep.Combo && me.stats.bestCombo >= 3) FnCount();
            if (fnStep == FnStep.Submit) Sim.CoachPass(0); // no hold from inside his full guard: the coach puts you in side control
        }

        void NextFnStep()
        {
            fnStep++; fnCount = 0;
            var me = Sim.f[0];
            me.stats.bestCombo = 0; // the combo step counts its own
            if (fnStep != FnStep.Pound && fnStep != FnStep.Submit && fnStep != FnStep.Done) Sim.BackToTheFeet(); // each step from the feet
            PartnerFor(fnStep);
            if (fnStep != FnStep.Done) return;
            // the real round: an easy opponent, one round, every rule of a fight
            PlayerPrefs.SetInt(FirstNightKey, 1);
            hud.Announce("NOW FOR REAL · ONE ROUND");
            var config = new FightConfig
            {
                fighterA = Sim.f[0].def.id, fighterB = Data.fighters[cIdx].id, rounds = 1, roundSeconds = Data.rules.roundSeconds,
                difficulty = Difficulty.Easy, seed = Random.Range(1, int.MaxValue)
            };
            if (config.fighterB == config.fighterA) config.fighterB = Data.fighters[(cIdx + 1) % Data.fighters.Length].id;
            BuildFight(config, false);
            firstNight = true; firstNightFight = true;
            BeginWalkout();
        }

        /// <summary>The coach's panel: the steps, the one in hand in gold, and how to do it.</summary>
        string FirstNightText()
        {
            var sb = new StringBuilder();
            int at = (int)fnStep, all = (int)FnStep.Done;
            sb.Append("<b>FIRST NIGHT</b>   ").Append(Mathf.Min(at + 1, all)).Append(" / ").Append(all).Append('\n');
            sb.Append("<color=#ffd27a><b>").Append(FnTitles[at]).Append("</b></color>");
            int need = FnNeed[at];
            if (need > 1) sb.Append("   ").Append(Mathf.Min(fnCount, need)).Append(" / ").Append(need);
            sb.Append('\n').Append(fnWait > 0f ? "Good. Next..." : FnHow(fnStep));
            if (at + 1 < all) sb.Append("\n\n<color=#8d99ab>Next: ").Append(FnTitles[at + 1]).Append("</color>");
            sb.Append("\n<color=#8d99ab>PAUSE to leave · come back from the menu</color>");
            return sb.ToString();
        }

        string FnHow(FnStep s)
        {
            bool touch = hud.Device == PromptDevice.Touch, pad = hud.Device == PromptDevice.Gamepad;
            string K(string a) => hud.Key(a);
            string slip = touch ? "Flick SLIP left or right" : pad ? "Flick the right stick" : "Press Q or E";
            switch (s)
            {
                case FnStep.Move: return (touch ? "Use the stick on the left." : pad ? "Use the left stick." : "Use W A S D.") + " Circle him, step in and out.";
                case FnStep.Jab: return "Step in range and land three jabs: " + K("jab") + ". Quick, and you're back out.";
                case FnStep.Combo: return "Land three in a row: " + K("jab") + ", then " + K("cross") + ", then " + K("hook") + ". Each one as the last lands.";
                case FnStep.Body: return "Punch to the body twice: hold " + K("level") + " and punch. Body shots tire him out.";
                case FnStep.Kicks: return "Land two kicks: " + K("kick") + " to the body, " + K("low") + " to the leg. A hurt leg slows him down.";
                case FnStep.Power: return "Hold " + K("cross") + " to load it, let go to throw it. Loaded shots break a guard and can end a fight.";
                case FnStep.Block: return "He'll punch now. Hold " + K("block") + " as they come. Block three. Timed right as it lands, it's a PARRY.";
                case FnStep.Slip: return "He throws straight shots. " + slip + " as they come. Slip two.";
                case FnStep.Counter: return "Make him miss, or block it, then hit back at once. A counter lands harder.";
                case FnStep.Check: return "He'll kick your leg. Hold " + K("block") + " and press " + K("low") + " as it comes: a CHECK hurts his shin.";
                case FnStep.Sprawl: return "He'll shoot for your legs. Tap " + K("grab") + " the moment he dips: SPRAWL.";
                case FnStep.Clinch: return "Walk in close and tap " + K("grab") + " to tie up. Then " + K("kick") + " for knees. Land two.";
                case FnStep.Takedown: return "From a step away, tap " + K("grab") + " to shoot. Up close it clinches: then " + K("grab") + " again trips him.";
                case FnStep.Pound: return "On top, punch: " + (touch ? "the punch buttons" : K("punches")) + ". Land three. Lost the spot? Take him down again.";
                case FnStep.Submit: return "On top, press " + K("kick") + " for a hold, then tap any button as the needle crosses the gold. In his guard there's no hold: the coach passes it for you this time. Not on top? Take him down again.";
                default: return "That's everything. One real round now, against an easy opponent.";
            }
        }
    }
}
