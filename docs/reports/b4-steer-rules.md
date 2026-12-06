# b4-steer-rules (wave 1): direct control and the howitzer tank, the rules

Branch `track/b4-steer-rules`, worktree `E:/Dirtside-data/wt/b4-steer-rules`, cut from `build4` (52eae98). Items 1 and 2, rules only (the picture is steer-look's in wave 2).

## Done
- **Steer / Steering** (Battle/BattleSim.Steer.cs). Held state, not an order: never saved (marked), never recorded; a loaded war starts with nobody driven.
  - Can be driven: soldiers on foot (every role), the gun truck, the howitzer tank, the Ox (its gun stays the ox track's). Refused, with a reason in `SteerNow.Why`: bugs, workers, cargo trucks, Ploughs, gun crews, the down and asleep, men inside a bunker or on a truck ("Inside: leave it first", "On a truck: get off first").
  - Taking a body takes its squad and whole band back from the AI commander; the commander refuses a driven squad.
  - The man: WASD against where he looks, Sprint, Crouch, Prone, Vault (out of a trench, or into one he stands on), Reload, Grenade (thrown along the look; looking up throws further), NextWeapon (a launcher's tube). Fear still grows his spread; he never runs by himself.
  - One FireAlong per role: rifle, gunner, Engineer and the rest through ShotAlong (split out of the AI's Shot: same rounds, walls, penetration); the flamer through FlameAlong (the AI's gout); the launcher's tube through RocketAlong (still blast-rules' stub; his rifle works); vehicles through CannonAlong. Rifles fire one round a pull, machine guns while held, the flamer while held.
  - Spread = the AI's own (skill, pinned, fear, gunner standing in the open, the squad's steadiness) x hip or sights x moving.
  - His squad follows: further than `steer.squadFollow` (15 m) from their places, they are posted round him (an ordinary Move; a band's way for a band).
  - He falls: the hand goes to the next able man of his squad, then of his band, then ends ("Nobody left to drive").
  - Gun truck in hand: W/S throttle and brake (reverse once stopped), A/D steer (wheels turn only rolling, less at speed), the gunner's gun turns towards the look at `steer.truck.traverse`, left button fires it, R reloads.
- **Howitzer tank** (War/BattleSim.War.GunTank.cs): made at the gun works after "Research: howitzer tank" (recipe gun_tank), crew squad of 4 (`Trade.GunTank`) riding a body of kind `howitzer_tank` (new bodies.json row). Shows as a `GroupKind.Vehicle`. Fires the pits' shell through the pits' path and spread (blind / first / settled) only when stopped and settled (2 s), turret within 1 degree of the bearing (turret = the hull body's `AimYaw`, 0.17 rad/s), loaded (12 s), and between least 120 m and reach 700 m; otherwise it says why: "Too near: inside its least range", "Too far: beyond its reach", "Moving: it fires only when stopped", "Settling", "Turning", "Loading", "No shells". 12 shells aboard; refills at a store within supply.fetch. G (Fire order) on its group: salvos on the spot (Guess, CopyStakes, Firing answer for it); Cease ends; moving ends the mission. Left alone and holding it fires at the biggest reported crowd in reach with none of ours near. Crew all gone: a wreck. Driven by hand: tracks (turn on the spot), the turret follows `Steer.AimX/AimZ`, left button fires.
- Data: steer.json `moveSpread` 1.6, `squadFollow` 15 (followFrom stays the camera's); bodies.json `howitzer_tank`; settings lines for all of them.

## Files outside my list (smallest changes)
- `Battle/State.cs`: `Trade.GunTank` appended. `War/BattleSim.War.Tanks.cs`: VehicleWhyNot "howitzer_tank", RaiseVehicle. `War/Build4Data.cs`: SteerData MoveSpread, SquadFollow. No joint file changed.

## Checks (tests/Dirtside.Sim.Tests/SteerTests.cs; all through tools/run.py; the game was never run)
All five pass; each was seen failing once for its own break (all broken in one run, then reverted):
1. Walk (and unknown body / bug refused, let go): broken by moving him with 0 speed.
2. Fire, hits only where aimed, reload: broken by ShotAlong never firing.
3. Man down -> next man -> ends; commander take-back; save/load starts with nobody: broken by NextMan finding nobody.
4. Howitzer tank refusals, fires once stopped, shell lands, shells come back: broken by dropping the least-range check.
5. No allocation per tick while driving: broken by an array made in StepSteer.
Also run once: SaveTests.EverythingIsSavedOrMarked, ChangeTests.EveryNumberIsDescribed..., SettingsTests. Solution builds, no new warnings.

## For steer-look (wave 2)
- The driven man shoots from `_g.Walk + 1.35` standing (0.85 crouched, 0.25 prone, +0.36 in a trench); match the first-person eye to it.
- Send the same Body each frame; when `Steering().Body` changes (the hand moved on), adopt it. Body -1 with a Why: show it and leave.
- Howitzer tank: `Steering()` gives Least, Reach, LandX/Z (held to the reach ring), Flight, Spread, OnBearing, Settled, Shells, Reload, Word. Its group is a Vehicle; tell it from a gun truck by its truck body's kind `howitzer_tank`. The turret is that body's AimYaw (AimPitch rises with range, for show).
- Fire held is fine for the tank (it fires once loaded). Edge keys (Reload, Grenade, Vault, NextWeapon, a rifle's Fire) are taken on the press.

## Please try this in the game (after wave 2)
1. T on a rifleman: walk, sprint, crouch, lie down, Space out of the trench, shoot bugs, R to reload, G to throw. His squad should follow you.
2. Let him die: you should be put into the next man of his squad. Hand a squad to the commander, then T one of its men: it is yours again.
3. A gun truck: drive with W A S D, the gun follows your look, left button fires.
4. Research and make a howitzer tank at the gun works. G on a nest: it stops, turns, fires. T into it: aim close (too near), far (too far), fire while driving (refused), stop and fire.

## Questions for the owner
- Should a driven soldier's rounds hit our own men in his line of fire? Built: yes (you aim; the AI holds fire instead).
- Left alone, the howitzer tank fires on its own at reported crowds, as the pits do. Hold fire (the squad's hold fire) stops it.

## Review (wave 1 review, 5 December 2026)
Read the whole diff against build4: plan L 1a/3.1/3.3/3.4, critic 2.1, 3.2, 3.13 and the brief's extras (names, TakeBack, band follows, bunker/truck refused, FireAlong per role, gun truck W/S/A/D, man down then next man then end, held state not saved, howitzer tank stopped + settled + on bearing + loaded, least/reach refusals with reasons, gun works after research). All present. Found and fixed:
1. **The driven body coasted.** Far from the bugs, a calm walker (or a moving truck) skips its own tick 3 times in 4 (`Coasts`, War/BattleSim.War.Quiet.cs), so in a real war the driven man or vehicle ignored the keys most ticks away from a fight. Fixed: `Coasts` never takes the driven body (one condition, outside my file list). New check `SteerTests.TheDrivenBodyNeverCoasts` (seen failing with the fix removed, then passing).
2. **G for smoke on a howitzer tank** was offered as possible but does nothing (it carries no smoke). `GunTankGuess` now refuses it: "It carries no smoke shells".
Checked and fine: no allocation per tick (Steer/SteerNow/Order are structs), new numbers in data with settings lines, Ride's new fields saved, steer state marked, commander refuses a driven squad or band, no old/new switch. Ran only SteerTests (6 pass).
