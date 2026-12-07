# v0.1.2 night (wave 1): day and night in the picture

Branch `track/v012-night`, worktree `E:/Dirtside-data/wt/v012-night`, cut from `v012` after C0. Plan: B4 sections 2 and 3, question 4, and the EXEC012 night brief.

## Status
Done in code. Builds in Release with no new warnings. The five crash checks pass; each was seen failing once.

## Done
- **The clock.** `Scene/DayClock.cs` turns the rules' clock (`DayTime`, the same sum `IWar.DayAt` and `IWar.Night` use) into light. It pauses and speeds with the war, and a load comes back at the same hour (it reads only the tick). `Play/Picture.cs` asks it once a frame, in a war only. The battle behind the menu keeps the look's fixed sun.
- **Sun and moon.** The sun rises, crosses with its noon toward `sunToward`, and sets. The moon stands opposite on its own lower arc, up while the sun is down. At dusk the sun's light fades out, the light changes over in the dark, then the moon's comes up: never a jump while lit.
- **Colours from data.** `look.day.keys`: night, before dawn, dawn, morning, noon, evening, dusk, nightfall. Each has the sun, sky fill, horizon, zenith, haze tint, glow round the light and exposure. They blend and wrap at midnight. Noon is the approved look. The day's haze tint and sky glow overwrite their look slots, so the sun's ember halo never sits round the moon (critic 2).
- **Stepped shadows.** The light's direction moves in `step` degrees of the day's turn, so still shadows redraw once a step. Above 4x the steps grow with the speed, measured from ticks against the wall clock.
- **The sky.** Stars come out with the night, thinned by haze low down and covered by cloud. Our own pale moon has a cratered disc of `moon.size` (`ground_sky.frag`).
- **32 point lights.** `FrameLighting.MaxPointLights` and `MAX_POINT_LIGHTS` are both 32. Our lamps, fires and headlamps take at most `look.day.lampSlots` (20); fires are still two at most.
- **Lamps at night.** Our lamps and windows burn brighter as night falls (`place.frag`, `ourLamps`), and at night the nearest lamps light what is round them. Nothing dims at an alarm (no alarms).
- **Headlamps.** Each of our vehicles that is alive (transport, Sower, Construction Vehicle, howitzer tank, Ox) gets two pools of light ahead of it at night (`headlamps`).
- **Vents.** The vents read night from the sun's height (`GrownLook.Night(sunHeight)`), never the moon's (critic 1).
- **Glowing plants.** Four species of our own: lantern caps, bell clusters, veil fronds and pool rims.
  - Models: `tools/blender/plants/build_glowplants.py` makes 8 files in `assets/models/glowplant_*`. Each species has three levels: near, middle and far. Budgets are 600, 280 and 48 triangles. `check_assets` passes.
  - Drawing: the graphics card places them per 8 m patch like the stones (`ground_plants.vert/.frag`, `Ground/GroundPass.cs`). Rule: `Ground/GlowPlants.cs`.
  - Where they grow: only on living ground, thicker on wet ground and banks. They are placed from the land alone, never from where the bugs are.
  - Where they die: never on burnt, thrown, dug or trodden ground, in trenches, in water or on roads. What we kill stays dead.
  - Look: dull lilac-grey by day, soft blue-lilac at night, breathing. They cast no light.
- **The dial.** `Play/DayDial.cs`: a small round sun-and-moon dial with no words, in the top bar just before the clock (`HudStrip` leaves it room in a war); the hour is in its hover tip.
- **Data.** In `planet.json` `look.day`: keys, moon, `plants`, `plantNear`, `plantWet` and `headlamps`. Each new number has a settings line in "Day and night". The `step` and `noonHeight` ranges are fixed.
- **Register.** GAME_BIBLE 8.18 has rows for day and night, the glowing plants and the dial.
- **Release needs.** `tools/release_needs.d/night.txt` lists the 8 plant models.

## Files outside my list (one line each)
- `src/Dirtside.Sim/War/V012Data.cs`: `DayLook` gains `Plants`, `PlantNear`, `PlantWet` and `Headlamps`. That is my block's record.
- `tests/Dirtside.Tests/V011BugWireTests.cs`: the vent check calls `GrownLook.Night` with a sun height (new signature).
- `docs/design/GAME_BIBLE.md`: section 8.18 added (8.16 at the time; renumbered at the Wave 1 join).
- `View.cs`: no change.

## For other tracks
- **bugart W1:** the frame block now ends with `night` (x night, y stars, z plant glow, w bug glow from look.day), `moonDirection`, `moonColour`, `starsColour` (w our lamps now), `plantGlow` (w plantWet) and `bugGlow` (rgb pale yellow-green, w bugFade). `crowd.frag` can read `frame.night.x * frame.night.w * frame.bugGlow.rgb`.
- **vehiclelook W4:** the headlamps are light pools only. The lamp lenses on the models could glow at night from `frame.night.x`.
- **textdocs W6:** the F1 line "Sun height (degrees)" (`planet.look.sunElevation`) now sets only the battle behind the menu; in a war the sun follows the day.

## Crash checks (`tests/Dirtside.Tests/DayClockTests.cs`; each seen failing once)
1. The clock is finite across two days, past midnight, at 1x, 16x and 64x and with odd data, and never jumps while lit. Broken by letting the moon light up before half night: it failed with "jumped 174 degrees".
2. At midnight the moon is high and is the light, the sun is down, and the vents read full night. Broken by handing over the moon's height: it failed.
3. The C# and GLSL light counts match, and the night block closes the frame block on both sides. Broken by setting `MAX_POINT_LIGHTS` to 16: it failed.
4. Every shader compiles. Broken by a typo in `ground_plants.frag`: it failed.
5. The plants' twin never stands on burnt, thrown, dug or trodden ground, the shader's cut matches, and the models load. Broken by ignoring the burnt channel: it failed.
- Also run once, because my changes touch them: `V012ContractsTests` "every number has its settings line" and "day clock", and the vent check in `V011BugWireTests`. All pass.

## Please try (the owner)
1. New Game at 16x for a whole day and night. Watch the sun cross and set, the moon and stars come out, and dawn come back. Look for flicker or shadow jumps.
2. At night, look at the base: lamps and windows bright, and pools of light round them. Drive a vehicle and check its two headlamps.
3. At night, look at living ground from high up: glowing plants. Shell, burn or walk a patch and see the glow gone for good.
4. Bug vents glow at night.
5. Hover the dial in the top bar, just left of the clock: it shows the hour.
6. F1, Planet, Day and night: change the length of a day; the hour jumps, as expected.
7. Night bench: at the ship with fires burning, check the frame time with 32 lights.
8. Save at night, load it: the same hour.

## Questions for the owner
1. **How dark the night is.** First numbers: moonlight 3% of the sun, exposure about 4 times the day's. Raise `moon.strength`, or the night key's exposure in `planet.json`, if it is too dark to play.

## Clips for the humans track
None: this track adds no human moves.

## Review (wave 1)
- **Fixed: the dial was under the bar, not on it.** The owner said "on the top bar" (board q18). It now sits inside the bar, just before the clock; `HudStrip` reserves its room only in a war, so the bar still fits every window (`TheTopBarFitsEveryWindow` passes). `HudStrip.cs` is outside my list: one small change.
- **Fixed: leaving a war kept the war's last light** (for example the moon) on the battle behind the menu. The look's own noon comes back.
- **Fixed: a load or a jump in the clock counted as speed,** making the light's steps huge for half a second. Such jumps are now ignored.
- Checked, no change needed: no alarms anywhere; plants only on living ground, never on burnt, thrown, dug or trodden ground, roads, water or trenches; four species with three levels each in real Blender models; vents read the sun's height; 32 lights match in C# and GLSL; headlamps on every vehicle kind (truck, plough, howitzer_tank, battle_tank).
- Checks run once after the fixes: `DayClockTests` and `TheTopBarFitsEveryWindow`, all pass.
