# v0.1.2 track squads (wave 4)

Branch `track/v012-squads`, worktree `E:/Dirtside-data/wt/v012-squads`, cut from `v012` after the Wave 3 join (07617cb).
Plans: owner notes 'Squad size cap and boarding', 'Also look at why men get stuck', 'Bug: units stuck looping', 'Pathfinding advanced and intelligent for every unit', 'Many squads, one click'; ANALYSIS issue 5; EXEC012 squads brief.

## Status
Done. Builds with no new warnings. Checks `V012SquadTests` (3) pass; each was seen failing once.

## Why men got stuck (the real causes)
- A man with no headway for 2 s turned 72 degrees to a coin's side for a second and tried again. He never asked for a new way, so he walked into the same crowd again and again.
- Headway was measured by any step, not towards his place, so walking to and fro counted as moving.
- Arrival was 1.4 m. In a crowd of 60 to 100 many could never get that close, so they looped for ever.
- Posts could be laid 1.2 m apart (cover snapping pulled men into the same holes), closer than men can stand.
- The stall count ran only when a picture was made, so fast time didn't count it.

## Done
1. **Cap at 60** (`tactics.squads.most`, a band counts as one squad): a join past it is refused (rules: `GiveBand`, words in `BandWhy`; J greys with the same words through `JoinRefused`). Ctrl+number splits make bands of at most 60. A battle's muster and a war's squad slots never pass it.
2. **Stuck men** (`BattleSim.Move.cs`):
   - Headway is watched towards the place on every tick (fast time too).
   - After `stallAfter` s held up he asks for a new way and goes round on the freer side (fewer bodies, no wall), further each try.
   - A man walking to his post who is held up within `closeEnough` (+`closeCrowd` for a full squad) of it counts as there.
   - After `stallTries` tries he holds where he is with Job Stuck until sent somewhere else. Men on errands (loads, crates, buildings) never stop short: they stand `stallRest` s and try again.
   - Posts are never laid closer than `postGap` (1.8 m), in rows, cover snapping and cover search.
   - Stalls are counted where they happen, into the war's tally (`StuckMen`, `StuckBugs`) and `StallsMen`/`GaveUpMen`.
3. **Pathfinding, men and bugs**:
   - Long ways look `lookAhead` squares down the shared map and walk straight to the furthest one reachable in a straight, open, dry line that stays on the way (no shortcut through wire or bog). No zigzag on the 8 m grid. Same 192 maps.
   - Crossing a trench costs `trenchCost` on the maps (men and bugs may still cross). Buildings, water and wire costs as before.
   - Two streams meeting head on keep to the same hand and flow past each other. Far from their place each man keeps his own lane beside the long way, so a squad doesn't file into one gap.
   - Bugs: the same tries; then a small bug climbs over the others (kept, the owner likes it), then rests `stallRest` s and tries again.
4. **Many squads, one click**: `ICommanded.LineUp(groups, click, into)` (rules, `BattleSim.Bands.cs`). Each squad gets a line as wide as its men, side by side across the way, `lineGap` m apart, all facing the way they move; rows when many. The plain right click already uses it (`Commands.cs Spread`); a drag still sets the line by hand.

Numbers: `data/battle/tactics.json` squads (most, postGap, lineGap, closeEnough, closeCrowd, stallAfter, stallTries, stallTurn, stallRest, lookAhead, trenchCost), each with a settings line ("How they behave", "Squads on the move").

## Joint and other files touched
- `Orders.cs` (joint): `ICommanded.LineUp` and `JoinRefused` with defaults. View.cs not changed.
- `War/BattleSim.War.cs`: smoothed long ways for men and bugs; war squad slots capped.
- `Battle/BattleSim.Hands.cs`: posts kept `postGap` apart. `Battle/BattleSim.Muster.cs`: battle squads capped. `Battle/BattleSim.cs`: the old picture-time stall count removed.
- Window (`Play/Commands.cs`, `Play/CommandsIntent.cs`): two small hooks (right click uses LineUp; J asks JoinRefused). rtsui may move them; the entry points stay.
- `settings.json`: the old 'Most squads of ours' line for `squads.most` was a wrong label (the contracts say squad size); it is now 'Most men in a squad'.

## Checks (V012SquadTests; each broken once)
1. Sixty men through a 4 m gap: all at their place, close enough, or holding as Stuck after 90 s; nobody walking to and fro; stalls counted; no allocation while walking; the tries survive a save. Broken: Headway never holding.
2. A join past 60 refused, with words; a 64-man split makes no band past 60. Broken: the cap check taken out.
3. Three squads, one click: three side-by-side lines facing the way, no two men on one spot. Broken: LineUp handing each squad the click itself.
Also run once: the contracts check that every number has its settings line (passes).

## Please try (owner)
- Select 6 squads, join them (J): a 7th joins only while the total stays 60 or under; J greys and says why.
- Send a 60-man squad through a narrow gap between buildings: they go through without walking back and forth; any who can't hold where they are and hover shows "Stuck".
- Select three squads and right click once: three lines side by side, facing the way they went.
- Send a squad 500 m across open ground: they walk in a straight, spread-out stream, not zigzags or one file.
- Watch two squads cross paths: they pass each other.

## Mixamo clips
None needed by this track.

## Questions for the owner
- Squad cap: read as men in one squad, a merged squad counting as one. Ctrl+number on more than 60 men now makes two merged squads.
- A man who gives up holds there until given a new order. He doesn't try again by himself (no looping). Men on errands rest and try again.

## Review (wave 4 review)
Found and fixed:
- **A long march gave up for good far from its place.** The try count never went back to zero, so a man who met five separate crowds on a long walk held as Stuck in the open. Now real headway since the last stall (`squads.stallClear`, 10 m, with a settings line) starts his tries again. It can't loop: the best distance so far only falls.
- **The man the player drives could be frozen.** Move's own stall (round the crowd, then a 12 s rest) also caught the steered man walking into a wall. The steered man is now left out.
- **Smoothed long ways could cut through wire near the far end.** The open-line test allowed any square no costlier than where he stood plus a little, but costs fall along the way, so a wire square near the end of a 10-square look (diagonal) passed. The limit now falls with the way.
Checked and fine: the 60 cap (joins, J, splits, musters), LineUp facing and widths, no per-tick allocation, save of the tries, settings lines (the old 'Most squads of ours' label was wrong, `squads.most` was never a squad count).
Checks run once after the fixes: V012SquadTests (3) and V012ContractsTests pass.
