# Promised Ground v0.1.3: patch notes

Everything that changed since v0.1.2. The main menu now says **v0.1.3**. This update is about how the game draws: faster, and steadier in smoke.

## At a glance
- **Sharpness now saves real work.** The game draws the battle smaller and rebuilds the full picture from several frames. At Sharpness 0.77 it
  looks nearly as sharp as 1.00 and the graphics card does about 30% less work. A new PC starts at 0.77; yours keeps what you set (Settings, Graphics).
- **Smoke never jumps resolution** when it fills the screen.
- **Old and far smoke hangs as haze.** When a cloud fades, or there are too many at once, its smoke lingers as a lit haze that drifts with the
  wind. Sunlight makes shafts through it behind walls and wrecks; fires and laser bolts light it.
- **Sparks, tracers and flying earth no longer smear** when they move fast.
- **Sharper when the camera pans**, with a better sharpen filter.
- **Cheaper shading in corners and creases** (ambient shadowing worked out at a quarter of the pixels).

## Measured on this PC (RTX 3060, 1920x1080, normal, a barrage of 3,400 bugs)
- v0.1.2: graphics card 18.9 ms a frame.
- v0.1.3 at Sharpness 1.00: 18.5 ms. At 0.77: 13.4 ms.

## Known
- Swaying grass can shimmer a little.
- Sparks behind thick haze are not dimmed by it.
