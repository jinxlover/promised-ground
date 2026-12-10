# v0.3.1 track: infantry (plans 01 and 05)

Branch `track/v031-infantry` from `c13d6a56`. Worktree `E:/Dirtside-data/wt/v031-infantry`.

## Status
Plan 01 built. Plan 05 in progress (base layer next).

## Done
- Squads of 9 (tactics.json), squad make pop 9 / food 18 (war.json), trench places 1.25 m (weapons.json). CONTROLS.md line 154: 11 -> 9.
- New `War/BattleSim.War.PostGrid.cs`: one shared grid of every man's post and self-care spot, all squads, made each tick at the start of Queues. Trench places claimed by compare-and-swap. Taken, Held, Snap, Best ask it.
- FillTrench: whole places 0.75 x trenchSpace apart; men a full trench can't hold go to our other trench lines within 60 m of its end, nearest first, then behind it.
- Sergeant: settling now runs on the one thread (SergeantTick), spread over the second; trench spots snap to the line's even places; men keep a trench place; settle again when bugs are first seen or men come under fire in poor cover; a man whose trench post was filled in or flooded settles again at once.
- Idle cover is back for the sergeant's squads, inside the area they were sent to (bunkers too), with the plan's exclusions; bands kept to the head's area; cover-change looks limited. Idle squads face the nearest known bug building when they know nothing else.
- The sergeant runs every squad on foot (plan 05 H5): the AI commander's and computer player's squads too (settle at most 4 m).

## Not done yet
Plan 05: base layer, crews, labourers, bounding, falling back, Ox, rescues, fear, the rest.

## For the joiner and lead
- No contract file touched so far. View.cs, SideView.cs, WarView.cs untouched.
