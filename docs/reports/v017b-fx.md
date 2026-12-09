# v0.1.7 fixes, effects (v017b-fx)

From the lead's night spectate run (E:/Dirtside-data/v017-play). Builds clean. No tests run, game not run (the lead does).

## 1. Red screen at 1:16 (b)
- Cause: a bolt's glow in the air (lighting.glsl `hazed`). By day it stays within 1.5 of the bolt's light reach. At night the v0.1.3 code switched that limit off, so every pixel took the glow of the 16 nearest bolts, fading only as 1 / distance. A few laser machine guns (red bolts) washed the whole picture red. The black smoke in (b) stays black because the glow was added to the ground behind it, not to the air in front.
- Fix: the glow stays near the bolt at night too, spreading a little wider than by day. New numbers in planet.json look.bolts: `airWidth` 1.5 (day, as before) and `nightAirWidth` 2 (in reach: about 16 m round a machine-gun bolt, 12 m round a rifle bolt). Brightness is unchanged (the owner's v0.1.7 cuts stand). Sliders added.

## 2. Blue-white veil behind the line (e)
- Cause: the spotlights. A spotlight's pool on the ground is lit by a point light hung about 8 m above it, reaching 26 m, strength 40, pale blue-white. In the lingering-smoke fog grid (fog_inject.comp) that light shone in every direction: a white ball in the air (the bright points), lighting a pale veil in all the haze round it. The bolts' glow in the air (item 1, blue for rifles) added to it.
- Fix: a point light can now keep part of its light off smoke. Spotlight pools give the smoke only `war.light.inSmoke` 0.15 of their light (new number, slider added). The beam (FxBeams) still shows the light in the air. Lamps, fires and blasts are unchanged.
- Haze numbers not changed: look.linger thick 0.0075, thickWhite 0.0135, thickDust 0.0045 stay as the owner's v0.1.7 cut. Unlit, the haze is dark at night; it was the lighting that made it a veil.

## 3. White flakes over the field (c, d, e)
- What they are: the glowing plants (v0.1.2, night W1). From above: lantern caps are discs, bell clusters are stars, veil fronds are strips and squares, pool rims are rings. They grow evenly on untouched living ground.
- Why so bright: their glow is light they give off themselves (look.day.plantGlow 0.5 x plantGlow lilac). The ground round them gets only moonlight, and night exposure 3.0 lifts both, so the plants came out pale lilac-white, far brighter than everything near them.
- Fix: look.day.plantGlow 0.5 -> 0.2, look.day.plants 24 -> 16 a square of 8 m.
- Lilac wash over the ground (d): mostly the same bolt glow in the air as item 1 (red machine-gun bolts and blue rifle bolts together make lilac). The fix in item 1 should take most of it away. Proposed only, not changed: if the lead still sees a lilac wash, try look.bolts.nightAir 0.64 -> 0.45, then night exposure (look.day.keys "night") 3.0 -> 2.4.

- Review fix: the code defaults (V012Data.cs DayLook) now match the data too: PlantGlow 0.2, Plants 16, so a missing or partial look.day can't bring the bright, dense plants back.
- Not settled: the reviewer saw that in (c) and (d) some pale flakes are flat, angular and a metre or so across, bunched round bursts and craters, where plants die (burnt or pressed soil). Those may not be plants. I checked the likely ones in code: lying gore pieces (gore_piece*.frag) are lit like everything else and have no glow; blast clods and snow puffs are short-lived particles. Bug-juice stains (gore_stain.frag via shadeFluid) are metallic and glossy, and a point light near them (blasts, spotlight pools) gives a mirror highlight of up to 40x; that is the strongest suspect, but I could not prove it without running the game, so nothing was changed for it. Lead: in a view like (d), check whether pale shards are still left near the bursts after this build, and whether they sit on purple juice stains.

## View.cs
Not touched.

## For the lead to look at (night, spectate)
- A machine-gun nest firing near the camera: red glow round the bolts only, not over the screen.
- The gun pits and spotlights behind our line: pools on the ground, beams in the air, no white balls or pale veil in the smoke.
- The field at night: plants a soft lilac glow, not white confetti; how much lilac is left over the ground.
- Shaders compile when the game starts (no compiler here): lighting.glsl and fog_inject.comp changed. A mistake there shows at start-up.
