# THE COLONIES: the heart of the game

**The user's direction (2 December 2026)** ✔: full Factorio-depth factory building **and** colony gameplay are the underlying heart of the game, on one large planet, with several colonies that depend on each other.

Everything else here is a proposal. Numbers are first guesses. Where this file and DESIGN.md disagree, **this file wins**. The planet, its countries and its bugs are in [BUG_WORLD.md](BUG_WORLD.md). What each side is, and why, is in [DOCTRINE.md](DOCTRINE.md), which wins over this file.

---

## 1. What the game is now

**One line:** Build a web of living colonies across a planet of bugs, make everything your people need and everything your army fires, and find out what it is all made of.

**The chain that holds it together**

> Ground → factory → people → soldiers → ground

- The **ground** gives materials. The richest ground belongs to someone.
- The **factory** turns them into food, homes, shells, tanks and coffins.
- The **people** run the factory. They have names, friends and limits.
- Some of them become **soldiers**. They think for themselves, and they can die.
- Soldiers win more ground. Every one lost leaves a job empty, friends grieving and a coffin to be made.

No link can be skipped. That is the difference from other factory games: **nothing you lose is only a number on a belt.**

**What it is about** ✔ *(the user, 4 December 2026)*: humans are destructive and evil natured, and believe they are righteous. The colony game is where that is played and not told. The works are splendid, the towns are full of people who love each other, and the country round them goes grey. Destroying is quick and rewarded at once. The bill comes later, and the player paid for it.

**Four rules**
1. **Built by hand, then runs by itself.** Design is the fun. Babysitting is not.
2. **Everything fired was made.** No free shells, soldiers or support in the colony game.
3. **Every colony is a real place,** with its own building puzzle, people and enemy. Never a lonely drill with a guard.
4. **Prosperity has a price,** and the price is paid by the planet first. Then by the people.

---

## 2. A day [40 minutes: 26 day, 4 dusk, 10 night]

| Time | What happens | What you mostly do |
|---|---|---|
| **Dawn** | Night report: made, lost, hurt, dead. Trains and boats leave | Read, bury, repair, choose a goal |
| **Day** | Works run, people work, bugs keep to themselves | Survey, design, build, expand, send expeditions |
| **Dusk** | Shifts change. Watchers report what is moving | Set lines, hand out shells, decide who goes out |
| **Night** | Broods come for what you took, or you go to them | Command |

Pause at any time when alone, and speed up when quiet. Most nights are small. A **serious attack is forecast a day ahead** by scouts, sound and the mood of the country, so it never ruins an evening of building without warning. Peaceful and gentle settings exist for people who only want to build.

**You have no body on the map.** You place plans, and crews, Ploughs and later hauling drones build them. You can still take over one soldier (DESIGN.md 3.1), or walk a street as a colonist.

---

## 3. The factory

### 3.1 The parts
| Part | Notes |
|---|---|
| **Extractors** | Drills, pits, pumps, cutters, scrapers, taps, harvesters. Each wears out its patch, some slowly |
| **Belts** | Two lanes, three speeds. Splitters, sorters, bridges, buried belts |
| **Arms** | Move things between belts, machines and stores. Plain, long, sorting, heavy |
| **Machines** | Furnaces, presses, mixers, looms, mills, stills, assemblers, kilns, growers. Each has slots for fittings: speed, thrift, quiet, clean |
| **Pipes** | As in Factorio ✔: twelve liquids and gases, ports on machines, tanks, pumps, underground pipes, barrels, tank wagons. If one output of a still fills up, it stops ([RAILWAYS.md](RAILWAYS.md) 4) |
| **Power** | Wind, water, peat, resin, steam, Kiln heat, sun, cold-light cells. Shafts and steam early, wires later, stored at night |
| **Stores** | Crates, silos, tanks, cold rooms, magazines. Explosives kept apart, or else |
| **Wires and ledgers** | Read any store, belt or line; set rules; build simple to very clever control |
| **Plans** | Copy, paste, rotate, share, undo. Upgrade an area in place. Ghost plans before you have the parts |
| **Rail** | Tracks, signals, stations with names and orders, armoured trains, hospital trains |
| **Barges, cableways, trucks, airships** | Where track can't go, or isn't there yet |

### 3.2 How deep it goes
✔ **Few things in the ground, and depth from refining,** as in Factorio and its deeper mods (the user, 4 December 2026).

**Seven things are dug, scraped or pumped:** iron ore, copper ore, coal, stone, barrow earth, crude, heavy ore. Water and trees are common, and grain and flax are farmed. **Any of them can turn up anywhere on the planet,** except that **the advanced ones, crude and heavy ore, always lie far from your start.** You don't need them, or trains, early ([PLANET.md](PLANET.md) 4.5).

From those come about **210 items in six stages,** on 15 kinds of machine: crushing, washing, smelting, alloys, stills, chemistry, wiring. Every item and recipe is in [FACTORY_TABLES.md](FACTORY_TABLES.md), made and checked by a program.

| From the ground | Taken further |
|---|---|
| Iron ore | Iron → *washed* ore gives more iron, and nickel → steel → nickel steel, heavy steel |
| Copper ore | Copper → *washed* ore gives more copper, sulphur and rare dust → wire, white metal, acid, ledger boards |
| Stone | Sand, clay, limestone → glass, brick, mortar, grown crystal |
| Coal | Fuel for every furnace, boiler and engine *(not yet counted in the tables)*, and charcoal → steel, powder |
| Barrow earth | Shell, salt and resin, all at once → plate, powder, medicine, cold light |
| Crude | Tar, light oil, rock gas and brine, all at once → wax, rubber, gas, salt |
| Heavy ore | Concentrate and tailings → heavy steel, fire brick |

| Size | Extractors | Machines |
|---|---|---|
| Day 10, 60 people | 11 | 44 |
| Year three, 600 people, two tanks a day | 63 | 284 |
| A full planet, 1,500 people, orbit and air | 249 | 1,023 |

Those are *basic* machines working all day. Better ones run two and four times as fast. Players who chase speed will build many times this.

**By-products matter.** Slag, tailings, brine and gas must be used, stored or dumped, and a blocked by-product stops the machine that makes it.

### 3.3 One worked example: a garrison's bullets
- A hard night uses about **3 loads a soldier** (one load is six magazines).
- A garrison of 100 uses **300 loads**, which is **30 crates**.
- A basic press takes four minutes a crate, so **10 a day**. Three presses keep one garrison firing.
- Each crate takes 20 casings, 10 powder and 5 shot. That is **600 casings, 300 powder and 150 shot** a night.
- So the fight on the ridge is a question about a casing line, a powder mill two towns away, and the train between them.

### 3.4 Research
✔ **Five science packs, as in Factorio,** each made by a longer line than the last and used up in study houses by researchers. 107 studies, about 40,000 packs, and six that repeat for ever. The bugs research in a completely different way, from the dead. Both are in [RESEARCH.md](RESEARCH.md).

---

## 4. The people

About **30 at the start, up to around 1,500 across the planet**. Everyone has a name, age, skills, friends, temperament, home, **a job** ✔ and memory. **There are no civilians** ✔. The full design is in [PEOPLE.md](PEOPLE.md). *(The four hidden temperament values from DESIGN.md 5.4 are the same ones. A soldier is a colonist with a rifle.)*

**They need** five things: body (food, water, warmth, health), safety, rest, company, and **peace: to know their dead are looked after.**

**They do:** run machines, haul, build, farm, cook, train, heal, mend, guard. Machines work without a skilled hand, only worse. They choose their own small moments: who they eat with, where they sit, whose grave they visit.

**The headquarters recruits them, and each one costs** ✔ bread, bedding, cloth and tools ([PEOPLE.md](PEOPLE.md) 6). It is the ship you landed in. No births, no refugees, and **nobody on the planet before you** ✔.

**They leave by:** sickness, accident, war, or going back to sleep in the ship.

### 4.1 Call-up
Soldiers come from your own towns. **Every squad is a street with its lights off.** Call up the millers and the bread slows. Send them home, and they are better for what they learned, or worse. Veterans make fine foremen and bad sleepers. Conscription, volunteers and shifts of home guard are policies you set for each colony.

### 4.2 Death
1. Somebody dies. The people who knew him work badly for a while.
2. He needs recovering, then a coffin, then a place.
3. A funeral stops a street for an hour, and leaves it steadier than before.
4. **No coffins in stock?** The dead wait. A town whose dead are waiting goes quiet, then angry.
5. The grave raises Claim, and starves the soil a little more.

A sealed coffin takes **steel, boards, wax and wool**, which between them need iron, trees, crude and farms. Until then there are plain ones of boards and nails. The same steel and wool go into guns and soldiers' coats. **There will be nights when you choose between the dead and the living.**

### 4.3 What they wear
A recruit goes out in thin iron. Once you have barrow earth and wool, he gets a **trench suit:** 5 shell plates, 3 wool cloth, and his old kit inside it. **Suits come home on the empty ammunition cart.** One taken off the dead is made good for a single plate, the old number is struck out, and the next man wears it ([ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md)). Players choose their army's colours ✔, and each colony's company may have its own *(proposal,* [PAINT.md](PAINT.md)*)*. Paint costs nothing. There are no elite troops ✔.

---

## 5. One planet, many colonies

Tilth is one lasting map, **32 km across, in 64 districts**, joined at their edges. **Every new game makes a different planet:** a starting pool round the place you land, First Field, and everything else semi-random. **Nothing human is on it until then** ✔. Crossing it on foot takes days. Size, travel and map rules are in [PLANET.md](PLANET.md). You can look from a single belt to the whole planet without leaving the game. What you build stays. What you dig stays dug.

### 5.1 Why no two colonies are the same
✔ **Regions are only looks** (the user, 4 December 2026). Farmland, snow, jungle, desert and the rest change how a place appears and sounds. They give **no** advantage in resources, research, building or fighting.

What makes a colony itself is **what happens to lie near it,** which is semi-random on every planet:
- A good site reaches about **three of the seven** things in the ground. None has everything.
- **Distance** to the others, and the shape of the land between.
- **Who lives there already.** Any brood can have settled anywhere.
- **What you decide to make there,** and how much room there is to do it.
- **Its people,** and what has happened to them ([PEOPLE.md](PEOPLE.md) 7).

So a crude field becomes a town of stills and tank trains, a far pit becomes a foundry with a garrison, and First Field slowly becomes the place where everything is put together. You choose that. The map only suggests it.

### 5.2 Depending on each other without it being a chore
- **A colony can always survive alone, badly.** Thin food, poor powder, plain coffins. Nobody starves because one train was late.
- **It can only thrive in the web.** Plain steel can be made almost anywhere. A radio takes six raw materials, and a tank takes eight.
- **You set promises, not errands.** *"Keep 400 copper in store at First Field."* The network works out loads, routes and returns, and tells you plainly when it can't, and why.
- **Routes are real.** Rails, rivers, cable towers and roads cross country where things live. Each can be walked, guarded, cut and mended.
- **Every link has slack.** Stores are measured in days of use. You see trouble days ahead.
- **Trade goes both ways.** No colony only sends. Each has at least two things others want, and two it needs.

**Example: one Ox tank.** Plate from barrow shell and heavy steel, an engine of nickel steel, wiring and ledger boards from copper and acid, rubber from crude, sights from sand and grown crystal. Eight raw materials, about 45 machines. No single site has them all. Railways and promises between colonies are designed in [RAILWAYS.md](RAILWAYS.md).


### 5.3 Growing a colony
| Stage | People | What it is |
|---|---|---|
| **Survey** | 6 | A team, a tent, a map of what is below |
| **Camp** | 15 | Extractors, a Picket, crates out by truck |
| **Hamlet** | 50 | First works, homes, a graveyard |
| **Town** | 150 | Its own industry, receiving house, aid post, company of Dirts, a name people use |
| **City** | 400 | Great Works, its own character and its own mind |

A full planet is perhaps **8 to 12 colonies** and a few dozen camps. Towns grow a **character** from what happened to them: proud, pious, hard, frightened, easy. They can quarrel with each other, refuse an order, or ask to be left alone.

### 5.4 You can't be everywhere
- **Wardens** (civil) and **Captains** (military) run a colony by your standing orders. They are people, with skills and temperaments. They keep things going and repair. They never redesign your factory.
- **The whole planet always runs.** Every belt and machine in every colony is really working, watched or not.
- **Jump anywhere at once.** Plans can be placed in any colony from anywhere, with nothing missing in the far view.
- **At most two large fights at a time.** If both matter, you choose one to command and trust a Captain with the other. Nothing is settled by a dice roll: his fight is really fought.
- **One alert list** in order of importance, with days until it bites.

### 5.5 Losing one
A colony can fall. People are evacuated along whatever still runs. **The standing plan is to wreck the rest on the way out:** charges in the works, fuel on the stores, the bridge dropped. You can say no. What is left whole is used: Dressers wear it, Paperers nest in it. The graves stay behind. You can go back for them. Losing one colony hurts the web but never ends the game. **Losing the headquarters ends it** ✔ (PEOPLE.md 6).

---

## 6. The planet pushes back

Two measures, shown on the map in our own polite words.

| | What raises it | How far | What it does |
|---|---|---|---|
| **Noise** | Machines, trains, digging, guns | Near, fades in hours | Brings them to look. Once there is blood between you, small raids |
| **Hunger** *(our maps say "soil fatigue")* | Taking living matter; sealed graves; burning | The whole district, then the next. Heals only if matter is given back | Broods grow desperate, then move, together |

**Hunger is not an invented meter.** It is how much shell and salt is really missing from the ground. The bugs run a true economy of their own, a closed circle, described in [BUG_FACTORY.md](BUG_FACTORY.md). Every attack is paid for out of it.

**Mineral** things (iron, copper, coal, stone, crude, heavy ore) cost Noise only. **Living** things (**barrow earth** and trees) cost Hunger as well. Barrow earth is the fastest source of powder, and the only source of shell, in the game.

**The deepest deposits are turning places.** The shell of ten thousand years, the purest salts, seams of resin. The survey map, drawn from orbit, marks them as *rich ground*. The button says **Reclaim**. Nobody stops you. The output is wonderful.

### 6.1 Each brood is a different engineering problem
| Brood | What it does to a factory |
|---|---|
| **Sextons** | Undermine foundations, take bodies, and open coffins |
| **Paperers** | Eat timber, and wall off your belts with paper |
| **Drowned** | Flood pits, move the river your power comes from |
| **Dressers** | Come when scrap is left lying. Steal parts, and later whole engines |
| **Lamplings** | Once they have seen our signals, copy them, so trains and orders go wrong |
| **Sifters** | Bury lines in sand, swallow a truck road |
| **Orchard** | Grow through it. Make a shift wander off |
| **Choir** | Find the note a boiler bursts on |
| **Kiln** | Block vents, start fires, wall you in |

The answer is sometimes guns, and sometimes **design**: metal sleepers, raised belts, spare loops, quiet fittings, changing signals, a river you leave alone.

**Every brood is joined by the hive** inside the circles of its towers (Combs, our *psy towers*) and walking links (our *Psybugs*). So a brood reaches as far as its towers do, and you can see on the ground where that is. Being cut off is rare for them, and wild bugs are as bad for a factory as for an army: they care for nothing and go for whatever moved last ([DOCTRINE.md](DOCTRINE.md) 3b).

### 6.2 The other way
A second branch of research opens if you watch, spare Carriers and listen to the Surgeon. **Return yards** give matter back. Open graves feed the soil. Shed shell is gathered instead of dug. It yields less, needs more thought, and the broods slowly stop coming. One of your own towns usually finds the way first (BUG_WORLD.md 5). The Registry will not approve.

**It is never labelled the good choice.** It is a different factory.

---

## 7. How the army fits

- **Everything in DESIGN.md about soldiers still holds:** thinking, drills, rescue, trenches, Pickets, tunnels, direct control. How both computers fight is [TACTICS.md](../TACTICS.md). What soldiers wear and carry is [ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md).
- **The guns are fed by the factory.** You drag a shape on the ground and it comes true ([ARTILLERY.md](ARTILLERY.md)). A garrison battle uses 200 to 300 field shells, about three days of one press. Cut the line, and the guns go quiet a little later.
- **Expeditions** go out from a colony with what you can spare, and come home with samples, perhaps a live one for the study house, and often fewer people.
- **Overhead is made, not given.** A **launch lift** sends shells, bombs, crates and fuel up to the Tender. Calls still have cooldowns, and now each also uses stock. Run out, and the sky goes quiet. *(The free calls in DESIGN.md 12.7 apply to stand-alone Operations only.)*
- **Trenches and works share ground.** A belt can feed a gun pit. A spoil heap is a wall. A drain is a ditch.
- **Field works:** a rail gun on your own rails, a repair shop that moves up, a bakery behind the line.
- **The Deep Bore** is a Great Work that takes a country's output for a season. **Cut by the owner, 11 December 2026** (no superweapons, wonders or game enders).

---

## 8. Playing together
**One to four players on one planet.** Share everything, or each take a colony and trade. One can build while another holds the ridge. The planet keeps going only while its host plays. Larger shared planets are for after release.

---

## 9. What holds a long game together

| Year | You are | The planet is |
|---|---|---|
| **1** | Newly landed. Feeding thirty people. One works, one line, one brood | Curious. Then not |
| **2** | Short of iron. Second and third colony. The first railway | Hungry near you |
| **3–4** | Running a web of six. Tanks. A town with its own opinions | Hungry everywhere. Broods travel together |
| **5+** | Able to do anything, and able to see what it cost | Dying, or beginning to heal |

A year is twenty days, so a first full game is about **60 to 80 hours**. The campaign story, *The Long Claim*, happens inside this and not beside it. The endings are in BUG_WORLD.md section 5. Afterwards you can keep playing.

---

## 10. What this changes

### 10.1 What moves back to pay for it
This is now two deep games joined together. It can't also be six modes at once.

| Stays at the centre | Comes later, if at all |
|---|---|
| The colony game, solo and co-op | Versus, The Line, Patrol, Disputed Plot |
| Thinking soldiers, digging, rescue | Stand-alone Operations and the online War |
| Nine broods, added in stages, each with its own living economy | Silent operations, playable broods after the Sextons |
| Direct control (simple) | Vehicles by hand |

### 10.2 New build order
Each step answers a question. **If the answer is no, fix it or stop.**

| Step | Build | Question |
|---|---|---|
| **P0-Look** ✔ *(the user's gate)* | One scene, no game: thousands of bugs, volumetric smoke, explosions and gore at 60 frames a second ([ENGINE.md](../ENGINE.md)) | Does it look better than the Defilade demo video? **The prototype isn't done until it does** |
| **P0-A Soldiers** | Grey shapes, cover, rescue, a trench, two bugs | Is it interesting to watch with no orders? |
| **P0-B Factory** | Grey boxes. Drills, belts, arms, six machines, twelve items, power. No enemies | Does a tester redesign a line nobody asked them to? |
| **P0-C Together** | Ten colonists, B's factory, A's soldiers, one night attack, one coffin | Does losing one person change how you build? |
| **P1** | The landing, First Field and the first hill beyond it, with one Sexton household keeping true stocks. About 60 items, two science packs, 60 people, six Sextons, ten days ([FIRST_TEN_DAYS.md](FIRST_TEN_DAYS.md)) | Does a stranger play one more day? |
| **P2 Demo** | **Two or three colonies** on a 12 km map. First railway, all Sextons, the first promise and the first cut line | Is the second colony as interesting as the first? |
| **P3 Early access** | Crude, pipes and chemistry, about 150 items, four packs, three broods, 24 km maps, co-op for two | Do people reach year three? |
| **P4 Full release** | Every item and pack, nine broods, full-size planets, the story and the endings, and the Sextons playable by people | Is it finished? |
| **P5 After** | Versus, Operations, shared planets, more playable broods | What do players ask for? |

**P2 is the real test.** One good colony is a known kind of game. Two that need each other, and both worth loving, is this one.

### 10.3 Technology, in plain words
- **Engine** ✔: C# on BRUTAL. See [ENGINE.md](../ENGINE.md). On this PC the rules ran 50,000 bodies inside their time budget.
- **Belts are cheap if you don't move every item.** Store the gaps between things and only touch the ends. It is a published method used by the best-known game of this kind.
- **The whole planet runs all the time,** so factory rules must be small and exact, separate from the pictures, and able to run alone, fast.
- **Only people you can see are fully thoughtful.** Elsewhere they follow the same needs in larger steps.
- **First targets:** 10,000 machines, 200,000 items on belts, 1,500 people, and 200 fully thinking soldiers, at 60 frames a second on an RTX 3060.
- **Test the factory speed in P0-B** with ten thousand fake machines, before any art.

### 10.4 Risks, honestly
| Risk | What we do |
|---|---|
| **Far bigger than before.** Most teams would spend years on either half | Three small proofs first. Nothing else is promised |
| **Attention:** building and fighting want you at once | Forecast attacks, pause, Wardens, Captains, two fights at most |
| **Outposts become dull,** as some players said of other factory games | Colonies refine and build, not only dig. Three of seven things each. P2 tests exactly this |
| **Shipping feels like paperwork** | Promises, not errands. Reasons always shown |
| **People become a nuisance to the factory** | They are the point. A machine never mourns |
| **Similar games:** *Warfactory* (planned 2027: factory-built robot armies against insects) and *Dawn Apart* (colony and factory) | Neither store page describes towns of named people who become soldiers, or colonies that need each other. Don't build a robot-army game |

---

## 11. For the user to decide

| | Question | Recommendation |
|---|---|---|
| 1 | Colonists are individuals with names and needs, not only a population number | Yes. Funerals and call-up need it |
| 2 | Versus, Operations and the online War wait until after release | Yes. Otherwise none of it gets finished |
| 3 | The richest deposits are the bugs' own burial grounds | Yes. It puts the story inside the factory |
| 4 | One lasting planet with days and years, 60 to 80 hours | Yes |
| 5 | Peaceful setting for people who only want to build | Yes. Cheap, and it widens who can play |
| 6 | Build the factory proof or the soldier proof first | Factory. It is now the heart, and easier to judge early |
