# v0.3.4 review of the join (main-dirtside, 445cf3c7..caf0e99c)

A hunt for what breaks only where the seven tracks meet. No tests written or run, the game not run.
Release build: 0 errors after the fixes.

## Fixed (each its own commit)
- **A fallen gate's ruin was a door** (walls x hive). The ruin's low block came from `Box`, which makes every
  gate's block a Door. Way maps see a door as open ground, but the block still stops bodies. So bugs and our
  trucks would plan through a fallen gate's gap and stick at the rubble. `RuinBox` now sets `Door = false`
  (`War/BattleSim.War.Husks.cs`).
- **Computer player's plating key clash** (garrison x the v0.3.3 keys). `KeyPlate` 13200 lay inside
  `KeySwitch + building place` (11000 to 13367). Moved to 13500 (`War/BattleSim.War.Muster.cs`).

## Checked, no problem found
- Every contract hook has one body and a caller; MastSpots is called from SkyPick, and SkyHurt from SkyBurst.
- No code is hidden behind `//` on any added line (scanned every added line in `src`).
- Keys: the production letters work. WarPanels (Order 55) takes them before KitPanel (58) and Commands (60).
  Mend on K is listed in SharedByDesign.
- Build list: no two rows of one side share a page and slot. Every buildable row has a square.
- Data: no repeated keys or names after the merges. Every number has a settings line (the 3 kills.json bite
  lines are from before this update).
- Release files: every path in `tools/release_needs.d/v034-*.txt` exists and is tracked.
- Online: protocol 5 in both `Wire.cs` and `server/src/common.ts`. The Mounts and SkyRings panels are packed
  and read. The bug guest's Rally and Ridge orders pass the order filter.
- SkyBurst touches flyers only: no crater, no ground effect, and nobody on the ground is hurt.
- Stone is in Cost, its indexer, CanPay, Pay and PayBack. Only buildings cost stone.
- Post crews sit outside Infantry, groups and the order filter, and they see with the side's eyes.
- No new per-tick allocation in the rules. Owner rulings hold: no alarms, sounds, toggles or market;
  "Extra carry weight" is named as ruled.

## Small things left as they are
- A sky round's burst height uses the walk ground and its start uses the drawn ground, so the tracer's end
  can sit a little off on rough ground. It only affects the picture.
- A post (Sky gun or Gun nest) whose crew all die stays silent until it is taken down and built again. That
  is the design (as gun pits); the computer player does it by itself.
