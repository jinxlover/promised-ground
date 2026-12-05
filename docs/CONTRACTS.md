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
- **Who calls whom.** Goods change hands only in `Supply` (`Stored`, `CanPay`, `Pay`, `PayBack`, `Draw`). Buildings stand and fall only through the joint (`Place`, `Finish`, `Wreck`). New bodies only through `RaiseSquad`, `RaiseHouse`, `RaiseHand`, `Commission`. The Hive commands nests only through `GiveHouse`.
- **Far to go:** `Task.Way = 1 + Ways.Ask(x, z, _tick, fromX, fromZ)` from one thread, again at least every 30 s. Send many to one place, not each to his own.
- **128 squads** fit (one bit each in what is seen), 80 trucks, 240 workers, 1,200 buildings, 20,000 bugs, 12 howitzers and 12 mortars. Numbers that size an array are `"acts": "new"`.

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
**What has come true** (a mine stands, a squad arrived) is asked of `IWar`, never kept as a deed.
