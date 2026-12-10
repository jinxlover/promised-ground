# v0.3.1 join review

A second look at the joined v0.3.1 (`73edb880..f6ae1030`) for things that break only where the tracks meet. No game run, no tests.

## Fixed (each its own commit, Release build 0 errors)
1. **Save check:** `BattleSim._strideStop` (bugmove) was a static flag the save check flags as "missing in every save". Now marked as never saved. The save
   shape check (`SavedState.Faults` and `Strays`, read by reflection, no game) is clean.
2. **Remnants joining a squad (infantry) and the picture (regroup):** the squad merge noted its moves only for the far side, so on this PC a merged man
   was drawn as a new body (size, mud and gore lost). It now notes them the regroup way (`Shifted`), so this PC's picture keeps him too.
3. **Held, knocked or thrown men (melee) and squad moves (infantry):** a man held in a maul, knocked flat or flying could be moved to another squad
   (by the remnant merge, or split off by hand). The kill moves and the thrown list know him by his old place. Such men now stay where they are ("The fallen stay where they are").
4. **Charges (melee) and errands (bugmove, regroup, tunnels):** a big bug sent into a tunnel or to dig in the middle of a charge kept its charge, and
   could come up elsewhere still running the old lane. Its charge now ends when it goes on an errand.

## Checked and sound
- Every contract hook is filled; `_tends`, `_fill`, `RegroupTo`, `_killState` are length-guarded for old saves.
- Regroup leaves alone bugs in a kill move (as bug, partner or second partner), a charge phase, climbing, in rooms, carrying. It lets go of Medbug links first. A moved Medbug leaps off.
- The hit rule's search band (fastest bug x dashMost, 10.7 m/s) covers the fastest charge (5.5 m/s).
- Online: Born, Tip, Grow, the move list, `ChrismCost`, the new acts and `Salve` all go to the guest; protocol 2 in both the game and `server/src/common.ts`.
- No new per-tick allocation in the rules. The picture makes its live ragdoll buffers once.

## For the lead
- Melee's deviations 1 to 3 (tilted-box ground, no live pins while held, torn limbs as rigid pieces) still cut back the Q1 answer. They need a decision.
- The crash check should also reach: a remnant squad merge, and a Tunnel bug sent to dig while charging.
