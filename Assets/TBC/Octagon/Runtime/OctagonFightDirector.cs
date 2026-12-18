using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TBC.Octagon
{
    /// <summary>
    /// Entry point for the native Build 002 scene. Owns the fixed 60 Hz simulation loop, render interpolation,
    /// presentation, menus and quality presets. Build001 (Assets/Scenes/Build001.unity) is untouched and still playable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class OctagonFightDirector : MonoBehaviour
    {
        enum AppState { Menu, Walkout, Fight, Paused, PostFight, Replay, Results }

        static readonly string[] ModeNames = { "MODE: FIGHT", "MODE: TRAINING · SPARRING", "MODE: TRAINING · DEFENSE DRILL", "MODE: TRAINING · PADS", "MODE: WATCH CPU vs CPU" };
        static readonly int[] RoundOptions = { 1, 3, 5 };
        const string BuildLabel = "Build 006 · 0.6.0";
        const float WalkoutSplit = 2.3f; // seconds per fighter on the tale of the tape

        public CombatData Data { get; private set; }
        public FightSim Sim { get; private set; }
        public Camera FightCam => cam;
        public bool Booted { get; private set; }
        public FighterView[] Views => views;

        MaterialLibrary mats;
        Arena arena;
        Camera cam;
        FightCamera fcam;
        FightAudio sfx;
        MenuMusic music;
        ImpactFx fx;
        BroadcastLook look;
        FightFx fightFx;
        float walkT, fxScale = 1f;
        bool finishShot;
        OctagonHud hud;
        readonly PlayerInput input = new PlayerInput();
        CpuBrain brainA, brainB;
        readonly FighterView[] views = new FighterView[2];
        readonly FighterState[] prev = { new FighterState(), new FighterState() };
        readonly FighterState[] view = { new FighterState(), new FighterState() };
        float acc;
        AppState state;
        QualityPreset quality;
        bool debug, muted;
        int pIdx, cIdx = 1, modeIdx, roundIdx = 1;
        // front end (title -> main menu -> fighter select -> VS -> fight)
        string fe = "title";
        int mainFocus, settingsRow, attractP = -1, attractC = -1;
        bool settingsOpen, pickingOpp, altLook, titleFight;
        float feTimer;
        GameObject belt;
        SimpleClipPlayer cardGirl;
        float cardGirlT;
        Difficulty difficulty = Difficulty.Normal;
        float fpsSmooth = 60, simMs;
        int fpsMode;            // 0 auto (by quality), 1 = 30, 2 = 60, 3 = 120 fps
        string layoutReturn = "main";
        static readonly string[] FpsLabels = { "FRAME RATE: AUTO", "FRAME RATE: 30", "FRAME RATE: 60", "FRAME RATE: 120" };
        string announceCache = "";

        // replay ring
        const int RingTicks = 240;
        FighterState[,] ring;
        GroundState[] ringGround;
        int ringHead, ringCount;
        float replayCursor, postTimer;
        int replayLength;

        void Awake() { if (!Booted) Boot(); }

        public void Boot()
        {
            Booted = true;
            if (Application.isPlaying)
            {
                QualitySettings.vSyncCount = 0;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                if (Application.isMobilePlatform)
                {
                    Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                    Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                    Screen.orientation = ScreenOrientation.AutoRotation;
                }
            }
            Data = CombatData.Load();
            mats = new MaterialLibrary();
            quality = (QualityPreset)PlayerPrefs.GetInt("octagon.quality", Application.isMobilePlatform ? (int)QualityPreset.Performance : (int)QualityPreset.Quality);
            muted = PlayerPrefs.GetInt("octagon.muted", 0) == 1;
            Haptics.Level = Mathf.Clamp(PlayerPrefs.GetInt("octagon.haptics", 2), 0, 2);
            fpsMode = Mathf.Clamp(PlayerPrefs.GetInt("octagon.fps", 0), 0, 3);
            pIdx = Mathf.Clamp(PlayerPrefs.GetInt("octagon.player", 0), 0, Data.fighters.Length - 1);
            cIdx = Mathf.Clamp(PlayerPrefs.GetInt("octagon.cpu", 1), 0, Data.fighters.Length - 1);
            if (cIdx == pIdx) cIdx = (pIdx + 1) % Data.fighters.Length;

            var camGo = new GameObject("Fight camera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.018f, .022f, .032f);
            cam.nearClipPlane = .1f; cam.farClipPlane = 60f; cam.fieldOfView = 42f;
            cam.allowDynamicResolution = true;
            if (Application.isPlaying) camGo.AddComponent<AudioListener>();
            var ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null) ucd.renderPostProcessing = true; // BroadcastLook sets the grade, AA and dithering per quality preset
            fcam = new FightCamera(cam);

            arena = ArenaBuilder.Build(transform, mats, quality);
            look = new BroadcastLook(transform, cam);
            look.ApplyQuality(quality);
            look.CaptureReflections(); // the lit, empty arena (fighters are spawned after this)
            sfx = new FightAudio(transform) { Muted = muted };
            music = new MenuMusic(transform) { Muted = muted };
            fx = new ImpactFx(transform, mats);
            fightFx = new FightFx(transform, mats, quality) { Blood = PlayerPrefs.GetInt("octagon.blood", 1) == 1 };
            hud = new OctagonHud(transform) { ShowTouchControls = Application.isMobilePlatform };
            hud.OnAction = OnHudAction;
            ApplyQuality();
            EnterMenu();
        }

        // ------------------------------------------------------------ setup
        FightConfig MakeConfig(bool attract)
        {
            var c = new FightConfig
            {
                fighterA = Data.fighters[pIdx].id, fighterB = Data.fighters[cIdx].id,
                rounds = titleFight && !attract ? 5 : RoundOptions[roundIdx], roundSeconds = Data.rules.roundSeconds,
                difficulty = difficulty, seed = Random.Range(1, int.MaxValue)
            };
            if (attract) { c.training = true; c.drill = TrainingDrill.Sparring; return c; }
            switch (modeIdx)
            {
                case 1: c.training = true; c.drill = TrainingDrill.Sparring; break;
                case 2: c.training = true; c.drill = TrainingDrill.Defense; break;
                case 3: c.training = true; c.drill = TrainingDrill.Pads; break;
            }
            return c;
        }

        void BuildFight(FightConfig config, bool cpuA)
        {
            for (int i = 0; i < 2; i++) views[i]?.Destroy();
            ClearCeremony();
            fightFx?.ClearCanvas();
            look?.SetFinish(0);
            finishShot = false;
            Sim = new FightSim(Data, config);
            for (int i = 0; i < 2; i++)
            {
                views[i] = new FighterView(transform, Sim.f[i].def, mats, true, i == 0 && altLook && !cpuA);
                prev[i].CopyFrom(Sim.f[i]); view[i].CopyFrom(Sim.f[i]);
            }
            // Build 006: each rig aims its strikes at the other fighter's rendered head and body
            if (views[0].rig != null && views[1].rig != null) { views[0].rig.Opponent = views[1].rig; views[1].rig.Opponent = views[0].rig; }
            brainB = new CpuBrain(1, config.difficulty, config.seed) { drill = config.drill };
            brainA = cpuA ? new CpuBrain(0, config.difficulty, config.seed + 99) : null;
            acc = 0;
            input.Clear();
            ring = new FighterState[RingTicks, 2];
            ringGround = new GroundState[RingTicks];
            for (int t = 0; t < RingTicks; t++) { ring[t, 0] = new FighterState(); ring[t, 1] = new FighterState(); }
            ringHead = ringCount = 0;
            fcam.Snap();
            foreach (var v in views) v.poser.Snap();
        }

        public void StartFightFromMenu()
        {
            careerFight = careerDrill = false;
            PlayerPrefs.SetInt("octagon.player", pIdx); PlayerPrefs.SetInt("octagon.cpu", cIdx);
            BuildFight(MakeConfig(false), modeIdx == 4);
            if (!Sim.config.training) { BeginWalkout(); return; }
            BeginFight();
        }

        /// <summary>Tale of the tape: a close-up and lower third for each corner while they taunt, then the fight.</summary>
        void BeginWalkout()
        {
            state = AppState.Walkout;
            walkT = 0;
            var a = Sim.f[0].def; var b = Sim.f[1].def;
            // same class: "<CLASS> MAIN EVENT"; mixed classes (the roster spans flyweight to heavyweight): open weight
            bool sameClass = !string.IsNullOrEmpty(a.weightClass) && string.Equals(a.weightClass, b.weightClass, System.StringComparison.OrdinalIgnoreCase);
            string bout = careerFight ? career.S.fight.billing : titleFight ? "LIGHTWEIGHT TITLE FIGHT" : sameClass ? a.weightClass.ToUpperInvariant() + " MAIN EVENT" : modeIdx == 4 ? "EXHIBITION" : "OPEN WEIGHT MAIN EVENT";
            string billing = bout + "  ·  " + Sim.config.rounds + " ROUND" + (Sim.config.rounds > 1 ? "S" : "");
            hud.SetTale(a, b, careerFight ? CareerEventLine() : "MOTOR CITY MMA  ·  FIGHT NIGHT  ·  McMORRAN ARENA, PORT HURON", billing, altLook && modeIdx != 4 && !careerFight);
            hud.ShowScreen("tale");
            sfx.Boom(.8f);
            fightFx.Excite(.6f);
        }

        void UpdateWalkout(float dt)
        {
            walkT += dt;
            bool skip = walkT > .35f && (input.ConfirmPressed || input.Any || input.PausePressed || hud.Touch.active && walkT > .6f);
            float end = WalkoutSplit * 2f + .9f;
            views[0].Override(walkT < WalkoutSplit ? "Taunt" : null, walkT);
            views[1].Override(walkT >= WalkoutSplit && walkT < WalkoutSplit * 2f ? "Taunt_2" : null, walkT - WalkoutSplit);
            hud.UpdateTale(walkT, WalkoutSplit);
            hud.UpdateBroadcastOnly(dt);
            var shot = walkT < WalkoutSplit ? FightCamera.Shot.WalkoutA : walkT < WalkoutSplit * 2f ? FightCamera.Shot.WalkoutB : FightCamera.Shot.Intro;
            float shotTime = walkT < WalkoutSplit ? walkT : walkT < WalkoutSplit * 2f ? walkT - WalkoutSplit : 0f; // the fight intro continues the crane from here
            RenderWorld(dt, shot, shotTime);
            if (skip || walkT >= end) { views[0].Override(null, 0); views[1].Override(null, 0); BeginFight(); }
        }

        void BeginFight()
        {
            state = AppState.Fight;
            hud.ShowScreen("fight");
            hud.ClearCallouts();
            fcam.Snap();
            string a = Sim.f[0].def.name, b = Sim.f[1].def.name;
            if (careerDrill) { hud.Announce("CAREER CAMP · " + CareerData.Session(drillSession).name + " · " + (int)DrillSeconds + " SECONDS"); return; }
            if (careerFight) { hud.Announce(career.S.fight.billing + (string.IsNullOrEmpty(careerWeigh) ? "" : " · " + careerWeigh)); return; }
            hud.Announce(Sim.config.training ? ModeNames[modeIdx].Replace("MODE: ", "") :
                (titleFight ? "TITLE FIGHT · " : "") + a + " vs " + b + " · " + Sim.config.rounds + " ROUND" + (Sim.config.rounds > 1 ? "S" : ""));
        }

        void EnterMenu() => EnterFrontEnd("title");

        /// <summary>Front-end screens. The CPU attract fight (the selected pair) keeps running behind the main menu.</summary>
        void EnterFrontEnd(string screen)
        {
            if (CareerTyping) EndEdit(false);
            if (InCareerBout) titleFight = false;
            careerFight = careerDrill = false;
            state = AppState.Menu;
            fe = screen;
            feTimer = 0;
            settingsOpen = false;
            if (screen == "select") pickingOpp = false;
            bool needAttract = Sim == null || attractP != pIdx || attractC != cIdx || brainA == null;
            if (screen != "select" && screen != "vs" && needAttract)
            {
                BuildFight(MakeConfig(true), true);
                attractP = pIdx; attractC = cIdx;
            }
            hud.ShowScreen(screen);
            RefreshMenu();
        }

        string ModeLine()
        {
            if (titleFight) return "TITLE FIGHT · 5 ROUNDS · THE BELT IS ON THE LINE";
            switch (modeIdx)
            {
                case 0: return "FIGHT NIGHT · " + RoundOptions[roundIdx] + " ROUND" + (RoundOptions[roundIdx] > 1 ? "S" : "");
                case 4: return "WATCH · CPU vs CPU";
                default: return ModeNames[modeIdx].Replace("MODE: ", "");
            }
        }

        void RefreshMenu()
        {
            var p = Data.fighters[pIdx]; var c = Data.fighters[cIdx];
            string diff = "CPU: " + difficulty.ToString().ToUpperInvariant();
            string rounds = modeIdx >= 1 && modeIdx <= 3 ? ModeNames[modeIdx].Replace("MODE: TRAINING · ", "DRILL: ") : titleFight ? "5 ROUNDS" : RoundOptions[roundIdx] + " ROUND" + (RoundOptions[roundIdx] > 1 ? "S" : "");
            hud.SetMain(p, c, mainFocus, settingsOpen, diff, "ROUNDS: " + RoundOptions[roundIdx], "QUALITY: " + quality.ToString().ToUpperInvariant(), muted,
                "Octagon Clash · " + BuildLabel + " · Motor City MMA", fightFx == null || fightFx.Blood, settingsRow,
                "CONTROLS: " + hud.SchemeLabel, HapticsLabel, FpsLabels[fpsMode]);
            hud.SetSelect(Data.fighters, pIdx, cIdx, pickingOpp, ModeLine(), rounds, diff, !string.IsNullOrEmpty(p.altModel), altLook);
            hud.SetVersus(p, c, altLook, titleFight ? "LIGHTWEIGHT TITLE FIGHT" : modeIdx == 4 ? "EXHIBITION" : modeIdx >= 1 && modeIdx <= 3 ? "TRAINING CAMP" : "MAIN EVENT",
                "McMORRAN ARENA\nPORT HURON, MICHIGAN\n" + ModeLine());
            string footer = "KEYS  WASD move · J jab · K cross · U hook · I uppercut · O kick · L low kick · SPACE block · SHIFT level · Q/E slip · G grab · X stance · P pause · R reset · ENTER fight";
            hud.SetMenu(p, c, views[0] != null ? views[0].ModelNote : "", views[1] != null ? views[1].ModelNote : "",
                ModeNames[modeIdx], "CPU: " + difficulty.ToString().ToUpperInvariant(), "ROUNDS: " + RoundOptions[roundIdx], "QUALITY: " + quality.ToString().ToUpperInvariant(), footer);
        }

        void ApplyQuality()
        {
            if (Application.isPlaying) Application.targetFrameRate = TargetFps();
            arena.ApplyQuality(quality);
            look?.ApplyQuality(quality);
            fightFx?.ApplyQuality(quality);
            var ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null) ucd.renderShadows = quality != QualityPreset.Performance;
            float scale = quality == QualityPreset.Performance ? .8f : quality == QualityPreset.Balanced ? .9f : 1f;
            if (Application.isPlaying) ScalableBufferManager.ResizeBuffers(scale, scale);
            PlayerPrefs.SetInt("octagon.quality", (int)quality);
        }

        /// <summary>Frame-rate cap: AUTO follows the quality preset; 120 only where the display can show it.</summary>
        public int TargetFps()
        {
            int display = Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            switch (fpsMode)
            {
                case 1: return 30;
                case 2: return 60;
                case 3: return Mathf.Min(120, Mathf.Max(60, display));
                default: return quality == QualityPreset.Performance ? 30 : 60;
            }
        }

        static string HapticsLabel => Haptics.Level >= 2 ? "HAPTICS: STRONG" : Haptics.Level == 1 ? "HAPTICS: LIGHT" : "HAPTICS: OFF";

        void OnHudAction(string id)
        {
            switch (id)
            {
                case "controls":
                    hud.SetScheme(hud.SwipeScheme ? "buttons" : "swipe");
                    RefreshMenu(); RefreshPause(); break;
                case "layout":
                    layoutReturn = state == AppState.Paused ? "pause" : "main";
                    hud.ShowScreen("layout"); break;
                case "layout-done":
                    hud.SaveTouchLayout();
                    if (layoutReturn == "pause" && state == AppState.Paused) { hud.ShowScreen("pause"); RefreshPause(); }
                    else { hud.ShowScreen(fe == "main" ? "main" : fe); RefreshMenu(); }
                    break;
                case "haptics":
                    Haptics.Level = (Haptics.Level + 2) % 3;
                    PlayerPrefs.SetInt("octagon.haptics", Haptics.Level);
                    Haptics.Play(HapticKind.Medium);
                    RefreshMenu(); RefreshPause(); break;
                case "fps":
                    fpsMode = (fpsMode + 1) % FpsLabels.Length;
                    PlayerPrefs.SetInt("octagon.fps", fpsMode);
                    ApplyQuality(); RefreshMenu(); break;
                case "title-start": EnterFrontEnd("main"); break;
                case "career": OpenCareer(); break;
                case "fightnight": titleFight = false; modeIdx = 0; EnterFrontEnd("select"); break;
                case "titlefight": titleFight = true; modeIdx = 0; EnterFrontEnd("select"); break;
                case "training": titleFight = false; modeIdx = 1; EnterFrontEnd("select"); break;
                case "watch": titleFight = false; modeIdx = 4; EnterFrontEnd("select"); break;
                case "settings": settingsOpen = !settingsOpen; settingsRow = 0; RefreshMenu(); break;
                case "blood":
                    if (fightFx != null) { fightFx.Blood = !fightFx.Blood; PlayerPrefs.SetInt("octagon.blood", fightFx.Blood ? 1 : 0); }
                    RefreshMenu(); break;
                case "back": EnterFrontEnd(fe == "select" ? "main" : "title"); break;
                case "side": pickingOpp = !pickingOpp; RefreshMenu(); break;
                case "look": altLook = !altLook; RefreshMenu(); break;
                case "random":
                {
                    int r = Random.Range(0, Data.fighters.Length);
                    if (pickingOpp) cIdx = r == pIdx ? (r + 1) % Data.fighters.Length : r; else pIdx = r == cIdx ? (r + 1) % Data.fighters.Length : r;
                    if (string.IsNullOrEmpty(Data.fighters[pIdx].altModel)) altLook = false;
                    RefreshMenu(); break;
                }
                case "vs-skip": if (fe == "vs") StartFightFromMenu(); break;
                case "p-prev": pIdx = Cycle(pIdx, -1, cIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "p-next": pIdx = Cycle(pIdx, 1, cIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "c-prev": cIdx = Cycle(cIdx, -1, pIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "c-next": cIdx = Cycle(cIdx, 1, pIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "mode": modeIdx = (modeIdx + 1) % ModeNames.Length; RefreshMenu(); break;
                case "difficulty": difficulty = (Difficulty)(((int)difficulty + 1) % 3); RefreshMenu(); break;
                case "rounds":
                    if (fe == "select" && modeIdx >= 1 && modeIdx <= 3) modeIdx = modeIdx % 3 + 1;
                    else if (!(fe == "select" && titleFight)) roundIdx = (roundIdx + 1) % RoundOptions.Length;
                    RefreshMenu(); break;
                case "quality": quality = (QualityPreset)(((int)quality + 1) % 3); ApplyQuality(); RefreshMenu(); RefreshPause(); break;
                case "mute": muted = !muted; sfx.Muted = music.Muted = muted; PlayerPrefs.SetInt("octagon.muted", muted ? 1 : 0); RefreshPause(); RefreshMenu(); break;
                case "start":
                    if (state == AppState.Menu && fe != "vs") { EnterFrontEnd("vs"); }
                    else StartFightFromMenu();
                    break;
                case "resume": state = AppState.Fight; hud.ShowScreen("fight"); break;
                case "restart": case "rematch":
                    if (InCareerBout) { if (id == "rematch") OnCareerAction("career-continue"); break; }
                    StartFightFromMenu(); break;
                case "select": EnterFrontEnd("select"); break;
                default:
                    if (id.StartsWith("career-")) { OnCareerAction(id); break; }
                    if (id.StartsWith("pick-") && int.TryParse(id.Substring(5), out int k) && k >= 0 && k < Data.fighters.Length) Pick(k);
                    break;
            }
        }

        void Pick(int k)
        {
            if (!pickingOpp)
            {
                if (k == cIdx) cIdx = pIdx;
                if (pIdx != k) altLook = false;
                pIdx = k;
                pickingOpp = true; // next tap picks the opponent
            }
            else
            {
                if (k == pIdx) pIdx = cIdx;
                cIdx = k;
            }
            RefreshMenu();
        }

        /// <summary>Settings panel with keyboard / gamepad: up/down picks a row, confirm changes it, back closes the panel.</summary>
        void SettingsNav(int dy, bool confirm, bool back)
        {
            int n = OctagonHud.SettingsIds.Length;
            if (dy != 0) { settingsRow = (settingsRow - (int)Mathf.Sign(dy) + n) % n; RefreshMenu(); }
            if (confirm) OnHudAction(OctagonHud.SettingsIds[settingsRow]);
            if (back) { settingsOpen = false; RefreshMenu(); }
        }

        void FrontEndInput()
        {
            var nav = input.NavPressed;
            switch (fe)
            {
                case "title":
                    if (input.ConfirmPressed || feTimer > .4f && input.Any) OnHudAction("title-start");
                    break;
                case "main":
                    if (settingsOpen) { SettingsNav((int)nav.y, input.ConfirmPressed, input.BackPressed); break; }
                    if (nav.y != 0) { mainFocus = (mainFocus - (int)Mathf.Sign(nav.y) + OctagonHud.MainItemCount) % OctagonHud.MainItemCount; RefreshMenu(); }
                    if (input.ConfirmPressed) OnHudAction(OctagonHud.MainIds[mainFocus]);
                    if (input.BackPressed) EnterFrontEnd("title");
                    break;
                case "select":
                {
                    if (nav != Vector2.zero)
                    {
                        int n = Data.fighters.Length, cur = pickingOpp ? cIdx : pIdx;
                        int next = cur + (int)nav.x - (int)nav.y * 5;
                        next = (next % n + n) % n;
                        if (pickingOpp) { if (next == pIdx) next = (next + (int)Mathf.Sign(nav.x + nav.y * -5) + n) % n; cIdx = next; }
                        else { if (next == cIdx) next = (next + (int)Mathf.Sign(nav.x + nav.y * -5) + n) % n; pIdx = next; altLook = false; }
                        RefreshMenu();
                    }
                    if (input.ConfirmPressed) { if (!pickingOpp) { pickingOpp = true; RefreshMenu(); } else OnHudAction("start"); }
                    if (input.BackPressed) { if (pickingOpp) { pickingOpp = false; RefreshMenu(); } else EnterFrontEnd("main"); }
                    break;
                }
                case "vs":
                    if (feTimer > 3.2f || feTimer > .5f && input.ConfirmPressed) StartFightFromMenu();
                    break;
                case "career":
                    CareerInput();
                    break;
            }
        }

        // ------------------------------------------------------------ ceremony: ring card girl between rounds, belt for the title winner
        void ClearCeremony()
        {
            cardGirl?.Destroy(); cardGirl = null;
            if (belt != null) OctagonUtil.Kill(belt);
            belt = null;
        }

        void UpdateCardGirl(float dt)
        {
            bool want = state == AppState.Fight && Sim.phase == FightPhase.RoundBreak && !Sim.config.training;
            if (!want) { if (cardGirl != null) { cardGirl.Destroy(); cardGirl = null; } return; }
            var lib = OctagonAnimLibrary.Load();
            var walk = lib != null ? lib.Clip("Walking") : null;
            if (cardGirl == null)
            {
                var ch = lib != null ? lib.Character("courtney") : null;
                if (ch == null || walk == null) return;
                cardGirl = new SimpleClipPlayer(ch.prefab, transform, 1.68f / Mathf.Max(.5f, ch.height));
                if (!cardGirl.Valid) { cardGirl.Destroy(); cardGirl = null; return; }
                cardGirlT = 0;
            }
            cardGirlT += dt;
            // walks a lap of the canvas inside the fence, facing her direction of travel
            const float radius = 2.6f, speed = .95f;
            float ang = cardGirlT * speed / radius + Mathf.PI * .5f;
            var pos = new Vector3(Mathf.Cos(ang) * radius, 0, Mathf.Sin(ang) * radius);
            var tangent = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
            cardGirl.instance.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent, Vector3.up));
            cardGirl.Play(walk.clip, cardGirlT % walk.length);
        }

        void UpdateBelt()
        {
            if (!titleFight || belt != null || Sim.result == null || Sim.result.winner < 0 || Sim.config.training) return;
            var lib = OctagonAnimLibrary.Load();
            var w = Sim.f[Sim.result.winner];
            var chest = views[Sim.result.winner]?.Bone(HumanBodyBones.UpperChest) ?? views[Sim.result.winner]?.Bone(HumanBodyBones.Chest);
            if (lib == null || lib.belt == null || chest == null) return;
            belt = Instantiate(lib.belt);
            belt.name = "Championship belt";
            // the belt prop is a flat strap: wear it as a sash across the chest (right shoulder to left hip), plate facing out
            var mf = belt.GetComponentsInChildren<MeshFilter>();
            var smr = belt.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds lb = mf.Length > 0 && mf[0].sharedMesh != null ? mf[0].sharedMesh.bounds : smr.Length > 0 && smr[0].sharedMesh != null ? smr[0].sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            var size = lb.size;
            int thin = 0, lng = 0;
            for (int k = 1; k < 3; k++) { if (size[k] < size[thin]) thin = k; if (size[k] > size[lng]) lng = k; }
            if (lng == thin) lng = (thin + 1) % 3;
            Vector3 Axis(int k) => k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;
            var f = new Vector3(Mathf.Sin(w.yaw), 0, Mathf.Cos(w.yaw));
            var right = Vector3.Cross(Vector3.up, f);
            var d = (right + Vector3.up * .9f).normalized;
            // rotation taking the mesh's long axis to d and its thin axis to f
            var from = Quaternion.LookRotation(Axis(lng), Axis(thin));
            var to = Quaternion.LookRotation(d, f);
            belt.transform.rotation = to * Quaternion.Inverse(from);
            float scale = .78f / Mathf.Max(.01f, size[lng]);
            belt.transform.localScale = Vector3.one * scale;
            belt.transform.position = chest.position + f * .15f - belt.transform.rotation * (lb.center * scale);
            belt.transform.SetParent(chest, true);
            hud.Callout("AND NEW... CHAMPION!", new Color(1f, .82f, .3f));
        }

        int Cycle(int i, int dir, int avoid)
        {
            int n = Data.fighters.Length;
            do i = (i + dir + n) % n; while (i == avoid);
            return i;
        }

        void RefreshPause()
        {
            if (hud == null) return;
            hud.SetPauseButtons(InCareerBout, careerDrill);
            hud.SetPause("QUALITY: " + quality.ToString().ToUpperInvariant(), muted,
                "<b>CONTROLS</b>\n" +
                "Move: WASD / left stick (W = advance)\n" +
                "Jab J · Cross K · Hook U · Uppercut I\n" +
                "Body kick O · Low kick L\n" +
                "Hold SHIFT (LEVEL): punches to the body, O = head kick, block = body guard\n" +
                "Hold SPACE: high guard · SPACE + L: check a low kick\n" +
                "Q / E: slip left / right · S + slip: pull back\n" +
                "Tap SPACE during a windup: feint\n" +
                "G: clinch (close) / takedown (mid range) / sprawl / pounce\n" +
                "X: switch stance · R: restart · P / Esc: pause · F1: debug · M: sound\n\n" +
                "<b>COMBO ROUTES</b> (cancel on contact)\n" +
                "Jab → cross / hook / low kick / body kick\n" +
                "Cross → hook / liver hook / head kick (SHIFT+O)\n" +
                "Hook → cross / uppercut / kicks\n\n" +
                "Counters: hit them during their windup or recovery, or right after a slip, check or perfect block.\n\n" +
                "<b>TOUCH</b>  BUTTONS: one button per strike.  SWIPE: tap = jab, swipe up = cross, sideways = hook, down = uppercut, hold = block.",
                "CONTROLS: " + hud.SchemeLabel);
        }

        // ------------------------------------------------------------ loop
        void Update()
        {
            if (!Booted) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Mathf.Max(Time.unscaledDeltaTime, .001f), .05f);
            hud.UpdateSafeArea();
            hud.ProcessPointers();
            input.Poll(hud, cam, Sim?.f[0], Sim?.f[1]);
            hud.Device = input.Device;
            Haptics.UseGamepad = input.Device == PromptDevice.Gamepad;
            Haptics.Update(dt);
            fxScale = 1f;
            bool editingLayout = hud.CurrentScreen == "layout", layoutClosed = false;
            // closing the editor with Enter / Esc / B must not also press the menu item or resume the fight this frame
            if (editingLayout && (input.BackPressed || input.PausePressed || input.ConfirmPressed)) { OnHudAction("layout-done"); editingLayout = false; layoutClosed = true; input.Clear(); }
            if (input.DebugPressed) debug = !debug;
            if (input.MutePressed && !CareerTyping) OnHudAction("mute");

            switch (state)
            {
                case AppState.Menu:
                    feTimer += dt;
                    if (!editingLayout && !layoutClosed && hud.CurrentScreen != "layout") FrontEndInput();
                    if (state != AppState.Menu) break;
                    hud.UpdateFrontEnd(dt);
                    if (fe == "title" || fe == "main") { StepSim(dt, true); RenderWorld(dt, FightCamera.Shot.Menu, 0); }
                    break;
                case AppState.Walkout:
                    UpdateWalkout(dt);
                    break;
                case AppState.Fight:
                    if (input.PausePressed) { state = AppState.Paused; RefreshPause(); hud.ShowScreen("pause"); input.Clear(); break; }
                    if (input.ResetPressed && !InCareerBout) { StartFightFromMenu(); break; }
                    StepSim(dt, false);
                    UpdateCareerBout();
                    if (state != AppState.Fight) break;
                    hud.ShowScreenIfChanged(Sim.phase == FightPhase.RoundBreak ? "break" : "fight");
                    if (Sim.phase == FightPhase.RoundBreak) UpdateBreak();
                    RenderWorld(dt, Sim.phase == FightPhase.Intro ? FightCamera.Shot.Intro : FightCamera.Shot.Broadcast, Sim.phase == FightPhase.Intro ? 1.8f - Sim.phaseTimer : 0);
                    hud.UpdateFight(Sim, dt, Sim.config.training, Sim.config.training ? TrainingTextThrottled(dt) : "");
                    UpdateCardGirl(dt);
                    if (Sim.phase == FightPhase.Over) { state = AppState.PostFight; postTimer = 0; UpdateCardGirl(0); }
                    break;
                case AppState.Paused:
                    if (input.PausePressed && !layoutClosed && hud.CurrentScreen == "pause") { OnHudAction("resume"); break; }
                    RenderWorld(0, FightCamera.Shot.Broadcast, 0);
                    break;
                case AppState.PostFight:
                {
                    postTimer += dt;
                    bool finish = Sim.result != null && (Sim.result.method == FightMethod.KO || Sim.result.method == FightMethod.TKO);
                    float slow = finish && postTimer < 2.6f ? .35f : 1f; // the whole fall plays in slow motion
                    fxScale = slow;
                    StepSim(dt * slow, false);
                    UpdateBelt();
                    // finishes: slow motion, low orbiting camera, black bars and a desaturated grade
                    if (finish && !finishShot) { finishShot = true; hud.Letterbox(true); look.SetFinish(1f); }
                    RenderWorld(dt, finish ? FightCamera.Shot.Finish : FightCamera.Shot.Broadcast, finish ? postTimer : 0);
                    hud.UpdateFight(Sim, dt, false, "");
                    if (postTimer > (finish ? 3.4f : 1.6f) || input.ConfirmPressed)
                    {
                        if (finish && ringCount > 90) { state = AppState.Replay; replayLength = Mathf.Min(ringCount, 200); replayCursor = 0; hud.ShowScreen("replay"); hud.ClearCallouts(); }
                        else ShowResults();
                    }
                    break;
                }
                case AppState.Replay:
                    UpdateReplay(dt);
                    break;
                case AppState.Results:
                    if (input.ConfirmPressed) OnHudAction(careerFight ? "career-continue" : "rematch");
                    else if (input.ResetPressed && !careerFight) OnHudAction("rematch");
                    StepSim(dt, false);
                    RenderWorld(dt, FightCamera.Shot.Broadcast, 0);
                    break;
            }
            if (state == AppState.Menu || state == AppState.Results || state == AppState.Paused) hud.UpdateBroadcastOnly(dt); // letterbox / flash settle
            music.Update(state == AppState.Menu, dt);
            fx.Update(dt);
            fightFx.Update(dt * (state == AppState.Replay ? .4f : fxScale), cam);
            arena.crowd.Render(dt, Time.time);
            if (debug)
            {
                hud.SetDebug($"{fpsSmooth:0} fps · sim {simMs:0.00} ms · {quality} · crowd {arena.crowd.Visible}\n" +
                             $"A: {Sim?.f[0].mode} {views[0]?.Mode} ({views[0]?.ModelNote})\nB: {Sim?.f[1].mode} {views[1]?.Mode} ({views[1]?.ModelNote})\n" +
                             $"CPU intent: {brainB?.LastIntent}\nDistance {Sim?.Distance:0.00} m · tick {Sim?.tick}\n" +
                             (mats.MissingTemplates ? "WARNING: material templates missing\n" : "") + BuildLabel);
            }
            else hud.SetDebug("");
        }

        void StepSim(float dt, bool attract)
        {
            if (Sim == null) return;
            acc += dt;
            int steps = 0;
            float t0 = Time.realtimeSinceStartup;
            while (acc >= FightSim.Dt && steps < 5)
            {
                for (int i = 0; i < 2; i++) prev[i].CopyFrom(Sim.f[i]);
                FighterCommand ca = brainA != null ? brainA.Finalize(brainA.Think(Sim)) : input.Current;
                FighterCommand cb = brainB.Finalize(brainB.Think(Sim));
                Sim.Tick(ca, cb);
                brainA?.PostTick(Sim); brainB.PostTick(Sim);
                if (steps == 0) input.Consumed();
                Record();
                ProcessEvents(attract);
                acc -= FightSim.Dt;
                steps++;
            }
            if (steps >= 5) acc = 0;
            if (steps > 0) simMs = Mathf.Lerp(simMs, (Time.realtimeSinceStartup - t0) * 1000f / steps, .1f);
            if (attract && Sim.f[0].hp < 30 && Sim.f[1].hp < 30) BuildFight(MakeConfig(true), true);
        }

        void Record()
        {
            for (int i = 0; i < 2; i++) ring[ringHead, i].CopyFrom(Sim.f[i]);
            var g = Sim.ground;
            ringGround[ringHead] = g == null ? null : new GroundState { top = g.top, axis = g.axis, mid = g.mid, position = g.position };
            ringHead = (ringHead + 1) % RingTicks;
            ringCount = Mathf.Min(ringCount + 1, RingTicks);
        }

        void RenderWorld(float dt, FightCamera.Shot shot, float shotTime)
        {
            if (Sim == null) return;
            float alpha = Mathf.Clamp01(acc / FightSim.Dt);
            for (int i = 0; i < 2; i++)
            {
                view[i].CopyFrom(Sim.f[i]);
                view[i].pos = Vector3.Lerp(prev[i].pos, Sim.f[i].pos, alpha);
                view[i].yaw = Mathf.LerpAngle(prev[i].yaw * Mathf.Rad2Deg, Sim.f[i].yaw * Mathf.Rad2Deg, alpha) * Mathf.Deg2Rad;
            }
            for (int i = 0; i < 2; i++) views[i].Render(view[i], view[1 - i], Sim.ground, dt);
            fcam.Update(view[0], view[1], Sim.ground, dt, shot, shotTime);
            if (fcam.JustCut) look.CameraCut();
            arena.UpdateFenceFade(cam.transform.position, (view[0].pos + view[1].pos) * .5f);
            look.Update(dt, fcam.Focus, shot != FightCamera.Shot.Broadcast);
            UpdateSweat();
        }

        /// <summary>Sweat builds with fight time and spent stamina (owner models only).</summary>
        void UpdateSweat()
        {
            if (Sim == null) return;
            float rounds = Mathf.Max(0, Sim.round - 1) + (Sim.config.training ? 0 : 1f - Mathf.Clamp01(Sim.clock / Mathf.Max(1f, Sim.config.roundSeconds)));
            for (int i = 0; i < 2; i++)
            {
                var s = Sim.f[i];
                float wet = .12f + rounds * .28f + (1f - s.stamina / Mathf.Max(1f, s.maxStamina)) * .45f;
                views[i]?.SetSweat(wet);
            }
        }

        void UpdateReplay(float dt)
        {
            replayCursor += dt * .40f / FightSim.Dt;
            bool skip = input.ConfirmPressed || input.PausePressed || hud.Touch.active && hud.Touch.pause;
            if (replayCursor >= replayLength - 1 || skip) { ShowResults(); return; }
            int idx = Mathf.FloorToInt(replayCursor);
            int start = (ringHead - replayLength + RingTicks * 2) % RingTicks;
            int a = (start + idx) % RingTicks;
            var g = ringGround[a];
            for (int i = 0; i < 2; i++) view[i].CopyFrom(ring[a, i]);
            for (int i = 0; i < 2; i++) views[i].Render(view[i], view[1 - i], g, dt * .4f);
            float half = replayLength * .5f;
            var shot = replayCursor < half ? FightCamera.Shot.ReplayLow : FightCamera.Shot.ReplayShoulder;
            float shotTime = replayCursor < half ? replayCursor * FightSim.Dt : (replayCursor - half) * FightSim.Dt;
            fcam.Update(view[0], view[1], g, dt, shot, shotTime);
            if (fcam.JustCut) look.CameraCut();
            arena.UpdateFenceFade(cam.transform.position, (view[0].pos + view[1].pos) * .5f);
            look.SetFinish(.45f);
            look.Update(dt, fcam.Focus, true);
            hud.UpdateFight(Sim, dt, false, "");
        }

        void ProcessEvents(bool attract)
        {
            bool feel = !attract && brainA == null && state != AppState.Replay;
            foreach (var e in Sim.events)
            {
                if (!attract) sfx.OnEvent(e, FightAudio.Pan(cam, e.point));
                if (feel) Haptics.Play(Haptics.ForEvent(e.type, e.attacker, e.defender, e.damage, e.counter));
                bool player = e.attacker == 0;
                switch (e.type)
                {
                    case FightEventType.Hit:
                    case FightEventType.Counter:
                    {
                        float strength = Mathf.Clamp01(e.damage / 12f);
                        fx.Spawn(e.point, strength, e.counter ? new Color(1f, .8f, .3f) : new Color(1f, .95f, .85f));
                        if (!attract) fcam.Shake(.02f + strength * .05f);
                        React(e, false);
                        Splash(e, strength);
                        arena.crowd.Excite(strength * .3f);
                        fightFx.Excite(strength * .25f);
                        if (!attract)
                        {
                            if (e.damage >= 9 || e.counter) look.Hit(strength);
                            hud.Combo(e.attacker, Sim.f[e.attacker].stats.combo);
                        }
                        if (!attract && e.counter) hud.Callout(e.text ?? "COUNTER!", new Color(1f, .82f, .25f));
                        else if (!attract && e.damage >= 12) hud.Callout(e.move != null ? e.move.name + "!" : "BIG SHOT!", Color.white);
                        break;
                    }
                    case FightEventType.Blocked:
                        fx.Spawn(e.point, .15f, new Color(.6f, .8f, 1f));
                        React(e, true);
                        break;
                    case FightEventType.Checked:
                        fx.Spawn(e.point, .4f, new Color(.6f, 1f, .7f));
                        if (!attract) hud.Callout("CHECKED!", new Color(.5f, 1f, .6f));
                        break;
                    case FightEventType.Evaded:
                        if (!attract && e.defender == 0) hud.Callout(e.text, new Color(.6f, .85f, 1f));
                        break;
                    case FightEventType.Knockdown:
                        if (!attract) { hud.Callout(e.text, new Color(1f, .3f, .25f)); hud.Announce("Down goes " + Sim.f[e.defender].def.name + "!"); fcam.Punch(6); hud.Flash(.45f); look.Flash(.5f); }
                        arena.crowd.Excite(1f);
                        fightFx.Excite(1f);
                        if (e.defender >= 0) fightFx.CanvasPuff(Sim.f[e.defender].pos, 1f);
                        break;
                    case FightEventType.KO:
                    case FightEventType.TKO:
                        if (!attract) { hud.Callout(e.text, new Color(1f, .25f, .2f)); hud.Announce("It's all over!"); fcam.Punch(9); fcam.Shake(.12f); hud.Flash(.9f); look.Flash(1f); }
                        arena.crowd.Excite(1.5f);
                        fightFx.Excite(1.6f);
                        if (e.defender >= 0) fightFx.CanvasPuff(Sim.f[e.defender].pos, 1.3f);
                        break;
                    case FightEventType.TakedownLanded:
                    case FightEventType.Sweep:
                        if (!attract) { hud.Callout(e.text, new Color(.95f, .7f, .3f)); hud.Announce(Sim.f[e.attacker].def.name + (e.type == FightEventType.Sweep ? " reverses position!" : " takes it to the mat!")); fcam.Shake(.06f); }
                        arena.crowd.Excite(.6f);
                        fightFx.Excite(.5f);
                        if (e.defender >= 0) fightFx.CanvasPuff(Sim.f[e.defender].pos, .85f);
                        break;
                    case FightEventType.Sprawled:
                    case FightEventType.GroundPass:
                    case FightEventType.ClinchReversal:
                    case FightEventType.ClinchBreak:
                    case FightEventType.StandUp:
                    case FightEventType.ClinchStart:
                    case FightEventType.Feint:
                        if (!attract && e.text != null && (e.type != FightEventType.Feint || player)) hud.Callout(e.text, new Color(.9f, .9f, .95f));
                        break;
                    case FightEventType.Callout:
                        if (!attract && e.text != null) hud.Callout(e.text, e.attacker == 1 ? new Color(.55f, .7f, 1f) : new Color(1f, .9f, .55f));
                        break;
                    case FightEventType.StanceSwitch:
                        if (!attract && player) hud.Callout(e.text, new Color(.8f, .85f, .95f));
                        break;
                    case FightEventType.RoundStart:
                        if (!attract)
                        {
                            announceCache = e.text;
                            if (Sim.config.training) hud.Callout(e.text, Color.white);
                            else hud.RoundBanner(e.text, (titleFight ? "TITLE FIGHT  ·  " : "") + Sim.f[0].def.name + "  vs  " + Sim.f[1].def.name + "  ·  ROUND " + Sim.round + " OF " + Sim.config.rounds);
                        }
                        break;
                    case FightEventType.RoundEnd:
                        if (!attract) hud.Callout(e.text, new Color(.95f, .7f, .3f));
                        break;
                    case FightEventType.FightEnd:
                        if (!attract) hud.Announce(e.attacker >= 0 ? Sim.f[e.attacker].def.name + " wins · " + e.text : e.text);
                        break;
                }
            }
            Sim.events.Clear();
        }

        /// <summary>Hit reactions: the defender is thrown along the line of the strike. Hooks, roundhouses and elbows
        /// snap the head sideways and twist it, uppercuts lift the chin, body shots fold the torso, blocked shots jolt.</summary>
        void React(FightEvent e, bool blocked)
        {
            if (e.defender < 0 || e.attacker < 0 || views[e.defender] == null) return;
            Vector3 dir = CombatGeometry.Flat(Sim.f[e.defender].pos - Sim.f[e.attacker].pos);
            if (dir.sqrMagnitude < 1e-4f) dir = Sim.f[e.attacker].Forward;
            dir.Normalize();
            float dmg = Mathf.Clamp01(e.damage / 14f);
            float strength = (.10f + dmg * .32f) * (blocked ? .25f : 1f) * (e.counter ? 1.35f : 1f);
            float twist = 0, fold = 0, chin = 0;
            Vector3 push = dir;
            var m = e.move;
            if (m != null)
            {
                switch (m.Path)
                {
                    case StrikePath.Hook:
                    case StrikePath.Roundhouse:
                    case StrikePath.Elbow:
                    case StrikePath.GroundElbow:
                    {
                        Vector3 lateral = CombatGeometry.RightOf(dir) * -CombatGeometry.LimbSide(Sim.f[e.attacker], m.Limb);
                        push = (dir * .45f + lateral).normalized;
                        // positive twist turns the face toward the defender's right
                        twist = strength * 1.2f * Mathf.Sign(Vector3.Dot(lateral, Vector3.Cross(Vector3.up, -dir)));
                        break;
                    }
                    case StrikePath.Uppercut:
                        chin = strength * 1.1f; strength *= .5f;
                        break;
                }
                if (m.Level == StrikeLevel.Body) { fold = strength * 1.2f; strength *= .35f; twist *= .4f; }
                else if (m.Level == StrikeLevel.Leg) { strength *= .3f; twist = 0; chin = 0; }
            }
            if (blocked) { twist *= .3f; fold *= .3f; chin *= .3f; }
            views[e.defender].React(push, strength, twist, fold, chin);
            LastReaction = strength + Mathf.Abs(twist) + fold + chin;
        }

        /// <summary>Sweat spray on every landed head or body shot; blood mist and canvas drops on heavy head shots,
        /// more likely as a fighter's face takes damage (Settings: blood can be switched off).</summary>
        void Splash(FightEvent e, float strength)
        {
            if (e.defender < 0 || e.attacker < 0 || e.move == null || e.move.Level == StrikeLevel.Leg) return;
            Vector3 dir = CombatGeometry.Flat(Sim.f[e.defender].pos - Sim.f[e.attacker].pos).normalized;
            fightFx.Sweat(e.point, dir, .35f + strength * .9f);
            if (e.move.Level != StrikeLevel.Head) return;
            var d = Sim.f[e.defender];
            float worn = 1f - Mathf.Clamp01(d.hp / 100f);
            bool heavy = e.damage >= 11 || e.counter && e.damage >= 8;
            if (heavy && Random.value < .3f + worn * .6f) fightFx.BloodBurst(e.point, dir, .4f + strength * .6f);
        }

        /// <summary>Last reaction strength sent to a fighter (CI check).</summary>
        public float LastReaction { get; private set; }

        void UpdateBreak()
        {
            var a = Sim.f[0]; var b = Sim.f[1];
            var cards = Sim.result != null && Sim.result.roundCards.Count > 0 ? Sim.result.roundCards[Sim.result.roundCards.Count - 1] : null;
            string card = cards != null ? $"JUDGES' CARDS THIS ROUND   {cards[0]}-{cards[1]}  ·  {cards[2]}-{cards[3]}  ·  {cards[4]}-{cards[5]}" : "";
            hud.SetBreak("END OF ROUND " + Sim.round,
                $"{a.def.name}  {a.stats.landed} landed · {a.stats.takedowns} TD · {a.hp:0} HP\n" +
                $"{b.def.name}  {b.stats.landed} landed · {b.stats.takedowns} TD · {b.hp:0} HP\n\n{card}\n\nRound {Sim.round + 1} in {Mathf.CeilToInt(Sim.phaseTimer)}");
            hud.SetBreakStats("END OF ROUND " + Sim.round, a.def.name, b.def.name, new[]
            {
                new OctagonHud.Stat("STRIKES LANDED", a.stats.landed.ToString(), b.stats.landed.ToString(), a.stats.landed, b.stats.landed),
                new OctagonHud.Stat("ACCURACY", $"{a.stats.Accuracy * 100f:0}%", $"{b.stats.Accuracy * 100f:0}%", a.stats.Accuracy, b.stats.Accuracy),
                new OctagonHud.Stat("HEAD · BODY · LEG", $"{a.stats.headLanded}·{a.stats.bodyLanded}·{a.stats.legLanded}", $"{b.stats.headLanded}·{b.stats.bodyLanded}·{b.stats.legLanded}", a.stats.headLanded, b.stats.headLanded),
                new OctagonHud.Stat("TAKEDOWNS", $"{a.stats.takedowns}/{a.stats.takedownAttempts}", $"{b.stats.takedowns}/{b.stats.takedownAttempts}", a.stats.takedowns, b.stats.takedowns),
                new OctagonHud.Stat("HEALTH", $"{a.hp:0}", $"{b.hp:0}", a.hp, b.hp),
                new OctagonHud.Stat("STAMINA", $"{a.stamina:0}", $"{b.stamina:0}", a.stamina, b.stamina),
            }, card, $"ROUND {Sim.round + 1} IN {Mathf.CeilToInt(Sim.phaseTimer)}");
        }

        string trainingCache = "";
        float trainingAge = 9f;
        /// <summary>The training panel text is rebuilt five times a second, not every frame (less garbage on phones).</summary>
        string TrainingTextThrottled(float dt)
        {
            trainingAge += dt;
            if (trainingAge >= .2f) { trainingAge = 0; trainingCache = careerDrill ? CareerTrainingText() : TrainingText(); }
            return trainingCache;
        }

        string TrainingText()
        {
            if (!Sim.config.training) return "";
            var s = Sim.f[0].stats;
            var sb = new StringBuilder();
            sb.Append("<b>").Append(ModeNames[modeIdx].Replace("MODE: ", "")).Append("</b>\n");
            if (Sim.config.drill == TrainingDrill.Defense) sb.Append("Incoming: ").Append(brainB.LastIntent).Append('\n');
            else if (Sim.config.drill == TrainingDrill.Pads) sb.Append("Partner holds pads. Work combos.\n");
            else sb.Append("CPU: ").Append(brainB.LastIntent).Append('\n');
            sb.Append($"\nThrown {s.thrown} · Landed {s.landed} ({s.Accuracy * 100f:0}%)\n");
            sb.Append($"Head {s.headLanded} · Body {s.bodyLanded} · Legs {s.legLanded}\n");
            sb.Append($"Blocked {s.blocked} · Slipped {s.evaded} · Checks {s.checks}\n");
            sb.Append($"Counters {s.counters} · Feints {s.feints}\n");
            sb.Append($"Takedowns {s.takedowns}/{s.takedownAttempts} · Sprawls {s.sprawls}\n");
            sb.Append($"Best combo {s.bestCombo} · Damage {s.damage:0}\n\nR = reset drill · P = pause");
            return sb.ToString();
        }

        void ShowResults()
        {
            state = AppState.Results;
            hud.ShowScreen("results");
            var r = Sim.result;
            var a = Sim.f[0]; var b = Sim.f[1];
            string title = r == null || r.winner < 0 ? "DRAW" : Sim.f[r.winner].def.name + " WINS";
            int secs = Mathf.CeilToInt(r != null ? r.time : 0);
            string detail = r == null ? "" : r.detail + "  ·  ROUND " + r.round + "  ·  " + (secs / 60) + ":" + (secs % 60).ToString("00");
            var cards = new StringBuilder();
            if (r != null && (r.method == FightMethod.Decision || r.method == FightMethod.Draw))
                for (int j = 0; j < 3; j++)
                {
                    int x = r.totals[j * 2], y = r.totals[j * 2 + 1];
                    cards.Append($"Judge {j + 1}:  {x}–{y}  {(x > y ? a.def.name : y > x ? b.def.name : "EVEN")}\n");
                }
            string Row(string label, string va, string vb) => $"{va,-12}   {label,-20}   {vb,12}\n";
            var st = new StringBuilder();
            st.Append($"<b>{a.def.name}</b>        vs        <b>{b.def.name}</b>\n\n");
            st.Append(Row("STRIKES LANDED", $"{a.stats.landed}/{a.stats.thrown}", $"{b.stats.landed}/{b.stats.thrown}"));
            st.Append(Row("HEAD · BODY · LEG", $"{a.stats.headLanded}·{a.stats.bodyLanded}·{a.stats.legLanded}", $"{b.stats.headLanded}·{b.stats.bodyLanded}·{b.stats.legLanded}"));
            st.Append(Row("COUNTERS", a.stats.counters.ToString(), b.stats.counters.ToString()));
            st.Append(Row("KNOCKDOWNS", a.stats.knockdowns.ToString(), b.stats.knockdowns.ToString()));
            st.Append(Row("TAKEDOWNS", $"{a.stats.takedowns}/{a.stats.takedownAttempts}", $"{b.stats.takedowns}/{b.stats.takedownAttempts}"));
            st.Append(Row("CONTROL TIME", $"{a.stats.controlTime:0}s", $"{b.stats.controlTime:0}s"));
            st.Append(Row("BLOCKED · SLIPPED", $"{a.stats.blocked}·{a.stats.evaded}", $"{b.stats.blocked}·{b.stats.evaded}"));
            st.Append(Row("BEST COMBO", a.stats.bestCombo.ToString(), b.stats.bestCombo.ToString()));
            hud.SetResults(title, detail, cards.ToString(), st.ToString());
            var winner = r != null && r.winner >= 0 ? Sim.f[r.winner].def : null;
            if (careerFight) { ApplyCareerFight(); hud.SetResultButtons("CONTINUE", "career-continue", null, null); }
            else hud.SetResultButtons("REMATCH", "rematch", "FIGHTER SELECT", "select");
            hud.SetResultsRich(winner, titleFight && winner != null && !Sim.config.training, title, detail, a.def.name, b.def.name, new[]
            {
                new OctagonHud.Stat("STRIKES LANDED", $"{a.stats.landed}/{a.stats.thrown}", $"{b.stats.landed}/{b.stats.thrown}", a.stats.landed, b.stats.landed),
                new OctagonHud.Stat("HEAD · BODY · LEG", $"{a.stats.headLanded}·{a.stats.bodyLanded}·{a.stats.legLanded}", $"{b.stats.headLanded}·{b.stats.bodyLanded}·{b.stats.legLanded}", a.stats.headLanded + a.stats.bodyLanded, b.stats.headLanded + b.stats.bodyLanded),
                new OctagonHud.Stat("COUNTERS", a.stats.counters.ToString(), b.stats.counters.ToString(), a.stats.counters, b.stats.counters),
                new OctagonHud.Stat("KNOCKDOWNS", a.stats.knockdowns.ToString(), b.stats.knockdowns.ToString(), a.stats.knockdowns, b.stats.knockdowns),
                new OctagonHud.Stat("TAKEDOWNS", $"{a.stats.takedowns}/{a.stats.takedownAttempts}", $"{b.stats.takedowns}/{b.stats.takedownAttempts}", a.stats.takedowns, b.stats.takedowns),
                new OctagonHud.Stat("CONTROL TIME", $"{a.stats.controlTime:0}s", $"{b.stats.controlTime:0}s", a.stats.controlTime, b.stats.controlTime),
                new OctagonHud.Stat("BEST COMBO", a.stats.bestCombo.ToString(), b.stats.bestCombo.ToString(), a.stats.bestCombo, b.stats.bestCombo),
            }, cards.ToString().TrimEnd());
        }

        // ------------------------------------------------------------ capture / CI hooks (editor batch mode)
        public void DebugRender(float dt, bool menuShot = false)
        {
            for (int i = 0; i < 2; i++) { prev[i].CopyFrom(Sim.f[i]); }
            acc = 0;
            RenderWorld(dt, menuShot ? FightCamera.Shot.Menu : FightCamera.Shot.Broadcast, 0);
            if (state == AppState.Fight) hud.UpdateFight(Sim, dt, Sim.config.training, careerDrill ? CareerTrainingText() : TrainingText());
            if (state == AppState.Menu) { feTimer += dt; hud.UpdateFrontEnd(dt); }
            if (state != AppState.Fight) hud.UpdateBroadcastOnly(dt);
            music.Update(state == AppState.Menu, dt);
            fx.Update(dt);
            fightFx.Update(dt, cam);
            arena.crowd.Render(dt, (float)Sim.time);
        }

        /// <summary>Routes the HUD through the given camera so editor captures include it.</summary>
        public void DebugAttachHud() => hud.AttachToCamera(cam);
        public void DebugShowResults() { state = AppState.Results; ShowResults(); }
        public void DebugPause() { state = AppState.Paused; RefreshPause(); hud.ShowScreen("pause"); }
        public void DebugSetQuality(QualityPreset q) { quality = q; ApplyQuality(); }
        /// <summary>Feeds sim events to presentation (impact flashes, callouts) the same way the live loop does.</summary>
        public void DebugProcessEvents() { Record(); ProcessEvents(false); }

        /// <summary>CI: show a front-end screen ("title", "main", "select", "vs") with the given fighters.</summary>
        public void DebugFrontEnd(string screen, int player, int cpu, bool title = false)
        {
            pIdx = player; cIdx = cpu; titleFight = title; modeIdx = 0;
            EnterFrontEnd(screen);
            if (screen == "select") { pickingOpp = true; RefreshMenu(); }
        }
        public string DebugFrontEndScreen => state == AppState.Menu ? fe : "";
        /// <summary>CI: the same action ids the buttons send.</summary>
        public void DebugHudAction(string id) => OnHudAction(id);
        /// <summary>CI: drive the settings panel like a gamepad (dy +1 = up, -1 = down).</summary>
        public void DebugSettingsNav(int dy, bool confirm, bool back) => SettingsNav(dy, confirm, back);
        public bool DebugSettingsOpen => settingsOpen;
        public int DebugSettingsRow => settingsRow;
        /// <summary>CI: run the round-break ceremony and title belt without waiting for a real fight.</summary>
        public void DebugCeremony(bool cardGirlOn, bool beltOn, float t)
        {
            if (cardGirlOn) { Sim.phase = FightPhase.RoundBreak; state = AppState.Fight; hud.Letterbox(false, true); UpdateCardGirl(t); }
            if (beltOn) { titleFight = true; UpdateBelt(); }
        }
        public GameObject DebugBelt => belt;
        public void DebugClearCeremony() { ClearCeremony(); if (Sim != null) Sim.phase = FightPhase.Over; }
        public SimpleClipPlayer DebugCardGirl => cardGirl;

        public void DebugStartFight(int mode, int player, int cpu, bool walkout = false)
        {
            modeIdx = mode; pIdx = player; cIdx = cpu;
            StartFightFromMenu();
            if (walkout) return;
            if (state == AppState.Walkout) { views[0].Override(null, 0); views[1].Override(null, 0); BeginFight(); }
            Sim.phase = FightPhase.Fighting;
        }

        /// <summary>CI: hold the walkout at time t (tale of the tape, taunt clips and close-up camera).</summary>
        public void DebugWalkout(float t, float dt)
        {
            walkT = Mathf.Max(0, t - dt);
            UpdateWalkout(dt);
        }
        public bool DebugInWalkout => state == AppState.Walkout;
        public FightCamera DebugFightCamera => fcam;
        /// <summary>CI: run the finish presentation (slow motion orbit, letterbox, grade) at postTimer t.</summary>
        public void DebugFinish(float t, float dt)
        {
            if (Sim.result == null) return;
            state = AppState.PostFight; postTimer = t;
            if (!finishShot) { finishShot = true; hud.Letterbox(true); look.SetFinish(1f); }
            hud.UpdateFight(Sim, dt, false, "");
            RenderWorld(dt, FightCamera.Shot.Finish, t);
            fightFx.Update(dt, cam);
        }
        /// <summary>CI: one replay frame, fromEnd ticks before the end of the replay window (letterbox + tag).</summary>
        public void DebugReplay(float fromEnd, float dt)
        {
            if (ringCount < 2) return;
            if (state != AppState.Replay) { state = AppState.Replay; replayLength = Mathf.Min(ringCount, 200); hud.ShowScreen("replay"); }
            replayCursor = Mathf.Clamp(replayLength - 1 - fromEnd, 0, replayLength - 2);
            UpdateReplay(dt);
            fightFx.Update(dt, cam);
        }
        /// <summary>CI: the round-break screen with the stat comparison.</summary>
        public void DebugBreak()
        {
            state = AppState.Fight; Sim.phase = FightPhase.RoundBreak; Sim.phaseTimer = 4.2f;
            hud.ShowScreen("break"); hud.Letterbox(false, true);
            UpdateBreak();
        }
        public BroadcastLook DebugLook => look;
        public FightAudio DebugAudio => sfx;
        public MenuMusic DebugMusic => music;
        public FighterView DebugView(int i) => views[i];
        public FightFx DebugFx => fightFx;
        public OctagonHud DebugHud => hud;
        public bool DebugReplayActive => state == AppState.Replay;

        void OnApplicationPause(bool paused) { if (paused) Haptics.Stop(); }

        void OnDestroy()
        {
            Haptics.Stop();
            if (textHooked && UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.Keyboard.current.onTextInput -= OnCareerText;
            for (int i = 0; i < 2; i++) views[i]?.Destroy();
            ClearCeremony();
            hud?.Dispose();
            look?.Dispose();
            fightFx?.Dispose();
            arena?.Dispose();
            sfx?.Dispose();
            mats?.Dispose();
        }
    }
}
