# v0.3.8 places track (issue #10): building surfaces

Plan: `E:/Dirtside-data/v038-prep/plan-v038-places.md`. Items G12 (texture round), G22 (relief up close), G25 (turf velvet), G26 (detail maps).
Branch `upstairs/v038-places`, worktree `E:/Dirtside-data/wt/v038-places`. Built on `origin/upstairs/v038-contract` (PR #12, still open when this
started): rebase onto main once the contract merges.

## Status
- [ ] G12 plate, turf, paste remade; whole-plate offsets between buildings; turf read twice against the 4 m grid
- [ ] G22 height array + relief march + self-shadow
- [ ] G25 turf velvet and light through
- [ ] G26 detail array + layers.json picks
- [ ] look.walls numbers, settings lines, build

## Answers
- Q1 (owner, 11 Dec): Warren paste in **smoother, less regular bands**, not pellets, no layer cake.
- e08's pale wedges: **not the texture.** They are paste faces on the Warrens whose UVs collapse to a single row (v = -3.3 on all three corners), so
  one row of the paste is smeared across the face. warren_mid: 49 faces, about 1 m2 (rings at 3, 8, 10, 12 m up); warren_tall: 98 faces, 2.75 m2.
  The 10 m and 14/18 m rings (radius about 7 m) are the drum caps' rims: the wedges in e08. A model fix (the bug works' builder), not this track's
  files; left for the shapes owner. Found with `E:/Dirtside-data/v038-prep/scratch/places/wedges.py`.
