# v0.1.1 track: direct (wave 2)

Item 10: direct control. Worktree `E:/Dirtside-data/wt/v011-direct`, branch `track/v011-direct`, cut from `v011` at 7fcb91e.

## Status
Done in code. Builds with no new warnings. Checks pass, each seen failing once.

## What changed
- **Keys you can change:** direct control reads every key from the Keys page (`c.Map["direct.forward"]` and the rest of `KeyMap.Direct`): move, sprint, crouch, lie down, reload, grenade, vault, launcher. Esc stays fixed. The keys that drive also stop moving the commander's view (the bound ones, not W A S D by name). The sprint key is read like any other key.
- **No 1-9:** number keys no longer switch men. `DirectPart.Own` is now `KeyMap.Direct` plus Esc and P. The squad boxes on the man's HUD stay (health, the driven man lit), without numbers.
- **T picks:** the man (or vehicle) under the mouse; else the man in hand; else a random man of the first squad in hand. Men riding come first, so a vehicle's crew (or a squad on a truck) means the vehicle is taken.
- **Every vehicle:** the cargo truck can now be driven (new `SteerMode.Cargo`, wheels like the Sower). While driven, a truck with an errand keeps its load and goes on once let go; a free truck gets no new work. A plain HUD for the cargo truck and the Construction Vehicle: speed, the hull arrow, the word. The howitzer tank's chase view has its own hint (it was showing "right scope" and "R reload", which it doesn't have).
- **Hints show your keys:** every HUD hint is made from the player's keys, rebuilt only when a key changes.
- Refusal word for a body that can't be driven: "It can't be driven" (was "Cargo trucks drive by themselves"). T with nothing in hand: "Select a man, squad or vehicle".

## Vehicles
| Kind | Before | Now |
|---|---|---|
| Truck (cargo) | refused | drives |
| Sower | drives, aims the rack, fires | same |
| Construction Vehicle | drives (arm stowed) | same, own HUD |
| Ox | drives, turns its turret, fires | same |
| Howitzer tank | drives, aims, fires (stopped and settled) | same, chase hint fixed |
No other vehicle kinds exist (bodies.json: truck, plough, howitzer_tank, battle_tank; the Sower is a truck with Look 1).

## Lines outside my files
- `src/Dirtside.Sim/War/BattleSim.War.Haul.cs` (`Assign`): one condition, `&& !Steered(FirstTruck + t)`: a truck driven by hand is never given a haul job.
- `tests/Dirtside.Tests/DirectTests.cs` (`SlideAndRecoilComeBackToRest`): holds "Shift" as well as setting `In.Shift`, since sprint is now read from the held keys like the window gives them.

## Checks (`tests/Dirtside.Tests/V011DirectTests.cs`)
Each was broken once on purpose and seen failing:
- T with a man under the mouse takes him (broken: only bugs could be picked).
- T with a squad in hand takes a man of that squad, six times (broken: picked from other groups).
- A rebound forward key (I) moves the man and W no longer does (broken: W A S D read by name).
- Cargo truck, Sower, Construction Vehicle, Ox and howitzer tank: T takes each, it drives, the armed ones fire, nothing throws (broken: cargo truck refused).
The older `DirectTests` pass too.

## Please try this in the game
1. Keys page: change "Forward" under Direct control to another key. Press T on a soldier and walk with it. The hint at the bottom shows the new key.
2. Press 1-9 while driving a man: nothing happens to who you drive.
3. Select a squad, press T a few times (Esc between): you get different men of that squad.
4. Point at a hauling truck and press T: drive it with W A S D. Esc: it goes back to its job.
5. Select a Sower, the Ox, the howitzer tank and a Construction Vehicle in turn, press T: each drives; the first three aim and fire.

## Questions for the owner
1. The Sower's legs go down and up on the Vault key (Space by default). Fine, or should legs be their own key on the Keys page?
2. A squad riding a truck: T drives the truck, not a man. Fine?
3. A cargo truck you take keeps its job on hold (its load stays aboard) and goes on with it when you let go. Fine?

## Review (wave 2 review, 6 Dec 2026)
Read the whole track diff against v011: the sim side (Steer.cs cargo mode, Haul.cs Assign), DirectPart (keys from the map, no 1-9, T order, random man, Cargo ride), DirectHud (hints from the keys, Drive HUD), and the checks.
- Owner's item 10 is there in full: every direct key is read from `KeyMap.Direct` (Esc fixed, P and the game's keys pass through); 1-9 do nothing while driving (all pressed keys but the game's own are eaten) and the HUD boxes have no numbers; T takes the body under the mouse, else the man in hand, else a random man of the squad in hand; every vehicle kind (cargo truck, Sower, Construction Vehicle, Ox, howitzer tank) is driven, the armed ones aim and fire.
- Checked: a selected vehicle (Sower, Ox, howitzer tank, Construction Vehicle) is selected through its crew squad; the crew ride it, so T takes the vehicle. Cargo trucks have no group and can't be selected, so they are taken by pointing at them (T under the mouse). The hauling state machine loads and unloads only through the truck's own moves, so a driven truck holds its errand as the report says. Hints are rebuilt only on a key change (no per-frame strings).
- Fixed: stale "1-9 men" lines in `docs/CONTROLS.md` (the direct control row and the key table) and the `PlayContext.Direct` comment in `src/Dirtside/Play/PlayPart.cs` (comment only). Built: 0 errors. No behaviour changed, so no checks were rerun.
- Left as is (small): in the first half second after a vehicle is made its crew are not aboard yet, so T on its selected squad then takes a crewman on foot.
