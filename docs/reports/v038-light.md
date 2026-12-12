# v0.3.8 light track (issue #7)

Branch `upstairs/v038-light`, worktree `E:/Dirtside-data/wt/v038-light`, built on `origin/upstairs/v038-contract` (contract PR #12 was still open).
Plan: `E:/Dirtside-data/v038-prep/plan-v038-light.md`. Checked by a reader, its findings fixed (below), then pushed as a pull request.

## State
All ten items built. Release build: 0 errors, 22 warnings (all older). Every shader compiled fresh, both variants, without the card (225; broken
once on purpose, caught). No game run, no tests (the lead's one crash check at the join).

## What changed
| Item | What |
|---|---|
| G10 shine | Rough cut now 0.68 to 0.84 (`sheenFrom/To`): plate 0.58, iron 0.59, shell 0.62 keep their shine; the ground's textures (measured 0.84-0.97) keep the whole cut. Height-correlated Smith term. Sun shine shadowed by the flat surface's horizon and by the material's cavities (rough surfaces only). Roughness rises with how much the normal turns across a pixel (no far sparkle). Sun disc 0.006 (owner, Q5). |
| G11 grade | Glow mixed in, not added (`bloom` 0.12). Eye adaptation: new `adapt.comp` measures the smallest bloom level (log mean after the hour's exposure) into a 1x1 kept on the card, eased over `adaptSeconds` 4; the grade moves exposure toward `adaptKey` 0.085 by at most `adaptStops` 0.5 by day, `adaptNight` 0 at night. 0.085 is the mean of the v0.3.7 day pictures (pics-before), so a usual frame stays put. Local contrast: the wide bloom level brought toward the frame mean, at most `localContrast` 0.3 stop; multiplies, black stays black. `PostSettings.BloomStrength` removed (nobody else set it). |
| G15 shade | Sky fill brighter on the sun's side (`skySide` 0.35), same average (lighting.glsl `skyFillSide`, rt_ambient `ambSky`; rt.glsl `rtAmbient`'s level takes it too, one line). Bounce off the ground in the land map's colour (bound to the rt_ambient set), normalised by the map's mean so the look's `bounce` stays the level; charred where the soil is burnt: new `Render/Rt/BurntNear.cs`, 128x128 R8 over 256 m round the focus, read from `Earth.Soil` 16 rows a frame, sent whole every 8 frames (16 KB). There are no separate near marks maps: the burnt share lives in the Earth's pages. |
| G18 contact | New `contact_shadow.comp` + `Render/ContactShadowPass.cs`, after rt ambient (timer "contact"). Steps grow from 2 cm to `contactReach` 2.5 m (times 1/tan of the sun's height, capped, at least 0.1 m), `contactSteps` 12 x hero.w, jittered; thickness `contactThick` 0.3; a find within 0.3 m darkens the shade by `contactShade` 0.5. Skipped when hero.x is 0 (picture made white once). RGBA8, not R8 (one-byte storage needs a feature this game doesn't turn on): r sun, g shade, b+a the pixel's depth so water, glass and the held view never take the shadow of what's under them. VRAM: 2 x 8.3 MB at 1080p (4.8 MB each at 0.76). |
| G20 through | Back-light lobe for translucency > 0, `through` 0.55, `throughPower` 4, times hero.x. Back-lit pixels ask the sun's shadow `throughDepth` 0.3 m past themselves (within 150 m of the focus on ray cards). No place.frag edit. |
| G25 coat | Second lobe (roughness 0.2, 4%) when `lightingCoat` > 0, plus its sky reflection; fuzz sheen when `lightingFuzz` > 0. crowd.frag sets the coat on living bug shell (`coat` 0.5), off for the dead, men, mud, raw stumps and burns. Shell numbers: already in data, in each bug's body file (`assets/models/bug_*.body.json` "looks"); `CrowdInsect.Looks` is only the broken-file stand-in and stays. |
| G16 night | `oursAtNight(..., across)` (crowd.frag, men 0.5 m): up to `nightFar` 3x as a man shrinks from 10 pixels to 1 (rendered pixels, from this frame's own lens and depth, so first person is right too). Buildings keep the old call. Bug night dots never narrower than about a rendered pixel, dimmed by (own radius / new radius) squared so each carries the light it had. |
| G27 focus | `Picture.FocusOn` (set by Commands each frame: the middle of the groups in hand) when on screen, else the screen middle; eased over `focusEase` 0.3 s. `SettingsFor` takes the distance. |
| G08 blur | `dof.comp`: a circle under `dofSmall` 3 px takes a quarter of the taps (at least 8). |
| G14 e01 | Cause: the sun-disc point came from one noise value and a number made from it; with the noise's frame-to-frame step the angle round the disc crept a twentieth of a turn a frame, so TAA's few frames saw only part of the disc and a thin shadow edge stayed dotted. Now two independent values a pixel plus an even two-number walk over frames (`lightingSunSample`). The ray bias was not the cause. |

Data: 21 numbers in `planet.json` look.light, each with a line in the "Light" settings group. `docs/ART.md` section 2: one line on the close-up light.
Files outside the plan's list: `Play/Commands.cs` (one call + `ChosenMiddle`, G27), `Play/Picture.cs` (G27 focus), `docs/ART.md`, `Ground/LandMapGpu.cs` (its sends
wait for and feed the compute stage too), `shaders/gore_piece_body.glsl` (normal spread taken before its branch). View.cs untouched.

## Checker's findings
Fixed: first-person night pixel size (now from viewProj and the render height, not the commander's width and focus); far bug dots kept their light when widened;
normal spread out of the gore pieces' per-pixel branch (`lightingSpread`, `lightingNormalSpread`); land map sends include the compute stage; sheenTo at or below
sheenFrom now loads (the shine goes at sheenFrom; settings text says so); the burnt fill starts only when the patch moved or the earth changed (else every 240 frames);
contact reach scaled by the sun's height as planned.
Rejected: adaptKey's unit. Undoing sRGB, the grade's tint and contrast and the ACES curve on the nine v0.3.7 day pictures, in 64-pixel blocks like the smallest
bloom level, gives a log mean of 0.0847 (0.056 to 0.146 per picture): 0.085 is in adapt.comp's own unit. Kept as is.
Left: the contact picture is RGBA8 (16.6 MB at 1080p, not 4 MB; one-byte storage needs a card feature the game doesn't turn on); FrameRenderer.cs will need a hand
merge beside the shore track's lines; the branch sits on the contract branch (#12), which merges first.
Changed from the plan: sheen band 0.68-0.84, not 0.75-0.95 (0.95 would have left 37% of the shine on fungus ground, 0.87); contact picture RGBA8
(see G18); new numbers `throughDepth`, `contactThick`, `contactShade`, `adaptKey` (each with a settings line).

## For the lead to capture and measure
- Whole-scene set for G10 (d05 into the sun at dusk, d07, e01, e04, e08, d09, H1, first person) at morning, noon and dusk: **no low-sun glare across the ground**. The owner sees it before it ships.
- G11: d05, d07, e01, e08 side by side, e11 (night stays dark); a pan from a dark close-up to a wide view (the eye moves over about 4 s, at most half a stop).
- G15: e07 and e08 shadow-side crops; a burnt patch beside living ground at 30 m. G18: d07 12 m, d05 25 m crops (caps, stones, boots); "contact" ms at 12, 40, 80 m (0 past 80).
- G20: d05, d07, H1 at dusk into the sun. G25: d07, d05 at dusk. G16: e12 (300 m), d12 (800 m) at night; first person at night (men near and far); bug night dots at 100 to 300 m. G27: d07 with a squad selected; post ms at 12 m (G08). G14: e01 crop.
- Wide view card ms must stay at or under v0.3.6 (always on here: the grade, the adapt group, the land and burnt reads in rt ambient).
