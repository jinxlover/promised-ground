# The joint (loop/base): for whoever builds on it

**State:** builds; the old battle's number is unchanged (checked before and after, two battles); a war runs, is the same on any number of threads, can be won and lost, and can be recorded and played back. Nothing of it has been seen on a screen yet: `Dirtside --play --war` starts one, but buildings are invisible until the picture track is in.

**Try it:** `Dirtside.Tool war --watch|--bench|--hash` (`WarTool.cs`). No graphics card needed.

## Where things are
| File | What |
|---|---|
| `src/Dirtside.Sim/WarView.cs` | **The contract with the window.** `IWar`, `WarSetup`, goods, kinds of buildings |
| `src/Dirtside.Sim/Orders.cs` | All orders, old and new. Orders from `Build` on are the war's; their `Group` is a building or an Engineer squad |
| `War/BattleSim.War.cs` | The joint: places for bodies, raising squads, households and hands, buildings standing and falling, long ways, eyes, the fixed order in the tick. **Nobody's track; ask in your report** |
| `War/WayMaps.cs`, `War/Planet.cs` | Shared way maps on 8 m squares; the map from its number |
| `War/BattleSim.War.View.cs` | What `IWar` answers, read straight from the state |
| `War/BattleSim.War.{Supply,Build,Hive,Steady}.cs` | One per track. Each says at the top what is a stand-in |
| `War/WarData.cs`, `data/battle/war.json`, `hive.json` | Numbers. Each needs a line in `settings.json` or `SettingsTests` fails |
| `PlayContext` in `PlayPart.cs` | `War`, `ChosenBuilding`, `Planning`, `Go` for the window's parts |

## Things to know
- **Order in a tick** (`StepWar`): groups have thought and their deeds are done; then supply, building, making, the Hive, the dead; then bodies move. `StepWar` and everything called from `Carry` is one thread. `ThinkSquad`, `ThinkHouse`, `Man`, `Bug`, `Hand`, `Toils`, `Building` run on many: **write only your own body or group, and leave an `Fx` for everything else.** Deeds ready for you: `Goods`, `Labour`, `Toil`, `Wall`, `Box`, `Deal`.
- **Places and numbers:** a body's place is `Id & 0xFFFF`, the rest counts how often it was given. Never keep a place over a death without checking `_b[place].Id`. `SlotOf(id)` does that.
- **A squad is its own lookout** in a war: bit k of `SeenBy` is what squad k sees. So the bugs' fear of guns, reports and quiet places work anywhere.
- **Far to go:** set `Task.Way = 1 + Ways.Ask(x, z, _tick)` from one thread, at least every few seconds; `GoTo` then follows it and does the last 60 m finely. 96 maps at most: send things to the same place where you can.
- **Households are always under orders** in a war (`Player` is true): `GiveHouse` with Move, Attack or Back. Their own planning never runs.
- **A building that falls** stays in the list as a `Ruin`. `Structure.Slot` is its place, `Structure.Number` is what the player and the picture call it.
- **The gun pits** use a fixed store of guns (`Tube.Missing` = not there yet), 12 of each kind.
- Goods use one numbering everywhere: `Good` = place in `Items` = `Cargo.Item` = `Body.Load`.

## Found while building
- The old household way-finding was the only thing too dear for a large map. Shared maps cost one of about 4 ms a tick at most.
- The first second of a march of everybody is the worst (51 ms once), when many maps are asked for at once.
- `View.cs` changed: `KindInfo.HalfWide` and `HalfDeep`, so a ship can be a long box. `LandKind` and the old `Land` are as before; a war asks for land without river and roads.
- Not checked: the picture, the window, how it feels. Bugs in a crush at the ship's walls: 9 to 24 of 10,000 were stuck for over 5 s.
