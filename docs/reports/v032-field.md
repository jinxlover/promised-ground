# v0.3.2 track: field

Items: G10 land mines, G15 fall-back flag, G16 flares at night, G19 depot running short, G14 drill names, smoke when pinned.
Plan: E:/Dirtside-data/v032-prep/plan-v032-field.md. Contract: E:/Dirtside-data/v032-prep/contract.md (wins on names).
Worktree E:/Dirtside-data/wt/v032-field, branch track/v032-field from 5acdd415. No tests written or run; the game was never run.

## Done so far
- Rules: mines (DefenceBook kind 3, hidden, set off by bugs, found, Biters dig them out and carry them home as iron), the flag (BackTo goes there first when safe; the
  computer player flags a bunker), depots running short, flares (sergeant fires over bugs heard at night; lights the ground; sinks), drill words, smoke when pinned then break away.
- Window: mines, flag and flares drawn with a flare point light; mine in a Biter's jaws; flare tube in hand; flag button; depot stock bar on the map sign and panel words.
- Data: land_mines row, humanAi.defences land_mines, charges means, item_flare + sergeant loadout, settings name lines.

## Still to do
Models (build_defences, build_held, build_items), card, icons, Mixamo flare clip, docs (CONTROLS, GAME_BIBLE 8.33, CREDITS), release list.
