# Art provenance

Every binary asset in the game, by the build that added it: where it came from, how it was converted, and what still needs a permission check. The owner (Christopher Hoffman, "Clepto") asked for "my glb models and fbx animations … along with all my gfx and logos and app icons" to be in the game. That request is the owner's confirmation for the Motor City MMA logos used below.

All binaries are stored in Git LFS (`.gitattributes`: `*.fbx`, `*.png`, `*.jpg`, `*.ogg`, `*.ttf` and the other binary types).

## Fighter models — `Assets/TBC/Octagon/Art/Fighters/<key>/`
| Source | Babylon repo `officialclepto/octagon-clash` (read-only clone, commit `c3b2549`), `www/models/<key>.js`: base64 GLBs embedded in JS |
|---|---|
| Keys | clepto, chris, tp, ben, shane, hayden, joseph, blake, james, justus, courtney, cf_ath, cf_fem, cf_heavy, cf_lean, cf_mid, belt |
| Step 1 | `Tools/extract_legacy_glb.py` decodes the GLB from each `.js` file |
| Step 2 | `Tools/glb_textures.py` extracts textures: `<key>_albedo.png`, `<key>_normal.png`, `<key>_metal_smooth.png` (RGB = metallic from glTF B, A = 1 − roughness from glTF G, the Unity metallic/smoothness layout) |
| Step 3 | `Tools/glb_to_fbx.py` in Blender 4.2 LTS (`blender -b --python Tools/glb_to_fbx.py -- <glb dir> <out dir>`) exports armature + skinned mesh only. It drops the unskinned helper icosphere every Babylon GLB carries, and rebinds the A-pose arms to a T-pose (baked into the mesh), because Unity Humanoid treats the bind pose as the T-pose. No animation or textures are exported. Scale FBX_SCALE_ALL, forward −Z, up Y, no leaf bones. Mesh `<key>_Body`, material `<key>_Mat` |
| In Unity | `OctagonArtImport` imports the models as Humanoid (Mixamo `mixamorig:` rig, 28 bones). `OctagonArtPipeline` makes URP Lit materials and prefabs in `Resources/Octagon/Characters/` |

> **Build 015:** `clepto` and `tp` are now the owner's rebuilt Meshy models with finger bones (Build 015 below). The other keys are still the Babylon models; since the commit after the merge, Unity gives each of them 30 finger bones as it imports them, copied from the rebuilt Clepto's hands (`OctagonArtPipeline.GiveFingers`, written in their `.fbx.meta`). The model files are unchanged and nothing new is drawn: the bones only move the gloves.

The Babylon repository is public and already contains these models. They are likenesses of real people (Clepto, TP, the Kenny brothers, Hayden Smith, Joseph Hayden, Blake Bennett, James Sargent, Justus Hornbuckle, Courtney). **Get each person's written permission before any public store release.** Clepto's beanie, beard, blonde-ended locs and tattoos are his identity and are kept as modelled.

## Animations — `Assets/TBC/Octagon/Art/Animations/`
45 Mixamo FBX downloads from the owner's `Downloads` folder, renamed (for example `Lead Jab (1).fbx` → `Lead_Jab.fbx`, `Illegal Knee.fbx` → `Clinch_Knee.fbx`). The 35 clips used by the owner's earlier Unity attempt (the local `OctagonClash` folder) were checked by SHA-1 against these downloads. Unity imports each one as Humanoid with a mirrored copy (`_M`).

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

## Build 007 — arena, cage, roster photos and shorts masks
| Asset | Source |
|---|---|
| `Resources/Octagon/Venue/arena.fbx` and `arena_*` textures | **The owner's Meshy AI model**, sent on 2026-12-18: `Meshy_AI_MMA_Arena_with_Walkout_Ramps_20261218_image-to-3d-texture.glb` (161.6 MB, SHA-1 `8150a2d51006…`). `Tools/venue_glb_to_fbx.py` (Blender 4.2) scales it 12×, turns it 180° so the ramps are behind the cage, removes the faces hidden under the stage and decimates it from 4.2 million to 150,000 triangles. `Tools/venue_textures.py` extracts its maps (albedo 2048, normal, metallic/smoothness and a new emission map at 1024). |
| UFC logos on the arena texture | The model was generated from a photo of a UFC event and carried its logos. **All of them are painted out.** Seven are replaced with the owner's Motor City MMA board art (`UI/board.png`); three that were cut by UV seams or only partly visible are erased. The game contains no UFC marks. |
| `Resources/Octagon/Venue/cage.fbx` and `cage_*` textures | **The owner's Meshy AI model**, sent on 2026-12-18: `Motor_City_MMA_Cage.glb` (63.2 MB, SHA-1 `ab6e93d9533b…`). Scaled so its rail line is the game's fence line (5.81×), turned 22.5° to match the simulation's octagon, its own mat and the ends of its net removed (the game's mat with the owner's canvas and the game's chain-link show instead), decimated from 1.3 million to 70,000 triangles. |
| `Art/Animations/Walk_Forward.fbx` | The "Walking" action of **the owner's Meshy model of Clepto**, `Meshy_AI_Cash_Out_Champion_20261212_animate (1).glb` (13.3 MB, SHA-1 `5afcdb7d8292…`), from the owner's `Downloads` folder. `Tools/meshy_clip_to_fbx.py` (Blender 4.2) exports the 28-bone armature and that one action on a T-pose rest, without the mesh. Used for the walkouts and the ring card girl. |
| `arena_Mat.mat`, `cage_Mat.mat` | URP Lit materials made by **Octagon Clash > Set Up Venue Import** (`Editor/OctagonVenueImport.cs`). |
| `Resources/Octagon/UI/Portraits/<key>.png` for tp, ben, joseph, shane, justus, blake, james, hayden | **The owner's photos of the roster**, sent on 2026-12-18. `Tools/photo_cards.py` crops head to waist at 4:5 (400×500) with feathered edges. They replace the Babylon renders; the old portraits are in this repository's history. Of the two photos of Ben, the one with the Motor City belt is used: the other shows a UFC belt. |
| `Resources/Octagon/UI/Poses/<key>.png` (same 8 fighters) | The same photos, whole, 960 px tall with feathered edges (`Tools/photo_cards.py`). Shown on the tale of the tape and the versus screen. |
| `Resources/Octagon/UI/Poses/<key>.png` for clepto, chris, cf_ath, cf_fem, cf_heavy, cf_lean, cf_mid | Generated: the game's own 3D models in the fight stance, rendered and cut out by `Runtime/Presentation/PortraitBooth.cs` (the `poses` lab). Placeholders until there are photos. |
| `Resources/Octagon/ShortsMasks/<body>.png` (cf_ath, cf_fem, cf_heavy, cf_lean, cf_mid) | Generated: baked in Blender 4.2 by `Tools/shorts_mask.py` from each created-fighter body's own FBX and albedo (shorts fabric, side stripe, waistband and hem). |
| `Resources/Octagon/ScalpMaps/<body>.png` and `<body>_shape.txt` (same 5 bodies) | Generated: baked in Blender 4.2 by `Tools/scalp_map.py` from the same FBX and albedo files (which spot of the scalp each texel is, and the shape of the skull). |
| `Art/Fighters/<body>/<body>_albedo.png`, `_normal.png`, `_metal_smooth.png` (the roster, the 5 created-fighter bodies and the ring card girl) | The Babylon models' own textures with their island edges mended in Blender 4.2 by `Tools/mend_seams.py`. Nothing is added; the originals are in this repository's history. |
| `Resources/Octagon/UI/Cards/card_2.png` … `card_5.png` | Generated: the ring card girl's round cards, drawn by `Tools/round_cards.py` with the game's Anton font. |
| Hair (10 styles) and the pictures of created fighters | Generated in code at runtime by `Runtime/Presentation/FighterHair.cs` and `PortraitBooth.cs`. No hair assets. |

**Permissions to confirm before any public store release:**
- **Meshy licence (arena, cage and the walk).** Meshy's terms depend on the plan the models were made on ([Meshy pricing](https://meshy.ai/pricing), [Meshy docs: pricing and credits](https://docs.meshy.ai/en/webapp/pricing), read 2026-12-18). On the free plan the output is licensed CC BY 4.0: commercial use is allowed with credit to Meshy. On a paid plan the licence is private and the owner owns the output. Neither page says whether models made on the free plan change licence after an upgrade. Confirm which plan was used; if it was the free plan, add a Meshy credit to the game's credits.
- **Likenesses.** The roster photos are real people, like the models before them. Get each person's written permission before any public store release (see Build 003 above). This repository is public, so the photos can be downloaded from it.

## Build 009 — gloves, arena pictures, crowd and skin sheen
| Asset | Source |
|---|---|
| `Resources/Octagon/Gloves/mma_glove.bytes`, `mma_glove_albedo.png`, `mma_glove_normal.png`, `mma_glove_metal_smooth.png` | **The owner's Meshy AI model** of a black MMA glove with a red wrap, given for the game on 2026-12-21: `black_mma_glove_red_t.glb` (71.1 MB, SHA-1 `fbff102ccb20…`). `Tools/fit_owner_glove.py` (Blender 4.2) bends its open hand into a fist, bakes it onto a low-poly copy (about 5,800 triangles, 1024 textures), cuts it into hand and cuff, adds the bare fingers and turns the wrap grey so the game can tint it. The owner's other three gloves (`black_mma_glove_blue_.glb`, `red_mma_glove.glb`, `blue_mma_glove.glb`) were looked at and not used: the red-wrapped black one is the one in the reference picture, and the game tints its wrap red or blue. Build 008's `Tools/make_mma_glove.py` glove is in this repository's history. |
| `Resources/Octagon/Arena/people.png` | Generated: 48 spectators, each calm and cheering, rendered in Blender 4.2 by `Tools/make_crowd.py` from the game's own create-a-fighter bodies (`Art/Fighters/cf_*`) with clothes, hair and caps made in the script. No downloads and nobody real. |
| `Resources/Octagon/Arena/bowl.png` | Generated: the painted stands behind the crowd (two decks, aisles, tunnels, the LED ribbon with MOTOR CITY MMA, OCTAGON CLASH and McMORRAN ARENA, trusses and lamps), drawn by `Tools/make_bowl.py` (Pillow) with the people from `people.png`. |
| `Resources/Octagon/Arena/canvas_wear.png` | Generated: dirt, scuffs, foot marks and stains on the canvas, drawn by `Tools/make_canvas_wear.py` (Pillow). Multiplied into the owner's canvas art at runtime; the canvas art is unchanged. |
| `Art/Fighters/<key>/<key>_metal_smooth.png` (all 15) | The Build 007 maps with a sweat sheen on the skin texels only, by `Tools/skin_sheen.py` (Pillow). Hair, shorts, cap and tape keep their finish. The plain maps are in this repository's history. |
| Clepto's "Cash" and "Out" glove lettering | Removed at the owner's request ("Forget the Clepto cash out patches"). His portrait and pose photos are the owner's own pictures and still show his gloves as they are in the photo. |

## Build 010 — the fighter hands
| Asset | Source |
|---|---|
| `Resources/Octagon/Gloves/mma_hands.bytes`, `mma_hands_albedo.png`, `mma_hands_normal.png`, `mma_hands_metal_smooth.png` | **The owner's glove model** (Build 009 above, `black_mma_glove_red_t.glb`), this time left open as it was modelled: `Tools/hands/glove_leather.py` (Blender 4.2) makes the low-poly leather and bakes its maps, and `Tools/hands/hand_rig.py` (numpy, with Blender's Python) adds the bare hand inside it (fingers, thumb, the skin between the fingers, nails; made in the script, nothing downloaded), a skeleton of 16 bones, nine hand poses and the corrective shapes. The leather is skinned to the same bones, so the finger loops, the knuckle pad and the thumb sleeve bend with the fingers. |
| `Editor/Build009Glove/mma_glove*` | Build 009's rigid glove, moved out of `Resources`: the game no longer ships it. The Editor keeps it for the before pictures of the hand lab. |

## Build 014 — the officials, the stance pictures and the share art
| Asset | Source |
|---|---|
| `Resources/Octagon/Gloves/bare_hands.bytes` | Generated: the officials' gloved hands ("black plastic gloves with fingers", the owner's words). `Tools/hands/bare_hand.py` (numpy, with Blender's Python) keeps the Build 010 hand's fingers, thumb, nails, bones and poses exactly (Build 010 above) and models what the owner's glove covered (the palm, the back of the hand and the ball of the thumb) in the script, with a rolled cuff. Drawn in black nitrile by the game. No outside assets. |
| `Resources/Octagon/Officials/referee_back.png`, `doctor_back.png` | Generated: the REFEREE and DOCTOR lettering across the officials' backs, drawn by `Tools/officials_print.py` (Pillow) in the game's display font (Anton, SIL Open Font License). |
| The referee and the ringside doctor | The game's own create-a-fighter bodies (the heavy one and the lean one, Build 003), dressed in code at runtime by `Runtime/Presentation/OfficialOutfit.cs` (the shirt, trousers and shoes are cut from the body's own mesh). Their animation is the owner's clips. No new models. |
| `Resources/Octagon/UI/Poses/cf_ath.png`, `cf_fem.png`, `cf_heavy.png`, `cf_lean.png`, `cf_mid.png` | Generated: rendered again by `PortraitBooth.cs` (the `poses` lab) with the Build 010 fists and gloves in place of the old block hands. **The roster's pictures (tp, ben, joseph, shane, justus, blake, james, hayden and Clepto's) are the owner's photos and were not changed.** |
| The SHARE clip and KO poster titles | Drawn in code at runtime by `Runtime/Presentation/ShareArt.cs` with the game's fonts (Anton, Barlow Condensed) and **the owner's Motor City MMA badge** (`Resources/Octagon/UI/badge.png`, Build 003). Nothing new is stored; the clip and the poster are made on the phone and shared only when the player chooses to. |
| `Resources/Octagon/Voice/` (empty for now) | For the owner's own recordings of the announcer and referee lines in `Docs/Announcer-Script.md`. The words are written for this game. |

## Build 015 — the owner's rebuilt Clepto and TP, and their animations
| Asset | Source |
|---|---|
| `Art/Fighters/clepto/clepto.fbx`, `clepto_albedo.png`, `clepto_normal.png`, `clepto_metal_smooth.png` | **The owner's new Meshy model of Clepto**, sent on 2026-12-22: `updated mma clepto with animations.zip` (206.5 MB, SHA-1 `24bdf2e1b1fe…`). It holds `base.fbx` (44.7 MB: the body on a 59-bone skeleton with three bones in every finger and thumb, bound in an A-pose, and the owner's animations as takes), two other exports of the same body and its textures (diffuse, normal, roughness, metallic). `Tools/meshy_rig_to_fbx.py model` (Blender 5.2) takes `base.fbx` and the four textures: it reduces the body from about 1 million triangles to 40,000, bakes the full body's detail into the new normal map, moves the rest pose to the T-pose Unity's humanoid avatar reads, and writes the maps at 2048 (metal/smoothness from the metallic and roughness maps). `Tools/skin_sheen.py` gives the skin its sheen as in Build 009. The zip and its files are not committed. The Build 003 model it replaces is in this repository's history. |
| `Art/Fighters/tp/tp.fbx` and its three maps | **The owner's new Meshy model of Tony "TP" Phillips**, sent on 2026-12-22: `updated to mma.zip` (213.8 MB, SHA-1 `0dffb1c1e589…`), the same kind of export (`base.fbx` 48.2 MB). The same steps, from about 1.2 million triangles to 40,000. |
| 15 clips in `Art/Animations/`: `Downed_Roll`, `Duck_Under`, `Flying_Knee`, `Head_Hit__2`, `Idle_Casual`, `Idle_Gesture`, `Roundhouse_Kick__2`, `Step_Punch`, `Victory__2`, `Walk_Stride` (from Clepto's `base.fbx`) and `Kip_Up`, `Ready_Stance`, `Jumping_Head_Kick`, `Roundhouse_Kick__spin`, `Shadow_Punch` (from TP's) | **The owner's animations**, the takes in the two `base.fbx` files, named for the game. `Tools/meshy_rig_to_fbx.py takes` writes each one as an armature-only FBX on the same T-pose rest, with the motion unchanged (worst joint error read back: 0.0 mm), except where the game moves the fighter itself: `Walk_Stride` is put on the spot (it walked 1.7 m), `Roundhouse_Kick__2` and `Roundhouse_Kick__spin` keep the hips over their spot (they lunged 0.46 and 0.61 m), and `Flying_Knee` keeps the hips where they start, height and all (it leapt 2 m forward: the game makes the leap). |

## Build 016 — recorded hit sounds

- `Assets/TBC/Octagon/Resources/Octagon/Audio/Hits/*.ogg` (25 files, 188 KB, in LFS): Kenney, "Impact Sounds" 1.0, CC0 1.0
  (public domain), downloaded from https://kenney.nl/assets/impact-sounds on 2026-12-29 with the owner's permission. Unchanged.
  Credited in CREDITS.txt. No other binary assets were added in Build 016 (the skin tones, the knockout physics and the tutorial are code).

## Not used
- `E:\UNITY GAMES\TBC-Legacy-Staging\Unleashed` GLBs, `Downloads\Clepto07` and `Clepto_Rig0x`. These belong to the Unleashed project (Clepto in street clothes), not Octagon Clash.
