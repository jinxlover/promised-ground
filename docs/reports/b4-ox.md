# b4-ox (wave 3): the battle tank, the Ox, in the game

Branch `track/b4-ox`, worktree `E:/Dirtside-data/wt/b4-ox`, cut from `build4` after the wave 2 join (9d75c80; the approved round 2 model, e766ed9, is in it). Item 1, tanks: W A S D drive, right-click scope, left-click fire. Done.

## Done
- **Made** at the gun works (recipe "Battle tank (Ox)") only once "Research: battle tank" is known (the works refuses the recipe before). Crew of `battleTank.crew` (4) get on; at most `battleTank.most`. Shows as a vehicle group with its shells as its ammunition bar; the strip says Firing / Driving / Attacking / Holding / Fetching shells / No shells.
- **Not driven** (War/BattleSim.War.Tank.cs): takes every squad order like the gun truck (move, attack-move: it stops to fight while it has a target). Twice a second it picks a bug its crew sees between `least` (6 m) and `reach`, big bodies first; the turret turns at `traverse`, the gun dips or rises at `elevate` within -22/+12 degrees; on target and loaded it fires. It holds fire if one of ours is first in the line, and on Hold fire. Its gunner sits on the deck and works the rail gun by the soldiers' rules. Shells and the gunner's rounds come from a store within supply.fetch, as for the howitzer tank and the gun truck.
- **The round** (CannonAlong / FireOx): flat from the muzzle along the gun; it stops at the first body or the ground (reach at most) and bursts there after its flight (`speed`), through Blast (the howitzer's shell at `roundKg`). It emits Shot (flash, 110 mm) and Cannon (the sound).
- **Dies:** the crew get out beside it unhurt and are an ordinary small squad from then on. Crew all gone: a wreck.
- **Driven** (T on an Ox): T gives the gunner's sight (the view looks along the gun as it turns), T again the chase camera, T again back. W A S D drive (A/D turn on the spot, battleTank speeds), the mouse turns the turret and gun at their own rates, right-click is the scope (`scopeFov` 12 degrees, from either view), left-click fires one round per click. It refuses with no shells or while loading, and says so.
- **Picture:** the battle tank is the round 2 model: `battle_tank` is drawn as `ox_hull` (CrowdKind.DrawnAs), and its turret and gun (from `ox.vehicle.json`: pieces, turret_at, gun_at) ride it in the picture: the turret turned to the rules' turret, the gun pitched about its trunnion. Paint zones "machine" are read (orange roof plate on both sides). The rail gun's **ammunition belt feeds** while its gunner fires (each round slides the belt one round along, crowd.vert).
- **HUD** (DirectHud.Ox): speed, gun elevation, shells, the word, loading bar, hull and turret arrow, crosshair on the gun's line and a ring where the mouse wants the turret, the scope frame.
- Data: `war.json battleTank` gained least, pitchDown, pitchUp, elevate, muzzleUp, muzzleOut, speed, calibre, crateEvery; `bodies.json` kind `battle_tank` (armour 7/6/5/8 from VEHICLES.md). Every number has a settings line.

## Not done, and readings taken
- **The turret is not a second body in the rules.** The plan said "a second body riding the hull, no renderer code". In this renderer a rider sits on a seat chosen from the hull's top with a random turn, so it can't hold a turret, and a rules body would take a truck place and be shot at on its own. So the rules keep the turret on the hull's AimYaw (as the howitzer tank does), and the picture draws turret and gun as pieces riding the hull (Crowd/CrowdPieces.cs). Gun pitch is shown.
- The crew of four ride on the deck in the open (as the howitzer tank's do); they are not hidden inside.
- Not built: riders locking the turret forward, the three shell kinds, smoke tins.

## Files outside my list (smallest changes)
- `Battle/State.cs`: `Trade.Tank`. `Battle/BattleSim.Men.cs`: the Ox's gunner mans like a gun truck's (one condition). `Battle/BattleSim.Orders.cs`: the Ox is a Vehicle group with its shells, and its strip word. `War/BattleSim.War.Tanks.cs`: "ox" in VehicleWhyNot and RaiseVehicle.
- `Crowd/CrowdPart.cs` (rocket-look's file this wave): `partial`, nine floats in Slot, four hook lines. `Crowd/CrowdPaint.cs` (`Machine`), `Crowd/CrowdPass.cs` (two lines: machine flag, belt row), `shaders/crowd.frag` (one line: no left/right split for machines), `shaders/crowd.vert` (the belt slide).
- No joint file changed.

## Checks (each seen failing once; all through tools/run.py; the game was never run)
- `tests/Dirtside.Sim.Tests/OxTests.cs`: (1) the works won't take the Ox recipe before the research, and after it raises an Ox of kind battle_tank with its crew on board, shown as a vehicle; broken by raising it as a "truck": failed. (2) a driven Ox moves, one click fires one round, heard (Cannon), that bursts (Blast) ahead of it; with no shells it never fires and says "No shells"; broken by never launching the round: failed. (3) a war with an Ox saves and loads, shells kept; broken by marking the ride's shells unsaved: failed (expected 17).
- `tests/Dirtside.Tests/OxDrawTests.cs`: the battle tank loads as the Ox with turret, gun, machine paint and belt (broken by dropping the DrawnAs line: failed); the turret turns flat and a positive pitch lifts the muzzle (broken by flipping the pitch: failed); crowd.frag and crowd.vert compile (broken by a missing semicolon in crowd.vert: failed).
- Run once at the end: those, SaveTests.EverythingIsSavedOrMarked, ChangeTests.EveryNumberIsDescribed..., SteerTests, OxModelTests, B4ContractsTests, SettingsTests, DirectTests: all pass. Solution builds; no new warnings.

## Lines for b4-docs (CONTROLS.md, Direct control)
- Ox: T gunner's sight, T chase camera, T back; W A S D drive (A/D turn on the spot); the mouse turns the turret; right scope; left fires one round.

## Please try this in the game
1. Research "battle tank" at the ship (after the howitzer tank), set the gun works to "Battle tank (Ox)". It rolls out with four men; look at it: black hull, orange roof plate, pale gun ring.
2. Order it near bugs: the turret swings round, the gun dips onto close ones, it fires, they burst. The man on the back deck fires the rail gun and its belt runs.
3. T on it: you look along the gun. Move the mouse: the turret follows at its own speed (the ring shows where it is going). Right: the scope. Left: one round. W A S D: it drives and turns on the spot. T: the chase camera. T: back.
4. Shoot until "No shells", drive to a store with shells: it fills up. Let it be destroyed: four men get out.

## Questions for the owner
- The turret turns at 0.6 rad/s (about 34 degrees a second) when you drive it; faster? (`battleTank.traverse` in settings.)
- Should the crew sit inside (unseen) rather than on the deck?
- In the gunner's sight the view follows the gun, not the mouse, so you feel the turret's weight. Fine, or should the view follow the mouse and the gun catch up?

## Review (wave 3 review, by reading)
- **Fixed: the Ox shot its own crew.** Its round bursts through Blast at 3 kg (splinters out to about 10 m) and the crew ride in the open on the deck, but the AI fired at bugs from 6 m. `battleTank.least` is now 14 (war.json, the default in Build4Data, the settings line says why), and the crew also hold fire when something nearer than that gets into the line first. By hand the player may still fire close.
- **Fixed: an Ox could stare at one bug for ever.** A bug in a hole below the gun's 22 degree dip was picked, kept (the kept target scores better) and never fired at. Such bugs are no longer picked.
- Checked and fine: crew get out when it dies (Thrown, OxBailOut), shells at stores, save marks (Ride.Target Starts(-1), _oxWhy Made), no per-tick allocation, every new number in data with a settings line, no old/new switch, the rail gunner keeps his own mind while the Ox is driven, the made-after-research check.
- Left as they are (noted above): the turret is not a second rules body (reading under "Not done"); riders don't lock the turret.
- Checks run once after the fix: OxTests (3) and ChangeTests.EveryNumberIsDescribed: pass.
