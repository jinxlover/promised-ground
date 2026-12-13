# VEHICLES AND THEIR CREWS
4 December 2026. The one document for ground vehicles. Aircraft stay in GAME_BIBLE.md 5.3 and 8.7.

**What the user decided** ✔
- *"Vehicle crews, armed vehicles, sci fi tanks, shells, logistics, ammo creation and usage, resupply."*
- *"If some exist already its probably being worked on add into what you've done don't totally overwrite unless absolutely necessary and if so explain why."*
- Black, white and orange by default, and players repaint. A practical reason for every design. Humans spend lives and scorch the earth. No elite troops. No gas gear. Engineers build everything.

**Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played. How shells and fuel are made and brought up belongs to [SUPPLY.md](../design/SUPPLY.md), written the same day. **The two are joined:** its shells, its box size (a *space*) and its fuel rule are used here, and the numbers it asked for are in section 8.

## 0. What already existed, and what was missing
I kept every name, recipe and job below. The two changes to older lines are in section 11.

| | Already there | Missing, and filled here |
|---|---|---|
| **Names and jobs** (GAME_BIBLE 5.3) | Mule, Pannier, Litter, Plough, Badger, Hound, Ox, Bull, Span, Thatch, Hod, Ferry | Seats, weapons, sizes, weights, loads, limits |
| **Reasons and shapes** (8.7) | One line for each | Enough detail to model. The painted sheet `04_vehicles` shows ordinary tanks in brown, so **it isn't a guide any more** |
| **Recipes** | Mule, Hound, Litter, Badger, Plough, Ox, Engine, Heavy engine, Tank plate, Tank shell, Gun barrel, Great shell, Repair kit. *Proposed elsewhere:* Light track, Rail truck, Flame set, and in SUPPLY.md Burst shell, Scatter shell, Cannon belt | Pannier, Thatch, Bull, Span. An autocannon. **The Ox and Hound recipes hold no gun at all** |
| **Studies** | Engines, Rebuilt engines, Great Ploughs, Armoured ambulance, Infantry carriers, Laminated armour, Great engines, Battle tanks | Thatch, Bull, Span, Rail truck |
| **Rules** (DESIGN 7 and 18) | Damage by part, armour 0 to 10, reload about 7 s, a track off is stuck and not dead, crews bail out, riders on top, smoke, towing, capture | Which parts, what each loss does, who mends it, how long |
| **How they fight** (TACTICS B6, C5, E1 to E4) | Shoot and pull back. People stay round a tank. Carriers set down and leave. Bugs want the stopped ones | What each bug does to each vehicle |
| **Code** | The picture has an old test tank and carrier with turning tracks, turret, recoil, springs, wheels and ruts (`Vehicle.cs`, `TankDrive.cs`) | **The battle rules know no vehicles.** The test models are based on real vehicles, so they can't be used |

## 1. The feel: ordering a tank
1. **Weight.** You click, the engine note drops, the back sinks, and a second later 46 tonnes begin to move. It stops the same way, nodding.
2. **It spoils the ground.** Two torn black stripes stay behind it for the rest of the game. Hedges, wire and walls just go under.
3. **People walk behind it.** A squad closes up into its shelter by itself. You can see from the highest camera that they feel safe there.
4. **The thump.** The whole tank shoves back on its springs, grass lies flat, the sound hits a moment later, and the great body it was looking at comes apart.
5. **The bad minute.** Small bugs climb it. The next tank hoses them off with bullets. Then a track goes. It slews, stops, and everything on the field turns towards it.

## 2. What they all share
**How to know ours at a glance: a slate roof on tracks.** The army wears dark plates that lap over each other (`art/concept/73_infantry.jpg`), and so do its machines.

| Shape | Why, in this war | Price |
|---|---|---|
| **A lapped roof that overhangs the walls.** Plates lie on each other like slates. The lowest edge sticks out 15 cm | Claws, stones, slag, acid and resin come from above. They run off the edge and drip on the ground, not down the side into the tracks | Heavy at the top |
| **The plates are half bug.** Pressed barrow shell, fire brick and thin steel in one slab. **Pale growth rings show on the cut edges.** In the early ones, shell plate is bolted over steel | We have barrow shell by the tonne and good steel by the bucket. Shell is light and turns an edge. Brick keeps heat out, so a tank can stand in the fire it lit | Cracks, and is thrown away. **It is made of them, and nobody remarks on it** |
| **Skirts down to the axle,** in strips on two bolts each | Jaws and resin go for the tracks. One strip is torn off, not the lot. They come off for the railway | Mud packs behind them |
| **A toothed iron comb at the front of each track** | It scrapes resin and flesh off as the track goes round. **So moving keeps you alive, and stopping lets them glue you** | It shrieks. You hear a vehicle a long way off |
| **A big door at the back, tiny hatches elsewhere** | The enemy is in front. A claw goes through any hole wide enough for a person | One way out |
| **Slits behind iron lids, no big glass** | Acid spoils glass. The lids are shut and snap open to look. A crew carries ten spare panes | They see badly, always |
| **Flat plates and bolts. Barrels made of rings** | A colony press bends plates and can't cast a whole turret. **The more rings, the heavier the gun.** Pestle 1, **Ox 2,** Drum 3, Stamp and **Bull 5** | Leaks and rattles |
| **Nothing wider than 3.6 m once the skirts are off** | It has to ride on a railway Flat | Hours of work at each end |
| **One orange plate on the roof, one white plate with a number at the nose** | Our own flyers must know it. In the player's colours ([PAINT.md](../design/PAINT.md)) | Their flyers see it too |

**Never:** lights as decoration, glowing strips, hovering, beams, legs on a tank, aerials without a job. *All the strangeness comes from horn, brick, weak steel and bugs.*
**Gravity 0.9:** grip is a tenth less, so tracks slip on wet slopes a little sooner. Braking and ramming aren't easier, because the mass is the same.

**Engines: coal first, fuel later.** An early engine runs on **gas cooked out of coal** in an iron drum behind the cab, stoked from a sack. *You see a fat drum with a lid and a smoke pipe, on a truck with coal on it. That is all it is.* Later engines burn liquid: Resin fuel, Spirit or Light oil. Then the drum goes, and barrels hang in its place. Only the Mule and the Plough ever have the drum.

## 3. The roster
**First version:** Ox, Mule, Badger, Hound, Pannier, Litter, Plough. Then the Thatch, when the Mourner (Bomber bug) is made.
**LATER:** Bull, Rail truck, the Badger's fire fit and missile, Span. **Later still:** Hod, Ferry.

| Vehicle | Job in one line | Crew | Tonnes | Long, wide, high (m) | Speed on a road / on ground (m/s) | Stage |
|---|---|---|---|---|---|---|
| **Mule** | Brings everything | 2 | 5, loaded 9 | 6.5, 2.4, 2.6 | 8.3 / 4.2 | 2 |
| **Hound** | Looks, bites, leaves | 2 to 4 | 2 | 4.0, 2.2, 1.9 | 13 / 8 | 2 |
| **Badger** | Takes a squad in, and stays near | 3, and a squad | 22 | 6.6, 3.2, 2.9 | 8 / 5.5 | 3 |
| **Pannier** | The store that stands behind a trench | 2 | 18, loaded 20 | 6.0, 3.0, 2.6 | 6.5 / 4.5 | 3 |
| **Litter** | Brings the hurt back | 3, and six hurt | 14 | 6.2, 3.2, 3.0 | 6 / 4.5 | 3 |
| **Plough** | The Engineers' store and digger | 2 | 26 | 9.0, 3.4, 3.4 | 4 / 3 | 3; one at the start |
| **Thatch** | Clears the sky over a place | 3 | 18 | 6.2, 3.2, 3.2 | 7.5 / 5 | 3 |
| **Rail truck** | One heavy gun where nothing else goes | 4 | 4.5 | 3.2, 1.8, 2.3 | pushed, 1.2 | 3 |
| **Ox** | Kills big bodies, carries the attack | 4 | 46 | 7.2, 3.6, 2.7 | 5 / 3.8 | 5 |
| **Span** | Lays a bridge | 2 | 44 | 9.5, 3.6, 3.3 | 5 / 3.5 | 5 |
| **Bull** | Breaks what nothing else breaks | 6 | 78 | 8.8, 4.2 (3.6 without skirts), 3.4 | 2.8 / 2 | 5 |

*Mule speeds are the ones PLANET.md already uses. A Hurrier (Blade bug) runs 6 m/s and a soldier 4.6, so **only the Hound can outrun a swarm across country.***
*When, roughly:* Mule about day 15. Hound about day 20. Badger, Litter and Pannier need rubber, so crude: from about day 30. The Ox in year three (COLONIES.md 9).

### The Ox: the battle tank
**A low black gable on tracks, split down the middle, with a thick gun lying in the split.** It kills the big ones, so that people on foot can deal with the small ones.

| Part | Exactly | Why |
|---|---|---|
| **The split roof and the neck** | The turret is a blunt six-sided slab, 3.0 wide, 3.6 long, 1.15 high. Its roof is **two halves of four lapped slates each,** sloping outwards from a 0.7 m slot that runs the whole length. In the slot lies the gun's own curved iron back. **When the gun dips, that back rises out of the roof by half a metre, like a neck when an ox lowers its head** | Its enemies are close and low: at the foot of a bank, in a hole, under the parapet. The gun dips **22 degrees** over the nose, about twice what real tanks usually manage, and the back end of the gun has to go somewhere. Upwards is where there is room |
| **Turret far back, long low nose** | The turret's middle sits 0.8 m behind the hull's. The nose is one long slope, 25 degrees, of three big lapped covers | The engine is in front. It is the thickest thing we own, and it leaves the back free for a door |
| **Back door and deck** | Two leaves, 1.1 m high. Above them a flat deck with a rail, where six can ride | The crew leave on the side away from the enemy. Shells go in the same way |
| **Orange telephone box** beside the door | 40 cm, flap lid, a handset | The crew see nothing near the hull. A soldier walks up and tells them |
| **Wide tracks,** 0.75 m, under five skirt strips a side | The teeth of both combs show at the nose corners | Soft ground. Resin |
| **The gun:** 110 mm, short and thick, two rings | Ends 0.8 m past the nose | Weak steel. And a long barrel would catch in banks and trees |
| **Two iron eyelids** on the turret's front corners | They blink open before each shot | They are the *Sights* in its recipe. Acid |

| | |
|---|---|
| **Seats** | Driver, gunner, loader, leader |
| **Weapons** | 110 mm gun, a shell every 7 s. One machine gun beside it. **One in the turret's back, looking behind,** because that is where they come from |
| **Carries** | **40 shells:** 10 Pierce, 20 Burst, 10 Scatter. That is half a Mule's load. 5,400 machine gun rounds (3 crates). Six smoke tins |
| **Three shells, one verb each** *(SUPPLY.md 3.2)* | **Pierce** goes through one great body. **Burst** throws up whatever is behind a bank or in a hole. **Scatter** sweeps a crowd inside 80 m. The crew chooses. *In the open, Scatter is the swatting: the grass in front of the tank just lies down, and so does everything in it* |
| **Armour,** front, side, rear, roof, belly | 7, 6, 5, **8,** 5. The slot in the roof is 5 |
| **Can't** | See or hit anything within 6 m. Outrun a Blade bug. Stand still near a Glue bug. Cross water over 1.4 m or a ditch over 2.8 m. Work alone |
| **Costs** | The recipe as it stands: Heavy engine, 10 Tank plate, 6 Rubber, 2 Sight, Radio, 6 Sealed wire. **Guns go on afterwards: 1 Gun barrel, 2 Machine gun.** About 183 minutes of one basic machine, all told |
| **Nearest known** | For layout, the real **Merkava:** engine in front, door behind, turret set back. Not the **Leman Russ** (tall, tracks running round its sides, guns in its flanks): ours is low, nothing sticks out of its sides, and its roof is split. Not the **T-34** or **Sherman** (rounded cast turrets in the middle), nor the **Maus** (a box). I know of none with the rising neck |

### The Bull: the breaker ✔ *(kept: one huge gun fixed in the hull, no turret)* LATER
**High heavy shoulders, a low back, and a wide mouth in the middle of the chest with an iron lid on it.** This is the late breakthrough tank.

| Part | Exactly | Why |
|---|---|---|
| **The gun:** 300 mm, five rings, only 1.2 m of it showing | **It fires the Stamp's Great shell, nearly straight ahead.** No new shell to make | A tower needs eight good hits (ARTILLERY.md 5). A Stamp takes twelve minutes to dig in. This one drives there |
| **The lid over the mouth** | A round plate on a hinge. **It drops open two seconds before every shot** | Riders (Ticks) crawl into an open barrel. *It is also the warning. People who know lie down* |
| **High front, sloping back** | 3.4 m at the shoulders, 2.2 behind | The gun needs room to slide back. Behind it, shells only lie on rollers |
| **Two side boxes like shoulders,** an engine in each | Full height, in the front third | Two Heavy engines. With one dead it still crawls |
| **A wide folding foot at the back** | Drops and bites before a shot | A shot rocks the whole hull and turns it a little. Without the foot, the gunner starts again each time |
| **A tray and rollers out of the back door** | Shells go in lying down, two people pushing | 230 kg each |

| | |
|---|---|
| **Seats** | Driver, gunner, leader, two loaders, one on the machine guns |
| **Carries** | **8 Great shells,** one every **90 s.** 5,400 machine gun rounds. Three machine guns: two in the shoulders looking back along the sides, one in the rear |
| **Armour** | 8, 6.5, 5, 8, 5.5 |
| **Can't** | Aim without turning its whole body. Fire nearer than 40 m, or with friends within 60 m of the burst. Hide. Cross most bridges. Go far from the railway |
| **Costs** | 2 Heavy engine, 16 Tank plate, 1 Gun barrel, 10 Steel, 8 Rubber, 1 Sight, 1 Radio, 1 Motor, 3 Machine gun. About 275 minutes |
| **Nearest known** | The real **Sturmtiger,** honestly: a big mortar fixed in a sloped box. Also the **Char B1** (a gun low in the hull) and Warhammer's **Vindicator.** Ours differs by the stepped back, the shoulders, the ringed stub and the lid. Not a **Baneblade:** one gun, no turrets, no row of small guns. Not **Mark I to V:** the tracks don't run round the whole hull |

### The Badger: the infantry carrier ✔ *(autocannon, missile, carries a squad)*
**A tall narrow house with a small gun hut on its front corner, and a whole wall that falls down behind.**
- **Shape.** Inside height 1.9 m. The lapped roof is one ridge from end to end, with 20 cm eaves. **The gun hut sits front left,** not in the middle, so it takes no room from the squad. Full-width ramp. Four slots a side with iron lids, so the squad can shoot out. One *orange* ridge plate.
- **Why so tall.** Ten or eleven people in thick plate and long coats walk out upright, together, in three seconds. Stooping out one by one is how squads die.
- **Seats.** Driver, gunner, leader. All three stay with it when the squad goes.
- **Weapons.** 30 mm autocannon with 8 Cannon belts (240 shells). The two machine guns already in the recipe: one beside the cannon, one over the ramp. Smoke as the ramp falls. *Later:* a box on each side of the hut with two of the squads' own Launcher rockets, for the Bier (Truck bug). After that the missile, steered down a wire, for the Verger (Hill bug).
- **Armour** 4.5, 4, 3, 5, 3. A Blade bug can't cut it. A Shield bug's edge can.
- **Can't** stand up to big bodies from the front, or hide. Full of people, it is the best prize on the field.
- **Costs** the recipe as it is, with 1 Autocannon bolted on. About 75 minutes.
- **Nearest:** Warhammer's **Chimera** and the real M113. Those are low boxes. Ours is a tall ridged house with the gun on a corner.

**The fire fit, LATER: our flame vehicle.** The squad's room holds three drums lying down, 900 litres (75 Flame fills). The cannon is swapped for **a long pipe with a gutter under it,** the flame trooper's grown up. Through the open side slots you see the drums. **The whole ridge of the roof is orange,** so that everybody keeps 20 m away. Reach 45 m, about 110 seconds of fire. It clears trenches, hedges of claws and burrow mouths, **and it burns the dead, so nothing goes home.** Hit in the side, it burns for a minute where it stands. Bugs go for it before any tank. *Nearest: Warhammer's Hellhound, a low tank with a turret and tanks on show. Ours is the tall house with a pipe.*

### The Hound: the light armed car ✔ *(open, a ring of rail, four seats, gun, flame or supply)*
- **Shape.** Four big disc wheels at the corners, a flat floor, **a hip-high ring of pipe round the outside,** a small black shield in front of the driver, no roof. The gun runs *on the ring,* on a little trolley, so one person can walk it round to any side.
- **Why.** Everybody sees and shoots every way, and falls out in one second. A roof would only keep them in. **Its armour is not being there.**
- **Crew** 2, up to 4. **Fits:** one machine gun with 1 crate (1,800 rounds) · a small flamethrower, 120 litres (10 Flame fills), for grass, gardens and the already dead · a bare floor that takes 8 spaces to a place under fire.
- **Can't** cross trenches, wire, hedges of claws or a fresh crater. One burst of resin ends it.
- **Good for** finding them, drawing Blade bugs away from a gun, catching a lone Psybug, fetching a crew on foot.
- **Costs** the recipe, with 1 Machine gun or 1 Flame set. About 26 minutes.
- **Nearest:** any jeep, and Helldivers' scout car. The running ring is ours.

### The Thatch: the answer to flyers ✔ *(slatted lid, a fan of short barrels)*
- **Shape.** The Badger's lower half. On top, a turret like a **half-open shutter:** a steep lid of seven iron slats, and between them **four short barrels spread like fingers,** pointing up.
- **Why.** Mourners drop stones on whatever shoots at them. Slats let barrels through and turn stones aside. Spread barrels fill a patch of sky, because nobody aboard can aim exactly at a flyer.
- **Crew** driver, gunner, spotter. The spotter stands in a slot at the back with his head out, because you can't find a flyer through a slit.
- **Weapons** four 30 mm autocannon, 16 Cannon belts (480 shells), reach 350 m. They don't point below 5 degrees. One machine gun for what comes close.
- **Armour** 4, 3.5, 3, 5, 3. *Later:* the dish against Holdout drones.
- **Can't** fight on the ground. Needs somebody beside it.
- **Costs** 2 Engine, 6 Steel, 6 Shell plate, 2 Rubber, 4 Autocannon, 1 Machine gun. About 105 minutes.
- **Nearest:** the real ZSU-23-4 and Warhammer's **Hydra,** by what they do. The shutter is ours, and the first one has no dish.

### The Rail truck: LATER, and it earns its place, small
The armoured truck pushed by two people in `E:\Dirtside-data\refs\75_fettlers.png`, which the user liked. **Two people on rails push what twenty couldn't drag through mud.** It is the poor colony's tank, long before the Ox. It is also the only heavy gun that goes where the ground is too soft for tracks, or along the back of a trench.
- **Shape.** As in the picture: a small riveted iron house with sloped sides, slots, a short fat gun low in front, one orange side plate, a number. **Change two things.** A push bar at shoulder height across the back, under a small iron apron, so that the pushers are covered. And plain disc wheels, because jaws pull spokes out.
- **Crew** 4: gunner and loader inside, two pushing. Engineers lay the **Light track,** 2.5 m pieces, about 30 m a minute (ARMS_AND_ARMOUR.md 4, idea B). Anybody can push.
- **Weapons.** Either a fire-thrower, 300 litres (25 Flame fills), reach 45 m. Or a short ringed 110 mm gun with **16 Burst and 8 Scatter shells,** straight ahead, to 150 m. Those two shells need no heavy ore, so **this is what an army fires before it has the Ox.** **Each shot rolls it over half a metre back along its own rails,** behind the corner, where it is loaded. Then they push it up again.
- **Armour** 5, 4, 2, 5, 2.
- **Can't** leave its rails. Bugs lift one piece behind it, which is good iron, and everything in front is stuck.
- **Costs** the proposed recipe: 8 Steel, 2 Cog, 2 Shell plate, with 1 Flame set, or 6 Steel, 2 Pipe and 1 Cog for the gun. 40 pieces of Light track make 100 m.
- **Nearest:** the light railways of old trench wars, and real armoured trolleys. I know of no game unit like it.
- **The theme:** little dead lines all over the country, each ending at a hole.

### The carriers
| | **Mule** ✔ supply truck | **Pannier** ✔ armoured ammunition carrier | **Litter** ✔ tracked ambulance | **Plough** ✔ digger |
|---|---|---|---|---|
| **Shape** | Flat bed **at exactly wagon height,** high blunt nose, six disc wheels, half-doors. At first, the coal drum behind the cab. Bare bed, so **you see the load** | **A walk-up cupboard on low tracks:** iron shutters down both sides that fold up into a little roof over whoever is taking something. Its own low hull, no turret, no crane | **A tall soft box on very wide tracks,** long springs you can see working, a ramp as wide as the body, **the orange open hand** on roof and sides | **Blade in front, toothed wheel behind,** an iron cabin between them, tool racks and timber on both sides |
| **Why** | Crates slide across from a train without lifting. The nose is high to wade | Men in a trench take what they need at chest height, without climbing in or asking. The shutters keep claws out, and drips off the powder | Stretchers go in level and two abreast. Wide and soft, because shell ground kills the wounded | Each balances the other. **The wheel is as wide as a trench floor,** so one drive is one trench |
| **Crew** | Driver, mate | Driver, storeman, who has the gun | Driver, medic, bearer, who has the gun | Driver, wheelman. An Engineer team rides on the racks |
| **Carries** | **40 spaces** ✔, or a towed Drum or Sower | **30 spaces** in marked shelves: an Ox's whole load, or some of everything. Serves people within 60 m, and an Ox that backs up to it | 4 lying, 2 sitting | Field works for about 200 m of trench |
| **Guns** | None. A rifle in the cab | 1 machine gun | 1 machine gun | None |
| **Armour** | 1 all round | 4, 4, 3, 5, 3 | 4, 4, 3, 5, 3 | 3, 2, 2, 4, 3 |
| **Can't** | Cross a trench, hedge of claws, wire or deep mud. Go past the dump ✔ | Survive its own fire: when it burns, it all burns | Hurry, fight, hide | Fight. Be quiet: the whole country hears it |
| **Costs** | Recipe as it is, 23 min | **New:** the Litter's recipe with 8 Steel instead of 6. 40 min | Recipe as it is, 39 min | Recipe as it is, 43 min |
| **Nearest** | Any army truck. Ours has six plain discs and no grille | Warhammer's *Trojan,* from memory: a carrier with a crane on a borrowed hull. So no crane and no borrowed hull | Real armoured ambulances, which are lower | Real trenching machines |

**A loaded Mule or Pannier that is hit** goes as a dump pit of the same size does, after the same 10 to 20 s of warning (SUPPLY.md 6).
*The Mule can get a bolted iron cab roof, and later a drone jammer (DESIGN.md 12.3).*
**Towing needs no new vehicle.** A Plough or another Ox tows an Ox. A Badger tows its own weight. A Mule tows guns.

### The rest, kept, LATER
- **Span** ✔ bridge tank: the Ox's hull without a turret, and a folded bridge on top, **longer than itself.** Laid in 60 s over anything up to 12 m. Carries everything but a Bull. For a Verger's ditch, burst banks and dropped bridges. 1 Heavy engine, 4 Tank plate, 16 Steel, 6 Rubber, 4 Cog, about 103 min. *Nearest: real bridge tanks, which all look alike.*
- **Hod** ✔: as GAME_BIBLE 8.12 proposes, a legged shell-carrier for the Stamp, not a gun frame. The user hasn't answered that yet.
- **Ferry** ✔: after release.

## 4. Crews
**Who they are.** Colonists with the job *crew* (PEOPLE.md 3), with names, families and a habit each. A crew has a **leader,** and picks a name for its vehicle, painted small by the back door `[LINE SLOT]`. They train at home, at the **vehicle shed** (DESIGN.md 12.2). Two days in the job makes a crew, a bad one. Every seat filled is a job left empty in a town.

**They get better together.** Skill belongs to each person, between today's 0.75 and 1.35. **Together** belongs to the crew, and grows with days in the same vehicle.

| | Green | Steady: about 5 days and one fight | Old crew: about 20 days and four fights |
|---|---|---|---|
| Shell to shell in an Ox | 8.5 s | **7 s** | 6 s |
| Notices what is near the hull | Late | Half the time | Mostly: they listen |
| Puts a thrown track back | 2½ min | 90 s | 70 s |

*One new person, and* together *drops by a third.*

**An empty seat.** People change seats by themselves in 4 s. They fill them in this order: driver, gunner, loader, leader.

| Empty | What you see |
|---|---|
| **Driver** | It stops for 4 s, then goes on with a worse one, jerking |
| **Gunner** | The leader shoots, and nobody looks round. Targets are found half as fast |
| **Loader** | A shell every 14 s |
| **Leader** | It doesn't see the sides or the back. Orders take 3 s longer |
| **Two** | It drives or it shoots, not both |
| **Three** | It crawls home |

**Getting out, by themselves.** A crew leaves when a fire isn't out after 8 s, when ammunition is hit, when three of them are down, when it is stopped and gas is coming in, or when **resin has covered half the back door.** They take pistols, the short gun by the door and, if they can, the hurt one. Then they are four frightened people on foot without thick plate. They fight, run for the nearest friends, and walk home to a base (DESIGN.md 8). In quiet hours a crew can carry boxes like anybody.
- **A squad nearby covers them.** Reaching a trench counts as rescued. A Hound can fetch them.
- **Any crew can man any empty vehicle** of a kind it knows. **Any soldiers can drive one home,** slowly, and shoot it badly. That is how a lost tank comes back.
- **At all costs** is a setting every squad already has. A crew on it doesn't get out while anything still works. The player chooses it, not us.

**Spent by command.** A recovered Ox is washed out, its seats are filled from the list by evening, and the same name is still by the door. The form asks for the number of the vehicle first, and the number of persons last. Nobody in the game remarks on it.

**What their bodies teach** (BUG_LESSONS.md, unchanged). *Inside the shell* needs 2 crew, *Stopping engines* 5. **So one Ox taken with its crew teaches the first, and two teach both.**

**For the player it is automatic.** Small heads show beside a chosen vehicle: well, hurt, gone. Click one to see the person. Nothing else has to be done.

## 5. Damage: parts, not only a bar
Each hit goes to a side, then to a part on that side. Armour and penetration work as they do now: well below the armour it bounces, above it goes through. **Nothing ever just vanishes:** a lost wheel leaves a torn hub, a lost track lies on the ground behind (the user's own rule, from WinterLine).

| Part | Armour, Ox | Hurt | Gone | Who mends it, where it stands |
|---|---|---|---|---|
| **Track,** each | 4 | May jump off in a hard turn | **That side drags. It slews towards it and stops** | Thrown: crew 90 s, with the squad engineer 45 s. Torn: Engineers 3 min, 1 Repair kit |
| **Engine** | 7 front, 4 from below | Half speed, white steam | Stopped. The turret still turns by hand, at a third of the speed | Hurt: crew, 60 s. Gone: Engineers 4 min, 2 Repair kits |
| **Gun** | 6 | Half the rate, spread doubled. *An Engraver (Acid bug) does this* | No gun | Scraping off acid, 15 s. Otherwise the repair yard |
| **Turret** (in the Ox, the neck too) | 8, slot 5 | Turns at a third | Stuck where it was | Engineers 3 min |
| **Eyes** (slits, lids, sights) | 1 | Sees 60% as far | Sees a slot ahead of the driver | **Crew, 12 s a pane,** by opening a hatch |
| **Machine guns,** each | 2 | | None | Swap one in, 20 s |
| **Ammunition** | Inside | | **White fire from the back door for 5 s, then it goes up.** The roof lands 20 m away | Nobody |
| **Fuel** | 5 | A trail that can be lit | Fire | Crew 10 s, if it isn't burning |
| **People,** each | Inside | Hurt, as any soldier | | Medic, Litter |
| **Hull** | By side | | Only this, fire or ammunition makes a wreck | Repair yard |

**What you read from above:** white steam is the engine, black smoke is fuel, white fire from the back door means *run*. Skirt strips missing, a drooping gun, lids hanging. A small picture of the vehicle shows its parts in three states, and says in words why it can't move.

**Field repair** follows [ENGINEERS.md](../design/ENGINEERS.md). The squad engineer puts a thrown track back. Engineers do everything else that can be done in a field, and clear wrecks. The **repair yard** does the rest, for about a tenth of the new price for each part gone.

**Wrecks are ground.** A wreck stops bullets and great bodies, smokes for ten minutes, and can block the only road. Once it is cold a squad can fight from behind it. Then it is stores for whoever has the ground:

| | Humans | Bugs |
|---|---|---|
| **Stopped, not burned** | Engineers mend it, tow it, or strip **40%** of its steel and plate | Biters (Chewer bugs) open it, Porters (Basket bugs) carry it. **Four fifths goes home within the hour** |
| **Burned** | 20% | Iron only, under a third. Shell, rubber and bodies are lost |
| **What it becomes** | Scrap, or an Ox again | Your plate, in the shells of Shovellers (Shield bugs) |

**Lock it or burn it.** A stopped tank is worth more to them than a burned one (DOCTRINE.md 3). A switch on each vehicle says what the crew does with one they must leave. The human computer burns it. Players can choose. Sometimes they will come back for a locked one, and find it opened like a tin, swept clean and lived in.

## 6. Bugs against vehicles
### The circle a viewer can see
> **Big bodies break infantry.** A Shield bug or Truck bug walks through rifle fire.
> **A tank breaks big bodies.** A thump or two each.
> **Small bugs break a lone tank.** They are on it, blind it and glue it.
> **Infantry and Badgers break small bugs.**

**So nobody wins alone, and everyone can see why they lost.**

### On top of it
Blade bugs jump onto a vehicle, ten at most on an Ox. Up there they can't hurt plate. They smash eyes, pull at lids, and wrench at machine guns. What gets them off:
- **Swinging the turret:** one in three falls, each swing.
- **The next tank.** Machine gun rounds can't get through the roof. **Two Oxen 30 to 60 m apart wash each other down with bullets,** and crews do it without being told. It costs a pane or two. *This is the picture people will remember.*
- **Soldiers close by,** short guns first. The fire fit too: brick roofs stand it for 60 s.

### Glue
Resin counts up on each track to 100, and sets hard 40 s later. One spray from a Censer (Glue bug) adds 12, every 5 s. **Moving, the comb clears 4 a second. Standing, nothing.** So one Glue bug never stops a moving tank. Three stop it in about half a minute, or a standing one in a quarter of a minute. *Keep moving, or kill them first.* Freeing a set track takes two people with bars 60 s.

### Kind by kind
| Bug (what our soldiers say) | What it does to a vehicle | What a vehicle does to it | Worst for |
|---|---|---|---|
| **Hurrier (Blade bug)** | Climbs, blinds, waits for a hatch | Scatter, cannon, machine guns, tracks | Mule, a Hound that stops, a lone Ox |
| **Rider (Tick)** | Into slots, barrels, air slats | Shaken off, burned | Thatch, a Bull with its lid open |
| **Shoveller (Shield bug)** | **The edge of its hand into the track:** one takes 23 s, three take 8. Piles earth in front | Ox: one Pierce. Badger: from the side only, because an iron front turns cannon rounds | Badger, Litter |
| **Censer (Glue bug)** | Glue, above. **The tank's real enemy** | It is soft. Anything that can see it | Every wheel and track |
| **Bier (Truck bug)** | Leans on it and pushes. Shuts a road with itself | Ox: two Pierce, or one at the opening hinge | Badger, Plough |
| **Lych (Pit bug)** | Lies under the way it went yesterday (TACTICS.md B6). Goes for belly and tracks | If it misses, is run over | Anything that uses one way twice |
| **Underminer (Digger bug)** | Takes the ground away. One track goes in | Nothing, until it shows | Bull |
| **Biter (Chewer bug)** | **Opens a stopped one:** a hole in the side in about half a minute | Soft | Anything stopped |
| **Weaver (Web bug)** | Rope round the drive wheels, a net across a lane | Drives through one, not six | Hound, Badger |
| **Mason (Cement bug)** | A stump of hard paste in the lane by morning | Plough, shells | Wheels |
| **Paling (Nail bug)** | A hedge of claws. **Wheels stop dead. Tracks cross it** ✔ | Ox and Badger flatten a lane for everyone behind them | Mule, Hound |
| **Stoup (Flood bug)** | Water over the air slats: 1.4 m for an Ox, 1.0 for the others, 0.8 for wheels. Resin as glue, a lot at once | Ox: when its plates stand open, 2 s in 7. **Shut: a Bull** | Anything in low ground |
| **Vigil (Gas bug)** | Steel isn't airtight. Shut up, a crew has about **50 s** instead of 12. **So they drive out. If it is stopped, they get out and run** | Ox at 300 m, long before | A stopped crew: taken whole, asleep |
| **Engraver (Acid bug)** | Gun and eyes, from 300 m | Shoots at the snout when it lifts | An Ox standing still |
| **Crucible (Oven bug)** | Slag on thin roofs and down air slats | Brick roofs shed it. Ox: one Pierce, two if she is iron | Mule, Litter, Pannier |
| **Mourner (Bomber bug)** | Stones. Breaks people, lids, Mules | **Thatch** | A column on a road |
| **Verger (Hill bug)** | Cuts a ditch across the front, and turns the soil over your tank | **Bull,** or three Oxen at the joint behind the head | A lone Ox |
| **Beadle (Psybug)** | Sore heads, slow hands | Hound or Ox, if it shows itself. It hardly ever does | Nobody directly |
| **Carrier (Body snatcher)** | Comes for the crew | Runs it over. Nobody looks | |

**Their plan for a tank, in order:** draw off its people, blind it, glue it, **wait.** When the back door opens, take whoever comes out. If it doesn't open, gas. Then Biters, then Porters. There is no hurry in it. *With* Inside the shell *they go for the slot, the belly and the engine covers. With* Stopping engines *Glue bugs aim at combs and air slats, and glue counts half as much again.*
**A wild bug** climbs the loudest thing and bites it until it dies.
**Other broods, LATER:** the Dressers wear tank plate (*Wardrobe*) and drag vehicles off at night on silk (*Drawbar*). The *Cobble* makes tanks throw a track (BUG_WORLD.md 6).

## 7. Tanks with infantry
**The player needs five things. Four are orders that already exist.**

| Order | Hand | What the crew makes of it |
|---|---|---|
| **Move** ✔ | Click | The best way for something that wide and heavy, front towards danger |
| **Face** *(new)* | **Keep the button down and drag,** as with a Picket | Stops there, pointing that way |
| **Attack** ✔ | Click an enemy or a place | From as far as it can see well, or goes closer by a covered way |
| **Fire from here** ✔ | One key, then a place | **Hull down.** They find the nearest bank, crater lip or tank pit within 30 m, show only the turret, shoot, back off, and come up somewhere else. The neck is made for this |
| **Escort** ✔ | Click a squad | **Stay with them.** Walking pace, 10 to 15 m ahead, as their shelter. It stops when they fall behind |

*Here ✔ means already in DESIGN.md. Also kept from there:* Reverse, Dig in (Engineers or a Plough cut the pit), Mount, Dismount, Tow, Repair, Capture, and the settings Press, Fire and Target first. *New: lock or burn.*

**What crews do without being told**
- Choose the shell. Keep the thick side to the worst thing. Back away from what they out-range.
- **Never stop within 60 m of a known Glue bug,** unless told to. Never use the same firing place twice running.
- Smoke when glued, blinded, unloading or leaving. Wash the next vehicle's back.
- **Stop for our own hurt lying in the way, or go round.** On *At all costs* they don't.
- Say when 10 shells are left, and drive to the Pannier at 5, by a safe way only. Loading 40 shells takes 90 s from a Pannier with a squad helping, four minutes alone.
- Change a pane or put a track back when nothing has been near for 10 s.

**What squads do near a vehicle:** a few at the back corners, one watching each side and the holes, the rest in its shelter. One uses the telephone. In woods, ruins and trenches **nobody rides** (E1). They keep out from in front of the gun, and 20 m from an orange ridge.

**What you see when it works.** The Ox rolls over the wire at walking pace, eleven people in its shadow. A Shield bug stands up, *thump*, it is gone. Small ones come round the side, into rifles and the Badger's cannon. At the trench the tank waits with its head down, while the squad goes along the floor.

**The human computer**
- Keeps tanks in **pairs that can see each other,** gives each a squad, and keeps one vehicle back to answer with.
- About one Ox and one Badger for 100 soldiers. A battle of 300 against 3,000 has **3 Oxen, 3 Badgers, 1 Thatch if they fly, 1 Litter, 1 Pannier, 3 Mules.** A Bull only for a tower, a Verger or a great mound.
- Sends for a tank when a squad says *we can't hurt it* (E4).
- **Its fault:** the timetable. Late in a push the tanks go on without their people (E1), and that is when it loses them. It burns what it leaves. It counts the tank first and the crew second.

**The hive** scores a stopped vehicle as iron, shell, rubber, fuel and **people who know things,** less what may burn. It would give up a trench for a whole Bull.

## 8. What each carries and burns
*This answers [SUPPLY.md](../design/SUPPLY.md) 13. One **space** is a box that two people can lift: 2 tank shells, 1 Cannon belt, 1 crate of 1,800 rounds, 4 Flame fills, 50 fuel.*

| | Shells and rounds, full | In spaces | Filled in the field from | Fuel a day | or coal |
|---|---|---|---|---|---|
| **Mule** | None | | | 5 | 6 |
| **Hound** | 1 crate, or 10 Flame fills | 1, or 3 | Any dump, Pannier | 3 | |
| **Badger** | 8 Cannon belts, 2 crates | 10 | Pannier | 12 | |
| **Badger, fire** | 75 Flame fills, 2 crates | 21 | **The dump only** | 12 | |
| **Pannier, Litter** | 1 crate for its own gun | 1 | Dump | 10 | |
| **Plough** | None | | | 15 | 18 |
| **Thatch** | 16 Cannon belts, 1 crate | 17 | Pannier | 12 | |
| **Rail truck** | 25 Flame fills, or 24 shells | 7, or 12 | Along its own rails | **None: people** | |
| **Ox** | **40 shells,** 3 crates | **23** | Pannier, or a Mule at the dump | 20 | |
| **Span** | None | | | 20 | |
| **Bull** | **8 Great shells,** 3 crates | 35 | **A Mule with a tray.** Never by hand | 40 | |

- **Fuel works as DESIGN.md 18 and SUPPLY.md have it.** Nobody watches a gauge, and nothing stops in a field. A day's fuel is taken from the store when a vehicle goes out. None in store: it doesn't go out. On a march, each new day needs a day's fuel from the Mules that came along.
- **A hard fight uses most of an Ox's load.** Three Oxen want **about 120 shells a battle:** 30 Pierce, 60 Burst, 30 Scatter. That is half a day of one basic press on Pierce, and a bit over a day on the other two. In a truck it is 60 spaces: a Mule and a half.
- **Filling up is a moment of danger,** and looks like one: back door open, a chain of hands.

**Factory: new items and fits.** *Proposals for `data/build_recipes.py`. Old recipes stay as they are.* SUPPLY.md owns the shells and belts: Burst shell, Scatter shell and Cannon belt are there.

| Makes | From | Seconds | Stage | Study |
|---|---|---|---|---|
| **1 Autocannon** | 6 Steel, 3 Cog, 1 Spares | 160 | 3 | Infantry carriers, with the Badger |
| **Burst shell, Scatter shell, Cannon belt** | *As SUPPLY.md 3.2* | 60; 60; 120 | 3 | Infantry carriers |
| **1 Pannier** | 1 Engine, 8 Steel, 4 Shell plate, 2 Rubber, 1 Machine gun | 300 | 3 | Armoured ambulance, with the Litter |
| **1 Thatch** | 2 Engine, 6 Steel, 6 Shell plate, 2 Rubber, 4 Autocannon, 1 Machine gun | 440 | 3 | **New: Guns against the sky.** 100 Field, 100 Works. Needs Infantry carriers |
| **8 Light track** | *As ARMS_AND_ARMOUR.md 10 proposes:* 2 Rail, 2 Boards | 60 | 3 | **New: Field rails.** 100 Field, 100 Works. Needs Track and trains, Infantry carriers |
| **1 Rail truck** | *The same:* 8 Steel, 2 Cog, 2 Shell plate | 160 | 3 | Field rails |
| **1 Bull** | 2 Heavy engine, 16 Tank plate, 1 Gun barrel, 10 Steel, 8 Rubber, 1 Sight, 1 Radio, 1 Motor, 3 Machine gun | 1440 | 5 | **New: Breaking guns.** 280 of the first four. Needs Battle tanks |
| **1 Span** | 1 Heavy engine, 4 Tank plate, 16 Steel, 6 Rubber, 4 Cog | 960 | 5 | **New: Bridge tanks.** 280 of the first four. Needs Battle tanks |

**Fits** go on at the vehicle shed, from stock, in a minute or two, and can be taken off again. That is how the Ox and Hound get guns without touching their recipes.
- **Ox:** 1 Gun barrel and 2 Machine gun.
- **Badger:** 1 Autocannon. Or the fire fit: 2 Flame set and 3 Barrel.
- **Hound:** 1 Machine gun, or 1 Flame set, or nothing.
- **Rail truck:** 1 Flame set, or 6 Steel, 2 Pipe and 1 Cog for its gun.

*Gun barrel comes with the study* Great mortars, *so* Battle tanks *must need that too. Otherwise you could build a tank with no gun to put in it.*

## 9. Numbers
**Units as in `data/battle/weapons.json` and `bodies.json`:** metres, seconds, kg, armour and penetration 0 to 10, spread in thousandths of a radian. Proposed new file: `data/battle/vehicles.json`.

```json
{
  "weapons": {
    "tank_gun":   { "calibre": 110, "good": 300, "most": 600, "spread": 1.5, "reload": 7.0, "rounds": 40, "least": 6, "dip": -22, "dip_sides": -12, "lift": 18 },
    "pierce":     { "damage": 2400, "pen": 9.0, "kg": 0.3, "through": 3, "carried": 10 },
    "burst":      { "damage": 420, "pen": 4.0, "kg": 2.2, "clear": 16, "carried": 20 },
    "scatter":    { "balls": 120, "damage": 45, "pen": 3.0, "most": 80, "degrees": 16, "carried": 10 },
    "bull_gun":   { "calibre": 300, "kg": 45, "damage": 2400, "pen": 9.0, "good": 250, "most": 450, "spread": 4, "reload": 90, "rounds": 8, "least": 40, "clear": 60, "lid": 2, "dip": -5, "lift": 8, "swing": 5 },
    "autocannon": { "calibre": 30, "kg": 0.05, "damage": 110, "pen": 5.6, "good": 180, "most": 400, "spread": 4, "shots": 3.3, "burst": 5, "pause": 1.5, "magazine": 30, "magazines": 8, "reload": 4 },
    "sky_guns":   { "as": "autocannon", "barrels": 4, "fan": 60, "most": 350, "burst": 16, "pause": 1.2, "magazine": 120, "magazines": 4, "reload": 9, "dip": 5, "lift": 85 },
    "hull_gun":   { "as": "gun", "spread": 7, "magazine": 250, "reload": 5 },
    "big_flame":  { "reach": 45, "litres_a_second": 8, "wide": 3, "burns": 40, "clear": 20 },
    "car_flame":  { "reach": 28, "litres_a_second": 4, "wide": 2, "burns": 30, "clear": 12 },
    "truck_gun":  { "calibre": 110, "fires": [ "burst", "scatter" ], "good": 90, "most": 150, "spread": 6, "reload": 12, "rounds": 24, "least": 10, "rolls_back": 0.6 }
  },
  "bite":   { "bug_hurrier": 2.5, "bug_rider": 1.0, "bug_shoveller": 4.0, "bug_bier": 4.5, "bug_lych": 5.0, "bug_censer": 1.0, "bug_biter": { "pen": 6.0, "strike": 60, "pause": 1.2 } },
  "parts":  { "track": { "armour": 4, "health": 700 }, "eyes": { "armour": 1, "health": 240, "panes": 4 }, "hull_gun": { "armour": 2, "health": 200 }, "gun": { "armour": 6, "health": 900 }, "turret": { "health": 1200 }, "engine": { "health": 900, "below": 4 }, "side_hole": 900, "hurt_at": 0.5 },
  "glue":   { "spray": 12, "full": 100, "comb_clears": 4, "sets": 40, "free": 60, "free_people": 2, "lesson": 1.5 },
  "climb":  { "ox": 10, "bull": 14, "badger": 8, "small": 5, "shaken_by_swing": 0.33 },
  "inside": { "gas_times": 4, "fire_stands": 60, "seat_change": 4, "fight_fire": 8, "door_glued": 0.5, "out_each": 1.2, "ramp": 3 },
  "mend":   { "thrown_track": 90, "with_squad_engineer": 45, "torn_track": 180, "engine": 240, "turret": 180, "pane": 12, "scrape_gun": 15, "quiet_first": 10 },
  "wreck":  { "strip": 0.4, "burned": 0.2, "bugs": 0.8, "bugs_burned": 0.3, "smokes": 600 }
}
```

| `bodies.json` style | Half length, half width, height | Tonnes | Hull health | Armour front / side / rear / top / belly | Walk / run / back | Accel / turn | Sight | Wade |
|---|---|---|---|---|---|---|---|---|
| `veh_mule` | 3.2, 1.2, 2.6 | 9 | 500 | 1 / 1 / 1 / 1 / 1 | 1.7 / 4.2 / 2 | 1.5 / 0.6 | 110 | 0.8 |
| `veh_hound` | 2.0, 1.1, 1.9 | 2 | 260 | 1.5 / 0.5 / 0.5 / 0 / 1 | 2 / 8 / 3 | 3.5 / 1.4 | 180 | 0.8 |
| `veh_badger` | 3.3, 1.6, 2.9 | 22 | 2200 | 4.5 / 4 / 3 / 5 / 3 | 1.7 / 5.5 / 2.5 | 1.4 / 0.8 | 150 | 1.0 |
| `veh_pannier` | 3.0, 1.5, 2.6 | 20 | 1800 | 4 / 4 / 3 / 5 / 3 | 1.7 / 4.5 / 2.5 | 1.2 / 0.8 | 110 | 1.0 |
| `veh_litter` | 3.1, 1.6, 3.0 | 14 | 1600 | 4 / 4 / 3 / 5 / 3 | 1.7 / 4.5 / 2.5 | 1.2 / 0.8 | 110 | 1.0 |
| `veh_plough` | 4.5, 1.7, 3.4 | 26 | 2000 | 3 / 2 / 2 / 4 / 3 | 1.2 / 3 / 2 | 0.8 / 0.5 | 90 | 1.0 |
| `veh_thatch` | 3.1, 1.6, 3.2 | 18 | 1800 | 4 / 3.5 / 3 / 5 / 3 | 1.7 / 5 / 2.5 | 1.4 / 0.8 | 200, and 350 up | 1.0 |
| `veh_railtruck` | 1.6, 0.9, 2.3 | 4.5 | 900 | 5 / 4 / 2 / 5 / 2 | 1.2 / 1.2 / 1.2 | 0.4 / none | 90 | 0.6 |
| `veh_ox` | 3.6, 1.8, 2.7 | 46 | 4500 | 7 / 6 / 5 / 8 / 5 | 1.7 / 3.8 / 2.2 | 0.9 / 0.6 | 220 | 1.4 |
| `veh_span` | 4.7, 1.8, 3.3 | 44 | 3500 | 6 / 5 / 4 / 5 / 4 | 1.5 / 3.5 / 2 | 0.8 / 0.5 | 110 | 1.4 |
| `veh_bull` | 4.4, 2.1, 3.4 | 78 | 8000 | 8 / 6.5 / 5 / 8 / 5.5 | 1.2 / 2 / 1.2 | 0.5 / 0.25 | 160 | 1.4 |

*Walk is with people. Run is full speed on ground. Roads are in section 3.*

**What the sums say,** with today's rule in the code (a hit does its share by `0.5 + 0.8 x (pen - armour)`, kept between 0 and 1) and today's shell materials:
- **Pierce** (9.0): right through an iron Shield bug's front (5.3 x 1.55 = 8.2), which kills it. An iron Truck bug has 3,740 health: **two shells.** One fed on heavy ore (armour 8.6, 4,590 health) takes three.
- **Burst** (4.0) on thick shell: nothing. On an iron Shield bug's side (4.0), half. **Scatter** (3.0): all of it on a Blade bug, iron or not. At 60 m the sweep is 17 m wide, with about seven balls to a metre. Four hits kill one.
- **Autocannon** (5.6): nothing on an iron Shield bug's front. From its side (4.0), all of it. **So the Badger has to go round, and you can see it doing so.** On a plain one's front, three quarters.
- **Machine gun** (4.4): nothing on an Ox's roof (8) or side (6), hardly anything on the slot (5). It does break eyes (1). On a Mule, everything.
- **Blade bug** (2.5): nothing on a track (4) or plate. Eyes (1) and hull guns (2), yes. **Shield bug** (4.0) on a track: half of 85 every 1.4 s, so 23 s alone, 8 s for three. **Biter** (6.0) on an Ox's side (6): 25 a second, a hole in 36 s.
- **Glue:** three Censers add 7.2 a second. Moving, less 4: stopped in 31 s. Standing: 14 s. One adds 2.4, and never stops a moving tank.
- **Ground pressure** at 8.83 m/s2: Litter 29 kPa, Badger 44, Bull 57, Ox 62. So the Litter goes almost anywhere. The Bull's tracks have to be 1.0 m wide.
- `mass` has no stated unit today. **Use tonnes for vehicles, as ARTILLERY.md 8 asks,** and let the battle builder set one rule.

### Moving wide and heavy things
- **A vehicle is a box, not a circle.** Three circles in a row are enough for bodies to push against. Beside the 1 m ground grid comes a coarse one (4 m) that says how wide, how heavy and how deep-wading a thing must be to pass.
- **Trenches are 1.7 m wide at the top.** Everything on tracks crosses, at a third of its speed. Wheels don't, without boards or a filled piece. **An Ox, Span or Bull breaks the edges: 4 m of plain trench caves in** where it crossed. Timbered trench carries 30 tonnes, so a Badger does no harm. Engineers can board a crossing that carries an Ox. People in that bay move away first. On *At all costs* the driver doesn't wait for them.
- **Craters.** Pestle holes (1.5 m) are nothing. In Drum holes (2.6 m) wheels stop, and tracks slow to half. **A Great shell's hole (4.7 m) hides an Ox to the turret.** It is the best firing place on the map, and a glue trap.
- **Bodies.** Small bugs, alive or dead, go under. A live Shield bug costs an Ox half its speed. A Truck bug stops everything but a Bull. Heaps over 0.8 m count as a slope.
- **Walls, wire, hedges and trees** go down before an Ox or Bull. A Badger breaks wire and fences. **Every drive leaves ruts** (`GroundShape.Rut` exists). A lane used ten times is mud, and slows wheels.
- **A group's route** is found for its widest member. Vehicles keep 15 m apart. One that has waited 5 s backs off. A narrow lane is used one way at a time.
- **Gates.** A fortress doorway needs **at least 4.5 m** clear for the Bull. I haven't measured today's gate model.

### Triangles
| | LOD0 | LOD1 | LOD2 | Textures |
|---|---|---|---|---|
| **Ox, Bull, Span** | 60,000 | 15,000 | 1,500 | One set of 2048, one of 1024 for running gear |
| **Badger, Thatch, Pannier, Litter, Plough** | 40,000 | 10,000 | 1,000 | Badger and Thatch **share one lower half.** All five share wheels and links. Own top, 2048 |
| **Mule** | 30,000 | 8,000 | 800 | 2048 |
| **Hound, Rail truck** | 20,000 | 5,000 | 500 | 1024 |

- About 20 on screen at most, so this is small beside 3,000 bugs. Broken parts (track off, skirt off, lids hanging, torn hubs) and one **wreck** come on top: 10,000 at most for each kind, and only drawn when needed.
- Parts under an empty `LOD0` and a `<kind>.vehicle.json`, as `asset-conventions.md` and `VehicleSpec` have it. Paint zones `machine`, and `paint.png` from the first model (BODIES.md).
- **Parts in bit order:** `track_l, track_r, engine, gun, turret, eyes, mg_1, mg_2, skirt_l, skirt_r, door, fuel`. On wheels, `track_l` means the wheels on that side. The Ox has one extra node, `neck`, which turns with `Gun`.
- **Check before handing over:** plain grey, at 60 pixels, from the battle camera. Each must be known by its roof: *split gable* (Ox), *shoulders* (Bull), *long ridge* (Badger), *cupboard* (Pannier), *hand* (Litter), *wheel* (Plough), *shutter* (Thatch), *ring* (Hound), *bed* (Mule), *little house* (Rail truck), *folded bridge* (Span).

## 10. Build order
**First the Ox and the Mule.**
- **The Ox,** because it is what the user asked for, it is the film's moment, and every hard part is in it: weight, tracks, turret, crew, climbing, glue, wreck.
- **The Mule,** because it is everything the Ox isn't: wheels, no armour, a load. Between them they need nearly every rule the others use. And the shells on its bed are the Ox's shells, which **joins the fight to the factory in one picture.** It also replaces the old WinterLine truck, whose textures help put us over the memory limit.

| Step | Build | Done when |
|---|---|---|
| **V0. Grey boxes** | Two boxes with the right size, weight and sound, the wide grid, Move and Face, ruts. One Ox shooting in today's battle. *Needs the battle running in a window, as ARTILLERY.md step A does* | **The user drives one for ten minutes.** If starting, stopping and the thump aren't good with a grey box, a model won't help |
| **V1. The Ox** | The model, parts, seats, three shells, climbing, glue, track off, getting out, wreck | The bad minute (section 1) happens by itself in an AI battle |
| **V2. The Mule** | The model, loads you can see, road and dump, filling an Ox. Together with SUPPLY.md 11.4. *It would like the Pannier here too. Right, if there is time: its body is the simplest of all* | An Ox goes quiet when its Mule doesn't come, and the player knows why |
| **V3. Together** | Escort, Fire from here, two tanks washing each other, the telephone, the squad engineer and the track. The computer uses pairs (TACTICS.md step 6: E1 to E4, B6) | A tank with people clearly outlives a lone one |
| **V4. The Badger** | Then the Pannier, the Litter, the Hound. The Plough comes with the Engineers in W3 | Squads are set down and fetched |
| **V5. The sky** | Thatch, with the Mourner | |
| **V6. Late** | Fire fit, Rail truck, Bull with the tower battle, the Verger, Span, missiles | |

*The film shows late game. It needs V1 to V3 at least, a Badger, and best of all one Bull opening its lid.*

### Checking it
**Headless, inside the testing rule** ✔: only for a finished step, scenes under 10 s each, `python tools/run.py --max 20 -- ...`, cut off means reported. Each check is broken on purpose once.

| Scene | Pass |
|---|---|
| Move and stop on grass, 20 times | Ox at full speed in 4 to 5 s, stops within 3 m of the mark |
| Ox against one iron Shield bug; one iron Truck bug | The crew choose Pierce. One hit kills it; two hits |
| **Lone Ox, 60 Blade bugs, 3 Glue bugs** | Stopped in 9 of 10, in 30 to 90 s |
| **The same with a squad and a second Ox** | Both still moving after two minutes in 7 of 10 |
| Moving past one Glue bug | Never stuck |
| Thrown track, squad engineer near, quiet | Moving again within 70 s |
| Crew of four out of a burning Ox, a friendly trench 25 m away | At least two reach it, on average |
| Gas on a stopped Ox | Nobody sits there to be taken, unless on *At all costs* |
| Ten vehicles through one gate, both ways | None stuck over 5 s. None drives over a friend, unless ordered |
| Ox over a trench with people in it | Bay empty before it crosses, 4 m caved in |
| Left for an hour, bugs holding the ground *(sped up)* | Over 60% of a stopped Ox gone home. A burned one under 30% |
| Same seed, 1 thread and 10 | Same battle. No memory taken each tick |

**One paired run** for V3: five seeds, 300 against 3,000, with and without 3 Oxen and 3 Badgers, about 8 minutes by estimate. *Wanted:* vehicles kill 15 to 25 in 100 bugs and over half of the big bodies, and infantry losses drop by a fifth. If they drop by half, vehicles are too strong.
**By eye, the user:** *Did it feel heavy? Did I know why I lost it? Did I go back for the crew?*

## 11. What I changed, and why it had to change
| What it was | What it is now | Why |
|---|---|---|
| The Badger is tall because *"armoured men can't crouch or climb"* (GAME_BIBLE 8.7) | Tall so that eleven people walk out upright, together, in three seconds | The old reason belonged to the old sealed suit, which the user replaced. The shape is the same |
| *Battle tanks* needs Laminated armour, Great engines, Radio, Gun sights | Also needs **Great mortars** | That study gives Gun barrel. Without it the tank has no gun |

**Not changed, only filled in:** fuel isn't watched in a battle (DESIGN.md 18), and SUPPLY.md says who pays for it. The Bull comes by rail, not from orbit. The bible had left that waiting for the elite troops, and there are none.
**Added to existing things:** the Ox's gun and neck; the Bull's gun and shell; fits at the vehicle shed; the fire fit; the Rail truck's push bar and disc wheels.
**Nothing was dropped.**

## 12. For the user to decide
| | Question | I recommend |
|---|---|---|
| 1 | **The Ox's look:** a low black split roof, and a neck that rises when the gun looks down | **Yes.** One picture first, before any model |
| 2 | Plates made partly of bug shell, with pale growth rings showing | Yes. The sci-fi look and the theme in one thing |
| 3 | Ten minutes with grey boxes before any vehicle is modelled | Yes |
| 4 | The Rail truck, small and late | Yes |
| 5 | A crew ordered *At all costs* doesn't get out, and doesn't stop for our own hurt or for men in the trench | Yes, shown and never commented on |
| 6 | Gas gets into a shut tank in about 50 s | Yes. It keeps *gas means leave* true for everyone |
| 7 | The name **Badger,** which a real South African army vehicle also has, with the same job | Keep as a working name. Choose another before anything is public |

**Names: what I searched** *(open web only, 4 December 2026, with tabletop and Steam words in the search. I didn't search Steam's own shop or a trademark register)*
- **Ox, Bull:** no tank of either name came up. A hobby 3D-print kit is called *Oxkart*.
- **Badger:** a real [infantry vehicle of the South African army](https://en.wikipedia.org/wiki/Badger_IFV).
- **Hound:** Warhammer has the *Hellhound* (a flame tank) and the *Warhound* (a walker). Never call the flame fit a hellhound.
- **Mule:** a real small army carrier had this name, and *StarCraft* has a machine called MULE. From memory, not searched.
- **Thatch, Span, Pannier, Litter:** nothing found, but such ordinary words are hard to search.
- **New names from me: none.** *Rail truck* and *Light track* were already in our files. *Autocannon* is a plain word, and was in DESIGN.md.

## 13. Other files that must follow *(not mine to edit)*
| File | What |
|---|---|
| `GAME_BIBLE.md` 5.3, 8.7, 16 | Add the Rail truck, the Badger's fire fit and the Bull's gun. Copy section 2 and each look into the register. The Badger's reason. Sheet `04_vehicles`: its Ox and Bull look like real tanks, so only size and kind count |
| `DESIGN.md` 4, 12.2, 18 | Point here. *Face* by dragging. *Lock or burn.* Fits at the vehicle shed |
| `data/build_recipes.py`, `FACTORY_TABLES.md` | Section 8: six recipes of mine, besides SUPPLY.md's. A goal *one battle for three Oxen: 30 Tank shell, 60 Burst shell, 30 Scatter shell* |
| `data/build_research.py`, `RESEARCH_TABLES.md` | Four new studies. Pannier with *Armoured ambulance*. Autocannon, Cannon belt, Burst and Scatter shell with *Infantry carriers*. *Battle tanks* needs *Great mortars*. The count of 104 changes, also in RESEARCH.md, COLONIES.md and PLANET.md |
| `SUPPLY.md` 2, 3.4, 11.2, 13 | **Its guesses, answered in section 8:** Pannier 30 spaces, not 24, and the recipe here. Badger 8 belts, not 6. Thatch 16 belts, the other user of belts. Ox 3 crates of rounds, not 1. Fuel a day: 20 for an Ox, 5 for a Mule, as it guessed. The first vehicle to fire Burst and Scatter is the Rail truck, later than the first version. **If the Ox comes first in a battle test, it uses all three** |
| `TACTICS.md` B6, E1, step 6 | Washing each other down, never standing near a Glue bug, pairs 30 to 60 m apart, leaving a stopped tank in gas. **Step 6 starts with the Ox and the Mule,** then the Badger |
| `ARTILLERY.md` 5 | A Bull's shell counts as a good hit on a tower. Eight of them take 10½ minutes, if nobody mends |
| `ARMS_AND_ARMOUR.md` 4, 10 | The Rail truck lives here now, without Fettlers. **Crew clothing has no line yet.** Mine: no coat tails or thick chest plate, because hatches are small and seats are tight; a padded cap, because heads hit iron; the orange left shoulder. If the foot machine gun becomes 8 mm, vehicles follow, so there is one round |
| `BODIES.md` | Budgets, part names, `neck`. `check_assets.py` must learn the new model names |
| `BUG_LESSONS.md` | No new lesson. *Stopping engines* also makes glue count 1.5 |
| `RAILWAYS.md` 3 | A Flat takes two vehicles, but a Bull fills one |
| `src/Dirtside.Sim/View.cs` | Gun dip (`AimPitch`), parts that are hurt and not only lost, door and lid open, glue on each track. Bugs on top use `Carrier`, as Riders do now |
| `src/Dirtside.Sim/Battle` | Boxes for bodies, the wide grid, seats, `bite`, parts. Today every body is a circle with one health number |

## 14. Where facts came from
- **Engine in front, door behind:** [Merkava](https://en.wikipedia.org/wiki/Merkava), read as a search summary.
- **Why a gun can't dip further:** its back end meets the turret roof. [Depression](https://worldoftanks.com/en/news/history/The_Chieftains_Guide_Depression/), [oscillating turrets](https://www.tanks-encyclopedia.com/tech-oscillating-turrets/), read as search summaries. The neck through the roof is our own answer.
- **Warhammer's vehicles,** to stay away from them: [a list](https://wh40k.lexicanum.com/wiki/Imperial_Guard_vehicles). One of theirs, the Taurox, runs on four separate tracks, so ours never do.
- The other real vehicles, coal gas engines and 10 degrees for an ordinary tank gun are general knowledge, not looked up. Weights and speeds are our own guesses, and ground pressure is worked out from them.
- Factory minutes are worked out from `data/recipes.json` and the new recipes here: the time of every machine behind one item, with no credit for by-products.
