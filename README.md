# Octagon Clash — Unity

**Development preview, not a release.** Unity 6000.7.0f1, URP 17.7.0. The original Babylon game and its releases are untouched.

| Build | Branch | Scene | Menu |
|---|---|---|---|
| **019 — Overhaul** (current) | `build-019/overhaul` | `Assets/Scenes/OctagonNative.unity` | **Octagon Clash > Open Octagon Clash (Build 019)** |
| 018 — Finish Him | `build-018/finish-and-ground-school` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 018) |
| 017 — Cage Wars | `build-017/cage-wars` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 017) |
| 016 — Main Event | `build-016/main-event` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 016) |
| 015 — New Models | `build-015/new-models` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 015) |
| 014 — Fight Night Broadcast | `build-014/fight-night` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 014) |
| 013 — Career 2.0 | `build-013/career-2` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 013) |
| 012 — Ground Game | `build-012/ground-game` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 012) |
| 011 — Damage & Share | `build-011/damage-and-referee` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 011) |
| 010 — Knockouts & Hands | `build-010/knockouts-and-hands` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 010) |
| 009 — Graphics Upgrade | `build-009/graphics-upgrade` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 009) |
| 008 — Submissions | `build-008/submissions` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 008) |
| 007 — Wow Factor | `build-007/wow-factor` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 007) |
| 006 — Fight Feel | `build-006/fight-feel` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 006) |
| 005 — Elite | `build-005/elite` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 005) |
| 004 — Next Level | `build-004/next-level` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 004) |
| 003 — Owner Art & Front End | `build-003/owner-art` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 003) |
| 002 — Native Combat | `build-002/native-combat` | `Assets/Scenes/OctagonNative.unity` | (same scene; on that branch the menu says Build 002) |
| 001 — Fight Night (regression baseline, unchanged) | `build-001/foundation` | `Assets/Scenes/Build001.unity` | **Octagon Clash > Open Build 001** or **TBC Tools > Open Build 001** |

## Build 019 — Overhaul
How the game feels, sounds and plays: a sound mixer and comfort settings, a corner coach, planted feet, a danger heartbeat, the teep and a fairness pass over the roster. The full list is in `CHANGELOG.md`, the plan in `Builds/Plans/Build-019-overhaul-plan.md`.
- **Settings › SOUND & COMFORT:** music, hits, crowd and announcer volumes (the music ducks under the announcer), screen shake full/low/off, fewer flashes, large text, coach tips on/off.
- **Your corner:** when you keep eating head shots, get taken down, lose grip battles or get stuck underneath, a short tip with your own buttons shows once things calm down. Two a fight at most, each tip once.
- **The teep:** hold the stick back and press KICK. A push kick to the belly that shoves him back to kicking range, and stops a shot, a rush or a flying knee dead.
- **The question mark kick:** feint (tap BLOCK as a strike starts), then KICK at once. It looks like a body kick and lands on the head.
- **CAMERA: CLOSE / NORMAL / WIDE** in Settings › SOUND & COMFORT: CLOSE makes the fighters bigger on a phone.
- **Each fighter has his own taunt and win pose**, and the final round gets a championship-round look.
- **Danger:** nearly out, you hear your heartbeat and the screen edge pulses red until you recover.
- **Feet:** a planted foot no longer slides forward under the fighter (at most 1.8 cm, was 3.9), and you hear the footsteps.
- **Fairer roster:** Muay Thai's kicks and Hayden's punches retuned after 4,320 CPU fights per test (Muay Thai 66% → 61% wins, Hayden 15% → 22%).
- **The career save** keeps a backup; a damaged save comes back from it.
- **Version 0.19.0 (19).**

### First run (Build 019)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-019/overhaul`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 019)**, then Play.
4. Open **Settings › SOUND & COMFORT**. In a fight, hold the stick back and press KICK when he rushes or shoots.
5. Nothing needs setting up in the Inspector: everything is made by code at runtime.

Verified for this build, on Unity 6000.7.0f1 in batch mode in two project copies:
- a clean import and compile: no script errors;
- the whole CI suite: part 1 367 of 367, part 2 191 of 191, part 2 on a notched iPhone shape 191 of 191;
- the Build 019 labs, all passing: `teep019` (18 checks: the push, the stopped shot, rush and flying knee, the sole on the belly of every body), `qmark019` (it lands 47 times in 80 against CPUs that guard it as a body kick, against 19 for the plain head kick), `camera019`, `final019`, `coach019`, `comfort019`, `save019`, `danger019`, `feet019`, `warm019`;
- every older lab: 1,264 of 1,282; the failures were rerun beside Build 018's code and fail there too, except STAND & BANG (fixed) and fewer decisions (a question for you, below);
- the robot playing the Windows build by touch: 257 of 262, the two layout finds fixed; the rest came from other programs loading the computer while it played.

Not verified: interactive Play on your machine, and playing on a phone (the IPA is built from this commit for you to test).

Questions for you: fights go to the judges in about 8% of CPU fights (knockouts are common), and exhibition fights can put a flyweight (Hayden) against a heavyweight. Both are left as they are until you say.

## Build 018 — Finish Him
Finishing a man who is down, a real tutorial for the ground, a submission battle for each control style, the HD icons and the living idle. The full list is in `CHANGELOG.md`, the plan in `Builds/Plans/Build-018-plan.md`.
- **He's down:** when you drop him, the screen says **HE'S DOWN! PUNCH OR GRAB TO FINISH HIM!** and those buttons glow gold. A punch or GRAB jumps on him; 6 unanswered shots on the mat and the referee stops it. Covering up (BLOCK) stops the count.
- **Submissions feel different on each layout:** ROLL & LOCK (Strike Wheel), TIMING NEEDLE (Pro Arc), TRACE THE GRIP (Swipe Pad), GRIP PRESSURE (Diamond). Escaping is the same battle from underneath. **Settings › SUBMISSIONS** lets you pick any of them.
- **Ground School** in the Training Camp: eight short lessons from the takedown to a real round, with a partner who goes along and your progress kept.
- **The position map** on the right while on the mat: where you are (BACK, MOUNT, SIDE, HALF GUARD, GUARD) and the button for the next spot. The pause menu has **MOVES** pages for every position.
- **HD icons** on the buttons, from your Gemini pack (the old icons stay as the fallback).
- **The living idle:** the fighters breathe and shift their weight in stance (your Cascadeur take). It stays out of git as your art, in `Assets/TBC/Octagon/Art/Animations/Local/`; without that file the game uses the Build 017 stance.
- **Fixed:** the knockout thud now comes when the body hits the mat, and gloves and shins no longer sink into a raised shoulder.
- **Version 0.18.0 (18).**

### First run (Build 018)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-018/finish-and-ground-school`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 018)**, then Play.
4. Knock a fighter down and punch him while he is down. Then **Training Camp › Ground School**, and try each layout's submission in **Settings › SUBMISSIONS**.
5. Nothing needs setting up in the Inspector: everything is made by code at runtime.

Verified for this build, on Unity 6000.7.0f1 in batch mode in two project copies:
- a clean import and compile: no script errors;
- the whole CI suite, all passing: part 1 367 of 367, part 2 191 of 191 (the two fails carried since Builds 015 and 016, the knockout thud and the glove in TP's shoulder, are fixed);
- the Build 018 labs, all passing (361 checks): `finish018`, `grip018` (each battle won by good play, never by idling or bad play), `griphud018`, `school018` (every lesson passed, none by standing still), `schoolhud018` (the map, the lesson panel and the MOVES pages on a phone screen), `idle018` (the living idle on the mat, a planted foot moving at most 3.9 cm a step);
- the robot playing the finished game by touch: 268 of 268, no errors, no T-poses, no jumps.

Not verified: interactive Play on your machine, and any phone build (none was made for this build yet).

## Build 017 — Cage Wars
The fight against the cage, and the sliding feet you saw. The full list is in `CHANGELOG.md`, and the plan (with the asset and Cascadeur notes) in `Docs/Plan-Build017.md`.
- **The feet step:** a planted foot stays on the mat until it steps, with short shuffle steps the way you move. It used to slide at 1.2 m/s; now it slides 0.00 to 0.06 m/s.
- **Pinned on the fence:** in the clinch by the fence you can **lean** on him (push toward him: it drains him), throw the **knee to the thigh** (LOW) or shoot a **double leg against the cage** (LEVEL + GRAB).
- **The fight for underhooks:** the held man's GRAB pummels. It works far more often while the other one is throwing. Winning both hooks on the fence **switches** you round, so his back is on it.
- **Getting off it:** BLOCK in time on a cage shot is a **whizzer**. BREAK while moving sideways circles off. Backed up in the open, **SLIP to the side pivots out** (the button says PIVOT).
- **On the mat:** a shot that drives him into the fence lands more often, ground and pound hits harder with his head on it, and halfway up the fence the top man can **take the back** (LEVEL + GRAB). He turns away from the fence and goes down to his hands and knees.
- **The fence moves:** it bulges behind a pinned back, shakes and rattles when someone is slammed into it, and the camera shakes a little.
- **The broadcast:** a low camera by the cage while someone is pinned, a crowd that builds, four announcer cage calls (text until recorded) and highlights of cage slams and reversals.
- **The CPU** traps you on the fence, presses when you are backed up, and uses every one of these moves.
- **Version 0.17.0 (17).**

### First run (Build 017)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-017/cage-wars`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 017)**, then Play.
4. Clinch a fighter by the fence (GRAB close to him), then try LEVEL + GRAB, LOW, and push toward him. Let the CPU back you up and tap SLIP with the stick to the side.
5. Nothing needs setting up in the Inspector: everything is made by code at runtime.

Verified for this build, on Unity 6000.7.0f1 in batch mode in two project copies:
- a clean import and compile: no script errors;
- the whole CI suite. Part 1: 366 of 367. The one fail is the knockout landing sound, which comes a little after the ragdoll lands; it fails the same way on the Build 016 code. Part 2: 190 of 191. The one fail is the known Build 015 issue (Clepto's cross sinks 6.8 cm into TP's shoulder);
- the new labs, all passing: `footwork017` (every body), `rules017` (15 checks, including 16 CPU fights that used 9 of the 11 cage moves), `cage017` (every body pinned: back on the fence, fence bulging), `wall017` (the climb and the back take, no jumps), `broadcast017` (the low camera and the announcer calls);
- the robot playing the finished game by touch: 263 of 263, no errors, no T-poses, no jumps.

Not verified: interactive Play on your machine, and any phone build (none was made for this build yet).

## Build 016 — Main Event
One big build to play for a while. It has your four fixes from the phone test, hits with weight, a tutorial, recorded sound, a smarter CPU, new moves, things to chase, and skin tones for the fighter you create. The rebuilt models wait for you, as you asked. The full list is in `CHANGELOG.md`, and the scan your Gemini prompt asked for is in `Docs/Research-Build016.md`.
- **Fixes:** the face-off stands them half a metre apart (they were nose into nose), original knockdown calls, Ben is a middleweight, and the career save has a backup.
- **Knockouts fall for real:** the knocked-out fighter drops limp with his own weight onto the mat or against the fence, and the replay shows the same fall. Punches from planted feet hit harder. Badly hurt fighters are called ROCKED, and enough leg kicks take the leg away (he limps).
- **FIRST NIGHT** (main menu, gold until you finish it): a coach walks you through 15 steps, from moving to a submission, then one real round.
- **Recorded hit sounds** (free CC0 sounds from Kenney) under the game's own.
- **A smarter CPU** learns your habits (your favourite opener, your shots, your leg kicks), reads them, makes a plan for each round, and its corner says the plan between rounds.
- **New moves:** the calf kick (LOW with LEVEL), the spinning back kick (KICK right after a kick misses), the D'Arce choke and the Brabo choke. All four are in the career's camp too.
- **CHALLENGES** (main menu): a daily challenge with a streak, an eight-man Grand Prix, and 30 trophies. **PHOTO MODE** is in the pause menu.
- **Skin tones** in the career's look page: LIGHT, OLIVE, TAN, BROWN, DARK BROWN and DEEP. TAN and BROWN suit a Mexican fighter, DARK BROWN and DEEP an African American one.
- **Version 0.16.0 (16).**

### First run (Build 016)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-016/main-event`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import (the 25 new sounds come in).
3. **Octagon Clash > Open Octagon Clash (Build 016)**, then Play.
4. Try **FIRST NIGHT**, then **CHALLENGES > DAILY CHALLENGE**. In a fight, pause and pick **PHOTO MODE**. In **CAREER**, create a fighter and change the **SKIN TONE** row.
5. Nothing needs setting up in the Inspector, the Animator or a ScriptableObject: everything is made by code at runtime.

Verified for this commit, on Unity 6000.7.0f1 in batch mode in two project copies:
- a clean import and compile of the project: no script errors;
- the whole CI suite: part 1 367 of 367, and part 2 190 of 191. The one fail is the known Build 015 issue (Clepto's cross sinks 6.8 cm into TP's shoulder).
- the new Build 016 labs, all passing:
  - the calf kick, the spinning back kick, the D'Arce and the Brabo;
  - the CPU learning a jab habit (it read 34 of 78 jab openers and answered more of them later);
  - the KO ragdoll: never under the floor, lying within 0.31 m of the fighter's spot, still by the replay, the replay keeping the fall, and the thud when the body lands;
  - FIRST NIGHT played through six times with the buttons it names, every step to the real round;
  - the daily challenge, the Grand Prix (three wins to champion) and the trophies;
  - the six skin tones, PHOTO MODE in the pause menu, and the 25 recorded hits loaded;
- the older finish and landing labs with the new KO fall: 77 of 77.

- the robot playing the finished game by touch: it found a ragdoll clean-up bug, now fixed and checked by `ragdoll016`. On the fixed game it passes 262 of 262 with no errors, no T-poses and no jumps. Its longest hitch (3.8 s, during the random taps) came while two other Unity programs and an upload were running, so it says nothing sure about the phone.
- the APK and the unsigned IPA (Xcode on GitHub's macOS runner: BUILD SUCCEEDED), made from the commit with that fix, in `Builds/Build016`.

Not verified: interactive Play on your machine, and installing or playing either build on a phone.

## Build 015 — New Models
Your rebuilt Clepto and TP are in the game with their finger skeletons, and the gloves bend with their fingers. Since the merge, every other fighter's gloves do too. The full list is in `CHANGELOG.md`. After the merge, the APK and the iPhone IPA were built from main at 831accf.
- **The new Clepto and TP:** your Meshy models, made phone-sized (40,000 triangles each, 2048 maps) with every bone kept: 59 each, with three in every finger and the thumb.
- **Gloves that bend with the fingers:** the game's MMA gloves go on their hands and follow the animation's fingers: open hands, relaxed hands, the fingers curling as they stretch or gesture. The guard and the punches keep the game's tight fists, so every punch lands closed.
- **Your new animations:** a new walk for every walk, an idle for your fighter on the career's create-a-fighter and FACE pages and another in the corner between rounds, the flying knee with an animation of its own, two more head kicks (a roundhouse and a spinning one) and a second head hit in the rotation, and a kip-up off the back. Seven more are in the project for later (`Docs/Animation-Asset-List.md` says why).
- **All the other animations** play on the new skeletons too, and the ones with finger motion move the gloves' fingers.
- **Finger bones for everyone else (added after the merge):** the other 12 bodies (Ben, Shane, Hayden, Joseph, Blake, James, Justus and the five create-a-fighter bodies) now carry Clepto's finger bones, fitted to their hands, so their gloves open, relax and curl with the animations too. Their gloves sit exactly where they did, at the same size, and nothing else in their animations changed. The referee and the doctor keep their posed hands. When each one's rebuilt model comes in, it brings its own fingers.
- **Their faces and bodies measured again:** the cuts, bruises and swelling (Build 011) sit on the new faces, and TP's white glasses stay clean when he's cut. How they lie on the mat, the clinch knee, the belt and the kicks were fitted to the new bodies. Clepto's locs hang 7 cm down his back, so when he's on his back they go into the mat.
- **Feet on the mat:** the walk, the relaxed stand and your idles now stand on the mat on every fighter. They were lifted as high as the bent-knee fight stance, so with straight legs the feet floated: up to 5 cm in your idles and on the walkout.
- **For your next models:** `Docs/New-Models.md` says what to send (the Meshy zip as it comes, no gloves on the model) and what happens to it.
- **Version 0.15.0 (15).**
- **Known:** Clepto's cross on the new TP lands on his face, but the bottom of the glove sinks into TP's raised lead shoulder (6.8 cm; the fight camera doesn't see it). The fix, a trapezius in every fighter's body model, is for the next build.

### First run (Build 015)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-015/new-models`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import (Clepto, TP, the 15 new animations, and the other 12 bodies with their new finger bones).
3. **Octagon Clash > Open Octagon Clash (Build 015)**, then Play. Behind the main menu, Clepto and TP fight in their new bodies.
4. In **FIGHT NIGHT**, pick Clepto against TP. Watch the hands in the walkout and in the corner between rounds, where the gloves open and curl with the animation's fingers. Throw head kicks (KICK with LEVEL held) to see the new takes, and rush in (the stick pushed all the way toward your opponent) then KICK for the flying knee. Knock someone down and watch the get-up: about half the time, a fighter with more than 35 health kips up.

Phone builds are made as for Build 005 below, with the `build-015/new-models` branch and `Builds/Build015/`. The APK is `Builds/Build015/OctagonClash-Build015-0.15.0.apk` and the IPA `Builds/Build015/OctagonClash-Build015-0.15.0-unsigned.ipa` (sign and install it with Sideloadly, as before).

Verified for this commit (the finger bones for the other 12 bodies, after the merge):
- the whole CI suite in batch mode on Unity 6000.7.0f1, with and without the iPhone 14 Pro Max notch: 367 + 191 checks, and all pass but one, Clepto's cross on TP (the known issue above);
- this build's labs and the older labs that look at the bodies, the hands and the broadcast, drawn with the phone's render profile and the notch: 266 checks, all passing. They cover the finger skeletons and the gloves on them (now on every body: all 14 have their 30 finger bones, every glove sits where it did at the same size, and Ben's and a created fighter's gloves follow the idle and the walk), the new clips, each take of the head kick, the walk and the feet on the mat, lying on the back, the face marks, the ground game, the referee and the doctor;
- every body's wrists, forearms and gloves through all 61 animations, before and after the change: the same on all 14 bodies;
- a second project copy importing the committed files, as your Unity will: the 12 bodies get their finger bones as they import, every avatar is valid, and the files it makes again come out the same;
- the robot playing the finished game by touch in a project copy: 261 checks, no errors, no T-poses and no jumps. Its frame times don't count this time: other heavy programs were running on the PC, and the game froze for seconds in a different place in each of two runs (in the second, a 10-second freeze on a menu failed one timing check);
- the Android APK builds (127 MB, version 0.15.0 (15), arm64, Android 8.0 or later, debug-signed like the earlier ones, with your blood splatters and SHARE's file provider in it; SHA-256 `0ffa1deb1d71e100bed870f4cee22cf238e43c50564d1c05c6d9a13cae6bdcd0`);
- the unsigned iPhone IPA was built from the export of 831accf on a GitHub macOS runner with Xcode 26.3, on the first try (136 MB, version 0.15.0 (15), iOS 16 or later; SHA-256 `5e9e749f7551ba28478d1b673b1a480efcd23b39f11a28ee2f01a44fe2237fe8`). SHARE's iPhone code (Build 014's `OctagonShare.mm`) compiled there for the first time, after a syntax check on Windows;
- for the first commit of this build (643eb40), the robot playing the finished game by touch in a project copy, with nothing else running: 262 checks, no errors, no T-poses and no jumps, through the walkouts and face-offs, a fight to the finish with the referee raising the winner's hand and HIGHLIGHTS, a title fight with a round break, a watched fight, the submission class, training, a career's first fight and five fights in a row. 15 frames took over 70 ms, most as a screen came up (the longest 535 ms, the results), against 158 in Build 014's run, which had a compile beside it.

Not verified: interactive Play on your machine, and the APK and the IPA on a phone. Nothing since Build 010 has run on a device yet: the new models and their gloves, the ground game, the career's new pages, the broadcast, and SHARE (the clip, the share sheet and Save to Photos).

## Build 014 — Fight Night Broadcast
The last of the three builds you approved for 012 to 014: a fight night that plays like a broadcast, with your ideas for the referee and the doctor in it. No APK or IPA was handed over: you'll decide whether the phone test comes before Phase 1 or after it. The full list is in `CHANGELOG.md`.
- **The referee** is a character of his own: a black REFEREE shirt and black nitrile gloves with fingers, never a fighter. During a round he stays on the far side of the fighters, out of the camera's way, and steps in only for his moments: the face-off, the start, a doctor's check, a stoppage, and raising the winner's hand.
- **The ringside doctor** comes in only for a deep cut over an eye or an eye swollen shut, a few times in a hundred fights. The referee calls TIME, or the doctor checks the cut in the corner between rounds, and then it is "FIGHT ON!" or "THE DOCTOR HAS SEEN ENOUGH!", a TKO by doctor stoppage.
- **The face-off** before every fight: nose to nose in the middle of the cage, the referee between them, and three camera cuts. **"And the winner"** after it: the referee raises the winner's hand before the results come up.
- **Highlights:** after a fight with moments worth seeing again (two or more), HIGHLIGHTS on the results plays the best of them, up to 30 seconds, with the finish last. A career fight's reel is kept and plays again from the record book.
- **SHARE on iPhone and Android:** after a KO, TKO or submission the finish is filmed upright as a vertical clip (720 x 1280) with the titles on it (KNOCKOUT, the blow, the round, the winner, the Motor City MMA badge), plus a **KO poster** (1080 x 1920). The phone's share sheet offers both. iOS no longer asks to record the screen.
- **The announcer:** every line the announcer and the referee can say is in `Docs/Announcer-Script.md`, with how to record it. Drop a recording into `Assets/TBC/Octagon/Resources/Octagon/Voice/` as `<ID>.wav` and the game plays it at its moment. Until then the text shows as before.
- **The five create-a-fighter stance pictures** were rendered again with the Build 010 fists. Your photos of the roster are untouched.
- **Version 0.14.0 (14).** Career saves from Build 013 still load.
- **Phase 1 prep:** `Docs/Phase1-Prep.md` lists what only you can record or gather for Builds 015 to 017: your voice, a motion capture shot list (hit reactions and knockout falls first), and walkout music.

### First run (Build 014)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-014/fight-night`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 014)**, then Play. In **FIGHT NIGHT**, pick two fighters, watch the walkout and the face-off, and win by knockout to see the referee raise your hand. On the results, try **HIGHLIGHTS**. (SHARE only shows on a phone: the PC has no video writer for it.)
4. To hear your own voice: record a line from `Docs/Announcer-Script.md` (for example `ANN_KO.wav`), put it in `Assets/TBC/Octagon/Resources/Octagon/Voice/`, and Play again.

Phone builds are made as for Build 005 below, with the `build-014/fight-night` branch and `Builds/Build014/`.

Verified for this commit:
- the whole CI suite in batch mode on Unity 6000.7.0f1: 367 + 191 checks pass on the final code, and with the iPhone 14 Pro Max notch on the code before the last two fixes, which change nothing in the screen's layout (two older checks now expect the face-off after the walkout and "and the winner" after the replay);
- this build's labs on the final code, drawn with the phone's render profile and the notch: the referee, the face-off, the doctor, the stoppage, a minute of the referee keeping out of the way, the highlights and Build 011's face lab, 142 checks; SHARE (30 checks: the clip, the poster, the share sheet and every way it can fail) and the announcer (15) again after their last fixes;
- a test APK built in a project copy (IL2CPP, 113.8 MB): the SHARE library for Android compiled with Gradle, and its three Java classes and its file provider are in the APK. It was not handed over or installed on a phone;
- the robot playing the finished game by touch in a project copy: 262 checks, no errors, through the walkout and the face-off, a fight to the finish with the referee raising the winner's hand and HIGHLIGHTS, a title fight with a round break, a watched fight, training, a career's first fight and five fights in a row. Its pictures showed the last two fixes (the face-off's side and the highlights' clock), made after its run and checked by the labs and the suite. The frame rate was not judged: a compile ran beside it.

Not verified: interactive Play on your machine, and anything on a phone. The iPhone's half of SHARE (`Plugins/iOS/OctagonShare.mm`) only compiles on a Mac, so it has not been compiled yet; the iOS cloud build would be its first test. No voice recordings exist yet, so the announcer was tested with stand-in sounds.

## Build 013 — Career 2.0
The second of the three builds you approved for 012 to 014: the career remembers what happened to your fighter. As agreed, no APK or IPA this time: the phone test comes after Build 014. The full list is in `CHANGELOG.md`.
- **Damage that lasts.** The face a fight leaves heals over the weeks: swelling goes down week by week, a cut is stitched and needs three to seven weeks, and every cut leaves scar tissue. Fight before a cut has healed and a clean shot can open it again ("THE CUT OVER THE LEFT EYE REOPENS!"); scar tissue splits sooner. **FACE** on the week page shows your fighter close up with the marks, how long each needs and the doctor's word on the next fight. RECOVERY heals it a little faster.
- **Flashy moves learned in camp, levels 1 to 3:** the flying knee, the superman punch, the spinning back fist, the knee into the shot, the up-kick, and five holds (triangle, kimura, guillotine, americana, arm-triangle). **TRAIN > MOVES**: each needs a skill, and a lesson is played (45 seconds with a partner, graded) or quick. Until you learn a move you cannot throw it; at level 3 it hits harder and knocks out more often. A new career knows its style's move. Every opponent has a set of their own, shown on the fight card, and the CPU throws only those. Fights outside the career are as before.
- **Rivals.** A loss makes the winner your rival (trash talk can too). They call you out in the news, and the rematch is a main event with a bigger purse (THE REMATCH or GRUDGE MATCH). Beat them to settle it.
- **Fight week of a big fight** (a title fight, the rival, five rounds, the Fight House final): FIGHT NIGHT goes through a **press conference** (SHOW RESPECT, TRASH TALK or WALK OFF: hype, followers, and how the opponent comes out: composed, fired up or rattled) and the **weigh-in** (miss weight and 20% of the purse goes to them).
- **Records.** Every fight goes into the **RECORD BOOK** (from the standings page), with your records: wins by knockout, submission and decision, title fights and defenses, the longest reign, the best streak, the fastest finish. A champion's fights are billed DEFENSE #n, and the division has a record for title defenses to break.
- **Hall of Fame.** A finished career goes into the Hall of Fame book; a great one is inducted (first ballot for the best). HALL OF FAME is on the career's first page.
- **Version 0.13.0 (13).** Career saves from Build 012 still load (they keep the moves their skills allow).

### First run (Build 013)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-013/career-2`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 013)**, then Play. **CAREER**: on the week page try **TRAIN > MOVES** and a lesson, and **FACE** after a fight. A title fight or a fight with your rival starts with the press conference and the weigh-in. **RANKINGS > RECORD BOOK** has every fight.

Phone builds are made as for Build 005 below, with the `build-013/career-2` branch and `Builds/Build013/`, but none was made for this build.

Verified for this commit:
- the whole CI suite in batch mode on Unity 6000.7.0f1: 367 + 191 checks pass, with and without the iPhone 14 Pro Max notch;
- the labs `rules013` and `career013` (11 checks and a picture of every new screen) and Build 011's face lab, drawn with the phone's render profile;
- the robot playing the finished game by touch in a project copy: 251 checks, no errors, through MOVES, a lesson page, FACE and the record book.

Not verified: interactive Play on your machine, and anything on a phone (no APK or IPA was built for this build).


## Build 012 — Ground Game
The first of the three builds you approved for 012 to 014. As you asked, no APK or IPA this time: the phone test comes after Build 014. The full list is in `CHANGELOG.md`.
- **Half guard and side control.** PASS now goes one step at a time: guard, half guard, side control, mount. Underneath you fight back the same way, one step at a time: SHRIMP out from under side control, back to the full guard from half guard, SWEEP from the guard or half guard.
- **Back to the feet:**
  - **up the fence:** in the guard, pull the stick away from him to scoot on your back to the fence; with your back against it, fill the escape bar (ESCAPE) and you sit up and walk up the cage into a clinch;
  - **technical stand-up** in the open: post a hand, swing the leg through and stand up out of reach;
  - the one on top can **DRAG DOWN** a man who is getting up, for a moment in the open and all the way up the fence (harder the higher he gets).
- **Ground and pound by position:** shots hit harder the better the position (weakest from the guard, hardest from the mount), and from side control LOW KICK is a **knee to the body**.
- **Standing over him:** the one on top can **STAND** up out of the position. The other one stays on his back with the feet up and can **UP-KICK** (a diving man can be knocked out by it), or stand up; the standing man can **DIVE IN** back into the guard.
- **Two new holds** with the grip battle: the **arm-triangle** (side control with LEVEL, or half guard) and the **americana** (side control). The submission class teaches all seven holds.
- **The CPU** uses all of it: it passes, shrimps, sweeps, walks up the fence, stands up, drags you back down, up-kicks, dives in, knees from side control and goes for the new holds.
- **The help line** at the bottom of the screen says what to do in each new position, on top and underneath (for example "HALF GUARD — TAP ARM TRIANGLE, OR PASS TO SIDE CONTROL").
- **Version 0.12.0 (12).**

### First run (Build 012)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-012/ground-game`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import.
3. **Octagon Clash > Open Octagon Clash (Build 012)**, then Play. Take him down (GRAB), then PASS a few times: half guard, side control, mount. For the new holds: **TRAINING CAMP > SUBMISSION CLASS**, which now teaches all seven.

Phone builds are made as for Build 005 below, with the `build-012/ground-game` branch and `Builds/Build012/`, but none was made for this build.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on two scratch copies of the project: 545 checks in the two halves of the suite (354 and 191), and both halves again with the free area of an iPhone with a notch;
- the Build 012 labs (65 checks), with the phone's render profile (run before the last fixes to the names under ROUND 1 and the SLIP flick, which they do not touch; the suite and the robot ran on the final code):
  - every fighter of the roster (14 pairs) in half guard (at rest and punching), side control (at rest, with an elbow and with a knee), on the way up the fence, on the back with the feet up and with the up-kick, measured on the skin: no skin more than 4.6 cm into the mat (shins 5), both bodies on the mat, and no more than 6 cm of one body in the other;
  - all seven holds make him tap, and all seven fit every skin of the roster;
  - the rules of the ground game, from PASS one step at a time to the up-kick into a dive, and the CPU fights, with the numbers in `CHANGELOG.md`;
  - the submission class: 28 of 28 players who do what the screen says learn all seven holds (72 s on average, 76 s the slowest), and by touch on a phone (77 s) and a tablet (68 s) and with a keyboard (73 s) there is a line and a gold button at every step;
- the pictures were looked at: half guard, side control (at rest, punching, the elbow and the knee), the wall-walk, the technical stand-up and the drag, on the back with the up-kick and the dive, the pass ladder, the escapes, the americana and the arm-triangle;
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: settings, all four touch layouts, the three presets, a fight to the finish with its replay, a title fight with a round break, a watched fight, the submission class (all seven holds in 85 s), an armbar cranked to the tap and a rear-naked choke fought off, training, a career up to its first fight, six fights in a row and 130 seconds of random taps: 244 checks passed, with no error, T-pose or jump, and no words over words. Its first run had found a title fight's two long names under KICK (fixed above). Run alone on the PC, it counted 10 frames over 70 ms, the longest 226 ms as a walkout begins (Build 011: 19). Its last run, with the same game, counted more, all in five minutes in the middle of the run: something else on the PC was likely busy then (not proven). A CPU wins a grip battle now and then against every tap on the gold (it did in two of its runs, and once in Build 010): the robot then tries again, as a player would.

Not verified: interactive Play on your machine, and anything on a phone (no APK or IPA was built for this build).

## Build 011 — Damage & Share
After the Build 011 plan you approved. You took the referee and the doctor out of this build (both are in `Docs/Backlog.md` for later) and asked for no APK or IPA this time. The full list is in `CHANGELOG.md`.
- **Faces show the fight:**
  - clean head shots redden the side of the face they land on; the redness turns to bruising, then swelling, and an eye can swell shut;
  - cuts open over the brows, on the bridge of the nose and under the eyes, and bleed down the face; elbows cut most, a jab hardly ever does, and skin that has been hit cuts more easily;
  - noses bleed over the lip;
  - the replay and the results show the marks of the fight.
- **Damage changes the fight:**
  - a closing eye, or blood running into it, lets more shots through on that side: with an eye shut, about a fifth of jabs get through a held guard on that side ("DIDN'T SEE IT!");
  - the CPU goes after the closing eye;
  - the cutman works between rounds: he wipes the blood away, closes the cuts part way (they bleed about half as fast) and brings the swelling down a little; the round card's stats say what he did;
  - the results have a CUTS OPENED row.
- **Face Damage Tool** (Octagon Clash > Face Damage Tool, no Play needed): pick a fighter, set the damage by hand or jump to a stage, turn the head, move the eye, nose and mouth marks, and **Validate all**.
- **SHARE KO on the iPhone:** after a knockout, TKO or submission the results have a red **SHARE KO** button. It replays the finish without the HUD, records it with the iPhone's screen recorder and opens the share sheet (Photos, Messages, Instagram...). The first time, iOS asks whether the game may record the screen. Not on Android or the PC yet.
- **Version 0.11.0 (11).**

### First run (Build 011)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-011/damage-and-referee`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import. The fighter models import again once (they are now readable, for the face layer).
3. **Octagon Clash > Open Octagon Clash (Build 011)**, then Play. Fight a few rounds to see the marks come up. To see them without fighting: **Octagon Clash > Face Damage Tool** (pick a fighter and press the stages).

SHARE KO only shows in an iPhone build, which this round doesn't make. Phone builds are made as for Build 005 below, with the `build-011/damage-and-referee` branch and `Builds/Build011/`.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on two scratch copies of the project: 533 checks in the two halves of the suite (345 and 188), and both halves again with the free area of an iPhone with a notch. The suite compiles the game's scripts as an Android and an iPhone build would, so the iPhone side of SHARE is type-checked;
- the Build 011 labs (156 checks), with the phone's render profile:
  - all 15 bodies get their face layer from the marks set by hand, and the tool's Validate all finds every one in order;
  - on every fighter of the roster a shut eye swells out, the nose and the other eye swell, the marks darken the shut eye and fade out before the layer's edge, and a cut over the eye bleeds;
  - each shot marks the side it lands on (orthodox: jab and lead hook on the right of the face, cross, uppercut and head kick on the left; the other way round for a southpaw);
  - a clean 10-point shot cuts 7.0% of the time with an elbow, 0.7% with a hook and 0.26% with a jab (a hook on a beaten face 1.6%);
  - with the right eye shut, 22% of jabs from that side get through a held guard (none of 160 with both eyes open), and crosses and body shots are still blocked;
  - the cutman, the bleeding, the CPU going after the closing eye, the same fight from the same seed, and the CPU fights in `CHANGELOG.md`;
  - a repaint of a face takes 4.6 ms in the Editor and allocates nothing;
  - SHARE (with a stand-in for the iPhone's recorder): offered after a KO, TKO or submission, not after a decision or in training; nothing of the HUD on the screen while iOS asks or in the 12.6-second clip; the results come back without counting the fight twice; a refusal, a failure and no answer go back to the results with a line; the plugin is set to the iPhone alone with ReplayKit, and an iPhone build's `Info.plist` gets the Save Video line;
- the pictures were looked at: every fighter clean, after rounds 1 and 2 and beaten, from the front, three-quarter and the side; the results with SHARE KO and with the refusal line; a frame of the clip;
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: settings, all four touch layouts, the three presets, a fight to the finish with its replay, a title fight with a round break, a watched fight, the submission class, an armbar cranked to the tap and a rear-naked choke fought off, training, a career up to its first fight, six fights in a row and 130 seconds of random taps: 237 checks passed, with no error, T-pose or jump. The memory is the same after each of the six fights (149 materials every time, so the faces leave nothing behind). Its pictures run at 60 frames a second, and it counted 19 frames over 70 ms (Build 010: 74), the longest 191 ms as the title comes up.

Not verified: interactive Play on your machine. No APK or IPA was built, so nothing was tried on a phone: the marks on the phone's GPU, the cost of a repaint on the phone, and SHARE KO (the screen recorder, iOS's question, the share sheet and Save Video) are untested. The share bridge (`OctagonShare.mm`) is Objective-C++ that only the Mac compiles; it will be compiled with the next IPA.

## Build 010 — Knockouts & Hands
After your hand screenshots and your hand overhaul brief, with the running knees, combos, quicker knockouts and the uppercuts and knees from the clinch you asked for. The full list is in `CHANGELOG.md`; the research is in `Docs/Research-Build010.md`.
- **Real hands in your glove:**
  - Why they looked wrong: no fighter model has finger bones, so nothing could ever bend a finger, and Builds 006–009 drew a rigid glove with its fingers bent once (thin hooks, gaps, the thumb sticking out). It was also 1.2 to 1.85 times too long for most fighters' hands.
  - Now each hand has 16 bones inside your glove, which bends with the fingers. Nine hand poses: guard fist, striking fist, parry, clinch grip, grappling grip, submission grip, knocked out, relaxed and open.
  - In a fist the fingers are packed and the thumb lies across the index and middle fingers. Each hand is sized to the fighter's own and keeps their skin colour.
- **Hand Pose Tool** (Octagon Clash > Hand Pose Tool, Editor only): pick a fighter and a hand, switch poses, turn every joint (the thumb too), slow motion, glove on or off, bone check, save per-fighter profiles.
- **New strikes:**
  - the stick pushed all the way toward your opponent on the screen rushes in (keyboard: W tapped twice and held); then KICK is the FLYING KNEE and CROSS the SUPERMAN PUNCH;
  - KICK as he shoots (watch for the dip) is a KNEE INTO THE SHOT;
  - HOOK right after a miss is the SPINNING BACK FIST;
  - in the clinch, UPPER is the uppercut and KICK with LEVEL the knee to the head.
  The buttons say what they will do.
- **Knockouts when you get it right:**
  - a perfectly timed counter, a loaded punch, a leap or spin that lands, or a knee into his shot can end it on the spot (a flash knockout) or drop him;
  - the third clean shot of a combo dazes more, and follow-ups come faster;
  - in CPU fights about 7% end in a flash knockout, and knockouts are more common overall, while submissions stay (the numbers are in `CHANGELOG.md`);
  - switching head and body breaks through a guard;
  - every fighter has his own combo (pause to see yours).
- **The finish:** a longer impact freeze, the finish named (FLYING KNEE KO), a third replay angle, a rocked screen that pulses when you are hurt, and a corner tip between rounds.
- **RULES** in Settings: STANDARD, KO MODE or STAND & BANG (no clinch, no takedowns).
- **The phone:** FRAME RATE: 120 now works on a 120 Hz iPhone (ProMotion on); haptics per strike.

### First run (Build 010)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-010/knockouts-and-hands`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import (the new hand model and its maps come from Git LFS).
3. **Octagon Clash > Open Octagon Clash (Build 010)**, then Play. For the hands: **Octagon Clash > Hand Pose Tool** (no Play needed: pick a fighter and a hand).

Phone builds are made as for Build 005 below, with the `build-010/knockouts-and-hands` branch and `Builds/Build010/`. The APK is `Builds/Build010/OctagonClash-Build010-0.10.0.apk`.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on two scratch copies of the project: 533 checks in the two halves of the suite (345 and 188), and both halves again with the free area of an iPhone with a notch;
- the Build 010 labs (91 checks): the hand file (16 bones, nine poses, the left hand the mirror image of the right), each pose reached in its moment on Clepto and TP (guard, jab, block, clinch, ground, hold, knocked out), the new hands on all 14 fighters, and posing both hands allocates nothing (7 µs a frame on this PC); each new strike in its moment; the knockout odds; and the balance below;
- in pictures rendered in the game, with the same cameras and lights before and after: Clepto's and TP's guard from the front, the palm, the side, the knuckles and three-quarter; the guard, a jab, a block, the clinch, the ground, a submission and knocked out, each from three-quarter, the palm and the front; the nine poses; the roster and the training partners. Before: Build 009's rigid glove (bent hooks, gaps, the thumb out). After: packed fingers, the thumb across the index and middle fingers;
- the new strikes filmed from the broadcast camera and the side: the flying knee in the air into the head, the superman punch, the knee meeting the shot, the spin and then the back fist, the clinch uppercut, and the knee with the head pulled down onto it; a flying knee that ends it is called FLYING KNEE KO;
- the fights between CPUs: over the rules tests' 144 fights, 100 knockouts or TKOs, 27 submissions and 17 to the judges (Build 009's rules: 84, 33 and 27); flash knockouts end 8 of 108 roster fights (7.4%); KO MODE ends the same fights in 121 s instead of 167 s; STAND & BANG has no clinch, takedown or hold;
- the punches on every fighter against the next one, at arm's length and close in, with the fist at its true size: the glove lands on the skin or the guard; the worst hook to the head is 2.9 cm in with 12% of the glove out of sight (Build 009: 5.0 cm and 25%, into a wrestler's trapezius), and the blocked cross touches the guard at 1.5 cm (Build 009: 1.3 cm);
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: settings, all four touch layouts, the three presets, a fight to the finish with its replay, a title fight with a round break, a watched fight, the submission class, an armbar cranked to the tap and a rear-naked choke fought off, training, a career up to its first fight, six fights in a row and 130 seconds of random taps: 237 checks passed, with no error, T-pose or jump, and the memory is free again after every fight. The frame rate in its pictures matches Build 009's (59 a second), and a fight throws away as little memory a frame (874 bytes in half the frames, as in Build 009). It counted more frames over 70 ms (74; Build 009: 9), on every screen, menus included; a development build showed each of them spent on something different (2D physics the game doesn't use, the UI layout, waiting for the next frame), which is the PC busy with other programs, not the game. Its first run, with the APK compiling on the same PC, lost the armbar's grip battle (frames up to 4.6 s long); on the quiet PC it won it;
- the Android APK builds (107 MB, version 0.10.0 (10), arm64, Android 8.0 or later, debug-signed; SHA-256 `515ffab3d571dae2eb9478cf68aae5ef503228ae68fd11fea8d315a5fe04ca7c`);
- the iOS Xcode project exports (version 0.10.0 (10), iOS 16 or later, Core Haptics linked, and 120 Hz allowed on ProMotion iPhones);
- the unsigned iPhone IPA was built from the export of commit eb353ce on a GitHub macOS runner with Xcode 26.3 (116 MB, version 0.10.0 (10), iOS 16 or later; SHA-256 `b5cc1e3829b1c91195c7e964270977d1463dbe4e6c728a79635190932d9057b7`);

Not verified: interactive Play on your machine, and the APK and the IPA on a phone. The rush on the touch stick, the keyboard's walk at 80%, 120 Hz and the haptics per strike have not been felt on a device. Known limits of the hands: the skin is smooth (no knuckle creases), and TP's open hand stays a little longer than his model's (the new hand is never made smaller than ×0.76).

## Build 009 — Graphics Upgrade
While the owner tests Build 008 on their iPhone. The full list is in `CHANGELOG.md`.
- **The look of your reference picture:** the broadcast camera higher and closer, looking down on the pair over the white canvas; a long lens that keeps the pair sharp and softens the stands; a cleaner grade (the skin was orange, the canvas cream); the key light from the camera's right, as in the reference; wet skin with a sweat sheen on every fighter; wear on the canvas; a dark fence.
- **Your gloves:** every fighter wears your black Meshy glove with the wrap in the corner's colour, closed into a fist with the fingers in each fighter's skin colour. Clepto's "Cash Out" patches are gone (his photos still show the gloves he wore in them).
- **A packed arena:** a crowd made from the game's own bodies that sits, films, claps and stands up for the big moments; painted decks with an LED ribbon round the bowl; shafts and moving beams of light in the haze; house lights that go down for the walkouts; soft shadows for the fighters in PERFORMANCE.
- **Fighter select:** the training partners are gone. Finish a career (retire) and your fighter joins the roster, marked CAREER.
- **PERFORMANCE fixed:** the stretched, cut picture from your screenshot is gone (it came from dynamic resolution; the presets now use URP's render scale).
- **Submissions you can find:** TRAINING CAMP opens with a SUBMISSION CLASS that walks you through all five holds; the button to tap turns solid gold in every fight; the help line is bigger and says the way step by step.
- **No APK or IPA in this round**, as asked.

### First run (Build 009)
1. In GitHub Desktop: **Fetch origin**, then **Current branch > `build-009/graphics-upgrade`**.
2. Open the project in Unity 6000.7.0f1 from Unity Hub and let it import (the new arena pictures and the glove model come from Git LFS).
3. **Octagon Clash > Open Octagon Clash (Build 009)**, then Play. For the class: **TRAINING CAMP** (it opens on SUBMISSION CLASS until you have put on a hold).

Phone builds are made as for Build 005 below, with the `build-009/graphics-upgrade` branch and `Builds/Build009/`.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on two scratch copies of the project: 532 checks in the two halves of the suite (345 and 187), and both halves again with the free area of an iPhone with a notch;
- the look lab against your reference picture, with the PC's and the phone's render profiles: the canvas measures 202/193/185 where the reference has about 196/192/183 (Build 008: 173/160/145), and the dark past the fence, the skin and TP's back were measured the same way; in PERFORMANCE both fighters cast a soft shadow;
- the stands: 1,228 people in one mesh, all turned to the camera; 15 with their arms up in a quiet moment, 1,088 after a big one;
- the other screens with the phone's render profile (122 checks): the walkouts and the tale of the tape, finishes and replays, training, create-a-fighter, the career, and the venue from five places (the walls of the stands now face the cage from everywhere);
- fighter select: nine fighters and the place for your own, no training partner (they are still in the career gym); a retired career's fighter joins with their record, honours and pictures, fights six CPU fights, is still there after a restart, and CAREER OVER takes them out and back; sixteen fighters fill two pages on a phone and a tablet;
- the submission class: 28 of 28 simulated players who do what the screen says learn all five holds (49 s on average), on a phone, a tablet and a keyboard, with a line and a gold button at every step; TRAINING CAMP opens with it until you know how;
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: the full tour passed 237 checks twice, with no error, T-pose or jump; under DirectX 12 the three presets are whole (Build 008's way zoomed PERFORMANCE 1.58 times, as on your phone); the submission class by touch, five holds in 61 s. One of the two full runs paused 1.5 s once as the career opened; the second, timed run did not (its longest pause was 0.2 s, at the title screen);
- the pictures were looked at: the reference against Build 008 and Build 009, the close-up and the arena, PERFORMANCE beside BALANCED, the gloves, the menus, fighter select and the class.

Not verified: interactive Play on your machine. No APK or IPA was built in this round, so nothing was tried on a phone; how the new arena looks and runs on your iPhone is still to be seen.

## Build 008 — Submissions
After the owner's Build 007 iPhone test. The full list is in `CHANGELOG.md`.
- **Submissions:** SUB is on the KICK button wherever a kick did nothing before (the button shows a padlock and says SUB). The armbar from the mount; the rear-naked choke from the back (a mounted fighter who turns away gives up the back, and GRAB takes it); the triangle from the bottom of the guard, or with LEVEL held the kimura; and the guillotine on a head that comes in low, or from the clinch.
- **The grip battle:** a panel over your right-hand buttons, no ring round the fighters. A needle sweeps the gauge: tap any button while it is on the gold to crank the hold (or to peel it, when you are the one caught). A tap off the gold slips, so mashing does not work. Your bar races the other one's: the attacker's to the tap, the defender's to the escape, and the hold ends after five seconds. Skill, the position, stamina and damage set how wide each gold is. Between two CPU fighters about one hold in five ends in a tap, and about one fight in four ends in a submission.
- **Holds on every body:** each hold is measured on all 14 fighters. The choking forearm lies across the throat of whoever is caught, nobody kneels in the canvas, and the guillotine sinks the hips of a tall fighter to a short one.
- **The finish:** the one caught taps three times with the free hand, in slow motion with the light show, then the replay from two cameras; the results say **SUBMISSION · ARMBAR · ROUND 2**. On the phone a tap-out is a squeeze that rises (Core Haptics on iPhone).
- **Career:** a twelfth skill, SUBMISSIONS (your Build 007 save gets it from your ground game), a JIU-JITSU session that rolls with a wrestler, and submissions in the records, the news and the simulated fights.
- **Clepto:** one Clepto with his photo pose, like everybody else; the second look is gone and so is the LOOK button.
- **MMA gloves:** modelled open-finger gloves with the fingers in each fighter's own skin colour, made in Blender by `Tools/make_mma_glove.py`. Clepto's say "Cash" and "Out" in black script on a tan patch, like the gloves in his photo.
- **A real crowd:** recorded crowd sound (an arena bed, cheers, a roar and a chant) that warms up with the big moments; quieter in training, silent in the menus. Credit: "Free Crowd Cheering Sounds" by Gregor Quendel, CC BY 4.0 (`CREDITS.txt`, and on the main menu).
- **A little blood:** in the phone builds made on the owner's PC the stains on the canvas are the owner's own Asset Store splatters (`Tools/local_blood.py`; not in this repository). Settings > BLOOD still turns it off.
- **Tester overlay:** tap the build line on the main menu five times quickly (or press F1) for frame rate, memory and what the fight and the CPU are doing. The same again turns it off.

### First run and phone test (Build 008)
Same as Build 005 below, with the `build-008/submissions` branch, the **(Build 008)** menu items and `Builds/Build008/`. The APK is `Builds/Build008/OctagonClash-Build008-0.8.0.apk`.

For the blood from your own Asset Store pack in a phone build made on your PC, run this once in the project folder before building (it needs Pillow: `pip install pillow`):

```
python -I Tools/local_blood.py
```

It finds "Blood splatter decal package" in Unity's Asset Store download cache and puts three of its splatters in the git-ignored `Assets/TBC/Octagon/Local/`. Without it the game draws its own stains, as before.

To see the tester overlay on a phone, tap the build line at the bottom of the main menu five times quickly.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on two scratch copies of the project: 504 checks in the two halves of the suite (345 and 159), and both halves again with the free area of an iPhone with a notch;
- the submission tests (51 checks): SUB gives each hold in its own position and nothing where there is none; a perfect hold taps in about four seconds, not at once; a perfect defender escapes; mashing does not finish a hold; an untapped hold runs out after five seconds; each escape leaves the fighters where the hold left them; the gold is wider for the better position and grappler and against a hurt, tired man; the back take; training taps; the bell in a hold; the haptics;
- in 48 CPU-against-CPU fights (the twelve pairings with four sets of seeds): 20 knockouts, 3 TKOs, 12 submissions and 13 decisions;
- the career checks (29), including the save from Build 007 that gets the SUBMISSIONS skill on load;
- the hold labs: all five holds between Clepto and TP, both ways round, from the start of the hold to the tap and the release; and each hold on all 14 fighters against the next one on the roster, measured on the skin (the choking forearm 7 to 11 cm from the middle of the drawn neck, the kneeling knees 4 to 5 cm over the mat, nothing deeper in the canvas than Build 007 allowed);
- the glove, crowd, tester-overlay, finish and grip-panel labs, and the gloves, holds, blood, overlay, finish and grip panel again with the phone's render profile and an iPhone's notch;
- the grip panel on an iPhone, a 16:9 phone and a 4:3 tablet, each also with an iPhone's notch: it lies over none of the buttons, and no words lie over other words while Clepto's armbar starts and is cranked to the tap, or while TP's choke starts and after Clepto has fought out of it; after the tap the panel and its help line are gone, and from the back the plates say BACK TAKEN and BACK CONTROL;
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: settings, all four touch layouts, a fight to the finish with its replay, a title fight with a round break, a watched fight, training, a career up to its first fight, an armbar cranked to the tap and a rear-naked choke fought off, six fights in a row and 130 seconds of random taps and swipes: 198 checks passed, no error, no T-pose or jump, and the memory is free again after every fight;
- the screenshots were reviewed: every hold on every fighter, the grip battle on each screen shape, the tap, the replay and the results, Clepto's "Cash" and "Out" gloves, the gloves on every fighter, the canvas blood, the tester overlay, and fighter select with Clepto's photo;
- the Android APK builds (106 MB, version 0.8.0 (8), arm64, Android 8.0 or later, debug-signed; SHA-256 `931750c766bf79f7b86fb21495fdb776ed89d7757b15b0df9ab3230fb24d690c`), with the owner's blood splatters in it;
- the iOS Xcode project exports (version 0.8.0 (8), iOS 16 or later, Core Haptics linked, the owner's blood splatters in it);
- the unsigned iPhone IPA was built from the export of commit 23570a7 on a GitHub macOS runner with Xcode 26.3 (115 MB, version 0.8.0 (8), iOS 16 or later; SHA-256 `e9216fa2c998010dccfa1ab72123ccea09fae975f1d3cede278ef0d7489ed7d5`). The first run, from 594b62d, stopped on a macro in the haptics bridge (`OctagonHaptics.mm`, which only Xcode compiles); 23570a7 fixes it, and the fixed file was first checked with clang for an iPhone on Windows;

Not verified: interactive Play on your machine, and the APK and the IPA on a phone. The grip battle by thumb, the squeeze of a tap-out and the crowd have not been felt or heard on a device.

## Build 007 — Wow Factor
After the Build 006 phone test. The full list is in `CHANGELOG.md`; the research behind it is in `Docs/Research-Build007.md`.
- **The owner's arena and cage:** the Meshy arena with its two walkout ramps and screen stages, and the Motor City MMA cage in the middle. The arena's UFC logos are replaced with Motor City MMA art. The stands are full of people who look about and put their arms up after a big shot (they were capsules).
- **Ramp walkouts:** each fighter walks down their own ramp under a follow spot, fist in the air (a reigning champion with the belt on), then the **tale of the tape** with the new pose photos. Tap to skip to the next part, or SKIP to go straight to the fight.
- **New fighter photos:** portraits and full-body poses for TP, Ben, Joseph, Shane, Justus, Blake, James and Hayden. Clepto's photo is still to come; until then the full-body picture is the 3D model in the fight stance.
- **Takedowns:** a real double leg from motion capture of two people: level change, knee slide, drive through the legs and into the guard, with the other fighter carried down. The attacker used to fly right through the opponent.
- **Ground and pound, redrawn:** in closed guard the top fighter kneels in the guard and strikes down from posture; in mount they sit on the belly. The bottom fighter covers, strikes back, bridges and sweeps, and a reversal turns both over on the mat without standing up. Everybody really lies and kneels on the mat now: each body model has its own measured depth and leg length (they used to hover up to 17 cm over it).
- **Clinch:** a real collar tie: the fighter in control stands tall and pulls the other's head down to the chest; elbows, short punches, the press against the fence, and a knee under the ribs that folds the other one over it.
- **Kicks that land:** the shin lies on the thigh, the ribs or the neck and comes back the way it went; it used to swing right through the other fighter. A body kick folds them sideways, a low kick takes the lead leg, and a check lifts the shin to meet it.
- **Punches that land:** the glove meets the jaw, the chin, the ribs or the guard and stops there. It used to stop up to 14 cm before the face, and a body shot went right into the belly.
- **Feet on the mat:** everybody's soles stand on the canvas. Most fighters were 3 to 4 cm inside it, and up to 11 cm in the clinch.
- **Defence and counters:** a block timed just before a punch lands parries it; SLIP flicks left, right or back; parries, slips, checks and perfect blocks open a counter window and the punch buttons glow gold.
- **Power punches:** hold a punch button to charge it, release to throw.
- **Lights out:** a hard counter, a loaded punch or a head kick on a fighter who is already badly hurt can end the fight in any round.
- **Circling:** the fighters circle and switch sides.
- **Camera and light:** the sparring shot no longer cuts heads off, heads stay clear of the callouts, feet stay in the picture when both fight by the fence on the camera's side (the camera rises over them like a crane), fighters by the fence are lit from the camera side, and the centre logo is printed into the canvas instead of lying on it as a black disc.
- **Knockdowns and stoppages:** a knocked-down fighter lands where the punch sends them, props themselves up and gets up from there; the fence stops a fall; a pounce goes to the body. A fight stopped on the mat ends on the mat, with the winner stepping clear.
- **Round breaks:** the fighters walk back to their corners and catch their breath while the ring card girl carries the card for the next round. The touch buttons go away until the next bell.
- **Finishes like a broadcast:** the knockout in smooth slow motion with nothing else on the screen; the camera glides round to the winner, arms up under a spotlight, with fans of light in their colour behind the cage. After a title fight they wear the belt round the waist (it used to be strapped across the chest). Then a wipe with the Motor City MMA badge, and the replay from the side and from behind the winner. On a phone a tap now skips it.
- **Cleaner hits:** a hit flashes as a small star burst instead of a ball, and callouts like COUNTER! no longer lie across the fighters' faces.
- **Smoother:** going from one move to another takes the time a body needs, so nobody snaps from pose to pose. A fighter rocked by a head kick folds, comes up again and sways; before, they sank almost to the mat and popped upright.
- **The full picture on phones:** every phone used to start on the PERFORMANCE preset: 30 fps, no shadows, no glow, half the lights. Recent phones now start on BALANCED (60 fps, shadows, bloom, light beams), and a phone that can't hold the frame rate in a fight steps down by itself. **Settings > QUALITY** overrides it. Bodies also shade the mat where they touch it, and the skin bends as on a computer: on phones it was torn at the armpits and stuck out in spikes at the waist.
- **Touch layouts:** STRIKE WHEEL (the new default, from the owner's radial pad), PRO ARC, SWIPE PAD and DIAMOND, a see-through floating stick, and a customizer with size, opacity, grid snap, haptics and left-handed options.
- **Pause screen:** how to fight on the device in your hands, with the new moves. The fight pauses by itself when a call comes in.
- **Screens that fit:** every screen keeps clear of an iPhone's notch and home bar. The start screen shows both fighters in the light and from head to toe, and WATCH CPU vs CPU shows the fight without buttons over it. Long names get smaller letters instead of running into the next line.
- **Create a fighter:** the fighter stands next to the menu and changes as you choose, with close-ups for hair and shorts. 10 hair styles made of strands (or a shaved head) in 9 colours, 10 shorts colours in 4 patterns. The finished fighter gets a head shot and a full-body picture for the career screens and the tale of the tape. CHANGE LOOK in the career screen does the same for a fighter you already have. The lists of career mode scroll with a swipe, and BACK and NEXT always stay in view.

### First run and phone test (Build 007)
Same as Build 005 below, with the `build-007/wow-factor` branch, the **(Build 007)** menu items and `Builds/Build007/`. The first import adds the arena and cage (about 23 MB) and can take a few minutes. The APK is `Builds/Build007/OctagonClash-Build007-0.7.0.apk`.

If the arena ever shows untextured or grey, run **Octagon Clash > Set Up Venue Import**: it reapplies the import settings and the materials.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on a scratch copy of the project: 451 checks, including the Build 007 checks (parries, power punches for the player and the CPU, slips, circling, the venue, the ramp walkout with real steps, the tale of the tape, the takedowns, smooth changes from move to move, the ground and clinch labs, the touch layouts) and the Android and iOS player-script compiles;
- the screenshots were reviewed: fighter select with the new photo squares, the versus screen, both ramp walkouts and the tale of the tape, the arena and cage, a takedown (both ways round, by the fence, out of the clinch, and one that is sprawled on), closed guard and mount, a sweep and a bridge-and-roll, the clinch, a fighter rocked by a head kick, the light show at a knockout, the title belt on every fighter, the STRIKE WHEEL and the other layouts, the charge ring, the counter glow, the hit flash, both replay cameras, the layout customizer, the pause screen on a phone and a tablet, and the create-a-fighter screen with every hair style and the shorts;
- the ground lab checked closed guard both ways round (Clepto under TP, and TP under Clepto): the bottom fighter's legs wrap the waist of the top fighter, who kneels and punches in a ground-and-pound arc;
- the skin of all 14 fighters was measured against the mat: lying and kneeling in the guard, in the mount and after a stoppage, and both soles in the stance, stepping, under a jab and a kick, in the clinch and on the walkout;
- a knee in the clinch was measured on the skin of every fighter against the next one on the roster: it reaches the belly and never goes through;
- so were the low, body and head kick, and the checked and blocked ones for five pairs: the leg touches the body when it lands and stays out of it;
- and the glove in seven punches, at arm's length and close in, and into a guard: it touches the skin when it lands and stays on it;
- the phone's own render profile was compared with the desktop's in the Editor (picture and skin), standing, on the mat and through a fight between two CPU fighters (the captures before Build 007 only showed the desktop's);
- in 12 CPU-against-CPU fights, 6 ended inside the distance and 6 went to the judges;
- a robot (`Tools/robot`) played the finished Windows program of this code by touch, with the phone's render settings: settings, all four touch layouts, a fight to the finish with its replay, a title fight with a round break, a watched fight, training, a career up to its first fight, six fights in a row and 130 seconds of random taps and swipes: 170 checks passed, no error, and the memory is free again after every fight;
- the Android APK builds (107 MB, version 0.7.0 (7), arm64, Android 8.0 or later, debug-signed; SHA-256 `36631542021d8de35e7ad6e9646dba7d13d52e4569b81574d6b5e1ed535f5092`);
- the iOS Xcode project exports;
- the unsigned iPhone IPA was built from that export on a GitHub macOS runner with Xcode 26.3 (116 MB, version 0.7.0 (7), iOS 16 or later; SHA-256 `13e9a371d7c3cbc2bfa7c69e92018f803f1c847e0c9cfed150a352640f15e9d8`);
- the owner played that IPA on their iPhone and reports that it plays great.

Not verified: interactive Play on your machine and the Android APK on a phone. The touch layouts, the charge ring, the haptics, and the frame rate and heat on BALANCED have not been reported on one by one.

## Build 006 — Fight Feel
The fighting, after the first iPhone test. The full list is in `CHANGELOG.md`; the open-source boxing and MMA projects studied are in `Docs/Research-Build006.md`.
- **Punches rebuilt from body mechanics:**
  - every standing punch turns the hips and shoulders, shifts the weight, pivots the rear foot and lands on the opponent's chin or body, and the other glove stays on the chin;
  - Clepto's left no longer spins the whole body round: the mirrored clips swapped the feet;
  - hooks come in with the elbow up, and body shots dip.
- **Gloved fists:** padded 4 oz gloves with a strap in each fighter's colour replace the open, slap-boxing hands.
- **Smoother:** pose changes (combos, hits, blocks) blend out over about 0.1 s instead of popping.
- **New touch buttons:** glass buttons colour-coded by family (punches red, kicks amber, defence blue, grappling green) that glow when pressed, in two arcs round BLOCK. Saved layouts move to the new arcs once and keep their size, opacity and hand.
- The startup sequence is unchanged.

### First run and phone test (Build 006)
Same as Build 005 below, with the `build-006/fight-feel` branch, the **(Build 006)** menu items and `Builds/Build006/`. The APK is `Builds/Build006/OctagonClash-Build006-0.6.0.apk`.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on a scratch copy of the project: 180 checks, including the 12 new Build 006 checks and the Android and iOS player-script compiles;
- the screenshots were reviewed: gloves at a jab's impact, the new buttons idle and pressed, the swipe scheme, the left-handed mirror and the layout editor;
- the strike lab filmed every standing strike, Clepto against TP, from three cameras, and the frames were reviewed;
- the Android APK builds;
- the iOS Xcode project exports;
- that export builds into an unsigned iPhone IPA on a GitHub macOS runner (Xcode 26.3): 96 MB, arm64, version 0.6.0 (6).

Not verified: interactive Play on your machine, and the APK or IPA on a phone. The punches were reviewed in time-stepped captures, not at full speed on a device.

## Build 005 — Elite
Career mode, new touch controls, haptics, smoother frame pacing and a drop-in path for licensed mocap. The full list is in `CHANGELOG.md`; the research behind it is in `Docs/Research-Build005.md`.
- **Career: Motor City Fight House** (main menu > CAREER). An original reality-show format; all of its people and companies are invented.
  - **Create** a fighter: name, body, division, style, stance, 15 attribute points.
  - **The house:** get in through a casting fight, pick a coach, win the tournament for a contract. Or grind the regional circuit.
  - **Pro:** climb a living division with weekly rankings, offers, rivals, titles, money, hype and followers.
  - **Every week:** train 3 sessions (play pads, defence or sparring as 45-second drills for bigger gains), handle story events, cut weight, and fight. SIM CAMP skips ahead.
- **Controls:** **CONTROLS: SWIPE** (tap jab, swipe up cross, sideways hook, down uppercut, hold block) or BUTTONS. The **touch layout editor** lets you drag and size every button, set opacity, mirror for left-handed play, and reset.
- **Haptics:** Android vibration, iOS Taptic Engine and gamepad rumble for hits, blocks, knockdowns, KOs, takedowns and the bell. **Settings > HAPTICS** sets STRONG, LIGHT or OFF.
- **Smoother:** the fight HUD makes no garbage per frame. **Settings > FRAME RATE** sets AUTO, 30, 60 or 120.
- **Graphics (Quality preset):** lens-flare streaks from the arena lights and motion blur on strikes.
- **Mocap:** put licensed clips in `Assets/TBC/Octagon/Art/Animations/Local/` (git-ignored), named `Move__anything.fbx`. They become extra takes of that move. See `Docs/Mocap-Pipeline.md` for names, sources and licences.
- **Fixes before the first phone test:**
  - shorts no longer flap toward the elbows, and fists no longer trail strips toward the wrists;
  - no more wind-like crowd noise or whooshes, and a quieter, unclipped mix;
  - the "Holiday Havoc" theme on the menus;
  - graded portraits and less plastic skin;
  - an Editor haptics bug fixed.

### First run (Build 005)
1. In GitHub Desktop: **Fetch origin**, switch to `build-005/elite`, **Pull origin**.
2. Open the project in Unity 6000.7.0f1 and wait for the import.
3. **Octagon Clash > Setup > Generate Native Scene & Assets**. It adds lens flare and motion blur to the look profile if they are missing, and sets the iOS haptics plugin to iOS only.
4. **Octagon Clash > Open Octagon Clash (Build 005)**, press Play, choose **CAREER**.

### Phone test (Build 005)
- **Android:**
  - **Octagon Clash > Build > Android APK (Build 005)** (needs the Android build module) writes `Builds/Build005/OctagonClash-Build005-0.5.0.apk`.
  - Copy it to the phone, open it, allow installs from that app when Android asks, and install.
  - It installs as a separate preview app (`com.christopherhoffmanfilms.octagonclash.unitypreview`), signed with the debug key. It is for testing, not the Play Store.
- **iPhone:** Xcode on a Mac compiles the app; a free Apple ID signs it.
  - First, **Octagon Clash > Build > Export iOS Xcode project (Build 005)** writes `Builds/Build005/iOS-Xcode`.
  - **Without a Mac** (how Build 005 was built):
    - A private GitHub repository with a macOS build workflow turns the export into an unsigned IPA. It is private because the builds carry the owner's music and the fighters' likenesses.
    - Pack the export into that repository with `python Tools/zip_xcode.py --ci Builds/Build005/iOS-Xcode <build-repo>/xcode`, then commit and push.
    - The IPA comes back in about 5 minutes, as an Actions artifact and on the repository's `result` branch.
    - On Windows, install it with Sideloadly: plug in the iPhone, drag in the IPA, sign in with your Apple ID and press Start.
    - On the iPhone, turn on **Settings > Privacy & Security > Developer Mode**, then trust your Apple ID under **Settings > General > VPN & Device Management**.
  - **With a Mac:**
    - Zip the export with `python Tools/zip_xcode.py Builds/Build005/iOS-Xcode Builds/Build005/OctagonClash-iOS-Xcode.zip`, so Unity's build scripts stay executable.
    - On the Mac, unzip it and open `Unity-iPhone.xcodeproj`. Choose the **Unity-iPhone** target > **Signing & Capabilities**, tick **Automatically manage signing** and pick your Apple ID as **Team**.
    - Plug in the iPhone, turn on Developer Mode, and press **Run**.
  - With a free Apple ID the app runs for 7 days; install it again to renew it.
  - If there's no sound, check the ring/silent switch.

Verified for this commit:
- the Unity 6000.7.0f1 batch-mode CI passes on a scratch copy of the project (168 checks, including Android and iOS player-script compiles), and the screenshots were reviewed;
- the Android APK builds;
- the iOS Xcode project exports;
- that export builds into an unsigned iPhone IPA on a GitHub macOS runner (Xcode 26.3): 96 MB, arm64, version 0.5.0 (5);
- the owner installed that IPA on their iPhone with Sideloadly and reports that it works.

Not verified: interactive Play on your machine, the Android APK on a phone, and haptics, swipe feel and frame rate on phones.

## Build 004 — Next Level
A presentation and feel pass on top of Build 003. The fight rules are unchanged. The full list is in `CHANGELOG.md`.
- **Graphics:** broadcast-style post-processing (tonemapping, grade, bloom, depth of field on cinematic shots, SMAA), a rim light that follows the camera and a fill light for close-ups. Big hits punch the image, knockdowns flash, finishes desaturate.
- **Hit effects:** sweat spray, blood with canvas stains (**Settings > BLOOD** turns it off), canvas dust on takedowns, crowd camera flashes, skin that gets wetter each round.
- **Animation:** physical hit reactions (hooks turn the head, uppercuts snap the chin, body shots fold the torso), hit clips on the upper body only so the legs stay planted, knockouts that fall straight away in slow motion, breathing and fatigue, walkout taunts, reworked guard and mount poses.
- **Fight night:** walkout with tale-of-the-tape lower thirds, round banners, combo counter, slow-motion finish orbit and instant replay, round-break stats, a new results screen.
- **HUD and controls:** new fighter bars with a damage trail, button prompts that switch between keyboard, gamepad and touch as you play, colour-coded touch buttons, a Settings panel that works with a gamepad.
- **Audio:** layered synthesised impacts, a crowd that swells with the action, an "ooh" on big shots, stereo panning.

### First run (Build 004)
1. In GitHub Desktop: **Fetch origin**, switch to `build-004/next-level`, **Pull origin**.
2. Open the project in Unity 6000.7.0f1 and wait for the import.
3. **Octagon Clash > Setup > Generate Native Scene & Assets**. It adds only what is missing; on this branch the look profile and three particle materials are already committed.
4. **Octagon Clash > Open Octagon Clash (Build 004)**, then press Play. Pick **Fight Night** or **Title Fight** to see the walkout.

Verified for this commit: the Unity 6000.7.0f1 batch-mode CI passes on a scratch copy and the screenshots were reviewed (numbers in `CHANGELOG.md`). Not verified: interactive Play on your machine, frame rate on a phone, devices, APK or Xcode builds.

## Build 003 — Owner Art & Front End
Build 002's fight engine now runs with the owner's own art from the Babylon game. See `Docs/Art-Provenance.md` for every source file.
- **Fighters:** the 15 rigged GLB characters from the Babylon build (Clepto, Chris, TP, Ben, Shane, Hayden, Joseph, Blake, James, Justus, Courtney and the five create-a-fighter bodies), converted to FBX and imported as Unity Humanoid. Clepto's default look is `clepto` (beanie, beard, locs); `chris` is his ALT LOOK.
- **Animation:** your 45 Mixamo FBX clips (from Downloads) play on every fighter through Humanoid retargeting. Each clip also gets a mirrored copy for southpaw/other-hand strikes. A PlayableGraph driven by the simulation times every strike so its impact frame lands on the sim's hit frame. Arm and leg IK then lands it on the target. Clinch, ground and sprawl use the procedural poser, because no paired clips exist for them (listed in `Docs/Animation-Asset-List.md`).
- **Front end:** title screen (your title art, Motor City MMA badge, Anton font), main menu over the live 3D arena (Fight Night, Title Fight, Training Camp, Watch CPU vs CPU, Settings), fighter select with your portrait art and the Babylon roster data (name, nickname, height, weight, record, stats), a VS card, and keyboard/gamepad/touch navigation.
- **Fight presentation:** your Motor City MMA canvas mapped onto the octagon, Fight Night banners on the apron, logo pads on the posts, a centre-hung board, the crowd photo behind the stands, portraits in the fight bars, your touch-control icons, Courtney walking the canvas between rounds, and the championship belt on the Title Fight winner.
- **Branding:** app icon (Motor City MMA lion), Android adaptive icon, splash with the badge, product name "Octagon Clash".
- **AI Assistant removed** from `Packages/manifest.json`. It no longer blocks compilation.

### First run (Build 003)
1. Open the project in Unity 6000.7.0f1. The first import converts 16 models and 45 animation files and can take several minutes.
2. **Octagon Clash > Setup > Generate Native Scene & Assets**. This builds the fighter prefabs and the animation library (`Resources/Octagon/AnimLibrary.asset`) and applies the icons. A Build 002 `CombatData.json` is backed up (`.v2.bak`) and replaced with the Build 003 roster.
3. **Octagon Clash > Open Octagon Clash (Build 003)**, then press Play.

Verified for this commit: the Unity 6000.7.0f1 batch-mode CI passes 81 of 81 on a scratch copy (details in `CHANGELOG.md`). Not verified: interactive Play on your machine, devices, APK or Xcode builds.

## Build 002 — Native Combat
A deterministic 60 Hz C# fight simulation (`Assets/TBC/Octagon/Runtime/Combat`) with render interpolation, a utility-AI opponent, procedural IK fighters, a runtime-built arena and a multitouch landscape HUD. Code lives only under `Assets/TBC/Octagon`. Build 001 files are not modified.

### AI Assistant package (resolved in Build 003)
Build 003 removes `com.unity.ai.assistant` 2.9.0-pre.2 from `Packages/manifest.json`, because it failed Unity's analyzer (`UAC0020`) and blocked all script compilation. On the Build 002 branch, remove it in *Window > Package Manager* if the error appears.

### First run
1. Open the project in Unity 6000.7.0f1. Wait for the import to finish.
2. **Octagon Clash > Setup > Generate Native Scene & Assets** (creates only missing files: material templates, `CombatData.json`, the scene, build-settings entry).
3. **Octagon Clash > Open Native Fight (Build 002)**, press Play. Pick fighters/mode on the select screen, press Enter or FIGHT.

### Controls
| Action | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Move (relative to opponent) | WASD | left stick | floating stick (left half) |
| Jab / Cross / Hook / Uppercut | J / K / U / I | X / Y / B / RB | JAB / CROSS / HOOK / UPPER |
| Body kick (head kick with LEVEL) / Low kick | O / L | A / RT | KICK / LOW KICK |
| Level change (body shots, head kick, body guard) | hold Shift | hold LB | hold LEVEL |
| Block (tap during own windup = feint) | hold Space | hold LT | hold BLOCK |
| Check low kick | Space + L | LT + RT | BLOCK + LOW KICK |
| Slip left / right / pull back | Q / E / S+slip | right stick L / R / down | SLIP (+ stick direction) |
| Clinch (close) · takedown (Level + grab) · sprawl · pounce | G | D-pad down / L3 | GRAB |
| Switch stance | X | D-pad up | — |
| Pause · restart · debug · mute | P/Esc · R · F1 · M | Start · Select | ❚❚ |

In the clinch and on the ground the touch labels change (KNEE, ELBOW, TRIP, PASS, ESCAPE…). From Build 004 the on-screen prompts show the keys, gamepad buttons or touch labels of the device you used last.

### Modes
Fight (1/3/5 × 90 s rounds, KO/TKO/decision with three judges) · Training: Sparring (no KOs), Defense drill, Pads · Watch CPU vs CPU. Styles: Balanced (Clepto), Boxer (TP), Muay Thai, Wrestler. CPU: Easy / Normal / Hard (difference in reaction delay, not in damage).

### Tuning
Every move, style, fighter and rule is data. Edit `Assets/TBC/Octagon/Resources/Octagon/CombatData.json`, then press Play. No code change is needed.

### Your models
Use **Octagon Clash > Assets > Save selected model as Clepto / TP / …**. These are the same `Assets/TBC/Resources/Characters/*` slots Build 001 uses, so prefabs you already saved are picked up. It never overwrites a prefab without asking. Without a prefab, a labelled procedural mannequin is used. See `Docs/Animation-Asset-List.md`.

### Verification
- **Octagon Clash > Validate Project**, and **Octagon Clash > Verify > Run combat tests + soak** / **Capture screenshots** (writes `Logs/OctagonCI/report.txt` and PNGs).
- Batch: `Unity.exe -batchmode -projectPath <project> -executeMethod TBC.Octagon.Editor.OctagonCI.RunAll -logFile <log>`
- Manual checklist: `Docs/Build002-QA-Checklist.md`.
- What was verified for this commit: Unity 6000.7.0f1 batch mode compiled both assemblies with no errors or warnings in Octagon code, generated the scene and assets, and ran `OctagonCI.RunAll` (results in `CHANGELOG.md`). The run used a scratch copy of this project with the AI Assistant package removed (see above). Not verified: interactive Play in the Editor, any device, APK or Xcode build.

### Device builds
App ID `com.christopherhoffmanfilms.octagonclash.unitypreview`, version 0.4.0 (build 4) on Build 004, landscape only.
- Android: switch the platform to Android in Build Profiles, then **Octagon Clash > Build > Android APK (Build 004)** → `Builds/Build004/OctagonClash-Build004-0.4.0.apk` + `build-info-android.txt` (SHA256).
- iOS: switch to iOS, then **Octagon Clash > Build > Export iOS Xcode project (Build 004)** → `Builds/Build004/iOS-Xcode`. Open it in Xcode on a Mac, set your signing team, Archive. No IPA is produced on Windows.
- Quality presets (pause menu or Settings): Performance 30 fps / 80 % resolution / no shadows / reduced post-processing (mobile default up to Build 006; since Build 007 recent phones start on Balanced) · Balanced 60 fps / 90 % · Quality 60 fps / 100 % / shadows / film grain.

---

## Build 001 — Fight Night (kept for regression)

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
