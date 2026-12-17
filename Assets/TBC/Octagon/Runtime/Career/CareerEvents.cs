using System;
using UnityEngine;

namespace TBC.Octagon
{
    public sealed class CareerChoice
    {
        public string label = "", result = "";
        public float hype, weight, fatigue, xp, injuryChance;
        public int followers, money, energy, points;
        public CareerAttr xpAttr;
        public string coach = "";
        public bool rival, retire;
    }

    public sealed class CareerEventDef
    {
        public string id = "", title = "", text = "";
        public bool special, once;
        public Func<CareerEngine, bool> when;
        public CareerChoice[] choices = Array.Empty<CareerChoice>();
    }

    /// <summary>
    /// Story moments between fights: life in the Fight House, media, sponsors, rivals, camp problems, family and the end of
    /// a career. All people and companies here are invented. {opp}, {rival}, {champ}, {show} and {promo} are filled in.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // the event table is immutable
    public static class CareerEvents
    {
        static CareerChoice C(string label, string result) => new CareerChoice { label = label, result = result };

        static bool House(CareerEngine e) => e.S.phase == CareerPhase.House;
        static bool Climbing(CareerEngine e) => e.S.phase == CareerPhase.Regional || e.S.phase == CareerPhase.Pro;
        static bool Pro(CareerEngine e) => e.S.phase == CareerPhase.Pro;

        public static readonly CareerEventDef[] All =
        {
            // ---------------------------------------------------------------- special (triggered by the story)
            new CareerEventDef
            {
                id = "coach_pick", special = true, title = "PICK YOUR COACH",
                text = "Welcome to the {show}. Two head coaches run the house and each one picks a team. " +
                       "Coach Angelo Varga is a wrestling and jiu-jitsu man. Coach Terrence Holt built his name on the pads. Both want you.",
                choices = new[]
                {
                    new CareerChoice { label = "TEAM VARGA (GRAPPLING)", result = "Joined Team Varga: +15% XP on clinch, takedowns, takedown defence and ground", coach = "grappling", hype = 2 },
                    new CareerChoice { label = "TEAM HOLT (STRIKING)", result = "Joined Team Holt: +15% XP on punching, kicking, speed, footwork and chin", coach = "striking", hype = 2 },
                }
            },
            new CareerEventDef
            {
                id = "retire_call", special = true, title = "THE BODY TALKS",
                text = "Forty years old. Mornings hurt, cuts take longer to close and the young lions keep coming. " +
                       "Your family asks the question nobody in the gym will: is it time?",
                choices = new[]
                {
                    new CareerChoice { label = "RETIRE A LEGEND", result = "Announced your retirement", retire = true },
                    new CareerChoice { label = "ONE MORE RUN", result = "Not done yet. One more run at it", hype = 4, fatigue = 10 },
                }
            },

            // ---------------------------------------------------------------- Fight House life
            new CareerEventDef
            {
                id = "house_prank", once = true, when = House, title = "HOUSE PRANK",
                text = "You wake up to find your housemates have filled your room with packing peanuts. The cameras caught everything.",
                choices = new[]
                {
                    new CareerChoice { label = "LAUGH IT OFF", result = "Laughed off the prank. The fans loved it", hype = 3, followers = 2500 },
                    new CareerChoice { label = "GET EVEN", result = "Got revenge on the pranksters. The house is at war", hype = 6, followers = 4000, fatigue = 6 },
                }
            },
            new CareerEventDef
            {
                id = "house_confessional", when = House, title = "CONFESSIONAL BOOTH",
                text = "The producers sit you down in the confessional booth and ask what you think of {opp}.",
                choices = new[]
                {
                    new CareerChoice { label = "TRASH TALK", result = "Called out {opp} in the confessional", hype = 8, followers = 5000, rival = true },
                    new CareerChoice { label = "SHOW RESPECT", result = "Kept it respectful in the confessional", hype = 2, followers = 1500 },
                }
            },
            new CareerEventDef
            {
                id = "house_homesick", once = true, when = House, title = "HOMESICK",
                text = "No phones, no family, six weeks in a house with fighters. Tonight it hits you hard.",
                choices = new[]
                {
                    new CareerChoice { label = "WRITE A LETTER HOME", result = "Wrote home and slept properly for the first time in a week", fatigue = -12 },
                    new CareerChoice { label = "TRAIN THROUGH IT", result = "Turned the homesickness into extra roadwork", xpAttr = CareerAttr.Cardio, xp = 70, fatigue = 8 },
                }
            },
            new CareerEventDef
            {
                id = "house_kitchen", once = true, when = House, title = "KITCHEN BUST-UP",
                text = "Someone ate your meal-prep chicken. Again. Two housemates are already squaring up in the kitchen.",
                choices = new[]
                {
                    new CareerChoice { label = "BREAK IT UP", result = "Broke up the kitchen fight. The coaches noticed", hype = 2, points = 1 },
                    new CareerChoice { label = "GRAB THE POPCORN", result = "Watched the kitchen drama unfold. Great TV", followers = 3500, hype = 3 },
                }
            },
            new CareerEventDef
            {
                id = "house_extra", when = House, title = "LATE NIGHT AT THE GYM",
                text = "The coaches leave the training centre open late. Your next opponent is still in there working.",
                choices = new[]
                {
                    new CareerChoice { label = "OUTWORK THEM", result = "Stayed late and outworked {opp}", xpAttr = CareerAttr.Footwork, xp = 60, fatigue = 9 },
                    new CareerChoice { label = "REST UP", result = "Went to bed early while {opp} burned out", fatigue = -10 },
                }
            },

            // ---------------------------------------------------------------- media, fans and money
            new CareerEventDef
            {
                id = "podcast", when = Climbing, title = "PODCAST INVITE",
                text = "Grapple Talk, a fight podcast with a big following, wants you on this week. It's a three-hour drive.",
                choices = new[]
                {
                    new CareerChoice { label = "GO ON THE SHOW", result = "Went on Grapple Talk and told your story", hype = 5, followers = 6000, energy = -1 },
                    new CareerChoice { label = "STAY IN THE GYM", result = "Turned down the podcast to stay in camp", xpAttr = CareerAttr.HandSpeed, xp = 40 },
                }
            },
            new CareerEventDef
            {
                id = "sponsor_small", when = e => e.S.phase == CareerPhase.Regional, title = "LOCAL SPONSOR",
                text = "Riverside Auto Body wants its logo on your shorts. It's not glamorous, but it pays the rent.",
                choices = new[]
                {
                    new CareerChoice { label = "TAKE THE DEAL (+$800)", result = "Signed with Riverside Auto Body", money = 800 },
                    new CareerChoice { label = "HOLD OUT FOR BETTER", result = "Turned down a small sponsor", hype = 1 },
                }
            },
            new CareerEventDef
            {
                id = "sponsor_big", when = e => Pro(e) && e.S.followers > 20000, title = "SPONSOR OFFER",
                text = "VoltRush energy drinks offers a deal: their can on every post and their logo on your walkout shirt.",
                choices = new[]
                {
                    new CareerChoice { label = "SIGN IT (+$7,500)", result = "Signed a sponsorship with VoltRush", money = 7500, hype = -1, followers = 3000 },
                    new CareerChoice { label = "PASS", result = "Passed on the VoltRush sponsorship", hype = 1 },
                }
            },
            new CareerEventDef
            {
                id = "viral_callout", when = Climbing, title = "CALLED OUT",
                text = "A fighter in the division posts a clip of your last fight with three crying-laughing emojis. It's everywhere.",
                choices = new[]
                {
                    new CareerChoice { label = "FIRE BACK", result = "Fired back online. A rivalry is born", hype = 7, followers = 9000, rival = true },
                    new CareerChoice { label = "IGNORE IT", result = "Ignored the noise and kept working", xpAttr = CareerAttr.Chin, xp = 30 },
                }
            },
            new CareerEventDef
            {
                id = "kids_class", when = Climbing, title = "KIDS' CLASS",
                text = "Your old gym asks you to teach a Saturday kids' class. Twenty little fighters are waiting for you.",
                choices = new[]
                {
                    new CareerChoice { label = "TEACH THE CLASS", result = "Taught the kids' class. The video went viral", followers = 4000, hype = 2, energy = -1 },
                    new CareerChoice { label = "NOT THIS WEEK", result = "Couldn't make the kids' class" },
                }
            },
            new CareerEventDef
            {
                id = "press_temper", once = true, when = Pro, title = "PRESS CONFERENCE",
                text = "A reporter brings up your worst loss. You can feel the cameras waiting for you to snap.",
                choices = new[]
                {
                    new CareerChoice { label = "STAY COOL", result = "Answered calmly. Respect earned", hype = 2, followers = 3000 },
                    new CareerChoice { label = "FLIP THE TABLE", result = "Flipped the press table. The clip has millions of views", hype = 9, followers = 25000, money = -2500 },
                }
            },
            new CareerEventDef
            {
                id = "poster", when = e => Pro(e) && e.RankOf(CareerEngine.MeId) <= 8, title = "ON THE POSTER",
                text = "{promo} wants you front and centre on the next event poster, with a full media day.",
                choices = new[]
                {
                    new CareerChoice { label = "DO THE MEDIA DAY", result = "Headlined the media day", hype = 6, followers = 20000, energy = -1 },
                    new CareerChoice { label = "STAY IN CAMP", result = "Skipped the media day to train", xpAttr = CareerAttr.Punching, xp = 50 },
                }
            },
            new CareerEventDef
            {
                id = "documentary", once = true, when = e => Pro(e) && e.S.followers > 50000, title = "DOCUMENTARY CREW",
                text = "A streaming service wants to film a documentary about your camp: cameras in the gym, at home, everywhere.",
                choices = new[]
                {
                    new CareerChoice { label = "LET THEM IN", result = "Agreed to a camp documentary", followers = 40000, hype = 6, fatigue = 6, money = 5000 },
                    new CareerChoice { label = "KEEP IT PRIVATE", result = "Turned down the documentary" },
                }
            },
            new CareerEventDef
            {
                id = "merch", once = true, when = e => e.S.followers > 15000, title = "YOUR OWN MERCH",
                text = "A print shop offers to launch a T-shirt line with your name and nickname.",
                choices = new[]
                {
                    new CareerChoice { label = "LAUNCH IT", result = "Launched your own merch line", money = 2000, followers = 5000, hype = 2 },
                    new CareerChoice { label = "NOT YET", result = "Held off on merch for now" },
                }
            },
            new CareerEventDef
            {
                id = "charity", when = Climbing, title = "CHARITY NIGHT",
                text = "The local children's hospital is holding a fundraiser and asks you to sign gloves for the auction.",
                choices = new[]
                {
                    new CareerChoice { label = "BE THERE", result = "Signed gloves at the hospital fundraiser", followers = 3000, hype = 2 },
                    new CareerChoice { label = "SEND A SIGNED GLOVE", result = "Sent a signed glove to the fundraiser", followers = 800 },
                }
            },

            // ---------------------------------------------------------------- camp and body
            new CareerEventDef
            {
                id = "hard_sparring", when = e => e.S.injuryWeeks <= 0, title = "HARD SPARRING",
                text = "A heavier teammate wants to go full speed today. It would be great work, and dangerous.",
                choices = new[]
                {
                    new CareerChoice { label = "GO TO WAR", result = "Went to war in sparring", xpAttr = CareerAttr.Chin, xp = 80, fatigue = 12, injuryChance = .25f },
                    new CareerChoice { label = "KEEP IT TECHNICAL", result = "Kept sparring light and technical", xpAttr = CareerAttr.Footwork, xp = 35 },
                }
            },
            new CareerEventDef
            {
                id = "diet_slip", when = e => e.S.hasFight, title = "FAMILY BARBECUE",
                text = "It's your cousin's birthday and the barbecue smells unbelievable. You're {gap} lb over the limit.",
                choices = new[]
                {
                    new CareerChoice { label = "STICK TO THE PLAN", result = "Ate grilled chicken and salad at the barbecue", fatigue = 3 },
                    new CareerChoice { label = "ENJOY IT", result = "Ate everything at the barbecue. The scale noticed", weight = .9f, fatigue = -8 },
                }
            },
            new CareerEventDef
            {
                id = "film_study", when = e => e.S.hasFight, title = "FILM STUDY",
                text = "Your coach thinks {opp} drops the right hand after every jab. Studying it means a long night of tape.",
                choices = new[]
                {
                    new CareerChoice { label = "STUDY THE TAPE", result = "Found a hole in {opp}'s game", points = 1, fatigue = 4 },
                    new CareerChoice { label = "TRUST YOUR SKILLS", result = "Skipped film study and slept", fatigue = -6 },
                }
            },
            new CareerEventDef
            {
                id = "altitude", once = true, when = e => Climbing(e) && e.S.money >= 3000, title = "ALTITUDE CAMP",
                text = "A mountain training camp has one spot left. Thin air, brutal hills and a $3,000 bill.",
                choices = new[]
                {
                    new CareerChoice { label = "BOOK IT (-$3,000)", result = "Trained at altitude. Your gas tank is bigger", money = -3000, xpAttr = CareerAttr.Cardio, xp = 220, fatigue = 10 },
                    new CareerChoice { label = "TRAIN AT HOME", result = "Stayed home for camp" },
                }
            },
            new CareerEventDef
            {
                id = "sore_knee", when = e => e.S.injuryWeeks <= 0, title = "SORE KNEE",
                text = "Your knee is swollen after a long run. The physio can see you, for a price.",
                choices = new[]
                {
                    new CareerChoice { label = "SEE THE PHYSIO (-$400)", result = "The physio sorted out your knee", money = -400, fatigue = -10 },
                    new CareerChoice { label = "PUSH THROUGH", result = "Pushed through the sore knee", xpAttr = CareerAttr.Kicking, xp = 40, injuryChance = .35f },
                }
            },
            new CareerEventDef
            {
                id = "no_sleep", when = e => e.S.hasFight, title = "CAN'T SLEEP",
                text = "Three in the morning and your mind is replaying the fight over and over.",
                choices = new[]
                {
                    new CareerChoice { label = "BREATHING ROUTINE", result = "Calmed the nerves with a breathing routine", fatigue = -8 },
                    new CareerChoice { label = "WATCH MORE TAPE", result = "Spent the night on tape", points = 1, fatigue = 7 },
                }
            },
            new CareerEventDef
            {
                id = "first_coach", once = true, title = "AN OLD FRIEND",
                text = "Your first coach from back home shows up at the gym. He taught you your first jab twenty years ago.",
                choices = new[]
                {
                    new CareerChoice { label = "TRAIN WITH HIM", result = "Worked the basics with your first coach", xpAttr = CareerAttr.HandSpeed, xp = 70 },
                    new CareerChoice { label = "TAKE HIM TO DINNER", result = "Caught up with your first coach over dinner", fatigue = -10, money = -150 },
                }
            },
            new CareerEventDef
            {
                id = "rival_mocks", when = e => !string.IsNullOrEmpty(e.S.rival), title = "RIVAL TALKS",
                text = "{rival} goes on a livestream and says you only win against nobodies.",
                choices = new[]
                {
                    new CareerChoice { label = "CLAP BACK", result = "Clapped back at {rival}", hype = 6, followers = 7000 },
                    new CareerChoice { label = "LET YOUR HANDS TALK", result = "Took the anger to the heavy bag", xpAttr = CareerAttr.Punching, xp = 60 },
                }
            },
            new CareerEventDef
            {
                id = "wrestling_camp", when = e => Climbing(e) && e.S.injuryWeeks <= 0, title = "WRESTLING ROOM",
                text = "A college wrestling team invites you to their morning practice. They will not go easy on you.",
                choices = new[]
                {
                    new CareerChoice { label = "GET IN THE ROOM", result = "Survived a college wrestling practice", xpAttr = CareerAttr.TakedownDefense, xp = 90, fatigue = 12 },
                    new CareerChoice { label = "MAYBE NEXT TIME", result = "Skipped the wrestling practice" },
                }
            },
            new CareerEventDef
            {
                id = "title_talk", when = e => Pro(e) && !e.S.champion && e.RankOf(CareerEngine.MeId) <= 5, title = "TITLE TALK",
                text = "A reporter asks if you deserve a shot at {champ} next.",
                choices = new[]
                {
                    new CareerChoice { label = "\"I'M NEXT\"", result = "Demanded a title shot against {champ}", hype = 8, followers = 12000 },
                    new CareerChoice { label = "\"ONE FIGHT AT A TIME\"", result = "Stayed focused on the next fight", xpAttr = CareerAttr.Cardio, xp = 40 },
                }
            },
        };

        public static CareerEventDef Get(string id)
        {
            foreach (var e in All) if (e.id == id) return e;
            return null;
        }

        /// <summary>One-line summary of what a choice does (shown under the button).</summary>
        public static string Effects(CareerChoice c)
        {
            var sb = new System.Text.StringBuilder();
            void Add(string s) { if (sb.Length > 0) sb.Append(" · "); sb.Append(s); }
            if (c.hype != 0) Add((c.hype > 0 ? "+" : "") + c.hype.ToString("0") + " hype");
            if (c.followers != 0) Add((c.followers > 0 ? "+" : "−") + CareerData.Followers(Mathf.Abs(c.followers)) + " followers");
            if (c.money != 0) Add((c.money > 0 ? "+" : "−") + CareerData.Money(Mathf.Abs(c.money)));
            if (c.xp > 0) Add("+" + c.xp.ToString("0") + " XP " + CareerData.AttrNames[(int)c.xpAttr].ToLowerInvariant());
            if (c.points > 0) Add("+" + c.points + " skill point" + (c.points > 1 ? "s" : ""));
            if (c.fatigue != 0) Add((c.fatigue > 0 ? "+" : "−") + Mathf.Abs(c.fatigue).ToString("0") + " fatigue");
            if (c.energy != 0) Add((c.energy > 0 ? "+" : "−") + Mathf.Abs(c.energy) + " session");
            if (c.weight > 0) Add("+" + (c.weight * 2.2046f).ToString("0.0") + " lb to cut");
            if (c.injuryChance > 0) Add(Mathf.RoundToInt(c.injuryChance * 100) + "% injury risk");
            if (c.rival) Add("makes a rival");
            if (c.retire) Add("ends your career");
            return sb.ToString();
        }
    }
}
