# Octagon Clash — Unity Build 001: Fight Night
**Development preview, not a release.** Unity 6000.7.0f1, URP 17.7.0. Original Babylon game and releases are untouched.

## Play locally
1. In GitHub Desktop select Octagon Clash Unity; Fetch origin, switch to `build-001/foundation`, Pull origin.
2. Open your Unity project. Open `Assets/Scenes/Build001.unity` or **TBC Tools > Open Build 001**. Press Play (the arena is constructed at runtime from a bootstrap object).
3. WASD / left touch pad: move around or toward opponent. J jab, K cross, U hook, I uppercut, O kick, Space block, R reset. Mobile buttons allow concurrent movement/block/attacks. The camera dynamically follows the fighters.

## Included
- Native arena with lit prototype cage, posts, rails, mat and crowd silhouettes, dynamic fight camera.
- One 90-second round, CPU opponent, health, stamina, attack cooldown, one-shot active hit windows, buffered attacks, range and facing checks, block stamina/chip damage, hit reactions/stun, KO/decision/restart.
- Striking timing/energy baseline from the original ATK design: jab, cross, hook, uppercut, kick. Values will be tuned after testing.
- Mannequins are explicitly temporary placeholders until your existing GLBs are extracted/imported and their animations verified. No full grappling, career, submissions, online or final fighter art yet.

## Reuse your existing fighter models
Original repo: https://github.com/officialclepto/octagon-clash at c3b2549bb3f3e94807786dc206488733d4135490. From this Unity project root, use a local checkout of the old game:
```powershell
python Tools/extract_legacy_glb.py "E:\Original Games\octagon-clash" "E:\Unity Asset Staging\Octagon"
```
Replace example paths with real paths. Script validates and decodes source model files and writes a manifest of GLB SHA256, skins, animations and extensions. Inspect licenses and model rigs first. Clepto GLB has EXT_texture_webp, so ensure importer supports that extension or convert textures and export from Blender. Prefer original animation FBXs where obtainable. Old animation JSON libraries contain 95 source entries; these need coordinate/rest-pose retargeting and import, not blindly copying quaternions. Prototype does not yet convert those JSON clips.
Import your calibrated Clepto and TP model (1m unit, +Z forward, root at feet). Configure correct Avatar and Animator Controller. Select each instantiated model in Hierarchy, use **TBC Tools > Assets > Save selected prefab as Clepto/TP**. Optional controller parameters: Float Speed, Attack (-1 idle, 0 jab, 1 cross, 2 hook, 3 uppercut, 4 kick), AttackPhase, Bool Guard, Down. The prefab's animator is driven by gameplay; clips/animation transitions are not created automatically. Distribute only assets with permission.

## Test build
Switch active target in Build Profiles to Android; select **TBC Tools > Build Android test APK**. Output `Builds/Build001/Build001.apk`, the build menu configures a separate preview application ID. Switch iOS to export an Xcode project with **TBC Tools > Export iOS Xcode project**. iOS needs macOS/Xcode and signing for actual IPA. Automated CI remains pending license and runner verification. No APK or IPA produced by this code commit.

## Acceptance
- Clean Unity compiler, no missing references or pink materials. Open and Play.
- Both fighters face each other, can circle and cannot leave cage bounds.
- Verify individual strikes cost stamina, miss out of range, block reduces damage, no double damage on one attack, recover and buffer input; AI can attack and block.
- Reach KO or timer decision, reset and repeat. Test simultaneous touch movement + action; notch and mobile aspect ratio.
- Profile at least 15 minutes on actual phone. Verify thermal and memory behavior.
- Build locally first. Assistant environment has no Unity editor, so runtime/compile validity is not yet verified; keep changes on preview branch until tested.

## Next
Import actual models, native animation curves and blending, distinct fighting styles, timing-based hitboxes/hurtboxes and grounded footwork; then kicks and defense refinement, paired grappling, presentation, career; CI and device testing.
