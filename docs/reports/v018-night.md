# v0.1.8 track: night (verified items 1, 11, 27, 30)

Branch `track/v018-night`. Pictures: E:/Dirtside-data/v018-play/combat/run (k20-k43), E:/Dirtside-data/v017-play (b, d, e, h).

## 1. Night glow balls (k40, k42, k43; spectate b_0116, e_0214)
- Cause: each ball is one bolt's glow in the air (`hazed()` in lighting.glsl), centred on the bolt (its white streak sits in the middle). Three things together:
  the glow grew as 1/distance from the bolt's line down to 0.2 m (seven times its strength at 1.5 m, then bloom); at night it is 3.5 times the day's (`nightAir`) and the
  picture's exposure is 3 (0.68 by day), so one rifle bolt was several times past white; and at night it spread 2 reaches (12-16 m) round the bolt.
- Fix: nearer than `soft` (1.5 m) the glow grows no stronger (as on surfaces). All bolts' glow together is held under `look.bolts.airMost` (0.25) of the picture's white
  at its exposure, eased in: glow at half the cap loses about 8%, glow at the cap about 24%, fainter glow less. `nightAirWidth` 2 -> 0.75. Owner's numbers (air, nightAir, light, onSurfaces, inSmoke) unchanged.
- Files: shaders/lighting.glsl (`boltCap`, `hazed`), Render/BoltLights.cs, Effects/FxBolts.cs, Sim War/V012Data.cs (`AirMost`, `SmokeMost`), data/battle/planet.json, settings.json (two new rows).

## 11. Night haze over the firing line (k41, k43)
- Cause: the bolts' light in smoke and lingering haze (`boltInVolume`): 1 m soft and no cap, so at night a firing line lit the thin smoke round it about 50 times brighter than the moon: the pale veil.
- Fix: same soft distance as surfaces, and held under `look.bolts.smokeMost` (2) of white at the exposure (by day about the sun's own light on smoke, so day smoke barely changes). Same files as item 1.

## 27. Bugs not drawn while "Bugs seen" counts them
- Not a draw fault, as far as the code and pictures show. Both start from the same test (`Sight.Watched`: BattleSim.Show and Sight.cs), but drawing also hides bugs inside unseen rooms and, in the "only known" case, ones not yet known, and the counter refreshes every 10 ticks (PlayApp.cs). So the two can differ a little: a bug inside a building over ground we watch is counted, not drawn. That does not explain the combat pictures.
  In k22 the script put the mouse on a bug 27 m from the squad, but the camera was 14 m from the squad: the bug was off the picture (no cursor in k22, while every other shot shows it; `Project` doesn't clip). The fights' bugs were placed 45-55 m off and mostly died there, outside the frame. "Bugs seen" counts what any of our eyes see anywhere (posts, lights), which is honest.
- No change. If the lead sees a bug that men shoot at and the screen doesn't show, that is a new finding.

## 30. Spectate black smoke as flat ink (b_0116, d_0203, h_after_0207)
- Cause (volume.comp): soot albedo 0.072, and burning gas 0.6 of that (0.04): the sunlit side sat in the tone curve's toe with the shadowed side, so no lit side showed. Also dark smoke's fill (0.45-0.8) was higher than white smoke's (0.32), against its own note, which flattened sun against shade.
- Fix: soot 0.13 (blackest 0.1), soot's fill 0.25-0.5. Earth and spray thrown up keep their old fill (0.45-0.8), so day dust is unchanged. Still the darkest smoke on the field. In b_0116 the red flood round it (item 1) made it read blacker still.

## Review (after the three commits)
- Fixed: the lower fill reached all dark clouds (earth and dust by day too); now only soot takes it. Report wording on items 1 and 27 made exact.
- Left as is: the cap ignores the player's Brightness setting. Brightness is the player asking for a brighter picture, glow included; the cap guards against the night's exposure, not the player's choice.
- Left as is: bolt light on the ground is not capped (about 1.5x white right under a bolt at night). It stays within the bolt's 6-8 m reach, so it is local light, not a flood; the owner's surface numbers are his.

## View.cs: not touched.

## Build and checks
- Release build of Dirtside.sln: 0 errors (23 old warnings). Shaders are compiled at start, so all 215 (both variants) were compiled fresh with the game's own ShaderLoader from a scratch tool: all pass; a typo put in on purpose was caught.
- No tests run, game not run (owner's rule).

## For the lead to look at in the game
- Night fight at RTS height (combat k40 view): bolts keep a small coloured halo, no half-screen balls; men and ground beside a firing line stay readable.
- Close at night (k41): no pale veil over the riflemen; lingering smoke near bolts glows faintly.
- Day fight (k20): bolt halos a little smaller near the line, otherwise as before.
- Spectate: black blast and fire smoke shows a lighter sunny side and darker creases, still black-brown.
