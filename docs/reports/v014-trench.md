# v0.1.4 track: trench (note 8, men float in trenches)

Branch `track/v014-trench`, worktree `E:/Dirtside-data/wt/v014-trench`, cut from `v014`.

## What was done
- **No lift, ever.** The picture's fire step is gone (CrowdPart FireStep/StepUp, the direct-control eye's step, war.json `digIn.step`). The rules' own lift for a man up in a trench (BodyView.Lift 0.8 m) is gone too, and so is the rules' 1.35 m "step" for his feet: in a trench his feet are on its floor, always.
- **Shallower trench, one number.** `war.json digIn.depth` = 1.45 m (was 1.7, a constant in code), with a settings line ("Trench depth (m)", new war). The battle hands it to its ground (Earth.TrenchDepth) and field before anything reads them. Read by: the cut itself, cover and hit heights (Footing, BattleSim.Table), where a man in a trench looks and fires from (steer.json eye less the depth, about 0.2 m over the lip; muzzle just under), the shot's drawn height, the trench walls and boards (TrenchWorks: revetment squeezed to the depth and leaning with the wall), the trench shader, the drag ghost (LineDraw), the Plough's scoop, the old battle's fire-step boards.
- Standing on the floor his head and rifle are over the lip; crouched (rules height 1.35 m) he is under it.
- The heap thrown up beside a trench holds the earth dug out, so it is lower on a shallower trench (0.46 m on 1.7 m, now about 0.39 m).
- **Ghost of a line being dug** is drawn only where the earth is not cut yet (sampled every 0.5 m along each unfinished stretch), not full depth over the whole stretch.
- **Percent** shown rounded down: 99% until the line is really done (all labels and panels).

## Report lines
- View.cs is not changed. BodyView.Lift is now 0 for a man in a trench (set in BattleSim.cs).

## Only the owner's play can confirm
- At full zoom: feet on the trench boards, heads and rifles just over the lip when firing, crouched men hidden, nobody floating or sunk.
- The ghost of a line being dug shrinks as the men dig, and the label reads 99% until it is done.

## Questions for the owner
- The spoil heap still stands about 0.4 m at 1.5 m from the trench. From low angles in front it can hide the head of a man firing. Lower heap, or fine as is?
- Idle men in a trench pick poses from a mix (idle, aim, cover). Standing idle, their heads now show over the lip; the rules count a man not up to fire as crouched (hidden). Fine, or should idle men in a trench crouch?

## Checks
(filled in at the end)
