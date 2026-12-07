# v0.1.2 lasers (wave 2)

**Status: done.** Solution builds in Release with no new warnings (30 before, 30 after). All crash checks pass; each was seen failing once.

Branch `track/v012-lasers`, worktree `E:/Dirtside-data/wt/v012-lasers`, cut from `v012` after the Wave 1 join (dc3a79a).
Plan B16 in full, with the owner's decisions: colours by weapon (rifles and pistol blue, machine guns red, marksman's and short gun green),
"Laser cartridges" for the good and "Ammo" for all kinds (C0 did the rename), no power, soldiers never shoot through each other.

## Done
**Rules (`src/Dirtside.Sim`)**
- Bolts fly. A shot is still decided when he fires; its hit lands when the bolt gets there (range / speed). `Battle/BattleSim.Bolts.cs`: a list of bolts in flight sized once (`weapons.json boltsMost`), written only in `Carry`, saved with the war. Full list: the soonest lands at once and is counted (`BoltsEarly`), never silent.
- Aim lead by the bolt's own speed, and `Meets` finds a mover where it will be when the bolt arrives.
- A body gone before the bolt arrives is passed over; the bolt flies on to the ground (a second `Bolt` happening from there). A shooter whose place holds somebody else by then: the damage lands, nobody is credited.
- Pierce from data (`bolt.pierce`, `pierceKeep`, `pierceReach`, `boltPierceAt`). It stops at the Shield bug's iron and the Tunnel bug, and **never goes on into a man of ours**.
- **Soldiers never shoot through each other:** a man holds fire while any man of ours stands anywhere on his line to the target (`FriendOnLine`), not only the first body. Mates shoulder to shoulder (`boltFriendClear`, 0.9 m) don't count. Under direct control the player still aims (a mate may be hit first), but a pierce never goes on into a man.
- Short gun: a fan of `bolt.bolts` (5) across `fanDeg`, sharing the damage.
- Every firing path goes through it: riflemen, gunners, marksmen, short guns, sergeants (pistol), bunker ports (`ShootFrom`), the Ox's deck gunner (`Mans`), direct control (`ShotAlong`). Shots inside buildings still go through C0's `InsideShot` hook.
- `Shot.What` by weapon: 0 rifle, 1 machine gun, 12 marksman's, 13 short gun, 14 pistol. `Death.What` 1 = killed by a bolt.

**Picture (`src/Dirtside`)**
- `Effects/FxBolts.cs` + `shaders/bolts.comp`: bolts drawn **after TAA and depth of field, before bloom** (never into a TAA history), in 16x16 tiles at the scene's own size and depth (right at every render scale), hidden behind what the scene drew, dimmed behind the half-dark point of smoke (`look.bolts.smoke`). White-hot core, coloured sheath, soft halo; the tail fades.
- `Render/BoltLights.cs`: bolt **line lights** (up to `lightsMost`), binned into a grid of ground squares round the camera (`cell`, `perCell`). `lighting.glsl` lights every surface with them; `volume.comp` lights smoke, dust and gas in their colour; `hazed()` gives each near bolt a glow in clear air, more at night (`air`, `nightAir`).
- The emitter's short coloured bloom (no smoke, no orange flash, no tracer); a machine gun's sleeve hot from a long burst glows dull orange and steams.
- Strikes in the bolt's colour: a spit of sparks and a wisp off flesh, sparks and a glowing pit off iron and walls, a hiss and a glowing dot on the ground, each with a flash of light.
- **Burns on bodies:** the part struck chars and glows with ember cracks in the bolt's colour, cooling through orange to black (`burnCool`, `scorch`); a body a bolt killed is charred black and smoulders (`smoulder`).
- **Scorches** where bolts fly into the ground, when they get there (`scorchSize`); many together burn the living ground to ash.
- **Spent cartridges** thrown down at every reload, lying `emptiesFade` seconds, at most `empties` (`Ground/WarGround.cs`, model `spent_cartridge.glb`).
- Sounds: the laser groups by weapon, bolt strikes and the cartridge clack are wired (`Play/PlaySound.cs`). Their takes wait for the owner's yes (audio.json "waiting"): until then a laser shot plays today's rifle or machine gun sound and the rest play nothing.
- The look-test film (`Scene/Gunfire.cs`, `Render/TrailPass.cs`), the gate scene and the stand-in battle fly bolts too.

**Models (real, straight in; GAME_BIBLE 8.20 written first)**
- `tools/blender/weapons/build_lasers.py`: `weapon_laser_rifle`, `_gun`, `_marksman`, `_shortgun`, `_pistol`, `_rifle_fp` (.glb + .weapon.json) and `spent_cartridge.glb`. Cooling sleeve with round holes (lit from inside), the fat square cartridge with the pressed cross and a glowing window, wooden stocks, the gun's folding legs, the marksman's tube sight in its cloth sleeve, the short gun's flared mouth, the pistol's wire stock. Each keeps today's grip, fore-grip and stock points within 2 cm and its muzzle socket (checked in the script and in a test).
- The Ox (`tools/blender/build_ox.py`): the deck gun is a laser machine gun (cooling sleeve, emitter and lens), a cartridge drum in place of the ammo box, a power lead in place of the belt. The lead keeps the belt's node, strip and period, painted as a cable with bright bands, so it still slides as the gunner fires.

**Data:** `weapons.json` bolt blocks and `boltFriendClear`; `planet.json look.bolts` (new keys: light, reach by weapon, cell, perCell, inAir, inVolume, smoke, flash, muzzle, sleeveHeat, scorchSize); every number has its settings line in the lasers groups (F1 Weapons "... bolts", Planet "Bolts").

## Crash checks (each seen failing once on purpose)
`tests/Dirtside.Sim.Tests/V012BoltTests.cs`: a bolt's hit lands range/speed later; a body gone first is passed over and the bolt flies on; pierce stops at its count, at the Shield bug's iron, and never enters a man; a man with a mate anywhere on his line holds fire; the list never fills silently and allocates nothing; 400 shooters for 2,000 ticks; bolts in flight saved and landing after loading.
`tests/Dirtside.Tests/V012BoltWindowTests.cs`: the shaders the bolts touch compile; `MAX_POINT_LIGHTS`, `BOLT_CELLS`, the bolt light struct and head and the bolt record match their GLSL twins; look.bolts has a colour for every weapon; the laser models load with their points.

## Joint files changed (one line each)
- `src/Dirtside.Sim/View.cs`: **report line:** `HappeningKind.Bolt` documented as built (flight and landed forms, `What` bit 0x100 `BattleSim.BoltLanded`); no member added.
- `src/Dirtside.Sim/Battle/State.cs`: `FxKind.Bolt` appended.
- `src/Dirtside.Sim/War/V012Data.cs` (my C0 blocks): `BoltFriendClear`; `BoltsLook` gains Light, Reach, Cell, PerCell, InAir, InVolume, Smoke, Flash, Muzzle, SleeveHeat, ScorchSize; new `BoltReach`. `BattleData.cs` reads `boltFriendClear`.
- `src/Dirtside/Render/FrameLighting.cs`: set 0 bindings 5 and 6 (bolt lights), `Bolts` property. `FrameRenderer.cs`: `Post` property. `PostPass.cs`: `IPostBolts` and `Bolts`.
- `src/Dirtside/shaders/fx.comp`: small particle kind 7 (a laser's marks). `crowd.vert`: burn outputs (locations 11, 12; `lookAge.y` masked to its 8 bits).
- `src/Dirtside/Crowd/CrowdPart.cs`: burns per slot (Burnt, BurnAt, BurnWeapon, Charred), packed into the spare top bits of the instance's Lost and Age words.

## Clips for the humans track
- **Laser reload** (pull the cartridge, throw it down, push a new one): today's Reload act. Mixamo candidates: 176 standing, 181 crouched, 175 prone, 177 walking, 155 running.
- **First person (W5):** start each bolt the steered man fires at the held `weapon_laser_rifle_fp` muzzle, not the rules' muzzle.
- **Weapons to bind to the Rifle bone (W5):** `weapon_laser_rifle` (riflemen, Engineers, medics), `weapon_laser_gun` (gunners), `weapon_laser_marksman`, `weapon_laser_shortgun` (short gun kit), `weapon_laser_pistol` (sergeant), `weapon_laser_rifle_fp` (first person). Looks: gun, wood, steel, cloth, and glow (the cartridge window and the sleeve's holes: light them in the bolt colour at each shot, dim the window as his charges run down).

## Not done (and why)
- The sleeve's holes and the cartridge window glowing **on the soldier** wait for the humans track (W5) to bind the new weapons; until then soldiers carry today's rifles. The hot sleeve already glows and steams in the effects.
- In first person a bolt leaves from the rules' muzzle (0.7 m ahead at aim height), not from the held rifle's drawn muzzle.
- The cartridges icon is redrawn (review), but the icon sheet can't be remade on this branch: `make_icons.py` stops on order icons other tracks still owe. For the join: run `python tools/icons/make_icons.py` once those exist.

## Please try (the owner)
1. A night firefight of about 300 men and 6 gunners against a wave (`python tools/run.py --gpu --max 20 -- <the game>`): frame time, and whether the bolts read in smoke and in the dark.
2. The same at noon on Vast.
3. Whether the green bolts can be mistaken for the bugs' green glow.
4. Watch a squad in a column: men behind others hold fire until they have a clear line.
5. The Ox's deck gun firing: the lead's bands should run into the gun.

## Questions for the owner
1. The short gun's fan shares its damage over its 5 bolts (one pull, same total). Say if each bolt should hit for the full amount.
2. Under direct control the player may still hit a mate he aims straight at (the owner: "our vehicles can hurt our men only when driven by hand", read the same way for guns). Say if hand-fired bolts should also stop at a mate.

## Review (wave 2)
Fixed in `track/v012-lasers`:
- **Never through each other, made absolute.** A man whose bolt would strike one of ours first still fired 1 time in 500 (old rule kept). Now he always holds fire.
- **The short gun's fan** could strike a mate with its side bolts (only the middle line was checked after the aim's stray). Every bolt of the fan is checked now (`FanMeetsOurs`).
- **The Ox's deck gunner** could be held forever by his own vehicle on his line (he sits behind its middle). The vehicle he rides no longer counts. Our big vehicles (Ox, trucks) are now found on a line even when their middle is squares away.
- **Crash:** making "Most bolts in flight" smaller in F1 (or loading a war with a bigger list) while bolts flew cut them off and then read past the list's end. The bolts past it now land at once, counted. New check `AShorterListWhileBoltsFlyLandsTheRestEarly` (seen failing once).
- **Words:** the soldier card said "magazines": now "cartridges" (the flamer "refills"). Settings: "Marksman's rifle" -> "Marksman's laser"; magazine lines -> "charges a cartridge" / "cartridges carried"; "bullets and blades" -> "bolts and blades".
- **Cartridges icon** redrawn: three fat square packs with the pressed cross and a blue window in an open box (sheet remade at the join, above).
- For the humans track (W5), added to their list: in first person the bolt should leave from the held laser rifle's drawn muzzle (today from the rules' muzzle 0.7 m ahead).
Checks run once at the end: `V012BoltTests` 7 of 7 pass.
