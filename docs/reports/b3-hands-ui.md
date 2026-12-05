# Build 3, track hands-ui (wave 1, finishing run): the hands on screen

Branch `track/b3-hands-ui`, worktree `E:/Dirtside-data/wt/b3-hands-ui`, cut from `build3` at c56b3c0. Finished; all committed.

## Done
- **One Intent decides the right click** (new `Play/CommandsIntent.cs`, `Hover`). Worked out once a frame. `RightDown` and the badge both read it. Order: bug = attack; a door that takes them = go in; our own squad in hand = face; another group of ours = follow; a building in hand and no squad = meeting point; a Plough over an unfinished outline = `Mend`; ground = move (guns alone: a short salvo, as before).
- **Item 17, enter cursor (bunkers and trucks):** asks `CanEnter(group, x, z)` for each walker in hand (at most 16). Yes: an open-door badge, and the click sends `Move` What 2 at that point. "N go in" shows when not all fit. No: a shut door with the rules' reason, and the click moves as usual. `CanEnter` still says no until the bunkers track lands, so today no door shows.
- **Item 18, cover shield:** the very ghosts a click would make (`CopyPosts` on a separate 16-squad plan). The level is the one most men would get (`PostGuess.Level`; a tie gives the lower). Green = high, red = low, a hollow outline in the open. Fill 0.45, outline 0.6, open 0.3, all from `interface.json` `badge`. Hidden over panels, the strip and bugs, while dragging, past 480 m and with hints off. Asked again only when the point moves 1 m and at most 8 times a second.
- **Item 15:** hold Shift and the ghosts show where each moving squad in hand will stand (`CopyGoing`, alpha 0.7, only while the squad is more than 3 m away). This works in the free hand and during a right-drag.
- **Item 10, squad bar:** dead squads have no card. The bar is hidden until the mouse nears the bottom, with a faint "Squads N" tab. It is one row of 56x34 cards, with `<` `>` arrows at each end (click, or hold to repeat). The wheel also slides it. A squad picked by key (1-9, Ctrl+A, comma, full stop, Tab, J) is slid into view. The help line stays. `StripShape` and `ui.Call("squads.strip")` are kept.
- **Cards:** `xN` for bands, 0-3 amber veterancy bars from `GroupInfo.Level`, `PL` for Ploughs, `GT` for gun trucks, `C` for the commander. The label adds "(N squads joined)". Ploughs are named "Plough N".
- **Item 6:** **J** joins any number of selected squads of one kind into the lowest-numbered one (`Join(head, other)` for each). **K** splits (`Part`) and selects every squad that `CopyBand` named. There are new Join and Split buttons in the orders panel, greyed with the reason (mixed kinds, guns, nothing joined).
- **Item 8:** with a building that sends people out selected (the ship, or a works with a people-raising recipe like the gun works) and no squad, a right click sets its meeting point. That sends `Rally` with What = the building number + 1 under the mouse (`House`), else 0. A flag badge shows by the pointer. On the land, a thin line and a stand-in flag (pole and square) show while that building is selected (`WarMarks.Rally`). The old panel button stays.
- **Plough (J step 7, hands part):** right-clicking an outline with a Plough selected sends `Mend` with its number. There is a `PL` map sign with its hover words. (The Plough is still locked "Not in this build" in data; this is ready for when it is unlocked.)
- **Hints by the cursor:** a toggle on the menu's keys page, kept as `option.hints` (`KeyMap.Hints`, `PlaySettings.Hints`), together with `interface.json` `hints.on`.
- **No garbage:** `Go`'s `Comparer.Create` and `LinePlan`'s sort lambda are replaced by one cached `Comparison`. The hover path reads the selection by group, not through the `SortedSet`. Measured: 0 bytes for 100 hovers.
- **Checks:** four in `CommandTests.cs`, each seen failing once with its part broken: dead squad has no card; what the pointer says is what the click orders (face, move, attack, and a war's ship meeting point); Shift shows going ghosts and no Shift none; hover makes no garbage. `CommandTests` all pass (7). The whole solution builds with 53 warnings, the same as before; none in my files is new.

## Not done
- **Flag sound:** the game has no interface sounds yet, so the meeting point has no sound.
- The door works only once the bunkers track fills `CanEnter`. "Go into the bunker on the meeting point" waits on the builders track filling `Rally` What (the sim stores only the point today).
- Shift shows the current destination only, not queued orders (plan default).

## Joint additions
- None to data or joint files. One line outside my list: `Play/KeysPage.cs` gets the "Hints by the cursor" toggle (no other track owns it).
- `data/interface.json` `badge` says "The amber ! on a building..." but holds the cursor badge's numbers (offset, size, fill 0.45, outline 0.6, open 0.3). I used it for the cursor badge, as F-cursors meant. The `_` comment there should say so.
- **For aide (wave 3) and others:** right-click logic now lives in `Hover` (CommandsIntent.cs). Add new cases there, not in `RightDown`. Orders go through `Give(c, o)` (keeps `LastOrder`).

## Doc lines
- CONTROLS.md sections 1/2: **Join selected squads into one: J** (one kind only, any number). **Split a joined squad: K**. Both layouts.
- CONTROLS.md section 3: **Badges by the pointer:** a faint shield (green high cover, red low, hollow none) where a right click sends them. An open door means they go in (bunker or truck), with "N go in" when not all fit. A shut door gives the reason. A flag means the meeting point. The badges can be switched off in Menu > Keys > "Hints by the cursor".
- CONTROLS.md section 3: **Meeting point:** select the ship or the gun works, then right-click the ground or a building. A flag and line show while it is selected.
- CONTROLS.md section 3: **Squad bar:** move the mouse to the bottom to show it. Arrows or the wheel slide it. Dead squads leave it. `xN` = joined squads, amber bars = veterancy.
- CONTROLS.md: **Hold Shift:** ghosts of where squads on their way will stand.
- Key precedence: **F10 mode, then the build bar, then the hands, then the menu.**
- CONTROLS.md:55: delete "taking a squad out of other groups" from "Left out on purpose".

## Owner's play list
1. Let a squad die: its card should vanish. With the mouse away, only a faint "Squads N" tab sits at the bottom. Move to the bottom: the bar slides up. Use the arrows and the wheel with many squads. Press a group number: does the bar slide to it?
2. Send a squad far away. Hold Shift while it walks: each man's ghost should stand where he is going. Let go: gone.
3. Select a squad and sweep the mouse over open ground, a crater rim, a bank and a trench. Is the shield faint enough? Does green or red match where they then stand?
4. Select 4 rifle squads and press J: one card `x4`. Press K: 4 cards, all selected. Try rifles with Engineers: refused, with the reason.
5. Click the ship, then right-click the ground: a flag and line while the ship stays selected. New squads go there.
6. (After the bunkers track) Hover a bunker with a squad selected: an open door. A full one: a shut door and why.

## Questions for the owner
- Should the bar also stay up while squads are selected? I read "only when the mouse is over it" literally: hover only.
- A right click on your own selected squad without dragging still moves them to that spot (only a drag turns them). Is that fine?
- Ploughs: the right click on an outline sends only the Ploughs. Other selected squads do nothing then. Fine?

## Review (5 Dec 2026)
Read the whole diff against the brief, the owner's notes (items 6, 8, 10, 15, 17, 18) and the sim contracts it calls (Join/Part/CopyBand, Rally, Mend, Move What 2, CanEnter, CopyGoing, PostGuess.Level).
- **Fixed:** the squad bar did not slide to a squad picked by comma, full stop or Tab, though the report said it did (only 1-9, Ctrl+A and J set the seek). `Idle` and `NextKind` now set it too (CommandsOrders.cs). Built; `CommandTests` 7 of 7 pass.
- **Checked, sound:** Intent precedence matches the brief; the click forces a fresh door/shield answer, so the badge and the order agree; Join sends `Join(head, other)` and the sim accepts it (same Trade, Soldiers or Engineers); K's `CopyBand` before `Part` reselects every member (Give is immediate); Rally `What` = building + 1; the meeting-point line is skipped while the point is still on the building (default); `PostGuess.Level` is filled by the sim, so ghosts and shield read the same cover; no new per-frame allocation found.
- **Left as noted:** no flag sound (no interface-sound hook exists; a new sound would also break "no new effects"). The door shows nothing until the bunkers track fills `CanEnter`. "Hospital: 3 asleep" on hover (medics report) is still unbuilt; it was not in this track's brief.
