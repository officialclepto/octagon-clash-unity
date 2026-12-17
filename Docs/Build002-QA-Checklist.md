# Build 002 — Native Combat: QA checklist

Branch `build-002/native-combat`. Unity 6000.7.0f1 / URP 17.7.0 (unchanged).
Tick each box in the Unity Editor first, then on device. Write down anything that fails, with the round, time and what you pressed.

## 0. Safety checks (do these first)
- [ ] GitHub Desktop shows branch `build-002/native-combat`. `main` was not changed.
- [ ] Your local untracked folders (GeneratedControllers, Materials, prefabs, animations, GLBs) are still there after you switch branch.
- [ ] **Octagon Clash > Open Build 001 (regression baseline)** opens `Build001.unity`, Play still works the way it did before.
- [ ] Console has no red errors after Unity finishes importing.

## 1. Setup
- [ ] **Octagon Clash > Setup > Generate Native Scene & Assets** runs with no errors (it only creates missing files; it never overwrites).
- [ ] **Octagon Clash > Validate Project** lists every line as `OK`. Fighters with no prefab say "mannequin placeholder"; that is expected.
- [ ] **Octagon Clash > Open Native Fight (Build 002)**, press Play. The fighter select screen appears over a CPU-vs-CPU sparring session.
- [ ] No pink or invisible materials: mat, logo, chain-link fence, crowd, lights, fighters.

## 2. Menu / fighter select
- [ ] Arrow keys Left/Right change your fighter, Up/Down the opponent (or the ◀ ▶ buttons). The two can never be the same.
- [ ] MODE cycles FIGHT, TRAINING · SPARRING, DEFENSE DRILL, PADS, WATCH CPU vs CPU.
- [ ] CPU difficulty, ROUNDS (1/3/5) and QUALITY cycle. Enter or FIGHT starts.
- [ ] The fighter card shows the style (Balanced / Boxer / Muay Thai / Wrestler) and whether the model is your prefab or a placeholder.

## 3. Footwork and feel (Milestone A)
- [ ] W walks forward toward the opponent, S backs up, A/D circle around them. The fighter keeps facing the opponent.
- [ ] Movement speeds up and slows down smoothly. It does not slide like ice or snap to full speed.
- [ ] Feet plant and step. They don't skate during slow movement.
- [ ] X switches stance; the lead hand and lead foot swap.
- [ ] Walking into the fence slides along it. Nobody leaves the cage or passes through the other fighter.
- [ ] The CPU cuts you off when you circle along the fence (it steps across, it doesn't just follow).

## 4. Striking
- [ ] J jab, K cross, U hook, I uppercut, O body kick, L low kick each have a visible windup → strike → recovery.
- [ ] The glove or shin visibly reaches the head/body/leg when it connects. It does not pass through the opponent.
- [ ] Out of range the strike whiffs (WHIFF/no damage) and you are left open in the recovery.
- [ ] Every strike connects at most once (one damage number, one sound).
- [ ] Hold SHIFT: J/K/U go to the body, O becomes a head kick.
- [ ] Hitstop: clean hits freeze for a moment, heavy hits for longer. The camera shakes a little on heavy hits.
- [ ] Stamina drops with each strike and recovers when you reset. With low stamina, strikes are slower and weaker.
- [ ] Hit reactions differ by region: head snaps back, body shots fold, low kicks buckle the leg. Leg damage slows your movement.

## 5. Defence
- [ ] Hold SPACE: high guard. Head punches are blocked (BLOCKED, little damage). Body shots get through.
- [ ] Hold SPACE + SHIFT: body guard. It blocks body shots, but the head is open.
- [ ] Raising the guard just before a strike lands gives a PERFECT BLOCK and a counter window.
- [ ] Q / E slip left / right, S + slip pulls back. A well-timed slip makes the jab miss (SLIPPED).
- [ ] A strike thrown right after a slip, check or perfect block shows COUNTER and does extra damage.
- [ ] SPACE + L raises the lead leg to check. A checked low kick hurts the kicker (CHECKED).
- [ ] Tapping SPACE during your own windup feints (the strike is cancelled).
- [ ] Input buffer: pressing K during a jab gives exactly one cross after the jab. Strikes never overlap.

## 6. Combos
- [ ] Jab → cross, cross → hook, hook → cross/uppercut, jab → low kick, cross → head kick (SHIFT+O). On contact each follow-up comes out early.
- [ ] Combo counter callouts appear (e.g. "3-HIT COMBO").

## 7. Styles
- [ ] Boxer (TP): fastest hands, best head movement, weaker kicks and takedowns.
- [ ] Muay Thai (NAK MUAY, southpaw): heavier kicks, clinch knees, checks often.
- [ ] Wrestler (GRAPPLER): shoots for takedowns, strong top control, slower hands.
- [ ] Balanced (CLEPTO): a bit of everything.

## 8. Clinch, takedowns, ground (Milestone B)
- [ ] G at close range: clinch. In the clinch J/K = short punches/elbows, O = knee, G = trip, A/D/S work to break. The referee breaks a stalled clinch.
- [ ] SHIFT + G at mid range: shoot for a takedown. The defender can sprawl (G or SPACE+SHIFT when they see the level change).
- [ ] On the ground the top fighter can punch/elbow (J/K), pass to mount (G), stand up (S). The bottom fighter escapes with movement and G (sweep).
- [ ] The referee stands a stalled ground fight up. Unanswered ground strikes lead to a TKO.
- [ ] Submissions are **not** in this build (see Backlog). No submission button should appear.

## 9. Rounds and results
- [ ] Round clock counts down. At 0:00 the bell rings and the round-break screen shows. The next round starts automatically.
- [ ] Knockdowns: the fighter goes down and gets up after ~2.6 s. A third knockdown in a round = TKO.
- [ ] KO → slow-motion → replay with two camera angles → results.
- [ ] Decision: three judges' cards are shown (unanimous / majority / split / draw).
- [ ] Results show strikes, accuracy, head/body/leg, counters, knockdowns, takedowns, control time.
- [ ] Rematch and fighter select work. R restarts at any time.
- [ ] P / Esc pauses: resume, restart, fighter select, quality, sound, controls help.

## 10. Training
- [ ] SPARRING: no knockouts, health recovers, CPU fights back.
- [ ] DEFENSE DRILL: CPU only attacks. Slips/blocks/checks are counted in the training panel.
- [ ] PADS: CPU calls combos. Landed/accuracy is shown.
- [ ] WATCH CPU vs CPU: two CPUs fight a full bout.

## 11. Presentation (Milestone C)
- [ ] Original Octagon Clash identity only (no third-party logos). Textured mat and centre emblem, diamond chain-link fence that fades when the camera is behind it, padded posts.
- [ ] Crowd near the cage are 3D, the far tiers are cards. They get louder and move more on big moments.
- [ ] Synthesized impact sounds differ for jab/heavy/block/check/kick-to-body. Bell and crowd loop. M mutes.
- [ ] Announcer text: round calls, "KNOCKDOWN!", "COUNTER", finish method.
- [ ] Camera: broadcast side view, stays on the near side, frames clinch and ground, KO replay cuts.
- [ ] F1 debug overlay shows fps, sim ms, quality and CPU intent.

## 12. Mobile (device)
- [ ] Landscape only, both landscape orientations. HUD stays inside the notch/Dynamic Island safe area.
- [ ] Left thumb: floating stick appears where you touch. Right side: BLOCK (hold), JAB, CROSS, HOOK, UPPER, KICK, LOW KICK, GRAB, SLIP, LEVEL (hold).
- [ ] Moving + holding BLOCK + tapping a strike at the same time all work (multi-touch).
- [ ] Button labels change in clinch / ground (e.g. KNEE, TRIP, PASS, ESCAPE).
- [ ] Performance preset: 30 fps target, Balanced: 60 fps, Quality: 60 fps with shadows. Check iPhone 14 Pro Max for 15 minutes: no thermal throttling to unplayable, no memory warnings.
- [ ] App ID is `com.christopherhoffmanfilms.octagonclash.unitypreview`, version 0.2.0 (2). It installs alongside other apps and does not replace any of them.

## Known limitations to expect
- Fighters are procedural mannequins unless you saved your own prefab to a slot. Strikes are procedural poses, not mocap clips. They are labelled as placeholders.
- With an owner prefab, bones are posed procedurally (or by your Animator if it has the parameters). Rig scale/axes not matching 1 m / +Z will look wrong; the Console warns.
- No submissions, no career, no online, no final audio (synthesized placeholders), no final crowd art.
- Device performance and IPA signing are not verified by this commit.
