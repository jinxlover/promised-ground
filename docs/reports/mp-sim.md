# mp-sim (v0.3 online, Wave 1): report

The rules' side of an online war: two seats, the far side's own view, the far player's orders, the ground record.
Worktree `E:/Dirtside-data/wt/mp-sim`, branch `track/mp-sim`, cut from `c05e4d22`. Contract: `E:/Dirtside-data/mp-prep/contract.md`.
No tests written or run, the game never run. Build only.

## Status: done
- [x] Seats: `PlayedByPerson` (here, or far and not left); every "a person plays the bugs / the computer plays the ship" switch asks it
      (Hive files, War.cs, Aide seat, HumanMind, SwarmLeaves). `PersonLeft` / `PersonBack` for the far seat, both sides.
- [x] `ShowFor`: the far side's bodies, places, its own dead-as-last-seen memory and the happenings it may see, through its eyes; writes
      nothing the host's own view writes. The bugs' eyes are stepped whenever a person has the bugs' seat.
- [x] `GiveAs`: every field checked (kind, shape, dir, every number finite and on the map, groups / buildings / bodies the side's own,
      What and lesson ranges). Bugs only get the Hive's orders, the ship only its own.
- [x] `SteerAs` / `SteeringOf`: only the ship's bodies can be driven, so the one hand belongs to whoever plays the ship.
- [x] Side asks: through the asker's eyes; a group, building or kind not its own gets the plain "no"; a build refused by an enemy building
      it hasn't found reads as free. Under `ViewFrom(far)`: group list, `Building`, `CopyStore`, `CopyQueue` keep to what that side may know.
- [x] Ground record at the rules' callers (`Battle/BattleSim.Ground.cs`): heights, liquid, waited slumps (Settle), feet, wear, scorch.
      Held back where the far side doesn't watch, let out twice a second. `GroundOps.Replay`, `Earth.SetHeights`, height numbers.
- [x] Quiet on both sides (each seated side's clash and losses). Cheats, "show all" and changed numbers refused while online.
- [x] `GroundOf` on one thread. docs/ONLINE.md section 11.
- [x] Build: `dotnet build Dirtside.sln -c Release`: 0 errors; no warning in any file I touched (23, all older).

## Review fixes (second pass)
- Blocker fixed: `Battle/BattleSim.Change.cs`: my v0.3 note had commented out the rest of the line (size check, recording door,
  `_d = to`). Now a `/* */` note; changed numbers work again in every war that isn't online, exactly as in v0.2.1.
- Resume fixed: setting `Online` on a war saved while the guest was away gives their side back (`PersonBack(far)`), so the guest isn't
  locked out. If the guest then doesn't come, NetHost calls `PersonLeft(far)` as for any drop.
- `GiveAs`: one vehicle told by its body (Group -1, Man its own body: Move, Stop, Hold, Reverse, Face, Unload) now passes the checks.
- Ground: a waited slump (Settle) stays held while its held crater (Flags 1) lies near, so the guest never slumps before the crater.
  Held changes are still looked at twice a second, right after the eyes, which is the only time "watched" changes; ONLINE.md 11 says so.

## Joint-file lines
- View.cs, WarView.cs, SideView.cs: unchanged.
- Earth/Earth.cs: `Crater` gained a private overload saying how its slump goes (the public one is unchanged).
- Battle/Footing.cs: `Settled` (told of each waited slump done), `[Save.Made]`.

## Outside my list
- docs/ONLINE.md: only the new section 11 (as the contract allows).

## Contract changes (none to frozen files)
- `GroundOps.Replay` and `Earth.SetHeights` keep their void signatures; `TryReplay` / `TrySetHeights` added (bool: taken or refused).
- `GroundOpKind.Scorch` appended. Replay also does soil ops (Trample, Wear, Scorch); no check compares soil.
- `GroundBook.HoldsIn(box)` and `GroundBook.SoilOnly(kind)` added; held list is a ring now (same public members).
- `SideShown` places made with room for `MostBuildings + 128` (guns and buildings both fit).
- `GiveAs` checks the fields for the side here too. Ground happenings in `FarShown` only where the far side watches.

## For netwar and the lead
- `FarShown` is valid right after `Step`; ground happenings in it are for sound and effects only. Heights come from `GroundBook.Copy`.
- Before sending a page whose height number differs, ask `GroundBook.HoldsIn`; a page the host lacks goes as `Earth.Untouched` cells.
- A host war loaded for Resume starts with an empty GroundBook: changes held before the save are lost, so the first page mending
  may show those few places (small leak, accepted).
- `PersonLeft(far)` when the guest is gone (the computer takes over at once), `PersonBack(far)` on rejoin. Both between steps.
  On Resume, setting `Online` already hands the side back; call `PersonLeft(far)` if the guest isn't there yet.
- `GroundOf` builds a whole war on one thread: call it off the window thread.
- Wars against the computer, as humans or as bugs: every switch gives what it gave in v0.2.1 (with no far seat, `PlayedByPerson(side)`
  is exactly `side == PlayerSide`, and the seat helpers equal v0.2.1's BugWar). Saves gain the far side's memory fields.
