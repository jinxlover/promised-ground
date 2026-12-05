# b3-cover: trenches get used (16), cover rules (18, 15), idle cover seeking

Branch `track/b3-cover`, worktree `E:/Dirtside-data/wt/b3-cover`, cut from `build3` at c56b3c0. Game never run.

## Done
- **One cover score** (`Battle/BattleSim.Score.cs`): the lip in front is read from `_g.Top` in a war, so walls and buildings
  count as cover, plus +1.2 on a dug trench floor. `Best`, `PostsInCover` and `CoverAt` all use it (ghosts, men and the
  cover shield can't disagree). The old first battle keeps its old ground-only formula. `GuessAt` uses `lowCover` from data.
- **Right-click on or near a dug trench** (within `trenchNear`, 7 m, of its dug part) puts the squad IN it
  (`War/BattleSim.War.Cover.cs` `TrenchPosts`, called from `PostsFor`): a place every `trenchSpace` (1.6 m) from where the
  click meets the trench outwards, skipping places other squads hold or were given; on to the next nearest piece when one is
  full; who doesn't fit stands 3 m behind it. They face across it towards the bugs (seen bugs, else away from where they'd
  run). Hold (H) never jumps into a trench. Fall back (T) to a trench now lands in it.
- **A dragged line along a trench** (`trenchShare`, 60%, of it within 1.5 m of a dug floor) snaps onto it; the drag picks
  the side they face. Not for Column or Ring.
- **Men reach a trench post on its floor.** Found while testing: men stopped 1.4 m short of a post, which is on the lip,
  outside the floor (0.87 m), so they were not dug in. One line in `BattleSim.Men.cs`: a post on a dug trench counts as
  reached within 0.8 m. (Men.cs is not my file; see Joint additions.)
- **Idle squads look for cover** (`IdleCover`, once a second per squad from `Queues`, one thread): holding, not told Hold
  (H), no bugs seen or near for `idleWait` (6 s), not a band, not under the AI commander, not Engineers at work, nobody on a
  truck, in a building or asleep. Looks when `WarState.CoverVersion` changes and every `idleLook` (20 s). Order: **a bunker
  of ours with room** (asks `CanEnter` and gives the very `Move What=2` order a player gives; does nothing until the
  bunkers track fills `Garrison.cs`), then trench lines, banks and buildings within `idleCoverReach` (25 m), each scored by
  where the men would stand. Moves only for a gain over `idleGain` (0.5 a man), never into gas (`Cloud.Kind == 1`),
  facing the bugs. `idleCoverReach` 0 turns it off.
- **Body.Where / Body.By** for every man not inside or riding, once a second: 1 trench, 5 at a building (nearest of ours
  within `idleBuildingNear`, 15 m, while the squad holds; `By` = its kind), 2 bank or low cover, 0 open. The crowd-looks
  idles read exactly these.
- **CoverVersion** goes up when a trench or bank piece is dug, a squad's engineer heaps a bank, and when a building is
  finished (Build.cs, those lines only).
- Fall back (T) to a bunker: close behind its wall (HalfDeep + 2 m), which is cover now, not 10 m behind (Steady.cs).
- **CopyGoing** was already written by the bands track with the shared `GuessAt`; checked, kept as is.
- **Checks** (4, each seen failing once on purpose, then passing; SaveTests also pass):
  `WarBuildTests.ATrenchLineIsStoodInAndProtects` (strict: at least n-2 of 11 in, a click 5 m aside, a trench along the
  march, a dragged line; broken with `trenchNear` 0), and in `B3CoverTests.cs`: behind a finished bunker is High and Open
  without it (broken: lip from ground only); an idle squad goes into a trench dug 15 m away and not under Hold (broken:
  `idleCoverReach` 0); `CopyGoing` equals the posts and changes nothing (broken: bodies' places instead of posts).

## Not done
- **Bands don't look for idle cover** (a band moves as one shape; left alone so it isn't torn apart). A band's right-click
  near a trench uses its own shape (`LayBand`, the bands track's), which already prefers dug trench floors through `Best`.
- Cover lost (a bunker or wall broken) doesn't bump `CoverVersion` (that is in `War.cs`, not mine); the 20 s look covers it.

## Joint additions
- `Battle/State.cs`, `Squad`: appended `public bool Holds;` (told Hold (H); saved like every other field, SaveTests pass).
- `Battle/BattleSim.Men.cs` (owner later: bunkers, kit-vet): one condition in `Man()`'s "there" test, commented
  "cover track". Please keep it when merging those tracks.
- New scratch field `BattleSim._faceAs`, marked `[Save.Made]`. No View.cs, Orders.cs, data or settings changes.

## Doc lines
- CONTROLS.md line 142 row "Gets into a trench within 7 m" is now true in a war: add "(right-click on or near a dug
  trench: they fill it, a place every 1.6 m, facing the bugs; who doesn't fit stands 3 m behind)".
- CONTROLS.md line 165 "In a trench: drag along it..." is now true in a war (60% of the line along a dug trench).
- CONTROLS.md line 189 ("one calculation"): add "Done in Build 3: one cover score for ghosts, men and the shield."
- CONTROLS.md line 57: remove "Shift showing where a moving squad will stand" from "Not in Build 3" only if hands-ui lands
  (the rules side, `CopyGoing`, is ready).
- New line, section 3: "Idle squads go into new cover within 25 m by themselves (a trench, a bank, behind a building),
  unless told Hold (H)."

## Owner's play list
1. Dig a trench across your front and another running towards the bugs. Right-click a squad onto each (on it, and a few
   metres beside it). Do the ghosts and then the men all stand in it, facing the bugs?
2. Drag a line along a trench. Do they fill it, facing the side you dragged?
3. Leave a squad idle in the open; have Engineers dig a trench or bank 15-20 m away. Do they move into it by themselves
   within about half a minute? Press H on another squad first: it should stay put.
4. With a squad selected, sweep the pointer behind a bunker or depot and over a trench (needs hands-ui's shield): green
   there, hollow in the open?

## Questions for the owner
1. Idle squads leave a place you put them in when better cover is built within 25 m (your answer: yes, unless Hold). They
   also take cover behind finished buildings, not only trenches and banks. Is that wanted? (Default: yes.)
2. Should a band (joined squads) also look for idle cover? (Default here: no, it keeps its shape.)

## Review (wave 1 reviewer, 5 Dec)
Read the whole diff against build3 and the brief. Score, trench entry, drag along, idle look, Where/By, CoverVersion bumps,
CopyGoing and the four checks match the owner's decisions. Fixed (3 small, in my files):
- A right-click on a trench with **Loose** chosen in the formation menu went to `Lay` and never into the trench (only Line
  and Wedge did). Now Loose goes in too (`PostsFor`); Column and Ring keep their shape (see question 3).
- An order into a bunker or truck (`GiveHands`, What 2) skipped `Obey`, so a squad once told Hold (H) kept `Holds` forever
  after it and never looked for cover again. Any such order now ends Hold.
- `IdleNow` let a Soldiers squad whose own engineer was helping dig field works (`Squadwork` gives it a `Site`) walk off
  mid-dig. Any squad with a site now counts as at work.
Built; B3CoverTests and ATrenchLineIsStoodInAndProtects run once after: 4 of 4 pass.
Left as notes, not defects: idle squads don't count a squad engineer's heaped banks as places to go (they aren't buildings;
the heaping squad itself is already there). For the integrator: `data/battle/settings.json` describes `trenchShare` as
"Share of a squad a trench must hold"; the code (per the owner's decision) uses it as the share of a dragged line that must
lie along a trench. Fix the slider text: "Share of a dragged line along a trench".

Questions for the owner (added): 3. A right-click on a trench with Column or Ring chosen keeps that shape and doesn't fill
the trench. Should it fill the trench anyway? (Default: no, a chosen Column or Ring is kept.)
