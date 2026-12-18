# Art provenance — Build 003

Every binary asset added in Build 003, where it came from, how it was converted, and what still needs a permission check. The owner (Christopher Hoffman, "Clepto") asked for "my glb models and fbx animations … along with all my gfx and logos and app icons" to be in the game. That request is the owner's confirmation for the Motor City MMA logos used below.

All binaries are stored in Git LFS (`.gitattributes`: `*.fbx`, `*.png`, `*.ttf`).

## Fighter models — `Assets/TBC/Octagon/Art/Fighters/<key>/`
| Source | Babylon repo `officialclepto/octagon-clash` (read-only clone, commit `c3b2549`), `www/models/<key>.js`: base64 GLBs embedded in JS |
|---|---|
| Keys | clepto, chris, tp, ben, shane, hayden, joseph, blake, james, justus, courtney, cf_ath, cf_fem, cf_heavy, cf_lean, cf_mid, belt |
| Step 1 | `Tools/extract_legacy_glb.py` decodes the GLB from each `.js` file |
| Step 2 | `Tools/glb_textures.py` extracts textures: `<key>_albedo.png`, `<key>_normal.png`, `<key>_metal_smooth.png` (RGB = metallic from glTF B, A = 1 − roughness from glTF G, the Unity metallic/smoothness layout) |
| Step 3 | `Tools/glb_to_fbx.py` in Blender 4.2 LTS (`blender -b --python Tools/glb_to_fbx.py -- <glb dir> <out dir>`) exports armature + skinned mesh only. It drops the unskinned helper icosphere every Babylon GLB carries, and rebinds the A-pose arms to a T-pose (baked into the mesh), because Unity Humanoid treats the bind pose as the T-pose. No animation or textures are exported. Scale FBX_SCALE_ALL, forward −Z, up Y, no leaf bones. Mesh `<key>_Body`, material `<key>_Mat` |
| In Unity | `OctagonArtImport` imports the models as Humanoid (Mixamo `mixamorig:` rig, 28 bones). `OctagonArtPipeline` makes URP Lit materials and prefabs in `Resources/Octagon/Characters/` |

The Babylon repository is public and already contains these models. They are likenesses of real people (Clepto, TP, the Kenny brothers, Hayden Smith, Joseph Hayden, Blake Bennett, James Sargent, Justus Hornbuckle, Courtney). **Get each person's written permission before any public store release.** Clepto's beanie, beard, blonde-ended locs and tattoos are his identity and are kept as modelled.

## Animations — `Assets/TBC/Octagon/Art/Animations/`
45 Mixamo FBX downloads from the owner's `Downloads` folder, renamed (for example `Lead Jab (1).fbx` → `Lead_Jab.fbx`, `Illegal Knee.fbx` → `Clinch_Knee.fbx`). The 35 clips used by the owner's earlier Unity attempt (`C:\Users\cmhof\OctagonClash`) were checked by SHA-1 against these downloads. Unity imports each one as Humanoid with a mirrored copy (`_M`).

Mixamo animations are free to use in games, but Adobe's terms do not allow redistributing the raw files as standalone assets. **This repository is public, so anyone can download these FBX files from it.** Before sharing the repository more widely, make it private, or keep `Art/Animations` out of the public history. The Babylon repository already publishes the same motion as baked JSON.

Missing clips are not faked. Clinch, ground, sprawl and ground strikes use the procedural poser. Paired grappling clips are listed in `Docs/Animation-Asset-List.md`.

## Graphics — `Assets/TBC/Octagon/Resources/Octagon/UI/`
| File | Source |
|---|---|
| `logo.png` | Babylon `www/img/mcmma.png` (Motor City MMA) |
| `badge.png`, `banner.png`, `crowd.png`, `postpad.png` | Babylon `www/img/` |
| `title_bg.png`, `select_bg.png` | Babylon `www/img/*.webp`, converted to PNG |
| `mat.png` | Owner's earlier Unity project `OC_Tex/mat.png` (Motor City MMA canvas, McMorran Arena) |
| `Portraits/<key>.png` | Babylon fighter portraits, 320×400 |
| `Icons/ic_*.png`, `stick_base.png`, `knob.png`, `glow.png`, `ring.png` | Owner's earlier Unity project `OC_Tex/` (Babylon touch controls) |
| `board.png` | Generated for Build 003 from `badge.png` + the Anton and Barlow fonts (centre-hung screen) |

## Fonts — `Assets/TBC/Octagon/Resources/Octagon/Fonts/`
Anton Regular and Barlow Condensed Bold (SIL Open Font License 1.1), the Babylon build's fonts, taken from the owner's earlier Unity project (`OC_Fonts`).

## App icons — `Assets/TBC/Octagon/Art/Icons/`
| File | Source |
|---|---|
| `AppIcon-1024.png` | Babylon `icons/ios/AppIcon-512@2x.png` (Motor City MMA lion) |
| `AdaptiveForeground-432.png`, `RoundIcon-192.png` | Babylon Android icons |
| `AdaptiveBackground-432.png` | Generated (navy radial gradient) |
| `Splash-Landscape.png` | Babylon splash, 1920×1080 |

## Build 005 fixes before the first phone test
| Asset | What changed |
|---|---|
| `Art/Fighters/<key>/<key>.fbx` (13 of 16 bodies) | Re-converted from the same GLBs (Blender 4.2.0) with `Tools/glb_to_fbx.py`, which now runs `clean_arm_weights` and `clean_hand_weights` before the T-pose rebind. The rigs in the Babylon GLBs gave thigh and shorts vertices up to 47% weight on the arm, forearm and hand bones, so raising the arms dragged flaps of shorts toward the elbows (worst on Nak Muay). The reverse also happened: on the four generic bodies, hand and forearm vertices carried up to 43% weight on the thigh they rested on, so strips of the fists hung toward the wrists in guard. Vertex counts, UVs and the 28-bone rig are unchanged; only the affected vertices moved. Lower-body vertices cleaned: cf_lean 1,086, cf_mid 1,076, cf_ath 801, cf_heavy 493, hayden 141, blake 109, joseph 67, ben 65, justus 60, clepto 39, tp 35, chris 31, cf_fem 31. Arm vertices cleaned: cf_mid 1,189, cf_heavy 1,040, cf_ath 898, cf_lean 869, blake 56, justus 26, tp 22, hayden 14, joseph 1. courtney, james and shane had none of either and were not replaced. |
| `Art/Fighters/<key>/<key>_Mat.mat` | Skin and shorts gloss multiplier 0.85 → 0.62 (with sweat it could reach full gloss, which read as plastic). The belt keeps 0.85. |
| `Resources/Octagon/UI/Portraits/<key>.png` | Colour-graded with `Tools/grade_portraits.py`: overexposed portraits pulled down, highlight roll-off, warmer white balance, vibrance, local contrast inside the silhouette and a soft key-light fall-off. Alpha unchanged. The ungraded originals are in this repository's history and in the Babylon repository. |
| `Resources/Octagon/Audio/theme.ogg` | **Menu theme, supplied by the owner on 2026-12-17:** "Holiday Havoc", from the owner's stem export `Holiday Havoc Stems (143BPM) (1)/1 Lead Vocal.wav`. Despite its name that file is the instrumental: it has full bass, no gaps, and contains none of the lead-vocal stem. The first 0.4 s of silence was trimmed, +1.5 dB, a 1.5 s fade at the end so the loop restarts cleanly. OGG Vorbis q5, 3:12, 3.6 MB, in LFS. This repository is public, so anyone can download the track from it. Confirm the rights to the song before a store release. |

## Build 006 — no new binary assets
| Item | Source |
|---|---|
| Fighter gloves (fist, thumb, wrist cuff, strap) | Generated in code at runtime by `Runtime/Presentation/FighterGloves.cs`. Each model's wrist radius was measured from its own `Art/Fighters/<key>/<key>.fbx` with a Blender 4.2 script: the widest forearm section 5–35% of the way to the elbow, in units of forearm length. The FBX files are unchanged. |
| Touch button art (face, gloss, ring, glow) | Generated in code by `Runtime/UI/OctagonHudArt.cs`. The icons are still the owner's Babylon icons in `Resources/Octagon/UI/Icons`. |

## Not used
- `E:\UNITY GAMES\TBC-Legacy-Staging\Unleashed` GLBs, `Downloads\Clepto07` and `Clepto_Rig0x`. These belong to the Unleashed project (Clepto in street clothes), not Octagon Clash.
