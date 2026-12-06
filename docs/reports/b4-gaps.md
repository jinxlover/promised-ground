# b4-gaps: four Build 3 gaps (Build 4, item 13)

Branch `track/b4-gaps`, worktree `E:/Dirtside-data/wt/b4-gaps`, cut from build4 after the wave 3 join (66ae099). All four done; the solution builds with no new warnings.

## Done
1. **Men in a bunker fetch ammunition.** When a squad inside runs low and a depot with rounds is within `supply.fetch`, one runner is picked (a man outside without a place first,
   then a waiting place, then a rifle slit; never the gunner or sergeant). He goes out by the steel door **keeping his place**, so his port stands empty while he is gone, fetches a crate,
   carries it back, goes in and it goes round inside (`DealOut`). **The owner's rule:** bugs near the walls don't stop him; he waits only while the bunker itself is attacked:
   struck within `bunker.runnerWait` (5 s, data and settings by C0), a bug whose attack point is the bunker or its door, or a bug standing at the door. No switch.
2. **Bands look for cover when idle.** Only the head looks, and only when every member is idle (one under fire or told Hold keeps it all still). It weighs the same trenches, banks and
   buildings a lone squad does, from the band's middle; never a bunker. The whole shape is shifted, each man to the best cover near his new spot, facing the bugs; members keep
   their places in it and the band stays one card. Same numbers as squads (`idleWait`, `idleCoverReach`, `idleLook`, `idleGain`). No switch.
3. **The AI commander fills bunkers.** For each finished bunker of ours within `commander.bunkerReach` (40 m) of a line it holds (the front; in Advance its kept rear lines; while fallen
   back, the line that broke too), it sends one lone squad in (never a band or vehicle): the one it sent before, else one already inside, else the nearest. At least one squad always
   stays on the lines. Its gate now lets a lone squad Move into our finished bunker with room; never a truck, a band, or the squad driven by hand. It still builds nothing that costs.
   When the front moves on, the bunker is no longer near a held line and the squad is told onto a line (it leaves by the door). No switch.
4. **The hide key can be rebound.** The keys page now catches function keys (`Ui.KeysPressed`), refuses the game's own keys with a reason (Esc, Space, F1, F2, F9, F11, F12, - and +,
   the camera's), and hiding takes only a function key (F3-F8, F10). The help line and the "interface back" note name the key (the note is made once per key change).
   GAME_BIBLE bunker row: its price now says a runner must leave by the door.

## Files outside my list (one line each)
- `src/Dirtside/Play/DirectPart.cs:110`: direct control lets the hide key through as set (it let only a literal F10 through).
- `docs/design/GAME_BIBLE.md:521`: the bunker's price (my own row to correct).
- No change to View.cs, Orders.cs, WarView.cs, PlayPart.cs. No new saved state (commander's new arrays live in the brain, made again; `AideRole.Bunker` came from C0).

## Checks (each seen failing once, then passing)
`tests/Dirtside.Sim.Tests/B4GapsTests.cs`: ARunnerLeavesTheBunkerAndComesBackWithACrate (broken: runner never fetches), NoRunnerWhileTheBunkerIsStruck (broken: struck time ignored),
AnIdleBandShiftsIntoATrenchAsOne (broken: head's look left out), DefendFillsABunkerOnItsLine incl. the gate (broken: gate refuses What 2). `tests/Dirtside.Tests/B4GapsUiTests.cs`:
HideFollowsItsKey (broken: Bare ignores its key), TheGamesOwnKeysAreRefused (broken: Refused says yes to all). Also passed once: SaveTests.EverythingIsSavedOrMarked,
KeyMapTests, F10HidesAndItsHandPressesNothing, ThinkingAllocatesNothing.

## Lines for b4-docs (CONTROLS, HOW TO PLAY, BUILD4_TRY)
- CONTROLS precedence: "Hide-interface mode (F10 unless changed in Menu > Keys; function keys only)". Keys list: the "Hide the interface" row.
- HOW TO PLAY: a squad in a bunker sends one man out by the back door for ammunition; he waits only while the bunker itself is being hit. Joined squads find cover together when idle.
  The commander puts single squads into bunkers you built near its lines.

## Please try this in the game
1. Put a squad in a bunker within 250 m of a depot with rounds; let them shoot until low. One man (not the machine gunner) runs out the back door, comes back with a crate, the slits keep firing.
   With bugs hitting the bunker he should wait inside; with bugs only nearby he should still go.
2. Join two squads (J), leave them near a dug trench without H for 10 s: the whole band moves into it together, same shape, still one card.
3. Build a bunker just behind where your squads stand, hand three squads to the commander (Ctrl+U, Defend): one walks round to the back door and goes in; the others man the line. Advance: when the front moves on, they come out and follow.
4. Menu > Keys: click the key beside "Hide the interface", press F8. In the war F8 hides and brings back; F10 does nothing; the note says "F8: interface back". Try F11 or Esc: it says why not.

## Questions for the owner
- "Bugs attacking the bunker" read as: struck in the last 5 s, a bug whose attack point is the bunker or its door, or a bug at the door. Say if bugs merely close should count.
- The commander never puts a band into a bunker (it would split it), and fills only bunkers within 40 m of a line it holds. An idle band never goes into a bunker by itself.
- Hiding takes only function keys (F3-F8, F10); Esc always brings the interface back.

## Review (wave 4, read-through)
Read the whole diff against the owner's words (runner waits only while the bunker itself is attacked; bands find cover when idle; commander fills bunkers with lone squads within 40 m; hide key rebindable, function keys only). No switches, numbers in data, nothing new saved, no per-tick allocation found. Three defects fixed:
1. **Runner in and out for ever.** If the store ran dry while the runner was out, he came back empty, stayed the runner, and the door let him out again every few ticks (nobody else could be picked either). Now: back empty-handed, or no store in reach while inside, he stops being the runner. Check `ARunnerBackEmptyStaysIn` (seen failing with the fix taken out: "went out again after 5 ticks").
2. **A swap could give hiding a letter.** Binding another deed to F10 offered "Swap them", which handed hiding that deed's letter (e.g. A), against the function-keys-only rule. The swap is now refused with a reason (`KeysPage.SwapRefused`); added to `TheGamesOwnKeysAreRefused` (seen failing once).
3. **F10 still let through in direct control after hiding moved.** Direct control passed F10 to the game whatever the hide key was, so a deed rebound to F10 would fire while driving. F10 removed from `DirectPart.Through`; the hide key passes as set.
Checks run once at the end: B4GapsTests (5) and B4GapsUiTests (2) pass, F10HidesAndItsHandPressesNothing passes.
