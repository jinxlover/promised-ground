# v0.3.6 review (fixes only)

Adversarial read of the joined `main-dirtside` (`git diff b85c730e..HEAD`, untracked files left out). No tests written or run, game not run, nothing deployed (the owner's rule).

## Result
No crash risk or broken rule found. One cleanup made. Release build: 0 errors, 22 warnings (the same old ones). Server not touched, so no tsc run.
**Protocol: 7** in the game (`Wire.Protocol`) and the lobby (`server/src/common.ts` `PROTOCOL`). Redeploy the lobby with it at release.

## Fixed
- `4bc25cb3`: the contract's `KeyBuilders` (11010) taken out of `Battle/BattleSim.V036.cs`. It was never used and lay inside KeySwitch's range (11000 + a works' slot).
  minds uses its own `KeyMend` 10995, which I checked is free against every seat key and every `Key + n` range.

## Checked, clean
- **Cut items:** nothing of the Deep Bore, legs, the Shift-queue, D25-D28 or the end panel's second column is in src, data, settings, server, icons (the atlas gained only
  `idle.households`), release lists or the wire. Design docs mark the Deep Bore cut; the end's Numbers (`PlayApp.App.cs Numbers`) are unchanged.
- **Hooks:** `HumanMayMend` and `HouseIdle` each have one body and are called (HumanMay's Mend case; the households' GroupInfo fill). Every new method is called.
- **D01:** every loop in 12-list-safety's Checked list is an index loop (Jobs, HiveOpen, Kit, BlastWalls, Ages, Walls x2, Spectate, Medics, Supply). Garrison left out, as Checked says.
  **D02:** `After()` now waits; `Before()` already did.
- **D03-D07 (the ship's computer):** the Mend lands through `MendOrder` (sets the team's Site, anchor goes with it), one at a time, never a commander's (Aide) team; teams on the
  commander's ring (not Asked) may be taken, as planned. Outlines short of goods or beds are skipped. Research, sky research, makes and kits ask `HumanAfford`; a first Engineers
  team is still made from the plain store. Walls before guns. **D04** (both players): Choose, Teams and SendFar pass over an outline that can't get beds; Choose's far branch picks it up
  once a home stands.
- **D08:** `ScoutLeg`'s nest is the household index, so `Since` is the right stamp.
- **D16:** the hole's crater is noted (war only); healing counts in Records.
- **D23, D24:** the idle flag is made by the rules and rides the frame (the generic packer carries the new field); households only where told. Records opens for a local bug player,
  stays closed for an online bug guest; old bug-war saves can't draw a step below 0. New `WarRecords` counters are saved with the war; the new scratch fields are `[Save.Made]`.
- **Rules:** no per-tick allocation added (stack spans, cached words); no foreach over a list its body changes; no code after a mid-line `//` in any added line; data numbers in data
  with a settings line (`tactics.bugs.idleNear`); no sounds, alarms, toggles or new keys. View.cs, WarView.cs and SideView.cs unchanged; `Orders.cs` has only `GroupInfo.Idle`.

## Left open (ideas for the owner, not fixes)
- The bug player's Period key still says "No idle Engineers" (as before v0.3.6).
- `NoBeds` asks `PopRoom`, which walks our bodies; it runs at most once a second per team and waiting gun pit. Cheap now; worth caching if a huge war shows it.
- Not checked in game: a minds wall line over the commander's trench ring; Records beside the Lessons page (both top left, as Records and Research are for us).

## The one crash check should run
- **A war played as the bugs, 4x, a few minutes:** idle households button (click, Ctrl+click), Comma, Ctrl+Comma, Apostrophe, Period; Records opened on all three tabs, closed;
  colony scouts sent twice; a bug hole blown in by our charges, then its crater healed by Masons; save and load with Records open.
- **A war played as the humans:** Records and both idle buttons; several buildings marked for Deconstruct while every labourer is hauling (the real D01 crash); a gun pit placed
  while beds are short.
- **The ship's computer** in that bug war: Engineers sent by Mend, a home first, the first wall.
- **Spectate** a minute. **An old v0.3.5 save:** may refuse, must not crash.
