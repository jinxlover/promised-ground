# Build 3, track bands (wave 2): item 6, merge and split squads (rules)

Branch `track/b3-bands`, worktree `E:/Dirtside-data/wt/b3-bands`, cut from `build3` at de40852. Finished.

## Done
- **Join and Part** (`Battle/BattleSim.Bands.cs`). Join(Group = the head or any member, What = the squad joining) works for any number of squads. If the joining squad is already in a band, its whole band comes along. Part (any member) breaks the band back into its squads. Nobody moves when squads join or part. `Squad.Band` = head slot (the head names itself), -1 alone. It was already saved; a save and load test passes.
- **CanJoin(head, other)** is the one rule: same Trade, and only Soldiers or Engineers. Never Armed, Plough, Crew, Trucks or Workers. Lone specialists, once they exist, get let in there.
- **One group to the player:** `GroupOf` gives a member's man the head's number. `CopyGroups` shows one line per band: men and Full summed, the average X/Z of the members, Ammo/Nerve weighted by men, `Squads = n`, Level/Kits/Asleep worked out from every man, plus Aide, and Engineers stay Engineers. `CopyBand` lists the members.
- **Orders:** an order to any member goes to every member (`Give` → `GiveToBand`/`GiveSquad`). Move/Attack/Patrol lay **one shape over all the band's able men** through CopyPosts. Posts and ghosts come from the same answer: either the player's Post orders, numbered across the band, or `LayPend` when no ghosts were sent. Enter (What 2) is not laid as a shape: each member goes in as a lone squad would (the bunkers' rule). Stop keeps the band. Mend goes to every member. Build sends the band's other Engineers to the same site, each counting as one team.
- **`Lay` split** into `FrameOf` (the shape), `PlaceOf` (place k of N; changes nothing), `LayInto` (writes a squad's men from place n on) and `LayRest`. `LayBand` uses the same pieces. Members are kept apart through `_taken`.
- **CopyPosts** answers for a whole band, saving and putting back every member's posts. The scratch grows once to fit the largest band. **CopyGoing** (cover never wrote it) shows the posts of a moving squad, or of every moving member of a band. It shares `GuessAt` with CopyPosts.
- **TidyBands** runs once a second, from `Queues`. Members with nobody standing leave. A band whose head has fallen gets its lowest surviving member as the new head. A band of one is dissolved.
- Whole solution builds with no new warnings. `B3BandTests` (3 checks) pass, and each check was seen failing once: GroupOf returning the member, CanJoin always true, and the band's move without `LayPend`. `SaveTests.EverythingIsSavedOrMarked` passes.

## Not done
- **No keys, buttons or cards.** Wave 1's hands-ui track never ran (see b3-join-1). J/K, the greyed button, the `xn` on cards and re-selecting after K are still to be built in the renderer. The rules for them are ready: `Join`, `Part`, `CopyBand`, `GroupInfo.Squads`. Until then the owner can't join squads in game.
- `RaiseSquad` doesn't reset `Band` (War.cs isn't mine). TidyBands drops dead members within a second, so the only gap is a slot raised again inside that second.
- A patrol's turns and the queued orders of a band are carried out by each member on its own: a patrol turns as small lines, and a member doesn't wait for the others before its next queued order.
- No Auto formation (owner).

## Joint additions
- None. No data, joint or View files were changed. Behaviour change in my file: `Best` now prefers a war's dug trench (+1.2, as `PostsInCover` and `Score` already do), so formations, a band's plain line included, settle into dug trenches. **Cover track:** `CopyGoing` now exists in `BattleSim.Hands.cs`. Keep its band loop when you write yours.

## Doc lines
- CONTROLS.md section 1/2 rows: **Join selected squads into one: J** (same kind only: rifles with rifles, Engineers with Engineers; any number). **Split a joined squad: K** (each squad stays where it is). Both layouts.
- CONTROLS.md section 3: clicking any man of a joined squad selects all of it; its card shows `xn`.
- CONTROLS.md:55: delete "taking a squad out of other groups" from the "Left out on purpose" line.
- HOW TO PLAY: "Select several squads of the same kind and press J: they fight as one bigger squad with one card, and every order and formation uses all their men. K splits them again. Each man keeps his kit and experience."

## Owner's play list (once J and K are on keys)
1. Select 4 rifle squads, press J. Is it one card with all the men?
2. Right-drag a line, then try Z X C V. Is it one big shape, with every man where his ghost was?
3. Press K. Do you get 4 squads back where they stood?
4. Try to join an Engineer squad to rifles: it should refuse. Two Engineer squads should join and build together.

## Questions for the owner
- When a band splits mid-move, each squad carries on to its place. I took "split back" to mean no halt. Should they stop instead?
- Joining doesn't gather the squads together; they only form up on the next order. Is that fine?
