using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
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
        enum AppState { Menu, Walkout, Fight, Paused, PostFight, Replay, Results } // (Build 011's Sharing, waiting for iOS to record, went with Build 014's own clip)

        static readonly string[] ModeNames = { "MODE: FIGHT", "MODE: TRAINING · SPARRING", "MODE: TRAINING · DEFENSE DRILL", "MODE: TRAINING · PADS", "MODE: WATCH CPU vs CPU", "MODE: TRAINING · SUBMISSIONS", "MODE: TRAINING · GROUND SCHOOL" };
        const int ClassMode = 5; // Build 009: the submission class
        const int SchoolMode = 6; // Build 018: Ground School
        /// <summary>The mode is one of the drills of the Training Camp.</summary>
        bool InCamp => modeIdx >= 1 && modeIdx <= 3 || modeIdx == ClassMode || modeIdx == SchoolMode;
        static readonly int[] RoundOptions = { 1, 3, 5 };
        /// <summary>The build shown on the title screen, the fight HUD and in Settings (checked against the Editor's version by the CI).</summary>
        public const string BuildNumber = "019";
        const string BuildLabel = "Build " + BuildNumber + " · 0.19.0"; // Build 010: it still said 0.8.0 in Build 009 (now checked by the CI)
        /// <summary>Build 008: the crowd recordings are CC BY 4.0, so their author is named where players see it (and in CREDITS.txt).</summary>
        public const string CrowdCredit = "Crowd sound: Gregor Quendel, CC BY 4.0";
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
        CrowdAudio crowd; // Build 008: real crowd recordings
        MenuMusic music;
        Announcer voice; // Build 014: the announcer's recordings, where there are some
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
        bool settingsOpen, pickingOpp, titleFight;
        float feTimer;
        GameObject belt;
        Mesh beltMesh;
        SimpleClipPlayer cardGirl;
        float cardGirlT;
        Difficulty difficulty = Difficulty.Normal;
        float fpsSmooth = 60, simMs;
        int fpsMode;            // 0 auto (by quality), 1 = 30, 2 = 60, 3 = 120 fps
        string layoutReturn = "main";
        static readonly string[] FpsLabels = { "FRAME RATE: AUTO", "FRAME RATE: 30", "FRAME RATE: 60", "FRAME RATE: 120" };
        // Build 010: the rules of a quick fight: as they are, KO MODE (every shot hurts more, flash knockouts come sooner) or STAND & BANG
        // (no clinch, no takedowns)
        int rulesIdx;
        static readonly string[] RulesLabels = { "RULES: STANDARD", "RULES: KO MODE", "RULES: STAND & BANG" };
        static readonly string[] RulesTags = { "", " · KO MODE", " · STAND & BANG" };
        string announceCache = "";

        // replay ring
        const int RingTicks = 360; // Build 008: six seconds, so a tap-out replays the last of the grip battle as well
        const int KeepAfterFinish = 120; // Build 011: the replay shows 84 ticks after the finish
        FighterState[,] ring;
        GroundState[] ringGround;
        int ringHead, ringCount;
        float replayCursor, replayClock, postTimer, replaySpeed = .4f;
        int replayLength, replayStart, replayHit, replayPass;
        int finishAt = -1;        // ring slot of the tick that ended the fight
        FightEvent lastBlow;      // the last clean hit: in a replay, the one that ended it
        bool haveBlow, replayStruck;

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
            qualityPicked = PlayerPrefs.HasKey(QualityKey);
            quality = StartQuality(Application.isMobilePlatform, Application.platform == RuntimePlatform.IPhonePlayer, SystemInfo.systemMemorySize,
                PlayerPrefs.GetInt(QualityKey, -1), PlayerPrefs.GetInt("octagon.quality", -1));
            if (Application.isMobilePlatform) PhoneProfile(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset);
            muted = PlayerPrefs.GetInt("octagon.muted", 0) == 1;
            SoundMix.Load(); Comfort.Load(); // Build 019: the player's sound mix and comfort settings
            Haptics.Level = Mathf.Clamp(PlayerPrefs.GetInt("octagon.haptics", 2), 0, 2);
            fpsMode = Mathf.Clamp(PlayerPrefs.GetInt("octagon.fps", 0), 0, 3);
            rulesIdx = Mathf.Clamp(PlayerPrefs.GetInt("octagon.rules", 0), 0, RulesLabels.Length - 1);
            CallUp(); // Build 009: fighter select without the training partners, with the fighters of finished careers; and the last picks

            var camGo = new GameObject("Fight camera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.018f, .022f, .032f);
            cam.nearClipPlane = .1f; cam.farClipPlane = 60f; cam.fieldOfView = 42f;
            cam.allowDynamicResolution = false; // Build 009: the presets scale the picture with URP's render scale (RenderScale)
            if (Application.isPlaying) camGo.AddComponent<AudioListener>();
            var ucd = cam.GetUniversalAdditionalCameraData();
            if (ucd != null) ucd.renderPostProcessing = true; // BroadcastLook sets the grade, AA and dithering per quality preset
            fcam = new FightCamera(cam);

            arena = ArenaBuilder.Build(transform, mats, quality);
            arena.crowd.Lens = cam.transform;
            look = new BroadcastLook(transform, cam) { Key = arena.key };
            look.ApplyQuality(quality);
            look.CaptureReflections(); // the lit, empty arena (fighters are spawned after this)
            sfx = new FightAudio(transform) { Muted = muted };
            crowd = new CrowdAudio(transform) { Muted = muted };
            music = new MenuMusic(transform) { Muted = muted };
            voice = new Announcer(transform) { Muted = muted };
            fx = new ImpactFx(transform, mats);
            fightFx = new FightFx(transform, mats, quality) { Blood = PlayerPrefs.GetInt("octagon.blood", 1) == 1, Crowd = arena.crowd, Bodies = views, Key = arena.key };
            hud = new OctagonHud(transform) { ShowTouchControls = Application.isMobilePlatform };
            if (Application.isMobilePlatform) input.SetDevice(hud.Device = PromptDevice.Touch);
            hud.OnAction = OnHudAction;
            hud.ApplyTextSize(); // Build 019
            debug = PlayerPrefs.GetInt("octagon.tester", 0) == 1; // Build 008: the tester overlay stays on until it is turned off
            hud.ShowTester(debug);
            ApplyQuality();
            look.Hit(1f); // seen by nobody behind the start picture: a phone prepares this version of the picture's shader when it is first drawn, and that was the first hard hit of the first fight
            EnterMenu();
            hud.WillNeed(Data.fighters);
        }

        // ------------------------------------------------------------ setup
        FightConfig MakeConfig(bool attract)
        {
            var c = new FightConfig
            {
                fighterA = Data.fighters[pIdx].id, fighterB = Data.fighters[cIdx].id,
                rounds = titleFight && !attract ? 5 : RoundOptions[roundIdx], roundSeconds = Data.rules.roundSeconds,
                difficulty = difficulty, seed = DebugSeed > 0 ? DebugSeed : Random.Range(1, int.MaxValue)
            };
            if (attract) { c.training = true; c.drill = TrainingDrill.Sparring; return c; }
            if (!titleFight && (modeIdx == 0 || modeIdx == 4)) { c.koMode = rulesIdx == 1; c.standAndBang = rulesIdx == 2; } // a title fight is fought as it is
            switch (modeIdx)
            {
                case 1: c.training = true; c.drill = TrainingDrill.Sparring; break;
                case 2: c.training = true; c.drill = TrainingDrill.Defense; break;
                case 3: c.training = true; c.drill = TrainingDrill.Pads; break;
                case ClassMode: c.training = true; c.drill = TrainingDrill.Submissions; break;
                case SchoolMode: c.training = true; c.drill = TrainingDrill.School; c.schoolFrom = SchoolReached % GroundSchool.Count; break; // Build 018: where the player got to (after the last: from the start)
            }
            ChaseConfig(c); // Build 016: a daily challenge or a Grand Prix bout has rules of its own
            return c;
        }

        void BuildFight(FightConfig config, bool cpuA)
        {
            for (int i = 0; i < 2; i++) views[i]?.Destroy();
            rampWalk = false; walking[0] = walking[1] = false;
            hud?.ReleaseLevel();
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            ClearCeremony();
            fightFx?.ClearCanvas();
            look?.SetFinish(0);
            finishShot = replayDue = false; hud?.ClearWipe(); fightFx?.CutShow();
            faceOff = false; ResetOfficials(); voice?.Stop(); // Build 014
            config.subStyle = hud != null && !cpuA ? hud.PlayerSubStyle : SubStyle.Needle; // Build 018: the player's grip battle (a CPU in the red corner plays the needle)
            Sim = new FightSim(Data, config);
            calfLanded = 0; photo = false; // Build 016
            for (int i = 0; i < 2; i++)
            {
                views[i] = new FighterView(transform, Sim.f[i].def, mats, true, LookAhead(Sim.f[i].def));
                if (!config.training) views[i].PrepareFace(mats); // Build 011: the marks of the fight
                prev[i].CopyFrom(Sim.f[i]); view[i].CopyFrom(Sim.f[i]);
            }
            wanted.Clear();
            Face();
            brainB = new CpuBrain(1, config.difficulty, config.seed) { drill = config.drill };
            brainA = cpuA ? new CpuBrain(0, config.difficulty, config.seed + 99) : null;
            if (hud != null) { hud.Watching = cpuA; hud.Resting = false; }
            acc = 0;
            input.Clear();
            ring = new FighterState[RingTicks, 2];
            ringGround = new GroundState[RingTicks];
            for (int t = 0; t < RingTicks; t++) { ring[t, 0] = new FighterState(); ring[t, 1] = new FighterState(); }
            ringHead = ringCount = 0; finishAt = -1; haveBlow = false;
            BeginReel(); // Build 014
            ForgetShare(); // Build 014: a clip of the last fight still being finished is dropped
            ResetVoice(); // Build 014: nobody has been called hurt yet
            fcam.Snap();
            foreach (var v in views) v.poser.Snap();
            undrawn = true;
        }

        /// <summary>The two views know each other.</summary>
        void Face()
        {
            // Build 006: each rig aims its strikes at the other fighter's rendered head and body
            if (views[0].rig != null && views[1].rig != null) { views[0].rig.Opponent = views[1].rig; views[1].rig.Opponent = views[0].rig; }
            views[0].poser.rival = views[1].poser; views[1].poser.rival = views[0].poser; // Build 007: the measure of both bodies for a knee in the clinch
        }

        /// <summary>A new fight gets its first picture in the frame that makes it. From the versus screen into a walkout or into training nothing else drew one, so for a
        /// frame both fighters stood there the way they were modelled, with their arms stretched out, under name cards that had no place yet.</summary>
        bool undrawn;
        void FirstPicture()
        {
            if (!undrawn) return;
            if (state == AppState.Walkout) { if (faceOff) UpdateFaceOff(0); else if (rampWalk) UpdateRampWalkout(0); else UpdateWalkout(0); }
            else if (state == AppState.Fight) ShowFight(0);
        }

        public void StartFightFromMenu()
        {
            careerFight = careerDrill = false; firstNight = firstNightFight = false;
            if (chase == ChaseKind.None && picksP < 0) SavePicks(); // Build 016: a challenge's fighters are not the player's picks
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
            bool sameClass = SameClass(a, b);
            string bout = careerFight ? career.S.fight.billing : titleFight ? TitleBout(a, b) : sameClass ? a.weightClass.ToUpperInvariant() + " MAIN EVENT" : modeIdx == 4 ? "EXHIBITION" : "OPEN WEIGHT MAIN EVENT";
            string billing = bout + "  ·  " + Sim.config.rounds + " ROUND" + (Sim.config.rounds > 1 ? "S" : "");
            voiceBout = bout;
            hud.SetTale(a, b, careerFight ? CareerEventLine() : "MOTOR CITY MMA  ·  FIGHT NIGHT  ·  McMORRAN ARENA, PORT HURON", billing);
            hud.ShowScreen("tale");
            sfx.Boom(.8f);
            fightFx.Excite(.6f);
            if (!BeginRampWalkout()) VoiceIntro(0); // Build 007: ramp walkouts when the owner's arena is in the build (Build 014: the announcer introduces each corner)
        }

        /// <summary>A title fight is for the fighters' own division, or the open weight belt when they come from different ones.</summary>
        static string TitleBout(FighterDef a, FighterDef b) =>
            (SameClass(a, b) ? a.weightClass.ToUpperInvariant() : "OPEN WEIGHT") + " TITLE FIGHT";

        static bool SameClass(FighterDef a, FighterDef b) =>
            !string.IsNullOrEmpty(a.weightClass) && string.Equals(a.weightClass, b.weightClass, System.StringComparison.OrdinalIgnoreCase);

        void UpdateWalkout(float dt)
        {
            walkT += dt;
            if (walkT >= WalkoutSplit && walkT - dt < WalkoutSplit) VoiceIntro(1); // Build 014: the blue corner's turn
            bool skip = walkT > .35f && (input.ConfirmPressed || input.Any || input.PausePressed || hud.Touch.active && walkT > .6f);
            float end = WalkoutSplit * 2f + .9f;
            views[0].Override(walkT < WalkoutSplit ? AnimatedFighterRig.TauntOf(Sim.f[0].def.id) : null, walkT); // Build 019: his own taunt
            views[1].Override(walkT >= WalkoutSplit && walkT < WalkoutSplit * 2f ? AnimatedFighterRig.TauntOf(Sim.f[1].def.id) : null, walkT - WalkoutSplit);
            hud.UpdateTale(walkT, WalkoutSplit);
            hud.UpdateBroadcastOnly(dt);
            var shot = walkT < WalkoutSplit ? FightCamera.Shot.WalkoutA : walkT < WalkoutSplit * 2f ? FightCamera.Shot.WalkoutB : FightCamera.Shot.Intro;
            float shotTime = walkT < WalkoutSplit ? walkT : walkT < WalkoutSplit * 2f ? walkT - WalkoutSplit : 0f; // the fight intro continues the crane from here
            RenderWorld(dt, shot, shotTime);
            if (skip || walkT >= end) { views[0].Override(null, 0); views[1].Override(null, 0); BeginFaceOff(); } // Build 014: the face-off first
        }

        void BeginFight()
        {
            state = AppState.Fight;
            hud.ShowScreen("fight");
            hud.ClearCallouts();
            coach.Reset(); hud.CoachHide(); // Build 019
            fcam.Snap();
            string a = Sim.f[0].def.name, b = Sim.f[1].def.name;
            if (careerDrill) { hud.Announce((lessonIdx >= 0 ? "MOVE LESSON · " + MoveBook.All[lessonIdx].name : "CAREER CAMP · " + CareerData.Session(drillSession).name) + " · " + (int)DrillSeconds + " SECONDS"); return; }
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
            careerFight = careerDrill = false; firstNight = firstNightFight = false; // Build 016
            if (screen != "vs") { chase = ChaseKind.None; PutPicksBack(); if (screen != "main") chaseOpen = false; photo = false; }
            state = AppState.Menu;
            HideOfficials(); // Build 014: no referee on the stage
            fe = screen;
            feTimer = 0;
            settingsOpen = false;
            wanted.Clear();
            if (screen == "select") { pickingOpp = false; LegendPictures(); }
            if (screen == "vs") WantPicks();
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
                case 0: return "FIGHT NIGHT · " + RoundOptions[roundIdx] + " ROUND" + (RoundOptions[roundIdx] > 1 ? "S" : "") + RulesTags[rulesIdx];
                case 4: return "WATCH · CPU vs CPU" + RulesTags[rulesIdx];
                default: return ModeNames[modeIdx].Replace("MODE: ", "");
            }
        }

        void RefreshMenu()
        {
            var p = Data.fighters[pIdx]; var c = Data.fighters[cIdx];
            string diff = "CPU: " + difficulty.ToString().ToUpperInvariant();
            string rounds = InCamp ? ModeNames[modeIdx].Replace("MODE: TRAINING · ", "DRILL: ") : titleFight ? "5 ROUNDS" : RoundOptions[roundIdx] + " ROUND" + (RoundOptions[roundIdx] > 1 ? "S" : "");
            hud.SetMain(p, c, mainFocus, settingsOpen, diff, "ROUNDS: " + RoundOptions[roundIdx], "QUALITY: " + quality.ToString().ToUpperInvariant(), muted,
                "Octagon Clash · " + BuildLabel + " · Motor City MMA\n" + CrowdCredit, fightFx == null || fightFx.Blood, settingsRow,
                "CONTROLS: " + hud.SchemeLabel, HapticsLabel, FpsLabels[fpsMode], RulesLabels[rulesIdx], hud.SubStyleLabel);
            hud.SetSelect(rosterDefs, roster, p, c, pickingOpp, ModeLine(), rounds, diff);
            RefreshChase(); // Build 016
            hud.SetVersus(p, c, titleFight ? TitleBout(p, c) : modeIdx == 4 ? "EXHIBITION" : InCamp ? "TRAINING CAMP" : "MAIN EVENT",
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
            RenderScale(quality == QualityPreset.Performance ? .8f : quality == QualityPreset.Balanced ? .9f : 1f);
        }

        /// <summary>Build 009: the lower presets draw the 3D picture smaller and URP stretches it to the screen in its own final pass. Builds
        /// 007 and 008 did this with dynamic resolution, which on the owner's iPhone stretched a corner of the picture over the whole screen
        /// in PERFORMANCE: the fighters pushed off the right edge and cut, the picture coarse. In the built game only: the settings asset of
        /// the project stays as it is (as <see cref="PhoneProfile"/>).</summary>
        public static void RenderScale(float scale)
        {
            if (Application.isEditor) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) rp.renderScale = Mathf.Clamp(scale, .5f, 1f);
        }

        // ---- Build 007: every phone started on PERFORMANCE (30 fps, no shadows, no bloom, half the lights) and that start value was saved, so nobody saw more.
        const string QualityKey = "octagon.graphics"; // only what the player picked by hand
        bool qualityPicked; float slowFor;

        /// <summary>The preset a device starts with: what the player picked; otherwise BALANCED on a phone with the memory of a recent one, QUALITY on a computer.</summary>
        public static QualityPreset StartQuality(bool phone, bool apple, int memoryMB, int picked, int before007)
        {
            if (picked >= 0) return (QualityPreset)Mathf.Clamp(picked, 0, 2);
            if (!phone) return before007 >= 0 ? (QualityPreset)Mathf.Clamp(before007, 0, 2) : QualityPreset.Quality;
            int auto = (int)(memoryMB >= (apple ? 3300 : 5500) ? QualityPreset.Balanced : QualityPreset.Performance);
            return (QualityPreset)Mathf.Clamp(Mathf.Max(auto, before007), 0, 2); // more than the old start value can only have been picked by hand
        }

        /// <summary>The phone profile spreads one 1024-pixel shadow map over 50 m: blocks of shadow beside the feet. The cage needs a fraction of that.
        /// (In the built game only: the settings asset of the project stays as it is.)</summary>
        public static void PhoneProfile(UniversalRenderPipelineAsset rp) { if (rp != null) rp.shadowDistance = Mathf.Min(rp.shadowDistance, 14f); }

        /// <summary>True once the frame rate has stayed well under the target for five seconds.</summary>
        public static bool TooSlow(ref float slowFor, float fps, int target, float dt)
        {
            slowFor = fps < Mathf.Min(target, 60) * .72f ? slowFor + dt : Mathf.Max(0f, slowFor - dt * 2f);
            return slowFor > 5f;
        }

        /// <summary>A phone that can't hold the frame rate in a fight steps down a preset by itself, unless the player picked one.</summary>
        void KeepSmooth(float dt)
        {
            if (!Application.isMobilePlatform || qualityPicked || quality == QualityPreset.Performance || state != AppState.Fight) return;
            if (!TooSlow(ref slowFor, fpsSmooth, TargetFps(), dt)) return;
            slowFor = 0; quality--; ApplyQuality();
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
            if (ChaseAction(id)) return; // Build 016: CHALLENGES and photo mode
            switch (id)
            {
                case "controls":
                    hud.NextScheme(); // all four layouts in turn (it used to flip between two, so the Strike Wheel was lost)
                    RefreshMenu(); RefreshPause(); break;
                case "pause-page": hud.NextPausePage(); RefreshPause(); break; // Build 018: MOVES
                case "substyle": // Build 018: the grip battle, AUTO (the layout's own) or any of the four
                    hud.NextSubStyle();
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
                case "rules":
                    rulesIdx = (rulesIdx + 1) % RulesLabels.Length;
                    PlayerPrefs.SetInt("octagon.rules", rulesIdx);
                    RefreshMenu(); break;
                case "title-start": EnterFrontEnd("main"); break;
                case "career": OpenCareer(); break;
                case "fightnight": titleFight = false; modeIdx = 0; EnterFrontEnd("select"); break;
                case "titlefight": titleFight = true; modeIdx = 0; EnterFrontEnd("select"); break;
                case "training": titleFight = false; modeIdx = hud.KnowsHolds ? 1 : SchoolMode; EnterFrontEnd("select"); break; // Build 009: first the class, for who has never put on a hold (Build 018: Ground School, which has the class in it)
                case "watch": titleFight = false; modeIdx = 4; EnterFrontEnd("select"); break;
                case "firstnight": StartFirstNight(); break; // Build 016: the tutorial
                case "settings": settingsOpen = !settingsOpen; chaseOpen = false; settingsRow = 0; hud.SettingsPage = 0; RefreshMenu(); break;
                // Build 019: SOUND & COMFORT
                case "settings-more": hud.SettingsPage = 1 - hud.SettingsPage; settingsRow = hud.SettingsPage == 1 ? 0 : OctagonHud.SettingsIds.Length - 1; RefreshMenu(); break;
                case "vol-music": SoundMix.Next(SoundMix.Bus.Music); RefreshMenu(); break;
                case "vol-hits": SoundMix.Next(SoundMix.Bus.Hits); sfx.Tap(0f); RefreshMenu(); break; // a sample at the new level
                case "vol-crowd": SoundMix.Next(SoundMix.Bus.Crowd); RefreshMenu(); break;
                case "vol-voice": SoundMix.Next(SoundMix.Bus.Voice); RefreshMenu(); break;
                case "shake": Comfort.NextShake(); fcam.Shake(.08f); RefreshMenu(); break; // shows what it does
                case "camera": Comfort.NextCamera(); RefreshMenu(); break; // Build 019
                case "flashes": Comfort.ToggleFlashes(); RefreshMenu(); break;
                case "textsize": Comfort.ToggleLargeText(); hud.ApplyTextSize(); RefreshMenu(); RefreshPause(); break;
                case "tips": Comfort.ToggleTips(); if (Comfort.Tips) CornerCoach.ForgetAll(); RefreshMenu(); break; // Build 019: turned back on, the coach starts over
                case "tester": // Build 008: five taps on the build line, at most a second apart
                    testerTaps = Time.unscaledTime - testerTapAt < 1f ? testerTaps + 1 : 1;
                    testerTapAt = Time.unscaledTime;
                    if (testerTaps >= 5) { testerTaps = 0; SetTester(!debug); Haptics.Play(HapticKind.Medium); }
                    break;
                case "blood":
                    if (fightFx != null) { fightFx.Blood = !fightFx.Blood; PlayerPrefs.SetInt("octagon.blood", fightFx.Blood ? 1 : 0); }
                    RefreshMenu(); break;
                case "back": EnterFrontEnd(fe == "select" ? "main" : "title"); break;
                case "side": pickingOpp = !pickingOpp; RefreshMenu(); break;
                case "random": PickAnyone(); RefreshMenu(); break;
                case "page": hud.NextPage(); RefreshMenu(); break;
                case "vs-skip": if (fe == "vs") StartFightFromMenu(); break;
                case "p-prev": pIdx = Cycle(pIdx, -1, cIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "p-next": pIdx = Cycle(pIdx, 1, cIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "c-prev": cIdx = Cycle(cIdx, -1, pIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "c-next": cIdx = Cycle(cIdx, 1, pIdx); BuildFight(MakeConfig(true), true); RefreshMenu(); break;
                case "mode": modeIdx = (modeIdx + 1) % ModeNames.Length; RefreshMenu(); break;
                case "difficulty": difficulty = (Difficulty)(((int)difficulty + 1) % 3); RefreshMenu(); break;
                case "rounds":
                    if (fe == "select" && InCamp) modeIdx = modeIdx == SchoolMode ? 1 : modeIdx == ClassMode ? SchoolMode : modeIdx == 3 ? ClassMode : modeIdx + 1;
                    else if (!(fe == "select" && titleFight)) roundIdx = (roundIdx + 1) % RoundOptions.Length;
                    RefreshMenu(); break;
                case "quality":
                    quality = (QualityPreset)(((int)quality + 1) % 3);
                    qualityPicked = true; PlayerPrefs.SetInt(QualityKey, (int)quality);
                    ApplyQuality(); RefreshMenu(); RefreshPause(); break;
                case "mute": muted = !muted; sfx.Muted = music.Muted = crowd.Muted = voice.Muted = muted; PlayerPrefs.SetInt("octagon.muted", muted ? 1 : 0); RefreshPause(); RefreshMenu(); break;
                case "start":
                    if (state == AppState.Menu && fe != "vs") { EnterFrontEnd("vs"); }
                    else StartFightFromMenu();
                    break;
                case "resume": state = AppState.Fight; hud.ShowScreen("fight"); break;
                case "restart": case "rematch":
                    if (InCareerBout) { if (id == "rematch") OnCareerAction("career-continue"); break; }
                    StartFightFromMenu(); break;
                case "select": EnterFrontEnd("select"); break;
                case "share": BeginShare(); break; // Build 011
                case "highlights": StartReel(); break; // Build 014
                default:
                    if (id.StartsWith("career-")) { OnCareerAction(id); break; }
                    if (id.StartsWith("pick-") && int.TryParse(id.Substring(5), out int k) && roster.Contains(k)) Pick(k);
                    break;
            }
        }

        void Pick(int k)
        {
            if (!pickingOpp)
            {
                if (k == cIdx) cIdx = pIdx;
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
            var ids = hud.CurrentSettingsIds; // Build 019: the page that shows
            int n = ids.Length;
            if (dy != 0) { settingsRow = (settingsRow - (int)Mathf.Sign(dy) + n) % n; RefreshMenu(); }
            if (confirm) OnHudAction(ids[settingsRow]);
            if (back) { if (hud.SettingsPage == 1) { hud.SettingsPage = 0; settingsRow = 0; } else settingsOpen = false; RefreshMenu(); }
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
                    if (chaseOpen) { ChaseNav((int)nav.y, input.ConfirmPressed, input.BackPressed); break; } // Build 016
                    if (nav.y != 0) { mainFocus = (mainFocus - (int)Mathf.Sign(nav.y) + OctagonHud.MainItemCount) % OctagonHud.MainItemCount; RefreshMenu(); }
                    if (input.ConfirmPressed) OnHudAction(OctagonHud.MainIds[mainFocus]);
                    if (input.BackPressed) EnterFrontEnd("title");
                    break;
                case "select":
                {
                    if (nav != Vector2.zero) { MovePick(nav); RefreshMenu(); }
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
            DropCardGirl();
            DropBelt();
        }

        bool WearBelt(int i)
        {
            var lib = OctagonAnimLibrary.Load();
            belt = ChampionBelt.Wear(lib != null ? lib.belt : null, views[i], Sim.f[i], out beltMesh);
            if (belt != null && views[i].rig != null) views[i].rig.BeltOn = true; // Build 019: the belt is fitted to the first win pose
            return belt != null;
        }

        void DropBelt()
        {
            OctagonUtil.Kill(belt); OctagonUtil.Kill(beltMesh);
            belt = null; beltMesh = null;
            if (views != null) foreach (var v in views) if (v?.rig != null) v.rig.BeltOn = false;
        }

        /// <summary>How a title winner is called: the champion of the division who won keeps the belt.</summary>
        string BeltCall(int winner) => Sim.f[winner].def.champion && SameClass(Sim.f[0].def, Sim.f[1].def) ? "AND STILL..." : "AND NEW...";

        readonly bool[] strolling = new bool[2];
        readonly float[] strollT = new float[2], restT = new float[2];

        /// <summary>Build 007: between the rounds, and after a fight that went to the judges, the fighters walk back to their corners and catch
        /// their breath (the simulation moves them, see FightSim.WalkOff; they stood frozen in their last pose for the whole break).</summary>
        void UpdateCorners(float dt)
        {
            if (Sim == null) return;
            var method = Sim.phase == FightPhase.Over && Sim.result != null ? Sim.result.method : FightMethod.None;
            bool on = !Sim.config.training && (Sim.phase == FightPhase.RoundBreak || method == FightMethod.Decision || method == FightMethod.Draw);
            var lib = on ? OctagonAnimLibrary.Load() : null;
            var walk = lib != null ? lib.Clip(AnimatedFighterRig.WalkClip) : null;
            for (int i = 0; i < 2; i++)
            {
                var s = Sim.f[i];
                if (views[i] == null) continue;
                float v = CombatGeometry.Flat(s.vel).magnitude, pace = walk != null ? views[i].WalkPace(walk) : 0;
                bool steps = v > .2f, ahead = Vector3.Dot(s.vel, s.Forward) > v * .5f; // stepping back off the other one keeps the fight stance
                if (!on || s.mode != FighterMode.Neutral || steps && (!ahead || pace < .3f))
                {
                    if (strolling[i]) views[i].Override(null, 0);
                    strolling[i] = false;
                }
                else
                {
                    strolling[i] = true;
                    if (steps) { strollT[i] += dt * v / pace; views[i].Walk(strollT[i], default, false); }
                    else { restT[i] += dt; views[i].Stand(restT[i] + i * 1.7f, false, AnimatedFighterRig.CasualIdle); } // Build 015: the owner's casual idle
                }
            }
        }

        // the ring girl: round the far side of the canvas in a narrow oval, between the corners, with the card for the next round
        const float LapWide = 1.6f, LapDeep = 2.75f, CardWidth = .5f, CardHeight = .42f;
        float cardGirlLap, cardGirlFar = 1f, cardGirlWay = 1f;
        bool cardGirlDue;
        GameObject roundCard;
        readonly Material[] roundCards = new Material[6];

        void DropCardGirl()
        {
            cardGirl?.Destroy(); cardGirl = null; cardGirlDue = false;
            if (roundCard != null) OctagonUtil.Kill(roundCard);
            roundCard = null;
        }

        Vector3 CardGirlLap(float a) => new Vector3(Mathf.Cos(a) * LapWide, 0, Mathf.Sin(a) * LapDeep * cardGirlFar);
        Vector3 CardGirlAlong(float a) => new Vector3(-Mathf.Sin(a) * LapWide, 0, Mathf.Cos(a) * LapDeep * cardGirlFar) * cardGirlWay;

        /// <summary>Where the ring girl comes on, and which way round she goes: clear of two fighters who are walking to their corners.</summary>
        void PlaceCardGirl(float pace)
        {
            float best = float.MinValue, at = .45f, way = 1f;
            foreach (float w in new[] { 1f, -1f })
                for (float from = .35f; from < 1.9f; from += .14f) // on the far side, in front of the camera
                {
                    cardGirlWay = w;
                    float a = w > 0 ? from : Mathf.PI - from, start = a, near = 9f;
                    for (float t = 0; t < 4f; t += .1f)
                    {
                        Vector3 her = CardGirlLap(a);
                        for (int i = 0; i < 2; i++)
                        {
                            Vector3 him = Sim.f[i].pos + Vector3.ClampMagnitude(CombatGeometry.Flat(FightSim.CornerSpot(i) - Sim.f[i].pos), 1.25f * t);
                            near = Mathf.Min(near, CombatGeometry.Flat(her - him).magnitude);
                        }
                        a += w * pace * .1f / CardGirlAlong(a).magnitude;
                    }
                    float score = Mathf.Min(near, 1.1f) - .04f * Mathf.Abs(from - .7f);
                    if (score > best) { best = score; at = start; way = w; }
                }
            cardGirlLap = at; cardGirlWay = way;
        }

        /// <summary>A white board with the number of the next round on both sides.</summary>
        GameObject MakeRoundCard(int round)
        {
            round = Mathf.Clamp(round, 2, 5);
            if (roundCards[round] == null)
            {
                var tex = Resources.Load<Texture2D>("Octagon/UI/Cards/card_" + round);
                if (tex == null) return null;
                roundCards[round] = mats.Get(MaterialLibrary.Kind.Lit, Color.white, .15f, tex);
            }
            var card = new GameObject("Round card");
            card.transform.SetParent(transform, false);
            for (int side = 0; side < 2; side++)
            {
                var q = OctagonUtil.Primitive(PrimitiveType.Quad, side == 0 ? "Front" : "Back", card.transform, roundCards[round]).transform;
                q.localScale = new Vector3(CardWidth, CardHeight, 1);
                q.localPosition = new Vector3(0, 0, side == 0 ? -.004f : .004f);
                q.localRotation = Quaternion.Euler(0, side * 180f, 0);
            }
            return card;
        }

        /// <param name="atOnce">Without the wipe (CI).</param>
        void UpdateCardGirl(float dt, bool atOnce = false)
        {
            bool want = state == AppState.Fight && Sim.phase == FightPhase.RoundBreak && !Sim.config.training;
            if (!want) { if (cardGirl != null || cardGirlDue) DropCardGirl(); return; }
            const float rate = .82f;
            var lib = OctagonAnimLibrary.Load();
            var walk = lib != null ? lib.Clip(AnimatedFighterRig.WalkClip) : null;
            if (cardGirl == null)
            {
                var ch = lib != null ? lib.Character("courtney") : null;
                if (ch == null || walk == null) return;
                if (!atOnce)
                {
                    // she comes on behind the broadcast wipe, a moment after the bell (she used to appear between the fighters)
                    if (!cardGirlDue)
                    {
                        if (Sim.phaseTimer > Data.rules.breakSeconds - CardGirlAfter || DoctorInCorner) return; // Build 014: after the doctor
                        cardGirlDue = true; hud.Wipe();
                    }
                    if (!hud.WipeHalf) return;
                }
                cardGirl = new SimpleClipPlayer(ch.prefab, transform, 1.68f / Mathf.Max(.5f, ch.height));
                if (!cardGirl.Valid) { cardGirl.Destroy(); cardGirl = null; return; }
                cardGirlT = 0;
                cardGirlFar = cam.transform.position.z > 0 ? -1f : 1f;
                PlaceCardGirl(CardGirlPace());
                roundCard = MakeRoundCard(Sim.round + 1);
            }
            // facing her direction of travel, as fast as her steps carry her
            float CardGirlPace() { float p = walk.groundPace * cardGirl.PaceScale * rate; return p < .4f ? 1.2f : p; }
            float pace = CardGirlPace();
            for (float left = dt; left > 0; left -= .02f) cardGirlLap += cardGirlWay * pace * Mathf.Min(left, .02f) / CardGirlAlong(cardGirlLap).magnitude;
            cardGirlT += dt;
            cardGirl.instance.transform.SetPositionAndRotation(CardGirlLap(cardGirlLap), Quaternion.LookRotation(CardGirlAlong(cardGirlLap), Vector3.up));
            cardGirl.Play(walk.clip, cardGirlT * rate % walk.length, true);
            if (roundCard != null) cardGirl.HoldUp(roundCard.transform, CardWidth, CardHeight, cam.transform.position);
        }

        void UpdateBelt()
        {
            if (!titleFight || belt != null || Sim.result == null || Sim.result.winner < 0 || Sim.config.training) return;
            var w = Sim.f[Sim.result.winner];
            if (w.mode != FighterMode.Victory || w.modeTime < .35f) return; // Build 007: once they are on their feet (it was strapped on askew in the first frame)
            if (!WearBelt(Sim.result.winner)) return;
            var plate = beltMesh.bounds; // a glint as it goes on
            fx.Spawn(belt.transform.TransformPoint(new Vector3(0, plate.center.y, plate.max.z)), .7f, new Color(1f, .82f, .35f));
            if (state != AppState.Results) hud.Callout(BeltCall(Sim.result.winner) + " CHAMPION!", new Color(1f, .82f, .3f));
        }

        void RefreshPause()
        {
            if (hud == null) return;
            hud.SetPauseButtons(InCareerBout, careerDrill);
            hud.MyCombo = Sim != null ? FightSim.Signature(Sim.f[0]).name : null;
            hud.SetPause("QUALITY: " + quality.ToString().ToUpperInvariant(), muted);
        }

        void PauseFight() { state = AppState.Paused; hud.ResetPausePage(); RefreshPause(); hud.ShowScreen("pause"); input.Clear(); }

        // ------------------------------------------------------------ loop
        void Update()
        {
            if (!Booted) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Mathf.Max(Time.unscaledDeltaTime, .001f), .05f);
            KeepSmooth(dt);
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
            if (input.DebugPressed) SetTester(!debug);
            if (input.MutePressed && !CareerTyping) OnHudAction("mute");
            TakeLook();
            hud.ReadAhead();

            switch (state)
            {
                case AppState.Menu:
                    feTimer += dt;
                    if (!editingLayout && !layoutClosed && hud.CurrentScreen != "layout") FrontEndInput();
                    if (state != AppState.Menu) break;
                    hud.UpdateFrontEnd(dt);
                    if (fe == "title" || fe == "main") { StepSim(dt, true); RenderWorld(dt, FightCamera.Shot.Menu, 0); }
                    else if (StageOn) RenderStage(dt);
                    break;
                case AppState.Walkout:
                    if (faceOff) UpdateFaceOff(dt); else if (rampWalk) UpdateRampWalkout(dt); else UpdateWalkout(dt);
                    break;
                case AppState.Fight:
                    if (input.PausePressed) { PauseFight(); break; }
                    if (input.ResetPressed && !InCareerBout && !firstNight) { StartFightFromMenu(); break; }
                    StepSim(dt, false);
                    UpdateCareerBout();
                    UpdateFirstNight(dt); // Build 016
                    if (state != AppState.Fight) break;
                    ShowFight(dt);
                    if (Sim.phase == FightPhase.Over) { state = AppState.PostFight; postTimer = 0; UpdateCardGirl(0); }
                    break;
                case AppState.Paused:
                    if (input.PausePressed && !layoutClosed && hud.CurrentScreen == "pause") { OnHudAction("resume"); break; }
                    RenderWorld(0, FightCamera.Shot.Broadcast, 0);
                    if (photo) UpdatePhoto(dt); // Build 016
                    break;
                case AppState.PostFight:
                    ShowFinish(dt);
                    break;
                case AppState.Replay:
                    UpdateReplay(dt);
                    break;
                case AppState.Results:
                    if (verdictT >= 0f)
                    {
                        // Build 014: "and the winner" first, the panel after it
                        UpdateVerdict(dt);
                        StepSim(dt, false); UpdateBelt(); UpdateCorners(dt);
                        RenderWorld(dt, verdictT >= 0f ? FightCamera.Shot.Verdict : FightCamera.Shot.Broadcast, Mathf.Max(0f, verdictT));
                        break;
                    }
                    ShareNews(dt); // Build 014: the share sheet once the clip is written
                    if (input.ConfirmPressed) OnHudAction(careerFight ? "career-continue" : "rematch");
                    else if (input.ResetPressed && !careerFight) OnHudAction("rematch");
                    if (state != AppState.Results) break;
                    StepSim(dt, false);
                    UpdateBelt(); // skipped ahead before the winner was up
                    UpdateCorners(dt);
                    RenderWorld(dt, FightCamera.Shot.Broadcast, 0);
                    break;
            }
            FirstPicture();
            WarmUpEffects(); // Build 019
            if (state == AppState.Menu || state == AppState.Results || state == AppState.Paused) hud.UpdateBroadcastOnly(dt); // letterbox / flash settle
            music.Update(state == AppState.Menu, dt);
            voice.Update();
            SoundMix.UpdateDuck(voice.Speaking, dt); // Build 019: the room dips under the announcer
            UpdateCrowd(dt);
            fx.Update(dt, cam.transform);
            fightFx.Update(dt * (state == AppState.Replay ? replaySpeed : fxScale), cam);
            arena.crowd.Render(dt, Time.time);
            if (debug) hud.UpdateTester(Time.unscaledDeltaTime, BuildLabel, TesterStatus);
        }

        int testerTaps;
        float testerTapAt = -9f;

        /// <summary>Build 008: the tester overlay on or off (F1, or five taps on the build line), remembered.</summary>
        void SetTester(bool on)
        {
            debug = on;
            hud.ShowTester(on);
            PlayerPrefs.SetInt("octagon.tester", on ? 1 : 0);
        }

        /// <summary>Build 008: what the tester overlay says about the game, four times a second.</summary>
        string TesterStatus()
        {
            var sb = new System.Text.StringBuilder(320);
            sb.Append(state).Append(" · ").Append(quality).Append(" · crowd drawn ").Append(arena.crowd.Visible);
            if (crowd != null) sb.Append(" · crowd sound ").Append(Mathf.RoundToInt(crowd.Heat * 100)).Append('%');
            if (Sim != null)
            {
                sb.Append("\n").Append(Sim.phase).Append(" · round ").Append(Sim.round).Append(" · tick ").Append(Sim.tick).Append(" · sim ").Append(simMs.ToString("0.00")).Append(" ms");
                for (int i = 0; i < 2; i++)
                {
                    var f = Sim.f[i];
                    sb.Append(i == 0 ? "\nA " : "\nB ").Append(f.def != null ? f.def.id : "?").Append(' ').Append(f.mode).Append(' ')
                      .Append(Mathf.RoundToInt(f.hp)).Append(" hp ").Append(Mathf.RoundToInt(f.stamina)).Append(" st");
                    if (views[i] != null) sb.Append(" · ").Append(views[i].Mode);
                }
                sb.Append("\n");
                if (Sim.ground != null) sb.Append("ground ").Append(Sim.ground.position).Append(" · ");
                else if (Sim.clinch != null) sb.Append("clinch · ");
                if (Sim.hold != null)
                    sb.Append(Sim.hold.hold).Append(" squeeze ").Append(Mathf.RoundToInt(Sim.hold.gauge[0].fill)).Append("% escape ")
                      .Append(Mathf.RoundToInt(Sim.hold.gauge[1].fill)).Append("% · ");
                sb.Append("CPU ").Append(brainB != null ? brainB.LastIntent : "-").Append(" · ").Append(Sim.Distance.ToString("0.00")).Append(" m");
            }
            if (mats.MissingTemplates) sb.Append("\nWARNING: material templates missing");
            return sb.ToString();
        }

        /// <summary>Seconds of a round break before the stats cover the cage: the walk to the corners and the ring girl have the screen first.</summary>
        const float BreakPanelAfter = 2.3f, CardGirlAfter = .25f;

        /// <summary>After the fight: a knockout or a stoppage in slow motion, then its replay; a decision goes on to the results.</summary>
        void ShowFinish(float dt)
        {
            postTimer += dt;
            bool doctorStop = Sim.result != null && Sim.result.doctor; // Build 014: no blow to see again: the cut close up, then the broadcast
            bool finish = !doctorStop && Sim.result != null && (Sim.result.method == FightMethod.KO || Sim.result.method == FightMethod.TKO || Sim.result.method == FightMethod.Submission);
            // the whole fall plays in slow motion; a stoppage on the mat has no fall: the winner gets up and celebrates within the shot.
            // Build 008: a tap-out plays the taps in slow motion, then the hold comes apart at full speed
            bool tapOut = finish && Sim.result.method == FightMethod.Submission;
            bool mat = finish && Sim.result.winner >= 0 && Sim.f[1 - Sim.result.winner].offMat != GrappleRole.None;
            float slow = finish && postTimer < (tapOut ? 2.1f : mat ? 1f : 2.6f) ? .35f : 1f;
            fxScale = slow;
            StepSim(dt * slow, false);
            UpdateBelt();
            // finishes: slow motion, low orbiting camera, black bars and a desaturated grade
            if (finish) FinishLook();
            UpdateCorners(dt * slow);
            bool docShot = doctorStop && postTimer < 1.7f;
            RenderWorld(dt, finish ? FightCamera.Shot.Finish : docShot ? FightCamera.Shot.Doctor : FightCamera.Shot.Broadcast, finish ? postTimer : docShot ? DoctorShotTime() + postTimer : 0, slow);
            hud.UpdateFight(Sim, dt, false, "");
            bool done = postTimer > (tapOut ? 3.9f : finish ? 3.4f : doctorStop ? 3.8f : 1.6f) || postTimer > .8f && input.ConfirmPressed; // not by the punch that ended it
            if (finish && ringCount > 90)
            {
                // into the replay behind the broadcast wipe
                if (done && !replayDue) { replayDue = true; hud.Wipe(); }
                if (replayDue && hud.WipeHalf) { replayDue = false; StartReplay(); }
            }
            else if (done) ShowResults();
        }
        bool replayDue;

        /// <summary>"the armbar", "a rear-naked choke": how the announcer names a hold.</summary>
        static string HoldLine(SubmissionState hs)
        {
            if (hs == null) return "a submission";
            string n = FightSim.HoldName(hs.Named).ToLowerInvariant().Replace("d'arce", "D'Arce").Replace("brabo", "Brabo");
            return hs.named == SubHold.None && hs.hold == SubHold.Armbar || hs.hold == SubHold.Kimura || hs.hold == SubHold.Guillotine ? "the " + n : "a " + n;
        }

        /// <summary>Black bars, a dark grade and the light show in the winner's colour.</summary>
        void FinishLook()
        {
            if (finishShot) return;
            finishShot = true;
            hud.ShowScreen("finish"); look.SetFinish(1f);
            fightFx.Show(true, Sim.result.winner == 1 ? FightFx.BlueLight : FightFx.RedLight);
        }

        /// <summary>What a frame of the fight shows once the simulation has moved on.</summary>
        void ShowFight(float dt)
        {
            // Build 014: a doctor's check in the corner has the screen before the stats
            bool doctorCorner = DoctorInCorner;
            bool panel = Sim.phase == FightPhase.RoundBreak && Sim.phaseTimer < Data.rules.breakSeconds - BreakPanelAfter && !doctorCorner;
            hud.Resting = Sim.phase == FightPhase.RoundBreak;
            hud.ShowScreenIfChanged(panel ? "break" : "fight");
            if (panel) UpdateBreak();
            UpdateCorners(dt);
            bool intro = Sim.phase == FightPhase.Intro, docShot = DoctorShotOn();
            RenderWorld(dt, intro ? FightCamera.Shot.Intro : docShot ? FightCamera.Shot.Doctor : FightCamera.Shot.Broadcast, intro ? 1.8f - Sim.phaseTimer : docShot ? DoctorShotTime() : 0);
            hud.UpdateFight(Sim, dt, Sim.config.training, Sim.config.training ? TrainingTextThrottled(dt) : "");
            UpdateCoach(dt); // Build 019
            UpdateCardGirl(dt);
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
            if (Sim.Frozen) return; // in slow motion an impact freeze would look like a stall
            // Build 011: two seconds after the finish the clip is complete; the ring keeps it for SHARE on the results screen (it used to
            // run on under the celebrations and lose the finish six seconds later)
            if (finishAt >= 0 && (ringHead - finishAt + RingTicks) % RingTicks >= KeepAfterFinish) { if (reelPending.Count > 0) CaptureMoments(true); return; }
            for (int i = 0; i < 2; i++) ring[ringHead, i].CopyFrom(Sim.f[i]);
            if (Sim.phase == FightPhase.Over && finishAt < 0) finishAt = ringHead; // (the result already exists from the first score card on)
            var g = Sim.ground;
            ringGround[ringHead] = g?.Copy(); // all of it: the poses also use the timers and the effort (bridges, escapes, the pass)
            ringHead = (ringHead + 1) % RingTicks;
            ringCount = Mathf.Min(ringCount + 1, RingTicks);
            recordTicks++; // Build 014: the highlights' moments are taken from the ring once it holds their last tick
            if (reelPending.Count > 0) CaptureMoments(false);
        }

        /// <param name="pace">How fast the fighters move in this shot: in slow motion their blends and springs slow down with them.</param>
        void RenderWorld(float dt, FightCamera.Shot shot, float shotTime, float pace = 1f)
        {
            if (Sim == null) return;
            AnimatedFighterRig.Replaying = state == AppState.Replay; // Build 016: a knockout's bones from the kept fall
            undrawn = false;
            float alpha = Mathf.Clamp01(acc / FightSim.Dt);
            for (int i = 0; i < 2; i++)
            {
                view[i].CopyFrom(Sim.f[i]);
                view[i].pos = Vector3.Lerp(prev[i].pos, Sim.f[i].pos, alpha);
                view[i].yaw = Mathf.LerpAngle(prev[i].yaw * Mathf.Rad2Deg, Sim.f[i].yaw * Mathf.Rad2Deg, alpha) * Mathf.Deg2Rad;
                Clocks(view[i], prev[i], Sim.f[i], alpha);
            }
            if (state == AppState.Walkout) { ApplyWalkers(); ApplyFaceOff(); }
            RenderFighters(Sim.ground, dt * pace);
            UpdateFence(dt * pace); // Build 017: the fence gives where a body meets it
            if (shot == FightCamera.Shot.Doctor) AimDoctorShot(); // Build 014
            if (shot == FightCamera.Shot.Verdict) AimVerdictShot();
            if (shot == FightCamera.Shot.Finish && Sim.result != null && Sim.result.winner >= 0) fcam.winnerGoes = Sim.StepsTo(Sim.result.winner);
            fcam.finishWinner = Sim.result != null ? Sim.result.winner : -1;
            if (shot == FightCamera.Shot.Menu) fcam.stageArea = hud.MenuStageArea(cam.aspect);
            fcam.CagePinned = FightSim.Pinned(Sim.clinch) || Sim.ground != null && Sim.ground.position == GroundPosition.WallWalk; // Build 017
            fcam.Update(view[0], view[1], Sim.ground, dt, shot, shotTime);
            if (fcam.JustCut) look.CameraCut();
            UpdateOfficials(dt * pace, shot); // Build 014: the referee and the doctor, now that the camera is where it is
            arena.UpdateFenceFade(cam.transform.position, (view[0].pos + view[1].pos) * .5f);
            // Build 010: a player who is rocked sees it (a human in the red corner, in a fight that is on)
            look.FinalRound(state == AppState.Fight && !Sim.config.training && Sim.config.rounds > 1 && Sim.round == Sim.config.rounds && Sim.phase != FightPhase.Over); // Build 019
            look.Rocked(brainA == null && state == AppState.Fight && Sim.phase == FightPhase.Fighting && Sim.f[0].Alive ? Mathf.InverseLerp(55f, 100f, Sim.f[0].daze) : 0f);
            UpdateDanger(dt); // Build 019: the heartbeat when close to being finished
            look.Update(dt, fcam.Focus, shot != FightCamera.Shot.Broadcast, shot == FightCamera.Shot.Finish ? 5.6f : 2.8f); // two people to keep sharp in a finish
            if (shot == FightCamera.Shot.Finish) WinnersLight(shotTime);
            UpdateSweat();
        }

        /// <summary>Both fighters, the one who strikes last: the fist or the leg has to meet the other body where it is now, not where it was a frame ago.</summary>
        void RenderFighters(GroundState g, float dt)
        {
            int last = AnimatedFighterRig.IsStandingStrike(view[0]) && !AnimatedFighterRig.IsStandingStrike(view[1]) ? 0 : 1;
            views[1 - last].Render(view[1 - last], view[last], g, dt);
            views[last].Render(view[last], view[1 - last], g, dt);
            TapSlaps();
            Footfalls(); // Build 019
        }

        readonly int[] stepsHeard = new int[2];
        /// <summary>Build 019: each foot the footwork sets down is heard, soft, on the canvas (a step, not a stamp).</summary>
        void Footfalls()
        {
            for (int i = 0; i < 2; i++)
            {
                var rig = views[i]?.rig;
                int n = rig != null ? rig.StepsTaken : 0;
                if (n > stepsHeard[i] && n - stepsHeard[i] < 3 && sfx != null) sfx.Step(FightAudio.Pan(cam, view[i].pos));
                stepsHeard[i] = n;
            }
        }

        readonly int[] slapsHeard = new int[2];
        /// <summary>Build 008: a hand that taps out slaps three times, and each slap is heard (live and in the replay).</summary>
        void TapSlaps()
        {
            for (int i = 0; i < 2; i++)
            {
                var s = view[i];
                int n = s.mode == FighterMode.Submission && !s.HoldAttacker ? FighterPoser.Taps(s.holdTap) : 0;
                if (n > slapsHeard[i] && sfx != null) sfx.Tap(FightAudio.Pan(cam, s.pos));
                slapsHeard[i] = n;
            }
        }

        /// <summary>The follow spot comes up on the winner while the other one goes down: from high up, a little to the left of the lens.</summary>
        void WinnersLight(float t)
        {
            var spot = arena?.followSpot; int w = Sim.result != null ? Sim.result.winner : -1;
            if (spot == null || w < 0) return;
            var chest = views[w]?.Bone(HumanBodyBones.Chest) ?? views[w]?.Bone(HumanBodyBones.Hips);
            Vector3 on = chest != null ? chest.position : view[w].pos + Vector3.up * 1.2f, lens = CombatGeometry.Flat(cam.transform.position - on).normalized;
            spot.enabled = true; spot.intensity = Arena.FollowSpotPower * CombatGeometry.Smooth((t - .5f) / .9f);
            spot.transform.position = on + Quaternion.AngleAxis(28f, Vector3.up) * lens * 3.3f + Vector3.up * 3.4f;
            spot.transform.LookAt(on);
        }

        /// <summary>Sweat builds with fight time and spent stamina (owner models only).</summary>
        void UpdateSweat()
        {
            if (Sim == null) return;
            float rounds = Mathf.Max(0, Sim.round - 1) + (Sim.config.training ? 0 : 1f - Mathf.Clamp01(Sim.clock / Mathf.Max(1f, Sim.config.roundSeconds)));
            for (int i = 0; i < 2; i++)
            {
                var s = Sim.f[i];
                // Build 009: they come out warmed up, already with a sheen (the owner's reference picture); it was nearly dry at the first bell
                float wet = .32f + rounds * .24f + (1f - s.stamina / Mathf.Max(1f, s.maxStamina)) * .4f;
                views[i]?.SetSweat(wet);
            }
        }

        /// <summary>The finish, twice, like a broadcast: from mat level at the side, then from behind the winner as the other one goes
        /// down. The clip runs from just before the blow until the loser is down and slows right down for the blow. (Until Build 007
        /// the one pass changed cameras on the very blow, and its second camera stood so close behind fighter A that a
        /// celebrating winner filled the screen.)</summary>
        void StartReplay()
        {
            state = AppState.Replay;
            HideOfficials(); // Build 014: the replay is the fighters alone
            int since = finishAt >= 0 ? (ringHead - finishAt + RingTicks) % RingTicks : 100; // ticks since the finish
            bool tapped = Sim.result != null && Sim.result.method == FightMethod.Submission; // Build 008: the end of the grip battle, the tap, the slaps and the release
            int from = Mathf.Min(ringCount, since + (tapped ? 110 : 48)), to = Mathf.Clamp(since - (tapped ? 70 : 84), 1, from - 2);
            replayLength = from - to;
            replayStart = (ringHead - from + RingTicks) % RingTicks;
            replayHit = Mathf.Clamp(from - since, 0, replayLength - 1);
            replayCursor = replayClock = 0; replayPass = -1;
            replayWinner = Sim.result != null && Sim.result.winner >= 0 ? Sim.result.winner : 0;
            scout.Clear();
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            if (belt != null) belt.SetActive(false); // the winner wasn't wearing it yet
            fightFx.CutShow();
            hud.ShowScreen("replay"); hud.ClearCallouts();
            hud.SetReplayTag("REPLAY", "");
        }

        // ------------------------------------------------------------ SHARE: OctagonFightDirector.Share.cs (Build 014: the clip and the poster)
        /// <summary>CI: one tick of the fight with these commands, recorded for the replay, its events played.</summary>
        public void DebugTickRecord(FighterCommand a, FighterCommand b) { Sim.Tick(a, b); Record(); ProcessEvents(false); Sim.events.Clear(); }
        public string DebugStateName => state.ToString();
        readonly ReplayScout scout = new ReplayScout();
        bool secondCamera;
        int replayWinner;

        /// <summary>A moment between two recorded ticks: at a quarter of the speed single ticks would show as steps.</summary>
        static void Between(FighterState to, FighterState a, FighterState b, float t)
        {
            to.CopyFrom(a);
            to.pos = Vector3.Lerp(a.pos, b.pos, t);
            to.yaw = Mathf.LerpAngle(a.yaw * Mathf.Rad2Deg, b.yaw * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
            Clocks(to, a, b, t);
        }

        /// <summary>The animation clocks between two ticks. Without it the poses moved in steps: 21 a second in the slow motion of a finish, and
        /// now and then a doubled or a skipped one at full speed.</summary>
        static void Clocks(FighterState to, FighterState a, FighterState b, float t)
        {
            if (a.mode == b.mode && b.modeTime >= a.modeTime) to.modeTime = Mathf.Lerp(a.modeTime, b.modeTime, t);
            if (a.move != null && a.move == b.move && a.moveInstance == b.moveInstance) to.moveTime = Mathf.Lerp(a.moveTime, b.moveTime, t);
        }

        void UpdateReplay(float dt)
        {
            if (reelOn) { UpdateReel(dt); return; } // Build 014: the highlights
            if (clipOn) dt = 1f / KoClip.Fps; // Build 014: SHARE makes the clip one of its frames a frame, whatever the screen's own rate
            // Build 010: a knockout is seen three times: low, over the winner's shoulder, and from up high
            int passes = Sim.result != null && Sim.result.method != FightMethod.Submission ? 3 : 2;
            float at = replayCursor % Mathf.Max(1, replayLength);
            replaySpeed = ReplaySpeedAt(at);
            replayCursor += dt * replaySpeed / FightSim.Dt;
            replayClock += dt;
            // any button or a tap; not in the first moment, when the player may still be punching
            bool skip = !clipOn && replayClock > .6f && (input.ConfirmPressed || input.PausePressed || input.Any || hud.Touch.tap);
            if (clipOn && (input.PausePressed || replayClock > .6f && hud.Touch.tap)) { StopClip("SHARING STOPPED"); return; } // a tap stops the clip
            if (replayCursor >= replayLength * passes || skip)
            {
                if (clipOn) FinishClip(); // the clip ends with the replay: the share sheet comes up over the results
                else ShowResults();
                return;
            }
            int pass = Mathf.Min(passes - 1, (int)(replayCursor / Mathf.Max(1, replayLength)));
            float tick = Mathf.Min(replayCursor - pass * replayLength, replayLength - 1.001f);
            int idx = Mathf.FloorToInt(tick);
            int a = (replayStart + idx) % RingTicks, b = (a + 1) % RingTicks;
            var g = ringGround[a];
            for (int i = 0; i < 2; i++) Between(view[i], ring[a, i], ring[b, i], tick - idx);
            if (pass != replayPass)
            {
                replayPass = pass; replayStruck = false;
                for (int i = 0; i < 2; i++) { views[i].Settle(view[i], view[1 - i], g); fallen[i] = 0; } // back at the start of the clip
            }
            RenderFighters(g, dt * replaySpeed);
            Landings(view[0], view[1], true);
            int up = replayWinner, down = 1 - up;
            if (pass == 0) { scout.Note(views[down], views[up], view[down], view[up], tick, replayHit, cam.transform.position); secondCamera = false; }
            else
            {
                if (!secondCamera) { secondCamera = true; fcam.replayDir = scout.Find(view[down], view[up], cam.aspect); }
                fcam.replayFocus = ReplayScout.Focus(views[down], views[up], view[down], view[up]);
                var crown = views[up].Bone(HumanBodyBones.Head);
                fcam.replayCrown = crown != null ? crown.position + Vector3.up * (.17f * view[up].Scale) : Vector3.zero;
            }
            fcam.Update(view[0], view[1], g, dt, pass == 0 ? FightCamera.Shot.ReplayLow : pass == 1 ? FightCamera.Shot.ReplayShoulder : FightCamera.Shot.ReplayHigh, tick * FightSim.Dt);
            replayCut = fcam.JustCut;
            if (fcam.JustCut) look.CameraCut();
            if (!replayStruck && tick >= replayHit)
            {
                // the blow lands again: its own sound, flash and sweat
                replayStruck = true;
                if (haveBlow && (Sim.result == null || Sim.result.method != FightMethod.Submission)) // a tap-out has no blow: its slaps are heard from the hand
                {
                    float strength = Mathf.Clamp01(lastBlow.damage / 12f);
                    var blow = lastBlow; blow.point = ContactPoint(blow);
                    sfx.OnEvent(blow, FightAudio.Pan(cam, blow.point));
                    fx.Spawn(blow.point, strength, new Color(1f, .95f, .85f));
                    React(blow, false);
                    Splash(blow, strength);
                    fcam.Shake(.02f + strength * .05f);
                }
            }
            arena.UpdateFenceFade(cam.transform.position, (view[0].pos + view[1].pos) * .5f);
            look.SetFinish(.45f);
            look.Update(dt, fcam.Focus, true);
            hud.UpdateFight(Sim, dt, false, "");
            if (clipOn) ClipFrame(pass, tick); // Build 014: this moment, filmed upright for the clip
        }

        /// <summary>Build 008: the crowd under the walkout and the fight (not the menus), chanting while a hold is on.</summary>
        void UpdateCrowd(float dt)
        {
            // Build 009: the house lights go down for a walkout, with half the house on its feet, and a little for the finish
            arena.crowd.House = state == AppState.Walkout ? .5f : state == AppState.PostFight || state == AppState.Replay ? .75f : 1f;
            arena.crowd.Keen = state == AppState.Walkout ? 1f : 0f;
            if (crowd == null) return;
            bool live = Sim != null && state != AppState.Menu;
            crowd.Calm = Sim != null && Sim.config.training;
            crowd.Update(dt, live, live && Sim.hold != null && (state == AppState.Fight || state == AppState.PostFight), state == AppState.Walkout, state == AppState.Paused);
        }
        public CrowdAudio DebugCrowd => crowd;

        void ProcessEvents(bool attract)
        {
            bool feel = !attract && brainA == null && state != AppState.Replay;
            VoiceTick(attract); // Build 014: ten seconds left, a fighter badly hurt
            foreach (var e in Sim.events)
            {
                if (!attract) { sfx.OnEvent(e, FightAudio.Pan(cam, e.point)); crowd.OnEvent(e); NoteMoment(e); VoiceEvent(e); } // Build 014: the announcer
                if (feel) Haptics.Play(Haptics.ForEvent(e.type, e.attacker, e.defender, e.damage, e.counter, 0, e.move));
                if (!attract) { FirstNightEvent(e); CountChaseEvent(e); FenceEvent(e); if (CoachOn) coach.OnEvent(e); } // Build 016: the tutorial ticks its steps off; calf kicks for a trophy; Build 017: the fence
                bool player = e.attacker == 0;
                switch (e.type)
                {
                    case FightEventType.Hit:
                    case FightEventType.Counter:
                    {
                        float strength = Mathf.Clamp01(e.damage / 12f);
                        var blow = e; blow.point = ContactPoint(e);
                        lastBlow = e; haveBlow = true;
                        fx.Spawn(blow.point, strength, e.counter ? new Color(1f, .8f, .3f) : new Color(1f, .95f, .85f));
                        if (!attract) fcam.Shake(.02f + strength * .05f);
                        React(e, false);
                        Splash(blow, strength);
                        arena.crowd.Excite(strength * .3f);
                        fightFx.Excite(strength * .25f);
                        if (!attract)
                        {
                            if (e.damage >= 9 || e.counter) look.Hit(strength);
                            hud.Combo(e.attacker, Sim.f[e.attacker].stats.combo);
                        }
                        if (!attract && e.counter) hud.Callout(e.text ?? "COUNTER!", new Color(1f, .82f, .25f));
                        else if (!attract && e.text != null) { hud.Callout(e.text, new Color(1f, .58f, .2f)); fcam.Punch(2.5f); } // POWER shot
                        else if (!attract && e.damage >= 12) hud.Callout(e.move != null ? e.move.name + "!" : "BIG SHOT!", Color.white);
                        break;
                    }
                    case FightEventType.Parry:
                        fx.Spawn(ContactPoint(e), .32f, new Color(.55f, .9f, 1f));
                        if (e.attacker >= 0 && e.defender >= 0) views[e.attacker]?.rig?.Parried(e.move, Sim.f[e.defender]); // Build 010: the open hand
                        if (e.defender >= 0) React(e, true);
                        if (!attract) { fcam.Shake(.025f); if (e.attacker == 0 || e.defender == 0) hud.Callout("PARRY!", new Color(.5f, .9f, 1f)); }
                        arena.crowd.Excite(.25f);
                        break;
                    case FightEventType.PowerShot:
                        if (!attract && player) fcam.Punch(1.2f);
                        break;
                    case FightEventType.Blocked:
                        fx.Spawn(e.move != null && e.move.Context == MoveContext.Stand ? ContactPoint(e) : e.point, .15f, new Color(.6f, .8f, 1f));
                        React(e, true);
                        break;
                    case FightEventType.Checked:
                        fx.Spawn(ContactPoint(e), .4f, new Color(.6f, 1f, .7f));
                        if (e.defender >= 0 && e.attacker >= 0) // shin on shin: the one who kicked folds over it
                            views[e.defender]?.React(CombatGeometry.Flat(Sim.f[e.defender].pos - Sim.f[e.attacker].pos), .05f, 0f, .22f, 0f);
                        if (!attract) hud.Callout("CHECKED!", new Color(.5f, 1f, .6f));
                        break;
                    case FightEventType.Evaded:
                        if (!attract && e.defender == 0) hud.Callout(e.text, new Color(.6f, .85f, 1f));
                        break;
                    case FightEventType.Knockdown:
                        if (!attract) { hud.Callout(e.text, new Color(1f, .3f, .25f)); hud.Announce(KnockdownCall(Sim.f[e.defender].def.name, Sim.f[e.defender].knockdownsTotal)); fcam.Punch(6); hud.Flash(.6f); look.Flash(.5f); }
                        arena.crowd.Excite(1f);
                        fightFx.Excite(1f);
                        break;
                    case FightEventType.KO:
                    case FightEventType.TKO:
                        if (!attract)
                        {
                            // Build 010: the finish named on the screen (FLYING KNEE KO)
                            string fin = Sim.result != null && !string.IsNullOrEmpty(Sim.result.finish) ? Sim.result.finish : null;
                            hud.Callout(e.text, new Color(1f, .25f, .2f)); hud.Announce(fin != null ? fin + "!" : "It's all over!");
                            fcam.Punch(9); fcam.Shake(.12f); hud.Flash(.9f); look.Flash(1f);
                        }
                        arena.crowd.Excite(1.5f);
                        fightFx.Excite(1.6f);
                        break;
                    case FightEventType.TakedownLanded:
                    case FightEventType.Sweep:
                        if (!attract) { hud.Callout(e.text, new Color(.95f, .7f, .3f)); hud.Announce(Sim.f[e.attacker].def.name + (e.type == FightEventType.Sweep ? " reverses position!" : " takes it to the mat!")); fcam.Shake(.06f); }
                        arena.crowd.Excite(.6f);
                        fightFx.Excite(.5f);
                        break;
                    case FightEventType.Sprawled:
                    case FightEventType.GroundPass:
                    case FightEventType.Recover: // Build 012: a step back toward the guard, up the fence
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
                    case FightEventType.Cut: // Build 011: a cut opens, a spray of blood off the face
                        if (!attract && e.text != null) hud.Callout(e.text, new Color(1f, .32f, .26f));
                        if (e.defender >= 0 && e.attacker >= 0)
                            fightFx.BloodBurst(e.point, CombatGeometry.Flat(Sim.f[e.defender].pos - Sim.f[e.attacker].pos).normalized, .55f);
                        break;
                    case FightEventType.StanceSwitch:
                        if (!attract && player) hud.Callout(e.text, new Color(.8f, .85f, .95f));
                        break;
                    // Build 008 holds
                    case FightEventType.SubAttempt:
                        if (!attract) { hud.Callout(e.text, new Color(1f, .78f, .3f)); hud.Announce(Sim.f[e.attacker].def.name + " goes for " + HoldLine(Sim.hold) + "!"); fcam.Shake(.035f); }
                        arena.crowd.Excite(.7f);
                        fightFx.Excite(.35f);
                        break;
                    case FightEventType.SubCrank:
                        arena.crowd.Excite(.1f + e.damage * .25f); // e.damage: how deep the hold is (0..1)
                        if (!attract && e.defender == 0) fcam.Shake(.012f);
                        break;
                    case FightEventType.SubDefend:
                        arena.crowd.Excite(.08f);
                        break;
                    case FightEventType.SubEscape:
                        if (!attract) { hud.Callout(e.text, new Color(.6f, .88f, 1f)); hud.Announce(Sim.f[e.attacker].def.name + " is out of it!"); }
                        arena.crowd.Excite(.8f);
                        break;
                    case FightEventType.SubTap:
                        if (!attract)
                        {
                            hud.Callout(e.text, new Color(1f, .3f, .22f));
                            hud.Announce(Sim.config.training ? Sim.f[e.defender].def.name + " taps. Let him up." : Sim.f[e.defender].def.name + " taps! It's all over!");
                            if (!Sim.config.training) { fcam.Punch(4); hud.Flash(.6f); look.Flash(.7f); }
                        }
                        arena.crowd.Excite(Sim.config.training ? .5f : 1.5f);
                        if (!Sim.config.training) fightFx.Excite(1.6f);
                        break;
                    case FightEventType.TurnAway:
                        if (!attract && e.text != null) hud.Callout(e.text, new Color(.9f, .9f, .95f));
                        break;
                    case FightEventType.BackTake:
                        if (!attract) { hud.Callout(e.text, new Color(.95f, .7f, .3f)); hud.Announce(Sim.f[e.attacker].def.name + " takes the back!"); }
                        arena.crowd.Excite(.6f);
                        fightFx.Excite(.35f);
                        break;
                    case FightEventType.RoundStart:
                        if (!attract)
                        {
                            announceCache = e.text;
                            if (Sim.config.training) hud.Callout(e.text, Color.white);
                            else
                            {
                                int rounds = Sim.config.rounds; bool first = Sim.round == 1;
                                hud.RoundBanner(e.text, (titleFight ? "TITLE FIGHT  ·  " : "") + Sim.f[0].def.name + "  vs  " + Sim.f[1].def.name + "  ·  " + (first ? rounds + (rounds > 1 ? " ROUNDS" : " ROUND") : "ROUND " + Sim.round + " OF " + rounds));
                                if (first && !careerFight) hud.EndAnnounce(); // it says the same names
                            }
                        }
                        break;
                    case FightEventType.RoundEnd:
                        if (!attract) hud.Callout(e.text, new Color(.95f, .7f, .3f));
                        break;
                    case FightEventType.FightEnd:
                        if (!attract) hud.Announce(e.attacker >= 0 ? Sim.f[e.attacker].def.name + " wins · " + e.text : e.text);
                        break;
                    case FightEventType.DoctorCheck: // Build 014: time out for the ringside doctor
                        if (!attract && e.defender >= 0)
                        {
                            hud.Callout(Sim.doctorBetween ? "DOCTOR CHECK" : "TIME!", new Color(1f, .82f, .3f));
                            hud.Announce("DOCTOR CHECK  ·  " + Sim.f[e.defender].def.name.ToUpperInvariant() + "  ·  " + Sim.DoctorWhat);
                            voice?.Say(Sim.doctorBetween ? Announcer.DoctorCheck : Announcer.RefTime);
                        }
                        arena.crowd.Excite(.5f);
                        break;
                    case FightEventType.DoctorVerdict:
                    {
                        bool stops = Sim.result != null && Sim.result.doctor;
                        if (!attract && e.defender >= 0)
                        {
                            hud.Callout(e.text, stops ? new Color(1f, .3f, .22f) : new Color(.55f, 1f, .62f));
                            if (stops) { fcam.Shake(.04f); hud.Flash(.35f); look.Flash(.4f); }
                            voice?.Say(stops ? Announcer.DoctorStoppage : Announcer.FightOn);
                        }
                        arena.crowd.Excite(stops ? 1.3f : .8f);
                        if (stops) fightFx.Excite(1f);
                        break;
                    }
                }
            }
            Sim.events.Clear();
            if (state != AppState.Replay) Landings(Sim.f[0], Sim.f[1], !attract);
        }

        readonly float[] fallen = new float[2];
        readonly bool[] dollLanded = new bool[2];
        /// <summary>CI: how many bodies have landed on the mat.</summary>
        public int DebugLandings { get; private set; }

        /// <summary>Build 007: the thud, the dust and the shake come when a body reaches the mat. They came with the blow that sent it down, up to
        /// a second early, and in the slow motion of a finish much earlier still.</summary>
        void Landings(FighterState a, FighterState b, bool sound)
        {
            for (int i = 0; i < 2; i++)
            {
                var s = i == 0 ? a : b;
                // Build 016: a knocked-out body falls as a ragdoll, and lands when it gets there
                var doll = s.mode == FighterMode.KO ? views[i]?.rig?.Doll : null;
                if (doll != null)
                {
                    fallen[i] = 0;
                    if (!doll.Landed || dollLanded[i]) continue;
                    dollLanded[i] = true;
                }
                else
                {
                    if (s.mode != FighterMode.KO) dollLanded[i] = false;
                    if (dollLanded[i]) continue; // the ragdoll's landing was the one
                    float at = LandsAfter(s), was = fallen[i];
                    fallen[i] = at > 0 ? s.modeTime : 0;
                    if (at <= 0 || was >= at || s.modeTime < at || s.modeTime > at + .2f) continue;
                }
                DebugLandings++;
                bool ko = s.mode == FighterMode.KO, taken = s.mode == FighterMode.Takedown;
                var hips = views[i]?.Bone(HumanBodyBones.Hips);
                Vector3 spot = hips != null ? hips.position : s.pos;
                fightFx.CanvasPuff(spot, ko ? 1.3f : taken ? .85f : 1f);
                if (!sound) continue;
                sfx.Mat(ko ? .85f : .75f, FightAudio.Pan(cam, spot));
                fcam.Shake(ko ? .07f : .05f);
            }
        }

        /// <summary>When the body of a falling fighter reaches the mat, in seconds of the fall (below 0: nobody falls).</summary>
        static float LandsAfter(FighterState s)
        {
            if (s.mode == FighterMode.Knockdown) return s.lastHitLevel == StrikeLevel.Body ? .45f : .71f;
            if (s.mode == FighterMode.KO) return s.offMat == GrappleRole.None ? .94f : -1f;
            if (s.mode == FighterMode.Takedown && s.role == GrappleRole.Bottom && !s.downed) return s.modeDuration * (s.rolling ? .62f : .73f);
            return -1f;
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
            Vector3 push = dir, bend = Vector3.zero, buckle = Vector3.zero;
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
                if (m.IsKick && m.Context == MoveContext.Stand && m.Level != StrikeLevel.Head)
                {
                    // Build 007: a body kick folds them sideways over the shin, a low kick takes the lead leg from under them
                    Vector3 swing = CombatGeometry.RightOf(dir) * -CombatGeometry.LimbSide(Sim.f[e.attacker], m.Limb);
                    float hard = (.30f + dmg * .45f) * (blocked ? .3f : 1f);
                    if (m.Level == StrikeLevel.Body) bend = swing * -hard; else buckle = swing * (hard * 1.5f);
                }
                if (m.Level == StrikeLevel.Body) { fold = strength * (m.Path == StrikePath.Knee ? .3f : 1.2f); strength *= .35f; twist *= .4f; } // (the clinch pose folds over the knee by itself)
                else if (m.Level == StrikeLevel.Leg) { strength *= .3f; twist = 0; chin = 0; }
            }
            if (blocked) { twist *= .3f; fold *= .3f; chin *= .3f; }
            views[e.defender].React(push, strength, twist, fold, chin, bend, buckle);
            LastReaction = strength + Mathf.Abs(twist) + fold + chin + bend.magnitude + buckle.magnitude;
        }

        /// <summary>Where a blow to the head meets the fighter as drawn. The sim keeps heads at standing height on a capsule, so its own
        /// point hung beside a head that was slipping, bent or snapped back.</summary>
        Vector3 ContactPoint(FightEvent e)
        {
            if (e.defender < 0 || e.attacker < 0 || e.move == null) return e.point;
            if (e.move.IsKick && e.move.Context == MoveContext.Stand && e.move.Path != StrikePath.Knee)
            {
                int kicker = e.type == FightEventType.Checked ? e.defender : e.attacker; // a check is the event of the one who lifts the leg
                return views[kicker]?.rig != null ? InSight(views[kicker].rig.KickSpot(e.type == FightEventType.Blocked, e.point), 1 - kicker) : e.point;
            }
            if (e.move.Path == StrikePath.Knee)
            {
                // under the ribs of a fighter who is folded over the knee, a little towards the camera: between the two bodies nobody saw it
                var hips = views[e.defender]?.Bone(HumanBodyBones.Hips); var neck = views[e.defender]?.Bone(HumanBodyBones.Neck);
                if (hips == null || neck == null) return e.point;
                Vector3 belly = (hips.position + neck.position) * .5f;
                belly += CombatGeometry.Flat(views[e.attacker].root.position - belly).normalized * .10f - Vector3.up * .12f;
                return belly + (cam.transform.position - belly).normalized * .2f;
            }
            bool parried = e.type == FightEventType.Parry;
            if (e.move.Context == MoveContext.Stand && (e.move.Level != StrikeLevel.Head || parried || e.type == FightEventType.Blocked))
            {
                // a body shot, a block or a parry: in front of the glove, a little towards the camera (the simulation's own point is inside the body)
                var puncher = views[parried ? e.defender : e.attacker]; // a parry is the event of the one who parries
                if (puncher?.rig == null || puncher.rig.StrikeStyleName == null) return e.point;
                return InSight(puncher.rig.StrikeTarget, parried ? e.attacker : e.defender);
            }
            if (e.move.Level != StrikeLevel.Head) return e.point;
            var head = views[e.defender]?.Bone(HumanBodyBones.Head);
            if (head == null) return e.point;
            if (head.position.y < .65f) return head.position + Vector3.up * .13f; // on the mat the blow comes from above
            Vector3 from = CombatGeometry.Flat(views[e.attacker].root.position - head.position);
            var mine = views[e.attacker].Bone(HumanBodyBones.Head);
            if (mine != null && mine.position.y < head.position.y - .3f)
            {
                Vector3 fist = NearestFist(views[e.attacker], head.position), to = head.position + Vector3.up * .05f - fist; // thrown off the back: in front of the fist
                return fist + to.normalized * Mathf.Min(.15f, to.magnitude);
            }
            return head.position + Vector3.up * .05f + (from.sqrMagnitude > 1e-4f ? from.normalized * .12f : Vector3.zero);
        }

        /// <summary>A spot on a fighter's skin moved towards the camera, past their own body if it is on the far side.</summary>
        Vector3 InSight(Vector3 spot, int on)
        {
            Vector3 to = (cam.transform.position - spot).normalized;
            return views[on]?.rig != null ? views[on].rig.InSight(spot, to) : spot + to * .10f;
        }

        /// <summary>The fist or elbow of a fighter that is closest to a point.</summary>
        static Vector3 NearestFist(FighterView v, Vector3 to)
        {
            Vector3 best = v.root.position; float near = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                var b = v.Bone(i == 0 ? HumanBodyBones.LeftHand : i == 1 ? HumanBodyBones.RightHand : i == 2 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                if (b == null || (b.position - to).sqrMagnitude >= near) continue;
                near = (b.position - to).sqrMagnitude; best = b.position;
            }
            return best;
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
            // Build 011: when the cutman had work to do, what he did takes the accuracy's row
            string cutA = a.face != null ? a.face.cutmanShort : "", cutB = b.face != null ? b.face.cutmanShort : "";
            bool cutman = cutA.Length > 0 || cutB.Length > 0;
            hud.SetBreakStats("END OF ROUND " + Sim.round, a.def.name, b.def.name, new[]
            {
                new OctagonHud.Stat("STRIKES LANDED", a.stats.landed.ToString(), b.stats.landed.ToString(), a.stats.landed, b.stats.landed),
                cutman
                    ? new OctagonHud.Stat("CUTMAN", cutA.Length > 0 ? cutA : "—", cutB.Length > 0 ? cutB : "—", a.face.Total, b.face.Total)
                    : new OctagonHud.Stat("ACCURACY", $"{a.stats.Accuracy * 100f:0}%", $"{b.stats.Accuracy * 100f:0}%", a.stats.Accuracy, b.stats.Accuracy),
                new OctagonHud.Stat("HEAD · BODY · LEG", $"{a.stats.headLanded}·{a.stats.bodyLanded}·{a.stats.legLanded}", $"{b.stats.headLanded}·{b.stats.bodyLanded}·{b.stats.legLanded}", a.stats.headLanded + a.stats.bodyLanded + a.stats.legLanded, b.stats.headLanded + b.stats.bodyLanded + b.stats.legLanded),
                new OctagonHud.Stat("TAKEDOWNS", $"{a.stats.takedowns}/{a.stats.takedownAttempts}", $"{b.stats.takedowns}/{b.stats.takedownAttempts}", a.stats.takedowns, b.stats.takedowns),
                new OctagonHud.Stat("HEALTH", $"{a.hp:0}", $"{b.hp:0}", a.hp, b.hp),
                new OctagonHud.Stat("STAMINA", $"{a.stamina:0}", $"{b.stamina:0}", a.stamina, b.stamina),
            }, card, $"CORNER: {BreakTip(a, b)}   ·   ROUND {Sim.round + 1} IN {Mathf.CeilToInt(Sim.phaseTimer)}");
        }

        /// <summary>Build 016: the corner reads the CPU first (the habit it is waiting for, the plan its corner gave it), then the round.</summary>
        string BreakTip(FighterState me, FighterState op)
        {
            string tip = brainA == null && brainB != null ? brainB.CornerTip(me) : null;
            if (tip == null) tip = CornerTip(me, op);
            if (brainA == null && brainB != null && brainB.Plan != CpuBrain.GamePlan.Balanced) tip += "   ·   HIS PLAN: " + CpuBrain.PlanName(brainB.Plan);
            return tip;
        }
        /// <summary>Tests: the CPU's brain (fighter B).</summary>
        public CpuBrain DebugBrainB => brainB;

        /// <summary>Build 010: one word from the corner between rounds, from what the round showed.</summary>
        static string CornerTip(FighterState me, FighterState op)
        {
            if (op.stats.takedowns > 0 && !me.def.trainingPartner) return "He dips before he shoots. Knee him as he comes in, or teep him: stick back + KICK!";
            if (op.stats.specials > 0 && me.stats.teepStops == 0) return "He leaps in. Meet him with the teep: stick back + KICK.";
            if (op.daze > 30f || op.hp < 45f) return "He's hurt! Rush in and finish it: flying knee, superman punch.";
            if (me.stats.thrown > 12 && me.stats.Accuracy < .35f) return "Too many misses. Jab to find the range first.";
            if (op.stats.headLanded > me.stats.headLanded + 6) return "Hands up! Block, then make him pay.";
            if (op.stats.blocked >= 8 && me.stats.feints == 0) return "He's blocking it all. Feint, then KICK: the question mark kick starts low and lands high.";
            if (me.stamina < 40f) return "Breathe. Pick your shots.";
            var sig = FightSim.Signature(me);
            if (sig.name != null && me.stats.signatures == 0) return "Land your combo: " + sig.name + ".";
            return "Finish your combos: the third clean shot rocks him.";
        }

        string trainingCache = "";
        float trainingAge = 9f;
        /// <summary>The training panel text is rebuilt five times a second, not every frame (less garbage on phones).</summary>
        string TrainingTextThrottled(float dt)
        {
            trainingAge += dt;
            KeepSchool(); // Build 018
            if (trainingAge >= .2f) { trainingAge = 0; trainingCache = firstNight && !firstNightFight ? FirstNightText() : careerDrill ? (lessonIdx >= 0 ? LessonTrainingText() : CareerTrainingText()) : TrainingText(); }
            return trainingCache;
        }

        /// <summary>Build 009: the submission class beside the fight: the holds (seven since Build 012), the learned ones in green, the one in hand in gold.</summary>
        string LessonText()
        {
            var les = Sim.lesson; var s = Sim.f[0].stats; var sb = new StringBuilder();
            int all = SubLesson.Order.Length;
            sb.Append("<b>SUBMISSION CLASS</b>   ").Append(Mathf.Min(les.at + 1, all)).Append(" / ").Append(all).Append('\n');
            for (int k = 0; k < all; k++)
                sb.Append(k < les.at ? "<color=#7fe0a0>" : k == les.at ? "<color=#ffd27a><b>» " : "<color=#8d99ab>").Append(FightSim.HoldName(SubLesson.Order[k])).Append(k == les.at ? "</b></color>\n" : "</color>\n");
            if (!les.Done) sb.Length--;
            else sb.Append("\nAll five. Now he rolls for real:\nfive seconds, and he fights every hold.\n\nTaps ").Append(s.subs - les.taps).Append(" · tapped ").Append(Sim.f[1].stats.subs);
            if (hud.Device == PromptDevice.Keyboard) sb.Append("\n\nR = start again · P = pause");
            return sb.ToString();
        }

        // ---- Build 018: Ground School. How far the player got is kept (the next visit starts at the first lesson not yet passed).
        const string SchoolKey = "octagon.school";
        public static int SchoolReached { get => Mathf.Clamp(PlayerPrefs.GetInt(SchoolKey, 0), 0, GroundSchool.Count); set { PlayerPrefs.SetInt(SchoolKey, value); PlayerPrefs.Save(); } }
        public static bool SchoolDone => SchoolReached >= GroundSchool.Count;
        int schoolSaved = -1;

        /// <summary>Once a frame in Ground School: a lesson passed is kept.</summary>
        void KeepSchool()
        {
            var sc = Sim?.school;
            if (sc == null || sc.at == schoolSaved) return;
            schoolSaved = sc.at;
            if (sc.at > SchoolReached) SchoolReached = sc.at;
        }

        /// <summary>The lessons beside the fight: the passed ones in green, the one in hand in gold with what to do and how far it has come.</summary>
        string SchoolText()
        {
            var sc = Sim.school; var sb = new StringBuilder();
            // short (the LEVEL button of the Strike Wheel stands below it): the lessons as a row of numbers, the one in hand by name with its goal
            sb.Append("<b>GROUND SCHOOL</b>   ");
            for (int k = 0; k < GroundSchool.Count; k++)
                sb.Append(k < sc.at ? "<color=#7fe0a0>" : k == sc.at ? "<color=#ffd27a><b>" : "<color=#8d99ab>").Append(k + 1).Append(k == sc.at ? "</b></color> " : "</color> ");
            sb.Length--; sb.Append('\n');
            if (!sc.Done)
            {
                sb.Append("<color=#ffd27a><b>» ").Append(GroundSchool.Titles[sc.at]).Append("</b></color>\n").Append(GroundSchool.Goals[sc.at]);
                if (sc.Needed > 1) sb.Append("\n<color=#ffd27a>").Append(Mathf.Min(sc.count, sc.Needed)).Append(" of ").Append(sc.Needed).Append("</color>");
                if (sc.at == 3) sb.Append("   ").Append(Mathf.Min(10, (int)sc.timer)).Append(" s · ").Append(sc.strikes).Append(" shots");
            }
            else sb.Append("\nAll eight lessons. You can take a man down, pass, hold him there and make him tap.");
            if (hud.Device == PromptDevice.Keyboard) sb.Append("\n\nR = start again · P = pause");
            return sb.ToString();
        }

        string TrainingText()
        {
            if (!Sim.config.training) return "";
            if (Sim.school != null) return SchoolText(); // Build 018
            if (Sim.lesson != null) return LessonText();
            var s = Sim.f[0].stats;
            var sb = new StringBuilder();
            sb.Append("<b>").Append(ModeNames[modeIdx].Replace("MODE: ", "")).Append("</b>\n");
            if (Sim.config.drill == TrainingDrill.Defense) { if (!string.IsNullOrEmpty(brainB.LastIntent)) sb.Append("Incoming: ").Append(brainB.LastIntent).Append('\n'); }
            else if (Sim.config.drill == TrainingDrill.Pads)
            {
                // Build 010: the combo drill: the fighter's own combo to land clean, and how often it has
                var sig = FightSim.Signature(Sim.f[0]);
                sb.Append("Partner holds pads. Work combos.\n");
                if (sig.name != null) sb.Append("<color=#ffd27a>YOUR COMBO</color>  ").Append(sig.name).Append("  ·  landed ").Append(s.signatures).Append('\n');
            }
            else if (!string.IsNullOrEmpty(brainB.LastIntent)) sb.Append("CPU: ").Append(brainB.LastIntent).Append('\n');
            sb.Append("<color=#ffd27a>TRY THIS</color>  ").Append(hud.TrainingTip(Time.unscaledTime)).Append('\n');
            sb.Append($"\nThrown {s.thrown} · Landed {s.landed} ({s.Accuracy * 100f:0}%)\n");
            sb.Append($"Head {s.headLanded} · Body {s.bodyLanded} · Legs {s.legLanded}\n");
            sb.Append($"Blocked {s.blocked} · Slipped {s.evaded} · Checks {s.checks}\n");
            sb.Append($"Counters {s.counters} · Feints {s.feints}\n");
            sb.Append($"Takedowns {s.takedowns}/{s.takedownAttempts} · Sprawls {s.sprawls}\n");
            sb.Append($"Best combo {s.bestCombo} · Damage {s.damage:0}");
            if (s.specials > 0) sb.Append($"\nBig shots {s.specialsLanded}/{s.specials}"); // Build 010: flying knees, superman punches, spinning back fists
            if (hud.Device == PromptDevice.Keyboard) sb.Append("\n\nR = reset drill · P = pause");
            return sb.ToString();
        }

        /// <summary>CI: how many times the results have been put up (a career fight counts once, whatever is replayed or shared after).</summary>
        public int DebugResultsShown;

        void ShowResults()
        {
            DebugResultsShown++;
            state = AppState.Results;
            if (arena?.followSpot != null) arena.followSpot.enabled = false;
            if (belt != null) belt.SetActive(true);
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
            if (a.stats.subAttempts + b.stats.subAttempts > 0) st.Append(Row("SUBMISSIONS", $"{a.stats.subs}/{a.stats.subAttempts}", $"{b.stats.subs}/{b.stats.subAttempts}"));
            // Build 011: the cuts each one opened on the other's face
            int cutA = b.face != null ? b.face.cutsOpened : 0, cutB = a.face != null ? a.face.cutsOpened : 0;
            bool cuts = cutA + cutB > 0, control = a.stats.controlTime + b.stats.controlTime >= 5f;
            if (cuts) st.Append(Row("CUTS OPENED", cutA.ToString(), cutB.ToString()));
            var cutRow = new OctagonHud.Stat("CUTS OPENED", cutA.ToString(), cutB.ToString(), cutA, cutB);
            hud.SetResults(title, detail, cards.ToString(), st.ToString());
            var winner = r != null && r.winner >= 0 ? Sim.f[r.winner].def : null;
            verdictChampion = winner != null && winner.champion; // Build 014: before the career moves the belt
            if (careerFight) { ApplyCareerFight(); hud.SetResultButtons("CONTINUE", "career-continue", null, null); }
            else hud.SetResultButtons("REMATCH", "rematch", "FIGHTER SELECT", "select");
            hud.SetResultShare(ShareLabel()); hud.SetResultNote(""); // Build 011
            string chased = FightTrophies(); // Build 016: trophies, the daily challenge, the Grand Prix
            DebugChased = chased;
            if (chased.Length > 0) hud.SetResultNote(chased);
            if (gpNext) { gpNext = false; hud.SetResultButtons("NEXT BOUT", "gp-next", "MAIN MENU", "chase-menu"); }
            CaptureMoments(true); // Build 014: the highlights
            hud.SetResultReel(ReelReady);
            if (careerFight) KeepCareerReel();
            hud.SetResultsRich(winner, titleFight && winner != null && !Sim.config.training ? BeltCall(r.winner) : null, title, detail, a.def.name, b.def.name, new[]
            {
                new OctagonHud.Stat("STRIKES LANDED", $"{a.stats.landed}/{a.stats.thrown}", $"{b.stats.landed}/{b.stats.thrown}", a.stats.landed, b.stats.landed),
                new OctagonHud.Stat("HEAD · BODY · LEG", $"{a.stats.headLanded}·{a.stats.bodyLanded}·{a.stats.legLanded}", $"{b.stats.headLanded}·{b.stats.bodyLanded}·{b.stats.legLanded}", a.stats.headLanded + a.stats.bodyLanded + a.stats.legLanded, b.stats.headLanded + b.stats.bodyLanded + b.stats.legLanded),
                new OctagonHud.Stat("COUNTERS", a.stats.counters.ToString(), b.stats.counters.ToString(), a.stats.counters, b.stats.counters),
                new OctagonHud.Stat("KNOCKDOWNS", a.stats.knockdowns.ToString(), b.stats.knockdowns.ToString(), a.stats.knockdowns, b.stats.knockdowns),
                new OctagonHud.Stat("TAKEDOWNS", $"{a.stats.takedowns}/{a.stats.takedownAttempts}", $"{b.stats.takedowns}/{b.stats.takedownAttempts}", a.stats.takedowns, b.stats.takedowns),
                // Build 011: a standing fight with cuts in it shows them instead of its control time
                !control && cuts ? cutRow : new OctagonHud.Stat("CONTROL TIME", $"{a.stats.controlTime:0}s", $"{b.stats.controlTime:0}s", Mathf.Round(a.stats.controlTime), Mathf.Round(b.stats.controlTime)),
                // Build 008: a fight with holds in it shows them in the last row (Build 011: else its cuts, if the control time kept its row)
                a.stats.subAttempts + b.stats.subAttempts > 0
                    ? new OctagonHud.Stat("SUBMISSIONS", $"{a.stats.subs}/{a.stats.subAttempts}", $"{b.stats.subs}/{b.stats.subAttempts}", a.stats.subs * 10 + a.stats.subAttempts, b.stats.subs * 10 + b.stats.subAttempts)
                    : cuts && control ? cutRow
                    : new OctagonHud.Stat("BEST COMBO", a.stats.bestCombo.ToString(), b.stats.bestCombo.ToString(), a.stats.bestCombo, b.stats.bestCombo),
            }, cards.ToString().TrimEnd());
            BeginVerdict(); // Build 014: the hand raised before the panel
        }

        // ------------------------------------------------------------ capture / CI hooks (editor batch mode)
        public void DebugRender(float dt, bool menuShot = false)
        {
            hud.UpdateSafeArea(); // like Update: the tests change the shape of the screen
            TakeLook(!DebugLookLive);
            for (int i = 0; i < 2; i++) { prev[i].CopyFrom(Sim.f[i]); }
            acc = 0;
            if (StageOn) RenderStage(dt); else RenderWorld(dt, menuShot ? FightCamera.Shot.Menu : FightCamera.Shot.Broadcast, 0);
            KeepSchool(); // Build 018
            if (state == AppState.Fight) hud.UpdateFight(Sim, dt, Sim.config.training, firstNight && !firstNightFight ? FirstNightText() : careerDrill ? (lessonIdx >= 0 ? LessonTrainingText() : CareerTrainingText()) : TrainingText());
            if (state == AppState.Menu) { feTimer += dt; hud.UpdateFrontEnd(dt); }
            if (state != AppState.Fight) hud.UpdateBroadcastOnly(dt);
            music.Update(state == AppState.Menu, dt);
            UpdateCrowd(dt);
            fx.Update(dt, cam.transform);
            fightFx.Update(dt, cam);
            arena.crowd.Render(dt, (float)Sim.time);
        }

        /// <summary>Routes the HUD through the given camera so editor captures include it.</summary>
        public void DebugAttachHud() => hud.AttachToCamera(cam);
        /// <summary>CI: the results panel itself (no verdict before it).</summary>
        public void DebugShowResults() { state = AppState.Results; bool was = DebugNoVerdict; DebugNoVerdict = true; ShowResults(); DebugNoVerdict = was; }
        public void DebugPause() { state = AppState.Paused; RefreshPause(); hud.ShowScreen("pause"); }
        public void DebugSetQuality(QualityPreset q) { quality = q; ApplyQuality(); }
        public QualityPreset DebugQuality => quality;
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
        /// <summary>CI: the versus screen's time is up in this frame, the way it happens in the game (mode as in DebugStartFight).</summary>
        public void DebugVersusOver(int mode) { modeIdx = mode; feTimer = 99; Update(); }
        /// <summary>CI: the same action ids the buttons send.</summary>
        public void DebugHudAction(string id) => OnHudAction(id);
        public string DebugModeName => ModeNames[modeIdx];
        /// <summary>CI: drive the settings panel like a gamepad (dy +1 = up, -1 = down).</summary>
        public void DebugSettingsNav(int dy, bool confirm, bool back) => SettingsNav(dy, confirm, back);
        public bool DebugSettingsOpen => settingsOpen;
        public int DebugSettingsRow => settingsRow;
        /// <summary>CI: run the round-break ceremony and title belt without waiting for a real fight.</summary>
        public void DebugCeremony(bool cardGirlOn, bool beltOn, float t)
        {
            if (cardGirlOn) { Sim.phase = FightPhase.RoundBreak; state = AppState.Fight; hud.Letterbox(false, true); UpdateCardGirl(t, true); }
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
            if (state == AppState.Walkout) { if (rampWalk) { EndRampWalkout(); } else { views[0].Override(null, 0); views[1].Override(null, 0); BeginFight(); } if (faceOff) EndFaceOff(); }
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
        public Arena DebugArena => arena;
        /// <summary>CI: run the finish presentation (slow motion orbit, letterbox, grade) at postTimer t.</summary>
        public void DebugFinish(float t, float dt)
        {
            if (Sim.result == null) return;
            state = AppState.PostFight; postTimer = t;
            for (int i = 0; i < 2; i++) prev[i].CopyFrom(Sim.f[i]); // the caller ticks the simulation itself
            acc = 0;
            FinishLook();
            UpdateCorners(dt);
            hud.UpdateFight(Sim, dt, false, "");
            RenderWorld(dt, FightCamera.Shot.Finish, t);
            fx.Update(dt, cam.transform); fightFx.Update(dt, cam);
        }
        /// <summary>CI: the next frame after the fight as the game plays it, slow motion included; false once the replay or the results are on.</summary>
        public bool DebugPostFight(float dt)
        {
            if (state == AppState.Fight)
            {
                state = AppState.PostFight; postTimer = acc = 0; UpdateCardGirl(0);
                for (int i = 0; i < 2; i++) prev[i].CopyFrom(Sim.f[i]);
            }
            if (state != AppState.PostFight) return false;
            ShowFinish(dt);
            fx.Update(dt, cam.transform); fightFx.Update(dt * fxScale, cam);
            return state == AppState.PostFight;
        }
        /// <summary>CI: one replay frame of the first or second camera (pass 0 or 1), some ticks before or after the blow.</summary>
        public void DebugReplay(int pass, float fromBlow, float dt)
        {
            if (ringCount < 2) return;
            if (state != AppState.Replay) StartReplay();
            replayCursor = pass * replayLength + Mathf.Clamp(replayHit + fromBlow, 0, replayLength - 2);
            UpdateReplay(dt);
            fx.Update(dt, cam.transform); fightFx.Update(dt, cam);
        }
        public ReplayScout DebugScout => scout;
        /// <summary>CI: the next fight plays out like the last one with this seed (0 = a new one every time, as in the game).</summary>
        public int DebugSeed;
        /// <summary>CI: the next frame of the replay, as the game plays it; false when it is over.</summary>
        public bool DebugStepReplay(float dt)
        {
            if (state != AppState.Replay) StartReplay();
            UpdateReplay(dt);
            fx.Update(dt, cam.transform); fightFx.Update(dt, cam);
            return state == AppState.Replay;
        }
        /// <summary>CI: plays the whole replay and gives its length in seconds.</summary>
        public float DebugPlayReplay()
        {
            StartReplay();
            float t = 0;
            while (state == AppState.Replay && t < 60f) { UpdateReplay(1f / 30); t += 1f / 30; }
            return t;
        }
        /// <summary>CI (Build 014): one frame as Update plays it, from the walkout to the results, without reading the input (a fight started as
        /// CPU vs CPU has the CPU on both sides).</summary>
        public void DebugPlayFrame(float dt)
        {
            switch (state)
            {
                case AppState.Walkout: if (faceOff) UpdateFaceOff(dt); else if (rampWalk) UpdateRampWalkout(dt); else UpdateWalkout(dt); break;
                case AppState.Fight:
                    StepSim(dt, false);
                    if (state != AppState.Fight) break;
                    ShowFight(dt);
                    if (Sim.phase == FightPhase.Over) { state = AppState.PostFight; postTimer = 0; UpdateCardGirl(0); }
                    break;
                case AppState.PostFight: ShowFinish(dt); break;
                case AppState.Replay: UpdateReplay(dt); break;
                case AppState.Results:
                    if (verdictT >= 0f) UpdateVerdict(dt);
                    StepSim(dt, false); UpdateBelt(); UpdateCorners(dt);
                    RenderWorld(dt, verdictT >= 0f ? FightCamera.Shot.Verdict : FightCamera.Shot.Broadcast, Mathf.Max(0f, verdictT));
                    break;
            }
            voice.Update();
            SoundMix.UpdateDuck(voice.Speaking, dt); // Build 019: the room dips under the announcer
            if (state == AppState.Results) hud.UpdateBroadcastOnly(dt);
            fx.Update(dt, cam.transform); fightFx.Update(dt * (state == AppState.Replay ? replaySpeed : fxScale), cam);
            arena.crowd.Render(dt, Sim != null ? (float)Sim.time : 0f);
        }
        public Announcer DebugVoice => voice;

        /// <summary>CI: some ticks of the fight without input, then one frame as the game draws it (round breaks included).</summary>
        public void DebugFightFrame(int ticks, float dt)
        {
            state = AppState.Fight;
            for (int k = 0; k < ticks; k++) { Sim.Tick(default, default); Record(); ProcessEvents(false); }
            for (int i = 0; i < 2; i++) prev[i].CopyFrom(Sim.f[i]);
            acc = 0;
            if (Sim.phase == FightPhase.Over) { UpdateCardGirl(0); return; }
            ShowFight(dt);
            fx.Update(dt, cam.transform); fightFx.Update(dt, cam);
            arena.crowd.Render(dt, (float)Sim.time);
        }
        public GameObject DebugRoundCard => roundCard;
        public BroadcastLook DebugLook => look;
        public FightAudio DebugAudio => sfx;
        public MenuMusic DebugMusic => music;
        public FighterView DebugView(int i) => views[i];
        /// <summary>CI: a fighter as the last frame showed them (in a replay: the recorded moment).</summary>
        public FighterState DebugShown(int i) => view[i];
        public FightFx DebugFx => fightFx;
        public OctagonHud DebugHud => hud;
        public string DebugTesterStatus => TesterStatus();
        public string DebugBuildLabel => BuildLabel;
        public void DebugDevice(PromptDevice d) { input.SetDevice(d); hud.Device = d; }
        public bool DebugReplayActive => state == AppState.Replay;
        /// <summary>CI: a tap or button during the replay ends it.</summary>
        public bool DebugTapReplay(float after)
        {
            StartReplay();
            for (float t = 0; t < after; t += 1f / 30) UpdateReplay(1f / 30);
            hud.DebugFingers = new System.Collections.Generic.List<(int, Vector2, int)> { (5, new Vector2(Screen.width * .5f, Screen.height * .5f), 0) };
            hud.ProcessPointers(); // a finger, through the same code as on a phone
            UpdateReplay(1f / 30);
            hud.DebugFingers = null;
            return state != AppState.Replay;
        }

        /// <summary>A phone call or the home gesture in the middle of a fight: it waits on the pause screen instead of carrying on
        /// the moment the game is back.</summary>
        /// <summary>Build 016: the announcer's own call for a knockdown (the old one was a famous boxing line).</summary>
        static string KnockdownCall(string name, int downs)
        {
            switch (downs % 3)
            {
                case 1: return name + " HITS THE CANVAS!";
                case 2: return name + " IS DOWN AGAIN!";
                default: return name + " IS FLAT ON THE MAT!";
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            Haptics.Stop();
            if (Booted && hud != null && state == AppState.Fight) PauseFight();
        }

        /// <summary>Tests: the app goes to the background.</summary>
        public void DebugAppToBackground() => OnApplicationPause(true);
        public string DebugTrainingText => TrainingText();
        public GroundState DebugRecordedGround => ringGround[(ringHead - 1 + RingTicks) % RingTicks];

        void OnDestroy()
        {
            Haptics.Stop();
            if (textHooked && UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.Keyboard.current.onTextInput -= OnCareerText;
            lookJob?.Drop(); lookJob = null;
            foreach (var job in ahead) job.Drop();
            ahead.Clear();
            for (int i = 0; i < 2; i++) views[i]?.Destroy();
            ClearCeremony();
            DropOfficials(); // Build 014
            hud?.Dispose();
            look?.Dispose();
            fightFx?.Dispose();
            arena?.Dispose();
            sfx?.Dispose();
            mats?.Dispose();
        }
    }
}
