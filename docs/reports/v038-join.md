# v0.3.8 join review (upstairs, 11 Dec 2026)

All seven v0.3.8 PRs (contract, speed #14, light #18, air #15, ground #13, places #17, shore #16) read together on main b2f247eb against 8fd1a3b4.

## Held where the tracks meet
- Frame block: the eight vec4s are in the same order in `FrameLighting.FrameConstants` and `lighting.glsl` (the only copy; every shader includes it).
- Set 0: contact shadow 12 (rays) / 8 (no rays), shore 13 and 14 (rays only), the same in C#, `lighting.glsl` and `rt.glsl`. `SetFrameImage` is called only
  when a picture is made (ContactShadowPass) or changes (ShoreMirror), never every frame once settled.
- Each look slot is written by its own track only; `frame.hero` only by HeroShare; no card-share cut-back (the owner's "always full").
- planet.json and settings.json parse; every key of look.hero, light, air, soil, walls, shore and frames has a settings line, and every first number is inside its range.
- ground.frag: the ground track's code sits above `---- shore track: water ----`, the shore track's below.
- Wide view: every close-up item reads `frame.hero.x` and skips its work at 0 (contact shadows, ground and building relief, close-up detail, dust,
  smooth smoke-shadow reads, light through, scum, mirrors, the near ground squares).
- No per-frame allocation found in the new C#; no code hidden after a mid-line `//`.

## Fixed here (two lines of real trouble, both only where two tracks meet)
1. `lighting.glsl` `volumeCellPixels` (air) worked out a pixel's size from `frame.hero.y/z`, which the light track found are the commander's view, wrong by up to
   tenfold at a body's eye. In first person the smoke-shadow cells could show as squares again. It now uses the light track's `lightingPixelMetres` (moved up
   beside it), and the old sum only behind the eye.
2. `ground.frag` relief (ground): with `look.soil.nearDepth` 0 the shore's water squares still use the near shader, and the relief's fade became a smoothstep with
   both edges at 0 (undefined). It now skips the relief when the reach is 0.

## Checks
Release build 0 errors; all 227 shaders compiled fresh without the card (broken once on purpose, caught). No game run.
