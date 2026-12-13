# v0.3.11, lane liquid: the stutter of blood and bug juice (issue 142)

Branch `upstairs/v0311-liquid`. No game was run. Times come from throwaway programs that ran the real rules (`Dirtside.Sim.dll`) and the real `LiquidSeen.cs` with a stand-in for the card's
buffers, on the owner's PC while other work ran beside it, so single longest times are partly Windows taking the thread away.

## What was wrong
- **The rules' liquid steps five times a second, not once in two seconds** (`war.json` `stepEvery` 4; the log writes a slow frame only every 2 s). So the owner had five frames of 55 to 68 ms every second.
- **The writing itself was not the cost. Keeping the list of changed pieces was.** Each tile went to the card as 32 separate rows. `UploadBuffer` keeps 4,096 changed pieces apart, which is 128
  tiles; past that every further row looked through all 4,096. That is why it grew so steeply after the first minutes.
- A new wet tile took the ground of its 1,024 cells on one thread: 1.5 to 2.5 ms each, and wet ground at a tile's edge made up to four at once.
- A block of ground for the picture's flow cost 0.7 to 0.9 ms, up to eight a frame while the camera moves.

## What changed
- `Liquid/LiquidSeen.cs` (written anew inside, same job): the copy is kept as the card reads it. A frame goes on through the tiles for about 0.5 ms, those round the camera first, then all others.
  Only what differs is kept and sent, and it goes to the card in the same moment, so copy and card are never apart.
- The card's window (1,024 m) follows the camera by 64 m at a time; tiles that stay inside stay on the card. After a jump the whole window is there in one frame.
- Cells lie tile after tile on the card (`coarseIndex` in `liquid_common.glsl`), so a changed tile is one piece, not 32.
- `Earth/Liquid.cs`: the step goes over wet cells and those beside them only. Ground is taken in squares of 8 x 8 cells when liquid comes near, on the battle's threads. A neighbour tile is made only
  over the edge where something can run.
- `Earth/Earth.Heights.cs` (new): a page's heights at once, the same numbers.
- The log's "liquid" line now says ms a frame and the longest taking.

## Measured, before and after
| | Before | After |
|---|---|---|
| Picture, one step of the rules, 355 tiles | 86 to 99 ms in one frame | 1.1 to 1.6 ms over 3 frames |
| the same, 1,191 tiles | 431 to 475 ms in one frame | 3.8 to 5.3 ms over 8 to 9 frames |
| A frame while taking, middle | all at once | 0.5 ms |
| Window follows 64 m | 5 to 13 ms for 224 m (355 tiles) | 0.02 ms (0.15 ms with 1,191) |
| Jump of the camera | the same | 0.3 to 0.9 ms (1.2 to 1.8 ms with 1,191) |
| Bytes a step | 4.3 MB | 1.4 MB |
| Rules' step, one thread, about 340 tiles | 12 to 13 ms | 4 ms |
| Ground for a block of the picture | 0.7 to 0.9 ms | 0.03 ms |

- **Same outcome:** poured, soaked, dried and lying sums equal to the last printed digit (three battles of 300 s). The card's cells equal bit for bit wherever anything lies, also with squares that
  nobody watches; only dry cells may hold another leftover share, which nothing shows. Halves: every number from 0 to 60,100 tried. Heights: 6.5 million, none differ. No garbage in step or frame.
- The program's battle is far denser than the owner's (50 dead a second). His 414 tiles cost about 36 ms a step by his log; the program's 355 cost more.
- All 243 shaders compile. The new order of cells on the card was **not seen in a picture**.

## Open
- Look once at pools, stains and far blood after a camera jump: a fault in the order of cells would show at once as squares of 32 m in the wrong place.
- After a save is loaded the first step takes the ground under all wet places again, on the battle's threads: some 10 to 20 ms once (reckoned, not measured).
- `UploadBuffer.Add` still looks through all pieces when its list is full. No other buffer was checked for that.
- The ground shader does its blood work on every cell of a known tile, also clean ones (`soilNow.w`): marking clean cells unseen might save card time far out. Not tried: it needs a look.

## For DEV_NOTES
- **A buffer's changed pieces are cheap up to `mostRanges`; past it each `Flush` looks through all of them.** Send few, large pieces: lay data out so that what changes together lies together.
- "A slow frame" is logged once in 2 s at most: count frames from the minute's lines, not from those.
- The card's liquid cells are `LiquidSeen`'s alone to write; their order stands twice: `coarseIndex` in the shader and `PlaceOf` times 1,024 in `LiquidSeen`.
- A wet tile's `Ground`, `Soak` and `Water` are only true in squares marked in `Ready`. Pour outside a step through `Add`, change the ground through `Reground`, and they are there for whoever asks.
- `Earth.Height` costs 0.2 µs and more on shelled ground, `Land.Sample` over 1 µs: for a whole page use `PageHeights`.
