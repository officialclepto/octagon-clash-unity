# Research for Build 006: fight feel

The owner asked for better fighting after the first iPhone test, and to learn from other boxing and MMA games' code. These open-source projects were read for **techniques**. No code was copied: the Build 006 strike, glove and inertialization code was written for this project.

## Projects studied
| Project | Licence | What we learned |
|---|---|---|
| [Tishkos/BoxingGame](https://github.com/Tishkos/BoxingGame) (Unity) | MIT | Punches as fists driven onto a target, not clips that happen to pass near it. Strike timing measured per clip: quick inside shots peak early, committed shots late. Aim by turning the whole chain (chest, upper arm, forearm), with the aim axis measured from the wrist to the middle knuckle. An asymmetric ragdoll for hits: legs stay animated, the head is light, the torso and arms firm. The AI writes the same input struct as the player. Hold-to-load, release-to-throw power punches with a stamina cost. |
| [Drust26/Fight-Camp](https://github.com/Drust26/Fight-Camp) (browser MMA sim, TypeScript) | see repository | A pure fight engine with no rendering in it, and one intent interface shared by the player and the AI. A telegraph warning (head, body, legs, shot) that comes earlier for fighters with more fight IQ. Power-shot modifier; body guard and kick checks; a tactical pause; AI-vs-AI balance tests. |
| [justinbrianhwang/UFC-Game](https://github.com/justinbrianhwang/UFC-Game) | Apache 2.0 | Overall structure of an MMA game loop (stand-up, clinch, ground). |
| [ape1121/Unity-VR-Boxing](https://github.com/ape1121/Unity-VR-Boxing), [IrtazaDevs/Boxing-Arena---VR](https://github.com/IrtazaDevs/Boxing-Arena---VR) | see repositories | Hit detection from fist velocity and contact, and hit reactions scaled by the impact. |
| [acjoyner81/BoxingAI](https://github.com/acjoyner81/BoxingAI) | see repository | Opponent decision-making for boxing. |
| [batnom/Boxing-Mate](https://github.com/batnom/Boxing-Mate) | GPL | Read only, for ideas. Nothing from a GPL project is used here. |
| [lmtvinh/OctagonFighter](https://github.com/lmtvinh/OctagonFighter), [TheCheaterFromEstonia/mmagame3](https://github.com/TheCheaterFromEstonia/mmagame3) | see repositories | How other small MMA projects split striking, clinch and ground. |

**Inertialization:**
- David Bollo, *Inertialization: High-Performance Animation Transitions in Gears of War*, GDC 2018 ([GDC Vault 1025210](https://gdcvault.com/play/1025210));
- the [tinycosmos inertialization write-up](https://tinycosmos.github.io/2023/10/02/Inertialization);
- Unity's InertialBlend documentation.

## Applied in Build 006
- **Fists driven onto targets** (BoxingGame), done kinematically rather than with physics, so the simulation keeps deciding hits:
  - the body turns, the weight shifts and the arm chain aims;
  - the fist lands on the opponent's drawn chin or body.
- **Timing from the simulation's clock** (BoxingGame's measured strike times): windup, impact and recovery follow each move's startup, active and recovery frames, so hitstop and replays stay exact.
- **Stance kept:** no clip mirroring on the legs (our own diagnosis of the spinning left hand).
- **Inertialization** (Bollo): pose offsets decay with a cubic curve instead of cross-fades.
- **Gloved fists:** the owner's models have no finger bones, so the hand folds inside a glove instead.

## Candidates for later builds
- Fight Camp's telegraphs and fight-IQ-scheduled reaction windows for the CPU.
- BoxingGame's hold-to-load power punches.
- An asymmetric ragdoll for knockdowns.
- AI-vs-AI balance tests across the roster.
