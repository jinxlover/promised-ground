# SUPPLY: from the ground to the gun

4 December 2026. Ammunition, and everything else a fighting army eats.
✔ is the user's decision. **Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played. *(new)* marks what this file adds. *LATER* means kept, but not in the first version.

**What the user asked for** ✔
- *"Vehicle crews, armed vehicles sci fi tanks, shells, logistics, ammo creation and usage, resupply. These are all things that should be included as well."*
- *"If some exist already its probably being worked on add into what you've done don't totally overwrite unless absolutely necessary and if so explain why."* Every change to something that existed is in **section 12.**

Vehicles belong to VEHICLES.md. What I need from it is in section 13.

**The whole file in six lines**
1. Every round fired was dug, made, carried and handed over. Nothing appears.
2. The player places a dump, says how much to keep, and says who comes first. **People do the rest.**
3. A unit that is running low shows one sign: an empty box. There is nothing else to watch.
4. Rifle rounds are light and easy. **Shells are the weight.** A large attack is two goods wagons, and half of that is field shells.
5. Full dumps blow up. Bugs would much rather carry them home. One truck of rifle ammunition holds the copper for two psy towers.
6. Bugs supply themselves the other way round: they swallow it, gather it up again, and carry home more than they brought.

## 1. What was already here, and is kept

| Where | What exists | What was missing |
|---|---|---|
| `data/recipes.json` | Powder, casing, shot, and about a dozen finished kinds of ammunition. This morning's work added launcher rockets, flame fills and smoke tins | Two kinds of tank shell, small cannon belts, mines, the engineer's kit |
| COLONIES 3.3 | **One load is six magazines. One crate is ten loads. A hard night is three loads a soldier.** A press makes 10 crates a day | How a crate reaches the man |
| DESIGN 12 | Dumps, roads, Mules, the Pannier, the base that shows its stock and can run dry. Pickets fed by runners | Who decides what goes where |
| RAILWAYS 5 | **Promises,** days in hand, and the order *life, war, work, comfort* | Promises to a dump, not only to a colony |
| ARTILLERY 3 and 5 | 200 to 300 field shells a battle. Numbers at the guns and on the way. Ammunition roads as targets | The road itself |
| ENGINEERS | A kit that runs out. The Plough as a store on wheels | What the kit is made of |
| TACTICS H1 | Low squads stop and ask. Many small dumps. Bugs refilled by Porters (Basket bugs) | The rules |
| The battle code | Rounds counted one by one. Each squad sends a man to a dump of 90 boxes. A box gives three magazines a man. Low is 0.3 | One dump only, and nothing ever refills it. Launcher rockets and gun shells are never replaced. Bugs need nothing |
| The factory code | Every item in the books, from ground to use. Rounds made from dug ore. An armoury | No link to the battle |

**Measured today.** I ran the compiled battle (no changes, no building): 300 people against 3,000 bugs, seven minutes, three seeds.

| | Seeds 1, 2, 3 | Means |
|---|---|---|
| Rounds fired | 32,300 · 29,500 · 27,800 | **16 to 18 crates.** About half a load a soldier |
| Busiest minute | About 11,000 to 12,000 rounds | Six or seven crates a minute at the worst |
| Rockets, grenades | About 93 · 220 to 310 | |
| The guns' shells | **All gone after five to six minutes** | And then silence for the rest of the battle |
| From a man leaving for a box to handing it out | 36 to 83 seconds, usually over a minute | Too long in the worst minute. So: shelves in the trench (section 5) |

So three loads a soldier is a good figure for **what to have ready.** It isn't what today's battle fires, because today's battle is short and its soldiers shoot very well. Keep it until W2's longer battles are measured again.

## 2. The chain

> **Ore and earth → powder and cases → the works → the store → the road → the dump → the carrier → the man or the gun → the hole in the ground**

| Step | What the player sees | What can go wrong | What that looks like |
|---|---|---|---|
| **1. Ground** | Drills, cutters, and scrapers taking the top off the hills | The patch is worn out, or somebody lives there | A drill turning over bare stone. Torn earth with blue stones in it |
| **2. Powder** | Salt washed out of barrow earth, ground to nitre, mixed with charcoal and sulphur | **Nitre is the slow part.** The factory test found the same: it is the bottleneck by day ten | A mixer standing still beside a full charcoal belt |
| **3. Cases and bodies** | Presses punching copper cups and steel noses | Copper goes to wires instead | An empty lane on a two-lane belt |
| **4. The works** | One press, one kind. Heavy walls, light roof | Fire. A filling press with powder on its belt can go | A bang, a hole in the roof, buttresses still standing |
| **5. The store** | Crates stacked, shells upright in racks, behind banks | Full, so the press stops. Or empty | You can see both from the gate |
| **6. The road** | Mules (trucks) nose to tail, or the train | Cut, jammed, hunted | A queue that stops at one place. Crows |
| **7. The dump** | **Many small pits in a line, each with its own bank** | Fire, or bugs | Crackling for a few seconds, then the sky |
| **8. The carrier** | A bent figure with a box in front and a box behind. Or the Pannier with its shutters up | Shot first, because bugs go for whoever others depend on | A box lying in the open, and a second man looking at it |
| **9. The man, the gun** | A man handing out magazines along the trench, slapping shoulders | Nobody came | Single shots. Then bayonets |
| **10. What is left** | Holes, dead ground, **a hill of brass** | Nobody sweeps up | Small bugs at dusk, picking up the shiny things (section 6) |

**Early on it is the same chain with fewer links.** On day five it is nitre beds in a garden, iron cases that jam, a handcart, and one pit behind the trench. In the factory tests a colony left alone had made 4 to 8 crates by day ten. Twenty soldiers for one hard night need six.

## 3. The kinds

### 3.1 One size of box *(new)*
**Everything is packed so that two people can lift it. One such box is one *space*.** It was already nearly true: a crate of rounds works out at about 43 kg by the weights in ARMS_AND_ARMOUR, and a big shell weighs about the same. A Mule's 40 items then weigh 1.7 tonnes, which is a truck.

| One space holds | | One space holds | |
|---|---|---|---|
| Service rounds | 1 crate (1,800 rounds) | Dressings | 50 |
| Field shell | 1 | Field rations | 30 |
| Tank shells, any kind | 2 | Flame fills | 4 |
| Sower rockets | 2 | Field works kit | 1 |
| Mortar bombs | 8 | Mines | 10 |
| Launcher rockets | 12 | Heads for shells | 20 |
| Grenades, smoke tins | 40 | Resin fuel | 50, in a barrel |

A crate opens into **two boxes of 900 rounds,** about 22 kg each. One box is one carrier's load, and it is today's battle box: ten people, three magazines each.

### 3.2 What an army fires
Recipes, machines and times are as they stand in `data/recipes.json`. **One basic machine, one day.** Better machines are two and four times as fast.

| Kind | Fired by | Made from | Where, stage | A day |
|---|---|---|---|---|
| **Service rounds** | Rifles, pistols, **and the machine gun,** whose belts are filled from the same crate in quiet hours | 20 casing, 10 powder, 5 shot | Press, 1 | 10 crates |
| **Grenade** | Everybody | 1 casing, 2 powder, 2 iron makes 2 | Assembler, 1 | 80 |
| **Smoke tin** | Everybody | 1 tar, 1 powder, 1 casing makes 2 | Assembler, 2 | 100 |
| **Mortar bomb** | Pestle | 2 steel, 4 powder, 1 casing makes 2 | Press, 2 | 100 |
| **Launcher rocket** | Launcher | 1 steel, 1 pipe, 4 powder, 1 casing makes 2 | Press, 2 | 80 |
| **Sower rocket** | Sower | 2 steel, 2 pipe, 7 powder makes 2 | Press, 2 | 80 |
| **Flame fill** | Flame trooper, 1 fill a bottle | 2 tar, 1 spirit makes 4 | Mixer, 2 | 240 |
| **Field shell** | Drum | 2 steel, 5 powder, 2 casing makes 2 | Press, 4 | 80 |
| **Smoke head, fire head** | Screwed on at the gun: Pestle, Drum, tank | As they are | Assembler, 2 | 100 |
| **Great shell** | Stamp | 6 steel, 20 powder, 4 casing | Press, 5 | 10 |
| **Tank shell,** which crews call *Pierce* | Tanks | 2 heavy steel, 6 powder, 2 casing makes 2 | Press, 5 | 60 |
| **Burst shell** *(new)* | Tanks | 2 steel, 5 powder, 2 casing makes 2 | Press, 3 | 80 |
| **Scatter shell** *(new)* | Tanks | 1 steel, 12 shot, 4 powder, 2 casing makes 2 | Press, 3 | 80 |
| **Cannon belt** *(new)*, 30 small shells | The Badger's small turret gun | 2 steel, 8 powder, 6 casing | Press, 3 | 20 |
| **Mine** *(new)*. ENGINEERS.md has mines, and nothing makes them | Squad engineers, Engineers | 1 iron, 3 powder, 1 casing makes 2 | Press, 2 | 150 |
| **Demolition charge** | Engineers, the Wren drone | As it is | Assembler, 3 | 50 |
| **Tender shell, lift charge, deep charge** | Orbit, the Deep Bore | As they are | 5 and 6 | |

**A tank's three shells each have one verb.**

| Shell | Verb | For | Useless against |
|---|---|---|---|
| **Pierce** | Goes through | One great body: Bier (Truck bug), Verger (Hill bug), a thick shield from the front | A crowd. It kills the ones standing in a line |
| **Burst** | Throws up | Bugs behind a bank, in a hole, in a house. Takes the smoke and fire heads | Thick shell |
| **Scatter** | Sweeps | A crowd inside about 80 m, when the infantry has run out of time | Anything further, or anything with a shield |

The crew chooses. *Pierce* needs heavy ore, so it comes late. **Burst and Scatter need only what the first railway brings,** so an early armed vehicle has something to fire.

### 3.3 What else it eats

| Kind | Use | Where, stage |
|---|---|---|
| **Bread,** then **smoked fish,** then **field rations** | Two a person a day, as now. Field rations need salt, so they need crude. Until then the kitchen cart brings bread and fish | Oven 1 and 2, Assembler 3 |
| **Dressings,** later **injectors** | One for every wound treated. No dressing: the medic can only slow the bleeding | Assembler 1 and 3 |
| **Field works kit** *(new)* | **This is the squad engineer's kit.** One is one full kit, about one good position: posts, sacks, wire, staples. 4 trench sets, 4 iron, 2 linen, 4 nails | Assembler, 2. 60 a day |
| **Trench sets, tools, piles, repair kits** | Engineers and crews, as now | As now |
| **Coal,** then **resin fuel** | Vehicles. The same order as trains (RAILWAYS 3). The rules stay as DESIGN 18 has them: **nobody watches a fuel gauge, and nothing stops in a field.** The day's fuel is taken from the store when the vehicle goes out. None in store: it doesn't go out | Dug, or Still 3 |

Water comes with the food and isn't counted.

**Nothing uses these in supply yet. They stay:** *dry store* (keeps powder dry: for dumps in the wet, LATER), *crate* (only lift charges use it; also for drops from orbit), *tonic*, *hauling drone* (LATER, section 5), *barrel* (now carries resin fuel), *fire pump* (now also for dumps and works).

### 3.4 The sums
Basic machines, whole ones, with everything behind them down to the ground. No credit for by-products, and power isn't counted, as in FACTORY_TABLES. Worked out from today's `recipes.json` plus the five new recipes.

| What | Uses | Weight to move |
|---|---|---|
| **A squad of ten, one hard fight** | 3 loads each, which is 3 crates or six boxes. 20 grenades, 4 rockets, 6 dressings | 4 spaces |
| **A tank, one battle** | 40 shells: about 10 Pierce, 20 Burst, 10 Scatter. One crate of rounds. 20 fuel | 21 spaces: half a Mule |
| **A barrage** (one Full) | 36 field shells. **That is most of a Mule, gone in 50 seconds.** Half a day of one press | 36 |
| **A garrison of 100, a quiet day** | 2 crates, 200 rations, a few dressings, 4 works kits | About 13 |
| **A garrison of 100, one hard night** | 30 crates, 60 mortar bombs, 60 grenades, 60 dressings, 200 rations *(the list already in FACTORY_TABLES)* | 47: just over one Mule |
| **That garrison's guns, one lively battle** | 250 field shells, 48 Sower rockets, 20 heads | **275: seven Mules** |
| **A large attack:** 300 people, 6 Drums, 2 Sowers, 8 tanks | 90 crates · 500 field shells · 320 tank shells · 240 mortar bombs · 96 Sower rockets · 100 launcher rockets · 300 grenades · 24 cannon belts · 60 flame fills · 60 mines · 300 dressings · 600 rations · 30 works kits · 300 fuel | **954: two goods wagons,** or 24 Mules |

| How many works | Extractors | Machines | Presses among them |
|---|---|---|---|
| **One garrison, no guns yet,** a hard night every third day | 7 | 19 | 5 |
| **The same with its guns,** which fight every fourth day | 8 | 26 | 8 |
| **A war: three garrisons, guns, a tank battle every fourth day,** all food and dressings | 22 | **99** | 21 |
| The same war without food and dressings | 16 | 72 | 19 |
| **One large attack, all made in one day** | 50 | 203 | 40 |

So a war of three garrisons takes **about a third of the year-three factory** in FACTORY_TABLES. A large attack fires **about two and a half days** of everything that war's works can make. Nobody makes an attack in a day. **You save up for it, and everybody can see you doing it.** That is the strategy: the pile is a promise and a warning.

*FACTORY_TABLES plans 60 field shells a day for three garrisons. By ARTILLERY 3 and this table it is nearer 190.*

## 4. How it is spent
Squads and crews do all of this by themselves. It builds on rules the battle code has: the 0.3 for *low,* magazines, the aimed shot, the open side of a shield.

| Left | What they do | What you see and hear |
|---|---|---|
| **More than half** | Shoot as now | |
| **Half to 0.3** | Machine guns fire short bursts. Rifles leave far targets to the guns | The sound thins out |
| **Below 0.3: low** *(today's number)* | **Single shots at things worth it.** The squad stops advancing, calls, and somebody goes. **The sign appears** | One shot, a pause, one shot |
| **Below 0.12** *(today's number for leaving an outpost)* | Nobody shoots past 40 m. Outposts come in | Silence until they are close. It is frightening |
| **None** | Bayonets. A squad that can fall back to a dump does. One that was told to hold stays, and dies there, or is relieved. *Ours: nobody has to order that* | No muzzle flashes along one stretch of trench |

**Sharing.** Magazines are pooled in the squad. The man with five gives to the man with none, if they are within a few steps. A quiet squad gives its neighbour half of what it has over two magazines a man.
**The dead.** In a lull, the nearest man takes magazines and grenades from a dead friend: three seconds, crouched. The number on the man's card goes up. His name stays. The suit goes back on the empty cart, as in ARMS_AND_ARMOUR 1.
**Refusing a hopeless shot.** Before each shot he asks what it would probably do: chance to hit, times chance to go through *that* plate, times harm. If the answer is nearly nothing, he waits for the side, the hinge or the crack, or shifts to something he can hurt, or leaves it to the launcher. **The less he has, the more a shot must be worth.** Three exceptions: it is about to kill somebody, he was ordered to keep its head down, or he is frightened enough to waste it. Green soldiers waste more.
- *Today, in three seeds, about one hit in three bounced off.* This is where those rounds come back.

**Guns and tanks.** The commander's third, kept back for the Hold, stays (ARTILLERY 7). A tank keeps four of each shell for getting home. A crew won't fire Pierce at a crowd or Scatter at a shield.
**What stops:** no rounds, no covering fire, so nobody moves. No shells, no Walk, so the attack waits. No works kit, only scrapes. No dressings, more graves. No rations for two days: slower, and nerve falls. **Every one of these is a reason to look back along the road.**

### The one sign
**An empty box, drawn in outline over the unit.** The same for a squad, a gun and a tank. It shows only when they are low.

| | |
|---|---|
| **The box stands still** | Low, and somebody is on the way. Do nothing |
| **The box is crossed through** | Low, and nobody can come. Click it. One plain sentence says why: *road cut at the stream · dump empty · carriers pinned, waiting for dark* |

It is honest: it never appears because of a percentage alone. A quiet squad at 0.25 with a box arriving has a still box. Two squads at a time with crossed boxes is a crisis, and there are never twenty signs, because squads beside each other share one.

## 5. Resupply
**Four kinds of feet, each handing over to the next.**

| From | To | Carried by | How far | By itself? |
|---|---|---|---|---|
| Works and stores | **Railhead or colony store** | Train, 500 spaces a wagon. Or belts, on your own ground | Kilometres | Yes, by promise |
| Store | **Dump** | **Mules,** 40 spaces, a driver and a mate. Handcarts before that | 1 to 5 km | Yes, by promise |
| Dump | **Shelf, gun pit, vehicle** | **Pannier,** the armoured ammunition carrier | A few hundred metres | Yes |
| Shelf or dump | **The man** | The squad's **ammunition bearer.** If he is dead, whoever is free | **The last hundred metres, by hand** | Yes |

**A dump** is a line of small pits, 20 m apart, each with a bank round it and one kind of thing in it: rounds, shells, fuel, or food and dressings. **One pit holds one Mule load, 40 spaces.** That is nearly the same as today's dump of 90 boxes, which is 45 crates. You know what is in a pit by its shape: low crates, upright shells, round drums, stacked tins. An empty pit is a hole with a puddle in it.

**A shelf** *(new)* is cut into the back wall of a trench and holds four boxes. The squad engineer makes it, one for each squad, and it is filled in the quiet. It means the walk in the worst minute is 10 or 20 metres, not 120. **This is the cheapest life-saver in the game, and forgetting it is a classic mistake.** Squads told to hold make one by themselves.

**The Pannier** stops in dead ground behind the line and puts its shutters up. People take what they need at chest height without climbing in. It serves squads within about 60 m, and tanks that back up to it. A half-empty Pannier goes for more by itself and by the safest road, when no squad near it is low. **Two never go at once from the same stretch.**

**Guns.** A Mule brings shells straight to the gun pit. Up there, the last stretch is a chain of people passing shells from hand to hand. Your artillery tag already says *31 here · 120 in 4 minutes.*

**Under fire**
- The bearer takes the trench, not the straight line. If the trench is blocked he waits for a lull, for smoke or for the guns, whichever comes first. He doesn't wait if his squad is below 0.12. Then he goes.
- A pinned bearer crawls and drags the box. If he falls, the box stays. **Anybody who passes may pick it up,** and somebody usually tries.
- Two carriers are lost on the same stretch: the squad stops sending, and the sign is crossed through. Nobody feeds people into a known gun. *The commander can order it. The computer's human commander sometimes does.*
- Nothing is thrown, beamed or summoned to the man. The last hundred metres are always somebody's legs.

**The other ways in**
| Way | Good for | Price | When |
|---|---|---|---|
| **Rail** | Shells. Anything you need a lot of | Track, and the whole country knows where it ends | W4 |
| **Road** | Everything, every day | Trucks, drivers, ruts | W2 |
| **Air:** the Lifter Mach 1, 60 spaces | A cut-off garrison, medicine, people | Fuel, a pad, a loud landing | LATER |
| **Hauling drone,** 1 space | A shelf nobody can reach. *Nets and flyers stop it* | Four materials nobody likes to lose | LATER |
| **Orbit:** the Resupply call, 12 loads as now | The worst moment | Only within 4 km of a mast. It was sent up in lift charges first. Crushes what it lands on | LATER |

### What a player does

| | Action | Left alone |
|---|---|---|
| **1** | **Place a dump.** Build bar, Dump, click behind the line. Click gives three pits. Drag for more. Engineers dig it. While placing, a ring shows how far it would hurt people if it went | The first Picket comes with a small one |
| **2** | **Say how much.** One dial with three marks: ***a night · three nights · an attack.*** The kinds and the trucks are worked out from who is stationed there and what they carry | *A night* |
| **3** | **Say who comes first.** Select any squad, gun or tank, press *First.* One at a time. It fades after the fight | Whoever is being attacked and low. Then guns with an order. Then everybody |

**That is all a beginner ever needs,** and a lazy player can stop after the first.
- A dump **is** a promise (RAILWAYS 5). *Keep a night at the ridge dump. War.* It stands until you change it. If it can't be kept, it says why.
- Days in hand are shown as they are for towns. **Nights in hand: 1½.**
- *For those who like it:* open the dump and set any kind by hand, name the road, give it its own Mules, or run ammunition trains by timetable. Never needed.
- **Never:** clicking a truck to load it, dragging boxes to squads, buying ammunition, a menu in the middle of a fight.

**Going back, nothing travels empty.** Wounded first. Then our dead. Then suits to be made good. The truck that brought the shells takes the stretchers home.

## 6. What can go wrong

### Full dumps explode
The size comes from what is really in the pit, by today's blast rule.

| Pit | When hit or burning | Torn apart within | Hurt in the open within |
|---|---|---|---|
| **40 crates of rounds** | Crackles and spits for a minute. A fire, not a bomb | On it | 8 m |
| **20 field shells** | Smokes for 10 to 20 seconds. **People run.** Then single bangs, then all of it | 12 m | 37 m |
| **40 field shells** | The same, and a hole about 5 m across stays for ever | 15 m | 47 m |
| **Fuel** | Burns for minutes, and runs downhill | The stream of it | 10 m |

- Pits 20 m apart with their banks **don't set each other off.** Without banks, about one time in three they do. *Thrown together in a hurry* looks like what it is.
- The warning is fair: smoke, shouting, people running. An Engineer team or a fire pump in reach can save it in those seconds.
- **The same rule for both:** what a Crucible (Oven bug) sets alight, what a wild bug blunders into, and what we hit ourselves.

### Who comes for it
| Danger | How it begins | Answer |
|---|---|---|
| **The road is cut** | A hedge of claws (Nail bugs) across it: wheels stop dead. A fallen bridge. Resin in a ford | **Two ways round.** Draw a second road, and Mules use both, and the open one when one is cut |
| **Carriers are hunted** | Ambush in soft ground. They let riflemen walk over, and open under the bearer | Escort. Order a squad or a Hound to *guard this road,* and it walks it. Change the hour |
| **They close the road to the guns** | A household goes round, as in ARTILLERY 5 | Shells in the pit before the fight, not after. Watch the gap |
| **They walk into the dump** | At night, quietly, Porters behind shields | Wire, a machine gun nest, a lamp, a Picket near it |
| **One big beautiful dump** | You made it easy | Spread it out. Two small dumps beat one large |
| **It's going to be lost** | | One button: **Burn it.** People run, and it goes. The computer's humans always do |

### What ours is worth to them
Bugs don't want to blow up a dump. **They want to take it home.** Nothing we carry is rubbish to them, because most of it was theirs.

| Ours | Is, to them | So |
|---|---|---|
| **Powder** | **Salt.** We made it from the salt in their ground | It goes on the gardens |
| **Brass cases** | **Copper.** It carries the hive link | Combs (psy towers) and Beadles (Psybugs) |
| **Steel, iron, shells, plate** | Iron slabs | Shields |
| **Food, grain, sugar, fish** | Sap, nearly | Eaten on the spot by the hungry |
| **Fuel, tar, flame fills** | What a Cask (Fuel bug) and a Crucible drink | **The only thing of ours they can throw back at us** |
| **Linen, rope, timber** | Weavers' work, props | |
| **Rubber, glass, ledger boards** | Nothing yet | Left in a tidy pile |
| **Carriers, drivers, crews, alive or dead** | Memory. A truck crew knows the roads | A lesson (RESEARCH 4) |

**One pit of 40 crates, taken whole, is 133 copper, 150 salt and 67 iron.** A Comb costs 60 copper. **So one truck of rifle ammunition is two psy towers.** They can lift it in one visit too: when a household leaves, half of its Blade bugs carry, and so do the Porters.
- They never fire our guns or throw our shells. They take them apart, gently, a long way from the young.
- **A burning dump is a loss to them.** Censers (Glue bugs) have been seen smothering one with resin. Our men thought it was an attack.
- **Brass on the ground.** Thirty crates leave 100 copper's worth of cases in the mud. After a battle, small bugs pick up whatever lies where they can reach it. First guess: three in ten. **So the more we shoot, the further they can hear each other.** Nobody on our side notices. Squads can be told to pick up brass in quiet hours. The Registry has no form for it. *LATER, and only if it balances.*

## 7. What it does to a town
Nobody says any of this. It is in what stands where.

- **Day ten.** One press among forty machines. It makes a crate, and somebody is proud of it.
- **The first bad night.** Three presses. The study works stands empty for two days, because cogs went to the gunsmiths. Nobody stopped it. It just has nothing on its belt.
- **Year two.** The new hall is a filling hall. The bakery's yard holds racks. The road to the dump is the widest in the town, and it doesn't go past the school. Brass cases stand on window sills with flowers in them.
- **Year three.** Belts that fed houses feed presses. Chimneys in ranks, as fine as any cathedral. The evening bell is the shift bell. The hills behind are bare to the stone, and the tree line has moved back out of sight.
- **The ground under it.** A three-garrison war takes powder enough for **two scrapers of barrow earth a day, for ever.** One alone leaves a district almost without bugs in a hundred days (BUG_FACTORY 2). With it go 1,000 timber and 900 copper ore a day.
- **One large attack is powder from 2,300 barrow earth.** The same earth held the shell of about 430 Blade bugs. We fire their ancestors at them.
- **The people.** For 300 soldiers in three garrisons, about 60 others mind the machines, drive, and pass boxes *(40 at three machines each, as the factory code has it, and 20 on the road)*. The call-up takes riflemen out of the mills, and the mills make what riflemen fire.
- **The page keeps its manners.** *Made today: bread 1,200, shells 188.* Same size of letters. *Ground cleared: 2.4 hectares,* with a tick. *Soil fatigue, east side.*
- **The player did it one sensible step at a time,** and each step saved somebody he knew. That is the point. Show it by leaving the town standing there when the camera comes home.

It must also be **fun.** The moment a train of shells rolls in while the guns are down to two each should be one of the best in the game.

## 8. The bugs' supply
**Ours is a line that ends in a hole. Theirs is a circle that should come back heavier.** It keeps what BUG_INDUSTRY, BUG_FACTORY and ARTILLERY already say: bodies that carry their own weapon, Porters who feed them, claws gathered up again.

| | |
|---|---|
| **Food** | **They swallow it before they leave.** Two days in the body: you can see it, they go out round. A household of 125 eats about 85 sap a day. So a walk of nearly three days each way needs about 300 sap more than they can hold |
| **The road carries it** | So a long Comb road has a **larder pit** about every 6 km, which is two days' walk, under one of its towers *(new)*. Porters fill it beforehand. **No larder, no great attack from that side** |
| **Weapons** | Filled like bellies. Porters and Casks come to a battery in its hollow, loaded, and go away empty or with somebody hurt |
| **Afterwards** | Nine claws in ten, most of the resin, their dead, our dead, our boxes. **The walk home is the delivery** |

One filling. A Porter carries 8, a Cask 24, as in `bug_industry.json`.

| Weapon | Filled with | Lasts *(as in ARTILLERY 8)* | Who brings it |
|---|---|---|---|
| **Paling (Nail bug)** | 6 shell's worth of claws | 6 fans | 1 Porter. Most of it is picked up again |
| **Stoup (Flood bug)** | 18 cubic metres of water, or resin | 9 skins | 2 Casks in 3 minutes. **By my sum they must be within about 60 m of water,** or stand in a row and pass it on. So the Stoup's place can be guessed from a map |
| **Vigil (Gas bug)** | 1 Cask of water, 4 salt | 4 breaths | 1 Cask, 1 Porter |
| **Engraver (Acid bug)** | 4 salt, 1 copper | 8 strings | 1 Porter |
| **Crucible (Oven bug)** | 24 ore, 6 coal | 4 bursts. **Cold in a minute if unfed** | 4 Porters |
| **Censer (Glue bug)** | 4 sap | 12 sprays *(new. Today it never runs out)* | 1 Porter |
| **Blade, shield, truck bugs** | Sap only. A claw doesn't run out | | |

**How each starves the other**

| | We starve them | They starve us |
|---|---|---|
| **By** | Shooting Porters and Casks. Burning larders, gardens and their dead. Bringing down the Comb that the road runs under. Digging a drain above the Stoup's water | Hedges on the road, hunting bearers, taking dumps, sitting on the copper, opening a tunnel under the store |
| **First sign** | Batteries slower. Porters trotting, not walking. Bugs eating grass on the march | Single shots. The artillery tag at zero. Crossed boxes |
| **Then** | Thin bellies with the light through them. The glow goes out of a Crucible and it is led away. **Attacks get smaller, then stop, then come all at once, because they are hungry** (Hunger) | Guns standing in a ring of empty racks with the crew sitting on the trails. Men cutting up sandbags for dressings |
| **Last** | They eat their own dead where they lie only if they are wild. Linked, they carry somebody home and go without | Bayonets, and a white-painted box somebody kept for the last day |
| **What it costs us** | The larder was a garden. Nothing grows there now | |

Starving them works. It is also how the whole country starts walking towards you.

## 9. The computer players
Both use the same trucks, boxes, Porters and stores as a person would, and know only what they have seen. Each gives its reason in one line, and each is meant to be fooled.

| | Human commander | Hive |
|---|---|---|
| **Keeps fed by** | One dump for every stretch of line, *a night* each, shelves for every squad that holds. Two roads where it can. Moves a dump up when the line has moved 300 m and been quiet ten minutes | Larders along the Comb road before any walk. Porters in step with fighters, shields first. A spare Cask |
| **Won't attack until** | Dumps hold *an attack*: for everybody going, 3 loads, and 2 Shorts a gun beyond the kept third. **Unless the hour has come.** Then it goes on what it has | The sum is above zero with the walk home counted, and the road is fed both ways |
| **Stops when** | Front squads under 0.3 with nothing arriving: dig, wait, shell | Loads are full, or bellies are at the number for getting home |
| **Orders ahead** | What it fired in the last three days, plus the plan. Presses before houses | What came home |
| **Its fault** | **Notices low shells before low people.** Builds one splendid dump where the map says the middle is. Sends the third carrier | Can't leave a full store alone. A rich, loosely guarded dump brings them where you want them |

**How each picks the other's supply**
- **Hive.** Every box, truck and bearer that any linked bug sees goes on the board with its place and hour. A road used at the same time three days running is *known.* For each stretch it asks: *can we take it, or only close it?* Taking scores what it is worth in copper, salt and iron, less the walk and the guns that see it. Closing scores how much of our fire goes quiet. **It takes when it can, closes when it must, and burns never.** One household at a time on one road, and never the same place twice running.
- **Human.** Watch posts, balloons and patrols count loaded bugs going in and empty ones coming out. Where those lines meet there is something worth shelling. It shoots feeders first (ARTILLERY 1), and larders with fire heads whenever it can reach them, because a garden counts for nothing in its sum. It never asks what was in the basket.
- **Guarding.** The human commander keeps one squad in ten on roads and dumps. After a loss it goes to two in ten for a day. The hive puts its strongest with the carriers on the way *home.*

## 10. For the film: one shell, 28 seconds
Every step is real. One shell in the recorded game is given a number in the log, from ore to hole, and **the camera follows that one.** It takes about three game days, so it is cut. FILM.md keeps its own rule (live, 1x). This is either a short film of its own or a thread through the first two minutes, where the same steps already stand.

| Seconds | Shot | Real thing in the log |
|---|---|---|
| 0 to 3 | **A scraper takes the side off a green hill.** A blue stone rolls down | Barrow earth, dug |
| 3 to 5 | Washed. White salt on a belt | Salt, nitre |
| 5 to 7 | A grey stream into a mixer. Nobody near it smokes | Powder |
| 7 to 10 | Furnace hall. Steel, orange, hammered into a nose. The hall is beautiful | Steel |
| 10 to 12 | The press comes down. **A shell.** Somebody chalks a number on it | Field shell, the tagged one |
| 12 to 15 | Racked upright with forty others. The wagon door shuts | Store, wagon |
| 15 to 18 | The train across wide country. Green on the far side of the fence, grey on ours | Train |
| 18 to 20 | A Mule in ruts, past a truck coming back with stretchers | Dump |
| 20 to 23 | **Hand to hand to hand** up the last bank. The chalk number goes past the camera. Breech, shut | Gun pit |
| 23 to 24 | Six thuds | Fired |
| 24 to 26 | Nothing. Wind. Grass | In the air |
| 26 to 28 | **Twelve at once.** When the smoke slides off there are holes, and one of them has a blue stone in it | The crater |

*The last stone is luck. If there isn't one in that hole, we don't put it there.*

## 11. Rules, numbers and code

### 11.1 Cheap with thousands
- **Counts, not objects.** A pit is a kind and a number. A squad has one number for each thing it carries, plus the rounds in each man's weapon, which the battle already counts.
- **A box is a body's load only while somebody carries it.** Dropped, it is a small place with a count. The picture draws as many crates as the count says.
- **Carriers are real people and real trucks.** They are few: at most one for each squad, one for each gun line, and the Mules. A big battle has 40 to 60.
- **Thinking once a second,** not every tick: each low unit looks at its shelf, then the Panniers, then the dumps, in that order, and takes the nearest with something. About 30 units by 10 dumps. It should cost far less than a twentieth of a millisecond a tick, to be measured.
- **Roads** use the paths that exist. A road's danger goes up when a carrier is lost on it and fades in about ten minutes.
- **Far away,** a truck is a time of arrival. It becomes a truck when anybody could see it. Same counts either way.
- No dice in handing out: lowest first, then by number. Same seed, same battle. Nothing is allocated each tick.
- Bugs: one filling number for each thrower, one sap number for each household. A Porter's load is the same `Load` it has now.

### 11.2 Numbers
For `data/battle/supply.json`, a new file. Numbers that already exist (`lowAmmo` 0.3, `boxRounds` 3, `dumpLoads` 90, magazines, gun rounds) stay where they are.

```json
{
  "box":    { "rounds": 900, "a_crate": 2, "kg": 22, "loaded_speed": 0.75, "most_magazines": 6, "most_belts": 3 },
  "use":    { "careful": 0.5, "low": 0.3, "last": 0.12, "last_range": 40, "burst_careful": 4, "least_worth": 1.0, "least_worth_low": 4.0 },
  "share":  { "near": 4, "give_over": 2, "from_dead": 3.0, "neighbour": 30 },
  "pit":    { "spaces": 40, "apart": 20, "warning": [10, 20], "unbanked_chain": 0.33, "save_within": 15 },
  "dump":   { "pits": 3, "most_pits": 12, "keep_nights": [1, 3], "loads_a_night": 3, "move_up_after": 300, "quiet": 600 },
  "shelf":  { "boxes": 4, "build": 25, "from_squad": 20 },
  "pannier":{ "spaces": 24, "serves": 60, "leaves_at": 0.5 },
  "mule":   { "spaces": 40, "load": 60, "unload": 60, "by_pannier_tank": 90 },
  "road":   { "fear_fades": 600, "losses_stop": 2, "known_after_days": 3, "guards": 0.1, "guards_after_loss": 0.2 },
  "space":  { "Service rounds": 1, "Field shell": 1, "Tank shell": 2, "Burst shell": 2, "Scatter shell": 2, "Sower rocket": 2, "Mortar bomb": 8, "Launcher rocket": 12, "Grenade": 40, "Smoke tin": 40, "Smoke head": 20, "Fire head": 20, "Cannon belt": 1, "Great shell": 0.25, "Flame fill": 4, "Mine": 10, "Dressing": 50, "Field ration": 30, "Field works kit": 1, "Resin fuel": 50 },
  "taken":  { "share_useful": 0.75, "brass_gleaned": 0.3, "copper_a_crate": 3.33, "salt_a_crate": 3.75, "iron_a_crate": 1.67 },
  "bugs":   { "belly_days": 2, "larder_every_days": 2, "censer_sprays": 12, "turn_home_belly": 1.2,
              "fill": { "paling": { "Shell": 6 }, "vigil": { "Water": 24, "Barrow salt": 4 }, "engraver": { "Barrow salt": 4, "Copper slab": 1 }, "crucible": { "Iron ore": 24, "Coal": 6 }, "censer": { "Sap": 4 } } }
}
```
*`turn_home_belly` is times what the walk home needs. A great shell takes four spaces. The salt in a crate is worked back through the recipes: 10 powder is 5 nitre, and 5 nitre is 3.75 salt.*

### 11.3 Joining the battle and the factory
Today they are separate games. The battle makes its own people and its own dump. The factory makes rounds that nobody fires. `World.cs` was written to join them: one world, bodies that can be claimed and released.

| Step | What changes |
|---|---|
| **1. One kind of store** | A small shared *stock* (a place, and a count of each item) in `Dirtside.Sim`, used by the factory's chests and the battle's pits. The battle's single dump number becomes a list of pits |
| **2. One book** | The factory's `Ledger` gets two columns: **Fired** and **Taken.** Counted in rounds, 1,800 a crate. *Made = in store + on the road + in pouches + fired + burned + taken,* always. The books already fail loudly when a thing doesn't add up |
| **3. Soldiers fill their pouches** at the armoury, from that stock, when they are claimed for a battle. What is left in them goes back | |
| **4. Trucks** are the factory's hauling, with wheels and a longer road | |
| **5. The picture** needs nothing new in `View.cs`: places already show how full they are and of what, `Loaded`, `Unloaded`, `Fire` and `Blast` already exist, and a squad's ammunition is already in `GroupView.A`. The sign needs one more bit (*is somebody coming*), to be agreed with whoever owns that file | |

Before W3, a battle on its own begins with a **declared** stock at the map's edge. It is written in the set-up and never topped up from nowhere.

### 11.4 Build order

| | Build | Done when |
|---|---|---|
| **W2, 1** | Honest boxes: 900 rounds, handed out until empty, nobody given more than he can carry. Rockets and grenades too. Every gun's shells come from a pit | The count adds up after every battle |
| **W2, 2** | Saving, sharing, the dead, the hopeless shot. The sign | A watcher can hear a squad run low |
| **W2, 3** | Pits with kinds, fire and explosions. Shelves, by the squad engineer. Several dumps | One hit loses one pit |
| **W2, 4** | One road, Mules from the map's edge, the Pannier *(with VEHICLES: these two could be the first two vehicles if the user agrees, since a tank without them fires for ten minutes)* | Guns fire on after their first load is gone |
| **W2, 5** | Bugs: fillings, Porters and Casks feeding, sprays that run out, taking boxes home. Both computers by section 9 | Cut feeders, and a battery stops |
| **W3** | The join (11.3). The new recipes. Burst, Scatter, cannon belts, mines, kits. The three actions for a player can wait for W7's window, but the computer uses the same orders. Larders | **Only what was made is fired.** A garrison is fed by its own colony for ten days |
| **W4** | Promises between colonies, the train, railheads, pipelines of fuel, cut lines both ways | *A cut line hurts, both ways,* as PLAN has it |
| **W5 and after** | Air, drones, orbit by lift, brass, dry stores, captured fuel, the bug player's own hand on larders | |

**If time runs short** in W2, cut the Pannier before the shelves, and never the honest count.

### 11.5 Tests
Inside the testing rule ✔: only for a finished step, none designed over 15 minutes, 20 and it is killed, each one broken on purpose once. Scenes take seconds each.

| Scene | Pass |
|---|---|
| **The books** | Rounds made or declared = fired + held + lost + taken. To the round, in five battles. *Break it: let a box hand out one magazine too many* |
| A squad told to hold, with a shelf | Never below 0.12 for more than 20 s while the shelf has a box |
| The same, dump 120 m away, no shelf | Clearly worse. If it isn't, shelves are pointless: say so |
| Low squads | Stop advancing. Fire less than a third as fast. Kill more for each round |
| A thick shield straight ahead, rifles only | Under one shot in twenty at its front |
| One shell into a dump of six pits | One pit gone in nine cases out of ten. Nobody within 15 m after the warning unless pinned |
| Road cut, two roads | Trucks use the other within a minute. With one road, the sign is crossed and the reason is right |
| A loose, rich dump | Bugs come for it, and leave when loaded, with people still in sight |
| Feeders shot | A Crucible is cold in about 60 s, a Paling silent after six fans |
| Speed | The whole of supply under 0.1 ms a tick at 300 and 3,000, measured on a quiet PC |

**One paired run,** about 8 minutes: ten seeds, 300 against 3,000, 15 simulated minutes, with resupply and with it switched off. *Wanted:* guns still firing in the last third, no squad empty for more than a minute unless its road was cut, and 5 to 15 carriers lost. Fewer, and the road isn't dangerous. More, and nobody would walk it.

**The user's check,** after W2: *did I ever have to think about ammunition when nothing was wrong? When something was wrong, did I know what and where within five seconds?* First must be no, second yes.

## 12. What I had to change

Only these. Everything else is kept or added to.

| What it was | What it is now | Why it had to change |
|---|---|---|
| **Battle code:** a box gives three magazines to everybody, two 200-round belts to the gunner and a grenade to each, whatever is in it | A box is 900 rounds, handed out until it is empty. The belts come out of the 900. Grenades are their own box | The sums don't work. It hands out up to about 1,300 rounds and 11 grenades, roughly 40 kg, carried at a run. And half a crate holds 900. If everything fired was made, a box can't hold more than was put in it |
| **Battle code:** no limit on magazines in a man's pouches | Six spare magazines. Three belts for a gunner and his bearer together, which is today's starting number | Without a limit a gunner could end up with a thousand rounds on him |
| **Battle code:** the dump is one point and one number | Several pits, each one kind. 90 boxes still make about one pit (45 crates to a pit of 40) | One number can't hold rounds *and* shells, can't be half destroyed, and can't be refilled in parts. GAME_BIBLE already says many small pits |
| **RAILWAYS 3 and 6:** a wagon holds 500 *items*, a Mule 40, whatever they are | The same 500 and 40, as **spaces.** Big things take one, small things are packed | 40 dressings would fill a truck. A hard night for 100 people would be ten Mules, not one and a bit. Steel, ore and other bulk stay one to a space, so the train sums there still hold |
| **`data/battle/weapons.json`:** machine gun 12.7 mm | It fires the same cartridge as the rifle, from belts, as one crate. Its damage and penetration stay | No recipe makes a 12.7 mm round, and 600 of them would weigh about 70 kg. *ARMS_AND_ARMOUR 10 found this first and says about 8 mm. I only add: the same crate* |
| **Battle code:** a Censer sprays for ever | 12 sprays, then a Porter | ARTILLERY and TACTICS say bug weapons run dry. Both can't be true |

**Not changed, only made plain:** fuel isn't tracked in the field (DESIGN 18); it is paid at the store. *Supply* as a single number (DESIGN 12.1) is for stand-alone modes; the colony game uses the real things (COLONIES 1).

## 13. What I need from VEHICLES.md
It didn't exist when I wrote this. My guess is used until it says otherwise, and **its number wins.**

| Number | My guess |
|---|---|
| **Mule:** spaces, speed on road and off, crew | 40 · 8 and 4 m/s (from PLANET) · 2 |
| **Pannier:** spaces, armour, crew, speed, how far people may stand, **and its recipe. There is none today** | 24 · stops small things · 2 · 5 m/s · 60 m. *For size:* 1 engine, 6 steel, 4 shell plate, 2 boards |
| **What tanks come before the Ox,** which needs heavy ore, and what they fire | Burst and Scatter from steel |
| **Ox:** shells carried, the mix, seconds to reload, to take on a full load | 40 · 10, 20, 10 · 7 s (DESIGN 18) · 90 s from a Pannier |
| **Is a tank's shell half the weight of a field shell?** | Yes: two to a space |
| **Badger:** is the gun a cannon (GAME_BIBLE) or two machine guns (its recipe today)? Belts carried. Its missile | Cannon, 6 belts of 30. *If machine guns, the cannon belt goes. The missile could be the launcher rocket* |
| **Hound, Litter, armoured wagon:** crates carried. The Hound's flame fit | 1 crate. 10 fills |
| **Fuel a day,** coal and resin fuel, each vehicle | 20 for a tank, 5 for a Mule |
| **When a loaded vehicle is hit:** does its load go, and how | Like a pit of the same size, after the same warning |
| **Who pulls a Drum, and the Hod as a shell-carrier** (GAME_BIBLE 8.12) | Mule. LATER |
| **Crews:** what they carry themselves, and whether they can serve as carriers on foot | Pistols. Yes |

**One warning for the Pannier's shape.** The nearest known thing is Warhammer's *Trojan,* an ammunition carrier on the hull they use for everything, with a crane arm. Real ones are nearly all plain boxes. Ours should read as **a walk-up cupboard:** shelves down both sides, shutters propped up like a market stall's, people taking things at chest height. No crane, no turret, not the hull of another vehicle. *From memory. Nobody has laid pictures side by side.*

## 14. Names
**No new proper names.** Mule, Pannier, Lifter Mach 1, Pestle, Drum, Sower, Stamp and all the bugs are as they were. The new things have plain words: burst shell, scatter shell, cannon belt, mine, field works kit, shelf, space, larder pit. So there was nothing to search for on the web, tabletop or Steam, and I searched for nothing. If a shell or the shelf ever gets a name of its own, check it first.
`[LINE SLOTS]`: the sentence when a box arrives · when the last one is opened · what is chalked on shells · the poster in the filling hall.

## 15. For the user to decide

| | Question | I recommend |
|---|---|---|
| 1 | Three actions: place a dump, how much, who first. People do everything else | Yes |
| 2 | One sign, the empty box, and nothing else to watch | Yes |
| 3 | Full dumps blow up, with 10 to 20 seconds to run | Yes |
| 4 | Bugs carry our ammunition home and grow psy towers from the brass | Yes. It is the two sides in one picture |
| 5 | Squads that were told to hold fight on with bayonets when they run out | Yes |
| 6 | Mule and Pannier among the first vehicles built, beside an armed one | Yes |
| 7 | Vehicles need fuel to leave, and never run out in the field | Yes |

## 16. What must change in other files
Not mine to edit.
- **`data/build_recipes.py`, then FACTORY_TABLES:** five recipes from section 3 (burst shell, scatter shell, cannon belt, mine, field works kit). The Pannier's recipe once VEHICLES has it. The year-three goal: about 190 field shells a day, not 60. Notes: *1 crate = 1,800 rounds, two boxes.*
- **`data/build_research.py`:** mines with *Mortars,* the field works kit with *Steelmaking,* burst and scatter shells and cannon belts with the first armed vehicle, Pannier with *Shell plate* and *Engines.*
- **ENGINEERS.md 2:** the shelf goes on the squad engineer's list. The dump is for Engineers.
- **ARMS_AND_ARMOUR.md:** the bearer's two boxes hold 400 rounds in belts when he fights, and one 900-round box when he fetches.
- **DESIGN.md 12.3 and 18:** point here for dumps, the Pannier, and fuel paid at the store.
- **RAILWAYS.md 3, 5 and 6:** *spaces* for items. A dump can hold a promise.
- **TACTICS.md H1:** point to sections 4, 5 and 9. Its test stays.
- **ARTILLERY.md 4:** the Stoup must lie within about 60 m of water, or have a row of Casks.
- **BUG_INDUSTRY.md 4:** the larder pit on long roads. *Our name for it: food hole.*
- **GAME_BIBLE.md 8:** rows for the shelf and the larder pit, with reasons: *a shelf, because the walk in the worst minute must be short; its price is a thinner back wall.* *A larder pit, because a belly holds two days; its price is that it can be found.*
- **PLAN.md:** W2, W3 and W4 rows as in 11.4.

## 17. Where the numbers come from
- **Measured:** section 1, from the compiled battle of W1 on 4 December, seeds 1 to 3.
- **Worked out:** section 3.4, by a small script over today's `data/recipes.json` with the new recipes added. Another workflow is editing that file, so run it again when it settles.
- **Read in the code:** boxes, dump, blast distances, carriers when a household leaves (`BattleSim.*.cs`), the books (`Ledger.cs`), the join (`World.cs`).
- **Guessed:** everything else, above all how much of a large attack each kind takes, how much brass bugs find, and how many carriers it is right to lose.
