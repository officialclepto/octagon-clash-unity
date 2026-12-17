using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    /// <summary>
    /// Headless verification for the native combat build: scripted rule tests, CPU-vs-CPU soak with invariants,
    /// and camera captures. Menu: Octagon Clash/Verify. Batch: -executeMethod TBC.Octagon.Editor.OctagonCI.RunAll
    /// Results go to Logs/OctagonCI (ignored by Git).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // report buffers are reset at the start of every run
    public static class OctagonCI
    {
        const string OutDir = "Logs/OctagonCI";
        static readonly StringBuilder report = new StringBuilder();
        static int failures, passes;

        [MenuItem("Octagon Clash/Verify/Run combat tests + soak", priority = 100)]
        public static void RunTestsMenu() { RunTests(); Finish(false); }

        [MenuItem("Octagon Clash/Verify/Capture screenshots", priority = 101)]
        public static void CaptureMenu() { report.Clear(); failures = passes = 0; Capture(); Finish(false); }

        public static void RunAll()
        {
            try
            {
                OctagonTools.GenerateAll();
                RunTests();
                try { Capture(); } catch (Exception e) { Fail("capture: " + e); }
            }
            catch (Exception e) { Fail("exception: " + e); }
            Finish(Application.isBatchMode);
        }

        public static void RunTestsOnly()
        {
            try { RunTests(); } catch (Exception e) { Fail("exception: " + e); }
            Finish(Application.isBatchMode);
        }

        static void Finish(bool exit)
        {
            Directory.CreateDirectory(OutDir);
            report.Insert(0, $"Octagon CI — {DateTime.Now:O} — Unity {Application.unityVersion}\nPASS {passes}  FAIL {failures}\n\n");
            File.WriteAllText(OutDir + "/report.txt", report.ToString());
            if (failures > 0) Debug.LogError("OCTAGON CI FAILED\n" + report); else Debug.Log("OCTAGON CI PASSED\n" + report);
            if (exit) EditorApplication.Exit(failures > 0 ? 1 : 0);
        }

        static void Pass(string m) { passes++; report.Append("PASS  ").Append(m).Append('\n'); }
        static void Fail(string m) { failures++; report.Append("FAIL  ").Append(m).Append('\n'); }
        static void Check(bool ok, string m) { if (ok) Pass(m); else Fail(m); }
        static void Info(string m) => report.Append("      ").Append(m).Append('\n');

        // ------------------------------------------------------------------ scripted rig
        sealed class Rig
        {
            public readonly FightSim sim;
            public readonly List<FightEvent> log = new List<FightEvent>();
            public readonly List<string> violations = new List<string>();
            readonly Dictionary<long, int> hitsPerMove = new Dictionary<long, int>();
            readonly Vector3[] lastPos = new Vector3[2];
            public int ticks;

            public Rig(string a = "clepto", string b = "tp", float dist = 1.0f, bool training = false, int rounds = 3, float roundSeconds = 90f, int seed = 7, Difficulty diff = Difficulty.Normal)
            {
                sim = new FightSim(CombatData.Load(), new FightConfig { fighterA = a, fighterB = b, training = training, drill = training ? TrainingDrill.Sparring : TrainingDrill.None, rounds = rounds, roundSeconds = roundSeconds, seed = seed, difficulty = diff });
                sim.phase = FightPhase.Fighting;
                sim.events.Clear();
                Place(dist);
            }

            public void Place(float dist)
            {
                sim.f[0].pos = new Vector3(-dist / 2, 0, 0); sim.f[0].yaw = Mathf.PI / 2;
                sim.f[1].pos = new Vector3(dist / 2, 0, 0); sim.f[1].yaw = -Mathf.PI / 2;
                for (int i = 0; i < 2; i++) { sim.f[i].vel = Vector3.zero; lastPos[i] = sim.f[i].pos; }
            }

            public void Run(int n, Func<int, FighterCommand> ca = null, Func<int, FighterCommand> cb = null)
            {
                for (int t = 0; t < n; t++) Step(ca != null ? ca(t) : default, cb != null ? cb(t) : default);
            }

            public void Step(FighterCommand a, FighterCommand b)
            {
                sim.Tick(a, b);
                ticks++;
                bool roundReset = false;
                foreach (var e in sim.events)
                {
                    log.Add(e);
                    if (e.type == FightEventType.RoundStart) roundReset = true; // fighters walk back to their corners by design
                    if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter || e.type == FightEventType.Blocked || e.type == FightEventType.Checked) && e.attacker >= 0)
                    {
                        long key = (long)e.attacker << 32 | (uint)sim.f[e.attacker].moveInstance;
                        hitsPerMove.TryGetValue(key, out int c);
                        hitsPerMove[key] = c + 1;
                        if (c + 1 > 1 && e.type != FightEventType.Checked) violations.Add($"tick {sim.tick}: fighter {e.attacker} move #{sim.f[e.attacker].moveInstance} ({e.move?.id}) connected {c + 1} times");
                    }
                }
                sim.events.Clear();
                for (int i = 0; i < 2; i++)
                {
                    var s = sim.f[i];
                    if (float.IsNaN(s.pos.x) || float.IsNaN(s.pos.z) || float.IsNaN(s.yaw) || float.IsNaN(s.hp) || float.IsNaN(s.stamina))
                        violations.Add($"tick {sim.tick}: NaN on fighter {i}");
                    float jump = (s.pos - lastPos[i]).magnitude;
                    if (jump > .15f && !roundReset) violations.Add($"tick {sim.tick}: fighter {i} moved {jump:0.000} m in one tick (mode {s.mode})");
                    lastPos[i] = s.pos;
                    if (CombatGeometry.Flat(s.pos).magnitude > FightSim.CageApothem / Mathf.Cos(22.5f * Mathf.Deg2Rad) + .08f)
                        violations.Add($"tick {sim.tick}: fighter {i} outside the cage at {s.pos}");
                    if (s.mode == FighterMode.Attack && s.move == null) violations.Add($"tick {sim.tick}: fighter {i} Attack mode without a move");
                    bool grappleStrike = s.move != null && ((s.mode == FighterMode.Clinch && s.move.Context == MoveContext.Clinch) || (s.mode == FighterMode.Ground && s.move.Context == MoveContext.Ground));
                    if (s.mode != FighterMode.Attack && s.move != null && !grappleStrike) violations.Add($"tick {sim.tick}: fighter {i} {s.mode} still holds move {s.move.id}");
                    if (s.hp < -0.01f || s.hp > 100.01f || s.stamina < -0.01f || s.stamina > s.maxStamina + .01f) violations.Add($"tick {sim.tick}: fighter {i} hp/stamina out of range {s.hp:0.0}/{s.stamina:0.0}");
                    if (sim.clinch == null && (s.mode == FighterMode.Clinch)) violations.Add($"tick {sim.tick}: fighter {i} Clinch mode with no clinch");
                    if (sim.ground == null && s.mode == FighterMode.Ground) violations.Add($"tick {sim.tick}: fighter {i} Ground mode with no ground state");
                }
                if (sim.clinch != null && sim.ground != null) violations.Add($"tick {sim.tick}: clinch and ground at the same time");
            }

            public int Count(FightEventType t, int attacker = -2) { int n = 0; foreach (var e in log) if (e.type == t && (attacker == -2 || e.attacker == attacker)) n++; return n; }
            public int Landed(int attacker) => Count(FightEventType.Hit, attacker) + Count(FightEventType.Counter, attacker);
            public bool Any(FightEventType t, int attacker = -2) => Count(t, attacker) > 0;
        }

        static Func<int, FighterCommand> At(int tick, Func<FighterCommand> make, Func<FighterCommand> otherwise = null)
            => t => t == tick ? make() : (otherwise != null ? otherwise() : default);

        static void Violations(Rig r, string name)
        {
            Check(r.violations.Count == 0, name + ": invariants" + (r.violations.Count > 0 ? " — " + r.violations.Count + " violations, first: " + r.violations[0] : ""));
        }

        // ------------------------------------------------------------------ tests
        static void RunTests()
        {
            report.Clear(); failures = passes = 0;
            var data = CombatData.Load();
            Check(data.moves.Length >= 16 && data.styles.Length >= 4 && data.fighters.Length >= 4, $"data: {data.moves.Length} moves, {data.styles.Length} styles, {data.fighters.Length} fighters");
            foreach (var id in new[] { "balanced", "boxer", "muaythai", "wrestler" }) Check(data.Style(id) != null && data.Style(id).id == id, "style present: " + id);

            // Range: a jab lands at boxing range and whiffs from outside.
            float maxLand = 0;
            for (float d = .7f; d <= 2.3f; d += .1f)
            {
                var r = new Rig(dist: d);
                r.Run(40, At(0, () => new FighterCommand { jab = true }));
                if (r.Any(FightEventType.Hit, 0)) maxLand = d;
            }
            Info($"jab lands up to {maxLand:0.0} m centre-to-centre");
            Check(maxLand >= .9f && maxLand <= 1.6f, $"jab range plausible ({maxLand:0.0} m)");
            {
                var r = new Rig(dist: 2.3f);
                r.Run(40, At(0, () => new FighterCommand { jab = true }));
                Check(!r.Any(FightEventType.Hit) && r.Any(FightEventType.Whiff, 0), "jab from 2.3 m whiffs");
            }

            // Effective range of every standing move (centre-to-centre, unguarded target) — reported for tuning.
            var ranges = new StringBuilder("standing ranges (m, lands from → to):");
            foreach (var m in data.moves)
            {
                if (m.Context != MoveContext.Stand) continue;
                float lo = -1, hi = -1;
                var req = ReqFor(m.id, out bool lvl);
                for (float d = .5f; d <= 2.3f; d += .05f)
                {
                    var r = new Rig(dist: d);
                    r.Run(70, At(0, () => Press(req, lvl)));
                    bool landed = false;
                    foreach (var e in r.log) if ((e.type == FightEventType.Hit || e.type == FightEventType.Counter) && e.attacker == 0 && e.move != null && e.move.id == m.id) landed = true;
                    if (landed) { if (lo < 0) lo = d; hi = d; }
                }
                ranges.Append($"  {m.id} {(lo < 0 ? "never" : $"{lo:0.00}–{hi:0.00}")};");
                if (lo < 0) Fail(m.id + " never lands on a stationary opponent");
            }
            Info(ranges.ToString());
            {
                var diag = new StringBuilder("uppercut closest approach to the head (m, gap beyond contact):");
                foreach (float d in new[] { .6f, .7f, .8f })
                {
                    var r = new Rig(dist: d);
                    float best = 9;
                    for (int t = 0; t < 40; t++)
                    {
                        r.Step(t == 0 ? new FighterCommand { uppercut = true } : default, default);
                        var a = r.sim.f[0];
                        if (a.move != null && a.move.id == "uppercut")
                        {
                            Vector3 tip = CombatGeometry.StrikeTip(a, a.moveTime), h = CombatGeometry.HeadCenter(r.sim.f[1]);
                            best = Mathf.Min(best, (tip - h).magnitude - CombatGeometry.HeadRadius - a.move.radius);
                            if (a.InActive) diag.Append($" [d{d:0.0} t{t} active gap {(tip - h).magnitude - CombatGeometry.HeadRadius - a.move.radius:0.000} tip {tip} head {h}]");
                        }
                    }
                    diag.Append($" d{d:0.0}: best {best:0.000};");
                }
                Info(diag.ToString());
            }

            // One hit per strike, for every standing move at close and mid range.
            foreach (var m in data.moves)
            {
                if (m.Context != MoveContext.Stand) continue;
                foreach (float d in new[] { .75f, 1.05f })
                {
                    var r = new Rig(dist: d);
                    var req = ReqFor(m.id, out bool lvl);
                    r.Run(70, At(0, () => Press(req, lvl)));
                    int hits = r.Landed(0) + r.Count(FightEventType.Blocked, 0);
                    if (hits > 1 || r.violations.Count > 0) Fail($"{m.id} @ {d:0.00} m: {hits} connections, {r.violations.Count} violations");
                }
            }
            Pass("every standing move connects at most once per throw (close + mid range)");

            // Guard reduces damage.
            {
                var open = new Rig(dist: 1.0f);
                open.Run(40, At(0, () => new FighterCommand { cross = true }));
                var guarded = new Rig(dist: 1.0f);
                guarded.Run(40, At(0, () => new FighterCommand { cross = true }), t => new FighterCommand { block = true });
                float dOpen = 100 - open.sim.f[1].hp, dGuard = 100 - guarded.sim.f[1].hp;
                Check(open.Landed(0) > 0 && guarded.Any(FightEventType.Blocked, 0) && dGuard < dOpen * .5f, $"high guard blocks a cross (open {dOpen:0.0} dmg, guarded {dGuard:0.0})");
                var body = new Rig(dist: 1.0f);
                body.Run(40, At(0, () => new FighterCommand { cross = true, level = true }), t => new FighterCommand { block = true });
                Check(body.Landed(0) > 0, "high guard does not stop a body shot");
                var lowG = new Rig(dist: 1.0f);
                lowG.Run(40, At(0, () => new FighterCommand { cross = true, level = true }), t => new FighterCommand { block = true, level = true });
                Check(lowG.Any(FightEventType.Blocked, 0), "body guard (block + level) blocks a body shot");
            }

            // Slip a jab, then counter inside the window.
            {
                bool evaded = false, countered = false;
                foreach (int side in new[] { -1, 1, 2 })
                    foreach (int delay in new[] { 0, 2, 4 })
                    {
                        var r = new Rig(dist: 1.0f);
                        int evadeTick = -1;
                        r.Run(60, At(0, () => new FighterCommand { jab = true }), t =>
                        {
                            if (t == delay) return new FighterCommand { slip = true, slipSide = side };
                            if (evadeTick < 0 && r.Any(FightEventType.Evaded, 0)) evadeTick = t;
                            if (evadeTick >= 0 && t == evadeTick + 6) return new FighterCommand { cross = true };
                            return default;
                        });
                        if (r.Any(FightEventType.Evaded, 0) && !r.Any(FightEventType.Hit, 0))
                        {
                            evaded = true;
                            foreach (var e in r.log) if (e.type == FightEventType.Counter && e.attacker == 1) countered = true;
                        }
                    }
                Check(evaded, "a slip timed with the jab makes it miss");
                Check(countered, "a cross thrown right after the slip scores a counter");
            }

            // Check a low kick.
            {
                bool checkedOk = false;
                foreach (int delay in new[] { 0, 3, 6, 9 })
                {
                    var r = new Rig(dist: 1.15f);
                    r.Run(70, At(0, () => new FighterCommand { lowKick = true }), At(delay, () => new FighterCommand { block = true, lowKick = true }, () => new FighterCommand { block = true }));
                    if (r.Any(FightEventType.Checked, 1)) checkedOk = true; // the checker is reported as the event's attacker
                }
                if (!checkedOk)
                {
                    var r = new Rig(dist: 1.15f);
                    var diag = new StringBuilder("check diagnostics:");
                    for (int t = 0; t < 40; t++)
                    {
                        r.Step(t == 0 ? new FighterCommand { lowKick = true } : default, t == 3 ? new FighterCommand { block = true, lowKick = true } : new FighterCommand { block = true });
                        var a = r.sim.f[0]; var b = r.sim.f[1];
                        if (a.move != null && a.InActive)
                        {
                            Vector3 tip = CombatGeometry.StrikeTip(a, a.moveTime);
                            CombatGeometry.LegSegment(b, true, out var la, out var lb);
                            CombatGeometry.LegSegment(b, false, out var ra, out var rb);
                            diag.Append($" t{t}: B {b.mode} tip {tip} lead {CombatGeometry.SegmentSegmentDistance(tip, tip, la, lb):0.00} rear {CombatGeometry.SegmentSegmentDistance(tip, tip, ra, rb):0.00} reach {a.reachLimit:0.00};");
                        }
                    }
                    foreach (var e in r.log) diag.Append(" ").Append(e.type);
                    Info(diag.ToString());
                }
                Check(checkedOk, "block + low kick checks an incoming low kick");
                var open = new Rig(dist: 1.15f);
                open.Run(70, At(0, () => new FighterCommand { lowKick = true }));
                Check(open.sim.f[1].legDamage > 0, $"unchecked low kick adds leg damage ({open.sim.f[1].legDamage:0.0})");
            }

            // Combo route: jab → cross on contact (cancelled recovery), and the buffer never overlaps moves.
            {
                var r = new Rig(dist: 1.0f);
                int crossStart = -1, jabEnd = -1;
                for (int t = 0; t < 60; t++)
                {
                    var a = t == 0 ? new FighterCommand { jab = true } : t == 4 ? new FighterCommand { cross = true } : default;
                    var s = r.sim.f[0];
                    int before = s.moveInstance;
                    float jabTotal = s.move != null ? s.TotalTime : 0, jabT = s.moveTime;
                    bool hadContact = s.moveContact; float activeEnd = s.ActiveEnd;
                    r.Step(a, default);
                    if (s.moveInstance == 2 && before == 1)
                    {
                        crossStart = t;
                        if (!(hadContact || jabT >= activeEnd)) Fail($"buffered cross started during the jab's active frames (t {jabT:0.000})");
                        jabEnd = Mathf.RoundToInt(jabTotal / FightSim.Dt);
                    }
                }
                Check(crossStart > 0, "cross pressed during the jab is buffered and comes out");
                Check(r.Landed(0) == 2, $"jab → cross lands twice ({r.Landed(0)} hits)");
                Check(crossStart > 0 && crossStart < jabEnd, $"cross cancels the jab's recovery on contact (tick {crossStart} < {jabEnd})");
                Violations(r, "combo");
            }

            // Feint: tap block early in a windup.
            {
                var r = new Rig(dist: 1.0f);
                r.Run(30, t => t == 0 ? new FighterCommand { cross = true } : t == 2 ? new FighterCommand { block = true } : default);
                Check(r.Any(FightEventType.Feint, 0) && !r.Any(FightEventType.Hit, 0), "tapping block during the cross windup feints it");
            }

            // Clinch: grab at close range, ref breaks a stalled clinch.
            {
                var r = new Rig(dist: .85f);
                r.Run(40, At(0, () => new FighterCommand { grapple = true }));
                Check(r.sim.clinch != null && r.sim.f[0].mode == FighterMode.Clinch && r.sim.f[1].mode == FighterMode.Clinch, "grab at close range starts a clinch");
                r.Run(30, t => t % 10 == 0 ? new FighterCommand { jab = true } : default);
                Check(r.Landed(0) + r.Count(FightEventType.Blocked, 0) > 0, "clinch strikes connect");
                r.Run(60 * 16);
                Check(r.sim.clinch == null && r.sim.f[0].mode != FighterMode.Clinch, "the referee separates a stalled clinch");
                Violations(r, "clinch");
            }

            // Takedown from mid range → ground → stand-up.
            {
                var r = new Rig("sparring_wr", "tp", dist: 1.6f);
                r.Run(100, At(0, () => new FighterCommand { grapple = true, level = true }));
                Check(r.Any(FightEventType.TakedownAttempt, 0), "level + grab at mid range shoots for a takedown");
                Check(r.Any(FightEventType.TakedownLanded, 0) && r.sim.ground != null, "an unanswered shot lands the takedown");
                if (r.sim.ground != null)
                {
                    float hpBefore = r.sim.f[1].hp;
                    r.Run(120, t => t % 20 == 0 ? new FighterCommand { jab = true } : default);
                    Check(r.sim.f[1].hp < hpBefore || r.sim.ground == null, "top position ground strikes do damage");
                    r.Run(60 * 14);
                    Check(r.sim.ground == null, "the fight returns to the feet (escape or referee stand-up)");
                }
                Violations(r, "takedown");
            }
            {
                bool sprawled = false;
                foreach (int delay in new[] { 2, 5, 8, 12 })
                {
                    var r = new Rig("sparring_wr", "tp", dist: 1.6f);
                    r.Run(90, At(0, () => new FighterCommand { grapple = true, level = true }), At(delay, () => new FighterCommand { grapple = true }));
                    if (r.Any(FightEventType.Sprawled, 1)) sprawled = true;
                }
                Check(sprawled, "a timed sprawl stuffs the shot");
            }

            // Finishes and scoring.
            {
                var r = new Rig(dist: 1.0f);
                r.sim.f[1].hp = 1f;
                r.Run(90, At(0, () => new FighterCommand { cross = true }));
                Check(r.sim.phase == FightPhase.Over && r.sim.result != null && r.sim.result.winner == 0 && (r.sim.result.method == FightMethod.KO || r.sim.result.method == FightMethod.TKO),
                      "a clean shot on an empty tank ends the fight by KO/TKO (" + (r.sim.result != null ? r.sim.result.detail : "no result") + ")");
                var t = new Rig(training: true, dist: 1.0f);
                t.sim.f[1].hp = 1f;
                t.Run(90, At(0, () => new FighterCommand { cross = true }));
                Check(t.sim.phase != FightPhase.Over, "training mode never ends in a KO");
                var dRig = new Rig(rounds: 2, roundSeconds: 3f, dist: 1.0f);
                dRig.Run(60 * 20, t2 => t2 % 30 == 0 ? new FighterCommand { jab = true } : default);
                Check(dRig.sim.phase == FightPhase.Over && dRig.sim.result.roundCards.Count == 2 && (dRig.sim.result.method == FightMethod.Decision || dRig.sim.result.method == FightMethod.Draw),
                      "rounds run to a judges' decision (" + dRig.sim.result?.detail + ")");
                if (dRig.sim.result != null) Check(dRig.sim.result.winner == 0, "the fighter who landed everything wins the cards");
            }

            // Determinism (fixed step + seeded RNG).
            {
                string A() { var r = Soak("clepto", "tp", 11, 1800, out _); return $"{r.sim.f[0].pos}{r.sim.f[1].pos}{r.sim.f[0].hp:0.000}{r.sim.f[1].hp:0.000}{r.sim.tick}"; }
                Check(A() == A(), "same seed → identical fight (deterministic fixed step)");
            }

            // CPU vs CPU soak across the four styles.
            string[] ids = { "clepto", "tp", "sparring_mt", "sparring_wr" };
            int fights = 0, finishes = 0, decisions = 0, defensive = 0;
            var sum = new StringBuilder();
            for (int i = 0; i < ids.Length; i++)
                for (int j = 0; j < ids.Length; j++)
                {
                    if (i == j) continue;
                    var r = Soak(ids[i], ids[j], 100 + i * 10 + j, 60 * 60 * 6, out var brains);
                    fights++;
                    var res = r.sim.result;
                    if (res != null && (res.method == FightMethod.KO || res.method == FightMethod.TKO)) finishes++; else decisions++;
                    var a = r.sim.f[0].stats; var b = r.sim.f[1].stats;
                    defensive += a.evaded + b.evaded + a.checks + b.checks;
                    string when = res == null ? "" : $" R{res.round} {(int)(res.time / 60)}:{(int)(res.time % 60):00}";
                    sum.Append($"{ids[i],-12} vs {ids[j],-12} {(res == null ? "unfinished" : (res.winner < 0 ? "DRAW" : r.sim.f[res.winner].def.name) + " " + res.detail + when)}  " +
                               $"hp {r.sim.f[0].hp:0}-{r.sim.f[1].hp:0}  clinch/ground strikes {a.clinchStrikes + b.clinchStrikes}/{a.groundStrikes + b.groundStrikes}  " +
                               $"landed {a.landed}/{a.thrown} vs {b.landed}/{b.thrown}  kd {a.knockdowns}-{b.knockdowns}  td {a.takedowns}/{a.takedownAttempts}-{b.takedowns}/{b.takedownAttempts}  " +
                               $"clinches {r.Count(FightEventType.ClinchStart)}  checks {a.checks}-{b.checks}  slips {a.evaded}-{b.evaded}\n");
                    Violations(r, $"soak {ids[i]} vs {ids[j]}");
                    Check(res != null, $"soak {ids[i]} vs {ids[j]} reaches a result");
                    Check(a.thrown > 20 && b.thrown > 20, $"soak {ids[i]} vs {ids[j]}: both fighters engage ({a.thrown}/{b.thrown} thrown)");
                }
            Info("CPU vs CPU (Normal, 3 x 90 s):\n" + sum);
            Info($"{finishes}/{fights} soak fights ended inside the distance, {decisions} went to the judges");
            Check(decisions >= 2 && finishes >= 2, $"CPU fights have a mix of finishes and decisions ({finishes} finishes / {decisions} decisions)");
            Check(defensive > 0, $"CPUs slip and check during fights ({defensive} slips + checks)");

            // Pads / defense drills run without violations.
            foreach (var drill in new[] { TrainingDrill.Pads, TrainingDrill.Defense })
            {
                var sim = new FightSim(CombatData.Load(), new FightConfig { training = true, drill = drill, seed = 3 });
                var b = new CpuBrain(1, Difficulty.Normal, 3) { drill = drill };
                var a = new CpuBrain(0, Difficulty.Normal, 4);
                sim.phase = FightPhase.Fighting;
                bool nan = false;
                for (int t = 0; t < 60 * 60; t++)
                {
                    sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                    a.PostTick(sim); b.PostTick(sim); sim.events.Clear();
                    if (float.IsNaN(sim.f[0].pos.x) || float.IsNaN(sim.f[1].pos.x)) nan = true;
                }
                Check(!nan && sim.phase != FightPhase.Over, $"training drill {drill} runs 60 s cleanly");
            }
        }

        static Rig Soak(string a, string b, int seed, int maxTicks, out CpuBrain[] brains)
        {
            var r = new Rig(a, b, dist: 2.9f, seed: seed);
            brains = new[] { new CpuBrain(0, Difficulty.Normal, seed + 1), new CpuBrain(1, Difficulty.Normal, seed + 2) };
            for (int t = 0; t < maxTicks && r.sim.phase != FightPhase.Over; t++)
            {
                var ca = brains[0].Finalize(brains[0].Think(r.sim));
                var cb = brains[1].Finalize(brains[1].Think(r.sim));
                r.Step(ca, cb);
                brains[0].PostTick(r.sim); brains[1].PostTick(r.sim);
            }
            return r;
        }

        static ActionRequest ReqFor(string id, out bool level)
        {
            // mirrors FightSim.ResolveMove: LEVEL turns punches to the body, uppercut into the rear body hook, body kick into a head kick
            level = id == "body_jab" || id == "body_cross" || id == "body_hook" || id == "rear_body_hook" || id == "head_kick";
            switch (id)
            {
                case "jab": case "body_jab": return ActionRequest.Jab;
                case "cross": case "body_cross": return ActionRequest.Cross;
                case "hook": case "body_hook": return ActionRequest.Hook;
                case "uppercut": case "rear_body_hook": return ActionRequest.Uppercut;
                case "low_kick": return ActionRequest.LowKick;
                default: return ActionRequest.Kick;
            }
        }

        static FighterCommand Press(ActionRequest r, bool level)
        {
            var c = new FighterCommand { level = level };
            switch (r)
            {
                case ActionRequest.Jab: c.jab = true; break;
                case ActionRequest.Cross: c.cross = true; break;
                case ActionRequest.Hook: c.hook = true; break;
                case ActionRequest.Uppercut: c.uppercut = true; break;
                case ActionRequest.Kick: c.kick = true; break;
                case ActionRequest.LowKick: c.lowKick = true; break;
            }
            return c;
        }

        // ------------------------------------------------------------------ captures
        const int W = 1734, H = 800; // iPhone 14 Pro Max landscape aspect (2796 x 1290)

        static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var go = new GameObject("Octagon CI capture") { hideFlags = HideFlags.DontSave };
            try
            {
                var dir = go.AddComponent<OctagonFightDirector>();
                dir.Boot();
                dir.DebugAttachHud();
                var cam = dir.FightCam;
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;

                // Menu / fighter select with the CPU attract fight behind it.
                var lib = OctagonAnimLibrary.Load();
                Check(lib != null && lib.HasCoreClips && lib.characters.Length >= 15, "animation library: " + (lib != null ? lib.buildNote : "missing"));
                Check(dir.Views[0].Mode == ViewMode.Animated && dir.Views[1].Mode == ViewMode.Animated, $"attract fighters use owner models + Mixamo clips: {dir.Views[0].ModelNote} / {dir.Views[1].ModelNote}");
                Check(dir.DebugFrontEndScreen == "title", "boots to the title screen");
                for (int k = 0; k < 30; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "00_title");
                StepBrains(dir, 240, null);
                dir.DebugFrontEnd("main", 0, 1);
                for (int k = 0; k < 90; k++) dir.DebugRender(1f / 30, true); // let the orbiting menu camera settle
                Shot(cam, rt, "01_main_menu");
                dir.DebugFrontEnd("select", 0, 4);
                dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "01b_fighter_select");
                dir.DebugFrontEnd("vs", 0, 4, true);
                for (int k = 0; k < 40; k++) dir.DebugRender(1f / 30, true);
                Shot(cam, rt, "01c_versus");
                Info($"menu camera {cam.transform.position} forward {cam.transform.forward}; fighters at {dir.Sim.f[0].pos} / {dir.Sim.f[1].pos}");

                dir.DebugStartFight(0, 0, 1);
                dir.DebugAttachHud();
                var sim = dir.Sim;
                Settle(dir, 1.0f);
                dir.DebugRender(1f / 30); Shot(cam, rt, "02_neutral_stance");

                Scripted(dir, 1.0f, 0, () => new FighterCommand { jab = true }, null, FightEventType.Hit, "03_jab_contact");
                Scripted(dir, 1.05f, 0, () => new FighterCommand { kick = true }, null, FightEventType.Hit, "04_body_kick");
                Scripted(dir, .85f, 0, () => new FighterCommand { hook = true }, () => new FighterCommand { block = true }, FightEventType.Blocked, "05_hook_blocked");
                Scripted(dir, 1.15f, 0, () => new FighterCommand { lowKick = true }, () => new FighterCommand { block = true, lowKick = true }, FightEventType.Checked, "06_low_kick_checked");
                Scripted(dir, 1.0f, 0, () => new FighterCommand { jab = true }, () => new FighterCommand { slip = true, slipSide = 1 }, FightEventType.Evaded, "07_slip");

                Settle(dir, .85f);
                sim.DebugStartClinch(0);
                Drive(dir, 30, t => default, null);
                FacingCheck(dir, "clinch");
                Drive(dir, 20, t => t == 2 ? new FighterCommand { kick = true } : default, null);
                dir.DebugRender(1f / 30); Shot(cam, rt, "08_clinch_knee");

                Settle(dir, 1.0f);
                sim.DebugStartTakedown(0);
                Drive(dir, 90, t => default, null);
                Check(sim.f[0].mode == FighterMode.Ground && sim.f[1].mode == FighterMode.Ground, $"forced takedown reaches the ground ({sim.f[0].mode}/{sim.f[1].mode})");
                FacingCheck(dir, "ground");
                PoseReport(dir, 0, "ground top");
                dir.DebugRender(1f / 30); Shot(cam, rt, "09_ground_top");
                Drive(dir, 40, t => t % 14 == 0 ? new FighterCommand { jab = true } : default, null);
                dir.DebugRender(1f / 30); Shot(cam, rt, "09b_ground_strikes");
                sim.ground.position = GroundPosition.Mount;
                Drive(dir, 40, t => default, null);
                FacingCheck(dir, "mount");
                PoseReport(dir, 0, "mount top");
                dir.DebugRender(1f / 30); Shot(cam, rt, "09c_full_mount");

                Settle(dir, 1.0f);
                sim.f[1].hp = 1;
                Drive(dir, 70, t => t == 0 ? new FighterCommand { cross = true } : default, null);
                dir.DebugRender(1f / 30); Shot(cam, rt, "10_knockout");
                for (int k = 0; k < 200 && sim.result == null; k++) { sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
                dir.DebugCeremony(false, true, 0);
                Check(dir.DebugBelt != null, "title fight: belt prop attached to the winner");
                for (int k = 0; k < 40; k++) { sim.Tick(default, default); dir.DebugRender(FightSim.Dt); }
                Shot(cam, rt, "10b_title_belt");
                dir.DebugCeremony(true, false, 2.0f);
                Check(dir.DebugCardGirl != null && dir.DebugCardGirl.Valid, "round break: ring card girl walks the canvas");
                dir.DebugRender(1f / 30); Shot(cam, rt, "10c_ring_card_girl");
                dir.DebugClearCeremony();

                dir.DebugShowResults();
                dir.DebugRender(1f / 30); Shot(cam, rt, "11_results");

                dir.DebugStartFight(0, 0, 2);
                dir.DebugAttachHud();
                dir.DebugPause();
                dir.DebugRender(1f / 30); Shot(cam, rt, "12_pause_help");

                foreach (QualityPreset q in Enum.GetValues(typeof(QualityPreset)))
                {
                    dir.DebugStartFight(4, 1, 3);
                    dir.DebugAttachHud();
                    dir.DebugSetQuality(q);
                    StepBrains(dir, 600, null);
                    dir.DebugRender(1f / 30); Shot(cam, rt, "13_cpu_vs_cpu_" + q.ToString().ToLowerInvariant());
                }
                dir.DebugSetQuality(QualityPreset.Quality);
                Lineup(dir, cam, rt, lib);
                cam.targetTexture = null;
                rt.Release();
                Pass("captures written to " + Path.GetFullPath(OutDir));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>Every imported fighter model side by side in its fight idle, two shots of up to eight.</summary>
        static void Lineup(OctagonFightDirector dir, Camera cam, RenderTexture rt, OctagonAnimLibrary lib)
        {
            if (lib == null || lib.characters.Length == 0) return;
            var idle = lib.Clip("Mma_Idle") ?? lib.Clip("Fight_Idle");
            foreach (var v in dir.Views) v.root.gameObject.SetActive(false);
            var chars = lib.characters;
            for (int page = 0; page * 8 < chars.Length; page++)
            {
                var players = new List<SimpleClipPlayer>();
                var names = new List<string>();
                int n = Mathf.Min(8, chars.Length - page * 8);
                for (int i = 0; i < n; i++)
                {
                    var ch = chars[page * 8 + i];
                    var p = new SimpleClipPlayer(ch.prefab, null, 1.8f / Mathf.Max(.5f, ch.height));
                    p.instance.transform.SetPositionAndRotation(new Vector3((i - (n - 1) * .5f) * .62f, 0, -1.2f), Quaternion.LookRotation(Vector3.back));
                    if (idle != null && p.Valid) p.Play(idle.clip, .4f + i * .1f);
                    players.Add(p); names.Add(ch.key);
                }
                cam.transform.SetPositionAndRotation(new Vector3(0, 1.25f, -4.3f), Quaternion.LookRotation(new Vector3(0, .95f, -1.2f) - new Vector3(0, 1.25f, -4.3f)));
                Shot(cam, rt, "14_roster_" + (page + 1));
                Info("roster page " + (page + 1) + ": " + string.Join(", ", names));
                foreach (var p in players) p.Destroy();
            }
            foreach (var v in dir.Views) v.root.gameObject.SetActive(true);
        }

        /// <summary>In procedural (clinch/ground) poses each owner model must face the way the pose solver says its pelvis faces.</summary>
        static void FacingCheck(OctagonFightDirector dir, string what)
        {
            for (int i = 0; i < 2; i++)
            {
                var v = dir.Views[i];
                if (v.rig == null) continue;
                var want = Vector3.ProjectOnPlane(v.poser.pose.pelvisRot * Vector3.forward, Vector3.up);
                if (want.magnitude < .5f) { Info($"{what}: fighter {i} lying (pelvis faces up), facing not compared"); continue; }
                float dot = Vector3.Dot(v.rig.BodyForward, want.normalized);
                Check(dot > .5f, $"{what}: fighter {i} model faces its pose (dot {dot:0.00}, bind yaw {v.rig.BindFacingDegrees:0})");
            }
        }

        static void PoseReport(OctagonFightDirector dir, int i, string what)
        {
            var v = dir.Views[i]; var p = v.poser.pose;
            if (v.rig == null) return;
            string F(Vector3 x) => $"({x.x:0.00},{x.y:0.00},{x.z:0.00})";
            void Row(string n, Vector3 want, HumanBodyBones b) { var t = v.Bone(b); Info($"{what} {n}: pose {F(want)} bone {(t != null ? F(t.position) : "-")}"); }
            Info($"{what}: fighter pos {F(dir.Sim.f[i].pos)} yaw {dir.Sim.f[i].yaw * Mathf.Rad2Deg:0}");
            Row("pelvis", p.pelvis, HumanBodyBones.Hips); Row("neck", p.neck, HumanBodyBones.Neck); Row("head", p.head, HumanBodyBones.Head);
            Row("shoulderL", p.shoulderL, HumanBodyBones.LeftUpperArm); Row("elbowL", p.elbowL, HumanBodyBones.LeftLowerArm); Row("handL", p.handL, HumanBodyBones.LeftHand);
            Row("kneeL", p.kneeL, HumanBodyBones.LeftLowerLeg); Row("ankleL", p.ankleL, HumanBodyBones.LeftFoot);
            Row("kneeR", p.kneeR, HumanBodyBones.RightLowerLeg); Row("ankleR", p.ankleR, HumanBodyBones.RightFoot);
        }

        static void Settle(OctagonFightDirector dir, float dist)
        {
            var sim = dir.Sim;
            sim.clinch = null; sim.ground = null;
            sim.phase = FightPhase.Fighting;
            for (int i = 0; i < 2; i++)
            {
                var s = sim.f[i];
                s.mode = FighterMode.Neutral; s.move = null; s.modeTime = 0; s.role = GrappleRole.None;
                s.hp = 100; s.stamina = s.maxStamina = 100; s.daze = 0; s.guard = GuardLevel.None; s.counterWindow = 0; s.buffer = ActionRequest.None;
                s.pos = new Vector3(i == 0 ? -dist / 2 : dist / 2, 0, .3f); s.vel = Vector3.zero;
                s.yaw = i == 0 ? Mathf.PI / 2 : -Mathf.PI / 2;
            }
            sim.events.Clear();
            for (int k = 0; k < 20; k++) { sim.Tick(default, default); sim.events.Clear(); dir.DebugRender(FightSim.Dt); }
        }

        static void Scripted(OctagonFightDirector dir, float dist, int at, Func<FighterCommand> a, Func<FighterCommand> b, FightEventType until, string name)
        {
            Settle(dir, dist);
            var sim = dir.Sim;
            bool seen = false;
            for (int t = 0; t < 60 && !seen; t++)
            {
                var ca = t == at ? a() : default;
                var cb = b != null ? (t == at ? b() : (b().block ? new FighterCommand { block = true } : default)) : default;
                sim.Tick(ca, cb);
                foreach (var e in sim.events) if (e.type == until) seen = true;
                dir.DebugProcessEvents();
                dir.DebugRender(FightSim.Dt);
            }
            if (!seen) Fail($"capture {name}: expected {until} did not happen");
            // two more ticks so the pose shows the contact/aftermath rather than the exact trace frame
            for (int t = 0; t < 2; t++) { sim.Tick(default, default); dir.DebugProcessEvents(); dir.DebugRender(FightSim.Dt); }
            Shot(dir.FightCam, dir.FightCam.targetTexture, name);
        }

        static void Drive(OctagonFightDirector dir, int ticks, Func<int, FighterCommand> a, Func<int, FighterCommand> b)
        {
            for (int t = 0; t < ticks; t++)
            {
                dir.Sim.Tick(a != null ? a(t) : default, b != null ? b(t) : default);
                dir.DebugProcessEvents();
                dir.DebugRender(FightSim.Dt);
            }
        }

        static void StepBrains(OctagonFightDirector dir, int ticks, object _)
        {
            var sim = dir.Sim;
            var a = new CpuBrain(0, Difficulty.Normal, 5);
            var b = new CpuBrain(1, Difficulty.Normal, 6);
            sim.phase = FightPhase.Fighting;
            for (int t = 0; t < ticks && sim.phase != FightPhase.Over; t++)
            {
                sim.Tick(a.Finalize(a.Think(sim)), b.Finalize(b.Think(sim)));
                a.PostTick(sim); b.PostTick(sim);
                dir.DebugProcessEvents();
                if (t % 4 == 0) dir.DebugRender(FightSim.Dt * 4);
            }
        }

        static void Shot(Camera cam, RenderTexture rt, string name)
        {
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
