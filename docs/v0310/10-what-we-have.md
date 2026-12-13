# v0.3.10 aircraft: what we already have

Read on 12 December 2026 from the repo at `adf23ae5` (v0.3.9 merged). Read only: nothing was built, run, tested or measured.
Short paths: **Sim/** = `src/Dirtside.Sim/`, **Win/** = `src/Dirtside/`. "Not found" means a search of `src/` and `docs/` found nothing.
Re-check line numbers before editing.
**A study, kept as it was written.** The owner has since named the aircraft: where this says Harrow, Billhook and Dray, read Sparrow, Billygoat and Lifter Mach 1.

---

## 1. The short answer

1. **We already fly three craft.** The Bombing run (v0.3.2) draws a modelled 9 m craft that dives in, flies the line, drops bombs at the right second and climbs out. But it is a drawing only: no body, no health, no crew, nobody can shoot it, select it or lose it.
2. **The call system is the ready-made door for strike craft.** Picking, drawing the stroke, a man pointing, orange smoke, the ring, cost, cooldown, danger rings, the map, the bug player's view, online and the computer player all work for any new row in `data/battle/war.json` "calls".
3. **Six human aircraft are already named, reasoned and painted** (section 3): Harrow, Billhook, Dray, Thresher, Wren, Midge. Nothing of them is in the code.
4. **Flight exists in the rules, for one body only:** the Mourner (height, cruise, banking turns, landing, falling with a lost wing, being hit in true 3D). Every "is it flying?" test names the Mourner by role, so none of it applies to a craft of ours until it is opened up.
5. **The biggest hole: nothing the bugs have can reach the sky.** Their only flyer drops stones. A human aircraft today would be untouchable, so it would have no price in battle.
6. **Two written designs disagree** about where strike craft live: on a pad, or in orbit. The owner has not ruled (section 3.3).

---

## 2. The owner's own words that bind this

| Ruling | Where |
|---|---|
| "Afterwards plan the next version around releasing aircraft for humans look at the helldivers strike craft and call ins" (12 Dec 2026) | The order for this plan. Not in `docs/` yet. It names the feature, so "fixes only" doesn't block it |
| "focus on patches/fixes for now and no new features unless I specifiy" | `docs/PLAN.md:14` |
| "We dont need to worry about late war and megastructures or game enders or wonders ok? ... destroy the high HP HQ to win" | `docs/PLAN.md:13`. **No craft may end or swing a war** |
| "player agency matters in macro decisions more than in micro decisions" | `docs/PLAN.md:6`, `docs/design/GAME_BIBLE.md:58`. Crews fly themselves; by hand is for fun |
| "If flying bugs exist the next build should have anti air guns" (10 Dec) | `docs/design/GAME_BIBLE.md:1171`. Built in v0.3.4 |
| "Artillery should be as fun to use as it is in Defilade." | `docs/design/ARTILLERY.md:6`, `GAME_BIBLE.md:251` |
| Everything Gravedigger is out, no elite troops, drop coffins out | `docs/design/DESIGN.md:10`; drop pods "Dropped by the user (4 December 2026)" `docs/design/COVERAGE.md:100`; "No drop pods for men" `DESIGN.md:440` |
| No alarms | `GAME_BIBLE.md:1097`, `:1121`, `:1148` (no siren for an incoming craft) |
| "make sure no elements overlap or crowd eachother" | `docs/PLAN.md:9`. Matters for the call bar (section 4.2) |

**I found no ruling by the owner on any single aircraft.** The six craft carry no ✔, and an unmarked line is a proposal (`GAME_BIBLE.md:35`).

---

## 3. What is already written about aircraft

### 3.1 The six craft (`GAME_BIBLE.md` 5.3 lines 244-248, reasons in 8.7 lines 584-589)
Naming rule: *ground vehicles after working animals and loads, aircraft after farm tools and carts, drones after small flying things* (`:228`).

| Craft | Shape and its reason | Its price |
|---|---|---|
| **Harrow** (fast strike craft) | Short thick wings, bombs below, engine on its back: comes in low, engine away from dust and ground fire | One pass, then home. Open problem in 8.12 |
| **Billhook** (hovering gunship) | Two big ringed fans, thin body: must stand still over a trench; rings keep blades off wire, trees, bodies | Thirsty, loud, flattens what is below |
| **Dray** (transport; also the pick-up craft) | Four ringed fans, side doors, ramp: stays level while 12 armoured men move; sets down in any gap. Twelve seats, four stretchers, ropes, door guns | Slow. "The last one always leaves somebody" |
| **Thresher** (heavy bomber) | Very long straight wing, four engines, fat belly: long wings lift most at low speed from a poor field | Can't turn, hurry or hide. Can be shot down |
| **Wren** (attack drone) | Small, stubby, a charge for a nose: nothing on it made to last | One target, then gone |
| **Midge** (scout drone) | One eye with lifting gear, to see behind the next bank | The operator is helpless while he flies it |

Also written: the **Flight Boss**, the ship's aircraft voice (`:262`); the ship has "a gun deck, a flight deck and a records room" (`:256`).

**A painted sheet exists:** `bible_art/05_aircraft.png`, all six. Use it for size and kind only: it is brown, and brown plate is rejected (`GAME_BIBLE.md:560`, `:1471`). Ours is black, white and orange. The sheet isn't in git.

### 3.2 How they should work
- *"**Aircraft** need pads and turnaround time. They dodge and drop flares by themselves. Anti-air ... is available before aircraft are."* `DESIGN.md:582`. Our anti-air is in since v0.3.4, so the order is right.
- Match start: no aircraft, no heavy guns, no damage calls. `DESIGN.md:49`. Research unlocks aircraft. `DESIGN.md:389`.
- **The strike list, "Flights (Harrow craft). Quick, few uses, then rearm"** `DESIGN.md:482-491`: Strafe (cannon along a line), String (bombs across a line), Scatter, Fire / Smoke / Gas String, Rocket Pass (hits the nearest armour), Anvil (one very large bomb), Thresher Run (wide, dragged, can be shot down). Standard call: **Reload flight**, "send the strike craft home to rearm" `:464`.
- Guns against flights: guns have long cooldowns and no use limit; flights are quick with few uses. `DESIGN.md:466`, `:482`. **This "several uses, then rearm" idea is the part the Bombing run lacks.**
- Pilots eject, and keep their rank if brought home. `DESIGN.md:269`. A downed aircraft is a place to search. `DESIGN.md:704`.
- Building: an "aircraft pad" `DESIGN.md:368`. The hospital's roof mark "is for the Dray" `GAME_BIBLE.md:517`.
- Drones: the operator is helpless; answers are shooting, nets, smoke, jammers, killing him. `DESIGN.md:580`. *"In, few. One target, then gone. Never a swarm ... Shells must stay the star"* `docs/TACTICS.md:189-192`.
- Dray numbers for the old mission mode (shelved): first at 120 s, then every 45 s. `DESIGN.md:640`, `:919`. Freight 60 spaces for cut-off garrisons `docs/design/SUPPLY.md:182`.
- Old research rows, not read by the war: Transport aircraft, Gunships, Scouting and Attack drones (`docs/design/RESEARCH_TABLES.md:46-73`, `data/research.json:1198`, `:1217`). Today's tree is war.json "makes".
- Roof plate: every vehicle has one orange plate on the roof so "our own aircraft" know it (`GAME_BIBLE.md:567`). It is already on the models. Aircraft finally give it its reason.
- Orbit stays rare, and "everyday fire belongs to the guns your factory feeds" `docs/design/ARTILLERY.md:238`.
- The earlier gap list ranked air second: "No air at all ... Big". It waited until a flyer and anti-air existed. Both do now. (From two working notes of v0.3.2 and v0.3.3 that are not in the repo.)

### 3.3 Where the documents disagree (for the owner)
1. **Pad or orbit?** `DESIGN.md:582` says pads. `GAME_BIBLE.md:741` (8.12 row 8) says the straight-winged Harrow can't fly from orbit and "lives on an airfield". The craft we built comes **from orbit and back**, with a blunt hull, "no airfield needed" (`GAME_BIBLE.md:1067`). Both can be true: the built craft is the ship's; a Harrow would be the colony's.
2. **The built craft has no approved name.** Working name Flail, "the owner names it" (`:1067`).
3. Landing-field buildings, air crews and drone operators have **no reason line, so must not be modelled yet** (`:748`).

---

## 4. Calls from orbit (v0.3.2, plus the Plug in v0.3.5)

### 4.1 How one works
`Sim/War/BattleSim.War.Overhead.cs` (one thread); numbers `data/battle/war.json:245-256`; records `Sim/War/V032Data.cs:24-38`.

Pick, draw, pay -> a man points 3 s -> canister falls 2.5 s -> orange smoke for the call's delay -> it lands -> cooldown.

| Call | Price (first numbers) | Cooldown | Smoke | What lands |
|---|---|---|---|---|
| Orbital shelling (Age 3) | 60 iron, 80 shells | 1200 s | 30 s | 16 rounds of 30 kg in a 30 m circle |
| **Bombing run** (no research) | 30 shells, 30 coal | 300 s | 12 s | 12 bombs of 12 kg on a 120 m line, 3 craft |
| Ammunition drop | 10 iron + contents | 120 s | 8 s | crate |
| Weapon drop | 10 iron + kits | 240 s | 8 s | 2 each of machine gun, launcher, burner |
| Plug | 15 iron, 10 coal | 180 s | 10 s | shuts bug holes |

So a Bombing run's first bomb lands about **17.5 s** after the click, and the next run is 5 minutes away.

- Places: 8 slots, **4 on their way at once** (`:25`, `most` in the data).
- One cooldown per call, a single "ready at" time (`:27`, `:196`). **No uses, no charges, no rearming.**
- Who points: nearest able man of a rifle squad, Engineers or Medics that sees the spot now (`:113-137`). He dies: the next man starts again; nobody: called off and refunded (`:247-267`).
- Stroke: `Stroke` `:80` gives a fixed-length line to **Bombing only**; everything else is a point. `CallMark` `:89` the same: Bombing is a strip, the rest a disc.
- Landing: `Smoke` `:270` books every round ahead with `Launch`; `CallBurst` `:350` does blast, fire, crater, burnt ground; `AshRing` `:359` burns the bug dead in the mark; `Crush` `:395` for things that fall on people.
- Aim preview: seconds, enemies, ours inside, reason why not (`GuessCall` `:155`).
- Our men step out of the ring from the smoke onwards (`CallDangers` `:317`). Every 1 s the bugs' danger map is marked, so bugs that see it go round (`BugsBeware` `:309`).

### 4.2 The hand and the picture
- `Win/Play/CommandsCalls.cs`: Y (Classic) or Caps Lock lights the bar for one pick, 1-9 pick, click or drag. Plain keys, already unlike any other game's input codes. `docs/CONTROLS.md:412`.
- **The drag works only for `CallKind.Bombing`** (`CommandsCalls.cs:59`).
- **The bar holds 8 calls** (`Win/Play/CallMarks.cs:20`, `:44-46`). Five are used: **three places left** before those lists must grow.
- Small map and large map: `Win/Play/WarMap.Calls.cs`. Icons `assets/ui/icons/call.*.png`.
- **The craft:** `Win/Effects/FxRounds.cs:95-135`. It comes from the call's line, start second, speed and height (`CallNow`, `Sim/WarView.cs:447`). 90 m/s at 70 m, from 1200 m out to 1200 m past, diving from 400 m higher.
  Missing from the picture: no bank, no engine glow (its glow is set to zero, `:114`), no trail, no bomb doors moving, no bomb seen hanging, no damaged or wrecked form. Not in the ray scene (no rounds or craft found in `Win/Render/Rt`). It does cast sun shadows (the pass is in `Casters`, `:152`).
- Model `assets/models/flight_craft.glb`, made by `tools/blender/war/build_orbit.py:315`. **Its nose points +Z; vehicle bodies face +X** (`Win/Crowd/CrowdPart.cs:1027`).

### 4.3 The computer player
`Sim/War/BattleSim.War.HumanCalls.cs`: one call at most a thought. Shelling on a reported crowd of 30+, a run on 12+, laid along the crowd's way, **only if none of ours is inside** (`:35-58`). The Ctrl+U commander never calls (`:7`); it stays parked.
A new call kind needs its own line in the switch at `:19-26`, or it falls into the weapon drop's rule.

---

## 5. Things in the air today

### 5.1 The Mourner (Bomber bug)
`Sim/War/BattleSim.War.Mourner.cs`, `MournerHive.cs`; numbers `data/battle/tactics.json` "mourner"; body 20 in `data/battle/bodies.json` (health 180, flies 25 m, 6 m/s).
- **Height is `Body.Air`**, metres above the ground under it (`:7`). It reaches the picture as `BodyView.Lift` (`Sim/Battle/BattleSim.cs:199`).
- **Reusable flight step:** `Fly` `:267` turns at a limited rate, holds speed, looks ahead for high ground, climbs and sinks at set rates, never goes through the ground. Also: take-off run `:93`, glide and landing `:111`, file formation `:256`, orbiting a point `:215`, aiming a falling bomb at a moving target `:194-201`, release `:281`.
- **Falling out of the sky:** a lost wing means a spiral, then it dies or lies lame (`Spiral` `:162`). The model for a shot-down craft.
- A flight is a household of 5 (a group with one order): raid, move, hold, roost.

### 5.2 What "flying" means to the rest of the rules
One test: **`Flies(i)`** `Sim/Battle/BattleSim.V033.cs:51-53`: role is Mourner, alive, above 0.6 m. Everything follows from it:
- no pushing, no biting, not crushed (`Near.Up`, `Sim/Battle/BattleSim.Table.cs`); no bayonet (`Fight.cs:99`); no wire, traps or mines (`War/BattleSim.War.Wire.cs:146`, `Mines.cs:58`); flame only low down (`Flame.cs`, `Fires.cs:236`)
- blasts by true 3D distance (`FlyerReach`, `Mourner.cs:401`)
- men aim by true distance, machine gunners first (`Sim/Battle/BattleSim.Men.cs:108`)
- low smoke doesn't hide it (`SkyGun.cs:76`)

**Trap:** much of this also assumes the flyer is a **bug** (side checks, `FlightHouse`). Widening `Flies` to our craft without adding sides would let our own Sky guns' bursts hurt our craft: `SkyBurst` strikes everything that `Flies` (`SkyGun.cs:154-166`).

### 5.3 Our guns against the sky
- **The Sky gun** (Age 2, "Research: guns against the sky"; 35 iron, 10 copper, 20 stone, crew 3): `Sim/War/BattleSim.War.SkyGun.cs`. Picks, leads and bursts in true 3D, reach 350 m, 8 to 85 degrees, never below 12 m. By hand with T.
- **The Thatch** (gun works; 70 iron, 25 copper, 20 steel; most 4): same mount, on the move. `War/BattleSim.War.Thatch.cs`.
- **The 30 mm sky round is the only round we have that flies from any 3D point to any 3D point with a tracer** (`SkyShoot` `:111-132`). Good base for a craft's cannon.
- Targets are searched only in bug flights (`SkyPick` `:66`). Nobody has a gun that can aim at human craft, in either side's hands.

### 5.4 What the bugs could answer with: today, nothing
- Every bug attack is on the ground. The Glue bug's throw reaches 46 m across and lands on the ground (`data/battle/weapons.json` "spray"); the Flame bug's gout 25 m.
- **But the learning system is ready.** `data/battle/hive.json` "lessons", `Sim/War/HiveState.cs:233`. "sky" is taught by bugs killed from far off, and **Bombing run and orbital kills already count for it** (`Mourner.cs:404-408`). "round" (v0.3.4) is the copy-me example of a counter: killed by X -> learn Y -> fly round it (`War/BattleSim.War.SkyLesson.cs`). Each lesson has a "growth" it waits for, so a counter can come late.
- The computer Hive can be drawn to a building by worth (`HiveWar.cs:96`), so a pad would be attacked on foot without a new system.
- Biters already strip wrecks for iron (`War/BattleSim.War.Strip.cs`). **A downed craft carried home piece by piece comes almost free,** and it shows both natures.

---

## 6. Vehicles, crews and being made

| What | Where | For aircraft |
|---|---|---|
| **80 vehicle places** (trucks and all vehicles), shared | `Sim/War/BattleSim.War.cs:150` `TruckSlots` | Enough. "Is it a vehicle" = in that range (`Drive.cs:85`) |
| **How a vehicle is made:** a recipe with `"raises"` at the gun works; works, price, steel, people, research, the Make bar and reasons come with it | war.json:100-103, `War/BattleSim.War.Tanks.cs:8-21`; example `RaiseThatch` `Thatch.cs:33` | One recipe row, one Raise method and one `WhyNot` each. **No foundry for air yet.** Output stands in front of the works |
| A vehicle is a squad riding one vehicle body for good (`Ride`, `Trade`) | `War/BattleSim.War.Rides.cs:9-45`, `Sim/Battle/State.cs:273` | Fits a Billhook or Dray. It uses one of **128 squad places** (`MostEyes`), shared with rifle squads |
| **The drive model is ground only:** wheels and tracks, slopes, ruts, way planning round buildings | `War/BattleSim.War.Drive.cs:5-19`; `Move` hands every vehicle to it (`Sim/Battle/BattleSim.Move.cs:14`) | Can't be reused. An airborne vehicle must leave before that line, and then use a flight step like `Fly` |
| Orders: Move, Attack, Hold, Patrol, Follow, Fall back, Fire, queue | `Sim/Orders.cs:7` | All usable. Follow a squad = a gunship over an attack, with no new order |
| **Parts damage** by layout (engine, barrel, seats; up to 16 parts, 4 seats) | `data/battle/armour.json`, `War/BattleSim.War.Armour.cs:5-30` | New rows such as fan, wing, tail. `DoesNames` `:27` is a fixed list, so new jobs need code |
| Crewless vehicle is a wreck (the owner's rule); 256 wrecks; wrecks are cover | `War/BattleSim.War.Wrecks.cs`, `WreckKind` `Sim/WarView.cs:261` | One new kind each; `CrowdVehicles.cs:19` has a fixed list to extend |
| Mending: the repair depot mends parked vehicles; a damaged idle one drives there itself (v0.3.9) | `War/BattleSim.War.RepairDepot.cs:6-11` | **The pattern for a pad:** comes home, mended, refilled, goes back |
| Refill of shells and rounds from a store within 250 m | `GunTank.cs:57`, `Thatch.cs:60` | Rearming at a pad |
| **CX-12 Troop Transport:** carries one squad, driven by the player's word; boarding, unloading, seats | `War/BattleSim.War.TruckOrders.cs`, `Garrison.cs`, Make row war.json "transport" (10 iron) | The Dray's boarding and alighting. Squads are 9 since v0.3.1; the Dray's 12 seats still fit |
| People: crews cost population (`"pop"`) | war.json "crews" `:201`, "population" | A row each |
| Ages: 2 guns and sky guns, 3 steel, rockets, orbital shelling; 4 tanks, and the **Mast** that hears flyers within 1200 m | war.json "makes", "ages"; `War/BattleSim.War.Muster.cs:79` | Natural place: strike craft Age 3, gunship Age 4. The owner's numbers |

**Research today is 28 rows.** A new one is a data row plus an icon.

---

## 7. Weapons from above

- **Launch any round from any height:** `Launch(what, x, z, after, by, size, RoundFrom)` `Sim/Battle/BattleSim.Fight.cs:206`. `RoundFrom` holds a real 3D start, so a bomb or shell leaves the craft where it is drawn. List 2048 (`Sim/Battle/BattleSim.cs:36`), drawn 1024 (planet.json look.rounds).
- **Rockets fly from a true 3D point and direction** and burst on the first thing they meet (`Sim/Battle/BattleSim.Rockets.cs:11-46`), 384 at once. A Rocket pass can use them.
- **Laser bolts** can leave from any height (`BattleSim.Bolts.cs`; a man on the gun tower already fires down from 'y').
- **Blast** `Fight.cs:306`: damage, crater, thrown bodies, walls. Hits from steeply above meet the bug's **Top** armour (`Fight.cs:74`). A Shield bug has 5.3 in front and 3.2 on top (`data/battle/bodies.json:5`), so shooting down on it is a real reason for air.
- **Every shot needs a body to be "by"** (friendly-fire count, credit, which side). Calls borrow the man who pointed. A craft with no body must borrow too, or be given one.
- **Fire:** `LeaveFire` `Sim/Battle/BattleSim.Fires.cs:205`, only **256 burning places** in the whole war (`:12`); the oldest goes out when full. A fire string of 12 is fine; several at once on top of Sowers will push others out.
- **Smoke:** `Puff` `Fires.cs:155`. A Smoke string is cheap. **Gas of ours: not found** (gas is the bugs').
- **Friendly fire is real** for every blast and is counted. The aim shows red on ours inside.
- **Big smoke and dust** are limited clouds, and light through smoke costs frames (v0.3.3 report `docs/reports/v033-perf.md`, 3a). Downwash dust should be small puffs (`Win/Effects/VehicleKicks.cs`), not clouds.

**By hand.** Direct control (T) modes: man, Sower, howitzer tank, Ox, Plough, cargo, pit, nest, sky gun, Thatch (`Sim/Battle/BattleSim.Steer.cs:21`). The howitzer tank's aim view is a top-down view where the cursor is the aim point and the gun follows (`Win/Play/DirectAim.cs`). It is the best fit for a gunship's gunner: move the cursor, the gun follows, drag the view. First person sees 70 km out (`steer.json` farClamp). Online only the ship's player drives.
**G family** (`docs/CONTROLS.md:398`) and **Fire here** (Ctrl+right-click, `War/BattleSim.War.FireHere.cs:26`): Fire here is rifle squads only; Field, Walk and Hold are the guns'. A craft in hand can answer G as the howitzer tank does.

---

## 8. Seeing, fog and the camera

- **Our eyes** are stamped twice a second on 64 m squares: a squad sees 450 m of land and 350 m of bugs; trucks 0.6 of that (`Sim/War/BattleSim.War.Sight.cs:47-53`; war.json:152). A craft can stamp the same way, so **a pass that lifts the fog along its line is cheap.**
- **But men shoot only at what their own squad sees** (`:37`): air sight shows bugs to the player, not to the riflemen. Gun batteries do fire better when watched.
- Listening Posts hear bug groups in the ground and skip flights (`War/BattleSim.War.Listen.cs:28`). **No radar.** The Mast hears flyers.
- Night cuts our sight; lit pools and fires bring it back. Craft have no lamps. Flares were shelved in v0.3.9.
- **The bug player** sees the smoke and ring from the moment the smoke stands (`Overhead.cs:465`), and the craft with it. Human bodies are hidden where no bug watches (`Sim/Battle/BattleSim.cs:191`): a craft made as a body would pop in and out over fog. That needs its own rule.

**The camera matters more than anything here.** The view is a long lens (18 degrees, `Win/Scene/OrbitCamera.cs:36`). Worked out from `Distance` `:191` and `PitchFor` `Win/Play/PlayCamera.cs:33`:

| View width | Camera height over the ground | A craft at 70 m |
|---|---|---|
| 40 m | about 43 m | above the camera: never seen |
| about 61 m | about 70 m | level with it |
| 100 m | about 125 m | seen, but drawn about 70 m "up" the ground from where it really is |

So: gunships should fly low (the Mourner's 25 m shows from about 25 m wide), a fast craft needs its **shadow running along the ground**, and a hovering one a mark under it. Selecting and clicking things at height: the ground pick and the Mourner's hover exist, but clicking a craft drawn 70 m from its own ground point needs checking.

---

## 9. Online, Spectate, saves, speed, sound

- **Protocol 8** (`Win/Net/Wire.cs:15`). Already sent: bodies with Lift, velocity, aim yaw and pitch, and a roll (`Tip`); calls with the craft's line and second; mounts; rounds. **Not sent for a body: nose-up pitch, and bank as separate from tipping over.** The picture can work both out from how the body turns and climbs, so no new field is certain. New order kinds, call kinds, round kinds or view fields raise it to 9, and `docs/ONLINE.md` changes first. The lobby is redeployed with the new build and number at release.
- The guest sends at most 20 orders a second (`Sim/Orders.cs`, Labour): fine.
- **Spectate** (`data/spectate.json`, `Sim/War/BattleSim.War.Spectate.cs`) has squads, pits, Ox, howitzer tanks, waves and a script of research, make, build and switch. **It has no call step and no flyers,** so aircraft would never be seen there without a new step. It is the cheapest place for the owner to judge the look.
- **Saves:** fields are found by name; old saves may break (the owner's word). Each new fixed list needs a place in the save.
- **Speed:** a call-drawn craft costs a few instances a frame. A crewed craft is one body plus pieces, like the Thatch. Not measured. Budget gap: `docs/asset-conventions.md` "everything else 3k" triangles; aircraft need a row of their own, near the truck's 40k.
- **Sound:** no new sounds unless the owner gives them. No craft sound was found: the Bombing run is silent until the bombs burst, and only shells, pods and rockets have a flight sound (`Win/Play/PlaySound.cs:518-528`). The files hold `vehicle_engine`, `tank_engine` and `rocket_flight` loops. Reusing one is a question for the owner.

---

## 10. What each craft needs

**Two ways to build one.**
- **A. A called craft** (like the Bombing run): drawn from the call's own numbers, no body. Cheapest, safest, works online now. It can't be hit, selected or lost, unless given health and a "shot down" stage.
- **B. A crewed craft** (like the Thatch): a vehicle body with a crew, made at a works, owned, ordered, hurt, mended. Needs the flight step, the "flying" tests opened up, a pad, and an enemy that can reach it.

| Craft | Way | Rules needed | Picture needed | Already there |
|---|---|---|---|---|
| **Strike craft** (Strafe, String, Scatter, Fire and Smoke string, Rocket pass, Anvil) | A | New call rows; **uses and rearm** beside the cooldown; `Stroke`, `CallMark` and the hand's drag opened to more than Bombing; a cannon pass along a line; a rocket pass that finds the nearest armour; a computer-player line each; room on the bar past 8 | Bank, engine glow, a running shadow, cannon flashes and ground spurts, shells falling from it, a burnt strip; a Harrow model or a bettered Flail; icons | The whole call, the craft, bombs, fires, ash, danger rings, map, online |
| **Thresher** (heavy bomber) | A, slower and lower | Long wide mark; slow enough to be shot at; health and falling | Big model, turning engines, crash, wreck | Same as above |
| **Billhook** (gunship) | B | Hover and slow flight; circle or stand over a squad it follows; chin gun with a downward arc; own targets; hold fire; rearm and fuel as "go home" at a pad; parts; crash, crew out or dead; T by hand | Hull, two fans that tilt and spin, gun, damaged, wreck, downwash on dust and grass, card, pad | Thatch pattern, `Fly`, sky round, aim view, wrecks, repair depot |
| **Dray** (transport) | B, or a called version | All of the Billhook's flying; landing on rough ground, clear-space test (`DropFits` `Overhead.cs:168`); boarding and alighting; ropes; stretchers for v0.3.9's medics; crushes what it lands on | Hull, four fans, doors, ramp, men seated and on ropes (new motions), dust | CX-12 boarding, `SectionFall` landing on engines, medics and the ship's bay |
| **Midge** (scout drone) | B, small | Operator stays helpless; eye from the air; falls to rifle-like things the bugs lack | Small model, operator with a board | Sight stamps, squads |
| **Wren** (attack drone) | B, small | One target, then a blast; few; never a swarm | Small model | `Blast`, operator as Midge |
| **The pad** | Building row | Purpose, place test, rearm and mend, crew, what the Hive thinks it is worth, the computer player's placing | Model with damaged, ruin and build stages; **reason line first** (`GAME_BIBLE.md:748`) | Repair depot, building rows |

**Shared work for every craft of type B, once:**
1. Open "flying" to human craft, with sides, in every place of 5.2. This is the riskiest edit: many files, many threads.
2. Skip the ground drive model (`Move.cs:14`), vehicle boxes, ruts, ramming and "men in the way" while aloft (`Drive.cs`).
3. An answer from the bugs. Without one, aircraft break "everything costs something" (`GAME_BIBLE.md:314`).
4. Falling, burning, a crash that crushes, a wreck the Biters strip.
5. Men riding: they sit at a fixed 1.1 m today (`Sim/Battle/BattleSim.cs`, the Lift line), so riders would float below a flying hull.
6. Group sign, card, name and panel. `VehicleOf` knows four armed kinds (`Win/Play/CommandPanel.cs:118-130`).

---

## 11. Gaps in one list

1. No human flyer in the rules, only a drawing.
2. No bug that can hurt something in the air.
3. No uses, rearming or turnaround. No pad.
4. Only one call has a direction; only 3 places left on the call bar.
5. No cannon or rocket run along a line.
6. "Flying" is written for one bug.
7. Craft fly above a close camera.
8. The built craft has no bank, glow, damage or wreck.
9. No craft in Spectate.
10. No sound for craft.
11. No reason lines for the pad, air crews and drone operators; the Harrow's line is marked unsolved.
12. A crewed craft's bank, nose-up and fan angles are not in the view.

## 12. Questions only the owner can settle
1. **Where do strike craft live:** down from the ship (as today's, no building), or on a pad in the base that can be attacked? Or the ship's first, the colony's later?
2. **Can aircraft be shot down,** and by what: a new bug, the Mourners, or an older bug that learns it?
3. **Which craft in this version?** The order's words ("strike craft and call ins") point at the strike craft first; Billhook and Dray are the big next step.
4. **Names:** keep Harrow, Billhook, Dray, Thresher? Name the built craft (Flail)?
5. **Sound:** silent, an existing engine sound, or will the owner supply some?
