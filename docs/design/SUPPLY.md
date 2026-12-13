# SUPPLY: from the ground to the gun
4 December 2026. Ammunition, and everything else a fighting army eats. Its other half is [VEHICLES.md](VEHICLES.md): **the two now agree in every number.** ✔ is the user's decision. **Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played. *(new)* marks what this file adds. *LATER* means kept, but not in the first version.

**Coal (was Nitre) is the powder for ammunition (owner, 5 Dec 2026).**

**v0.1.2: what is built (owner's board answers, 6 December 2026; `reports/v012-economy.md`, `v012-crates.md`, `v012-sergeant.md`). This wins over everything below, v0.1.1 included.**
- **No belts, no power, no trucks carrying goods.** Labourers carry every good on foot: mines and farms to the nearest supply depot with room, works' inputs from stores and piles, works' goods to depots (ammunition to the emptiest), rockets to repair depots. A howitzer is carried by four.
- **The ship only gives.** It spends what it landed with. Prices are paid at once from the ship and depots together; nothing is walked to a building site. Refunds and salvage lie as **piles** where they fall.
- **Laser cartridges** are the soldiers' good; **Ammo** covers every kind. "Rounds" is gone.
- **Ammo crates are fetched, never built**, from supply depots only, by a team of four of the squad when ordered (Get crate); **Unload** sets it down and the team goes back to its squad. Ten times fuller (240 cartridges, 400 shells, 120 rockets), the same size outside, with a switch per kind. A crate destroyed while carried is lost.
- **Runners** still top up the crate near their squad, only the kinds switched on. Gun crews still stack shells by their gun.
- **Every soldier has a kit:** cartridges for his weapon, grenades, smoke tins, med kits, tools; 8 slots. Men give and take with mates, the dead, piles, depots and crates, and take small things from our dead by themselves when quiet. Weapons can't be picked up; a pack doesn't slow a man.
- **Scrapped by the owner:** rations, the mess hall, starving.

**v0.1.1: what is built (owner, 6 December 2026; `reports/v011-supply.md`). This wins over the rest of this file where they differ.**
- **Runners carry.** No Bearer squad: each rifle squad's own runner walks from the nearest supply depot (or the ship) to the ammo crate near his squad (within 60 m) when it is under half full, and fills it. He doesn't go while his squad is in melee. A dead runner's load is lost.
- **Ammo crates hold every kind:** rounds, shells and rockets (24 / 40 / 12). A small box, 2 iron, built by any squad that logically could (a rifle squad's engineer, Engineers, the Construction Vehicle, workers), outside the border too. It is the plain first form of the shelf. Squads, bunker runners, tanks, gun crews and the Sower draw from it.
- **Gun crews stack 10.** A man of the crew carries 4 shells at a time from the nearest supply depot, crate or the ship and stacks them by the gun, up to 10 (`supply.gunStack`, room for upgrades). The gun loads only from its stack; two men stay at the gun.
- **Works to supply depot: belts, or hand carry.** Where an inserter takes from the ammunition works, belts carry it. Otherwise idle workers carry it by hand to the emptiest supply depot, until belts are laid.
- **No trucks for ammunition.** Trucks carry ore, food, iron, coal, steel, works goods and finished guns. Supply depots no longer fill each other.
- **No dial.** The supply depot only holds goods: its panel shows name, health, what it holds and the most it holds. No slider, no "First", no "minutes of fighting at the front".

**In ten lines**
1. Every round fired was dug, made, carried and handed over. Nothing appears.
2. The player places a dump, says how much to keep, and says who comes first. **People do the rest.** Never a click on a truck.
3. A unit that runs low shows one sign: an empty box. Crossed through, nobody can come, and one sentence says why.
4. **Plenty feels good too.** With a full dump behind them, machine guns fire long bursts and the guns stop counting.
5. Rifle rounds are light. **Shells are the weight.** A large attack is two goods wagons, and half of that is field shells.
6. You save up for an attack, and everybody can see the pile growing. It is a promise and a warning.
7. Full dumps blow up, after 10 to 20 seconds to run. **You can lay a charge and choose the moment, while they are looting it.**
8. Bugs would rather carry a dump home. One truck of rifle ammunition holds the copper for two psy towers.
9. Bugs supply themselves in a circle: swallow, throw, gather up again, and carry home more than they brought.
10. Later, a belt from your own press can run straight into a gun pit.

**What the user decided** ✔ *"Vehicle crews, armed vehicles sci fi tanks, shells, logistics, ammo creation and usage, resupply. These are all things that should be included as well."* And: build on what exists. Every change to something that existed is in **section 12.**

| | **For the user to decide** | I recommend |
|---|---|---|
| 1 | **What comes first:** the table below, the same in both files | Yes |
| 2 | Three actions, and one sign. Nothing else to watch | Yes |
| 3 | Full dumps blow up, **and you can use that as a trap** | Yes |
| 4 | Bugs carry our ammunition home and grow psy towers from the brass | Yes. Both sides in one picture |
| 5 | Squads told to hold fight on with bayonets when they run out | Yes |
| 6 | Vehicles need fuel to leave, and never run out in the field. From W3 | Yes |

**What is built when** *(one table, the same in both files. Nothing is deleted, only put in order)*

| | Vehicles | Supply |
|---|---|---|
| **W2** | **Ox and Mule.** Six parts that matter: track, engine, gun, eyes, hull, ammunition. Four people who get out. Climbing, glue, one kind of wreck. Escort and Fire from here | Honest boxes, saving and plenty, the one sign, shelves, pits of one kind, several dumps, Mules from the map's edge. **The Ox fills at the dump.** The bugs' fillings |
| **W2, if there is time** | Pannier | It serves the trench. A charge laid in a dump |
| **W3** | Badger, Litter, Hound, Plough, **Rail truck,** and the Thatch once the Mourner (Bomber bug) flies. The other parts, crews getting better together, stripping wrecks, the vehicle's card | The join to the factory, new recipes, fuel, a belt or rails into a gun pit, larders |
| **W4** | Vehicles ride on Flats | Trains, promises between colonies, pipelines |
| **LATER** | Bull, Span, fire fit, missile, taking a seat yourself, nets and cages, the bug player's *Take it.* After release: Hod, Ferry | Air, drones, orbit, brass, dry stores |
## 1. What was already here, and is kept
| Where | What exists | What was missing |
|---|---|---|
| `data/recipes.json` | Powder, casing, shot, and about a dozen finished kinds of ammunition, launcher rockets, flame fills and smoke tins among them | Two kinds of tank shell, small cannon belts, mines, the engineer's kit |
| COLONIES 3.3 | **One load is six magazines. One crate is ten loads. A hard night is three loads a soldier.** A press makes 10 crates a day | How a crate reaches the man |
| DESIGN 12, RAILWAYS 5 | Dumps, roads, Mules, the Pannier, stock you can see. **Promises,** days in hand, and the order *life, war, work, comfort* | Who decides what goes where. Promises to a dump |
| ARTILLERY 3 and 5 | 200 to 300 field shells a battle. Numbers at the guns and on the way. Ammunition roads as targets | The road itself |
| ENGINEERS, TACTICS H1 | A kit that runs out, the Plough as a store on wheels. Low squads stop and ask. Many small dumps. Bugs refilled by Porters (Basket bugs) | What the kit is made of. The rules |
| The code | Rounds counted one by one. A man from each squad fetches from a dump of 90 boxes, three magazines a man. Low is 0.3. In the factory, every item is in the books | One dump, never refilled. Rockets and gun shells never replaced. Bugs need nothing. No link between the two |

**Measured today** in the compiled battle, 300 people against 3,000 bugs, seven minutes, three seeds: 28,000 to 32,000 rounds (**16 to 18 crates, half a load a soldier**), six or seven crates in the busiest minute, about 93 rockets, 220 to 310 grenades. **The guns' shells were gone after five to six minutes, and then there was silence.** A man needed 36 to 83 seconds to fetch a box: too long in the worst minute, so there are shelves (section 5). Three loads a soldier stays the figure for **what to have ready,** until W2's longer battles are measured.
## 2. The chain
> **Ore and earth → powder and cases → the works → the store → the road → the dump → the carrier → the man or the gun → the hole in the ground**

| Step | What the player sees | What can go wrong | What that looks like |
|---|---|---|---|
| **1. Ground** | Drills, cutters, scrapers taking the top off the hills | The patch is worn out, or somebody lives there | A drill turning over bare stone. Torn earth with blue stones in it |
| **2. Powder** | Salt washed out of barrow earth, ground to nitre, mixed with charcoal and sulphur | **Nitre is the slow part,** the bottleneck by day ten | A mixer standing still beside a full charcoal belt |
| **3. Cases and bodies** | Presses punching copper cups and steel noses | Copper goes to wires instead | An empty lane on a two-lane belt |
| **4. The works** | One press, one kind. Heavy walls, light roof | Fire. A filling press with powder on its belt can go | A bang, a hole in the roof, buttresses still standing |
| **5. The store** | Crates stacked, shells upright in racks, behind banks | Full, so the press stops. Or empty | You see both from the gate |
| **6. The road** | Mules nose to tail, or the train | Cut, jammed, hunted | A queue that stops at one place. Crows |
| **7. The dump** | **Many small pits in a line, each with its own bank** | Fire, or bugs | Crackling for a few seconds, then the sky |
| **8. The carrier** | A bent figure with a box in front and a box behind | Shot first: bugs go for whoever others depend on | A box lying in the open, and a second man looking at it |
| **9. The man, the gun** | Magazines handed along the trench, shoulders slapped | Nobody came | Single shots. Then bayonets |
| **10. What is left** | Holes, dead ground, **a hill of brass** | Nobody sweeps up | Small bugs at dusk, picking up the shiny things |

**Early on it is the same chain with fewer links.** On day five: nitre beds in a garden, iron cases that jam, a handcart, one pit behind the trench. In the factory tests a colony left alone had made 4 to 8 crates by day ten. Twenty soldiers for one hard night need six.
## 3. The kinds
### 3.1 One size of box *(new)*
**Everything is packed so that two people can lift it, about 43 kg. One such box is one *space*.** A crate of rounds weighs that by ARMS_AND_ARMOUR, and so does a big shell. A Mule's 40 spaces weigh 1.7 tonnes.

| One space holds | | One space holds | | One space holds | |
|---|---|---|---|---|---|
| Service rounds | 1 crate (1,800) | Mortar bombs | 8 | Dressings | 50 |
| Field shell | 1 | Launcher rockets | 12 | Field rations | 30 |
| Tank shells, any kind | 2 | Grenades, smoke tins | 40 | Field works kit | 1 |
| Cannon belt (30 shells) | 1 | Heads for shells | 20 | Mines | 10 |
| Sower rockets | 2 | Flame fills | 4 | **Resin fuel, in a barrel** | **5** |

**A Great shell takes 5 spaces** (230 kg). A crate opens into **two boxes of 900 rounds,** 22 kg each. One box is one carrier's load, and it is today's battle box: ten people, three magazines each.
### 3.2 What an army fires
Recipes and times as in `data/recipes.json`. *A day* is **one basic machine, one day.** Better machines are two and four times as fast.

| Kind | Fired by | Made from | Where, stage | A day |
|---|---|---|---|---|
| **Service rounds** | Rifles, pistols, **and the machine gun,** belts filled from the same crate | 20 casing, 10 powder, 5 shot | Press, 1 | 10 crates |
| **Grenade** · **Smoke tin** | Everybody | 1 casing, 2 powder, 2 iron makes 2 · 1 tar, 1 powder, 1 casing makes 2 | Assembler, 1 · 2 | 80 · 100 |
| **Mortar bomb** · **Launcher rocket** | Pestle · Launcher | 2 steel, 4 powder, 1 casing makes 2 · 1 steel, 1 pipe, 4 powder, 1 casing makes 2 | Press, 2 | 100 · 80 |
| **Sower rocket** · **Flame fill** | Sower · Flame trooper | 2 steel, 2 pipe, 7 powder makes 2 · 2 tar, 1 spirit makes 4 | Press, 2 · Mixer, 2 | 80 · 240 |
| **Field shell** · **Great shell** | Drum · Stamp, Bull | 2 steel, 5 powder, 2 casing makes 2 · 6 steel, 20 powder, 4 casing | Press, 4 · 5 | 80 · 10 |
| **Smoke head, fire head** | Screwed on at the gun: Pestle, Drum, tank | As they are | Assembler, 2 | 100 |
| **Tank shell,** which crews call *Pierce* | Ox | 2 heavy steel, 6 powder, 2 casing makes 2 | Press, 5 | 60 |
| **Burst shell** *(new)* | Rail truck, Ox | 2 steel, 5 powder, 2 casing makes 2 | Press, 2 | 80 |
| **Scatter shell** *(new)* | Rail truck, Ox | 1 steel, 12 shot, 4 powder, 2 casing makes 2 | Press, 2 | 80 |
| **Cannon belt** *(new)*, 30 small shells | Badger, Thatch | 2 steel, 8 powder, 6 casing | Press, 3 | 20 |
| **Mine** *(new; ENGINEERS.md has mines, and nothing makes them)* | Both kinds of engineer | 1 iron, 3 powder, 1 casing makes 2 | Press, 2 | 150 |
| **Demolition charge** | Engineers, Wren, **dumps (section 6)** | As it is | Assembler, 3 | 50 |
| **Tender shell, lift charge, deep charge** | Orbit, the Deep Bore | As they are | 5 and 6 | |

**A tank's three shells each have one verb, and the crew chooses.** **Pierce goes through** one great body, and whoever stands behind it. **Burst throws up** bugs behind a bank, in a hole or in a house, and takes the smoke and fire heads: three kill a Shield bug, and a Truck bug hardly notices. **Scatter sweeps** a crowd inside 80 m. *Pierce* needs heavy ore, so it comes late. Burst and Scatter come with the study **Field rails,** and **the Rail truck fires them from about day 15 to 20.**
### 3.3 What else it eats
| Kind | Use | Where, stage |
|---|---|---|
| **Bread,** then **smoked fish,** then **field rations** | Two a person a day, as now. Until rations, the kitchen cart brings bread and fish | Oven 1 and 2, Assembler 3 |
| **Dressings,** later **injectors** | One for every wound treated. None: the medic can only slow the bleeding | Assembler 1 and 3 |
| **Field works kit** *(new)* | **The squad engineer's kit.** One full kit, about one good position. 4 trench sets, 4 iron, 2 linen, 4 nails. *He uses the sets as wire posts, steps and boards. Timbering a trench stays with Engineers* | Assembler, 2. 60 a day |
| **Trench sets, tools, piles, repair kits** | Engineers and crews, as now | As now |
| **Coal,** then **resin fuel** *(W3)* | Vehicles. Taken once from the store when one goes out, never in a fight. No gauge to watch (VEHICLES.md 8) | Dug, or Still 3 |

Water comes with the food. **Nothing uses these in supply yet, and they stay:** *dry store* (powder in the wet, LATER), *crate* (drops from orbit), *tonic*, *hauling drone* (LATER), *barrel* (now carries fuel, and goes back empty), *fire pump* (now for dumps and works too).
### 3.4 The sums
Basic machines, whole ones, with everything behind them down to the ground, no credit for by-products, power not counted. Worked out from today's `recipes.json` and the five new recipes.

| What | Uses | Spaces |
|---|---|---|
| **A squad, one hard fight** | 3 loads each, which is 3 crates or six boxes. 20 grenades, 4 rockets, 6 dressings | 4 |
| **An Ox, one load** | 40 shells: 20 Pierce, 10 Burst, 10 Scatter. 3 crates, 20 fuel. **About two loads in a 15-minute battle** | 27 |
| **A barrage** (one Full) | 36 field shells. **Most of a Mule, gone in 50 seconds.** Half a day of one press | 36 |
| **A garrison of 100, a quiet day** | 2 crates, 200 rations, a few dressings, 4 works kits | 13 |
| **A garrison of 100, one hard night** | 30 crates, 60 mortar bombs, 60 grenades, 60 dressings, 200 rations | 47 |
| **That garrison's guns, one lively battle** | 250 field shells, 48 Sower rockets, 20 heads | **275: seven Mules** |
| **A large attack:** 300 people, 6 Drums, 2 Sowers, **3 Oxen, 3 Badgers, 1 Thatch, 1 Litter, 1 Pannier, 3 Mules** | 108 crates (90 for the people, 18 for vehicles) · 500 field shells · **240 tank shells** (120 Pierce, 60 Burst, 60 Scatter) · 240 mortar bombs · 96 Sower rockets · 100 launcher rockets · 300 grenades · **39 cannon belts** · 60 flame fills · 60 mines · 300 dressings · 600 rations · 30 works kits · 150 fuel | **970: two goods wagons,** or 25 Mules |

**How many works,** extractors, machines and the presses among them: **one garrison without guns,** a hard night every third day: 6, 22, 7. **With its guns,** which fight every fourth day: 7, 29, 10. **A war** of three garrisons, with guns, three Oxen fighting every fourth day, food, dressings and fuel: 23, **98,** 21. **One large attack made in one day:** 49, 199, 41.
- A war of three garrisons takes **about a third of the year-three factory.** An attack fires **two and a half days** of everything that war's works make.
- **A tank is cheap beside what it shoots.** One armed Ox is 183 machine minutes, and one load of its shells 158. A large attack's ammunition and stores cost as much as about **40 Oxen.** Losing one is a crew and 39 heavy ore, not a disaster for the works.
## 4. How it is spent
Squads and crews do all of this by themselves.

| Their dump, or what they carry | What they do | What you see and hear |
|---|---|---|
| **Plenty** *(new)*: the dump is set to *an attack* and at least three quarters full | **Machine guns fire bursts of 16, not 8,** so covering fire is stronger. Squads take four grenades each, not two. **The guns may spend the third they always keep back,** and one Full may follow another. Lasts until the dump is half empty | **A whole line firing freely.** Louder than one that counts. People grinning |
| **More than half left** | Shoot as now | |
| **Half to 0.3** | Machine guns fire short bursts. Rifles leave far targets to the guns | The sound thins out |
| **Below 0.3: low** *(today's number)* | **Single shots at things worth it.** The squad stops advancing, calls, and somebody goes. **The sign appears** | One shot, a pause, one shot |
| **Below 0.12** *(today's number for leaving an outpost)* | Nobody shoots past 40 m. Outposts come in | Silence until they are close. It is frightening |
| **None** | Bayonets. One told to hold stays, and dies there, or is relieved. *Nobody has to order that* | No muzzle flashes along one stretch |

**Plenty is no magic bonus.** The same guns and people, with enough. It burns rounds about twice as fast, and waste is the human pleasure.
**Sharing.** Magazines are pooled in the squad within a few steps. A quiet squad gives its neighbour half of what it has over two a man. **The dead.** In a lull the nearest man takes magazines and grenades from a dead friend: three seconds, crouched. The number on the man's card goes up. His name stays. The suit goes back on the empty cart.
**Refusing a hopeless shot.** Before each shot he asks: chance to hit, times chance to go through *that* plate, times harm. If nearly nothing, he waits for the side, the hinge or the crack, shifts, or leaves it to the launcher. **The less he has, the more a shot must be worth.** Except when it is about to kill somebody, when he was ordered to keep its head down, or when he is frightened enough. *Today about one hit in three bounces. This is where those rounds come back.*
**Guns and tanks.** The commander's third, kept back for the Hold, stays (ARTILLERY 7), unless there is plenty. **An Ox shows the sign at 12 shells** (0.3 of its load), then fires only at what threatens it or its squad, leaves at 5 at the latest, fills up, **and goes back to its order by itself** (VEHICLES.md 7). No Pierce at a crowd, no Scatter at a shield.
**What stops:** no rounds, no covering fire, so nobody moves. No shells, no Walk, so the attack waits. No works kit, only scrapes. No dressings, more graves. No rations for two days: slower, and nerve falls. **Every one of these is a reason to look back along the road.**

**The one sign: an empty box in outline over the unit.** The same for a squad, a gun and a tank, and only when they are low. **Standing still:** somebody is on the way, do nothing. **Crossed through:** nobody can come. Click, and one sentence says why: *road cut at the stream · dump empty · carriers pinned, waiting for dark · no way back for a tank.* It never shows because of a percentage alone. Squads beside each other share one, so there are never twenty.
## 5. Resupply
| From | To | Carried by | How far |
|---|---|---|---|
| Works and stores | **Railhead or colony store** | Train, 500 spaces a wagon. Or belts, on your own ground | Kilometres, by promise |
| Store | **Dump,** and straight to the gun pits | **Mules,** 40 spaces, a driver and a mate. Handcarts before that | 1 to 5 km, by promise |
| Dump | **Shelf, vehicle** | The squads' bearers. The **Pannier,** when there is one | A few hundred metres |
| Shelf, Pannier or dump | **The man** | The squad's **ammunition bearer.** If he is dead, whoever is free | **The last hundred metres, always somebody's legs** |

**A dump** is a line of small pits, 20 m apart, each with a bank round it and one sort of thing in it. **A whole pit holds one Mule load, 40 spaces. Fuel and stores have half pits, 20.** You know the sort by its shape: low crates (**rounds,** grenades, rockets, belts, fills, mines), upright **shells,** round drums of **fuel,** stacked tins (**stores:** food, dressings, works kits). An empty pit is a hole with a puddle in it. Twelve pits is the most.
**Guns keep their own.** Beside its 34 in the racks, each gun has **a shell pit of 40 behind it.** So six Drums have 444 shells on the spot, more than a lively battle, and the dump behind the trench stays small.
**A shelf** *(new)* is cut into the back wall of a trench and holds four boxes. **Any squad that holds in a trench makes and fills its own,** with its engineer. So the walk in the worst minute is 10 or 20 metres, not 120. *Your decision is to hold early enough for it to be ready.*
**The Pannier** stops in dead ground behind the line with its shutters up: 30 spaces, serving squads within 60 m and tanks that back up to it. Half empty, it goes for more by the safest road, when no squad near it is low. **Two never go at once from one stretch.** Until it is built, the Ox and the bearers go to the dump.
**Mules.** Loading or unloading 40 boxes takes a minute with a dump party of eight, and four minutes with only driver and mate. Over 3 km a Mule makes about three trips a day, so 115 spaces. A garrison and its guns need two. **An attack's 25 loads take three Mules about three days,** and the dump says so: *ready in 3 days with 3 Mules.*

**Under fire**
- The bearer takes the trench, not the straight line. If it is blocked he waits for a lull, smoke or the guns. If his squad is below 0.12 he goes anyway. Pinned, he crawls and drags the box. If he falls, the box stays, and somebody usually tries.
- Two carriers are lost on one stretch: the squad stops sending, and the sign is crossed through. Nobody feeds people into a known gun. *The commander can order it. The computer's human commander sometimes does.*

| The other ways in | Good for | Price | When |
|---|---|---|---|
| **Belt or rails into a gun pit** *(new, optional, never needed)*. COLONIES 7 already says *a belt can feed a gun pit.* A belt or Light track with an arm into the racks or a shelf, on ground you hold | No driver, no Mule, shells arriving while you fire. **One basic press makes a field shell every 30 seconds: one Drum, firing for ever.** Six firing hard still need a pile | Bugs lift the pieces, one cut stops it, and the whole country sees where it ends | W3 |
| **Rail** · **Air:** the Lifter Mach 1, 60 spaces | Anything you need a lot of · a cut-off garrison, medicine | Track, and everybody knows where it ends · fuel, a pad, a loud landing | W4 · LATER |
| **Hauling drone,** 1 space · **Orbit:** the Resupply call, 12 loads as now | A shelf nobody can reach · the worst moment | Four rare materials, nets stop it · within 4 km of a mast, sent up in lift charges first, crushes what it lands on | LATER |
### What a player does
| | Action | Left alone |
|---|---|---|
| **1** | **Place a dump.** Build bar, Dump, click behind the line. One click draws four pits: rounds, shells, stores, and fuel once you have any. Engineers dig them. A ring shows how far it would hurt people if it went | The first Picket comes with a small one |
| **2** | **Say how much.** One dial with three marks: ***a night · three nights · an attack.*** The kinds, trucks **and pits** are worked out from who is there. **The extra pits draw themselves as outlines, and Engineers dig them.** Past twelve it says *needs one more dump,* and offers a place | *A night* |
| **3** | **Say who comes first.** Select any squad, gun or tank, press *First.* One at a time. It fades after the fight | Whoever is attacked and low. Then guns with an order. Then everybody |

**The three marks, worked through for four squads, two Oxen and six Drums** *(44 people. Shells for the Drums go to their own pits)*

| | Rounds | Tank shells | Fuel | Stores | **Pits at the dump** | Pits at the guns |
|---|---|---|---|---|---|---|
| **A night:** 3 loads each, 1 tank load each | 21 | 40 | 8 | 8 | **4. One click** (77 spaces) | 6, one a gun |
| **Three nights** | 64 | 120 | 24 | 22 | **9** (230) | 6. Guns have a lively night about one in four |
| **An attack:** a night stays here, and everybody goes with 3 loads and two tank loads | 48 | 120 | 16 | 15 | **7** (199) | 12, filled to 500 shells with the racks |

**A large attack of 300 people** has 578 of its 970 spaces at the guns. The other 392 are 13 pits. **So an attack is shared over all the dumps on that stretch,** which is what you want anyway: two small ones beat one large.
- **Fuel and the fourth pit start in W3.** Until then the dial leaves them out.
- A dump **is** a promise (RAILWAYS 5): *Keep a night at the ridge dump. War.* If it can't be kept, it says why. **Nights in hand: 1½.**
- *For those who like it:* set any kind by hand, name the road, give a dump its own Mules, run ammunition trains by timetable. Never needed. **Never:** clicking a truck to load it, dragging boxes to squads, buying ammunition, a menu in mid-fight.
- **Going back, nothing travels empty.** Wounded first. Then our dead. Then suits to be made good. The truck that brought the shells takes the stretchers home.
## 6. What can go wrong, and what you can do with it
**Full dumps explode.** The size comes from what is really in the pit, by today's blast rule.

- **40 crates of rounds** crackle and spit for a minute. A fire, not a bomb. It hurts within 8 m.
- **Shells** smoke for 10 to 20 seconds. **People run.** Then single bangs, then all of it. 20 field shells tear apart within 12 m and hurt in the open within 37. **40: 15 and 47 m,** and a hole about 5 m across stays for ever.
- **Fuel** burns for minutes, and runs downhill.

Pits 20 m apart with banks **don't set each other off.** Without banks, about one time in three they do. An Engineer team or a fire pump in reach can save it during the warning. **The same rule for what bugs set alight and what we hit ourselves.**

**The trap** *(new)*. Bugs come to a rich, loosely guarded dump. So let them.
- Engineers or a squad engineer lay a **Demolition charge** in a shell pit beforehand, with a wire to somebody who can see it, up to 150 m off. Select the dump: *charged.*
- **You choose the moment.** They are inside, arms full. Hold the key one second, as for fire on your own. *Accepted.* It goes at once, with no warning for them or for anybody of yours still there. A pit of rounds only burns, so it is the shells that do it.
- **The price:** your own shells, and a hole for ever. **Bugs learn after the second time:** they send a few first, look for the wire, and wait.
- The same for a locked tank (VEHICLES.md 5). **Burn it** stays for a dump that will be lost anyway: people run, and it goes. The computer's humans always do.

| Danger | How it begins | Answer |
|---|---|---|
| **The road is cut** | Claws (Nail bugs) across it: wheels stop dead. A fallen bridge. Resin in a ford | **Two ways round.** Draw a second road, and Mules use the open one |
| **Carriers are hunted** | They let riflemen walk over, and open under the bearer | Order a squad or a Hound to *guard this road.* Change the hour |
| **They close the road to the guns** | A household goes round, as in ARTILLERY 5 | Shells in the pits before the fight. Watch the gap |
| **They walk into the dump** | At night, quietly, Porters behind shields | Wire, a machine gun nest, a lamp, a Picket. Or the trap |
| **One big beautiful dump** | You made it easy | Spread it out |

**What ours is worth to them.** They don't want to blow up a dump. **They want to take it home.** Nothing we carry is rubbish to them, because most of it was theirs.

| Ours | Is, to them | So |
|---|---|---|
| **Powder** · **Brass cases** | **Salt,** from the salt in their ground · **Copper,** which carries the hive link | Gardens · Combs (psy towers) and Beadles (Psybugs) |
| **Steel, shells, plate** · **Food, sugar, fish** | Iron slabs · Sap, nearly | Shields · Eaten on the spot by the hungry |
| **Fuel, tar, flame fills** | What a Cask (Fuel bug) and a Crucible (Oven bug) drink | **The only thing of ours they can throw back at us** |
| **Linen, rope, timber** · **Rubber, glass, ledger boards** | Weavers' work, props · Nothing yet | · Left in a tidy pile |
| **Carriers, drivers, crews, alive or dead** | Memory. A truck crew knows the roads | A lesson (RESEARCH 4) |

**One pit of 40 crates, taken whole, is 133 copper, 150 salt and 67 iron.** A Comb costs 60 copper. **So one truck of rifle ammunition is two psy towers.** They can lift it in one visit: half of a household's Blade bugs carry, and so do the Porters. They never fire our guns. They take them apart, gently, a long way from the young. **A burning dump is a loss to them:** Censers (Glue bugs) have been seen smothering one with resin. Our men thought it was an attack.
**Brass on the ground,** *LATER, and only if it balances.* Thirty crates leave 100 copper in the mud. Small bugs pick up perhaps three in ten. **So the more we shoot, the further they can hear each other.** Squads can be told to pick it up in quiet hours. The Registry has no form for it.
## 7. What it does to a town
Nobody says any of this. It is in what stands where.
- **Day ten.** One press among forty machines. It makes a crate, and somebody is proud of it. **The first bad night.** Three presses. The study works stands empty for two days, because cogs went to the gunsmiths. Nobody stopped it. It just has nothing on its belt.
- **Year two.** The new hall is a filling hall. The bakery's yard holds racks. The road to the dump is the widest in the town, and it goes straight through where the garden was. Brass cases stand on window sills with flowers in them.
- **Year three.** Belts that fed houses feed presses. Chimneys in ranks, as fine as any cathedral. The evening bell is the shift bell. The hills behind are bare to the stone, and the tree line has moved back out of sight.
- **The ground under it.** A three-garrison war takes powder enough for **two scrapers of barrow earth a day, for ever.** One alone leaves a district almost without bugs in a hundred days. With it go 1,000 timber and 900 copper ore a day. **One large attack is powder from 2,300 barrow earth,** which held the shell of about 430 Blade bugs. We fire their ancestors at them.
- **The people.** For 300 soldiers, about 60 others mind machines, drive and pass boxes. The call-up takes riflemen out of the mills, and the mills make what riflemen fire.
- **The page keeps its manners.** *Made today: bread 1,200, shells 188.* Same size of letters. *Ground cleared: 2.4 hectares,* with a tick. *Soil fatigue, east side.*

**The player did it one sensible step at a time,** and each step saved somebody he knew. Show it by leaving the town standing there when the camera comes home. It must also be **fun:** the moment a train of shells rolls in while the guns are down to two each should be one of the best in the game.
## 8. The bugs' supply
**Ours is a line that ends in a hole. Theirs is a circle that should come back heavier.** It keeps what BUG_INDUSTRY, BUG_FACTORY and ARTILLERY say.
- **Food.** They swallow it before they leave. Two days in the body, and you see it: they go out round. A household of 125 eats about 85 sap a day. A long Comb road therefore has a **larder pit** every 6 km, two days' walk, under one of its towers *(new, W3)*. Porters fill it beforehand. **No larder, no great attack from that side.**
- **Weapons** are filled like bellies. Porters (8 each) and Casks (24) come to a battery in its hollow loaded, and go away empty or with somebody hurt.
- **Afterwards:** nine claws in ten, most of the resin, their dead, our dead, our boxes. **The walk home is the delivery.**

**What each is filled with is in the [builder's sheet](VEHICLES_SUPPLY_BUILD.md) 2.** In short: claws for the Paling (Nail bug), water or resin for the Stoup (Flood bug), water and salt for the Vigil (Gas bug), salt and copper for the Engraver (Acid bug), ore and coal for the Crucible (Oven bug), which is cold in a minute if nobody feeds her, sap for the Censer (Glue bug), **who now has 12 sprays and not endless ones.** A Stoup must lie within about 60 m of water by my sum, so its place can be guessed from a map. Blades and shields don't run out.

| | We starve them | They starve us |
|---|---|---|
| **By** | Shooting Porters and Casks. Burning larders, gardens and their dead. Bringing down the Comb their road runs under. Draining the Stoup's water | Hedges on the road, hunting bearers, taking dumps, sitting on the copper, a tunnel under the store |
| **First sign** | Batteries slower. Porters trotting, not walking. Bugs eating grass on the march | Single shots. The artillery tag at zero. Crossed boxes |
| **Then** | Thin bellies with the light through them. The glow goes out of a Crucible and it is led away. **Attacks get smaller, then stop, then come all at once, because they are hungry** | Guns in a ring of empty racks with the crew sitting on the trails. Men cutting up sandbags for dressings |
| **Last** | They eat their own dead only if wild. Linked, they carry somebody home and go without | Bayonets, and a white-painted box somebody kept for the last day |

Starving them works. The larder was a garden, and nothing grows there now. It is also how the whole country starts walking towards you.
## 9. The computer players
Both use the same trucks, boxes and Porters as a person would, know only what they have seen, give their reason in one line, and are meant to be fooled.

| | Human commander | Hive |
|---|---|---|
| **Keeps fed by** | A dump for every stretch of line, *a night* each, a shelf for every squad that holds. Two roads where it can. Moves a dump up when the line has moved 300 m and been quiet ten minutes | Larders along the Comb road before any walk. Porters in step with fighters, shields first. A spare Cask |
| **Won't attack until** | The dumps of that stretch together hold *an attack.* **Unless the hour has come.** Then it goes on what it has | The sum is above zero with the walk home counted, and the road is fed both ways |
| **Stops when** | Front squads under 0.3 with nothing arriving: dig, wait, shell | Loads are full, or bellies are at the number for getting home |
| **Orders ahead** | What it fired in three days, plus the plan. Presses before houses | What came home |
| **Its fault** | **Notices low shells before low people.** Builds one splendid dump where the map says the middle is. Sends the third carrier | Can't leave a full store alone, so it can be baited and blown up, twice |
- **How the hive picks.** Every box, truck and bearer a linked bug sees goes on the board with its place and hour. A road used at one time three days running is *known.* It asks: *can we take it, or only close it?* **It takes when it can, closes when it must, and burns never.** One household at a time on one road, never the same place twice running.
- **How the human picks.** Watch posts, balloons and patrols count loaded bugs going in and empty ones coming out. Where the lines meet there is something worth shelling. It shoots feeders first, and larders with fire heads. It never asks what was in the basket.
- **Guarding.** One human squad in ten on roads and dumps, two in ten for a day after a loss. The hive puts its strongest with the carriers on the way *home.*
## 10. For the film: one shell, 28 seconds
Every step is real. One shell is given a number in the log, from ore to hole, and **the camera follows that one.** It takes about three game days, so it is cut: a short film of its own, or a thread through FILM.md's first two minutes (which stay live, 1x).
**0 to 3 s** a scraper takes the side off a green hill, and a blue stone rolls down · **3 to 7** white salt on a belt, then a grey stream into a mixer, and nobody near it smokes · **7 to 10** the furnace hall, orange steel hammered into a nose, and the hall is beautiful · **10 to 12** the press comes down, **a shell,** and somebody chalks a number on it · **12 to 15** racked upright with forty others, the wagon door shuts · **15 to 18** the train across wide country, green on the far side of the fence, grey on ours · **18 to 20** a Mule in ruts, past a truck coming back with stretchers · **20 to 23** **hand to hand to hand** up the last bank, the chalk number past the camera, breech, shut · **23 to 24** six thuds · **24 to 26** nothing, wind, grass · **26 to 28 twelve at once.** When the smoke slides off there are holes, and one of them has a blue stone in it. *The last stone is luck. If there isn't one in that hole, we don't put it there.*
## 11. Rules for builders, numbers, build order, tests
[VEHICLES_SUPPLY_BUILD.md](VEHICLES_SUPPLY_BUILD.md), for both documents. Numbers ready to copy: [drafts/supply.json](drafts/supply.json), [drafts/vehicles.json](drafts/vehicles.json).
**The user's check, after W2:** *did I ever have to think about ammunition when nothing was wrong? When something was wrong, did I know what and where within five seconds? Did a full dump feel good?* No, yes, yes.
## 12. What I had to change, and why
Everything else is kept or added to. The version before this one is in `docs/old/SUPPLY_before_joining.md`.

| What it was | What it is now | Why it had to change |
|---|---|---|
| **Battle code:** a box gives three magazines to everybody, two belts to the gunner, a grenade each, whatever is in it | 900 rounds, handed out until empty. Belts come out of the 900. Grenades are their own box | It hands out up to 1,300 rounds and 11 grenades. If everything fired was made, a box can't hold more than was put in |
| **Battle code:** no limit on magazines in pouches | Six spare. Three belts for gunner and bearer together, today's starting number | A gunner could end up with a thousand rounds on him |
| **Battle code:** the dump is one point and one number | Several pits, each one sort. 90 boxes still make about one pit | One number can't hold rounds *and* shells, be half destroyed, or be refilled in parts |
| **Battle code:** a Censer sprays for ever | 12 sprays, then a Porter | ARTILLERY and TACTICS say bug weapons run dry. Both can't be true |
| **RAILWAYS 3 and 6:** a wagon holds 500 *items*, a Mule 40 | The same 500 and 40, as **spaces.** Steel, ore and bulk stay one to a space | 40 dressings would fill a truck |
| **`weapons.json`:** machine gun 12.7 mm | The rifle's crate, from belts. Damage and penetration stay | No recipe makes a 12.7 mm round. ARMS_AND_ARMOUR found it first and says about 8 mm |

**What was corrected since this morning's first version** (fuel, tanks in an attack, pits, Mules and more): [builder's sheet](VEHICLES_SUPPLY_BUILD.md), section 3.
**Not changed, only made plain:** fuel isn't tracked in the field (DESIGN 18). *Supply* as a single number (DESIGN 12.1) is for stand-alone modes. The vehicle questions that stood in section 13 are all answered in VEHICLES.md 8.
**Findings I followed only in part:** bullets and powder stay in one rounds pit, not a pit for each item, because fifteen kinds of pit would be a chore. *Plenty* starts as four plain effects, with no number on screen.
## 13. Names, and where the numbers come from
**No new proper names.** Burst shell, scatter shell, cannon belt, mine, field works kit, shelf, space, larder pit and trap are plain words, so there was nothing to search for. `[LINE SLOTS]`: when a box arrives · when the last one is opened · what is chalked on shells · the poster in the filling hall.
**Measured:** section 1, the compiled battle of W1, seeds 1 to 3, on 4 December. **Worked out:** 3.4, by a small script over today's `data/recipes.json` with the new recipes. The war's daily goal: 38 crates, 60 bombs, 60 grenades, 20 rockets, 188 field shells, 36 Sower rockets, 15 heads, 60 tank shells, 10 belts, 15 mines, 12 works kits, 69 dressings, 600 rations, 110 fuel. **Read in the code:** boxes, dump, blast, carriers (`BattleSim.*.cs`), the books (`Ledger.cs`), the join (`World.cs`). **Guessed:** everything else, above all how fast *plenty* burns, how much of an attack each kind takes, and how many carriers it is right to lose.
**What must change in other files:** one list for both documents, at the end of the [builder's sheet](VEHICLES_SUPPLY_BUILD.md).
