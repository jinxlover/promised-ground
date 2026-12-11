# v0.3.4 track: v034-thatch (the Thatch, the Hive learns the sky guns)

Plan: `E:/Dirtside-data/v034-prep/plan-v034-thatch.md`. Contract: `E:/Dirtside-data/v034-prep/contract.md`.
Branch `track/v034-thatch` from `d24b96da`. **Join after `v034-sky`**: the Thatch lays and fires through sky's `SkyAim`/`SkyShoot`, and sky's `SkyBurst` must call `SkyHurt`.
Build: Release, 0 errors, 22 warnings (none in this track's files), after the review fixes too. No tests written or run; the game was not run.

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

## Review fixes (after the review, 11 Dec)
- **By hand it fired one round, then never again** (with sky's code joined): the steered branch of `StepThatches` now runs the mount's `Cool` and `Pause` down each tick and
  sets `Firing`, as sky's `SkyTurn` does. (`SkyTurn` itself is not in this branch; the hand-rolled turn is the same rule.)
- **Squad strip and cards**: vehicle kind 4 shows `card.recipe.thatch` (`CommandsDraw.cs` KindPicture).
- **The spotter is drawn**: the crew's leader kneels on a step inside the hood, his head at the slot low on the left, turning with the hood (sidecar `crew.spotter`;
  `CrowdVehicle.cs` reads it, `CrowdVehicles.cs` places him; two one-line hooks in `CrowdPart.cs`). The first view sits at his eye.
- **The hood and guns are sky's module now**: `build_thatch.py` imports `tools/blender/sky_mount.py` (`sm.hood(k, 3, "ring")`, `sm.guns(k, 3)`), outer barrels splayed
  1.5 degrees, plus Thatch skirts closing its sides and front, a band, the spotter's step; the wreck uses `sm.hood`'s bent slats and snaps the left barrel. Hull ring and trough
  widened to the mount's 1.25 m ring, driver's hatch moved forward. Card re-rendered. Built with sky's file copied in for the run (not committed): **re-run
  `build_thatch.py` after the join only if sky changes `sky_mount.py` again.**
- **Numbers**: `thatch.mount.gap` 0.36 (the model's), `muzzleUp` 2.85, `muzzleOut` 2.4 (new geometry), settings line. The computer player's 2 m, 40 m, 30 m, 25 m, 30 m are now
  `humanAi.skyAloft, skyGunOut, thatchOut, thatchApart, stoneNear` (a `partial record HumanAiData` in `HumanSky.cs`, so the contract's line stores also edits is untouched).
- **Hint** from the player's keys (drive, mouse, left, right, view, Esc) instead of a fixed string.
- `check_assets.py`: `thatch_` pieces get the Ox's vehicle budget (one line). Still failing as the Ox does: hull UV overlap (shared swatches), no health bands in sidecars.

## Choices (instead of asking the owner)
- **Appended to my own record** `ThatchData`: `health 2400, road 7.5, ground 5, followGap 18` (with settings lines).
- **Fire button greyed, not hidden** (no new PanelKind allowed): "Fires only at flyers".
- **Only the computer's Mourners** leave ringed targets alone; the bug player's flights still stone where they are sent (they still bend round rings after "round").
- Spectate unchanged (no flights there).

## Lines in files other tracks own (minimal hunks)
`Battle/BattleSim.Orders.cs` (ThatchOrder, GroupKind.Vehicle, ThatchDoing), `Battle/BattleSim.Fires.cs` (Guess), `Battle/BattleSim.Hands.cs` (Escorts),
`War/BattleSim.War.Crews.cs` (garrison: pop), `War/BattleSim.War.Wrecks.cs` (hive: WreckKind.Thatch, its iron), `War/BattleSim.War.HumanPlan.cs` (Have "thatch"),
`War/V012Data.cs` (DriveData.Thatch), `War/V034Data.cs` (my ThatchData), `Play/DirectPart.cs` (sky: one `case Ride.Thatch: ThatchHud(ui)` in Draw),
`Crowd/CrowdPieces.cs` (picture pitch clamp 1.2 -> 1.5 rad: the Thatch lays to 85 degrees), `Crowd/CrowdVehicle.cs` (wreck stand-in, crew.spotter), `data/interface.json` (hand: one field book line),
`Play/CommandPanel.cs` and `Play/CommandsIntent.cs:159` (hand's: vehicle kind 4, its name, ThatchInHand, greyed Fire; mendable; the plan named these lines, hand's edits there are on other lines),
`Crowd/CrowdPart.cs` (stores': two one-line hooks, ShownInside and Spotting), `War/V021HumanData.cs` (contract: `partial` on HumanAiData's declaration line only), `tools/blender/check_assets.py` (one line).

## View lines (View.cs / WarView.cs / SideView.cs)
None changed. `BattleSim.CopySkyRings` (public) implements the contract's `IBugWar.CopySkyRings`; `SteerNow` Mode 3 and `Fuze` filled for the Thatch.

## For the joiner and lead
- Join after sky. `DirectPart.cs` Draw: my `case Ride.Thatch: ThatchHud(c, ui)` sits just before `default:`; sky adds `case Ride.Sky` nearby (keep both).
- `build_thatch.py` needs sky's `tools/blender/sky_mount.py` beside it (it is in sky's branch). The committed models were built from sky's current file.
- settings.json: my Thatches line (base 2358) sits next to sky's Sky guns line (2357); keep both lines as they are.
- Remake the icon sheet once after the last join (`card.recipe.thatch` from `assets/ui/cards/recipe.thatch.png`, `lesson.round` from `tools/icons/v012/v034thatch.py`).
- Crash check: a Thatch made at a gun works (cheat), driven by T a few seconds with left held, Hold fire on and off, a crewless one wrecked; a war as the bugs where
  "Round the guns" is bought (flights bend); save, load, draw.
