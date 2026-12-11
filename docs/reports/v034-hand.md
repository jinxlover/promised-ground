# v034-hand report (v0.3.4 "The base building")

Track v034-hand, worktree `E:/Dirtside-data/wt/v034-hand`, branch `track/v034-hand` from `d24b96da`. Joined **last**.
Release build: 0 errors, no new warnings. No tests written or run, the game not run (the owner's rule).

## Done
- **B18 reach rings.** With a kind in hand its ghost draws what it reaches in its own ink. Every one of that kind we already have draws the same ring faintly.
  Guns get their fire reach, plus their least range dashed. A gun with an arc (bunkers 90, Gun nest 60) gets a fan. The Sky gun gets a dashed sky ring and the spotlight its beam's fan.
  Stores, the ship, the repair depot, crates, the listening post, the fitting hall and the bugs' towers, floors and cisterns get their row reach. The Magazine has none (contract 9.13).
  Numbers: `RingsOf` (weapons.json, war.json light) fills `BuildingInfo.Fire/FireLeast/Arc`. Looks: interface.json `rings`.
- **B19 the build list never moves.** Every kind has its own square from war.json page and slot. A locked kind is a dark square, the same as an empty slot.
  Page names: "Page 2 of 3: Army (Tab)"; the bug pages are Places and Growths. **Shift+Tab** goes back a page. Same building turns to the kind's page.
  A rifle squad's list stays packed. A row with no square takes the next free one, and the game log gets a line.
- **B20 time left.** The label, the panel and the line hover say "Being built, 40%, about 35 s" (whole minutes past 60 s). The label's bar fills as it is built.
  The bugs' own sites say "Being grown". Enemy sites show no time.
- **B21 walls.** A gate (`onWall` 2) or a gun tower (`onWall` 1) in hand jumps onto our nearest wall piece (not one marked to come down), using `WallMath.OnLine`.
  It stays its half width inside the piece, as the walls rules demand, and turns across the wall the way the rules turn it (out, away from our nearest building; `WallMath.Inside`). For lines, a press moved more than `drawing.dragPixels` lays one piece. Clicks now act on release.
- **B22 the bug hand.** A Grow card's ghost rings the place it would join and shows its slots ("Seam 0/1, Gardens 1/2, Burrow 1/1, Comb 0/1"). Refusals use the bugs' words (`BuildGuess.Key`).
  On a husk the ghost stands where the rules snap it (`Snapped`). Ctrl+Z and an Undo button take back the last growing. A meeting place is set with a right click on the Great Comb or a Burrow.
  It is drawn as three link-coloured pegs, and new households walk there and wait (rules in `BattleSim.War.Meet.cs`). The Take back note now says "Grown: part back".
- **B29 small fixes.**
  - Production letters: R T F G H J Z X C V N M on the ship, a works, the Muster hall, the Great Comb and a Burrow. Shift+letter queues five.
  - Mend is on **K** (a deed shared with Split; anything merged in hand, squads or Engineers, splits instead).
  - "Cancel" on unbuilt sites, with no refund note.
  - Double click on one of our buildings takes all of its kind.
  - Edge snap (`drawing.edgeSnap`) for free buildings.
- Keys page, CONTROLS.md 1j.7 and the clash list in section 2 are written.

## View rule lines
- `WarView.cs`, `View.cs`, `SideView.cs` were not changed. I fill `BuildingInfo.Fire, FireLeast, Arc` in `RingsOf` (`War/BattleSim.War.Rings.cs`). For a spotlight these carry its beam's reach and arc.

## Files outside the hand's list (minimal hunks)
- `War/BattleSim.War.Online.cs`: the bug side's `Fits` now accepts `Rally`. Without it an online bug guest's meeting place was dropped. ONLINE.md 12 already promised it.
- `Play/WarPanels.MakeBar.cs` (garrison): one line in `MakeClicks` (`shift |= KeyShift`), so Shift+letter makes five on the Muster hall too.
- `Play/WarMarks.cs` (no owner): the bug meeting place mark. `Play/Ui.cs` (no owner): `DashedRing` and `Fan` without garbage. `Play/DirectPart.cs` (sky): T yields to `MakeLetters`.
- `Play/CopyTool.cs`: `UndoRing.Undo(..., side)`.

## Choices and changes from the plan
- No `Force` on a gate or tower order. `Force` sends the order to `CanImprove`, which would refuse a gate. The walls track's `CanBuild` routes a Gate by its purpose.
  The ghost's facing is across the wall. The rules' `CanGate` decides in the end.
- No `PlayContext.KindOnScreen`. The commands already have `SameBuildings` (Ctrl+click), and the double click uses it.
- Meeting place: "set" means farther than the building's own half size from it. I added no new number.
- Bug Take-back words do not use a percent, because the guest has no data.
- `rings.least` is 0.7, not the plan's 0.35: on the faint rings of buildings we already have (0.22) the plan's number left the least-range dashes near invisible (0.08).

## Review fixes (after cd1f7581)
- K split merged Engineers again: Mend now needs nothing merged in hand (`PartWhy() is not null`), not "no rifle squad". CONTROLS.md 1j.7 says so.
- Gun tower on a wall: no end snap any more. The walls rules refuse a spot nearer a piece's end than its half width, so a joint snap was always red. Both kinds now clamp inside the piece.
- Gate and tower ghost facing: taken as the rules take it (`host.Yaw + Out * pi/2`, `Out = -WallMath.Inside` from our building nearest the piece's middle, none: the ship), not "away from the ship". Walls marked to come down are skipped, as the rules' `WallUnder` does.
- The bug meeting place: the message is the bugs' own (`say.meet` "Meeting place set" in bug_names.json) and the pointer badge is their ring of three pegs, not our flag.
- Ctrl+Z says "Nothing to undo" (the bugs' `why.noundo`) when nothing was taken back, not "Undone".

## For the joiner and the lead
- Join last. Once walls is in, `WallMath.OnLine` and `WallMath.Inside` must be the walls track's (the ghost needs them filled; this worktree has the contract's stubs).
- The ghost works out the wall's Out from today's buildings; the rules fix it once when the wall is placed. They can differ only if a nearer building went up later. If walls ever puts `Out` in `BuildingNow`, read that instead.
- Once hive is in, `BuildGuess.Place/Key/Snapped` and `PlaceNow.Gardens/GardensMost` must be filled. The hand only reads them.
- Crash check (one, after the join): open the build list and page with Tab and Shift+Tab. Hold each new kind so its rings draw. Lay a wall by dragging and put a gate on it. Choose the ship and press R and Shift+T. Press K with Engineers. Cancel a site.
  Then save, load and draw. As the bugs: hold each Grow card, grow a dig, Ctrl+Z it, set a meeting place at a Burrow, then save, load and draw.
