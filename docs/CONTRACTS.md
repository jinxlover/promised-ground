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
| `DigBurrow`, `RaiseHouse(..., burrow)` | joint | hive |
| `State.cs`: `Household` fields | hive, marked | |
| `State.cs`: the squad's order queue | hands, marked | |
| `war.json`, `settings.json`, `WarData.cs` | each its own sections | joined in the order works, build, hive, hands, panels |
| `Rearms(i, ref b, magazine, magazines, speed, fx)`: the armed vehicle takes ammunition like a squad (drives to a store within `supply.fetch` and takes one crate). Its tick, any thread | works (`Supply.cs`) | hands (the vehicle's own tick) |
| `Hauler(b)`: only bodies of the kind `truck` with `Role.Driver` carry goods. The armed vehicle needs a kind of its own, or trucks will load it | works (`Haul.cs`) | build, hands |
| `supply.truckCarries`: what one truck carries. The research "bigger trucks" raises this number | works | build (research) |
| `TrucksFull(out why)`: "Most trucks: 80 of 80" for the ship's panel; one line in `WhyNot` | works | build (`WhyNot`), panels |
| `IWar.RoundsNear(x, z, reach)` (v0.1.1, replaced `FightLeft`): boxes of rounds in the ship, supply depots and ammo crates within reach. `LineNow` from `CopyLines`: one line for each pair of stores that trucks drive between, `Why` in plain words; `LineNow.Men` (v0.1.1) marks a walk of men on foot (then `Trucks` counts the men) | works | panels |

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

**Names for the tutorial.** Panels: `panel ID`. Buttons: `build.KIND` (`build.mine`, `build.crate`; v0.1.1: no `build` box, B opens the list) · `make.NAME` (`make.squad`) · `recipe.NAME` · `order.DEED` (`order.attack`) · `formation.SHAPE` · `time.pause`, `time.N` · `map.small` · `squads.strip` · `research.NAME` · `depot.first`.
**Deeds:** `select squad`, `select engineers`, `select guns`, `select building KIND` · `order DEED` (`order move`, `order attack`, `order holdfire`) · `ghosts` (a right-drag let go) · `formation SHAPE` · `place KIND` (a plan put down) · `camera move`, `camera turn`, `camera zoom` · `map open`, `map look` · `group save`, `group pick`.
**Added by panels:** `make.NAME`, `research.NAME`, `recipe.KEY` (shown name, lower case, `_` for spaces), `recipe.none`, `rally`, `queue.make.N`, `queue.research.N`, `building.remove`, `panel.research`, `panel.supply`, `time.16x`, `time.64x`, `tutorial.next`, `tutorial.skip`, `tutorial.end`, `menu.tutorial`. (`alert.N` went with the alerts box in v0.1.1.) Deeds `open build`, `pick KIND`, `place KIND`, `make NAME`, `research NAME`, `recipe KEY`, `tutorial ID`, `tutorial done`. `IUi.Button(text, width, off)`: grey, says why.
**What has come true** (a mine stands, a squad arrived) is asked of `IWar`, never kept as a deed.

## v0.1.1 (C0, 6 December 2026): what the waves build on
Plan: `E:/Dirtside-data/v011-prep/EXEC011.md`. Every member below has a working default, so the game builds and runs before its track fills it in.

**Joint members (added at the end of their lists).**
| File | Member | Filled by |
|---|---|---|
| `WarView.cs` | `Good.Steel` (after Rockets; `WarState.Goods` 12), `Cost.Steel`, "Steel", "Not enough steel", "Waiting for steel"; `MakeData`, `BuildingData`, `RecipeData` take `steel` | steel W2 |
| `WarView.cs` | `Purpose.Crate`, `Purpose.AdvancedFurnace` (plain buildings until filled) | supply W1, steel W2 |
| `WarView.cs` | `IWar.RoundsNear(x, z, reach)`, in place of `FightLeft` (the AI commander waits on `commander.roundsGo`) | C0 (done) |
| `WarView.cs` | `StoreNow(Good, Has, Coming, Most)`: `Want` is gone; `Most` is the room for that good ("120 / 200") | supply W1 |
| `WarView.cs` | `BuildingInfo.By("plough")`: everything Engineers may build plus the lines it digs | buildbar W2 |
| `WarView.cs` | `HeardDot(X, Z, Kind)` (0 bugs, 1 colony), `WarNow.Heard` | opening W1 |
| `View.cs` | `ISimView.CopyHeard(Span<HeardDot>)`: 0 by default; `War/BattleSim.War.Listen.cs` (stub) | opening W1 |
| `Orders.cs` | `Order.Man`: one man (body Id) takes the order and stays in his squad; -1 the whole group. The rules ignore it until filled | select W2 |
| `Battle/State.cs` | `Role.Mason` (the Builder bug) | opening W1 |
| `War/HiveState.cs` | `HiveMind.Watching` (5) | opening W1 |
| `PlayPart.cs` | `c.Jump(at, width)` (at once; ends following, glide and hold), `c.SlowDown` (PlayApp: above 1x back to 1x, and the pause's speed too) | tutorial W3, keys W1 |
| `PlayPart.cs` | `IUi.Icon(name, at, size)`, `IUi.Price(cost, size, have)`, `IUi.Tile(picture, label, width, off)`, `IUi.Card(picture, title, means, cost, seconds, have)`: words by default (`Fallback`) | icons W1 (Ui.cs), cards W3 |
| `KeyMap.cs` | `KeyMap.Direct`: `direct.forward`, `.back`, `.left`, `.right`, `.sprint`, `.crouch`, `.prone`, `.reload`, `.grenade`, `.vault`, `.tube`; `TakenBy(key, direct)` | keys W1, direct W2 |
| `InterfaceData.cs` | `Camera`, `Tutorial`, `SmallMap`, `Cards` | keys W1, tutorial W3, icons W1, cards W3 |
| `BattleData` | `StarterKit` (`War/V011Data.cs`); `HiveData.Opening`, `Colonies`, `Masons`, `Listen`, `Hole`, `BurrowHeap`; `SupplyData` crate numbers; `WorksData.AdvancedFurnace`; `VsBuildings` on every weapon; `OreData.Glint`, `OreLookData.RingColour`, `RingWidth` | the tracks named in EXEC011 |

**Data keys (first numbers; each has a `settings.json` line).** `war.json`: buildings `crate`, `advanced_furnace`; research `steelmaking`; `ploughs` needs it; make `plough` 60 s, 60 iron, 20 copper, 30 steel, 6 food; recipes `ox` +20 steel, `gun_tank` +25 steel; `supply.crateRounds` 24, `crateShells` 40, `crateRockets` 12, `crateLow` 0.5, `crateReach` 60, `runnerRounds` 1, `runnerShells` 4, `runnerRockets` 2, `handRounds` 1, `handShells` 4, `handRockets` 2, `carryPace` 0.75, `gunStack` 10, `gunStackFrom` 250; `commander.roundsGo` 6; `starterKit` (kinds; a mine as `mine:ore`; `within` 220). `works.json` `advancedFurnace` (kw 360, ore 5, coal 1, makes 1, seconds 16). `hive.json` `opening`, `colonies`, `masons`, `listen`, `hole`, `burrowHeap`. `weapons.json` `vsBuildings`. `planet.json` coal `glint`, `oreLook.ringColour`, `ringWidth`. `interface.json` `camera`, `tutorial`, `smallMap`, `cards`. Gone: `supply.lowDepot`, `supply.cratesPerMinute`, `commander.fightGo`.

**The command panel, kind by kind (A3.3: every unit kind its own panel).** Button name = icon name on the sheet (`order.<name>`); Key = the deed in `KeyMap`.
*v0.3.3 (v033-panel, H05): three to a row; row 1 Move, Attack move, Stop (an empty cell, `CGap`, where a kind has none), then Hold, Hold fire, Patrol, Fall back, then the kind's own main
deed (Build, or Fire), then the rest. Switches sit on slim rows under the grid (`SwitchRowsOf`, drawn with `Ui.SwitchButton` behind `Ui.Rule`): never in the grid, no corner key. The
table in docs/CONTROLS.md 1i.2 is the one in force; rows below that it changed say so.*
| Kind (`PanelKind`) | Buttons, in order |
|---|---|
| Rifle squad (`Squad`) | *v0.3.3:* Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Build (B: its list, with the trench line in hand; trench line and barbed wire), Entrench, Get crate, Unload, Join, Split, Commander (row 5's right cell free); switch rows: Stand, Crouch, Lie down / Auto, Line, Loose, Column, Ring / Cartridges, Shells, Rockets |
| Engineers | Move, Attack move, Stop, Hold, Build, Deconstruct, Entrench, Mend (v0.3.2: the Mend box) |
| Construction Vehicle (`Plough`) | *v0.3.3:* Move, (empty), Stop, Hold, Build, Deconstruct, Reverse, Tow, Mend |
| Workers (labourers) | Build, Deconstruct, Back to work (v0.3.2, v032-workers: labourers are picked one by one and sent with a right click, `OrderKind.Labour`; Back to work gives them to the automatic share again) |
| Cargo truck (`Truck`) | Move, Stop, Back to work (owed-window: selectable; Move drives it there and it waits, Stop waits where it stands, Back to work gives it back to the rules' hauling; H does as Stop; no Unload) |
| Sower | *v0.3.3:* Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Fire (`order.firemission`), Hold line, Face, Reverse |
| Battle tank, the Ox (`Tank`) | *v0.3.3:* Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Fire (`order.fire`), Face, Reverse, Tow; switch row: Piercing, Blast, Smoke |
| Howitzer tank (`GunTank`) | *v0.3.3:* Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Fire (`order.fire`: a spot, the rules' Fire), Hold line, Face, Reverse |
| Guns | Fire (`order.fire`: draw where the shells fall), Walk, Hold line, Stop, Hold fire (the rules' Hold for guns: they start no shoot by themselves), Pack up, Set up |
| CX-12 Troop Transport (`Truck`, v0.1.2) | *v0.3.3:* Move, (empty), Stop, Unload, Reverse, Face, Tow |
| A household, the bug player's (`Nest`; v0.3.2 v032-bugs) | Move, Attack move, Stop, Hold, Patrol (`order.patrol`, P), Fall back, Add a Beadle, Add a Chrism, Summon (`order.summon`, no key), Found here, Dig, Back to the swarm, Grow a Lych (`order.lych`, no key; v0.3.3 v033-pit), Lie in wait (`order.pit`, no key, then a click on the ground) |
| A flight of Mourners, the bug player's (`Flight`; v0.3.3 v033-bomber) | Move, Attack move, Stop, Patrol, Fall back (nothing else: no Beadle, Medbug, summons, founding, digging) |

| Button | Name | Key (deed) |
|---|---|---|
| Move | `order.move` | `move` |
| Attack move | `order.attack` | `attack` |
| Stop | `order.stop` | `stop` |
| Hold | `order.hold` | `hold` |
| Hold fire | `order.holdfire` | `holdfire` |
| Patrol | `order.patrol` | `patrol` |
| Fall back | `order.back` | `back` |
| *(Trench: gone in v0.3.3; its icon `order.trench` stays on the sheet, unused)* | | |
| Build | `order.build` | `build` |
| Join | `order.join` | `join` |
| Split | `order.part` | `part` |
| Commander | `order.commander` | none (Ctrl+U) |
| Deconstruct | `order.deconstruct` | `deconstruct` |
| Unload | none (the rules have no Unload order) | none |
| Fire (the Sower; v0.3.3: the word is Fire, was "Fire mission") | `order.firemission` | `artillery` |
| Fire (howitzer tank, guns) | `order.fire` (new) | `artillery` |
| Line, Loose, Column, Ring | `formation.line`, `.loose`, `.column`, `.ring` | `line`, `loose`, `column`, `ring` |
| Back to work (labourers, v0.3.2) | `order.work` | none |
| Mend (Engineers, Construction Vehicle, v0.3.2) | `order.mend` | none |
| Walk (guns; v0.3.2 v032-guns) | `order.walk` | `aim.walk` (while aiming) |
| Hold line (guns, Sower, howitzer tank; v0.3.2) | `order.holdline` | `aim.hold` (while aiming, or with the fire click armed) |
| Piercing, Blast, Smoke (the Ox's shells; v0.3.2) | `order.shell_pierce`, `order.shell_blast`, `order.shell_smoke` | none (panel switches; v0.3.3: on a switch row) |
| Stand, Crouch, Lie down (v0.1.2; v0.3.3: a switch row) | `order.stand`, `order.crouch`, `order.prone` | `stance.stand`, `stance.crouch`, `stance.prone` (shown on hover) |
| Cartridges, Shells, Rockets (crate kinds, v0.1.2; v0.3.3: a switch row) | `crate.takes.ammo`, `.shells`, `.rockets` | none |
| Make bar tiles (v0.3.3, v033-panel) | `makebar.<make name>`, `makebar.works.<n>` (never `make.`: those are the ship panel's) | none |
| Call cells (v0.3.2; v0.3.3 names and prices) | drawn, not named | `calls` lights the bar for one pick; 1 to 9 |

**Added by the waves (v0.1.1, from their reports).** Each was added at the end, with a default.
| File | Member | Track |
|---|---|---|
| `WarView.cs` | `LineNow.Men` (a walk of men carrying, not trucks) | supply W1 |
| `WarView.cs` | `WarSetup.Colonies` (init, -1 = from the map); `WarSetup.Works` now means the starter kit, and `Standard` lands with it | opening W1 |
| `WarView.cs` | `MakeInfo.Crew`, `RecipeInfo.Name`, `RecipeInfo.Crew` (init members; the card shows the crew and finds a recipe's picture) | cards W3 |
| `Orders.cs` | `Order.Man` filled: a man alone takes Move, Attack, Patrol, Follow, Hold, Stop, Fall back, Face, Hold fire; the rest go to his group. `ICommanded.ManHoldsFire(body)` (default false) | select W2 |
| `PlayPart.cs` | `IUi.Keycaps(name, top, bottom, lit)` (word fallback: a button); `IPlayPart.Keys` removed (the reference lists are gone) | keys W1 |
| `Ui.cs` | `SwitchButton(icon, text, width, lit, off)`, `Rule(alpha)`, `Square(name, at, size)` (v0.3.3) | v033-panel |
| `PlayPart.cs` | `PlayContext.TakeBuilding` (`Action<int>?`: a building into the hand from outside the commands; set by Commands; v0.3.3) | v033-panel |
| `CallMarks.cs` | `CallAim.LitFor` (seconds before the lit bar goes out by itself; v0.3.3) | v033-panel |
| `View.cs` | `ISimView.CopyHeard` implemented in `War/BattleSim.War.Listen.cs` | opening W1 |
| `Battle/Footing.cs` | `Footing.Lip(x, z)` (a trench's heaped edge; no man is posted there), `Spiral`, `Fill` | trenches W1, bugrules W2 |
| `CommandsDraw.cs` | `Commands.HoldStrip` (static): the tutorial keeps the squad strip up | select W2, tutorial W3 |
| `Orders.cs` (no change to the file) | A cargo truck's order: `Order(Move / Stop / Hold / Auto, Group: -1, Man: the truck's body)`; Auto is Back to work. `ITruckHands.TruckWaits(body)` beside the rules (`War/BattleSim.War.TruckOrders.cs`) | owed-window |
| `KeyMap.cs` | deed `work` ("Back to work", End) | owed-window |
| `Ui.cs` | `Tile(..., cost, have)`, `Card(..., crew, reason)`, `Price(..., seconds, crew)`, `Holding`, `IconButton`, `LastHover`, `LastTile`, `HasIcon` (reached with `ui as Ui`) | icons W1, cards W3 |
| `View.cs` | `PlaceView.Closed` and `enum HoleClosed { Open, BlownIn, Filled }`: how a bug hole closed (the window draws `bug_hole_filled` or `bug_hole_ruin`) | owed-rules |
| `WarView.cs` | `BuildingNow.Closed` (last, default `Open`): as `PlaceView.Closed`, so the label of a filled hole says "filled" | owed-rules review |
| `Orders.cs` | `GroupInfo.Team` (last, default 0): an Engineers team's number, given when raised, saved (`WarState.TeamsMade`) | owed-rules |

**Data keys added by the waves.** `war.json` `digIn.joinNear` 6 (trenches). `hive.json` `digCut` (`depth`, `edge`, `turns`, `steps`, `under`), `burrowHeap.worn` 0 (bugrules). `interface.json` `bugWorks` (`mist`, `mistNear`, `ventGlow`, `night`; look only, no F1 line) (bugwire). First numbers changed by opening: `colonies.fieldLeast` 180000, `bugsPerOre` 0.002, `apart` 4000. `war.json` `starterKit.workers` 20 (owed-rules: the kit's own crews land too). Research `howitzer_tank` and `tanks` need `steelmaking` (owed-rules).

**Names for the tutorial added in v0.1.1:** `build.crate`, `make.worker`, `squads.strip` (held up by `HoldStrip`), `formation.auto`, `map.hive`. Every name the tutorial points at is checked by `B5TutorialTests` and `V011CardTests`.

**The icon rule:** everything the player can make, build, fit or hold, every good and every command panel button has an icon or picture on the sheet (`assets/ui/icons/atlas.png` + `.json`, made by `tools/icons/make_icons.py`, which stops and lists anything missing; `--check` checks only).

**v0.1.2 entrench (W2).** `war.json` `digIn`: `foxhole` 2, `most`, `joinNear`, `step`, `manMetre` 38, `ringSide` 5, `joinTurn` 30; `perFoxhole`, `deepen`, `joinAfter`, `after` removed. `tactics.json` `poses.pace` (stand 1, crouch 0.45, prone 0.18: a share of a run). `IWar.CanEntrench` filled by `BattleSim`. `OrderKind.Entrench` and `Stance` are squad orders (not war orders); a Build or Mend for a team with `Then` waits in its order queue (`Order.What` there is the outline's Number).

## v0.1.2 (C0 then six waves, 6-7 December 2026): what the parts meet on
Plan: `E:/Dirtside-data/v012-prep/EXEC012.md`. Every member, hook and data block by owning track: `docs/reports/v012-contracts.md`; what each track filled: its `docs/reports/v012-<track>.md`. The game shows **v0.1.2**.

**Gone (with their members, data and research rows):** belts, inserters, yards, poles, steam, the electric mine and furnace, the sonic fence, power; news (`Tell`, `NewsKind`, `CopyNews`; the Hive's thoughts are `Thought`, for the developer panel only); alarms; the tutorial; `OrderKind.First`; truck hauling (`Haul`, `Trucks[]`, the automatic squad fetch). The menu has New Game only.

**Names the player reads:** Labourers, Laser cartridges (the good), Ammo (every kind together), CX-12 Troop Transport ("Troop Transport" on its panel), Unload, Ore Mine, Warren, Tunnel bug, New Game, Stop production, Field book. Never "Rounds" and never another game's name: `V012TextTests` checks every player word (the screens' code, the rules' words, `war.json`, `settings.json`, `interface.json` jobs and field book, `items.json`, HOW TO PLAY, the download's read-me) and that labels stay short.

**The joints.**
| File | v0.1.2 adds |
|---|---|
| `View.cs` | `Act` appended (SetDown, CrateLift, CrateCarry, CrateLower, TeamCarry, Board, Stack, EnterRoom, WindowAim, Ramp, Hand, Drag, Climb, Burrow, Charge); `BodyJob`; `BodyView` Job, JobOf, Move, Killer, Steer, Slip, Officer, Charge; `HappeningKind` Bolt and Breach (Alarm and Thump gone) |
| `WarView.cs` | `Purpose` Pile, Home, Light, Wire, Traps, Warren (the powered kinds gone); `Made` Labourers, Transport, ClearingSquad; `WarNow` Labourers, LabourersIdle, Population, PopulationCap, Carrying; `BuildingNow` Takes, Pair, Beds, Enough, Flag, EggsGone; `IWar` Night, DayAt, PostHears, InspectBug, CanEntrench, CopyVehicles, CopyLights, CopyKit |
| `Orders.cs` | `OrderKind` Entrench, Stance, Fetch, Unload, Takes, Turn, Unmark, Reverse, PackUp, SetUp, Tow, Point, Sweep, Give, Share; `GroupInfo` Carrying, Stance, HoldFire; `EnterGuess` Rooms, Windows; `ICommanded.LineUp` |
| `KeyMap.cs` | entrench E, stances [ ] \, getcrate, unload, reverse, pipette, floorup/floordown, packup, tow, inventory, idle.labourers, idle.building, waypoint.drop; the camera deeds in their own list; `SharedByDesign` (entrench, camera.right) |
| `CommandPanel.cs` | every kind's row (CONTROLS.md 1f); `PanelKind.Spotlight` (out in v0.3.2: never shown; a spotlight's Point and Sweep are on its building panel) |

**New data files:** `kills.json`, `drive.json`, `stacks.json`, `items.json`, `armour.json`. Every number in data has its `settings.json` line.

**Files the game opens:** one list again, `tools/release_needs.txt` (the tracks' `tools/release_needs.d` lists folded in by textdocs, wave 6). `tools/publish_play.py --check` and `tools/publish_itch.py` refuse a copy missing any line; `V012TextTests.The_publish_check_refuses_a_copy_missing_a_file` proves it. Add a line there when the game starts to open a new file by name.

**Rules kept from earlier versions:** sim decides, the window draws; no allocation each tick in the rules nor per body in the picture; no settings that switch old and new behaviour; balance is the owner's; no save compatibility (v0.1.1 saves may not open).
