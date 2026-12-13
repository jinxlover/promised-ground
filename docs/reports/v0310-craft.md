# v0.3.10 craft (issue 75)

The aircraft in the rules: the list of 64, how one moves, its health, going home and why, and the men aboard. Plan: `docs/v0310/20-aircraft-plan.md` sections 2, 7.1 and 7.4.
**Nothing raises an aircraft yet** (the hangar track does), so the game plays as before. **The flight code has been built and read, never run:** no test and no game run, as the rules say. Its numbers are first numbers.

Files: `War/BattleSim.War.Craft.cs` (raise, hurt, home, passengers, view, orders) and `War/BattleSim.War.CraftFly.cs` (movement).

## What the next tracks call
All on the one thread of `StepWar`. `k` is a place in `_craft`.

| Call | What it does |
|---|---|
| `RaiseCraft(kind, x, z, yaw, hangar, bay, strip)` | A whole new one stands there; -1 when `craft.most` are out |
| `TaxiCraft`, `RollCraft` | Over the ground; a run from where it stands. `RollCraft` says false if the run is too short for what it carries. The caller holds the strip (`StripSlot.Rolls`); it is let go at lift-off |
| `SendCraft`, `CircleCraft`, `HoverCraft`, `LandCraft` | In the air. `SendCraft` lifts off one that needs no run. A Sparrow told to hover circles |
| `HomeCraft(k, why)` | It goes home and says why (`CraftWord`). Whoever keeps it busy looks at `CraftSlot.Home` and lets go |
| `HurtCraft(k, damage)` | Below `craft.hurtHome` of its health, in the air, it goes home. At 0 it is lost the next tick |
| `BoardCraft(i, k, seat)`, `AlightCraft(i, x, z)`, `AboardCraft(number, out down)` | Men in, out, and counted. `BoardCraft` asks only whether he can; who and how many is the caller's |
| `SoundRun(strip, out from, out to)` | The longest run of laid, whole pieces |

`CraftDoing.Attacking` and `Ropes` are set by the tracks that use them; the flight step leaves them alone while the aircraft circles or hangs.

**Hooks left empty**, declared at the end of `Craft.cs`, each for one track: `CraftLost` (down), `CraftCame`, `CraftMayLand`, `CraftPad`, `CraftFixLoad` (hangar), `CraftKeepUp` (asks), `CraftMoveCircle` (cover), `CraftMoveRoute` (lift), `CraftMedicsOut` (medics' lifter).

## How it moves
- **Heights are asked of `Footing.Drawn`, never `Walk` or `Top`.** Those make ground pages wherever they are asked, and an aircraft asks 400 m ahead.
- Five times a second it looks along its way every 25 m, and at buildings 6 m or taller beside that line. Four levels 5 m apart keep aircraft from meeting on the way.
- A Sparrow lands toward the home end of the longest sound run, and goes round again if it is off the line near the ground. If the strip is cut or busy it circles and says so. It lets the strip go each time it goes round, so one that can't come in never keeps the others out.
- **A strip needs about 1,060 m of map before one of its ends** for a Sparrow to line up (`LeastWayIn`, from its speed and turn). It comes in toward the home end if it can, else from the other side; if neither end has the room it circles and says "Too near the edge". **For strip and hangar:** such a strip should be refused when it is drawn.
- A Billygoat or Lifter Mach 1 without a hangar comes down beside the ship.
- A broken piece under the wheels hurts it by its speed.
- A burst on the ground hurts aircraft standing near it (`BlastCraft`), ours and theirs alike.
- **Until `down` is in, a lost aircraft is gone at once, and everybody aboard dies.** They leave no bodies on the ground.

## Passengers: what was read and changed
Every use of `Riding`, `Where`, `Truck` and `Within` in the rules was read, about 150 of `Riding` alone. **It is not worse than the plan says.** A man aboard has `Riding`, `Where` 7, `Within` the aircraft's Number, `Carrier` -1; his squad has `InCraft` and no `Truck`. Nearly every use means "leave this man alone", which is right in the air. Changed:

| Where | Why |
|---|---|
| `BattleSim.Men.cs` (two places) | `Riding` looked up his truck: he now moves with the aircraft (`FliesAlong`). Off an aircraft by any way clears `Where` and `Within` |
| `BattleSim.Fight.cs`, `Kill` | Died aboard: out of it, no body left, and no blood or cry on the ground below |
| `BattleSim.Fight.cs`, `Blast` | Calls `BlastCraft` |
| `BattleSim.Table.cs` | `Inside` is true for him too; his feet are on the aircraft's floor (`FootAboard`), not asked of `Walk`, which would make ground pages all along the flight |
| `BattleSim.Debug.cs` | Looked up `Carrier` -1: would have crashed the F12 text |
| `BattleSim.Cheats.cs`, `Stand` | Put somewhere else, he is off the aircraft |
| `BattleSim.Orders.cs`, `Doing` | The squad's word is "Riding" |
| `BattleSim.Squads.cs`, `ThinkSquad` | A squad wholly aboard plans nothing on the ground |
| `BattleSim.War.Crews.cs`, `PopUsed` | Those who fly our aircraft count against the homes |

**`Squad.Carried`** (`State.cs`): on a truck or in an aircraft. It took the place of the `Truck` test where that meant "on foot, so it may be given something to do": `Detach`, `FootBase`, `SelfCare`, `Signs`, `Squads`, `Build` (350), `Chain`, `Crates`, `Defend`, `DigIn`, `Drill`, `FootCrews`, `Haul`, `HumanArmy`, `HumanCalls`, `Intent`, `Raid`, `Rescue`, `Sergeant`, `Spectate`, `StepOut`. Tests that go on to use the truck are as they were.

**Left for strike:** two `Truck` tests in `Overhead.cs` (133, who sees the place of a call; 432, who may carry the kit), because that file is strike's.
**Left for lift and the medics' lifter:** an order given to a squad in the air is kept and carried out when it is out. A squad keeps its old posts until whoever lets it out gives it new ones. A crate team of a squad that flies off is not handled: let the crate go (`Drop`) before it boards.

## Numbers
`craft.json`: for each aircraft `tall` and `long`; under `craft`, `landRoll`, `approach`, `push`, `hurtHome`, `engineLost`, `engineLeast`. Each has its settings line.

## Every new array, and the line that clears it
No new array. The new fields are in structs that are cleared whole:

| What | Kept by what | Cleared by |
|---|---|---|
| `CraftSlot` `Aim` to `Wait` (16 fields) | aircraft | `FreeCraft`: `_craft[k] = default` (`BattleSim.V0310.cs`), also called by `TakeCraft` before a slot is used again |
| `StripSlot.Rolls` (the contract's) | strip, holds an aircraft's Number | `LetStripGo` at lift-off, on stopping, when it must circle and when it is lost; `FreeCraft` |
| `Squad.InCraft` (the contract's) | squad | `AlightCraft`; `StepCraft` once a second when nobody is aboard; `FreeCraft`; the squad's own clearing in `BattleSim.V0310.cs` |
| `Body.Where`, `Within`, `Port`, `Riding` | body | `OffCraft`, from `AlightCraft`, `Kill`, `Stand`, and `FliesAlong` when the aircraft is gone |

A man aboard can't be detached or merged into another squad, so he never changes place in the list up there. `CraftClears` is not implemented: there is nothing for it to clear.

## Checked
Release build: 0 errors, 18 warnings, as on main. The number check names the same 266 old faults as main. `Dirtside.Tool save --faults` names the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading. **Not run:** tests, the game, saving and loading in the air, anything online.
**Cost a tick:** nothing with no aircraft out, but for a look through 64 places. One in the air: up to 17 heights and a pass over the buildings, five times a second.

## Online and the view (issue 102)
- **No stutter at a guest:** `RemoteWar.Fly` carries each aircraft part of the way every tick, from where it was last shown: place, Yaw, Nose and Roll.
- **What the bugs are shown:** nobody aboard (`ShowBodies` skips `WhereIs.Aircraft`), and none of `Load`, `Boxes`, `Medics`, `Wounded`, the task or `Why`. They do get `GunYaw` and `GunPitch`.
- **How far they see one:** `CraftOut` alone decides now (the second test in `NetHost` is gone). It still answers `WatchedAt`; the Rocket bug track (80) adds the distances.
- **What it was told to do:** `CraftView` has `Task` (`CraftTask`), `TaskX`, `TaskZ`, `TaskToX`, `TaskToZ`, `TaskReach`, `TaskGroup`, `Call`, `Ropes`, `GunYaw`, `GunPitch` and `Why`. `CraftWhy` and `BattleSim.CraftWord` are public. Protocol stays 9.

**For strike, cover, lift, medics' lifter and asks:** fill the same names in `CraftSlot` when you give an aircraft its task. The squad is kept + 1 (`TaskSquad1`), and `Call` is the call's `Serial`.
`NoTask` empties the task, `Call` and `Ropes`. It runs when the aircraft turns for home (`HomeCraft`), is shot down, or loses the squad it was for; call it yourself when a task ends another way. **So read `Call` before `HomeCraft` if you still need it.** It leaves `GunYaw` and `GunPitch`.

| New field | Kept by what | Cleared by |
|---|---|---|
| `CraftSlot.Task` to `GunPitch` | aircraft | `FreeCraft`: `_craft[k] = default` |
| `CraftSlot.TaskSquad1` | names a squad | `CraftClears(KeptBy.Squad)`: `NoTask` |

Built and read, never run: no online game was played.
