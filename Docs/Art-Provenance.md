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

## Not used
- `E:\UNITY GAMES\TBC-Legacy-Staging\Unleashed` GLBs, `Downloads\Clepto07` and `Clepto_Rig0x`. These belong to the Unleashed project (Clepto in street clothes), not Octagon Clash.
