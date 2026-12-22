# Phase 1 prep: what to record and gather (written with Build 014)

Phase 1 of the roadmap is "console feel": **015 Motion & Impact**, **016 Fight IQ** and **017 The Arena Comes Alive**. The roadmap is still a proposal, so nothing below is started. This is the list of what only you can make or decide, so it's ready when those builds begin. Build 016 needs nothing from you.

## 1. Your voice (for Build 017, usable now)
Everything to say is in `Docs/Announcer-Script.md`: 40 lines, 14 names, and how to record them. The game already plays any recording you drop into `Assets/TBC/Octagon/Resources/Octagon/Voice/`, so you can record a few lines, hear them in a fight and adjust your delivery before doing the rest.

## 2. Motion capture (for Build 015)
The game has 46 animations today (your FBX clips: punches, kicks, blocks, steps, clinch, takedown, knockdown, knockout, getting up). What makes fights look "console" is mostly **how fighters get hit and fall**, and that is where it is thinnest: one head hit, one body hit, two knockdowns and one knockout. The game will blend these with physics, but real motion is what sells it.

**Two ways to get it:**
- **Record it yourself.** Phone or camera based motion capture apps turn ordinary video into an animation (some need one phone, some several). You're a filmmaker, so this may suit you best. Anyone filmed needs to sign a release that lets the game use their motion.
- **Licensed packs.** Ready-made MMA and boxing animation packs exist; check that the licence allows a game you sell, and keep the receipt or licence page for `Docs/Art-Provenance.md`.

**How to deliver each move (either way):**
| Setting | Use |
|---|---|
| File | FBX, one move per file, named by the ID below (`HIT_HEAD_LEFT.fbx`) |
| Skeleton | Any standard humanoid rig (the game retargets it to every fighter) |
| Speed | 30 or 60 frames a second |
| Start and end | In the fight stance, facing forward, unless the move ends on the floor |
| Place | On the spot, unless the move really travels (a stumble, a fall); then keep the travel in the file |
| Stance | Orthodox (left foot forward) |

**Shot list, most important first:**
| ID | The move | Notes |
|---|---|---|
| HIT_HEAD_LEFT, HIT_HEAD_RIGHT | Head snapped to the side by a hook | Light and heavy take of each |
| HIT_HEAD_BACK | Head snapped back by a straight punch | Light and heavy |
| HIT_HEAD_UP | Chin lifted by an uppercut | |
| HIT_BODY_FOLD | Folds over a body punch, hands drop to the ribs | |
| HIT_LIVER_DROP | Delayed liver shot: one beat, then down to a knee | A second version of the one the game has |
| HIT_LEG_BUCKLE | Lead leg buckles from a leg kick, then steps back up | |
| LIMP_WALK | Walking forward and back on a hurt lead leg | Loop |
| ROCKED_STAGGER | Rocked: legs gone, stumbles back two or three steps | Two or three versions |
| STAGGER_TO_CAGE | Stumbles back into the fence and slumps against it | Needs a wall or a padded stand-in |
| KO_FACE_DOWN | Out cold, falls forward on the face | Use crash mats |
| KO_STIFF_BACK | Out cold, falls back stiff | Use crash mats |
| KO_SIDE_SPIN | Out cold, spins half round and drops sideways | |
| KNOCKDOWN_SIT | Dropped to the seat, hand down, still awake | Then GETUP_FROM_SIT |
| GETUP_FROM_SIT, GETUP_FROM_BACK | Getting up slowly, hurt | |
| CELEBRATE_CAGE | Climbs onto the fence and celebrates | Optional |

**Two-person moves (only if you have a partner and the app records two people):** clinch entry and break, double-leg takedown and the one taken down, a sprawl. These need both fighters in the same take.

## 3. Music and sound (for Build 017)
- **Walkout music:** a track per fighter, 60 to 90 seconds, that you made or hold a licence for (a game licence, not just a streaming one). WAV or OGG.
- **Impacts (optional):** punches on a heavy bag, kicks on pads, a body hitting a mat, recorded close and dry, several of each. The game has sounds already; your own recordings would make them unmistakably Octagon Clash.

## 4. Accounts (only for Phase 4, the store)
The Apple Developer Program (yearly fee) and the Google Play Console (one-time fee) are needed for TestFlight, Play testing and the store pages. Nothing in Phase 1 needs them.

## 5. Checks before anything goes public
Signed releases for everyone filmed or recorded; permission for the roster's likenesses (already listed in `Docs/Art-Provenance.md`); no UFC marks; and have the game's name checked, since the UFC brands its cage "the Octagon".
