# Build 017 plan (draft): Cage Wars

A draft for the owner to pick from. Nothing is built yet.

## What the game already does at the cage
- **Clinch:** the stronger fighter walks the pair to the fence. Pinned there, he breaks the clinch more slowly and lands takedowns more easily.
- **On the mat:** the fighter underneath scoots on his back to the fence and wall-walks up it into a clinch. The top fighter can drag him back down.
- **The gap:** this all happens in the fight simulation, but the bodies don't really *use* the fence. Backs don't flatten against it, hands don't grab it, the fence doesn't move, and there are few options once you're there.

## 1. Fix first: real footwork (from the phone test)
- The feet slide because the step animation runs at its own pace. Instead, play it exactly as fast as the body moves.
- Plant the foot that carries the weight.
- Add real MMA footwork: the lead foot steps and the back foot drags up behind it, plus pivots off the lead foot to circle away from the fence.

## 2. Standing at the cage
1. **The cage is real.** The pinned fighter's back and shoulders press flat into the fence and his hands reach back to it. The fence flexes and rattles, with sound and a small camera shake, when a body hits it.
2. **Cage clinch positions:** single collar tie, over-under, double underhooks. A swipe **pummel battle** decides who has the underhooks.
3. **Offense while pinning:** knees to the body and thigh, short elbows, dirty boxing, stomps, and shoulder pressure that drains stamina.
4. **Escapes for the pinned fighter:** reverse the position (he pins *you*), circle out, or frame and turn. A timing window makes these a skill, not a dice roll.
5. **Cage takedowns:** a single leg and a double leg against the fence, and a trip. The defender has a whizzer and can hand-fight.
6. **Cutting off the cage:** the CPU learns to trap you (pressure fighters especially). A "backed up" warning lights up, and good pivots escape.

## 3. On the mat at the cage
1. **A wall-walk in real stages:** sit up, heels in, post a hand, slide the back up the fence, stand into the clinch. Each stage is a chance for the top fighter to act.
2. **The top fighter's answers:** hold the head down, knee the body, drag him back down, or **take his back** as he stands. That leads to a rear-naked choke against the fence.
3. **Cage-pinned ground and pound:** with his head against the fence there's nowhere to go, so shots land harder.
4. **Pressing from half guard:** the top fighter pushes him into the fence to stop him escaping, and the bottom fighter can scramble or reverse off it.

## 4. Presentation
- A low cage-side camera for fence fights, and close-ups when a fighter is slammed into the cage.
- The crowd surges when someone is pinned.
- Announcer lines for pressed against the fence, walking up the fence, and reversed.
- The highlights reel picks up cage slams and reversals.

## Where the animations come from (recommended mix)
| Source | Cost | Fit | Note |
|---|---|---|---|
| **Our own poses and IK, as the clinch and ground already work** | free | every body, every skin | The main method: it reaches the fence, the hands and the backs, and is tested on all 14 bodies |
| **Owner's Cascadeur** (key poses, AutoPhysics, video to animation) | already paid | footwork, wall-walk stages, slams, stand-ups | Film each role separately, then line the two up; export FBX to a folder I name |
| [Grab & Throw Takedown pack (Fab)](https://www.fab.com/listings/23c75ad8-7c73-4e5d-bb62-18d0e01e5585) | $22.99 | 23 paired takedowns, with a clinch knee takedown and climb throws | Fab Standard License (checked 2026-12-30): use in any engine and sell games with it, no resale of the files; FBX only, skeleton and mocap not stated |
| [RTK BJJ captures (Fab)](https://www.fab.com/listings/3bd2c1b8-9bfb-42dc-bcdf-2f759cbadb07) | $599.99 each | real two-person ground mocap | Too pricey for one position each, and it has no cage work; skip for now |
| [Rokoko free library](https://www.cgchannel.com/2020/03/get-150-free-mocap-moves-from-rokokos-motion-library) | free | some fight moves | Check the license; worth a look |
| CMU, Bandai Namco free mocap | free | some wrestling | **Non-commercial** licenses: don't use |

No store pack I found has against-the-cage or wall-walk moves (Unity Asset Store and Fab, Dec 2026). That's why our own poses plus Cascadeur is the plan.

## Also worth adding if there's room
- Owner's follow-up phone-test findings (being collected).
- The Build 016 "chase" list items still open.

## Questions for the owner
1. Is this the scope, or should something be cut or added?
2. Buy Grab & Throw? (License checked: OK for Unity and a game you sell.)
3. Cascadeur: yes, the owner will try it with my help (2026-12-30).
