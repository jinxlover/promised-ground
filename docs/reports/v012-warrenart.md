# v0.1.2 warrenart (wave 2): Warrens, the Hive inside, our buildings' insides, rooms files

Branch `track/v012-warrenart`, worktree `E:/Dirtside-data/wt/v012-warrenart`, cut from `v012` after the wave 1 join (dc3a79a). Done.

## Done
- **GAME_BIBLE 8.21** register rows first: Warren, fallen Warren, air hole, throat, egg comb, young, our flag, the Hive inside, the heart, our buildings inside.
- **Warrens** (`tools/blender/bugworks/stacks.py`): low (2 floors), mid (3), tall (5), two of each (`warren_low` and `warren_low_2`, ...), each with its ruin (`warren_low_ruin`, `warren_low_2_ruin`, ...). Clearly storeyed: every floor a thick bulging band, lumpy and packed in cells, its own row of round air holes with resin rims, a ledge where it meets the narrower band above; dark crusted shell low with turf and lichen at the foot, pale paste high; a domed crown (two lobes on the second of each) with breathing chimneys (mist by day, glow at night). Inside: a hall round an open shaft with a spiral ramp round a paste pillar (one turn a floor), a ring of rooms off the hall through round throats, partitions, floors and ceilings, walls with thickness and dark inner faces. Ground floor guard rooms hold the throats out. Room dressing: sealed pots (larder), stacked plates (store), sleeping hollows (rest), warm sap floor (nursery), a bench (guard). Ruins: top floors gone, ragged rim with turf, rubble rooms, no mist or glow. Shapes in `data/battle/stacks.json` `"looks"` (art only; the numbers check skips it).
- **Eggs and young**: `warren_eggs`, `warren_young` and their `_broken` pieces (pale eggs in a paste cradle; three pale grubs; split shells and spilled sap).
- **Our flag**: `our_flag` (black strip, white band, orange edges, iron rod and weight bar; no emblem). Hangs below its origin, rod along +Z.
- **The Hive** (`tools/blender/bugworks/hive_inside.py`; `build_works.py` hands the hive to it): the mound at true scale (36 m across, 14 m high), four real gate throats, a ring corridor round the heart's wall with 12 rooms off it (nurseries, larders, stores, guard rooms for the elite guards), four ramps up to a gallery round the chamber and 8 rooms under the shell, the open ribbed chamber in the middle. The Great Comb, path, chimneys, nursery domes, store, Turning place and Name wall kept, lighter. 29 rooms. The war-won ruin stays `build_works.py`'s.
- **The heart**: `hive_heart`, `hive_heart_hurt`, `hive_heart_torn`, `hive_heart_dead` (lobed sap body under shell plates, copper veins, resin cords, a warm bed; plates crack off, sap runs, it opens and slumps, then lies grey).
- **Our buildings** (`humans/build_war.py`, `war/build_homes.py`): ammunition works, gun works, fitting hall, repair depot and Block. Windows opened as loopholes (glass gone, sills at a man's chest), inner faces with the openings, floors; iron galleries round the works' machines with iron stairs (ammunition and gun works: a U gallery; repair depot: a loft); machines inside (filling presses and benches; barrel lathe, carriage, forge; forge and anvil). The Block: four storeys, each a room at each end and a stair hall, inner walls with doorways, floors, a switchback of iron stairs. Exteriors otherwise as approved; cards re-rendered. Bunker and hospital untouched.
- **Rooms files** (`tools/blender/rooms.py`): markers named as B17 1.7 (`room_<n>`, `door_<a>_<b>`, `stair_<a>_<b>`, `win_<n>_<k>`, `slot_<n>_<k>`, `egg_<n>_<k>`, `flag_<k>`, `heart`) laid while each model is built, written as `assets/places/rooms/<file>.rooms.json` by the same run: 12 Warrens, the Hive, the five buildings (18 files). Format in `rooms.py`'s header.
- **Rules side** `src/Dirtside.Sim/Battle/RoomFile.cs`: the files are built into the rules (`Dirtside.Sim.csproj` embeds them); `RoomFile.Of(name)`, `Problems()`, `Reached()`, `NextHop()` (32 x 32), and `FileOf(kind, number)`: an odd-numbered Warren uses its second model and rooms.
- **Renderer** `PlacesPart.cs`: draws an odd-numbered Warren with its second model and that model's ruin (`PlaceFiles.SecondOf`, the same rule).
- `check_assets.py`: budgets for the new places (Warrens large, pieces small, heart medium); Warrens checked as bug works. `kit.arch_wall` and `build_war.wall` gained an optional `segs` (fewer arch points; nothing else changes).
- `tools/release_needs.d/warrenart.txt`: the 22 new places and the new hive.place.

## Checks (each run with `run.py --max 3`, each seen failing once)
- `RoomFileTests.Every_rooms_file_loads_and_every_room_is_reachable`: every file loads, at most 32 rooms, slots in every room and inside it, every room reachable from an outer doorway, next-hop agrees with a walk. Broken once: the outer doorway taken out of `warren_low.rooms.json`; it failed naming it.
- `RoomFileTests.The_check_names_a_broken_rooms_file`: no way in, a room cut off, a room with no slots, 33 rooms: each named.
- `WarrenModelTests`: both Warrens of each size, their ruins, the eggs and young pieces, the flag and the four hearts load with three shrinking levels under 25000 triangles; the second is drawn. Broken once: `warren_young_broken.place` hidden; it named it.
- Also run once (others' checks now covering my files): `NoStandInPlacesTests.NoBugKindIsDrawnAsBoxesOrAStandIn` (passes now the Warrens exist), `PlaceTests.EveryPlaceLoadsWithThreeShrinkingLevels`, `ChangeTests.EveryNumberIsDescribed...` (stacks.json). Every build script ran `check_assets` place checks: all pass.
- Release build: no new warnings.

## For the join and later tracks
- **View.cs**: not changed.
- **cutaway W3**: draw eggs from the rooms file's `eggs` (`piece` whole, `piece + "_broken"` when its `bit` is set in `BuildingNow.EggsGone`), our flag at a `flags` point (`our_flag`, yaw `atan2(out.x, out.z)`) when `Flag`, and the Hive's heart (`heart.pieces` by its health) at `heart.at`. All points are in the model's frame: turn by the building's yaw. `PlacesPart.cs` now has `_twoOf`/`_twoRuinOf`/`Pick` for the second Warren: keep them when the cut goes in.
- **rooms W4**: read rooms with `RoomFile.Of(RoomFile.FileOf(kind, number))`. Room kinds: hall, rest, nursery, larder, store, guard, heart (Hive), gallery (Hive and ours), floor, room (ours). Hive guard rooms are where the elite guards rest. Windows of our halls are listed once per room that can use them (ground floor and gallery share an opening). No windows in the Hive (it is shut in its shell; its gates and the gallery over the chamber are where men fight).
- `Dirtside.Sim.csproj` embeds `assets/places/rooms/*.rooms.json`.

## Clips for the humans track
None made by this track (models only). For rooms W4, Mixamo candidates in `E:/Mixamo/incoming` (log_partial numbers): 559 walking up the stairs, 474 running up stairs, 244 crouch look around corner, 41 and 53 rifle side step, 15 rifle kneel idle, 26 rifle kneel to aim, 5 rifle stand to kneel, 150 toss grenade, 321 gunplay (duck and look round), 284 sprint to wall climb.

## Please try (owner)
1. Fly the camera over a colony: the Warrens stand beside the nests, two of each size and their fallen ones (once the maps and rooms tracks place them).
2. Close up on a Warren: count its floors by the bands and rows of holes; the second of each size has a two-lobed crown.
3. Look at the Hive close up: four open gates, the comb on its crown.
4. Look at the Block, ammunition works, gun works, fitting hall and repair depot: the windows are open.
5. Once the cutaway and rooms tracks are in: cut a Warren and the Hive open, see the rooms, the ramp, the eggs, and the heart in its chamber.

## Questions for the owner
1. Opening the windows of our buildings takes away their amber glass by day; at night the lamps inside light them. Keep the open windows, or keep glass on the buildings nobody is in?
2. The Hive's ruin (after the war is won) is still the old split mound. Should it show the new inside broken open?
3. The Hive has no air holes: men inside fight at its gates and from the gallery over the heart. Should it have holes to fire out of, like a Warren?

## Review (wave 2 review, 7 December)
- **Fixed: the Hive had no nurseries and no eggs.** Its ring of rooms set the gate rooms to guard rooms after picking kinds, and three of the four gate rooms were the nurseries, so the rooms file had no nursery and no eggs (the report said it had). Kinds reordered so the gate rooms are the guards': now 3 nurseries with 12 egg and young points, 6 guard rooms (4 at the gates), 3 stores, 2 larders. `hive.place` and `hive.rooms.json` built again by `hive_inside.py`.
- **Fixed: a doorway listed as a window.** The loading doors of the ammunition works and the gun works were also written as windows with a sill of 0 (men sent to the windows could stand in the door). `windows_of` skips an opening that comes down to the floor. Both rooms files built again (the models came out the same).
- Checked and left: Warrens' floors, holes, eggs and young on the ground floor, flags on every Warren, room counts under 32, the second Warren drawn and its ruin, budgets and sizes in `check_assets.py`, release list. The fitting hall has no gallery: one 3.5 m storey with racks, nothing to walk round.
- Run once after the fixes: `RoomFileTests` (2 passed). Both build scripts' own place and rooms checks passed.
