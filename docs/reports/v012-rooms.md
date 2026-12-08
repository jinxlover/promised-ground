# v0.1.2 rooms (wave 4): Warrens, rooms, clearing, holding, the Hive inside

Branch `track/v012-rooms`, worktree `E:/Dirtside-data/wt/v012-rooms`, cut from `v012` after the wave 3 join (07617cb). Done.

## Done (B17 2, 3, 4, 1.4-1.6, 5 without the ship, 7; board q76-q87; the owner's Hive answer)
- **Rooms in the rules** (`Battle/Rooms.cs`): a plan per rooms file (warrenart's): slots, doorways, stairs, windows, next hop, which rooms see which. Per building: rooms cleared, bugs and ours in each, breaches, fallen rooms, eggs broken, resin on doorways, the heart. Everyone inside holds one slot (never two in one), walks straight lines slot to doorway to slot, up and down a ramp's three points. Inside, nobody is in the open table; men and bugs meet through the building's own list.
- **Seeing and shooting inside:** a man sees his room and the next room through a doorway (the line must pass its opening). The short gun's fan works inside: each bolt meets the first body on its line in rooms he sees and goes on through soft bodies; a mate on any bolt's line holds the pull (one at his shoulder is not on the line). Men fire on the move and stop at arm's length. `aimIn` before the first shot after a doorway (rifle 0.55, machine gun 0.9, short gun 0.2). C0's `InsideShot` is filled from the room list; from the open a man in a room is hit only at a window or a breach, mostly hidden (`clear.windowHide`).
- **The order** (right click; the enter finder in `Garrison.cs` widened): Warrens (living and fallen), the Hive, our Block, gun works, ammunition works, fitting hall, repair depot. Bunker and hospital keep today's code. The cursor gets `Rooms`, `Windows`, "Full", "Being built", "In ruins".
- **Clearing** (`War/BattleSim.War.Clear.cs`): the entry team (short guns first, then riflemen, the sergeant last, the gunner only if nobody else) stacks either side of the doorway, throws a grenade in when the room is heard, goes in one at a time (`clear.entryGap`), fights; a room is cleared after `clear.clearHold` with no bug in it; the rest come up; lowest floor first, up the ramps. A team that loses half pulls back and the next stacks; under `clear.clearLeast` they hold. All clear on a Warren: a man takes the flag to the flag point and hangs it (`HappeningKind.Secured`, `BuildingNow.Flag`, `Secured`). Squads told in later follow into cleared rooms.
- **Holding:** `clear.windowShare` of the men at windows of cleared rooms, facing the nearest bugs the squad sees (else spread round and up), the gunner at the widest; the rest wait in rooms beside manned windows and step up when one falls. Window men kneel under the sill (`Act.WindowAim`) until there is a target, then fire out (the bunker's port shot). The squad's eye sits at its highest manned window, past the wall. A bug back inside: they clear again. Labels: "Clearing 3 of 12", "Holding the windows", "Getting out", "Breaching", "Hanging the flag".
- **Leaving:** any other order walks them out by the nearest way out (put out after `stacks.leaveMost`); a building that falls puts everyone out round it, hurt if above the ground floor. Split and direct control are refused inside, as in a bunker.
- **Breaching:** explosives that do more than `stacks.breachHit` in one blow at a wall open a doorway into the ground-floor room behind (`HappeningKind.Breach`). As a goal: a double right click on a Warren's wall away from its doorways sends the engineer with charges (else a launcher) to blow it (`stacks.chargeWall`), then the squad goes in through it. Breaches heal over `stacks.sealSeconds` while the colony stands and none of ours is inside.
- **Warrens on the map** (`SettleWarrens`, after the colonies, dice from the map's seed): the Hive's ring, one living Warren for every colony, the rest by nests, the colonies' fallen ones, fallen ones in the wild along the old lines; in that order under `stacks.most`; never near our landing, apart, off ore fields, on ground they fit. Fallen ones are standing `_ruin` kinds (they stay and give cover).
- **Residents:** `stacks.residentShare` of each nest (small enough for the throats) sleep in its place's Warrens, Porters in larders, stores and nurseries. They count as deep asleep while nobody stirs the building; a woken colony pours them out at throats, breaches and (small ones) air holes, `stacks.pourEach` apart. Our men inside stir it: they wake and fight room by room.
- **Eggs and young:** our men in a nursery with no living bug break a clutch every `stacks.eggEach` (`BuildingNow.EggsGone`); a grenade in a nursery breaks them all. Shown, never said.
- **A new colony grows one Warren** (an outline its Builder bugs grow; `warren_low` seconds 240).
- **Infestation, height matters:** small woken bugs (`stacks.climbRadius`; never Psybugs or big bugs) near one of our buildings with rooms, or a Warren our men hold, climb its wall to the nearest window: `stacks.holeClimb` plus `stacks.climbPerMetre` a metre, so high windows take longer (`Act.Climb`, drawn going up the wall). Window men see and shoot them on the wall first. At the top they come into the room; it is no longer clear and the squad clears it. In one of our buildings with no squad they gnaw it. At most `stacks.climbMost` at once.
- **Glue bugs** inside spray a doorway to a room of ours shut for `stacks.resinSeal`. **Falling floors:** at `stacks.collapseAt` a Warren's top floor (a works' gallery) falls in.
- **The Hive inside:** its rooms file (warrenart's) with the heart (`stacks.heartHealth`). Men who see the heart's chamber pour fire into it; a squad with charges told onto the heart (right click on it) sends its engineer to throw them (`stacks.heartCharge` each). At nought the Hive falls: `BattleEnd.Won`. **Elite Hive guards** (`bug_guard`, `stacks.hiveGuards`) hold the gates' throats and rest in the guard rooms, asleep until our men come in, each holding its room and the next.
- **Short gun:** B17 4's numbers (170 a pull over 5 green bolts, pen 1.5, good 8, most 14, magazine 6, reload 4, aimIn 0.2); a first strike knocks a small bug back `knock` metres.
- **Nobody sees through walls:** squads, the small map and the drawn bodies skip a bug in a room unless one of ours sees its room.
- **Climb clips** (`tools/blender/bugs/climb.py`, numpy, no Blender needed): the whole walking body turned nose up on the wall, feet planted on it, scythes and feelers reaching up; for the Hurrier, Porter, Biter, Builder, Glue and Flame bugs (`assets/anim/bug_<kind>_climb.wlanim`, `Climb` in their body files and scripts' ACTS; long-legged ones take shorter steps). Listed in `tools/release_needs.d/rooms.txt`.
- Renderer: the new acts fall back to near clips until their own come (`CrowdKind.cs`).
- Data: `stacks.json` new keys (climbPerMetre, climbRadius, climbReach, climbMost, eggEach, chargeWall, leaveMost, heartHealth, heartCharge, hiveGuards), each with a settings line; aimIn and short gun numbers; `warren_low` seconds.

## Checks (`V012RoomTests`, each with `run.py --max 3`, each seen failing once)
1. Every rooms file makes a plan whose next hop agrees with a search. Broken: a door left out of the links.
2. The landing places Warrens under the cap, apart, standing, with residents; no colony's burrow is shut in. Broken: no residents. (It found a real crash: a war with no residents filled a table before it was sized. Fixed.)
3. A squad clears rooms of a middle Warren with two sleeping Blade bugs; never two in one slot; a war saved mid-clear loads the same. Broken: a man given a second slot without freeing his first.
4. Split and direct control refused inside, Move takes them all out, a fall leaves nobody inside. Broken: the fall skipped.
5. A small bug climbs to a held window and comes in; a breach opens a Warren room. Broken: the climber never let in.
6. The heart's death ends the war as `Won`. Broken: the heart's death not felling the Hive.
7. 200 ticks of men in rooms allocate nothing. Broken: an allocation in RoomMan.
8. Every bug small enough to climb has its Climb act and a clip that opens. Broken: the Flame bug's clip file moved away.
- Also run once: `RoomFileTests`, `SaveTests.EverythingIsSavedOrMarked` (it named warrenart's `RoomFile.Read` cache: now marked). Release build: no new warnings.

## Joint files touched (for the join)
- **View.cs: not changed** (`WhereIs.Room` was C0's).
- One-line hooks in files other tracks own: `BattleSim.Bugs.cs` (a bug inside or climbing steps in Rooms.cs), `BattleSim.Squads.cs` (See skips a bug in an unseen room), `BattleSim.cs` (Lift for Where 6 and climbers; bugs in unseen rooms not drawn), `War.cs` (the squad's eye), `BattleSim.Houses.cs` (residents don't move their nest's middle), `BattleSim.Fight.cs` (sleepers inside not blasted as if in the open; the short gun's knock), `War.Build.cs` HurtWall (breach), `War.View.cs` (BuildingNow rooms fields), `BattleSim.Orders.cs` (the squad's words), `HiveState.cs` (`HivePlace.Warren`), `V012Data.cs` (StacksData keys), `RoomFile.cs` (cache marked), `Crowd/CrowdKind.cs` (act fallbacks).

## Clips for the humans track (named; numbers from `E:/Mixamo/INDEX.md`)
| Act | Clip name | Mixamo |
|---|---|---|
| Stack (at a door) | `stack_door` | 0244 Crouch Look Around Corner, 0765 Stand Cover To Look, 0015 Rifle Kneel Idle |
| EnterRoom | `enter_room` | 0041, 0053 Rifle Side Step; 0050 Rifle Turn And Kick (kicking a door in) |
| WindowAim (kneel under the sill, rise to fire) | `window_aim` | 0026 Rifle Kneel To Aim, 0005 Rifle Stand To Kneel |
| Ramp (up and down) | `ramp` | 0559 Walking Up The Stairs, 0474 Running Up Stairs |
| Throw (grenade into a room) | existing throw | 0150 Toss Grenade |
| Short gun fire, reload | existing Fire, Reload | 0318 Gunplay With Remington Shotgun; 0176, 0181 reloads |
| Work (hanging the flag) | existing Work | 0321 Gunplay as a fallback |

## Not done / readings
- The AI aide never sends a squad into rooms (AI commander work is on hold).
- Residents move in at the landing only; a Warren a new colony grows later stands empty until its bugs use it.

## Please try (owner)
1. Right click a Warren with a squad: they stack at its doorway, go in and clear it room by room; the label counts rooms; eggs on the bottom floor break; at the end a man hangs our flag.
2. Make a Clearing squad and clear a Warren with it; then try a rifle squad.
3. Right click one of our Blocks or works: the men go to the windows facing the bugs. Let small bugs reach it: they climb the walls, the high windows later.
4. Double right click a Warren's wall with a squad whose engineer has charges: he blows a hole and they go in through it.
5. Take a squad with charges into the Hive and right click its heart.

## Questions for the owner
1. Breaching as a goal is the double right click on a wall (a plain right click uses the doorways). Fine, or its own button?
2. Hive guards never leave the Hive, even when it goes to war. Right?
3. The heart's wounds show on the Hive (its health drops with the heart's), so the heart model shows hurt and torn. Fine?

## Review (wave 4 review)
- **Bug fixed: the line test inside rooms.** In `FirstOnLine` the side-distance test sat inside a `//` comment, so any body ahead in a room the man sees counted as "on the line": a mate anywhere in front held every pull, and every bolt struck the nearest body ahead however far off its line. The test is code again.
- **Was left out, now built (B17 3.2 5, 3.3, 3.4):**
  - Kill moves play in rooms: `Takeable` lets in a man in a room; only moves that keep him on the floor (no throws, no lifts) fit there; the held man's floor spot follows the move while it stays in his room; a bug in a move inside holds its spot; nobody inside is knocked flying (`BattleSim.Kills.cs`, one-line hooks; `RoomHeld` in `Rooms.cs`).
  - Flame bugs burn the next room: a woken Flame bug inside with a man in a room it sees through a doorway burns that room every `flame.pause` (men burn as in a trench, `flame.dugIn`; fire shows on the floor) (`RoomBurn`).
  - The runner works for a squad holding a building with rooms: it may go when the building isn't besieged, goes out by the nearest way out, comes back in as a man waiting outside and deals the crate out inside (`RunnerMayGo`, `RunnerRank`, `RunnerOutOfRooms`). Crates already go to the door (crates track's code).
- Check 9 added (fire in a room burns the men in it; a Flame bug inside runs 200 ticks without breaking the rooms); seen failing with the burn taken out. Run once: `V012RoomTests` 9 of 9, `V012KillTests` 10 of 10.
