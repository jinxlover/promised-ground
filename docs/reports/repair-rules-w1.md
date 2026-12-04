# Repair of W1's rules: report

Branch `repair/rules-w1`, merged into `join/w1`. **Every finding on the rules is answered; what is only half done is at the bottom.** Pictures, maps and books: `E:/Dirtside-data/out/repair-rules/` (`b_wide`, `b_burrow`, `f_bugs`, `f_hearth`, `f_posts`, `f_coffins`, `f_town`, `town/`, `curves.txt`).

## Battle
1. **Same seed, same battle.** A thread leaving one job could take a piece of the next. Job, count and next piece are now one number. `CrewTests` failed on the old code (117 wrong pieces), passes now. Seed 4 with 9,700 bugs, 120 s: same at 1, 3 and 10 threads. The hash now covers plans and ground; `--hash` says by which tick two runs part.
2. **People find their way round what stands** (`Footing.Ways.cs`). Getting nowhere for 20 s: 18 men before, now 0 in nine of ten seeds and 1 in the tenth.
3. **The swarm frightens.** The country has real folds about 88 and 138 m out (in `Land`, so also in the picture). The front goes together, shelled means go, nobody crowds into another's place, near the line they don't turn back. Rifles and guns aim a little worse, shells come slower, Hurriers are faster. Ten seeds: people lose 44 to 248 of 300 (median 99; before 3 to 75). The line is all but wiped out in seeds 4 and 10.
4. **Burrows:** mouths of dug earth out of sight, with trails. Bearers go in with the dead and come out again; those who leave go in and are counted (`Tally.Inside`). No more clumps on grass.
5. **Riders climb down** one after another. Jumps over 1.5 m: 42 to 90 before, now 0 to 4 (the wounded being laid down, about 2 m).
6. **Memory:** 1,672 bytes in 3,000 ticks on the country map (before 36 MB). `Earth.Changes` keeps the last 16,384 changes and one entry a square for older ones. Footprints are gathered by square.

Speed: 2.1 ms a tick with 3,000 bugs, 5.9 with 9,700 (worst 41 once, busy PC). That is more than before because more of them fight.

## Towns
- **Bugs build another works only when those they have hardly rested for a day and the goods are short;** the log says both numbers. Goods made no longer count as a full yard, and larders clear them. Day 10: 1 nursery, 1 turning place, 2 Hearths (before 3, 2 to 3, 4), about 510 bugs as before.
- **Every chamber has its own shape of earth** told as `Ground` happenings, lasting trails from the larder and its neighbour, trails drawn as worn earth (`GroundShape.Wear`, new in `View.cs`). A seam's shell hole used to be said at the wrong place: fixed.
- A bug could walk round a chamber for ever and choke a whole town: found and fixed.
- **One brook and one wood** for rules and picture; nothing grows where somebody builds (`Land.Brook`, `Wood`, `Clear`).
- **People** come down in coffins that stay. The dead are carried to their grave, the medic fetches a dressing and walks to the hurt (tested).
- **Guards** have sandbags, a lamp and a place each, and look about instead of aiming.
- **Works** wait for their scarcest input (`after` in `human_plan.json`). Beds go into houses, trench sets into posts. A machine idle for two days is shut and opened again when it could run; shut machines still stand there.
- Ticks over 10 ms in ten days: 3 to 21 (the same seed gave 3 and 21, so most of it is the busy PC).

## Checks
All 14 simulation tests pass three times running; they now run one after another, because two of them count the whole process's memory. Books right on every seed tried.

## For others
- `LiveRun.Dig` still heaps its own mound on each bug chamber. The household levels the site afterwards, so it doesn't show, but the two lines for bugs there can go.
- No model for `bug_burrow` (the earth is the picture) or for cocoons, broods and marks.

## Not done
- **Planning spikes:** the steward's belt planning still takes up to about 35 ms, two to five times in ten days. Not spread over ticks.
- Still often full, because needs are small: Tools, Nails, Boards, Shot. Moulting halls are still four by day 10, by the numbers in the log.
- Bugs still lose about 85% when they attack. The main fight is about three minutes; W2 wants 15.
- The battle's burrows are not yet the factory's town: that waits for both on one `World`.
- Felled woods vanish from the picture only when the view moves on. The gate scene, frames in flight and other picture findings were not mine.
