using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TBC.Octagon
{
    /// <summary>
    /// Build 014: the highlights of a fight. As it goes, the moments worth seeing again (the finish, knockdowns, big counters, big shots
    /// and long combinations, takedowns, submission attempts and escapes, sweeps, cuts) are taken from the replay ring: about four
    /// seconds each, overlapping ones as one. After the fight HIGHLIGHTS on the results plays the best of them, 20 to 30 seconds in the
    /// order they happened with the finish last, each from its own camera and slow on the moment itself. A tap goes on to the next one,
    /// BACK ends it. A career fight's reel is kept on the device (the newest <see cref="ReelFilesKept"/>) and plays again from the
    /// record book.
    /// </summary>
    public sealed partial class OctagonFightDirector
    {
        /// <summary>Ticks kept before and after a moment, the longest a merged one gets, and how many moments a fight keeps.</summary>
        const int MomentBefore = 150, MomentAfter = 84, MomentLongest = 330, MomentsKept = 12;
        /// <summary>The reel's length (seconds, about), and how many career reels stay on the device.</summary>
        public const float ReelSeconds = 30f;
        public const int ReelFilesKept = 30;

        HighlightReel reel;
        readonly List<PendingMoment> reelPending = new List<PendingMoment>();
        int recordTicks, reelCapturedTo, reelBlowTick = -100;
        FightEvent reelBlow;
        static int faceStamp = 1 << 24;

        sealed class PendingMoment { public HighlightMoment m; public int from, to, hit, best; }

        /// <summary>Tests: this fight's reel (null in training and the menu's fights).</summary>
        public HighlightReel DebugReel => reel;

        void BeginReel()
        {
            reelPending.Clear(); recordTicks = 0; reelCapturedTo = 0; reelBlowTick = -100;
            reelOn = false;
            bool keep = Sim != null && !Sim.config.training;
            reel = keep ? new HighlightReel { a = Sim.f[0].def.id, b = Sim.f[1].def.id, title = Sim.f[0].def.name + " vs " + Sim.f[1].def.name } : null;
        }

        /// <summary>From ProcessEvents (not in the menu's fights): is this a moment for the reel?</summary>
        void NoteMoment(FightEvent e)
        {
            if (reel == null || Sim.config.training || state != AppState.Fight && state != AppState.PostFight) return;
            int at = Mathf.Max(0, recordTicks - 1); // the tick just recorded
            string move = e.move != null && !string.IsNullOrEmpty(e.move.name) ? e.move.name.ToUpperInvariant() : null;
            string kind, title; int score;
            switch (e.type)
            {
                case FightEventType.Hit:
                case FightEventType.Counter:
                {
                    reelBlow = e; reelBlowTick = at;
                    bool counter = e.counter || e.type == FightEventType.Counter;
                    int combo = e.attacker >= 0 ? Sim.f[e.attacker].stats.combo : 0;
                    kind = counter ? "counter" : "shot"; score = 0; title = null;
                    if (counter && e.damage >= 7f) { score = 40 + (int)e.damage; title = "COUNTER" + (move != null ? "  ·  " + move : ""); }
                    else if (e.damage >= 10f) { score = 30 + (int)e.damage; title = move ?? "BIG SHOT"; }
                    if (combo >= 4 && 35 + 5 * combo > score) { kind = "combo"; score = 35 + 5 * combo; title = combo + "-HIT COMBINATION"; }
                    if (title == null) return;
                    break;
                }
                case FightEventType.Knockdown: kind = "knockdown"; score = 80; title = "KNOCKDOWN" + (reelBlowTick >= at - 3 && reelBlow.move != null ? "  ·  " + reelBlow.move.name.ToUpperInvariant() : ""); break;
                case FightEventType.KO:
                case FightEventType.TKO:
                case FightEventType.SubTap:
                {
                    var r = Sim.result;
                    if (r != null && r.doctor) return; // the doctor's stoppage has no blow in it (the cut is in the reel already)
                    kind = "finish"; score = 100;
                    title = r != null && !string.IsNullOrEmpty(r.finish) ? r.finish.ToUpperInvariant()
                        : e.type == FightEventType.SubTap ? "THE TAP" : e.type == FightEventType.KO ? "KNOCKOUT" : "TKO";
                    break;
                }
                case FightEventType.TakedownLanded: // Build 017: a slam into the fence is worth more
                    bool cage = e.text != null && e.text.Contains("FENCE");
                    kind = "takedown"; score = cage ? 45 : 35; title = cage ? "CAGE SLAM" : "TAKEDOWN"; break;
                case FightEventType.Callout when e.text == "TAKES HIS BACK ON THE FENCE!": kind = "back"; score = 40; title = "BACK TAKEN ON THE FENCE"; break;
                case FightEventType.SubAttempt: kind = "sub"; score = 30; title = Sim.hold != null ? HoldLine(Sim.hold).ToUpperInvariant() : "SUBMISSION ATTEMPT"; break;
                case FightEventType.SubEscape: kind = "escape"; score = 45; title = "SUBMISSION ESCAPE"; break;
                case FightEventType.Sweep: kind = "sweep"; score = 30; title = "SWEEP"; break;
                case FightEventType.ClinchReversal:
                    bool sw = e.text != null && e.text.Contains("SWITCHES"); // Build 017: turned round on the fence
                    kind = "reversal"; score = sw ? 38 : 25; title = sw ? "REVERSAL ON THE FENCE" : "CLINCH REVERSAL"; break;
                case FightEventType.BackTake: kind = "back"; score = 30; title = "TAKES THE BACK"; break;
                case FightEventType.Cut: kind = "cut"; score = 25; title = "CUT OPENED"; break;
                default: return;
            }
            bool blow = kind != "sub" && kind != "escape" && kind != "takedown" && kind != "sweep" && kind != "reversal" && kind != "back"
                        && reelBlowTick >= at - 3 && (kind != "finish" || e.type != FightEventType.SubTap);
            int from = Mathf.Max(0, Mathf.Max(at - MomentBefore, reelCapturedTo - 24)), to = at + MomentAfter;
            foreach (var p in reelPending)
            {
                if (from > p.to || Mathf.Max(to, p.to) - p.from > MomentLongest) continue;
                // the same few seconds: one moment, named for the best thing in it, a little better for having two
                p.to = Mathf.Max(p.to, to);
                if (score >= p.best)
                {
                    p.best = score; p.hit = at;
                    p.m.kind = kind; p.m.title = title; p.m.round = Sim.round; p.m.time = Sim.config.roundSeconds - Sim.clock; p.m.attacker = e.attacker; p.m.at = at;
                    p.m.finish = kind == "finish"; p.m.hasBlow = blow; if (blow) p.m.blow = reelBlow;
                }
                p.m.score = p.best + 10;
                return;
            }
            reelPending.Add(new PendingMoment
            {
                from = from, to = to, hit = at, best = score,
                m = new HighlightMoment { kind = kind, title = title, score = score, round = Sim.round, time = Sim.config.roundSeconds - Sim.clock, attacker = e.attacker, at = at,
                                          finish = kind == "finish", hasBlow = blow, blow = blow ? reelBlow : default },
            });
        }

        /// <summary>From Record: a moment whose last tick is in the ring is copied out of it (all of them at the end of the recording).</summary>
        void CaptureMoments(bool all)
        {
            while (reelPending.Count > 0 && (all || reelPending[0].to <= recordTicks - 1))
            {
                var p = reelPending[0]; reelPending.RemoveAt(0);
                Capture(p);
            }
        }

        void Capture(PendingMoment p)
        {
            if (reel == null || ring == null) return;
            int newest = recordTicks - 1, oldest = recordTicks - ringCount;
            int from = Mathf.Max(p.from, oldest), to = Mathf.Min(p.to, newest);
            int n = to - from + 1;
            if (n < 30 || p.hit < from || p.hit > to) return;
            var m = p.m;
            m.hit = p.hit - from;
            m.a = new FighterState[n]; m.b = new FighterState[n]; m.ground = new GroundState[n];
            // the faces as they are now (a second or so after the moment)
            FaceDamage fa = SnapFace(Sim.f[0].face), fb = SnapFace(Sim.f[1].face);
            for (int i = 0; i < n; i++)
            {
                int slot = ((ringHead - (recordTicks - (from + i))) % RingTicks + RingTicks) % RingTicks;
                var sa = new FighterState(); sa.CopyFrom(ring[slot, 0]); sa.face = fa; m.a[i] = sa;
                var sb = new FighterState(); sb.CopyFrom(ring[slot, 1]); sb.face = fb; m.b[i] = sb;
                m.ground[i] = ringGround[slot]?.Copy();
            }
            reel.moments.Add(m);
            reelCapturedTo = to;
            if (reel.moments.Count > MomentsKept)
            {
                // the least of them goes (never the finish)
                int worst = -1;
                for (int i = 0; i < reel.moments.Count; i++)
                    if (!reel.moments[i].finish && (worst < 0 || reel.moments[i].score < reel.moments[worst].score)) worst = i;
                if (worst >= 0) reel.moments.RemoveAt(worst);
            }
        }

        static FaceDamage SnapFace(FaceDamage live)
        {
            if (live == null) return null;
            var f = new FaceDamage(); f.CopyFrom(live); f.version = NextFaceVersion();
            return f;
        }

        /// <summary>A face version no other face has had (the face painter repaints when the version it painted changes).</summary>
        public static int NextFaceVersion() => ++faceStamp;

        /// <summary>The moments a reel plays: the best of them until about <see cref="ReelSeconds"/>, the finish always, in the order
        /// they happened.</summary>
        public static List<HighlightMoment> PickMoments(HighlightReel r, float seconds = ReelSeconds)
        {
            var picked = new List<HighlightMoment>();
            if (r == null) return picked;
            float total = 0f;
            foreach (var m in r.moments) if (m.finish && m.Frames > 1) { picked.Add(m); total += m.Seconds; }
            var rest = new List<HighlightMoment>();
            foreach (var m in r.moments) if (!m.finish && m.Frames > 1) rest.Add(m);
            rest.Sort((x, y) => y.score.CompareTo(x.score));
            foreach (var m in rest)
            {
                float s = m.Seconds;
                if (picked.Count > 0 && total + s > seconds) continue; // no longer than asked: a story is 30 seconds
                picked.Add(m); total += s;
                if (total >= seconds - 3f) break;
            }
            picked.Sort((x, y) => x.finish != y.finish ? (x.finish ? 1 : -1) : x.at.CompareTo(y.at));
            return picked;
        }

        /// <summary>HIGHLIGHTS on the results: when the fight had two moments or more.</summary>
        bool ReelReady => reel != null && !Sim.config.training && PickMoments(reel).Count >= 2;

        // ------------------------------------------------------------ playback
        bool reelOn, reelStruck, reelFromBook;
        List<HighlightMoment> reelPlay;
        int reelIndex;
        float reelCursor, reelClock;

        public bool DebugInReel => reelOn;
        public int DebugReelIndex => reelIndex;
        public int DebugReelCount => reelPlay != null ? reelPlay.Count : 0;

        void StartReel()
        {
            if (state != AppState.Results || verdictT >= 0f) return;
            var play = PickMoments(reel);
            if (play.Count == 0) return;
            PlayReel(play, false);
        }

        void PlayReel(List<HighlightMoment> play, bool fromBook)
        {
            reelPlay = play; reelIndex = -1; reelOn = true; reelFromBook = fromBook;
            if (fromBook) for (int i = 0; i < 2; i++) views[i]?.ForgetKo(); // Build 016: another fight's knockout falls as it did then (the clip)
            state = AppState.Replay;
            HideOfficials();
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            if (belt != null) belt.SetActive(false);
            fightFx.CutShow();
            hud.ShowScreen("replay"); hud.ClearCallouts();
            voice?.Stop(); voice?.Say(Announcer.Highlights);
            NextMoment();
        }

        void NextMoment()
        {
            reelIndex++;
            if (reelIndex >= reelPlay.Count) { EndReel(); return; }
            var m = reelPlay[reelIndex];
            reelCursor = 0f; reelClock = 0f; reelStruck = false;
            hud.SetReplayTag("HIGHLIGHTS", (reelIndex + 1) + " / " + reelPlay.Count + "     " + m.Line);
            Between(view[0], m.a[0], m.a[Mathf.Min(1, m.Frames - 1)], 0f);
            Between(view[1], m.b[0], m.b[Mathf.Min(1, m.Frames - 1)], 0f);
            for (int i = 0; i < 2; i++) { views[i].Settle(view[i], view[1 - i], m.ground[0]); fallen[i] = 0; }
        }

        void UpdateReel(float dt)
        {
            var m = reelPlay[reelIndex];
            reelClock += dt;
            float speed = HighlightMoment.Speed(reelCursor, m.hit);
            reelCursor += dt * speed / FightSim.Dt;
            var touch = hud.Touch;
            if (input.PausePressed || input.BackPressed || touch.skipAll) { EndReel(); return; }
            bool next = reelClock > .5f && (input.ConfirmPressed || input.Any || touch.tap);
            if (next || reelCursor >= m.Frames - 1)
            {
                NextMoment();
                if (!reelOn) return;
                m = reelPlay[reelIndex];
            }
            float tick = Mathf.Clamp(reelCursor, 0f, m.Frames - 1.001f);
            int idx = Mathf.FloorToInt(tick), nx = Mathf.Min(idx + 1, m.Frames - 1);
            var g = m.ground[idx];
            Between(view[0], m.a[idx], m.a[nx], tick - idx);
            Between(view[1], m.b[idx], m.b[nx], tick - idx);
            RenderFighters(g, dt * speed);
            Landings(view[0], view[1], true);
            // the ground from up high, the rest low and wide (a camera of its own for each: the cut between moments is a hard one)
            var shot = g != null || m.kind == "sub" || m.kind == "escape" || m.kind == "sweep" || m.kind == "back" ? FightCamera.Shot.ReplayHigh : FightCamera.Shot.ReplayLow;
            fcam.Update(view[0], view[1], g, dt, shot, tick * FightSim.Dt);
            if (fcam.JustCut) look.CameraCut();
            if (!reelStruck && tick >= m.hit)
            {
                reelStruck = true;
                if (m.hasBlow)
                {
                    float strength = Mathf.Clamp01(m.blow.damage / 12f);
                    var blow = m.blow; blow.point = ContactPoint(blow);
                    sfx.OnEvent(blow, FightAudio.Pan(cam, blow.point));
                    fx.Spawn(blow.point, strength, new Color(1f, .95f, .85f));
                    React(blow, false);
                    Splash(blow, strength);
                    fcam.Shake(.02f + strength * .05f);
                }
                arena.crowd?.Excite(m.finish || m.kind == "knockdown" ? 1f : .45f);
            }
            arena.UpdateFenceFade(cam.transform.position, (view[0].pos + view[1].pos) * .5f);
            look.SetFinish(.45f);
            look.Update(dt, fcam.Focus, true);
            hud.UpdateBroadcastOnly(dt);
        }

        void EndReel()
        {
            reelOn = false;
            hud.SetReplayTag("REPLAY", "");
            for (int i = 0; i < 2; i++) { view[i].CopyFrom(Sim.f[i]); views[i].Settle(view[i], view[1 - i], Sim.ground); fallen[i] = 0; }
            if (reelFromBook) { reelFromBook = false; EnterCareer(CScreen.Records); return; }
            // back to the results as they were (not ShowResults again: a career fight counts once)
            state = AppState.Results;
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            if (belt != null) belt.SetActive(true);
            hud.ShowScreen("results");
        }

        // ------------------------------------------------------------ kept in the career
        static string ReelFolder => Path.Combine(Application.persistentDataPath, "Highlights");

        /// <summary>After a career fight: its reel to the device, its name into the record book's entry, the oldest reels away.</summary>
        void KeepCareerReel()
        {
            if (career == null || reel == null || career.S.history == null || career.S.history.Count == 0) return;
            var play = PickMoments(reel);
            if (play.Count < 2) return;
            var keep = new HighlightReel { a = reel.a, b = reel.b, title = reel.title };
            keep.moments.AddRange(play);
            string name = "career_" + career.S.seed + "_w" + career.S.week + "_" + System.DateTime.UtcNow.Ticks.ToString("x") + ".reel";
            try
            {
                keep.Save(Path.Combine(ReelFolder, name));
                career.S.history[0].reel = name;
                career.Save();
                PruneReels();
            }
            catch (System.Exception ex) { Debug.LogWarning("Octagon highlights: could not keep the reel: " + ex.Message); }
        }

        /// <summary>Build 016: a new career replaces the old one: the old one's reels go (PruneReels only knows the running one's).</summary>
        void DropOtherCareersReels()
        {
            try
            {
                if (career == null || !Directory.Exists(ReelFolder)) return;
                string mine = "career_" + career.S.seed + "_";
                foreach (var f in Directory.GetFiles(ReelFolder, "career_*.reel"))
                    if (!Path.GetFileName(f).StartsWith(mine)) { try { File.Delete(f); } catch { } }
            }
            catch (System.Exception) { }
        }

        /// <summary>Only the reels the record book still names, the newest <see cref="ReelFilesKept"/> of them.</summary>
        void PruneReels()
        {
            if (!Directory.Exists(ReelFolder)) return;
            var named = new HashSet<string>();
            int k = 0;
            foreach (var b in career.S.history)
                if (!string.IsNullOrEmpty(b.reel)) { if (k++ < ReelFilesKept) named.Add(b.reel); else b.reel = ""; }
            foreach (var f in Directory.GetFiles(ReelFolder, "career_" + career.S.seed + "_*.reel"))
                if (!named.Contains(Path.GetFileName(f))) { try { File.Delete(f); } catch { } }
        }

        /// <summary>The record book's WATCH HIGHLIGHTS: the two of them as they are in the career, in the cage, the kept reel.</summary>
        bool WatchCareerReel(CareerBout b)
        {
            if (career == null || b == null || string.IsNullOrEmpty(b.reel)) return false;
            var opp = career.Find(b.oppId);
            if (opp == null) return false;
            career.RegisterForBook(Data, CareerMeId, CareerOppId, opp);
            var defA = Data.Fighter(CareerMeId); var defB = Data.Fighter(CareerOppId);
            var kept = HighlightReel.Load(Path.Combine(ReelFolder, b.reel), Data, defA, defB);
            if (kept == null || kept.moments.Count == 0) { b.reel = ""; career.Save(); return false; }
            BuildFight(new FightConfig { fighterA = CareerMeId, fighterB = CareerOppId, rounds = 1, roundSeconds = Data.rules.roundSeconds, difficulty = difficulty, seed = 1 }, false);
            careerFight = false;
            reel = null; // this one is not a fight to keep
            PlayReel(kept.moments, true);
            return true;
        }
    }
}
