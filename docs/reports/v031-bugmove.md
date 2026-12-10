# v0.3.1 track: bugmove (plan 03, bugs that move like they want to live)

Branch `track/v031-bugmove` from `c13d6a56`, worktree `E:/Dirtside-data/wt/v031-bugmove`. Builds in Release, 0 errors, no new warnings. No tests written or run, the game was not run. Nothing downloaded.

## What the bugs do now
- **Faster, sharper.** New first speeds in `bodies.json` (plan A.2). Far out a household marches at its Glue bugs' pace; the Tunnel bug and kinds slower than `march.least` come on behind and catch up where they gather.
- **Dash, stop, swerve** (`Battle/BattleSim.Stride.cs`). Each bug has its own beat (from its Id). Near your side: short dashes leaning to alternate sides, a stop at the end of some, harder swerves under fire, stops under fire only in cover. Far from any enemy: a gentle weave, no stops. Rushing in and in a charge: a fast weave, no stops. Wild bugs run dead straight. Every movement routine has it: gathering, attacking, the run-in to a man (the last 6 m a straight lunge), Glue and Flame bugs, scouts.
- **Real misses.** Each bug promises where its next dash goes; a bolt in flight meets it there (`Meets`), and the search band widens across the bolt so a bug swerving into it is found.
- **Cover.** Each dash ends at the best of 4 picks: out of a known gun's sight, a crater, a trench lip, a wreck or a dead Tunnel/Shield bug, low Hive danger. Hit just now, it breaks away from the gun at 100/130/160 degrees.
- **The Hive's danger maps** (`War/BattleSim.War.Danger.cs`). Deaths, hits and our fire write them; a body carried home doubles the memory where it fell. Near map 90 s (pages, not saved), far map 30 min (saved). Bug way maps go round the far map's killing grounds.
- **Will** (per household): Press, Hold (cover, up to 25 s), Fall back (150 m, gather 30 s, come again 40 degrees round), Go home (the Hive takes it out of the attack). The person's nests press, hold and fall back but never go home by themselves (owner's Q4). Soak waves only hold. A charge ignores it all.
- **Label word:** "Holding", "Falling back" (pressing shows "Attacking").
- **Flanking.** An attack of 2+ nests closes from several sides (bearings by the far map), waits at hold points, and goes in together. A lone nest splits into two horns. Bugs go first for medics, engineers, launchers and men carrying something.
- **Memory.** A called-back attack makes the Hive want more there and come from another bearing; an attack's losses reach what it believes of the place. Plain-words thoughts in the debug log.
- **Smaller fixes:** a Psybug's death sends them to cover for those 4 s (no crawl in the open); no room at a man: they wait in cover beside him or circle to his open side; badly wounded bugs pull back to a free Medbug of their nest (or the nest's rear) and wait.
- **Charge switch-offs** (06 B.2, built here): no danger reads, plain way maps, no march cap, rush weave only, no holds, no will, no horns, no banks or slow walk, charged Move bites only what blocks it, sprayPace lifted.
- **Online:** the host logs frames sent, average and largest size once a minute (`NetHost`). No wire change.

## Files
- New: `Battle/BattleSim.Stride.cs` (contract stub filled), `War/BattleSim.War.Danger.cs`.
- Owned: `Battle/BattleSim.Bugs.cs`, `Houses.cs`, `Move.cs` (stall freeze), `Table.cs` (Meets), `Fires.cs`, `Flame.cs`, `War/BattleSim.War.cs` (way map key, lane drift, StepDanger, Settled resets the will), `WayMaps.cs`, `WayMaps.Extra.cs`, `HiveWar.cs`, `Hive.cs` (RallySpot), `src/Dirtside/Net/NetHost.cs`, `data/battle/bodies.json` (speeds).
- Guest hunks: `Battle/BattleSim.Fight.cs`: three one-liners (bug hit and blast: `HitDanger`; the Home deed: `CarriedDanger`).
- Contract files, appended blocks marked v031-bugmove: `Battle/State.cs` (`Body.Stride, Beat, HoldWhy, Lean`; `Household.WillFor, LostSec, WillSec, LegAt, Leg, ViaX, ViaZ, HoldSpent`), `War/HiveState.cs` (`HiveAttack.ClosedAt`). No View.cs, SideView.cs or WarView.cs change.

## Notes for the joiner and lead
- `bodies.json`: medbug appends `bug_chrism` after `bug_guard`; keep these speeds and add the comma.
- Hole (the 22% fold dodge) is gone: every small bug's dash end is that pick now.
- Clip rate check (section 4): fastest dash 7.4 x 1.45 = 10.7 m/s against the Blade bug's run clip (5.0 m/s, size 0.92 to 1.08): at most 2.33x, under the 2.4x cap. Others at most 1.8x. No gait change needed.
- Fixed in code, as the plan gives them (not data): hold point arrive 60 m, hold point refine 40 m, memory radius 300 m, shock cover within 12 m, hold-band cover within 40 m. (Horns, rally and leg limits, the wounded's numbers, the pick and cover weights moved to data in the review fixes.)
- Hive nests other than the attack's (defending, probes) hold but don't fall back (the Hive's Defend would resend them at once).
- Crash-check parts for the lead's one check: plan 03 section 6 (danger maps, wills, NextX/NextZ/DiedAt saved; near map not).

## Review fixes (after the reviewer's pass)
- **Dead carried again, scouts keep their place.** The fall-back line had swallowed the Porters' and bearers' `Burial` call and the scouts' skip into its comment (`Houses.cs` Ask). Both are back, before the fall-back line.
- **Falling back runs away, not at the guns.** While a fall back runs, the household's way map now leads to the rally point (leg 1) or the new side (leg 3), not to the attack aim (`War.cs` Ask).
- **Horns open over the whole stretch.** A lone household's bug heads for a point `front.close` metres further along its own horn, near enough to walk there itself, so the aim's way map no longer pulls it to the middle (`Houses.cs` Front).
- **Waiting beside a crowded man settles.** A bug waiting in cover keeps waiting while he is still crowded and within `crowd.back`, and keeps him in reach (`Bugs.cs` Fights, Sense).
- **A pushed stop ends** (`stride.yield`): it goes on to its next dash.
- **No swerve near tunnel mouths and doors:** a 4 m "narrow map" stamped once a second from open bug holes, burrow mouths and building door ports (`Danger.cs`).
- **Prey reads no live body:** who the others lean on is marked in the snapshot (`_leanOn`, in `StrideSnap`).
- **Numbers to data** (tactics.json `bugs`, with settings lines): `stride.oddReach, offWay, breakHurt`; `front.hornStretch, hornSpread`; `hurt.medbug, rear, cover, within, hold`; `cover.crater, lip, wreck, dip`; `will.rallyNear, rallyWait, roundLeast, roundMost, viaNear, viaWait`.
- Still as before: a Porter whose target is far from the household's map aim follows that map (older than this track).

## Needs the owner
- Nothing to download. On the two-PC online try, after a big attack, send the host's log line "Online: N frames sent in the last minute...".
