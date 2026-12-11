# v0.3.4 track: v034-thatch (the Thatch, the Hive learns the sky guns)

Plan: `E:/Dirtside-data/v034-prep/plan-v034-thatch.md`. Contract: `E:/Dirtside-data/v034-prep/contract.md`.
Branch `track/v034-thatch` from `d24b96da`. **Join after `v034-sky`**: the Thatch lays and fires through sky's `SkyAim`/`SkyShoot`, and sky's `SkyBurst` must call `SkyHurt`.
Build: Release, 0 errors, no new warnings. No tests written or run; the game was not run.

## Done
- **B04 the Thatch.** Rules: `War/BattleSim.War.Thatch.cs` (raise at the gun works, crew 3 board, rounds from Shells at a store, drives where told and never stops to fight,
  the mount every tick through `SkyAim`/`SkyShoot` with `thatch.mount`, slower on the move, Hold fire keeps it quiet and unmarked, by hand: W A S D, the hood follows
  the look, held left fires, its panel with the burst range; words; Fire refused "Fires only at flyers"). Every vehicle list has it (crew, seats, tipping, wrecks, pop,
  the back gunner's machine gun, bail-out, drive speeds, escorts). Data: recipe `thatch` (gun works, needs `sky_guns`, steel 20), body, hull drive, parts and seats,
  settings lines. Model: `tools/blender/build_thatch.py` (hull on the Ox's running gear, seven-slat hood, three barrels in a fan, back gun on a post, brass chute and an
  overflowing case box; damaged hull; wreck with the slats bent open and a barrel snapped), sidecar, maps. Card `recipe.thatch` rendered from the model.
  Window: drawn, wrecks, tipping, panel (Fire and shell switches off), field book line, the spotter's-slot view and its panel (`Play/DirectPart.Thatch.cs`).
- **B05 the Hive learns the sky guns.** `War/BattleSim.War.SkyLesson.cs`: `SkyHurt` (kills count `RoundLost`; hurt linked flights remember where rounds came from),
  sky rings rebuilt once a second from seen Sky guns and felt places, `SkyBend` once "round" is known (raids, moves, home, carrying; both hands), raids skip ringed marks,
  the computer's Mourners leave ringed targets alone, `SkyWorth` (+`hive.skyWorth` once one was lost), `CopySkyRings` for the bug player. Icon `lesson.round`.
- **Computer player** (`War/BattleSim.War.HumanSky.cs`): first flyer seen or a stone near ours, then research `sky_guns` first, 3 Sky guns one at a time (ship, gun pits,
  last stone), Thatches held until then, Thatches never handed to the commander: the first follows the attack (an Ox first), the rest stand by the last stone or the guns.
- Docs: GAME_BIBLE 8.49 (before modelling), CONTROLS 1j.6, VEHICLES.md "Built in v0.3.4". `tools/release_needs.d/v034-thatch.txt`.

## Choices (instead of asking the owner)
- **The hood is built in `build_thatch.py`**: sky's `tools/blender/sky_mount.py` did not exist while this track worked (sky makes `.place` pieces for the pit anyway; the
  Thatch needs crowd `.glb` pieces). Same written design: seven slats, spotter's slot, one orange plate.
- **Muzzle numbers from the model**: `thatch.mount.muzzleUp` 2.9 -> 2.2, `muzzleOut` 1.6 -> 2.35 (geometry, not balance).
- **Appended to my own record** `ThatchData`: `health 2400, road 7.5, ground 5, followGap 18` (with settings lines).
- **Fire button greyed, not hidden** (no new PanelKind allowed): "Fires only at flyers".
- **Only the computer's Mourners** leave ringed targets alone; the bug player's flights still stone where they are sent (they still bend round rings after "round").
- Spectate unchanged (no flights there).

## Lines in files other tracks own (minimal hunks)
`Battle/BattleSim.Orders.cs` (ThatchOrder, GroupKind.Vehicle, ThatchDoing), `Battle/BattleSim.Fires.cs` (Guess), `Battle/BattleSim.Hands.cs` (Escorts),
`War/BattleSim.War.Crews.cs` (garrison: pop), `War/BattleSim.War.Wrecks.cs` (hive: WreckKind.Thatch, its iron), `War/BattleSim.War.HumanPlan.cs` (Have "thatch"),
`War/V012Data.cs` (DriveData.Thatch), `War/V034Data.cs` (my ThatchData), `Play/DirectPart.cs` (sky: one `case Ride.Thatch: ThatchHud(ui)` in Draw),
`Crowd/CrowdPieces.cs` (picture pitch clamp 1.2 -> 1.5 rad: the Thatch lays to 85 degrees), `Crowd/CrowdVehicle.cs` (wreck stand-in), `data/interface.json` (hand: one field book line).

## View lines (View.cs / WarView.cs / SideView.cs)
None changed. `BattleSim.CopySkyRings` (public) implements the contract's `IBugWar.CopySkyRings`; `SteerNow` Mode 3 and `Fuze` filled for the Thatch.

## For the joiner and lead
- Join after sky. `DirectPart.cs` Draw: my `case Ride.Thatch` sits just before `default:`; sky may add `case Ride.Sky` nearby (keep both).
- Remake the icon sheet once after the last join (`card.recipe.thatch` from `assets/ui/cards/recipe.thatch.png`, `lesson.round` from `tools/icons/v012/v034thatch.py`).
- Crash check: a Thatch made at a gun works (cheat), driven by T a few seconds with left held, Hold fire on and off, a crewless one wrecked; a war as the bugs where
  "Round the guns" is bought (flights bend); save, load, draw.
