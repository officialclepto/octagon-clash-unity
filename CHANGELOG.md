# Changes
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
