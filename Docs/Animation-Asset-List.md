# Build 002 — Animation and asset list

Build 002 plays every action with **procedural placeholder poses** driven by the combat simulation (`PoseSolver`).
Nothing below is faked as existing paired animation. This list says what to source or author, in priority order, and how it plugs in.

## How clips plug in
1. Save a calibrated model (1 unit = 1 m, Y up, facing +Z, feet at origin, Humanoid avatar) with **Octagon Clash > Assets > Save selected model as …** (same `Assets/TBC/Resources/Characters/*` slots Build 001 uses).
2. **Octagon Clash > Assets > Create Animator Controller template** makes `Assets/TBC/Octagon/Animation/OctagonFighter_Template.controller` with the parameters the game sets every frame:
   `Speed` (float, m/s) · `MoveX`/`MoveY` (float, local) · `Attack` (float, move index, -1 = none) · `AttackPhase` (float 0–1) · `Guard` (bool) · `Down` (bool) · `Mode` (int, `FighterMode`) · `Stance` (float 0 orthodox / 1 southpaw).
3. If the Animator has `Attack` and `Speed`, the game drives it and stops procedural bone posing. Otherwise, the bones are posed procedurally.
4. Timing is owned by the simulation (startup/active/recovery in `CombatData.json`). Clips must be re-timed to those frames, not the other way round.

## Priority 1 — standing (Milestone A)
| Slot | Notes | Legacy reference clip (original repo JSON) |
|---|---|---|
| Fight idle ×2 stances | breathing, guard high, weight on balls of feet | `mma_anims.json` idle / `mixamo` Fight Idle |
| Footwork 8-way blend | step-drag forward/back/lateral, both stances | mixamo walk-in-stance set |
| Jab, cross, hook, uppercut (head + body) | 4–6 f windup, contact frame marked | `mma_anims.json` jab/cross/hook/uppercut |
| Body kick, head kick, low kick | rear leg roundhouse; teep optional | mixamo `Mma Kick`, `muay_thai` kicks |
| Check (lead leg) | 0.44 s hold | — (author) |
| Slip L/R, pull back | 0.36 s, return to stance | mixamo `Dodging` variants |
| Block high / body guard | additive layer | mixamo `Block` / `Center Block` |
| Hit reactions: head L/R/straight, body fold, leg buckle | additive, 0.2–0.5 s | mixamo `Head Hit`, `Stomach Hit`, `Big Kidney Hit` |
| Knockdown, get up, KO fall | KO fall needs ragdoll blend later | mixamo `Knocked_Out`, `Getting_Up` |
| Victory, stance switch | | mixamo `Victory` |

## Priority 2 — grappling (Milestone B, needs **paired** clips)
| Paired slot | Attacker / defender | Legacy reference |
|---|---|---|
| Clinch entry (collar tie) | both | `muay_thai_knee_clinch` (single-sided) |
| Clinch knee, elbow, short punch | attacker + receiver | `muay_thai_knee_clinch` |
| Clinch trip | both | — |
| Double-leg takedown | attacker + victim | `Double_Leg_Takedown_-_Attacker` / `_Victim`, `wrestling_double_leg_takedown` |
| Sprawl | defender + stuffed shooter | — |
| Guard top/bottom idle, ground punch, ground elbow | both | — |
| Pass to mount, sweep, stand-up escape | both | — |
| Pounce on knocked-down opponent | both | — |

The legacy JSON clips (36 + 19 + 40 entries) are Babylon quaternion tracks. They need re-targeting to the Unity Humanoid rest pose and re-export as FBX/`.anim`. Don't copy the quaternions as they are. Use them for timing reference only.

## Priority 3 — presentation (Milestone C)
- Walkout / intro pose, referee (not in Build 002), cornermen.
- Crowd: 3–4 low-poly seated/standing variants with GPU-instanced idle/cheer vertex animation (current: capsules and cards).
- Audio: recorded glove impacts (jab/heavy/body/leg/block/check), crowd beds (murmur, roar, boo), bell, announcer VO (round calls, finish methods). Current sounds are synthesized placeholders.
- Fighter art: final Clepto model (beanie, beard, blonde-ended locs, tattoos), only with the owner's written OK. TP and the two sparring partners need appearance permission before any distribution.

## Asset rules
- Licensed binaries go in Git LFS only after ownership/licence is confirmed (`.gitattributes` already routes fbx/png/wav to LFS).
- No Motor City MMA marks unless the owner confirms; default identity is Octagon Clash.
