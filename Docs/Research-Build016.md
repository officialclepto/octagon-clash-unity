# Build 016 — the scan the owner's Gemini prompt asked for

The owner sent two guides (`10_claude_skill_octagon_clash_3d_mma.md` and `04_3d_mma_fighting_mocap_assets_guide.md`) and a prompt from Gemini that asked for a scan of the project, then five upgrades. This is the scan, what in the guides the game already does, and what Build 016 took from them. The guides themselves are the owner's and are not in the repository.

## 1. Where things are
| What the prompt asked about | Where it is |
|---|---|
| The fighter's state machine | `Runtime/Combat/FighterState.cs` (`FighterMode`: Neutral, Attack, Slip, Check, Hitstun, Blockstun, ClinchEntry, Clinch, Shoot, Sprawl, Stuffed, Takedown, Ground, Knockdown, GetUp, KO, Victory) and `Runtime/Combat/FightSim.cs` (`Tick` moves each fighter between them, 60 times a second) |
| Hit detection | `Runtime/Combat/FightSim.cs` and `Runtime/Combat/CombatGeometry.cs`: each strike has a reach, an arc and an active window from `CombatData.json`; a strike lands once (`moveInstance`, `hitConsumed`) when the target is inside them at an active tick. No physics colliders. |
| Health and stamina | `Runtime/Combat/FightSim.cs` (damage, `daze`, `bodyDamage` lowering the top of the stamina bar, `legDamage` slowing the fighter, guard wear) with the numbers in `Resources/Octagon/CombatData.json` |
| The CPU | `Runtime/AI/CpuBrain.cs` (reaction times by difficulty, styles, feints, stamina, punishes) and, new in this build, `Runtime/AI/CpuBrain.FightIQ.cs` (habits and a plan for each round) |
| Touch input | `Runtime/UI/PlayerInput.cs` (touch, keyboard and gamepad through the Input System), `Runtime/UI/OctagonHud.cs` (the buttons and the stick), `Runtime/UI/OctagonTouchLayout.cs` (EDIT TOUCH LAYOUT) |

## 2. Mobile performance and garbage
- The fight loop makes no garbage of its own: the sim works on fixed arrays and structs, and the fighters' snapshots are copied in place (`FighterState.CopyFrom`).
- LINQ appears in one runtime file, `Presentation/FighterGloves.cs`, and only when gloves are made (once per fighter per fight), never per frame.
- Nothing in the runtime calls `GetComponent`, `Find…` or a physics query every frame.
- The crowd is already drawn with GPU instancing (Build 008).
- Build 016's KO ragdoll adds physics bodies only to the knocked-out fighter, for at most about three seconds, and takes them away afterwards. The physics runs only while it falls (`Physics.simulationMode = Script`).

## 3. The prompt's five upgrades, against what is there
1. **Danger and counters.** Counters land harder already: damage ×`counterMult` (about 1.5 in the data) and 1.55× the daze, against the guide's 1.25 to 1.35. Body shots already lower the top of the stamina bar, and leg kicks already slow the fighter by up to 40 %. Guard wear breaks a guard that soaks too much. **New:** planted feet hit 8 % harder and running ones 7 % softer; a ROCKED call when a fighter is badly hurt; a leg that is GONE (the fighter stumbles and limps).
2. **Zero-allocation hit detection and hitstop.** The game's hits don't use physics at all (above), which keeps the fight the same on every device and lets the replays and the KO clip play it back exactly. `Physics.OverlapCapsuleNonAlloc` would make it less exact and gain nothing. Hitstop already freezes the two fighters on a clean hit (`hitstopTicks`), and the KO already has its slow motion.
3. **A 0.15 s input buffer.** The game already buffers the next strike for 0.22 s (`buffer`, `bufferTime`), and the combos (Build 010) chain through it.
4. **CPU archetypes.** The CPU already fights by style (striker, kickboxer, wrestler, grappler, balanced), feints, backs off when tired and waits to punish. **New in 016:** it learns the player's favourite opener and starts to read it, notices shots and low kicks, makes a plan for each round (pressure, chop the leg, body work, take it down, counter), and its corner says that plan out loud between rounds. It also backs off for real below 35 stamina.
5. **Meshy and mobile rig safety.** The owner's models already go through `Tools/meshy_rig_to_fbx.py` (40,000 triangles, a full humanoid skeleton) and the import settings in `Editor/OctagonArtPipeline.cs`. The skinned meshes already use `updateWhenOffscreen` where the KO camera needs it.

## 4. Packages the prompt named
No packages were added ("no new packages" is one of the project's rules). The jobs they would do are covered without them:
- `com.unity.animation.rigging`: the game's own `FighterHandPose` does the hands.
- PrimeTween: the HUD animates with its own small tweens.
- UniversalSave: the saves are `JsonUtility` files. New in 016: if the career file is missing or broken, `CareerEngine` loads the copy written during the last save.
- `RenderMeshInstanced`: the crowd's materials are already instanced (`MaterialLibrary`).
- `ObjectPool<T>`: not needed, because the fight loop allocates nothing.

## 5. What else in the guides was used
- **A ragdoll on KO only** (skill guide): the knocked-out fighter now falls with the body's own weight (`Presentation/KoRagdoll.cs`). Joints are limited (knees and elbows bend one way), it settles in about three seconds, and the fall is recorded so the replay shows the same fall.
- **Feints and archetypes:** see above.
- **Haptics and the crowd swell:** a flurry of four clean shots, a ROCKED fighter and a leg that's gone lift the crowd.
- **Career loops:** the daily challenge, the Grand Prix and the trophies give something to chase outside the career.
- **The mocap guide:** the free sources it names (Mixamo, CMU, Rokoko's free packs) fit the existing pipeline (`Docs/Mocap-Pipeline.md`). Nothing was downloaded for this build: the owner is rebuilding the models first.
