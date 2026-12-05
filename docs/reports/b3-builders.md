# b3-builders: items 12, 8 (rules), 22 (the Plough), Engineers to the front

Branch `track/b3-builders`, worktree `E:/Dirtside-data/wt/b3-builders`, cut from build3 at 97c391e (after join finish-1). Nothing was run but the build and the checks below.

## Done
- **Item 12, Engineers stacking:** `Gain(teams)`: 1 squad 100%, 2 150%, 3 200%, 4 250%, no more after 4 (`builders.teamAdds` 0.5, `teamsMost` 4). Idle teams skip full buildings; when the nearest is full they take work nobody is on (6 idle teams, 2 outlines: 4 + 2). A team sent by hand to a full building is let go when it gets there ("more squads on that building won't help"). Commander Engineers (`Aide > 0`) are counted but not steered.
- `Structure.Teams` (Engineer squads at work), `GainNow` (whole a second, Engineers + Plough) and `Machine` (the Plough's work) are filled; the hover "Engineers: 3 squads, 200%" now has numbers.
- **Engineers to the front:** with bugs near, two of four keep working at `underFire` (0.5) of the team's pace, the other two fight (0 = old behaviour: all stop). In their choice, work within `frontBonus` (150 m) of bugs our squads see counts 150 m nearer; work a Plough is on counts `ploughPenalty` (300 m) further.
- **Item 22, the Plough:** "Research: Plough" at the ship unlocks it (the "Not in this build" lock is gone); made at the ship (most 4; "Most Ploughs: n of 4"). Two crew ride it for good (Trade.Plough, `GroupKind.Plough`). It takes outlines by itself (first, else nearest dig head; never work with bugs within 80 m), drives to the dig head and works within 6 m: trench lines as 4 teams, everything else and mending as 2, **on top of** Engineers. Bugs within 80 m: it drives away from the nearest, waits 20 s of quiet. Move: drives there and stands, works again after `digAfter`; Hold: stands until told; Build/Mend with it selected: that work. Never hauled (its body is not a truck). Crew all dead: a wreck and "Plough lost". Status: "Digging line, 62%", "Building", "Mending", "Bugs near: backing off", "Nothing to build", "Driving".
- **Stand-in** (`CrowdKind.Plough`): J section 5 boxes, white blade front, toothed wheel back, black cab, orange roof plate, grey timber racks.
- **Item 8 rules, meeting point:** `Rally` What = building Number + 1 stores `RallyOn` and the building's middle. `Muster(q, from)` for new squads, Engineers and gun trucks: our standing bunker, soldiers get `Move` What 2 at it (bunkers track takes them in); our unfinished building, Engineers build it; any other building of ours, cover round it (`rally.around` beyond its walls); gone, its last spot and News "Meeting point lost: the bunker is gone". The gun works' rally works the same way.
- **Retired** `builders.afterThree` (war.json key, settings line, record field).
- **Checks** (`B3BuildersTests`, 4, each seen failing once with the code broken: no cap 3.5 not 2.5; cap 5 gave 5 + 1; lineTeams 0 left the line 0% dug; no bunker case sent the squad round it): Gain table; 4 + 2; Plough locked, then digs 100 m, then backs off from a nest 50 m away; meeting point on a bunker, then gone. Also ran SaveTests and ChangeTests once (new scratch fields, retired setting): pass.
- Build: whole solution, 0 errors, no warnings in any file I touched.

## Not done
- The Plough isn't driven *along* its line with its wheel on the cut in a smooth way: it drives to a point 4.5 m ahead of the dug end and stands while within 6 m, so it creeps forward in steps as the trench grows. Good enough for a stand-in.
- "Or is hit" for the back-off: only bugs within 80 m count (bugs that hit it are within that anyway).
- The cursor text "4 squads already: more won't help" (hands-ui's file); the player is told by News instead.
- Whether a new squad really goes *inside* the bunker depends on the bunkers track filling `Enter`; until then the Move What 2 is an ordinary move to the bunker and they take cover round it.

## Joint additions
- `Battle/BattleSim.Orders.cs` (not my file, three one-line changes, unavoidable for J step 6): orders by hand set `Hand` for Ploughs as for Engineers; `CopyGroups` maps Trade.Plough to `GroupKind.Plough`; `Doing` asks `Ploughing(q)`.
- `data/battle/war.json`: `afterThree` removed; the `ploughs` research lost `"needs": "Not in this build"`. `data/battle/settings.json`: `afterThree` line removed; plain words for `teamsMost`, `frontBonus`, `ploughPenalty`.
- New BattleSim fields: scratch arrays marked `[Save.Made]`; `_frontN`, `_ploughWhyOf` saved. A Plough's quiet-until tick uses `Ride.CrateAt` (saved). View.cs, WarView.cs, Orders.cs, PlayPart.cs: not changed.

## Doc lines
- GAME_BIBLE.md:569 (register, Plough price): "Can't fight, is loud and slow. It backs off when bugs come within 80 m, so the front still needs Engineers. It costs research (240 s, 80 iron, 30 copper), then 40 iron, 10 copper, 6 food and two people."
- VEHICLES.md:77: "Build 3 stand-in: boxes, researched at the ship ("Research: Plough"), made there, at most 4. Digs trench lines as 4 Engineer squads, builds and mends the rest as 2, on top of any Engineers there."
- ENGINEERS.md:48: "Engineers are the front: with bugs near, two of four keep building at half pace while the others fight, and they prefer work near bugs we see. The Plough builds in the rear."
- CONTROLS.md, meeting point: "Building selected, no squad: right click sets where its new troops go. On a bunker: soldiers go in, the rest take cover round it. On an unfinished building: new Engineers build it. On another building: cover round it. If it is lost they go to where it stood."
- HOW TO PLAY: "Engineer squads stack on one building: 2 build at 150%, 3 at 200%, 4 at 250%. More go to other work."

## Owner's play list (please try)
1. Make 5 Engineer squads, leave them idle, place a bunker and a depot: 4 should go to one and 1 to the other. Hover the bunker: "Engineers: 4 squads, 250%".
2. Send a 5th squad by hand onto a building with 4: when it gets there it should leave for other work.
3. Research "Plough" at the ship, make one. Draw a long trench behind your base: it should drive to it and dig, faster than an Engineer squad on another line. Then draw a line near bugs: the Plough should back off ("Bugs near: backing off"), and Engineers keep digging there.
4. Let bugs reach working Engineers: two should keep digging, two fight.
5. Click the ship, right-click a bunker, queue 2 squads: they should head for the bunker (go in once the bunkers track is in). Take the bunker down, queue one more: it goes to where the bunker stood and News says the meeting point was lost.
6. Say whether 4 times feels right for the Plough and whether the box model reads as "digger, blade in front, ours".

## Questions for the owner
- The Plough's colours: one painted look would make it all one colour, so each part has its own tinted material (white blade, orange roof). It won't follow a changed paint scheme yet. Fine for a stand-in?
- A Plough with no crew left becomes a wreck (no recrewing in Build 3). Fine?
- "Prefer outlines within frontBonus of seen bugs": read as "counts 150 m nearer when within 150 m of a bug our squads see now". Fine?

## Review (wave 2 reviewer, 5 December)
Read the whole diff against build3 and the plans (D item 12, item 8 steps 1-4, J). Items 12, 8 (rules), 22 and Engineers at the front are all there. Fixed:
- **Plough limit after loading a save:** `_ploughWhyOf` was saved but its words `_ploughWhy` were not, so a loaded war at 4 Ploughs answered "" and let a 5th (and more) be made. Both are now marked made-again, and empty words are never trusted.
- **A Plough told to move while waiting for quiet** stood still for up to 20 s, ignoring the order. Now a hand order is obeyed at once; the wait only holds back taking work. Its status says "Driving" then, not "Bugs near: backing off".
- **A Plough crew whose machine was destroyed** still marked its last outline as "a Plough is on it", so Engineers kept avoiding that work for the rest of the war. Only a crew with its machine counts now.
- `_frontN` marked made-again with `_front` (it was saved alone; harmless but untidy).
Build: 0 errors. B3BuildersTests run once after the fixes: 4 pass.
Left as noted, not defects: "or is hit" back-off (distance only); status says "Building", not "Building bunker"; a crew whose machine is destroyed stays as a small squad on foot, as a gun truck's crew does.
