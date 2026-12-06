# b4-workers-dig: report (items 11, 12)

Branch `track/b4-workers-dig`, worktree `E:/Dirtside-data/wt/b4-workers-dig`, cut from `build4` after the wave 1 join (0ad0ae5). Plan S steps 1-7; step 9 (fallback) not needed.

## Done
- **Everyone digs for real (sim, War/BattleSim.War.Build.cs).** Men on a bank or trench line, or a squad engineer's heap, play `Act.Dig`; anything else (buildings, mending) stays `Work`.
  - **Riflemen** of a squad that holds (nobody near, after `builders.digAfter`) dig where their engineer digs, each adding `works.mateShare` (0.25) of his rate, counted only while he digs within twice `builders.near`.
  - **Workers**: the build bar shows **"Dug by: Engineers / workers"** while a bank or trench line is in hand. Lines drawn with "workers" go to free workers (no mine, farm or works of their own, idle), `builders.handsPerLine` (8) a line, each digging at `builders.handDig` (0.5) of one Engineer. Far lines: they walk the ways. A mine, farm or works that wants people takes them first. Bunkers and other buildings: never workers.
  - Engineers as before.
- **The worker's look (item 11).** His own model `assets/models/worker.glb` (suit.py / build_soldiers.py, CPU): close knit cap with a rolled cuff, pale canvas smock over the coat front and back in **its own paint zone** (the mask's band channel, coloured by the worker's own `paint.own`, default pale), canvas tool roll on the right hip, orange left shoulder, **no gun, empty hands**. His own clips (make_clips.py): arms hang and swing free, cover with hands on knees, work, dig, falls. The colony's `colonist` is drawn as a worker.
- **Shovel and digging (item 12).** One 1.6 s dig stroke (set, drive, lever, throw to his left) for every soldier kind and the worker. The trench shovel (long handle, T-grip, dark blade, stand-in boxes) is in his hands **only while digging**, drawn to 160 m; the rifle is **Stowed, never Lost** meanwhile. Engineer teams carry a bundle of three long handles on the back (one is out while digging). Dirt puffs of pale clay go off the blade at the drive and the throw, synced to the clip (`assets/anim/work.json`).
- Bible rows (worker, trench shovel) say what was built; ENGINEERS.md: shovel in hands only while digging, everybody digs.

## Files outside my list (smallest change each)
- `War/BattleSim.War.Haul.cs`: one line in `Hand()` (a worker with a Build task digs). ore-furnace owns this file.
- `War/WarData.cs` BuilderData `HandDig`, `HandsPerLine`; `data/battle/war.json` builders and `settings.json` lines for them.
- `Crowd/CrowdPaint.cs` (`CrowdCoat.Own`), `Crowd/CrowdPass.cs` (one line), `shaders/crowd.frag` (one line): a kind's own colour on the band channel.
- `tools/blender/check_assets.py`: the worker gets the soldiers' budgets. (It still reports the worker like the soldiers: "LOD2 not named", an old limit of the checker, not new.)
- No joint file changed (`Act.Dig` was C0's).

## For other tracks
- **Sounds:** a dig sound can follow `CrowdPart.Current.Strokes` each tick (place, way, `Throw` true at the throw, false at the drive). Nothing else emits it.
- **ore-furnace:** digging workers have `Duty.Build`/`Go` and act `Dig`; please don't count them idle. They are kept in `_handDigs` (by worker place).

## Checks (each seen failing once), all through tools/run.py
- `B4DigTests.DiggersOfHeapsAndLinesDigAndBuildersWork` (Act.Dig for heaps, by engineer and riflemen; a depot is Work). Broken: Building always Work -> failed.
- `B4DigTests.RiflemenBesideTheirEngineerSpeedTheWork`. Broken: mate's rate 0 -> failed.
- `B4DigTests.AWorkerOrderedOntoATrenchLineDigsIt`. Broken: Haul.cs hook removed -> failed.
- `B4WorkerLookTests` (worker and colonist from worker files, no rifle vertices, own smock colour; every kind's own dig clip; stowed rifle never a wound; work.json loads; crowd.frag compiles). Broken: StowedFor without the rifle -> failed; a bad line in crowd.frag -> failed.
- `SaveTests.EverythingIsSavedOrMarked` and the settings check: pass. Solution builds, no new warnings.

## Please try this in the game
1. Buy workers and look from the usual height: can you tell them from riflemen (round dark cap, pale smock, nothing in hands)?
2. B, pick Trench line, click "Dug by: workers", draw a line near the ship: free workers walk there and dig it with shovels, earth flying to one side.
3. Order Engineers onto a trench: rifles go away, shovels come out; the team has long handles on their backs.
4. Draw a trench 10-20 m in front of a squad and let it hold: its engineer and riflemen dig together.
5. Does the stroke look stiff or silly? Is the smock pale enough? (Its colour is `paint.own` in `assets/models/worker.body.json`.)

## Questions for the owner
- Worker clothes: I kept the coat's dark quilted sleeves under the pale smock, and the orange left shoulder. Say if the whole worker should be pale.
- Squad riflemen dig only beside their own engineer (when the squad holds), not on their own.
- Workers dig only lines you give them ("Dug by: workers"), never by themselves, and a mine or farm needing people takes them first. Say if digging should come first.
- In the old colony mode, colonists now look like workers but their building jobs still play the plain work motion (no shovel).
- The dig motion is keyed by hand (no motion capture); if it looks stiff, the Kimodo route in plan S can redo it.

## Review (wave 2 review, 5 December 2026)
Read the whole diff against build4 (sim, picture, data, settings, bible, clips, tests).
- **Fixed:** the build bar reached into `BattleSim` directly for the workers' group (the picture must meet the rules only through the joints). `IWar` now has `WorkersGroup` (default -1, `src/Dirtside.Sim/WarView.cs`, a joint: one added line), and `WarBar` asks `_war` for it. Builds clean; `B4DigTests` pass (3 of 3).
- Checked and fine: new state (`_handLines`, `_handDigs`) is saved by the save walker; `handDig`, `handsPerLine` in war.json with settings lines; `mateShare` already in works.json with a settings line; no allocation per tick (lists sized once, strokes in a fixed array); the stowed rifle is kept apart from `Lost`; dirt-puff keys in work.json match the clip's drive (0.30 s) and throw (0.95 s); bunkers never go to workers (only dug lines); the "Dug by" button is a per-order choice, not an old/new switch; PLAN.md section 1 and the bible carry the shovel exception.
- Left as is (noted): a kind with no Dig clip falls back to Work while the shovel prop shows; only the old colony mode's colonists, which play plain work.
