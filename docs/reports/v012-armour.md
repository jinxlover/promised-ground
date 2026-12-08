# v0.1.2 track armour (wave 4)

Branch `track/v012-armour`, worktree `E:/Dirtside-data/wt/v012-armour`, cut from `v012` after the Wave 3 join (07617cb).
Plans: B13 gaps 4-13 and 34 (data side), board q42 and q43, the owner's "Vehicles" answers, v0.1.1 item 3, the EXEC012 armour brief.

## Status
Done. 6 crash checks pass, each seen failing once. Release build: no new warnings (none in any file touched here).

## Done
- **Vehicle parts** (`War/BattleSim.War.Armour.cs`, `data/battle/armour.json`). Every vehicle has its parts laid out as boxes in its own frame:
  - Transport (cx12): engine, gearbox, front and rear wheels, driver.
  - Sower: the same, plus rack mount, launcher, rockets, gunner, loader.
  - Construction Vehicle: engine, gearbox, two tracks, digging arm, driver, operator.
  - Howitzer tank and Ox: engine, gearbox, two tracks, turret ring, breech, barrel, sight, shell rack, driver, gunner, loader, commander.
- **Hits are traced.** A hit meets the plate on the side it comes from (bodies.json front, side, rear, top; thicker at a slant). What goes through runs on through the hull, and each part in its way takes a share, less after each part.
  - Bug blows come from the bug's side, at the height its size reaches, as strong as its weight.
  - Spit comes from above. A blast is one heavy hit plus a few fragments traced to points across the hull.
  - Rams, bolts and flame go through the same rules.
- **Each part is whole, damaged or destroyed**, and that is what the vehicle can do:
  - Engine, gearbox, track or wheels: damaged slows it, destroyed stops it (it can't turn on its tracks either).
  - Turret ring: damaged turns slower, destroyed jams. Breech, barrel or launcher destroyed: the gun is silent. Damaged breech: slower reload. Damaged barrel: wider shots. Sight: shorter reach (the howitzer tank: wider shells).
  - Shell rack: damaged may catch fire; destroyed may blow up (cook-off): everyone aboard dies, it bursts, it is a wreck.
  - Engine destroyed may burn. A fire hurts the hull each second; the crew may put it out; a burning rack may blow.
  - Digging arm destroyed: the Construction Vehicle builds nothing.
- **Crew seats.** What reaches a seat wounds or kills the man in it. An empty seat is taken by another crewman after armour.moveOver seconds (driver first, then gunner, loader, commander). No driver: it stands still. No gunner: the gun is silent. No loader: reloads take twice as long. No commander: shorter reach. The Ox's deck gunner sits in the commander's hatch; moved inside, he stops working the deck gun.
- **The transport's driver** is no body of his own: he can be killed. Then a rider takes the wheel after moveOver seconds; with nobody aboard, it is a wreck.
- **A crewless vehicle is a wreck** (v0.1.1 item 3), every kind. **The Ox and the howitzer tank now leave wrecks** (iron back when cleared, like the others).
- **Mending, worst part first.** Standing, not burning, with no bug within armour.calm, the crew mend it (faster with more of them). A repair depot mends parts four times as fast, for iron.
- **Smoke by themselves** (no button): the Ox (3 a load), the howitzer tank (2) and the Sower (2) throw a short wall of smoke toward the attack when they back up within 6 s of a hit, or toward the front when on fire. Refilled when they take shells or rockets.
- **Bench shooting.** The men in the transport.flapShooters seats nearest the flap shoot at bugs their squad sees, wider while it moves (transport.moveAim). Hold fire stops them. Everyone riding shoots wider while moving.
- **Attack-move.** Under Attack the howitzer tank and the Sower stop to fire at reported crowds on the way, then drive on. The Ox already did.
- **The Ox:** an Attack order on a bug makes that bug its own target while its crew see it (the window re-sends the attack as the bug moves, so it keeps it). G or its new Fire button fires its shells at a spot. Its label and fire marks work like the howitzer tank's.
- **Nobody shoots through our own:** the Ox's crew hold fire while any man of ours is on the gun's line (lasers' FriendOnLine). Bench men use the soldiers' own check.
- **battleTank.armour removed** (it was read nowhere): the Ox's plate is bodies.json front/side/rear/top, as for every vehicle.
- **For the cards (rtsui):** `IWar.CopyVehicles` fills `VehicleNow`: a bit for each working part (Modules), Damaged, Burning, crew able of full, health, shells and the most, smoke left, and a word ("Tracks broken", "On fire", "No driver", "Gun out", "Damaged"...). `IWar.CopyModules(layout)` names each part and what it is. Part pictures: icons `module.engine`, `.transmission`, `.tracks`, `.wheels`, `.turret`, `.breech`, `.barrel`, `.optics`, `.rack`, `.arm`, `.driver`, `.gunner`, `.loader`, `.commander` (`tools/icons/v012/armour.py`). The strip's label shows the same word.
- Data: `armour.json` (layouts and every number), settings groups "Vehicle parts", "Vehicle parts by kind", "Vehicle smoke and racks" (track armour). `tools/release_needs.d/armour.txt`.

## Joint and other tracks' files touched (one line each, for the join)
- View.cs: **not changed**.
- WarView.cs (my C0 block): VehicleNow gains Damaged, Burning, Layout, Health, Full, Shells, ShellsMost, Smoke, SmokeMost, Word (all with defaults, so the old constructor still works); new `ModuleInfo`; IWar `CopyModules`; WreckKind gains Ox, HowitzerTank (at the end).
- V012Data.cs (my C0 block): ArmourData, ArmourKind, ArmourModule, ArmourDoes rewritten.
- Build4Data.cs, war.json battleTank, settings.json: battleTank.armour removed.
- Drive.cs: `HurtVehicle` goes through `ArmourKnock`; `DriveStep` multiplies top speed by `ArmourPace` and stops it at 0 (two lines).
- BattleSim.Orders.cs: `OxOrder` beside `GunTankOrder`; `Doing` shows `ArmourSays` first.
- BattleSim.Fires.cs: `Guess` and `Firing` for the Ox.
- RepairDepot.cs: depots take vehicles with hurt parts and mend them (`DepotMend`).
- Build.cs (one condition) and Plough.cs (one condition): a broken arm builds nothing.
- CommandPanel.cs: the Ox's row gains Fire; G works for the howitzer tank and the Ox; `SendFireMission` sends Fire to the Ox. CommandsDraw.cs: the Ox's fire marks.
- CrowdVehicles.cs and CrowdVehicle.cs: the Ox and howitzer tank wrecks are drawn. They use vehicle-look's wreck models when the sidecars name them; until then a charred tank stand-in, like the other three wrecks had.

## Crash checks (`tests/Dirtside.Sim.Tests/V012ArmourTests.cs`, each `run.py --max 3`, all 6 pass, 6 s)
Each was broken once on purpose and seen to fail:
1. A blow from behind meets the rear plate (front from ahead, top from above) and reaches the engine at the back, not the barrel. Broken by reading the face from the vehicle's own heading.
2. A whole transport drives; one with its rear wheels destroyed stays put and says "Wheels broken". Broken by the drive not reading ArmourPace.
3. The Ox's shell rack hit with the cook-off sure: it blows, the Ox is an Ox wreck, nothing breaks. Broken by a cook-off that never killed the hull.
4. An Ox made at the gun works, crew seated; all crew dead makes an Ox wreck. Broken by leaving the Ox out of WreckOf.
5. Of 11 men on the benches, only the flapShooters seats nearest the flap shoot. Broken by letting every rider shoot.
6. Damaged and destroyed parts, a fire and the seats survive a save and load; 40 ticks of the war step allocate nothing. Broken by marking the parts' health as not saved.

Also run once because I changed settings, saving and Drive.cs: `Every_number_has_its_settings_line`, `EveryNumberIsDescribed...` and the 7 drive checks: pass.
`SaveTests.EverythingIsSavedOrMarked` fails on `RoomFile.Read is static` — that is in v012 already (not this track); the armour state passes it.

## Clips for the humans track (Mixamo; `E:/Mixamo/INDEX.md`)
| Act | Clip name | Mixamo |
|---|---|---|
| Aim from a transport bench (Act.Aim while Riding) | `ride_aim` | 0026 "Rifle Kneel To Aim" (closest to a seated rifle aim; no sitting rifle aim in the library); spare 0797 "Aim Pistol While Sitting" for the sergeant |
| Fire from a transport bench (Act.Fire while Riding) | `ride_fire` | 0026 held, with today's fire clip's recoil over it; spare 0775 "Sitting Gun Motion" |

Until these come, a rider aiming or firing plays today's Aim and Fire acts at his seat.

## Not done
- The machine card itself (drawing the parts) is rtsui's: the data and pictures are here.
- The Ox and howitzer tank wreck models are vehicle-look's (same wave). Until they join, the wrecks are drawn as charred stand-ins.
- No fuel effects (the owner: fuel later).

## Please try (the owner)
1. Let small bugs reach an Ox from behind, then from the front. From behind its engine and gearbox suffer; from the front they mostly scratch the plate.
2. Watch a damaged tank's label: "Tracks broken" (it stops), "Engine out", "Gun out", "On fire". Park it with no bugs near: its crew mend it, the worst part first. Park it by a repair depot: faster.
3. Shell an Ox's back until its rack goes: sometimes it burns, sometimes it blows up and leaves a wreck.
4. Kill a tank's driver: it stands still a few seconds, then another crewman drives on.
5. Put a squad in a transport and drive past bugs: the men by the flap fire, worse while moving. Press Hold fire for the squad: they stop.
6. Give the howitzer tank or a Sower an Attack order past a reported crowd: it stops, fires, and drives on.
7. Right-click a big bug with an Ox selected: it keeps that bug as its target while its crew see it. Press G (or Fire on its panel) and click the ground: it fires there.
8. Back an Ox away under attack: its crew throw smoke toward the bugs.

## Questions for the owner
1. The transport's driver is not a soldier of his own. If he is killed, a rider takes the wheel after 6 seconds; with nobody aboard it is a wreck. Fine?
2. The Ox, howitzer tank and Sower carry smoke (3, 2, 2 a load). The transport and the Construction Vehicle carry none. Should they?
3. Crews mend their vehicle from inside, with no bug within 40 m. Should they get out to do it (they could be hurt)?
4. Small bugs now mostly scratch an Ox's plate (before, every blow hit its health in full). The numbers are in "Vehicle parts" on F1.

## Review (wave 4 review, 7 Dec)
Read the whole diff against v012, the owner's newest answers and the brief. Found and fixed:
1. **Smoke never thrown when backing off under attack.** In `ArmourHit` the line that remembers the hit (`a.HitAt`, `a.HitFrom`) sat inside the end-of-line comment before it, so it never ran: crews only ever smoked when on fire. Put back on its own line. Check 1 now also asserts the hit is remembered (seen failing with the line taken out, passing with it).
2. **The Ox laid on a chosen bug it can't dip onto.** The chosen-bug shortcut in `OxTarget` came before the gun-dip check, so a chosen bug in a hole below kept the gun laid on it for ever without firing. The dip check now comes first.
3. Check 6: its last line ("the loaded war goes on" for 3 s) was also swallowed by a comment; it now runs.
Nothing else found broken: parts, plates, seats, cook-off, wrecks, bench shooters (rearmost seats by bodies.json benches), attack-move, the Ox's Fire, friend line, depot mending and the card data match the brief. The Ox and howitzer tank wrecks still use the stand-in until vehicle-look's wreck models join (noted above). Armour checks: 6 of 6 pass; rules and game projects build with no errors.
