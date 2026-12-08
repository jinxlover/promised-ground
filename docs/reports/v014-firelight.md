# Fire lights its own smoke (track/v014-firelight)

The owner, 8 December 2026: fire lighting up its own smoke from the inside, "add that to the game for current version being worked on make sure it doesnt build without it".

## What changed
- **Light grid** (`shaders/volume_light.comp`): each smoke cell near fire gathers the light of hot material out to about 5 m in 14 directions.
  Every sample is dimmed by the smoke between it and the cell. So the side of a lump facing the flames glows and the lumps behind it stay dark.
  Before, the glow was an even blur of nearby heat with no shadows. Cells with no heat within about 6 m skip the work.
- **Smoke colour** (`shaders/volume.comp`): strong fire light is orange-yellow, weak light deep in the cloud deep red.
  Each part of the cloud flickers on its own (noise drifting up), not the whole cloud at once.
- **The build stops without it** (`src/Dirtside/Dirtside.csproj`, target `NeedsFireLitSmoke`), and `RenderPerfTests.Fire_lights_its_own_smoke_from_inside` checks the same.
  Proven once: with the gather removed, the build failed with "Fire-lit smoke is missing".

## Checks (crash checks only)
- Release build; every shader compiles (`RenderPerfTests`, 3 of 3).
- Not run on the graphics card. Brightness and cost are first guesses: the owner judges them at night by a burning wreck or nest.

## Files where the picture meets the rules
None changed.
