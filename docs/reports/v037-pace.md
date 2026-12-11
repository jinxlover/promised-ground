# v0.3.7 track: pace

Fast time and the measuring line. Plan: `E:/Dirtside-data/v037-prep/plan-v037-pace.md` (its "(syx)" form; study `30-syx-speed.md`, ideas only).

## Done (each item its own commit, so any one can be taken back)
- **F19 measuring line.** The smoke `state` line now prints: the card's passes, the processor's parts, the last frames' average and worst; the rules' ms a tick since the start and over the last whole minute; inside "table" (snapshot, preparing, table, way-map slice, each eye and ground piece, way pieces); every part of the war step (27 clocks); Show (count, ms); the crew (runs, wakes, join wait); fast time (ticks asked and done in the last batch, batches, ticks a batch, batches ended by the clock, main thread ms); uploads by buffer (top five, MB a frame); the card waits outside a frame's turn (count, last tick and caller; the first 200 also go to the log); each part's own line (the crowd's includes the ragdolls' step and wait). Measuring only, nothing allocated a tick, not saved.
- **F03 fast time steered by the clock.** A batch steps until its time is up *and* the picture waits (or a fight, or the count). A short batch no longer stops fast time; only a reason does. `FastPiece` and `TicksInBudget` are gone. 2x and 4x use the same clock. **`fastFps` 60 -> 40** (`data/interface.json`, note updated; the default in `AppLook.cs` too). Patch notes should say: "16x and 64x run faster; the top bar shows the real speed; the frame rate may drop to about 40 in fast time, and at 2x and 4x when the game is catching up." (The 40 floor covers every paced speed, 2x and 4x included, as the owner's "during fast time" may or may not mean; the lead confirms.)
- **S2** the rules' threads spin up to 1.5 ms more before sleeping while a batch runs (1x unchanged).
- **S3** Show counts the living and leaves out the hidden before filling them (same tests, both sides).
- **S1** a nest asleep as a whole is skipped as one block in the snapshot, the table and the bodies' step. Worked out once a second with Deep and read only with Deep, so every wake ends it; the Hive's hand-outs of work clear it at once (one-line `Stir` at each: HiveGrow, HiveOpen, Heal, MournerHive, Raid, HiveDig, Chrism, Regroup, BugHand; after review also Strip, Mines (salvage), Raid's Basket bug (cradle fetch) and Lych). Houses.cs needs none: only Leave-plan nests, never deep. A missed hand-out waits at most one second. Not saved (old saves work it out).
- **F47** LOOP.md's four lines corrected (watchers, fast time, `hive.grace`, bugs at landing).
- F17 bug radii: OUT (owner: "Leave as is").

## Files outside the contract list (minimal hunks)
- `War/BattleSim.War.cs`: StepWar split over lines with a clock after each part; order unchanged.
- One `Stir(...)` line each in `BattleSim.War.{BugHand,Chrism,Heal,HiveDig,HiveOpen,Lych,Mines,MournerHive,Raid,Regroup,Strip}.cs` (the plan's S1 hand-out sites).
- `Play/AppLook.cs`: the `FastFps` default 60 -> 40.
- `View.cs`, `WarView.cs`, `SideView.cs`, `IWar`: not touched.

## Not done, and why
- S1 does not skip the twice-a-second survey: dropping sleeping bugs from the 256 m squares would change who counts as calm; it costs little (every 10th tick).
- The draw track's own numbers: none exposed when this was written; the lead prints any left over.

## Expectation (honest)
About 8x from F03 at 16x and 64x (from 3x), more if S1-S3 cut the tick. 64x will read about the same as 16x. Real 16x needs a tick near 2 ms (now about 3.8).

## For the lead
- Capture at 16x and 64x: frame rate near 40, "Real speed" well above 3x, no stutter when fast time starts or stops at a bug. Read the state lines: clock stops, ticks a batch, the slice's and the war step parts' ms, crew wakes, skipped slots.
- Crash check: a few seconds at 2x, 4x, 16x, 64x; save in fast time, load, go on at 16x; leave the war and quit during a fast batch (no hang); Spectate and the bug player at 16x; an old v0.3.6 save loads; `state` prints every line.

## Review fixes
- "Preparing" now has its own start time, so it no longer includes the snapshot.
- Four missed bug hand-outs now wake their nest (above).
- Join item for the lead: the ragdolls track's `CrowdPart.RagdollTimes` still needs printing in `PlaySmoke.Measured` after the join, plus anything the draw track exposes.

## Notes
- No tests written or run; the game was not run (testing rule). Build: `dotnet build Dirtside.sln -c Release` succeeded, no new warnings.
