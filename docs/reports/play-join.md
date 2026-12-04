# Playable build: the parts joined

**State: done, but never opened in a visible window.** Branch `play/base`, copy `E:\Dirtside-data\wt\play`.

**Contracts:** `Orders.cs` and `PlayPart.cs` are as the parts left them. Nothing new here.

## What it is
- Joined: `play/window`, `play/orders`, `play/tuning`, `play/soldier`, and `join/w1` at c35e872 (the newest repair of the rules).
- Build: `python tools/publish_play.py` makes `E:\Dirtside-data\play\Dirtside`. The one before stays as `Dirtside (previous)`. It needs the .NET 10 runtime, which is on this PC.
- The owner starts `Play Dirtside.cmd` in the main folder; `HOW TO PLAY.md` is beside it. The log is `dirtside-log.txt` in the build, the start before that is `dirtside-log-before.txt`.

## What joining needed
- The repaired rules let bugs go into burrows and come out again. They now count when a battle ends, and changed numbers reach them.
- Two new numbers (burrows, the distance from which bugs hardly turn back) have sliders.
- The rules' newest numbers won: rifles and guns stray more, howitzers reload in 10 s and mortars in 7. So a first salvo asked for while the guns reload takes up to 20 s, not 12. It is the slider "reload" under Artillery.
- Loading a battle kept nearly 3 GB of files in memory until something cleared it, and several battles in a row reached 11 GB. It is cleared at once now: 4.3 GB, the same after every new battle.

## Tried
- `--play-smoke FOLDER`, hidden and silent: menu, new battle, one squad by a click, several by a box, attack, fall back, back to the computer, shells by a drag, pause, speeds, F1, a slider, F2, save and load a preset, start again with it, graphics, resize, a battle to its end, Again, quit. 103 checks.
- With the Vulkan checks on (`VK_LAYER_PATH` at Unreal's layer, `--validate`): no errors.
- `--play-smoke FOLDER --minutes 10`: ten minutes at 1x with orders, guns, camera, balance and new battles.
- The whole test suite once: 446 and 22, all passed. After it only the loading, the log and the script were changed; those were run again by the script.

**Results from the published build:** 103 checks, 0 wrong. Ten minutes: 73 rounds of orders, guns, camera and balance in 6 battles of 3,000 bugs, 26 fire orders taken, memory 4.28 to 4.30 GB in play throughout, about 5.5 GB of the card's memory and steady, no stop. The first picture after a new build takes up to 40 s, later ones about 8 s. Pictures: `E:\Dirtside-data\out\play_...8_`.

## Known faults
- **Never shown.** Real mouse and keyboard, full screen, the speakers, the error box and the double-click on the `.cmd` itself wait for the first real start.
- After resizing, the picture is stretched until Graphics, "Use these". That loses the blood on the ground.
- Close inside several smoke clouds it can be slow.
- Bugs are silent. Weapon sounds are WinterLine's.
- The main fight lasts about three minutes; then the last nests trickle home for minutes.
- In a crush bugs push through each other and some get nowhere for a while (233 of 3,000 for 20 s in one battle of ten minutes).
- The endings "The trench has fallen" and "Every bug is dead" were not seen in the window.
- Plates of the new soldiers go through each other in some poses; they share one face.
- `play/dev` (the F12 panel, problem reports) is not in. It merged without conflicts in a trial against this branch, but nobody has built or run them together.
