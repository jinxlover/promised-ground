# Join of W1: report

Branch `join/w1`, 4 December 2026. **All eight tracks are one running picture.** Pictures: `E:/Dirtside-data/out/join/`.

**Look at:** `wide`, `medium`, `close`, `gore_close`, `bastion`, `film_low`, `guns`, `standin`, `factory_town`, `factory_close`, `factory_bugs` (`.png`), `clip.mp4` (10 s, 1080p30, no sound), `bench.txt`.
Nothing is staged: seeds 4 and 7 of the battle, at moments that `Dirtside.Tool battle --moments 80 --country --gathered --seed N` found.

## Speed (RTX 3060, 1920x1080 normal, moving battle, everything on)
| | Frame | Card | Worst 1% |
|---|---|---|---|
| `--live battle`, 3,000 bugs, 110 m wide | **63 fps** | 13.6 ms | 22 ms |
| the same, 10,000 bugs (3,700 in view) | 43 fps | 18.6 ms | 36 ms |
| `--live standin`, 3,000 bugs and 2,000 dead, 110 m / 190 m wide (2,000 / 4,200 in view) | **51 / 60 fps** | 17.0 / 13.9 ms | 26 / 22 ms |
| the same, 10,000 bugs | 42 fps | 19.5 ms | 33 ms |

These move by about 3 fps between runs. The gate's "ten big explosions at once" was timed by the effects track only, not in this joined picture. Found and fixed: the gore read the card's memory for every piece (7 ms a frame at 10,000); far torn pieces had too many triangles; the next tick is now worked out while the card draws.

## What joining needed
- **One ground.** The battle digs in the same `Earth` that is drawn (`BattleField.Country`): trenches, shell holes, banks, trodden grass, worn earth, gun pits. Same battle with 1, 3 and 10 threads.
- The bastion stands in the battle (`data/battle/bastion.json`), stops bodies and rounds, and is never hurt yet.
- Look: calmer shell colours, wine-red flesh, umber earth, light inside craters, muddy water, no woven grass pattern, ragged chimney smoke, the dead come down onto their trunks, no white glints on far blood, gore in the haze, no broken pixels from gore.
- Battle numbers: six howitzers, faster and nearer to friends; more tracers. People win most battles (10 seeds: 2 to 124 of 300 lost across tunings).
- New models: howitzer and mortar. Factory: draws from any day (`--from 22500` is day 10, about 25 s of waiting).
- `--also "name=X,Z,WIDTH,YAW,PITCH;..."`: more stills in one run. The bench names every part's time. `--parts` no longer crashes.
- **Volumes:** copied `burst_1..3` and `blaze` from the effects track into `assets/volumes` (not in git; whoever makes a new copy must do it too).

## Checks
Whole suite run once: 446 tests, 2 failed. One was about the old snow scene's camera and was removed; the other counted the test runner's own memory and now measures three stretches. Re-run after that: all 10 simulation tests and the terrain tests; one new test added and passing. Vulkan validation on three battle views: no errors, only warnings.

## Stand-ins and weak spots
- Beadle, Censer and the factory's other bug trades are code-made insects. Colonists are WinterLine's soldier. Bug chambers are plain mounds with a hole; pipes, fields, trees and cocoons of the factory aren't drawn. Most factory machines share two models.
- Some dead Hurriers still look propped on their legs. Bodies in a crush pass through each other. Shovellers cross trenches on air. A tank trap may stand in a shell hole.
- Men in the trench stand 0.8 m above its floor when they shoot: there is no step modelled under them.
- Chimney smoke casts no shadow. Hanging smoke is soft close up; puddles look flat. Bursting groups of bugs leave a thicket of strings for half a second.
- The main fight still lasts about three minutes, and the bugs pull back too late.
- The volumes take 1.6 GB of card memory. Nobody but me has judged the look.
