# v0.3.9 motions (issue 40, plan N6)

Branch `basement/v039-motions`. G2, G3, G4, G5, G7, G9, G10, G12, G13, G14 of `docs/v039/infantry-gap-options.md`, recommendation A for each.
Built, with 0 errors and no new warnings. Every clip was checked by numbers and looked at in pictures outside the game. **Nothing has been seen in the running game.**

## What the player sees
- **Dragging (G5):** the medic walks backwards, bent over, both hands on the man's collar. The man half sits with his legs trailing.
- **Stretcher (G5):** both bearers walk with their arms straight down on the poles. The man lies flat between them.
- **Treating (G9):** a medic kneels right beside the man with his hands at the wound. If the man has nearly bled out, he presses on his chest. A man binding himself kneels and works at his own knee. A man calling for a medic lies with one arm up, waving.
- **Limp (G10):** a man with a bad leg limps, walking or running, with his rifle held as usual.
- **Crawl (G4):** a new crawl, four times as quick as the old one. Told to go faster than a man can crawl, he goes crouched.
- **Turning and backing (G7):** he steps backwards and sideways, upright or crouched. Turning on the spot, his feet step round with him.
- **Walk and run (G12):** a new heavier run, and paces that fit the clips. The crouched walk is new too. The relaxed walk stays.
- **Hit by a bullet or spit (G2):** he flinches and stops for 0.45 s, at most once a second.
- **Shell coming in (G3):** in the ring of splinters, in the open, he throws himself flat. Afterwards he picks his pose again.
- **Grenades (G13):** kneeling or in a trench he throws from his knees, lying down he throws lying down.
- **Into a trench (G13) and over a bank (G14):** a running man jumps down into a dug trench, and vaults a bank with one hand.

## Every changed speed
All are first numbers for the owner to set. "Plays at" is how fast the clip runs for that speed; 1 is its natural pace.

| What | Where | Old | New | Plays at |
|---|---|---|---|---|
| Soldier walks | `bodies.json` soldier_rifle.walk | 1.7 m/s | 1.4 | 1.20 |
| Soldier runs | soldier_rifle.run | 4.6 m/s | 4.0 | 1.07 |
| Gunner walks | soldier_gunner.walk | 1.6 m/s | 1.3 | 1.12 |
| Gunner runs | soldier_gunner.run | 3.9 m/s | 3.6 | 0.96 |
| Labourer walks | worker.walk | 1.7 m/s | 1.5 | 1.07 |
| Labourer runs | worker.run | 4.2 m/s | 3.8 | 1.08 |
| Squad set crouched | `tactics.json` poses.pace.crouch | 0.45 of a run (2.07 m/s) | 0.42 (1.68) | 1.03 |
| Squad set prone | poses.pace.prone | 0.18 of a run (0.83 m/s) | 0.15 (0.60) | 1.16 |
| Pinned man crawls to cover | selfCare.crawlSpeed | 0.35 m/s | 0.5 | 0.97 |
| Dragging a man | people.drag | 1.1 m/s | 1.0 | 1.01 |
| Carrying a stretcher | `war.json` medics.carry | 0.6 of a run (2.76 m/s) | 0.35 (1.40) | 1.08 |
| Limping run, at most | medics.limpRun (new) | 0.7 of a run (3.22 m/s) | 0.42 (1.68) | 1.01 |

Not changed: a wounded man's crawl (`medics.crawlPace` 0.35 m/s, plays at 0.68) and the limping walk (`medics.limp` 0.7, now 0.98 m/s, plays at 0.95).
**What this does to play:** a rifle squad crosses open ground about 13 % slower than before, so bugs catch running men a little sooner.

Other numbers: `people.flinch` 0.45 s, `people.dropIn` 0.7 s, `people.vault` 1.2 s and `medics.dragGap` 1.1 m are new, each with its line in `settings.json`. `medics.bed` went from 0.55 to 0.8 m.

## Faults found, and which number or clip was wrong
No man was lifted or shifted to hide a fault.
- **No throw was ever seen.** In the old clip the hand lets go 1.77 s in, but the rules launch the grenade at 0.5 s and end the move at 0.8 s. The clip was wrong: it is cut so that the hand lets go at 0.5 s.
- **The dives clear of a charge (since v0.3.1) started 1.3 m up in the air.** The Mixamo clip is a dive off a ledge. Both now come from a fall that starts on the ground. The converter now fails any clip that starts in the air.
- **The crawl** covered 0.13 m/s; the rules ask for 0.35 to 0.5. The clip was wrong.
- **The stretcher was too low** for hands on straight arms: the number (0.55 m) was wrong.
- **The dragged man lay too near** (0.9 m): the medic's front foot came under his back. The number was wrong. Now the nearest leg joint passes 24 cm from his spine.
- **A medic knelt 1.3 m from his man**, an arm too far. Now 0.9 m.
- **The launcher's tube run and crouched walk** were made again from the new clips. They play at the pace of the clip they stand in for, so they would have skated.
- **`build_gore.py extras`** had fallen behind and dropped 14 listed clips each time it ran. It now keeps what is listed.

## How it was checked
`tools/blender/mixamo_clips.py` checks each clip as the game reads it: planted feet slide 0.0 cm in every new walk, at most 0.5 cm in the moves; nothing under the ground; loops close within 1 degree for the turns and 0.5 for the rest. Hands against collar and poles were measured, and are within about 3 cm.

## How it works
- Rules: `src/Dirtside.Sim/Battle/BattleSim.Motions.cs` (jumping into a trench, vaulting, the limp's most, the flinch). Cost: nothing for anyone who isn't running upright in a war; for him two looks at the trench marks a tick and, at a rise, two at the ground. Nothing allocates.
- Picture: `src/Dirtside/Crowd/CrowdMotions.cs` picks the clip from facing, heading, speed, pose and marks. Looks only.
- Clips: `tools/mixamo/clips.json`. All come from the Mixamo clips already on this PC; no sign-in was needed. Mixamo has no drag and no stretcher walk: those use a Mixamo walk for the legs and place the hands by calculation (`made_up` in the converter).
- `View.cs`: not changed.

## Limits
- The man the player drives does not flinch: nothing takes the control from the player.
- A launcher with his tube on his shoulder keeps his old steps: there are no tube clips for stepping aside, limping or turning.
- Labourers have the clips for being wounded, dragged and carried, but no limp, steps aside, jump or vault of their own.
- A very quick turn on the spot still slides a little (the turn clip plays at most 3 times its pace).
- `knocked_forward` (v0.1.2) runs about 25 cm above the ground before it falls. Left as it is: a ragdoll normally covers it. It would fail the new check if made again.
- The vault happens only on banks (1 m). Built walls still can't be crossed.

## For the crash check at issue 43
A man dragged and one on a stretcher, at gore on and off; a launcher stepping back with his tube up; save and load in the middle of a vault; a squad shelled in the open.
