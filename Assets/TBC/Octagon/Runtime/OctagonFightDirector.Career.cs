using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Octagon
{
    /// <summary>
    /// Career mode flow: create a fighter, get through the Fight House (an original reality-show tournament) or the regional
    /// circuit, then climb the pro rankings. Weekly training (quick sessions or playable 45-second drills), fight offers,
    /// weigh-ins, story events, played or simulated fights. Saves after every action.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        enum CScreen { Start, Create, Attributes, Hub, Train, TrainMode, Offers, NextFight, FightNight, Rankings, Skills, News, Event, Message, Retire, Retired, Look,
                       Moves, Lesson, Face, Press, WeighIn, Records, Hall } // Build 013

        public const string CareerMeId = "career_me", CareerOppId = "career_opp";
        public const float DrillSeconds = 45f;

        CareerEngine career;
        CScreen cs;
        readonly int[] cFocus = new int[32];
        readonly List<string> cIds = new List<string>();
        OctagonHud.CareerView cv;
        CareerCreateSpec spec;
        int homeIdx, bodyIdx, classIdx = 3, styleIdx;
        bool careerFight, careerApplied, careerDrill;
        CareerSession drillSession, pendingDrill;
        int lessonIdx = -1, pendingLesson; // Build 013: the move of the lesson being played (-1: a drill), and the one chosen on MOVES
        string careerWeigh = "";
        string msgTitle = "", msgSub = "", msgBody = "", msgPortrait = "";
        CScreen msgNext = CScreen.Hub;
        int[] trainGhost, skillsGhost;
        // name entry: TouchScreenKeyboard on phones, typed characters on desktop
        int editField = -1;
        string editText = "";
        bool editFresh; // the first key replaces the whole name (like a selected field)
        TouchScreenKeyboard kb;
        bool textHooked;

        public bool CareerTyping => editField >= 0;
        bool InCareerBout => careerFight || careerDrill;

        // ------------------------------------------------------------ entry
        void OpenCareer()
        {
            career = CareerEngine.Load();
            LoadMyPicture();
            JoinRoster(); // a career that ended before Build 009
            if (career != null) { cFocus[(int)CScreen.Start] = 0; EnterCareer(CScreen.Start); }
            else BeginCreate();
        }

        void BeginCreate()
        {
            spec = new CareerCreateSpec();
            homeIdx = 0; bodyIdx = 0; classIdx = 3; styleIdx = 0;
            RandomName();
            ApplySpecChoices();
            spec.hair = 2; spec.hairColor = 0; spec.shorts = 1; spec.trim = 3; spec.shortsStyle = 2; // a crew cut and red trunks with white trim
            PreviewCreated();
            cFocus[(int)CScreen.Create] = 0;
            EnterCareer(CScreen.Create);
        }

        void RandomName()
        {
            bool women = CareerData.IsWomen(CareerData.Bodies[bodyIdx]);
            spec.first = (women ? CareerData.WomenFirst : CareerData.FirstNames)[Random.Range(0, (women ? CareerData.WomenFirst : CareerData.FirstNames).Length)];
            spec.last = CareerData.LastNames[Random.Range(0, CareerData.LastNames.Length)];
            spec.nickname = CareerData.Nicknames[Random.Range(0, CareerData.Nicknames.Length)];
        }

        void ApplySpecChoices()
        {
            spec.model = CareerData.Bodies[bodyIdx];
            var classes = CareerData.Classes(CareerData.IsWomen(spec.model));
            classIdx = Mathf.Clamp(classIdx, 0, classes.Length - 1);
            spec.weightClass = classes[classIdx];
            spec.style = CareerData.Styles[styleIdx];
            spec.hometown = CareerData.Hometowns[homeIdx];
        }

        void EnterCareer(CScreen s)
        {
            state = AppState.Menu;
            fe = "career";
            feTimer = 0;
            settingsOpen = false;
            careerFight = careerDrill = false;
            lessonIdx = -1; // Build 013
            titleFight = false;
            hud.Letterbox(false, true);
            if (hud.CurrentScreen != "career") hud.ShowScreen("career");
            bool changed = s != cs;
            cs = s;
            if (s == CScreen.Train && changed) trainGhost = career != null ? (int[])career.Me.a.Clone() : null;
            if (s == CScreen.Skills && changed) skillsGhost = career != null ? (int[])career.Me.a.Clone() : null;
            WantLooks();
            RefreshCareer(changed);
        }

        // ------------------------------------------------------------ view building
        void Item(OctagonHud.CareerView v, string id, string label, string value = "", string hint = "", bool enabled = true, bool adjust = false)
        {
            v.Add(label, value, hint, enabled, adjust);
            cIds.Add(id);
        }

        OctagonHud.CareerView NewView()
        {
            var v = new OctagonHud.CareerView();
            if (career == null) { v.header = false; return v; }
            var me = career.Me; var S = career.S;
            v.hName = me.FullName.ToUpperInvariant();
            v.hLine = (string.IsNullOrEmpty(me.nickname) ? "" : "“" + me.nickname + "”  ·  ") + me.Record + "  ·  OVR " + me.Overall + "  ·  " + career.PhaseLabel;
            v.hMoney = CareerData.Money(S.money);
            v.hFans = CareerData.Followers(S.followers) + " FOLLOWERS  ·  " + career.Stardom;
            v.hDate = career.Date + "  ·  AGE " + me.age;
            v.hPortrait = MePortrait;
            v.hHype = S.hype; v.hEnergy = career.Retired ? -1 : S.energy; v.hEnergyMax = 3;
            return v;
        }

        string ControlsLine()
        {
            switch (input.Device)
            {
                case PromptDevice.Gamepad: return "D-PAD choose · A select · LEFT/RIGHT adjust · B back";
                case PromptDevice.Touch: return "";
                default: return "UP/DOWN choose · ENTER select · LEFT/RIGHT adjust · BACKSPACE back";
            }
        }

        static string Lb(float kg) => (kg * 2.2046f).ToString("0.0") + " lb";

        void RefreshCareer(bool resetScroll = false)
        {
            if (career != null && !string.IsNullOrEmpty(career.S.pendingEvent) && career.PendingEvent == null) career.S.pendingEvent = ""; // unknown id (older save)
            cIds.Clear();
            var v = NewView();
            var S = career?.S;
            var me = career?.Me;
            switch (cs)
            {
                case CScreen.Start:
                    v.title = "CAREER"; v.subtitle = "SAVED CAREER FOUND";
                    Item(v, "continue", "CONTINUE", me != null ? me.LastName.ToUpperInvariant() + " " + me.Record : "", "Pick up where you left off");
                    Item(v, "new", "NEW CAREER", "", career != null && !career.Retired ? "Replaces the saved career. RETIRE first, and its fighter stays in your roster" : "Create a new fighter. Your saved career will be replaced when you start.");
                    if (CareerHall.Read().careers.Count > 0) Item(v, "hall", "HALL OF FAME", "", "The careers you have finished"); // Build 013
                    Item(v, "back", "BACK", "", "Back to the main menu");
                    if (career != null) FighterCard(v, me, true);
                    break;

                case CScreen.Create:
                {
                    v.header = false; v.stage = StageOn;
                    v.title = "CREATE A FIGHTER"; v.subtitle = "STEP 1 OF 2  ·  WHO ARE YOU?";
                    bool women = CareerData.IsWomen(spec.model);
                    string press = input.Device == PromptDevice.Touch ? "Tap" : "Confirm";
                    // the looks come first: on an iPhone the list has room for ten rows, and the shorts were below them
                    Item(v, "body", "BODY", CareerData.BodyNames[bodyIdx], "Five body types. WOMEN'S DIVISION uses the women's weight classes", true, true);
                    LookItems(v);
                    Item(v, "first", "FIRST NAME", Field(0, spec.first), press + " to type a first name");
                    Item(v, "last", "LAST NAME", Field(1, spec.last), press + " to type a last name");
                    Item(v, "nick", "NICKNAME", Field(2, spec.nickname), "Optional. " + press + " to type one");
                    Item(v, "random", "RANDOM NAME", "", "Roll a random name and nickname");
                    Item(v, "home", "HOMETOWN", spec.hometown.ToUpperInvariant(), "Where the announcer says you fight out of", true, true);
                    Item(v, "class", "DIVISION", spec.weightClass.ToUpperInvariant() + " · " + CareerData.LimitLbs(spec.weightClass, women) + " LB", "Your weight class for the whole career", true, true);
                    Item(v, "style", "STYLE", CareerData.StyleNames[styleIdx], "Sets your starting skills and how you fight", true, true);
                    Item(v, "stance", "STANCE", spec.stance.ToUpperInvariant(), "Orthodox leads with the left, southpaw with the right", true, true);
                    Item(v, "next", "NEXT: SKILLS", "", "Spend 15 points on your skills");
                    Item(v, "back", "BACK", "", "Back to the main menu");
                    var st = Data.Style(spec.style);
                    v.portrait = v.stage ? "" : spec.model; // the stage shows the fighter
                    v.heading = (spec.first + " " + spec.last).Trim().ToUpperInvariant();
                    v.headingSub = (string.IsNullOrEmpty(spec.nickname) ? "" : "“" + spec.nickname + "”  ·  ") + CareerData.StyleNames[styleIdx] + "  ·  " + spec.stance.ToUpperInvariant();
                    v.body = $"<b>{CareerData.DivisionName(spec.weightClass, women)}</b> · {CareerData.LimitLbs(spec.weightClass, women)} lb limit\nFrom {spec.hometown}\n\n{st.desc}\n\n" +
                             "<size=16><color=#9fb0c8>Your career starts with a casting fight for the MOTOR CITY FIGHT HOUSE: eight fighters, one house, one contract.</color></size>";
                    v.attrs = CareerData.Template(spec.style);
                    v.attrsTitle = "STARTING SKILLS · " + CareerData.StyleNames[styleIdx] + " · OVERALL " + CareerData.Overall(v.attrs);
                    v.editing = editField >= 0;
                    break;
                }

                case CScreen.Attributes:
                {
                    v.header = false; v.stage = StageOn;
                    int left = CareerData.CreatePoints - spec.Spent;
                    v.title = "BUILD YOUR FIGHTER"; v.subtitle = "STEP 2 OF 2  ·  " + left + " POINT" + (left == 1 ? "" : "S") + " LEFT  ·  MAX +10 PER SKILL";
                    var t = CareerData.Template(spec.style);
                    var total = new int[CareerData.AttrCount];
                    for (int i = 0; i < CareerData.AttrCount; i++)
                    {
                        total[i] = t[i] + spec.alloc[i];
                        Item(v, "attr-" + i, CareerData.AttrNames[i], total[i] + (spec.alloc[i] > 0 ? "  +" + spec.alloc[i] : ""), CareerData.AttrHelp[i], true, true);
                    }
                    Item(v, "start", "START CAREER", left > 0 ? left + " UNSPENT" : "", "Create the fighter and start the career (unspent points are kept as skill points)");
                    Item(v, "back", "BACK", "", "Back to step 1");
                    v.portrait = v.stage ? "" : spec.model; // the stage shows the fighter
                    v.heading = (spec.first + " " + spec.last).Trim().ToUpperInvariant();
                    v.headingSub = CareerData.StyleNames[styleIdx] + "  ·  " + spec.weightClass.ToUpperInvariant() + "  ·  OVERALL " + CareerData.Overall(total);
                    int f = Mathf.Clamp(cFocus[(int)cs], 0, CareerData.AttrCount - 1);
                    v.body = "<b>" + CareerData.AttrNames[f] + "</b>: " + CareerData.AttrHelp[f] + "\n\nPoints come from your style template plus what you add here. " +
                             "Training raises skills every week; fights earn skill points.\n\n<size=16><color=#9fb0c8>" + (input.Device == PromptDevice.Touch ? "Tap - or + to spend points." : "Use - / + or LEFT / RIGHT.") + "</color></size>";
                    v.attrs = total; v.attrsGhost = t;
                    v.attrsTitle = "SKILLS · GOLD = YOUR POINTS";
                    break;
                }

                case CScreen.Look:
                    v.header = false; v.stage = StageOn;
                    v.title = "CHANGE LOOK"; v.subtitle = career.PhaseLabel;
                    LookItems(v);
                    Item(v, "save", "SAVE THIS LOOK", "", "Saves the look and takes new pictures for the career screens and the tale of the tape");
                    Item(v, "back", "BACK", "", "Keep the old look");
                    v.portrait = v.stage ? "" : spec.model; // the stage shows the fighter
                    v.heading = me.FullName.ToUpperInvariant();
                    v.headingSub = (string.IsNullOrEmpty(me.nickname) ? "" : "“" + me.nickname + "”  ·  ") + me.Record + "  ·  OVERALL " + me.Overall;
                    v.body = "A fresh cut and new shorts between fights. Your skills, record and rankings stay as they are.";
                    v.attrs = me.a;
                    v.attrsTitle = "SKILLS";
                    break;

                case CScreen.Hub:
                    BuildHub(v);
                    break;

                case CScreen.Train:
                {
                    v.title = "TRAINING"; v.subtitle = S.energy + " SESSION" + (S.energy == 1 ? "" : "S") + " LEFT THIS WEEK" + (S.xpBoost > 0 ? "  ·  ELITE CAMP +25%" : "");
                    var sessions = CareerData.Sessions;
                    // Build 013: the flashy moves first (the page has more rows than a phone shows at once), the elite camp after the sessions
                    Item(v, "moves", "MOVES", career.FightWeek ? "FIGHT WEEK" : MovesKnown() + " KNOWN", "Learn the flying knee, the superman punch, spinning back fist, up-kicks and new submissions", !career.FightWeek);
                    for (int i = 0; i < sessions.Length; i++)
                    {
                        var d = sessions[i];
                        bool ok = career.CanTrain(d.id, out string why);
                        string val = d.fatigue < 0 ? "REST" : d.drill != TrainingDrill.None ? "DRILL" : "+" + d.fatigue.ToString("0") + " FTG";
                        Item(v, "session-" + i, d.name, ok ? val : "LOCKED", ok ? d.desc : why, ok);
                    }
                    if (S.hasFight && S.xpBoost <= 0 && !career.FightWeek)
                        Item(v, "elite", "ELITE CAMP", CareerData.Money(career.EliteCampCost), "Hire specialist coaches: +25% training XP until fight night", S.money >= career.EliteCampCost);
                    Item(v, "back", "BACK", "", "Back to the week");
                    int f = Mathf.Clamp(cFocus[(int)cs], 0, cIds.Count - 1);
                    string fid = cIds.Count > 0 ? cIds[f] : "";
                    if (fid.StartsWith("session-") && int.TryParse(fid.Substring(8), out int fs) && fs < sessions.Length) SessionDetail(v, sessions[fs]);
                    else if (fid == "moves")
                    {
                        v.heading = "MOVES"; v.headingSub = career.MovesLine(me, 3);
                        v.body = "The flying knee, the superman punch, the spinning back fist, the knee into a shot, up-kicks and five submissions are learned in camp. " +
                                 "A lesson uses one of the week's sessions; every move has three levels.";
                    }
                    else if (fid == "elite")
                    {
                        v.heading = "ELITE CAMP"; v.headingSub = CareerData.Money(career.EliteCampCost);
                        v.body = "Specialist coaches for the rest of this camp: +25% XP from every session until fight night." + (S.money < career.EliteCampCost ? "\n\n<color=#ff8070>Not enough money.</color>" : "");
                    }
                    else { v.heading = "TRAINING"; v.body = "Pick a session. Each one uses one of this week's sessions."; }
                    SkillBars(v, trainGhost);
                    v.portrait = MePortrait;
                    break;
                }

                case CScreen.TrainMode:
                {
                    var d = CareerData.Session(pendingDrill);
                    v.title = d.name; v.subtitle = "HOW DO YOU WANT TO TRAIN?";
                    Item(v, "play", "PLAY THE DRILL", (int)DrillSeconds + " SEC", "Play it yourself. Good work earns up to 35% more XP; a bad session earns less.");
                    Item(v, "quick", "QUICK SESSION", "AUTO", "Simulated session at the normal rate");
                    Item(v, "back", "BACK", "", "Pick another session");
                    SessionDetail(v, d);
                    v.body += "\n\n<b>THE DRILL</b>\n" + DrillHelp(d.drill);
                    SkillBars(v, trainGhost);
                    v.portrait = MePortrait;
                    break;
                }

                case CScreen.Offers:
                {
                    v.title = "FIGHT OFFERS"; v.subtitle = S.offers.Count + " OFFER" + (S.offers.Count == 1 ? "" : "S") + " ON THE TABLE";
                    for (int i = 0; i < S.offers.Count; i++)
                    {
                        var o = S.offers[i]; var opp = career.Find(o.opp);
                        Item(v, "offer-" + i, (o.title ? "TITLE: " : "vs ") + career.RankLabel(o.opp) + " " + (opp != null ? opp.LastName.ToUpperInvariant() : "?"),
                            "$" + (o.purse / 1000) + "K", o.billing);
                    }
                    Item(v, "back", "BACK", "", "Back to the week");
                    int f = Mathf.Clamp(cFocus[(int)cs], 0, S.offers.Count);
                    if (f < S.offers.Count) OfferCard(v, S.offers[f], false);
                    else { v.heading = "FIGHT OFFERS"; v.body = "Pick an opponent. Beating a higher-ranked fighter moves you up the rankings."; }
                    break;
                }

                case CScreen.NextFight:
                    v.title = "NEXT FIGHT"; v.subtitle = S.campLeft > 0 ? "FIGHT IN " + S.campLeft + " WEEK" + (S.campLeft == 1 ? "" : "S") : "FIGHT WEEK";
                    Item(v, "back", "BACK", "", "Back to the week");
                    OfferCard(v, S.fight, true);
                    break;

                case CScreen.FightNight:
                    v.title = "FIGHT NIGHT"; v.subtitle = S.fight.billing;
                    Item(v, "play", "PLAY THE FIGHT", S.fight.rounds + " RND", "Weigh in and walk out. You fight it.");
                    Item(v, "sim", "SIMULATE", "QUICK", "Skip to the result (decided by skills, form and luck)");
                    Item(v, "back", "BACK", "", "Back to the week (recovery, media and weight cut are still allowed)");
                    OfferCard(v, S.fight, true);
                    break;

                case CScreen.Rankings:
                    v.title = S.phase == CareerPhase.Pro || S.phase == CareerPhase.Retired ? "RANKINGS" : S.phase == CareerPhase.Regional ? "REGIONAL CIRCUIT" : "FIGHT HOUSE";
                    v.subtitle = career.Division;
                    Item(v, "records", "RECORD BOOK", (S.history?.Count ?? 0) > 0 ? me.Record : "", "Every fight of your career, your bests and the division record"); // Build 013
                    Item(v, "back", "BACK", "", "Back to the week");
                    v.heading = v.title; v.headingSub = career.PhaseLabel;
                    v.body = RankingsText();
                    break;

                case CScreen.Skills:
                {
                    v.title = "SKILL POINTS"; v.subtitle = S.points + " POINT" + (S.points == 1 ? "" : "S") + " TO SPEND  ·  80+ COSTS 2";
                    for (int i = 0; i < CareerData.AttrCount; i++)
                    {
                        var a = (CareerAttr)i; int c = career.PointCost(a);
                        bool ok = S.points >= c && me.a[i] < CareerData.MaxAttr;
                        Item(v, "spend-" + i, CareerData.AttrNames[i], me.a[i] + "  (" + c + " PT)", CareerData.AttrHelp[i], ok);
                    }
                    Item(v, "back", "BACK", "", "Back to the week");
                    int f = Mathf.Clamp(cFocus[(int)cs], 0, CareerData.AttrCount);
                    v.heading = f < CareerData.AttrCount ? CareerData.AttrNames[f] : "SKILL POINTS";
                    v.headingSub = f < CareerData.AttrCount ? CareerData.AttrHelp[f] : "";
                    v.body = "Fights earn skill points: 4 for a win, +2 for a finish, +2 for a title, 2 for a loss, 3 for a draw.\n\nEach point raises a skill by 1. Skills of 80 and above cost 2 points.";
                    SkillBars(v, skillsGhost);
                    v.portrait = MePortrait;
                    break;
                }

                case CScreen.News:
                {
                    v.title = "NEWS FEED"; v.subtitle = career.Date;
                    Item(v, "back", "BACK", "", "Back to the week");
                    v.heading = "AROUND THE SPORT";
                    var sb = new StringBuilder();
                    for (int i = 0; i < S.news.Count && i < 16; i++) sb.Append(i == 0 ? "<color=#ffd27a>" : "").Append(S.news[i]).Append(i == 0 ? "</color>" : "").Append('\n');
                    v.body = sb.Length > 0 ? sb.ToString() : "No news yet.";
                    break;
                }

                case CScreen.Event:
                {
                    var e = career.PendingEvent;
                    v.accent = new Color(1f, .7f, .2f);
                    v.title = "STORY"; v.subtitle = career.Date;
                    if (e == null) { Item(v, "back", "CONTINUE"); break; }
                    var sb = new StringBuilder(career.Fill(e.text)).Append("\n\n");
                    for (int i = 0; i < e.choices.Length; i++)
                    {
                        var c = e.choices[i];
                        string fx = CareerEvents.Effects(c);
                        Item(v, "choice-" + i, c.label, "", fx);
                        sb.Append("<b>").Append(c.label).Append("</b>").Append(string.IsNullOrEmpty(fx) ? "" : "\n<size=16><color=#9fb0c8>" + fx + "</color></size>").Append("\n\n");
                    }
                    v.heading = e.title; v.body = sb.ToString();
                    v.portrait = MePortrait;
                    break;
                }

                case CScreen.Message:
                    v.title = msgTitle; v.subtitle = msgSub;
                    Item(v, "continue", "CONTINUE", "", "");
                    v.heading = msgTitle; v.headingSub = msgSub; v.body = msgBody; v.portrait = msgPortrait;
                    if (career != null && cs == CScreen.Message && msgNext == CScreen.Train) SkillBars(v, trainGhost);
                    break;

                case CScreen.Retire:
                    v.title = "RETIRE?"; v.subtitle = "THIS ENDS YOUR CAREER";
                    Item(v, "yes", "YES, RETIRE", "", "Hang up the gloves for good. " + me.LastName.ToUpperInvariant() + " joins your roster in FIGHTER SELECT");
                    Item(v, "no", "NO", "", "Back to the week");
                    FighterCard(v, me, true);
                    v.body = "Record " + me.Record + " · " + me.finishes + " finishes · legacy " + career.LegacyScore() + "\n\n" + v.body;
                    break;

                case CScreen.Retired:
                    v.title = "CAREER OVER"; v.subtitle = "LEGACY " + S.legacy;
                    bool there = MineInRoster; // Build 009: a finished career puts its fighter into fighter select
                    if (there) Item(v, "fight", "FIGHT WITH " + me.LastName.ToUpperInvariant(), "", "Fighter select, with your fighter in the red corner");
                    Item(v, "roster", "IN YOUR ROSTER", there ? "YES" : "NO", there ? "Take your fighter out of FIGHTER SELECT" : "Bring your fighter back to FIGHTER SELECT");
                    Item(v, "records", "RECORD BOOK", "", "Every fight of the career and its records"); // Build 013
                    Item(v, "hall", "HALL OF FAME", S.inducted ? (CareerEngine.FirstBallot(S) ? "FIRST BALLOT" : "INDUCTED") : "", "The careers you have finished");
                    Item(v, "new", "NEW CAREER", "", "Create a new fighter");
                    Item(v, "exit", "MAIN MENU", "", "Back to the main menu");
                    v.heading = me.FullName.ToUpperInvariant(); v.headingSub = "RETIRED AT " + me.age + "  ·  " + me.Record;
                    v.portrait = there ? Data.fighters[PlaceOf(CareerLegends.IdOf(S))].portrait : MePortrait; // taken today
                    v.body = $"<b>{me.wins}</b> wins · <b>{me.losses}</b> losses · <b>{me.draws}</b> draws · <b>{me.finishes}</b> finishes\n" +
                             $"Title wins {S.titleWins} · defenses {S.defenses}\nPeak fame {CareerData.Followers(S.followers)} followers ({career.Stardom})\nCareer earnings banked {CareerData.Money(S.money)}\n\n" +
                             $"<size=26><color=#ffd27a>LEGACY SCORE {S.legacy}</color></size>" +
                             (S.inducted ? $"\n<color=#ffd27a>{(CareerEngine.FirstBallot(S) ? "FIRST-BALLOT " : "")}HALL OF FAMER</color>" : "") + // Build 013
                             (there ? $"\n\n<color=#ffd27a>{me.LastName.ToUpperInvariant()} IS IN YOUR ROSTER</color>\nReady for FIGHT NIGHT, TITLE FIGHT and TRAINING CAMP." : "");
                    SkillBars(v, null);
                    break;

                default: BuildCareerPage(v); break; // Build 013: the new pages
            }
            int n = v.items.Count;
            cFocus[(int)cs] = n == 0 ? 0 : Mathf.Clamp(cFocus[(int)cs], 0, n - 1);
            v.focus = cFocus[(int)cs];
            if (n > 0 && string.IsNullOrEmpty(v.footer))
            {
                string controls = ControlsLine();
                string hint = v.items[v.focus].hint;
                v.footer = string.IsNullOrEmpty(controls) ? hint : hint + "\n<size=12><color=#8090a8>" + controls + "</color></size>";
            }
            cv = v;
            hud.SetCareer(v, resetScroll);
        }

        string Field(int field, string value) => editField == field ? editText : string.IsNullOrEmpty(value) ? "—" : value.ToUpperInvariant();

        void BuildHub(OctagonHud.CareerView v)
        {
            var S = career.S; var me = career.Me;
            if (career.Retired)
            {
                v.title = "RETIRED"; v.subtitle = "LEGACY " + S.legacy;
                Item(v, "summary", "CAREER SUMMARY", "", "Your final record and legacy");
                Item(v, "records", "RECORD BOOK", "", "Every fight of the career and its records"); // Build 013
                Item(v, "news", "NEWS FEED", "", "What happened around the sport");
                Item(v, "new", "NEW CAREER", "", "Create a new fighter");
                Item(v, "exit", "MAIN MENU", "", "Back to the main menu");
                FighterCard(v, me, true);
                return;
            }
            v.title = career.FightWeek ? "FIGHT WEEK" : "THIS WEEK"; v.subtitle = career.Date + "  ·  " + career.PhaseLabel;
            var opp = career.Opponent;
            Item(v, "train", "TRAIN", career.FightWeek ? "FIGHT WEEK" : S.energy + "/3 LEFT", "Pads, wrestling, jiu-jitsu, sparring, recovery, media, weight cut, and new moves", S.energy > 0);
            if (career.FightWeek && opp != null)
                Item(v, "fightnight", "FIGHT NIGHT", "vs " + opp.LastName.ToUpperInvariant(),
                    career.PressDue ? "The press conference, the weigh-in, then the fight" : career.BigFight && !S.fight.weighed ? "The weigh-in, then the fight" : "Weigh in and fight");
            else if (S.hasFight && opp != null) Item(v, "nextfight", "NEXT FIGHT", "IN " + S.campLeft + " WK", "Scout " + opp.FullName);
            else if (S.phase == CareerPhase.Pro)
            {
                bool resting = S.offers.Count == 0 && S.restWeeks > 0;
                Item(v, "offers", "FIGHT OFFERS", resting ? "IN " + S.restWeeks + " WK" : S.offers.Count.ToString(),
                    resting ? "Time off after your last fight. Keep training: offers arrive in " + S.restWeeks + " week" + (S.restWeeks > 1 ? "s" : "") : "Choose your next opponent", S.offers.Count > 0);
            }
            if (S.hasFight && !career.FightWeek)
                Item(v, "autocamp", "SIM CAMP", "TO FIGHT WEEK", "Quick-train every week until fight week (stops for story events and injuries)");
            else if (S.phase == CareerPhase.Pro && !S.hasFight && S.offers.Count == 0 && S.restWeeks > 0)
                Item(v, "autocamp", "SIM TIME OFF", S.restWeeks + " WK", "Quick-train through your time off until the offers arrive");
            Item(v, "skills", "SKILL POINTS", S.points.ToString(), "Spend the points you earned in fights", S.points > 0);
            Item(v, "rankings", S.phase == CareerPhase.Pro ? "RANKINGS" : S.phase == CareerPhase.Regional ? "REGIONAL CIRCUIT" : "FIGHT HOUSE", "",
                S.phase == CareerPhase.Pro ? "The champion, the top 15 and the prospects" : "Where you stand");
            Item(v, "news", "NEWS FEED", "", "Results, rankings moves and your story");
            // Build 013: the face that is healing (ELITE CAMP moved to TRAIN, so the week still fits on a phone)
            int heal = career.HealWeeks;
            Item(v, "face", "FACE", heal > 0 ? heal + " WK TO HEAL" : "HEALED", "Your cuts, swelling and scars, and how long they need");
            Item(v, "look", "CHANGE LOOK", FighterLook.Name(FighterLook.HairStyles, me.hair), "New hair, hair color and shorts");
            Item(v, "endweek", "END WEEK", career.FightWeek ? "FIGHT FIRST" : "", career.FightWeek ? "It's fight week: go to FIGHT NIGHT" : "Rest and move on. Unused sessions are lost.", !career.FightWeek);
            Item(v, "exit", "SAVE & EXIT", "", "Your career saves after every action");
            if (S.phase == CareerPhase.Pro) Item(v, "retire", "RETIRE", "", "End the career and see your legacy");
            FighterCard(v, me, true);
        }

        void FighterCard(OctagonHud.CareerView v, CareerFighter me, bool mine)
        {
            var S = career.S;
            v.portrait = mine ? MePortrait : me.model;
            v.heading = me.FullName.ToUpperInvariant();
            v.headingSub = (string.IsNullOrEmpty(me.nickname) ? "" : "“" + me.nickname + "”  ·  ") + CareerData.StyleNames[Mathf.Max(0, System.Array.IndexOf(CareerData.Styles, me.style))] + "  ·  " + me.stance.ToUpperInvariant() + "  ·  " + me.hometown.ToUpperInvariant();
            var sb = new StringBuilder();
            sb.Append("<b>").Append(career.PhaseLabel).Append("</b>\n");
            var opp = career.Opponent;
            if (S.hasFight && opp != null)
            {
                sb.Append(career.FightWeek ? "<color=#ffd27a>FIGHT WEEK</color>" : "Next fight in " + S.campLeft + " week" + (S.campLeft == 1 ? "" : "s"))
                  .Append(": vs ").Append(opp.FullName).Append(" (").Append(career.RankLabel(opp.id)).Append(", ").Append(opp.Record).Append(")\n");
                sb.Append("Weight: ").Append(S.weightGap <= .8f ? "<color=#7fe0a0>on track</color>" : "<color=#ffb070>" + Lb(S.weightGap) + " to cut</color>").Append(" for the ").Append(career.LimitLbs).Append(" lb limit\n");
            }
            else if (S.phase == CareerPhase.Pro) sb.Append(S.offers.Count > 0 ? "Fight offers are waiting\n" : "No fight booked\n");
            sb.Append("Fatigue ").Append(Mathf.RoundToInt(S.fatigue)).Append("%");
            if (S.injuryWeeks > 0) sb.Append("  ·  <color=#ff8070>INJURED: ").Append(S.injury).Append(" (").Append(S.injuryWeeks).Append(" wk)</color>");
            sb.Append('\n');
            string wounds = career.WoundSummary(); // Build 013
            if (wounds.Length > 0) sb.Append("Face: ").Append(career.HealWeeks > 0 ? "<color=#ffb070>" + wounds + "</color>" : wounds).Append('\n');
            if (!string.IsNullOrEmpty(S.coach)) sb.Append("Coach: ").Append(S.coach == "grappling" ? "Team Varga (grappling)" : "Team Holt (striking)").Append('\n');
            if (!string.IsNullOrEmpty(S.rival)) { var r = career.Find(S.rival); if (r != null) sb.Append("Rival: <color=#ff8070>").Append(r.FullName).Append("</color>  ·  ").Append(career.RivalLine).Append('\n'); }
            if (S.titleWins > 0) sb.Append("Title wins ").Append(S.titleWins).Append(" · defenses ").Append(S.defenses).Append(S.champion ? " · reign " + CareerEngine.Weeks(career.ReignWeeks) : "").Append('\n');
            string moves = career.MovesLine(me, 3);
            if (moves.Length > 0) sb.Append("Moves: ").Append(moves).Append('\n');
            sb.Append("\n<size=15><color=#9fb0c8>");
            for (int i = 0; i < S.news.Count && i < 3; i++) sb.Append(S.news[i]).Append('\n');
            sb.Append("</color></size>");
            v.body = sb.ToString();
            if (mine) SkillBars(v, null);
        }

        void SkillBars(OctagonHud.CareerView v, int[] ghost)
        {
            var me = career.Me; var S = career.S;
            v.attrs = (int[])me.a.Clone();
            v.attrsGhost = ghost;
            v.attrsProgress = new float[CareerData.AttrCount];
            for (int i = 0; i < CareerData.AttrCount; i++) v.attrsProgress[i] = me.a[i] >= CareerData.MaxAttr ? 1 : S.xp[i] / career.CostFor(me.a[i]);
            v.attrsTitle = "SKILLS · OVERALL " + me.Overall + (S.points > 0 ? "  ·  " + S.points + " SKILL POINTS TO SPEND" : "") + "  ·  BLUE LINE = XP TO NEXT POINT";
        }

        void SessionDetail(OctagonHud.CareerView v, CareerData.SessionDef d)
        {
            var S = career.S;
            v.heading = d.name;
            v.headingSub = d.drill != TrainingDrill.None ? "PLAYABLE DRILL OR QUICK SESSION" : "QUICK SESSION";
            var sb = new StringBuilder(d.desc).Append("\n\n");
            if (d.attrs.Length > 0)
            {
                sb.Append("<b>XP</b>  ");
                for (int i = 0; i < d.attrs.Length; i++) sb.Append(i > 0 ? " · " : "").Append(CareerData.AttrNames[(int)d.attrs[i]].ToLowerInvariant()).Append(" +").Append(d.xp[i].ToString("0"));
                sb.Append('\n');
            }
            if (d.fatigue > 0) sb.Append("Fatigue +").Append(d.fatigue.ToString("0"));
            if (d.injury > 0) sb.Append("  ·  injury risk ").Append(Mathf.RoundToInt(d.injury * (1f + S.fatigue / 60f) * 100f)).Append("%");
            sb.Append('\n');
            if (S.fatigue > 40) sb.Append("<color=#ffb070>You're tired (").Append(Mathf.RoundToInt(S.fatigue)).Append("%): less XP and more injuries. Think about RECOVERY.</color>\n");
            if (!string.IsNullOrEmpty(S.coach)) sb.Append("<size=15><color=#9fb0c8>Coach bonus +15% on ").Append(S.coach == "grappling" ? "grappling skills" : "striking skills").Append("</color></size>\n");
            if (!career.CanTrain(d.id, out string why)) sb.Append("\n<color=#ff8070>").Append(why).Append("</color>");
            v.body = sb.ToString();
        }

        static string DrillHelp(TrainingDrill d)
        {
            switch (d)
            {
                case TrainingDrill.Pads: return "Your coach holds pads for 45 seconds. Land as much as you can and chain combinations.";
                case TrainingDrill.Defense: return "Your partner throws at you for 45 seconds. Block, slip and check kicks. Every clean hit you take costs you.";
                case TrainingDrill.Grappling: return "Forty-five seconds of rolling, no strikes. Your partner shoots: on the mat SUB is the triangle and the kimura off your back, the armbar from the mount and the choke from the back. Taps count big.";
                default: return "Forty-five seconds of live sparring. Land more than you take; takedowns and knockdowns count big.";
            }
        }

        void OfferCard(OctagonHud.CareerView v, CareerOffer o, bool booked)
        {
            var opp = career.Find(o.opp); var me = career.Me; var S = career.S;
            if (opp == null) { v.heading = "OPPONENT"; v.body = ""; return; }
            v.portrait = opp.model;
            v.heading = opp.FullName.ToUpperInvariant();
            v.headingSub = (string.IsNullOrEmpty(opp.nickname) ? "" : "“" + opp.nickname + "”  ·  ") + career.RankLabel(opp.id) + "  ·  " + opp.Record + "  ·  " +
                           CareerData.StyleNames[Mathf.Max(0, System.Array.IndexOf(CareerData.Styles, opp.style))] + "  ·  " + opp.stance.ToUpperInvariant();
            var sb = new StringBuilder();
            sb.Append("<b>").Append(o.billing).Append("</b>\n");
            if (o.purse > 0) sb.Append("Purse ").Append(CareerData.Money(o.purse)).Append(o.winBonus > 0 ? " + " + CareerData.Money(o.winBonus) + " to win" : "").Append('\n');
            else sb.Append("No purse: this fight is for the contract\n");
            sb.Append(o.rounds).Append(" rounds  ·  ").Append(booked ? (S.campLeft > 0 ? S.campLeft + " week" + (S.campLeft == 1 ? "" : "s") + " to go" : "fight week") : o.campWeeks + " week camp").Append('\n');
            sb.Append("Overall <b>").Append(opp.Overall).Append("</b> vs your <b>").Append(me.Overall).Append("</b>  ·  from ").Append(opp.hometown).Append('\n');
            if (booked) sb.Append("Weight: ").Append(S.weightGap <= .8f ? "<color=#7fe0a0>on track</color>" : "<color=#ffb070>" + Lb(S.weightGap) + " over. Cut weight or miss weight (20% of your purse)</color>").Append('\n');
            if (o.title) sb.Append("<color=#ffd27a>THE BELT IS ON THE LINE</color>\n");
            if (o.rival) sb.Append("<color=#ff8070>").Append(o.rematch ? "THE REMATCH" : "GRUDGE MATCH").Append(": your rival  ·  ").Append(career.RivalLine).Append("</color>\n");
            // Build 013: what they can do, how the face will be by then, how the press conference left them
            string theirs = career.MovesLine(opp, 3);
            sb.Append("Their moves: ").Append(theirs.Length > 0 ? theirs : "the basics").Append('\n');
            string doc = career.DoctorFor(booked ? S.campLeft : o.campWeeks);
            if (doc.Length > 0) sb.Append("<color=#ffb070>Doctor: ").Append(doc).Append("</color>\n");
            if (booked && o.approach > 0) sb.Append("After the press conference they are <b>").Append(CareerEngine.ApproachName(o.approach)).Append("</b>\n");
            if (booked && o.weighed) sb.Append(S.missedWeight ? "<color=#ff8070>" + career.WeighLine() + "</color>" : career.WeighLine()).Append('\n');
            int edge = me.Overall - opp.Overall;
            sb.Append("\n<size=16><color=#9fb0c8>").Append(edge >= 6 ? "You're the clear favourite." : edge >= 2 ? "You're a slight favourite." : edge > -2 ? "A coin flip on paper." : edge > -6 ? "You're the underdog." : "A big step up: you're a heavy underdog.").Append("</color></size>");
            v.body = sb.ToString();
            v.attrs = (int[])opp.a.Clone();
            v.attrsTitle = "THEIR SKILLS · OVERALL " + opp.Overall + "  (YOU " + me.Overall + ")";
        }

        string RankingsText()
        {
            var S = career.S;
            var sb = new StringBuilder();
            if (S.phase == CareerPhase.HouseEntry || S.phase == CareerPhase.House)
            {
                sb.Append(S.phase == CareerPhase.HouseEntry ? "Win your casting fight to move into the house. Lose and you start over on the regional circuit.\n\n"
                                                            : "<b>" + CareerEngine.HouseRoundName(S.houseRound) + "</b>  ·  " + S.house.Count + " fighters left\n\n");
                foreach (var id in S.house)
                {
                    var f = career.Find(id); if (f == null) continue;
                    bool me = id == CareerEngine.MeId;
                    sb.Append(me ? "<color=#ffd27a>" : "").Append("•  ").Append(f.FullName).Append("  ·  ").Append(f.Record).Append("  ·  OVR ").Append(f.Overall).Append(me ? "  (YOU)</color>" : "").Append('\n');
                }
                sb.Append("\nWin the final to earn a ").Append(CareerEngine.Promotion).Append(" contract.");
                return sb.ToString();
            }
            if (S.phase == CareerPhase.Regional)
            {
                sb.Append("Win <b>2</b> fights on the ").Append(CareerEngine.Regional).Append(" and ").Append(CareerEngine.Promotion).Append(" will sign you.\n\n");
                sb.Append("Wins so far: <b>").Append(S.regionalWins).Append("/2</b>\n\n");
                sb.Append("<size=15><color=#9fb0c8>").Append(career.Division).Append(" CHAMPION: ").Append(career.Find(S.ranking[0])?.FullName ?? "?").Append("</color></size>");
                return sb.ToString();
            }
            for (int i = 0; i < S.ranking.Count && i < 16; i++)
            {
                var f = career.Find(S.ranking[i]); if (f == null) continue;
                bool me = f.id == CareerEngine.MeId, rival = f.id == S.rival;
                sb.Append(me ? "<color=#ffd27a>" : rival ? "<color=#ff8070>" : "").Append(i == 0 ? "<b>C</b>   " : (i < 10 ? " " : "") + i + "   ")
                  .Append(f.FullName).Append("  ·  ").Append(f.Record).Append(me ? "  (YOU)" : rival ? "  (RIVAL)" : "").Append(me || rival ? "</color>" : "").Append('\n');
            }
            int myRank = career.RankOf(CareerEngine.MeId);
            if (myRank > 15) sb.Append("<color=#ffd27a>NR   ").Append(career.Me.FullName).Append("  ·  ").Append(career.Me.Record).Append("  (YOU)</color>\n");
            return sb.ToString();
        }

        // ------------------------------------------------------------ input
        void CareerInput()
        {
            if (CareerTyping) { UpdateEdit(); return; }
            var nav = input.NavPressed;
            if (cv == null || cv.items.Count == 0) { if (input.ConfirmPressed || input.BackPressed) CareerBack(); return; }
            int n = cv.items.Count;
            if (nav.y != 0) { cFocus[(int)cs] = (cFocus[(int)cs] - (int)Mathf.Sign(nav.y) + n) % n; RefreshCareer(); }
            if (nav.x != 0 && cv.items[cFocus[(int)cs]].adjust) CareerAdjust(cFocus[(int)cs], (int)Mathf.Sign(nav.x));
            if (input.ConfirmPressed) CareerActivate(cFocus[(int)cs]);
            else if (input.BackPressed) CareerBack();
        }

        void OnCareerAction(string id)
        {
            if (CareerTyping) EndEdit(true);
            if (id.StartsWith("career-item-") && int.TryParse(id.Substring(12), out int k))
            {
                if (cv == null || k < 0 || k >= cv.items.Count) return;
                bool same = cFocus[(int)cs] == k;
                cFocus[(int)cs] = k;
                if (cv.items[k].adjust) { if (same) CareerAdjust(k, 1); else RefreshCareer(); }
                else CareerActivate(k);
            }
            else if (id.StartsWith("career-dec-") && int.TryParse(id.Substring(11), out k)) { cFocus[(int)cs] = k; CareerAdjust(k, -1); }
            else if (id.StartsWith("career-inc-") && int.TryParse(id.Substring(11), out k)) { cFocus[(int)cs] = k; CareerAdjust(k, 1); }
            else if (id == "career-scroll-up" || id == "career-scroll-down") hud.CareerScroll(id.EndsWith("up") ? -1 : 1);
            else if (id == "career-continue") ContinueAfterCareerFight();
            else if (id == "career-forfeit") ForfeitCareerBout();
        }

        void CareerAdjust(int index, int dir)
        {
            if (index < 0 || index >= cIds.Count) return;
            string id = cIds[index];
            switch (cs)
            {
                case CScreen.Create:
                    switch (id)
                    {
                        case "home": homeIdx = (homeIdx + dir + CareerData.Hometowns.Length) % CareerData.Hometowns.Length; break;
                        case "body":
                        {
                            bool wasWomen = CareerData.IsWomen(CareerData.Bodies[bodyIdx]);
                            bodyIdx = (bodyIdx + dir + CareerData.Bodies.Length) % CareerData.Bodies.Length;
                            bool women = CareerData.IsWomen(CareerData.Bodies[bodyIdx]);
                            if (women != wasWomen) { classIdx = women ? 1 : 3; RandomName(); }
                            break;
                        }
                        case "class":
                        {
                            int n = CareerData.Classes(CareerData.IsWomen(CareerData.Bodies[bodyIdx])).Length;
                            classIdx = (classIdx + dir + n) % n; break;
                        }
                        case "style": styleIdx = (styleIdx + dir + CareerData.Styles.Length) % CareerData.Styles.Length; break;
                        case "stance": spec.stance = spec.stance == "Orthodox" ? "Southpaw" : "Orthodox"; break;
                        default: if (!AdjustLook(id, dir)) return; break;
                    }
                    ApplySpecChoices();
                    if (id != "home" && id != "class" && id != "style") PreviewCreated();
                    break;
                case CScreen.Look:
                    if (!AdjustLook(id, dir)) return;
                    PreviewCreated();
                    break;
                case CScreen.Attributes:
                    if (id.StartsWith("attr-") && int.TryParse(id.Substring(5), out int a))
                    {
                        int left = CareerData.CreatePoints - spec.Spent;
                        if (dir > 0 && left > 0 && spec.alloc[a] < CareerData.CreateMaxPerAttr) spec.alloc[a]++;
                        else if (dir < 0 && spec.alloc[a] > 0) spec.alloc[a]--;
                    }
                    break;
            }
            RefreshCareer();
        }

        static int Wrap(int v, int dir, int n) => ((v + dir) % n + n) % n;

        // ---- hair and shorts: rows of the create screen and of CHANGE LOOK
        void LookItems(OctagonHud.CareerView v)
        {
            Item(v, "skin", "SKIN TONE", FighterLook.Name(FighterLook.SkinToneNames, spec.skin), "Skin tone, from light to deep", true, true); // Build 016
            Item(v, "hair", "HAIR", FighterLook.Name(FighterLook.HairStyles, spec.hair), "Hair style, from clippers to an afro", true, true);
            Item(v, "haircolor", "HAIR COLOR", FighterLook.Name(FighterLook.HairColorNames, spec.hairColor), "Hair color", spec.hair > 0, true);
            Item(v, "shorts", "SHORTS", FighterLook.Name(FighterLook.ShortsColorNames, spec.shorts), "Fight shorts color (your glove straps match)", true, true);
            Item(v, "shortsstyle", "SHORTS STYLE", FighterLook.Name(FighterLook.ShortsStyles, spec.shortsStyle), "Solid, side stripe, waistband and hem trim, or two-tone", true, true);
            Item(v, "trim", "TRIM COLOR", FighterLook.Name(FighterLook.ShortsColorNames, spec.trim), "Second color for the stripe, trim or two-tone", spec.shortsStyle > 0, true);
        }

        /// <summary>One step through a hair or shorts choice; false for any other row.</summary>
        bool AdjustLook(string id, int dir)
        {
            switch (id)
            {
                case "skin": spec.skin = Wrap(spec.skin, dir, FighterLook.SkinTones.Length); break;
                case "hair": spec.hair = Wrap(spec.hair, dir, FighterLook.HairStyles.Length); break;
                case "haircolor": spec.hairColor = Wrap(spec.hairColor, dir, FighterLook.HairColors.Length); break;
                case "shorts": spec.shorts = Wrap(spec.shorts, dir, FighterLook.ShortsColors.Length); if (spec.trim == spec.shorts) spec.trim = Wrap(spec.trim, dir, FighterLook.ShortsColors.Length); break;
                case "shortsstyle": spec.shortsStyle = Wrap(spec.shortsStyle, dir, FighterLook.ShortsStyles.Length); break;
                case "trim": spec.trim = Wrap(spec.trim, dir, FighterLook.ShortsColors.Length); if (spec.trim == spec.shorts) spec.trim = Wrap(spec.trim, dir, FighterLook.ShortsColors.Length); break;
                default: return false;
            }
            return true;
        }

        /// <summary>CHANGE LOOK: new hair or shorts in a running career. Careers from before Build 007 have a shaved head and plain shorts;
        /// this way nobody has to start over for a haircut.</summary>
        void BeginLook()
        {
            var me = career.Me;
            spec = new CareerCreateSpec
            {
                first = me.first, last = me.last, nickname = me.nickname, hometown = me.hometown, model = me.model, style = me.style, stance = me.stance,
                hair = me.hair, hairColor = me.hairColor, shorts = me.shorts, trim = me.trim, shortsStyle = me.shortsStyle, skin = me.skin,
            };
            PreviewCreated();
            cFocus[(int)CScreen.Look] = 0;
            EnterCareer(CScreen.Look);
        }

        void SaveLook()
        {
            career.SetLook(spec);
            career.Save();
            PhotographMe();
            hud.CareerToast("NEW LOOK SAVED");
            GoHub();
        }

        void CareerActivate(int index)
        {
            if (cv == null || index < 0 || index >= cIds.Count) return;
            cFocus[(int)cs] = index;
            var item = cv.items[index];
            if (!item.enabled) { hud.CareerToast(string.IsNullOrEmpty(item.hint) ? "Not available" : item.hint); RefreshCareer(); return; }
            string id = cIds[index];
            if (id == "back") { CareerBack(); return; }
            switch (cs)
            {
                case CScreen.Start:
                    if (id == "continue") GoHub();
                    else if (id == "new") BeginCreate();
                    else if (id == "hall") OpenHall(CScreen.Start);
                    break;
                case CScreen.Create:
                    switch (id)
                    {
                        case "first": BeginEdit(0); break;
                        case "last": BeginEdit(1); break;
                        case "nick": BeginEdit(2); break;
                        case "random": RandomName(); RefreshCareer(); break;
                        case "next": cFocus[(int)CScreen.Attributes] = 0; EnterCareer(CScreen.Attributes); break;
                        default: CareerAdjust(index, 1); break;
                    }
                    break;
                case CScreen.Attributes:
                    if (id == "start") CreateCareer();
                    else CareerAdjust(index, 1);
                    break;
                case CScreen.Look:
                    if (id == "save") SaveLook();
                    else CareerAdjust(index, 1);
                    break;
                case CScreen.Hub:
                    switch (id)
                    {
                        case "train": cFocus[(int)CScreen.Train] = 0; EnterCareer(CScreen.Train); break;
                        case "fightnight": GoFightNight(); break; // Build 013: a big fight's press conference and weigh-in first
                        case "face": BeginFace(); break;
                        case "records": OpenRecords(CScreen.Hub); break;
                        case "nextfight": EnterCareer(CScreen.NextFight); break;
                        case "offers": cFocus[(int)CScreen.Offers] = 0; EnterCareer(CScreen.Offers); break;
                        case "skills": cFocus[(int)CScreen.Skills] = 0; EnterCareer(CScreen.Skills); break;
                        case "rankings": EnterCareer(CScreen.Rankings); break;
                        case "news": EnterCareer(CScreen.News); break;
                        case "look": BeginLook(); break;
                        case "elite":
                            if (career.BuyEliteCamp()) { career.Save(); hud.CareerToast("ELITE CAMP HIRED · +25% TRAINING XP UNTIL FIGHT NIGHT"); }
                            RefreshCareer(); break;
                        case "endweek": EndCareerWeek(); break;
                        case "autocamp": AutoCareerCamp(); break;
                        case "exit": career.Save(); EnterFrontEnd("main"); break;
                        case "retire": cFocus[(int)CScreen.Retire] = 1; EnterCareer(CScreen.Retire); break;
                        case "summary": EnterCareer(CScreen.Retired); break;
                        case "new": BeginCreate(); break;
                    }
                    break;
                case CScreen.Train:
                    if (id == "moves") { OpenMoves(); break; } // Build 013
                    if (id == "elite")
                    {
                        if (career.BuyEliteCamp()) { career.Save(); hud.CareerToast("ELITE CAMP HIRED · +25% TRAINING XP UNTIL FIGHT NIGHT"); }
                        RefreshCareer(); break;
                    }
                    if (id.StartsWith("session-") && int.TryParse(id.Substring(8), out int si))
                    {
                        var d = CareerData.Sessions[si];
                        if (d.drill != TrainingDrill.None) { pendingDrill = d.id; cFocus[(int)CScreen.TrainMode] = 0; EnterCareer(CScreen.TrainMode); }
                        else QuickTrain(d.id);
                    }
                    break;
                case CScreen.TrainMode:
                    if (id == "play") StartCareerDrill(pendingDrill);
                    else if (id == "quick") { QuickTrain(pendingDrill); if (cs == CScreen.TrainMode) EnterCareer(CScreen.Train); }
                    break;
                case CScreen.Offers:
                    if (id.StartsWith("offer-") && int.TryParse(id.Substring(6), out int oi))
                    {
                        var opp = career.Find(career.S.offers[oi].opp);
                        career.Accept(oi); career.Save();
                        hud.CareerToast("FIGHT BOOKED · vs " + (opp != null ? opp.FullName.ToUpperInvariant() : "?") + " · IN " + career.S.campLeft + " WEEKS");
                        GoHub();
                    }
                    break;
                case CScreen.FightNight:
                    if (id == "play") StartCareerFight();
                    else if (id == "sim") SimulateCareerFight();
                    break;
                case CScreen.Rankings:
                    if (id == "records") OpenRecords(CScreen.Rankings); // Build 013
                    break;
                case CScreen.Skills:
                    if (id.StartsWith("spend-") && int.TryParse(id.Substring(6), out int ai))
                    {
                        int before = career.Me.a[ai];
                        if (career.Spend((CareerAttr)ai)) { career.Save(); hud.CareerToast(CareerData.AttrNames[ai] + "  " + before + " » " + career.Me.a[ai]); }
                        RefreshCareer();
                    }
                    break;
                case CScreen.Event:
                    if (id.StartsWith("choice-") && int.TryParse(id.Substring(7), out int ci))
                    {
                        string line = career.Choose(ci);
                        career.Save();
                        if (!string.IsNullOrEmpty(line)) hud.CareerToast(line.ToUpperInvariant());
                        if (career.Retired) CareerOver(); else GoHub();
                    }
                    break;
                case CScreen.Message:
                    if (career != null && career.PendingEvent != null) { cFocus[(int)CScreen.Event] = 0; EnterCareer(CScreen.Event); }
                    else if (career != null && career.Retired) CareerOver();
                    else EnterCareer(msgNext);
                    break;
                case CScreen.Retire:
                    if (id == "yes") { career.Retire(); career.Save(); CareerOver(); }
                    else GoHub();
                    break;
                case CScreen.Retired:
                    if (id == "new") BeginCreate();
                    else if (id == "fight") PickMine();
                    else if (id == "roster") ToggleRoster();
                    else if (id == "records") OpenRecords(CScreen.Retired);
                    else if (id == "hall") OpenHall(CScreen.Retired);
                    else EnterFrontEnd("main");
                    break;
                default: ActivateCareerPage(id); break; // Build 013: the new pages
            }
        }

        /// <summary>Build 009: the last page of a career; its fighter joins the roster.</summary>
        void CareerOver()
        {
            bool joined = JoinRoster();
            var hall = CareerHall.Add(career, out bool added); // Build 013: into the book of finished careers, once
            hallCache = null;
            cFocus[(int)CScreen.Retired] = 0;
            EnterCareer(CScreen.Retired);
            string toast = joined ? career.Me.LastName.ToUpperInvariant() + " JOINED YOUR ROSTER" : "";
            if (added && hall.inducted) toast += (toast.Length > 0 ? "\n" : "") + (hall.firstBallot ? "FIRST-BALLOT " : "") + "HALL OF FAME INDUCTION";
            if (toast.Length > 0) hud.CareerToast(toast);
        }

        void CareerBack()
        {
            if (BackFromCareerPage()) return; // Build 013
            switch (cs)
            {
                case CScreen.Start: case CScreen.Create: case CScreen.Retired: EnterFrontEnd("main"); break;
                case CScreen.Attributes: EnterCareer(CScreen.Create); break;
                case CScreen.Hub: career?.Save(); EnterFrontEnd("main"); break;
                case CScreen.TrainMode: EnterCareer(CScreen.Train); break;
                case CScreen.Event: break; // a story choice has to be made
                case CScreen.Message: CareerActivate(0); break;
                default: GoHub(); break;
            }
        }

        void GoHub()
        {
            if (career == null) { BeginCreate(); return; }
            if (career.PendingEvent != null) { cFocus[(int)CScreen.Event] = 0; EnterCareer(CScreen.Event); return; }
            EnterCareer(career.Retired ? CScreen.Retired : CScreen.Hub);
        }

        // ------------------------------------------------------------ name entry
        void BeginEdit(int field)
        {
            editField = field;
            editText = field == 0 ? spec.first : field == 1 ? spec.last : spec.nickname;
            editFresh = true;
            kb = null;
            if (Application.isMobilePlatform && TouchScreenKeyboard.isSupported)
                kb = TouchScreenKeyboard.Open(editText, TouchScreenKeyboardType.Default, false, false, false, false, field == 0 ? "First name" : field == 1 ? "Last name" : "Nickname", 16);
            else if (Keyboard.current != null && !textHooked) { Keyboard.current.onTextInput += OnCareerText; textHooked = true; }
            RefreshCareer();
        }

        void OnCareerText(char ch)
        {
            if (editField < 0 || kb != null) return;
            if (!(char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '\'' || ch == '.')) return;
            if (editFresh) { editText = ""; editFresh = false; }
            if (editText.Length < 16) { editText += ch; RefreshCareer(); }
        }

        void UpdateEdit()
        {
            if (kb != null)
            {
                if (kb.text != null) editText = kb.text.Length > 16 ? kb.text.Substring(0, 16) : kb.text;
                if (kb.status == TouchScreenKeyboard.Status.Done || kb.status == TouchScreenKeyboard.Status.LostFocus) EndEdit(true);
                else if (kb.status == TouchScreenKeyboard.Status.Canceled) EndEdit(false);
                return;
            }
            var k = Keyboard.current;
            if (input.ConfirmPressed) EndEdit(true);
            else if (k != null && k.escapeKey.wasPressedThisFrame) EndEdit(false);
            else if (input.BackPressed && editFresh) { editText = ""; editFresh = false; RefreshCareer(); }
            else if (input.BackPressed && editText.Length > 0) { editText = editText.Substring(0, editText.Length - 1); RefreshCareer(); }
        }

        void EndEdit(bool commit)
        {
            if (editField < 0) return;
            if (commit)
            {
                string t = editText.Trim();
                if (editField == 0 && t.Length > 0) spec.first = t;
                else if (editField == 1 && t.Length > 0) spec.last = t;
                else if (editField == 2) spec.nickname = t;
            }
            editField = -1;
            kb = null;
            if (textHooked && Keyboard.current != null) Keyboard.current.onTextInput -= OnCareerText;
            textHooked = false;
            RefreshCareer();
        }

        // ------------------------------------------------------------ career actions
        void CreateCareer()
        {
            int unspent = CareerData.CreatePoints - spec.Spent;
            career = CareerEngine.Create(spec, Random.Range(1, int.MaxValue), Data.fighters);
            DropOtherCareersReels(); // Build 016: the career this one replaces leaves no reels behind
            career.S.points += unspent;
            career.Save();
            PhotographMe(); // Build 007: career mode shows this fighter, not the stock picture of the body
            var opp = career.Opponent;
            msgTitle = "WELCOME TO THE FIGHT HOUSE";
            msgSub = CareerEngine.HouseShow + "  ·  SEASON 1 CASTING";
            msgBody = "Eight fighters will live and train together, fighting each other for one " + CareerEngine.Promotion + " contract.\n\n" +
                      "First you have to get in. Your casting fight is in <b>2 weeks</b> against <b>" + (opp != null ? opp.FullName : "?") + "</b>" +
                      (opp != null ? " (" + opp.Record + ")" : "") + ".\n\n" +
                      "<b>EVERY WEEK</b> you get 3 training sessions. Play the drills for bigger gains, watch your fatigue, and cut weight before fight week.\n" +
                      "<b>WIN</b> and you move into the house. <b>LOSE</b> and you rebuild on the " + CareerEngine.Regional + ".";
            msgPortrait = MePortrait;
            msgNext = CScreen.Hub;
            cFocus[(int)CScreen.Hub] = 0;
            EnterCareer(CScreen.Message);
        }

        void QuickTrain(CareerSession sid)
        {
            var lines = career.Train(sid);
            career.Save();
            hud.CareerToast(ToastLines(CareerData.Session(sid).name, lines));
            RefreshCareer();
        }

        static string ToastLines(string head, List<string> lines)
        {
            var sb = new StringBuilder(head);
            for (int i = 0; i < lines.Count && i < 4; i++) sb.Append('\n').Append(lines[i]);
            return sb.ToString();
        }

        void AutoCareerCamp()
        {
            var lines = career.AutoCamp();
            career.Save();
            if (career.PendingEvent != null) { hud.CareerToast(string.Join("\n", lines).ToUpperInvariant()); GoHub(); return; }
            msgTitle = career.FightWeek ? "FIGHT WEEK" : "CAMP REPORT";
            msgSub = career.Date + "  ·  " + career.PhaseLabel;
            var sb = new StringBuilder();
            foreach (var l in lines) sb.Append(l).Append("\n\n");
            msgBody = sb.ToString().TrimEnd();
            msgPortrait = MePortrait;
            msgNext = CScreen.Hub;
            cFocus[(int)CScreen.Hub] = 0;
            EnterCareer(CScreen.Message);
        }

        void EndCareerWeek()
        {
            var S = career.S;
            string newest = S.news.Count > 0 ? S.news[0] : null;
            career.EndWeek();
            career.Save();
            var fresh = new List<string>();
            foreach (var line in S.news) { if (line == newest) break; fresh.Add(line); }
            var sb = new StringBuilder(career.Date);
            if (career.FightWeek) sb.Append("  ·  FIGHT WEEK");
            for (int i = 0; i < fresh.Count && i < 3; i++) sb.Append('\n').Append(StripDate(fresh[i]));
            hud.CareerToast(sb.ToString());
            cFocus[(int)CScreen.Hub] = 0;
            GoHub();
        }

        static string StripDate(string line) { int i = line.IndexOf(" · "); return i > 0 && line.StartsWith("WEEK") ? line.Substring(line.IndexOf(" · ", i + 3) + 3) : line; }

        string PartnerFor(CareerSession s)
        {
            if (career.S.women) return "sparring_fem";
            switch (s)
            {
                case CareerSession.Boxing: return "sparring_mid";
                case CareerSession.Kickboxing: return "sparring_mt";
                case CareerSession.Defense: return "sparring_ath";
                case CareerSession.JiuJitsu: return "sparring_wr"; // Build 008: a wrestler to roll with
                default: return career.Me.style == "wrestler" ? "sparring_wr" : "sparring_ath";
            }
        }

        void RegisterCareerMe()
        {
            var def = career.ToDef(career.Me, CareerMeId, Data, true);
            def.startFace = null; // Build 013: camp is not a fight (the FACE page shows what is healing)
            Data.SetRuntimeFighter(def, career.ToStyle(career.Me, CareerMeId + "_style", Data));
            UseMyPicture();
        }

        void StartCareerDrill(CareerSession sid)
        {
            var d = CareerData.Session(sid);
            RegisterCareerMe();
            var config = new FightConfig
            {
                fighterA = CareerMeId, fighterB = PartnerFor(sid), rounds = 1, roundSeconds = Data.rules.roundSeconds,
                training = true, drill = d.drill, difficulty = difficulty, seed = Random.Range(1, int.MaxValue)
            };
            BuildFight(config, false);
            careerDrill = true; careerFight = false; drillSession = sid; lessonIdx = -1;
            attractP = attractC = -1;
            BeginFight();
        }

        float DrillPerformance()
        {
            var me = Sim.f[0].stats; var them = Sim.f[1].stats;
            float t = Mathf.Clamp01(Sim.clock / DrillSeconds);
            float p;
            switch (Sim.config.drill)
            {
                case TrainingDrill.Pads: p = me.landed / 24f + me.bestCombo * .05f; break;
                case TrainingDrill.Defense:
                {
                    float good = me.blocked + me.evaded + me.checks * 1.5f;
                    p = good / (good + them.landed * 1.3f + 3f) * 1.45f;
                    break;
                }
                case TrainingDrill.Grappling:
                    p = .2f + me.subs * .45f + me.subAttempts * .08f + me.backTakes * .2f + me.takedowns * .12f + me.controlTime / 40f - them.subs * .25f;
                    break;
                default: p = .35f + (me.landed - them.landed * .6f + me.takedowns * 3f + me.knockdowns * 5f) / 16f; break;
            }
            return Mathf.Clamp(p * Mathf.Lerp(.4f, 1f, t), 0f, 1.5f);
        }

        void FinishCareerDrill()
        {
            if (!careerDrill) return;
            if (lessonIdx >= 0) { FinishCareerLesson(); return; } // Build 013
            careerDrill = false;
            var d = CareerData.Session(drillSession);
            float perf = DrillPerformance();
            var lines = career.Train(drillSession, perf);
            career.Save();
            var me = Sim.f[0].stats; var them = Sim.f[1].stats;
            string grade = perf >= 1.15f ? "ELITE" : perf >= .85f ? "GREAT" : perf >= .55f ? "SOLID" : perf >= .3f ? "ROUGH" : "POOR";
            msgTitle = d.name + " COMPLETE";
            msgSub = "SESSION GRADE: " + grade + "  ·  " + Mathf.RoundToInt(Mathf.Lerp(60, 135, Mathf.Clamp01(perf / 1.2f))) + "% XP";
            var sb = new StringBuilder();
            if (Sim.config.drill == TrainingDrill.Grappling)
                sb.Append($"Holds {me.subAttempts}  ·  taps {me.subs}  ·  backs taken {me.backTakes}  ·  takedowns {me.takedowns}\nTapped {them.subs} times  ·  control {me.controlTime:0} s\n\n<b>GAINS</b>\n");
            else
            {
                sb.Append($"Landed {me.landed} of {me.thrown}  ·  best combo {me.bestCombo}\n");
                sb.Append($"Blocked {me.blocked}  ·  slipped {me.evaded}  ·  checked {me.checks}  ·  took {them.landed} clean\n\n<b>GAINS</b>\n");
            }
            foreach (var l in lines) sb.Append(l).Append('\n');
            msgBody = sb.ToString();
            msgPortrait = MePortrait;
            msgNext = CScreen.Train;
            EnterCareer(CScreen.Message);
        }

        void StartCareerFight()
        {
            careerWeigh = career.WeighIn();
            career.Save();
            career.RegisterForFight(Data, CareerMeId, CareerOppId);
            var o = career.S.fight;
            var config = new FightConfig
            {
                fighterA = CareerMeId, fighterB = CareerOppId, rounds = Mathf.Max(1, o.rounds), roundSeconds = Data.rules.roundSeconds,
                difficulty = difficulty, seed = Random.Range(1, int.MaxValue)
            };
            BuildFight(config, false);
            CareerFightPictures();
            careerFight = true; careerApplied = false; careerDrill = false;
            titleFight = o.title;
            attractP = attractC = -1;
            BeginWalkout();
        }

        void SimulateCareerFight()
        {
            careerWeigh = career.WeighIn();
            var outcome = career.SimulateFight();
            career.ApplyResult(outcome);
            career.Save();
            ShowCareerReport(false);
        }

        void ApplyCareerFight()
        {
            if (!careerFight || careerApplied || career == null || Sim == null || Sim.result == null) return;
            careerApplied = true;
            var r = Sim.result; var st = Sim.f[0].stats;
            career.ApplyResult(new CareerOutcome
            {
                winner = r.winner, method = r.method, round = r.round, time = r.time, played = true,
                landed = st.landed, thrown = st.thrown, knockdowns = st.knockdowns, takedowns = st.takedowns,
                face = Sim.f[0].face, // Build 013: the marks it left
            });
            career.Save();
        }

        void ShowCareerReport(bool played)
        {
            var S = career.S;
            msgTitle = S.headline.Split('·')[0].Trim();
            msgSub = S.headline;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(careerWeigh)) sb.Append("<size=15><color=#9fb0c8>Weigh-in: ").Append(careerWeigh).Append("</color></size>\n\n");
            foreach (var l in S.report) sb.Append(l).Append('\n');
            sb.Append('\n');
            if (S.hasFight) { var opp = career.Opponent; sb.Append("<b>NEXT</b>: ").Append(S.fight.billing).Append(opp != null ? " vs " + opp.FullName : "").Append(" in ").Append(S.campLeft).Append(" weeks"); }
            else if (S.phase == CareerPhase.Pro && S.offers.Count > 0) sb.Append("<b>NEXT</b>: ").Append(S.offers.Count).Append(" fight offers are waiting");
            msgBody = sb.ToString();
            msgPortrait = MePortrait;
            msgNext = CScreen.Hub;
            cFocus[(int)CScreen.Hub] = 0;
            careerWeigh = "";
            EnterCareer(CScreen.Message);
        }

        void ContinueAfterCareerFight()
        {
            if (careerFight) { ApplyCareerFight(); ShowCareerReport(true); }
            else if (career != null) GoHub();
            else EnterFrontEnd("main");
        }

        void ForfeitCareerBout()
        {
            if (careerDrill) { FinishCareerDrill(); return; }
            if (!careerFight || career == null) { EnterFrontEnd("select"); return; }
            careerApplied = true;
            career.ApplyResult(new CareerOutcome { winner = 1, method = FightMethod.TKO, round = Sim != null ? Sim.round : 1, time = Sim != null ? Mathf.Max(0f, Sim.config.roundSeconds - Sim.clock) : 0, played = true, face = Sim?.f[0].face }); // (Build 013: the time it stopped, for the record book)
            career.S.report.Insert(0, "Forfeited: your corner threw in the towel");
            career.Save();
            ShowCareerReport(true);
        }

        /// <summary>Live drill: ends itself after <see cref="DrillSeconds"/>.</summary>
        void UpdateCareerBout()
        {
            if (careerDrill && Sim != null && Sim.phase == FightPhase.Fighting && Sim.clock >= DrillSeconds) FinishCareerDrill();
        }

        string CareerTrainingText()
        {
            var s = Sim.f[0].stats; var them = Sim.f[1].stats;
            var d = CareerData.Session(drillSession);
            float left = Mathf.Max(0, DrillSeconds - Sim.clock);
            var sb = new StringBuilder(96);
            sb.Append("<b>").Append(d.name).Append("</b>\n");
            sb.Append("<size=26>").Append(Mathf.CeilToInt(left)).Append("</size> SEC LEFT\n\n");
            switch (Sim.config.drill)
            {
                case TrainingDrill.Pads: sb.Append("Landed ").Append(s.landed).Append(" · best combo ").Append(s.bestCombo); break;
                case TrainingDrill.Defense: sb.Append("Blocked ").Append(s.blocked).Append(" · slipped ").Append(s.evaded).Append(" · checked ").Append(s.checks).Append("\nTook ").Append(them.landed); break;
                case TrainingDrill.Grappling: sb.Append("Taps ").Append(s.subs).Append(" of ").Append(s.subAttempts).Append(" holds · backs ").Append(s.backTakes).Append("\nTapped ").Append(them.subs); break;
                default: sb.Append("Landed ").Append(s.landed).Append(" · took ").Append(them.landed).Append("\nTakedowns ").Append(s.takedowns); break;
            }
            sb.Append("\n\nGrade so far: ");
            float p = DrillPerformance();
            sb.Append(p >= 1.15f ? "ELITE" : p >= .85f ? "GREAT" : p >= .55f ? "SOLID" : p >= .3f ? "ROUGH" : "POOR");
            return sb.ToString();
        }

        string CareerEventLine()
        {
            var o = career.S.fight;
            if (o.house) return CareerEngine.HouseShow + "  ·  SEASON 1  ·  THE TRAINING CENTRE";
            if (o.regional) return CareerEngine.Regional + "  ·  REGIONAL CARD";
            return "MOTOR CITY MMA  ·  FIGHT NIGHT  ·  McMORRAN ARENA, PORT HURON";
        }

        // ------------------------------------------------------------ CI hooks
        public CareerEngine DebugCareer => career;
        public string DebugCareerScreen => fe == "career" ? cs.ToString() : "";
        public bool DebugCareerFight => careerFight;
        public bool DebugCareerDrill => careerDrill;
        public void DebugCareerOpen() => OpenCareer();
        public void DebugCareerCreate(CareerCreateSpec s, int seed)
        {
            career = CareerEngine.Create(s, seed, Data.fighters);
            career.Save();
            GoHub();
        }
        public void DebugCareerShow(string screen, int focus = 0)
        {
            if (!System.Enum.TryParse(screen, out CScreen s)) return;
            if (s == CScreen.Create || s == CScreen.Attributes) { if (spec == null) BeginCreate(); }
            cFocus[(int)s] = focus;
            EnterCareer(s);
        }
        public void DebugCareerFocus(int focus) { cFocus[(int)cs] = focus; RefreshCareer(); }
        public void DebugCareerActivate() => CareerActivate(cFocus[(int)cs]);
        public void DebugCareerAdjust(int dir) => CareerAdjust(cFocus[(int)cs], dir);
        public void DebugCareerNav(int dy) { if (cv == null || cv.items.Count == 0) return; int n = cv.items.Count; cFocus[(int)cs] = (cFocus[(int)cs] - dy + n) % n; RefreshCareer(); }
        public void DebugCareerStartDrill(CareerSession s) => StartCareerDrill(s);
        public void DebugCareerFinishDrill() => FinishCareerDrill();
        public void DebugCareerStartFight() => StartCareerFight();
        public void DebugCareerSimFight() => SimulateCareerFight();
        public IReadOnlyList<string> DebugCareerIds => cIds;
        public void DebugCareerType(string text) { if (editField < 0) BeginEdit(0); foreach (var ch in text) OnCareerText(ch); }
        public void DebugCareerEndEdit(bool commit) => EndEdit(commit);
        public CareerCreateSpec DebugCareerSpec => spec;
    }
}
