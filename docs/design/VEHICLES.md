# VEHICLES AND THEIR CREWS
4 December 2026. The one document for ground vehicles. Aircraft stay in GAME_BIBLE.md 5.3 and 8.7. Its other half is [SUPPLY.md](SUPPLY.md): **the two now agree in every number.** ✔ is the user's decision. **Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played.

**v0.1.2: what is built (owner's board answers, 6 December 2026; `reports/v012-drive.md`, `v012-armour.md`, `v012-vehiclelook.md`, `v012-artillery.md`). This wins over everything below.**
- **The truck is the CX-12 Troop Transport:** it carries one squad and no goods, goes only where the player sends it, and its button says **Unload**. Men queue and climb in; a band too big splits off a full squad that fits; the men nearest the flap shoot, worse while moving. The Mule is not built.
- **One drive model:** wheels steer through arcs and never turn on the spot; tracks pivot. Slopes slow and steep ones are refused (nothing tips). Mud only slows. Trucks crawl over a single trench; tanks dip through wider ones harmlessly. Plain ruts that fade.
- **Reverse** is a button and key; short moves behind back up by themselves. Computer drivers plan round buildings, holes, bog and our men and say "Can't get there" rather than loop. Our vehicles hurt our men only when driven by hand.
- **Parts:** engine, gearbox, tracks or wheels, turret ring, gun, sight, shell rack and every crew seat; damaged or destroyed, each with its effect. Fires and cook-offs. Crews mend the worst part first when no bug is near. A crewless vehicle is a wreck. The Ox, howitzer tank and Sower throw smoke when backing away under fire.
- **Guns:** pits can be packed up, dragged slowly by the crew, towed by the transport, the Construction Vehicle or the Ox, and set up again. A gun short of crew turns slower.
- **Look:** springs, wheels and tracks drawn moving, dust, mud, splash, spray, exhaust, headlamps. The howitzer tank has its real model; the Ox and the howitzer tank have damaged hulls and wrecks.
- **Fuel** is put off by the owner.

**In ten lines**
1. Every vehicle keeps the name and job it already had. The **Ox** is the battle tank, the **Mule** the truck.
2. Ours look like **machines with a roof of steel slates:** dead straight, bolted, scarred, shut.
3. **Big bugs break infantry. Tanks break big bugs. Small bugs break a lone tank. Infantry breaks small bugs.**
4. **Moving keeps a tank alive. Standing still gets it glued.** Crews know that, and keep moving beside a pinned squad.
5. Four people sit in an Ox. When it dies they get out and run, and you can fetch them. Stopped isn't dead.
6. You use five orders, and four of them already existed. The crew picks shells, goes for more, **and comes back to its order by itself.**
7. The screen shows four things: can it move, can it shoot, can it see, are they getting out.
8. A tank costs about as much to make as **one load of its own shells.** Tanks and people are cheap here. Shells are dear.
9. A poor colony gets a gun truck pushed along rails at about day 15 to 20, long before the Ox.
10. **Build the Ox and the Mule first, as grey boxes,** and let the user drive for ten minutes before any model.

**What the user decided** ✔ *"Vehicle crews, armed vehicles, sci fi tanks, shells, logistics, ammo creation and usage, resupply."* Build on what exists. Black, white and orange by default, and players repaint. A practical reason for every design. Humans spend lives and scorch the earth. No elite troops. No gas gear. Engineers build everything.

| | **For the user to decide** | I recommend |
|---|---|---|
| 1 | **What comes first:** the table below, the same in both files | Yes |
| 2 | **The Ox's look:** a low split roof, and a neck that rises when the gun looks down | Yes, after two small test pictures (section 3) |
| 3 | Plates made partly of bug shell, pale at the cut edge | Yes. The sci-fi look and the theme in one thing |
| 4 | **Is it right that a lost tank hardly hurts the factory?** It costs a crew and heavy ore | Yes. It suits humans who spend lives. The other way is a bigger recipe |
| 5 | A crew ordered *At all costs* doesn't get out, and doesn't stop for our own hurt | Yes, shown and never commented on |
| 6 | Gas gets into a shut tank in about 50 s | Yes. *Gas means leave* stays true for everyone |
| 7 | The name **Badger,** which a real South African army vehicle has, with the same job | Keep while we work. Change it before anything is public |

**What is built when** *(one table, the same in both files. Nothing is deleted, only put in order)*

| | Vehicles | Supply |
|---|---|---|
| **W2** | **Ox and Mule.** Six parts that matter: track, engine, gun, eyes, hull, ammunition. Four people who get out. Climbing, glue, one kind of wreck. Escort and Fire from here | Honest boxes, saving and plenty, the one sign, shelves, pits of one kind, several dumps, Mules from the map's edge. **The Ox fills at the dump.** The bugs' fillings |
| **W2, if there is time** | Pannier | It serves the trench. A charge laid in a dump |
| **W3** | Badger, Litter, Hound, Plough, **Rail truck,** and the Thatch once the Mourner (Bomber bug) flies. The other parts, crews getting better together, stripping wrecks, the vehicle's card | The join to the factory, new recipes, fuel, a belt or rails into a gun pit, larders |
| **W4** | Vehicles ride on Flats | Trains, promises between colonies, pipelines |
| **LATER** | Bull, Span, fire fit, missile, taking a seat yourself, nets and cages, the bug player's *Take it.* After release: Hod, Ferry | Air, drones, orbit, brass, dry stores |
## 0. What already existed, and is kept
| | Already there | Filled here |
|---|---|---|
| **Names, jobs, reasons** (GAME_BIBLE 5.3, 8.7) | Mule, Pannier, Litter, Plough, Badger, Hound, Ox, Bull, Span, Thatch, Hod, Ferry | Seats, weapons, sizes, weights, loads, limits, and enough shape to model. *The sheet `04_vehicles` shows ordinary brown tanks: only size and kind count* |
| **Recipes** | Mule, Hound, Litter, Badger, Plough, Ox, Engine, Heavy engine, Tank plate, Tank shell, Gun barrel, Great shell, Repair kit | Pannier, Thatch, Bull, Span, Rail truck, Light track, Autocannon. **The Ox and Hound recipes hold no gun,** so guns are fits |
| **Rules** (DESIGN 7, 18; TACTICS B6, C5, E1 to E4) | Damage by part, armour 0 to 10, reload 7 s, stuck isn't dead, crews bail out, riders on top, smoke, towing, capture. Shoot and pull back. People stay round a tank | What each lost part does, who mends it, what each bug does |
| **Code** | An old test tank and carrier with turning tracks, recoil, springs, wheels, ruts (`Vehicle.cs`, `TankDrive.cs`) | **The battle rules know no vehicles.** The test models copy real ones, so they can't be used |
## 1. The feel: ordering a tank
1. **Weight.** You click, the engine note drops, the back sinks, and a second later 46 tonnes begin to move. It stops the same way, nodding.
2. **It spoils the ground.** Two torn black stripes stay behind it for the rest of the game. Hedges, wire and walls just go under.
3. **People walk behind it.** A squad closes up into its shelter by itself. From the highest camera you see that they feel safe there.
4. **The thump.** The whole tank shoves back on its springs, grass lies flat, the sound hits a moment later, and the great body it was looking at comes apart.
5. **The bad minute.** Small bugs climb it. The next tank hoses them off with bullets. Then a track goes. It slews, stops, and everything on the field turns towards it.
## 2. What they all share
**A slate roof on tracks.** The army wears dark plates that lap (`art/concept/73_infantry.jpg`), and so do its machines. **The mood comes from that picture: hard, plain, worn, threatening.** Homely words below (*cupboard, shutter*) only name an outline seen from far away. Never paint or model from them.
**They must not look like bugs.** In `60_approved_wide.jpg` the bugs are dark humps of plates lapped **across** the back, with pale curved edges. So ours are **dead straight and square. The slates run along the hull, never across it.** Bolts in even rows. No curve, hump or taper. The gun's mouth has a **pale ring,** as the Drum's hood has, so the front is known at once. The roof carries one **big orange plate,** 1.5 m across on an Ox, half on each side of the slot.

| Shape | Why, in this war | Price |
|---|---|---|
| **A lapped roof that overhangs the walls** by 15 cm | Claws, stones, slag, acid and resin come from above. They run off the edge and drip on the ground, not into the tracks | Heavy at the top |
| **Plates that are half bug:** pressed barrow shell, fire brick and thin steel in one slab. A thin pale line shows on the cut edge | Shell by the tonne, good steel by the bucket. Shell turns an edge. Brick keeps heat out, so a tank can stand in the fire it lit | Cracks, and is thrown away. **Nobody remarks on what it is made of** |
| **Skirts down to the axle,** in strips on two bolts each | Jaws and resin go for the tracks. One strip tears off, not the lot. They come off for the railway | Mud packs behind them |
| **A toothed iron comb at the front of each track** | It scrapes resin and flesh off as the track goes round, **but only while it turns** | It shrieks. You hear it a long way off |
| **A big door at the back, tiny hatches elsewhere** | The enemy is in front. A claw goes through any hole wide enough for a person | One way out |
| **Slits behind iron lids, no big glass** | Acid spoils glass. A crew carries ten spare panes | They see badly, always |
| **Flat plates and bolts. Barrels made of rings** | A colony press bends plate and can't cast a turret. More rings, heavier gun: Pestle 1, **Ox 2,** Drum 3, Stamp and **Bull 5** | Leaks and rattles |
| **Nothing wider than 3.6 m without its skirts** | It rides on a railway Flat | Work at each end |
| **The orange roof plate, and a white plate with a number at the nose** | Our own flyers must know it. Player's colours ([PAINT.md](PAINT.md)) | Their flyers see it too |

**Never:** lights as decoration, glowing strips, hovering, beams, legs on a tank, aerials without a job. **Gravity 0.9:** grip is a tenth less, so tracks slip on wet slopes a little sooner. Braking and ramming aren't easier, because the mass is the same.
**Engines: coal first, fuel later.** Early Mules and Ploughs burn **gas cooked out of coal** in a fat iron drum behind the cab, with a lid, a smoke pipe and coal sacks beside it. Later engines burn Resin fuel, Spirit or Light oil, and the drum goes.
## 3. The roster
| Vehicle | Job in one line | Crew | Tonnes | Long, wide, high (m) | Road / ground (m/s) | Stage |
|---|---|---|---|---|---|---|
| **Mule** ✔ | Brings everything | 2 | 5, loaded 6.8 | 7.2, 2.5, 3.05 over the tarp (Build 5) | 8.3 / 4.2 | 2 |
| **Hound** ✔ | Looks, bites, leaves | 2 to 4 | 2 | 4.0, 2.2, 1.9 | 13 / 8 | 2 |
| **Rail truck** | One heavy gun where nothing else goes | 4 | 4.5 | 3.2, 1.8, 2.3 | pushed, 1.2 | 2 |
| **Badger** ✔ | Takes a squad in, and stays near | 3, and a squad | 22 | 6.6, 3.2, 2.9 | 8 / 5.5 | 3 |
| **Pannier** ✔ | The store that stands behind a trench | 2 | 18, loaded 20 | 6.0, 3.0, 2.6 | 6.5 / 4.5 | 3 |
| **Litter** ✔ | Brings the hurt back | 3, and six hurt | 14 | 6.2, 3.2, 3.0 | 6 / 4.5 | 3 |
| **Plough** ✔ | The Engineers' store and digger | 2 | 26 | 9.0, 3.4, 3.4 | 4 / 3 | 3; one at the start |

*Build 3 stand-in: boxes, researched at the ship ("Research: Plough"), made there, at most 4. Digs trench lines as 4 Engineer squads, builds and mends the rest as 2, on top of any Engineers there.* *Build 5: remade as a digger: a scoop every 3 s (war.json plough.scoop) digs a piece of trench at once, the spoil is dumped at the back toward base as a low bank, and it steps on every two or three scoops. Stand-in boxes until the owner approves the model.*
| **Thatch** ✔ | Clears the sky over a place | 3 | 18 | 6.0, 3.0, 3.2 | 7.5 / 5 | 3 |
| **Ox** ✔ | Kills big bodies, carries the attack | 4 | 46 | 7.2, 3.6, 2.7 | 5 / 3.8 | 5 |
| **Span** ✔ | Lays a bridge | 2 | 44 | 9.5, 3.6, 3.3 | 5 / 3.5 | 5 |
| **Bull** ✔ | Breaks what nothing else breaks | 6 | 78 | 8.8, 4.2 (3.6 bare), 3.4 | 2.8 / 2 | 5 |

*Build 5, the truck as built:* the player's cargo truck is the Mule. 7.2 m long, 2.5 m wide, 3.05 m over its canvas tarp (the old 6.5 m couldn't seat a squad). The tarp takes the scheme's coat colour; the back flap is open and the sides stay down. Two benches seat 11 facing each other (5 right, 6 left, the sergeant last by the tailgate); men climb in only over the tailgate. Below half health it shows its damaged model; destroyed, it leaves a wreck that stays until workers clear it (some iron back) and frees its place at once. Trucks don't mend themselves: Engineers repair them when no build job waits, and the repair depot mends any vehicle parked within 25 m (two at a time, for iron). A hurt idle truck drives there by itself. The model waits on the owner's yes.

### The Sower: the rocket truck (Build 5)
**A truck with a rack of 16 tubes over the cab.** It replaces Build 4's gun truck and the towed 24-rocket Sower of ARTILLERY.md (that rake is not built). Researched after Artillery as Rocketry, made at the gun works, crewed by 3 idle workers. Model: `E:/Dirtside-data/build5-prep/truck-renders`, waiting on the owner.

| | |
|---|---|
| **Fires** | Only over the cab: the rack turns a little either way, past that the truck turns to face. Only stopped, legs down (3 s down, 2 s up) |
| **Ripple** | 16 rockets, one every 0.25 s, 150 to 900 m, each landing loose in a long oval round the aim. A drag walks the salvo along a line |
| **After** | Each burst leaves a fire for 8 s that burns bugs and our own men alike and ashes the bug dead. The back-blast hurts anyone behind |
| **Reload** | Only stopped beside a supply depot or repair depot holding rockets, 30 s a load. Never from the ship |
| **Left alone** | Fires a full salvo at the biggest crowd it knows of (25 or more) with none of ours near, drives off 80 m, reloads when under half. Hold keeps it put; Hold fire keeps it quiet |
| **By hand (T)** | Its aim view, Space for the legs, hold left to ripple; then the chase camera |

The numbers are in `data/battle/war.json` "rocketTruck" and the settings page.

*Mule speeds are PLANET.md's. A Hurrier (Blade bug) runs 6 m/s and a soldier 4.6, so **only the Hound outruns a swarm across country.** When, roughly: Mule and Rail truck about day 15 to 20, Hound day 20, Badger, Litter and Pannier from day 30 (they need rubber), the Ox in year three. A day is 40 minutes of play, so that is about 10, 13, 20 and more than 26 hours.*
### The Ox: the battle tank
**A low black gable on tracks, split down the middle, with a thick gun lying in the split. A thing that has already decided.** It kills the big ones, so that people on foot can deal with the small ones.

| Part | Exactly | Why |
|---|---|---|
| **The split roof and the neck** | The turret is a blunt six-sided slab, 3.0 wide, 3.6 long, 1.15 high. Two halves of four slates each slope outwards from a 0.7 m slot along its whole length. In the slot lies the gun's iron back. **When the gun dips, that back rises out of the roof by half a metre,** like the neck of an ox lowering its head | Its enemies are close and low: at the foot of a bank, in a hole, under the parapet. The gun dips **22 degrees,** about twice what real tanks manage, and its back end has to go somewhere |
| **Turret behind the middle, long low nose** | The turret's middle sits 0.3 m behind the hull's. The nose is 2.1 m long, slopes 18 degrees, and ends 0.87 m above the ground | The engine lies under it: the thickest thing we own. By my sum a gun dipped 22 degrees clears the tip by about 10 cm. **Draw a side view to scale before any picture** |
| **Back door and deck** | Two leaves, **0.9 m high.** Above them a deck 1.5 m deep with a rail: six can ride, in two rows. **While anybody rides, the turret and its rear gun are locked forward** | The crew leave on the side away from the enemy. Shells go in the same way |
| **Wide tracks,** 0.75 m, five skirt strips a side | The teeth of both combs show at the nose corners | Soft ground. Resin |
| **The gun:** 110 mm, two rings, a pale ring at the mouth | Short and thick. Ends 0.8 m past the nose | Weak steel. A long barrel catches in banks and trees |
| *Film and close-up only, no rule, no build time before V3* | Two iron eyelids that blink before a shot. An orange telephone box by the door, 40 cm, with a flap | The *Sights* in its recipe. The soldier beside it sees what the crew can't |

**The neck must pass a test before any model.** Two small pictures at game height: gun level, and gun down over a bank with a bug below. Ask somebody who knows nothing: *what is it doing?* If they don't say *aiming down,* make the neck taller and paler, or tip the whole turret, or go back to the fat turret GAME_BIBLE has.

| | |
|---|---|
| **Seats, weapons** | Driver, gunner, loader, leader. 110 mm gun, a shell every 7 s. One machine gun beside it. **One in the turret's back, because that is where they come from.** Six smoke tins |
| **Carries** | **40 shells: 20 Pierce, 10 Burst, 10 Scatter.** 3 crates of rounds (5,400). When it fills up, **the crew changes the mix by what it has seen,** never under five of any kind |
| **Three shells, one verb each** | **Pierce** goes through one great body. **Burst** throws up whatever is behind a bank or in a hole. **Scatter** sweeps a crowd inside 80 m: the grass in front just lies down, and so does everything in it |
| **Armour,** front, side, rear, roof, belly | 7, 6, 5, **8,** 5. The slot in the roof is 5 |
| **Can't** | See or hit anything within 6 m. Outrun a Blade bug. Stand near a Glue bug. Cross water over 1.4 m or a ditch over 2.8 m. Work alone |
| **Costs** | The recipe as it stands, then **1 Gun barrel and 2 Machine gun.** About 183 machine minutes. **One load of shells is 158.** What limits tanks is four trained people, heavy ore, the *Battle tanks* study, and one assembler busy for 16 minutes |
| **Nearest** | For layout the real **Merkava** (engine in front, door behind). For the roof Japan's late **Ho-Ri,** said to have a roof plate the gun could push up. A spine standing out of a split turret is ours, as far as I found. Not **Leman Russ** (tall, tracks round its sides, guns in its flanks), **T-34** or **Sherman** (round cast turret in the middle), **Maus** (a box) |
### The Bull: the breaker ✔ *(kept: one huge gun fixed in the hull, no turret)* LATER
**A tall blunt front, a low back, and a wide mouth in the middle with an iron lid on it.**
- **The gun:** 300 mm, five rings, only 1.2 m of it showing, far fatter than any tank's. **It fires the Stamp's Great shell, nearly straight ahead.** A Stamp takes twelve minutes to dig in. This one drives there. **The lid drops open two seconds before every shot:** Riders (Ticks) crawl into an open barrel. *It is also the warning. People who know lie down.*
- **3.4 m high in front, 2.2 behind.** The gun needs room to slide back. Behind it, shells lie on rollers. **An engine box each side of the gun,** so with one dead it still crawls. **A wide foot folds down at the back** and bites before a shot, or the kick turns the hull. **A tray out of the back door:** shells are 230 kg each.
- **Seats:** driver, gunner, leader, two loaders, one on the machine guns. **Three machine guns:** one at each rear corner, looking along the sides, one at the back. **Armour** 8, 6.5, 5, 8, 5.5. **Costs** section 8, about 275 minutes.
- **Carries 12 Great shells, one every 50 s,** and 3 crates. **A tower takes eight good hits** (ARTILLERY.md 5). One Bull does it in about 7½ minutes, **if Pestles keep every Mason (Cement bug) off.** Two do it in about 5½ even while one Mason mends. So the computer sends two.
- **Can't** aim without turning its whole body, fire nearer than 40 m or with friends within 60 m of the burst, hide, cross most bridges, or go far from the railway.
- **Nearest, honestly:** the real **Sturmtiger,** and **Helldivers 2's Bastion** of 2026 (a tank destroyer with a forward gun and room for passengers, against bugs too). Warhammer's **Thunderer** (a siege gun in a fixed hull) and **Vindicator.** The **Char B1.** Ours must be told from them at 60 pixels by the fat ringed stub, the lid, the stepped back and the foot, with **nobody visible on top.** Not a **Baneblade** (no turrets, no row of guns), nor **Mark I to V** (tracks don't run round the hull).
### The Badger: the infantry carrier ✔ *(autocannon, missile, carries a squad)*
**A tall narrow block with a small gun hut on its front corner, and a whole wall that falls down behind.**
- **Shape.** 1.9 m high inside. One ridge from end to end. **The gun hut sits front left,** so it takes no room from the squad. Full-width ramp. Four slots a side with lids, so the squad can shoot out. **Why so tall:** people in 45 kg are slow to get up, so they walk out upright, together, in three seconds.
- **Seats** driver, gunner, leader. All three stay when the squad goes. **Weapons:** 30 mm autocannon, 8 Cannon belts (240 shells). Two machine guns as in the recipe, one beside the cannon, one over the ramp, and 2 crates. Smoke as the ramp falls. *LATER:* two Launcher rockets in boxes for the Bier (Truck bug), then a wire-steered missile for the Verger (Hill bug).
- **Armour** 4.5, 4, 3, 5, 3. A Blade bug can't cut it. A Shield bug's edge can, and so can our own machine guns from the side. **Can't** stand up to big bodies from the front, or hide. Full of people, it is the best prize on the field. **Costs** the recipe and 1 Autocannon, about 75 minutes. **Nearest:** Warhammer's **Chimera** and the real M113. Those are low boxes.
- **The fire fit, LATER.** Three drums lying in the squad's room, 900 litres (75 Flame fills). The cannon gives way to **a long pipe with a gutter under it. The whole ridge is orange,** so everybody keeps 20 m away. Reach 45 m, about 110 s of fire. It clears trenches, hedges of claws and burrow mouths, **and it burns the dead, so nothing goes home.** Hit in the side it burns for a minute where it stands. Bugs go for it before any tank. *Nearest: Warhammer's Hellhound, a low tank with a turret.*
- **The family, honestly.** Warhammer's Chimera hull also makes their **Hydra** (four long flak guns) and **Hellhound** (flames). One carrier hull that makes a flak and a flame vehicle is that family. **So ours is broken in two:** the Thatch now sits on the Pannier's low hull, with three barrels in a fan. Only wheels and links are shared, because one press stamps them.
### The Hound ✔ *(open, a ring of rail, four seats, gun, flame or supply)*
Four disc wheels at the corners, a flat floor, **a hip-high ring of pipe round the outside,** a small black shield before the driver, no roof. The gun runs **on the ring,** so one person walks it round to any side. Everybody sees every way and falls out in one second. **Its armour is not being there.**
**Fits:** a machine gun and 1 crate · a flamethrower, 120 litres (10 Flame fills), for grass, gardens and the already dead · a bare floor for 8 spaces to a place under fire. **Good for** finding them, drawing Blade bugs off a gun, catching a lone Psybug, fetching a crew on foot. **Can't** cross trenches, wire, claws or a fresh crater. One burst of resin ends it. About 26 minutes. *Nearest: any jeep, and Helldivers' scout car. The running ring is ours.*
### The Thatch: the answer to flyers ✔ *(slatted lid, a fan of short barrels)*
The Pannier's low hull. On top, a steep lid of seven iron slats, and between them **three short barrels spread wide.** Mourners drop stones on whatever shoots at them: slats let barrels through and turn stones aside. Spread barrels fill a patch of sky, because nobody aboard can aim exactly at a flyer. The spotter stands in a slot with his head out.
**Weapons** three 30 mm autocannon, 15 Cannon belts (450 shells), reach 350 m, never below 5 degrees. One machine gun. **Armour** 4, 3.5, 3, 5, 3. *LATER: the dish against Holdout drones.* **Can't** fight on the ground. About 92 minutes. *Nearest: the real ZSU-23-4 and Warhammer's Hydra, by their job.*
**Built in v0.3.4** (v034-thatch; GAME_BIBLE 8.49; `tools/blender/build_thatch.py`): the Pannier does not exist yet, so the Thatch has **its own low hull on the Ox's running gear** (road wheels and links only), an open back with the machine gun on a post, and a brass chute down its right flank into a case box that is always overflowing. The hood and the guns are the Sky gun's own mount (`tools/blender/sky_mount.py`, three barrels, the outer two splayed into a fan) on a turret ring, with plate skirts closing its sides and front; the barrels pitch through the slot in the middle three slats, and the spotter kneels inside with his head at the slot low on the left (he is drawn there). Made at the gun works (research "guns against the sky", steel), 3 crew, fires through the Sky gun's rule with its own numbers (war.json `thatch`). The dish stays LATER.
### The Rail truck: the poor colony's tank
The armoured truck pushed by two people in `E:\Dirtside-data\refs\75_fettlers.png`. **Two people on rails push what twenty couldn't drag through mud.** The cheapest armed vehicle, in the game and for us: no engine, no turret.
- **Shape.** As in the picture: a small riveted iron box, sloped sides, slots, a short fat gun low in front, one orange side plate, a number. **Changed:** a push bar at shoulder height under an iron apron, so the pushers are covered, with **a brake lever beside it.** Plain disc wheels, because jaws pull spokes out.
- **Weapons.** A fire-thrower, 300 litres (25 Flame fills), reach 45 m. Or a ringed 110 mm gun, straight ahead, to 150 m, **16 Burst and 8 Scatter.** Both need only the first railway's goods, so **this is what fires them before the Ox.**
- **Every shot: brake on, pushers to the side.** It slides about half a metre back. Off the brake it would roll nearly ten, over them. Then they push it behind the corner, load, and push it up again. Two people manage a slope of 1 in 50, no more.
- **Crew** gunner, loader, two pushing. Engineers lay **Light track,** 2.5 m pieces, 30 m a minute. **Armour** 5, 4, 2, 5, 2. **Can't** leave its rails. Bugs lift one piece behind it, which is good iron, and everything in front is stuck. About 25 minutes with the gun, and 40 pieces of track for 100 m. *I know of no game unit like it.* **The theme:** little dead lines all over the country, each ending at a hole.
### The carriers
| | **Mule** | **Pannier** | **Litter** | **Plough** |
|---|---|---|---|---|
| **Shape** | Flat bare bed **at exactly wagon height,** high blunt nose, six disc wheels, half-doors. At first the coal drum | Shelves down both sides behind iron shutters that fold up into a little roof. Low hull, no turret, no crane | Tall box on very wide tracks, long springs you see working, ramp as wide as the body, **the orange open hand** on roof and sides | **A long arm and a toothed scoop** on a deck that turns, tracks under it, a blade at the back. White boom, black stick (the scheme's colours), one orange roof plate, timber racks, the coal drum |
| **Why** | Crates slide across from a train. You see the load. The nose is high to wade | Men in a trench take what they need at chest height. Shutters keep claws out and drips off the powder | Stretchers go in level, two abreast. Shell ground kills the wounded | The arm digs from undug ground. **The scoop is as wide as a trench floor,** so each scoop is a piece of trench. The spoil goes to the back as a low bank |
| **Crew, gun** | Driver, mate. None | Driver, storeman. 1 machine gun | Driver, medic, bearer. 1 machine gun | Driver, digger (two workers). None |
| **Carries** | **40 spaces** ✔ (1.7 t), or tows a Drum or Sower of about 3 t | **30 spaces:** an Ox's whole load, or some of everything. Serves people within 60 m, and an Ox that backs up to it | 4 lying, 2 sitting | Field works for about 200 m of trench |
| **Armour** | 1 all round | 4, 4, 3, 5, 3 | 4, 4, 3, 5, 3 | 3, 2, 2, 4, 3 |
| **Can't** | Cross a trench, claws, wire or deep mud. Go past the dump ✔ | Survive its own fire | Hurry, fight, hide | Fight, or be quiet |
| **Minutes to make** | 23 | 40, new recipe | 39 | 43 |
| **Nearest** | Any army truck. Ours has no grille | Warhammer's *Trojan:* a crane on a borrowed hull. So neither | Real ones, which are lower | Real tracked excavators. Ours has slab plates, slit windows and no maker's cab or yellow |

**A loaded Mule or Pannier that is hit** goes as a dump pit of that size does, after the same 10 to 20 s of warning. *The Mule can get a bolted cab roof, and later a drone jammer.* **Towing:** a Plough or an Ox tows an Ox, a Badger its own weight, a Mule guns.
**Kept, LATER.** **Span:** the Ox's hull, no turret, a folded bridge **longer than itself.** Laid in 60 s over up to 12 m. Carries all but a Bull. About 103 minutes. *Real bridge tanks all look alike.* **Hod:** a legged shell-carrier for the Stamp, as GAME_BIBLE 8.12 asks. **Ferry:** after release. **Nets, sandbags, branches, cage armour** (DESIGN 18) are fits at the vehicle shed, one honest use each: a cage keeps small bugs off the eyes for a while, nets hide a parked tank from flyers, sandbags shelter riders.
## 4. Crews
**Who.** Colonists with the job *crew* (PEOPLE.md 3), with names, friends and a habit each. They have a **leader,** and train two days at the **vehicle shed.** Every seat filled is a job left empty in a town. *No coat tails or thick chest plate, because hatches are small. A padded cap, because heads hit iron. The orange left shoulder. A pistol.*
**They get better together** *(W3)*. Skill belongs to each person, 0.75 to 1.35 as today. **Together** belongs to the crew. *One new person, and it drops by a third.*

| | Green | Steady: 5 days and one fight | Old crew: 20 days and four fights |
|---|---|---|---|
| Shell to shell in an Ox · a thrown track back on | 8.5 s · 2½ min | **7 s** · 90 s | 6 s · 70 s |
| Notices what is near the hull | Late | Half the time | Mostly: they listen |

**An empty seat.** They change over by themselves in 4 s, and fill driver, gunner, loader, leader in that order. **No driver:** stops 4 s, then jerks along. **No gunner:** the leader shoots, and targets are found half as fast. **No loader:** a shell every 14 s. **No leader:** blind to sides and back, orders 3 s later. **Two gone:** it drives or it shoots. **Three:** it crawls home.
**Getting out, by themselves:** when a fire isn't out after 8 s, when ammunition is hit, when three are down, when it is stopped and gas is coming in, or when **resin has covered half the back door.** They take pistols, the short gun by the door and, if they can, the hurt one. Then they are four frightened people without thick plate. They run for the nearest friends and walk home to a base. A squad near them covers them. A trench counts as rescued. A Hound can fetch them. In quiet hours a crew carries boxes like anybody.
**Any crew can man any empty vehicle** of a kind it knows. **Any soldiers can drive one home,** slowly, and shoot it badly. **At all costs** is a setting squads already have: a crew on it stays while anything still works. The player chooses it.
**The card** *(W3)*. Click a vehicle: its name, which **you may change,** battles, great bodies killed, times brought home, and its crews in a list, oldest first, each crossed out in the same neat hand. By the back door, small marks you can allow or paint over. First names: `[LINE SLOT]`.
**Spent by command.** A recovered Ox is washed out, its seats are filled from the list by evening, and the same name is still by the door. The form asks for the number of the vehicle first, and the number of persons last. Nobody remarks on it.
**What their bodies teach** (BUG_LESSONS.md): *Inside the shell* needs 2 crew, *Stopping engines* 5. One Ox taken with its crew teaches the first, two teach both.
**Taking a seat yourself** *(LATER; DESIGN 3.1 has it at P3)*. One key puts you in the driver's or gunner's seat. You see through the slit, **a broken pane really is a blind corner,** and a friend can take another seat. Seats, view points and panes are in the data from the start, so nothing blocks it.
## 5. Damage: parts, not only a bar
Each hit goes to a side, then to a part. Armour and penetration work as today. **Nothing just vanishes:** a lost wheel leaves a torn hub, a lost track lies on the ground. **W2 builds the first six.** Until W3 a hit on another part counts on the hull.

| Part | Armour on an Ox: claws / **bullets** | Hurt | Gone | Who mends it, where it stands |
|---|---|---|---|---|
| **Track,** each | 4 / **5.5** behind its skirt | May jump off in a hard turn | **That side drags. It slews and stops** | Thrown: crew 90 s, with the squad engineer 45 s. Torn: Engineers 3 min, 1 Repair kit |
| **Engine** | 7 front, 4 below | Half speed, white steam | Stopped. The turret turns by hand, at a third | Hurt: crew 60 s. Gone: Engineers 4 min, 2 Repair kits |
| **Gun** | 6 | Half the rate, twice the spread. *An Engraver (Acid bug) does this* | No gun | Scrape acid off, 15 s. Otherwise the yard |
| **Eyes** | 1 / **4.5** with lids shut | Sees 60% as far | Only a slot ahead. **Half speed** | Crew, 12 s a pane, through an open hatch |
| **Hull** | By side | | Only this, fire or ammunition makes a wreck | Yard |
| **Ammunition** | Inside | | **White fire from the back door for 5 s, then it goes up.** The roof lands 20 m away | Nobody |
| *W3:* **Turret** and neck · **Machine guns** · **Fuel** | 8, slot 5 · 2 / **5.2** · 5 | Turns at a third · none · a trail that can be lit | Stuck · none · fire | Engineers 3 min · swap one in, 20 s · crew 10 s, if not burning |

**On the screen, four things, in this order: can it move, can it shoot, can it see, are they getting out.** One line of words for the worst: *glued, left track.* The picture of parts and the four heads come only when you click. **After a loss one sentence stays on the wreck:** *glued while waiting for 3rd squad.* From above: white steam is the engine, black smoke is fuel, white fire from the door means *run.*
**Repair** follows [ENGINEERS.md](ENGINEERS.md): the squad engineer helps with a thrown track, Engineers do the rest of the field work and clear wrecks, the **repair yard** does the remainder for about a tenth of the price for each part gone.
**Wrecks are ground.** They stop bullets and great bodies, smoke for ten minutes of play, and can block the only road. Cold, they are cover. In W2 that is all. From W3 they are stores. **Stopped, not burned:** we mend it, tow it or strip **40%.** Biters (Chewer bugs) open it and Porters (Basket bugs) carry it off: **four fifths in about 15 minutes of play,** and it comes back as your plate in Shovellers' (Shield bugs') shells. **Burned:** we get 20%, they get iron only, under a third.
**Lock it or burn it.** A switch on each vehicle says what a crew does with one it must leave. The human computer burns it. **Or leave a charge and choose the moment:** when they have opened it and their arms are full, hold the key (SUPPLY.md 6). Sometimes people come back for a locked one, and find it opened like a tin, swept clean and lived in.
## 6. Bugs against vehicles
**The circle a viewer can see.** *Big bodies break infantry:* a Shield bug walks through rifle fire. *A tank breaks big bodies:* one Pierce for a Shield bug, two or three for a Truck bug. *Small bugs break a lone tank:* they climb it, blind it, slow it and glue it. *Infantry and Badgers break small bugs.* **Nobody wins alone, and everyone can see why they lost.**
**On top of it.** Ten Blade bugs at most climb an Ox. They can't hurt plate. They smash eyes, pull at lids and wrench at machine guns. **While they are up there the lids are shut and it drives at half speed, so the Glue bugs keep up.** What gets them off:
- **Swinging the turret:** one in three falls, each swing. **Soldiers close by,** short guns first. The fire fit, later: a brick roof stands it for 60 s.
- **The next tank. Two Oxen 30 to 60 m apart wash each other down with machine guns,** unasked. Bullets can't hurt roof, sides, tracks or hull guns, and cost **a pane or two in 20 s.** Never with the cannon. Never a Badger or a truck, because bullets go through their sides. *This is the picture people will remember.*

**Glue.** Resin counts up on each track to 100, and sets hard 40 s later. One spray from a Censer (Glue bug) adds 12, every 5 s, 12 sprays before it must be fed. **Moving, the comb clears 4 a second. Standing, nothing.** Three stop a standing Ox in 14 s, and one held to walking pace in about half a minute if every spray hits. At full speed it simply leaves: they reach 46 m and run 3.3 m/s. One never stops a moving tank. Freeing a set track takes two people with bars 60 s. **You see it on the tank:** amber strings on the track, the shriek drops in pitch, and one mark appears at half full.

| Bug (what our soldiers say) | What it does to a vehicle | What a vehicle does to it | Worst for |
|---|---|---|---|
| **Hurrier (Blade bug)** | Climbs, blinds, waits for a hatch | Scatter, cannon, machine guns, tracks | Mule, a Hound that stops, a lone Ox |
| **Rider (Tick)** | Into slots, barrels, air slats | Shaken off, burned | Thatch, a Bull with its lid open |
| **Shoveller (Shield bug)** | **The edge of its hand into the track:** one takes 23 s, three take 8. Piles earth in front | Ox: one Pierce, or three Burst. Badger: from the side | Badger, Litter |
| **Censer (Glue bug)** | Glue. **The tank's real enemy** | Soft. Anything that can see it | Every wheel and track |
| **Bier (Truck bug)** | Leans on it and pushes. Shuts a road with itself | Ox: two or three Pierce, or one at the opening hinge | Badger, Plough |
| **Lych (Pit bug)** | Lies under the way it went before (TACTICS B6). Goes for belly and tracks | If it misses, is run over | **A tank that uses one place three times** |
| **Underminer (Digger bug)** | Takes the ground away. One track goes in | Nothing, until it shows | Bull, a parked Ox |
| **Biter (Chewer bug)** | **Opens a stopped one:** a hole in the side in about 36 s | Soft | Anything stopped |
| **Weaver (Web bug)** | Rope round the drive wheels, a net across a lane | Drives through one, not six | Hound, Badger |
| **Mason (Cement bug)** | A stump of hard paste in the lane by morning | Plough, shells | Wheels |
| **Paling (Nail bug)** | A hedge of claws. **Wheels stop dead. Tracks cross it** ✔ | Ox and Badger flatten a lane | Mule, Hound |
| **Stoup (Flood bug)** | Water over the air slats: 1.4 m for an Ox, 1.0 others, 0.8 wheels. Resin as glue, a lot at once | Ox: when its plates stand open, 2 s in 7. **Shut: a Bull** | Anything in low ground |
| **Vigil (Gas bug)** | Shut up, a crew has about **50 s** instead of 12. **So they drive out. Stopped, they get out and run** | Ox at 300 m, long before | A stopped crew: taken whole, asleep |
| **Engraver (Acid bug)** | Gun and eyes, from 300 m | Shoots when the snout lifts | An Ox standing still |
| **Crucible (Oven bug)** | Slag on thin roofs and down air slats | Brick roofs shed it. One Pierce, two if she is iron | Mule, Litter, Pannier |
| **Mourner (Bomber bug)** | Stones. Breaks people, lids, Mules | **Thatch** | A column on a road |
| **Verger (Hill bug)** | Cuts a ditch across the front, turns the soil over your tank | **Bull,** or three Oxen at the joint behind the head | A lone Ox |
| **Beadle (Psybug)** | Sore heads, slow hands | Hound or Ox, if it shows itself | Nobody directly |
| **Carrier (Body snatcher)** | Comes for the crew | Runs it over. Nobody looks | |

**Their plan for a tank:** draw off its people, blind it, glue it, **wait.** When the back door opens, take whoever comes out. If it doesn't, gas. Then Biters, then Porters. There is no hurry in it. *With* Inside the shell *they go for slot, belly and engine covers. With* Stopping engines *glue counts half as much again.* **A wild bug** climbs the loudest thing and bites it until it dies.
**For a bug player, LATER: one order on a vehicle, *Take it.*** Those who can do the next step, and the player presses *now* to close in, as with the batteries. Steps and parts are data, so this stays possible. **Other broods, LATER:** the Dressers wear tank plate (*Wardrobe*) and drag vehicles off at night on silk (*Drawbar*). The *Cobble* makes tanks throw a track (BUG_WORLD.md 6).
## 7. Tanks with infantry
| Order | Hand | What the crew makes of it |
|---|---|---|
| **Move** ✔ | Click | The best way for something that wide and heavy, front towards danger |
| **Face** *(new)* | **Keep the button down and drag** | Stops there, pointing that way |
| **Attack** ✔ | Click an enemy or a place | From as far as it sees well, or closer by a covered way |
| **Fire from here** ✔ | One key, then a place | **Hull down.** They find a bank, crater lip or tank pit within 30 m, show only the turret, shoot, back off, and come up somewhere else |
| **Escort** ✔ | Click a squad | **Stay with them.** Walking pace, 10 to 15 m ahead, as their shelter. Waits when they fall behind |

*✔ in this table: already in DESIGN.md. Also kept: Reverse, Dig in, Mount, Dismount, Tow, Repair, Capture, Press, Fire, Target first. New: lock or burn.*
**When Escort says wait and a Glue bug says move, moving wins:**
1. **A Glue bug is known within 60 m: the tank never stands.** It rocks back and forth a few metres, or circles the squad within 15 m, so the combs keep clearing. My guess is that half of all sprays miss a tank that keeps changing direction.
2. **It shoots Glue bugs before anything else.** It sees 220 m and they reach 46.
3. **A track is half full and two or more still spray:** it backs out past 60 m, says *glued, backing out,* and comes back when they are dead.
4. **Otherwise it stands in front of a pinned squad,** as its shield. An order to stop, or *At all costs,* beats all four.

**What crews do without being told**
- Choose the shell. Keep the thick side to the worst thing. Back away from what out-ranges them. Never use one firing place twice running.
- Smoke when glued, blinded, unloading or leaving. Wash the next tank's back. Change a pane or a track when nothing has been near for 10 s. **Stop for our own hurt lying in the way, or go round.** On *At all costs* they don't.
- **Go for shells and come back, with no click.** At **12 left** the empty box shows, and they fire only at what threatens them or their squad. They go when the fight allows, at **5** at the latest. The tag says *back in 2 minutes.* Filling takes 90 s with people helping, four minutes alone. **Then they return to the order they had:** same squad, same place. **Two tanks of a pair never go at once.**
- **On that trip they never break our own trench.** Only a gap, or a **strong crossing:** boards on timber that carry an Ox. None in reach: they stay, go over to machine guns, and the sign says *no way back for a tank.* **Engineers who build a line or a dump for an army with an Ox plan one strong crossing unasked,** shown on the ground. Before W3 the map has one. Caving in a trench is only for direct orders and *At all costs.*

**What squads do near one:** a few at the back corners, one watching each side and the holes, the rest in its shelter. In woods, ruins and trenches **nobody rides** (E1). They keep out from in front of the gun.
**The human computer** keeps tanks in **pairs that see each other,** gives each a squad, and keeps one vehicle back to answer with. **A large attack, 300 people against 3,000: 3 Oxen, 3 Badgers, 1 Thatch if they fly, 1 Litter, 1 Pannier, 3 Mules.** It sends a tank when a squad says *we can't hurt it* (E4). **Its fault:** the timetable. Late in a push the tanks go on without their people, and that is when it loses them. It burns what it leaves, and counts the tank first and the crew second.
**The hive** scores a stopped vehicle as iron, shell, rubber, fuel and **people who know things,** less what may burn. It would give up a trench for a whole Bull.
## 8. What each carries, burns and costs
*One **space** is a box two people can lift, about 43 kg: 2 tank shells, 1 Cannon belt, 1 crate of 1,800 rounds, 4 Flame fills, 5 fuel. A Great shell takes 5 spaces.*

| | Full load | Spaces | Filled from | Fuel each time out *(W3)* |
|---|---|---|---|---|
| **Mule** · **Plough** | | | | 5 · 15 *(or 6 · 18 coal)* |
| **Hound** | 1 crate, or 10 Flame fills | 1, or 3 | Any dump, Pannier | 3 |
| **Badger** | 8 Cannon belts, 2 crates. *Fire fit: 75 Flame fills, 2 crates* | 10. *21* | Dump, Pannier. *Fire fit: the dump only* | 12 |
| **Pannier, Litter** | 1 crate for its own gun | 1 | Dump | 10 |
| **Thatch** | 15 Cannon belts, 1 crate | 16 | Dump, Pannier | 12 |
| **Rail truck** | 24 shells, or 25 Flame fills | 12, or 7 | Along its own rails | **None: people** |
| **Ox** · **Span** | **40 shells, 3 crates** · none | **23** | Dump, Mule at the dump, Pannier | 20 |
| **Bull** | **12 Great shells, 3 crates** | 63 | **Two Mules with a tray.** Never by hand | 40 |
- **Fuel:** nobody watches a gauge, nothing stops in a field, and **it never falls due while anybody is fighting.** It is taken from the store once, when a vehicle goes out. None in store: it doesn't go out. It is part of the dump's dial. Nothing in W2 needs it.
- **A hard fight uses a load in five to seven minutes.** In 15 minutes an Ox fires about **two:** the one it came with and one more. So three Oxen use **about 240 shells: 120 Pierce, 60 Burst, 60 Scatter.** That is 120 spaces, three Mules, 3½ days of one basic press.

**New things to make,** recipes in the [builder's sheet](VEHICLES_SUPPLY_BUILD.md) 1. Old recipes stay as they are. **Field rails** (new study, needs *Track and trains* and *Shell plate*) gives Light track, the Rail truck, **Burst shell and Scatter shell.** **Infantry carriers** also gives the Autocannon and Cannon belt. **Armoured ambulance** also gives the Pannier. New late studies: **Guns against the sky** (Thatch), **Breaking guns** (Bull), **Bridge tanks** (Span). **Battle tanks must also need** *Great mortars* (it gives the Gun barrel) and *Field rails* (two of the three shells).
**Fits** go on at the vehicle shed, from stock, in a minute or two, and come off again. **Ox:** 1 Gun barrel, 2 Machine gun. **Badger:** 1 Autocannon, or 2 Flame set and 3 Barrel. **Hound:** 1 Machine gun, 1 Flame set, or nothing. **Rail truck:** 1 Flame set, or 6 Steel, 2 Pipe, 1 Cog.
## 9. Numbers, build order, checks
**For builders, for both documents: [VEHICLES_SUPPLY_BUILD.md](VEHICLES_SUPPLY_BUILD.md).** It holds the damage sums, how wide and heavy things move, what today's code can't do yet, the steps V0 to V6 and every test. Numbers ready to copy into `data/battle`: [drafts/vehicles.json](drafts/vehicles.json).
- **Pierce** kills an iron Shield bug with one shell and an iron Truck bug with two, at any slant up to 40 degrees. One fed on heavy ore still turns it at a slant, so the crew waits for the side.
- **Three Oxen against 3,000** bring and fetch 120 Pierce, enough for about 70 of the 280 or so big bodies. **A quarter to a third is an honest wish.** Launchers and guns do the rest.
- **An Ox, Span or Bull caves in 4 m of plain trench** where it crosses. A Badger doesn't. A Great shell's hole hides an Ox to the turret: the best firing place on the map, and a glue trap.
- **Is parking too good?** One paired run asks just that. The Pit bug arrives in the same step as the answer. If parking still wins, the Engraver comes forward.
- **The look check is done among bugs,** in smoke and in a repainted army, not on plain grey.

**By eye, the user:** *Did it feel heavy? Did I know why I lost it? Did I go back for the crew?*
## 10. What I changed, and why it had to change
**Nothing was dropped.** The version before this one is kept in `docs/old/VEHICLES_before_joining.md`.

| What it was | What it is now | Why it had to |
|---|---|---|
| *Research tables.* Battle tanks needs Laminated armour, Great engines, Radio, Gun sights | Also **Great mortars** and **Field rails** | They give the Gun barrel and two of the three shells. Without them the tank has no gun, or little to fire |
| *TACTICS E1.* A tank stops when its people fall behind | It waits for them, **but never stands still near a Glue bug** | Three Glue bugs stop a standing tank in 14 s, and a pinned squad is the normal state of an attack. The order killed the tank |

**Not changed, only filled in:** GAME_BIBLE's fat turret with a deep slot now has an exact shape and a neck, and goes back to its old self if the neck fails its test. The Thatch's dish is LATER, with the Holdout drones it is for. Fuel isn't watched in a battle (DESIGN 18).
**What was corrected since this morning's first version** (shell mix, Pierce, Escort, the Bull, the Thatch and more): [builder's sheet](VEHICLES_SUPPLY_BUILD.md), section 3.
**Findings I followed only in part.** The **Verger** and **Crucible** sums aren't redone, because their bodies have no settled numbers or code yet. The **Badger's fire fit** stays on the Badger's hull, so half the Chimera likeness is left: it comes late, so judge it at the picture stage. **Scale drawings and pictures** weren't made: documents only.
## 11. Names, and where facts came from
**Searched on the open web, 4 December 2026,** with tabletop and Steam words. Not Steam's own shop, nor a trademark register. **Ox, Bull:** no tank of either name. **Badger:** a real [South African vehicle](https://en.wikipedia.org/wiki/Badger_IFV). **Hound:** Warhammer has *Hellhound* and *Warhound,* so never call the flame fit a hellhound. **Mule:** *StarCraft* has a MULE, from memory. **Thatch, Span, Pannier, Litter:** nothing found, but hard to search. **New names from me: none.** *Rail truck, Light track* and *autocannon* are plain words.
**Read as search summaries, with no pictures laid side by side:** [Merkava](https://en.wikipedia.org/wiki/Merkava) · [gun dip](https://worldoftanks.com/en/news/history/The_Chieftains_Guide_Depression/) and [tipping turrets](https://www.tanks-encyclopedia.com/tech-oscillating-turrets/) · [Ho-Ri's roof](https://old-wiki.warthunder.com/Ho-Ri_Prototype) (a game's wiki; players there doubt the history) · [Helldivers 2's Bastion](https://helldivers.wiki.gg/wiki/TD-220_Bastion_MK_XVI) · [Warhammer's Guard vehicles](https://wh40k.lexicanum.com/wiki/Imperial_Guard_vehicles). The rest is general knowledge. Minutes are worked out from `data/recipes.json` plus the recipes here, with no credit for by-products.

**What must change in other files: one list for both documents, at the end of the [builder's sheet](VEHICLES_SUPPLY_BUILD.md).**
