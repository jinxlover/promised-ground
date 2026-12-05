# MAP (loop/map): the planet and its resources from a seed

**State:** done in this copy. **A war on a planet can't be started here yet:** the battle's ground is still one array of the whole map, which would ask for many gigabytes. SCALE (loop/scale) changes that, and the joiner then takes my guard away (point 1 below). So *Begin* on the New War page has only been tried as far as the order to begin.

**See it:** menu, *New war*. Or `Dirtside.Tool map --pictures FOLDER --seeds 1,2,3`. Or the ground itself: `Dirtside --live planet --seed 2 --parts ground --focus X,Z,WIDTH,YAW,PITCH --out a.png` (it prints where ship, fords, passes, lakes and fields are). Pictures: `E:/Dirtside-data/out/planets` (`sheet.png`, `sheet2.png`, `live_sheet.png`, `menu/`).

## Where things are
| File (`src/Dirtside.Sim/War`) | What |
|---|---|
| `PlanetMap.cs` | The layout from a number: both headquarters, fields, fairness; and `Overview`, one point every 64 m, with `Ways(x, z)` for long ways |
| `PlanetLand.cs` | The ground at any point (`ILand`). `Lie(x, z, out cost)`: open, wood, steep, water, ford or pass, and how slow. Nothing is stored by place |
| `PlanetData.cs`, `data/battle/planet.json` | All numbers. On F1 under *Planet*; they act in a new war |
| `PlanetPicture.cs`, `PlanetChecks.cs` | Colours for preview and minimap; the promises of PLANET.md, looked at from outside |
| `BattleSim.War.Ore.cs` | Our squads and buildings find ore within 400 m, and say so |
| `src/Dirtside/Play/NewWar.cs` | The New War page with its preview |

## What a planet is
- 16, 32 or 48 km; headquarters 7.5 to 11, 15 to 22, 22 to 33 km apart. We land near an edge, the Hive is always somewhere **west** of us, because the camera and the first camp look that way.
- Beside each: iron 90,000, nitre 50,000, copper 50,000. One copper field in the first hills. The rest by chance in each 4 km square, richer further out: about 60,000 near, 130,000 far, up to 380,000 (vast: 600,000). One mine digs 2,400 an hour.
- **Nothing advanced is placed,** because this demo makes nothing from it. Coal, stone, crude and heavy ore are in planet.json with `"used": false`. A test turns them on: crude and heavy ore then lie where PLANET.md wants them.
- Rivers cross the whole planet. Nobody can walk round one; a ford comes about every 3 km. Mountain ranges with passes, the first three between the two sides. Lakes, woods, plains. Each planet has more or less of each.
- Regions are looks only. **The ground in the window hardly shows them:** drier or wetter, no colours of their own. The map's colours promise more than that.

## Measured (while other tracks used the PC)
- 200 planets of each size, **0 faults.** Layouts tried on average 1.7, 1.6, 1.7; at most 6, 6, 7. Nearly all thrown away because one side could have grown more easily.
- Made in 0.08, 0.27, 0.56 s on average; worst 1.3 s (vast).
- Same number, same planet, asked in two orders, by one thread and by many. A deliberately unfair planet is caught.
- Every river line crossed away from fords meets deep water; every ford is dry and no steeper than 45 %; every end of every slider has a planet.
- The old battle and the small war give the same numbers as loop/base.

## Contract changes
- `WarView.cs`: `IWar.Map` (null on a proving ground); `WarSetup.Common`, `Rich`, `Pool`, `WarSetup.Standard`. `Half` from 4000 up means a planet (8000, 16000, 24000), `Apart` 0 means any. Below that the small proving ground stays for tests.
- `PatchNow.Found` is now true only for what our people have seen. Recordings carry the three new numbers; older ones still open.
- `BattleData.Planet`; a tab *Planet* on F1. One call, `FindOre()`, in `StepWar`. `PlaySettings` remembers the planet and its settings.

## For the joiner and SCALE
1. `Planet.RulesTake` (Planet.cs): delete it and its check once the ground is sparse. Then make `--war` use `WarSetup.Standard`, and press *Begin* once.
2. **Long ways must not cross rivers.** SCALE's `WayMaps.Ground` takes 9 samples a square and calls it shut from 4 wet ones; a river is 32 m wide and often gets 3. `Map.Overview.Cost` has the same 64 m squares in the same order, where no river leaks: 0 is shut, otherwise multiply (80 x cost). It also knows steep ground and woods.
3. Close by, SCALE's rule "0.97 is shut" works with this land as it is: the water reaches that 4 m from the bank.
4. `SettleWar` can stay: ore for the first mines lies within 220 m of both.
5. Saving: the planet comes again from number, setup and planet.json. Save each patch's `Left` and `Found`, and `PlanetMap.Version` and `Number`; if the number differs after an update, say so. `HashWar` doesn't hold `Left` and `Found` yet.
6. `Earth.Base` keeps every 16 m page it was ever asked for; on a planet that must have an end.

## Not done
Trees hide and stop nobody; a wood is only dearer to cross. The preview is made of small boxes, 200 x 200; with real pictures in the interface it could be finer.
