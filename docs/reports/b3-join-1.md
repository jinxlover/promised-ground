# Build 3, join 1 (wave 1 into build3)

5 December 2026. Branch `build3`, worktree `E:/Dirtside-data/wt/build3`.

## Joined
- `track/b3-hive-fair`: the Hive plays fair (orders wait in a Seat, at most 22 in 5 s, the eight cheats gone, "Hive's quickness" on New War).
- `track/b3-bug-arms`: Glue bugs throw smoke, gas or HE; gas puts men to sleep; the Flame bug.
- `track/b3-hud`: depot slider fixed, resource strip, lighter interface, F10 hides it, scale 1.0 at 1920x1080 (that last commit stands alone so it can be undone).

All three merged with no conflicts. Whole solution builds in Release: 0 errors, only the warnings that were there before.
No tests run (no conflict forced a rewrite; the whole suite runs once at integration). Each track ran its own checks.

## Left out
- `track/b3-cover`, `track/b3-labels-ore`, `track/b3-hands-ui`: **no such branch exists** (no worktree either). They were never started or never committed, so there was nothing to join. They need running before they can be joined.

## Joint additions
- None from this join. Track notes: hive-fair touches none; bug-arms adds `Role.Taper` mapping in `BattleSim.Muster.cs`; hud says a depot's `StockNow.Most` now means room for one ammunition kind.

## For the integrator
- Doc lines and the owner's play lists are in each track's report (`docs/reports/b3-hive-fair.md`, `b3-bug-arms.md`, `b3-hud.md`).
- bug-arms: gas and HE appear only once the hive-learns track (wave 2) sets the lesson bits.
