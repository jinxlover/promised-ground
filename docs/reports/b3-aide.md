# b3-aide: item 21, the AI troop commander

Branch `track/b3-aide`, worktree `E:/Dirtside-data/wt/b3-aide`, cut from build3 at d64db7e (after join 2). Nothing was run but the build and the tests below.

## Done
- **Hand over:** in a war `OrderKind.Auto` gives a squad (or band, Engineers, gun truck) to the commander: What 2 Advance, 1 or 0 Defend; X, Z its goal (0, 0: the Hive if found, else the orbit guess, else the nearest bugs known). One commander, one mode: the newest mode is used for all it has.
- **Take back:** any other order the player gives a squad takes that squad (and its band) back, and its waiting orders are forgotten. "Take all back" button.
- **Fair:** `Commander` (new `War/Commander.cs`) is handed an `IWar` and reads nothing else. Its orders wait in its own `Seat` at the Hive's delay and hand limit, then pass a gate (`AideMay`, `War/BattleSim.War.Aide.cs`) that allows only Move, Attack, Hold, Back, Face, Stop, Hold fire, Build of trench lines and banks that cost nothing, and Mend of an unfinished line outline. Everything else (Make, Unmake, Switch, Rally, Want, First, Remove, bunkers, mending) is refused. Its orders skip the Door and the order number.
- **Never spends:** its Engineers work only on unfinished line outlines at or near its lines; whatever else they pick by themselves (mending costs iron) is dropped. It never queues anything.
- **Advance:** digs or adopts a line, mans it, waits for 90 s of quiet + ammo + a depot with rounds near the next line, plans a line 150 m on, sends the reserve and spare squads forward to dig it (a screen squad ahead, the front line stays manned), then moves the front up. Keeps 2 lines behind manned; older lines are left standing. Falls back one line if the front breaks, retakes it after 30 s of quiet. Stops 1 km short of the goal, with too few squads, or near the building limit, and says why. Thin squads (under half) go to the rear lines.
- **Defend:** holds and mans its line only; never plans ahead.
- Before the war its squads hold fire; once the war has begun they fire at will again.
- **Saved:** state on `WarState.Aide` (mode, goal, stage, 48 lines, roles, seat); the brain is rebuilt after a load. SaveTests pass.
- **Screen:** Ctrl+U or the "Commander" button opens Advance | Defend (last choice lit; Ctrl+U twice keeps it). Advance asks one click (right click or Esc: default). "C" on strip cards and map signs, "(commander: Advance)" on labels, lines L0, L1... (dashed planned, solid dug) with an arrow on the ground and the map, and one status line: "Commander, Advance: 4 squads, 2 Engineers. Holding L2. Waiting for: a depot within reach of the next line". "The computer commands them again" now shows only in an old battle, where it is true.
- **Checks** (`B3AideTests`, 4, each seen failing once): hand over and take back; never spends (failed when allowed a bunker: iron 120 to 90); Defend digs and mans a trench; 200 thinks allocate nothing (failed with an allocation put in).

## Not done
- The builders track never ran: `Teams()` does not skip commander Engineers. Handled in my own file instead (`GuardAide`).
- Ploughs: the code sends them to rear line outlines only, but the Plough itself (builders) does nothing yet.
- Cover's trench places (track never ran): squads man a line with a drawn-line Move, which already prefers dug trench floor.
- Defend does not yet lengthen its line at the ends when it has more squads than the line needs.
- No News line "Squad 7 is down to 4 men" (IWar has no way to say it); thin squads are put on rear lines instead.

## Joint additions
- `War/BattleSim.War.View.cs` (not in my list, unavoidable): `War` now fills `AideMode`, `AideState`, `AideWhy`. One line.
- `WarState.Aide` (new saved class `AideState`). No data or settings changes; the `commander` block in war.json was already there.
- New renderer file `Play/CommandsAide.cs` (part of Commands).

## Doc lines
- CONTROLS.md:32: `| Ctrl+U | In a war: hand the selected squads, Engineers and gun trucks to the AI commander, Advance (then click its goal; right click or Esc: the Hive, or where orbit saw it) or Defend. Any order you give a squad takes it back; "Take all back" on its strip. Guns stay yours. In a battle: back to the computer. |`
- LOOP.md, "By hand, and by itself": "The computer never builds for you, except the AI commander's trench lines and banks, which are free. It never makes troops, never mends and never spends."
- HOW TO PLAY: "The commander. Select squads and press Ctrl+U, then Advance or Defend. Advance digs in, then creeps towards the Hive a line at a time: it digs, mans, brings the rear forward to dig the next line. Defend only holds. It plays at the Hive's pace and spends nothing. Give any squad an order to take it back."

## Owner's play list (please try)
1. Start a war, select 6 squads and 2 Engineers, press Ctrl+U, Advance, then right click (goal: the Hive's guess). Do they dig a line, man it, and later send squads 150 m on to dig the next?
2. Read the status line above the squad strip: does it say what it waits for (quiet, ammunition, a depot near the next line)? Put a depot near the next line and see it go on.
3. Let bugs hit the front line: do they fall back one line and retake it after?
4. Give one of its squads a move order: it should be yours alone again (no C). Try Take all back.
5. Try Defend on another group where no trench is: it should dig one where they stand and get into it.
6. Check stocks: nothing it does should cost iron. Say if it is too slow or too fast, and whether you can read what it does.

## Questions for the owner
- One commander for everything handed over; a new mode applies to all of it (plan I default 1). Fine, or one per group?
- It never orders squads into bunkers or trucks; they walk into a line, and a bunker the player built only if it stands in their way. Should it fill the player's bunkers on its line?

## Review (wave 3 reviewer, by reading)
- **Fixed, could crash:** `Commander.Assign` could hand out more places than it had squads (4 squads with "Squads in its screen" 2 and reserve every 2; or only Engineers handed over with "Fewest squads" 1). It then read stale group slots and could index past its arrays (a crash), or order the wrong group. Now: with no soldiers it only places Engineers; the reserve never takes the last squad from the front; the front share is held within what is left.
- **Fixed, logic:** after a broken line was retaken, the outline it had been digging ahead was forgotten and a second one planned on the same spot. Now the retake digs on with that outline.
- **Left, minor (owner may want it):** squads handed over before the war are set to hold fire; if the player takes them back before the war, they keep holding fire (the red box shows it). One H press undoes it.
- Checked and fine: the gate (free trench and bank lines only, no mending, no queue), the seat at the Hive's delay, take-back on any order incl. band orders, save marks (`_commander` is `Save.Made`, state on `WarState.Aide`), settings lines for all 22 numbers, trench lines cost 0, no per-tick allocation, renderer only draws and gives orders.
- Ran: build, and `B3AideTests` once after the fixes (4 passed).
