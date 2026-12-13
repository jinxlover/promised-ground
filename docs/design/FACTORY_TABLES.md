# Factory tables

**Made by `data/build_recipes.py`. Edit that file, not this one.** It checks that every item can be made, nothing is a dead end, no recipe needs something from a later stage, nothing loops, and everything in stage 1, and the first trains and guns, can be made from the starting zone alone. All numbers are first guesses.

**212 items:** 11 raw, 201 made. **204 recipes** on 15 kinds of machine. A day is 2400 seconds.

## Raw materials

Any of these can turn up anywhere on the planet. *Tier* says how rare and how far, see PLANET.md. *Living* things also cost Hunger. *Farmed* things cost only land and work.

| Material | Tier | Kind | Dug by | A minute, each |
|---|---|---|---|---|
| Water | start | Farmed | Pump | 40 |
| Grain | start | Farmed | Field plot | 4 |
| Flax | start | Farmed | Field plot | 2.67 |
| Timber | start | **Living** | Cutter | 8 |
| Iron ore | start | Mineral | Drill | 10 |
| Copper ore | start | Mineral | Drill | 10 |
| Coal | start | Mineral | Drill | 10 |
| Stone | start | Mineral | Drill | 10 |
| Barrow earth | 2 | **Living** | Scraper | 10 |
| Crude | 3 | Mineral | Well | 10 |
| Heavy ore | 4 | Mineral | Drill | 5 |

## Stage 1: Footing

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **3 Iron, 1 Slag** *(poor)* | 4 Iron ore | Furnace | 48 | 1 | straight from the ground |
| **3 Copper, 1 Slag** *(poor)* | 4 Copper ore | Furnace | 48 | 1 | straight from the ground |
| **1 Limestone, 1 Sand** | 2 Stone | Crusher | 24 | 1 |  |
| **2 Clay, 1 Sand** | 2 Stone, 1 Water | Washer | 32 | 2 |  |
| **2 Brick** | 3 Clay | Kiln | 32 | 2 |  |
| **3 Charcoal** | 4 Offcuts | Kiln | 80 | 1 |  |
| **2 Charcoal** *(poor)* | 4 Coal | Kiln | 80 | 1 |  |
| **4 Nails** | 1 Iron | Press | 16 | 2 |  |
| **1 Cog** | 2 Iron | Press | 24 | 2 |  |
| **2 Pipe** | 2 Iron | Press | 24 | 2 |  |
| **2 Lime** | 2 Limestone | Crusher | 24 | 1 |  |
| **3 Mortar** | 1 Lime, 1 Slag, 1 Water | Mixer | 32 | 3 |  |
| **1 Flour** | 2 Grain | Mill | 20 | 1 |  |
| **5 Bread** | 3 Flour, 1 Water | Oven | 80 | 2 |  |
| **2 Spirit** | 6 Grain, 2 Water | Still | 120 | 2 |  |
| **1 Linen** | 2 Flax | Loom | 32 | 1 |  |
| **1 Rope** | 1 Flax | Loom | 24 | 1 |  |
| **3 Dressing** | 1 Linen, 1 Spirit | Assembler | 40 | 3 |  |
| **2 Belt** | 1 Cog, 1 Iron | Assembler | 20 | 2 |  |
| **1 Arm** | 2 Cog, 1 Iron, 1 Boards | Assembler | 32 | 3 |  |
| **1 Machine frame** | 3 Cog, 4 Iron, 2 Pipe | Assembler | 48 | 2 |  |
| **1 Tools** | 1 Iron, 1 Boards | Assembler | 40 | 3 |  |
| **2 Nitre** *(poor)* | 3 Grain, 1 Lime, 2 Water | Grower | 240 | 3 | slow garden beds |
| **3 Powder** *(poor)* | 3 Nitre, 1 Charcoal | Mixer | 40 | 3 | weak, smoky |
| **2 Casing** *(poor)* | 1 Iron | Press | 12 | 2 | iron, jams more |
| **3 Shot** | 1 Iron | Press | 12 | 2 |  |
| **1 Service rounds** | 20 Casing, 10 Powder, 5 Shot | Press | 240 | 5 | one crate = 10 loads |
| **1 Service rifle** | 4 Iron, 2 Cog, 2 Boards | Assembler | 120 | 3 |  |
| **1 Infantry kit** | 4 Iron, 3 Linen, 1 Rope | Assembler | 100 | 3 | a recruit's: thin iron helmet, chest, shins and one shoulder |
| **1 Sergeant's pistol** | 1 Iron, 1 Cog | Assembler | 48 | 2 | for sergeants and machine gunners |
| **2 Grenade** | 1 Casing, 2 Powder, 2 Iron | Assembler | 60 | 5 |  |
| **1 Plain coffin** | 6 Boards, 12 Nails, 1 Linen | Assembler | 160 | 4 | accepted, not loved |
| **1 Bedding** | 2 Linen, 1 Boards, 1 Rope | Assembler | 80 | 2 |  |
| **2 Trench set** | 4 Boards, 2 Rope, 3 Nails | Assembler | 16 | 4 | timbering and wire posts, 2 m each |
| **2 Field study** | 1 Cog, 1 Linen, 1 Brick | Assembler | 40 | 4 | research |
| **4 Boards, 1 Offcuts** | 2 Timber | Saw | 24 | 1 |  |

## Stage 2: Works

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **5 Washed iron, 1 Nickel dust** | 5 Iron ore, 2 Water | Washer | 40 | 2 |  |
| **5 Iron, 1 Slag** | 4 Washed iron | Furnace | 48 | 2 | more metal from the same ore |
| **5 Washed copper, 1 Rare dust** | 5 Copper ore, 2 Water | Washer | 40 | 2 |  |
| **5 Copper, 1 Sulphur** | 4 Washed copper | Furnace | 48 | 2 |  |
| **3 Shell, 3 Barrow salt, 1 Barrow resin** | 4 Barrow earth, 2 Water | Washer | 40 | 2 |  |
| **3 Pulp** | 2 Timber, 1 Water | Mill | 32 | 2 |  |
| **6 Fish** | 3 Grain, 4 Water | Grower | 240 | 2 | a pond |
| **3 Wool** | 4 Grain, 2 Water | Grower | 240 | 2 | a pen |
| **2 Bloom** | 1 Lime, 2 Water, 1 Nitre | Grower | 240 | 3 | medicine beds |
| **2 Sugar** | 4 Grain, 1 Water | Mill | 40 | 2 |  |
| **3 Spares** | 2 Steel, 1 Copper | Assembler | 56 | 4 | fine parts |
| **2 Keeping balm** | 2 Barrow resin, 1 Spirit | Mixer | 60 | 3 | food lasts, and the dead can wait without shame |
| **1 Black shell** | 2 Barrow resin, 1 Shell plate | Press | 120 | 2 | the Sextons' own hard shell |
| **1 Trench suit** | 1 Infantry kit, 5 Shell plate, 3 Wool cloth, 1 Tar | Assembler | 240 | 6 | the line soldier's thick plate and quilted coat |
| **1 Recovered suit** | 1 Trench suit | By hand | 20 | 6 | taken off the dead before burial. Comes back on the empty ammunition cart |
| **1 Trench suit** *(made good)* | 1 Recovered suit, 1 Shell plate | Assembler | 80 | 6 | one plate instead of a whole suit. The old number is struck out |
| **1 Black kit** | 2 Black shell, 1 Trench suit | Assembler | 160 | 6 | veterans' armour, the best a Dirt can wear |
| **1 Marksman's rifle** | 1 Service rifle, 1 Pipe, 1 Glass | Assembler | 120 | 4 | longer, with a tube sight |
| **1 Short gun** | 2 Steel, 1 Cog, 1 Boards | Assembler | 100 | 3 | three barrels. For Engineers, and whatever climbs out of a hole |
| **1 Launcher** | 2 Steel, 2 Pipe, 1 Cog | Assembler | 120 | 3 |  |
| **2 Launcher rocket** | 1 Steel, 1 Pipe, 4 Powder, 1 Casing | Press | 60 | 5 | one man can stop a great body |
| **1 Flame set** | 2 Steel, 3 Pipe, 1 Cog, 1 Shell plate, 1 Wool cloth | Assembler | 160 | 5 | thrower, bottle, visor and apron |
| **4 Flame fill** | 2 Tar, 1 Spirit | Mixer | 40 | 3 | ten seconds of fire each |
| **2 Smoke tin** | 1 Tar, 1 Powder, 1 Casing | Assembler | 48 | 5 | thrown by hand |
| **2 Resin** | 3 Barrow resin | Still | 48 | 2 | what the Sextons keep their dead with |
| **2 Shell plate** | 4 Shell, 1 Resin | Press | 80 | 2 | light, strong. The better armour for people |
| **1 Horn pane** | 2 Shell | Press | 32 | 2 | windows. A comfort |
| **4 Roof tile** | 1 Shell, 2 Clay | Kiln | 40 | 3 | dry, quiet, fireproof homes |
| **2 Buried belt** | 2 Belt, 1 Shell plate | Assembler | 32 | 3 | runs under roads, trenches and walls |
| **2 Pile** | 2 Steel, 1 Mortar, 1 Resin | Assembler | 40 | 5 | foundations for soft ground |
| **1 Fast fitting** | 2 Cog, 1 Steel, 1 Resin | Assembler | 48 | 4 | machine upgrade |
| **1 Thrift fitting** | 1 Cog, 2 Shell plate | Assembler | 48 | 3 | machine upgrade: wastes less |
| **1 Works frame** | 1 Machine frame, 3 Steel, 2 Shell plate | Assembler | 120 | 4 | machines twice as fast |
| **1 Armoured wagon** | 1 Wagon, 4 Shell plate, 1 Machine gun | Assembler | 160 | 4 |  |
| **2 Rail** *(poor)* | 2 Steel, 1 Boards, 1 Resin | Assembler | 32 | 4 | costly sleepers |
| **2 Rail** *(poor)* | 4 Steel, 1 Boards, 2 Limestone | Assembler | 48 | 4 | iron sleepers on stone, possible anywhere |
| **1 Works frame** *(poor)* | 1 Machine frame, 8 Steel | Assembler | 160 | 3 | heavy |
| **1 Survey set** *(poor)* | 2 Linen, 1 Tools, 1 Spirit | Assembler | 120 | 5 | hand-drawn |
| **3 Steel, 1 Slag** | 4 Iron, 1 Charcoal | Furnace | 64 | 3 |  |
| **4 Nitre** | 3 Barrow salt | Crusher | 32 | 2 |  |
| **8 Powder** | 4 Nitre, 1 Charcoal, 1 Sulphur | Mixer | 40 | 4 |  |
| **6 Casing** | 1 Copper | Press | 12 | 2 |  |
| **3 Glass** | 4 Sand, 1 Lime | Furnace | 56 | 1 |  |
| **2 Charcoal, 2 Tar** | 4 Timber | Still | 80 | 1 |  |
| **4 Paper** | 3 Pulp, 1 Water | Press | 40 | 2 |  |
| **1 Engine** | 4 Steel, 3 Cog, 2 Pipe | Assembler | 120 | 3 |  |
| **1 Machine gun** | 3 Steel, 2 Cog, 1 Boards | Assembler | 80 | 3 |  |
| **1 Mule** | 1 Engine, 6 Steel, 6 Boards, 2 Cog | Assembler | 240 | 3 |  |
| **2 Rail** | 2 Steel, 1 Boards, 1 Tar | Assembler | 32 | 4 |  |
| **1 Locomotive** | 4 Engine, 10 Steel, 8 Pipe | Assembler | 240 | 3 |  |
| **1 Wagon** | 4 Steel, 6 Boards, 2 Cog | Assembler | 120 | 3 |  |
| **2 Mortar bomb** | 2 Steel, 4 Powder, 1 Casing | Press | 48 | 5 |  |
| **1 Mortar tube** | 4 Steel, 2 Pipe, 1 Cog | Assembler | 160 | 3 |  |
| **2 Smoke head** | 1 Tar, 1 Powder, 1 Casing | Assembler | 48 | 5 | screwed onto a bomb or shell at the gun |
| **2 Fire head** | 1 Fire bomb, 1 Tar, 1 Casing | Assembler | 48 | 4 | screwed on at the gun. Nothing burned goes home |
| **1 Sower** | 8 Steel, 6 Pipe, 2 Cog, 4 Boards | Assembler | 240 | 3 | 24 rockets on a towed trailer |
| **2 Sower rocket** | 2 Steel, 2 Pipe, 7 Powder | Press | 60 | 5 | 24 to a salvo, gone in six seconds |
| **1 Survey set** | 4 Paper, 1 Glass | Assembler | 60 | 3 | opens a new district |
| **2 Crate** | 2 Steel, 1 Paper, 1 Tar | Assembler | 60 | 4 |  |
| **4 Smoked fish** | 3 Fish, 1 Coal | Oven | 60 | 3 | keeps for weeks |
| **2 Window** | 1 Glass, 1 Boards | Assembler | 60 | 2 | light and warmth indoors |
| **2 Preserves** | 2 Glass, 1 Smoked fish | Assembler | 40 | 4 | a welcome change |
| **2 Matting** | 2 Flax, 1 Rope | Loom | 40 | 1 | firm footing on soft ground |
| **1 Barge** | 10 Boards, 4 Iron, 2 Matting | Assembler | 240 | 4 |  |
| **1 Tide wheel** | 4 Pipe, 2 Cog, 2 Matting | Assembler | 120 | 3 | power |
| **2 Blanket** | 2 Wool cloth, 1 Linen | Loom | 40 | 3 |  |
| **2 Felt** | 2 Wool | Press | 40 | 2 |  |
| **1 Quiet floor** | 1 Felt, 1 Boards | Assembler | 40 | 3 | machines standing on it make less Noise |
| **1 Cableway tower** | 4 Steel, 2 Cog, 2 Rope, 1 Felt | Assembler | 120 | 5 | crosses what roads can't |
| **3 Tonic** | 1 Sugar, 1 Spirit, 1 Bloom | Mixer | 48 | 4 | for long nights |
| **1 Boiler** | 6 Copper, 4 Pipe | Assembler | 120 | 3 | steam power |
| **1 Sun still** | 3 Copper, 2 Brick | Assembler | 120 | 3 | clean water from brine, and power by day |
| **2 Fire bomb** | 1 Sulphur, 1 Spirit | Mixer | 40 | 3 |  |
| **1 Field telephone** | 2 Spares, 1 Copper, 1 Boards | Assembler | 48 | 4 | orders along a wire, can't be copied |
| **1 Engine** *(poor)* | 3 Spares, 3 Steel | Assembler | 120 | 4 | rebuilt |
| **1 Hound** | 1 Engine, 4 Spares, 2 Steel | Assembler | 200 | 4 | fast scout car |
| **2 Repair kit** | 1 Spares, 1 Tools | Assembler | 48 | 4 | crews mend twice as fast |
| **2 Works study** | 1 Copper, 1 Steel, 1 Nitre | Assembler | 56 | 5 | research |
| **2 Medicine** | 2 Bloom, 1 Spirit | Still | 120 | 4 |  |
| **2 Wool cloth** | 3 Wool | Loom | 48 | 2 |  |
| **2 Nickel** | 3 Nickel dust | Furnace | 80 | 2 |  |

## Stage 3: Lines

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **1 Smooth bearing** | 1 Black shell, 2 White metal | Assembler | 80 | 4 | machines that never wear out |
| **4 Salt fish** | 3 Fish, 1 Salt | Oven | 80 | 3 |  |
| **2 Salt** | 6 Brine | Evaporator | 80 | 1 |  |
| **2 Field ration** | 1 Bread, 1 Salt fish, 1 Paper | Assembler | 48 | 4 |  |
| **1 Watch balloon** | 8 Linen, 10 Light gas, 2 Rope | Assembler | 240 | 2 | sees a whole district |
| **1 Hard drill head** | 3 Nickel steel | Assembler | 80 | 3 | extractors a third faster |
| **2 Rubber** *(poor)* | 3 Gum, 1 Charcoal | Mixer | 80 | 2 | soft, wears out |
| **2 Hose** | 1 Rubber, 1 Linen | Assembler | 40 | 4 |  |
| **1 Fire pump** | 2 Hose, 1 Pipe, 1 Cog | Assembler | 80 | 5 | puts out fires, drains trenches |
| **2 Tyre** | 2 Rubber, 1 Iron | Assembler | 80 | 4 | faster trucks |
| **3 Pickles** | 2 Salt, 1 Grain | Evaporator | 80 | 2 | keeps for months |
| **4 Candle** | 1 Wax, 1 Rope | Press | 32 | 2 |  |
| **1 Waxed cloth** | 1 Linen, 1 Wax | Loom | 40 | 2 |  |
| **2 Cold lamp** | 1 Cold light, 1 Wax | Assembler | 48 | 3 | light with no flame, no smoke |
| **1 Crystal bit** | 1 Crystal, 2 Steel | Assembler | 80 | 5 | cuts rock and fused shell |
| **1 Dry store** | 2 Waxed cloth, 1 Boards | Assembler | 60 | 3 | powder kept safe in the wet |
| **1 Dynamo** | 1 Rare metal, 2 Copper, 2 Cog | Assembler | 120 | 3 | power |
| **6 Acid** | 3 Sulphur, 1 Iron, 6 Water | Mixer | 48 | 3 | chemistry starts here |
| **3 Rare metal** | 3 Rare dust, 2 Acid | Mixer | 56 | 3 |  |
| **3 Nickel steel** | 3 Steel, 1 Nickel | Furnace | 64 | 3 |  |
| **3 White metal** | 3 Copper, 1 Nickel | Furnace | 56 | 3 | springs, bearings, instrument cases |
| **2 Barrel** | 1 Nickel steel | Press | 40 | 3 | carries any liquid by belt or truck |
| **1 Tank wagon** | 2 Wagon, 4 Nickel steel, 4 Pipe | Assembler | 160 | 3 |  |
| **1 Pump** | 2 Cog, 2 Pipe, 1 White metal | Assembler | 80 | 3 |  |
| **2 Tar, 2 Light oil, 2 Rock gas, 2 Brine** | 6 Crude | Still | 64 | 1 | the great splitter: use all four or choke |
| **2 Raw wax** | 3 Light oil | Still | 48 | 1 |  |
| **3 Gum** | 2 Rock gas, 1 Light oil | Mixer | 48 | 1 |  |
| **2 Light gas, 1 Sulphur** | 3 Rock gas | Still | 48 | 1 |  |
| **1 Crystal** | 4 Sand, 1 Salt, 2 Water | Evaporator | 160 | 3 | grown, not found |
| **2 Cold light** | 2 Barrow earth, 2 Water | Grower | 240 | 2 | glowing threads from their soil |
| **2 Line study** | 1 Shell plate, 1 Rubber, 1 Wax | Assembler | 64 | 4 | research |
| **2 Resin** | 3 Tar | Still | 48 | 1 |  |
| **3 Rubber** | 3 Gum, 1 Sulphur | Mixer | 60 | 3 |  |
| **5 Resin fuel** | 3 Resin, 1 Spirit | Still | 80 | 3 |  |
| **2 Injector** | 1 Medicine, 1 Glass, 1 Rubber | Assembler | 48 | 6 |  |
| **3 Sweet bread** | 1 Sugar, 2 Flour | Oven | 80 | 2 |  |
| **1 Winter kit** | 2 Wool cloth, 1 Rubber | Assembler | 80 | 4 |  |
| **2 Wax** | 3 Raw wax | Mixer | 48 | 1 |  |
| **1 Coffin** | 3 Steel, 4 Boards, 1 Wax, 1 Wool cloth | Assembler | 200 | 5 | sealed and lined |
| **1 Litter** | 1 Engine, 6 Steel, 4 Shell plate, 2 Rubber, 1 Machine gun | Assembler | 360 | 6 |  |
| **1 Badger** | 2 Engine, 8 Steel, 6 Shell plate, 2 Rubber, 2 Machine gun | Assembler | 440 | 6 |  |
| **1 Demolition charge** | 2 Steel, 3 Powder, 1 Resin | Assembler | 48 | 5 |  |
| **1 Plough** | 2 Engine, 10 Steel, 4 Cog, 2 Rubber | Assembler | 360 | 5 |  |

## Stage 4: Wires

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **3 Wire** | 1 Copper | Press | 16 | 2 |  |
| **3 Sealed wire** | 3 Wire, 1 Wax | Assembler | 24 | 3 |  |
| **2 Lens** | 2 Glass, 1 Crystal | Press | 48 | 3 |  |
| **1 Sight** | 1 Lens, 1 Spares | Assembler | 56 | 6 |  |
| **2 Cold cell** | 2 Cold light, 1 Glass | Mixer | 60 | 3 | lamp and battery |
| **1 Ledger board** | 3 Sealed wire, 1 Rare metal, 1 Crystal, 2 Acid | Assembler | 72 | 5 | control logic |
| **1 Radio** | 1 Ledger board, 2 Sealed wire, 1 Cold cell | Assembler | 100 | 6 |  |
| **1 Motor** | 4 Sealed wire, 2 Iron, 1 Cog | Assembler | 80 | 4 |  |
| **1 Midge** | 1 Motor, 1 Ledger board, 1 Lens, 1 Rubber | Assembler | 120 | 5 |  |
| **1 Wren** | 1 Midge, 1 Demolition charge | Assembler | 140 | 7 |  |
| **1 Gun turret** | 1 Machine gun, 1 Motor, 1 Ledger board, 1 Sight | Assembler | 200 | 6 |  |
| **1 Field gun** | 8 Steel, 2 Cog, 1 Sight, 2 Rubber | Assembler | 320 | 6 |  |
| **2 Field shell** | 2 Steel, 5 Powder, 2 Casing | Press | 60 | 5 |  |
| **1 Hauling drone** | 1 Motor, 1 Cold cell, 2 Ledger board, 2 Shell plate | Assembler | 240 | 6 |  |
| **1 Line frame** | 1 Works frame, 1 Motor, 1 Ledger board | Assembler | 200 | 7 | machines four times as fast |
| **1 Quiet fitting** | 2 Rubber, 1 Wool cloth, 1 Resin | Assembler | 60 | 5 | machine upgrade: less Noise |
| **2 Wire study** | 1 Motor, 1 Cold cell, 1 Paper | Assembler | 72 | 7 | research |

## Stage 5: Heavy

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **1 Hot furnace** | 12 Fire brick, 6 Steel | Assembler | 240 | 5 | furnaces that run on Kiln heat |
| **1 Heat main** | 2 Fire brick, 4 Pipe | Assembler | 120 | 4 | carries heat like water |
| **1 House stove** | 1 Fire brick, 2 Iron | Assembler | 80 | 4 |  |
| **1 Gun barrel** | 2 Heavy steel, 1 Cog | Press | 160 | 4 |  |
| **1 Siege mortar** | 1 Gun barrel, 6 Steel, 2 Boards | Assembler | 240 | 4 | slow, very heavy |
| **1 Great shell** | 6 Steel, 20 Powder, 4 Casing | Press | 240 | 5 | for the siege mortar. Roofs, towers, great bodies |
| **3 Heavy concentrate, 1 Tailings** | 4 Heavy ore, 2 Water | Washer | 64 | 2 |  |
| **2 Fire clay** | 2 Clay, 1 Tailings | Mixer | 48 | 3 |  |
| **1 Heavy study** | 1 Heavy steel, 1 Nickel, 1 Fire brick | Assembler | 80 | 5 | research |
| **2 Heavy steel, 1 Slag** | 3 Heavy concentrate, 2 Steel | Furnace | 120 | 4 |  |
| **2 Fire brick** | 3 Fire clay | Kiln | 48 | 3 |  |
| **2 Tank plate** | 2 Heavy steel, 2 Shell plate, 1 Fire brick | Press | 120 | 6 |  |
| **1 Heavy engine** | 2 Engine, 2 Spares, 2 Nickel steel, 1 White metal | Assembler | 240 | 4 |  |
| **1 Ox** | 1 Heavy engine, 10 Tank plate, 6 Rubber, 2 Sight, 1 Radio, 6 Sealed wire | Assembler | 960 | 8 | main battle tank |
| **2 Tank shell** | 2 Heavy steel, 6 Powder, 2 Casing | Press | 80 | 6 |  |
| **3 Lift fuel** | 4 Light gas, 1 Resin fuel | Mixer | 80 | 4 |  |
| **2 Air alloy** | 2 Nickel, 2 Rare metal, 1 Light gas | Furnace | 120 | 4 |  |
| **1 Lifter Mach 1** | 2 Heavy engine, 8 Air alloy, 4 Motor, 1 Radio, 4 Rubber | Assembler | 960 | 7 |  |
| **1 Billygoat** | 2 Heavy engine, 8 Air alloy, 2 Motor, 1 Sight, 2 Machine gun | Assembler | 800 | 6 |  |
| **1 Ward** | 4 Cold cell, 2 Crystal, 1 Ledger board, 1 Heavy steel | Assembler | 240 | 8 |  |
| **2 Tender shell** | 2 Heavy steel, 12 Powder, 1 Ledger board | Assembler | 240 | 8 | fired from orbit by calls |
| **1 Lift charge** | 10 Lift fuel, 1 Crate, 1 Ledger board | Assembler | 160 | 8 | sends one load to the Tender |

## Stage 6: Great Works

| Makes | From | Machine | Seconds | Raw materials behind it | Note |
|---|---|---|---|---|---|
| **1 Bore section** | 20 Heavy steel, 4 Heavy engine, 6 Motor, 20 Fire brick | Heavy works | 1200 | 7 |  |
| **1 Lift ring** | 20 Air alloy, 6 Motor, 10 Ledger board, 20 Sealed wire | Heavy works | 1200 | 5 |  |
| **1 Dam gate** | 60 Mortar, 20 Heavy steel, 20 Brick, 2 Motor | Heavy works | 1200 | 7 |  |
| **1 Deep charge** | 100 Powder, 20 Heavy steel, 10 Ledger board, 10 Ward | Heavy works | 2400 | 8 |  |
| **1 Return yard** | 20 Brick, 10 Glass, 6 Paper, 4 Pipe, 2 Linen | Heavy works | 800 | 5 | gives matter back. No Registry plan exists for it |

## What real goals cost

Whole machines, working all day, with no credit for by-products. Power and fuel are extra.

### Day 10: 60 people, growing, 20 Dirts

- **Goal:** 120 Bread, 6 Dressing, 1 Bedding, 200 Belt, 40 Arm, 16 Machine frame, 300 Brick, 40 Trench set, 60 Field study, 6 Service rounds, 10 Grenade, 1 Plain coffin
- **Raw a day:** 1137 Iron ore, 565 Stone, 344 Water, 255 Grain, 126 Timber, 111 Flax
- **Extractors:** 11 in all (2 Grain, 1 Water, 2 Flax, 1 Timber, 3 Iron ore, 2 Stone)
- **Machines:** 44 in all (9 Assembler, 8 Press, 6 Furnace, 4 Kiln, 4 Washer, 4 Grower, 2 Loom, 2 Crusher, 1 Oven, 1 Mill, 1 Still, 1 Saw, 1 Mixer)
- **Different raw materials:** 6

### A garrison of 100, one hard night

- **Goal:** 30 Service rounds, 60 Mortar bomb, 60 Grenade, 60 Dressing, 200 Field ration
- **Raw a day:** 453 Water, 328 Copper ore, 264 Timber, 240 Barrow earth, 225 Crude, 218 Grain, 152 Iron ore, 40 Flax
- **Extractors:** 9 in all (1 Copper ore, 1 Water, 1 Barrow earth, 1 Timber, 1 Iron ore, 1 Flax, 2 Grain, 1 Crude)
- **Machines:** 34 in all (7 Press, 4 Furnace, 4 Washer, 4 Assembler, 2 Saw, 2 Still, 2 Oven, 2 Mill, 2 Grower, 1 Mixer, 1 Crusher, 1 Kiln, 1 Loom, 1 Evaporator)
- **Different raw materials:** 8

### One battle for a garrison's guns (ARTILLERY.md 3)

- **Goal:** 250 Field shell, 48 Sower rocket, 20 Smoke head
- **Raw a day:** 533 Timber, 518 Water, 437 Copper ore, 402 Barrow earth, 357 Iron ore, 30 Crude
- **Extractors:** 9 in all (1 Iron ore, 1 Water, 2 Timber, 2 Barrow earth, 2 Copper ore, 1 Crude)
- **Machines:** 33 in all (8 Furnace, 7 Press, 6 Washer, 3 Kiln, 3 Saw, 2 Mixer, 2 Crusher, 1 Assembler, 1 Still)
- **Different raw materials:** 6

### One Ox tank a day

- **Goal:** 1 Ox
- **Raw a day:** 85 Water, 61 Crude, 58 Barrow earth, 45 Iron ore, 35 Heavy ore, 32 Stone, 24 Copper ore, 21 Timber
- **Extractors:** 8 in all (1 Iron ore, 1 Water, 1 Timber, 1 Copper ore, 1 Heavy ore, 1 Barrow earth, 1 Stone, 1 Crude)
- **Machines:** 45 in all (8 Assembler, 8 Furnace, 7 Mixer, 6 Press, 5 Washer, 3 Still, 2 Kiln, 2 Crusher, 2 Evaporator, 1 Saw, 1 Grower)
- **Different raw materials:** 8

### One sealed coffin a day

- **Goal:** 1 Coffin
- **Raw a day:** 7 Crude, 5 Timber, 4 Iron ore, 3 Water, 2 Grain
- **Extractors:** 5 in all (1 Iron ore, 1 Water, 1 Timber, 1 Crude, 1 Grain)
- **Machines:** 11 in all (2 Furnace, 2 Still, 1 Assembler, 1 Washer, 1 Kiln, 1 Saw, 1 Mixer, 1 Loom, 1 Grower)
- **Different raw materials:** 5

### Ten new soldiers in trench suits, with their weapons

- **Goal:** 10 Trench suit, 8 Service rifle, 1 Machine gun, 2 Sergeant's pistol, 1 Launcher, 20 Grenade, 10 Smoke tin
- **Raw a day:** 296 Barrow earth, 231 Water, 116 Iron ore, 70 Flax, 60 Grain, 45 Crude, 22 Timber, 15 Copper ore
- **Extractors:** 8 in all (1 Iron ore, 1 Water, 1 Flax, 1 Barrow earth, 1 Grain, 1 Crude, 1 Timber, 1 Copper ore)
- **Machines:** 30 in all (8 Assembler, 4 Washer, 4 Press, 3 Furnace, 3 Loom, 2 Still, 2 Grower, 1 Saw, 1 Kiln, 1 Mixer, 1 Crusher)
- **Different raw materials:** 8

### Year three: 600 people, three garrisons, steady research, two tanks a day

- **Goal:** 1200 Bread, 60 Dressing, 10 Bedding, 600 Belt, 120 Arm, 48 Machine frame, 900 Brick, 120 Trench set, 300 Field study, 300 Works study, 300 Line study, 300 Wire study, 90 Service rounds, 180 Mortar bomb, 180 Grenade, 600 Field ration, 60 Field shell, 120 Rail, 2 Ox, 60 Tank shell, 4 Coffin, 40 Injector
- **Raw a day:** 4833 Water, 3876 Crude, 3392 Iron ore, 2161 Barrow earth, 2011 Grain, 1976 Stone, 1718 Copper ore, 1596 Timber, 510 Flax, 190 Heavy ore
- **Extractors:** 63 in all (13 Grain, 4 Water, 5 Flax, 5 Timber, 9 Iron ore, 5 Stone, 5 Copper ore, 6 Barrow earth, 10 Crude, 1 Heavy ore)
- **Machines:** 284 in all (52 Assembler, 40 Washer, 38 Furnace, 37 Press, 27 Still, 17 Mixer, 14 Grower, 13 Oven, 13 Kiln, 10 Mill, 7 Saw, 7 Crusher, 6 Loom, 3 Evaporator)
- **Different raw materials:** 10

### A full planet: 1,500 people, six garrisons, all research, orbit, air

- **Goal:** 3000 Bread, 150 Dressing, 25 Bedding, 1600 Belt, 320 Arm, 128 Machine frame, 2400 Brick, 320 Trench set, 1000 Field study, 1000 Works study, 1000 Line study, 1000 Wire study, 1000 Heavy study, 180 Service rounds, 360 Mortar bomb, 360 Grenade, 1200 Field ration, 300 Field shell, 200 Rail, 6 Ox, 300 Tank shell, 1 Lifter Mach 1, 1 Billygoat, 60 Tender shell, 20 Lift charge, 30 Trench suit, 12 Coffin, 200 Injector, 10 Hauling drone, 6 Gun turret
- **Raw a day:** 22265 Water, 18684 Iron ore, 14586 Crude, 7994 Stone, 7889 Barrow earth, 5930 Heavy ore, 5921 Copper ore, 5410 Timber, 5089 Grain, 1755 Flax
- **Extractors:** 249 in all (32 Grain, 14 Water, 17 Flax, 17 Timber, 47 Iron ore, 20 Stone, 15 Copper ore, 20 Barrow earth, 37 Crude, 30 Heavy ore)
- **Machines:** 1023 in all (194 Washer, 178 Assembler, 170 Furnace, 100 Still, 97 Press, 64 Mixer, 49 Kiln, 45 Grower, 29 Oven, 25 Saw, 22 Mill, 22 Crusher, 16 Loom, 12 Evaporator)
- **Different raw materials:** 10
