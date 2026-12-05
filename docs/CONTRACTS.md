# CONTRACTS: where the parts of the war meet

For builders. Change one of these files only by adding, and say so in your report. Saving: `SAVING.md` (nearly nothing to do). How the base works: `reports/loop.md`.

## Between the rules and the window
| File | What |
|---|---|
| `src/Dirtside.Sim/WarView.cs` | `IWar`: everything a panel may ask. `WarSetup`. What isn't `Known`, `Found` or `SeenAt` is never shown or named |
| `src/Dirtside.Sim/Orders.cs` | Every order there is. Squads' orders stand before `Build`, the war's from `Build` on. After the user has a build: only at the end |
| `IWar.Quiet`, `Run` | Fast time. Stops by itself in the tick in which something happens |

## Between the parts of the rules (`src/Dirtside.Sim/War`)
- **`BattleSim.War.cs` is the joint: nobody's.** Fixed order in a tick (`StepWar`). A small edit there is allowed, with a line in your report.
- **Everybody is one tick's work of many threads:** `Hand`, `Toils`, `Building`, `Builds`, `ThinkSquad` write only their own body or group and leave an `Fx` for the rest. `StepX` and everything from `Carry` is one thread.
- **Who calls whom.** Goods change hands only in `Supply` (`Stored`, `CanPay`, `Pay`, `PayBack`, `Draw`). Buildings stand and fall only through the joint (`Place`, `Finish`, `Wreck`). New bodies only through `RaiseSquad`, `RaiseInto` (new men into the dead places of a squad that stands), `RaiseHouse`, `RaiseHand`, `Commission`. The Hive commands nests only through `GiveHouse`.
- **Room for buildings.** Ask `Room()` before taking a price; `Place` may return null only when there is none. When the war's 1,200 places are full, the oldest outline given up, then the oldest ruin, gives its place (never a headquarters). Numbers are never given twice; hold buildings by `Number` (`Find`), never by slot.
- **A new place of the Hive:** `DigBurrow(x, z, yaw)` raises the burrow and returns its number; `RaiseHouse(size, seam, x, z, burrow)` makes nests that come up and go home there. Nothing else adds burrows.
- **Far to go:** `Task.Way = 1 + Ways.Ask(x, z, _tick, fromX, fromZ)` from one thread, **again at least every 5 s** while on the way (same goal: same map, cheap). Send many to one place, not each to his own. When more than 192 goals are wanted at once, the map asked for longest ago is given to the newcomer; its old number is then refused (`Next` says no, `Holds` is false) and its holders go straight until they ask again.
- **128 squads** fit (one bit each in what is seen; Engineers are squads), and apart from them 80 trucks, 240 workers, 48 howitzers and 48 mortars; 1,200 buildings; 20,000 bugs. Where a limit bites, the panel greys the button and says it ("Most guns: 48 of 48"). Numbers that size an array are `"acts": "new"`.
- **The gun truck** (`BattleSim.War.Armed.cs`, build): a squad of `Trade.Armed` riding one truck for good (`Ride.Armed`). It is one of the 128 squads and one of the 80 trucks, at most `war.armed.most`. Whoever gives trucks work never takes one whose ride is `Armed`; whoever fills thin squads either skips `Trade.Armed` or lets the new men walk to within 15 m of it (they then get on). The window sees it as `GroupKind.Vehicle`, with every squad order.
- **Building** (`BattleSim.War.Build.cs`, build): an outline rises only by `FxKind.Labour` (B = the building's place, P = men's ticks of work; B = -1: a squad's engineer heaps a bank). Lines (banks, trench lines) are one building each: X, Z the middle, Yaw the way, `Long` metres (`BuildingNow.Long`). Engineers given any squad order are the player's (`Squad.Hand`) until they have stood `builders.digAfter`; told to hold, until told otherwise. Research raises a number through `Raised("supply.truckCarries")`, `Raised("mines.rate")`: whoever uses those numbers multiplies by it.
- **Marks on the ground** in a war: `Earth.Wear(..., fades: true)` for roads and yards; they are grass again, the oldest first, when pages run short. Craters, banks and trenches stay for ever (watch them with `planet --age`).
- **A war of tens of hours:** before joining, every track runs `Dirtside.Tool planet --age` (10 game hours, about 15 minutes) with its part working, and writes its last line in its report. It fails when the ground still grows in the second half.

## Functions that two tracks need (owner, and who calls it)
| | Owner | Called from |
|---|---|---|
| `CanBuild`, `Footing.Fits` (no building in water), the 25 m between mines (`war.json` buildings.mine.gap) | build | the window, `GiveWar` |
| `RearOf(q)`: where broken men run (away from known bugs); `Lives(q)`: experience from living through fights | hands (`Steady.cs`) | `Men.cs`, `Squads.cs` (already wired) |
| `BackTo(q)`: where a squad falls back to (depot, bank, trench line, bunker or the ship, away from known bugs). Build's `Rear(q)` was removed at the join of 5 December | hands (`Steady.cs`) | `Orders.cs` (`Behind`) |
| `Commission(x, z)` | hands | build (`StepMaking`) |
| `RaiseInto` | joint | build ("Fill a squad") |
| `DigBurrow`, `RaiseHouse(..., burrow)` | joint | hive |
| `State.cs`: `Household` fields | hive, marked | |
| `State.cs`: the squad's order queue | hands, marked | |
| `war.json`, `settings.json`, `WarData.cs` | each its own sections | joined in the order works, build, hive, hands, panels |
| `Rearms(i, ref b, magazine, magazines, speed, fx)`: the armed vehicle takes ammunition like a squad (drives to a store within `supply.fetch` and takes one crate). Its tick, any thread | works (`Supply.cs`) | hands (the vehicle's own tick) |
| `Hauler(b)`: only bodies of the kind `truck` with `Role.Driver` carry goods. The armed vehicle needs a kind of its own, or trucks will load it | works (`Haul.cs`) | build, hands |
| `supply.truckCarries`: what one truck carries. The research "bigger trucks" raises this number | works | build (research) |
| `TrucksFull(out why)`: "Most trucks: 80 of 80" for the ship's panel; one line in `WhyNot` | works | build (`WhyNot`), panels |
| `IWar.FightLeft(depot)`: minutes of fighting the squads round a depot have in it. `LineNow` from `CopyLines`: one line for each pair of stores that trucks drive between, `Why` in plain words | works | panels |

## The New war page
Its settings beyond `WarSetup` (each side's stock, both headquarters' health and armour, the price of people, link range, boldness, how fast they change) are **changed numbers**: the same route as F1 (`BattleNumbers`, "Changed"), saved with the war. Panels adds no field to the rules for them.

## Between the parts of the window (`PlayContext` in `PlayPart.cs`)
| | |
|---|---|
| `c.Labels.Say(key, at, weight, lines)` | **All words over things on the land.** Same key, one label. Never `IUi.Word` for something that has a label. `Labels.Group(n)`, `Labels.Building(n)` are the keys. `Keep` for places where nothing may be written |
| `ui.Call(name)` before a button | So that the tutorial can point at it. Pressing it is the deed `press NAME` |
| `c.Deeds.Did(name)` | Whoever carries out what the player did says so |
| `c.Map["attack"]` | The key for a deed, in both layouts. Never a letter in code |
| `c.BarOpen` | The build bar's letters are on the keys: the commands take none |
| `c.Planning`, `c.ChosenBuilding`, `c.Chosen`, `c.Send`, `c.Sight`, `c.Marks`, `c.At`, `c.Go` | As they say in the file |

**Names for the tutorial.** Panels: `panel ID`. Buttons: `build` (opens the bar) · `build.KIND` (`build.mine`) · `make.NAME` (`make.squad`) · `recipe.NAME` · `order.DEED` (`order.attack`) · `formation.SHAPE` · `time.pause`, `time.N` · `map.small` · `squads.strip` · `research.NAME` · `depot.first`.
**Deeds:** `select squad`, `select engineers`, `select guns`, `select building KIND` · `order DEED` (`order move`, `order attack`, `order holdfire`) · `ghosts` (a right-drag let go) · `formation SHAPE` · `place KIND` (a plan put down) · `camera move`, `camera turn`, `camera zoom` · `map open`, `map look` · `group save`, `group pick`.
**Added by panels:** `make.NAME`, `research.NAME`, `recipe.KEY` (shown name, lower case, `_` for spaces), `recipe.none`, `rally`, `queue.make.N`, `queue.research.N`, `depot.want`, `building.remove`, `panel.research`, `panel.supply`, `panel.alerts`, `alert.N`, `time.16x`, `time.64x`, `tutorial.next`, `tutorial.skip`, `tutorial.end`, `menu.tutorial`. Deeds `open build`, `pick KIND`, `place KIND`, `make NAME`, `research NAME`, `recipe KEY`, `tutorial ID`, `tutorial done`. `IUi.Button(text, width, off)`: grey, says why.
**What has come true** (a mine stands, a squad arrived) is asked of `IWar`, never kept as a deed.
