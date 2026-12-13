# v0.3.11, lane gore: the hitches and the growing cost of blood and broken bodies

Branch of worktree `E:/Dirtside-data/wt/v0311-gore`. Release build: 0 errors, the 18 old warnings. The game was not run. No look, count or rule changed; every piece and stain is kept.
**Measured** = a throwaway console program (`E:/Dirtside-data/v0311-prep/gore/bench`) that drives the real `GorePart` tick, without a card, with `StandIn`'s assault on shelled ground,
the old DLL against the new. Times are the thread's own processor time, as the PC was busy. Its blasts are far heavier than a real fight's.

| What was wrong | Change | Before, after |
|---|---|---|
| **The 35 to 424 ms frames.** The first limb torn off a man in each body (rifleman, officer, sergeant, gunner, flamer, labourer, hangar labourer) read that body's `.gore.glb`, rebuilt every piece's buffers and waited for the card. The log's "Waited for the card ... SubmitAndWait" lines stand at the same ticks (161, 231, 382, 392) | `GorePieces.LoadAll`: all files of bugs and men are read side by side while the picture is made and sent once (bugs' were sent 14 times). `CrowdPart.GoreFiles` says which bodies there are. A file still read in play says so in the log | 18 to 30 ms a file, warm, and 1.36 s for the first one cold (with compiling), plus the card: now 0 in play (read) |
| **Pieces out of sight cost ten times one in sight.** Outside the 256 m height window every foot of every piece asked the rules for the ground four times, three steps a tick. Most likely the tick that grows in the log (blasts stir what lies, and the fight spreads); the log does not say how many flew out of sight | `GoreHeights`: the same points kept in 8 m squares, each asked again after 10 s or when told of a change | 1,100 aloft out of sight: 15.8 ms a tick, worst 39; now 2.0, worst 5.6 |
| **Uploads grew with every piece lying:** the changed records were kept as 32 ranges, so the gaps went too | The changed ones are marked and sent in order, up to 4,096 ranges. The height grid sends its changed rows, not all of it | 64,000 lying: 3,900 to 4,450 KB a frame; now 160 to 200 (only what flies) |
| A blast, a dug hole and a lifted corpse walked the whole ring | Eight at a time (`Near`) | in the next line |
| Pieces in sight | The piece's axes worked out once a step | tick in sight 2.7 to 3.5 ms; now 2.5 to 2.9 |
| First calls compiled in the fight (.NET compiles a method at its first call, slowly run at first) | `MakeReady` at load; the busiest methods made in their fast form at once | first event ticks 27 and 11 ms; now 13 and under 9 |
| Many bugs torn in one tick | Their blood is thrown 2.5 ms at a time: once in the tick, once in each frame after it (so up to 5 ms in the frame that also has the tick); the next tick does the rest first. Each drop has its own birth, so it is where it would have been | worst steady tick 9.8 ms; now 8.0 (the rest is hits and limbs) |
| Ground newly in view: its stains were sorted by comparing | Sorted by digits, same order | strips 0.56, 3.0, 5.6 ms; now 0.19, 0.64, 1.3. A whole layer 11.8; now 3.8 |
| More than 32 holes in a frame drew the whole stain layer again and lost the smallest drops in it | The hole joins the nearest waiting rectangle. Waiting rectangles are cut to the ground the layer now holds | read only |
| Garbage: a lambda's room for every piece asked for | The loading is apart from the asking | 440 bytes a tick; now 4 |

## Choices
- Ground out of sight may be up to 10 s old if it changed where nobody of ours watched. In the window it could be older already.
- Loading is a little longer by seven files and 0.1 to 0.2 s of compiling, and shorter by 13 uploads.

- When more than about 25 bugs are torn open in one tick, the last of them lose their bodies a frame or more before their pieces and blood are drawn (at most until the next tick, 1/20 s). Two bursts in one tick: the second no longer pushes what the first tore off.

## Checked by a second agent
- **Mended:** bugs left over from the last tick were torn after the bodies' moves to new places were taken in, so a carcass was kept under an old number and stayed lying when a carrier lifted the body. They are torn first now.
- Measured (`E:/Dirtside-data/v0311-prep/gore-check`): over 4,000 ticks with the camera moving and jumping, what was sent made the card's copy of pieces and heights equal to ours in all 1,200 frames looked at; the ground asked of `GoreHeights`, in and out of the window, was within 1 cm of the rules' own in 60,000 places; the new search of the ring found the same pieces as a plain walk.
- Measured again, before and after: out of sight 13.9 to 1.4 ms a tick; in sight 2.6 to 2.2; 2,390 to 153 KB a frame.
- Read only: that nothing is loaded in the fight, the card's own part, `MakeReady` in the published single file, save, Restart, online.

## Open
- What flies still costs: about 1 microsecond a piece a tick, and blasts stir more where more lies. 2,000 in the air: 2 to 3 ms. Doing it on several threads needs `GoreHeights` made safe for them first.
- Pieces in view are still chosen each frame and drawn by the card (700,000 triangles after ten minutes at normal quality). That part grows with what lies in view.
- Not this lane: owner's log, tick 6812: "round_dart_spent body" textures loaded on first sight, **693 ms**.
- The first event's tick still has some compiling of code outside `Gore/`.
- For the owner's next run: in the log, no "A slow frame: ... gore, tick" and no "The pieces of ... were read mid-play".

## For DEV_NOTES (Picture)
- **`Sim.Ground` is dear (about 0.3 microseconds or more).** Ask `GoreHeights.At` for anything asked often; it keeps points in and out of the window. Never call it from several threads.
- **`LiveBuffer` keeps 32 changed ranges and fills the gaps.** Scattered small writes need `mostRanges` and must be flushed in rising order (`GorePieces.Send`); above 64 only the last range is looked at for joining.
- A body a man is newly drawn in needs its gore file loaded: `CrowdPart.GoreFiles` finds it by itself if the kind is in `_kinds` when the crowd is made. Parts are made in the order of their full names, crowd before gore.
- "Waited for the card outside a frame's turn: SubmitAndWait" in play means something was loaded or rebuilt in the fight. Match its tick with the next "slow frame" line.
- A lambda that captures a local makes garbage at the method's start, also when the method returns early.
- To time picture code without a card: `RuntimeHelpers.GetUninitializedObject`, fill the fields, drive it with `StandIn`; count with `QueryThreadCycleTime`, since other builds on the PC spoil a stopwatch.
