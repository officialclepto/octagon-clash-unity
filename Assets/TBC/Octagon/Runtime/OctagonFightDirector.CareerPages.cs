using System.Text;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 013, Career 2.0: the pages the career gained. MOVES (learn the flashy moves in camp, level 1 to 3, with a played or a quick lesson),
    /// FACE (the fighter on the stage, close on the head, with the cuts and swelling still healing and the scars), the PRESS CONFERENCE and the
    /// WEIGH-IN of a big fight's fight week, the RECORD BOOK, and the HALL OF FAME of finished careers.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        HallBook hallCache;
        CScreen hallFrom = CScreen.Start, recordsFrom = CScreen.Hub;

        /// <summary>The new pages of RefreshCareer; false for a page it does not know.</summary>
        bool BuildCareerPage(OctagonHud.CareerView v)
        {
            var S = career?.S; var me = career?.Me;
            switch (cs)
            {
                case CScreen.Moves:
                {
                    v.title = "MOVES";
                    v.subtitle = career.FightWeek ? "FIGHT WEEK: NO LESSONS NOW" : S.energy + " SESSION" + (S.energy == 1 ? "" : "S") + " LEFT  ·  A LESSON USES ONE";
                    for (int i = 0; i < MoveBook.Count; i++)
                    {
                        var e = MoveBook.All[i]; int lv = career.MoveLevel(i);
                        bool ok = career.CanLearn(i, out string why);
                        bool skill = lv < MoveBook.MaxLevel && me.a[(int)e.needs] >= CareerEngine.Needs(e, lv + 1);
                        int pct = Mathf.RoundToInt(career.MoveProgress(i) * 100f);
                        string val = lv >= MoveBook.MaxLevel ? "LV 3 · MASTERED" : !skill ? (lv > 0 ? "LV " + lv + " · LOCKED" : "LOCKED")
                                   : lv > 0 ? "LV " + lv + " · " + pct + "%" : "LEARN" + (pct > 0 ? " · " + pct + "%" : "");
                        Item(v, "move-" + i, e.name, val, ok ? (lv > 0 ? "A lesson towards level " + (lv + 1) + ". " : "Learn it. ") + e.how : why, ok);
                    }
                    Item(v, "back", "BACK", "", "Back to the week");
                    int f = Mathf.Clamp(cFocus[(int)cs], 0, MoveBook.Count);
                    if (f < MoveBook.Count) MoveCard(v, f);
                    else
                    {
                        v.heading = "MOVES"; v.headingSub = career.MovesLine(me, 3);
                        v.body = "The flashy moves are learned in camp. A lesson uses one of the week's sessions: play it with your coach, or take a quick one.\n\n" +
                                 "Each level needs a skill: level 1 the move's own number, level 2 eight more, level 3 sixteen more. A higher level hits harder and puts the lights out more often; a hold's gold gets wider.\n\n" +
                                 "<size=16><color=#9fb0c8>The armbar from the mount and the choke from the back are fundamentals: you know them already. Your opponents have moves of their own: scout them on the fight card.</color></size>";
                    }
                    SkillBars(v, null);
                    v.portrait = MePortrait;
                    return true;
                }

                case CScreen.Lesson:
                {
                    int i = Mathf.Clamp(pendingLesson, 0, MoveBook.Count - 1);
                    var e = MoveBook.All[i];
                    v.title = e.name; v.subtitle = "HOW DO YOU WANT TO LEARN IT?";
                    if (LessonPlayable(e)) Item(v, "play", "PLAY THE LESSON", (int)DrillSeconds + " SEC", "Your coach sets it up and you land it for real. Every clean one counts: a great lesson is worth twice a quick one.");
                    Item(v, "quick", "QUICK LESSON", "AUTO", "Drill it at the normal rate");
                    Item(v, "back", "BACK", "", "Pick another move");
                    MoveCard(v, i);
                    v.body += "\n\n<b>THE LESSON</b>\n" + LessonHelp(e);
                    SkillBars(v, null);
                    v.portrait = MePortrait;
                    return true;
                }

                case CScreen.Face:
                {
                    v.header = false; v.stage = StageOn;
                    v.title = "FACE"; v.subtitle = career.Date;
                    Item(v, "back", "BACK", "", "Back to the week");
                    v.portrait = v.stage ? "" : MePortrait;
                    int weeks = career.HealWeeks;
                    v.heading = me.FullName.ToUpperInvariant();
                    v.headingSub = weeks > 0 ? weeks + " WEEK" + (weeks == 1 ? "" : "S") + " TO HEAL" : "HEALED";
                    var sb = new StringBuilder();
                    var lines = career.WoundLines();
                    if (lines.Count == 0) sb.Append("Not a mark on you.\n");
                    foreach (var l in lines) sb.Append("•  ").Append(l).Append('\n');
                    if (S.hasFight)
                    {
                        string doc = career.DoctorFor(S.campLeft);
                        if (doc.Length > 0) sb.Append("\n<color=#ffb070>DOCTOR: ").Append(doc).Append("</color>\n");
                    }
                    if (S.wounds != null && S.wounds.cuts > 0) sb.Append("\nCuts in this career: ").Append(S.wounds.cuts).Append(S.wounds.reopened > 0 ? " (" + S.wounds.reopened + " opened again)" : "").Append('\n');
                    sb.Append("\n<size=16><color=#9fb0c8>Swelling goes down week by week and a stitched cut takes a few weeks; RECOVERY sessions speed both up. Every cut leaves scar tissue, which opens sooner. Drag to turn your fighter.</color></size>");
                    v.body = sb.ToString();
                    return true;
                }

                case CScreen.Press:
                {
                    var opp = career.Opponent;
                    v.accent = new Color(1f, .7f, .2f);
                    v.title = "PRESS CONFERENCE"; v.subtitle = S.fight.billing;
                    if (opp == null) { Item(v, "back", "BACK"); return true; }
                    Item(v, "respect", "SHOW RESPECT", "", CareerEngine.PressEffects(CareerEngine.Respect));
                    Item(v, "trash", "TRASH TALK", "", CareerEngine.PressEffects(CareerEngine.TrashTalk));
                    Item(v, "walk", "WALK OFF", "", CareerEngine.PressEffects(CareerEngine.WalkOff));
                    Item(v, "back", "BACK", "", "Back to the week: the press conference will wait");
                    v.portrait = opp.model;
                    v.heading = opp.FullName.ToUpperInvariant();
                    v.headingSub = career.RankLabel(opp.id) + "  ·  " + opp.Record + (S.fight.rival ? "  ·  YOUR RIVAL " + career.RivalLine : "");
                    var sb = new StringBuilder();
                    sb.Append("<size=24>“").Append(career.PressQuote()).Append("”</size>\n\n");
                    sb.Append("The cameras turn to you. What do you say?\n\n");
                    foreach (var (label, a) in new[] { ("SHOW RESPECT", CareerEngine.Respect), ("TRASH TALK", CareerEngine.TrashTalk), ("WALK OFF", CareerEngine.WalkOff) })
                        sb.Append("<b>").Append(label).Append("</b>\n<size=16><color=#9fb0c8>").Append(CareerEngine.PressEffects(a)).Append("</color></size>\n\n");
                    if (S.weightGap > .8f)
                        sb.Append("\n\n<color=#ffb070>You are still ").Append((S.weightGap * 2.2046f).ToString("0.0")).Append(" lb over the limit and the weigh-in comes next. BACK to cut weight first.</color>");
                    v.body = sb.ToString().TrimEnd();
                    return true;
                }

                case CScreen.WeighIn:
                {
                    var opp = career.Opponent; var o = S.fight;
                    v.title = "WEIGH-IN"; v.subtitle = o.billing;
                    Item(v, "continue", "CONTINUE", "", "On to fight night");
                    v.portrait = MePortrait;
                    v.heading = "ON THE SCALES"; v.headingSub = career.LimitLbs + " LB LIMIT" + (o.title ? "  ·  CHAMPIONSHIP WEIGHT" : "");
                    var sb = new StringBuilder();
                    sb.Append("<size=24><b>").Append(me.LastName.ToUpperInvariant()).Append("</b>  ").Append(o.myWeight.ToString("0.0")).Append(" LB</size>\n");
                    if (opp != null) sb.Append("<size=24><b>").Append(opp.LastName.ToUpperInvariant()).Append("</b>  ").Append(o.oppWeight.ToString("0.0")).Append(" LB</size>\n\n");
                    sb.Append(S.missedWeight ? "<color=#ff8070>" + career.WeighLine() + "</color>" : "<color=#7fe0a0>BOTH FIGHTERS ON WEIGHT</color>").Append("\n\n");
                    sb.Append("They square up on the stage, nose to nose.");
                    if (o.approach > 0 && opp != null)
                        sb.Append(" ").Append(opp.LastName).Append(o.approach == CareerEngine.TrashTalk ? " shoves you away: FIRED UP after the press conference. Expect them to come forward swinging."
                                                               : o.approach == CareerEngine.WalkOff ? " won't hold your stare: RATTLED since you walked off. Make them doubt it early."
                                                               : " nods and shakes your hand: COMPOSED. They will be patient and look to counter.");
                    v.body = sb.ToString();
                    SkillBars(v, null);
                    return true;
                }

                case CScreen.Records:
                {
                    var h = S.history;
                    v.title = "RECORD BOOK"; v.subtitle = me.Record + "  ·  " + career.Division;
                    Item(v, "summary", "CAREER RECORDS", "", "Your bests, your titles and the division record");
                    int shown = h == null ? 0 : Mathf.Min(h.Count, 12);
                    for (int i = 0; i < shown; i++)
                    {
                        var b = h[i];
                        string last = b.opp.Contains(" ") ? b.opp.Substring(b.opp.LastIndexOf(' ') + 1) : b.opp;
                        Item(v, "bout-" + i, (b.result > 0 ? "W" : b.result < 0 ? "L" : "D") + "  vs " + last.ToUpperInvariant(),
                             (b.method == "DEC" || b.method == "DRAW" ? b.method : b.method + " R" + b.round) + (string.IsNullOrEmpty(b.reel) ? "" : "  ▶"),
                             string.IsNullOrEmpty(b.reel) ? b.billing : b.billing + "  ·  press for the highlights");
                    }
                    Item(v, "hall", "HALL OF FAME", "", "The careers you have finished");
                    Item(v, "back", "BACK", "", "Back to the week");
                    int f = cFocus[(int)cs];
                    if (f >= 1 && f - 1 < shown) { var b = h[f - 1]; v.heading = "vs " + b.opp.ToUpperInvariant(); v.headingSub = CareerEngine.BoutLine(b); v.body = CareerEngine.BoutText(b); }
                    else { v.heading = "RECORD BOOK"; v.headingSub = me.FullName.ToUpperInvariant(); v.body = career.RecordText(); }
                    v.portrait = MePortrait;
                    return true;
                }

                case CScreen.Hall:
                {
                    var book = hallCache ??= CareerHall.Read();
                    v.title = "HALL OF FAME"; v.subtitle = CareerEngine.Promotion;
                    int n = Mathf.Min(book.careers.Count, 30);
                    for (int i = 0; i < n; i++)
                    {
                        var e = book.careers[i];
                        Item(v, "hall-" + i, e.name.ToUpperInvariant(), e.inducted ? (e.firstBallot ? "FIRST BALLOT" : "INDUCTED") : "LEGACY " + e.legacy, CareerHall.Honor(e) + " · " + e.record);
                    }
                    Item(v, "back", "BACK", "", "Back");
                    int f = cFocus[(int)cs];
                    if (f < n)
                    {
                        var e = book.careers[f];
                        v.portrait = hud.HasPortrait(e.id) ? e.id : e.model;
                        v.heading = e.name.ToUpperInvariant();
                        v.headingSub = CareerHall.Honor(e);
                        v.body = $"<b>{e.record}</b> · {e.finishes} finish{(e.finishes == 1 ? "" : "es")} · {e.division}\nTitle wins {e.titleWins} · defenses {e.defenses}" + (e.longestReign > 0 ? " · longest reign " + CareerEngine.Weeks(e.longestReign) : "") +
                                 $"\nBest win streak {e.bestStreak}\nRetired at {e.age} after {e.years} year{(e.years == 1 ? "" : "s")}" + (e.champion ? " · retired champion" : "") +
                                 $"\n\n<size=26><color=#ffd27a>LEGACY {e.legacy}</color></size>";
                    }
                    else
                    {
                        v.heading = "HALL OF FAME"; v.headingSub = n == 0 ? "NO CAREERS YET" : n + " CAREER" + (n == 1 ? "" : "S");
                        v.body = "Every career you finish is kept here. A legacy of " + CareerEngine.HallLegacy + ", two titles, or a title defended twice puts a fighter in the Hall of Fame; " +
                                 CareerEngine.FirstBallotLegacy + " makes it a first-ballot induction.";
                    }
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------ moves
        void MoveCard(OctagonHud.CareerView v, int i)
        {
            var e = MoveBook.All[i]; int lv = career.MoveLevel(i); var me = career.Me;
            v.heading = e.name;
            v.headingSub = lv <= 0 ? "NOT LEARNED YET" : "LEVEL " + lv + " OF 3" + (lv >= MoveBook.MaxLevel ? "  ·  MASTERED" : "");
            var sb = new StringBuilder();
            sb.Append("<b>HOW</b>  ").Append(e.how).Append("\n\n");
            if (lv < MoveBook.MaxLevel)
            {
                int need = CareerEngine.Needs(e, lv + 1), have = me.a[(int)e.needs];
                sb.Append("<b>").Append(lv == 0 ? "TO LEARN IT" : "FOR LEVEL " + (lv + 1)).Append("</b>  ").Append(CareerData.AttrNames[(int)e.needs]).Append(' ').Append(need)
                  .Append(have >= need ? "  <color=#7fe0a0>(you have " + have + ")</color>" : "  <color=#ffb070>(you have " + have + ")</color>").Append('\n');
                float xp = career.S.moveXp != null && i < career.S.moveXp.Length ? career.S.moveXp[i] : 0f;
                sb.Append("Lessons ").Append(Mathf.FloorToInt(xp)).Append(" / ").Append(CareerEngine.LessonCost(lv).ToString("0")).Append(" XP\n");
            }
            sb.Append('\n').Append(LevelText(e, lv));
            if (lv < MoveBook.MaxLevel && !career.CanLearn(i, out string why)) sb.Append("\n\n<color=#ff8070>").Append(why).Append("</color>");
            v.body = sb.ToString();
        }

        static string LevelText(MoveBook.Entry e, int lv)
        {
            string Mark(int k, string t) => (k == lv ? "<color=#ffd27a>" : "") + "LV " + k + "  " + t + (k == lv ? "</color>" : "");
            if (e.hold)
                return Mark(1, "the gold in the grip battle a little narrower") + "\n" + Mark(2, "the full gold") + "\n" + Mark(3, "a gold 14% wider: it taps sooner");
            return Mark(1, "88% power, fewer flash knockouts") + "\n" + Mark(2, "full power") + "\n" + Mark(3, "112% power, 40% more flash knockouts");
        }

        /// <summary>The up-kick needs one standing over a man on his back, which a 45-second lesson does not set up: quick lessons only.</summary>
        static bool LessonPlayable(MoveBook.Entry e) => e.id != "up_kick";

        static string LessonHelp(MoveBook.Entry e)
        {
            if (e.hold) return "Forty-five seconds of rolling with a grappler who goes along. " + e.how + " Every hold you put on counts, a tap counts big.";
            if (e.id == "shot_knee") return "Forty-five seconds of sparring with a wrestler who shoots. " + e.how + " Every knee counts, a clean one counts big.";
            return "Forty-five seconds of sparring. " + e.how + " Every one you throw counts, a clean one counts big.";
        }

        void OpenMoves() { cFocus[(int)CScreen.Moves] = 0; EnterCareer(CScreen.Moves); }

        void QuickLesson(int i)
        {
            var lines = career.Learn(i);
            career.Save();
            hud.CareerToast(ToastLines(MoveBook.All[i].name, lines));
            EnterCareer(CScreen.Moves);
        }

        void StartCareerLesson(int i)
        {
            var e = MoveBook.All[i];
            RegisterCareerMe();
            // in the lesson the move is there to be thrown, whatever the level
            var mine = Data.Fighter(CareerMeId);
            if (mine != null && mine.id == CareerMeId) { mine.moveLevels ??= new int[MoveBook.Count]; mine.moveLevels[i] = Mathf.Max(1, mine.moveLevels[i]); }
            bool roll = e.hold;
            var config = new FightConfig
            {
                fighterA = CareerMeId, fighterB = career.S.women ? "sparring_fem" : roll || e.id == "shot_knee" ? "sparring_wr" : e.id == "flying_knee" ? "sparring_mt" : "sparring_mid",
                rounds = 1, roundSeconds = Data.rules.roundSeconds, training = true, drill = roll ? TrainingDrill.Grappling : TrainingDrill.Sparring,
                difficulty = Difficulty.Easy, seed = Random.Range(1, int.MaxValue)
            };
            BuildFight(config, false);
            Sim.lessonMove = e.id;
            careerDrill = true; careerFight = false; lessonIdx = i; drillSession = CareerSession.Sparring;
            attractP = attractC = -1;
            BeginFight();
        }

        float LessonPerformance()
        {
            var me = Sim.f[0].stats;
            float t = Mathf.Clamp01(Sim.clock / DrillSeconds);
            bool hold = lessonIdx >= 0 && MoveBook.All[lessonIdx].hold;
            float p = hold ? me.lessonLanded * .55f + me.lessonThrown * .2f : me.lessonLanded * .3f + me.lessonThrown * .08f;
            return Mathf.Clamp(p * Mathf.Lerp(.4f, 1f, t), 0f, 1.5f);
        }

        void FinishCareerLesson()
        {
            int i = lessonIdx; lessonIdx = -1;
            careerDrill = false;
            var e = MoveBook.All[i];
            float perf = LessonPerformance();
            var st = Sim.f[0].stats;
            var lines = career.Learn(i, perf);
            career.Save();
            string grade = perf >= 1.15f ? "ELITE" : perf >= .85f ? "GREAT" : perf >= .55f ? "SOLID" : perf >= .3f ? "ROUGH" : "POOR";
            msgTitle = e.name + " LESSON";
            msgSub = "LESSON GRADE: " + grade;
            var sb = new StringBuilder();
            sb.Append(e.hold ? "Put on " + st.lessonThrown + "  ·  tapped " + st.lessonLanded : "Thrown " + st.lessonThrown + "  ·  landed " + st.lessonLanded).Append("\n\n<b>PROGRESS</b>\n");
            foreach (var l in lines) sb.Append(l).Append('\n');
            msgBody = sb.ToString();
            msgPortrait = MePortrait;
            msgNext = CScreen.Moves;
            EnterCareer(CScreen.Message);
        }

        string LessonTrainingText()
        {
            var e = MoveBook.All[lessonIdx]; var s = Sim.f[0].stats;
            float left = Mathf.Max(0, DrillSeconds - Sim.clock);
            var sb = new StringBuilder(160);
            sb.Append("<b>").Append(e.name).Append(" LESSON</b>\n");
            sb.Append("<size=26>").Append(Mathf.CeilToInt(left)).Append("</size> SEC LEFT\n\n");
            sb.Append(e.hold ? "Put on " : "Thrown ").Append(s.lessonThrown).Append(e.hold ? " · tapped " : " · landed ").Append(s.lessonLanded).Append("\n\n");
            sb.Append("<size=15>").Append(e.how).Append("</size>");
            return sb.ToString();
        }

        // ------------------------------------------------------------ fight week
        /// <summary>FIGHT NIGHT on the week page: a big fight has its press conference and its weigh-in first.</summary>
        void GoFightNight()
        {
            if (career.PressDue) { cFocus[(int)CScreen.Press] = 0; EnterCareer(CScreen.Press); return; }
            if (career.BigFight && !career.S.fight.weighed)
            {
                careerWeigh = career.WeighIn();
                career.Save();
                cFocus[(int)CScreen.WeighIn] = 0; EnterCareer(CScreen.WeighIn);
                return;
            }
            cFocus[(int)CScreen.FightNight] = 0; EnterCareer(CScreen.FightNight);
        }

        void AnswerPress(int choice)
        {
            string line = career.Press(choice);
            career.Save();
            if (line.Length > 0) hud.CareerToast(line.ToUpperInvariant());
            GoFightNight();
        }

        // ------------------------------------------------------------ the face
        void BeginFace()
        {
            var me = career.Me;
            spec = new CareerCreateSpec
            {
                first = me.first, last = me.last, nickname = me.nickname, hometown = me.hometown, model = me.model, style = me.style, stance = me.stance,
                hair = me.hair, hairColor = me.hairColor, shorts = me.shorts, trim = me.trim, shortsStyle = me.shortsStyle, skin = me.skin,
            };
            PreviewCreated();
            facedSim = null; // the marks as they are this week
            cFocus[(int)CScreen.Face] = 0;
            EnterCareer(CScreen.Face);
        }

        FightSim facedSim;
        /// <summary>Every frame of the stage: on the FACE page the fighter wears the career's marks (painted once a visit, and again when a new
        /// look makes a new stage fight); everywhere else on the stage (create, CHANGE LOOK) the face is clean.</summary>
        void StageWounds()
        {
            if (Sim == null || Sim.f[0].face == null) return;
            if (cs != CScreen.Face || career == null)
            {
                if (Sim.f[0].face.Marked) Sim.f[0].face.Clear();
                facedSim = null;
                return;
            }
            if (Sim == facedSim) return;
            facedSim = Sim;
            views[0]?.PrepareFace(mats);
            var face = career.StartFace();
            if (face != null) Sim.f[0].face.CopyFrom(face); else Sim.f[0].face.Clear();
        }

        int MovesKnown() { int n = 0; for (int i = 0; i < MoveBook.Count; i++) if (career.MoveLevel(i) > 0) n++; return n; }

        void OpenRecords(CScreen from)
        {
            recordsFrom = from;
            cFocus[(int)CScreen.Records] = 0;
            EnterCareer(CScreen.Records);
        }

        // ------------------------------------------------------------ the hall of fame
        void OpenHall(CScreen from)
        {
            hallFrom = from;
            hallCache = CareerHall.Read();
            cFocus[(int)CScreen.Hall] = 0;
            EnterCareer(CScreen.Hall);
        }

        /// <summary>The new pages of CareerActivate; false for a page it does not know.</summary>
        bool ActivateCareerPage(string id)
        {
            switch (cs)
            {
                case CScreen.Moves:
                    if (id.StartsWith("move-") && int.TryParse(id.Substring(5), out int mi)) { pendingLesson = mi; cFocus[(int)CScreen.Lesson] = 0; EnterCareer(CScreen.Lesson); }
                    return true;
                case CScreen.Lesson:
                    if (id == "play") StartCareerLesson(pendingLesson);
                    else if (id == "quick") QuickLesson(pendingLesson);
                    return true;
                case CScreen.Press:
                    if (id == "respect") AnswerPress(CareerEngine.Respect);
                    else if (id == "trash") AnswerPress(CareerEngine.TrashTalk);
                    else if (id == "walk") AnswerPress(CareerEngine.WalkOff);
                    return true;
                case CScreen.WeighIn:
                    cFocus[(int)CScreen.FightNight] = 0; EnterCareer(CScreen.FightNight);
                    return true;
                case CScreen.Records:
                    if (id == "hall") OpenHall(CScreen.Records);
                    else if (id.StartsWith("bout-") && int.TryParse(id.Substring(5), out int bi) && career?.S.history != null && bi < career.S.history.Count
                             && !string.IsNullOrEmpty(career.S.history[bi].reel) && WatchCareerReel(career.S.history[bi])) { } // Build 014: its highlights
                    else RefreshCareer(); // a fight of the book: its card
                    return true;
                case CScreen.Face:
                case CScreen.Hall:
                    RefreshCareer();
                    return true;
            }
            return false;
        }

        /// <summary>BACK on the new pages; false for a page it does not know.</summary>
        bool BackFromCareerPage()
        {
            switch (cs)
            {
                case CScreen.Lesson: EnterCareer(CScreen.Moves); return true;
                case CScreen.Hall:
                    if (hallFrom == CScreen.Start || hallFrom == CScreen.Retired || hallFrom == CScreen.Records) EnterCareer(hallFrom); else GoHub();
                    return true;
                case CScreen.Records:
                    if (recordsFrom == CScreen.Rankings || recordsFrom == CScreen.Retired && career != null && career.Retired) EnterCareer(recordsFrom); else GoHub();
                    return true;
                case CScreen.Moves:
                    if (career != null && !career.Retired) EnterCareer(CScreen.Train); else GoHub();
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------ CI hooks
        public void DebugCareerLesson(int move) => StartCareerLesson(move);
        public void DebugCareerFinishLesson() { if (lessonIdx >= 0) FinishCareerLesson(); }
        public void DebugCareerFace() => BeginFace();
        public void DebugCareerHall() => OpenHall(cs);
        public void DebugCareerFightNight() => GoFightNight();
        public int DebugLessonMove => lessonIdx;
    }
}
