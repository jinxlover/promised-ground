# v0.1.3 perf track (playtest items 10, 11, 12, 13, 36, 46)

Branch `track/v013-perf`, worktree `E:/Dirtside-data/wt/v013-perf`. 8 Dec 2026. **Done in code; never run as a game (the owner plays it).**

## What the playtest numbers really say
Most low frame rates in the report were read right after the test script saved a picture. Saving one took about 300 ms on
the game's own thread, inside the half second the frame rate is averaged over: the 300 ms "slowest 1%" (#11), "38 fps after 4x"
(#10), 23-26 fps at night (#13) and 31-36 fps in big fights (#12) all came straight after a `pic`. The same night base
with no picture before it read 56 fps. 64x at 18-20 fps (#10) is real (no picture before it). Each item still got real fixes.

## Done, item by item
- **#10 fast time.** At 16x and 64x the rules now step their batch on a worker thread *while the card draws* (before: after
  drawing, on the game's thread, up to 28 ms a frame). The batch is sized to leave the frame at `interface.json app.fastFps`
  (60). The picture, sound and parts see the whole batch once a frame, never once per piece. If the rules can't keep up, the
  speed drops and the top bar's "Real speed" says so; the frame rate stays. The playtest held 64x at 18 fps with a 28 ms
  budget, so a quiet war's tick costs under 0.4 ms: 64x needs about 9 ms a frame, which now runs beside the card's drawing.
- **#11 hitches.** Test pictures are written off the game's thread (the 300 ms frames were these). No more garbage every frame
  in the shadow pass, the mesh pass (levels of detail) or the particle sort (16,000 sparks sorted by LINQ each frame in a
  barrage). The garbage collector is put in low-latency mode once a battle starts.
- **#12 big fights.** Headless, a 260-man, 900-bug fight steps at 2 ms a tick (already stepped beside the card at 1x): the
  cost was in drawing, not the rules. Particle sort in place (above). Spent cartridges cast no shadow (they're smaller than a shadow texel);
  before, their list changing twice a second in a fight redrew every kept shadow on the map.
- **#13 night.** Found: a built spotlight marked every kept shadow as changed *every frame* (its head turns), and so did any
  crate being carried. Both now draw as moving pieces, like the soldiers, so the kept shadows stay kept. Point lights (lamps,
  headlamps, spotlight pools, fires) that light nothing in view are dropped, and the rest are binned by ground square: each
  pixel, grass blade, spark and blood pool asks only the lights that reach it (before: all 32, everywhere). Grass also skips
  lights beyond their reach. The light that falls anywhere is the same as before.
- **#36 / #46 sounds.** Yes, some drops are expected (64 sounds at once, at most 6 of one kind). The mixer is now smart: the
  same sound again within 0.12 s and a few metres (more when far away) joins the one playing, louder (up to +6 dB), and takes
  no voice. When the voices are full, nearer, louder and rarer sounds win: a sound with many copies playing gives way first.
  Numbers in `data/audio.json` "voices". The end-of-run sound line now also says how many merged.

## Crash checks (`tests/Dirtside.Tests/V013PerfTests.cs`, each seen failing once when broken)
Point-light squares never miss a light and match the shader; a volley merges into one voice with nothing given way; a rare
sound wins a voice over 64 copies of a common one; the shadow key keeps and redraws as before. The existing "every shader
compiles" check passes (seen failing with a broken lighting.glsl). Solution builds: 0 errors, 49 warnings (same as before).

## Only the owner's play can confirm
Frame rate at 64x, at night by the base with spotlights, and in a 260-vs-900 fight with artillery; no 300 ms freezes in a
visible window; how full the fight sounds. A visible-window run is also the only way to see whether hidden-window timing
("the window waits for the screen") was part of #11.

## Files touched
`Play/PlayApp.cs`, `Play/AppLook.cs`, `Play/PlaySmoke.cs`, `Render/ShadowPass.cs`, `Render/MeshPass.cs`, `Render/ParticlePass.cs`,
`Render/FrameLighting.cs` (PointLightTiles), `Render/FrameRenderer.cs`, `Places/PlacePass.cs`, `Places/PlacesPart.cs`,
`Places/DefenceDraw.cs`, `Crowd/CrateDraw.cs`, `Ground/WarGround.cs`, `Audio/Mixer.cs`, `Audio/AudioData.cs`, shaders
`lighting.glsl`, `liquid_look.glsl`, `fx.comp`, `particle.comp`, `ground_grass.vert`; data `interface.json`, `audio.json`.
`View.cs` not changed. No looks changed.

## Questions for the owner
- At 64x, when the rules can't keep up, should the frame rate stay (now: the speed drops, "Real speed" shows) or the speed?
- Sounds far away merge over a wider spot (8% of the distance: two shells 150 m apart, 2 km off, are heard as one). Fine?

## Review (8 Dec 2026)
Checked each item against the playtest evidence and the code. Holds up: the low readings for #10 (4x), #11, #12 and #13 do follow a `pic` line in the consoles (economy console line 323-326); 64x at 18-19 fps was real and is the one the fast-time change targets. Point-light squares: every shader that reads the lights cuts at the radius, so dropping lights outside a square changes no light; the blasts' lights are added before the binning; the frame block stays under 16 KB. Spotlight heads and carried crates as moving twins share buffers (Dispose frees once). Mixer: merge and rarity apply only to the live game's one-shots; loops untouched. No player text added, no on/off switches, nothing on the leave-alone list touched, `View.cs` unchanged.
Fixed:
- **Fast time, then slower:** a batch stepped beside the card for 64x, shown after the player drops to 1x or pauses, left the clock up to a second of battle behind the rules, so the battle stood still until it caught up. The clock now comes up to the batch (`PlayApp.Advance`).
- **Closing the window in fast time:** the battle was left (`LeaveWar`) while a batch of up to a frame's length could still be stepping beside it. It now waits for the batch first.
Built: 0 errors. No headless check reaches these two lines (they need the running game); the owner's play covers them.
