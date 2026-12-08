# v0.1.4 track: trench (note 8, men float in trenches)

Branch `track/v014-trench`, worktree `E:/Dirtside-data/wt/v014-trench`, cut from `v014`.

## What was done
- **No lift, ever.** The picture's fire step is gone (CrowdPart FireStep/StepUp, the direct-control eye's step, war.json `digIn.step`). The rules' own lift for a man up in a trench (BodyView.Lift 0.8 m) is gone too, and so is the rules' 1.35 m "step" for his feet: in a trench his feet are on its floor, always.
- **Shallower trench, one number.** `war.json digIn.depth` = 1.45 m (was 1.7, a constant in code), with a settings line ("Trench depth (m)", new war). The battle hands it to its ground (Earth.TrenchDepth) and field before anything reads them. Read by: the cut itself, cover and hit heights (Footing, BattleSim.Table), where a man in a trench looks and fires from (steer.json eye less the depth, about 0.2 m over the lip; muzzle just under), the shot's drawn height, the trench walls and boards (TrenchWorks: revetment squeezed to the depth and leaning with the wall), the trench shader, the drag ghost (LineDraw), the Plough's scoop, the old battle's fire-step boards.
- Standing on the floor his head and rifle are over the lip; crouched (rules height 1.35 m) he is under it.
- **The heap beside a trench is now a data number too** (`digIn.heap` = 0.12 m, was 0.46 m in code, with its settings line). At 0.46 m it stood over the eyes of a man on the floor of a 1.45 m trench, so the rules' own sight line could not see out (checked: at 0.29 m it already blocks). It is kept under his eyes so he sees and fires over it, picture and rules alike.
- **Ghost of a line being dug** is drawn only where the earth is not cut yet (sampled every 0.5 m along each unfinished stretch), not full depth over the whole stretch.
- **Percent** shown rounded down: 99% until the line is really done (all labels and panels).

## Report lines
- View.cs is not changed. BodyView.Lift is now 0 for a man in a trench (set in BattleSim.cs).

## Only the owner's play can confirm
- At full zoom: feet on the trench boards, heads and rifles just over the lip when firing, crouched men hidden, nobody floating or sunk.
- The ghost of a line being dug shrinks as the men dig, and the label reads 99% until it is done.

## Questions for the owner
- The earth heap beside a trench is now low (0.12 m) so a man standing on the floor sees and fires over it; a higher heap hides him and blocks his shots. It is `digIn.heap` in war.json and on the settings page if you want it higher with a deeper trench.
- Idle men in a trench pick poses from a mix (idle, aim, cover). Standing idle, their heads now show over the lip; the rules count a man not up to fire as crouched (hidden). Fine, or should idle men in a trench crouch?

## Checks (each seen failing once on purpose, then passing)
- `tests/Dirtside.Sim.Tests/V014TrenchTests.cs`: depth 1.45 in the data and the settings page changes it; a war hands it to its ground and field; a dug trench is that deep; a man in a trench up to fire has Lift 0; standing on the floor his eyes are over the lip and the rules' sight line (Footing.Clear) sees 30 m out over the heap on both sides all along; crouched he is under the lip. Broken on purpose: heap 0.29, lift 0.8, depth not handed to the ground, data 1.5.
- `tests/Dirtside.Tests/V014TrenchLookTests.cs`: wall timber's foot on the floor, top at the lip, leaning as the wall (at 1.45 and 2.0 m); boards on the floor; the ghost only where uncut (whole, half dug, all dug); the cut's ghost box as deep as the data; 99% until done. Broken on purpose: timber at the old 1.7, ghost never seeing a cut, rounding to 100.
- Old checks brought to the new rules: V011bFoxholeTests (step -> depth), EarthTests (1.5 m -> the data depth), B5GhostTests (depth argument); V011bStepTests deleted (the step is gone).
- Also run once, passing: V012TrenchTests.TheDataAndItsSettingsLines, ChangeTests.EveryNumberIsDescribedAndEveryDescriptionMeansANumber.
- Seen failing, NOT this track: `B5GhostTests.EveryKindOfBuildingHasAGhost` ("Mine has no ghost"); nothing here touches it (WarYard's mine, v0.1.3 look track).
- Release build: 0 errors, no warnings in files this track changed.

## Left alone
- `src/Dirtside/Scene/Terrain.cs` and its TrenchMesh/TrenchDressing keep their own 1.7 m: that is the old look-test scene, not the war or the battle.
