# b3-join-finish-2: finishing wave 2 joined into build3

Worktree `E:/Dirtside-data/wt/build3`, branch `build3`, 5 Dec 2026. Game never run; no tests run (no conflict forced a rewrite).

## Joined (in order, `--no-ff`, no conflicts)
- `track/b3-bunkers` (6 commits): squads go into bunkers by the back door and fire from the ports; Stop/Hold keep them in; trucks boarded by order; Evict when a bunker falls; cut-away bunker stand-in with roof pips.
- `track/b3-builders` (5 commits): Engineers stack 100/150/200/250%, two of four work under fire; the Plough (research, made at the ship, most 4, backs off from bugs); meeting point on a building (`Muster`); `afterThree` retired.
Both tracks had commits.

## Checked
- Solution builds (Debug and Release): 0 errors; no warnings in any file either track or this join touched.
- Seam: builders' meeting point on a bunker sends `Move` What 2 through `GiveSquad` -> `GiveHands` -> bunkers' `Enter`, so new squads really go in.

## Join additions (left open by the bunkers track)
- `Play/WarPanels.cs`: bunker panel shows "Inside: n of room" and a **Leave** button. On the click only, it walks the bodies for men with `Within` = this bunker and `Where` 3 and sends each of their squads a Move to 5 m behind the door.
- `BattleSim.Orders.cs` `Doing()`: "In the bunker" when the squad is told into one.
- `war.json`: the bunker's text no longer says going inside comes later.

## Doc lines applied
- GAME_BIBLE: bunker tag and price; Plough tag and price.
- VEHICLES: Plough Build 3 stand-in note. ENGINEERS: the stacking numbers and "Engineers are the front".
- CONTROLS section 3: meeting point on buildings, bunkers (with Leave), trucks.
- HOW TO PLAY: stacking, the Plough, bunkers and roof pips.
- BUILD3_TRY: play items 15 (bunkers, trucks) and 16 (Engineers, Plough, meeting point); "Not in this build" is now only kit and veterancy (23).

## Left as is
- `settings.json` still lists `war.buildings.*.ports.*.*` as unused (keeps them off F1, since negative numbers can't take the default slider).
- Small gaps the bunkers report lists (Shift-queued "go in" is at once; a rifleman at the second nest fires his rifle; men inside don't fetch ammunition).

## Questions for the owner
Carried from the two track reports (bunkers 1-3, builders 1-3); their defaults kept.
