# v0.3.8 contract (PR 0, issue #5)

Branch `upstairs/v038-contract`, worktree `E:/Dirtside-data/wt/v038-contract`. Plan `E:/Dirtside-data/v038-prep/plan-v038-contract.md`.
The full list of names, slots and bindings for the tracks: `E:/Dirtside-data/v038-prep/contract.md`.

## What it does
The shared ground the six looks-and-speed tracks build on. **Nothing on screen changes**: every new slot is 0 or a 1x1 white picture, and nothing reads them yet.
- Frame block: eight new vec4s at the end, same order in `lighting.glsl` and `FrameConstants` (hero, lookLight, lookLight2, lookAir, lookSoil, lookWalls, lookShore, lookShore2).
- `Render/HeroShare.cs`: the close-up share follows the zoom only (full under 40 m, none past 80 m, full in first person, none at low quality). No cut-back for a busy card (the owner: "always full").
- `Render/LookSlots.cs` and one empty file per track (`.Light`, `.Air`, `.Soil`, `.Walls`, `.Shore`).
- `Quality.HeroSteps`: low 0, normal 1, high 1.5.
- Set 0 is now one set per frame slot, with the contact shadow (12; 8 on a card without rays) and the shore track's two pictures (13, 14, rays only), each a 1x1 white until a track binds its own with `FrameLighting.SetFrameImage`.
- Shader globals `lightingCoat`, `lightingFuzz`, `lightingSunOcclusion`; an empty `shaders/sky_seen.glsl`; section markers in `ground.frag`.
- `RtAmbientPass.DepthHistory(turn)` and `Turn` for the shore track.
- Data: six records (`PlanetLook.Hero.cs` ... `.Shore.cs`), six planet.json lines, six settings groups. The sun disc (0.012) moved from code to `look.light.sunDisc`.

## Changed from the plan (and why)
- Binding 11 is already the air glow grid on cards with rays, so the contact shadow is 12 there (8 without rays) and the shore track's are 13 and 14.
- `LookSlots.Fill` also gets the hour (`DayLight?`), and runs last in the look constants, so a track can read the night and the hero share.

## Checks
- Release build: 0 errors, 22 warnings (all older, none in these files).
- Every shader compiled fresh in both variants, without the card (221). The check was broken on purpose once and caught it.
- No game run (the lead's crash check comes at the join). Old saves still load: a save carries no look; the war's data is read from today's files with the save's changed numbers (Save/Marks.cs, "BattleData"), so the six blocks come from today's planet.json.

## State
Built. PR: see below.
