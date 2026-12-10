# v0.3.3 track v033-perf (H04: frame rate for big swarms)

Worktree `E:/Dirtside-data/wt/v033-perf`, branch `track/v033-perf`, from `2afece53`. Plan: `E:/Dirtside-data/v033-prep/plan-v033-perf.md`.
Built in Release: 0 errors, the same 3 warnings as before. No tests written or run, the game never run. All shaders were compiled once offline (shaderc, no card): 221 variants, no errors.

## Done (plan order)
| Item | What | Commit |
|---|---|---|
| 4c + C6 | Ray meshes for every kind a body is drawn as, made at load (`RtCrowd.BuildAll(kinds)`, `CrowdPart.RaysAtLoad`); one default ragdoll record | 4956be8b |
| 3a | Smoke light grids a frame from `look.frames` (relight 4, 2 new on top, biggest first); an unlit new cloud waits a frame unseen | 0e0679f9 |
| 3b | Depth blur gathered at half size (depth: farthest of 2x2); new `dof_merge.comp` writes the full-size `_dof`; in-focus pixels unchanged | ff1ed7f6 |
| C2 | Biters for found mines: one short list of free Biters in reach; same Biter wins | 10632c2e |
| C3 | Labourers sent to carry: short source lists made once a pass; same choices | ea8f0bbd |
| C4 | No close-sight stamp for a man whose circle lies inside his squad's eye (exact) | a0be542b |
| 4b | Gore body table kept between ticks; stains of skipped ticks laid; gore tick split on its line | f3e35ed1 |
| 4a | 2x/4x: the frame's ticks stepped beside the card (`BattleSim.Batch`), shown once; `LiveContext.Span/Between/Times/Due`; per-tick rates kept (crowd clocks, gore pieces and bleeding, dust, kicks, smoke, feet, yards, eases) | 5ec66f39, fc32d2fa, 07658cef |
| C1 | Ragdoll physics on its own thread beside the card (`StepPrepare` on the picture's thread, `StepRun` on "ragdolls"; `LiveJoin` first in OnTick, LiveFrame, TornLive, Dispose) | 0a3f4e81 |
| 2d | Far ground 2x2 shading by a rate image (`Render/GroundRate.cs`, `ground_rate.comp`) on a card with `VK_KHR_fragment_shading_rate`; land only, own scope; `--pretend norate` | 986d6e4b |

| Review | Stepping down from 16x/64x to 2x/4x: the clock comes up to the fast batch shown (no half-second freeze). Small map's fight marks fade by every tick of a 2x/4x batch; a grown work's growth and a wounded body's sag likewise | see git log |

Skipped as planned: 3c. 2e waits for the measuring run. Docs: `docs/PERFORMANCE_FIXES.md` section 5. `tools/release_needs.d/v033-perf.txt`: no new file by name (shaders compile with the rest).

## View-border lines
- `Live/LivePart.cs`: `LiveContext.Span`, `Between`, `Times(tick, every)`, `Due(tick, every)` added (4a). Picture side only.
- `Sim/WarView.cs`: not touched (the contract put `IWar.Batch` in; this track implements it in `War/BattleSim.War.Quiet.cs`).

## Choices made (no owner questions)
- A new smoke cloud with no light this frame is not drawn until lit (a wrong picture is worse than 17 ms late).
- Ground rate: shaded coarser only where both the next pixel's depth and a level plane say a pixel spans at least 0.2 m (edges and hillsides stay fine).
- 2x/4x: the batch's happenings keep the last tick's moment, as fast time already does. Fast time (16x, 64x) is unchanged.
- Small eases (a walker's pace, a vehicle's pull, a building's work) are eased per tick over the batch.

## For the joiner and lead
- Join last. Rebase notes: bug tracks' `CrowdPart.cs`, `CrowdLive.cs`, `RagdollLive.cs` (bomber's pool size), `Mines.cs` (hill), `Sight.cs` (pit), `PlacesPart.cs` (ages).
- **Any new call into the crowd's `_live` outside LiveFrame and Fill must call `LiveJoin()` first** (check the bug tracks' new ragdoll code).
- A bug track that adds a picture OnTick doing a fixed amount per call (a chance, a count, "every n ticks") should scale it by `c.Span` or use `c.Times/c.Due`.
- In `CrowdPart`, `Dt` is now the time the last picture tick covered; one sim tick is `OneTick`.
- Crash check: run with validation on (`DIRTSIDE_VALIDATE=1`): the rate image, the split scene scope and the new blur images are where a Vulkan mistake would show. Include some 2x and 4x time (the batch and the ragdoll thread).

## The owner's measuring run (later, one run, nothing else on the PC, cut at 20 minutes)
```
cd "C:/Users/Comrade Worldpeace/Desktop/AI STUFF/Games/Dirtside"
python tools/run.py --gpu --max 20 -- src/Dirtside/bin/Release/net10.0/Dirtside.exe --play-smoke E:/Dirtside-data/perf/v033 --script E:/Dirtside-data/perf/spectate_owner.txt --quality high --scale 0.76 > E:/Dirtside-data/perf/v033.log 2>&1
```
It answers: are fights under 16.7 ms on the card (volume light, terrain, post lines); what 4x costs now (170-335 s); the ragdoll step and wait (crowd line); where the gore tick goes (gore line). Compare with `E:/Dirtside-data/perf/probeA.log`.
