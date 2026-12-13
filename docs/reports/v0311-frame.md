# v0.3.11, lane frame: the processor's side of a frame, the rules' tick, what the log says

Worktree `E:/Dirtside-data/wt/v0311-frame`, branch `upstairs/v0311-frame`. The game was never run and no battle was stepped. "Measured": single functions timed, old against new, in throwaway
programs (`E:/Dirtside-data/v0311-prep/frame`), on a PC busy with other builds. "Read": from the code and the two logs. Whole frames are for the lead's run.

## What was wrong, what changed
| What | Cost before | Now | Proof |
|---|---|---|---|
| **The next tick was asked for by the length of the frame before** (`PlayApp.StepAhead`). With uneven frames the guess missed: the next frame stepped the rules itself, or a tick lay ready too soon and signs, marks and labels stood a tick ahead of the crowd for a frame | "rules (the picture waits)" 0.5 to 0.85 ms a frame: 5 to 6 ms in about 3 ticks of 10 | Asked for by how long this very frame took (known by then). One ready too soon is shown at once, the clock gives the few ms back | measured on a copy of the clock, a 62 ms frame now and then: ticks stepped by the frame itself 2024 to 31, drawn with the wrong tick 2074 to 0. That copy knows the frame's length to 0.3 ms; with 3 ms of doubt it is 296, and at a steady 60 a second then 345 against 87 before: the gain is for uneven frames |
| **A frame over 50 ms made the next one long:** two ticks, and every part of the picture did its tick twice | one picture tick more (crowd, gore, liquid, ground) | They go as one batch, shown once, as at 2x since v0.3.3; never more rules than `app.frameBudgetMs` | the same copy: 617 frames with two to 4 |
| **What our eyes see** (`Sight.See`), twice a second in one tick: each eye worked out every square round it, seen long ago or not | 1.3 to 3.2 ms in one tick of ten | Wholly seen squares are passed over a row at a time | measured: 130 eyes 6.3 to 0.36 ms, map the same to the byte |
| **Two squads' looks** were the longest pieces of the tick's beginning; all threads waited | 1.0 to 1.1 ms | Four pieces each | measured: longest piece 1.02 to 0.29 ms; 24 rounds of 60 looks the same to the bit, also in mixed order on many threads |
| **"Finding"**: the land's map asked `IWar.War` each frame, which goes through every body's place there is | most of 0.3 to 0.5 ms a frame | Asked only when our influence changed; the count is made once a tick (the maps and the Make bar ask each frame too) | measured: the count 54 to 280 us a question |
| **"Calls from orbit"** in Spectate is the script's: every call, circle, trip and line is marked on the ground. Each point of a line was put on the window up to four times | 0.3 to 0.7 ms a frame | Once | measured: about half the time, the same pieces (hash of all of them), no garbage in `Ring` |
| **Sound:** each bolt that struck a bug went through all bodies to ask whether it wears iron | grows with bodies and hits ("sound" 0.13 to 0.32 ms) | Places noted once a tick, by the Id's low half | read |
| A name put together for every part of the picture every tick | garbage | Made once | read |

**The collector** is set right (workstation, beside the game, `SustainedLowLatency`). "Tidying memory 2.2" at the start was the wanted clean-up after loading, smeared over the first frames by the
average; from minute 1 on it is under 0.05 ms a frame. A search through the compiled code (allocations reachable from `BattleSim.Step`) found nothing in the rules that makes garbage each tick.

## The check (a second agent)
Mended: (1) the table of places for the struck bug's sound was as long as the biggest Id. In a war an Id holds its place and, from bit 16 up, how often that place was used: the table grew by megabytes in battle, and from the 64th body
in one place the iron ping would have been lost. It is 65,536 long now and never grows. (2) What follows a frame's work is measured up to the very moment the next frame's clock is read (the window's messages were left out), and in runs by a
script too (there it was never measured, so the lead's run would have guessed short). (3) The people counted by a commander in the middle of a tick are no longer shown for that tick. (4) At 1x a picture tick can now cover several ticks:
the ore fields' labels, the building kinds, the ghost's "can it stand here" and the log's "People" line asked `Tick % n` and would have skipped turns; they ask `Live.Due` now.
Run again against the built game: 24 rounds of 60 looks, the same as v0.3.10's.

## The log
- `A slow frame: 62 ms: liquid 40.0 ms (usually 2.0); the card 6.5 ms (usually 6.5); ...; the rules beside it 2.0 ms; no tidying of memory` (or `memory tidied for 3.1 ms`).
- `The last minute: 59.5 frames a second, the worst 62 ms, 8 over 25 ms, 8 over 50 ms; the card 14.0 ms a frame, the main thread 9.0 ms; the rules 6.0 ms a tick, the worst 19 ms; memory tidied in 0 frames, 0 ms in all; picture 1944 x 820 (0.76 of 2560 x 1080, high), 300 m wide, 1x; 4300 living, 1500 lying, 28060 pieces`.
- Only battle time counts (not a pause, not the menu). Measured: no garbage but the lines themselves.

## Files outside this lane (one line each)
`Gore/GorePart.cs` (`Lying`, beside `Summary`), `Ground/LandMap.cs` (the early way out in `Keep`).

## Open
- Online (`AdvanceOnline`) uses the better guess, but a tick ready too soon still waits a frame there.
- When the frame is bound by the processor the rules still stand in it: they can start only once the card has its work, as choosing what to draw reads the Earth. A second copy of what the picture reads would free 5 ms every third frame: a job of its own.
- Not touched, as they are spread over threads already or belong to others: crowd placing (0.35 of its 0.9 ms is the bodies), ground choosing, writing for the card, `Show` (0.36 to 0.6 ms a tick on one thread, grows with the dead).
- 45,000 wakings in ten minutes: left. Keeping the threads awake at 1x (`Crew.Warm`) would save some 0.2 ms a tick beside the picture and burn nine threads for it.
- A program file compiled ahead (ReadyToRun) would take the first-use stutters out of the first minutes; it needs a compiler package that isn't on this PC, so the owner's yes.

## For DEV_NOTES
- **A body's Id is its place | uses << 16** in a war (`BattleSim.NewId`). Never size or index an array by it: `Id & 0xFFFF`, and check the Id found there.
- In the window ask `c.Live.Due(tick, n)`, never `Tick % n == 0`: a picture tick may cover several, at 1x too.
- **`IWar.War` counts every body.** Once a tick now, but a question each frame is still dear next to `Building` or `Tally`.
- **Nothing that runs for each happening may go through `Bodies`.** Note the places once a tick (`PlaySound.PlaceOf`, `EffectsPart`'s table).
- What only ever rises to a top (`Sight.Seen`) skips what has reached it: `IndexOfAnyExcept` over the row.
- A step ahead must be asked by `ThisFrame()`, never by the last frame's length, and what lies ready must be shown in that frame (`Ahead`), or frame-read and tick-read things part by a tick.
- At 1x a picture tick can now span two or three ticks after a long frame: whatever does a fixed amount per call must scale by `c.Span` (as for 2x and 4x).
- In `MinuteWords`: bodies may only be read while nothing steps; after `_picture.Draw` the rules are already running.
- Lines on the ground: `Ui.Line`, `Ring`, `DashedRing`, `Fan` keep their points in `_run`; a new shape should too.
- A state line's averages hide one tick in ten: look at what runs every 10 or 20 ticks (`_tick % n`) by itself.
