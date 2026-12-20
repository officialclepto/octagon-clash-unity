# Research for Build 007: the wow factor

After the Build 006 phone test the owner asked for:
- better ground and pound and clinch fighting;
- blocking, slipping and countering;
- fighters circling each other;
- a better touch layout, with several layouts to choose from;
- hair and shorts in create-a-fighter.

They sent two concept images for the touch layout: a radial strike pad, and a layout customizer with presets.

The sources below were read for **design ideas and techniques**: control schemes, timing windows and what players say works on a phone. Reddit doesn't let automated tools read it, so the players' opinions come from the EA forums and from reviews. No code or assets from these games are used. Everything in Build 007 was written for this project, on the owner's own models.

## Console MMA and boxing games
| Source | What we learned |
|---|---|
| [EA: UFC 5 head movement](https://ea.com/games/ufc/ufc-5/tips-and-tricks/striking-defense/head-movement), [Realsport101: UFC 5 head movement](https://realsport101.com/article/ufc-5-how-to-use-head-movement) | Head movement has its own stick: lean left, right or back. A well-timed lean slips the punch and sets up a counter. Leaning costs stamina, so it can't be spammed. |
| [EA: UFC 6 gameplay deep dive](https://www.ea.com/games/ufc/news/ufc-6-gameplay-deep-dive) | A parry from a block timed just before the hit. Counters are rewarded more than trading. |
| [EA: UFC 5 ground and pound, offense](https://ea.com/games/ufc/ufc-5/tips-and-tricks/ground-offense/ground-pound-offense), [defense](https://ea.com/games/ufc/ufc-5/tips-and-tricks/ground-defense/ground-pound-defense) | Ground strikes come from a posture: the top fighter sits up, then punches or elbows down. Elbows hit harder but are slower. Body shots drain stamina. The bottom fighter covers the head or the body, and can strike or escape from guard. |
| [EA forums: chaining elbows in ground and pound](https://forums.ea.com/discussions/ufc-6-feedback-en/ea-ufc-3-had-better-ground-and-pound-flow-why-cant-we-chain-elbows-in-ufc-6/13885800) | Players want ground strikes to flow into each other rather than reset after every one. |
| [EA: Fight Night Champion controls](https://ea.com/news/controls-tutorial), [defensive tutorial](https://www.ea.com/en-gb/news/fight-night-champion-defensive-tutorial) | A block timed at the last moment is a parry. It leaves the attacker open for a short counter window, and a punch thrown inside that window does extra damage. |

## Mobile fighting games and touch controls
| Source | What we learned |
|---|---|
| [Vivid Games: Real Boxing 2 gameplay](https://support.vividgames.com/rb2/gameplay/103.html), [Pocket Gamer: Real Boxing 2 review](https://www.pocketgamer.com/real-boxing-2/review/) | Holding a punch charges a power shot. Directional dodges, and a block that turns into a parry when timed. |
| [Level Winner: UFC Mobile 2 guide](https://www.levelwinner.com/ea-sports-ufc-mobile-2-guide-tips-tricks-strategies/), [BlueStacks: UFC Mobile 2 tips](https://www.bluestacks.com/blog/game-guides/ea-sports-ufc-mobile-2/ufcmt-tips-tricks-en.html), [EA Answers: UFC Mobile tips](https://answers.ea.com/t5/UFC-Mobile/UFC-MOBILE-FEATURES-AND-GAMEPLAY-TIPS/m-p/5845140), [Gaming on Phone: UFC Mobile 2 review](https://gamingonphone.com/reviews/ufc-mobile-2-review-a-complete-revamp-results-in-an-utter-disappointment) | Players dislike swipe-only striking and large button grids that cover the fight. A small cluster of strike buttons, a block you can hold, and gestures for movement are what people ask for. |
| [Android Headlines: Boxing Star](https://www.androidheadlines.com/2018/07/boxing-star-brings-intuitive-sports-action-to-android.html) | Dodging and countering with big, simple touch targets. |
| [Apple HIG: game controls](https://developer.apple.com/design/human-interface-guidelines/game-controls) | Put controls where the thumbs rest, leave the middle of the screen for the game, make touch targets large, and let players move and resize controls. |
| [Bugnet: why virtual joysticks feel bad](https://bugnet.io/blog/how-to-fix-mobile-virtual-joystick-feeling-bad) | A floating stick that appears where the thumb lands, with a dead zone and a translucent base. |
| [Game Developer: Descenders touch controls](https://www.gamedeveloper.com/game-platforms/deep-dive-creating-the-touch-controls-for-descenders-on-mobile), [designing better touch controls](https://www.gamedeveloper.com/game-platforms/designing-better-controls-for-the-touchscreen-experience) | Test layouts on real hands. Offer presets and a customizer. Use haptics to confirm a press. |

## Applied in Build 007
- **Ground and pound** (UFC 5 ground pages):
  - closed guard and mount poses drawn on the owner's models;
  - the top fighter postures up and punches or elbows down onto the face or the body;
  - the bottom fighter covers, strikes off the back, bridges and sweeps.
- **Clinch:** collar tie with both hands behind the head, the fighter in control upright and the held fighter bent over, head against the other's chest, knees, elbows and short punches both ways, and the press against the fence.
- **Parry and counter** (Fight Night Champion and UFC 6):
  - a block pressed just before the punch lands parries it and opens a counter window;
  - the punch buttons glow gold while the window is open.
- **Directional slip** (UFC head movement, Real Boxing 2 dodges):
  - flick SLIP left or right to slip to that side, or down to pull straight back;
  - on a gamepad, the right stick does the same.
- **Power punches** (Real Boxing 2, and the owner's own 2D game):
  - hold a punch button to charge it; a ring fills round the button;
  - release to throw a slower, harder shot;
  - the CPU charges too, and punishes a fighter who charges in range.
- **Circling:** the CPU strafes at two speeds, so the fighters circle and switch sides during a fight.
- **Walkouts and the tale of the tape** (how fight broadcasts present them): a wide shot as the fighter comes out, a tracking shot leading them down the ramp, a lower third with the name and record, then both fighters side by side with their measurements. Every part can be skipped, because players skip walkouts after the first few fights.
- **The arena and cage** are the owner's own Meshy models; the UFC logos the arena model picked up from its source photo are replaced with the owner's Motor City MMA art.
- **Touch layouts:**
  - the owner's radial pad is the new default, STRIKE WHEEL; PRO ARC, SWIPE PAD and DIAMOND are the alternatives;
  - floating translucent stick (Bugnet);
  - the customizer from the owner's concept: drag, pinch to resize, size and opacity, grid snap, haptics, left-handed, reset, cancel and save.
- **Create a fighter:** 10 hair styles or a shaved head, 9 hair colours, and 10 shorts colours in 4 patterns. An existing career can change them too.
  - The hair is made of strands (stacked layers, modelled braids and cards) fitted to each body's measured skull.
  - The shorts are recoloured through masks baked from the owner's bodies.

## Asset Store packs the owner downloaded
These were read from the owner's local Asset Store cache (the file lists only; nothing was imported). Asset Store packages are under the Unity Asset Store EULA, so they are never committed to this public repository. If any are used later, they go in the git-ignored `Assets/TBC/Octagon/Art/Animations/Local/` folder.

| Pack | Contents | Use |
|---|---|---|
| Fighting Motions Vol1 | 43 FBX strike, block and hit clips on a humanoid rig | A candidate for later hit reactions. Build 007's strikes are built procedurally so they land on the opponent's body. |
| Brawler Animations - Free | 25 FBX brawling clips | Street-fight styling, not MMA technique; not used. |
| Human Basic Motions FREE | 121 FBX locomotion clips | A candidate for circling footwork in a later build. |
| Dead Bodies Sitting Lying Poses Mocap Pack | 31 lying and sitting poses | A candidate for knockout poses on the canvas; not used yet. |
| Pure Volumetric Fog (BK) | A URP renderer feature with compute shaders | Real volumetric light under the arena rig would look great, but the feature has to be added to the URP renderer asset, which is committed; a public clone without the pack would then fail to build. The game keeps its own light shafts. A candidate for the Quality preset, behind a check that the pack is present. |
| Camera Shake FX (LeastSquares) | Trauma-based camera shake scripts | The fight camera already shakes on hits, parries and knockdowns; not needed. |
| Blood splatter decal package (NorSat) | 8 blood decal materials and 7 prefabs | A candidate for cuts and blood on the canvas, if the owner wants blood in the game (it affects the age rating). |
| URP Dynamic Weather System (CreaTuMundo) | Rain, snow, lightning and a day cycle | For outdoor scenes; the fights are indoors. Not used. |
| FREE Health Armor UI System (SpeedTutor) | Battle-royale health and armour bars, an FPS controller | The broadcast HUD covers this; not used. |
| Demo City (Versatile Studio, mobile friendly) | A night city: 38 models, 51 prefabs, a demo scene | A candidate backdrop for a career street-fight or the menus. |
| Vintage Living Room 3D Game Pack (ZNS3D) | A furnished living room: 58 models, 58 prefabs, a demo scene | A candidate set for the career mode's Fight House scenes. |

## Candidates for later builds
- Ground transitions: half guard, side control and the back.
- Submissions with a struggle minigame.
- Using the Fighting Motions clips for hit reactions, and Human Basic Motions for footwork, from the local folder.
- More hair styles: braids and locs, with mesh cards.
