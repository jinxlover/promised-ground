# b3-join-3: wave 3 joined into build3

**Joined (in order, both clean, no conflicts):**
- track/b3-aide: the AI troop commander. Hand squads over with Auto (Ctrl+U strip: Advance or Defend, goal click);
  any order the player gives takes a squad back. Its lines and arrow show on the ground and map.
- track/b3-crowd-looks: idle soldiers pose by where they stand and look about; the officer sweeps with stand-in
  binoculars; rank bars and kit stand-ins; numbers in assets/anim/idles.json.

**Left out:** track/b3-kit-vet (squad kit and veterancy, item 23). No such branch or worktree exists, so there was
nothing to join. It needs a run before it can join. Crowd-looks draws kit stand-ins, but with no kit track nobody
carries kit yet, so they will not show.

**Build:** the whole solution (sim, tool, game, both test projects) builds with 0 errors.

**Tests:** none run. No merge conflict, so no logic was rewritten; the whole suite runs once at integration.
The tracks bring their own checks (B3AideTests, B3IdleTests) for that run.

**View.cs, Orders.cs, WarView.cs, PlayPart.cs:** not changed by this join.

## Questions for the owner
- From the tracks (see their reports): one commander for everything handed over, or one per group? Should the
  commander fill the player's bunkers on its line? In a band, one officer scans for the whole band; one per original
  squad instead?
