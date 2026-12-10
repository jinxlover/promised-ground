# v0.3.2 guns track (G04 Hold line and Walk, G06 a gun by hand, G21 the Ox's shells)

Plan: `E:/Dirtside-data/v032-prep/plan-v032-guns.md`. Contract: `E:/Dirtside-data/v032-prep/contract.md`. Worktree `E:/Dirtside-data/wt/v032-guns`, branch `track/v032-guns` from `5acdd415`.

## Status
Done. Release build of `Dirtside.sln`: 0 errors, no new warnings. No tests written or run, the game not run (the lead's one crash check after the join).

## What was built
- **Hold line (G04).** Gun pits: V while aiming, or the panel's Hold line. The guns lay on the block and wait; a dashed trip line lies further out (fastest bug kind seen x (flight + report + crew ready) + margin). A bug one of ours sees crossing it: 3 quick salvos, then one every 10 s while bugs cross; 10 s quiet and they wait again. No shell spent while laid. A Field or Walk runs over a Hold, then the guns go back to it. Ours inside: the crews wait unless given with the one-second hold. Sower: its whole rack once, then it scoots. Howitzer tank: holds a spot. The Ox: "Gun pits only". The ship's computer player holds a line with its mortars while it defends.
- **Walk (G04).** C while aiming, or the panel's Walk: drag the front, then click where it ends ("9 steps, 3 min", grey past the reach). Steps walk.step every walk.seconds, walk.shells salvos a step. Walkers in hand follow it walk.follow behind (at least walk.clear past the danger edge), fighting. Not from the small map ("Walk: on the ground").
- **Marks:** ground (amber laid block, trip line with pegs, faint later steps, arrow, the shape icons by the cursor), the small map (`Play/WarMap.Fires.cs`), strip words "Holding a line", "Walking fire", "Ours inside".
- **A gun by hand (G06).** T on a pit: the howitzer tank's aim view at that gun, one shell a click after the crew make ready, Q plain/smoke, T again low behind the gun. The crew keep working; the next of the crew takes the sight if the layer falls. T on a bunker: the machine gunner's sight in the slit (arc-limited, hold left fires, R reloads). T on a gunner in a trench: his gun on the lip (steadier, 120 degrees); W A S D or Space lifts it off.
- **The Ox's shells (G21).** Panel switches Piercing, Blast, Smoke (none lit: the crew choose). Shift+G on an Ox fires smoke rounds. Q or the wheel in its sight; half a reload to change ("Changing shells"); the kind on its machine card and in its sight. The slug goes through up to two more bodies after a kill, stops in Shield/Tunnel bugs and never on into our men.
- **Icons** `order.walk`, `order.holdline`, `order.shell_pierce`, `order.shell_blast`, `order.shell_smoke` (`tools/icons/v012/v032guns.py`), sheet remade, `--check` clean. **Docs:** CONTROLS.md 1h.4 and 1b's "can't be taken" line, GAME_BIBLE 8.34, ARTILLERY.md "Built in v0.3.2", CONTRACTS.md panel rows. `tools/release_needs.d/v032-guns.txt` (no new files the game opens).
- **Bunker slit check:** read `tools/blender/humans/build_war.py` (`slit_wall`): each slit has its four reveal faces through the wall and the inside face, so the camera in the reveal sees a closed slit. No model change.

## View.cs / WarView.cs / SideView.cs
- WarView.cs: only the `VehicleNow` summary: `Loaded` is 0 while the Ox's round is being changed (or not an Ox). No field added (the contract added them).

## Files
New: `src/Dirtside.Sim/War/BattleSim.War.Guns032.cs`, `War/BattleSim.War.HandGuns.cs`, `src/Dirtside/Play/CommandsWalk.cs`, `Play/WarMap.Fires.cs`, `tools/icons/v012/v032guns.py`, five icon PNGs.
Edited (guns' parts per contract 3.2): Fires.cs, Hands.cs (Follow), Orders.cs (Doing(Battery)), Squads.cs (Guns skip), Steer.cs, Men.cs (line 16), Garrison.cs (one branch), Rides.cs, Armed.cs, GunTank.cs, Tank.cs, Armour.cs (CopyVehicles), HumanArmy.cs; Commands.cs, CommandPanel.cs, CommandsDraw.cs, CommandsMachines.cs, DirectPart.cs, DirectHud.cs. `CommandsWalk.cs` is a new guns file for the Commands hooks (not in the contract's list).

## Choices made (nobody asked)
- Hold fire (the guns' Hold) also lifts a Hold line; a Field or Walk under way finishes. FireHold What -1 lifts the Hold and hands the guns back to their own fire (the computer player's way out).
- The Ox's icons are named `order.shell_pierce` etc. (not `order.shell.pierce`) so `make_icons.py --check` asks for them.
- The computer player's Hold decision key is 10910 (`KeyHoldLine`, Guns032.cs).
- Ride gained `Holding, HoldForce, TripAX..TripAt, ShellWant, Loaded, MissionKind, Swapping` (Rides.cs is guns').

## Review fixes (after the reviewer's six findings)
- **Walk followers no longer stall it.** They stand `walk.follow` behind the line, but never nearer than `walk.clear` (new, 6 m, weapons.json + settings line) past the next salvo's danger edge (mark half depth + growth + the gun's danger). Before, with blind drift the crews waited on them forever ("Ours inside").
- **Panel Fire** on the guns now always opens a plain Field aim (it kept the last Walk or Hold shape).
- **T near buildings:** the ground pick takes men inside **bunkers** only (Where 3 and the building's Purpose is Bunker): not rooms, hospitals, barracks or workshops. A gun crew under the mouse still beats the squad in hand (as the man under the mouse always has).
- **A Hold during a Walk** keeps the Walk's step clock (TripAt reset only when the Hold is entered at once).
- **Numbers to data:** the computer player re-lays its Hold when the spot moves more than `humanAi.aimMoved` (as the plan said; was 0.35 rad in code). `steer.nest.pitch` (20 degrees, was 0.35 rad in rules and window) and `steer.nest.pitAim` (300 m, a pit by hand's first aim) with settings lines.
- **The Ox's switches** read the Oxen in hand from the crews' rides, not the machine cards, so they light and toggle back with a truck also in hand or no room for cards. "Changing shells" shows only while the change is really under way (Swapping and Cool > 0 and shells aboard), as the sight's word.
- Contract drift: `V032Data.cs` gained `WalkData.Clear`, `NestData.Pitch`, `NestData.PitAim` (defaults equal the files).

## For the joiner and the lead
- Crash check: a Hold tripped (V, drag in front of a trench, wait for bugs), a Walk with a squad in hand following, a pit by hand (T on a gun crewman, fire, Q, T, T), a bunker nest and a trench gunner (T), the Ox's three switches and Shift+G, a Sower and a howitzer tank Hold line; save and load during a laid Hold.
- Orbit joins after guns: both add hands in Commands; guns' `_hand` values are Aim/Draw/Sure/WalkEnd and Move+FireMission (`_holdArmed`, `_missionSmoke`).

## Not done
Nothing left from the plan.
