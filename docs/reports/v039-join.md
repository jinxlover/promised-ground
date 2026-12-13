# v0.3.9 join: the one crash check (issue 43)

All v0.3.9 tracks (issues 29 to 42) are on main at `ec2d9632`. The crash check found **no crash, no hang and no broken save**, so there are no fixes. It ran without a window: **nothing in v0.3.9 has been seen in play**, and nothing that draws has been run.

## How it was run
One check, two small wars: one played as the humans, one as the bugs against the computer's humans. About 4,900 ticks, 8 saves and loads, 3-minute cutoff.

| Run | Result |
|---|---|
| Broken on purpose (a throw in `StepChain`) | Failed, as it should |
| First real run | Passed in 19 s, but its log showed that several scenes never happened |
| Second real run, scenes set up properly | Passed in 19 s |

**It ran twice, not once.** In the first run nobody was carried, nobody crawled, no squad fell back and no nest gun was manned. The mistakes were in the check's own setup; no game code changed between the runs. The check is deleted.

## What ran without crashing
- A sergeant killed beside another squad (they joined). A sergeant and six men killed: a rout, and the hospital destroyed while they ran.
- A group joined, then split with Ctrl+number and K.
- Five men down, one crawling and killed while crawling; a man dragged by a medic; that helper killed; the hospital destroyed.
- A bunker manned when bugs came (first run only); a squad on the gun of a nest without a crew, and the nest destroyed.
- A move through bugs, a forced move into a bunker, a Hold-fire squad with bugs on it, a squad falling back by itself.
- A gun pit given Fire, Hold and Stop. A hurt battle tank mended at a depot, then destroyed.
- Ranks earned; wrecks standing, then cleared; men inside a wreck's block; a flank cut short by an order, and one with the sergeant killed.
- A nest stung while under an order; a charge; nests with their Psybugs killed.
- F12's thoughts read for every body every half second, the dead and the vehicles too (about 200,000 reads).
- Saved, loaded and run on: a flank out with a wreck standing, mid-rout, a man crawling, a man being dragged, a nest gun or a bunker manned, just after falling back, a hurt vehicle by the depot, and twice in the bugs' war. Each load had as many living bodies as the save.

## What it did not reach
Not failures: these never came up, so they are untested.
- **The stretcher.** Men were dragged, never carried by two.
- **Healing in the hospital yard**, saving during it, and waiting as a reserve. The squad was still running there.
- A squad going **back to the line** after falling back, or waiting near a lost spot.
- A squad fetching an **ammunition crate** by itself.
- A **sleeping nest woken** to defend its place.
- A limp, a healed squad with a medic, a vehicle destroyed on its way to the depot.
- **A save from v0.3.8 or older.** There is none on this PC.
- **Drawing, sound and the mouse:** the new motions, word plates, rings, icons and F12's box.

## For the owner to try first
1. Load a war saved in v0.3.8.
2. Let a man go down near a Medic team with a hospital standing, and watch the stretcher. Save and load while he is on it.
3. Let a squad rout to a hospital and heal there.
4. Open F12 in Spectate, tick Thoughts and point at things.

## Draft patch notes
**Squads**
- A squad that loses its sergeant joins one near by. With none near, the most senior man takes over. A broken squad runs to a hospital, heals and comes back.
- Squads fight through bugs that bar their way, then go on. Double right-click to run without stopping.
- A squad that had to fall back returns to its last order when it is calm.
- Hold fire: they shoot back when they or their neighbours are attacked, then go quiet again.
- Idle squads man empty bunkers, walls and Gun nests when bugs come near, and go for bugs they can see.
- Right-click a Gun nest without a crew and a rifle squad works its gun.
- Wrecks, rubble and big dead bugs are cover.
- A squad in a firefight may send half its men round the side. Never when told Hold.

**Soldiers**
- Every soldier has his own temper, and earns rank bars by living through fights.
- New moves: crawling, limping, flinching, diving from shells, jumping into trenches, vaulting banks. Walking and running are a little slower.
- Men duck between bursts, fire blind under heavy fire and lean round corners.
- Under fire, Wounded, Pinned, Broken and Routed show over selected squads.

**Medics**
- Only medics treat, drag and carry, and no more crowds round one wounded man. A man left alone bandages himself.
- New: the Medic team, with a stretcher. With no hospital bed free, the wounded heal beside the ship.

**Base**
- Shots stop at unfinished buildings once work has begun.
- Guns pick their own targets again after a shoot you ordered. Hold or Hold fire keeps them quiet.
- Damaged idle vehicles drive to a repair depot and back. Hold keeps one where it is.
- Squads low on ammunition fetch a crate themselves.
- Flares are out of the game for now.

**Bugs**
- Nests no longer stand idle: they join another nest, attack or go home.
- Playing the bugs: a nest under your order turns on who stings it, then goes on. Colonies defend themselves.

**Spectate**
- F12 works again. Tick Thoughts and point at anyone to see what they are doing and why.

## In this pull request
This report, and one comment in `BattleData.cs` put back over the numbers it describes (from the review of pull request 58). No behaviour changes. Release build: 0 errors, 18 warnings, as before.
