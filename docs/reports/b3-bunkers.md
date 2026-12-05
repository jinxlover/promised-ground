# b3-bunkers: squads go into bunkers and board trucks (items 7, 17 rules, 8 "go in and fill")

Status: done (5 Dec 2026). Worktree E:/Dirtside-data/wt/b3-bunkers, branch track/b3-bunkers, cut from build3 at 97c391e.
The whole solution builds with no new warnings. B3BunkerTests: 4 passed, each seen failing once. SaveTests.EverythingIsSavedOrMarked passed. The game was not run.

## Done
- **The contract** (`War/BattleSim.War.Garrison.cs`): `CanEnter`, `EnterTarget` (one finder for the cursor and the order: a bunker whose walls hold the point, else a truck within about 1.5 m of its side), `Enter` (called from `GiveHands`), `EnterPosts` (ghosts at the ports: Cover 1, Act Aim, High) and `Evict` (called from `Wreck`).
  Reasons it gives: "Full: 11 of 11", "Being built", "In ruins", "Not ours", "Only people on foot go in", "Nobody left to go in", "Gas at its ports", "No room inside", "Gun trucks have no seats", "Ploughs have no seats", "The truck is busy".
- **Going in:** each man who fits gets a place at once (`Structure.Men`, `Body.Port`). The gunner takes a machine gun nest, the sergeant the middle front slit, the rest the other ports, then the 2 waiting places. They walk to the steel door at the back and go in one every `bunker.enterEach / 2` seconds (two every `enterEach`). Men who don't fit (bands, a full bunker) take cover behind it, using the cover track's `PostsFor`/`Score` and facing the bunker's front.
- **Inside:** `Body.Within` = the bunker, `Where` 3, and `Structure.Held` counts them. They are kept out of the table of neighbours (`Snap.Inside`), so `Closest`, melee, gas clouds and bug targeting never find them. **Bugs can't get in; they must break the bunker.**
  - Each man fires only at bugs the squad sees inside his port's arc (70 degrees for slits, 90 for nests). Shots start 1.2 m outside the wall, with the flash at the slit.
  - Waiting men fill a free port. A man whose arc has been empty for `swapAfter` seconds moves to a free port with bugs in its arc.
  - Mates inside tend the wounded; nobody crawls out.
- **Shelter:** a blast reaches men inside by `bunker.blast` (10%), or `portBlast` (50%) if it bursts within `portNear` of a port. Fire landing at a port burns that man (`flame.dugIn`). Hospital sleepers get the 10% too.
- **Coming out:**
  - Any move somewhere else takes them out at the door, then on their way. **Stop and Hold (H) keep them in.**
  - Gas at a port or the door: everyone comes out and falls back, never into a gassed bunker.
  - The bunker falls (`Evict`): everyone comes out at the door, stunned and a little hurt; sleepers stay asleep (this also serves the hospital). Squads told into it forget it.
- **Fall back (T):** goes into the nearest bunker with room on the way back (`BackTo` gives its middle, and `FallIn` takes them in). A full bunker: they stop close behind its wall, as before.
- **Idle squads:** they already went for a bunker first (cover track). That now works through the real `Enter`.
- **Trucks boarded by order:**
  - Move or Attack with What 2 on our cargo truck: it drops its hauling (`Ride.Holds`) and waits.
  - Men climb in one every `board.each` seconds within `board.reach`, with `Where` 4 and `Within` = the truck.
  - The next Move, Attack or T is driven there, and they get off at the end (`march.getOut`). Stop or Hold lets them off where it stands.
  - Gun trucks and Ploughs have no seats.
- **Picture** (`Places/WarYard.cs`): a bunker stand-in of boxes.
  - 0.8 m concrete walls; 3 slits in front and 2 on each side (dark bands); a nest in each front corner (dark recess, black barrel, orange tip); a steel door in a pale frame at the back, with the path leading from it.
  - Camera nearer than `interface.json bunker.roofFrom` (90 m): no roof, and the men show at their ports. Further out: the roof is on, with one orange pip per man inside.
- **Checks** (`tests/Dirtside.Sim.Tests/B3BunkerTests.cs`, 4 in all; each was broken on purpose and failed):
  - In by the door, gunner at a nest, nobody in the open, a move brings them out at the door, Wreck throws them out. Broken by removing Leave on a new order.
  - No blade reaches a man inside. Broken by putting the men back in the table: one got hurt.
  - Board, ride, Stop. Broken by not driving the truck.
  - CanEnter for full, unbuilt, not ours and truck; nonsense never throws. Broken by removing "Being built".

## Not done
- **"Leave" button on the bunker panel:** `Play/WarPanels.cs` isn't my file. For the join: a button on a bunker of ours that sends, to every squad with `BodyView.Within == building`, `new Order(OrderKind.Move, group, X - sin(Yaw) * (HalfDeep + 5), Z - cos(Yaw) * (HalfDeep + 5))`. A move to behind its door takes them out. Stop and Hold deliberately keep them in.
- **"In the bunker" in the squad's doing line** (`BattleSim.Orders.cs` `Doing()`, the bands track's file). One line for the join: `if (q.Enter >= 0) return "In the bunker";`.
- A rifleman at the second nest fires his rifle. Only the squad's gunner fires the machine gun (`WeaponOf` goes by role).
- **Small gaps:**
  - Men inside don't fetch ammunition; the fetcher waits until they come out.
  - Ghosts for T (fall back) into a bunker show cover round its middle, not the ports.
  - A band's ghosts may show two squads at the same ports (the order itself gives each squad its own).
  - A Shift-queued "go in" happens at once instead of being queued.
- The slits and nests are drawn at fractions of the bunker's size that match war.json's layout, because `BuildingInfo` has no ports.

## Joint additions
- **Joint files:** none changed.
- **New fields in BattleSim:** `_doorNext`, `_rideGoX` and `_rideGoZ` are saved automatically; `_enterSlot` is `[Made]`.
- **Hooks in my own files:**
  - `Man()`: men inside, men walking to the door, and clearing a stale `Where` 4.
  - `Wounded`: no crawling inside. `Helps`: nobody fetches a man across walls.
  - `Shot` and `Shooting` take an origin.
  - `SnapBodies` (`Snap.Inside`), `BlastBody` (the inside share), `Blast` and `Burn`.
  - `Kill`, `Down`, `RidesAlong` and `Boards` (`Where` 4).
  - `StepRides` (calls `StepGarrison` every tick, and `Ferry`), and `BackTo`.
- **For the join:**
  - `settings.json` still lists `war.buildings.*.ports.*.*` as "unused", but the rules now read them. Either leave them off F1 (negative numbers can't take the default slider) or give them ranges.
  - The bunker's "means" in `war.json` still says "going inside comes in a later build". Suggested text: "A buried concrete box: one squad inside fires out of slits and two machine gun nests; a steel door at the back. Bugs must break it to reach them. Only Engineers build it."

## Doc lines
- GAME_BIBLE.md:518: change the tag to *(Build 3: stand-in box; one squad goes inside)*. Keep problem, shape and why. Price: "It can't move, it is blind behind, and a squad inside can't fetch ammunition. Bugs can't get in: they must break it."
- CONTROLS.md section 3: "Right-click a bunker of ours (open door): the squad goes in at the back door; who doesn't fit takes cover behind it. Any move takes them out by the door; Stop and Hold keep them in. T falls back into a bunker with room. Right-click our cargo truck: they climb in; the next move is driven; Stop or Hold lets them off."
- HOW TO PLAY: "Zoom in on a bunker to see through its roof. Zoomed out, the orange pips on the roof are the men inside."

## Owner's play list
1. Build a bunker, select a squad, hover over the bunker (open door) and right-click. Do they walk round to the back door and go in two at a time, with the gunner going to a corner nest?
2. Zoom in (roof gone, men at the slits) and out (roof on, pips). Let bugs come. Do the men fire out of the slits and nests? Do the bugs have to break the bunker?
3. Move the squad somewhere else: they should come out at the back door. Press S or H instead: they should stay in. Press T near a bunker with room: they should go in.
4. Join two squads (J) and send them in. One should go in; the other should take cover behind the bunker.
5. Select a squad and right-click a cargo truck: they should climb in. Right-click somewhere far: the truck should take them and they get off near the place. Do it again and press S on the way: they should get off where it stands.
6. Shell or gas a bunker with men inside, and break one. They should come out at the door, stunned.

## Questions for the owner
1. Stop and Hold keep a squad inside a bunker. You said Stop and Hold get them off a truck; for bunkers, only "a move elsewhere" takes them out. Is that right?
2. Should a rifleman at the second machine gun nest fire a machine gun too? At the moment only the squad's gunner does.
3. The cut-away starts at 90 m camera distance, which is quite close in (about a 50 m wide view). Is that fine, or should it start further out?

## Review (5 Dec 2026)
Read the whole diff against build3. The rules hold together: one finder (`EnterAt`) behind `CanEnter`, `EnterTarget`, `Enter` and `EnterPosts`; `Ride.Holds` defaults to -1, so ordinary lifts are untouched; haulers drop work when a lift is set; medics skip men inside; men inside are out of the neighbour table. Two defects fixed:
- **The roof only changed when the rules stepped.** Zooming in on a paused game never took the roof off. `WarYard.Frame` now checks each bunker against the camera every frame and redraws it when the cut-away changes (no allocation: it walks the existing sites).
- **"Full: 11 of 11" was a new string on every ask.** The cursor asks every frame. The words are now made once (`_fullWhy`, marked `Save.Made`).
Built clean; B3BunkerTests (4) and SaveTests.EverythingIsSavedOrMarked passed. The game was not run.
Left as the report says (other tracks' files): the panel's "Leave" button, "In the bunker" on the doing line, the Shift-queued "go in". Also noted, not fixed: men on their way in still enter a bunker whose ports are gassed until the first is inside (the gas check runs once someone is in); a man who can't reach the door keeps his place.
