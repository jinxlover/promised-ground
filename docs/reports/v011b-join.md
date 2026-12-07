# v011b join (tutorial-run fixes)

Status: done. Every note in `E:/Dirtside-data/v011-play/tutorial-run/NOTES.md` has its Fixed line (35: not a game issue).

- **Merged** with `--no-ff`: supply (46f4b5a), tutorial (da6ef02), window (fbf210d), foxholes (8be6a6e). One conflict, `CommandsDraw.cs` strip card line: kept the tutorial's `squads.engineers` name and the window's `KindPicture`.
- **Note 6:** `Tutorial.cs` no longer holds our squads on Hold fire (the `_holding` field, `Hold` and the tick are gone; `OnTick` is empty). Hold fire step text: "Your squads shoot at bugs in range...". Smoke script expectations and `docs/LOOP.md` updated.
- **Note 38:** Ctrl+number says "Squad 14 made, on key 1: 1 man" (`Commands.cs Loose`), and a card shows its number key in amber between name and count where it fits (`CommandsDraw.cs KeyOf`, no allocation).
- **Note 33:** the men round the rim were the Engineers themselves (2 teams of 4, a 3 m foxhole gave 1 place); the foxholes track's fix covers them.
- **Note 12:** cause not found (ghost code, shaders and hospital model as in v0.1; scene depth bound once but never recreated). The window track's more solid ghost stands; owner to confirm.
- **publish_play.py:** checks the made copy against `tools/release_needs.txt` (as `publish_itch.py`; skips the two lines only the itch pack makes: dynamic volumes and compiled shaders) and refuses to publish, leaving the old build. `--check GAME` checks a folder. `release_needs.txt` gained 79 lines: every `assets/places/*.place`, `assets/textures/places/*` (bug layers 18-24), the icon atlas. Seen: passes on a full temp copy, fails without `blaze.wlvol` / `burst_2.wlvol` / `psy_tower.place`.
- **Build:** Release, 0 errors, 49 warnings (same as before).
- **Checks** (`--max 3` each), all pass: Sim 17, window 22, selection/panel 22. New `V011bJoinTests` (2) failed once each with its part broken.
- **View.cs:** untouched.
