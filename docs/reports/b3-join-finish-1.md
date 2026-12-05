# b3-join-finish-1: finishing wave 1 joined into build3

Worktree `E:/Dirtside-data/wt/build3`, branch `build3`, 5 Dec 2026. Game never run; no tests run (no conflict forced a rewrite).

## Joined (in order, `--no-ff`, no conflicts)
- `track/b3-cover` (4 commits): one cover score, right-click and drag into dug trenches, idle squads seek cover, `Body.Where`/`By`, `CoverVersion`.
- `track/b3-labels-ore` (5 commits): hover labels, amber !, Alt for all labels, ore colours from planet.json, ore lumps, line tool.
- `track/b3-hands-ui` (6 commits): one right-click Intent, cover shield and door badges, Shift destination ghosts, squad bar, J join / K split, meeting-point flag, hints toggle.
Every track had commits.

## Checked
- Solution builds (Release): 0 errors. Warnings are the old ones plus style warnings in `B3LabelsOreTests.cs` (UTF-8 GetProperty) and one unused field `WarMarks._groupsN` (hands-ui); left as is.
- Seams read: the hands' shield and ghosts ask `CopyPosts`, which goes through cover's posts (trench filling), so badge, ghosts and men agree. Bands' J/K hand-off is now met by hands-ui. Crowd-looks idles now get `Where` 1/2/5 and `By` from cover.

## Doc lines applied
- `docs/CONTROLS.md`: Alt shows every building label (row), J/K row, key-precedence paragraph no longer lists these as "Not in Build 3", "taking a squad out of other groups" dropped from "Left out", build bar line-tool text, trench numbers (7 m, 1.6 m, 3 m behind; 60% drag), "one cover score" done, new "Build 3, the hands" list in section 3 (badges, meeting point, squad bar, Shift ghosts, idle cover).
- `HOW TO PLAY.md`: ore is coloured rocks; rest the mouse to see what is left.
- `data/battle/settings.json` `trenchShare` slider text now "Share of a dragged line along a trench" (cover review).
- `data/interface.json` `badge` comment now says it is the pointer badge (hands-ui).
- `docs/BUILD3_TRY.md`: play items 11-14 added; "Not in this build" trimmed to what is still missing.

## Still waiting on later tracks
- The open-door cursor shows nothing until bunkers fills `CanEnter`; meeting point into a bunker waits on builders (`Rally` What).
- "Hospital: 3 asleep", "Engineers: 3 squads, 200%" and "Bunker: 9 of 11" hover lines read 0 until wave 2.

## Questions for the owner
Carried from the three track reports (cover 1-3, labels-ore 1-3, hands-ui 1-3); defaults kept.
