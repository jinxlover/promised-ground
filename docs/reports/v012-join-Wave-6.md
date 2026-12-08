# v0.1.2 join, Wave 6

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Joined after Wave 5 (abaf57e).

## Mixamo
`track/v012-mixamo` was already merged into v012 (5e62dea, before Wave 4). No track in this wave lists new named human clips, so nothing to convert.

## Joined
| Branch | Merge | Conflicts |
|---|---|---|
| `track/v012-textdocs` (24 commits) | 6e41157 | none |

The textdocs track folds every `tools/release_needs.d/*.txt` list into `tools/release_needs.txt` and removes the folder (`release_needs.py` still reads one if a late branch brings it back). Checked after the join: 1112 lines; only the git-ignored `assets/volumes` files and the compiled shaders (made by the build) are missing from the worktree, as before.

## Build and checks
- Release build: 0 errors, 55 warnings (as before).
- No checks run: the join had no conflicts and no logic was rewritten.

## Not joined
Art branches `art/v012-*` (not this join's).

## Questions for the owner
- None new. The textdocs track's own questions stand (see `docs/reports/v012-textdocs.md`).
