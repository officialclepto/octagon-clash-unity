# Backlog

## After Build 013 (current candidates)
Build 013 (Career 2.0) brought the face that heals over the weeks (and opens again when fought early), scar tissue, moves learned in camp at three levels, opponents with moves of their own, rivals with callouts and rematches, the press conference and the weigh-in of a big fight, the record book with title defenses and a division record, and the Hall of Fame. It also did item 3 of the Build 011 list (face damage carried into the career) and the press conference of the Build 005 list. Build 014 (Fight Night Broadcast, with the APK and IPA) is next. Still open in the career:
1. **The lesson partner sets the move up** (shoots for the knee into the shot, leans in for the up-kick) rather than sparring as usual, and a lesson for the up-kick, which is quick only for now.
2. **More moves to learn:** the spinning back kick, the calf kick, and the Brabo and D'Arce chokes.
3. **A rival's face-off and walkout** (with Build 014's face-off), and a rival who talks during the fight week of someone else's fight.
4. **Sponsors, gear and the gym** as screens of their own (Build 005 list).
5. **A shut eye** closes only part of the way on some bodies (the swelling shape); the marks are painted, the lids could close further.

## After Build 012
Build 012 brought half guard and side control, passing one step at a time, the ways back up (the fence and the technical stand-up), ground and pound by position, up-kicks and the arm-triangle and americana. Build 013 (Career 2.0) and Build 014 (Fight Night Broadcast, with the APK and IPA) are planned next. Still open on the ground:
1. **Paired ground mocap**: the positions, passes, shrimps and the wall-walk are posed by code; paired takes would move better.
2. **Scrambles**: both fighting for the top after a sweep or a stopped pass, rather than the sweep simply turning them over.
3. **More positions**: north-south, the knee on the belly, and taking the back when he turns to his knees under side control.
4. **Phone pass of the ground game** with Build 014's APK and IPA: the new buttons on a small screen and the cost of the new poses on a phone.

## After Build 011
Build 011 brought visible face damage, cuts and the cutman, the closing eye, the Face Damage Tool and SHARE on iPhone. Set aside by the owner for a later build:
1. **Referee** in the cage (the ring card girl is not the referee; the owner preferred none for now).
2. **Doctor check and doctor stoppage** for a bad cut or a shut eye (“lets revisit in another build later”).
3. **Face damage carried into the career** (a cut that needs weeks to heal, a fighter who cuts easily).
4. **SHARE on Android** and a **vertical crop** of the clip for stories.
5. **Phone pass of Build 011**: SHARE (ReplayKit, the permission prompt, the share sheet) and the face layer’s cost on an iPhone; the native share plugin is only compiled by the next IPA run.

## After Build 005
Build 005 delivered career mode, swipe controls, the touch layout editor, haptics and frame pacing. What's next, in the order that unblocks the most:
1. **Device pass:**
   - haptics feel on an iPhone (Taptic Engine) and a mid-range Android, tuned by hand;
   - frame-rate and thermal profile per quality preset with lens flare and motion blur on;
   - swipe thresholds tuned on a real phone.
2. **More mocap takes** through `Art/Animations/Local/`; see `Docs/Mocap-Pipeline.md`. Paired clinch, takedown and ground mocap is still missing, and those moves are still procedural.
3. **Career depth:**
   - sponsors and gear as a screen rather than events only;
   - camp partners you recruit;
   - a gym upgrade path;
   - more story events per phase;
   - a press-conference minigame before title fights.
4. **Submissions** (needs paired animation): rear-naked choke, guillotine, arm-bar, kimura with a pressure/escape meter.
5. **Online** (rollback on the deterministic 60 Hz sim). Not started.

# Backlog after Build 002

Ordered by what unblocks the most. Nothing here is implemented unless it says so.

## Owner decision first
0. **AI Assistant package** (`com.unity.ai.assistant 2.9.0-pre.2` in `Packages/manifest.json`): in Unity 6000.7.0f1 it fails Unity's analyzer with `UAC0020`, so no project scripts compile. Your call: remove it in Package Manager, or change its version. Not changed on this branch.

## Next build (003) candidates
1. **Device pass**: iPhone 14 Pro Max + one mid Android. 15-minute thermal/memory profile per quality preset; tune `renderScale`, crowd density and shadow distance from the measurements.
2. **Real animation**: import the owner's Clepto/TP rigs, author/retarget Priority 1 clips (see `Animation-Asset-List.md`), blend them with the procedural IK (hands to the target at contact, planted feet).
3. **Submissions** (not in Build 002): rear-naked choke, guillotine, arm-bar, kimura; a two-sided pressure/escape meter. Paired animation is needed.
4. **Ground depth**: half guard, side control, back control, scrambles, ground-and-pound posture, up-kicks.
5. **Referee** model and stoppage logic presentation.
6. **Audio**: recorded impacts, crowd beds, announcer VO; mixer with ducking.
7. **Replay**: save last-fight highlights, free camera, share clip.

## Game modes
- **Character selection** beyond the four Build 002 fighters: unlockable roster, alternate outfits, creation.
- **Career**: done in Build 005 (Motor City Fight House: camps, drills, offers, rankings, injuries, weight cuts, story events).
- **Roster**: every real person's likeness needs **written permission** before it ships (Clepto, TP, anyone else). Clepto's beanie, beard, blonde-ended locs and tattoos are his identity — use only with his OK.
- **Online**: deterministic fixed-step sim (already 60 Hz, seeded) makes rollback netcode feasible. Needs input-delay/rollback layer, matchmaking, anti-cheat, server costs. Not started.

## Release / store
- **App Store privacy**: nutrition label (currently no data collected; PlayerPrefs only, no analytics). Unity Analytics/Diagnostics must stay off or be declared. Add a privacy policy URL.
- Final bundle ID, signing team, icons, launch screen, age rating questionnaire (realistic violence).
- **Mac CI**: Xcode archive → IPA on a self-hosted or owner-approved runner, with SHA256 checksum hand-off. Not added; no Apple/Unity secrets in CI, no paid runner minutes without approval, do not reuse Unleashed pipelines or bundle IDs.
- Android: AAB + Play signing; Play Data safety form.

## Tech debt
- `PreviewAvatar` (Build 001) looks up Animator parameters every pose call. Left as is because Build 001 must stay untouched. Build 002's `HumanoidBinding` caches hashes.
- Material templates must stay as real assets in `Resources/Octagon/Materials` so URP keeps their shader variants in device builds.
- Arena meshes and textures are generated at runtime. Before release, bake them to assets for faster startup and artist editing.
- Tune `CombatData.json` from playtests (exported on first setup; edit, then press Play — no code change).

## After Build 003
- Belt-raise / belt-on-shoulder celebration clip, and a round-card prop for Courtney.
- Paired clinch and ground clips (Mixamo has none). Until then these stay procedural.
- Decide on Mixamo FBX files in a public repository: make the repository private, or move `Art/Animations` to a private LFS store (see `Docs/Art-Provenance.md`).
- Written likeness permission from every real fighter before a store release.
- Device pass: Android APK and iOS Xcode build on real hardware (not done in Build 003).

## After Build 004
- **Device pass first:** the post-processing, rim/fill lights and particles are new GPU cost. Profile Performance and Balanced on a mid Android phone and an iPhone before adding more effects; lower the render scale or turn off depth of field there if needed.
- Recorded audio: real impacts, crowd beds, a ring announcer and commentary, with a mixer and ducking. The current sounds are synthesised placeholders.
- Damage on the fighters themselves (cuts, swelling, redness) instead of only particles and canvas stains.
- Replay from more angles, and highlights at the end of the fight.
- Paired clinch, ground and submission animation (still procedural; Mixamo has none).
- Interactive Play test by the owner: feel of the hit reactions, slow-motion length, walkout length (any button skips it).
