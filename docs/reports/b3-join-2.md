# b3-join-2: wave 2 joined into build3

**Joined (in order, all clean, no conflicts):**
- track/b3-bands: bands of men, Join and Part, orders go to every member.
- track/b3-hive-learns: the hive learns from losses, soak waves, fire nests, bodies carried only after a fight, F12 Teach the hive.
- track/b3-medics: medics carry gassed sleepers to a hospital; they wake and walk back.

**Left out:** track/b3-bunkers and track/b3-builders. No such branches or worktrees exist, so there was nothing to join.
Those tracks were never run or never committed; they need a run before they can join.

**Build:** the whole solution (sim, tool, game, both test projects) builds in Release with 0 errors.

**Tests:** none run. No merge conflict, so no logic was rewritten; the whole suite runs once at integration.
The three tracks bring their own checks (B3BandTests, B3HiveLearnsTests, B3MedicsTests) for that run.

**View.cs:** not changed by this join.

## Questions for the owner
- None.
