# v0.3.4 track: hive (bug base building)

Branch `track/v034-hive`, worktree `E:/Dirtside-data/wt/v034-hive`, from `d24b96da`. Plan `E:/Dirtside-data/v034-prep/plan-v034-hive.md`; the contract wins on names.
**Status: done.** Release build: 0 errors. No tests written or run; the game was not run (the owner's rule). The lead runs one crash check after the join.

**What is in**
- **B06 Warrens grown by hand.** Grow cards Warren (60 sap) and Tall warren (40 iron, 200 sap, after growth 3, the Hearth). Each standing one adds 250 / 750 room to the nearest
  place (6 a place). Only warrens grown as housing add room or can be taken back. The computer Hive grows one when a place is 85% full (every 120 s at most, on a husk first).
- **B14 Masons mend** hurt bug works while it is quiet: 4 health a second each, 3 at most, 0.5 sap per 100 health; "Mending" / "Waiting for sap". Never the Hive or a hole.
- **B15 Ruins stay.** Ours lie as low blocks (cover, block building) with a "shadow" in the wreck list holding a quarter of their iron. Labourers clear them by Deconstruct (drag or
  click; the iron lies as a pile; gangs stand round the ruin's edge). Biters strip ruins and vehicle wrecks when no man is within 60 m and carry the iron home; the ruin sinks and
  is gone with its last iron. The computer player clears ruins in its influence. A bug work brought down unburnt leaves a husk for 20 minutes; growing it again on it costs 0.4 and
  starts half grown (bug player's ghost snaps to it; the computer regrows digs, towers, gardens, Cisterns, floors and fallen grown works on their husks). Burnt: char, nothing.
- **B16 the Cistern** (ours: "Cask pit"): +1,500 room of each good, a drop-off nearer the dig (baskets, salvage and strip carriers use the nearer). Fallen unburnt, half its share of
  the store lies in its husk for the baskets; burnt, lost. One a place, inside a link circle. The computer grows one where its dig is over 150 m from home.
- **B12 (bugs' half):** the store's room is real. A full store: the basket waits; the dead's give-back waits as owed. The top bar's room counts Cisterns.
- **B25 Wide baskets** (lesson "loads"): baskets carry 10. **B26 the Listening floor** (ours: "Feeler pit"): every 10 s feels our moving wheels, digging and marching within 600 m;
  news for the Hive and rough rings for the bug player (60 s). The computer grows one at a woken place.
- **Data:** warren rows priced and growable, `cistern`/`listening_floor` growable, `ruins.ironBack/clearSeconds/coverShare/coverLeast` (+ settings lines), takeBack 0.75 and
  gardensMost 4 read (third and fourth gardens), bug words. **Art:** Cistern, Listening floor and their ruins (`build_works.py`, checks pass), four Grow cards, `lesson.loads` icon.
  GAME_BIBLE 8.47, CONTROLS 1j.4, `tools/release_needs.d/v034-hive.txt`. No downloads, no sounds, no new keys.

**View rule lines:** `PlaceNow` Gardens, GardensMost, Warrens, WarrenRoom, Feeler, Cistern; `BugNow.TakeBack`; `BuildGuess` Place, Key, Share, Snapped, SnapX/Z/Yaw filled
(CanGrow, CanGrowWork); `CopyStocks` bugs' Most adds Cisterns; `CopyWrecks` carries Kind Ruin (never drawn: its picture arrays hold none). No new view fields, no wire change.

**Lines in other tracks' files (minimal hunks):** `Jobs.cs` (stores) ruin clear time and gang ring; `Build.cs` (walls) our ruins block building ("Clear the ruin first"), bug husks don't (only their own low block, through Fits; the blocker now finds lying ruins and husks); `CommandsIntent.cs:124` (hand) "Clear this ruin" over a ruin's shadow; `HumanMind.cs` HumanMay
allows Deconstruct (group -1); `HiveMail.cs` OnErrand routes ErrandStrip (the contract missed it) and the doing hook; `BugHands.cs` (hand) Keys for the four kinds;
`check_assets.py` BUG_MORE + cistern, listening_floor.

**Choices (nobody asked):** tall warren after growth 3 (data and candidates; the brief said 2); husks are low blocks too (no walking through a 20-minute ruin; a regrowth builds over
it as Improve does); the computer Hive keeps two gardens (four is the bug player's limit); the Cistern's room is `cistern.room`; key `KeyRuins = 10980`; warren_tall shown
"Tall warren" to us.

**For the joiner / lead:** walls' Masons-on-a-line-front edits the same `MasonsHive`/`GrowBugWorks`/`Builds` lines; keep both (my mend checks `BugMending`/`Hurt034`). Ridge piece
mending (walls' `MendPieces`) is not called from the mend yet: it does not exist on this branch. Hand: draw the ghost at `BuildGuess.SnapX/Z/Yaw` when `Snapped`, word `Key`
(`noplace`, `taken`, `tall`, `circle`, `husk`), show `panel.refund.part`, and the bug panel's husk line `panel.husk` if wanted. Remake the icon sheet after the last join.

**Review fixes (after ae29fda8):** (1) the computer Hive's growth line was commented out by a misplaced note: fixed, its works grow again. (2) Husks no longer block our building
beside them (plan 5); our ruins still do. (4) Masons leave a hurt work when the store can't pay its sap, and outlines get Masons before mending. (5) Biters stripping a ruin stop at
its longer half and a step (as the labourers' gangs), so they reach it from any face. (3) rejected for this track: v034-hand already words both ruin lines ("Labourers can clear it",
`WarLabels.RuinWords`, WarLabels.cs:85 and WarPanels.cs:237 on track/v034-hand); I only changed the hover badge.
**Joiner:** v034-stores' new "Mend this" badge (CommandsIntent.cs) never sees a ruin (HandHouse skips ruins), so no clash with "Clear this ruin".
