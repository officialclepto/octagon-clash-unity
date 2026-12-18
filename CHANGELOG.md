# Changes
## Build 006 — Fight Feel 0.6.0 (preview branch `build-006/fight-feel`, from Build 005 `5e6a9f8`)
The fighting itself, after the first iPhone test: punches rebuilt from body mechanics, gloved fists instead of open hands, smoother transitions and a redesigned touch cluster. The fight rules and the startup sequence are unchanged.

### Punches built from body mechanics (`AnimatedFighterRig.Strikes.cs`)
- **Clepto's left is fixed.** The lead-hand clips were mirrored onto whichever hand threw, and mirroring a humanoid clip also mirrors the legs, so the feet swapped stance mid-punch and the fighter spun. The jab clip also dropped the shoulders about 30 cm, so the arm pointed up at the head.
- Every standing punch (jab, cross, lead and rear hooks, uppercuts, body jab, body cross, liver hook, rear body hook) now keeps the stance clip on the legs and builds the strike on top:
  - the hips and shoulders turn into the punch, with a small load the other way first;
  - weight moves forward, the rear heel pivots and lifts, and the rear foot stays planted, then drags back in the recovery;
  - the fist travels a straight, hooking (elbow up, forearm level) or rising path and turns over at impact;
  - the other glove stays on the chin;
  - body shots dip the level.
- The timing still comes from the simulation's clock (windup, impact, recovery), so hitstop, combos and replays stay in sync.
- Each fist lands on the opponent's **drawn** chin or body. The simulation's hurtboxes are an upright 1.80 m frame scaled by height; the models stand in a crouched stance with their heads lower. A whiff still falls short.
- A shorter fighter rises a little into head shots aimed well above his shoulder.

### Gloved fists (`FighterGloves.cs`)
- The owner's models have open, flat hands with no finger bones, which looked like slap-boxing. Each hand bone now folds the hand away inside a padded 4 oz glove built in code:
  - a fist with a knuckle pad and a tucked thumb, on the hand;
  - a wrist cuff and strap, on the forearm, so a bent wrist slides inside the cuff.
- Leather in the roster's glove colour; the strap is in the fighter's shorts colour.
- Each model's cuff is sized from its own wrist, measured from the FBX.

### Smoother motion
- **Inertialization:** when a punch is cancelled into the next one, a hit interrupts a strike, or a block starts, the difference from the last drawn pose fades out over about 0.1 s, so nothing pops.

### Touch controls (`OctagonHudArt.cs`)
- New button art, drawn in code: a glass face with gloss and bevel, an accent ring, and a glow while held.
- Colour-coded by move family: punches red, kicks amber, defence blue, grappling green.
- The owner's icons are kept, now with a drop shadow. The cross icon is mirrored and the low-kick icon tilts down.
- New default BUTTONS layout: punches on an inner arc round BLOCK, kicks, slip and grab on an outer arc, LEVEL beside the slip. Saved layouts get the new positions once; size, opacity, left-handed mirror and scheme are kept.

### Tools and tests
- **Strike lab** (`OctagonCI.RunStrikeLab`, `-labMoves jab,cross`) films every standing strike from three cameras and logs every bone per tick.
- New CI checks:
  - gloves on both fighters;
  - six punches from Clepto (orthodox) and the four head punches from Shane (southpaw) keep the stance, run the new layer and land within 0.22 m of their target;
  - every touch button wears the new art.
- New captures: 16a–16c.
- **Lab fix:** batch mode never advances a frame, and Unity skins each mesh once per frame. Earlier lab captures showed the fighters' skin frozen at its first pose. Captures now re-skin on every render.

### Research
- `Docs/Research-Build006.md` lists the open-source boxing and MMA projects studied and what was taken from each (techniques only, no code copied).

## Build 005 — Elite 0.5.0 (preview branch `build-005/elite`, from Build 004 `4c69241`)
A career mode, new touch controls, haptics, smoother frame pacing, two new post effects and a drop-in path for licensed mocap. The fight rules are unchanged.

### Career mode: the Motor City Fight House
An **original** reality-show career. It is not a recreation of any TV show; every person, coach, sponsor and company in it is invented.
- **Create a fighter:**
  - first name, last name and nickname, typed with the keyboard or the phone keyboard;
  - hometown, body (athletic, lean, compact, heavy or women's division) and weight class: 8 men's and 3 women's;
  - style template (balanced, boxer, muay thai, wrestler), stance, and 15 points across 11 attributes.
- **Fight House:**
  - a casting fight gets you into the house, then pick a team: grappling coach or striking coach (+15% XP in their area);
  - quarterfinal, semifinal, final; the winner signs with Motor City MMA;
  - a loss sends you to the Great Lakes Fight League, where two wins earn a contract.
- **Pro division:**
  - 20-fighter rankings that move every week, using the owner's roster fighters where they fit the class;
  - fight offers (step up, similar, safer), title shots, grudge matches and rivals;
  - title defences, money, hype, followers and stardom tiers from Prospect to Global Icon.
- **Training:**
  - three sessions a week: boxing pads, kickboxing, defence, wrestling, jiu-jitsu, conditioning, sparring, recovery, media, weight cut;
  - pads, defence and sparring can be **played as 45-second drills** and graded; a great drill beats a quick session;
  - fatigue, injuries, an elite camp option, and skill points from fights.
- **Fight week:** weigh-in. Missing weight costs 20% of the purse and some hype. Play the fight (walkout, real fight engine) or quick-sim it.
- **Story:** 27 events with trade-offs (podcasts, sponsors, call-outs, a documentary crew, bad sparring, diet slips, film study, a retirement call at 40).
- **A living division:**
  - every year young fighters improve, veterans fade and retire, and prospects sign;
  - your fighter declines from 33, and knockout losses cost chin;
  - XP costs rise steeply near the top;
  - pro fights have 4–8 week camps and 3–9 weeks off afterwards (a medical suspension after a KO loss).
- **SIM CAMP / SIM TIME OFF** quick-trains whole weeks and stops for story events, injuries and fight week.
- Saves after every action to `octagon_career.json` in the app's data folder. A corrupt save is ignored.

### Controls
- **CONTROLS: BUTTONS / SWIPE** (Settings and Pause).
  - SWIPE: tap = jab, swipe up = cross, swipe sideways = hook, swipe down = uppercut, touch and hold = block.
  - Swipes fire as soon as they cross the threshold and re-arm, so one drag up then across throws a cross-hook.
  - Kicks, grab, slip and the level modifier stay as buttons around a faint gesture pad.
- **Touch layout editor** (Settings > EDIT TOUCH LAYOUT, Pause > EDIT TOUCH LAYOUT): drag any button, size per button or for all, opacity, **left-handed** mirror, reset. Saved on the device.
- Every touch press gives a haptic tick.

### Haptics
- `Haptics`: Android `VibrationEffect` one-shots, waveforms and click effects (API 26+/29+, plain vibration on older phones).
- iOS Taptic Engine through `Plugins/iOS/OctagonHaptics.mm`: impact, notification and selection generators. Set to iOS only.
- Gamepad rumble.
- Landing, taking, blocking and checking shots, knockdowns, KOs, takedowns, the bell and wins each have their own feel. A weaker buzz right after a stronger one is dropped.
- **Settings > HAPTICS: STRONG / LIGHT / OFF.**

### Smoother play and graphics
- The fight HUD rebuilds its strings only when they change. Measured in CI: **0 bytes of garbage per frame** (no garbage-collection hitches).
- The training panel text updates five times a second.
- **Settings > FRAME RATE: AUTO / 30 / 60 / 120.** 120 only where the display supports it.
- Quality preset:
  - **lens-flare streaks** from the arena lights;
  - **object motion blur** on strikes, switched off for two frames on every camera cut.
  - Both are added to the committed look profile so phone builds keep their shaders.

### Mocap
- **Clip variants:** `Lead_Jab__2`, `Head_Hit__rokoko` and so on are extra takes of a move. Strikes, hit reactions, knockdowns and KOs rotate between takes.
- **`Art/Animations/Local/` is git-ignored** for licensed packs (Asset Store, Mixamo, Rokoko and others can't go into a public repo). Generate Native Scene & Assets imports and analyses whatever is there.
- `Docs/Mocap-Pipeline.md`: naming table, where to get fight mocap, licences and prices. Nothing was downloaded or bought.

### Fixes before the first phone test
- **Shorts:**
  - On four bodies (Nak Muay, Rookie, Athlete and Grappler, which created fighters use too), raising the guard dragged flaps of shorts toward the elbows.
  - Cause: the rigs in the Babylon GLBs gave thigh and shorts vertices up to 47% weight on the arm, forearm and hand bones.
  - `Tools/glb_to_fbx.py` now strips arm weights from the lower body before the T-pose rebind, and 13 bodies were re-converted. The owner models had a smaller version of the same fault (31–141 vertices each).
  - Vertex counts and the rig are unchanged. CI checks every body and captures the four worst in guard (`16a`, `16b`).
- **Hands:** the same fault in reverse.
  - On those four bodies, 870–1,190 hand and forearm vertices each were up to 43% weighted to the thigh they rested on, so strips of the fists hung toward the wrists in guard.
  - `clean_hand_weights` keeps hand and forearm vertices on their own arm and keeps hip and leg weight off the upper arms.
  - Five owner models had a few such vertices (1–56) and were re-converted as well. CI checks every body.
- **Audio:**
  - Removed: the crowd murmur, cheering band and "ooh" reactions (filtered noise that sounded like wind), and the whoosh on whiffs, slips and feints.
  - Kept: hits, blocks, checks, takedowns, the bell and the walkout boom. They are peak-normalised (the old clips clipped at full scale) and mixed at 60%.
- **Menu theme:** the owner's "Holiday Havoc" (instrumental) plays on the title, menus and career screens.
  - It fades in over about 1.5 s and fades out for the walkout.
  - It pauses during fights and resumes where it left off.
  - It streams as Vorbis, 3.6 MB. Mute covers it.
- **Portraits:** colour-graded with `Tools/grade_portraits.py`:
  - overexposed portraits pulled down, with highlight roll-off;
  - warmer skin and vibrance;
  - local contrast and a soft key light.
- **Fighter skin:** the gloss multiplier dropped from 0.85 to 0.62. Sweat could push the old value to full gloss, which read as plastic.
- **Bug sweep:**
  - Haptics could stay throttled in the Editor. Domain reload is off in this project, so `lastAt` from a long Play session stayed ahead of the restarted clock and blocked buzzes and gamepad rumble in the next session. The statics now reset on Play.
  - Unity's static-lifecycle warnings (UAL0010/UAL0013) are cleared on every Build 005 type. Build 001's `FightNightPreview.cs` is left as it was.
  - The phone-compile CI test creates its output folder first.
  - The Android haptics JNI calls, the iOS plugin, the build settings and the last CI log were reviewed. No other problems were found.
- `Tools/zip_xcode.py` zips an iOS export made on Windows with Unix permissions, so Unity's build scripts and IL2CPP tools stay executable on the Mac.
- **Verified for these fixes:**
  - Unity CI on a scratch copy: **168 passed, 0 failed**. New checks:
    - shorts and hand weights on all 16 bodies;
    - gloss and the portrait grade;
    - the theme's import settings, and the theme fading in on menus, pausing for fights, resuming and following mute;
    - the audio mix.
  - Close-ups of the four generic bodies in guard were reviewed.
  - **Android APK built** in batch mode: 86 MB, arm64, Android 8.0+ (SDK 26), target SDK 36, VIBRATE permission, debug-signed, package `com.christopherhoffmanfilms.octagonclash.unitypreview`.
  - **iOS Xcode project exported** (1.4 GB).
  - **Not verified:** installing and playing on a phone, compiling the Xcode project (needs a Mac; since done, see the next section), and frame rate, haptics and audio on devices.

### iPhone build without a Mac
- The owner has no Mac, so a GitHub-hosted macOS runner now builds an unsigned IPA.
  - It runs in a separate **private** repository. The builds carry the owner's music and the fighters' likenesses, so they stay out of this public repository.
  - No Apple or Unity credentials are used. The owner signs and installs the IPA with their own Apple ID, using Sideloadly on Windows.
- `python Tools/zip_xcode.py --ci <export> <build-repo>/xcode` packs the export for that runner:
  - it leaves out the Intel IL2CPP tools and dSYMs (305 MB instead of 338 MB);
  - it splits the zip into 45 MiB parts, because GitHub refuses files over 100 MB;
  - it writes a SHA-256 that the runner checks before building.
- **Verified:**
  - The Build 005 export (commit `f8cdc4e`) built with Xcode 26.3 (iOS SDK 26.2) on macOS 15.8 in under 5 minutes, with no errors.
  - The IPA is 96 MB and unsigned. It contains arm64 code for iOS 16.0+, version 0.5.0 (5), the preview app ID, the app icons and the Unity data.
  - The packing tool reproduces the uploaded package byte for byte.
  - **On a phone:** the owner signed it with Sideloadly and a free Apple ID, installed it on their iPhone and reports that it works.
- **Not reported yet:** frame rate, haptics and touch feel on the iPhone.

### Other
- Main menu: **CAREER** first. Settings has nine rows; the panel is taller.
- Version 0.5.0, build number 5, output folder `Builds/Build005`, menus say Build 005.
- `Docs/Research-Build005.md`: what players ask for, with sources.

### Verified
- Unity 6000.7.0f1 batch-mode CI on a scratch copy of the project: **161 passed, 0 failed**. It covers:
  - career rules, all 27 story events (54 choices), save/load and a corrupt save;
  - three whole careers on autopilot;
  - swipe gestures, the haptics mapping and throttle;
  - touch layouts: schemes, left-handed, drag, resize, save, reset;
  - the new settings rows;
  - career screens through create, hub, a played drill, a simulated fight, a walkout and a forfeit;
  - 0 bytes per frame from the fight HUD;
  - player-script compiles for **Android** (34 assemblies) and **iOS** (35) with their platform defines;
  - the iOS plugin set to iOS only, and the look profile carrying the new effects.
- Every Build 004 test still passes. Screenshots were reviewed.
- Autopilot careers (a good player who trains every week, takes every title shot and fights until 40):
  - 68–78 fights;
  - 3–5 title reigns, 3–13 defences;
  - peak overall 91–93 at 32–34;
  - $9–17M, 4.6–6.8M followers.
- **Not verified:** interactive Play on your machine, haptics and swipe feel on a real phone, frame rate on devices, APK or Xcode builds.

## Build 004 — Next Level 0.4.0 (preview branch `build-004/next-level`, from Build 003 `44c4e2d`)
A presentation and feel pass over the whole game: lighting and post-processing, hit reactions, a broadcast-style walkout, finish and replay, a new HUD, device-aware button prompts and layered crowd audio. The fight rules and the simulation are unchanged.

### Graphics
- **Broadcast look** (`BroadcastLook`): a URP volume profile saved as `Resources/Octagon/Look/BroadcastProfile.asset`.
  - ACES tonemapping, colour grade, bloom on the arena light panels, vignette, light chromatic aberration, film grain (Quality only) and depth of field on cinematic shots.
  - SMAA anti-aliasing (FXAA on Performance).
  - A back (rim) light that follows the camera to separate the fighters from the dark arena, and a camera-side fill light for close-ups.
  - A realtime reflection probe, so the canvas and sweat pick up the arena lights.
- Hits drive the camera image: big shots add a short lens and colour punch, knockdowns flash, and finishes desaturate and narrow the focus.
- Arena: darker ambient, brighter HDR light panels, slightly reflective canvas.
- Quality presets also scale the post-processing. Performance turns off bloom, depth of field, chromatic aberration, lens distortion and the light beams.

### Hit effects
- `FightFx`: sweat spray off the head and body on clean shots.
- Blood droplets on heavy shots and counters, more often as a fighter wears down. Drops leave stains on the canvas that stay for the fight.
- Canvas dust on takedowns, sweeps and knockdowns. Camera flashes in the crowd on big moments.
- **Settings > BLOOD: ON/OFF** turns blood off. The choice is saved.
- Skin gets wetter with every round and with fatigue (sweat sheen on the owner models).

### Animation
- **Physical hit reactions:** spring-driven reactions layered over the clips. Hooks and round kicks turn the head, uppercuts snap the chin up, body shots fold the torso. Size scales with damage and counters; blocked shots move the fighter much less.
- **Upper-body hit layer:** `Head_Hit` and `Hit_To_Body` now play on the head and arms only. The full-body versions lifted a leg on every hit. Legs keep the stance and step back with the knockback.
- **Knockdowns and KOs** start where the fall starts. The Mixamo clips open with about 0.5–1.2 s of standing still, which kept a knocked-out fighter on his feet. The whole fall now plays in slow motion.
- Breathing, fatigue posture from stamina, a daze wobble, and `Dizzy_Idle` when hurt.
- Walkout taunts: the owner's `Taunt` and `Taunt_2` clips during the tale of the tape.
- Ground poses reworked: the bottom fighter's guard wraps the legs around the top fighter, mount bottom keeps both feet flat on the canvas.

### Fight-night presentation
- **Walkout / tale of the tape** before every fight that isn't training:
  - A push-in close-up on each fighter, then a crane shot of both.
  - Lower-third cards with portrait, corner, name, nickname, class, height, weight, hometown, style and stance.
  - Event line and billing, e.g. "LIGHTWEIGHT TITLE FIGHT · 5 ROUNDS". Fighters from different classes are billed as "OPEN WEIGHT MAIN EVENT".
  - Letterbox bars. Any button skips.
- Round banner ("ROUND 2") and a combo counter ("4 HITS").
- **Finish:** slow-motion orbit around the knockout with letterbox and the finish grade, then an instant replay with a REPLAY tag and a skip hint.
- **Round-break stats:** strikes landed, accuracy, head/body/leg, takedowns, health and stamina for both fighters.
- **Results:** winner portrait (gold glow for a new champion), method, round and time, seven stat rows, judges' cards. Centred so it fits 4:3 to 21:9.
- Broadcast camera: slight handheld drift, hard cuts between shots.

### HUD and controls
- New fighter bars: display font, portrait inside the plate, 10 % ticks, a damage chip trail that drains after the hit, and a pulse at low health. The round clock hangs from the top edge.
- **Button prompts follow the device you last used:** keyboard keys (J, K, SPACE…), gamepad buttons (X, Y, LT…) or touch labels (JAB, CROSS…).
- Touch controls: coloured rings by family (punches orange, kicks red, grapple yellow, block green, movement blue), a press animation and darker plates.
- **Settings** now work with a keyboard or gamepad: up/down picks a row, confirm changes it, back closes the panel. Before, only mouse or touch could change them.
- The pause screen hides the fight HUD. Callouts no longer overlap the announcer line.

### Audio
- Rewritten synthesised audio (still placeholders for recorded sound):
  - Filtered, layered impacts for punches, heavy shots, body shots, kicks, blocks and checks, plus whoosh, thud, boom and bell.
  - A crowd murmur and a cheer band that swell with the action, and an "ooh" on big shots.
  - Sounds pan with their position on screen.

### Tools
- Version 0.4.0, build 4. Builds go to `Builds/Build004`. Menus say "(Build 004)". The app ID is unchanged.
- **Generate Native Scene & Assets** also creates the look profile and three new material templates (`OctagonParticleAlpha`, `OctagonParticleAdditive`, `OctagonLitTransparent`) so device builds keep their shader variants.
- `OctagonCI` adds checks for:
  - post-processing and the look profile, device prompts, settings navigation and the blood toggle
  - the walkout (tale, taunt, letterbox) and that the fight starts after it
  - hit reactions and sweat, blood stains, sweat build-up
  - the KO fall and finish, the replay, and the synthesised audio
- New captures: settings, walkout, finish orbit, round-break stats, replay, touch controls, and frame-by-frame contact sheets of the jab, hook, body kick and uppercut. HUD captures are composited the way the screen shows them.

### Verified for this commit
- Unity 6000.7.0f1 batch mode on a scratch copy of this branch: both assemblies compile with no errors and no warnings. `OctagonCI.RunAll`: **PASS 104 / FAIL 0**.
- 36 screenshots were rendered and looked at, including the contact sheets.
- Bugs found that way and fixed before this commit:
  - hit reactions lifting a leg; the KO'd fighter standing for over a second
  - the clock plate half off-screen; callouts overlapping
  - the finish camera cutting off heads; wrong weight-class billing
  - the camera swooping across the cage between walkout shots at 30 fps instead of cutting
- **Not verified:** interactive Play on your machine, frame rate with post-processing on a phone, any device, APK or Xcode build.

### Known limits
- In batch mode the reflection probe never reports a finished capture (logged as info only). It is set to capture when the fight scene starts; that has not been checked in interactive Play.
- Blood and sweat are particles and decals, not skin damage. There are no cuts or swelling on the models.
- Audio is still synthesised. Recorded impacts, crowd and announcer voice are on the backlog.

## Build 003 — Owner Art & Front End 0.3.0 (preview branch `build-003/owner-art`, from Build 002 `b1d1fbd`)
### Removed
- `com.unity.ai.assistant` 2.9.0-pre.2 from `Packages/manifest.json`. It failed Unity's analyzer (UAC0020) and stopped every project script from compiling. Its dependency `com.unity.cloud.gltfast` is removed with it from `packages-lock.json`.

### Owner's models and animations in the game
- 15 Babylon fighter GLBs plus the belt prop, converted to FBX with their PBR textures (`Docs/Art-Provenance.md`), imported as Humanoid. They are built into prefabs and an animation library by **Octagon Clash > Setup > Build Fighters and Animations**, which **Generate Native Scene & Assets** also runs.
- 45 Mixamo clips, each with a mirrored copy. Strike clips are analysed on import: the striking limb, the start/impact/end frames and the reach.
- `AnimatedFighterRig`:
  - Locomotion blend (idle/step forward/back/left/right).
  - Strike clips timed to the sim (windup → impact frame → recovery).
  - Mirroring for southpaw and the other hand.
  - Upper-body guard layer, reactions, knockdowns, KO, get-ups, shoot, takedown and victory clips.
  - Spine/head aim and two-bone IK that lands strikes on the sim's target point.
  - Clinch/ground/sprawl are blended from the procedural poser (no paired clips exist).
- Babylon roster: Clepto (Chris Hoffman, "Cash Out", alt look), TP, Ben Kenny (champion), Shane Kenny, Hayden Smith, Joseph Hayden, Blake Bennett, James Sargent, Justus Hornbuckle, plus five create-a-fighter training partners. Each has height, weight, class, record and stats. `CombatData` version 3: older JSON is backed up and upgraded.

### Front end
- Title screen, main menu over the live arena, fighter select with portraits and stat bars, VS card. Keyboard, gamepad and touch navigation on every screen.
- Modes: Fight Night, Title Fight (5 rounds, belt on the winner), Training Camp (sparring / defence / pads), Watch CPU vs CPU, Settings.
- Courtney, the ring card girl, walks the canvas between rounds.

### Graphics, logos, icons
- Motor City MMA canvas mapped onto the octagon (art rotated 22.5° to match the cage). Fight Night apron banners, post logo pads, a centre-hung board, and the crowd photo on the back wall.
- Anton / Barlow Condensed fonts, fighter portraits in the fight HUD, owner touch icons and stick.
- App icon, Android adaptive icon, splash with the badge, product name "Octagon Clash", version 0.3.0 (build 3).

### Fixed during verification
- Every Babylon GLB carries an unskinned 1 m helper icosphere. The first conversion exported it, and it rendered as a large textured blob at each fighter's feet. `Tools/glb_to_fbx.py` now drops unskinned meshes from rigged characters.
- The fighter rigs are rebound from the Babylon A-pose to a T-pose (baked into the mesh) for clean Humanoid retargeting.
- Fight_Idle holds a long extended guard, so the stance base is now Mma_Idle, plus an upper-body guard layer while stepping.

### Verified for this commit
- Unity 6000.7.0f1 batch mode on a scratch copy of this branch (AI Assistant removed). It imported 16 models and 45 clips, built the prefabs, animation library and branding, compiled both assemblies with no errors or warnings in Octagon code, and ran `OctagonCI.RunAll`: **PASS 81 / FAIL 0**. New checks: animation library, owner models driving the attract fight, boot to title, title-fight belt, ring card girl. Captures added: title, main menu, fighter select, VS, belt, card girl, and two roster lineup shots of all 16 models.
- **Not verified:** interactive Play in the Editor on your machine, any device, APK or Xcode build.

### Known limits
- The belt is worn as a chest sash, because there is no belt-raise clip. The card girl walks the canvas without a round card prop.
- Clinch, ground, sprawl and ground strikes still use the procedural poser, because no paired clips exist.
- The roster portraits come from the Babylon build. The create-a-fighter bodies are labelled TRAINING PARTNER.

## Build 002 — Native Combat 0.2.0 (preview branch `build-002/native-combat`)
New native fighting layer in `Assets/TBC/Octagon` and a new default scene `Assets/Scenes/OctagonNative.unity`. Build 001 scene, scripts, material and menus are unchanged and still listed in Build Settings.

### Milestone A — native combat foundation
- Deterministic 60 Hz fixed-step simulation (`FightSim`) separated from rendering. Render interpolation, at most 5 catch-up ticks per frame, seeded RNG.
- Single-mode fighter state machine (17 modes) so fighters can never be in two states at once (e.g. attacking + clinched + KO).
- Footwork with stance (orthodox/southpaw, switch), acceleration/deceleration, guard/attack movement penalties, fence sliding, CPU ring-cutting, soft body separation.
- Strikes with startup / active / recovery from data: jab, cross, hook, uppercut, body jab/cross/hook, liver hook, low kick, body kick, head kick. Swept-sphere hit traces against head/chest/leg hurtboxes, using the same geometry the pose solver draws. Strikes that start close stop on the target instead of passing through it.
- One connection per strike (enforced and tested). Hitstop scaled by impact. Single-slot 0.22 s input buffer that never overlaps moves.
- Defence: high guard, body guard, perfect-block window, guard break, slips L/R/pull-back, leg checks (hurt the kicker), feints, counter windows and counter damage.
- Regions: head daze → knockdown, body damage → stamina drain and liver-shot knockdown, leg damage → slower footwork.
- Combo routes (cancel recovery on contact), combo callouts.
- Four data-driven styles (Balanced, Boxer, Muay Thai, Wrestler) and four fighters (Clepto, TP, Nak Muay, Grappler).
- All tuning in `Resources/Octagon/CombatData.json` (exported on setup, editable without code).
- Broadcast fight camera with side hysteresis, clinch/ground framing, shake and FOV punch.
- Mobile input: floating stick + simultaneous multitouch buttons; keyboard and gamepad share the same command path as the CPU.

### Milestone B — grappling, AI, structure
- Clinch: entry, knees/elbows/short punches, trips, pummel/break meter, cage press, referee break.
- Takedowns: level change shot, sprawl reaction, slams, pounce on knocked-down opponent.
- Ground: guard/mount, ground punches/elbows, pass, sweep/escape, referee stand-up, unanswered-strikes TKO.
- Utility AI with perception delay per difficulty (Easy/Normal/Hard), readable windups, anticipation guard, punishes, sprawl reactions, combo plans, feints, footwork policy and range per style.
- Multi-round fights (1/3/5 × 90 s), knockdowns (3 in a round = TKO), KO/TKO, three judges with unanimous/majority/split decisions and draws.
- Pause, restart, rematch, fighter select. Training: Sparring (no KOs), Defense drill, Pads with stats.
- Submissions are **not** implemented (backlog). Animation/asset needs listed in `Docs/Animation-Asset-List.md`.

### Milestone C — presentation and device
- Original Octagon Clash arena built at runtime: textured canvas with emblem and wordmarks, diamond chain-link fence (fades between camera and fighters), padded posts, apron, stands, truss lighting and centre-hung board.
- Instanced crowd (3D near, card far) with density by quality and excitement on big moments.
- Synthesized impact/whoosh/block/check/thud/bell sounds and a crowd loop (placeholders for recorded audio). Impact flashes. Announcer callouts.
- KO slow motion and replay with two camera cuts.
- Responsive landscape HUD (scales to 1600×760 reference, safe-area aware): health with damage ghost, stamina, leg damage, status, clock/round, context-sensitive touch labels, menus, pause help, results with stats and judges' cards, round-break screen, F1 debug overlay.
- Quality presets: Performance (30 fps, 80 % resolution, no shadows; mobile default), Balanced (60 fps, 90 %), Quality (60 fps, 100 %, shadows). Material templates are real assets so URP keeps their variants on device.
- Build menu: Android APK (release / development+profiler) and iOS Xcode export to `Builds/Build002`, app ID `com.christopherhoffmanfilms.octagonclash.unitypreview`, version 0.2.0 build 2, landscape only, SHA256 build-info file.

### Tools and verification
- Menu **Octagon Clash**: open native fight, open Build 001, validate, generate scene/assets (never overwrites), export data, animator controller template, model slots (asks before replacing), builds, verify.
- `OctagonCI.RunAll` batch entry: scripted rule tests, 12-fight CPU-vs-CPU soak with invariants (no NaN, no teleport, inside cage, ≤1 connection per strike, consistent states), determinism check and screenshots to `Logs/OctagonCI`.
- Docs: `Docs/Build002-QA-Checklist.md`, `Docs/Animation-Asset-List.md`, `Docs/Backlog.md`.

### Verified for this commit (Unity 6000.7.0f1, Windows, batch mode)
- Both assemblies compile with 0 errors. There are 0 warnings in the Octagon code.
- `Octagon Clash/Setup/Generate Native Scene & Assets` produced the scene, materials and CombatData.json in this commit.
- `OctagonCI.RunAll`: **PASS 76 / FAIL 0**, exit code 0. That covers guard, slip→counter, check, buffer/cancel, feint, clinch + referee break, takedown/ground/stand-up, sprawl, KO, training no-KO, decision, determinism, Pads/Defense drills, and a 12-fight CPU soak with all invariants holding. In the soak, 7 fights were finished and 5 went to decision; each fighter threw about 30–50 strikes per 90 s round.
- 14 screenshots (menu, neutral, jab, body kick, block, check, slip, clinch, ground, KO, results, pause, CPU-vs-CPU) were rendered and looked at.
- **How:** run on a scratch copy of this project with `com.unity.ai.assistant` removed from that copy's manifest. In this Unity version, `com.unity.ai.assistant 2.9.0-pre.2` (pinned in `Packages/manifest.json` since the initial commit) fails Unity's analyzer with `UAC0020`, and that stops all project scripts from compiling. This branch does **not** change your manifest. See README.

### Not verified by this commit
- Interactive Play mode in the Editor by a person (feel, touch and gamepad input), device play, frame rate, thermals, APK install, Xcode archive/IPA.

## Build 001 — foundation (unverified preview)
- Added isolated play scene, native C# gameplay/preview stage, multi-touch HUD and editor build tools.
- Added source GLB staging/extraction utility and project-specific setup instructions.
- Original saved scenes, legacy game repositories and release tags preserved.
- Pending Unity compile, Play, Android APK, native iOS and actual hardware validation.
