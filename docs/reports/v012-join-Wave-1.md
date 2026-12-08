# v0.1.2 join, Wave 1

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Done.

## Joined (in order)
1. `track/v012-mixamo` (B11; its report has a Review section, so that run had finished): the 39-joint Mixamo skeleton, every human clip from Mixamo. Clean merge.
2. `track/v012-economy`: clean.
3. `track/v012-bugs`: one conflict, `BattleSim.War.View.cs` `Now()`: economy added `Beds`/`Enough`, bugs added `Pair` to the same `BuildingNow` line. Kept all three.
4. `track/v012-bugart`: two conflicts.
   - `BattleSim.Muster.cs`: bugs added a method `MasonKind()` (looks up `bug_mason` by name), bugart a constant `MasonKind = 14` (used in a pattern match in `BattleSim.Men.cs`). Kept the constant, dropped the method; `bodies.json` has `bug_mason` at 14.
   - `GAME_BIBLE.md`: both added a section 8.16. Economy keeps 8.16, bug bodies became 8.17.
5. `track/v012-night`: `GAME_BIBLE.md` again: day and night is now 8.18.
6. `track/v012-warart`: `GAME_BIBLE.md` again: war art is now 8.19. Cross-references updated in the bible, the night, bugart and warart reports, and the Blender scripts (`tools/blender/bugs/{bier,guard,mason,taper}.py`, `tools/blender/war/build_defences.py`).

No joint file except `WarView.cs` changed (economy's and bugs' new `BuildingNow` fields, from C0). `View.cs` untouched.

## Named human clips converted (economy's list; the other tracks named none)
With mixamo's `tools/blender/mixamo_clips.py`; every converter check passes (slide, under ground, seam, bent joints, decode).
| Act | Clip | Mixamo |
|---|---|---|
| SetDown | `worker_set_down` | 0724 Dropping, first half |
| Carry | `worker_carry_box` (box at the chest) | 0605 Jogging With Box |
| Carry2 | `worker_carry` (sack on the shoulder; kept its old name) | 0550, as before |
| TeamCarry | `worker_team_carry` | 0550 |
| Feed | `worker_feed`, now tipping a sack into a hopper (rations are gone) | 0430 Throw Object (was 0617, eating a ration) |
| stopped carrier | `carry_idle` (box), `carry_idle_sack` (shoulder), worker and the four soldiers | 0635 Box Idle; 0631 Carrying Idle |

- Converter knows `SetDown`, `TeamCarry` and Carry's box/sack pair, so a full rerun writes the same acts.
- Picture: `CrowdKind.CarryIdle`/`CarryIdleSack`; a carrier who stops plays the hold that fits his load instead of a walk frozen mid-step (`CrowdPart`).
- New files listed in `tools/release_needs.d/join-wave1.txt`.

## Build and checks
- Solution builds, 0 errors.
- Only my part was checked: `B11ClipTests` and `B11SkeletonTests` (11 pass). Broken once on purpose: one soldier's `carry_idle` taken away, and the extras check failed.

## Questions for the owner
- None new. The economy report's "humans W5" for these clips is now done here.
