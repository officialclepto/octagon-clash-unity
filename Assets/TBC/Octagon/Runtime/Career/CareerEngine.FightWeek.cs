using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013: rivals and fight week. A rival is made by a loss (or by trash talk at a press conference, or a callout that went viral); while
    /// the rivalry is on, they call the player out in the news now and then, which heats it up (time cools it down). A fight against the rival
    /// is a main event with a bigger purse, THE REMATCH once they have met. Big fights (a title, the rival, a main event, the Fight House
    /// final) have a fight week: a press conference first, where RESPECT, TRASH TALK or WALKING OFF moves the hype and how the opponent comes
    /// out on the night, then the weigh-in on the stage.
    /// </summary>
    public sealed partial class CareerEngine
    {
        public const int Respect = 1, TrashTalk = 2, WalkOff = 3;

        /// <summary>A title, the rival, a five-round main event or the Fight House final.</summary>
        public bool BigFight => S.hasFight && (S.fight.title || S.fight.rival || S.fight.rounds >= 5 || S.fight.house && S.houseRound >= 3);
        /// <summary>Fight week of a big fight, and the press conference has not been held yet.</summary>
        public bool PressDue => FightWeek && BigFight && S.fight.approach == 0;

        public CareerFighter Rival => string.IsNullOrEmpty(S.rival) ? null : Find(S.rival);

        /// <summary>A new rival (or the old one, hotter). No news line: the caller says why.</summary>
        public void SetRival(string id, float heat)
        {
            if (string.IsNullOrEmpty(id) || id == MeId || Find(id) == null) return;
            if (S.rival == id) { S.rivalHeat = Mathf.Min(100f, S.rivalHeat + 15f); return; }
            S.rival = id; S.rivalHeat = Mathf.Clamp(heat, 0f, 100f); S.rivalWins = S.rivalLosses = 0;
        }

        static readonly string[] Callouts =
        {
            "{rival} on a podcast: \"{me} knows what happened. Sign the contract.\"",
            "{rival} posts the scorecards from their fight: \"Remember this, {me}?\"",
            "{rival}: \"Any time, any place. Even in front of {me}'s home crowd.\"",
            "{rival} turns up at open workouts in a shirt with {me}'s face crossed out",
            "{rival} says {me} has been ducking the fight",
            "{rival} after training: \"Next time it doesn't go to the judges.\"",
            "Fans want it: {rival} vs {me} trends all day",
            "{rival} sends {me} a pair of running shoes: \"For when you see me coming.\"",
        };

        /// <summary>A week of the rivalry: a callout in the news now and then (it heats up), otherwise it cools a little.</summary>
        void RivalWeek()
        {
            var r = Rival;
            if (r == null) { S.rival = ""; S.rivalHeat = 0f; return; }
            if (Aux() < .18f + S.rivalHeat / 500f)
            {
                News(Fill(Callouts[Mathf.Min(Callouts.Length - 1, (int)(Aux() * Callouts.Length))]));
                S.rivalHeat = Mathf.Min(100f, S.rivalHeat + 5f);
            }
            else S.rivalHeat = Mathf.Max(10f, S.rivalHeat - 1.5f);
        }

        /// <summary>What the rivalry looks like: "1-1 · HEAT 64".</summary>
        public string RivalLine => Rival == null ? "" : (S.rivalWins + S.rivalLosses > 0 ? S.rivalWins + "-" + S.rivalLosses + " · " : "") + "HEAT " + Mathf.RoundToInt(S.rivalHeat);

        // ------------------------------------------------------------ the press conference
        /// <summary>What the opponent says at the press conference (picked from the matchup, never from the career's dice).</summary>
        public string PressQuote()
        {
            var opp = Opponent;
            if (opp == null) return "";
            var o = S.fight;
            string[] lines;
            if (o.title && S.champion) lines = new[] { "I've watched every one of {me}'s fights. On Saturday the belt changes hands.", "{me} has had a good run. Good runs end.", "Enjoy the belt this week, {me}. It's on loan." };
            else if (o.title) lines = new[] { "This belt doesn't leave my waist. {me} is just the next name on the list.", "Everybody wants a title shot until they get one.", "I've beaten better than {me} to keep this belt." };
            else if (o.rival && S.rivalLosses > S.rivalWins) lines = new[] { "I beat {me} once. I'll do it again, faster.", "{me} wanted the rematch. Be careful what you wish for.", "Same result, earlier round." };
            else if (o.rival) lines = new[] { "{me} got lucky. Lightning doesn't strike twice.", "I've thought about that night every day since.", "This time I'm ready for everything {me} has." };
            else if (o.house) lines = new[] { "One house, one contract. It's mine.", "I've lived with {me} for weeks. I know every weakness.", "Season one ends with my hand raised." };
            else if (opp.Overall >= S.me.Overall + 3) lines = new[] { "No disrespect, but {me} isn't ready for this level.", "{me} is a nice story. Stories end.", "I'm going to show {me} what the top of the division looks like." };
            else lines = new[] { "Everybody's counting me out. Good. I've been the underdog my whole life.", "{me} is overrated, and on Saturday everyone finds out.", "The hype is all on {me}'s side. The skills are on mine." };
            int pick = (int)(Hash01(opp.id, "press" + S.week) * lines.Length);
            return Fill(lines[Mathf.Clamp(pick, 0, lines.Length - 1)]).Replace(S.me.FullName, S.me.LastName);
        }

        public static string ApproachName(int a) => a == Respect ? "COMPOSED" : a == TrashTalk ? "FIRED UP" : a == WalkOff ? "RATTLED" : "";

        /// <summary>What an answer at the press conference does (for the buttons).</summary>
        public static string PressEffects(int a) => a switch
        {
            Respect => "Hype +3. They stay COMPOSED: patient, looking to counter.",
            TrashTalk => "Hype +10 and lots of new followers. They come out FIRED UP: forward and wild, open to counters. They may become your rival.",
            WalkOff => "Hype +6, a $1,000 fine. They are RATTLED: slow to get going and unsure.",
            _ => ""
        };

        /// <summary>The player's answer (1 respect, 2 trash talk, 3 walk off). Returns the news line.</summary>
        public string Press(int choice)
        {
            var opp = Opponent;
            if (!S.hasFight || opp == null || choice < Respect || choice > WalkOff) return "";
            S.fight.approach = choice;
            string line;
            switch (choice)
            {
                case Respect:
                    S.hype = Mathf.Clamp(S.hype + 3, 0, 100); S.followers += Mathf.RoundToInt(800 + S.hype * 40);
                    line = "Kept it respectful at the press conference with " + opp.FullName;
                    break;
                case TrashTalk:
                    S.hype = Mathf.Clamp(S.hype + 10, 0, 100); S.followers += Mathf.RoundToInt(2500 + S.hype * 150);
                    line = "Trash talk at the press conference: " + opp.FullName + " is fired up";
                    if (string.IsNullOrEmpty(S.rival)) { SetRival(opp.id, 40f); line += " and is your rival now"; }
                    else if (S.rival == opp.id) S.rivalHeat = Mathf.Min(100f, S.rivalHeat + 15f);
                    break;
                default:
                    S.hype = Mathf.Clamp(S.hype + 6, 0, 100); S.followers += Mathf.RoundToInt(1500 + S.hype * 90);
                    S.money = Mathf.Max(0, S.money - 1000);
                    line = "Walked off the press conference stage ($1,000 fine). " + opp.FullName + " looked rattled";
                    break;
            }
            News(line);
            return line;
        }

        /// <summary>How the press conference changes the opponent on the night.</summary>
        static void Approach(int approach, FighterDef d, StyleDef st)
        {
            switch (approach)
            {
                case Respect: st.aggression *= .88f; st.counterBias = Mathf.Min(1f, st.counterBias * 1.2f); break;
                case TrashTalk: st.aggression = Mathf.Min(1.2f, st.aggression * 1.35f); st.counterBias *= .7f; d.power *= 1.04f; break;
                case WalkOff: st.aggression *= .85f; st.counterBias *= .85f; d.cardio *= .96f; break;
            }
        }

        // ------------------------------------------------------------ the weigh-in
        /// <summary>The scales: once a fight. More than 0.8 kg over the limit misses weight (20 % of the purse goes to the opponent).</summary>
        public string WeighIn()
        {
            var o = S.fight;
            if (o.weighed) return WeighLine();
            o.weighed = true;
            S.missedWeight = S.weightGap > .8f;
            float limit = LimitLbs;
            o.myWeight = S.missedWeight ? limit + S.weightGap * 2.2046f : limit - AuxRange(.1f, .8f);
            o.oppWeight = limit - AuxRange(.1f, .9f);
            if (S.missedWeight)
            {
                S.hype = Mathf.Max(0, S.hype - 4);
                News("Missed weight by " + (S.weightGap * 2.2046f).ToString("0.0") + " lb");
            }
            return WeighLine();
        }

        /// <summary>The result of the weigh-in (empty before it).</summary>
        public string WeighLine()
        {
            var o = S.fight;
            if (!S.hasFight || !o.weighed) return "";
            var opp = Opponent;
            if (S.missedWeight)
                return "MISSED WEIGHT BY " + (o.myWeight - LimitLbs).ToString("0.0") + " LB · 20% OF YOUR PURSE GOES TO " + (opp != null ? opp.LastName.ToUpperInvariant() : "YOUR OPPONENT");
            return "ON WEIGHT · " + o.myWeight.ToString("0.0") + " LB";
        }
    }
}
