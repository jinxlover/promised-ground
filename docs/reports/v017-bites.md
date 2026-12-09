# v0.1.7 track: bites (plan items 2 and 3)

Branch `track/v017-bites`. The owner: "Let spectate bugs start with max research. Also fix the bite reach so they can bit the tanks outside to damage it."

## 1. Spectate bugs start with everything learnt
- `data/spectate.json` `hiveKnows` names the lessons the Hive knows from the first tick of the Spectate battle. Set to every lesson in `data/battle/hive.json`:
  - smoke (Smoke grenades), soak (Soak waves), flame (Flame bugs), gas (Gas grenades), he (HE grenades, the blast), beneath (Coming up beneath).
  - hive.json has no other list of things the Hive learns: these six are all of it.
- Read in `Spectate.cs` (`HiveKnows`), applied once in `BattleSim.War.Spectate.cs` Stage through the game's own `Learnt` (as the F12 "Teach the hive" does). A name that isn't a lesson stops the battle with a plain error.
- What shows in Spectate: Glue bugs now throw gas into trenches and bunkers our melee is near, blasts at men in the open, smoke otherwise (`GrenadeFor`). The waves' fire nests were already set by the script. Soak waves and coming up beneath act on the Hive's own attacks, not the scripted waves.
- Normal wars: unchanged (the list is only read in a Spectate battle).

## 2. Bite reach on vehicles (all wars)
- Cause: a bug chose a vehicle by the distance to its hull box (`Closest`, BoxGap) but could only bite when within reach of its middle, and the box pushes it out, so small bugs (reach 1.7 m) rarely reached an Ox's middle (3.6 x 7.6 m).
- Now (`BattleSim.Bugs.cs` Fights, new `HullPoint` in `BattleSim.War.Drive.cs`): at a vehicle the bug runs to the nearest point of its oriented hull box (length and width from drive data), any side, nose and tail too, and bites when that point is in reach. The box still pushes it out (`BoxBeside`), so it stands against the hull. The "no piling on one man" limit doesn't apply to a hull.
- `BattleSim.Fight.cs` Struck: the blow lands if the attacker is in reach of the hull box, not the middle. Damage then goes through `ArmourBlow` unchanged (plate on that side, parts).
- Same middle-distance fault found for big bugs as targets (a wild nest's bugs fighting another nest's 4 m Truck bug): bite reach now counts the target's radius (a man's 0.4 m as before), as Struck and Closest already did.
- Checked: buildings and wire are gnawed at their footprint edge already (OwnerAt, Edge); charges don't hit vehicles. No other place used the middle.

## Review (code read only)
- No defects found; nothing changed in code after it.
- Noted, kept as is: a bug in a trench under a tank bites it from below (it is under the hull, not in it); a trench bug leaves the trench for a tank by its distance to the hull now; at the start of the Spectate battle the six "Has learnt" lines and the gas and blast notices show at once (true: the Hive does know them).

## Build and proof
- Build: Release build of Dirtside.sln passes, 0 errors (23 old warnings).
- Not proven: no tests were run (owner's rule). Not seen in game.

## For the lead to look at in the game
- Spectate: Glue bug throws should be a mix of smoke, gas and blasts from the start.
- Any war: small bugs reaching an Ox should stand around its whole hull (sides, nose, tail), biting, and its health should fall; none inside the hull.
