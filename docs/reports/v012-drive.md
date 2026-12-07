# v0.1.2 track drive (wave 3)

Branch `track/v012-drive`, worktree `E:/Dirtside-data/wt/v012-drive`, cut from `v012` after the Wave 2 join (a6a82cd).
Plans: B12 rules (2.1-2.7, 2.9-2.11) and its critic, B13 gaps 1, 2, 3 and 15, the notes on squad size and boarding, board q40, q41, q52-q57, and the EXEC012 drive brief.

## Status
Done. 6 crash checks pass, each seen failing once.

## Done
- **One drive model for every vehicle** (`War/BattleSim.War.Drive.cs`). Transport, Sower, Construction Vehicle, howitzer tank and Ox all move only through it, whether driven by hand (T) or by the computer.
  - **Wheels** steer the front wheels and turn through an arc. Turning circle = wheelbase / tan(steerMost), about 14 m across. They never turn on the spot.
  - Too fast for the grip in a bend, a wheeled vehicle runs wide.
  - **Tracks** run one track faster than the other, and pivot on the spot.
- **Ground.**
  - Uphill is slower. Steeper than climbMost, up or across, is refused, so nothing ever tips.
  - Rough ground, soft ground and liquid slow it. Roads are faster.
  - **Mud only slows**: never below bogCrawl. The wheels spin (Slip), and it always gets out.
  - Wire and traps slow it through the defences' GroundSlow hook.
- **Trenches** are crossed straight on, at a crawl, where they are no wider along the way than trenchGap.
  - Trucks: 1.9 m, enough for a single trench.
  - Tanks and the Construction Vehicle: 2.8-3.0 m.
  - Crossing does nothing to the trench or the men in it. No ruts are pressed across a trench.
- **Plain ruts that fade** like foot paths. They are pressed on one thread, at most plan.ruts a pass:
  - `Earth.Rut` on soft ground (it gained `fades`);
  - worn ground on firm ground;
  - a churned ring where a tank pivots;
  - roads worn as before.
- **Boxes.**
  - Men and bugs are pushed out of a vehicle's box, not a 2 m circle. A man in front of a vehicle coming at him steps aside.
  - Vehicles stop against walls and against each other. Faster than ramSpeed, both are hurt.
  - Big bugs are rammed: both hurt, by mass.
  - Small bugs are run down by any driver.
  - **Our men are run down only by a vehicle driven by hand, faster than crushSpeed.**
  - A bug's nearest target is measured to the box (`Closest`).
- **Computer drivers** (`War/BattleSim.War.DriveWay.cs`).
  - **Way plan:** A* on a grid of 2 m squares, 128 across, round the vehicle. Far goals take the long way's next point.
  - It plans by its own width and running gear. Closed to it: buildings (clearance), parked vehicles, walls and water, slopes too steep, holes deeper than craterDeep (wheels), bog at or past bogAt, and trenches too wide.
  - Our men make a square dearer, so it plans round them.
  - The way is pulled straight to its corners. A trench is approached square on.
  - **Driving the way:** it steers at a point on the way, slows before bends, rough ground, trenches and the end, and makes three-point turns when the point lies behind or inside its circle (tracks pivot).
  - **Men in the way:** it waits for a man ahead, plans again, then creeps on at Creep after waitMost, with no harm.
  - **Stuck:** with no headway for stuckAfter it backs off on a lock and plans again. After its tries it gives up and says **"Can't get there"**, and the order ends. It never loops.
- **Orders.**
  - **Reverse** is a button and key (Delete), for transports and vehicle squads, and works with Shift. It backs along its way, nose kept.
  - A move behind it nearer than **reverseNear (40 m)** backs up by itself.
  - **Fall back** reverses its first fallBack (30 m).
  - **Face** turns a stopped vehicle (tracks pivot; wheels shuffle forward and back, never into our men).
  - The Sower turns to its fire target where it stands. The Construction Vehicle faces its work. A boarded transport turns its tailgate to the squad.
  - **Sent in one go with men on foot**, a vehicle keeps to withWalkers x their slowest pace until it arrives (B13 gap 15).
- **CX-12 Troop Transport.**
  - **Unload** (the button, or the unload key with transports in hand): it stops, everyone gets out over the tailgate behind it, and they hold there.
  - With a squad aboard, the player can still drive it or send it somewhere. Told a move, the squad rides there and gets out as before.
  - Its panel adds Face, and says "Troop Transport, 6 aboard" or what it is doing.
  - Its seats come from war.json transport.seats.
- **Boarding.**
  - Men **queue** behind the tailgate, one pace apart, and **climb in** one at a time (`Act.Board`; climbing lasts 1.5 x board.each).
  - **A band too big for the seats** splits off the squad nearest the tailgate whose sergeant stands and whose men all fit. That squad leaves the band and boards. Riflemen of the rest fill any spare seats (a bigger vehicle). The rest stay outside as their own band.
  - **If there is no full squad** (no sergeant, or none fits), the men nearest it, up to the seats, split off as a new squad and board.
  - A band's squads can share one transport.
- **The picture's hooks:** `BodyView.Steer` (front-wheel angle, or right track speed minus left) and `Slip` (from `DriveView`). Vehicles never "coast" on cheap ticks (`Quiet.cs`, one condition).
- **Icons:** `order.reverse` and `order.face` (`tools/icons/v012/drive.py`). The atlas is made again at the join; `--check` now misses only point and sweep (defences). Also `tools/release_needs.d/drive.txt`.
- **Data:** `drive.json` rewritten per kind (wheels: wheelbase etc.; tracks: gauge etc.) plus a `plan` block. Settings groups "Driving" and "Way planning" (track drive). The old hull-turn numbers (gunTank.turn, battleTank.turn, steer.truck.steer) are gone: drive.json replaces them, with no switch.

## Joint and other tracks' files touched (one line each, for the join)
- View.cs: **not changed** (Steer and Slip were laid out by C0).
- BattleSim.cs: one new line in the view loop, `DriveView(i, ref v)`, beside the kills track's line.
- BattleSim.Orders.cs: `Give` calls `VehicleOrder` first; `Doing` shows `DriveSays` for a squad with a truck.
- Quiet.cs (defences): `Coasts` skips vehicles.
- Earth.cs: `Rut(..., fades)`.
- Footing.Ways.cs: `ShutWide`.
- Build4Data.cs, war.json, steer.json, settings.json: the old turn keys removed.
- CommandPanel.cs:
  - The transport row gains Face.
  - Face arms a click for every group (it was a right-drag mode that the right press reset).
  - `GiveChosen` sends to transports in hand.
- Commands.cs, CommandsOrders.cs, CommandsTrucks.cs: the Reverse key, Reverse and Face clicks, the transport's Unload and header.
- Garrison.cs, Rides.cs, TruckOrders.cs, Armed.cs, Plough.cs: boarding, unloading, driving, facing.

## Crash checks (`tests/Dirtside.Sim.Tests/V012DriveTests.cs`, each `run.py --max 3`, all 6 pass, 8 s)
Each was broken once on purpose and seen to fail:
1. Full-lock circle within 5 %; no turn standing still; a tank pivots in place. Broken by a yaw rate from the steer alone.
2. A goal 60 m behind is reached by a three-point turn, never on the spot; 25 m behind, it backs there. Broken by switching three-point turns off.
3. A slope too steep is refused; bog crawl and out; a narrow trench is crawled; a wide trench ends in "Can't get there"; a tank dips through, and the man in the trench is unhurt. Broken by never measuring trenches.
4. Hand driving runs a man down; a computer driver stops, waits and creeps, and he is unhurt. Broken by computer drivers ignoring men.
5. A band of 3 x 11 into 11 seats: one full squad boards, queues and climbs, and two stay a band; with no sergeant the nearest men split off. Broken by sending the whole band.
6. 80 vehicles of every kind with 132 men: no NaN, 0 bytes allocated over 2 s of the whole war step, then a save and load mid-turn. Broken by an array made per plan.

Also run once because I changed settings: `V012ContractsTests.Every_number_has_its_settings_line` and `ChangeTests.EveryNumberIsDescribed...` pass. The Release build has 55 warnings, as before; none are new.

## Clips for the humans track (Mixamo; `E:/Mixamo/INDEX.md`)
| Act | Clip name | Mixamo |
|---|---|---|
| Board (climbing in over the tailgate) | `board_climb` | 0678 "Starting To Climb Onto A Box Or Short Fence"; spare 0745 "Pulling Up To A Ledge" |
| Idle while Job = Boarding (waiting in the queue) | `board_wait` | 0020 "Rifle Idle Looking Around"; spare 0055 "Idle Holding A Rifle While Shaking Legs" |

Until these come, `Act.Board` falls back to Idle (CrowdKind's default).

## Not done
- Downhill speed-up (the plan's downMost) is not modelled. A vehicle holds its speed downhill and never runs away.
- The picture (springs, wheels as pieces, track scroll, dust and mud) is vehicle-look W4's. Part damage and bench shooting are armour W4's.

## Please try (the owner)
1. Select the transport, press T and drive it round the base. It turns in arcs, can't turn standing, and slows over craters and soft ground.
2. Board a squad into the transport. They queue behind it and climb in. Send them somewhere, then press Unload: they get out at the back.
3. Join three squads into one, then tell them into the transport. One squad gets in and the rest wait outside.
4. Send a transport to a point just behind it: it backs up. Send it far behind: it turns in three moves.
5. Press Reverse (Delete) with the Ox selected, then click behind it: it backs there, front still facing the bugs.
6. Dig a single trench and send a transport across it: it crawls over. Dig two side by side: the transport says "Can't get there", and the Ox crosses.
7. Drive the transport by hand into your own men at speed (they get hurt). Send it by order through them: it stops and waits, then creeps past.

## Questions for the owner
1. The panel calls it "Troop Transport" (short for CX-12 Troop Transport). Fine?
2. With a squad aboard, you can still move the transport yourself, and the squad stays aboard. Fine?
3. "Too wide" for a truck means more than about 1.9 m along its way. So a truck crosses a single trench square on, and not a double trench or a slanting crossing. Fine?
4. The Face button now waits for a click on where to look, for squads too, not a right-drag. Fine?
