# v0.1.4 track orders (notes 11, 1, 10)

Branch `track/v014-orders`, worktree `E:/Dirtside-data/wt/v014-orders`, cut from `v014`. Plans: `E:/Dirtside-data/v014-prep/11-*.md`, `01-*.md`, `10-*.md`.
Release build: 0 errors, 49 warnings (all older; none new). No change to `View.cs`.

## Note 11: several squads right-clicked onto a dug trench fill it (done in code)
- New `src/Dirtside.Sim/War/BattleSim.War.FillTrench.cs`: one answer for men in a trench. It takes the whole connected trench (every line joined end to line, no 8-leg cap, measured round the bends), puts a place every `trenchSpace` (1.6 m), nearest the click first and out both ways. The squads take runs side by side, sorted by where they stand, so their paths don't cross; each squad's men likewise. When it's full, the rest stand behind it, each near his own spot, never on the lip.
- `LineUp` (Bands.cs) keeps the plain click for every squad when the click is on or within `trenchNear` of a dug trench. `CopyPosts` then lays all of them as one (`LayTrenchShared`), so the ghosts are the posts the order sends.
- Same code for: one squad (`TrenchPosts` is now a call to it, keeping v0.1.3's half places for a lone squad before anyone stands behind), a band, many squads dragged along a trench, and a drag round a bend (both ends on the trench and the way along it about as long as the drag).
- Column and Ring keep their shape, as they do for one squad.

## Note 1: dragged formations no longer clump (done in code)
- A man in any formation may move at most `commands.formLeash` (0.5, new in `weapons.json`, with a settings entry) of the gap to the next man from his own spot, whatever the cover (`LeashOf`, `Snap`, `Best` in Hands.cs). This applies to dragged lines, click formations, bands and a clicked Line (`PostsInCover`). A small hole takes one man, and a dug trench still fills along its length.

## Note 10: Engineers (done in code)
- `war.builders.reach` 150 to 180 m (data and code default; the settings line now reads "Of where they were sent or last worked.").
- A team working on its own with nothing left in reach moves its search centre to where it stands and looks again (`Recentre`, Jobs.cs; called from `Teams`). It only does this when it stands inside our area of influence, so it works from job to job but never wanders to the front.

## Crash checks (tests/Dirtside.Sim.Tests/V011TrenchTests.cs; all 5 in the file pass)
- `Squads_clicked_onto_a_bent_trench_fill_its_whole_length`: 9 squads on a 300 m bent trench. Every ghost is in the trench, its nearest neighbour 1.1 to 2.2 m away, men on both sides of the click, no squads crossing, and the posts equal the ghosts through the real order path. A drag round the bend also puts everyone in the trench. When a short trench is full, the rest stand off the lip. Seen failing: LineUp's trench check off; the shared fill off (squads crossed); the bent-drag rule off.
- `A_dragged_line_keeps_each_man_near_his_own_spot`: two squads over shell holes, one on rolling ground. Seen failing with the leash off (3.2 m vs 1.67).
- `Engineers_with_nothing_in_reach_look_again_from_where_they_stand`: seen failing with `Recentre` off.

## Only the owner's play can confirm
- 8 to 10 squads clicked onto a long trench spread along it and fill it (ghosts first, then the men).
- Dragged lines over shell holes and rolling ground show even spacing with no clumps.
- Engineers keep going from job to job across the base.

## Questions for the owner
- A full trench: my brief says the rest stand behind it, 1.6 m apart in the trench. For several squads that's what happens. A lone squad still squeezes in at half places first (your v0.1.3 note #34, "every man holding a trench stands in it") before anyone stands behind. Keep that for a lone squad?
- A line dragged a few metres in front of a trench (ends more than 3.5 m off it) stays in front of it and is not pulled in.
- Idle bands moving to better cover (`ShiftBand`) still use the old 3 m search, not the new leash.
- Old checks not run (testing rule): anything that counted on men moving up to 10 m to cover in a formation may need its numbers brought to the new rule at the join.
