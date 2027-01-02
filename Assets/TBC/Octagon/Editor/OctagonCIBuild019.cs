using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TBC.Octagon.Editor
{
    public static partial class OctagonCI
    {
        // ------------------------------------------------------------------ Build 019: the overhaul

        static void Labs019(OctagonFightDirector dir, Camera cam, RenderTexture rt, Func<string, bool> want)
        {
            if (want("feet019")) { Feet019(dir, cam, rt); Lap("feet019"); }
            if (want("comfort019")) { Comfort019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("comfort019"); }
            if (want("save019")) { Save019(dir.Data); Lap("save019"); }
            if (want("danger019")) { Danger019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("danger019"); }
            if (want("warm019")) { Warm019(dir); Lap("warm019"); }
            if (want("coach019")) { Coach019(dir, cam, rt); hudRef = null; cam.targetTexture = rt; Lap("coach019"); }
        }

        static readonly string[] ComfortKeys = { "octagon.vol.music", "octagon.vol.hits", "octagon.vol.crowd", "octagon.vol.voice", "octagon.shake", "octagon.flashes", "octagon.largetext", "octagon.tips" };

        /// <summary>The player's own sound and comfort settings, put back after a lab that changes them.</summary>
        static Dictionary<string, int> KeepComfort() => ComfortKeys.Where(PlayerPrefs.HasKey).ToDictionary(k => k, k => PlayerPrefs.GetInt(k));
        static void RestoreComfort(Dictionary<string, int> kept)
        {
            foreach (var k in ComfortKeys) { if (kept.TryGetValue(k, out var v)) PlayerPrefs.SetInt(k, v); else PlayerPrefs.DeleteKey(k); }
            SoundMix.Load(); Comfort.Load();
        }

        /// <summary>"-labMoves comfort019": SOUND &amp; COMFORT. The four volumes step down and off and back to full, the music and the crowd duck
        /// under the announcer and come back, the shake is trauma (a big hit is not made small by a little one after it) and follows SCREEN SHAKE,
        /// the flashes follow FLASHES, TEXT: LARGE makes the help and the stats bigger, and the second page of SETTINGS opens, fits and goes back.</summary>
        static void Comfort019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var kept = KeepComfort();
            try
            {
                foreach (var k in ComfortKeys) PlayerPrefs.DeleteKey(k);
                SoundMix.Load(); Comfort.Load();
                Check(SoundMix.Music == 1f && SoundMix.Hits == 1f && SoundMix.Crowd == 1f && SoundMix.Voice == 1f, "comfort019: a new phone has every volume at full");
                Check(Comfort.ShakeGain == 1f && Comfort.FlashGain == 1f && !Comfort.LargeText && Comfort.Tips, "comfort019: and full shake, full flashes, normal text, tips on");
                var seen = new List<string>();
                for (int i = 0; i < 5; i++) { SoundMix.Next(SoundMix.Bus.Music); seen.Add(SoundMix.Label(SoundMix.Bus.Music)); }
                Info("comfort019: MUSIC steps " + string.Join(" > ", seen));
                Check(seen[0] == "MUSIC: 75%" && seen[3] == "MUSIC: OFF" && seen[4] == "MUSIC: 100%", "comfort019: MUSIC steps 75, 50, 25, OFF and back to 100 (" + string.Join(", ", seen) + ")");
                SoundMix.Set(SoundMix.Bus.Hits, 2);
                Check(Mathf.Abs(SoundMix.Hits - .25f) < 1e-4f, $"comfort019: HITS at 50% plays at a quarter of the power (the ear hears it about half as loud): {SoundMix.Hits:0.00}");
                SoundMix.Load();
                Check(SoundMix.Step(SoundMix.Bus.Hits) == 2, "comfort019: the volumes are kept on the phone");
                for (int i = 0; i < 60; i++) SoundMix.UpdateDuck(true, 1f / 60);
                float down = SoundMix.Duck;
                for (int i = 0; i < 30; i++) SoundMix.UpdateDuck(false, 1f / 60);
                float half = SoundMix.Duck;
                for (int i = 0; i < 150; i++) SoundMix.UpdateDuck(false, 1f / 60);
                Info($"comfort019: under the announcer the music and crowd go to {down:0.00} in a second, {half:0.00} half a second after he stops, {SoundMix.Duck:0.00} after three");
                Check(Mathf.Abs(down - SoundMix.DuckTo) < .02f && half < .9f && SoundMix.Duck > .99f, "comfort019: the music and the crowd duck quickly under the announcer and come back slowly");

                var fcam = dir.DebugFightCamera;
                fcam.Shake(FightCamera.ShakeFull); float big = fcam.ShakeNow;
                fcam.Shake(.02f); float after = fcam.ShakeNow;
                Check(Mathf.Abs(big - FightCamera.ShakeMax) < 1e-4f && after >= big - 1e-4f, $"comfort019: a KO shakes the most ({big:0.000} m) and a jab right after does not make it smaller ({after:0.000})");
                fcam.Shake(0f);
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: LOW" && Comfort.ShakeGain < .5f, "comfort019: SCREEN SHAKE: LOW");
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: OFF" && Comfort.ShakeGain == 0f, "comfort019: SCREEN SHAKE: OFF");
                Comfort.NextShake(); Check(Comfort.ShakeLabel == "SCREEN SHAKE: FULL", "comfort019: and back to FULL");
                Comfort.ToggleFlashes(); Check(Comfort.FlashGain < .5f && Comfort.FlashLabel == "FLASHES: REDUCED", "comfort019: FLASHES: REDUCED");
                Comfort.ToggleFlashes();

                dir.DebugFrontEnd("main", 0, 1);
                dir.DebugAttachHud(); hudRef = dir.DebugHud;
                var hud = dir.DebugHud;
                dir.DebugHudAction("settings");
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Shot(cam, rt, "comfort019_settings");
                dir.DebugHudAction("settings-more");
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Check(hud.SettingsPage == 1 && hud.CurrentSettingsIds[0] == "vol-music", "comfort019: SOUND & COMFORT opens the second page of SETTINGS");
                Shot(cam, rt, "comfort019_comfort");
                int before = hud.DebugReadableSize(0);
                dir.DebugHudAction("textsize");
                int large = hud.DebugReadableSize(0);
                for (int f = 0; f < 6; f++) { hud.UpdateFrontEnd(1f / 30); dir.DebugRender(1f / 30, true); }
                Shot(cam, rt, "comfort019_comfort_large");
                Check(Comfort.LargeText && large > before, $"comfort019: TEXT: LARGE makes the help text bigger ({before} to {large})");
                dir.DebugHudAction("textsize");
                Check(hud.DebugReadableSize(0) == before, "comfort019: and NORMAL puts it back");
                dir.DebugHudAction("settings-more");
                Check(hud.SettingsPage == 0, "comfort019: BACK TO SETTINGS goes back to the first page");
            }
            finally { RestoreComfort(kept); }
        }

        /// <summary>"-labMoves save019": the career save keeps a backup of the last good save. A save damaged later (cut short, empty) loads the
        /// backup instead of losing the career; with every file damaged it says there is no career rather than crash; DELETE removes them all.</summary>
        static void Save019(CombatData data)
        {
            CareerEngine.SavePathOverride = CareerTestSave;
            try
            {
                CareerEngine.DeleteSave();
                var c = CareerEngine.Create(TestSpec(), 1234, data.fighters);
                Check(c.Save(), "save019: a new career saves");
                Check(!File.Exists(CareerTestSave + ".bak"), "save019: the first save has nothing to back up");
                string name = c.S.me.nickname;
                c.S.me.nickname = name + " II";
                Check(c.Save() && File.Exists(CareerTestSave + ".bak"), "save019: the second save keeps the first one as a backup");
                string good = File.ReadAllText(CareerTestSave);
                File.WriteAllText(CareerTestSave, good.Substring(0, good.Length / 2)); // the phone died half way through writing
                var back = CareerEngine.Load();
                Check(back != null && CareerEngine.LoadedFromBackup && back.S.me.nickname == name, $"save019: a save cut in half loads the backup (name {back?.S.me.nickname}, from backup {CareerEngine.LoadedFromBackup})");
                File.WriteAllText(CareerTestSave, "");
                Check(CareerEngine.Load() != null, "save019: an empty save loads the backup too");
                File.WriteAllText(CareerTestSave + ".bak", "{");
                Check(CareerEngine.Load() == null, "save019: with the save and its backup both damaged there is no career (and no crash)");
                File.WriteAllText(CareerTestSave, good);
                var ok = CareerEngine.Load();
                Check(ok != null && !CareerEngine.LoadedFromBackup && ok.S.me.nickname == name + " II", "save019: a good save loads itself, not the backup");
                CareerEngine.DeleteSave();
                Check(!CareerEngine.HasSave && !File.Exists(CareerTestSave + ".bak") && !File.Exists(CareerTestSave + ".tmp"), "save019: DELETE removes the save, the backup and a half-written one");
            }
            finally { CareerEngine.DeleteSave(); CareerEngine.SavePathOverride = null; }
        }

        /// <summary>"-labMoves danger019": the heartbeat. It starts at 30 health or 70 daze and stops only past 36 and under 55 (no flicker at the
        /// edge), beats faster the worse it gets, lights the red edge of the screen, and is not there in a CPU-vs-CPU fight.</summary>
        static void Danger019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            bool on = false; var trace = new List<string>();
            foreach (var hp in new[] { 50f, 31f, 30f, 33f, 35f, 36f, 31f, 29f })
            {
                on = OctagonFightDirector.DangerNext(on, hp, 0f); trace.Add($"{hp:0}:{(on ? "ON" : "off")}");
            }
            Info("danger019: health trace " + string.Join(" ", trace));
            Check(trace[2] == "30:ON" && trace[3] == "33:ON" && trace[4] == "35:ON" && trace[5] == "36:off" && trace[6] == "31:off" && trace[7] == "29:ON",
                "danger019: on at 30 health, stays on up to 35, off at 36, back on under 30 (" + string.Join(" ", trace) + ")");
            Check(OctagonFightDirector.DangerNext(false, 80f, 70f) && OctagonFightDirector.DangerNext(true, 80f, 60f) && !OctagonFightDirector.DangerNext(true, 80f, 55f),
                "danger019: a daze of 70 starts it too, and it lasts until the daze is down to 55");

            dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
            Settle(dir, 2.4f);
            var sim = dir.Sim;
            int beats0 = dir.DebugBeats;
            for (int t = 0; t < 180; t++) { sim.f[0].hp = 24f; Drive(dir, 1, _ => default, _ => default); }
            int slow = dir.DebugBeats - beats0;
            Shot(cam, rt, "danger019_hurt");
            Info("danger019: edge " + dir.DebugHud.DebugDangerEdge());
            beats0 = dir.DebugBeats;
            for (int t = 0; t < 180; t++) { sim.f[0].hp = 9f; Drive(dir, 1, _ => default, _ => default); }
            int fast = dir.DebugBeats - beats0;
            Info($"danger019: in 3 s at 24 health {slow} beats, at 9 health {fast}; edge {dir.DebugHud.DangerNow:0.00}");
            Check(dir.DebugDanger && slow >= 2 && fast > slow, $"danger019: hurt, the heart beats ({slow} in 3 s) and faster when nearly out ({fast})");
            Check(dir.DebugHud.DangerNow > .5f, $"danger019: the red edge is up ({dir.DebugHud.DangerNow:0.00})");
            for (int t = 0; t < 120; t++) { sim.f[0].hp = 80f; sim.f[0].daze = 0f; Drive(dir, 1, _ => default, _ => default); }
            Check(!dir.DebugDanger && dir.DebugHud.DangerNow < .05f, $"danger019: healthy again, it stops and the edge fades ({dir.DebugHud.DangerNow:0.00})");
            sim.f[0].hp = 100f;
        }

        /// <summary>"-labMoves warm019": the title screen draws each fight effect once (behind the title picture) and leaves the grade as it was.</summary>
        static void Warm019(OctagonFightDirector dir)
        {
            dir.DebugFrontEnd("title", 0, 1);
            float rocked = dir.DebugWarmUp();
            Check(dir.DebugWarmed >= OctagonFightDirector.WarmFrames, $"warm019: the title screen warms the fight effects ({dir.DebugWarmed} frames)");
            Check(rocked == 0f, $"warm019: and puts the picture back (rocked {rocked})");
        }

        static FightEvent Ev(FightEventType type, int attacker, int defender, MoveDef move = null) => new FightEvent { type = type, attacker = attacker, defender = defender, move = move };

        /// <summary>"-labMoves coach019": the corner coach. Each stuck sign gives its tip once the action calms down, one tip at a time, two in a
        /// fight at most, never while a hold is on, never again on this phone; defending stops the BLOCK tip; and the card reads and fits.</summary>
        static void Coach019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            CornerCoach.DebugForget = true;
            try
            {
                var jab = data.Move("jab"); var low = data.Move("low_kick");
                FightSim Calm() { var s = New017(data, 7); s.phase = FightPhase.Fighting; return s; }
                string Run(Action<CornerCoach> feed, FightSim sim = null, float seconds = 2f)
                {
                    var c = new CornerCoach(); sim ??= Calm(); feed(c);
                    for (float t = 0; t < seconds; t += FightSim.Dt) if (c.Tick(sim, FightSim.Dt)) return c.Showing;
                    return c.Showing ?? "";
                }
                Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "block", "coach019: six head shots taken without defending: KEEP YOUR HANDS UP");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.Blocked, 1, 0, jab)); for (int i = 0; i < 8; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "", "coach019: a player who blocks gets no block tip");
                Check(Run(c => { for (int i = 0; i < 2; i++) c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0)); }) == "sprawl", "coach019: taken down twice: STOP THE TAKEDOWN");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.SubTap, 1, 0)); c.OnEvent(Ev(FightEventType.SubEscape, 0, 1)); }) == "grip", "coach019: a tap and a hold escaped: WIN THE GRIP BATTLE");
                Check(Run(c => { for (int i = 0; i < 4; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, low)); }) == "check", "coach019: four low kicks taken unchecked: CHECK THE LOW KICKS");
                Check(Run(c => { c.OnEvent(Ev(FightEventType.RoundEnd, 0, 0)); c.OnEvent(Ev(FightEventType.RoundStart, 0, 0)); }) == "clinch", "coach019: a round without a clinch: TRY THE CLINCH");
                {
                    var sim = New017(data, 8); Square016(sim, .8f);
                    sim.Tick(new FighterCommand(), new FighterCommand()); sim.phase = FightPhase.Fighting;
                    sim.ground = new GroundState(); sim.f[0].role = GrappleRole.Bottom;
                    var c = new CornerCoach(); string got = "";
                    for (float t = 0; t < CornerCoach.BottomStuck + 2f; t += FightSim.Dt) if (c.Tick(sim, FightSim.Dt)) got = c.Showing;
                    Check(got == "bottom", "coach019: fifteen seconds stuck underneath: GET OUT FROM UNDER (" + got + ")");
                }
                {
                    var c = new CornerCoach(); var sim = Calm();
                    for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab));
                    bool early = false;
                    for (int k = 0; k < 20; k++) { c.OnEvent(Ev(FightEventType.Hit, 0, 1, jab)); early |= c.Tick(sim, .05f); } // a flurry
                    Check(!early, "coach019: no tip in the middle of a flurry");
                    bool later = false; for (float t = 0; t < 2f && !later; t += FightSim.Dt) later = c.Tick(sim, FightSim.Dt);
                    Check(later && c.Showing == "block", "coach019: it comes once the action calms down");
                    c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0)); c.OnEvent(Ev(FightEventType.TakedownLanded, 1, 0));
                    for (float t = 0; t < 3f; t += FightSim.Dt) c.Tick(sim, FightSim.Dt);
                    Check(c.Showing == "block", "coach019: one tip at a time: the next waits");
                    c.OnEvent(Ev(FightEventType.SubTap, 1, 0)); c.OnEvent(Ev(FightEventType.SubTap, 1, 0));
                    for (float t = 0; t < 20f; t += FightSim.Dt) c.Tick(sim, FightSim.Dt);
                    Check(c.ShownThisFight == CornerCoach.PerFight, $"coach019: two tips in a fight at most ({c.ShownThisFight})");
                }
                CornerCoach.DebugForget = false;
                var kept = KeepComfort();
                var seenKeys = CornerCoach.Ids.Where(id => PlayerPrefs.HasKey("octagon.coach." + id)).ToDictionary(id => id, id => PlayerPrefs.GetInt("octagon.coach." + id));
                try
                {
                    CornerCoach.ForgetAll();
                    Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "block", "coach019: a phone that never saw the block tip gets it");
                    Check(Run(c => { for (int i = 0; i < 6; i++) c.OnEvent(Ev(FightEventType.Hit, 1, 0, jab)); }) == "", "coach019: and never again");

                    // the card, on the fight screen, on touch, then with TEXT: LARGE
                    CornerCoach.ForgetAll();
                    dir.DebugStartFight(0, 0, 1); dir.DebugAttachHud(); hudRef = dir.DebugHud;
                    Settle(dir, 2.4f);
                    var hud = dir.DebugHud; var device = hud.Device;
                    hud.Device = PromptDevice.Touch; // the phone's words
                    foreach (var id in CornerCoach.Ids)
                    {
                        hud.CoachShow(id);
                        for (int f = 0; f < 20; f++) dir.DebugRender(1f / 30);
                        Info("coach019: " + hud.DebugCoach);
                        if (id == "grip" || id == "bottom") Shot(cam, rt, "coach019_" + id);
                    }
                    if (!Comfort.LargeText) Comfort.ToggleLargeText();
                    hud.ApplyTextSize(); hud.CoachShow("bottom");
                    for (int f = 0; f < 20; f++) dir.DebugRender(1f / 30);
                    Shot(cam, rt, "coach019_bottom_large");
                    hud.CoachHide(); hud.Device = device;
                    // the whole loop in a fight: a player who only eats jabs hears from the corner
                    Comfort.Tips = true;
                    dir.DebugStartFight(0, 0, 1);
                    Settle(dir, 1.0f);
                    var coach = dir.DebugCoach; string shown = null;
                    var sim = dir.Sim; float secs = 0f;
                    for (int t = 0; t < 60 * 60 && shown == null; t++)
                    {
                        // the CPU fights, the player stands there (kept on his feet so the fight goes on)
                        sim.f[0].hp = 100f; sim.f[0].daze = 0f;
                        dir.DebugPlayFrame(FightSim.Dt); secs += FightSim.Dt;
                        if (coach.Showing != null) shown = coach.Showing;
                    }
                    Info($"coach019: a player who does nothing hears from the corner after {secs:0} s: {dir.DebugHud.DebugCoach}");
                    Check(shown != null && dir.DebugHud.DebugCoach.StartsWith(shown), $"coach019: in a real fight the corner speaks up to a player who does nothing (tip {shown})");
                }
                finally
                {
                    foreach (var id in CornerCoach.Ids) { if (seenKeys.TryGetValue(id, out var v)) PlayerPrefs.SetInt("octagon.coach." + id, v); else PlayerPrefs.DeleteKey("octagon.coach." + id); }
                    RestoreComfort(kept);
                    dir.DebugHud.ApplyTextSize();
                }
            }
            finally { CornerCoach.DebugForget = false; }
        }

        /// <summary>"-labMoves feet019": a planted foot's slide, walking forward and back, on every fighter the game draws with a body (the
        /// octagon-mma-fighting bar: no worse than Build 018's 3.9 cm; the goal is under 2). For the worst plant it says why: the other foot in a
        /// step, the leg at full stretch, or the footwork easing in or out.</summary>
        static void Feet019(OctagonFightDirector dir, Camera cam, RenderTexture rt)
        {
            var data = dir.Data;
            float worstAll = 0f; string worstWho = "";
            int opp = Array.FindIndex(data.fighters, f => f.id == "tp");
            for (int who = 0; who < data.fighters.Length; who++)
            {
                if (data.fighters[who].trainingPartner) continue;
                dir.DebugStartFight(0, who, who == opp ? Array.FindIndex(data.fighters, f => f.id == "clepto") : opp);
                foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                var v0 = dir.DebugView(0);
                if (v0.rig == null) { Info($"feet019: {data.fighters[who].id} has no animated body"); continue; }
                foreach (var (name, go) in new[] { ("forward", new Vector2(0, PlayerInput.KeyWalk)), ("back", new Vector2(0, -PlayerInput.KeyWalk)) })
                {
                    Settle(dir, 2.6f);
                    Drive(dir, 30, _ => default, _ => default);
                    Transform[] feet = { v0.Bone(HumanBodyBones.LeftFoot), v0.Bone(HumanBodyBones.RightFoot) };
                    Transform[] hips = { v0.Bone(HumanBodyBones.LeftUpperLeg), v0.Bone(HumanBodyBones.RightUpperLeg) };
                    Transform[] knees = { v0.Bone(HumanBodyBones.LeftLowerLeg), v0.Bone(HumanBodyBones.RightLowerLeg) };
                    var was = new Vector3[2]; var planted = new bool[2]; var slide = new float[2];
                    var why = new StringBuilder[2] { new StringBuilder(), new StringBuilder() };
                    float worst = 0f; string worstWhy = ""; int plants = 0;
                    for (int t = 0; t < 150; t++)
                    {
                        Drive(dir, 1, _ => new FighterCommand { move = go }, _ => default);
                        float floorY = Mathf.Min(feet[0].position.y, feet[1].position.y);
                        for (int s = 0; s < 2; s++)
                        {
                            var p = feet[s].position;
                            bool down = !v0.rig.Stepping(s) && p.y < floorY + .03f;
                            if (down && planted[s])
                            {
                                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(was[s].x, was[s].z));
                                slide[s] += d;
                                if (d > .002f)
                                {
                                    float leg = Vector3.Distance(hips[s].position, knees[s].position) + Vector3.Distance(knees[s].position, p);
                                    float reach = Vector3.Distance(hips[s].position, v0.rig.PlantOf(s)) / Mathf.Max(.01f, leg);
                                    why[s].Append($"[t{t} {d * 100:0.0}cm w{v0.rig.FootworkWeight:0.00} {v0.rig.FootworkWhy} other{(v0.rig.Stepping(1 - s) ? "Step" : "Down")} reach{reach:0.00}]");
                                }
                            }
                            if (!down && planted[s]) { if (slide[s] > worst) { worst = slide[s]; worstWhy = (s == 0 ? "L " : "R ") + why[s]; } plants++; slide[s] = 0f; why[s].Clear(); }
                            if (down && !planted[s]) { slide[s] = 0f; why[s].Clear(); }
                            planted[s] = down; was[s] = p;
                        }
                    }
                    for (int s = 0; s < 2; s++) if (slide[s] > worst) { worst = slide[s]; worstWhy = (s == 0 ? "L " : "R ") + why[s]; }
                    Info($"feet019: {data.fighters[who].id} {name}: worst planted slide {worst * 100:0.0} cm ({plants} plants) {worstWhy}");
                    if (worst > worstAll) { worstAll = worst; worstWho = data.fighters[who].id + " " + name; }
                }
            }
            Check(worstAll < .02f, $"feet019: on every fighter, walking forward and back, a planted foot slides at most {worstAll * 100:0.0} cm (goal under 2; Build 018: 3.9; worst {worstWho})");
        }
    }
}
