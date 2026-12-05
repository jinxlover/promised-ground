# The friend's copy of the war (loop/release)

**State: ready to pack.** Branch `loop/release`, copy `E:\Dirtside-data\wt\loop-release`, from main-dirtside 53470b3. Nothing packed, nothing run (the owner's rule: agents run only build and tests).

## Done (5 December 2026)
- **play/release merged in.** Ten files fought; all kept both sides:
  - the logo is the interface's fifth picture (kind 4, binding 4), beside the land's map (kind 3, bindings 2 and 3);
  - the menu keeps New war, Tutorial, Load, Save and gains Credits;
  - recordings start "Battle recording 1", keep the war and save lines, and read old ones too;
  - crash reports hide folders and still carry the save they began from;
  - card fitting, the "last start ended early" mark, plain messages and Paint (low graphics when the card is full) work in the war's picture code.
- **Packing:** `tools/release_needs.txt` lists every file the game opens (the 4 December trace plus the war's own, read from the code). `publish_itch.py` stops before zipping if one is missing, or a shader isn't compiled, or the exe isn't there. The check was run once on an empty folder: it stopped and named 520 missing files.
- The war's numbers (planet, war, hive, settings) travel inside the program and ship again in `data/battle`. Saves go to `%APPDATA%\Promised Ground\saves`, logs to `...\logs`.
- **Comic Sans is never shipped.** Microsoft's font licence doesn't allow giving it away with a game. The game reads it from Windows (every Windows 10 and 11 has it). If it's missing, the game tries Segoe Print, Segoe Script, Trebuchet and Verdana, then the usual letters.
- `tools/itch_readme.txt` rewritten for the war.
- The effect volumes the packer needs (9 files, 1.6 GB, git ignores them) were copied into `assets/volumes` from the play-release copy.

## Tests
Release build: 0 errors. Dirtside.Tests 474 of 474 (two new: the list's files are all in the project, a war's recording reads back). Dirtside.Sim.Tests 80 of 80. None of them needs the window or the card.

## Not checked (needs the game)
That the logo, the credits and the land map all draw right together in the window. That a war runs from the packed folder.

## Review (5 December 2026, later)
- **main-dirtside merged in again** (b3f8706, the breaking test's join): putting in more soldiers or bugs is refused when memory is nearly full. One clash in `PlayApp.cs`: the crash box keeps the download's plain words (they already cover running out of memory); the breaking test's room for extra soldiers is kept.
- README: F9 opens the quick save, not "the last save".
- Checked and fine: every release fix is still in (logo, credits, plain messages, card fitting, hidden folders, Visual C++ files); the war's files are all shipped (its numbers are inside the program, the rest of `data/` is only read by the factory sim, which the game never starts); no ntfy channel, user name or E: path in anything shipped. The one E: path in the code (`Inspect.cs`, a developer mode) was in the 4 December download too and does nothing on another PC.
- Tests after the merge: Release build 0 errors, Dirtside.Tests 480 of 480, Dirtside.Sim.Tests 80 of 80.
