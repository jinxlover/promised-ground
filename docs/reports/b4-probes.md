# b4-probes: report

Track b4-probes (wave 2), item 10: the bugs probe before a big attack. Branch `track/b4-probes`, worktree `E:/Dirtside-data/wt/b4-probes`, cut from build4 0ad0ae5 (after the wave 1 join).
Reading used (the owner confirmed it): the bugs launch a big attack when they believe their force can beat the defences they have seen.

## Done
- **Sectors** (`War/BattleSim.War.HiveProbe.cs`): every two seconds the Hive groups what it has seen of us (our buildings it knows, squares where it saw men) into up to 32 sectors (`probe.sectorJoin` 400 m). Each sector keeps men, guns, trench/bank/fence pieces, fence posts, fresh sightings, its best target, and what its probes found. Nothing is allocated.
- **Probes:** while no offensive gathers, up to `probe.probes` (3) of its smallest free nests go out, each to a different sector, the most worth with the least fresh knowledge first (not again within `probe.again` 300 s). A probe waits `probe.edge` 450 m off, then hits. It is called back when it has lost `probeLoss` 35%, after `probeTime` 90 s of contact, when our seen men there rise by `reactMen` 10, or when nobody met it. With chance `probe.byTunnel` 0.3 it goes by tunnel (the tunnels track's `DigTunnel`; before "beneath" it comes up outside our reach), and is measured from when it is out of the hole.
- **What a probe brings back:** bugs lost per man of ours it saw against `expectLoss` 6, kept between `scaleLeast` 0.3 and `scaleMost` 4 (a place that bled it looks stronger, one that broke easily weaker); seconds until a shell fell on it and until more men came (the quicker one over `slowAfter` 30 s is "slow"); our men its bugs downed.
- **The offensive** (`NewAttack`, HiveWar.cs): need = `base` 100 + `perMan` 10 x men seen x what probes measured + `perGun` 120 x guns seen + `perLine` 30 x trench, bank and fence pieces seen. Confidence = 1 - e^-(recent probes + sightings). Probes count fully for `strikeWithin` 180 s, then fade over `remember` 600 s; fresh sightings add `sightWorth` 0.1 each, at most `sightMost` 0.5. It attacks only if its free strength >= need x (1.2 + 1.8 x (1 - confidence)): 3 times unprobed, 1.2 times well probed. It gathers that much before it goes. Weak spot: the best worth over need (and distance, as before), +`slowReact` 30% where the answer was slow.
- **Need sums in data:** HiveWar.cs's two need sums (new attack and "on to the next") use the same `Believed` sum from hive.json `probe`. Defend's sum is now `probe.defendBase` 60, `defendPerMan` 12, `defendMargin` 1.5 (the same values as before).
- **Fair:** the probes file reads only what bugs saw and felt: its known buildings, the seen squares, stings and shells on its own nests, our men its bugs downed. Never our squads, bodies or buildings as they are. Every probe, retarget and call-back is an order through the Seat (`Decide`), or a tunnel decision that waits the same way.
- **F12 thoughts** say it plainly: "Probe 2: 120 bugs go to test the depot to the east. It believes it needs 900 there but is unsure (10%)", "Probe 2 at the depot comes back (lost 35%): lost 42 of 120, 3 of theirs fell, guns answered in 25 s. Now it believes it needs 1100 there and is 67% sure", "Believes the depot needs 900; it is unsure (10%), so it wants 2600 and has 2100: it probes first", "Attack 3: it believes the depot needs 900; it has 2100 and is sure enough (88%, so it wants 1300): attacking".

## Files outside my list (smallest changes)
- `War/Build4State.cs`: the `Sector` struct (C0 marked it as this track's) gained Fresh, Best, HasBest, Wheels, Worth, Answer, Answered, Recent, RecentAt.
- `War/Build4Data.cs`: `ProbeData` gained the new numbers below. `data/battle/settings.json`: 16 lines for them.
- No joint file changed.

## New numbers (hive.json `probe`, each with a settings line)
again 300, edge 450, remember 600, sightWorth 0.1, sightMost 0.5, slowAfter 30, menWithin 400, gunsWithin 900, linesWithin 400, byTunnel 0.3, scaleLeast 0.3, scaleMost 4, defendBase 60, defendPerMan 12, defendMargin 1.5.

## Checks (tests/Dirtside.Sim.Tests/B4ProbeTests.cs), each seen failing once
- `AnUnprobedHiveWaitsAndProbesMakeItSureEnoughToAttack`: with twice the strength it believes a depot needs, an unprobed Hive doesn't attack; a probe's order waits in the Seat; each probe raises confidence; after two it attacks. Broken three ways: no doubt margin (it attacked at 10% sure), probes adding no confidence, the probe's order skipping the Seat.
- `WhatItBelievesComesOnlyFromWhatItSaw`: our squads standing unseen add nothing to what it believes; seen, they do; the probes file names nothing that holds our side as it truly is. Broken by counting our squads directly.
- Also run once: `SaveTests.EverythingIsSavedOrMarked` and the settings-lines check. The solution builds with no new warnings. The game was never run.

## Lines for b4-docs (HOW TO PLAY / BUILD4_TRY)
- "Before a big attack the bugs send small groups to test your lines. Beat them off fast with guns and fresh men, and the bugs believe you are strong there. Answer slowly, and that is where the big attack comes."

## Please try this in the game
1. Start a war and hold a trench line with guns behind it. Watch F12 thoughts: two or three small probes on different sides before any big attack.
2. Answer one probe quickly with mortars and more men, let another sit unanswered. Does the big attack go for the slow side?
3. Read the F12 lines: does "it believes it needs N, has M, is X% sure" make sense next to what you see?
4. Say if attacks now come too seldom or too soon: `probe.rMax` (3) and `probe.rMin` (1.2) set how sure it must be.

## Questions for the owner
- Fresh sightings: the plan gave each fresh sighting half a probe's worth, which let a well-watched place reach high confidence without any probe. I gave each 0.1, at most 0.5 together, so probes stay what makes it sure. Settings `probe.sightWorth`, `probe.sightMost`.
- "Strikes within 180 s of the newest probe": read as probes counting fully for 180 s, then fading over 10 minutes, so a late offensive needs new probes.
- Our men a probe downed are shared out among the probes in contact at the time (the Hive learns kills only as a total). It only colours the thoughts.
- Probes use the smallest free nest and also go out between offensives (while it rests), so its knowledge is fresh when the rest ends.

## Status
- [x] Sectors, probes, confidence gate, weak spot, need sums in data, F12 thoughts
- [x] Checks, each seen failing once
- [x] Report

## Review (wave 2 review, 5 December 2026)
- **Fixed, serious:** Defend's moved need sum had swallowed the next statement into a `//` comment, so nests already defending were never counted or sent on. Each think it pulled more free nests out until most of the Hive was "defending" any threat. Now a `/* */` comment. New check `DefendersAlreadyOutAreCounted` (seen failing with the bug back: 1 nest became 4).
- **Fixed, owner's words:** fresh sightings alone made an unprobed place up to 39% sure, so it wanted 2.3 times, not the owner's "three times". Sightings now only sharpen a place its probes have been to lately; never probed is 0% sure (rMax). The `probe.sightWorth` settings line says so.
- Checked and fine: no per-tick allocation (strings only when it speaks), every probe, aim and call-back goes through `Decide` (the Seat), fair reads only (its known buildings, seen squares, stings and shells on its own nests), new state saved (plain fields), all numbers in hive.json with settings lines, no old/new switch.
- Left as is (noted): probes take the smallest free nest without honouring `hive.keep` (at most `probe.probes` 3 small nests); a sector forgotten when nothing is known there loses what its probes measured.
- Run once: the three B4ProbeTests pass. The game was not run.
