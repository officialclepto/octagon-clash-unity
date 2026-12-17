# Changes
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
