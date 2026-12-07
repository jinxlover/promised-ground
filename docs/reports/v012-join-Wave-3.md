# v0.1.2 join, Wave 3

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Done.

## Mixamo
`track/v012-mixamo` was already merged in Wave 1 (no commits beyond `v012`). Nothing to join.

## Joined (in order)
1. `track/v012-drive`: clean.
2. `track/v012-defences`: clean.
3. `track/v012-kills`: clean.
4. `track/v012-app`: one conflict, both kept. `BattleSim.cs` (the tick): kills' `Kills()` after the bodies and app's `Recorded()` at the end are both on the line.
5. `track/v012-cutaway`: three conflicts, both kept, and one break after.
   - `CrowdPart.cs` slot: kills' `Holder, MoveWas, MoveT` and cutaway's `InRoom, RoomOf, RoomLift` side by side.
   - `CrowdPart.cs` `PlaceOne`: cutaway's skip for a man above a building's cut, then kills' "after the bug that holds him" and `HeldBy`.
   - `PlacesPart.cs` `Dispose`: cutaway clears its cut table; defences' `_beams` is disposed.
   - `InterfaceData.cs`: app's `App`, `Palettes` and cutaway's `Cutaway` blocks.
   - Break: defences and cutaway both added a `_piecesHash` to `PlacesPart` (different things). Cutaway's is now `_cutPiecesHash`.

No joint file's meaning changed. `View.cs` was not touched.

## Named human clips (drive's and kills' lists; defences, app and cutaway named none)
Converted with mixamo's `tools/blender/mixamo_clips.py` for the four soldiers (and the worker where he needs it). Every converter check passes.
| Clip | Mixamo | Notes |
|---|---|---|
| `board_climb` (act Board) | 0678 Starting To Climb Onto A Box | rifle slung while he climbs |
| `board_wait` | 0020 Rifle Idle Looking Around | standing in the boarding queue (`CrowdKind.BoardWait`, `CrowdPart`) |
| `knocked_back` | 0911 Knocked Out | rifle held to the chest; worker too |
| `knocked_forward` | 0473 Fall Flat | 0913 was tried: he turns and falls backwards, so the spare was used |
| `knocked_right` / `knocked_left` | 0903 Falling Down, and the same mirrored | 0415 falls straight back, not to a side. The converter has a new `mirror` setting |
| `killed_burning` | 0368 Being Electrocuted, frames 60-215 | flails, then goes down; worker too |
- Men's kill clips: `tools/killbake --holds` run on the Mixamo skeleton: 33 `killed_<move>` and `torn_lower`, shared by every human (same skeleton). The holds it wrote into kills.json came out the same.
- New files are listed in `tools/release_needs.d/join-wave3.txt`.
- Not wired by any track: the getting-up moves after a knock (0762, 0323, 0324). Nothing loads them, so they were not converted.

## Build and checks
- The solution builds with 0 errors after each join and at the end.
- Conflicts in `PlaceOne` combined two tracks' logic, so cutaway's and kills' picture checks were run once: 14 pass.
- My part: `B11ClipTests` now also needs Board, the boarding wait, and every man's kill, knock and burning clip on every soldier. Broken once on purpose (a knock clip taken away): it failed. All B11 and kill picture checks pass (16); `V012KillTests` pass (7).

## Questions for the owner
- Knocks to the side: Mixamo has no clean sideways fall, so a side knock throws him back and to that side. Fine?
