# v0.1.3 perf track (playtest items 10, 11, 12, 13, 36, 46)

Branch `track/v013-perf`, worktree `E:/Dirtside-data/wt/v013-perf`. Started 8 Dec 2026. In progress.

## What the playtest numbers really say
Most of the low frame rates in the report were taken right after the test script saved a picture. Saving a picture took
about 300 ms on the game's own thread, inside the half second the frame rate is averaged over. That is where the 300 ms
"slowest 1%" frames (#11), 38 fps "at 4x" (#10), 23-26 fps at night (#13) and 31-36 fps in big fights (#12) mostly come from.
64x at 18-20 fps (#10) is real. Each item was still worked on for real costs found in the code (below).

## Plan
1. #10 fast time: rules run on a worker thread while the card draws; one picture/sound update per frame.
2. #11 hitches: test pictures saved off the game's thread; per-frame garbage removed (shadows, particles, meshes); low-latency GC in play.
3. #12 big fights: particle sort without LINQ; spent cartridges no longer redraw all kept shadows.
4. #13 night: spotlight heads and carried crates no longer redraw all kept shadows every frame; point lights binned by ground tile.
5. #36/#46 sound: mixer merges repeats of one sound in one spot, rarer/nearer/louder sounds win.

## Status
(updated as work lands)

## Questions for the owner
(none yet)
