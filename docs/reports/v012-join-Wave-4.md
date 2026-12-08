# v0.1.2 join, Wave 4

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Done.

## Mixamo
`track/v012-mixamo` was already merged (Wave 1); no commits beyond `v012`. Nothing to join.

## Joined (in order)
1. `track/v012-rooms`: no conflicts.
2. `track/v012-armour`: one conflict, both kept. A squad's "doing" line (`BattleSim.Orders.cs`): armour's "On fire / Tracks broken / No driver" first, then rooms' "Clearing 3 of 12 / Holding the windows".
3. `track/v012-squads`: one conflict, both kept. The bodies-out loop (`BattleSim.cs`): squads moved the stall count to `Move.cs` (every tick); rooms' "nobody sees through walls" stays.
4. `track/v012-vehiclelook`: one conflict, both kept. Smoke points (`CrowdVehicles.cs`): armour's Ox and howitzer-tank wreck smoke, and vehicle-look's tank smoke points from their sidecars.
5. `track/v012-uibuild`: no conflicts.
6. `track/v012-rtsui`: three conflicts.
   - `interface.json`, `InterfaceData.cs`: both kept (ui-build's card follow, low stock, flow; rtsui's sight, rts, small-map size).
   - `KeyMap.cs`: both tracks took Enter in the W A S D keys. "Drop last waypoint" keeps Enter in both layouts. "Next idle building" keeps ' in the classic keys and moves to the keypad's point ("Num .") in W A S D, where every letter is taken. The Keys page can catch that key.

## Fixed after the joins
- **Ctrl+click a building, done twice.** ui-build's panel took the click first, so rtsui's group never filled. Now there is one group. ui-build's Ctrl+click also fills `PlayContext.ChosenBuildings`, so building number keys and "Look at selected" see it. A group recalled by a number key becomes the panel's group too.
- **Machine cards named the wrong parts.** They read `armour.json` by body kind, and two truck layouts share the body "truck". They now ask the rules (`IWar.CopyModules` with the vehicle's layout), which is armour's own list. The loose reader is gone.
- **Many squads, one click.** Both tracks built it. The rules' `LineUp` (squads) is used. rtsui's window line runs only if the rules give back nothing. It is not removed.
- **Icon sheet** made again (`make_icons.py`): armour's module icons, ui-build's order icons, rtsui's idle icons, vehicle-look's howitzer tank. `V011CardTests` (it failed before the sheet was remade) now passes.

## Named human clips (rooms' and armour's lists; squads, vehicle-look, ui-build and rtsui named none)
Converted with `tools/blender/mixamo_clips.py` for the four soldiers. Every converter check passes.
| Clip | Act | Mixamo | Notes |
|---|---|---|---|
| `stack_door` | Stack | 0015 Rifle Kneel Idle | |
| `enter_room` | EnterRoom | 0041 Rifle Side Step | through the door and along the wall; no travel of its own |
| `window_aim` | WindowAim | 0026 Rifle Kneel To Aim | kneels under the sill, rises to aim |
| `ramp` | Ramp | 0044 Quickly Walk Forward With Rifle | 0474 Running Up Stairs failed the seam and ground checks (its feet climb steps) |
| `ride_aim` | Aim on a bench | 0797 Aim Pistol While Sitting | armour's spare: its first pick (0026) is a kneel, wrong on a seat |
| `ride_fire` | Fire on a bench | 0775 Sitting Gun Motion | armour's spare, for the same reason |
- Rooms' acts are in the converter's act list, so `body.json` maps them. Ramp plays at the man's speed.
- `ride_aim` and `ride_fire` are extras. `CrowdPart` plays them for a man on a vehicle (Carrier) who aims or fires.
- `B11ClipTests` also checks the four rooms acts and the two bench clips on every soldier. Broken once on purpose (one clip taken away): it failed.
- New files are listed in `tools/release_needs.d/join-wave4.txt`.

## Build and checks
- The solution builds with 0 errors after the joins and at the end. No new warnings.
- Run once, after the fixes. All pass:
  - `B11ClipTests` (6)
  - `V012ContractsTests`, `V012BuildUiTests`, `V012RtsUiTests` (15)
  - `V011CardTests` (2)
  - `V012RoomTests`, `V012SquadTests`, `V012ArmourTests` (18)
- `View.cs` was not touched.

## Questions for the owner
1. In the W A S D keys, Enter now drops the last waypoint, and "Next idle building" is on the keypad's point. Fine, or do you want them the other way round?
2. A rider aiming from a bench uses a seated pistol aim with the rifle in his hand. Mixamo has no seated rifle aim. Fine?
