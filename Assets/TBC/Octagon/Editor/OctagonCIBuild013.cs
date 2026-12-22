using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 013: Career 2.0

        static CareerEngine ProCareer013(CombatData data, int seed, string style = "boxer")
        {
            var c = CareerEngine.Create(TestSpec(style), seed, data.fighters);
            var S = c.S;
            S.phase = CareerPhase.Pro; S.pendingEvent = ""; S.hasFight = false; S.offers.Clear(); S.restWeeks = 99;
            if (!S.ranking.Contains(CareerEngine.MeId)) S.ranking.Insert(10, CareerEngine.MeId);
            return c;
        }

        static CareerOffer Offer013(CareerEngine c, string oppId, bool title) =>
            (CareerOffer)typeof(CareerEngine).GetMethod("OfferAgainst", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { oppId, title });

        static CareerEngine Clone013(CareerEngine c) => new CareerEngine(JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(c.S)));

        /// <summary>The news a week brought (the feed is newest first).</summary>
        static List<string> Week013(CareerEngine c)
        {
            string top = c.S.news.Count > 0 ? c.S.news[0] : null;
            c.S.pendingEvent = "";
            c.EndWeek();
            var fresh = new List<string>();
            foreach (var line in c.S.news) { if (line == top) break; fresh.Add(line); }
            return fresh;
        }

        /// <summary>Build 013 career rules, without the director (they run with the career tests): the moves learned in camp, the face that
        /// heals over the weeks, rivals and their callouts, the press conference and the weigh-in, title defenses, the record book, the Hall
        /// of Fame, and a save from Build 012.</summary>
        static void CareerRules013(CombatData data)
        {
            int fk = MoveBook.IndexOf("flying_knee"), sp = MoveBook.IndexOf("superman_punch"), tri = MoveBook.IndexOf("triangle");

            // ---- moves: a new career knows its style's move; the rest are learned in camp
            {
                var styles = new[] { "boxer", "muaythai", "wrestler", "balanced" };
                var fresh = styles.Select(st => CareerEngine.Create(TestSpec(st), 31, data.fighters)).ToList();
                bool one = fresh.All(c => c.S.me.moves.Length == MoveBook.Count && c.S.me.moves.Count(v => v > 0) == 1 && c.MoveLevel(MoveBook.IndexOf(CareerEngine.Starter(c.S.me.style))) == 1);
                Check(one, "career moves (Build 013): a new career knows one move, its style's own at LV 1 (" + string.Join("; ", fresh.Select(c => c.S.me.style + ": " + c.MovesLine(c.S.me))) + ")");

                var c1 = CareerEngine.Create(TestSpec("boxer"), 32, data.fighters);
                c1.S.me.a[(int)CareerAttr.Kicking] = 40;
                bool locked = !c1.CanLearn(fk, out string why) && why.Contains(CareerEngine.Needs(MoveBook.All[fk], 1).ToString());
                c1.S.me.a[(int)CareerAttr.Kicking] = 60;
                int lessons = 0;
                while (c1.MoveLevel(fk) == 0 && lessons < 10) { c1.S.energy = 3; c1.Learn(fk); lessons++; }
                bool learned = c1.MoveLevel(fk) == 1 && lessons >= 2 && lessons <= 5 && c1.S.news.Any(n => n.Contains("Learned the flying knee"));
                Check(locked && learned, $"career moves (Build 013): the flying knee needs kicking {CareerEngine.Needs(MoveBook.All[fk], 1)} (\"{why}\"), then {lessons} quick lessons learn it");

                var q = CareerEngine.Create(TestSpec("boxer"), 33, data.fighters); var p = CareerEngine.Create(TestSpec("boxer"), 33, data.fighters);
                q.S.me.a[(int)CareerAttr.Punching] = p.S.me.a[(int)CareerAttr.Punching] = 70;
                q.Learn(sp); p.Learn(sp, 1.2f);
                Check(p.S.moveXp[sp] > q.S.moveXp[sp] * 1.6f && q.S.energy == 2 && q.S.fatigue > 0,
                    $"career moves (Build 013): a great played lesson is worth about twice a quick one ({p.S.moveXp[sp]:0} vs {q.S.moveXp[sp]:0} XP); a lesson uses one of the week's sessions");

                var fw = CareerEngine.Create(TestSpec("boxer"), 34, data.fighters);
                fw.S.hasFight = true; fw.S.campLeft = 0;
                fw.S.me.a[(int)CareerAttr.Punching] = 70; fw.S.energy = 3; fw.S.injuryWeeks = 0;
                bool fwLearn = fw.CanLearn(sp, out string fwWhy);
                Check(fw.FightWeek && !fwLearn && fwWhy.ToLowerInvariant().Contains("fight week"), "career moves (Build 013): no lessons in fight week (" + fwWhy + ")");

                // everybody else has a set of their own: always the same for the same fighter, and the career's dice are not touched
                var opp = c1.S.world.First(w => w.id != CareerEngine.MeId && w.style == "wrestler");
                string before = JsonUtility.ToJson(c1.S);
                var d1 = c1.ToDef(opp, "career_opp", data, true).moveLevels; var d2 = CareerEngine.Derived(opp);
                bool untouched = before == JsonUtility.ToJson(c1.S);
                var mine = c1.ToDef(c1.S.me, "career_me", data, true).moveLevels;
                int knows = 0, wr = 0, wrSubs = 0, bx = 0, bxSubs = 0;
                foreach (var w in c1.S.world)
                {
                    var lv = CareerEngine.Derived(w);
                    if (lv.Any(v => v > 0)) knows++;
                    int subs = Enumerable.Range(0, MoveBook.Count).Count(i => MoveBook.All[i].hold && lv[i] > 0);
                    if (w.style == "wrestler") { wr++; wrSubs += subs; } else if (w.style == "boxer") { bx++; bxSubs += subs; }
                }
                bool grapplers = wr == 0 || bx == 0 || wrSubs * bx >= bxSubs * wr;
                Check(d1.SequenceEqual(d2) && untouched && mine.SequenceEqual(c1.S.me.moves) && knows > 0 && grapplers,
                    $"career moves (Build 013): the others' moves come from their style and skills, the same every time, without a roll of the career's dice ({knows} of {c1.S.world.Count} know some; " +
                    $"submissions: {wrSubs} for {wr} wrestlers, {bxSubs} for {bx} boxers; {opp.FullName}: {c1.MovesLine(opp)})");

                // a save from Build 012 keeps the moves its skills are good enough for
                var old = JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(c1.S));
                old.version = 2; old.me.moves = new int[0]; old.moveXp = new float[MoveBook.Count]; old.wounds = new CareerWounds(); old.history = new List<CareerBout>();
                old.aux = 1; old.recordHolder = ""; old.recordDefenses = 0; old.me.wins = 7; old.me.losses = 2; old.me.draws = 0;
                old.me.a[(int)CareerAttr.Kicking] = 60; old.me.a[(int)CareerAttr.Submissions] = 40;
                File.WriteAllText(CareerEngine.SavePath, JsonUtility.ToJson(old));
                var m = CareerEngine.Load();
                bool v3 = m != null && m.S.version == 3 && m.MoveLevel(fk) == 1 && m.MoveLevel(tri) == 0 && m.MoveLevel(sp) == 1 && !string.IsNullOrEmpty(m.S.recordHolder)
                          && m.S.recordDefenses >= 4 && m.S.history != null && m.S.wounds != null && m.StartFace() == null && m.S.aux != 1
                          && m.RecordText().Contains("9 earlier fights are not in the book");
                Check(v3, $"career save (Build 013): a Build 012 save loads as version {m?.S.version} with the moves its skills allow ({m?.MovesLine(m.S.me)}), a clean face and an empty record book that says the 9 fights of its 7-2 record are not in it");
                CareerEngine.DeleteSave();
            }

            // ---- the face: carried out of a fight, healing week by week, scars that stay
            {
                var c = ProCareer013(data, 41);
                var end = new FaceDamage();
                end.zone[FaceDamage.EyeL] = .9f; end.zone[FaceDamage.Nose] = .5f; end.cut[FaceDamage.BrowL] = .4f; end.cutsOpened = 1;
                c.CarryFace(end);
                var w = c.S.wounds; var start = c.StartFace();
                bool carried = w.cut[FaceDamage.BrowL] >= .69f && w.scar[FaceDamage.BrowL] > .1f && w.zone[FaceDamage.EyeL] >= .89f && w.cuts == 1
                               && start != null && start.fragile[FaceDamage.BrowL] > .9f && start.zone[FaceDamage.EyeL] > .89f && start.cut[FaceDamage.BrowL] == 0f;
                int weeks0 = c.HealWeeks, cutWeeks0 = c.CutWeeks; string doc = c.DoctorFor(2); var lines0 = c.WoundLines();
                var rec = Clone013(c); float cut0 = rec.S.wounds.cut[FaceDamage.BrowL]; rec.Train(CareerSession.Recovery);
                bool iced = rec.S.wounds.cut[FaceDamage.BrowL] < cut0 - .05f;
                for (int k = 0; k < 6; k++) Week013(c);
                var after = c.StartFace();
                bool healed = c.HealWeeks == 0 && w.cut[FaceDamage.BrowL] == 0f && w.scar[FaceDamage.BrowL] > .1f && c.S.news.Any(n => n.Contains("has healed"))
                              && after != null && after.fragile[FaceDamage.BrowL] == 0f && after.scar[FaceDamage.BrowL] > .1f && after.zone[FaceDamage.EyeL] == 0f;
                Check(carried && weeks0 == 5 && cutWeeks0 == 5 && doc.Length > 0 && iced && healed,
                    $"career face (Build 013): a cut is stitched ({cutWeeks0} weeks), the face takes {weeks0} weeks, RECOVERY speeds it up ({iced}), the doctor warns about a fight in 2 weeks (\"{doc}\"); " +
                    $"six weeks later it has healed and left scar tissue ({string.Join(" | ", lines0)})");

                var sim = ProCareer013(data, 42); string oppId = sim.S.ranking[3];
                sim.S.hasFight = true; sim.S.fight = Offer013(sim, oppId, false); sim.S.campLeft = 0;
                sim.ApplyResult(new CareerOutcome { winner = 1, method = FightMethod.KO, round = 2, time = 100, played = false });
                Check(sim.S.wounds.zone.Max() > .2f && sim.HealWeeks > 0, $"career face (Build 013): a simulated loss leaves its marks too ({sim.WoundSummary()})");
            }

            // ---- rivals: made by a loss, callouts in the news, the rematch, settled by a win
            {
                var c = ProCareer013(data, 51);
                string oppId = c.S.ranking[5]; var opp = c.Find(oppId);
                c.S.hasFight = true; c.S.fight = Offer013(c, oppId, false); c.S.campLeft = 0;
                c.ApplyResult(new CareerOutcome { winner = 1, method = FightMethod.Decision, round = 3, time = 300, played = false });
                bool made = c.S.rival == oppId && c.S.rivalHeat >= 54f && c.S.rivalLosses == 1;
                int calls = 0; float lo = 100f, hi = 0f;
                for (int k = 0; k < 30; k++)
                {
                    c.S.restWeeks = 99; c.S.hasFight = false; c.S.offers.Clear();
                    calls += Week013(c).Count(n => n.Contains(opp.FullName));
                    lo = Mathf.Min(lo, c.S.rivalHeat); hi = Mathf.Max(hi, c.S.rivalHeat);
                }
                int rng = c.S.rng;
                var ro = Offer013(c, oppId, false);
                c.S.rng = rng; string keep = c.S.rival; c.S.rival = "";
                var plain = Offer013(c, oppId, false);
                c.S.rival = keep; c.S.rng = rng;
                bool rematch = ro.rival && ro.rematch && ro.billing.StartsWith("THE REMATCH") && ro.purse > plain.purse && !plain.rival;
                c.S.hasFight = true; c.S.fight = ro; c.S.campLeft = 0;
                int fans = c.S.followers;
                c.ApplyResult(new CareerOutcome { winner = 0, method = FightMethod.KO, round = 1, time = 40, played = false });
                bool settled = c.S.rival == "" && c.S.followers > fans && c.S.news.Any(n => n.Contains("Settled the rivalry"));
                Check(made && calls >= 2 && lo >= 10f && hi <= 100f && rematch && settled,
                    $"career rivals (Build 013): a loss makes {opp.FullName} a rival, {calls} callouts in 30 weeks (heat {lo:0} to {hi:0}), \"{ro.billing}\" pays {ro.purse:N0} instead of {plain.purse:N0}, a win settles it");
            }

            // ---- fight week of a big fight: the press conference and the weigh-in
            {
                var c = ProCareer013(data, 61);
                c.S.ranking.Remove(CareerEngine.MeId); c.S.ranking.Insert(1, CareerEngine.MeId);
                string champ = c.S.ranking[0];
                c.S.hasFight = true; c.S.fight = Offer013(c, champ, true); c.S.campLeft = 0; c.S.weightGap = 0f; c.S.energy = 3; c.S.money = 5000;
                bool due = c.BigFight && c.PressDue;
                string quote = c.PressQuote();
                StyleDef Opp(CareerEngine e) { e.RegisterForFight(data, "ci13_me", "ci13_opp"); return data.Fighter("ci13_opp").Style; }
                float Cardio(CareerEngine e) { e.RegisterForFight(data, "ci13_me", "ci13_opp"); return data.Fighter("ci13_opp").cardio; }
                var none = Opp(Clone013(c)); float aggN = none.aggression, ctrN = none.counterBias, cardN = Cardio(Clone013(c));
                var respect = Clone013(c); respect.Press(CareerEngine.Respect); var r = Opp(respect); float aggR = r.aggression, ctrR = r.counterBias;
                var walk = Clone013(c); int money = walk.S.money; walk.Press(CareerEngine.WalkOff); float cardW = Cardio(walk); float aggW = Opp(walk).aggression;
                float hype0 = c.S.hype;
                string line = c.Press(CareerEngine.TrashTalk);
                var t = Opp(c); float aggT = t.aggression, ctrT = t.counterBias;
                bool trash = c.S.hype >= Mathf.Min(100f, hype0 + 10f) - .01f && c.S.fight.approach == CareerEngine.TrashTalk && !c.PressDue && c.S.rival == champ;
                bool counters = ctrN > 0f ? ctrT < ctrN : ctrT == 0f;
                Check(due && quote.Length > 10 && !quote.Contains("{") && trash && aggT >= aggN && counters && aggR < aggN && ctrR >= ctrN && aggW < aggN && cardW < cardN && walk.S.money == money - 1000,
                    $"career fight week (Build 013): a title fight has a press conference (\"{quote}\"); trash talk: hype +10, a rival, they come out FIRED UP (aggression {aggN:0.00} to {aggT:0.00}, counters {ctrN:0.00} to {ctrT:0.00}); " +
                    $"respect: COMPOSED (aggression {aggR:0.00}, counters {ctrR:0.00}); walking off: a $1,000 fine, RATTLED (cardio {cardN:0.00} to {cardW:0.00}) — \"{line}\"");

                var wi = Clone013(c); wi.S.energy = 3;
                string l1 = wi.WeighIn(); int news = wi.S.news.Count; string l2 = wi.WeighIn();
                bool canCut = wi.CanTrain(CareerSession.WeightCut, out string cutWhy);
                bool once = wi.S.fight.weighed && l1 == l2 && wi.S.news.Count == news && !wi.S.missedWeight && wi.S.fight.myWeight <= wi.LimitLbs && wi.S.fight.myWeight > wi.LimitLbs - 1f
                            && !canCut && cutWhy.Contains("weighed");
                var miss = Clone013(c); miss.S.weightGap = 2f; string l3 = miss.WeighIn();
                bool missed = miss.S.missedWeight && l3.StartsWith("MISSED WEIGHT") && miss.S.fight.myWeight > miss.LimitLbs;
                Check(once && missed, $"career fight week (Build 013): the weigh-in happens once (\"{l1}\"), no weight cut after it (\"{cutWhy}\"), and over the limit it misses (\"{l3}\")");
            }

            // ---- title defenses, the division record, the record book
            {
                var c = ProCareer013(data, 71);
                var S = c.S;
                S.ranking.Remove(CareerEngine.MeId); S.ranking.Insert(0, CareerEngine.MeId);
                S.champion = true; S.titleWins = 1; S.reignStart = S.week; S.defenses = S.recordDefenses;
                string challenger = S.ranking[1];
                var o = Offer013(c, challenger, true);
                bool billed = o.title && o.billing.Contains("DEFENSE #" + (S.recordDefenses + 1));
                S.hasFight = true; S.fight = o; S.campLeft = 0; S.week += 30;
                int legacy0 = c.LegacyScore();
                c.ApplyResult(new CareerOutcome { winner = 0, method = FightMethod.KO, round = 1, time = 38, played = true, landed = 14, thrown = 20, knockdowns = 1 });
                var top = S.history.Count > 0 ? S.history[0] : null;
                bool broke = S.defenses == S.recordDefenses + 1 && S.recordBroken && S.news.Any(n => n.Contains("New division record")) && c.LegacyScore() >= legacy0 + 40 && c.ReignWeeks >= 30;
                bool booked = top != null && top.title && top.result == 1 && top.oppId == challenger && CareerEngine.BoutLine(top).StartsWith("W · KO R1 0:38");
                string text = c.RecordText();
                bool page = text.Contains("DIVISION RECORD") && text.Contains("Held by you") && text.Contains("Fastest finish");
                S.hasFight = true; S.fight = Offer013(c, S.ranking[1], true); S.campLeft = 0; S.week += 10;
                c.ApplyResult(new CareerOutcome { winner = 1, method = FightMethod.Decision, round = 5, time = 300, played = false });
                bool lost = !S.champion && S.longestReign >= 40 && S.history.Count == 2 && S.history[0].result == -1;
                c.Save(); var back = CareerEngine.Load();
                bool kept = back != null && JsonUtility.ToJson(back.S) == JsonUtility.ToJson(S);
                Check(billed && broke && booked && page && lost && kept,
                    $"career records (Build 013): \"{o.billing}\" passes {S.recordHolder}'s record of {S.recordDefenses} defenses (+40 legacy), the book has every fight ({(top != null ? CareerEngine.BoutLine(top) : "none")}), " +
                    $"losing the belt keeps the reign ({CareerEngine.Weeks(S.longestReign)}), and it all saves");
                CareerEngine.DeleteSave();
            }

            // ---- the Hall of Fame
            {
                CareerHall.DeleteAll();
                var a = ProCareer013(data, 81); a.S.me.wins = 30; a.S.me.finishes = 20; a.S.titleWins = 2; a.S.defenses = 3; a.S.followers = 2000000; a.Retire();
                var hallA = CareerHall.Add(a, out bool addedA); var again = CareerHall.Add(a, out bool addedAgain);
                var b = ProCareer013(data, 82); b.S.me.wins = 5; b.S.me.finishes = 1; b.Retire();
                var hallB = CareerHall.Add(b, out bool addedB);
                var none = CareerHall.Add(ProCareer013(data, 83), out _);
                var book = CareerHall.Read();
                bool ok = hallA != null && addedA && hallA.inducted && a.S.inducted && !addedAgain && again.id == hallA.id && hallB != null && addedB && !hallB.inducted && none == null
                          && book.careers.Count == 2 && book.careers[0].inducted && File.Exists(CareerHall.BookPath) && a.S.news.Any(n => n.Contains("Hall of Fame"));
                Check(ok, $"career Hall of Fame (Build 013): a retired career goes into the book once; {hallA?.name} (legacy {a.S.legacy}, two titles) is inducted, {hallB?.name} (legacy {b.S.legacy}) is not, a running career is not in it");
                CareerHall.DeleteAll();
            }
        }

        static void Corners013(FightSim sim)
        {
            sim.phase = FightPhase.Fighting; sim.events.Clear();
            sim.f[0].pos = new Vector3(-1.45f, 0, 0); sim.f[0].yaw = Mathf.PI / 2;
            sim.f[1].pos = new Vector3(1.45f, 0, 0); sim.f[1].yaw = -Mathf.PI / 2;
        }

        /// <summary>Build 013 in the fight itself: a fighter throws only the moves they have learned (the CPU too), a level changes how hard
        /// they land, a lesson counts the move it teaches, and a cut that has not healed opens again (labs: -labMoves rules013).</summary>
        static void RulesLab013(CombatData data)
        {
            string[] strikes = { "flying_knee", "superman_punch", "spinning_backfist", "shot_knee", "up_kick" };
            FighterDef Copy(FighterDef src, string id, int[] levels)
            {
                var d = JsonUtility.FromJson<FighterDef>(JsonUtility.ToJson(src)); d.id = id; d.moveLevels = levels;
                data.SetRuntimeFighter(d, src.Style);
                return d;
            }
            // roster fighters (and every fight outside the career) have every move at the standard level
            var roster = data.fighters.Where(f => !f.trainingPartner).ToArray();
            Check(roster.All(f => Enumerable.Range(0, MoveBook.Count).All(i => MoveBook.Level(f, i) == MoveBook.Standard)) && MoveBook.Power(1) < 1f && MoveBook.Power(3) > 1f
                  && MoveBook.Flash(1) < 1f && MoveBook.Flash(3) > 1f && MoveBook.Gold(1) < 1f && MoveBook.Gold(3) > 1f,
                "moves (Build 013): outside the career everyone has every move at LV 2; LV 1 hits softer and LV 3 harder, with fewer and more flash knockouts and a narrower and wider gold");

            // who has learned nothing throws none of it, in a whole fight against the CPU, from either corner
            int Unlearned(string style) { var f = roster.FirstOrDefault(x => x.style == style); return f != null ? Array.IndexOf(data.fighters, f) : 0; }
            var pairs = new[] { (data.fighters[Unlearned("muaythai")], data.fighters[Unlearned("wrestler")]), (data.fighters[Unlearned("wrestler")], data.fighters[Unlearned("balanced")]) };
            int bareThrown = 0, fullThrown = 0, bareHolds = 0, fullHolds = 0, fights = 0;
            var seen = new HashSet<string>();
            foreach (var (x, y) in pairs)
                for (int seed = 1; seed <= 4; seed++)
                {
                    bool swap = seed % 2 == 0;
                    var bare = Copy(x, "ci13_bare", new int[MoveBook.Count]);
                    var sim = new FightSim(data, new FightConfig { fighterA = swap ? y.id : bare.id, fighterB = swap ? bare.id : y.id, rounds = 3, roundSeconds = data.rules.roundSeconds, seed = 40 + seed, difficulty = Difficulty.Hard });
                    int me = swap ? 1 : 0;
                    var ba = new CpuBrain(0, Difficulty.Hard, seed * 3); var bb = new CpuBrain(1, Difficulty.Hard, seed * 3 + 1);
                    Corners013(sim);
                    var last = new[] { -1, -1 }; var held = new SubHold[2];
                    for (int t = 0; t < 60 * 60 * 16 && sim.phase != FightPhase.Over; t++)
                    {
                        sim.Tick(ba.Finalize(ba.Think(sim)), bb.Finalize(bb.Think(sim)));
                        ba.PostTick(sim); bb.PostTick(sim); sim.events.Clear();
                        for (int i = 0; i < 2; i++)
                        {
                            var s = sim.f[i];
                            if (s.move != null && s.moveInstance != last[i]) { last[i] = s.moveInstance; if (strikes.Contains(s.move.id)) { if (i == me) bareThrown++; else fullThrown++; seen.Add(s.move.id); } }
                            var o = sim.f[1 - i];
                            var h = o.holdBy == i ? o.hold : SubHold.None;
                            if (h != SubHold.None && h != held[i] && MoveBook.IndexOf(h) >= 0) { if (i == me) bareHolds++; else fullHolds++; seen.Add(h.ToString()); }
                            held[i] = h;
                        }
                    }
                    fights++;
                }
            Check(bareThrown == 0 && bareHolds == 0 && fullThrown + fullHolds > 0,
                $"moves (Build 013): in {fights} CPU fights a fighter who has learned nothing throws none of the flashy moves and puts on none of the new holds ({bareThrown}, {bareHolds}); " +
                $"the opponent with them did {fullThrown} + {fullHolds} ({string.Join(", ", seen)})");

            // a lesson counts the move it teaches, and only that one
            {
                int counted = 0, seenThrown = 0, lessons = 0;
                foreach (var id in new[] { "superman_punch", "flying_knee", "spinning_backfist", "guillotine" })
                {
                    var src = data.fighters[Unlearned(id == "guillotine" ? "wrestler" : "muaythai")];
                    var mine = Copy(src, "ci13_lesson", Enumerable.Repeat(1, MoveBook.Count).ToArray());
                    var sim = new FightSim(data, new FightConfig { fighterA = mine.id, fighterB = id == "guillotine" ? "sparring_wr" : "sparring_mid", rounds = 1, roundSeconds = 300, seed = 7,
                                                                   training = true, drill = id == "guillotine" ? TrainingDrill.Grappling : TrainingDrill.Sparring, difficulty = Difficulty.Easy });
                    sim.lessonMove = id;
                    var ba = new CpuBrain(0, Difficulty.Hard, 11); var bb = new CpuBrain(1, Difficulty.Easy, 12) { drill = sim.config.drill };
                    Corners013(sim);
                    int last = -1; SubHold held = SubHold.None;
                    for (int t = 0; t < 60 * 240 && sim.phase != FightPhase.Over; t++)
                    {
                        sim.Tick(ba.Finalize(ba.Think(sim)), bb.Finalize(bb.Think(sim)));
                        ba.PostTick(sim); bb.PostTick(sim); sim.events.Clear();
                        var s = sim.f[0];
                        if (s.move != null && s.moveInstance != last) { last = s.moveInstance; if (s.move.id == id) seenThrown++; }
                        var h = sim.f[1].holdBy == 0 ? sim.f[1].hold : SubHold.None;
                        if (h != SubHold.None && h != held && h.ToString().ToLowerInvariant() == id) seenThrown++;
                        held = h;
                    }
                    counted += sim.f[0].stats.lessonThrown; lessons++;
                    if (sim.f[0].stats.lessonLanded > sim.f[0].stats.lessonThrown) counted = -999;
                }
                Check(counted >= 0 && Mathf.Abs(counted - seenThrown) <= 1 + seenThrown / 10, $"moves (Build 013): {lessons} lessons count the move they teach as it is thrown ({counted} counted, {seenThrown} seen), never landed more than thrown");
            }

            // a cut that has not healed opens again; scar tissue splits sooner; a fighter from outside the career starts clean
            {
                int reopened = 0, cutsScar = 0, cutsClean = 0, callouts = 0; bool clean = true, startsMarked = true;
                var src = data.fighters[Unlearned("balanced")];
                for (int seed = 1; seed <= 4; seed++)
                    foreach (bool marked in new[] { true, false })
                    {
                        var d = Copy(src, marked ? "ci13_scarred" : "ci13_clean", null);
                        if (marked)
                        {
                            d.startFace = new FaceDamage();
                            for (int k = 0; k < FaceDamage.Spots; k++) { d.startFace.fragile[k] = 1f; d.startFace.scar[k] = .6f; }
                            d.startFace.zone[FaceDamage.EyeL] = .5f;
                        }
                        var sim = new FightSim(data, new FightConfig { fighterA = d.id, fighterB = "tp", rounds = 3, roundSeconds = data.rules.roundSeconds, seed = 70 + seed, difficulty = Difficulty.Hard });
                        if (marked) startsMarked &= sim.f[0].face.fragile[FaceDamage.BrowL] > .9f && Mathf.Abs(sim.f[0].face.zone[FaceDamage.EyeL] - .5f) < .01f && sim.f[0].face.cutsOpened == 0;
                        else clean &= !sim.f[0].face.Marked;
                        var ba = new CpuBrain(0, Difficulty.Hard, seed); var bb = new CpuBrain(1, Difficulty.Hard, seed + 9);
                        Corners013(sim);
                        for (int t = 0; t < 60 * 60 * 16 && sim.phase != FightPhase.Over; t++)
                        {
                            sim.Tick(ba.Finalize(ba.Think(sim)), bb.Finalize(bb.Think(sim)));
                            ba.PostTick(sim); bb.PostTick(sim);
                            foreach (var e in sim.events) if (e.type == FightEventType.Cut && e.text != null && e.text.Contains("REOPENS")) callouts++;
                            sim.events.Clear();
                        }
                        if (marked) { reopened += sim.f[0].face.reopened; cutsScar += sim.f[0].face.cutsOpened; }
                        else { cutsClean += sim.f[0].face.cutsOpened; clean &= sim.f[0].face.reopened == 0 && sim.f[0].face.scar.All(v => v == 0f) && sim.f[0].face.fragile.All(v => v == 0f); }
                    }
                Check(startsMarked && clean && reopened > 0 && callouts > 0 && cutsScar > cutsClean,
                    $"face (Build 013): in four fights each, cuts that had not healed opened again {reopened} times ({callouts} callouts), {cutsScar} cuts on scar tissue against {cutsClean} on a clean face; a fighter from outside the career starts clean");
            }
        }

        /// <summary>Build 013 on the screens (labs: -labMoves career013): MOVES in TRAIN and a played lesson, the FACE page with the marks on
        /// the stage (and a clean face on CHANGE LOOK), the press conference, the weigh-in and the fight night card of a title fight, the marks
        /// going into the fight, the record book and the Hall of Fame.</summary>
        static void Career013(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var h = dir.DebugHud;
            CareerEngine.SavePathOverride = CareerTestSave; CareerEngine.DeleteSave(); CareerHall.DeleteAll(); CareerLegends.DeleteAll();
            int Row(string id) { for (int i = 0; i < dir.DebugCareerIds.Count; i++) if (dir.DebugCareerIds[i] == id) return i; return -1; }
            bool Open(string id) { int k = Row(id); if (k < 0) return false; dir.DebugCareerFocus(k); dir.DebugCareerActivate(); return true; }
            void Run(int frames) { for (int k = 0; k < frames; k++) dir.DebugRender(1f / 30, true); }
            string Bad() => h.DebugTextProblems(); // (the layout check knows the fight, select, main and versus screens; every picture checks the words too)
            try
            {
                cam.targetTexture = rt; dir.DebugAttachHud(); hudRef = h; cam.Render();
                var spec = TestSpec("muaythai", "cf_ath", "Lightweight");
                spec.first = "Dario"; spec.last = "Quintero"; spec.nickname = "The Viper"; spec.hair = 3; spec.hairColor = 1; spec.shorts = 1; spec.trim = 4; spec.shortsStyle = 1;
                dir.DebugCareerCreate(spec, 1313);
                var c = dir.DebugCareer; var S = c.S;

                // ---- the week: FACE on it, MOVES and ELITE CAMP in TRAIN, still ten rows
                dir.DebugCareerShow("Hub", 0); Run(2);
                var hub = dir.DebugCareerIds.ToList();
                dir.DebugCareerShow("Train", 0); Run(2);
                var train = dir.DebugCareerIds.ToList();
                Check(hub.Contains("face") && !hub.Contains("moves") && !hub.Contains("elite") && hub.Count <= 10 && train.FirstOrDefault() == "moves" && train.Contains("elite") && train.Last() == "back",
                    $"career (Build 013): the week has FACE and keeps to {hub.Count} rows; TRAIN starts with MOVES and has ELITE CAMP ({string.Join(", ", hub)} / {string.Join(", ", train)})");

                // ---- MOVES and a played lesson
                Open("moves"); Run(3);
                bool onMoves = dir.DebugCareerScreen == "Moves" && dir.DebugCareerIds.Count == MoveBook.Count + 1;
                string bad = Bad(); Shot(cam, rt, "13a_moves");
                int sp = MoveBook.IndexOf("superman_punch");
                S.me.a[(int)CareerAttr.Punching] = 66; S.energy = 3; S.fatigue = 0;
                dir.DebugCareerFocus(sp); dir.DebugCareerActivate(); Run(2);
                bool lessonPage = dir.DebugCareerScreen == "Lesson" && Row("play") >= 0 && Row("quick") >= 0;
                bad += Bad(); Shot(cam, rt, "13b_lesson_page");
                float xp0 = S.moveXp[sp]; int e0 = S.energy;
                Open("play");
                bool started = dir.DebugCareerDrill && dir.DebugLessonMove == sp && dir.Sim.lessonMove == "superman_punch" && FightSim.Knows(dir.Sim.f[0], "superman_punch") && !dir.Sim.f[0].face.Marked;
                dir.DebugAttachHud(); StepBrains(dir, 900, null); dir.DebugRender(1f / 30); Shot(cam, rt, "13c_lesson_live");
                int thrown = dir.Sim.f[0].stats.lessonThrown;
                dir.DebugCareerFinishLesson(); Run(2);
                bool graded = !dir.DebugCareerDrill && dir.DebugCareerScreen == "Message" && (c.MoveLevel(sp) > 0 || S.moveXp[sp] > xp0) && S.energy == e0 - 1;
                bad += Bad(); Shot(cam, rt, "13d_lesson_report");
                Open("continue");
                bool backToMoves = dir.DebugCareerScreen == "Moves";
                Open("back");
                bool backToTrain = dir.DebugCareerScreen == "Train";
                Check(onMoves && lessonPage && started && graded && backToMoves && backToTrain && bad.Length == 0,
                    $"career moves (Build 013): MOVES lists the ten moves, PLAY THE LESSON is a 45 s session that counts the superman punches thrown ({thrown}), grades it and goes back to MOVES, BACK to TRAIN" +
                    (bad.Length > 0 ? ": " + bad : ""));

                // ---- the face on the stage, and clean again for CHANGE LOOK
                var w = S.wounds;
                w.zone[FaceDamage.EyeL] = .95f; w.zone[FaceDamage.CheekL] = .6f; w.zone[FaceDamage.Mouth] = .4f; w.cut[FaceDamage.BrowL] = .6f; w.scar[FaceDamage.BrowL] = .3f; w.scar[FaceDamage.BrowR] = .55f;
                dir.DebugCareerShow("Hub", 0); Run(1);
                Open("face"); Run(24);
                var face = dir.Sim.f[0].face;
                bool painted = dir.DebugCareerScreen == "Face" && dir.DebugStageOn && face.Marked && face.zone[FaceDamage.EyeL] > .9f && face.fragile[FaceDamage.BrowL] > .9f && face.scar[FaceDamage.BrowR] > .5f
                               && dir.DebugView(0).Face != null;
                bad = Bad(); Shot(cam, rt, "13e_face");
                Info("FACE page layer: " + (dir.DebugView(0).Face != null ? dir.DebugView(0).Face.DebugState : "none") + $"; face v{face.version} zones {string.Join("/", System.Array.ConvertAll(face.zone, z => z.ToString("0.00")))}");
                Open("back"); Run(1); Open("look"); Run(12);
                bool cleanLook = dir.DebugCareerScreen == "Look" && dir.DebugStageOn && !dir.Sim.f[0].face.Marked;
                Shot(cam, rt, "13f_change_look_clean");
                Open("back"); Run(1);
                Check(painted && cleanLook && bad.Length == 0, $"career face (Build 013): FACE shows the fighter close up with the shut eye, the stitched cut and the scars ({c.WoundSummary()}); CHANGE LOOK shows a clean face" +
                      (bad.Length > 0 ? ": " + bad : ""));

                // ---- a title fight: the press conference, the weigh-in, the card, the marks in the fight
                S.phase = CareerPhase.Pro; S.pendingEvent = ""; S.offers.Clear(); S.restWeeks = 0;
                S.ranking.Remove(CareerEngine.MeId); S.ranking.Insert(1, CareerEngine.MeId);
                S.hasFight = true; S.fight = Offer013(c, S.ranking[0], true); S.campLeft = 0; S.weightGap = 0f; S.energy = 3;
                dir.DebugCareerShow("Hub", 0); Run(1);
                Open("fightnight"); Run(2);
                bool press = dir.DebugCareerScreen == "Press" && Row("respect") >= 0 && Row("trash") >= 0 && Row("walk") >= 0;
                bad = Bad(); Shot(cam, rt, "13g_press_conference");
                Open("trash"); Run(2);
                bool weigh = dir.DebugCareerScreen == "WeighIn" && S.fight.approach == CareerEngine.TrashTalk && S.fight.weighed;
                bad += Bad(); Shot(cam, rt, "13h_weigh_in");
                Open("continue"); Run(2);
                bool night = dir.DebugCareerScreen == "FightNight";
                bad += Bad(); Shot(cam, rt, "13i_fight_night_card");
                Open("back"); Open("fightnight");
                bool straight = dir.DebugCareerScreen == "FightNight";
                Check(press && weigh && night && straight && bad.Length == 0,
                    "career fight week (Build 013): FIGHT NIGHT of a title fight goes through the press conference and the weigh-in once, then to the fight night card" + (bad.Length > 0 ? ": " + bad : ""));

                var plainStyle = c.ToStyle(c.Opponent, "ci13_plain", dir.Data);
                int bouts = S.history.Count;
                dir.DebugCareerStartFight();
                var oppStyle = dir.Data.Fighter(OctagonFightDirector.CareerOppId).Style;
                dir.DebugRender(1f / 30);
                Info("fight layer: " + (dir.DebugView(0).Face != null ? dir.DebugView(0).Face.DebugState : "none") + $"; face v{dir.Sim.f[0].face.version} zones {string.Join("/", System.Array.ConvertAll(dir.Sim.f[0].face.zone, z => z.ToString("0.00")))}");
                bool intoFight = dir.DebugCareerFight && dir.Sim.f[0].face.zone[FaceDamage.EyeL] > .3f && dir.Sim.f[0].face.fragile[FaceDamage.BrowL] > 0f && oppStyle.counterBias < plainStyle.counterBias;
                StepBrains(dir, 600, null);
                dir.DebugHudAction("career-forfeit");
                bool booked = S.history.Count == bouts + 1 && S.history[0].title && S.history[0].result == -1;
                Check(intoFight && booked, $"career fight week (Build 013): the fight starts with the swollen eye and the healing cut, the opponent FIRED UP (counters {plainStyle.counterBias:0.00} to {oppStyle.counterBias:0.00}); " +
                      $"the fight goes in the record book (then {dir.DebugCareerScreen}: {(S.history.Count > 0 ? CareerEngine.BoutLine(S.history[0]) : "none")})");

                // ---- the record book from the standings, the Hall of Fame after retiring
                dir.DebugCareerShow("Rankings", 0); Run(1);
                bool fromStandings = Open("records"); Run(2);
                bool records = fromStandings && dir.DebugCareerScreen == "Records" && Row("bout-0") >= 0 && Row("hall") >= 0;
                bad = Bad(); Shot(cam, rt, "13j_record_book");
                dir.DebugCareerFocus(Row("bout-0")); Run(1); bad += Bad(); Shot(cam, rt, "13k_record_bout");
                Open("back");
                bool backToStandings = dir.DebugCareerScreen == "Rankings";
                S.me.wins = 26; S.me.finishes = 15; S.titleWins = 2; S.defenses = 2; S.followers = 1500000; S.bestStreak = 14; S.me.age = 31; S.week = 52 * 7 + 20;
                dir.DebugCareerShow("Retire", 0); Open("yes"); Run(2);
                bool over = dir.DebugCareerScreen == "Retired" && Row("hall") >= 0 && Row("records") >= 0;
                Open("hall"); Run(2);
                var book = CareerHall.Read();
                bool hall = dir.DebugCareerScreen == "Hall" && book.careers.Count == 1 && book.careers[0].inducted && book.careers[0].name == S.me.FullName;
                bad += Bad(); Shot(cam, rt, "13l_hall_of_fame");
                Open("back");
                bool backToOver = dir.DebugCareerScreen == "Retired";
                Check(records && backToStandings && over && hall && backToOver && bad.Length == 0,
                    $"career (Build 013): the record book opens from the standings and goes back there; a retired champion is inducted into the Hall of Fame ({(book.careers.Count > 0 ? CareerHall.Honor(book.careers[0]) : "empty")})" +
                    (bad.Length > 0 ? ": " + bad : ""));
            }
            catch (Exception e) { Fail("build 013 career screens: " + e); }
            finally
            {
                CareerHall.DeleteAll(); CareerLegends.DeleteAll(); CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null;
                dir.DebugFrontEnd("main", 0, 1);
            }
        }
    }
}
