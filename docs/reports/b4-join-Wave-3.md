# Build 4: Wave 3 join

Joined into `build4` (worktree `E:/Dirtside-data/wt/build4`), in order, each as its own merge commit:
1. `track/b4-rocket-look`: the missile flies on the card (body, tracer, flame, trail, launch smoke, back-blast); blasts look like what they struck. Clean.
2. `track/b4-power`: the power net (poles at three heights, grids, brownout, shore pump, pipes, boilers on trucked coal, steam engines), Power tab, power view. Clean.
3. `track/b4-ox`: the Ox battle tank in the game: made at the gun works after research, crew of 4, shells at stores, fights on its own or driven (T views, W A S D, turret by mouse, scope, one round a click). Clean.
4. `track/b4-research`: the research tree (icons, lines, colours, zoom), the Factorio-like queue, I opens it. Clean.

Every track had commits; none skipped. No conflicts. Joint-file changes (each in its report): `WarView.cs` gained `PowerPoleView.Built`, `IWar.GridOf` (power) and `IWar.Unlocks` (research).

## Fixed in the join
- **Two muzzle flashes per Ox round.** The Ox sends a Shot and a Cannon for each round; rocket-look's Cannon effect and the old Shot effect both drew a flash. Now a Shot followed by a Cannon from the same body draws nothing; the Cannon draws the one flash (`Effects/EffectsPart.cs`, one line). Sound was already right (110 mm Shot plays nothing; Cannon plays the gun). Picture only, so no check was run; it builds.

## Build
Solution builds, 0 errors. The only warning in a joined file (`Ui.cs` CS0414) was there before. The game was never run.

## Doc lines carried for b4-docs (wave 5)
- CONTROLS, Direct control: "Ox: T gunner's sight, T chase camera, T back; W A S D drive (A/D turn on the spot); the mouse turns the turret; right scope; left fires one round." (b4-ox)
- CONTROLS: "I: the research tree (drag to move, wheel to zoom, click a card)". GAME_BIBLE needs no row for the tree. (b4-research)
- The "Please try this in the game" lists in b4-ox, b4-power, b4-research and b4-rocket-look reports feed BUILD4_TRY.
- Power's GAME_BIBLE pipe row and settings lines came in with its merge.

## Left for later tracks (from the reports)
- rocket-look: the rocket's flight sound loop is still the sounds code's straight line; the tube and wedge read the stance word "Rocket tube" (if it changes, change `TubeWord` in EffectsPart.cs and CrowdPart.cs too).
- power: notes for yards (belts, arms, furnaces ask the net through PowerShareAt) and fence (posts as consumers) are in b4-power.md.

## Questions for the owner
- None new from the join. Each track's own questions are in its report.
