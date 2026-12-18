# Mocap drop-in pipeline (Build 005)

You asked for every MMA FBX mocap animation on the web to go into the game. Build 005 does not download them for you, for three reasons:

- **Licences.** Almost every good fight-mocap pack forbids redistributing the raw files. That covers the Unity Asset Store, Mixamo, Rokoko's free pack, ArtStation, Fab, Reallusion and CGTrader. This repository is **public**, so committing those files would redistribute them.
- **Accounts and forms.** Most packs need *your* account or an email form. I don't sign in for you or fill in forms with your details.
- **Purchases.** The best packs cost money, and that's your call.

Instead, Build 005 makes adding clips a one-step job, and the game now uses **variants**: several takes of the same move rotate, so a fight stops repeating one jab and one head snap.

> **Build 006: standing punches no longer play clips.** The jab, cross, hooks, uppercuts and body shots are built in code from body mechanics (`AnimatedFighterRig.Strikes.cs`), because the clips mirrored the legs (Clepto's left spun him round) and missed the target. Clips named `Lead_Jab`, `Cross_Punch`, `Hook` or `Uppercut` still import, but standing punches ignore them. Everything else in the table below still uses clips and takes new variants: kicks, clinch strikes, hit reactions, knockdowns and knockouts. Good punch mocap can still help: keep it in `Local/` and say so, and a later build can layer its upper-body motion under the new system (stance and aim kept).

## How to add clips

1. Create the folder `Assets/TBC/Octagon/Art/Animations/Local/`. It is **git-ignored**, so licensed files stay on your machine.
2. Drop humanoid FBX clips in it. Name each file after the move it replaces, then `__`, then anything:

   | Game move | Base name | Example file names |
   |---|---|---|
   | Jab | `Lead_Jab` | `Lead_Jab__2.fbx`, `Lead_Jab__rokoko.fbx` |
   | Cross | `Cross_Punch` | `Cross_Punch__2.fbx` |
   | Hook | `Hook` | `Hook__left.fbx`, `Hook__3.fbx` |
   | Uppercut | `Uppercut` | `Uppercut__2.fbx` |
   | Low kick | `Mma_Kick` | `Mma_Kick__2.fbx` |
   | Body kick | `Mma_Kick_2` | `Mma_Kick_2__b.fbx` |
   | Head kick | `Roundhouse_Kick` | `Roundhouse_Kick__2.fbx` |
   | Clinch knee / elbow | `Clinch_Knee`, `Clinch_Elbow` | `Clinch_Knee__2.fbx` |
   | Short punch in the clinch | `Elbow_Punch` | `Elbow_Punch__2.fbx` |
   | Head hit / body hit | `Head_Hit`, `Hit_To_Body` | `Head_Hit__2.fbx`, `Hit_To_Body__liver.fbx` |
   | Knockdown (head / body) | `Knocked_Down`, `Livershot_Knockdown` | `Knocked_Down__2.fbx` |
   | Knockout | `Knocked_Out` | `Knocked_Out__faceplant.fbx` |

   The text after `__` is free. The part before it must match a base name exactly (case matters).
3. In Unity: **Octagon Clash > Setup > Generate Native Scene & Assets**. This:
   - imports each clip as Humanoid with a mirrored copy, so it works in either stance;
   - finds the windup, impact and recovery frames;
   - adds the clip to `AnimLibrary`.
4. Press Play. Each strike picks a take from its move instance, and each hit reaction or knockdown picks one when it starts.

Tips:
- Trim long idle lead-ins before export. Clips should start close to the motion; the analyser finds the impact frame, but a 2 s idle wastes memory.
- Root motion is ignored. The fight engine moves the fighters. Clips that walk far will slide.
- Strikes: one strike per clip. A combo clip such as `Jab_Cross` can't be used as a single move.
- Keep provenance: note in `Docs/Art-Provenance.md` where each file came from and its licence, even though the files stay local.

## Where to get fight mocap

Researched December 2026. Prices and terms change; read each licence before you buy or download.

| Source | What | Cost | Notes |
|---|---|---|---|
| [Mixamo](https://www.mixamo.com) | Boxing, kicks, hits, knockdowns, taunts | Free with an Adobe account | Your existing clips came from here. Download "Without Skin", FBX for Unity, 30 fps. Can't be redistributed as raw files, so use the `Local/` folder. |
| [Rokoko: 13 free fight animations](https://www.rokoko.com/resources/rokoko-mocap-13-free-fight-animations) | Punches, kicks, blocks, hits | Free, email form | Fill in the form yourself and read the licence that comes with the download. Treat the files as not redistributable. |
| [Unity Asset Store: Fighting Motions Vol. 1](https://marketplace.unity.com/packages/3d/animations/fighting-motions-vol-1-76699) | Mocap fighting set | Free (at time of writing) | Needs your Unity account. The Asset Store EULA allows use in your game; the files stay out of public Git. |
| [Unity Asset Store: Fighting Animset Pro](https://marketplace.unity.com/packages/3d/animations/fighting-animset-pro-64666) | Large MMA / kickboxing set | Paid | Same EULA. |
| [Unity Asset Store: Punch Pro Mocap](https://marketplace.unity.com/packages/3d/animations/punch-pro-mocap-animation-pack-46996), [Melee Boxing](https://marketplace.unity.com/packages/3d/animations/melee-boxing-animations-52573) | Boxing sets | Paid | Same EULA. |
| [ArtStation: Combat Animations Pack #01](https://www.artstation.com/marketplace/p/nzNKv/combat-animations-pack-01-motion-capture) | Motion-capture combat | About $29–$70 by licence | Pick the game-dev licence tier. |
| [Reallusion: Free Fight](https://reallusion.com/ContentStore/iClone/3d-animation/free-fight/default.html) | Fight moves | Free content for iClone | Made for iClone. Check the export terms before using it outside iClone. |
| [Fab](https://www.fab.com) | Several mocap fight packs | Free to paid | Check each listing's licence (Standard vs Personal). |
| [CMU Graphics Lab Motion Capture Database](https://mocap.cs.cmu.edu/resources.php) | Boxing and martial arts takes among 2,500 clips | Free | The database itself is free to use. The popular [FBX conversion on 4TU](https://data.4tu.nl/datasets/0448aab2-3332-449f-a8e2-d208cb58c7df) is CC BY-NC (non-commercial), so it's fine for testing but not for a paid release. |
| [ACCAD motion lab data](https://accad.osu.edu/research/motion-lab/system-data) | Martial-arts punches, kicks and stances | Free | C3D/BVH only. You'd need to retarget it in Blender or MotionBuilder before Unity can use it. |

Best value for this game, in order:
1. **Mixamo**: more takes of the moves you already use (jab, cross, hook, head hit, knockdown). They drop straight in.
2. **Rokoko's free pack**: a second "voice" for the strikes.
3. **Fighting Motions Vol. 1**: if it is still free.

Anything paid is your decision; nothing has been bought.

## What still needs paired animation

Clinch, takedowns, ground and submissions need **paired** clips (two fighters animated together). Single-fighter packs don't cover them. The game poses those procedurally and labels them as such. Paired MMA mocap is rare. Most fight games capture it themselves in a studio; small teams usually commission it.
