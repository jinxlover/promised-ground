# v0.1.2 join, Wave 5

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Joined after Wave 4 (6bd5d18).

## Mixamo
`track/v012-mixamo` was already merged into v012 (before Wave 4). Nothing to do.

## Joined
| Branch | Merge | Conflicts |
|---|---|---|
| `track/v012-sergeant` (12 commits) | 07c18b4 | none |
| `track/v012-humans` (10 commits) | 61a8e16 | `docs/design/GAME_BIBLE.md`: both wrote a register section 8.24. Both kept; the humans one is now **8.25** (and its line in `build_held.py`) |

## Fixed at the join
- **The sergeant's moves on the humans' clips** (72f3d89). The sergeant track left Act.Hand and Act.Loot on Idle until the humans track's clips came; the humans track made `hand_over` (Mixamo 0150) and `kneel_body` (0618) as extras. Now `mixamo_clips.py` ACTS maps `hand_over` -> Hand and `kneel_body` -> Loot, and the body.json acts were written again (`mixamo_clips.py acts`) for every soldier, his first person and legs, and the kinds that share his clips. CrowdKind fallbacks: Hand -> Lift, Work, Idle; Loot -> Work, Idle (the worker has neither clip). The rifle is slung while kneeling at a body (`StowedFor`); hand over keeps it up, as the clip does.
- **Icon sheet** made again (5615e27): the sergeant's item.* pictures, the humans' squad and officer cards. `make_icons.py --check` passes.

## Build and checks
- Release build: 0 errors, 55 warnings (as before).
- Run once (`run.py --max 3`), as the clip wiring changed: `ShippedClipTests`, `B4WorkerLookTests`: 15 pass. Nothing else run.

## Not joined
Art branches `art/v012-*` (not this join's).

## Questions for the owner
- None new. The two tracks' own questions stand (sergeant: self-bandaging, how far the sergeant moves a man into cover, Hold fire stand-off, cartridges in stores; humans: none).
