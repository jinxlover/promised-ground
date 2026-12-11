# v0.3.5 review (after the join)

I reviewed `git diff b9958f73..HEAD` on main-dirtside for faults that only show where the six tracks meet. I wrote and ran no tests and did not run the game.

## Checked and sound
- **Hooks:** each of the 21 rule hooks and the 3 panel hooks has exactly one body, and each is called. `Step035` runs once a second at the end of StepWar.
- **Swallowed code:** I scanned every added C# line for a statement hidden after a mid-line `//`. There are none. I broke the scanner on purpose once and it caught the plant.
- **Seat keys:** no clashes. KeyWallTower is 10961/10962, KeyPostDown 10970, KeyRuins 10980, KeyPlateWall 10990, and KeyCall is 10600 + n. The raid's keys are squad numbers.
- **Numbers:** every new number in war.json and hive.json has a settings line and sits inside its range. Each V035Data record has a field for every key.
- **Online:** the frames are packed by reflection, so every new view field reaches the guest: Alight, Burnt, Study, Charred, Plated, FireX/FireZ and WreckView.Half. NaN in FireX/FireZ is allowed. Protocol is 6 in both Wire.cs and server common.ts. The order filter passes FireAt to own groups only, and batteries and nests ignore it.
- **Saves:** new fields either start as they are built or carry `[Save.Starts]`. The sim allocates nothing new per tick: new arrays are sized once.
- **Burning vs other tracks:** lines (walls and plated walls), the ship, the cradle and gun pits never burn. A ruin that fell burning is drawn charred.
- **Plating outlines:** an outline is kept out of every wall test (IsWallLine), out of cover (Laid 0), out of ditch stretches and out of Hill-bug targets.
- **Carcasses:** the footing owner is -1, which reads as nobody. A carcass never pushes another wreck out, and the oldest carcass gives way first.
- **Masons:** they heal only away from our influence and clear of any standing work or lying husk.
- **Plug:** it uses the existing explosives path (Wreck, BlownIn) and the existing tunnel crush. Its blast What (21) is handled by every reader.
- **Raid:** a cradle never goes into a depot, is never put down for danger, is never deconstructed and never burns.
- **Rulings:** no new sounds, alarms, toggles, market, unmanned turrets or AI-commander work.

## Fixes (commits on main-dirtside)
1. `abf8cc90`: the computer player's pay tests.
   - The Crew it again pay test (orders' HumanPosts) and the Plug pay test (HumanPlugCall) checked the store alone. They could spend the food, iron or coal that shipai's waiting outlines are owed. Both now use HumanAfford, as the contract asks of every pay test.
   - OrderPrice now uses siege's PlatePrice, and the copy, shipai's PlatingOver, is gone. This was joiner seam 1.
2. The commit after it: shipai's static `_noDepotWords` cache is marked `[Save.Made]`, so the save strays test won't name it.

Release build: 0 errors, the same 22 old warnings.

## Left open (choices, not faults)
- **Joiner seam 2:** when a Plug blows in a bug hole, the hole's own fallen-in crater is not healed. This is consistent with "never the bugs' own holes", so I left it.
- **Fire here:** the computer players don't use it. Their squads belong to the parked AI commander, and orders' report says so.
- **Kit and make pay tests:** the computer player's tests for kits and makes still use the store alone. Those queues are not placements, and shipai scoped them out.
- **release_needs.d:** `release_needs.py` reads the .d lists, so nothing is lost before they are folded in.

## The one crash check should exercise
New wars as Humans and as Bugs on both maps (4x), plus a few seconds of Spectate. Within them:
- a building set alight that burns down, and one beaten out;
- a wall plated by hand and by the computer;
- a burner's gout landing beside a building of ours;
- Fire here with two squads and a band, then a Shift-queued move;
- a Gun nest's crew killed, then Crew it again, once while the dead still lie;
- a Plug on a bug hole, on a digging tunnel and on empty ground;
- a Bier killed so it lies as a carcass, then stripped or cleared;
- shelling near a colony so Masons heal;
- the Hive's turn (a Listening floor, outer ridges);
- a full raid: Take alive, carry, Unload at the ship, the study; once left unguarded so bugs fetch it;
- a war as the bugs run long enough for the computer's plating, Plug, recrew and raid;
- the build pages at Age 1;
- save and load mid-carry;
- an old v0.3.4 save opened without a crash.
