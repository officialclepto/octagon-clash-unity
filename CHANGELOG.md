# Changes
## Build 019 — Overhaul 0.19.0 (preview branch `build-019/overhaul`, from Build 018 `e3b3c1d`)
A pass over how the game feels, sounds and plays after the owner's new skills: a sound mixer and comfort settings, a corner coach, feet that stay planted, a danger heartbeat, the teep, and a fairness audit of the roster. The plan is in `Builds/Plans/Build-019-overhaul-plan.md`. No new packages.

### Sound & comfort (`Presentation/PlayerComfort.cs`, Settings › SOUND & COMFORT)
- Four volumes, **MUSIC, HITS, CROWD, ANNOUNCER**, in steps of 100/75/50/25/off (heard as even steps). The music and the crowd duck under the announcer and come back slowly.
- **SCREEN SHAKE** full/low/off (the shake is now trauma: a big hit is not cut short by a small one after it), **FLASHES** reduced, **TEXT: LARGE** for the help, stats and tips, **TIPS** on/off.
- The career save keeps a backup of the last good save; a damaged save loads the backup.

### Feel
- **Danger:** low on health (30) or badly dazed (70) a heartbeat plays, the screen edge pulses red (it fits around the notch and the home bar) and the phone gives a light tap; it lets go only once you recover (36 health, daze 55).
- **Warm-up:** the title screen plays every fight effect once behind the title picture, so the first punch of the first fight doesn't hitch.
- **Feet:** the first step comes sooner and quicker. A planted foot now slides at most 1.8 cm on any fighter walking forward (Build 018: 3.9), almost nothing walking back. Soft footfalls on the canvas.

### Corner coach (`UI/CornerCoach.cs`, `UI/OctagonHudCoach.cs`)
- Watches for six ways a player gets stuck (eating head shots without defending, taken down twice, losing grip battles, stuck underneath, low kicks not checked, a round without a clinch) and gives one short tip, with the buttons of your own layout, once the action calms. Two a fight at most, each tip once per phone. Off in Settings, in training, in the first career fight and when the CPU plays both sides.

### The teep (`Combat/FightSim.cs`, `Presentation/AnimatedFighterRig.Teep.cs`)
- **Stick back + KICK:** the push kick. The lead knee comes up and the sole drives straight into the belly; it pushes him back to kicking range.
- Thrown into a **shot, a rush or a flying knee** it stops him dead ("TEEP STOPS HIM!") and stands him up for a moment. It never knocks anyone out.
- The CPU uses it to keep a pressure fighter off and to meet rushes and shots. It is in the pause menu's BIG SHOTS line.
- Posed in code (no clip): the weight on the rear foot, the upper body leaning back, the hips driving in when the belly is further than the leg; the sole lands within 1 cm of the skin on every fighter.

### The question mark kick (`Combat/FightSim.cs`, `Combat/MoveBook.cs`)
- **Feint, then KICK** (within half a second): it chambers like the body kick and turns over to the head. For the first 60% of the windup it reads as a body kick, to the eye and to the CPU, so a low guard doesn't stop it: against Normal and Hard CPUs it landed 47 times in 80, the plain head kick 19.
- The CPU sets it up with a feinted jab (kickers most); in the career it is learned in camp (Kicking 60). In the pause menu's BIG SHOTS line.

### Look and choices
- **CAMERA: CLOSE / NORMAL / WIDE** in Settings › SOUND & COMFORT. On a phone the fighters were small in the normal shot: CLOSE makes them about 9% bigger at 2 m apart (heads still under the health bars, feet in the picture); WIDE shows more of the cage.
- **The final round** is graded like a broadcast's championship rounds: a little more contrast, warmth and vignette, faded in over two seconds.
- **Each fighter has his own walkout taunt and win pose** (it was one taunt per corner and one win for everybody).
- **The corner between rounds** now also tells you about the teep (when he shoots or leaps) and the question mark kick (when he blocks everything).
- A teep that stops a rush freezes a moment longer, so the stop reads.

### Fixed
- **STAND & BANG went to the ground** (since Build 018): a punch at a man who was down jumped on him there too, and the CPU fights in that mode had takedowns and even a submission. In STAND & BANG he now gets up, and the "FINISH HIM" prompt doesn't show.
- **The corner coach's card** sat just under the combo counter ("2 HITS" covered its title) and had a small "TIPS: SETTINGS" line that the combo callouts could cover (both found by the robot); the card is 50 px lower and the line is gone.
- **The title belt** is fitted to the first win pose, so a champion with the belt on celebrates with that one.

### Fairness audit (`Docs/Balance/intent-019.json`, `Tools/balance/summary019.py`, `OctagonCI.RunBalance019`)
- CPU against CPU on the shipped rules, every roster pairing from both corners, 60 seeds each (4,320 fights per run), measured with the combat-balance-audit skill against targets written before the first run.
- **Hayden power .92 → 1.00:** he won 15% of his fights, now 22% (measured over 60 seeds of every lineup).
- **Muay Thai kick power 1.25 → 1.05:** the style won 66% of its fights (target 40–60%). With the teep added it was back at 65% at 1.12; at 1.05 it is 61% and Shane 64% (the tool can't yet say the last few points are settled: about 1,400 more fights would). Still open: Joseph 30%, and fighters of very different weights meet in exhibition (Hayden, a flyweight, against heavyweights).
- Left for the owner: decisions are rare (8% of fights) and knockouts common; that is a design choice, not changed here.

### Checks
- `OctagonCI.RunAll`: part 1 367 of 367, part 2 191 of 191, part 2 on a notched phone 191 of 191 (after the settings panel was fitted above the home bar).
- The Build 019 labs, all passing: `warm019`, `mixer019`, `feel019`, `feet019`, `coach019`, `comfort019`, `save019`, `danger019`, `teep019` (18), `qmark019` (10), `final019`, `camera019`.
- Every lab (RunLabs007 with no filter): 1,264 of 1,282. The failing ones were run again side by side with Build 018's code: the KO hands of Clepto and TP, the share of decisions, the side-knee pose, the referee's side of the cage and `iq016` fail there too; STAND & BANG is fixed (above); the pose and hold labs that failed in the long run pass when run alone, on both. New: with flash knockouts off, fewer fights go to the judges than with Build 009's rules (4 of 64 against 9), part of the low decision rate left to the owner.
- The robot (`Tools/robot/robot.py`) played the Windows build: 257 of 262. Two real finds, both fixed: the combo counter over the coach card, and (in an earlier run) the same card's small line under a callout. The other three: the highlights ran 36 s against its 35 s wait while other programs loaded the computer (up to 9.8 s stalls), and the two steps after it.

## Build 018 — Finish Him 0.18.0 (preview branch `build-018/finish-and-ground-school`, from Build 017 `48e63bd`)
The owner's Build 017 finding (nothing to do when the other man drops to a knee), a real tutorial for the ground, a different submission battle for each control style, the HD icons from the owner's Gemini pack and the living fight idle from Cascadeur. The plan is in `Builds/Plans/Build-018-plan.md`, the design in `Builds/Plans/Ground-School-and-Submissions.md`. No new packages.

### Finish a fighter who is down (`Combat/FightSim.Finish.cs`)
- A knockdown calls **HE'S DOWN! PUNCH OR GRAB TO FINISH HIM!** and the punch and GRAB buttons glow gold while he is in reach.
- A **punch** at a downed fighter in reach now jumps on him, as GRAB does.
- **Referee stoppage:** for 8 s after the pounce, 6 unanswered shots on the mat and the referee stops it (TKO). Covering up stops the count.

### Submissions: a battle for each control style (`Combat/FightSim.SubStyles.cs`, `UI/OctagonHudHold.cs`)
- **ROLL & LOCK** (Strike Wheel): roll the stick and keep the marker in the gold arc, which drifts and turns.
- **TIMING NEEDLE** (Pro Arc): as before, tap when the needle crosses the gold.
- **TRACE THE GRIP** (Swipe Pad): swipe the arrows in order; each path done is one arrow longer; a wrong swipe costs grip.
- **GRIP PRESSURE** (Diamond): hold BLOCK to keep the pressure in the green band and hit the button that lights up; too hard drains stamina.
- Escapes use the same battle from the bottom. **Settings › SUBMISSIONS** picks AUTO (the layout's own) or any of the four. The CPU plays the needle.

### Ground School (`Combat/FightSim.School.cs`, Training Camp)
- Eight lessons: getting there, the map, passing, staying on top, taking the back, submissions, bottom game, graduation. A partner who goes along with each lesson (bridges in the mount, puts easy holds on you in the bottom lesson), a short lesson panel, a line for each step, and progress kept. Opening Training before you know the holds starts here.
- **The position map** on the right of the screen while on the mat: BACK, MOUNT, SIDE, HALF GUARD, GUARD, with where you are lit (gold on top, red underneath) and the next rung with its button.
- **MOVES pages** in the pause menu: on top, underneath, submissions, getting there.

### Looks
- **HD icons:** the 15 button icons cut from the owner's Gemini HD pack (`Builds/UI-Pack-Gemini-HD`, owner-supplied art) into `Resources/Octagon/UI/Icons/HD` (256 px, in LFS). The old icons stay as the fallback.
- **The living fight idle:** the stance now loops on the owner's Cascadeur take `Fight_Idle_Live` (breathing, the weight moving), mirrored for southpaws. It is owner art, kept out of git in `Art/Animations/Local/` (copied from `Builds/Cascadeur/2-Exports/clips`); without it the game uses the Build 017 stance.

### Fixes
- **The knockout thud** (failing since Build 016): a knocked-out body that came to rest on an arm or against the fence lay above the 24 cm the landing waited for, and the mat sounded late or never. It also lands now when the fall stops near the mat (`Presentation/KoRagdoll.cs`).
- **Feet:** measured in the new `idle018` lab; with the Build 017 footwork a planted foot moves at most 3.9 cm a step walking forward and 0.2 cm walking back.
- **The glove in TP's shoulder** (failing since Build 015) and **the head kick in it:** the body model the fists and shins stop on had no trapezius above the shoulder joints, and the living idle raises the shoulders more. It has one now (`Presentation/AnimatedFighterRig.Kicks.cs`): the cross goes at most 4.7 cm in (it was 6.8), and the kicks stop on it.
- **The living idle under the ground poses:** the clinch and mat poses don't set the collarbones, so the idle's shrug stayed under them and a man on his back in the guard lay 3.7 cm up on his shoulder blades. They take the Build 017 stance's collarbones now.

### Labs
`finish018`, `grip018`, `griphud018`, `school018`, `schoolhud018`, `idle018`.

## Build 017 — Cage Wars 0.17.0 (preview branch `build-017/cage-wars`, from Build 016 `e6e4445`)
The fight up against the cage, and the feet the owner saw sliding. The plan, and what was looked at for assets and animation (the Fab grab-and-throw pack and its licence, Cascadeur), is in `Docs/Plan-Build017.md`. No new packages, no new art.

### Footwork (`Presentation/AnimatedFighterRig.Footwork.cs`)
- **The feet step instead of sliding.** Moving in the stance, each foot stays planted on the mat until it steps: short, quick shuffle steps, the lead foot first on the side you move to, a little lift, and a settle step when you stop. The stance is measured from each body's own idle (and its mirror for southpaws). Before, a planted foot slid at 1.2 m/s while the body moved; now it is 0.04 to 0.17 m/s depending on the body (`footwork017`).

### The cage rules (`Combat/FightSim.Cage.cs`)
- **Pinned on the fence:** a clinch walked to the fence pins the man there. The one in control can **lean** on him (MOVE toward him: drains stamina), throw the new **knee to the thigh** (LOW) and shoot a **double leg against the cage** (LEVEL + GRAB).
- **The ties:** over-under and double underhooks. The held man's GRAB **pummels** for an underhook. It goes in far more often while the other one's arms are busy with a strike. Winning both hooks takes the position; on the fence that is a **switch** that puts the other man's back on it.
- **Defence:** BLOCK in time on a cage shot is a **whizzer** that stuffs most of them. BREAK while moving sideways **circles off** the fence. Backed onto the fence in the open, SLIP to the side **pivots** along it and out (the button reads PIVOT).
- **Against the fence:** a shot that drives a man back into it lands more often (no room to sprawl back), and ground and pound hits harder with his head against it. Halfway up the fence the man on top can **take the back** (LEVEL + GRAB).
- **The CPU** ties up a man backed onto the fence, presses a trapped man harder, leans, shoots, whizzers, pummels inside, circles out and pivots out.
- HUD: button labels (THIGH KNEE, DOUBLE LEG, WHIZZER, PIVOT, TAKE BACK), status (PINNED HIM · OVER-UNDER, ON THE FENCE, BACKED UP) and hints.
- Data version 8 (the new knee).

### Bodies and the fence (`Presentation/FenceFlex.cs`, `Presentation/PoseSolver.Cage.cs`, `OctagonFightDirector.Cage.cs`)
- **The fence gives:** each side is a grid that bulges out behind a pinned back and shudders back when a body is driven into it (a tie-up on the fence, a switch, a takedown or a knockdown by it), with a chain-link rattle made in code, a small camera shake and the crowd.
- **Pinned poses:** the held man's back and hips flat on the chain-link, an underhook and an overhook (or both arms over a body lock), and when the double leg comes, a hand on the head and one back on the fence. The man in control locks his hands round the back, puts his head in the chest and leans in, then drops his level for the shot.
- **The back on the fence:** the turn into back control starts from where they were on the fence (he turns away and goes down to his hands and knees) instead of first lying him flat.

### The broadcast
- Pinned on the fence (or walking up it), the camera comes down low by the cage, side on.
- The crowd builds while a man is stuck there and reacts to slams, switches, pivots, whizzers and the back taken on the fence.
- Four announcer calls (`ANN_CAGE_PINNED`, `ANN_CAGE_SLAM`, `ANN_CAGE_REVERSAL`, `ANN_CAGE_BACK`), shown as text until recorded; their lines are in `Docs/Announcer-Script.md`.
- Highlights name cage slams, reversals on the fence and the back taken there.

### Labs
`footwork017`, `rules017`, `cage017`, `wall017`, `broadcast017`.

## Build 016 — Main Event 0.16.0 (preview branch `build-016/main-event`, from Build 015 `addd27c`)
One big build to play for a while: the owner's four fixes from the Build 015 phone test, the hits with weight, a tutorial, the recorded sound, a smarter CPU, the new moves, things to chase outside the career, and skin tones for the fighter you create. The scan the owner's Gemini prompt asked for, and what was taken from the two guides, is in `Docs/Research-Build016.md`. The rebuilt models wait for the owner, as asked.

### The four fixes
- **The face-off** stood the fighters too close together: they are now half a metre apart, nose to nose without touching (`OctagonFightDirector.FaceOff.cs`).
- **The knockdown call** is three original lines (`KnockdownCall`), and the announcer script's knockdown line is original too.
- **Ben** is a middleweight (185 lb), as on his card.
- **Career saves:** if the save is missing or broken, the career loads the copy written during the last save. Deleting a career deletes that copy too, and creating a career clears the other careers' highlight reels.

### Hits with weight (`Combat/FightSim.cs`, `Presentation/KoRagdoll.cs`, `Presentation/CrowdAudio.cs`)
- **A knockout falls for real:** the knocked-out fighter goes limp as a ragdoll with the body's own weight. The knees and elbows bend only the way they bend, the fall stops at the cage floor and fence, and the body comes to rest in about three seconds. The fall is recorded, so the KO replays and highlights show the same fall.
- **Feet:** a punch from planted feet lands 8 % harder, one thrown on the run 7 % softer.
- **ROCKED:** a badly hurt fighter is called out ("ROCKED!"), and the crowd comes up.
- **The leg is gone:** enough leg kicks take the leg away. The fighter stumbles, limps and slows, and it is called ("THE LEG IS GONE!").
- **The crowd** rises with a flurry: the fourth clean shot inside two seconds.

### FIRST NIGHT, the tutorial (`OctagonFightDirector.FirstNight.cs`)
- A new item on the main menu, lit gold until it has been finished once. A coach takes you through 15 steps, one thing at a time: move, the jab, a combo, body shots, kicks, a loaded punch, block, slip, counter, check a kick, sprawl, the clinch, a takedown, ground and pound, a submission. Then comes one real round against an easy opponent.
- Each step says what to press on the device in use (touch, keyboard or gamepad) and is ticked off by the fight's own events. The sparring partner helps: he holds still for the strikes, and throws the punches, straights and low kicks to defend, or shoots for the sprawl. He never finishes you: he lets go of any hold, and if he ends up on top he lets you back up ("BACK UP · TRY AGAIN"). In the knee step you have the dominant tie (with his, KICK is the guillotine). For the submission step, the coach passes his full guard for you, because there is no hold from inside it.

### Recorded sound (`Resources/Octagon/Audio/Hits/`, `Presentation/FightPresentation.cs`)
- 25 recorded impacts (Kenney's Impact Sounds, CC0, credited in `CREDITS.txt` and `Docs/Art-Provenance.md`). They play under the game's own synth sound on punches, heavy shots, body shots, blocks, checks, parries, knockdowns, knockouts and taps. They are kept in memory, in mono, so each plays the moment the punch lands (`Editor/OctagonArtPipeline.cs` still streams the crowd and the music).

### A smarter CPU (`AI/CpuBrain.FightIQ.cs`)
- **It learns your habits:** the opener you use most, how often you shoot, and how often you kick the leg. Once it has seen a habit it starts to read it: it slips or counters your favourite opener, sprawls earlier and checks more. A Hard CPU learns faster than an Easy one.
- **It has a plan for each round:** pressure, chop the leg, body work, take it down, counter, or balanced. The plan comes from the fight so far, and between rounds its corner says it out loud ("HIS PLAN: …").
- It backs off for real when its stamina is low, and finishes with the new moves (below).

### New moves (`Combat/CombatData.cs`, `Combat/FightSim.Holds.cs`, `Combat/MoveBook.cs`)
- **The calf kick:** LOW with LEVEL. It takes the leg faster than the low kick, and a check stops only half of them. The button says CALF KICK while LEVEL is held.
- **The spinning back kick:** KICK straight after a kick that missed.
- **The D'Arce choke:** a grappler's choke from the front headlock: hold LEVEL for the guillotine's spot.
- **The Brabo choke:** from top half guard with LEVEL.
- All four are in the career's MOVES list and taught in camp. Older saves get them, unlearned.

### Things to chase (`OctagonFightDirector.Chase.cs`, `UI/OctagonHudChase.cs`)
- **CHALLENGES** on the main menu:
  - **The daily challenge:** one fight a day, the same all day. Its two fighters, the rules (now and then KO MODE or STAND & BANG), the CPU's level and a goal come from the date: win, win by knockout, by submission, inside two rounds, without being knocked down, or on the cards. Days in a row make a streak.
  - **The Grand Prix:** eight fighters and three fights in a row, the last a five-round final for the belt. The other bouts are settled off screen, and one loss puts you out. NEXT BOUT goes straight on from the results.
  - **Trophies:** 30 things to do once, kept on the phone and told on the results screen when you earn them (TROPHY: …).
- **PHOTO MODE** in the pause menu: the fight stands still and one finger moves the camera round the fighters. Pinch (or the wheel, or the gamepad's triggers) comes closer. SNAP saves the picture and opens the share sheet (Save Image on the iPhone).

### Create-a-fighter skin tones (`Presentation/FighterLook.cs`, `Career/CareerEngine.cs`)
- A SKIN TONE row in the career's look page: LIGHT, OLIVE, TAN, BROWN, DARK BROWN and DEEP. It changes the whole body, the face and the glove's fingers. TAN and BROWN suit a Mexican fighter, DARK BROWN and DEEP an African American one. The created fighter keeps the tone in the career, the Hall of Fame and FIGHTER SELECT.

### Tests
- A new lab set, `Editor/OctagonCIBuild016.cs` (`-labMoves rules016, iq016, ragdoll016, firstnight016, chase016, skin016, photo016, sound016`).
- The face-off check (`faceoff014`) now expects the new gap.
- The robot (`Tools/robot/robot.py`) played the finished Windows build by touch: 255 checks passed, no T-poses or jumps. It found one bug the Editor tests had missed. The KO ragdoll's clean-up removed its bodies while their joints still held them ("Can't remove Rigidbody", 10 times in the career), so the bodies would have stayed on the bones for the next knockout. `KoRagdoll.Dispose` now removes the joints first and at once. `ragdoll016` now checks that nothing is left on the bones and nothing is refused (pass, 0 and 0).

## Build 015 — New Models 0.15.0 (preview branch `build-015/new-models`, from Build 014 `8551801`)
The owner is rebuilding the fighters' 3D models, starting with Clepto and Tony "TP" Phillips: new Meshy models with a full skeleton, finger bones included. The game's MMA gloves go on their hands and bend with the fingers, and the animations that came with the models are in the game.

### Added after the merge: finger bones for every body (`Editor/OctagonArtPipeline.cs`)
- With the merge into main the owner asked for the other twelve bodies to get hand bones: the roster's Ben, Shane, Hayden, Joseph, Blake, James and Justus, and the five create-a-fighter bodies (the referee and the doctor wear two of them).
- Each now carries the 30 finger bones of the rebuilt Clepto's hands, fitted to its own: laid along the forearm where the glove sat, and scaled so that the middle finger ends where the model's own hand did. Their gloves keep their place and size exactly (0.00° and 0.00 mm off) and bend with the animations' fingers, as Clepto's and TP's do: open and curling in the idles, relaxed in the walks, the game's own fists in the guard and the punches.
- Bones only: nothing is re-skinned, because the glove covers the hand, and the model files are unchanged. The pipeline (`GiveFingers`) writes the bones into each model's avatar in its `.fbx.meta`, and the importer adds them to the model before Unity builds the avatar (`OnPostprocessMeshHierarchy`). The 12 character prefabs were made again with them.
- Nothing else moves: in all 61 animations, on all 14 bodies, the wrists, the forearms, the gloves and where the hands are come out exactly as before (the new `handaxes015` lab, set beside a run made before the change with `Tools/compare_hand_axes.py`).
- The referee's and the doctor's nitrile gloves keep the hands the game poses for them.
- When a body's rebuilt model comes in, its old bone map is cleared as for Clepto and TP (`Docs/New-Models.md`), and Unity maps the new model's own fingers.
- **Verified on this commit:** the whole suite in batch mode on Unity 6000.7.0f1, 367 + 191 checks with and without the iPhone notch, all passing but the known cross; the labs that look at the bodies, the hands and the broadcast, drawn with the phone's render profile and the notch, 266 checks, all passing (35 more than before, for every body's finger bones and gloves); a second project copy importing the committed files as the owner's Unity will (the 12 bodies get their bones as they import, every avatar is valid, and what it makes again comes out identical); the robot playing the finished game by touch: 261 checks, no errors, no T-poses and no jumps. Its frame times don't count this time: other heavy programs were running on the PC (another project's Blender builds and a Python job), and the game froze for seconds in a different place in each of two runs. In the second run a 10-second freeze on a menu failed one timing check, and the drill that froze in the first run ran at its usual speed.

### The new Clepto and TP (`Art/Fighters/clepto`, `Art/Fighters/tp`, `Tools/meshy_rig_to_fbx.py`)
- The owner's new Meshy models (both sent on 2026-12-22) replace the Build 003 ones. `Tools/meshy_rig_to_fbx.py` (Blender 5.2) makes them phone-sized: from about 1 and 1.2 million triangles down to 40,000, the full body's detail baked into the normal map, Meshy's A-pose turned into the T-pose Unity's humanoid avatar reads, and maps at 2048 (fighter textures are now imported at up to 2048; the other fighters' maps are 1024 and stay so). The skin has its sheen as before (`Tools/skin_sheen.py`).
- Each has 59 bones: the body, the head and three in every finger and thumb. Unity maps all 30 finger bones. The models' `.meta` files keep their IDs, so the prefabs and saves still point at them.
- The gloves were fitted again: the cuff to the new wrists (Clepto 0.20, TP 0.18) and the glove's fingers in each fighter's skin colour, taken from the new textures.
- The numbers the game keeps for each body were measured again on the new ones: how they lie on their backs (a deeper seat in the new shorts), the kneecap and the belly in the clinch, the belt round the waist and the kick shape. Clepto's locs hang 7 cm behind his shoulder blades, so when he lies on his back, his back rests on the mat and the locs go into it.
- The middle of the new TP's head, where a glove or a shin stops, sits 2.5 cm further forward: his nose stood 6.2 cm out of the ball round his head, against 2.3 to 5.7 cm on the others (`Presentation/AnimatedFighterRig.Kicks.cs`).
- The face damage marks (Build 011) were found again on the new faces (`Look/FaceMarks.json`): the old Clepto's were up to 2.5 cm off his new face.
- The new TP wears his white glasses in the cage, and they are part of his face's mesh: the cuts and blood were painted across the frames and the swelling bent them. The face layer now leaves out what sits on a face but isn't skin (`FighterFace.KeepOut`, the list in `Look/FaceKeepOut.json`, found in the albedo by the `facemarks015` lab and only used while the model has the vertex count it was found on).

### Gloves that bend with the fingers (`Presentation/FighterGloves.cs`, `Presentation/FighterHandPose.cs`)
- On the rebuilt fighters the glove reads the model's finger bones: when an animation opens the hand, spreads or curls the fingers, the glove does the same.
- How much each hand follows the animation depends on what the fighter is doing: relaxed hands (the walks, the two idles, a win, a dazed fighter) all the way, a knocked-out hand 85%, an open hand 60%, a parry 30%. The guard, the punches, the grips in the clinch and on the ground and the submissions keep the game's own fists, so a punch always lands with a closed fist.
- Every clip of the game (61 now) plays on the new skeletons through the humanoid avatar, and 29 of them move the fingers: the new walk, idles, kip-up and kicks, and among the older ones the get-ups, knockdowns and knockouts, the takedowns, the taunts, the wave and the standing idle. Where the hands are relaxed or open the gloves follow them; the fight stances and punches keep their fists.
- The other twelve bodies follow the fingers too, since the commit after the merge (above).

### The new animations (`Art/Animations/`, `Presentation/AnimatedFighterRig.cs`, `Docs/Animation-Asset-List.md`)
Fifteen takes from the two models (ten from Clepto's, five from TP's):
- **A new walk** (`Walk_Stride`) for every walk: the walkouts, the strolls in the round break and before a decision, the officials and the ring card girl. It was put on the spot in Blender, so the game moves the walker as before.
- **Idles:** `Idle_Gesture` for the fighter shown alone on the career's pages (creating a fighter, the attributes, the look and FACE), `Idle_Casual` in the corner between rounds and after a decision.
- **The flying knee** has an animation of its own (it borrowed the standing knee's): the knee strikes at 0.27 s, the game makes the leap, and the legs come down for the landing.
- **Two more head kicks** (a roundhouse that steps in and a spinning one) take turns with the Mixamo one, and **a second head hit** with the first.
- **A kip-up** (`Kip_Up`): in about half the get-ups off the back, while the fighter has more than 35 health, they roll their legs over and spring up. The fight camera keeps their feet in the picture through it, as it does through a takedown (`FightPresentation.cs`: a foot touched the lower edge).
- In the project for later: a jumping head kick (`Jumping_Head_Kick`: it leaps on the spot, and from the range the game kicks at, its foot stopped up to 13 cm short of the head), a victory walk (`Victory__2`, 2.5 m out with a fist up and back), a roll back along the mat, a duck under a punch, a stepping punch, shadow boxing and a fight stance. `Docs/Animation-Asset-List.md` says why they wait.
- In the takes the game moves itself (the walk, two kicks, the flying knee) the travel was taken out in Blender and the clips are locked in Unity (`BakeTravel`), so the hips stay where the take has them. The roundhouse that steps in keeps 30 % of its 0.45 m step (`@flat30`): with none of it, its foot stopped 5 to 11 cm short of the head.

### For the next rebuilt fighters
- `Docs/New-Models.md`: what to send for each model, what is done to it, and how its gloves follow the fingers. `Tools/meshy_rig_to_fbx.py` does the model (`model`) and the takes (`takes`, with `@inplace`, `@flat`, `@flat30` and `@still`).

### Version
- 0.15.0 (15). The menus say Build 015, and phone builds go to `Builds/Build015/`.

### Phone builds (after the merge)
- **APK:** `Builds/Build015/OctagonClash-Build015-0.15.0.apk`, 127 MB, version 0.15.0 (15), arm64, Android 8.0 or later (target SDK 36), debug-signed; SHA-256 `0ffa1deb1d71e100bed870f4cee22cf238e43c50564d1c05c6d9a13cae6bdcd0`. The owner's blood splatters and SHARE's file provider are in it.
- **IPA:** `Builds/Build015/OctagonClash-Build015-0.15.0-unsigned.ipa`, unsigned, built on the first try from the iOS export of 831accf on a GitHub macOS runner (Xcode 26.3, iOS SDK 26.2), 136 MB, version 0.15.0 (15), iOS 16 or later; SHA-256 `5e9e749f7551ba28478d1b673b1a480efcd23b39f11a28ee2f01a44fe2237fe8`. Its Info.plist says why the game saves to Photos.
- Build 014's SHARE code for the iPhone (`OctagonShare.mm`) compiled there for the first time. Before the push it was syntax-checked on Windows with the Android NDK's clang and stand-ins for the Apple headers, with and without ARC (a copy with four planted mistakes failed all four).
- Neither has been installed on a phone yet.

### Not in this build
- Known: Clepto's cross on the new TP lands on his face, but the bottom of the glove goes 6.8 cm into his raised lead shoulder (the punch check allows 6 cm; from the fight camera his shoulder hides it). The game's model of a body has no trapezius above the shoulder joints, and TP's rises into that gap. Two quick fixes made it worse (lifting the glove over the model's shoulder: 7.5 cm; stopping it there: 10.7 cm, because the punch's line runs back across that shoulder). The real fix, a trapezius in every fighter's body model, needs the kicks and punches checked again on everyone, so it waits for the next build.

### Tests
- **New labs** (`Editor/OctagonCIBuild015.cs`):
  - `fingers015`: both rebuilt fighters are valid humanoids with all 30 finger bones mapped; their gloves read the finger bones and follow the fingers of the idle (curl from 11 to 38 degrees) and of the walk; in the guard the fists are the game's own. Since the commit after the merge: the other twelve bodies are valid humanoids with Clepto's 30 finger bones, their gloves where they sat at the same size, and Ben's and the created woman's follow the idle and the walk too. Close-ups of the hands from three sides, the bodies and the faces.
  - `clips015`: three head kicks and two head hits in the rotation, the flying knee's timing, the walk and the idles looping, the hips staying put in the takes whose travel was taken out (and the stepping roundhouse keeping 30 % of its step), which takes move the fingers, and films of the three head kicks and of the kip-up after a knockdown.
  - `facemarks015` (run once per rebuilt model): finds the face marks on the new faces and what on them isn't skin (TP's glasses), saves both and runs the Face Damage Tool's check.
  - `lying015`: the rebuilt fighters on their backs in the guard, under the mount and stopped, from both sides at the height of the mat.
  - `walk015`: each walk played straight on a model, with foot IK on and off: how fast the planted foot slides when the walker is moved at the walk's pace (by the lower toe and by contact), and the gait frame by frame.
  - `feet015`: each foot on the skin, standing and through the walk as the game plays it: the heel, the tip of the toes and the pitch in the middle of each step, and pictures of both feet from the side.
  - `takes015`: the kicks lab once for each take of the head kick (the lab's own fights only throw the take a fight's first kick gets).
  - `handaxes015`: every body's wrist, forearm and glove through every clip, five moments each, written to `Logs/OctagonCI/handaxes015.txt`; `Tools/compare_hand_axes.py` sets two runs side by side.
- **Older labs changed:** the `mat` and `ground012` labs allow for Clepto's locs under his back (7 cm, `LocsUnder015`), which they count as back because they are skinned to his chest.
- **Older tests changed:** the rig and skin-weight checks of Build 005 (no shorts on the arms, no hands on the thighs) read the bones through each model's humanoid map: they looked for Mixamo's names (`Spine1`, `LeftForeArm`) and skipped the rebuilt fighters, whose bones carry Unity's (`Chest`, `LeftLowerArm`).
- **Found and fixed by them:** the new takes gave Unity no rest pose it could read (a take has no mesh), so Unity built each one's avatar on its first frame: the arms in a T, but the legs as the take starts (the walk's swinging foot, a fight stance, a kick's chamber), and every leg then moved from that wrong start. The new walk's right foot never went flat: it came down on the heel with the toes 25 degrees up, on every fighter. The art pipeline now puts every take on the T-pose of the model it came with (`OctagonArtImport.RebuiltTakes`; found by the new `walk015` and `feet015` labs). Now both feet are flat in the middle of each step: pitch -1 to 2 degrees on Clepto, TP and Ben, the heel and the toes 0.3 to 1.0 cm over the mat.
- The hips of the flying knee and the two re-exported kicks slid 0.11 to 0.16 m, because Unity took the takes' travel out by the centre of mass; their travel is now locked into the pose.
- Feet that floated over the mat: since Build 007 the hips are lifted as far as the fight stance sinks into the mat, but the stance has bent knees. With the straight legs of a walk, the stand or an idle the feet couldn't reach back down: the owner's idles floated 2 to 5 cm on the rebuilt Clepto and TP, and the new walk up to 4.9 cm on Joseph, Blake and two created bodies, on which it stands a little high by itself. The walk, the stand and the two idles are now measured on every body when it loads, like the stance, and lift or lower the hips by their own sink (`AnimatedFighterRig.SinkOf`; found by `feet015` and the walkout check). Now every fighter walks out with the lower sole 0.0 to 1.9 cm over the mat (up to 4.9 before, 3.4 with the old walk), and Clepto and TP stand in their idles 0 to 1.2 cm over it (3 to 5.4 before).
- **Verified on the final code:** the whole suite in batch mode on Unity 6000.7.0f1, 367 + 191 checks, with and without the iPhone notch: all pass but one, Clepto's cross on TP (under "Not in this build"); this build's labs with the older labs that look at the bodies, the hands and the broadcast, drawn with the phone's render profile and the notch, 231 checks, all passing (`fingers015`, `clips015`, `takes015`, `lying015`, `walk015`, `feet015`, Build 011's `face011`, Build 012's `ground012`, Build 014's `officials014`, `faceoff014`, `doctor014`, `stop014`, `refwatch014` and `reel014`, and the `gloves`, `hands`, `holds`, `feet` and `mat` labs); `facemarks015` with `face011`, 93 checks, when the face marks and TP's glasses were found (nothing in a face has changed since); the robot played the finished game by touch in a project copy with nothing else running: 262 checks, no errors, no T-poses or jumps, through the walkouts and face-offs, a fight to the finish with the referee raising the winner's hand and HIGHLIGHTS, a title fight with a round break, a watched fight, the submission class, training, a career's first fight and five fights in a row; 15 frames over 70 ms, most of them as a screen comes up (the longest 535 ms, the results), against 158 in Build 014's run beside a compile.

## Build 014 — Fight Night Broadcast 0.14.0 (preview branch `build-014/fight-night`, from Build 013 `a512767`)
The last of the three builds in the plan the owner approved: a fight night that plays like a broadcast. The referee and a ringside doctor are characters of their own, every fight has a face-off and an "and the winner" with the hand raised, the highlights of every fight are kept, SHARE makes a vertical clip and a KO poster on iPhone and on Android, and the announcer's lines are ready for the owner's voice. As agreed, no APK or IPA was handed over: the owner decides on the phone test next.

### The referee (`Presentation/Official.cs`, `Presentation/OfficialOutfit.cs`, `OctagonFightDirector.Officials.cs`)
- A character of his own, never a fighter and never selectable: the heavy create-a-fighter body in a black shirt with REFEREE across the back, dark trousers and shoes, and black nitrile gloves with real fingers on the Build 010 hand rig.
- He keeps out of the way. During a round he stays on the far side of the fighters from the camera, about two metres off, and walks only when they have moved well away. At a camera cut he takes the new far side at once, unseen.
- He steps in for his moments: the face-off (his hands between them), the start (his hand between them, then away), a doctor's check (his arm up for the doctor), a stoppage (in between, waving it off) and the winner's hand raised.
- Not in the replays, the highlights or the clips.

### The ringside doctor (`Combat/FightSim.Doctor.cs`, `OctagonFightDirector.Officials.cs`)
- Only a deep cut (worst over an eye, with the blood running into it) or an eye swollen shut brings the doctor in: a few times in a hundred fights.
- **In a round:** the referee waits for a break in the action (both fighters standing and apart, nobody throwing), calls TIME and the clock stops. The doctor comes in from the fence, both gloved hands on the face, and then it is "FIGHT ON!" or "THE DOCTOR HAS SEEN ENOUGH!", a TKO by doctor stoppage (TKO · DOCTOR STOPPAGE).
- **Between rounds:** the doctor looks at a bad cut in the corner before the cutman works on it. The check waits until the fighter is in the corner facing the middle (at most 5 seconds), so the close-up sees the face, and the next round waits for the doctor. A stoppage there ends the fight at the end of the round just fought.
- A fighter is looked at again only when it has got worse. The verdict has dice of its own, so a fight without a check plays out as it did before.
- The doctor is the lean create-a-fighter body in navy with DOCTOR on the back and the same gloves, and is on screen only for the check.

### The face-off (`OctagonFightDirector.FaceOff.cs`)
- After the walkout of every fight (not in training) the two fighters stand nose to nose in the middle of the cage, upright and square, with the referee between them and his hands out. The broadcast cuts three times: a low two-shot that creeps in, then over each one's shoulder onto the other's face. Both lower thirds, the billing and the referee's words are on the screen.
- About five seconds. A tap goes to the fight, and SKIP in the walkout skips the face-off too.

### "And the winner" (`OctagonFightDirector.Verdict.cs`)
- Before the results panel covers the cage: a few seconds of the referee raising the winner's hand, close from the broadcast side, with the winner's lower third, how and when it was won, and the announcer's winner line. A tap or SKIP goes on. Not in training or for a draw. (Until now the hand was raised behind the results panel, where nobody saw it.)

### Highlights (`Presentation/HighlightReel.cs`, `OctagonFightDirector.Highlights.cs`)
- As the fight goes, the moments worth seeing again are kept from the replay: the finish, knockdowns, big counters, big shots and long combinations, takedowns, submission attempts and escapes, sweeps and cuts. Each is about four seconds, and overlapping moments are kept as one.
- **HIGHLIGHTS** on the results plays the best of them (when there are two or more): up to 30 seconds (20 to 30 in a fight with plenty) in the order they happened, with the finish last. Each moment has its own camera and goes slow on the moment itself, under a tag like "HIGHLIGHTS · 1 / 5 · ROUND 1 · 0:40 · KNOCKDOWN · LIVER HOOK", the time counted as the result's is (gone in the round). A tap goes to the next one, and BACK ends it.
- A career fight's reel is kept on the device (about 80 KB a fight) and plays again from the record book ("▶ press for the highlights").

### SHARE: a vertical clip and a KO poster, on iPhone and Android (`Presentation/KoClip.cs`, `Presentation/ShareArt.cs`, `OctagonFightDirector.Share.cs`, `Plugins/iOS/OctagonShare.mm`, `Plugins/Android/OctagonShare.androidlib`)
- After a KO, a TKO or a submission (not a decision, a doctor stoppage or training) the results offer **SHARE KO**, **SHARE TKO** or **SHARE SUB**. The replay of the finish runs again while a lens of its own films it upright (720 x 1280, 30 frames a second, about 12 seconds). It shoots from the broadcast camera's angle and stands back far enough that both fighters stay in the frame between the titles:
  - at the top, KNOCKOUT (or FLASH KO, TKO or SUBMISSION), then the blow, the round and the time;
  - at the bottom, the winner, "DEF." and the loser, and the Motor City MMA badge with OCTAGON CLASH.
  - "MAKING YOUR CLIP · 40%" shows how far it has got, and a tap stops it.
- **The KO poster** (1080 x 1920 PNG) is taken a moment after the blow lands: the badge, OCTAGON CLASH, the two fighters, the method in giant letters, the winner in gold, "DEF." and the details.
- Then the phone's own share sheet offers the clip and the poster together (Messages, Instagram, TikTok, Save Video and the rest). The results say "CLIP SHARED" on iPhone; Android only says when the sheet has opened.
- The phone writes the video itself: AVAssetWriter (H.264) on iPhone, MediaCodec and MediaMuxer on Android. On Android a private provider lends the two files only to the app the player picks, only for that share.
- This replaces Build 011's screen recording (ReplayKit, iPhone only): iOS no longer asks to record the screen, the HUD is never in the clip, and Android has SHARE too.
- If something fails, the results say why ("COULDN'T MAKE THE CLIP · ..."), and a half-made file is deleted. A new fight drops a clip still being finished, so its share sheet never comes up over the next fight.

### The announcer (`Presentation/Announcer.cs`, `OctagonFightDirector.Voice.cs`, `Docs/Announcer-Script.md`)
- Every line the announcer and the referee can say has an ID, listed with its words and how to say it in `Docs/Announcer-Script.md`, with each fighter's name. A recording dropped into `Resources/Octagon/Voice/` as `<ID>.wav` plays at its moment, and more takes (`_2`, `_3` and so on) are used in turn. Until a line is recorded the game shows its text, as before.
- The moments are:
  - the walkout: the main event or the title fight, each corner and their name;
  - the referee: his instructions at the face-off, and "FIGHT!" at every bell;
  - the rounds: each round, the final round, ten seconds left, the bell and the final bell;
  - the action: knockdowns, a fighter badly hurt, takedowns, holds and their escapes;
  - every kind of finish, the doctor's check and verdict, the verdict ("and new" or "and still" in a title fight, and a draw), and the highlights.
- The calls over the action never talk over another line. Nothing is said in training or behind the menu, and the mute button silences it all.

### Pictures
- The five create-a-fighter stance pictures (`cf_ath`, `cf_fem`, `cf_heavy`, `cf_lean`, `cf_mid`) were rendered again with the Build 010 fists and gloves, since they still had the old block hands. The roster's pictures are the owner's photos and are untouched.

### Version
- 0.14.0 (14). Career saves from Build 013 still load.

### Phase 1 prep
- `Docs/Phase1-Prep.md`: what only the owner can record or gather for Builds 015 to 017 (the voice, a motion capture shot list led by hit reactions and knockout falls, walkout music), and the checks before anything goes public.

### Not in this build
- No APK or IPA handed over: the owner decides whether the phone test comes before or after Phase 1.
- The iPhone's clip writer (`Plugins/iOS/OctagonShare.mm`) compiles only on a Mac, so its first compile is the next iOS build. Nothing in SHARE has run on a phone yet.
- No recordings: the announcer and the referee show their lines as text until the owner's recordings are dropped in.

### Tests
- **New labs** (`Editor/OctagonCIBuild014.cs`):
  - `officials014`: both officials made and dressed (shirt, trousers and shoes cut from the body, the REFEREE and DOCTOR lettering, black nitrile gloves with fingers); in a round the referee keeps 2 to 3 m from the fighters, beyond them from the camera.
  - `faceoff014`: nose to nose (heads 0.36 m apart, still 10 cm between them), the referee's hands out between them at the end and not between their faces in the two-shot, then the fight starts, with the referee's instructions asked for.
  - `doctor014`: TIME in a round (the clock stops, the doctor's hand 0.15 m from the face, then FIGHT ON and the round goes on); a check that stops it (a TKO by doctor stoppage for the other fighter, no knockout replay, the winner's hand raised); a check in the corner between rounds that waits for the fighter to turn round.
  - `stop014`: after a knockout the referee comes in and waves it off; on the verdict and behind the results he raises the winner's hand.
  - `refwatch014`: a minute of CPU against CPU with the referee drawn in every frame and never in the way (nearest a fighter 0.74 m).
  - `reel014`: a whole CPU fight's moments, a reel of 20 to 30 seconds with the finish last, played by HIGHLIGHTS (a tap goes on to the next moment) and back to the results, kept in about 80 KB and read back the same.
  - `share014`: SHARE after a KO, a TKO or a submission and not after a decision, a doctor stoppage or in training; the whole replay filmed upright (377 of 377 frames) with both fighters in the frame (0 points out in 62 looks) and the titles on every frame; the poster; the share sheet with both files; the failures (no encoder, a clip that breaks off, a phone that takes too long, a file the phone can't finish, a late answer about a clip given up on); the plugin settings, the Android manifest and Gradle file, the iPhone's Photos line.
  - `voice014`: every line and every roster name in the script; the walkout, the face-off, the bell, a knockout and the verdict asked for in order; each event of the fight; ten seconds; a hurt fighter called once; nothing in training; stand-in recordings played, takes in turn, names after their line, the calls over the action never over another line, and silence when muted.
  - `doctorodds014` and `faceprobe014` measure (how often the doctor comes, how close the face-off can be) without checks.
- **Older labs changed:** `rules011` measures the CPU going after a closing eye with the doctor kept out (an eye held shut now brings him in, and he ended those fights before the CPU had thrown much: 14 head shots instead of 209). `-labMoves nodoctor` turns the doctor off for a run.
- **Found and fixed by them:** the clip's lens saw the HUD; the overhead pass cut a shoulder; the Android library was imported only once (its folder needs its own `.meta`); a retired career's fighter was looked up as a recorded name; the referee's "Fight!" could cut the round call short; the results came back after SHARE with the camera still overhead; a late answer from the iPhone about a clip given up on could fail the next one. The robot found two more: the face-off kept the walkout camera's side, so the red corner could stand under the blue corner's card (it now starts with red on the left), and a highlight gave the time left on the clock while the result gives the time gone in the round.

- **Verified on the final code:** the whole suite in batch mode on Unity 6000.7.0f1, 367 + 191 checks on the final code, and with the iPhone notch before the last two fixes (as many as in Build 013: this build's tests are labs); this build's labs on the final code, drawn with the phone's render profile and the notch, 142 checks (`officials014`, `faceoff014`, `doctor014`, `stop014`, `refwatch014`, `reel014` and Build 011's `face011`), and `share014` (30), `voice014` (15) and `rules011` again after their last fixes; a test APK built in a project copy, with the SHARE library compiled by Gradle and its classes and file provider in the APK (not handed over); the robot played the finished game by touch in a project copy, 262 checks and no errors (before the face-off and highlight-clock fixes its pictures showed); the frame rate is not judged, as a compile ran beside the robot (158 frames over 70 ms, the longest 3.5 s in a round break).
- **An older lab that now asks too much:** Build 010's `flash` lab compares the rules with Build 009's and asks that fights still end in a submission at least half as often: 23 of 144 against the 25 it asks for. It is the same with the doctor off (his dice are his own), so it comes from an earlier build: the lab had not been run since Build 010. The balance is left as it is in this build.

## Build 013 — Career 2.0 0.13.0 (preview branch `build-013/career-2`, from Build 012 `778b11f`)
The second of the three builds in the plan the owner approved: the career remembers. The face heals over weeks, the flashy moves are learned in camp, a loss makes a rival, big fights get a press conference and a weigh-in, and every fight goes into a record book, with a Hall of Fame at the end. As agreed, no APK or IPA this time: the phone test comes after Build 014.

### Damage that lasts (`Career/CareerEngine.Wounds.cs`, `Combat/FightSim.Face.cs`, `Presentation/FighterFace.cs`)
- The face a fight leaves goes into the career. Swelling goes down a fifth a week (an eye swollen shut takes about four weeks). A cut is stitched and needs three to seven weeks to heal, the deeper the longer. Every cut leaves scar tissue.
- Fight before a cut has healed and a clean shot on it can open it again ("THE CUT OVER THE LEFT EYE REOPENS!"), up to 65% of the time for a hard shot. Scar tissue splits sooner: on heavy scar tissue a cut opens up to 2.5 times as often.
- A simulated fight leaves marks worked out from its result: worse after a loss, a knockout or a long fight, with a cut now and then (sooner on scar tissue).
- RECOVERY sessions heal the face a little faster. A swollen face lowers the rating used to simulate a fight.
- The week page has a **FACE** row ("4 WK TO HEAL" or "HEALED"). FACE shows the fighter close up with the swelling, the stitched cuts and the scars painted on, the weeks each mark needs, and the doctor's word on the next fight ("Your cut needs 3 more weeks: fight sooner and a clean shot can open it again").
- The fight starts with the marks the fighter brought into it, and the report after it has the doctor's lines.
- **How they look:** a cut still healing is painted as a dark seam with stitches across it in a red rim, scar tissue as a pale pink ridge (wider the heavier it is), and an eye swollen shut gets darker, puffed lids, in a fight too. From the FACE page's distance the swollen eye and the bruises read clearly; the stitches and scars are subtle.
- The face draws its dice from a second random stream, so the rest of a career plays out as it did before.

### Moves learned in camp (`Combat/MoveBook.cs`, `Career/CareerEngine.Moves.cs`, `Combat/FightSim*.cs`, `AI/CpuBrain.cs`)
- **Ten moves, levels 1 to 3:** the flying knee, the superman punch, the spinning back fist, the knee into the shot, the up-kick, and five holds (triangle, kimura, guillotine, americana, arm-triangle). The armbar from the mount and the rear-naked choke from the back are fundamentals: everyone knows them.
- Each needs a skill: KICKING 55 for the flying knee, PUNCHING 55 for the superman punch, HAND SPEED 55 for the spinning back fist, CLINCH 50 for the knee into the shot, GROUND 50 for the up-kick, SUBMISSIONS 50 to 60 for the holds, and 8 more for each level.
- **Who has not learned a move cannot throw it:** the button does what it did before the move was added (a plain kick, a plain hook), and SUB says "TRIANGLE NOT LEARNED".
- **A level changes the move:** level 1 hits at 0.88 of the power and puts the lights out 0.6 times as often; level 3 hits at 1.12 and 1.4 times as often. A hold's gold is 0.86 (level 1) or 1.14 (level 3) times as wide.
- **TRAIN > MOVES** lists them with the level, the progress to the next level and what each needs. A move opens its **LESSON**: PLAY THE LESSON (45 seconds against a partner, the move counted as thrown and landed, graded POOR to ELITE) or QUICK LESSON (simulated). A great played lesson is worth about twice a quick one. A lesson takes one of the week's sessions, and there are none in fight week.
- A new career knows its style's move at level 1: boxers the superman punch, Muay Thai the flying knee, wrestlers the guillotine, the others the spinning back fist.
- **Everybody else in the career has a set of their own,** from their style and their skills (a wrestler more holds, a Muay Thai fighter more knees), always the same for the same fighter. The fight night card shows their moves, and the CPU throws only those.
- Every fight outside the career is as before: everyone knows every move at level 2.
- MOVES is the first row of TRAIN, and ELITE CAMP moved into TRAIN after the sessions, so the week still fits on a phone.

### Rivals (`Career/CareerEngine.FightWeek.cs`, `Career/CareerEngine.cs`)
- A loss makes the winner your rival. Trash talk at a press conference or a callout event can too. The rivalry has a heat from 0 to 100.
- The rival calls you out in the news (about one week in five, more often when it is hot), which heats it up; quiet weeks cool it down.
- A fight with the rival is a main event, billed **THE REMATCH** (if you have met) or **GRUDGE MATCH**, and pays 1.25 to 1.65 times the purse, the hotter the rivalry the more.
- Beat the rival to settle it, with a jump in hype and followers. Lose again and it gets hotter.
- The fighter card shows the rival and the score between you ("1-1 · HEAT 64").

### Fight week of a big fight (`Career/CareerEngine.FightWeek.cs`, `OctagonFightDirector.CareerPages.cs`)
- A title fight, a fight with the rival, a five-round fight and the Fight House final are big fights. In their fight week FIGHT NIGHT goes through two pages first:
  - **The press conference:** the opponent says something that fits (a title, a rematch, a rival, a streak). SHOW RESPECT (+3 hype), TRASH TALK (+10 hype, more followers, makes them your rival or heats it up) or WALK OFF (+6 hype, a $1,000 fine). It sets how the opponent comes out: COMPOSED (less aggressive, more counters), FIRED UP (more aggressive and a little harder hitting, fewer counters) or RATTLED (hesitant, and tires sooner).
  - **The weigh-in:** both fighters on the scales. More than 0.8 kg over the limit misses weight (20% of the purse to the opponent, and less hype). No weight cut after the weigh-in.
- Then the fight night card, which shows the approach and the weigh-in.

### Records and the Hall of Fame (`Career/CareerEngine.Records.cs`, `Career/CareerHall.cs`)
- Every fight goes into the career's **RECORD BOOK** (from the standings page, and after retiring): the result, how and when, the opponent and their record, the billing, the purse and the strikes. The book has the career's records too: wins by knockout, submission and decision, title fights, defenses, the longest reign, the best win streak, the fastest finish, the most strikes landed and the cuts.
- A champion's title fight is billed **TITLE FIGHT · DEFENSE #n**. The division has a record for title defenses, held by a champion of old (an invented name, 4 to 7 defenses): break it for a news line and 40 more legacy.
- When a career is over it goes into the **HALL OF FAME** book on the device. It is inducted with 450 legacy, two titles, or a title and two defenses (first ballot with 900), with a line on the last screen. HALL OF FAME is on the career's first page once a career is in it, and after retiring.

### Smaller things
- A forfeited fight goes into the book at the time it was stopped (it said 0:00).
- "1 finish", not "1 finishes", in the record book and the Hall of Fame.

### Saves
- Career saves go to version 3. A save from Build 012 loads: it keeps the moves its skills allow, with a clean face and an empty record book, which says how many earlier fights are not in it.
- Version 0.13.0 (13); the menus say Build 013 and phone builds would go to `Builds/Build013/`.

### Not in this build
- An APK or IPA (after Build 014, as agreed). The referee and the doctor stay in `Docs/Backlog.md`.

### Tests
- **New in the suite** (with the career tests, `Editor/OctagonCIBuild013.cs`), 13 checks of the career rules:
  - the moves: each style's first move; the flying knee locked under KICKING 55 and learned in 3 quick lessons; a great played lesson worth about twice a quick one (84 against 39 XP); no lessons in fight week; everybody else's moves from their style and skills, the same every time and without a roll of the career's dice (28 of 28 know some; 10 holds for 6 wrestlers against 3 for 7 boxers); a Build 012 save loading as version 3 with the moves its skills allow and a record book that says its 9 earlier fights are not in it;
  - the face: a cut stitched for 5 weeks, the face healed after six with scar tissue left, RECOVERY speeding it up, the doctor's warning; marks after a simulated loss;
  - rivals: a loss makes one, 8 callouts in 30 weeks, THE REMATCH paying 73,500 instead of 50,000, and a win settles it;
  - fight week: a title fight's press conference (trash talk: hype +10, a rival, the opponent's aggression 0.55 to 0.74 and counters 0.45 to 0.32; respect and walking off too) and the weigh-in (once, no weight cut after it, a missed weight over the limit);
  - records: a title defense billed DEFENSE #8 breaking the division record of 7 (+40 legacy), the fight in the book, the reign kept after losing the belt, all of it saved; the Hall of Fame (a career goes in once, a small one is not inducted, a running one is not in it).
- **New labs:**
  - `rules013`: outside the career everyone has every move at level 2; in 8 CPU fights a fighter who has learned nothing throws none of the flashy moves and puts on none of the new holds (the opponent with them did 19 and 6); a lesson counts the move it teaches; in 8 fights (four starting with cuts not yet healed and scar tissue, four clean) the cuts opened again 14 times and scar tissue opened 14 cuts against 1 on the clean face; and a fighter from outside the career starts clean;
  - `career013`: the week keeps to 10 rows with FACE, and TRAIN starts with MOVES and has ELITE CAMP; MOVES and a played lesson, graded, back to MOVES; FACE with the marks on the fighter (and a clean face on CHANGE LOOK); a title fight through the press conference and the weigh-in to the fight night card, the fight starting with the marks and the opponent FIRED UP, the fight in the record book; the record book from the standings; a retired champion inducted into the Hall of Fame; a picture of each screen.
- **Verified on the final code:** the whole suite in batch mode on Unity 6000.7.0f1, 367 + 191 checks, with and without the iPhone notch (Build 012 had 354 + 191; the 13 new ones are this build's career rules); the labs `rules013`, `career013` and Build 011's `face011`, 99 checks drawn with the phone's render profile; the robot played the finished game by touch in a project copy, 251 checks and no errors, through TRAIN > MOVES (now on the first page), a move's lesson page, FACE and the record book (its fighter had no lesson it could take that week).
- **Frame rate not judged:** the PC was busy during the robot's run (334 frames over 70 ms, the longest 3.8 s in a replay). Build 012's code has shown from 10 to 269 such frames on this PC, and the suite's timing of 20 fight ticks (34 to 82 ms) is in the range of earlier builds (31 to 56 ms), so the frame rate is left for Build 014's phone pass.

## Build 012 — Ground Game 0.12.0 (preview branch `build-012/ground-game`, from Build 011 `4eb3a39`)
The first of the three builds in the plan the owner approved ("Approve, start 012"): the ground grows from the guard, the mount and the back to half guard and side control, with ways back to the feet, ground and pound that depends on the position, up-kicks and two new holds. As agreed, no APK or IPA this time: the phone test comes after Build 014.

### Half guard and side control (`Combat/FightSim.Ground.cs`, `Combat/FightSim.cs`)
- **PASS goes one step at a time:** guard, half guard, side control, mount. A pass costs stamina and can be stopped ("PASS BLOCKED"): 45% from the guard, 38% from half guard and 40% from side control, times the two fighters' ground skill, and more against a dazed or tired man.
- **From underneath:**
  - ESCAPE (SLIP), and pushing away with the stick, fill the escape bar: fastest in the guard, slower in half guard, side control and the mount (23 taps out from under the mount, 13 from half guard); when it is full he goes one step back: the mount to half guard ("ESCAPES TO HALF GUARD"), side control to the guard ("SHRIMPS BACK TO GUARD"), half guard to the full guard ("BACK TO FULL GUARD");
  - under side control GRAB is **SHRIMP**: a frame on the neck and a hip escape that fills much of the bar at once;
  - **SWEEP** works from half guard too, a little harder than from the guard; both end in the other one's guard.
- He passes to the side with more room, toward the middle of the cage.

### Getting up (`Combat/FightSim.Ground.cs`)
- **Up the fence:** in the guard, pushing away with the stick scoots him on his back toward the fence. With his back to it and the escape bar full he sits up against the cage, walks his feet in and slides up it in 1.5 seconds; at the top it is a clinch against the fence with the other one in control. On the way up the one on top can **DRAG DOWN** (GRAB) back into the guard; it gets harder the higher he is.
- **Technical stand-up in the open:** with the escape bar full and no fence behind him he posts a hand, lifts the hips, swings the leg through and stands up out of reach ("TECHNICAL STAND-UP"). For half a second the one still on his knees can grab a leg and drag him back down.
- **Standing over him:** the one on top can **STAND** (SLIP) up out of the guard, side control or the mount; the other one stays on his back with his feet up (ON BACK · FEET UP). From there KICK is the **UP-KICK**, GRAB or SLIP stands up, and after about three seconds he gets up by himself. The standing fighter can **DIVE IN** (GRAB) past the feet back into the guard.

### Strikes on the ground (`Combat/FightSim.Ground.cs`, `Combat/CombatData.cs`, `Resources/Octagon/CombatData.json`)
- **Ground and pound by position:** the same shot lands at 0.75 times its power from the guard, 0.9 from half guard, 1.12 from side control and 1.25 from the mount (1.05 from the back).
- **Knees to the body from side control:** LOW KICK drives a knee into the ribs (KNEE).
- **Up-kicks:** off his back at a standing man in reach. It meets the head of one who dives in, with a 10% chance of a flash knockout (a third of that on one who only leans in to punch); at one who just stands there it lands on the body.
- The combat data goes to version 6 with the two new moves (`ground_knee`, `up_kick`).

### Two new holds (`Combat/FightSim.Holds.cs`, `Presentation/PoseSolver.Holds.cs`)
- **Arm-triangle:** from side control with LEVEL held, or from half guard. His head and one arm are trapped together and squeezed from the side.
- **Americana:** from side control. His bent arm is pinned to the mat by his head and cranked.
- Both use the grip battle of Build 008. From underneath, half guard has the kimura.
- **The submission class teaches all seven holds:** armbar, rear-naked choke, americana, arm-triangle, triangle, kimura and guillotine, with new steps for PASS to side control and LEVEL for the arm-triangle.

### The poses (`Presentation/PoseSolver.Ground012.cs`, `Presentation/PoseSolver.Ground.cs`, `Presentation/PoseSolver.cs`)
- **Half guard:** the one underneath locks his legs round one of the top man's legs, an underhook on one side and a hand on the neck; the one on top kneels on the free leg, chest down, and rises to punch.
- **Side control:** chest to chest across him with a crossface and a hand at the far hip, or up on the knees with both hands posted; punches, elbows and knees, and the one underneath framing and flinching from the knees. The top man's knees stay planted and his hips level when he leans in to strike.
- **The wall-walk, the technical stand-up, on the back with the feet up, the up-kick and the dive** each have their own pose, and passes and escapes move from one position to the next in about half a second.
- Every position, strike and hold was filmed on every fighter of the roster and measured on the skin: knees and feet on the mat, nothing in it and no body through the other (see Tests).

### The CPU (`AI/CpuBrain.cs`)
- It passes one step at a time, shrimps and escapes, sweeps from half guard, scoots to the fence and walks up it, stands up in the open, drags a man back down, stands over a man on his back or dives in, up-kicks, knees from side control, and goes for the americana and the arm-triangle.
- In a roll (the submission class and the career's jiu-jitsu roll) the partner no longer throws knees and elbows in the clinch: it trips or pummels.

### Buttons and screens (`UI/OctagonHud.cs`, `UI/OctagonHudClass.cs`)
- The buttons say what they do in each new place: PASS, SWEEP, SHRIMP, ESCAPE, STAND, DRAG DOWN, DIVE IN, UP KICK, STAND UP and KNEE.
- The position is named on screen: HALF GUARD, SIDE CONTROL, UNDER SIDE CONTROL, AGAINST THE FENCE, WALKING UP, ON BACK · FEET UP.
- The help line at the bottom says what to do in each of them, on top and underneath, for touch, keyboard and gamepad: for example "HALF GUARD — TAP ARM TRIANGLE, OR PASS TO SIDE CONTROL", "UNDER SIDE CONTROL — TAP SHRIMP OR ESCAPE", "ON YOUR BACK — TAP UP KICK, OR STAND UP" and "HE IS GETTING UP — TAP DRAG DOWN!".
- The help on the pause screen names the americana and the arm-triangle and says the training camp has a class for all seven holds.
- The names under ROUND 1 fit between the touch buttons: in smaller letters when they must, then with the surnames alone, then without the names (they stand on the bars at the top anyway); they come in once ROUND 1 has landed. The robot found a title fight's two long names running under KICK (`UI/OctagonBroadcastHud.cs`).
- A flick on SLIP still steers the slip when a frame hitches while the finger moves (the window of 0.22 s counted the whole hitch).
- Version 0.12.0 (12); the menus say Build 012 and phone builds would go to `Builds/Build012/`.

### Not in this build
- An APK or IPA (after Build 014, as agreed). The referee and the doctor stay in `Docs/Backlog.md`.

### How fights go now (CPU against CPU, measured)
- In 32 CPU fights of the roster (114 minutes of fighting): 85 passes to half guard, 41 to side control and 21 to the mount; 88 ways back (6 escapes from the mount to half guard, 22 from half guard to the full guard, 12 shrimps from under side control) and 49 sweeps; 19 walks up the fence, 57 technical stand-ups and 16 drags back down; 49 times the one on top stood up over him, 17 up-kicks and 3 dives in; 31 knees to the body; 6 americanas and 20 arm-triangles tried. Nobody passes back and forth without end (no fight with over 40 passes).
- Those 32 fights ended in 8 knockouts, 2 TKOs, 10 submissions (5 with the new holds) and 7 decisions; 5 were still going when the lab stopped them at five minutes.
- The rules tests' 48 fights: 37 finishes (27 knockouts, 1 TKO, 9 submissions) and 11 to the judges (10 decisions, 1 draw); Build 011 had 44 finishes and 4 decisions. With ways back to the feet more fights go the distance.

### Tests
- **New labs:**
  - `rules012`: PASS one step at a time (half guard, side control, mount in 4 tries, each called on screen); side control kneels 0.46 m out from his chest facing across him, on the side with room; against a fresh fighter a pass goes 53% of the time from the guard, 48% from half guard and 61% from side control; 23 taps get him out from under the mount, 13 more from half guard, and 10 shrimps from under side control; with his head to the fence he walks up it in 11 taps into the clinch with his back on the fence, and GRAB drags him off it 46 times in 60 early against 21 half way up; after a technical stand-up GRAB drags him down 38 times in 59 in the half second and never after it; STAND on top leaves him on his back; an up-kick reaches a man standing in range (to the body) but not one two metres away, and into a dive it lands to the head every time (240 of 240) with 29 knockouts; GRAB at a man on his back dives into his guard, and a man left on his back is stood up by the referee; SUB on top is the americana from side control, the arm-triangle with LEVEL or from half guard, and both make him tap; the same punch hits 1.7, 2.0, 2.5 and 2.8 from the guard, half guard, side control and the mount; the knee from side control lands and costs him 9 stamina; the class has the seven holds;
  - `cpu012`: the CPU fights above;
  - `ground012`: every fighter of the roster (14 pairs) in half guard, half guard at rest and punching, side control, side control at rest and with an elbow and a knee, on the way up the fence, on the back with the feet up and the up-kick, measured on the skin;
  - `film012`: films of the pass ladder, the escapes, ground and pound from side control, the wall-walk, the technical stand-up and the drag, on the back with the feet up, the up-kick and the dive, the americana and the arm-triangle.
- The holds labs (`holds`, `holds_all`) and the submission class tests now cover seven holds; the robot's class run waits for seven.
- The suite's controls test reads the help line in half guard, side control, up the fence, on the back and standing over him, on top and underneath, in all four button layouts, right- and left-handed.
- The long-fight check of the suite knows that a man on his back may be in the middle of an up-kick.
- The suite checks the names under ROUND 1 against the buttons in all four layouts, right- and left-handed, at the normal and the biggest button size, all through the banner; with an iPhone's notch the swipe layout needed the shorter forms.
- The suite's flick test failed once on a busy PC: the Editor's frame before it had taken longer than the flick window (see the SLIP flick above).
- The robot tries a grip battle again when the CPU wins it: the armbar with SUB again from the mount, the choke from a new fight; and after a finish it waits for the results before it heads for the start screen. In two runs of this build TP won a battle against every one of the robot's taps on the gold (six cranking the armbar, five fighting the choke); Build 010's first run lost one too. The battle did not change this build: who gets to the gold first decides it, and the defender's taps count a little more.

## Build 011 — Damage & Share 0.11.0 (preview branch `build-011/damage-and-referee`, from Build 010 `61a2c39`)
After the owner's "what's the next big idea" and the Build 011 plan they approved: visible face damage that changes the fight, a cutman, the Face Damage Tool and a KO share button on the iPhone. The owner took the referee and the doctor out of this build (no referee for now, and the doctor "lets revisit in another build later"), and asked for no APK or IPA this time. The branch keeps the name it was given before that.

### The face takes damage (`Combat/FaceDamage.cs`, `Combat/FightSim.Face.cs`)
- **Six zones** (each eye, each cheek, the nose, the mouth) take damage from clean head shots, on the side the shot lands on: the orthodox jab and lead hook on the opponent's right side, the cross, the uppercut and the rear leg's head kick on the left (the other way round for a southpaw). Straight punches mark the nose most, hooks and kicks the cheek on their side, uppercuts the mouth and elbows the eye.
- **Redness, then bruising, then swelling.** The fresh redness of a shot fades over a few seconds; past a point an eye starts to close.
- **Cuts** open over the brows, on the bridge of the nose and under the eyes. Elbows cut most, then knees, kicks and hooks; a jab hardly ever does. A spot that has been hit often cuts more easily. A cut bleeds down the face while the fight goes on; a battered nose bleeds over the lip, and a split lip bleeds too.
- **It changes the fight:**
  - a closing eye, or blood running into it from a cut over it, makes a guard or a slip on that side fail more often: about a fifth of jabs get through a held guard on the side of a shut eye ("DIDN'T SEE IT!"), and the slips on that side reach less;
  - the CPU goes after a closing eye: more of its head shots, and of its combo follow-ups, land on that side;
  - nothing changes in a fight until a face first sees less (the same seed fights the same fight with and without faces until then).
- **The cutman** works between rounds: he wipes the blood away, closes the cuts part of the way (they bleed about half as fast) and brings a swollen eye, nose, cheek or lip down a little. When he had work to do, the round card's stats have a CUTMAN row in place of ACCURACY, with what he did for each corner (CUT CLOSED, EYE ICED, NOSE ICED, BLOOD WIPED).
- **Results:** a CUTS OPENED row.

### The face shows it (`Presentation/FighterFace.cs`, `Resources/Octagon/Look/FaceMarks.json`)
- Each fighter's face gets a layer drawn over it once it is marked: the face's own triangles a fifth of a millimetre out, with a texture of the marks multiplied over the skin and the shine of wet blood on top. Before the first mark nothing extra is drawn.
- Six swelling shapes (both eyes, both cheeks, the nose, the lip) push the face out where it is swollen, up to an eye shut.
- The marks: redness, bruising that turns purple-red, dark lids on a shutting eye, the cuts, and blood that runs down from them, narrows and fades. They fade out before the layer's edge, so the layer never shows as a patch.
- The eyes, nose, mouth and chin of all 15 bodies are set by hand in `FaceMarks.json`.
- A repaint allocates nothing, and a face is repainted only when it has changed, at most four times a second (the time it takes is in the verification below).
- The replay and the results show the marks of the fight.

### The Face Damage Tool (`Editor/FaceDamageWindow.cs`)
- **Octagon Clash > Face Damage Tool** (Editor only, no Play needed):
  - pick a fighter and a stage (Clean, Round 1, Round 2, Round 3, Beaten), or set each zone, cut and stream with a slider; **Cutman** treats the face as between rounds;
  - look from the front, three-quarter or the side, drag to turn and use the wheel to zoom;
  - move the eye, nose, mouth and chin marks (pick one, click on the face), mirror the eyes, and save them to `FaceMarks.json`;
  - **Validate all fighters** checks every body: the marks on the skin and in order, and the face layer reaching the eyes, the nose, the mouth and where cuts open.

### KO share on the iPhone (`Presentation/KoShare.cs`, `Plugins/iOS/OctagonShare.mm`, `Editor/OctagonIosBuild.cs`)
- After a knockout, TKO or submission the results have **SHARE KO** (SHARE TKO, SHARE SUB). It replays the finish without the buttons and the score, records it with ReplayKit and opens the iPhone's share sheet (Messages, Photos, Instagram...).
- iOS asks once whether the game may record the screen. If the answer is no, the results say so and how to allow it.
- The microphone is never recorded. Saving the clip to Photos needs a line in `Info.plist` saying why; `OctagonIosBuild` adds it to the exported Xcode project (as text, so it compiles and is tested on every platform).
- Not on Android or the PC in this build (the button isn't shown there).

### Build and pipeline
- Fighter models are imported readable (`OctagonArtPipeline`), so the face layer can copy the face: each fighter's mesh now also keeps a copy in memory.
- Two new material templates, `OctagonMultiply` and `OctagonWet`, so the face layer's shaders are in the build.
- `MaterialLibrary.Release`: a face hands its two materials back when the fight ends (the long-session test found two left behind for every face made).
- Version 0.11.0 (11); the menus say Build 011 and phone builds go to `Builds/Build011/`.

### Not in this build
- The referee and the doctor (in `Docs/Backlog.md` for a later build), damage carried from one career fight to the next, a vertical clip and sharing on Android.

### How fights go now (CPU against CPU, measured)
- In 72 CPU fights of the roster (3 rounds of 90 s, Normal and Hard): a face is marked in 82% of them, an eye swells in 54%, no eye is left nearly shut, and a cut opens in 50% (45 cuts). Without faces the same fights end in 58 knockouts or TKOs, 8 submissions and 6 decisions; with them in 61, 7 and 4.
- The rules tests' 48 fights: 44 finishes and 4 decisions (Build 010: 42 and 6).
- The CPU's head shots to the right side of the face go from 39% to 76% when the right eye is shut, those to the left from 61% to 79% when the left one is.
- Build 011's first rates marked faces two and a half times as fast and cut far more often: a cut in 88% of fights and an eye nearly shut in 63%. They were brought down to the numbers above.

### Tests
- **New labs:**
  - `-labMoves facedump`: every body's head as numbers, to find the eyes, the nose and the mouth (and that each fighter's mesh is readable);
  - `face011`: every fighter of the roster clean, in rounds 1 and 2 and beaten, from the front, three-quarter and the side; the swelling shapes, the colour at a shut eye and at the edge of the layer, the bleeding, the time and garbage of a repaint, and the Face Damage Tool's Validate all on all 15 bodies;
  - `rules011`: the side each shot marks, the zones, the cut odds, the guard and the slips of a shut eye, blood in the eye, the cutman, the bleeding, the CPU going after the eye, determinism, and the CPU fights above;
  - `share011`: SHARE after each kind of finish and not after a decision or in training, a screen with nothing of the HUD while iOS asks and in the clip, the results not counted twice, a refusal, a failure and no answer, the plugin's platform settings and the Info.plist line.
- **The long-session test** found the two materials of every face left behind after each fight (24 after three evenings); they are freed now.

## Build 010 — Knockouts & Hands 0.10.0 (preview branch `build-010/knockouts-and-hands`, from Build 009 `15e80ad`)
After the owner's hand screenshots and their hand overhaul brief, and their request for running knees, more combos, quicker knockouts "if you got an opponent just right", and uppercuts and knees from the clinch. The research behind it is in `Docs/Research-Build010.md`.

### The hands (`FighterGloves.cs`, `FighterHandPose.cs`, `Editor/HandPoseWindow.cs`, `Tools/hands`)
- **Why they looked wrong:**
  - none of the 14 fighter models has finger bones: each has Mixamo's 28 bones, the hand's only child is an end marker, and every hand vertex hangs on the one hand bone, so no clip or script could ever bend a finger;
  - Builds 006 to 009 hid the model's hand and drew a rigid glove. Build 009's glove had its fingers bent once in Blender (thin hooks with gaps, the thumb standing off like an extra finger), and it was 1.2 to 1.85 times the length of most models' own hands.
- **A real hand in the owner's glove:**
  - 16 bones (a root, three for each finger and the thumb), fingers with anatomical lengths that taper to the tips, the skin between the fingers, nails;
  - the owner's glove left open as it was modelled and skinned to the same bones: the finger loops ride on the fingers, the knuckle pad bends over the knuckles and the thumb sleeve turns with the thumb.
- **Nine hand poses:** relaxed, open, guard fist, striking fist, parry, clinch grip, grappling grip, submission grip and knocked-out.
  - In a fist the fingers are packed and the thumb lies across the index and middle fingers.
  - Each pose is built with volume-keeping skinning in the tool and carries a corrective shape, so the game draws exactly that shape.
  - Poses blend by quaternion, most of the way in about a quarter of a second.
- **One driver:** `FighterHandPose` poses the fingers from the fight state (guard, strike, parry, clinch, ground, hold, knocked out) after the Animator. The Animator has no finger bones, so nothing fights over them. Both hands cost 7 µs a frame on the PC and allocate nothing.
- **Sized to each fighter:** each hand is fitted to the model's own hand (Clepto ×0.96; TP and the bigger-gloved models to the floor of ×0.76) and keeps the fighter's skin colour. Punches aim with the fitted fist, so the knuckles land on the skin or the guard (with Build 009's glove size the punch test found a blocked cross 5 cm short).
- **The Hand Pose Tool** (Octagon Clash > Hand Pose Tool, Editor only):
  - pick a fighter, either hand and a pose; sliders for every joint, the thumb's turn and curl among them;
  - slow-motion blends between poses, the glove on or off, the bones drawn and checked;
  - per-fighter profiles saved to `Resources/Octagon/HandProfiles`.
- Build 009's glove left the game (it stays in the Editor for the before pictures).

### New strikes (`FightSim.cs`, `CombatData.cs`, `CombatGeometry.cs`, `AnimatedFighterRig*.cs`, `PoseSolver.Clinch.cs`)
- **Rush in:** push the stick all the way toward the opponent (on the phone and the pad the stick goes the way the camera sees it) and the fighter drives in.
  - **KICK while rushing is the FLYING KNEE**: he leaps off the mat (about 40 cm) and covers the gap. A miss leaves him stumbling, and a second one straight after is slower and weaker.
  - **CROSS while rushing is the SUPERMAN PUNCH**, a hop in behind the cross.
  - The buttons say what they will do while you rush (KNEE, SUPER MAN).
  - On a keyboard, W walks and W tapped twice and held rushes.
- **KICK as he shoots (or dips to shoot) is a KNEE INTO THE SHOT.** It stops the takedown. The CPU dips for a moment before it shoots, the tell to read.
- **HOOK right after a kick or hook missed is the SPINNING BACK FIST** (the button says SPIN). A fighter caught in the middle of his spin takes more.
- **In the clinch:** UPPER is the **clinch uppercut**, for either fighter. KICK with LEVEL is the **knee to the head** for the one in control, who pulls the head down into it. KICK alone is the knee to the body, as before.

### Knockouts and combos
- **Flash knockouts:** a well-timed head shot can end the fight on the spot, or drop him (FLASH KNOCKDOWN).
  - The odds are best for a knee into the shot, a counter into the very start of his strike (PERFECT COUNTER) and a leap or spin that lands; less for a loaded punch or a knee to the head in the clinch. A plain jab hardly ever does it.
  - They are higher on a tired or hurt fighter and on one who has been down. Each knockdown also weakens the chin.
  - In 108 CPU fights of the roster at Normal and Hard, flash knockouts end 7.4% of them (the plan: 3 to 8%), counted in the fights, not worked out from the odds.
- **Combos pay:**
  - the third clean shot of a combo dazes 30% more;
  - a follow-up off a punch that landed comes faster;
  - shots that switch between head and body wear the guard down until a punch gets THROUGH THE GUARD;
  - after the fourth clean shot a flurry runs out of steam.
- **Every fighter has his own combo** (Clepto: JAB · LIVER · HOOK; TP: CROSS · HOOK · UPPERCUT, …). Land it clean and it is called, and its last shot rocks harder. The CPU throws its own about once a fight. The pause screen shows yours.

### The finish
- **The impact freezes** longer on a flash knockout or a flying finish.
- **The finish is named:** FLYING KNEE KO, SPINNING BACK FIST KO, … on the screen and in the results.
- **The replay** has a third angle.
- **When you are rocked** the picture drains, a dark red edge beats like a pulse, and the colours split a little.
- **Between rounds** the corner gives a tip from the fight so far.

### Modes and the phone
- **RULES** in Settings: STANDARD, **KO MODE** (every shot hurts more; more and quicker knockouts) or **STAND & BANG** (no clinch and no takedowns). They apply to FIGHT and WATCH CPU vs CPU; title fights and the career keep the standard rules.
- **120 Hz:** ProMotion is on in the iPhone build, so FRAME RATE: 120 works on a 120 Hz iPhone (the default stays 60).
- **Haptics per strike:** a jab taps lightly, leaps, spins and kicks hit hard, and so does getting hit by one.
- The pause screen's HOW TO FIGHT lists the new strikes, the clinch and the knockouts, with the buttons of your touch screen, gamepad or keyboard.

### Fixed on the way
- No CPU ever leapt: it let go of the stick in the same tick it pressed the button, and the rush had already run out when the button was read. The rush now holds for 0.15 s after the stick comes back (so a player who lets go as they press still leaps too), and the CPU keeps driving in as it throws. CPU fighters now leap about 0.7 times a fight.
- A knockdown in the clinch left the one who threw it in clinch mode with no clinch (the rules tests found it). He steps back to neutral now.
- A hook to the head only looked out for the head and the guard, so on a thick-necked build (sparring_mt's hook on the wrestler build) the glove sank about 5 cm into the trapezius (Build 009 too). With the fist at its true size most of the glove went in, and on a blocked hook nearly all of it. A head hook that would land in the shoulder now lands on the jaw above it, and a blocked one stops against the shoulder (that pair: 2.7 cm in, 6% of the glove out of sight, was 5.7 cm and 53%; blocked, none of it).
- Settings and the tester overlay said version 0.8.0 in Build 009. They say 0.10.0 now, and the CI checks it.

### How fights end now (CPU against CPU, measured)
- **The rules tests' fights** (Clepto, TP and the two training partners at Normal, 144 fights): KO or TKO 100, submission 27, to the judges 17. **With Build 009's rules and CPU** on the same fights: 84, 33 and 27. Knockouts come easier, as asked, and submissions stay.
- **Which part does it:** each of the CPU's new moves, and each part of the harder hitting, was left out in turn over 144 fights. None moves the decisions by more than the noise (a few fights either way). The CPU threw its own combo twice a fight at first, and with it submissions fell to 19 of 144. It throws it about once a fight now.
- **The roster** (9 fighters at Normal and Hard, 108 fights): KO 69, submission 20, TKO 12, decision 7.
- **KO MODE** ends the same fights in 121 s on average (standard: 167 s), by knockout as often (81%). **STAND & BANG** has no clinch, takedown or hold.

### Tests
- **New labs:** `-labMoves moves010` (each new strike in its moment, and that it is called), `flash` (the knockout odds and the balance above), `film010` (the new strikes filmed from the broadcast camera and the side, a FLYING KNEE KO with the screen, and a rocked player's screen), `rules010` (which part of Build 010 ends fights), `hands` (the before and after pictures, the poses, the cost).
- **The fight mix check** of the rules tests (48 fights) asked for at least one decision in six. Build 009 met it at 13 of 48, but over 144 fights its true share was 19%, close to the floor. Build 010's share is 12 to 15%, so that floor was a coin toss. The check now asks for one in twelve, which still finds a mix that has lost its decisions. The balance against Build 009 is held over 144 fights in the knockout lab: decisions at least half of Build 009's, submissions at least half, and more knockouts.
- **The punch test** looked for the old rigid glove and found no glove on the new hands. It now measures the skinned glove where the closed fist puts it.
- **The standing range test** leaves out the four special strikes (they need a rush, a shot or a miss first); the moves lab tests them in their moment.
- **The feet test** walks its step forward just under the rush. At full stick it rushed, so TP reached the clinch from somewhere else and was still stepping into it when his feet were measured (6.8 cm up; flat 0.2 s later).

## Build 009 — Graphics Upgrade 0.9.0 (preview branch `build-009/graphics-upgrade`, from Build 008 `b1f6ada`)
While the owner tests Build 008 on their iPhone: the look of the owner's reference picture (Clepto against TP), the owner's own glove model, a packed arena, the PERFORMANCE picture fixed, a submission class, and the training partners out of fighter select. No APK or IPA in this round.

### The look of the reference picture (`BroadcastLook.cs`, `FightPresentation.cs`, `ArenaBuilder.cs`, `Tools/skin_sheen.py`)
- **The broadcast camera** stands half a metre higher (2.05 m) and a step closer, looking down on the pair: the white canvas fills the lower half of the picture and the stands show over the far fence. It stays on our side of the cage.
- **A long lens:** the pair stays sharp and the stands soften from 3 m behind them (fully soft 13 m behind). It was sharp to 40 m, and the crowd over the far fence was a row of hard cut-outs.
- **The grade:** ACES with a little more contrast (23, was 18) and far less saturation (2, was 12), without the warm filter: next to the reference the canvas was cream and the skin orange.
- **The key light** comes from the camera's right, as in the reference: it lights the face of the fighter on the left and the back of the one on the right (it came from the left, and TP's back was in shade). The fill stands on the side the key does not light. Both are whiter.
- **Wet skin:** a patchy sweat sheen on the skin of all 15 fighters (`Tools/skin_sheen.py` raises the smoothness of the skin texels only; hair, shorts, cap and tape keep their finish). They come out warmed up, and the sheen grows through the fight.
- **The canvas:** lighter, with a wear map over the owner's canvas art (dirt, scuffs, foot marks, stains and seams, `Tools/make_canvas_wear.py`). Measured in the same spot: 202/193/185, the reference about 196/192/183 (Build 008: 173/160/145).
- **The fence** is darker and less shiny, a dark frame as in the reference, and the owner's arena model past the fence is drawn at 68 % so its walls and statues do not crowd the fighters.

### The owner's gloves (`FighterGloves.cs`, `Tools/fit_owner_glove.py`)
- Every fighter wears **the owner's Meshy glove** (the black one with the red wrap, as in the reference). `Tools/fit_owner_glove.py` bends its open hand into a fist, bakes it onto a low-poly copy (about 5,800 triangles, 1024 textures), cuts it into hand and cuff so the wrist still bends in it, and greys the wrap so the game tints it for the corner.
- **A fist:** the bare fingers curl out of the glove into the palm in each fighter's own skin colour, with the tip of the thumb over them (they looked like pale hooks).
- **Clepto's "Cash" and "Out" patches are gone**, at the owner's request. His portrait and pose photos are the owner's own pictures and still show the gloves he wore in them.

### A packed arena (`ArenaBuilder.cs`, `FightFx.cs`, `OctagonFightDirector.cs`, `Tools/make_crowd.py`, `Tools/make_bowl.py`)
- **The crowd:** 48 people rendered in Blender from the game's own create-a-fighter bodies, with shirts, hoodies, caps and phones (nobody real, nothing downloaded), each calm and cheering. All the seats round the cage are one mesh of cards turned to the camera, one draw call: they sit, film and clap, and stand up with their arms in the air for the big moments.
- **Painted decks** behind them, one panorama round the octagon: a lower deck, an LED ribbon (MOTOR CITY MMA, OCTAGON CLASH and McMORRAN ARENA in blue and red), an upper deck, aisles, tunnels with section numbers, trusses and lamps.
- **Light in the air:** soft shafts from the rig behind the pair and beams from moving lamps over the far side of the cage, all in one mesh (off in PERFORMANCE).
- **House lights:** the stands go dark for a walkout, with half the house on its feet, and a little for the finish and the replay.
- **Soft shadows in PERFORMANCE:** that preset has no shadow map, and a fighter without a shadow stands nowhere. Each limb now throws a soft shadow along the key light, in the mesh of the contact shade, which costs a phone next to nothing.
- Found on the way:
  - the walls of the stands faced outward since Build 007: the wall in front of each row and the back wall of the crowd were never drawn (the black over the fence);
  - Build 004's haze shafts were never visible: a colour times a number also scales its alpha, and the additive shader multiplies by it.

### Fighter select (`CareerLegends.cs`, `OctagonFightDirector.Roster.cs`, `OctagonFrontEnd.cs`, `CombatData.cs`)
- **The partners are gone from FIGHTER SELECT:** the five create-a-fighter bodies are the training partners of the career gym and cannot be picked.
- **A finished career puts its fighter there:** retire (in the career hub, or when the story calls it at 40) and your fighter joins the roster with the career's look, skills, style, pictures and honours, marked CAREER. They are kept in a file beside the career save, so a new career leaves them alone. A career that ended before Build 009 brings its fighter in when it is loaded. IN YOUR ROSTER on the CAREER OVER screen takes them out again, or back.
- The photo grid ends with an empty place, YOUR FIGHTER, that says how to get one in; with more than fifteen fighters the last place turns the page.

### PERFORMANCE (`OctagonFightDirector.cs`)
- The owner's screenshot from Build 008: in PERFORMANCE a corner of the picture was stretched over the whole screen, the fighters pushed off the right edge and cut, the picture coarse. Builds 007 and 008 scaled the lower presets with dynamic resolution: URP drew into smaller targets, but its post-processing and anti-aliasing passes set the full-size viewport, so each pass kept 80 % of the width and height and stretched it over the screen (twice in PERFORMANCE: 1.58 times).
- The presets now set URP's render scale in the built game (PERFORMANCE .8, BALANCED .9, QUALITY 1), and dynamic resolution is off. Windows does the same as the iPhone under DirectX 12, so the robot reproduces it: Build 008's way zoomed 1.58 times as on the owner's phone, the new way is whole on all three presets.

### The submission class (`FightSim.Lesson.cs`, `OctagonHudClass.cs`, `CpuBrain.cs`, `OctagonHud.cs`)
- The owner played Build 008 and could not find a submission. **TRAINING CAMP opens with SUBMISSION CLASS** until you have put on a hold: five holds one after the other, with a partner who goes along. The takedown and the pass to the mount, then the ARMBAR; he turns away, TAKE BACK and CHOKE; he takes you down for the TRIANGLE, and with LEVEL the KIMURA; he ties you up for the GUILLOTINE. The gold is wide, the needle slower, and the five seconds do not count. After the fifth tap he rolls for real.
- **The button to tap turns solid gold** in every fight: KICK when a hold is there (it says ARMBAR, CHOKE, TRIANGLE, KIMURA or GUILLOTINE), and GRAB when the mounted fighter turns away (TAKE BACK). Until you have put on your first hold, rings run out from it as well. In the class the way there turns gold too (GRAB, PASS, LEVEL). Build 008's glow could not be seen over the white canvas.
- **The help line** is as large as there is room for between the stick and the buttons (on the owner's phone it was 1.3 mm high) and says the way step by step: "TOP — TAP PASS TO MOUNT HIM, THEN ARMBAR", "HE TURNED AWAY — TAP TAKE BACK, THEN CHOKE!", and on the feet "TAP GRAB TO TAKE HIM DOWN — SUBMISSIONS START ON THE MAT".
- Beside the fight the class lists the five holds, the learned ones in green and the one in hand in gold, on a dark plate (white words over the white canvas could hardly be read).
- The career's JIU-JITSU roll counted no taps; it does now.

### The robot (`Tools/robot`)
- `--api d3d12 --only presets` plays each preset under DirectX 12 and checks that the picture is whole; `--only class` takes the submission class by touch, tapping whatever turns gold.

## Build 008 — Submissions 0.8.0 (preview branch `build-008/submissions`, from Build 007 `98e0ef6`)
After the owner's Build 007 iPhone test: submissions with a grip battle, Clepto's one look with his photo pose, modelled MMA gloves, a real crowd, the owner's own blood splatters in local phone builds, and a tester overlay.

### Submissions (`FightSim.Holds.cs`, `FighterState.cs`, `CpuBrain.cs`, `PoseSolver.Holds.cs`)
- **SUB is on the KICK button** wherever a kick did nothing before (the button shows a padlock and says SUB):
  - the **armbar** from the mount;
  - the **rear-naked choke** from the back: a mounted fighter who turns away gives up the back, and GRAB takes it (a turtle ride, the choke on the knees);
  - the **triangle** from the bottom of the guard, and with LEVEL held the **kimura**;
  - the **guillotine** on the feet: on a head that came in low on a stuffed shot, or by the fighter held in the clinch.
- **The grip battle** is a panel above the right-hand buttons, never a ring round the fighters:
  - a needle sweeps a gauge; a tap (any button) while it is on the gold cranks the hold, or peels it for the one caught in it;
  - a tap off the gold slips and locks the taps out for a moment, so mashing does not work;
  - the two bars race, the attacker's to the tap and the defender's to the escape, and a thin line runs out with the time the hold has left (five seconds);
  - the gold is wider for a better submission skill against a weaker ground game, and for a fresher, less hurt fighter;
  - after a good tap the gold jumps away and the needle quickens;
  - while it is up, "ARMBAR!" and the announcer's line stand beside it (in smaller letters where a 16:9 phone or a tablet leaves less room), and it goes the moment the hold is over.
- An escape costs the attacker stamina and usually the position: out of the choke and the armbar both get up; out of the triangle and the kimura the top fighter passes to the mount; out of the guillotine they come apart. Holds cannot be chained.
- The holds are posed in code on every body model (there are no paired clips), and they tighten with the attacker's bar and give with the defender's, so every good tap shows on the bodies:
  - the back: the one who turned away gets onto hands and knees, the rider's hooks go in with a seatbelt grip;
  - the rear-naked choke: both on their knees, the choking arm under the chin and the other hand behind the head, the hands of the one choked tearing at the forearm;
  - the armbar: a leg over the face, lying back across the chest, the wrist held to the chest, the hips coming up;
  - the triangle: a leg over the shoulder and the shin behind the neck, the other knee locked over the ankle;
  - the kimura: sat up toward the arm, turning the hand up behind the back;
  - the guillotine: the head under the arm, the forearm under the throat, hands clasped, the attacker arching back.
- Every hold was measured on the skin of all 14 fighters, each against the next on the roster. The choking forearm lies 7 to 11 cm from the middle of the drawn neck: once the pose is drawn, the rig lays it there for every body, and the other hand goes with it. The kneeling knees are 4 to 5 cm over the mat at every leg length, and nothing goes deeper into the canvas than Build 007 allowed.
- **The CPU** goes for holds by style (an all-rounder or a wrestler often, a Muay Thai fighter now and then, a boxer hardly ever) and fights the gauge with a skill that goes with the difficulty.
- **The finish:** the one caught taps three times with the free hand where everybody can see it, in slow motion, with the light show; then the replay from two cameras. The results say **SUBMISSION · ARMBAR · ROUND 2** (and so on), and so does the career's news.
- **Haptics:** a tap-out is a squeeze that rises, on iPhone with Core Haptics (`OctagonHaptics.mm`) and on Android with an amplitude waveform. No whooshes anywhere.

### Career (`CareerData.cs`, `CareerEngine.cs`, `OctagonCareerUi.cs`, `OctagonFightDirector.Career.cs`)
- A twelfth skill, **SUBMISSIONS**. A Build 007 save gets it on load from its ground game and style (save version 2).
- A **JIU-JITSU** training session: a rolling drill against a wrestler, with its own XP.
- Submissions count in the fight record, in the news and in the fights the career simulates without you (more of them for a grappler against a weak ground game).
- The skill grid has twelve bars in smaller rows.

### Clepto
- One Clepto: the second look (chris) is gone, and so is the LOOK button in fighter select (RANDOM moved into its place).
- His portrait and full-body pose come from the owner's photo, like everybody else's (`Tools/photo_cutout.py`, `Tools/photo_cards.py`).

### MMA gloves (`FighterGloves.cs`, `Tools/make_mma_glove.py`, `Tools/glove_skin_tone.py`)
- Every fighter wears a modelled open-finger MMA glove instead of the block: a padded knuckle pad over the back of the hand, domed on the outside, with seams; the fingers curled out from under it onto a grip bar, a thumb sleeve, a palm panel, and the wrist cuff as before. It is made in Blender by a script in the repo (`Tools/make_mma_glove.py`, about 4,000 triangles a hand) and stored in Git LFS.
- The fingers are each fighter's own skin colour, measured from the model's texture.
- **Clepto's gloves** say "Cash" (right) and "Out" (left) in black brush script on a tan patch along the back of the hand, like the gloves in his photo.
- The punch contact was measured again with the new glove: the knuckles touch the jaw, chin, ribs and guard and stay on the skin. A body hook may press 2 cm into the trunk, because the trunk is round and stood off the flank.

### Crowd (`CrowdAudio.cs`)
- Real crowd recordings instead of synthesised noise: an arena bed, cheers, a roar and a rhythmic chant ("Free Crowd Cheering Sounds" by Gregor Quendel, CC BY 4.0; see `CREDITS.txt`, and the credit on the main menu's build line).
- The room warms up with big shots, knockdowns, holds and finishes and cools down over several seconds; training is calmer; menus are quiet; MUTE turns it off.

### Blood
- "A little blood": the canvas stains use the owner's own Asset Store pack ("Blood splatter decal package", Standard EULA) in the phone builds made on the owner's PC. `Tools/local_blood.py` copies three of its splatters into the git-ignored `Assets/TBC/Octagon/Local/`; a clone from GitHub has the drawn stains as before. The blood setting still turns it off.

### Tester overlay (`OctagonHudTester.cs`)
- Five quick taps on the build line of the main menu (or F1) turn on an overlay for testing on the phone: frame rate, memory, the quality preset, the crowd, the fight state, both fighters, the ground position, the hold with both bars, and what the CPU is doing. It stays on until turned off.

### Found by the robot (`OctagonHudHold.cs`, `OctagonHud.cs`, `Tools/robot/RobotPlayer.cs`)
The robot that plays the built game by touch now also wins by an armbar and fights out of a choke. It found:
- The grip panel stood in the middle at the top, where "REAR-NAKED CHOKE!", "ESCAPED THE REAR-NAKED CHOKE" and the announcer were written over it: it took the stick's side of the screen for buttons too. It now stands over the action buttons, and where an iPhone's notch and home bar leave no room above them it moves aside, off GRAB (`grip` lab: an iPhone, a 16:9 phone and a 4:3 tablet, each also with the notch).
- "TAP ANY BUTTON AS THE NEEDLE CROSSES THE GOLD" stayed under the result after the tap.
- From the back the plates said TOP · GUARD over the rider and ON BACK over the man on his hands and knees: now BACK CONTROL and BACK TAKEN.
- Its own choke started at the bell, both fighters jumping from their corners into it; now TP takes Clepto down, mounts, Clepto turns away and TP takes the back, as in a fight.
- The build information now gives the size of the APK file (it gave what went into it before compression, ten times as much).

### Not in this build
- The new Asset Store packs **Fighting Motions Vol1** and **Dead Bodies** were looked at and left out: the game already has the same motions from the owner's own library (knockdowns, getting up, stunned, victory), and second takes with other timing would undo the measured contact labs. They can come in a later build.
- MapMagic 2, Mesh Baker, the car physics, PrimeTween and the pedestrian system are not for this game.

## Build 007 — Wow Factor 0.7.0 (preview branch `build-007/wow-factor`, from Build 006 `97dda13`)
After the Build 006 phone test: the owner's arena and cage, ramp walkouts with a tale of the tape, ground and pound and the clinch rebuilt, parries, slips and power punches, fighters who circle, four touch layouts with a customizer, and hair and shorts in create-a-fighter. The research behind it is in `Docs/Research-Build007.md`.

### Arena and cage (`Venue.cs`, `ArenaBuilder.cs`, `Tools/venue_glb_to_fbx.py`, `Tools/venue_textures.py`)
- The owner's Meshy arena (two walkout ramps, screen stages, barriers) and the Motor City MMA cage are in the game, placed around the fight simulation's octagon:
  - the cage's rail line is the game's fence line, and its flat sides line up with the simulation's walls;
  - the cage's stairs face the red corner's ramp;
  - the ramps come in behind the cage, away from the broadcast camera.
- The arena model was made from a photo of a UFC event. Every UFC logo on its texture is painted out, and the owner's Motor City MMA board art is printed in its place on the screens and barriers.
- Cut down for phones:
  - the arena goes from 4.2 million triangles to 150,000, and the cage from 1.3 million to 70,000;
  - the faces hidden under the arena's stage are removed;
  - the cage model's own mat is removed, so the game's mat with the owner's canvas art shows.
- The arena's light strips and stage edges glow: an emission map made from the brightest parts of its texture. URP 17.7 switches a material's glow off the next time it saves it unless the material has the new direct-emission flag, so the test renders glowed and a phone build could have been dark. The flag is now set, and the CI checks it.
- The crowd stands rise steeply beyond the arena's barriers and leave the screen stages clear.
- The fence wire is still the game's own, so it still fades when the camera looks through it. The cage model brings the posts, pads, rails, platform and stairs. Its own net is trimmed off: wire ends stuck out of its frames all round, and looked like torn black shreds behind the chain-link.
- Without the venue files the Build 006 arena is built as before.

### Ramp walkouts and the tale of the tape (`OctagonFightDirector.Walkout.cs`, `OctagonHudWalkout.cs`)
- Before each fight the red corner walks down their ramp, then the blue corner, under a follow spot while the crowd rises:
  - a wide shot from the cage end of the ramp, with the event title, as the fighter comes out of the screen stage (it tilts up and widens as they come closer, so raised gloves stay under the title);
  - then a tracking shot that leads the fighter to the cage;
  - a lower-third card with the fighter's name, nickname, record (when they have one), division, height, weight, hometown and style.
- Then the **tale of the tape**: both fighters' pose photos either side of a plate with record, height, weight, stance, style and hometown, and bars for power, speed, chin and cardio. A fighter with no record shows PRO DEBUT (a champion: CHAMPION). The cage behind it is empty: the first cut left the 3D fighters half hidden behind the plate, each on the other's side.
- **Skippable:** tap to jump to the next part, or press SKIP (top right), Esc or pause to go straight to the fight.
- **They really walk.** The stride is the "Walking" animation from the owner's own Clepto model, converted with `Tools/meshy_clip_to_fbx.py` (`Walk_Forward.fbx`). The Mixamo clip named "Walking" is a weave with both feet planted, so the first cut slid the fighters down the ramp in a fight stance.
  - Each fighter moves at the speed their own planted foot slides back, measured from the clip for their body, so the feet grip the ramp.
  - On the way the red corner raises a fist and the blue corner both; each knocks their gloves together and looks at the stands.
- **The ring card girl walks too.** She had circled the canvas in a fight stance since Build 003, for the same reason.
- The event title names the fighters' own division in a title fight; it always said LIGHTWEIGHT.

### Fighter art from the owner's photos
- New portraits for TP, Ben, Joseph, Shane, Justus, Blake, James and Hayden (400×500, feathered edges): the square by each name on fighter select, the select panels, the fight HUD and the results screen.
- Full-body pose photos (`UI/Poses/<key>.png`) on the tale of the tape and the versus screen. The portrait is the fallback, and an alt look keeps its own portrait.
- There is no new photo of Clepto yet: the old portrait stays, and the full-body picture is the 3D model in the fight stance. The alt look and the five generic fighters have one too. They are made with `-labMoves poses`; a photo in `UI/Poses/<key>.png` replaces them. Of the two photos of Ben, the one with the Motor City belt is used; the other shows a UFC belt.

### Takedowns (`FightSim.cs`, `AnimatedFighterRig.cs`)
- **A real double leg.** The attacker changes level, slides in on a knee, gets both arms to the legs, drives through and lands in the guard; the other fighter is carried down with them. `Takedown_Attacker` and `Takedown_Victim` are one recording of two people, and they now play together: the same clock, with the one taken down 1.7 m away and 0.6 s behind, as recorded.
- Until now each clip was squeezed into 0.62 s from its own start. The attacker flew through the opponent and landed a metre and a half behind them, and the opponent dropped flat within a tenth of a second.
- The simulation moves both along the recorded paths, up to 1.3 m, and less by the fence. A takedown takes 0.9 s.
- The shot picks up speed out of the level change. It used to stand still for 0.22 s and then jump to full speed; the reach is the same.
- The trip out of the clinch joins the recording where the arms are already round the legs, and so does a pounce on a fighter who is still falling.
- After a sprawl the defender hops the feet back under the body and the attacker steps up from the knees, one foot at a time. Both used to be upright again in a single frame.
- A grab for the clinch reaches for the back of the neck, and one that misses stays on its feet. It used to drop to its knees for a moment.

### No more pops (`AnimatedFighterRig.Strikes.cs`, `PoseSolver.cs`)
- The blend between two moves now depends on how far the body has to go: a small change is as quick as before, a long one takes up to 0.35 s at about 4.5 m/s. A punch still arrives on time.
- Until now almost half of any change was gone in the first frame. A slip that was cut short by a block threw the head back 32 cm, and a hook straight after a kick pulled the hips 22 cm.
- **Rocked fighters stay on their feet.** The "Stunned" clip is a stumble that ends flat on the back, and the game played it for fighters who were hurt but still standing: they sank almost to the mat and popped upright to punch. Now the whole body takes the shot: the head snaps back, the knees give, they fold over, come up again and sway with their hands low.
- A get-up clip stays in place until it has faded out completely. A punch straight after a get-up used to pull the hips 85 cm in five frames.
- A kick grows out of the last drawn pose, also straight out of a slip.
- Strikes inside the clinch and on the mat blend in too, and so does a swap of who is in control.
- **Everybody stands on the mat.** The soles of most fighters were 3 to 4 cm inside it in their stance, and 5 to 11 cm in a clinch, where the feet ended at the ankles. The solver took the hip bone for the top of the legs (the joints sit 5 to 11 cm lower) and one ankle height for everybody. It now uses the real ones, the rig raises each body by what its stance sinks, and a last pass puts the soles on the mat, also the foot under a kick. A new check measures the skin of both feet of all 14 fighters in the stance, stepping, under a jab and a kick, in both parts of the tie and on the walk down the ramp.
- A fighter pulled down for a knee in the clinch folds at the hips, with the back sloping forward and the head in front of it. The head used to be asked for inside the fighter's own chest, where it spun round, 25 cm in a frame. The neck now always leads on from the spine, and a head can't look along its own neck (`PoseSolver.Build`).
- Standing on a fallen fighter's legs moves you off them at a step's pace. It used to shove you 30 cm in three frames.
- The flash on a knockdown or a knockout is a short glow of warm light round the fighters; it used to lay a grey sheet over the whole dark arena.

### Kicks land on the body (`AnimatedFighterRig.Kicks.cs`)
- The kick clips kick the air, so the leg went on through the other fighter: a low kick through the thigh, a body kick through the hips, a head kick through the shoulders. Now the shin comes in from its own side at the height of the target, lies on the skin when it lands, and stops there.
- Every body model knows how wide and how deep it is: trunk, thighs, shins and head, measured on the skin of all 15 (`-labMoves shapes` prints the table).
- A kick that hits something comes back the way it went; only one that misses swings on through.
- **What a kick does:** a body kick folds the other fighter sideways over the shin, and a low kick takes the lead leg from under them. Both used to play the same reaction as a punch, with the head thrown back to look at the ceiling.
- **The check is a check:** weight on the back leg, the lead shin up like a fence post, hands at home. It was a knee strike that turned the defender's back and went into the other fighter's hip.
- The flash and the sweat of a kick come from where the shin meets the skin; they came from the middle of the body.
- A new test measures every kick on the skin of every fighter against the next one on the roster, and the checked and blocked ones too: the leg touches the body when it lands and never goes through it. `-labMoves kicks` films them from the side and from above.

### Punches reach the face (`AnimatedFighterRig.Strikes.cs`)
- The simulation counts a punch as soon as the fist touches its ball round the head, and the glove that was drawn stopped there too: up to 14 cm before the face, with the flash on the chin. A punch that lands now goes all the way to the skin, and what the arm is missing is a step of the whole body.
- The front of the glove stops on the skin: straight shots on the mouth, hooks on the side of the jaw, uppercuts under the chin. On a body shot the whole glove went into the belly. Against a block it stops on the gloves or the forearms.
- **Room to punch.** A fighter who stands too close rocks back, so the arm can stretch out. It used to fold up against the body, with the glove beside the target.
- The glove stays where it met the head, and the head is what flies away. The flash of a body shot comes from the front of the glove, and it moves out far enough to be seen when the punch lands on the far side.
- A new test measures seven punches on the skin of every fighter against the next one on the roster, at arm's length and close in, and three punches into a guard. `-labMoves punches` films them.

### Ground and pound (`PoseSolver.Ground.cs`, `FightSim.cs`, `CpuBrain.cs`)
- The owner's screenshot showed TP kneeling beside a flat Clepto with one arm pointing straight up. The poses are redrawn:
  - **closed guard:** the top fighter kneels in the bottom fighter's hips, postured up with a hand posted on the chest while striking and leaning in to smother between strikes; the bottom fighter's legs wrap the waist with the ankles crossed, and the hands fight the wrists or shell up;
  - **mount:** sitting on the belly with the knees beside the ribs; the bottom fighter frames on the hips and bridges.
- **On the mat, not over it.** Whoever is on their back now lies on the canvas. The whole roster hovered: 12 to 17 cm up in the guard, up to 9 cm in the mount. Each body model has its own measured depth (`BackOf`), only the neck lifts the head, and a new test measures the skin of all 14 fighters against the mat (`MatBuild007`).
- The top fighter kneels on their own leg lengths: knees and feet on the mat (short legs used to kneel 12 cm up in the air), both hands pressing on the chest between strikes, and the hips riding forward over the planted knees behind a punch. A bridge lifts whoever sits on it.
- A clean shot drives the head back onto the canvas, and elbows stay above the mat. The flash of a punch thrown off the back is where the fist lands.
- Strikes come from the kneeling shoulder: a punch cocks by the ear and drops with the body behind it; an elbow lifts its point and slices down.
- Punches and elbows alternate hands, to the head or, with LEVEL, the body.
- The bottom fighter throws short punches and elbows up from guard, covers, bridges and sweeps.
- **Sweeps and the bridge-and-roll stay on the mat** (`PoseSolver.Reversal.cs`): the two turn over together, chest to chest, one rolled onto their back and the other coming up on their knees on top. Both used to pop to their feet and fall down again the other way round.
- The CPU strikes in bursts of one to three that alternate hands, then postures up and resets. The first cut threw 110–200 ground strikes a fight (Build 006: 3–47) and almost every CPU fight ended inside the distance; it now throws about a third as many.
- A covered-up bottom fighter keeps trying to escape: an escape attempt that comes due during the cover now waits for the shell to open instead of being lost.

### Clinch (`PoseSolver.Clinch.cs`)
- A real collar tie: the dominant fighter stands tall, cups both hands on the back of the opponent's head and pulls it down to the chest, elbows pinched in.
- The held fighter is bent over at the waist (about 40 degrees), head down against the other's chest, hips back, hands framing on the arms or pummelling for an inside tie, and straightens a little while working to break.
- Elbows and short punches from the tie go to the bowed head where it is drawn.
- **A knee lands under the ribs.** The head is yanked down, the hips come in as far as the thigh needs and the other heel comes up, and the held fighter folds over the kneecap as far as their legs allow, hips knocked back, up on their toes. It used to aim at the belly of a standing fighter: bent over, that was the spine, and the knee came out of the back. Every body has its own measured kneecap and belly, and a new check measures the skin of each fighter on the next one: the kneecap goes 2 to 6 cm in, and never through. An elbow turns the whole torso through it. The held fighter sees the knee coming: both hands let go of the tie and push down on the thigh.
- Near the fence the pair leans, with the controlled fighter's back to the cage.

### Defence and counters (`FightSim.cs`, `CpuBrain.cs`, `OctagonHudFeel.cs`)
- **Parry:** a block pressed 0.04–0.16 s before a punch lands knocks it away. No damage; the attacker is left open and the defender has a 0.55 s counter window. A later press is a plain block.
- **Counter glow:** the punch buttons glow gold while a counter window is open (after a parry, a slip, a check or a perfect block).
- **Directional slip:** flick SLIP left or right to slip to that side, or down to pull straight back. On a gamepad the right stick does the same.
- **Power punches:** hold a punch button and a ring fills round it; release to throw a slower, harder shot (full power at 0.7 s). It costs stamina, a whiff leaves you slow, and a jab beats a fighter who stands there loading. The CPU loads up too: a quick load in the open, and a full one on an opponent who can't answer (rocked, recovering from a miss, or shelled up). It lets the punch go as soon as it is loaded, or the moment the opponent commits.
- **Circling:** the CPU moves in long arcs that swap sides, so the fighters circle and change places during a fight.
- **Lights out:** a hard counter, a loaded punch or a head kick on a fighter who is already badly hurt can end the fight in any round. Until now that was a knockdown unless their health was nearly gone. The limits are in `CombatData.json` (`lightsOut…`).
- A fight ended by low kicks is now a TKO by leg kicks. It used to say KO.
- Haptics for a parry and a power shot.

### Camera
- The broadcast shot frames both fighters with room above the tallest head (the Training sparring shot cut heads off under the HUD bars on a phone). It swings round to stay inside the cage and widens the lens in tight corners.
- On the ground it aims a little higher, so the kneeling fighter's head stays clear of the callouts.
- **Heads stay clear of the callouts all over the cage.** By the fence, and over a fallen fighter, the lens ran into its limit with the heads behind the text. Now the camera aims higher first and the lens opens only for the rest; the callouts are a little smaller too.
- **Fighters by the fence are no longer dark shapes** (`BroadcastLook.cs`). The arena's lights hang over the middle and the key light comes from one side; a light beside the lens makes up for it where they don't reach.
- The help line in the clinch and on the mat has a dark plate. Yellow letters on the white canvas were hard to read.

### The finish, its replay and the hits (`OctagonFightDirector.cs`, `FightPresentation.cs`)
- **The knockout has the screen to itself:** no health bars, clock or buttons in the slow motion, and the result, like AND NEW... CHAMPION! after a title fight, stands in the black bar at the bottom instead of across the winner. The punch that ended it follows through; the arm used to drop the moment it landed.
- **Smooth slow motion.** Between two ticks of the simulation only the fighters' position was drawn, not their movement, so in the slow motion of a finish the poses moved in about 21 steps a second. Now the animation runs between the ticks too. At full speed this removes the doubled and skipped steps of a screen that isn't quite in step with the simulation. The blends between poses slow down with the fighters.
- **A light show for the winner** (`FightFx.cs`): fans of light in the winner's corner colour, red or blue, rise behind the cage and swing open. On the walkouts, lamps in the corner's colour stand on both sides of the stage.
- **A fall sounds when it lands:** the thud and the dust of a knockdown, a knockout, a takedown or a sweep come when the body reaches the mat, with a small camera shake. They came with the blow that caused it, up to a second early, and earlier still in slow motion.
- The camera flashes in the crowd come from people in their seats. They hung in the air all round the arena.
- **A broadcast wipe** (`OctagonHudWipe.cs`): a slanted band with the Motor City MMA badge sweeps across the picture into the replay, and after the bell before the ring card girl comes on. It hides the cut, and it makes no sound.
- **The finish plays twice, like a broadcast:** from mat level at the side, then from behind the winner as the other one goes down. Each pass runs from just before the blow until the loser is down, slows right down for the blow, and the blow keeps its sound, flash and sweat. Until now one pass changed cameras on the very blow, and its second camera stood so close behind one fighter that a celebrating winner filled the screen.
- **A tap skips the replay on a phone.** "TAP OR PRESS ANY BUTTON TO SKIP" had only worked with a keyboard or gamepad.
- The health bars, clock and pause button leave the screen during the replay, and the winner isn't wearing the belt yet.
- **Hits flash as a small star burst** turned to the camera, on the head as it is drawn. They were plain spheres, which looked like a ball stuck to the fighter.
- **Blood on the canvas** is dark red on every colour of the print. Since Build 004 every drop was drawn with its own light: a pale square showed wherever a shadow fell on it, and the blood looked purple. Dust in the air no longer shows as a glowing ball when it drifts past the lens.
- **Callouts** (COUNTER!, KNOCKDOWN!) sit between the clock and the fighters' heads. They lay across the fighters' faces.
- The second camera picks its own spot: while the first one shows the clip, the game notes where both bodies are, then takes the place round them that sees the most of the beaten fighter (`ReplayScout.cs`), the face above all. It rises with a winner who stands up off the mat.
- **The knockout shot is planned on the cut** (`PlanFinish`): it starts from the side for the blow, then glides round to the front of the winner, arms up, with the beaten fighter at their feet. The game knows where the beaten fighter will land and tries every way round: room for the lens, nobody in the way, the winner's face at the end. The old shot always circled toward the red corner: when the player won, it ended right behind their back with the head out of the picture.
  - The lens opens until both are in it, the winner from the feet to the raised gloves, with the heads below KNOCKOUT! while that shows. The focus moves to the winner, and a follow spot comes up on them.
  - The colours stay warm; the picture went nearly black and white. After a stoppage on the mat, the winner gets up and celebrates within the shot.
  - AND NEW... CHAMPION! no longer prints over the line with the result.
- **Both replay cameras fit their lens** to the fighters: the first one cut off a tall fighter's head, and the second does the same for a winner who stands up off the mat.
- **The title belt is worn round the waist** (`ChampionBelt.cs`). The owner's belt model is flat, and it had been strapped across the chest like a board, with the ends of the strap in the air. Now it is bent round the winner: the gold plate in front, the strap closed at the back, in the size of their own waist (measured on the skin of all 15 bodies).
  - A reigning champion walks out with the belt on, like Ben in the owner's photo, and takes it off for the fight.
  - A champion who wins hears AND STILL... CHAMPION! instead of AND NEW.
- **A takedown is framed standing first** and the camera follows both down. TAKEDOWN! used to lie over the head of a tall fighter.

### Knockdowns, stoppages and the round break (`FightSim.cs`, `AnimatedFighterRig.cs`, `OctagonFightDirector.cs`)
- **A fall ends where the body lies.** The fall animations carry the body up to 1.6 m, but the simulation left the fighter where they were hit. So they slid back to that spot to get up, the other fighter pounced on an empty piece of canvas, and a fall near the fence went through it. The simulation now moves them along the path measured from each animation, and the fence stops it.
- **Knockdowns:** a shot to the head puts them on their back; they prop themselves up on their hands and get up from where they lie. A body shot folds them onto their knees until they can stand. Both used to end with a pop to their feet.
- **The pounce goes to the body.** The fighter who was down used to stand up and be taken down again. It now works from where they really land (2.9 m away, was 1.9 m), for the player and the CPU. The attacker dives in and lands in the guard, while the one on the mat waits with the hands and the knees up.
- **Stopped on the mat:** the beaten fighter stays where the last shot left them. They used to be back on their feet for a moment and fall over. The winner gets up, steps clear and celebrates.
- **The final bell on the mat:** both get up, the top fighter first. They used to pop to their feet inside each other.
- **The round break:** both fighters walk back to their corners and catch their breath; they stood frozen in their last pose for six seconds. The ring card girl walks round the far side with the card for the next round over her head (`UI/Cards`, drawn by `Tools/round_cards.py`), on the way that keeps her clear of both fighters. The stats come up once she has been seen.
- After a decision the beaten fighter walks off and the winner celebrates.
- The names in the round-break and results panels sit over their own column, clear of the first row.

### The picture on phones (`OctagonFightDirector.cs`, `FightFx.cs`)
- Phones have always started on PERFORMANCE: 30 fps, 80 % resolution, no shadows, no bloom or depth of field, two of the four rig lights, half the crowd. That start value was saved as if the player had picked it. Now only a preset picked by hand is saved (`octagon.graphics`), and the start depends on the device (`StartQuality`): BALANCED on iPhones and iPads with 4 GB of memory or more and Android phones with 6 GB or more, PERFORMANCE below that, QUALITY on a computer.
- A phone that stays under 43 fps for five seconds of a fight steps down one preset by itself (`TooSlow`), unless the player picked one. The frame-rate setting 30 is respected.
- **Whole bodies on phones:** the project's quality level for phones let two bones move each point of the skin, where the fighter models need four. Points of the skin were up to 7.5 cm off: armpits looked torn and spikes of skin stuck out at the waist, on phones only, since Build 003 (`ProjectSettings/QualitySettings.asset`, level Mobile: `skinWeights` 2 to 4). A new check compares the skin on both levels.
- **Hard hits kick the picture on phones too:** for a moment the lens bulges and the colours split at the edges, scaled by the damage. Only the Editor ever showed that, since Build 004. Unity leaves every effect out of a phone build that no saved profile uses, and it goes by the strength saved there. That was zero for all of them, because the game sets the strengths while it runs. The film grain of QUALITY was missing as well, and bloom, depth of field and motion blur got through only because two template profiles in the project use them. The game's own profiles now mark what the game uses (`OctagonTools.MakeLookProfile`; `Editor/KeepFineBloom.asset` isn't shipped), and a new check asks Unity's own rule. That check also found that playing in the Editor changed the saved profile, so a build after a test fight could have lost effects again: the game shared the effects with the asset and now has its own copy (`BroadcastLook`).
- Phone shadows: the phone's render profile spreads one 1024-pixel shadow map over 50 m, so shadows were faint blocks beside the feet. The built game shortens that to 14 m (`PhoneProfile`); the settings asset in the project is unchanged.
- **The stands are people now:** spectators have heads, shoulders and skin tones, look about, put their arms up for a walkout, a big shot or a knockdown, and sit behind a low wall. They were capsules, at 832 triangles each (more than the arena, the cage and both fighters together); a figure takes 152. The cage goes into the shadow map on QUALITY only.
- **Contact shade:** limbs darken the canvas where they touch it or nearly touch it, on every preset: one soft capsule per limb, one mesh, one draw call. Without it a fighter on the ground seemed to float over the bright mat, most of all without shadows.

### The centre logo on the mat (`ArenaBuilder.cs`)
- The owner's centre logo sat on the canvas as a solid black disc about 3 m across. The centre of a runtime copy is now printed like screen-print ink: the black becomes a charcoal wash with the canvas showing through. The owner's file is unchanged.

### Touch controls (`OctagonTouchLayout.cs`, `OctagonHudFeel.cs`, `PlayerInput.cs`)
- Four layouts, picked in the layout editor:
  - **STRIKE WHEEL**, the new default, from the owner's radial pad concept: JAB in the middle of a pad under the resting thumb with CROSS, HOOK and UPPER round it, BLOCK and SLIP under the thumb's pivot, kicks and the grab round the outside, and LEVEL on the stick side. The pad is clear glass with a thin red rim that turns gold while a counter window is open;
  - **PRO ARC**, Build 006's two arcs round BLOCK;
  - **SWIPE PAD**: tap, swipe and hold gestures for the punches and block;
  - **DIAMOND**: the four punches as a gamepad's face buttons.
- A translucent floating stick that is see-through until a thumb is on it.
- SLIP is a sway pad (tap, or flick left, right or down), and a quick tap on LEVEL latches it.
- **No dead gaps:** a thumb that lands just beside a button, or between two, presses the closest one. It used to press nothing, which feels like a dropped punch.
- The customizer, from the owner's concept: drag, pinch to resize, size and opacity sliders, grid snap, haptics on or off, left-handed, RESET, CANCEL and SAVE & DONE.
- Saved layouts switch to STRIKE WHEEL once, keeping their size, opacity and hand; their own edits stay in the other presets.
- The CONTROLS button in the settings and on the pause screen goes through all four layouts.

### Every screen fits an iPhone with a notch (`OctagonHud.cs`, `OctagonFrontEnd.cs`, `OctagonHudWalkout.cs`)
- **Fighter select:** the corner panels lay over the ROUNDS and FIGHT! buttons. They now end above the buttons.
- **Versus screen:** the two corners and the line between them share the width, so TITLE FIGHT · 5 ROUNDS no longer runs into both photos, and no photo reaches the top edge.
- **Main menu:** both fighters stand from head to toe in the free part of the screen; one of them was always behind the menu. The camera swings to and fro on the front side of the cage, where the light is and the logo on the mat reads the right way round, instead of circling through the dark side, and keeps off the line through both fighters, so neither one hides the other while they circle. The main event is a strip in the dark top corner now, so it no longer covers their legs, and it makes room for the settings, whose last rows it covered on a 4:3 tablet. The dark column reaches the edge of the screen behind the notch, and the hint under the buttons no longer touches SETTINGS.
- **Walkouts:** the name plates and the tape's photos slide in from outside the screen. They used to peek in beside the notch before their cue.
- **Finish and replay:** the lines in the lower black bar stay above the home bar.
- **The help line on the mat and in the clinch** is short on touch ("TOP — LEVEL + PUNCH GOES TO THE BODY"), because the buttons already change their names there, and it moves aside from the buttons and pads of every layout, left-handed too. Keyboards and gamepads keep the names of their keys.
- **WATCH CPU vs CPU** shows the fight without touch buttons and without a help line: there is nothing to press.
- **Create a fighter on a tablet:** the hair touched the top edge and the soles were cut off. The lens now opens up where the fence stops the camera.
- In training the coaching text moves down when TOP · GUARD stands above it.
- The hints of the settings and of CREATE A FIGHTER speak of taps on a phone ("Tap to type a first name"), no longer of CONFIRM and arrow keys.
- **Edge swipes:** a thumb that slides over the edge of an iPhone in a fight no longer leaves the game. The first swipe belongs to the game, a second one does what iOS does with it.

### Found by playing the finished app (`Tools/robot`, `OctagonCareerUi.cs`, `OctagonFrontEnd.cs`, `FightPresentation.cs`, `OctagonHud.cs`)
A robot now plays the built game from the title screen to the next week of a career, by touch like a person, and looks at every screen on the way (`python Tools/robot/robot.py <copy of the project> <results>`). It found these:
- **Career lists scroll with a thumb.** Swipe, and the list rolls out and settles on a row. BACK and the button that goes on (NEXT: SKILLS, START CAREER) always stay at the bottom. There were only two small buttons to scroll with, and on an iPhone the shorts and BACK were out of sight. The row you picked stays the one while you scroll.
- **THIS WEEK fits on one screen** of an iPhone with a notch, all ten rows. SAVE & EXIT was the one out of sight.
- **Hair and shorts come first** in CREATE A FIGHTER, right below BODY.
- **Long names stay on one line:** JUSTUS HORNBUCKLE ran over the record on the walkout card, and a name in career mode can be longer still. The letters get smaller instead, on the walkout card, the tale of the tape, fighter select, the versus screen, the fight bars, the round break and the results.
- **Feet stay in the picture.** With both fighters by the fence on the camera's side, the camera was squeezed against the fence and cut their feet off for a moment (2 % of a CPU fight). Now it rises over them like a crane, and aims so that heads and feet are equally far from the edge.
- **The round break has the screen to itself:** the touch buttons go away until the next round, and END OF ROUND 1 stands at the bottom. Both used to lie over the ring girl and her card.
- The gold line under ROUND 1 stands on a dark plate; it could hardly be read on the white canvas. The announcer's line no longer says the same names right below it.
- In training the hit counter stands beside the tip of the day, not on top of it.
- Two bars of the round statistics: CONTROL TIME showed a red bar at 0 s against 0 s, and the bar of HEAD · BODY · LEG did not count all three.
- **Nobody stands like a scarecrow.** For a single picture after the versus screen, both fighters stood with their arms stretched out to the sides, until their animation had begun. Now everybody is in their pose before the first picture is drawn.
- **Choosing hair and shorts no longer stops the picture** (`FighterLook.Making`, `FighterHair.Plan`). Every tap in CREATE A FIGHTER and CHANGE LOOK froze the screen for a tenth of a second up to half a second. The look is now worked out beside the running game and put on when it is ready, and quick taps go straight to the last choice.
- **A career fight starts sooner** (0.3 seconds instead of 0.6 on the test computer): the hair and shorts of both fighters are made while you are still on the career pages.
- **Nothing is read from the disk while you wait for it.** The fighters' photos, the round cards and the maps for hair and shorts now come in one by one beside the game. On a hard drive each of them used to stop it for a third of a second: under LOOK, on the way into a fight, in the first round break, and when CREATE A FIGHTER opened.
- The jolt of the picture on a hard hit is prepared behind the start screen. The first one used to be prepared in the middle of the first fight.
- A career message stands on a solid plate and slides in; it used to lie over the words under it. On the swipe pad the how-to makes way for the name of the punch.
- New tests: 16 fighters and the longest names a player can type in 142 places on three screen shapes; no words over other words on any screen the tests draw; six minutes of CPU fights without a head or a foot leaving the picture; and the career lists under a thumb.

### Pause screen and training (`OctagonHudPause.cs`)
- **How to fight, for the device in your hands:** the touch buttons of the chosen layout, a gamepad's buttons or the keyboard's keys, with the new moves (power punches, parries, slips, counters). It used to list keyboard keys on a phone.
- The menu and the help sit side by side on any screen. The old screen ran off both sides of a 4:3 tablet.
- **The fight waits for you:** a phone call or the home gesture puts it on the pause screen.
- Training shows one move at a time to try, and no longer an empty "CPU:" line.

### Create a fighter (`OctagonFightDirector.Stage.cs`, `FighterHair.cs`, `FighterLook.cs`, `PortraitBooth.cs`)
- **You see the fighter you are making.** They stand in the octagon next to the menu and every choice shows at once. The camera moves in on the head for HAIR and on the waist for SHORTS; drag, or use the right stick, to turn them. On a 4:3 tablet the details move to a strip under the fighter.
- **10 hair styles or a shaved head, in 9 colours:** buzz cut, crew cut, high fade, mohawk, curls, man bun, cornrows, ponytail, afro and slick back.
  - The hair is built from strands instead of one smooth shell: short hair, curls and the afro are stacked layers of strands, the cornrows are modelled braids, and the mohawk is strand cards on a solid core.
  - The hairline, the stubble at the roots and the fades are painted on the skin and follow each body's own hairline (37 to 49 degrees up the forehead; the first cut put every hairline at 32, like a swim cap).
  - The strands rise out of the skin just inside that painted edge, and short crops have lighter and darker tufts. From a few metres away a black buzz cut had looked like a smooth cap with a zigzag edge.
- **10 shorts colours in 4 patterns** (solid, side stripe, trim, two-tone), with a waistband, a hem, stitching and cloth folds. The masks have twice the resolution of the first cut and soft edges.
- **The finished fighter gets their own pictures:** a head shot on the career screens, the fight HUD and the results, and a full-body shot in the fight stance on the tale of the tape. Invented opponents get them too, and never look like the player's twin: not the same hair style, and not the same shorts colour.
- **CHANGE LOOK in the career** (under NEWS FEED): new hair, hair color and shorts for the fighter of a running career, with new pictures. A career from Build 006 keeps going, and its fighter no longer has to stay bald.
- **Clean skin on every fighter.** Crease lines ran over foreheads and ears, a hard-edged strip down the nose, and hard-edged patches lay on the backs, on the created bodies, the roster and the ring card girl:
  - every texture island had its own vertex normals, up to 90 degrees apart at one spot; the import now joins them (`OctagonArtPipeline.SmoothSeams`);
  - the light maps disagreed by 17 to 24 degrees across those seams; `Tools/mend_seams.py` brings both sides to their average (less than 1 degree left). `-labMoves bodies` films every body from close up.
- The title belt's light map was upside down, so its raised letters were lit from below.

### Tools and tests
- `Tools/venue_glb_to_fbx.py` (Blender 4.2) turns the owner's arena and cage GLBs into game-ready FBX; `Tools/venue_textures.py` extracts their maps and replaces the logos; **Octagon Clash > Set Up Venue Import** (`OctagonVenueImport.cs`) sets the import settings and makes the URP materials.
- New labs (`OctagonCIBuild007.cs`, `-labMoves venue,walkout,guard,mount,clinch,look,create`):
  - the venue's bounds against the measured layout, and both walk paths raycast against the arena's ramps;
  - the ramp walkout: walking clip, hidden fighter, letterbox, each fighter on their own ramp, the tale of the tape, cut counts, and that the first frame after a cut is lit like the next;
  - ground, clinch and look checks;
  - the create screen: the fighter stays clear of the menu on wide and 4:3 screens and when the screen changes shape, the close-ups, turning by hand, the pictures (solid, not cut off, saved and reloaded with the career), and the hair's cost (at most about 24,000 vertices a fighter).
- The full CI runs the ramp walkout when the venue is present, and the old walkout checks when it is not.
- A gait meter for anyone who walks (both corners and the ring card girl): the front foot must change at least three times and the planted foot may slide at no more than 30% of the walking speed. The old check only looked at the clip's name, so it passed while the fighters glided. `-labMoves walkout` also films each walk as a strip.
- Ground lab with the roles swapped (`-labMoves swap_guard_idle,...`): Clepto on top of TP, to check the guard wraps whichever fighter is on top.
- The clinch lab checks that who is in control reads at a glance: the dominant fighter's spine near upright and the held fighter's bent at least 15 degrees more. It is measured on the spines because TP (1.93 m), held by Clepto (1.80 m), has a bowed head level with Clepto's. The first cut failed it: the held fighter barely bent, so the dominant one stooped to reach the head and on screen looked like the one being held.
- `-labMoves sim` runs the Build 007 sim checks alone, without the full capture.
- `-labMoves finish` films the hit flash, the clinch knee and a knockout by each corner. It checks that the fighter going down stays in view of both replay cameras, that a tap skips the replay, and that it moves on to the results. It also films:
  - stoppages in the guard, in the mount and off the back, and the final bell on the mat;
  - knockdowns to the head and the body, the pounce, and falls with the back to the fence: the body is drawn within 0.4 m of where the simulation has it, stays inside the cage and gets up where it lies;
  - a whole round break: both fighters reach their corners, their feet step, nobody walks through anybody, and the ring card girl has her card;
  - the broadcast wipe: the replay starts, and the ring card girl appears, only while it hides the picture;
  - the sound of a body landing: once, within a sixth of a second of the hips reaching the mat, for every kind of fall.
- `-labMoves sweep` films both reversals both ways round and checks that nobody stands up, that the bodies stay together and that nothing jumps. The full run includes it, and a knockout in round two whose replay must show that knockout.
- `-labMoves pops` plays CPU fights frame by frame and lists every moment a fighter's hips or head moved further in one frame than a body can, with the move it came from. The full run includes two shorter fights.
- `-labMoves replays` judges the second replay camera over 36 finishes: six kinds, by either fighter, in the middle and by the fence.
- `-labMoves takedown` films a shot (both ways round and by the fence), a trip and a shot that is sprawled on. It also films a grab that misses. It checks that the attacker stays in front of the other fighter all the way into the guard, that the hands get to the legs, that the other one is carried down, that nobody jumps or pops up, and that the camera keeps the head of the one who goes down under the callout. The full run includes it.
- `-labMoves kocam` films eight finishes with the finish camera: knockouts by either corner in the middle and by the fence, a head kick, and stoppages in the guard and the mount. It checks that heads stay under KNOCKOUT!, that gloves and feet stay between the black bars, that the lens keeps its distance, that nothing hides the beaten fighter, and that the shot ends on the winner's face. The full run includes it.
- `-labMoves belt` puts the title belt on every body while they celebrate and films it from the front, the side and behind. It checks that the belt lies on the skin all the way round, neither in it nor off it. `-labMoves waists` prints the outlines its sizes come from.
- `-labMoves framing` puts the fighters in nine places and situations (the middle, along the fence, a knockdown, the clinch, the guard) and checks that the heads are under the callouts and the feet in the picture.
- `-labMoves reel` makes the frames of a short film: the walkouts, the create screen, and the best moments of several CPU-against-CPU fights.
- **Simulated fingers:** the CI now presses every button of every layout, left- and right-handed, through the same touch code as a phone. It also checks the gaps between buttons, the stick, the SLIP flicks, the LEVEL tap, dragging and pinching in the customizer, and the taps that skip the walkout and the replay.
- The model tools no longer leave the export folder's path inside the FBX files.
- `-labMoves controls` checks the touch layouts, the pause screen (inside the screen for every device, on a phone and on a 4:3 tablet), the fight bars and fighter select (nothing on top of anything else, on both shapes), the app going to the background and the replay's ground data; `-labMoves tablet` takes pictures of the main screens on a 4:3 tablet.
- `-labMoves effects` asks Unity's own rule which effects a phone build would keep. The full run includes it.
- `-octagonShape notch` (in the labs: `as_notch`) gives every screen the free area of an iPhone with a notch, and all checks and pictures run with it. `-labMoves controls` goes through fighter select, the menu, the settings and the versus screen on a 4:3 tablet, a 16:9 phone and a wide phone, and follows the menu's camera through its whole swing.
- `-labMoves session` plays several evenings in a row (walkouts, fights, ceremonies, the create screen, menus) and checks that no textures, meshes, materials or objects are left behind.
- The full run takes over ten minutes, so two copies of the project can share it: `-octagonPart 1` runs the rules tests and the older captures, `-octagonPart 2 -octagonSettings "<name>"` the Build 007 checks with its own saved settings.
- Two capture traps fixed in the test renders (the game itself was never affected):
  - Build 006 made the lab captures re-skin on every render; the full CI's captures still showed the skin's old pose (the ground shots showed TP's legs straight out while the bones wrapped the waist), and now re-skin too;
  - the first render after the test camera is moved by hand came out dark round the cage; stills now render one warm-up frame.
- Older tests brought up to date: the guard tests raise the guard before the punch (a block raised during the punch's last 0.16 s is now a parry, checked by the Build 007 tests), and the soak checks allow strikes off the back, which use the clinch's short punch and elbow.
- The career walkout capture drove the old in-cage walkout helper, so with the arena in it showed an empty corner of the arena; it now steps the ramp walkout like the game does.

### Fixes
- The arrows in the texts (the SKIP button of the walkouts, the combos on the pause screen, the results of training) are now characters the game's two fonts have. A phone had to borrow the old ones from its system fonts.
- A takedown shot was allowed from 12 stamina but cost 15, and a trip from 10 but cost 12, which could push stamina below zero. Both now stop at zero.
- Replays leave nothing out: the bridges, the escapes and the pass to mount were missing from a ground fight's replay.
- Small labels were drawn in a bold font with a fake bold on top, which filled the letters in. It showed most on the create screen.
- The knockdown prompt says OPPONENT DOWN. It said HE'S DOWN in the women's division too.
- On a 4:3 tablet the fighter photos on fighter select lay over both corner panels, and BACK was half under the next button. Everything now fits side by side, and the tale of the tape's plate shrinks to fit between the two pictures.
- On a keyboard, S with Q or E pulls straight back, like the right stick and the SLIP button already did.
- The title screen, the fight HUD's corner stamp and the old menu still said BUILD 006. They now read one constant, and the CI checks it against the player's build number.
- The README no longer lists arena reflections. Build 004 added a capture for them (`BroadcastLook.CaptureReflections`), but both quality levels of the project switch realtime reflection probes off, so it has never shown. The look is unchanged.

## Build 006 — Fight Feel 0.6.0 (preview branch `build-006/fight-feel`, from Build 005 `5e6a9f8`)
The fighting itself, after the first iPhone test: punches rebuilt from body mechanics, gloved fists instead of open hands, smoother transitions and a redesigned touch cluster. The fight rules and the startup sequence are unchanged.

### Punches built from body mechanics (`AnimatedFighterRig.Strikes.cs`)
- **Clepto's left is fixed.** The lead-hand clips were mirrored onto whichever hand threw, and mirroring a humanoid clip also mirrors the legs, so the feet swapped stance mid-punch and the fighter spun. The jab clip also dropped the shoulders about 30 cm, so the arm pointed up at the head.
- Every standing punch (jab, cross, lead and rear hooks, uppercuts, body jab, body cross, liver hook, rear body hook) now keeps the stance clip on the legs and builds the strike on top:
  - the hips and shoulders turn into the punch, with a small load the other way first;
  - weight moves forward, the rear heel pivots and lifts, and the rear foot stays planted, then drags back in the recovery;
  - the fist travels a straight, hooking (elbow up, forearm level) or rising path and turns over at impact;
  - the other glove stays on the chin;
  - body shots dip the level.
- The timing still comes from the simulation's clock (windup, impact, recovery), so hitstop, combos and replays stay in sync.
- Each fist lands on the opponent's **drawn** chin or body. The simulation's hurtboxes are an upright 1.80 m frame scaled by height; the models stand in a crouched stance with their heads lower. A whiff still falls short.
- A shorter fighter rises a little into head shots aimed well above his shoulder.

### Gloved fists (`FighterGloves.cs`)
- The owner's models have open, flat hands with no finger bones, which looked like slap-boxing. Each hand bone now folds the hand away inside a padded 4 oz glove built in code:
  - a fist with a knuckle pad and a tucked thumb, on the hand;
  - a wrist cuff and strap, on the forearm, so a bent wrist slides inside the cuff.
- Leather in the roster's glove colour; the strap is in the fighter's shorts colour.
- Each model's cuff is sized from its own wrist, measured from the FBX.

### Smoother motion
- **Inertialization:** when a punch is cancelled into the next one, a hit interrupts a strike, or a block starts, the difference from the last drawn pose fades out over about 0.1 s, so nothing pops.

### Touch controls (`OctagonHudArt.cs`)
- New button art, drawn in code: a glass face with gloss and bevel, an accent ring, and a glow while held.
- Colour-coded by move family: punches red, kicks amber, defence blue, grappling green.
- The owner's icons are kept, now with a drop shadow. The cross icon is mirrored and the low-kick icon tilts down.
- New default BUTTONS layout: punches on an inner arc round BLOCK, kicks, slip and grab on an outer arc, LEVEL beside the slip. Saved layouts get the new positions once; size, opacity, left-handed mirror and scheme are kept.

### Tools and tests
- **Strike lab** (`OctagonCI.RunStrikeLab`, `-labMoves jab,cross`) films every standing strike from three cameras and logs every bone per tick.
- New CI checks:
  - gloves on both fighters;
  - six punches from Clepto (orthodox) and the four head punches from Shane (southpaw) keep the stance, run the new layer and land within 0.22 m of their target;
  - every touch button wears the new art.
- New captures: 16a–16c.
- **Lab fix:** batch mode never advances a frame, and Unity skins each mesh once per frame. Earlier lab captures showed the fighters' skin frozen at its first pose. Captures now re-skin on every render.

### Research
- `Docs/Research-Build006.md` lists the open-source boxing and MMA projects studied and what was taken from each (techniques only, no code copied).

## Build 005 — Elite 0.5.0 (preview branch `build-005/elite`, from Build 004 `4c69241`)
A career mode, new touch controls, haptics, smoother frame pacing, two new post effects and a drop-in path for licensed mocap. The fight rules are unchanged.

### Career mode: the Motor City Fight House
An **original** reality-show career. It is not a recreation of any TV show; every person, coach, sponsor and company in it is invented.
- **Create a fighter:**
  - first name, last name and nickname, typed with the keyboard or the phone keyboard;
  - hometown, body (athletic, lean, compact, heavy or women's division) and weight class: 8 men's and 3 women's;
  - style template (balanced, boxer, muay thai, wrestler), stance, and 15 points across 11 attributes.
- **Fight House:**
  - a casting fight gets you into the house, then pick a team: grappling coach or striking coach (+15% XP in their area);
  - quarterfinal, semifinal, final; the winner signs with Motor City MMA;
  - a loss sends you to the Great Lakes Fight League, where two wins earn a contract.
- **Pro division:**
  - 20-fighter rankings that move every week, using the owner's roster fighters where they fit the class;
  - fight offers (step up, similar, safer), title shots, grudge matches and rivals;
  - title defences, money, hype, followers and stardom tiers from Prospect to Global Icon.
- **Training:**
  - three sessions a week: boxing pads, kickboxing, defence, wrestling, jiu-jitsu, conditioning, sparring, recovery, media, weight cut;
  - pads, defence and sparring can be **played as 45-second drills** and graded; a great drill beats a quick session;
  - fatigue, injuries, an elite camp option, and skill points from fights.
- **Fight week:** weigh-in. Missing weight costs 20% of the purse and some hype. Play the fight (walkout, real fight engine) or quick-sim it.
- **Story:** 27 events with trade-offs (podcasts, sponsors, call-outs, a documentary crew, bad sparring, diet slips, film study, a retirement call at 40).
- **A living division:**
  - every year young fighters improve, veterans fade and retire, and prospects sign;
  - your fighter declines from 33, and knockout losses cost chin;
  - XP costs rise steeply near the top;
  - pro fights have 4–8 week camps and 3–9 weeks off afterwards (a medical suspension after a KO loss).
- **SIM CAMP / SIM TIME OFF** quick-trains whole weeks and stops for story events, injuries and fight week.
- Saves after every action to `octagon_career.json` in the app's data folder. A corrupt save is ignored.

### Controls
- **CONTROLS: BUTTONS / SWIPE** (Settings and Pause).
  - SWIPE: tap = jab, swipe up = cross, swipe sideways = hook, swipe down = uppercut, touch and hold = block.
  - Swipes fire as soon as they cross the threshold and re-arm, so one drag up then across throws a cross-hook.
  - Kicks, grab, slip and the level modifier stay as buttons around a faint gesture pad.
- **Touch layout editor** (Settings > EDIT TOUCH LAYOUT, Pause > EDIT TOUCH LAYOUT): drag any button, size per button or for all, opacity, **left-handed** mirror, reset. Saved on the device.
- Every touch press gives a haptic tick.

### Haptics
- `Haptics`: Android `VibrationEffect` one-shots, waveforms and click effects (API 26+/29+, plain vibration on older phones).
- iOS Taptic Engine through `Plugins/iOS/OctagonHaptics.mm`: impact, notification and selection generators. Set to iOS only.
- Gamepad rumble.
- Landing, taking, blocking and checking shots, knockdowns, KOs, takedowns, the bell and wins each have their own feel. A weaker buzz right after a stronger one is dropped.
- **Settings > HAPTICS: STRONG / LIGHT / OFF.**

### Smoother play and graphics
- The fight HUD rebuilds its strings only when they change. Measured in CI: **0 bytes of garbage per frame** (no garbage-collection hitches).
- The training panel text updates five times a second.
- **Settings > FRAME RATE: AUTO / 30 / 60 / 120.** 120 only where the display supports it.
- Quality preset:
  - **lens-flare streaks** from the arena lights;
  - **object motion blur** on strikes, switched off for two frames on every camera cut.
  - Both are added to the committed look profile so phone builds keep their shaders.

### Mocap
- **Clip variants:** `Lead_Jab__2`, `Head_Hit__rokoko` and so on are extra takes of a move. Strikes, hit reactions, knockdowns and KOs rotate between takes.
- **`Art/Animations/Local/` is git-ignored** for licensed packs (Asset Store, Mixamo, Rokoko and others can't go into a public repo). Generate Native Scene & Assets imports and analyses whatever is there.
- `Docs/Mocap-Pipeline.md`: naming table, where to get fight mocap, licences and prices. Nothing was downloaded or bought.

### Fixes before the first phone test
- **Shorts:**
  - On four bodies (Nak Muay, Rookie, Athlete and Grappler, which created fighters use too), raising the guard dragged flaps of shorts toward the elbows.
  - Cause: the rigs in the Babylon GLBs gave thigh and shorts vertices up to 47% weight on the arm, forearm and hand bones.
  - `Tools/glb_to_fbx.py` now strips arm weights from the lower body before the T-pose rebind, and 13 bodies were re-converted. The owner models had a smaller version of the same fault (31–141 vertices each).
  - Vertex counts and the rig are unchanged. CI checks every body and captures the four worst in guard (`16a`, `16b`).
- **Hands:** the same fault in reverse.
  - On those four bodies, 870–1,190 hand and forearm vertices each were up to 43% weighted to the thigh they rested on, so strips of the fists hung toward the wrists in guard.
  - `clean_hand_weights` keeps hand and forearm vertices on their own arm and keeps hip and leg weight off the upper arms.
  - Five owner models had a few such vertices (1–56) and were re-converted as well. CI checks every body.
- **Audio:**
  - Removed: the crowd murmur, cheering band and "ooh" reactions (filtered noise that sounded like wind), and the whoosh on whiffs, slips and feints.
  - Kept: hits, blocks, checks, takedowns, the bell and the walkout boom. They are peak-normalised (the old clips clipped at full scale) and mixed at 60%.
- **Menu theme:** the owner's "Holiday Havoc" (instrumental) plays on the title, menus and career screens.
  - It fades in over about 1.5 s and fades out for the walkout.
  - It pauses during fights and resumes where it left off.
  - It streams as Vorbis, 3.6 MB. Mute covers it.
- **Portraits:** colour-graded with `Tools/grade_portraits.py`:
  - overexposed portraits pulled down, with highlight roll-off;
  - warmer skin and vibrance;
  - local contrast and a soft key light.
- **Fighter skin:** the gloss multiplier dropped from 0.85 to 0.62. Sweat could push the old value to full gloss, which read as plastic.
- **Bug sweep:**
  - Haptics could stay throttled in the Editor. Domain reload is off in this project, so `lastAt` from a long Play session stayed ahead of the restarted clock and blocked buzzes and gamepad rumble in the next session. The statics now reset on Play.
  - Unity's static-lifecycle warnings (UAL0010/UAL0013) are cleared on every Build 005 type. Build 001's `FightNightPreview.cs` is left as it was.
  - The phone-compile CI test creates its output folder first.
  - The Android haptics JNI calls, the iOS plugin, the build settings and the last CI log were reviewed. No other problems were found.
- `Tools/zip_xcode.py` zips an iOS export made on Windows with Unix permissions, so Unity's build scripts and IL2CPP tools stay executable on the Mac.
- **Verified for these fixes:**
  - Unity CI on a scratch copy: **168 passed, 0 failed**. New checks:
    - shorts and hand weights on all 16 bodies;
    - gloss and the portrait grade;
    - the theme's import settings, and the theme fading in on menus, pausing for fights, resuming and following mute;
    - the audio mix.
  - Close-ups of the four generic bodies in guard were reviewed.
  - **Android APK built** in batch mode: 86 MB, arm64, Android 8.0+ (SDK 26), target SDK 36, VIBRATE permission, debug-signed, package `com.christopherhoffmanfilms.octagonclash.unitypreview`.
  - **iOS Xcode project exported** (1.4 GB).
  - **Not verified:** installing and playing on a phone, compiling the Xcode project (needs a Mac; since done, see the next section), and frame rate, haptics and audio on devices.

### iPhone build without a Mac
- The owner has no Mac, so a GitHub-hosted macOS runner now builds an unsigned IPA.
  - It runs in a separate **private** repository. The builds carry the owner's music and the fighters' likenesses, so they stay out of this public repository.
  - No Apple or Unity credentials are used. The owner signs and installs the IPA with their own Apple ID, using Sideloadly on Windows.
- `python Tools/zip_xcode.py --ci <export> <build-repo>/xcode` packs the export for that runner:
  - it leaves out the Intel IL2CPP tools and dSYMs (305 MB instead of 338 MB);
  - it splits the zip into 45 MiB parts, because GitHub refuses files over 100 MB;
  - it writes a SHA-256 that the runner checks before building.
- **Verified:**
  - The Build 005 export (commit `f8cdc4e`) built with Xcode 26.3 (iOS SDK 26.2) on macOS 15.8 in under 5 minutes, with no errors.
  - The IPA is 96 MB and unsigned. It contains arm64 code for iOS 16.0+, version 0.5.0 (5), the preview app ID, the app icons and the Unity data.
  - The packing tool reproduces the uploaded package byte for byte.
  - **On a phone:** the owner signed it with Sideloadly and a free Apple ID, installed it on their iPhone and reports that it works.
- **Not reported yet:** frame rate, haptics and touch feel on the iPhone.

### Other
- Main menu: **CAREER** first. Settings has nine rows; the panel is taller.
- Version 0.5.0, build number 5, output folder `Builds/Build005`, menus say Build 005.
- `Docs/Research-Build005.md`: what players ask for, with sources.

### Verified
- Unity 6000.7.0f1 batch-mode CI on a scratch copy of the project: **161 passed, 0 failed**. It covers:
  - career rules, all 27 story events (54 choices), save/load and a corrupt save;
  - three whole careers on autopilot;
  - swipe gestures, the haptics mapping and throttle;
  - touch layouts: schemes, left-handed, drag, resize, save, reset;
  - the new settings rows;
  - career screens through create, hub, a played drill, a simulated fight, a walkout and a forfeit;
  - 0 bytes per frame from the fight HUD;
  - player-script compiles for **Android** (34 assemblies) and **iOS** (35) with their platform defines;
  - the iOS plugin set to iOS only, and the look profile carrying the new effects.
- Every Build 004 test still passes. Screenshots were reviewed.
- Autopilot careers (a good player who trains every week, takes every title shot and fights until 40):
  - 68–78 fights;
  - 3–5 title reigns, 3–13 defences;
  - peak overall 91–93 at 32–34;
  - $9–17M, 4.6–6.8M followers.
- **Not verified:** interactive Play on your machine, haptics and swipe feel on a real phone, frame rate on devices, APK or Xcode builds.

## Build 004 — Next Level 0.4.0 (preview branch `build-004/next-level`, from Build 003 `44c4e2d`)
A presentation and feel pass over the whole game: lighting and post-processing, hit reactions, a broadcast-style walkout, finish and replay, a new HUD, device-aware button prompts and layered crowd audio. The fight rules and the simulation are unchanged.

### Graphics
- **Broadcast look** (`BroadcastLook`): a URP volume profile saved as `Resources/Octagon/Look/BroadcastProfile.asset`.
  - ACES tonemapping, colour grade, bloom on the arena light panels, vignette, light chromatic aberration, film grain (Quality only) and depth of field on cinematic shots.
  - SMAA anti-aliasing (FXAA on Performance).
  - A back (rim) light that follows the camera to separate the fighters from the dark arena, and a camera-side fill light for close-ups.
  - A realtime reflection probe, so the canvas and sweat pick up the arena lights.
- Hits drive the camera image: big shots add a short lens and colour punch, knockdowns flash, and finishes desaturate and narrow the focus.
- Arena: darker ambient, brighter HDR light panels, slightly reflective canvas.
- Quality presets also scale the post-processing. Performance turns off bloom, depth of field, chromatic aberration, lens distortion and the light beams.

### Hit effects
- `FightFx`: sweat spray off the head and body on clean shots.
- Blood droplets on heavy shots and counters, more often as a fighter wears down. Drops leave stains on the canvas that stay for the fight.
- Canvas dust on takedowns, sweeps and knockdowns. Camera flashes in the crowd on big moments.
- **Settings > BLOOD: ON/OFF** turns blood off. The choice is saved.
- Skin gets wetter with every round and with fatigue (sweat sheen on the owner models).

### Animation
- **Physical hit reactions:** spring-driven reactions layered over the clips. Hooks and round kicks turn the head, uppercuts snap the chin up, body shots fold the torso. Size scales with damage and counters; blocked shots move the fighter much less.
- **Upper-body hit layer:** `Head_Hit` and `Hit_To_Body` now play on the head and arms only. The full-body versions lifted a leg on every hit. Legs keep the stance and step back with the knockback.
- **Knockdowns and KOs** start where the fall starts. The Mixamo clips open with about 0.5–1.2 s of standing still, which kept a knocked-out fighter on his feet. The whole fall now plays in slow motion.
- Breathing, fatigue posture from stamina, a daze wobble, and `Dizzy_Idle` when hurt.
- Walkout taunts: the owner's `Taunt` and `Taunt_2` clips during the tale of the tape.
- Ground poses reworked: the bottom fighter's guard wraps the legs around the top fighter, mount bottom keeps both feet flat on the canvas.

### Fight-night presentation
- **Walkout / tale of the tape** before every fight that isn't training:
  - A push-in close-up on each fighter, then a crane shot of both.
  - Lower-third cards with portrait, corner, name, nickname, class, height, weight, hometown, style and stance.
  - Event line and billing, e.g. "LIGHTWEIGHT TITLE FIGHT · 5 ROUNDS". Fighters from different classes are billed as "OPEN WEIGHT MAIN EVENT".
  - Letterbox bars. Any button skips.
- Round banner ("ROUND 2") and a combo counter ("4 HITS").
- **Finish:** slow-motion orbit around the knockout with letterbox and the finish grade, then an instant replay with a REPLAY tag and a skip hint.
- **Round-break stats:** strikes landed, accuracy, head/body/leg, takedowns, health and stamina for both fighters.
- **Results:** winner portrait (gold glow for a new champion), method, round and time, seven stat rows, judges' cards. Centred so it fits 4:3 to 21:9.
- Broadcast camera: slight handheld drift, hard cuts between shots.

### HUD and controls
- New fighter bars: display font, portrait inside the plate, 10 % ticks, a damage chip trail that drains after the hit, and a pulse at low health. The round clock hangs from the top edge.
- **Button prompts follow the device you last used:** keyboard keys (J, K, SPACE…), gamepad buttons (X, Y, LT…) or touch labels (JAB, CROSS…).
- Touch controls: coloured rings by family (punches orange, kicks red, grapple yellow, block green, movement blue), a press animation and darker plates.
- **Settings** now work with a keyboard or gamepad: up/down picks a row, confirm changes it, back closes the panel. Before, only mouse or touch could change them.
- The pause screen hides the fight HUD. Callouts no longer overlap the announcer line.

### Audio
- Rewritten synthesised audio (still placeholders for recorded sound):
  - Filtered, layered impacts for punches, heavy shots, body shots, kicks, blocks and checks, plus whoosh, thud, boom and bell.
  - A crowd murmur and a cheer band that swell with the action, and an "ooh" on big shots.
  - Sounds pan with their position on screen.

### Tools
- Version 0.4.0, build 4. Builds go to `Builds/Build004`. Menus say "(Build 004)". The app ID is unchanged.
- **Generate Native Scene & Assets** also creates the look profile and three new material templates (`OctagonParticleAlpha`, `OctagonParticleAdditive`, `OctagonLitTransparent`) so device builds keep their shader variants.
- `OctagonCI` adds checks for:
  - post-processing and the look profile, device prompts, settings navigation and the blood toggle
  - the walkout (tale, taunt, letterbox) and that the fight starts after it
  - hit reactions and sweat, blood stains, sweat build-up
  - the KO fall and finish, the replay, and the synthesised audio
- New captures: settings, walkout, finish orbit, round-break stats, replay, touch controls, and frame-by-frame contact sheets of the jab, hook, body kick and uppercut. HUD captures are composited the way the screen shows them.

### Verified for this commit
- Unity 6000.7.0f1 batch mode on a scratch copy of this branch: both assemblies compile with no errors and no warnings. `OctagonCI.RunAll`: **PASS 104 / FAIL 0**.
- 36 screenshots were rendered and looked at, including the contact sheets.
- Bugs found that way and fixed before this commit:
  - hit reactions lifting a leg; the KO'd fighter standing for over a second
  - the clock plate half off-screen; callouts overlapping
  - the finish camera cutting off heads; wrong weight-class billing
  - the camera swooping across the cage between walkout shots at 30 fps instead of cutting
- **Not verified:** interactive Play on your machine, frame rate with post-processing on a phone, any device, APK or Xcode build.

### Known limits
- In batch mode the reflection probe never reports a finished capture (logged as info only). It is set to capture when the fight scene starts; that has not been checked in interactive Play.
- Blood and sweat are particles and decals, not skin damage. There are no cuts or swelling on the models.
- Audio is still synthesised. Recorded impacts, crowd and announcer voice are on the backlog.

## Build 003 — Owner Art & Front End 0.3.0 (preview branch `build-003/owner-art`, from Build 002 `b1d1fbd`)
### Removed
- `com.unity.ai.assistant` 2.9.0-pre.2 from `Packages/manifest.json`. It failed Unity's analyzer (UAC0020) and stopped every project script from compiling. Its dependency `com.unity.cloud.gltfast` is removed with it from `packages-lock.json`.

### Owner's models and animations in the game
- 15 Babylon fighter GLBs plus the belt prop, converted to FBX with their PBR textures (`Docs/Art-Provenance.md`), imported as Humanoid. They are built into prefabs and an animation library by **Octagon Clash > Setup > Build Fighters and Animations**, which **Generate Native Scene & Assets** also runs.
- 45 Mixamo clips, each with a mirrored copy. Strike clips are analysed on import: the striking limb, the start/impact/end frames and the reach.
- `AnimatedFighterRig`:
  - Locomotion blend (idle/step forward/back/left/right).
  - Strike clips timed to the sim (windup → impact frame → recovery).
  - Mirroring for southpaw and the other hand.
  - Upper-body guard layer, reactions, knockdowns, KO, get-ups, shoot, takedown and victory clips.
  - Spine/head aim and two-bone IK that lands strikes on the sim's target point.
  - Clinch/ground/sprawl are blended from the procedural poser (no paired clips exist).
- Babylon roster: Clepto (Chris Hoffman, "Cash Out", alt look), TP, Ben Kenny (champion), Shane Kenny, Hayden Smith, Joseph Hayden, Blake Bennett, James Sargent, Justus Hornbuckle, plus five create-a-fighter training partners. Each has height, weight, class, record and stats. `CombatData` version 3: older JSON is backed up and upgraded.

### Front end
- Title screen, main menu over the live arena, fighter select with portraits and stat bars, VS card. Keyboard, gamepad and touch navigation on every screen.
- Modes: Fight Night, Title Fight (5 rounds, belt on the winner), Training Camp (sparring / defence / pads), Watch CPU vs CPU, Settings.
- Courtney, the ring card girl, walks the canvas between rounds.

### Graphics, logos, icons
- Motor City MMA canvas mapped onto the octagon (art rotated 22.5° to match the cage). Fight Night apron banners, post logo pads, a centre-hung board, and the crowd photo on the back wall.
- Anton / Barlow Condensed fonts, fighter portraits in the fight HUD, owner touch icons and stick.
- App icon, Android adaptive icon, splash with the badge, product name "Octagon Clash", version 0.3.0 (build 3).

### Fixed during verification
- Every Babylon GLB carries an unskinned 1 m helper icosphere. The first conversion exported it, and it rendered as a large textured blob at each fighter's feet. `Tools/glb_to_fbx.py` now drops unskinned meshes from rigged characters.
- The fighter rigs are rebound from the Babylon A-pose to a T-pose (baked into the mesh) for clean Humanoid retargeting.
- Fight_Idle holds a long extended guard, so the stance base is now Mma_Idle, plus an upper-body guard layer while stepping.

### Verified for this commit
- Unity 6000.7.0f1 batch mode on a scratch copy of this branch (AI Assistant removed). It imported 16 models and 45 clips, built the prefabs, animation library and branding, compiled both assemblies with no errors or warnings in Octagon code, and ran `OctagonCI.RunAll`: **PASS 81 / FAIL 0**. New checks: animation library, owner models driving the attract fight, boot to title, title-fight belt, ring card girl. Captures added: title, main menu, fighter select, VS, belt, card girl, and two roster lineup shots of all 16 models.
- **Not verified:** interactive Play in the Editor on your machine, any device, APK or Xcode build.

### Known limits
- The belt is worn as a chest sash, because there is no belt-raise clip. The card girl walks the canvas without a round card prop.
- Clinch, ground, sprawl and ground strikes still use the procedural poser, because no paired clips exist.
- The roster portraits come from the Babylon build. The create-a-fighter bodies are labelled TRAINING PARTNER.

## Build 002 — Native Combat 0.2.0 (preview branch `build-002/native-combat`)
New native fighting layer in `Assets/TBC/Octagon` and a new default scene `Assets/Scenes/OctagonNative.unity`. Build 001 scene, scripts, material and menus are unchanged and still listed in Build Settings.

### Milestone A — native combat foundation
- Deterministic 60 Hz fixed-step simulation (`FightSim`) separated from rendering. Render interpolation, at most 5 catch-up ticks per frame, seeded RNG.
- Single-mode fighter state machine (17 modes) so fighters can never be in two states at once (e.g. attacking + clinched + KO).
- Footwork with stance (orthodox/southpaw, switch), acceleration/deceleration, guard/attack movement penalties, fence sliding, CPU ring-cutting, soft body separation.
- Strikes with startup / active / recovery from data: jab, cross, hook, uppercut, body jab/cross/hook, liver hook, low kick, body kick, head kick. Swept-sphere hit traces against head/chest/leg hurtboxes, using the same geometry the pose solver draws. Strikes that start close stop on the target instead of passing through it.
- One connection per strike (enforced and tested). Hitstop scaled by impact. Single-slot 0.22 s input buffer that never overlaps moves.
- Defence: high guard, body guard, perfect-block window, guard break, slips L/R/pull-back, leg checks (hurt the kicker), feints, counter windows and counter damage.
- Regions: head daze → knockdown, body damage → stamina drain and liver-shot knockdown, leg damage → slower footwork.
- Combo routes (cancel recovery on contact), combo callouts.
- Four data-driven styles (Balanced, Boxer, Muay Thai, Wrestler) and four fighters (Clepto, TP, Nak Muay, Grappler).
- All tuning in `Resources/Octagon/CombatData.json` (exported on setup, editable without code).
- Broadcast fight camera with side hysteresis, clinch/ground framing, shake and FOV punch.
- Mobile input: floating stick + simultaneous multitouch buttons; keyboard and gamepad share the same command path as the CPU.

### Milestone B — grappling, AI, structure
- Clinch: entry, knees/elbows/short punches, trips, pummel/break meter, cage press, referee break.
- Takedowns: level change shot, sprawl reaction, slams, pounce on knocked-down opponent.
- Ground: guard/mount, ground punches/elbows, pass, sweep/escape, referee stand-up, unanswered-strikes TKO.
- Utility AI with perception delay per difficulty (Easy/Normal/Hard), readable windups, anticipation guard, punishes, sprawl reactions, combo plans, feints, footwork policy and range per style.
- Multi-round fights (1/3/5 × 90 s), knockdowns (3 in a round = TKO), KO/TKO, three judges with unanimous/majority/split decisions and draws.
- Pause, restart, rematch, fighter select. Training: Sparring (no KOs), Defense drill, Pads with stats.
- Submissions are **not** implemented (backlog). Animation/asset needs listed in `Docs/Animation-Asset-List.md`.

### Milestone C — presentation and device
- Original Octagon Clash arena built at runtime: textured canvas with emblem and wordmarks, diamond chain-link fence (fades between camera and fighters), padded posts, apron, stands, truss lighting and centre-hung board.
- Instanced crowd (3D near, card far) with density by quality and excitement on big moments.
- Synthesized impact/whoosh/block/check/thud/bell sounds and a crowd loop (placeholders for recorded audio). Impact flashes. Announcer callouts.
- KO slow motion and replay with two camera cuts.
- Responsive landscape HUD (scales to 1600×760 reference, safe-area aware): health with damage ghost, stamina, leg damage, status, clock/round, context-sensitive touch labels, menus, pause help, results with stats and judges' cards, round-break screen, F1 debug overlay.
- Quality presets: Performance (30 fps, 80 % resolution, no shadows; mobile default), Balanced (60 fps, 90 %), Quality (60 fps, 100 %, shadows). Material templates are real assets so URP keeps their variants on device.
- Build menu: Android APK (release / development+profiler) and iOS Xcode export to `Builds/Build002`, app ID `com.christopherhoffmanfilms.octagonclash.unitypreview`, version 0.2.0 build 2, landscape only, SHA256 build-info file.

### Tools and verification
- Menu **Octagon Clash**: open native fight, open Build 001, validate, generate scene/assets (never overwrites), export data, animator controller template, model slots (asks before replacing), builds, verify.
- `OctagonCI.RunAll` batch entry: scripted rule tests, 12-fight CPU-vs-CPU soak with invariants (no NaN, no teleport, inside cage, ≤1 connection per strike, consistent states), determinism check and screenshots to `Logs/OctagonCI`.
- Docs: `Docs/Build002-QA-Checklist.md`, `Docs/Animation-Asset-List.md`, `Docs/Backlog.md`.

### Verified for this commit (Unity 6000.7.0f1, Windows, batch mode)
- Both assemblies compile with 0 errors. There are 0 warnings in the Octagon code.
- `Octagon Clash/Setup/Generate Native Scene & Assets` produced the scene, materials and CombatData.json in this commit.
- `OctagonCI.RunAll`: **PASS 76 / FAIL 0**, exit code 0. That covers guard, slip→counter, check, buffer/cancel, feint, clinch + referee break, takedown/ground/stand-up, sprawl, KO, training no-KO, decision, determinism, Pads/Defense drills, and a 12-fight CPU soak with all invariants holding. In the soak, 7 fights were finished and 5 went to decision; each fighter threw about 30–50 strikes per 90 s round.
- 14 screenshots (menu, neutral, jab, body kick, block, check, slip, clinch, ground, KO, results, pause, CPU-vs-CPU) were rendered and looked at.
- **How:** run on a scratch copy of this project with `com.unity.ai.assistant` removed from that copy's manifest. In this Unity version, `com.unity.ai.assistant 2.9.0-pre.2` (pinned in `Packages/manifest.json` since the initial commit) fails Unity's analyzer with `UAC0020`, and that stops all project scripts from compiling. This branch does **not** change your manifest. See README.

### Not verified by this commit
- Interactive Play mode in the Editor by a person (feel, touch and gamepad input), device play, frame rate, thermals, APK install, Xcode archive/IPA.

## Build 001 — foundation (unverified preview)
- Added isolated play scene, native C# gameplay/preview stage, multi-touch HUD and editor build tools.
- Added source GLB staging/extraction utility and project-specific setup instructions.
- Original saved scenes, legacy game repositories and release tags preserved.
- Pending Unity compile, Play, Android APK, native iOS and actual hardware validation.
