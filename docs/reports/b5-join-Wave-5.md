# Join Wave 5 into build5

Joined into `build5` (worktree `E:/Dirtside-data/wt/build5`), on top of 73144f8 (Wave 4 join). Art branches (`art/b5-*`) are not joined here.

| Track | Result |
|---|---|
| `track/b5-sound-final` (10 commits, with b5-sound's) | Merged, no conflicts. The owner's voted takes, pump and belt silent, every new Build 5 hook wired (new sounds silent on the waiting list). |
| `track/b5-tutorial` (2 commits) | Merged, no conflicts. Ammunition, depot, Keep it filled, Sower rockets, manpower, hospital, the panel. |
| `track/b5-docs` (8 commits) | Merged, no conflicts. BUILD5_TRY, CONTROLS, HOW TO PLAY, PLAN 1, GAME_BIBLE 8.14, VEHICLES, ENGINEERS, TACTICS; Sower name check. |
| `track/b5-gaps` (44 commits, with the code-only wave 1 tracks b5-fp, b5-vehicle-models, b5-building-models) | **Conflicts in `Play/PlaySound.cs` and `docs/design/GAME_BIBLE.md`.** |

## What the join changed
- **PlaySound.cs:** sound-final dropped `_belt` and `_pump` (the owner silenced them) and added the eight new hooks; fp (through gaps) added `_killMark` (the kill mark's sound, `kill_mark` in audio.json, takes `ui_click`). Kept both: no belt or pump, the new hooks, and the kill mark.
- **GAME_BIBLE 8.14:** kept docs' rewritten rows (built marks) for the gothic buildings, first person and poses, and added fp's two new rows (folding entrenching tool, Engineers' kit). The first-person row now says its code is built with his own body standing in; the models wait on the owner.
- **Doc lines applied** (commit 9826250): CONTROLS 1d says belts and inserters flash "!" while short and a ghost's "!" goes when the goods are there (gaps); damaged trucks, Sowers and Ploughs smoke, wrecks black for a minute (gaps). war.json: the hospital's words no longer say "A stand-in" (tutorial), the ammunition works' words name rockets (docs). The slide was already in CONTROLS.
- Already done by the tracks: the Plough's "arm" words now say scoop (gaps G4); PLAN and BUILD5_TRY already say fp's code joins in wave 5.

## Build and checks
- `dotnet build Dirtside.sln`: 0 errors after the joins.
- No checks run: both conflicts were lists kept side by side, no logic rewritten.
- **Joint lines:** gaps adds `BuildingNow.Short`, `YardThing.Short` (WarView.cs) and `PlayContext.ChosenMan` (PlayPart.cs). View.cs untouched by every wave 5 track.

## Loose ends (for the lead)
- The one hidden first-person capture needs fp's code, which is on build5 only from this join.
- `check_assets.py` full run shows 9 failures already on build5 (LOD2 names, dead trees, truck, VRAM 1.79 of 0.8 GB), per gaps.
- Sound board: b5-sound asks the lead to republish the listening board artifact.
- Not built, owner questions already asked by their tracks: vent smoke as a volume column, the rocket tube in the held view, first-person art for the other soldiers.

## Questions for the owner (from the tracks)
1. Until the new takes are approved the Sower is silent at launch. Borrow the old rocket launch meanwhile? Far Sower sound from 300 m: right? (sound-final)
2. The tutorial's hospital step asks you to build one. Keep that, or only read it? (tutorial)
3. Keep the name "the Sower" (nearest clash: Endless Space's Sowers faction)? VEHICLES still says a Mule "tows a Drum or Sower": remove? (docs)
4. The slide pose is hand-keyed. Fine, or a Kimodo slide? Vehicle smoke amount right? (gaps)
