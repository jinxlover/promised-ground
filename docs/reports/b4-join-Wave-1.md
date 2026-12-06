# b4-join Wave 1: six tracks joined into build4

Worktree `E:/Dirtside-data/wt/build4`, branch `build4`. 5 December 2026.

## Joined (in this order, each its own merge commit)
1. `track/b4-tankmodel`: the Ox battle tank modelled in Blender (hull, turret, gun as three pieces). Not wired into the game yet (b4-ox, wave 3).
2. `track/b4-steer-rules`: direct control rules and the howitzer tank's rules.
3. `track/b4-lens`: a lens per camera, eye override, far clamp, TAA reset on a lens cut.
4. `track/b4-ground`: floor under craters, trench ground, hill wear and levelling, slumps.
5. `track/b4-audio-engine`: data/audio.json, pooled mix and ducking, the OGG soundtrack, Effects and Music sliders.
6. `track/b4-tunnels`: tunnels and bug holes, collapse, tremor marks, listening posts, hole stand-ins.

Not joined: none. Every branch existed and had commits.

## Conflicts
None. Two files were changed by more than one track and git joined them cleanly:
- `data/battle/settings.json`: checked, no repeated keys.
- `src/Dirtside.Sim/War/Build4Data.cs`: steer (MoveSpread, SquadFollow), ground (Talus 2.5, SlumpPerTick 16) and tunnel (Share, Hole, Lasts; FirstReach dropped) edits sit side by side.
No logic was rewritten, so no checks were run (the rule: only if a conflict forced a rewrite). The game was not run.

## Build
`dotnet build Dirtside.sln` through `tools/run.py --max 20`: succeeded, no errors.

## Doc lines
The tracks' lines for the player docs (ground: "Lines for b4-docs"; tunnels: "Lines for b4-docs") are meant for the b4-docs track, which owns CONTROLS, HOW TO PLAY, BUILD4_TRY and PLAN (EXEC4.md). Left in the reports for it; no player doc was edited here. No track changed View.cs, Orders.cs, WarView.cs or PlayPart.cs.

## Questions for the owner (gathered from the reports)
- Ox: are the renders right; gun's back pale (for the neck) or black; the orange plate's size reading.
- Steer: a driven soldier's rounds can hit our own men (built: yes). The howitzer tank fires on its own unless told to hold fire.
- Lens: near plane 0.08 m in code; things past 1200 m vanish, not fade.
- Ground: holes stop 2.5 m below the low ground near them (not each spot's own height).
- Audio: music levels; "battle begins" read as the war's "not quiet" signal.
- Tunnels: a third of nests tunnel; tunnels from 800 m out; gun crews' hits don't count to known reach; bug hole name `[NAME SLOT]`.
