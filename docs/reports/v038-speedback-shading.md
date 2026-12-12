# v0.3.8 speed back: shading track

Branch `upstairs/v038-speedback-shading`, worktree `E:/Dirtside-data/wt/shading`.
Goal: win back GPU time in lighting without changing the picture. Ideas from
`E:/Dirtside-data/v038-prep/speed-back-study.json` (with the sceptics' corrections).

## Status
- All built, PR #21 (issue #20). Release build passes; all 229 shaders compile fresh on the processor
  (a shader broken on purpose was caught, then put back). Not run on the card: the lead measures.

## Built
- **L1 + E/P6** (light through thin things): one sun ray where the surface faces well
  away from the sun (past -0.36, where nothing else reads the near ray); two only in the
  thin band near the edge, in one loop. Smoke and clouds read once, at the surface.
- **Missed 2**: the sun ray is traced first in shadeWithAo, before the rest is worked out.
- **L3** contact shadows: same steps, no matrix or pow a step, four depth reads at a time.
- **L4** crowd.frag: one call into the lighting, not two copies.
- **L5 (a)** crowd.frag: our men's night light not worked out by day.
- **L6** the coat and the surface share one look at the mirrored sky.
- **P1 (a)(b)(e)** crowd.frag: noise that is multiplied to nothing isn't worked out.
- **P2** helper pixels skip the sun ray, smoke, clouds, light rays and mirror rays.
- **P3 + light missed 1** gore pieces: one sun shadow for wet and dry parts.
- **Air A** smoke shadow: 4 taps on the box face (sceptic's 1/48 correction), no plain tap
  once the smooth read is the whole answer.
- **Meshes missed 1** cloud map: the cloud noise once a frame on a 1024 x 1024 map of 8 m
  squares round the camera; pixels gather 4 squares and blend. The map stores the noise
  (smooth at 8 m), the steep edge is made after. Only changed squares are redone each frame.
  Off the map, or outside fragment shaders, the old formula.

## Left out
- L2/P7 wide-view shader variants, air early-out on geometric shadow: the lead measures first.
- L5 (b)(c), L7, P1 (c)(d), L3 (d)(e): refuted or not worth it (sceptics).
- Air missed 6 (fade the 2 px switch): a picture change, not speed.

## For the lead
- View.cs not touched. Set 0 gains binding 15 (9 without rays): the cloud map.
- The cloud map's time shows inside "air glow" in the GPU timings.
