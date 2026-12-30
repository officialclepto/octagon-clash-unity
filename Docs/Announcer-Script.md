# Octagon Clash: Announcer and Referee Script (Build 014)

The game can now play recorded lines for the cage announcer and the referee. Every line below has an **ID**. Record a line, name the file after its ID, and drop it into:

```
Assets/TBC/Octagon/Resources/Octagon/Voice/
```

For example, `ANN_KO.wav` or `NAME_CLEPTO.wav`. Restart Play, and the game uses the recording every time that moment comes up. A line with no recording stays silent, and the game shows its text on screen as it does now. You can record them a few at a time.

## How to record

| Setting | Use |
|---|---|
| Format | WAV, 48 kHz, **mono**, 24-bit (16-bit is fine) |
| Level | Peaks around -3 dBFS, no clipping, no limiter pumping |
| Room | Dry and quiet: no reverb, music or crowd. The game adds the arena around the voice. |
| Edit | Trim the silence: start the word within 0.05 s, and end 0.2 s after the last word |
| Mic | Keep the same mic, distance and energy for the whole session, so lines recorded on different days still match |
| Names | `ID.wav` exactly as written below, in capitals with underscores (`ANN_FINAL_ROUND.wav`) |
| Variety | Extra takes of a line are `ID_2.wav`, `ID_3.wav` and so on, up to `_9`. The game plays them in turn, so a line said every fight doesn't repeat itself. Two or three takes are worth it for the fight calls (marked ★). |

**Two voices.** Lines starting with `ANN_`, `ROUND_` and `NAME_` belong to the **announcer**: big, ringing, arena-sized, with a smile in it. Lines starting with `REF_` belong to the **referee**: short, firm and close to the fighters, never shouted for the crowd. If one person records both, change the voice for the referee: lower and flatter.

**Names come after their line.** The game plays the line, then the fighter's name, for example "Introducing first, fighting out of the red corner…" and then "CLEPTO!". Record each name on its own, at full announcer size, and leave a breath of silence before it. A line without a recorded name still works on its own.

**Keep it original.** The lines below are written for this game. Please don't swap in the famous catchphrases of real announcers or referees: they belong to those people, and some are trademarks.

## The walkout

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ANN_MAIN_EVENT` | A main event's walkout starts | "Port Huron, on your feet! This is the main event of the evening!" | Build to "main event", then hold it |
| `ANN_TITLE_FIGHT` | A title fight's walkout starts | "Port Huron, on your feet! This is a championship fight, for the Motor City MMA title!" | The biggest line in the game |
| `ANN_INTRO_RED` | The red corner walks out; their name follows | "Introducing first… fighting out of the red corner…" | Leave room for the name |
| `ANN_INTRO_BLUE` | The blue corner walks out; their name follows | "And across the cage… fighting out of the blue corner…" | Same shape as the red corner's |

## The referee

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `REF_INSTRUCTIONS` | The face-off in the middle of the cage | "All right, you two. We covered everything in the back. Keep it clean, listen to me, and protect yourselves at all times. Touch gloves if you want… now back to your corners." | Calm, quick, close (about 8 seconds) |
| `REF_FIGHT` ★ | The bell at the start of every round, and after a doctor's check | "Fight!" | One sharp word |
| `REF_TIME` | The referee stops the action for the doctor | "Time! Time!" | Arm out, firm |
| `REF_STOP` | The referee waves off a fight (TKO); the announcer's TKO call follows | "Stop! That's enough!" | Urgent, stepping in |

## The rounds

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ROUND_1` | Round 1 begins | "Round one!" | |
| `ROUND_2` | Round 2 begins | "Round two!" | |
| `ROUND_3` | Round 3 begins (if it isn't the last) | "Round three!" | |
| `ROUND_4` | Round 4 begins (if it isn't the last) | "Round four!" | |
| `ROUND_5` | Round 5 begins (only in a fight longer than five rounds) | "Round five!" | |
| `ANN_FINAL_ROUND` | The last round of a fight begins | "This is the final round!" | More urgency than a round number |
| `ANN_TEN_SECONDS` ★ | Ten seconds left in a round | "Ten seconds left in the round!" | Quick, over the action |
| `ANN_END_OF_ROUND` ★ | The bell ends a round | "There's the bell, that's the end of the round!" | Let it breathe |
| `ANN_FINAL_BELL` | The bell ends the last round | "That's the final bell! We're going to the judges' scorecards!" | |

## During the fight

These play over the action and never interrupt each other, so keep them short (under 2 seconds).

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ANN_DOWN_GOES` ★ | A knockdown | "Knockdown! That one landed clean!" | Jump on it |
| `ANN_HURT` ★ | A fighter is badly hurt but still standing | "Rocked! Those legs are wobbling!" | |
| `ANN_TAKEDOWN` ★ | A takedown lands | "Takedown! We're on the mat!" | |
| `ANN_SUB_ATTEMPT` ★ | A submission is locked on | "Submission attempt, and it's locked in tight!" | Tension, not a scream |
| `ANN_ESCAPE` ★ | A fighter escapes a hold or survives it | "Out of it! What an escape!" | Relief |
| `ANN_CAGE_PINNED` ★ | A fighter is pinned against the fence in the clinch (two seconds in) | "He's got him pinned up against the cage!" | Building |
| `ANN_CAGE_SLAM` ★ | A takedown drives a man into the fence (instead of `ANN_TAKEDOWN`) | "Slammed into the fence, and down they go!" | Big |
| `ANN_CAGE_REVERSAL` | The pinned fighter switches and puts the other one's back on the fence | "And he turns it around on the cage!" | Surprise |
| `ANN_CAGE_BACK` | The back taken on the way up the fence | "He's taken the back right there on the fence!" | |

## The finish

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ANN_KO` ★ | A knockout | "Knocked out cold! It's all over!" | Everything you've got |
| `ANN_FLASH_KO` | A one-punch knockout out of nowhere | "One shot, and it's over in a flash!" | Disbelief |
| `ANN_TKO` ★ | The referee stops it (also after `REF_STOP`), or leg kicks end it | "The referee steps in, it's over!" | |
| `ANN_TAP` ★ | A fighter taps out | "The tap! It's over by submission!" | |

## The doctor

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ANN_DOCTOR_CHECK` | The doctor checks a fighter in the corner between rounds | "The doctor's coming in to take a look at that damage." | Serious, lower |
| `ANN_FIGHT_ON` | The doctor lets the fight go on | "The doctor lets it continue. We fight on!" | Lift on "fight on" |
| `ANN_DOCTOR_STOPPAGE` | The doctor stops the fight | "The doctor has seen enough. This fight is over!" | |

## The verdict

The winner's line plays as the referee raises their hand, and their name follows. In a title fight, "and new" or "and still" comes between them: "Your winner, by knockout… and the new champion… CLEPTO!"

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| `ANN_WINNER_KO` | Won by knockout | "Ladies and gentlemen, your winner, by knockout…" | Slow build, hold the last word |
| `ANN_WINNER_TKO` | Won by TKO | "Ladies and gentlemen, your winner, by T-K-O…" | |
| `ANN_WINNER_SUB` | Won by submission | "Ladies and gentlemen, your winner, by submission…" | |
| `ANN_WINNER_DOCTOR` | Won by the doctor's stoppage | "Ladies and gentlemen, your winner, by T-K-O, doctor's stoppage…" | |
| `ANN_WINNER_UNANIMOUS` | Won on the scorecards, all three judges | "After the judges' scorecards… your winner, by unanimous decision…" | |
| `ANN_WINNER_SPLIT` | Won on the scorecards, two judges of three | "After the judges' scorecards… your winner, by split decision…" | |
| `ANN_WINNER_MAJORITY` | Won on the scorecards, two judges and a draw | "After the judges' scorecards… your winner, by majority decision…" | |
| `ANN_DRAW` | The judges score it even | "The judges see it even. This fight is a draw!" | |
| `ANN_AND_NEW` | A title changes hands | "…and the NEW champion…" | The loudest word in the game is "new" |
| `ANN_AND_STILL` | The champion keeps the title | "…and STILL the champion…" | |
| `ANN_HIGHLIGHTS` | The fight's highlights start | "Let's take a look back at how it went down!" | Relaxed, a replay host |

## The fighters' names

Say each name as you'd call it in the cage. A fighter made in Create-a-Fighter has no recorded name, and their lines play without one.

| ID | Name |
|---|---|
| `NAME_CLEPTO` | CLEPTO ("Cash Out") |
| `NAME_TP` | TP ("Tone") |
| `NAME_BEN` | BEN KENNY |
| `NAME_SHANE` | SHANE KENNY |
| `NAME_HAYDEN` | HAYDEN SMITH |
| `NAME_JOSEPH` | JOSEPH HAYDEN |
| `NAME_BLAKE` | BLAKE BENNETT |
| `NAME_JAMES` | JAMES SARGENT |
| `NAME_JUSTUS` | JUSTUS HORNBUCKLE |
| `NAME_SPARRING_MT` | NAK MUAY (training partner, optional) |
| `NAME_SPARRING_WR` | GRAPPLER (training partner, optional) |
| `NAME_SPARRING_ATH` | ATHLETE (training partner, optional) |
| `NAME_SPARRING_MID` | ROOKIE (training partner, optional) |
| `NAME_SPARRING_FEM` | STRIKER (training partner, optional) |

A nickname can go into the name file if you like ("CLEPTO… CASH OUT!"), since the file is just what plays after the line.

## Checking your recordings

- In the editor, the CI's `voice014` lab checks that every line the game can say is listed here, and that recordings play and names follow their lines.
- Lines are never said in training or behind the main menu, and the mute button silences them along with everything else.
