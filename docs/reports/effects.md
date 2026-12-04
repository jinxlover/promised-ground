# Track effects: report

Branch `track/effects`, 4 December 2026. **Done and seen working.** Pictures in `E:/Dirtside-data/out/effects/`.

## What works
Part `effects` (`src/Dirtside/Effects`) makes everything from `Happenings`. Nothing is allocated per event (measured: 0 bytes in 200 ticks).
- **Blast:** 32 marched slots. Big ones use three new 12-second bursts (fire boiling inside black smoke); small ones the simulated files. Each has its own turn, mirror, size, speed, noise, tint and lean. Light, shadow, earth fountains, clods with trails, sparks, embers, dust. A new blast shoves hanging smoke.
- **Shot, Hit:** flash, light (best 4), smoke, tracer, dust where a miss lands; sparks off iron, copper and heavy shells, chips off the rest.
- **Fire, Smoke:** one seamless file of flames with their own smoke, leaning in the wind.
- **Caps:** 32 volumes, 49,152 particles, 4,096 remembered shots and hits, 16 lights. The least visible gives way and is drawn as puffs. No snowfall.

## Numbers (RTX 3060, 1080p normal, wide view, on a trial merge with crowd, gore and ground)
| | Card time the effects add |
|---|---|
| Ten big explosions, at the flash / as smoke | **4.7 ms / 3.1 ms** (aim: 9) |
| Stand-in battle: 23 clouds at once, 270 shots a second | **6.2 ms** |
| Whole picture then (4,900 bodies) | 14.1 ms card, 18.2 ms a frame = **55 fps** (90 without effects) |

Cheaper because of: screen tiles, tight boxes, one of two file frames a step, long steps in old smoke, light grids redone seldom, half resolution when smoke fills the view (looks the same as full, a third of the cost), and a sun grid so a lit point only asks clouds that can shade it.

## Pictures
`wide_2.0`, `wide_4.5`, `medium_13`, `close_1.55`, `close_2.9`, `fires_9.1`, `small_9.1` (`.png`), and `clip_sheet.png` (4 s, frames in `clip/`; taken two small shading changes before the stills). To look yourself: `--live range --seed 1..5 --out x.png --from S`.

## For the others
- **Volumes aren't in git.** Copy `assets/volumes/{burst_1,burst_2,burst_3,blaze}.wlvol` from this worktree (0.85 GB), or make each in about 2 minutes: `E:\Blender\4.2\blender.exe -b --factory-startup --python-exit-code 1 --python tools/blender/live_volumes.py -- 1` (then `2`, `3`, `blaze`). Also needed, old: blast_ground, blast_directional, blast_column, airburst, smoke_grenade. A missing file stops the part by name (only the bursts have a stand-in).
- **Battle:** `Blast`: Size kg, Lift over 1.5 = air burst, From = flight. `Shot`: From = aim, Size = mm, Other = target; put its `Hit` right after it or it is drawn as a miss. `Fire`: Size = metres across, What = seconds (0 = 25). `Smoke`: the same (0 = 20 s), white, or black if Lift is below 0. Told again with the same Body it goes on.
- **Gore:** `ParticleChain.Add(renderer, yours)` shares the renderer's one particle place. Something in `gore` writes not-a-number at pixel edges: smoke now survives it, but on open ground those pixels go black.
- **Merging:** only `LiveRun.cs` conflicted (the list of battles: keep every line, with `earth.Height`).
- **Edits outside my files:** `LiveRun.cs` (`range`), `FrameLighting.cs` and `lighting.glsl` (32 volumes, 16 lights, sun grid), README (one line).

## Not finished, said plainly
- In views under about 25 m wide, hanging smoke is soft; the flash and the earth hold up.
- Wind is one constant. No heat shimmer, no fire that spreads, no live rocket trails (no happening says a rocket flies). Bugs' shots look like gunfire.
- The volumes take 1.6 GB of card memory. The new ground's far haze doesn't tint smoke yet.
- Smoke hides a lot when 40 kg shells land every two seconds. That is the stand-in's rate: judge it with the real battle.

## Checks
79 tests of the parts I changed pass. Vulkan validation with synchronisation is clean in range 3, and gave 10 errors when I removed a barrier on purpose (layer: set `VK_LAYER_PATH` to `E:\Epic Games\UE_5.9\Engine\Binaries\ThirdParty\Vulkan\Win64`). Nothing was cut off.
