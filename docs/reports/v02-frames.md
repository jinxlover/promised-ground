# v02-frames (v0.2, Step 1 of PERFORMANCE_FIXES.md)

Status: done, builds (0 errors). No tests written or run; the game was not run. No shader changed. View.cs not touched.

## What changed
- **Two frames in flight.** `Gfx/GpuContext.cs`: two frame slots (command buffer, upload command buffer, fence each). `SubmitFrame` hands a
  frame to the card and returns; `BeginFrame` waits for the slot's last frame (N-2). The swapchain has one acquire semaphore per slot.
  The rules tick that ran "while waiting" now starts right after the submit (same `WhileWaiting` hook). PlayApp frees the slot at the
  start of each frame, so the rules tick runs beside that wait.
- **Every buffer the processor writes** goes through the new `Gfx/UploadBuffer.cs`: the processor writes its own copy in the PC's memory
  and marks what changed (`Flush`); at the submit the changed ranges are copied into the slot's upload space and from there into the
  card's buffer, ahead of the frame's work, behind a full barrier. Bytes not written keep what they held, as a mapped buffer did.
  Moved to it: frame constants, crowd bodies/visible/uniform, ray instances, posed and refitted ray meshes, ray colours and numbers,
  bolt lights and grid, bolts' screen lists, volume table and tiles, fog puffs, debris and fx particle lists, ground patches, ground tile
  staging, trench meshes, old ground marks staging, mesh and skinned instances and palettes, place/box/ghost instances, gore (all
  `LiveBuffer`s), liquid (all), interface pieces and letter sheet staging, land map staging, rounds and trails.
  Gore and liquid wrote their buffers without flushing (they relied on coherent memory); they now mark each write.
- **Timer queries**: one pool per slot, read when the slot comes round (times shown are two frames old).
- **Safety nets**: one-off `SubmitAndWait` finishes every frame first; descriptor writes, image/volume/texture/descriptor disposal and
  teardown wait for the card (`Settle`); buffers that grow are freed later (`GpuContext.Later`), after the frames that may use them.
- **With rays**: the cascades are fitted once and that one set is kept for the shaders that still read the empty map (same answer:
  lit); the crowd lists only the camera's view; the ground keeps no square for the cascades alone.
- **Battle hash every 100 ticks removed** (`BattleTape.Stepped`); `Check()` still runs when a problem report is saved.

## Review fixes
- **Card memory between battles.** Freeing "later" now waits only for commands actually being written, not for a frame merely begun.
  A battle torn down (or a save error back to the menu) frees its card memory at once, so loading the next battle no longer holds two
  battles' worth. Waiting for the card (`Settle`) and one-off work also free anything left queued once nothing is on the card.
- **Rays: props off screen.** A man in the ray scene but off screen counts as shown again, so his rifle and props cast their shadow with him
  (as before v0.2).
- **Uploads no longer wait for a swapchain image.** The frame's copies go in a batch of their own ahead of the frame's commands (same
  submit); only the commands wait for the image.

## Look
Should be the same picture. Possible small differences: with rays, on a very fast pan a ground square at the screen edge may show as
its coarser parent for a frame (the cascades used to load those squares early). One more frame (about 17 ms) between a click and the picture.

## For the measuring run
- Validation: `DIRTSIDE_VALIDATE=1` (or `--validate`) works as before.
- The log prints, when a battle ends: "the processor waited for the card outside a frame's turn N times; X MB a frame sent to the card".
  N should stay small (loading, buffers growing). Hundreds means something re-points descriptors every frame.
