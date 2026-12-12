# v0.3.8 speed track (G01-G06, G28, G09 measure)

Branch `upstairs/v038-speed`, worktree `E:/Dirtside-data/wt/v038-speed`. Based on the contract branch (PR #12 was still open when this
started). Checked by the checker, its findings handled (below), then pushed as a PR. Release build: 0 errors, 22 warnings (all older). All 221 shaders compiled fresh in both
variants without the card (broken once on purpose: caught). No game run.

## Done
- **G01 measuring.** `--bench`: each run prints processor ms (frame less card waits), GC pause ms and mid-frame waits. Before the runs: card use,
  processor use over 3 s and a processor canary (ground and scene layout, made once before the load). The table says "DIRTY" when the card is
  over 5%, the processor over 10% or the canary over 0.3 s. `tools/run.py --gpu` prints card and processor use before every run.
  Laps (FrameRenderer.Lap): frame set-up, ground choosing, crowd placing bodies, meshes choosing, particles and held view, rays adding. They
  show by name in the F12 panel and the script `state` line, and in a new `--live --bench` line with the view and the close-up share.
  Slow-frame lines now come in script runs too, marked "(scripted)" (still never in a battle's first 60 frames). LiveBuffer passes its
  maker's name, so the uploads line no longer says "GoreGpu..ctor". `--focus X,Z,WIDTH,YAW,PITCH` already holds a view: no new option.
- **G03.** The owner said "always full": no card governor, no cardMs numbers. The share is printed in the `state` line and `--live --bench`.
- **G04.** Bounce light on every other pixel past a 100 m view, applied in `RtUniforms.From` as max(budget, zoom); the film's RayGovernor is untouched.
- **G05.** Past a 150 m view, grass ends where a middling tuft is under one rendered pixel (eased). Honest note: with the 18 degree lens a
  middling tuft (0.23 m) is still 1.5 pixels at 530 m at 1080p, past the grass's end (420 m). So at 1080p it saves about nothing; at the
  owner's 0.76 scale it trims 405-420 m; low quality more. The lead's `LastTufts` at 150 and 300 m decides if more is wanted (that is a
  look choice for the owner, not a hidden cut).
- **G28.** Within 30 m of a low camera grass keeps full density (it was cut to about 0.68), times the close-up share. Not checked against
  blade colour (needs a run): if d07 still reads as bare soil with `LastTufts` up, the blades' colour is the ground track's question.
- **G06.** The farthest ground (0.9 m a pixel and more) shaded once per 4x4 pixels, where the card lists 4x4 (else 2x2 stays). The soft band
  between rates is not built: the plan builds it only if a far day shot shows squares; nobody has taken that shot yet.
- **G02, changed (premise did not hold).** Every kind the war can field has its own set loaded at battle load, in CrowdPass's constructor.
  The "own sets 0 in 0" seen in the look-test bench is because that bench has no crowd. So the first-sight preload queue and its preloadMB
  number are not built (the queue would always be empty). Built instead: each set's three maps decoded side by side and sent in one submit
  (the library's too, all decoded at once), which shortens battle load; a set loaded mid-play is now named in the log with its ms; the
  model texture VRAM line is logged after the first frame. Real first-sight waits that remain: MeshPass.Upload's vertex buffers (not this track's file).
- **G09.** Measure only. A throwaway patch for the ground mip-bias test: `E:/Dirtside-data/v038-prep/scratch/speed/ground-mipbias-test.patch` (not committed).
- **A7 (hitch suspects):** left alone until the lead's quiet pair, as the plan says.

## Numbers (look.frames, each with a settings line in "Frame rate")
bounceWideFrom 100, grassWide 150, grassNear 30, groundCoarser 0.9 (was 0.6; see the checker).

## Touched outside the plan's list (small)
- `GroundPass.cs`: a `Zoom` property beside `GrassDensity`, set by FrameRenderer (the grass line needs the view and the share).
- `RayScene.cs`: a `Wide` property beside `Budget`. `FrameRenderer.cs`: the GroundRate call (G06), next to the laps and the wide flag.
- `PlayApp.cs`: besides the slow-frame line, one line hands the watch's lap to the renderer, and the `state` line gains the share.

## For the lead to capture and measure
- The quiet pair (375b5e8b vs ea74f572) with the new dirty mark; if it agrees, A7 is closed as contention.
- `--live --bench` at 12, 30, 150, 300, 800 m: laps, close-up share, ground and rt ambient ms, `LastTufts`; the ship at 40 and 220 m `state` lines; a Warren fight at 30 m.
- The mip-bias patch at 30 and 300 m: if the ground pass drops 0.3 ms or more, G09 goes into v0.3.9.
- The VRAM line after the first battle frame (over about 4.5 GB makes G09 needed for 6 GB cards); battle load time before and after.
- G04 e02/e12 crops (no blotch); G06 d12 and a far day shot at 200% (squares?); G28 d07 at 12 m; G05 d12/e02 (no visible change).
- A scripted war: any "own textures were loaded on first sight" line.

## The checker's findings
- **1, 4x4 squares (taken).** Between 0.6 and 0.9 m a pixel the ground still shows full detail (it fades into the far map from 0.9,
  ground.frag `away`), so a 4x4 block would be one sample of fine detail over 16 pixels. groundCoarser raised to 0.9 (data and the code
  default). Detail is still only partly faded just past 0.9, so the far day shot at 200% still decides; the soft band is built only if it shows squares.
- **2, Vulkan error at start-up (fixed).** The shading-rate query's catch also takes `VkResultError`: it falls back to the largest fragment size.
- **3, warm load line (fixed in the print).** The canary line now says the load's "ground and scene layout" line after it is warm: compare the canary across builds.
- **4, film log line (fixed).** "every pixel" now adds "(every other pixel in a view wider than look.frames.bounceWideFrom)".
- **5, mid-play false alarm (rejected).** A MeshPass is made per battle (Play/Picture.cs, made new by PlayApp for each battle; LiveRun, ShowcaseRun
  and Inspect make their own), and its own sets live in it, so a second battle starts at 0 frames and loads its sets at battle load again.
