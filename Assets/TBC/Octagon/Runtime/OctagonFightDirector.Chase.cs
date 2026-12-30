using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 016: things to chase between career weeks. CHALLENGES on the main menu holds three of them:
    /// - DAILY CHALLENGE: one fight a day, the same for everyone on that date (two fighters, the rules, the CPU and a goal picked from the
    ///   date), and a streak of days in a row.
    /// - GRAND PRIX: eight fighters, three fights in a row (quarter-final, semi-final, a five-round final for the belt); the other bouts
    ///   are settled off screen. Lose and you are out; win the three and you are champion (counted).
    /// - TROPHIES: thirty things done once, kept on the phone, each told on the results screen when it is earned.
    /// Photo mode lives in the pause menu: the fight stands still, the camera goes where a finger takes it, SNAP keeps the picture.
    /// All of it is saved in PlayerPrefs only.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        enum ChaseKind { None, Daily, GrandPrix }
        ChaseKind chase;
        bool chaseOpen, trophiesShown;
        int chaseRow, picksP = -1, picksC = -1;

        // ------------------------------------------------------------ the trophy case
        public sealed class Trophy { public string id, name, how; }
        public static readonly Trophy[] Trophies =
        {
            T("first_win", "FIRST WIN", "Win a fight"),
            T("ko", "LIGHTS OUT", "Win by knockout"),
            T("sub", "TAP, TAP", "Win by submission"),
            T("decision", "ON THE CARDS", "Win a decision"),
            T("flash", "FLASH", "Score a flash knockdown or a one-shot knockout"),
            T("showtime", "SHOWTIME", "Land a flying knee, a superman punch or a spinning strike"),
            T("counters", "COUNTER PUNCHER", "Land five counters in one fight"),
            T("wall", "BRICK WALL", "Block or slip twenty strikes in one fight"),
            T("leg", "TIMBER", "Take a leg away with kicks"),
            T("comeback", "OFF THE CANVAS", "Get knocked down and still win"),
            T("wrestler", "MAT RETURNS", "Land three takedowns in one fight"),
            T("five", "FIVE ROUND WAR", "Win a five-round fight"),
            T("belt", "GOLD", "Win a title fight"),
            T("hard", "NO EASY NIGHTS", "Beat the CPU on HARD"),
            T("untouched", "UNTOUCHED", "Win with 80 health or more"),
            T("quick", "IN A HURRY", "Win inside the first minute"),
            T("combo", "THE CROWD IS UP", "Land a four-shot combo"),
            T("darce", "THREADED", "Win with a D'Arce or a Brabo choke"),
            T("calf", "CALF SLICER", "Land five calf kicks in one fight"),
            T("bang", "STAND AND BANG", "Win a STAND & BANG fight"),
            T("komode", "ONE SHOT", "Win a KO MODE fight"),
            T("career", "PRO", "Win a career fight"),
            T("careerbelt", "THE CHAMP", "Win a title in your career"),
            T("firstnight", "FIRST NIGHT", "Finish the FIRST NIGHT tutorial"),
            T("daily", "DAY ONE", "Complete a daily challenge"),
            T("streak", "EVERY DAY", "Complete daily challenges three days in a row"),
            T("gp_final", "FINALIST", "Reach a Grand Prix final"),
            T("gp", "GRAND PRIX CHAMPION", "Win the Grand Prix"),
            T("subs3", "BLACK BELT", "Win with three different submissions"),
            T("all_ways", "COMPLETE FIGHTER", "Win by knockout, by submission and on the cards"),
        };
        static Trophy T(string id, string name, string how) => new Trophy { id = id, name = name, how = how };
        const string TrophyKey = "octagon.trophies", SubsKey = "octagon.trophies.subs";
        static HashSet<string> Earned()
        {
            var s = new HashSet<string>();
            foreach (var p in PlayerPrefs.GetString(TrophyKey, "").Split(',')) if (p.Length > 0) s.Add(p);
            return s;
        }
        public static int TrophiesEarned => Earned().Count;
        /// <summary>Earns a trophy; true when it was new.</summary>
        static bool Earn(string id, List<string> news)
        {
            var e = Earned();
            if (!e.Add(id)) return false;
            PlayerPrefs.SetString(TrophyKey, string.Join(",", e));
            foreach (var t in Trophies) if (t.id == id) news?.Add(t.name);
            return true;
        }

        /// <summary>Everything a finished fight earns (the trophies, the daily, the Grand Prix), for the line on the results screen.</summary>
        string FightTrophies()
        {
            var news = new List<string>();
            var r = Sim.result; var me = Sim.f[0]; var them = Sim.f[1];
            if (brainA != null || Sim.config.training || r == null) return "";
            bool won = r.winner == 0;
            if (firstNight && firstNightFight) Earn("firstnight", news);
            if (won)
            {
                Earn("first_win", news);
                if (r.method == FightMethod.KO || r.method == FightMethod.TKO) Earn("ko", news);
                if (r.method == FightMethod.Submission) Earn("sub", news);
                if (r.method == FightMethod.Decision) Earn("decision", news);
                if (me.knockdownsTotal > 0) Earn("comeback", news);
                if (Sim.config.rounds >= 5) Earn("five", news);
                if (titleFight) Earn("belt", news);
                if (Sim.config.difficulty == Difficulty.Hard) Earn("hard", news);
                if (me.hp >= 80f) Earn("untouched", news);
                if (r.round == 1 && r.time <= 60f && r.method != FightMethod.Decision) Earn("quick", news);
                if (Sim.config.standAndBang) Earn("bang", news);
                if (Sim.config.koMode) Earn("komode", news);
                if (careerFight) Earn("career", news);
                if (careerFight && them.def.champion) Earn("careerbelt", news); // beat the champion
                if (r.method == FightMethod.Submission && r.detail != null && (r.detail.Contains("D'ARCE") || r.detail.Contains("BRABO"))) Earn("darce", news);
                if (r.method == FightMethod.Submission && r.detail != null)
                {
                    var subs = new HashSet<string>(PlayerPrefs.GetString(SubsKey, "").Split('|'));
                    subs.Remove("");
                    if (subs.Add(r.detail)) PlayerPrefs.SetString(SubsKey, string.Join("|", subs));
                    if (subs.Count >= 3) Earn("subs3", news);
                }
                var e = Earned();
                if (e.Contains("ko") && e.Contains("sub") && e.Contains("decision")) Earn("all_ways", news);
            }
            if (me.stats.flashDowns > 0 || won && r.method == FightMethod.KO && them.knockdownsTotal == 0 && r.detail != null && r.detail.Contains("FLASH")) Earn("flash", news);
            if (me.stats.specialsLanded > 0) Earn("showtime", news);
            if (me.stats.counters >= 5) Earn("counters", news);
            if (me.stats.blocked + me.stats.evaded >= 20) Earn("wall", news);
            if (me.stats.legsGone > 0) Earn("leg", news);
            if (me.stats.takedowns >= 3) Earn("wrestler", news);
            if (me.stats.bestCombo >= 4) Earn("combo", news);
            if (calfLanded >= 5) Earn("calf", news);
            string chaseLine = ChaseDone(won, r, news);
            var sb = new StringBuilder(chaseLine);
            if (news.Count > 0) { if (sb.Length > 0) sb.Append("   ·   "); sb.Append("TROPHY: ").Append(string.Join(", ", news)); }
            return sb.ToString();
        }
        int calfLanded;
        void CountChaseEvent(FightEvent e)
        {
            if (e.attacker == 0 && e.type == FightEventType.Hit && e.move != null && e.move.id == "calf_kick") calfLanded++;
        }

        // ------------------------------------------------------------ the daily challenge
        const string DailyDoneKey = "octagon.daily.done", DailyStreakKey = "octagon.daily.streak";
        static int Today { get { var d = System.DateTime.Now; return d.Year * 10000 + d.Month * 100 + d.Day; } }
        static int Yesterday { get { var d = System.DateTime.Now.AddDays(-1); return d.Year * 10000 + d.Month * 100 + d.Day; } }
        static readonly string[] DailyGoals = { "WIN", "WIN BY KNOCKOUT", "WIN BY SUBMISSION", "WIN INSIDE TWO ROUNDS", "WIN WITHOUT BEING KNOCKED DOWN", "WIN ON THE CARDS" };
        struct Daily { public int a, b, goal, rules; public Difficulty cpu; }
        Daily DailyFor(int date)
        {
            var rnd = new System.Random(date * 7919 + 16);
            int n = roster.Count;
            int a = roster[rnd.Next(n)], b = a;
            for (int k = 0; k < 20 && b == a; k++) b = roster[rnd.Next(n)];
            if (b == a) b = roster[(roster.IndexOf(a) + 1) % n];
            int goal = rnd.Next(DailyGoals.Length), rules = rnd.Next(5) == 0 ? 1 : rnd.Next(6) == 0 ? 2 : 0; // now and then KO MODE or STAND & BANG
            if (rules == 2 && goal == 2) goal = 1; // no holds standing and banging
            if (rules == 1 && goal == 5) goal = 0; // nor decisions with one-shot knockouts
            return new Daily { a = a, b = b, goal = goal, rules = rules, cpu = rnd.Next(3) == 0 ? Difficulty.Hard : Difficulty.Normal };
        }
        static bool DailyDone => PlayerPrefs.GetInt(DailyDoneKey, 0) == Today;
        static int DailyStreak => PlayerPrefs.GetInt(DailyDoneKey, 0) >= Yesterday ? PlayerPrefs.GetInt(DailyStreakKey, 0) : 0;
        static readonly string[] RulesWords = { "", "KO MODE · ", "STAND & BANG · " };
        string DailyLine(Daily d) => Data.fighters[d.a].name + " vs " + Data.fighters[d.b].name + " · " + RulesWords[d.rules] + "CPU " + d.cpu.ToString().ToUpperInvariant() + "\nGOAL: " + DailyGoals[d.goal];

        void StartDaily()
        {
            var d = DailyFor(Today);
            Remember();
            pIdx = d.a; cIdx = d.b; titleFight = false; modeIdx = 0;
            chaseOpen = false;
            EnterFrontEnd("vs");
            chase = ChaseKind.Daily;
            RefreshMenu();
        }

        bool DailyMet(Daily d, bool won, FightResult r, FighterState me)
        {
            if (!won) return false;
            switch (d.goal)
            {
                case 1: return r.method == FightMethod.KO || r.method == FightMethod.TKO;
                case 2: return r.method == FightMethod.Submission;
                case 3: return r.round <= 2 && r.method != FightMethod.Decision;
                case 4: return me.knockdownsTotal == 0;
                case 5: return r.method == FightMethod.Decision;
                default: return true;
            }
        }

        // ------------------------------------------------------------ the Grand Prix
        const string GpKey = "octagon.gp", GpWinsKey = "octagon.gp.wins";
        /// <summary>The bracket: eight places in Data.fighters (the player is the first), the stage (0 quarter-finals, 1 semi-finals, 2 the
        /// final, 3 won, -1 out), and who is still in.</summary>
        sealed class Gp { public List<string> ids = new List<string>(); public int stage; public List<string> alive = new List<string>(); public int seed; }
        Gp gp;
        static readonly string[] GpStages = { "QUARTER-FINAL", "SEMI-FINAL", "FINAL" };

        Gp LoadGp()
        {
            var s = PlayerPrefs.GetString(GpKey, "");
            var p = s.Split('|');
            if (p.Length < 4) return null;
            var g = new Gp();
            if (!int.TryParse(p[0], out g.stage) || !int.TryParse(p[3], out g.seed)) return null;
            g.ids.AddRange(p[1].Split(',')); g.alive.AddRange(p[2].Split(','));
            if (g.ids.Count != 8) return null;
            foreach (var id in g.ids) if (PlaceOf(id) < 0) return null; // a fighter that has left the roster (a legend no longer signed)
            return g;
        }
        void SaveGp() { if (gp != null) PlayerPrefs.SetString(GpKey, gp.stage + "|" + string.Join(",", gp.ids) + "|" + string.Join(",", gp.alive) + "|" + gp.seed); }

        void NewGp()
        {
            gp = new Gp { seed = Random.Range(1, int.MaxValue) };
            var pool = new List<int>(roster);
            pool.Remove(pIdx);
            var rnd = new System.Random(gp.seed);
            gp.ids.Add(Data.fighters[pIdx].id);
            while (gp.ids.Count < 8 && pool.Count > 0) { int k = rnd.Next(pool.Count); gp.ids.Add(Data.fighters[pool[k]].id); pool.RemoveAt(k); }
            while (gp.ids.Count < 8) gp.ids.Add(Data.fighters[roster[rnd.Next(roster.Count)]].id); // a small roster: some fight twice
            gp.alive.AddRange(gp.ids);
            gp.stage = 0;
            SaveGp();
        }

        /// <summary>The one the player meets in this stage (the other half of the pair in the bracket).</summary>
        string GpOpponent()
        {
            if (gp == null || gp.stage < 0 || gp.stage > 2) return null;
            return gp.alive.Count > 1 ? gp.alive[1] : null;
        }

        void StartGpBout()
        {
            gp ??= LoadGp();
            if (gp == null || gp.stage < 0 || gp.stage > 2) NewGp();
            string op = GpOpponent();
            if (op == null) { NewGp(); op = GpOpponent(); }
            Remember();
            pIdx = PlaceOf(gp.alive[0]); cIdx = PlaceOf(op);
            titleFight = gp.stage == 2; modeIdx = 0;
            chaseOpen = false;
            EnterFrontEnd("vs");
            chase = ChaseKind.GrandPrix;
            RefreshMenu();
        }

        /// <summary>The bouts the player is not in, settled off screen: the better fighter on paper wins more often.</summary>
        string Settle(string a, string b, System.Random rnd)
        {
            float R(string id) { var d = Data.fighters[PlaceOf(id)]; return d.power + d.speed + d.chin + d.cardio; }
            float ra = R(a), rb = R(b);
            return rnd.NextDouble() < ra / (ra + rb) ? a : b;
        }

        string GpAfter(bool won, List<string> news)
        {
            if (gp == null) return "";
            string stage = GpStages[Mathf.Clamp(gp.stage, 0, 2)];
            if (!won)
            {
                int was = gp.stage; gp.stage = -1; SaveGp();
                return "GRAND PRIX: OUT IN THE " + GpStages[Mathf.Clamp(was, 0, 2)];
            }
            var rnd = new System.Random(gp.seed + gp.stage * 101);
            var next = new List<string> { gp.alive[0] };
            for (int k = 2; k + 1 < gp.alive.Count; k += 2) next.Add(Settle(gp.alive[k], gp.alive[k + 1], rnd));
            gp.alive = next;
            gp.stage++;
            if (gp.stage == 2) Earn("gp_final", news);
            if (gp.stage >= 3)
            {
                PlayerPrefs.SetInt(GpWinsKey, PlayerPrefs.GetInt(GpWinsKey, 0) + 1);
                Earn("gp", news);
                SaveGp();
                return "GRAND PRIX CHAMPION!";
            }
            SaveGp();
            return "GRAND PRIX: " + stage + " WON · NEXT, THE " + GpStages[gp.stage] + " vs " + Data.fighters[PlaceOf(gp.alive[1])].name;
        }

        string GpBracket()
        {
            gp ??= LoadGp();
            var sb = new StringBuilder();
            int wins = PlayerPrefs.GetInt(GpWinsKey, 0);
            if (gp == null || gp.stage == 3 || gp.stage < 0)
            {
                sb.Append(gp == null ? "Eight fighters, three fights in a row: the quarter-final, the semi-final and a five-round final for the belt. Lose once and you are out.\n\n"
                                     : gp.stage == 3 ? "<color=#ffd27a>Last time you won it.</color>\n\n" : "<color=#ff8a80>Last time you were knocked out of it.</color>\n\n");
                sb.Append("You enter with the fighter picked in FIGHTER SELECT: ").Append(Data.fighters[pIdx].name).Append(".");
                if (wins > 0) sb.Append("\n\nGRAND PRIX WON: ").Append(wins);
                return sb.ToString();
            }
            sb.Append("<b>").Append(GpStages[gp.stage]).Append("</b>   (you: ").Append(Data.fighters[PlaceOf(gp.alive[0])].name).Append(")\n");
            for (int k = 0; k + 1 < gp.alive.Count; k += 2)
                sb.Append(k == 0 ? "<color=#ffd27a>" : "").Append(Data.fighters[PlaceOf(gp.alive[k])].name).Append("  vs  ").Append(Data.fighters[PlaceOf(gp.alive[k + 1])].name).Append(k == 0 ? "</color>" : "").Append('\n');
            sb.Append("\nIn the field: ");
            for (int k = 0; k < gp.ids.Count; k++) sb.Append(k > 0 ? ", " : "").Append(gp.alive.Contains(gp.ids[k]) ? "" : "<color=#7b8494>").Append(Data.fighters[PlaceOf(gp.ids[k])].name).Append(gp.alive.Contains(gp.ids[k]) ? "" : "</color>");
            if (wins > 0) sb.Append("\n\nGRAND PRIX WON: ").Append(wins);
            sb.Append("\n\n<color=#9fb0c8>").Append(hud.Device == PromptDevice.Touch ? "Tap GRAND PRIX again to fight." : "CONFIRM to fight.").Append("</color>");
            return sb.ToString();
        }

        // ------------------------------------------------------------ both
        /// <summary>The player's own picks come back after a challenge (it chose the fighters).</summary>
        void Remember() { if (picksP < 0) { picksP = pIdx; picksC = cIdx; } }
        void PutPicksBack() { if (picksP >= 0) { pIdx = picksP; cIdx = picksC; picksP = picksC = -1; } }

        /// <summary>The challenge's own rules, over what MakeConfig made from the menu.</summary>
        void ChaseConfig(FightConfig c)
        {
            if (chase == ChaseKind.Daily)
            {
                var d = DailyFor(Today);
                c.difficulty = d.cpu; c.rounds = 3; c.koMode = d.rules == 1; c.standAndBang = d.rules == 2;
            }
            else if (chase == ChaseKind.GrandPrix && gp != null)
            {
                c.rounds = gp.stage == 2 ? 5 : 3; c.koMode = c.standAndBang = false;
            }
        }

        /// <summary>At the result: what the challenge made of it. The challenge is over (a rematch is an ordinary fight).</summary>
        string ChaseDone(bool won, FightResult r, List<string> news)
        {
            var kind = chase; chase = ChaseKind.None;
            if (kind == ChaseKind.Daily)
            {
                var d = DailyFor(Today);
                if (!DailyMet(d, won, r, Sim.f[0])) return "DAILY CHALLENGE: NOT THIS TIME (" + DailyGoals[d.goal] + ")";
                if (DailyDone) return "DAILY CHALLENGE: ALREADY DONE TODAY";
                int streak = DailyStreak + 1;
                PlayerPrefs.SetInt(DailyDoneKey, Today); PlayerPrefs.SetInt(DailyStreakKey, streak);
                Earn("daily", news);
                if (streak >= 3) Earn("streak", news);
                return "DAILY CHALLENGE DONE · " + streak + " DAY" + (streak == 1 ? "" : "S") + " IN A ROW";
            }
            if (kind == ChaseKind.GrandPrix)
            {
                string line = GpAfter(won, news);
                gpNext = gp != null && gp.stage >= 0 && gp.stage <= 2;
                return line;
            }
            return "";
        }
        bool gpNext;

        /// <summary>The main menu's CHALLENGES panel.</summary>
        void RefreshChase()
        {
            if (!chaseOpen) { hud.SetChase(false, "", "", "", ""); return; }
            gp ??= LoadGp();
            var d = DailyFor(Today);
            string daily = DailyDone ? "DAILY CHALLENGE  ✓" : "DAILY CHALLENGE";
            bool inGp = gp != null && gp.stage >= 0 && gp.stage <= 2;
            string gpLabel = inGp ? "GRAND PRIX: " + GpStages[gp.stage] : "GRAND PRIX: ENTER";
            var e = Earned();
            string trophies = "TROPHIES  " + e.Count + " / " + Trophies.Length;
            var body = new StringBuilder();
            if (trophiesShown)
            {
                foreach (var t in Trophies)
                    body.Append(e.Contains(t.id) ? "<color=#ffd27a>★ " + t.name + "</color>" : "<color=#7b8494>☆ " + t.name + "</color>").Append("  <size=13>").Append(t.how).Append("</size>\n");
            }
            else if (chaseRow == 1) body.Append(GpBracket());
            else
            {
                body.Append("<b>TODAY</b>  ").Append(DailyLine(d)).Append("\n\n");
                int streak = DailyStreak;
                body.Append(DailyDone ? "Done for today. A new one tomorrow." : "Tap DAILY CHALLENGE to fight it.");
                if (streak > 0) body.Append("\nSTREAK: ").Append(streak).Append(streak == 1 ? " DAY" : " DAYS");
                body.Append("\n\nGRAND PRIX: ").Append(inGp ? GpStages[gp.stage] + " next" : "eight fighters, three fights, one belt");
            }
            hud.SetChase(true, daily, gpLabel, trophies, body.ToString(), hud.Device == PromptDevice.Touch ? -1 : chaseRow);
        }

        bool ChaseAction(string id)
        {
            switch (id)
            {
                case "chase": chaseOpen = !chaseOpen; settingsOpen = false; trophiesShown = false; chaseRow = 0; RefreshMenu(); return true;
                case "daily": StartDaily(); return true;
                case "gp": // the first tap shows the bracket, the second fights (with keys the focus is on it already)
                    if (chaseRow == 1 && !trophiesShown) StartGpBout();
                    else { chaseRow = 1; trophiesShown = false; RefreshMenu(); }
                    return true;
                case "trophies": trophiesShown = !trophiesShown; chaseRow = 2; RefreshMenu(); return true;
                case "gp-next": StartGpBout(); return true;
                case "chase-menu": EnterFrontEnd("main"); chaseOpen = true; RefreshMenu(); return true;
                case "photo": BeginPhoto(); return true;
                case "photo-snap": if (photo && !snapping) StartCoroutine(Snap()); return true;
                case "photo-done": EndPhoto(); return true;
            }
            return false;
        }

        /// <summary>Keyboard and gamepad on the panel: up and down, confirm, back.</summary>
        void ChaseNav(int dy, bool confirm, bool back)
        {
            if (back) { chaseOpen = false; RefreshMenu(); return; }
            if (dy != 0) { chaseRow = (chaseRow - dy + 4) % 4; trophiesShown = chaseRow == 2 && trophiesShown; RefreshMenu(); }
            if (confirm) OnHudAction(chaseRow == 0 ? "daily" : chaseRow == 1 ? "gp" : chaseRow == 2 ? "trophies" : "chase");
        }

        // ------------------------------------------------------------ photo mode
        bool photo, snapping;
        float photoYaw, photoPitch = 12f, photoDist = 3.6f;
        Vector2 photoLast; float photoPinch = -1f;
        Vector3 photoAt;

        void BeginPhoto()
        {
            if (state != AppState.Paused || Sim == null) return;
            photo = true;
            photoAt = (Sim.f[0].pos + Sim.f[1].pos) * .5f + Vector3.up * 1.0f;
            var flat = cam.transform.position - photoAt; flat.y = 0f;
            photoYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            photoDist = Mathf.Clamp((cam.transform.position - photoAt).magnitude, 1.4f, 7f);
            photoPitch = 10f;
            hud.ShowPhoto(true, PhotoHintText());
        }

        string PhotoHintText() => hud.Device == PromptDevice.Touch ? "PHOTO MODE · drag to move round · pinch to come closer" :
            hud.Device == PromptDevice.Gamepad ? "PHOTO MODE · left stick to move round · triggers to come closer" : "PHOTO MODE · drag with the mouse · wheel to come closer";

        void EndPhoto()
        {
            if (!photo) return;
            photo = false;
            hud.ShowPhoto(false, "");
            if (state == AppState.Paused) { hud.ShowScreen("pause"); RefreshPause(); }
        }

        /// <summary>Every frame of photo mode: the camera where the finger (the mouse, the stick) takes it, round the middle of the two.</summary>
        void UpdatePhoto(float dt)
        {
            var ts = Touchscreen.current; int fingers = 0; Vector2 p0 = default, p1 = default;
            if (ts != null) foreach (var t in ts.touches) { if (!t.press.isPressed) continue; if (fingers == 0) p0 = t.position.ReadValue(); else if (fingers == 1) p1 = t.position.ReadValue(); fingers++; }
            var m = Mouse.current;
            if (fingers == 0 && m != null && m.leftButton.isPressed) { fingers = 1; p0 = m.position.ReadValue(); }
            float scale = 180f / Mathf.Max(400f, Screen.height);
            if (fingers == 1)
            {
                if (photoLast.x > -1e5f) { var d = p0 - photoLast; photoYaw += d.x * scale; photoPitch = Mathf.Clamp(photoPitch - d.y * scale * .6f, -8f, 70f); }
                photoLast = p0; photoPinch = -1f;
            }
            else if (fingers >= 2)
            {
                float span = (p1 - p0).magnitude;
                if (photoPinch > 0f) photoDist = Mathf.Clamp(photoDist * photoPinch / Mathf.Max(1f, span), 1.2f, 7.5f);
                photoPinch = span; photoLast = new Vector2(-1e6f, 0);
            }
            else { photoLast = new Vector2(-1e6f, 0); photoPinch = -1f; }
            if (m != null) { float wheel = m.scroll.ReadValue().y; if (Mathf.Abs(wheel) > .01f) photoDist = Mathf.Clamp(photoDist * (wheel > 0 ? .92f : 1.08f), 1.2f, 7.5f); }
            var pad = Gamepad.current;
            if (pad != null)
            {
                var s = pad.leftStick.ReadValue();
                photoYaw += s.x * 90f * dt; photoPitch = Mathf.Clamp(photoPitch + s.y * 50f * dt, -8f, 70f);
                photoDist = Mathf.Clamp(photoDist + (pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue()) * 3f * dt, 1.2f, 7.5f);
                if (pad.buttonSouth.wasPressedThisFrame && !snapping) StartCoroutine(Snap());
                if (pad.buttonEast.wasPressedThisFrame) { EndPhoto(); return; }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { EndPhoto(); return; }
            var rot = Quaternion.Euler(photoPitch, photoYaw + 180f, 0f);
            var at = photoAt + rot * new Vector3(0, 0, -photoDist);
            at.y = Mathf.Max(.15f, at.y);
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(photoAt - at, Vector3.up));
        }

        IEnumerator Snap()
        {
            snapping = true;
            hud.PhotoChrome(false);
            yield return new WaitForEndOfFrame();
            Texture2D shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                Directory.CreateDirectory(KoClip.Folder);
                string path = Path.Combine(KoClip.Folder, "octagon_photo_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                LastPhoto = path;
                if (KoClip.CanShare) { KoClip.Share(new[] { path }, "Your Octagon Clash photo"); hud.PhotoHint("SAVED · share or keep it"); }
                else hud.PhotoHint("SAVED: " + path);
            }
            catch (System.Exception e) { hud.PhotoHint("COULD NOT SAVE THE PICTURE"); Debug.LogWarning("Octagon: photo mode: " + e.Message); }
            finally { if (shot != null) Destroy(shot); }
            hud.PhotoChrome(true);
            snapping = false;
        }
        /// <summary>Tests: where the last picture went.</summary>
        public string LastPhoto { get; private set; }
        public bool DebugPhoto => photo;
        /// <summary>Tests: what the last results screen said of trophies and challenges; the challenge in hand; the daily's pairing.</summary>
        public string DebugChased { get; private set; } = "";
        public string DebugChase => chase.ToString();
        public string DebugDaily(int date) { var d = DailyFor(date); return Data.fighters[d.a].id + "|" + Data.fighters[d.b].id + "|" + d.goal + "|" + d.rules + "|" + d.cpu; }
        public string DebugGpLine => gp == null ? "" : gp.stage + ":" + string.Join(",", gp.alive);
        public string DebugChaseBody => hud.ChaseBody;
    }
}
