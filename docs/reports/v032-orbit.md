# v0.3.2 track: orbit (G01, calls from orbit)

Plan `E:/Dirtside-data/v032-prep/plan-v032-orbit.md`; the contract (`contract.md`) wins on names. Branch `track/v032-orbit` from `5acdd415`, worktree `E:/Dirtside-data/wt/v032-orbit`.
No tests written or run; the game never run. Release build: 0 errors, no new warnings.

## What the player gets
Four call tiles against the small map's right edge: **Orbital shelling**, **Bombing run**, **Ammunition drop**, **Weapon drop**. Y (Classic) / Caps Lock (W A S D) lights the bar, 1-4 or a click
picks, a click (a drag for the run) calls. The nearest of our men who sees the spot stands and points (Act.Spot); the ship drops an orange smoke canister; a ring fills; it lands on everyone
inside, ours too. Shells and bombs leave craters, fires and burnt ground, and ash the bugs' dead in the ring. The drops crush what is under them and stand as an ammo crate (carried, refilled,
drawn bay by bay) and a weapon rack that fits squads beside it with kit by the hall's rules, then stands empty. Paid from the colony's stock; cooldowns on the tiles. Nobody left who sees the
spot before the canister falls: called off, paid back. Both sides see the smoke and ring (the bug player in its words); the Hive's bugs avoid the ring. The ship's computer player calls too.

## Done (all of the plan)
- Rules: `War/BattleSim.War.Overhead.cs` (new), `War/BattleSim.War.HumanCalls.cs` (new); hooks filled: CallOrder, StepCalls, StepKitCrates, CallDangers, Signalling, CallBlast, CallVs, CallLands, KitFull, HumanCalls.
- Window: `Play/CommandsCalls.cs`, `Play/CallMarks.cs` (also `CallAim`, the shared hand state), `Play/WarMap.Calls.cs` (rings, the big map's key line), `Play/WarPanels.Kits.cs`.
- Picture: `Effects/FxRounds.cs` (5 round models + the craft drawn from CallNow), `Effects/LiveVolumes.cs` (Marker), `Effects/EffectsPart.cs` (Marker, Dropped), `Crowd/CrateDraw.cs` (every crate kind), `Places/WarLook.cs`.
- Models (Blender, CPU): `tools/blender/war/build_orbit.py` (6 GLBs + own sets), `build_drops.py` (8 places, 2 cards), `drop_shapes.py`. check_assets passes for all. Icons `tools/icons/v012/orbit.py`, sheet remade.
- Data: war.json building rows `drop_crate`, `kit_crate` (after the contract's rows; field's `land_mines` joins before them) and settings "who" lines. Docs: CONTROLS 1h.5, GAME_BIBLE 8.35, DESIGN 14, ARTILLERY.

## Report lines (shared files touched, one hunk each)
- `War/BattleSim.War.Kit.cs`: `KitMay` beside KitWhyNot (contract). `War/BattleSim.War.Crates.cs`: `IsCrate` in Lifted, TakesOrder, CrateFits (contract).
- `Battle/BattleSim.Fires.cs`: SalvoFire -> LeaveFire, same behaviour (contract). `Play/CostCard.cs`: OneOf and Plus take Cartridges and Shells (contract).
- `Play/PlayApp.cs`: CallMarks in `Watching` (contract). `tools/icons/make_icons.py`: wanted() asks `call.<name>`. `tools/blender/check_assets.py`: PLACE_CLASS rows.
- View.cs / WarView.cs / SideView.cs: not touched.

## Choices (instead of asking)
- Ship's computer player key `KeyCall = 10600` (+ call number), clear of the other ranges, not 10009 (another track may take the next small number).
- Weapon drop price: iron 10 + each researched kit's price x sets. A run's call stays on its way until its craft have climbed out (so they don't vanish mid-air).
- The map legend lives in WarMap.cs (playtest's): the "Calls from orbit" key line is drawn under it from WarMap.Calls.cs instead.
- Soldier kinds with no Spot clip (medics, Engineers' own bodies) stand in their idle pose facing the spot (CrowdKind's fall-back); no new clip.

## For the joiner and the lead
- war.json buildings: keep field's `land_mines` row, then `drop_crate`, `kit_crate`. The icon sheet is made, not merged: run `make_icons.py` after the join.
- FxRounds loads its 11 models at start: the six new GLBs must be in the copy (listed in `tools/release_needs.d/v032-orbit.txt`).
- Crash check: each call once (shelling on a crowd, a run, both drops, a squad fitted at the rack, a drop crate carried), a save and load with a call on its way, the same in Play as Bugs (the computer player's calls), and one call from an online guest.
