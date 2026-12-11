# v0.3.5 track: siege (buildings that burn, the plated wall)

Worktree `E:/Dirtside-data/wt/v035-siege`, branch `track/v035-siege`, from `9b10f077`. Plan: `E:/Dirtside-data/v035-prep/plan-v035-siege.md`.
No tests written or run, the game not run (the owner's rule). Release build: 0 errors, 22 warnings (all old).

## Done
- **C13 Buildings that burn** (`War/BattleSim.War.Burning.cs`). Ours catch from any fire on the ground touching their box (Flame bugs', Sower rockets', orbit shells' and bombs'),
  from our burner's gout (`CatchIn` in Torch), from a bug's flame, or from a hit that leaves them under `burning.catchUnder`. Alight: lose `burning.hurt` a second, keep one fire on
  themselves (burns men and bugs in it, lights the night, the Fire happening every `burning.every` s), may spread. Engineers go to fires first (`Wants`, `Choose`); free labourers
  within `burning.callReach` come in gangs (`FireGangs`). Beaten out after `burning.beatSeconds` team-seconds. One that falls alight is a charred ruin.
- **C14 Plated wall** (`War/BattleSim.War.Plating.cs`). Improve on a wall (its panel, or the row in hand clicked on the wall): a plating outline over the same line; each stretch laid
  plates the wall's cribs there; at the end the wall becomes a Plated wall and the outline goes quietly. Drawn new, every crib is plated. Price: the plated row's line less the wall's.
  Plated crib: `walls.plateHp`, `plateTeeth`, `plateBlast`, the plated row's armour. The ship's computer player plates its longest wall (`HumanPlates`, `KeyPlateWall`).
- Picture: "Burning" on the label (red) and the panel; a red far mark; charred ruins (shader branch for modelled ruins, WarYard colours for the rest); plated crib models.
- Models `wall_crib_plated`, `_dented`, `_breached` (build_walls.py, checked by check_assets), card `building.plated_wall`. GAME_BIBLE 8.50, CONTROLS 1k.2, release list.
- Data: `plated_wall` canBuild true; the `burning._` note says the smaller half size.

## Choices and reasons
- Fire radius is `burning.reach` of the **smaller** half size (plan: larger): the men beating it out stand round the walls (`Spot`); with the larger one they stood inside it on long buildings.
- A bug's flame on ours goes through the contract's `Caught(s, flame)` hook, so `Burns` (BugRules.cs) is unchanged.
- A killing hit never lights (Caught asks Hp > 0), so only a building that burns down, or falls while burning, is charred.
- Labourers: the share step is `HandsDig` in `Jobs.cs`, not HandJobs.cs: two small hunks there (keep while it burns, `FireGangs` call). Carriers are not pulled off loads for fires.
- A plating outline is never cover (`Laid` stays 0), never a wall (`IsWallLine`), has no pieces; its wall gone, fallen or marked: it is given up and what was paid comes back.
- Plating from the hand: a press on our wall (inside its ends by 3 m, within 1.6 m of its axis) plates it; elsewhere the line tool draws a new plated wall.

## Edits outside my files (minimal hunks)
- `War/BattleSim.War.Jobs.cs`: HandsDig keep + `FireGangs(gang)`; `TakeDown` prices by `PriceOf` (else a cancelled plating paid back the whole plated price).
- `Play/WarBar.cs` (hand's): one line in `Place` (`PlateHand(...) ||` before `LineHand`); `PlateHand` sits beside `Over`/`Improves`.
- `Places/PlacesPart.cs` `Ruin`: `Cut.W` 2 for a charred ruin of ours; `shaders/place.frag`: the charred branch (and night light kept for it). `Places/DefenceDraw.cs`: the pieces' hash counts Plated.
- `War/DefenceState.cs`: `Plated` moved in `Compact`, cleared in `Free`.

## Report lines (view)
- No View.cs/WarView.cs/SideView.cs edit. `PieceView.Plated` filled in `CopyPieces` (Wire.cs). The picture reads `BuildingNow.Alight` and `PlaceView.Charred` (the contract fills them).
- `V035Data.cs` (contract's): BurningData's comment now says the smaller half size; three numbers appended to my own record (`hold`, `embers`, `ashes`).

## Review fixes (all five findings taken)
- A burning building's own fire no longer burns the men inside it (garrison at its ports, wounded in its beds): `InOwnFire`, one hunk in `Battle/BattleSim.Fires.cs` `Burning()`.
  Reason: a ward or garrison wiped by one stray shell is a loss the player can't see coming or answer; they are still hurt when it falls (Garrison.cs, as for any building). Men outside who walk into it still burn.
- A building alight at full health is still worked on (`Building()` in Build.cs: whole but burning, he beats it out), so `burning.hurt` 0 no longer leaves it burning for ever.
- Fire timings to data: `burning.hold` (2.5 s, its fire kept alight ahead), `embers` (1 s after beaten out), `ashes` (2 s after it falls), with settings lines.
- Plating from the hand: ends kept free by `drawing.middleSnap` (at most a quarter of the wall, so short walls can be plated by a click too), off the axis by the wall row's half size.
  The "Waiting for" hint now names the plating price (plated row's line less the wall's), not the plated row's.

## For the joiner and the lead
- Join after shipai: `HumanPlates` calls shipai's `HumanAfford`. Walls.cs: mine are `WallPieceHurt` and `LayWall`'s first line only.
- Crash check (plan 7): a building set alight and burnt down (charred ruin), one beaten out; a burner flaming ground beside ours; Improve a wall to its end; draw a plated wall; save, load.
- Shader change is GLSL compiled at start: the crash check's first frame covers it.
