# v0311-spectate: the Spectate battle as a fortress of today

Branch `upstairs/v0311-spectate`. **The game was not run and nobody has seen this yet.** Checked with a throwaway console program outside the repo (`E:/Dirtside-data/v0311-prep/spectate`) that loads the rules only and runs the battle.
Full build: 0 errors, the 18 old warnings.

## What was wrong
The line was v0.1.5's two trenches and gun pits. What it built during the battle (wire, two bunkers, a third trench) was never finished in 12 minutes: the script ordered it under fire. Bugs heaped up to 4,400 living bodies.

## What it is now (`data/spectate.json`, `fort`)
- **Stands whole from the first picture:** a wall 440 m wide (the middle plain, both sides plated), 3 gates, 6 gun towers, 4 plated bunkers, 10 gun nests, 4 sky guns, 4 spotlights, 4 belts of mines, 2 lines of tank traps that leave a lane before each gate, 4 of wire, 4 earth banks,
  3 repair depots, a goods yard, a magazine, a hospital, a muster hall, and the ship's mast of Age 3. Laid by the rules' own ways, so a wall has its ditch, step and cribs. 12 howitzers, 12 mortars, 4 howitzer tanks, the airstrip and everything that flies are as before.
- **Laid out with a reason:** two short trenches stand out before the wall, so that whoever comes at the middle is shot at from three sides. Men on the step and in the towers shoot over the wall. Nests behind the gates and at both ends for whoever gets through.
- **Squads carry special weapons:** marksmen, burners, launchers, second machine guns, smoke tins. Two Medic teams, four Engineer teams and eight labourers live in the fortress.
- **Ox tanks** drive out by the gates in file at second 2, hold, come in to be mended, and go out again.
- **The ship in orbit:** bombing run, shelling, weapon drop, ammunition drop, plug on bug holes: one order each, refused where a player's would be.
- **The bugs:** Pit bugs in the nests, two flights of Bomber bugs at a time, two Hill bugs side by side at the wall, Tunnel bugs that come up behind it and a nest that follows them through. Medbugs and the Rocket bug as before.
- **Broken and mended:** a fallen part is cleared by labourers, then ordered again with a player's Build order once no bug is near. Two teams are sent to a breach first. Dead gun crews are called again. New squads, Engineers and medics come from the muster hall.
- **A lull** comes under 290 riflemen (was 130), 130 s at the longest, so there is time to mend.

## Why it doesn't cost more
| Living bodies at minute | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| v0.3.10 | 2478 | 2677 | 3182 | 2627 | 3301 | 3972 | 4358 | 3836 | 4073 | 3469 |
| v0.3.10, another run | 2496 | 2861 | 3326 | 2908 | 3654 | 4091 | 4596 | | | |
| now | 2276 | 2492 | 2787 | 2733 | 2762 | 3047 | 2980 | 2890 | 3023 | 3127 |

At its most 3,233 in 20 minutes (v0.3.10: 4,596 in 7). Bodies drawn, the dead too: 3,300 to 4,200 (v0.3.10: up to 6,700). At minute 4 it lies between the two old runs, else under both.

- `goesOn.livingMost` (3,100): the script puts down no wave or nest that would bring both sides together over it. The first waves are smaller.
- **Buildings:** 131 stand at the start (72 before). With outlines, ruins and piles 168 places after 20 minutes; a place whose ruin has faded is used again. They stand still and are drawn from models already loaded; the wall is 120 cribs.
- Nothing grows: crates of each kind at most two, nests by `most`, fallen places used again.

## Found on the way: rules that were wrong near any wall, in every war
- **Long stalls at gates** (`Battle/Footing.Ways.cs`). Each swing of a gate threw away the table of ways round corners near it, and it was made anew on the tick that asked first: 14 ms each, up to 190 corners. Now 3 ms with the same answers (a battle of 4 minutes came out the same to the last body), without
  10 KB of garbage a tick, and a gate that swings no longer throws it away.
- **A shut gate was no way through** for whoever stood near it: they pressed against the wall beside it. Now the way leads to the gate, as it always did from far away, and it opens. **This is also how bugs near a wall find its gates.**
- **A breach was not closed** when a tower stood in the middle of that length of wall: Engineers always worked at its middle, inside the tower (`War/BattleSim.War.Stretches.cs`, `MendMetre`). Now they stand behind the hole.

| Rules only, ms a tick (the PC was busy with other work) | mean | 99 of 100 under | ticks over 25 ms |
|---|---|---|---|
| v0.3.10, first 6 minutes | 4.4 | 11.2 | 3 of 6,000 |
| fortress, before these mends, first 6 minutes | 5.1 | 22.4 | 45 of 6,000 |
| fortress now, 20 minutes | 5.0 | 13.7 | 14 of 22,800 |

## Measured over 20 minutes of battle
No exception; every part asked for was placed; every call and nest came. Two lulls; the magazine, a repair depot and mines fell and were built again. The wall was breached once in the last run (second 1180, closed 15 s later), in the run before at second 560 (closed in 40 s), in earlier ones at 470 to 525:
**when it happens differs from run to run.** At the end 545 men held the line.

## Open
- **Fewer bugs than before are alive at once:** about 2,500 where 2,900 to 4,000 stood. The first four waves are smaller (8, 6, 4, 4 nests; were 10, 10, 6, 6), as the Hill bugs and Bomber bugs come on top, and `livingMost` holds the later ones back. That keeps the rule "no more living than now at any time"; it is not the cure for the lag.
  For the old crowds: raise `goesOn.livingMost` (4,000) and the nests in `waves`. The lead's or the owner's to decide.
- **Only a run of the game shows:** the opening view (worked out on paper: the wall with gates and four towers across the lower third, the first wave above it), and what four spotlights with their beams cost the card. If it is too much: `fort.parts`, `spotlight`.
- An Ox may stand wedged beside a gate for a while; it is told its way again every 24 s.
- Bugs that slip round the ends reach the land behind the guns: 50 to 100 at a time.
- The rules cost about half a millisecond a tick more than before in the first minutes (beside the picture, 20 times a second).

## Shared files touched
`src/Dirtside.Sim/Battle/Footing.Ways.cs` and `src/Dirtside.Sim/War/BattleSim.War.Stretches.cs` (above). Nothing on the wire, nothing saved, no settings lines: all numbers are in `data/spectate.json`.

## For DEV_NOTES
- **Spectate's fortress:** rules in `War/BattleSim.War.SpectateFort.cs` (laid, kept up, sallies) and `...SpectateScenes.cs` (orbit, special nests), words in `SpectateFort.cs`. A new building is one line in `fort.parts`.
- **Laying a wall at once:** place the line unfinished, call `WallPlaced`, finish gates and towers on it, then `Built = 1`, `Lay`, `Finish`, then `FormPieces`. The other way round the ditch and step run through the gates.
- **Two vehicles side by side wedge in a gate.** Send them in file, by a point before and one behind it, and only with no bug within 22 m, or it is shut.
- Engineers take every outline in reach before they mend: a breach needs an order (`Mend` with the wall's number).
- **Sky guns are blind at night** but for the ship's mast (`MastSpots`).
- A flight raised by a script needs its first stones (`Load`) and a place of the Hive (`PlaceOf` 0), or it never drops or reloads.
- A Hill bug reaches a manned wall only as one of two, put down some 160 m out.
- Anything but a gate's leaves that stands or falls near a wall throws away the corner tables of up to nine squares of 128 m (`Footing.Stand`).
- Men on a wall's step are in the way of whoever walks along it: lead a team to the gate, then out (`SceneOut`).
- To time the rules: a console program named `Dirtside.Tests` sees their internals; `_clock` and `_warClock` hold the time of each part.
