# Showcase film, plain copy (no ray tracing)

Copy: `E:\Dirtside-data\wt\raster-v014`, branch `showcase/raster-v014`. Task S of `rt-v014\docs\rt\PLAN.md` (T6 minus ray tracing).
This copy keeps cascaded shadows and SSAO exactly as they are. The RT copy merges this branch later.

## State
- [ ] Code: `Live\ShowcaseRun.cs`, `ShowcaseShots.cs`, `FpsStamp.cs`, `ShowcaseGovernor.cs`, `OffscreenTarget.ReadRgba8(Span)`, Program.cs dispatch
- [ ] `tests\Dirtside.Tests\ShowcaseTests.cs` pass; one broken on purpose once
- [ ] Stills run (`--showcase --stills`), every still looked at
- [ ] One `--showcase --bench`, table below
- Not done here on purpose: the final film (a later step films both copies).

## Next
Write the code.
