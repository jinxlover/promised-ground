# v0.1.1 track bugrules (wave 2): done

Worktree `E:/Dirtside-data/wt/v011-bugrules`, branch `track/v011-bugrules`, cut from `v011` 7fcb91e. The rules live in the new
`src/Dirtside.Sim/War/BattleSim.War.BugRules.cs`.

## Done
- **Every weapon hurts buildings, by its `vsBuildings`** (weapons.json, C0's numbers). Rounds and bursts at a wall count the shooter's
  weapon (`Fight.cs` Wall -> `WallStruck`); blasts count what burst (`BlastVs`: shells, mortar bombs, grenades, rockets, Sower rockets).
  Bugs' teeth unchanged.
- **Flame burns buildings.** Our flamer's gout (`Flame.cs` Torch, hand-held too), a flamer told to attack a wall (throws his gout),
  the Sower's fires once a second (`Fires.cs`) and a Flame bug's fire (`Fight.cs` Burn, on ours). Armour doesn't stop fire;
  `flamer.vsBuildings` sets how much. Lines (trenches, banks, fences) and bug holes don't burn.
- **Char only when burnt.** A bug work that flame brings down is marked `Burnt`; only a burnt bug work leaves char (`Wreck`).
  Ours always do, as before.
- **No grey wear round bug works** (`Finish`), and none round a burrow (`hive.json burrowHeap.worn` set to 0).
- **No mound under any bug kind** in the picture's live run (`LiveRun.Settle`, smallest change). Note: a war shares the
  rules' Earth, so Settle never ran in a war; the rules add nothing at Finish either, so nothing jumps.
- **The dig is cut into the ground** the moment it is placed (start digs, and ones the Hive raises): a stepped spiral, the
  same shape as the art's `dig_h` (`Earth.Spiral`, `Footing.Spiral`, numbers `hive.json digCut`). Cut at once, so its base
  doesn't move while it grows.
- **A bug hole stays open** until it is closed. Explosives close it: `hole.blast` damage (after vsBuildings) brings it down,
  blown in (a crater; a tunnel still using it falls in as before). Rifle fire and flame never close it. **Engineers close it:**
  Deconstruct over a hole (or a click on it) marks it; the nearest free Engineer team walks there and fills it with shovels in
  `hole.fillSeconds` team-seconds; then the crater is levelled and the hole is gone. While open the Hive may still tunnel out of it.
- No husk carrying, no bug trails: nothing built (the owner's answers 4 and 6). "Bug hole" stays the name; `[NAME SLOT]` taken
  out of its war.json text.
- Deconstruct words cut to "Deconstruct", "Deconstruct 3 bug holes", "Keep 3 bug holes" (no explaining).

## Not done
- Nothing left in this track.

## Lines outside my files (smallest changes)
- `War/BattleSim.War.Build.cs` (buildbar's): 5 lines. Teams and Builds keep a team on a marked hole; Labour on a marked hole
  goes to `FillLabour`; Engineers dig (shovels) at a hole; `BlastWalls` sends a blast near a hole to `HoleBlast`.
- `Battle/Footing.cs`: `Spiral` and `Fill` (wrappers, like `Mound`).
- `War/WarData.cs` (steel's): `HiveData` gains `DigCutData? DigCut`. `War/V011Data.cs`: the `DigCutData` record.
- `data/battle/hive.json`: `digCut` (new), `burrowHeap.worn` 0. `settings.json`: group "Digs", 5 lines. `war.json`: bug hole text.
- No View.cs change.

## Data keys added
`hive.json` `digCut`: `depth` 2, `edge` 0.84, `turns` 2.2, `steps` 3, `under` 0.15 (each has a settings line).

## Checks (`tests/Dirtside.Sim.Tests/V011BugRulesTests.cs`), each seen failing once
1. Flame hurts a garden; a flame-killed garden leaves char, a shell-killed one none. Broken: every fallen bug work scorched.
2. A hole outlives its raid and a 90 s wait; a shell blows it in; Deconstruct sends Engineers who fill it. Broken: filling never finished.
3. A placed dig lowers the ground; a dig's and a garden's base doesn't move when finished. Broken: the cut skipped.
All three pass (`--max 3`). SettingsTests pass too (new keys). Solution builds, no new warnings.

## For the lead
- bugart's `bug_hole_filled.place` isn't needed: a filled hole is gone at once (the owner's words). The blown-in ruin is used.
- bugart's `build_works.py` could read `hive.json digCut` instead of its own numbers (same values now).
- Build.cs is buildbar's this wave: expect a small merge.

## Please try this in the game
1. Burn a sap garden with flamers until it falls: black ground under it. Shell another down: no black.
2. Let a tunnel raid end: the bug hole stays. Throw grenades or shell it: blown in.
3. Drag Deconstruct over another hole: an Engineer team walks there, digs, and the hole is gone, its crater filled.
4. Watch a new dig being raised: it sits in a pit, and doesn't jump when finished.

## Questions for the owner
1. The bugs' Flame bug now also burns our buildings (read "every enemy damages buildings, flamers included" both ways). Fine?
2. A filled bug hole is simply gone (only turned earth left). Fine?
3. Dragging Deconstruct over empty ground now also marks any bug holes in the square. Fine?

## Review
- **Fixed: every fallen bug work was still charred in the picture.** `Ground/WarGround.cs` scorched the ground on every `Wrecked`
  happening, and in a war it draws on the rules' own Earth, so a shelled garden (and a filled or blown-in bug hole) got char anyway,
  undoing W7. Now it skips bug works (kind sides read once, no allocation per happening); the rules' `Wreck` chars a burnt one.
  Ours unchanged. Smallest change in a file outside this track.
- Fixed: settings line `digCut.under` said "The picture only.", but the cut lowers the rules' ground; the line is now empty.
- Read and found sound: vsBuildings on rounds, bursts and blasts; flame never closes a hole; Burnt only under flame; holes open until a
  blast or an Engineer team; Engineer assignment and crowd counts; tunnel fall-in without a second crater; the dig cut; no wear at Finish.
- Builds; the three bugrules checks pass (`--max 3`).
