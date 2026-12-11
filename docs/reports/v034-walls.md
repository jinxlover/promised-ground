# v0.3.4 track: walls (B01 Wall, B02 Gate, B07 Ridge, B08 the bugs answer walls)

Worktree `E:/Dirtside-data/wt/v034-walls`, branch `track/v034-walls`, from `d24b96da`. Plan: `E:/Dirtside-data/v034-prep/plan-v034-walls.md`. Release build: 0 errors, no new warnings.
No tests written or run; the game not run.

## Done
- **Wall**: a line like wire; 3 m iron cribs, each a Footing block while it stands (keyed apart from buildings, owned by the line, so every bite, round and charge lands on a crib).
  A bare ditch is dug outside and a step heaped inside as each stretch is built; inside/outside decided once when placed (our nearest building, else the ship). Must lie in influence.
  Cribs stand only with nobody in the box. Breached cribs are mended (Engineers) when the gap is empty; a filled ditch is dug again. Men right-clicked on or near a wall go up on the
  step facing out (whole joined wall, like a trench); idle squads and the fall-back flag use it too. Labourers and the Construction Vehicle (on the ditch line) build it.
- **Gate**: snaps onto our wall (host side, `CanGate`), cribs under it become a gap, ditch under it filled when finished. Opens for ours heading to it or held at it (a fast truck from
  further out); shuts when a bug is within 15 m, even with our men outside; never shuts on a body in it; 3 s between changes; leaves swing over 2 s. Its block is a Door: way maps see
  open ground. Biters x4; Glue resin seals it ("Sealed") until Engineers clean it.
- **Ridge** (bugs): grown by Masons from its start, nothing paid; each piece a mound; stops our wheels (vehicle plans and the leading end), slows our men, cover from the ground;
  unburnt falls to turf, burnt a charred hump. Bug player draws it (`CanRidge`, `RidgeBuild`), takes it back as turf. Computer Hive grows 3 in front of a threatened place.
- **Bugs answer walls**: path to gates and gaps (doors open to the maps, cribs dear), melee never passes a crib (it cuts the crib), Biters x2 on cribs, Hill bug walks walls grinding
  cribs and filling the ditch, Shield bugs fill the ditch, tunnel raids likelier under a known wall (walls.under), known walls raise the Hive's need (walls.need).
- **Human computer player** (`HumanWalls`): its wall(s) straight across the threat way inside the edge, then one gate on the way out. **Footing**: owner per block, doors, diagonal
  corner thinning (a staircase keeps its two ends).
- **Picture**: cribs by state with posts, gate leaves by `PlaceView.Open` (bent under half health), ridge pieces, wall and ridge ghosts, the bug player's Ridge in hand; bare ditches
  get no timber. **Models** (`tools/blender/war/build_walls.py`, `tools/blender/bugworks/build_ridge.py`): crib, dented, breached, post, gate + ruin, leaf, bent leaf, ridge piece,
  hurt, charred; cards `building.wall/gate/ridge`. Budgets pass `check_assets`. GAME_BIBLE 8.46, CONTROLS 1j.3, ONLINE 12, `tools/release_needs.d/v034-walls.txt`.

## View border lines (the View rule)
`PlaceView.Open` filled (gates; hive-owned `War.View.cs`, one line). `PieceView` Kind 4 crib (Yaw: +Z out), Kind 5 ridge, State 10 charred; Gap never sent. `WallMath.OnLine`,
`Inside`, `AcrossYaw` filled (public). GroundOp Trench Flags bit 0 bare. `BuildGuess.Snapped/SnapX/SnapZ/SnapYaw` set for a gate (where the host puts it). A gate's `Version` changes every tenth of `Open` (NetHost resends it).

## Choices made (instead of asking)
Plan 13's list stands. Also: a crib with a man in its box waits; a gate outline cuts its gap at once (plan); a fallen gate's gap is cut at once so mending closes the wall; a
wall's ends (one crib) skip the ground test so walls meet at corners; a tower (onWall 1) may stand at a wall's end; leaps: nothing to refuse (no leap crosses a line in a war).

## Others' files touched (minimal hunks)
War.cs `Box` (Door), War.View.cs (Open), HiveOpen.cs (Masons at a Ridge's front), BugHand.cs (Build: Ridge first), HumanPlan.cs (defences skip walls/gates), Plough.cs (ditch line),
Steady.cs, FallFlag.cs, Cover.cs, FillTrench.cs, Verger.cs, HiveDig.cs, HiveProbe.cs, Bugs.cs, Drive.cs, DriveWay.cs, Hooks.Defences.cs, Footing*, Earth.cs, Online.cs, TrenchWorks.cs.

## Not done
Nothing in the plan left out. The icon sheet is not remade here (the joiner remakes it once).

## Review fixes (11 Dec)
- **Fixed:** three comments put mid-line had swallowed code: the trench/wall posts' safety test (undug, flood, gas, shells) and Fall back's "behind me" test are live again; `TrenchNear`'s early-out too.
- **Fixed:** a crib waits only for a body in its own box (`walls.clear` 0.15 m past its face), so men on the step (1.1 m out) and Engineers no longer stop it. A mended crib still waiting is tried
  again on every mend; a breached crib counts nothing in the wall's health until it stands, and a breach always calls Engineers (`WallWants`), before any ditch re-dig.
- **Fixed:** no fire step heaped, no ditch dug (laying or re-digging) and no man posted in a finished gate's way (`InGateway`: its half width + `gate.causeway`); `GateFinished` levels
  the step under its span; Fall back and idle cover pick the nearest step metre clear of it. So men on the step no longer hold the gate open and trucks keep the causeway.
- **Fixed (online):** a gate's `Version` now changes every tenth of `Open` and at rest, so the guest's leaves move; the window eases the leaves at `gate.swing`, smooth on both PCs.
- **Fixed (nits):** numbers moved to data with settings lines (walls clear, fill, spill, cribSeen, cribCut; gate causeway, fastReach, held, heading, seal; ridge charredR, charredH, front,
  frontReach). Left in code: the step heaps' 1/1.6 (the shape of overlapping heaps, not a game number). Labourers take a wall outline by Mend/right-click. A bug Ridge over the book limit
  says "No room". At most 127 cribs a wall (crib spacing grows past `builders.longest`/127). The wall ghost's inside follows the rules (our building nearest its middle).
  Footing thinning drops only corners beside a crib (buildings keep all corners); `Footing.Shut` only visits the squares round each block.
- **Rejected:** none. Finding 7 confirmed (fixed with 6).

## IsLine audit (plan risk 5): every caller in Sim, now that Wall and Ridge are lines
Build.cs 25/140/545 and Jobs 230 (priced by length: right). Build.cs 160/187, HumanPlan 269, Overhead 172, Tow 128 (spacing skips lines; a standing crib is a Footing block, so `Fits`
still refuses it; a building on a wall outline makes a gap there, the joint rule). Ages 104/161 (a falling section's crush skips lines; walls are refused over a kept landing spot,
`WallLineWhy`), Ages 132 (lines skip the landing refusal; walls have their own). BuildUi 20/65 (no turning or improving lines: right). Crates 190 (drops keep off a line's band: right).
HiveProbe 46 (walls count as defence lines in the probe's need: right; `walls.need` adds more). HumanPlan 206/216/243 (lines skip influence and the plain placer; walls and gates are
left to `HumanWalls`, which keeps them in influence). Spectate 94/217/248 (script lines: right). Verger 245 (its crush skips lines; it grinds cribs itself). Walls `Joint` (no line is
a joint). V034 `FullHp` (no plating on lines). Wire.cs `Lined` (cribs and ridge pieces are book pieces: PieceKind, PieceCount, PieceHpOf, MendPieces, FormPieces).
