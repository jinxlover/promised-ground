# v0.3.6 join (fixes only)

On main-dirtside, after the strip (8778cc36). No tests written or run, game not run, no version bump, nothing deployed, worktrees left in place.

## Merges
1. **track/v036-minds** (D03-D08, D16, review fixes): merged with --no-ff, no conflicts. Release build: 0 errors, 22 old warnings.
2. **track/v036-bughand** (D23, D24, review fixes): merged with --no-ff. CONTROLS.md merged on its own (1l.1 minds, 1l.5 bughand). No conflicts. Release build: 0 errors, 22 old warnings.
3. **Icon sheet** remade once (`make_icons.py`, 284 on the sheet), `--check` clean. It adds `idle.households`. Committed as 08a2bb8e.

Both tracks had commits. `server` is unchanged, so no tsc run was needed. The five data files the tracks touched load as JSON.

## Checked at the seams
- No cut names came back (bore, legs, households' Shift-queue, BugRepeat, Step036). The `Repeats` still in Build.cs and BuildUi.cs are the human works' old repeats, not D25.
- Seat keys: minds' own `KeyMend = 10995` is free (KeyPlateWall 10990, KeySwitch 11000 up). The contract's `KeyBuilders = 11010` is unused. I left it because the contract says its constants are append-only.
- D16 (minds) adds crater notes in bug holes. Bughand's Records count craters healed. They fit: more healed craters just show in that count.
- New added lines put their code before any `//` comment.
- No View.cs, WarView.cs, SideView.cs, wire or ONLINE.md changes from either track.

## For the lead's one crash check
- **Play as the bugs, at 4x for a few minutes:**
  - idle households button (click, Ctrl+click), Comma, Ctrl+Comma, Apostrophe;
  - Records: open all three tabs, then close;
  - colony scouts sent twice;
  - a bug hole blown in by our charges, then healed by Masons.
- **Play as the humans:** Records and the idle buttons.
- **Ship's computer (the human computer player):** it sends Engineers by Mend, builds a home first while short of beds, puts up a wall from the landing stone, and a gun pit left without beds gets passed over.
- **Old saves:** a v0.3.5 save must not crash (it may refuse to open).

## Ideas for the owner (not built)
- The bug player's Period key still says "No idle Engineers".
- Graphs for households raised and places; Records for an online guest.
