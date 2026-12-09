# v0.1.5 track: Spectate battle

Branch `track/v015-spectate` (from `showcase/rt-v014`). Worktree `E:\Dirtside-data\wt\v015-spectate`. Commits 7e84da3, 935b38f, 2d8fa60, 3f3560d, 9307477, 3f0cf0a and the fourth-pass commit.

## What it is
Main menu: **Spectate battle**, under New Game. One fixed battle from one file, `data/spectate.json`, the same every time. Nobody plays it.
- A small war planet, seed 8. A dug front trench (440 m, 40 squads) and a second one 45 m behind (280 m, 14 squads): 594 soldiers.
- 12 howitzer pits and 12 mortar pits behind, full of shells. 6 Ox tanks just behind the line, 4 howitzer tanks further back.
- 8 waves of bug nests (7,500 bugs in all, some fire nests with Flame bugs), put down in front and sent at the line from 1 s to 510 s. The first two (1,250 each) start close (150 m and 250 m), so the bugs reach the trench in the first minutes.
- Every 20 s the pits and howitzer tanks fire at the thickest bugs in reach. At 330 s the Ox tanks drive 70 m out.
- The watcher sees every bug, at night too (no fog: nobody plays here).
- It starts at dusk, is night by about 90 s and stays night past the last wave (a longer day than a war has, for this battle only: dark until about 11 minutes, dawn after 12). Endless ammunition and no panic (switches in the file). Tanks' shells topped up every 30 s.
- All of it is first numbers in the file; change freely.

## While watching
Normal camera controls; Home goes back behind the line. Top bar: clock, People (and Down) and Bugs alive as the rules count them, frame rate, Pause and speeds 0.25x to 4x, Menu.
**Restart** under the top bar: the same battle from its start. No selection, orders, build bar, panels, F12, saving or quick load.

## How "no orders" holds
- The battle is made only with the parts that show (what is known of the land, the signs when zoomed out); none that command, build or cheat.
- In the rules the spectate battle has its own door: only its own script's orders and cheats get in; orders, cheats and changed numbers from outside are refused.

## Code
- Rules: `src/Dirtside.Sim/Spectate.cs` (the file's shape, checks, Make), `War/BattleSim.War.Spectate.cs` (layout and script). `BattleSim.Step` runs the script first;
  `BattleSim.Door` now stands behind the script's door in a spectate battle (its `Save/Marks.cs` line became an attribute). View.cs not changed.
- Window: `PlayMenu` button, `PlaySetup.Spectate`, `PlayApp` (Make, parts, camera start, Home, speeds, bar, Restart, no ending panel, no save keys), `SavesApp.CanSave`.

## Review fixes (second pass)
- Fog was on, so at night waves showed only within ~140 m and the Bugs count was bugs seen: the battle now shows everything, and the counts come from the battle's tally.
- Problem and crash reports from it now replay as the spectate battle: the recording has a `spectate` line; on playback the script gives its own orders and only the checks are played. The report's first lines say "Spectate battle".
- Barrage retry (3 s), strip width (40 m) and counting square (25 m) moved into `data/spectate.json`.
- The check that could never fail is gone: now two battles made from the same setup start the same, and a new check plays a recording back.

## Third pass: the trench fight happens
Before, no bug ever reached the trench (the waves broke at ~70 m, none of ours died). Only the waves in `data/spectate.json` changed (no game rules, no war.json, no script code):
the first two waves are 10 nests each, put down 150 m and 250 m out; later waves come from 320 to 380 m, 6 to 8 nests.
(Third-pass numbers corrected in the fourth pass below.)

## Fourth pass: review fixes
- The barrage check counted every blast out front, including tank and rocket bursts and bugs bursting as they die, so it couldn't fail when the barrage missed. It now counts only the pits' and howitzer tanks' shells (not the Ox's), and the mortars on their own.
- The "men die" limit was 20, which the old waves nearly reached. Now 60; and "bugs in the trench" now means 20 or more at once, not 5.
- The 65 s smoke picture would have shown one or two bugs. Only a few bugs reach the trench from about 55 s; the real fight starts at about 116 s, after the second wave. The picture is now at 125 s.
- Night ended at about 9 minutes, before the last two waves were done. The day is longer for this battle only (`planet.look.day.length` 2600, start 0.84 in `data/spectate.json`): night 0.53 at 90 s, 0.74 at 150 s, full from about 4 to 9 minutes, 0.92 at 600 s, 0.61 at 720 s.
- Rules-only run now: a few bugs in the trench from 55 s, 20+ from 116 s, 56 at most in 150 s; 163 of 740 of ours dead or down by 150 s; Ox 85 shells, howitzer tanks 48; barrage 213 of 367 shells among bugs (mortars 99 of 169).
- A 12-minute probe (not kept): bugs in the trench off and on until about 4 minutes, then the line is slowly overrun: 401 of ours able at 300 s, 210 at 600 s, 146 at 720 s, with 600 to 950 bugs in the trench from 570 s. It does not hold; whether it should is the owner's call (the waves are in the file).

## Checks run (crash checks only, no card, game not run)
- `Dirtside.Sim.Tests.V015SpectateTests` 5/5 pass (TheBugsReachTheTrenchAndTheLineFightsForIt: 20+ bugs at once in the front trench, 60+ of ours fall, both tank kinds fire, half the barrage shells and half the mortar shells out front among bugs, night by 150 s. Fourth pass: with the old waves each of trench, men, barrage and mortar assertions seen failing on its own (0 in the trench, 1 lost, 135 of 352 barrage, 63 of 168 mortar); third pass: also failing with no tanks): file loads and its numbers exist; it builds and steps 90 s (waves come, 350+ shells burst, night falls, 393 of 594 men in the trench at 30 s, no NaN); made again it is the same; nothing from outside gets in.
- `Dirtside.Tests.V015SpectateTests` 3/3 pass: no commanding part in a spectate battle; a spectate setup makes the staged battle, twice the same; its recording plays back as a spectate battle with the script's orders let through.
- Each seen failing once with the code broken on purpose, then restored (second pass: fog left on; the `spectate` line not read; the script's orders turned away on playback).
- Second pass also: `Dirtside.Tests.TapeTests` pass.
- Also passed: CheatTests, TapeTests, V011/V012/V013TextTests, V012CrashTests, SaveTests.EverythingIsSavedOrMarked.
- `SaveTests.TheSameWarGoesOnAfterLoading` and `AWarThatGoesOnWhileItIsWrittenIsSavedAsItWas` fail ("no such moment"); they fail the same on the untouched base code.

## Not proven (only the game can show it)
How it looks and runs: frame rate with ~740 men and up to ~3,800 bugs alive at once late on, at night with ray tracing; how the trench fight looks (in the rules it starts at about 116 s). The Restart button itself.

## For the owner to run
`python tools/run.py --gpu --max 20 -- src/Dirtside/bin/Release/net10.0/Dirtside.exe --play-smoke E:/Dirtside-data/out/spectate-smoke --script tools/spectate.smoke.txt`
Starts it from the menu, takes pictures at 2, 25, 125 (the trench fight), 170 (close and wide), 335 s and after Restart, and logs frame times for each stretch. Please also say whether the trench fight reads well, and try Ctrl+F12 once while watching.
