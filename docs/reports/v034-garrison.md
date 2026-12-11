# v0.3.4 garrison track: Gun tower, Muster hall, the ship sections' jobs, Plated bunker and Plating

Branch `track/v034-garrison` from `d24b96da`, worktree `E:/Dirtside-data/wt/v034-garrison`. Plan: `E:/Dirtside-data/v034-prep/plan-v034-garrison.md`; the contract wins on names.

**Status:** done, review fixed. Release build: 0 errors, 22 warnings (none new). No tests written or run, the game not run (the owner's rule). Every data number has its settings line (a static read of the files).

## What is in
- **B09 Gun tower** (Age 2, research "gun towers"): a bunker row with its places up on a platform (ports' `y`) and a turning gun ring (port kind `ring`, PortSpot.Kind 3). Empty it does
  nothing; a squad sent in climbs up: the gunner takes the ring (all round), five take the high slits, three wait below. They fire from the platform's height; the ring's shot starts just
  out of the tower on the target's side. Gas and ground fire don't reach places 2 m up (`bunker.gasHigh`; the door still gasses them out); a ground burst gives the ring and the high slits
  only the inside share. The squad's lookout is over the roof (`eye` 7.3). Men inside are drawn at their floor's height. **T** on the ring's gunner takes the ring by hand, all round.
  The ring is in the shared mount list (`MountView` Kind 3, drawn by v034-sky's MountDraw at the tower head's `mountAt`).
- **B10 Muster hall** (Age 1): makes rifle squads, Clearing squads, Engineers and officers with its own queue, repeat and meeting point (war.json makes' `also`). Men come out in front of
  its doors; its first meeting point stands in front; every squad made there wears its yard bare for good; its windows are lit while it makes. Panel: Make tiles (the ship panel's own
  tile and click code), the queue, Meeting point; several halls chosen: a click goes to the one with the fewest waiting. Right click on the ground or a building sets its meeting point.
  The Make bar gets one tile per hall and the Quarters. The idle-building key counts a hall with nothing waiting.
- **B23 the sections:** Quarters keeps its beds and has the hall's line; Foundry stack is an advanced furnace of rate 2 (crew 6, holds 200); Mast is a listening post (reach 1500) that
  also hears flyers within 1200 m (`MastSpots`, for v034-sky and v034-thatch to call). Panels keep their beds lines. GAME_BIBLE 8.40 has a note; Ages.cs header says it.
- **B27 Plating** (Age 3): every building of ours that is not a line gets a quarter more health; standing ones keep their share when it is learnt. **Plated bunker**: Improve over a bunker;
  the squad inside stays in through the change (`MoveGarrison`).
- **Computer player:** makes people at whichever line (ship, halls, Quarters) has fewest waiting; plates one bunker a thought once Plating is known and steel is spare
  (`muster.plateKeep`). Halls and towers come from its humanAi lists (contract).
- **Models** (Blender CPU, `build_war.py`): gun_tower (+ `_roof`, `_mount`, `_ruin`), plated_bunker (+ `_roof`, `_ruin`), muster_hall (+ `_ruin`). Cards rendered. Icons `gun_towers`,
  `plating` in `tools/icons/v012/v034garrison.py`. GAME_BIBLE 8.45, CONTROLS 1j.2, `tools/release_needs.d/v034-garrison.txt`.

## Review fixes (all seven findings confirmed and fixed)
1. **Tower and bunker squads were blind near their foot** (their own roof blocked the sight): the sight now looks over the lookout's own building's walls (`Footing.EyeIn`, set in
   `See`; `LookFar` skips walls owned by that building). Other buildings still block.
2. **Computer player over-made people**: `people` now counts what waits at every line (`PeopleWaiting`), and a make waiting at any line is not made again (`WaitsAnywhere`).
3. **Fall-back flag lost on plating**: `MoveGarrison` moves `FallFlag` to the plated bunker (men inside or not).
4. **A paid squad could vanish**: `WhyNot` keeps a free squad place for every squad paid and still being made at any line (`SquadsPaid`); if `RaiseSquad` still finds none, the price goes back.
5. **Make bar allocated per building per frame**: `LineKind` reads a set of line kinds, made again only when the list of makes is new.
6. **Hand-held bunker gun let go on plating**: `MoveGarrison` moves `_steerBunker` to the new building.
7. **GAME_BIBLE row**: the Plated bunker's roof edge is plated, not sandbagged, as the model is.

## Choices made (with reasons)
- **Plain bunkers see over their roof too** (`bunker.eyeOver` 0.3): checked as the plan asked: a bunker squad's lookout sat inside its own 2.6 m block, which stands in the sight's ground at
  full height, so it saw nothing past 14 m. This changes how far bunker squads see (the plan's instruction).
- **The ring has no gun of its own**: the gunner lays his own machine gun in its cradle, so the picture never shows two guns.
- **The Foundry stack smelts from the day it lands**, before "steel" is learnt: the ship's furnace deck needs no learning; steel prices still need their research.
- **Hall's first meeting point** 14 m in front (`muster.rally`), so new squads never walk into its walls.
- Plan's other choices stand as written (room 9, no Hive worth for towers, halls worth 2, one research for plate and health, no rooms in the hall, etc.).

## Files outside my own (minimal hunks, each tagged v034-garrison)
`Battle/BattleSim.cs` (men inside drawn at their floor), `War/HandGuns.cs` (contract-allowed eye/ring hunks), `War/BuildUi.cs` (MoveGarrison before TakeDown), `War/HumanPlan.cs` (HumanMake
asks HumanLine), `War/HumanMind.cs` (Make at our line buildings), `War/WarData.cs` (BunkerData.EyeOver: my record), `Play/WarPanels.cs` (Quarters' line, sections' beds, Muster idle),
`Play/CommandsIntent.cs` (right click sets a hall's meeting point), `Play/FieldBook.cs` (sections by beds), `tools/blender/check_assets.py` (budgets); review fixes:
`Battle/Footing.cs` + `Footing.Pages.cs` (EyeIn, LookFar's own-walls skip), `War/BattleSim.War.cs` (See calls EyeIn), `War/Build.cs` (WhyNot's squad places, StepLine's refund).

## View border lines
- No change to View.cs, WarView.cs or SideView.cs. Filled: `MountView` Kind 3 (`TowerMounts`), `MakeInfo.Where` (via the makes' `also`), `BuildingInfo.Eye` (data).

## For the joiner and the lead
- Join after stores. `HumanMake` now goes through `HumanLine` (BattleSim.War.Muster.cs). Key range 13200+ is garrison's (`KeyPlate`).
- `make_icons.py` sheet must be remade once after the last join (contract); my cards and icons are in place.
- Crash check: build a gun tower and a Muster hall (cheat), send a squad into the tower, queue squads at the hall, learn Plating and Improve a manned bunker; Age 3 and 4 (Foundry, Mast).
