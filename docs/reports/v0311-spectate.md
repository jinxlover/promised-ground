# v0311-spectate: the Spectate battle as a fortress of today

Branch `upstairs/v0311-spectate`. **The game was not run and nobody has seen this yet.** Checked with a throwaway console program outside the repo (`E:/Dirtside-data/v0311-prep/spectate`) that loads the rules only and runs the battle.
A second agent checked it and mended what the part **Checked** names; the numbers below are from after that (`E:/Dirtside-data/v0311-prep/spectate-check`).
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
- **The bugs:** Pit bugs in the nests, two flights of Bomber bugs at a time, three Hill bugs side by side at the wall, from the left and the right in turn (every 200 s), Tunnel bugs that come up behind it and a nest that follows them through. Medbugs and the Rocket bug as before.
- **Broken and mended:** a fallen part is cleared by labourers, then ordered again with a player's Build order once no bug is near. Two teams are sent to a breach first. Dead gun crews are called again. New squads, Engineers and medics come from the muster hall.
- **A lull** comes under 290 riflemen (was 130), 130 s at the longest, so there is time to mend.

## How many live, and what it costs
| Living bodies at minute | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| v0.3.10 | 2478 | 2677 | 3182 | 2627 | 3301 | 3972 | 4358 | 3836 | 4073 | 3469 |
| v0.3.10, another run | 2496 | 2861 | 3326 | 2908 | 3654 | 4091 | 4596 | 4125 | 4548 | 3894 |
| now | 2404 | 2843 | 3265 | 2782 | 3418 | 3353 | 3471 | 3383 | 3384 | 2971 |
| now, another run | 2423 | 2858 | 3252 | 2645 | 3483 | 3263 | 3465 | 3465 | 3235 | 3347 |

As many as before in the first five minutes and after minute 10 (v0.3.10: 3,000 to 3,700), fewer from minute 6 to 10, when the old line was lost and bugs heaped up before it. At its most 3,593 in 20 minutes (v0.3.10: 4,596).
Of men there stand more than before from the first minute on (689 at minute 1; 620 before). Bodies drawn, the dead too: up to about 5,500 (v0.3.10: up to 7,000).

- `goesOn.livingMost` (3,500): the script puts down no wave or nest that would bring both sides together over it; squads and crews that are made come on top. A wave with less room has fewer nests, spread over the whole width.
- **Buildings:** 129 stand at the start (72 before). With outlines, ruins and piles about 155 places after 20 minutes (v0.3.10: 93 after 17); a place whose ruin has faded is used again. They stand still and are drawn from models already loaded; the wall is 120 cribs.
- Nothing grows: crates of each kind at most two, nests by `most`, fallen places used again.

## Found on the way: rules that were wrong near any wall, in every war
- **Long stalls at gates** (`Battle/Footing.Ways.cs`). Each swing of a gate threw away the table of ways round corners near it, and it was made anew on the tick that asked first: 14 ms each, up to 190 corners. Now 3 ms with the same answers (a battle of 4 minutes came out the same to the last body), without
  10 KB of garbage a tick, and a gate that swings no longer throws it away.
- **A shut gate was no way through** for whoever stood near it: they pressed against the wall beside it. Now the way leads to the gate, as it always did from far away, and it opens. Only people walk by these ways; the fighting bugs go by the war's map, which always led to the gates. A gate sealed with resin counts as a way too, as it always did from afar: men may wait at it until Engineers clean it.
- **A breach was not closed** when a tower stood in the middle of that length of wall: Engineers always worked at its middle, inside the tower (`War/BattleSim.War.Stretches.cs`, `MendMetre`). Now they stand behind the hole, each team in rows of its own: on the same spots they pushed each other into it, and the last piece never stood again.
- **A tank caught at a wall stood there for good** (`War/BattleSim.War.Drive.cs`, every war, everything on tracks). Its driver means to back off after 3 seconds and never did: the test of its turning circle, which tracks don't have, ended it at once. Now it backs straight off, or goes straight on with no room behind, then pivots.
  And one turning beside a wall's end could slip over it: its box was only tested at its corners and middles, 3.8 m apart, and a wall is 1.2 m thick.

| Rules only, ms a tick (the PC was busy with other work) | mean | 99 of 100 under | ticks over 25 ms |
|---|---|---|---|
| v0.3.10, first 6 minutes | 4.4 | 11.2 | 3 of 6,000 |
| fortress, before these mends, first 6 minutes | 5.1 | 22.4 | 45 of 6,000 |
| fortress now, 20 minutes, three runs | 5.1 to 5.4 | 14.1 to 14.8 | 5 to 18 of 22,800 |

## Measured over 20 minutes of battle
No exception; every part asked for was placed; every call and nest came. Five runs with nearly these numbers: the wall was breached one to three times in each (2 to 11 pieces of it) and closed again within 5 to 75 s, with one or two lulls of 50 to 130 s; the magazine and mines fell and were laid again. At the end 530 to 610 men held the line.
**When a breach happens differs from run to run:** the first came between second 615 and 1060 (with one nest more in the second wave: at 150, twice). No Ox stood in one place longer than 180 s; they are told to hold for 130.

## Checked (second agent)
- **Three or more of the six Ox tanks stood wedged from the third minute to the end,** not "for a while". Cause and mend above.
- **Fewer bugs than v0.3.10 were alive** (livingMost 3,100, small first waves), and fewer men in the first minutes. Put back to the old numbers; the wall is breached more often for it.
- **A wave that met the limit came from the left side only.** It is spread over the whole width now.
- **The last piece of a breach stayed open for ten minutes and more** (above). Seen in three runs, not in those since.
- **The wall was breached once in 20 minutes, or never.** Hill bugs now come three together, every 200 s.
- **The new table of corners looked through deep water** on ground with nothing built on it; it stops there again, as before. Read, not seen: this battle has no river.

## Open
- **Only a run of the game shows:** the opening view (worked out on paper: the wall with gates and four towers across the lower third, the first wave above it), and what four spotlights with their beams cost the card. If it is too much: `fort.parts`, `spotlight`.
- Bugs that slip round the ends reach the land behind the guns: 50 to 100 at a time.
- The rules cost about half a millisecond a tick more than before in the first minutes (beside the picture, 20 times a second).
- Mines before the wall are mostly used up after about 14 minutes and laid again only where it is calm for long enough.
- Trucks (wheels) have a like fault, by reading, when they try to back off something; left as it is, as they have another way round it.
- The frame rate, the spotlights' cost and the cost of drawing 57 more buildings were not measured.

## Shared files touched
`src/Dirtside.Sim/Battle/Footing.Ways.cs`, `src/Dirtside.Sim/War/BattleSim.War.Stretches.cs` and `src/Dirtside.Sim/War/BattleSim.War.Drive.cs` (above): they count in every war. Nothing on the wire, nothing saved, no settings lines: all numbers are in `data/spectate.json`.

## For DEV_NOTES
- **Spectate's fortress:** rules in `War/BattleSim.War.SpectateFort.cs` (laid, kept up, sallies) and `...SpectateScenes.cs` (orbit, special nests), words in `SpectateFort.cs`. A new building is one line in `fort.parts`.
- **Laying a wall at once:** place the line unfinished, call `WallPlaced`, finish gates and towers on it, then `Built = 1`, `Lay`, `Finish`, then `FormPieces`. The other way round the ditch and step run through the gates.
- **Two vehicles side by side wedge in a gate.** Send them in file, by a point before and one behind it, and only with no bug within 22 m, or it is shut.
- Engineers take every outline in reach before they mend: a breach needs an order (`Mend` with the wall's number).
- **Sky guns are blind at night** but for the ship's mast (`MastSpots`).
- A flight raised by a script needs its first stones (`Load`) and a place of the Hive (`PlaceOf` 0), or it never drops or reloads.
- A Hill bug reaches a manned wall only as one of two or three, put down some 160 m out.
- **Watch single vehicles and single wall pieces over the whole run,** not counts: a battle looks alive in its numbers while half the tanks stand wedged. `_drive[t]` (Tries, Turn, Says) and `DriveBlocked` a step ahead and behind say why.
- `DriveKind.Wheels` false: a turning circle of 0. A test against it is true at once.
- A crib stands again only with nobody in its box: whoever mends it must stand clear of it.
- Anything but a gate's leaves that stands or falls near a wall throws away the corner tables of up to nine squares of 128 m (`Footing.Stand`).
- Men on a wall's step are in the way of whoever walks along it: lead a team to the gate, then out (`SceneOut`).
- To time the rules: a console program named `Dirtside.Tests` sees their internals; `_clock` and `_warClock` hold the time of each part.
