# v0.3.10 down (issue 79)

An aircraft is hurt, sets down, or is lost. Plan: `docs/v0310/20-aircraft-plan.md` section 7.2. File: `War/BattleSim.War.CraftDown.cs`.
**Nothing raises an aircraft yet** (the hangar track does), so the game plays as before. **Built and read, never run:** no test and no game run, as the rules say. First numbers only.

## What happens
| When | What |
|---|---|
| Hurt below `hurtHome` (60 %), in the air | An engine is out, it lets its load go, it turns for home ("Hit, going home"). A Sparrow has one engine: lit again, at half speed (`relit`) |
| A Billygoat or Lifter Mach 1 below `setDown` (30 %) | Comes down on the nearest level, dry ground with no building, wall, strip, lane, wreck, tree or other aircraft and nobody on it, within 160 m (`setDownReach`) ("Hit, setting down"). Nobody is lost. No such ground: it goes on home, and looks again when it is next hit after 5 s (`setDownAgain`), never at every hit |
| No health left, in the air | About one in three spirals in (`spirals`); the rest glide 4 m for each metre of height, toward the place with the fewest of ours and no building |
| It strikes | **Everybody aboard dies**, the ordinary way a man dies. Three patches of ground along its way are crushed and torn (one for a spiral), ours too. Then it is a wreck |
| No health left, standing on the ground | Those aboard get out beside it with 40 % of their health gone, never killed by it, and hold there. Then it is a wreck |
| The wreck | Burns for 60 s, burns whoever stands in it, is low cover as any wreck, is cleared by labourers or stripped by Chewer bugs as any wreck. What hung under it goes up 4 to 12 s later |

**The aircraft's slot is freed in the tick it strikes** (`FreeCraft`), so nothing is left pointing at it: squads, darts, bays, strip and men aboard are let go there.

## Chosen here
- **A hurt aircraft's load is let go unarmed:** it buries itself and doesn't go off. The plan asks for "on open ground, away from ours"; unarmed is safe anywhere and needs no search.
- The Records count the aircraft as a vehicle lost, and its crew as people lost to vehicles. Those who fly one destroyed on the ground are not counted as lost.
- A crash and a load going up are nobody's (`Nobodys`), as a Magazine's blast is: they wake a nest, but point at no man and earn nobody anything.

## For the tracks that come after
- **picture:** `CraftDoing.Falling` is set while it falls, with Yaw, Nose and Roll. **`Burning` is never set:** from the strike on it is a `WreckView` (`Sparrow`, `Billygoat`, `LifterMach1`; `Lies` 1 for one that spiralled in), with a Fire happening. `EnginesOut` is the black smoke.
- **hangar:** `EnginesOut` is never put back here: mending must set it to 0. A wreck gives back iron by the hangar's `makes` rows in `war.json` (`sparrow`, `billygoat`, `lifter_mach_1`): until they exist it gives none. One that set down in the field stands there with `Doing` Landed, and `CraftCame` is called.
- **strike:** what hangs goes up as `CraftBomb` or `CraftBigBomb` with its kg as the size, so `CraftBlast` should honour the size it is given. Set `Load` to `Crew` when the last pass is flown, or an empty aircraft goes up as a full one.
- **Rocket bug:** the plan's table by first, second and third dart (6.1) is yours. Here health alone decides; `CraftHurt` only ever puts engines out, never lights one again.
- **cover:** a Billygoat's own rockets don't go up with it: only `Load` does.

## Changed in shared files
`Battle/BattleSim.Fight.cs`, `War/BattleSim.War.Lych.cs`, `War/BattleSim.War.Mourner.cs`: the Magazine test is now `Nobodys`. `War/BattleSim.War.Shelter.cs`: an aircraft's wreck shelters by its own length. `Craft.cs`: the hook `CraftHurt` and a word. `CraftFly.cs`: a Sparrow's one engine.

## Numbers
`craft.json`: `engines` for each aircraft; under `craft`: `relit`, `setDown`, `setDownReach`, `setDownAgain`, `spirals`, `glideFast`, `glideSlow`, `fallMost`, `crashWide`, `wreckHot`, `outHurt`. Each has its settings line. `glide`, `cookLeast`, `cookMost`, `wreckBurns` and `ironBack` were the contract's.

## Every new array, and the line that clears it
| Array or field | Kept by what | Cleared by |
|---|---|---|
| `_cook` (16) | nothing: a place on the ground | `StepDown`: `q = default`, just before that load goes up. Full: the load doesn't go up |
| `CraftSlot.Fall`, `CraftSlot.LookAgain` | aircraft | `FreeCraft`: `_craft[k] = default` |

`DownClears` is not implemented: there is nothing for it to clear.

## Checked
Release build: 0 errors, 18 warnings, as on main. The number check names the same 266 old faults as main. `Dirtside.Tool save --faults` names the one old fault (`s_postsFull`). **Not run:** tests, the game, saving and loading with one falling, anything online.
**Cost a tick:** a look through 64 aircraft and 16 loads. One falling: a pass over the buildings.
