# v0.1.3 final pass (branch `v013`)

All five tracks were joined (hud, orders, text, look, perf). Nothing was run as a game.

## Build
- `Dirtside.sln` Release, full rebuild: 0 errors, 49 warnings. All 49 are older than v0.1.3, and none come from the new files.
- I copied the 15 effect volumes (`assets/volumes/*.wlvol`, git-ignored) from the main repo. `tools/release_needs.txt` lists every volume the game opens, all 11 new `pile_*.place` files, and the shaders (compiled together, `ore_lump` included). `data/interface.json` is not shipped, as before. Its v0.1.3 numbers (`fastFps` 60, `leadReach` 0.45, `labelReach` 40) match the defaults in the code.

## Crash checks (each run with `--max 3`)
- New `V013CrashTests`, about 2 s each:
  - Rules side (`tests/Dirtside.Sim.Tests`), one war: every formation for six squads, a Join past 60, Get crate on an empty depot, the works fed from the ship's last copper, an idle squad going for bugs in the base, and a known Warren with floors.
  - Window side (`tests/Dirtside.Tests`): Home with the build list open, a transport's sign clicked through the real hands, a Warren chosen and its floors stepped to both ends, and the mixer under a barrage (6,000 sounds).
  - Both were seen failing. Rules side: I turned the base defence off on purpose. Window side: it failed on a real crash, below.
- Also passing: SettingsTests, V012CrashTests (both projects), every V013 track check, DayClockTests and CommandTests.
- **A real crash, fixed.** Clicking a transport's map sign (#3) threw every time. `Commands.TruckSign` wrote to a list while a `foreach` was walking it. It is now a plain `for` loop.
- **Two old checks brought to the new rules, not crashes:**
  - V012CrashTests now starts with 16 labourers. Since #14, the works take the ship's goods, so the first labourers feed the works before anyone carries the mine's ore.
  - CommandTests expects "order engage". Since v0.1.2, a right click on a bug engages it.
- The window's top bar (#4) needs the graphics card to check. I read the code instead: a strip panel never scrolls and passes the wheel on.

## YES items against the owner's answers
| # | State | Note |
|---|---|---|
| 1, 3, 4, 7, 15, 16, 21, 22, 23, 26/40, 28/31/38, 45 | done | Hud, orders and look tracks |
| 6, 18/39, 19, 20, 35, 43 | done | #18/#39: tags have no counts, as the owner asked. #19: one short line. #35: name and time only |
| 9, 14, 34, 37, 41 | done | #14: the ship holds nothing back. #37: the chosen formation. #41: squads of 60 |
| 8/32, 24, 25, 27, 44, 47 | done | #25: slightly dimmer. #44: moonlight on lakes |
| 10, 11, 12, 13 | done in code | Frame rates can only be measured in the game |
| 36, 46 | done | The owner asked: yes, some dropped sounds are expected. Repeats now merge, and rarer sounds win |

Nothing is partly done, nothing is owed, and nothing was scaled back. #30 is fixed on `track/v013-maplines`, which is not in this branch.

## For the lead's merge
- Merge `track/v013-maplines` (#30), then add one line to the patch notes under "Controls and the screen": "**No stray lines across the New Game map.**"
- `main-dirtside` also has `track/render-perf`. Expect conflicts:
  - `docs/PATCH_NOTES_v0.1.3.md` and `docs/PLAN.md`: take v013's. They already hold the render-perf text.
  - The frame block. `nightSeen` (look) and `outputSize` + fog (render-perf) must sit in the same order in `FrameLighting.cs`, `lighting.glsl` and `DayClockTests`.
  - `volume.comp`: both tracks changed it.
- `View.cs`: untouched by every track and by this pass.

## Questions for the owner (from the tracks)
- #1: Home closes the build list. Should the list stay open?
- #9: Should squads that fell back by themselves come out to defend? Should Engineers? Should squads in a dug trench stay in unless you press H?
- #41: Big joins move men between squads to make exact 60s. Is that fine?
- #18/#39: The strip card still shows a small count of men. Should that go too?
- #35: Dug banks also hide their health. Is that OK?
- #8: Only our side is lifted at night; the ground and the bugs stay as dark as before. Is that right?
- #22: Should the test battle also start north up?
- Speed: at 64x, when the rules can't keep up, the speed drops so the frame rate holds. Is that the right way round?
- Sounds: far sounds merge over a wider spot. Is that fine?
