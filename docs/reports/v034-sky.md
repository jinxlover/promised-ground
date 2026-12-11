# v0.3.4 track: sky (B03 Sky gun, B17 Gun nest, the post crews, SkyBurst, sky by hand)

Branch `track/v034-sky` in `E:/Dirtside-data/wt/v034-sky`, from `d24b96da`. Plan: `E:/Dirtside-data/v034-prep/plan-v034-sky.md`; the contract wins on names.

**Status: done.** Release build: 0 errors, no new warnings. No tests written or run, the game not run (the owner's rule). `make_icons.py --check` lists no sky names
(it still fails on other tracks' icons, as the contract expects). `check_assets.py`: no place problems.

## What is in
- **Post crews:** 32 squads of 3 after the gangs (`crews.posts`, `postSize`). A finished Sky gun or Gun nest takes a free post; a fallen one frees it and its men walk back aboard the ship.
  They see with the side's eyes, break and run and rescue their wounded by the gun crews' rules, fetch their own shells or cartridges from a store within 250 m.
- **Sky gun** (Age 2, "Guns against the sky"): fires only at flyers, 3D reach 350 m, never below 8 degrees, never bursting under 12 m; picks, leads, bursts of 8, barrels in turn.
  The pairs carrying the dead are flyers like any other. Its rounds burst in the air (`SkyBurst`): flyers only, true 3D, no crater, no thrown dead, no walls. The hood hides its crew
  from the Mourners, takes the stones its own fire calls down (the ports ring, as a bunker roof) and 85% of a blast.
- **Gun nest** (Age 1): the gunner fires the heavy machine gun across a 120 degree arc at bugs the side sees, belts of 200 from cartridges; the loader at his side; open to stones.
- **By hand (T):** Sky gun: new sight and panel (rounds, where the guns point, burst range); the mouse lays, held left fires. Gun nest: over its own gun, across its arc.
- **Computer player:** its Gun nests come from `humanAi.defences`; a standing post with no crew left is taken down so it is built and crewed again. (Sky guns: thatch.)
- **Models:** Sky gun pit and ruin; `tools/blender/sky_mount.py` (hood of seven slats, twin guns; three for the Thatch, `make_mount(barrels)`, `to_bpy`); Gun nest, yoke, gun, ruin.
  Turning pieces drawn by `Places/MountDraw.cs`. Cards `building.sky_gun`, `building.gun_nest`; research icon `sky_guns` (`tools/icons/v012/v034sky.py`).
- **Picture and sound:** 30 mm flash and muzzle smoke; rounds as tracer streaks that burst in the air; a small black puff and sparks. Sounds: the existing `autocannon_30`, `autocannon_30_he`.
- **Docs:** GAME_BIBLE 8.48 (before modelling) and the two anti-air edits; CONTROLS 1j.5.

## View border lines
- No new view fields. Filled the contract's `MountView` (Kind 1, 2), `SteerNow` Mode 3 with `Fuze`, `RoundKind.Sky`.

## Changes to shared or others' files (minimal hunks)
- `War/BattleSim.War.Haul.cs` (stores): one condition, a post's run goes to its own post (`PostRunTo`).
- `War/BattleSim.War.Mourner.cs` (thatch): the contract's one sky line, `FlyerReach` 3D both ways.
- `Places/WarLook.cs` (stores), `Play/WarLabels.cs` (hand): the allowed "as a gun" lines; `Places/WarYard.cs`: as a pit. `Play/DirectHud.cs`: made `partial` (Sky HUD in its own file).
- `War/V034Data.cs`: appended `SkyGunData.Hood`, `GunNestData.Out`, `SkyMountData.Gap` (own records), each with a settings line.
- `tools/blender/humans/build_war.py`: own block, plus three hooks (head info and pieces in `build`, mounts on the card in `whole()`, ORDER). `check_assets.py`: own budget lines.

## Choices made (no owner questions)
- A flyer overhead never makes a gun crew break (gun pits too): only bugs on the ground count as "near".
- Survivors of a fallen post go back aboard the ship (frees the post; no re-crewing, as pits).
- Crew posts turn with the gun (as a pit's crew), so the hood always covers them.
- The nest's machine gun sounds and looks like the squads' machine gun; its man is posed at the gun (Lay), rifle slung.
- Row `gun_nest` `arc` 60 is each side (the hand's rings); `gunNest.arc` 120 is the whole arc: the same arc.
- `skyGun.mount.muzzleOut` 2.4 and the posts were set to match the model (numbers stay the owner's).

## For the joiner and the lead
- Join after walls and hive (contract order). Possible text conflicts: `build_war.py` (stores and garrison add blocks too), `DirectPart.cs` (thatch may touch `Adopt`), `DirectHud.cs`.
- Remake the icon sheet once after the last join (`make_icons.py`).
- Households: the 96 post bodies come before the bugs; a war at the body limit may have one household fewer.
- Crash check ideas: build a Sky gun and a Gun nest (cheat), let a flight come over, take each with T, wreck one, save, load, draw.
