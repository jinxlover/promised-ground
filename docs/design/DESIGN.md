# DIRTSIDE: Design Document

> **THE HEART OF THE GAME CHANGED (2 December 2026).** It is now a factory and colony game on one planet, with the war growing out of it. **Read [COLONIES.md](COLONIES.md) first, then [PEOPLE.md](PEOPLE.md), [FIRST_TEN_DAYS.md](FIRST_TEN_DAYS.md), [FACTORY_TABLES.md](FACTORY_TABLES.md), [BUG_FACTORY.md](BUG_FACTORY.md), [PLANET.md](PLANET.md), [RAILWAYS.md](RAILWAYS.md) and [RESEARCH.md](RESEARCH.md).** Everything from orbit only reaches 4 km from a beacon mast (PLANET.md 2). **COLONIES.md wins wherever it disagrees with this file,** above all on: what the game is (1, 2), resources and bases (12), Overhead costs (12.7, 14), modes (20), the War (22), the Tender's upgrades (24), and the build order (29.2, 30). This file is still the reference for soldiers, drills, combat, rescue, digging, tunnels, direct control, calls, vehicles and interface.

> **ENEMIES CHANGED (2 December 2026).** The enemies are now nine broods of bugs on one planet, Tilth. See [BUG_WORLD.md](BUG_WORLD.md), and its section 7 for what each old thing becomes. Until this file is rewritten, **ignore every mention here of the Heave, the Lien and the Standing**, including 12.8 (Lien column), 17, 21, 22 (several worlds) and 30.2. Everything about soldiers, digging, Overhead, bases, rescue and modes still stands.

> **NEWEST (4 December 2026). These beat anything older below.**
> - **The artistic core** ✔: humans are destructive and evil natured, and believe they are righteous. Bugs recycle, re-use and depend on each other. [DOCTRINE.md](DOCTRINE.md).
> - **Everything Gravedigger is out** ✔: the unit, the drop coffins, the shovels. Below, *the elite troops* means a unit the user hasn't chosen yet. What waits for that choice is listed in section 13.
> - **Soldiers, their suits and weapons:** [ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md). **Artillery, both sides:** [ARTILLERY.md](ARTILLERY.md). **How both computers think and fight:** [TACTICS.md](../TACTICS.md).
> - **The bugs are linked to the hive** ✔ and go wild without it, rarely: DOCTRINE.md 3b.
> - **Gravity is 0.9 of Earth's** ✔ (8.83 m/s2), everywhere.

How the game plays. The world, names and look are in [GAME_BIBLE.md](GAME_BIBLE.md). Military and technical words are explained in section 32.

**How to read this**
- ✔ means the user approved it. Everything else is a proposal.
- **Numbers are starting points for testing.** They live in data files, never in code.
- Tags say when something is built: **[P0]** proof, **[P1]** first playable, **[P2]** public demo, **[P3]** early access, **[P4]** full release, **[P5]** after. A heading's tag covers its section unless a line has its own.
- This is the whole dream, written down so early parts fit later ones. **Only P0 and P1 are a commitment.**

---

## 1. Overview

| | |
|---|---|
| **Type** | Real-time strategy, high tilted camera, pause in solo play |
| **You are** | An officer on a ship in orbit |
| **Players** | Solo; co-op up to 4; versus 1v1 and 2v2 |
| **Platform** | Windows first. Mac and Steam Deck next if the P0 engine test allows |
| **Battle length** | Operations 12 to 40 minutes; Skirmish 30 to 50; The Line 40 to 90 |
| **Army size** | Up to 100 fully thinking soldiers a side, plus up to 300 crowd bodies (Crumbs, Scree), which always use a simpler shared brain |
| **Playable sides** | Registry, Holdouts, Lien. The Heave and the Standing are computer-run |

**What is really ours**
1. Graves decide who owns a world, and that is a rule of play, not only a story.
2. The ground is a side in the war. Each enemy attacks your digging in a different way.
3. Two natures at war. Humans burn, destroy and spend lives, and feel righteous. Bugs recycle, re-use and depend on each other. Neither side fights like the other, and the ground shows who has been there.

**The pillar under all of it** ✔: it must be magnificent to be the humans, and the player must see the ground afterwards. Shown, never said.

### Pace
Too many systems too fast is the most common way a game like this fails. So:
- **Match pace:** base modes open with a build-up (start: 4 minutes) with low income, no aircraft, no heavy guns and no Overhead damage calls.
- **Fight pace:** a squad in cover lasts at least 20 seconds from first contact to serious losses. Exceptions are things that gave a clear warning: ambushes, mines, strikes, drops, titans.
- **Measured:** at least 70% of started drills get to finish or be stopped for a reason. If not, the game is too fast.
- If a tester can't say why they lost a squad, that is a bug.

---

## 2. The loops

**Minute to minute:** scout, choose ground, dig, hold or push, call Overhead, rescue, resupply.
**Battle:** choose a landing site and loadout, land, take ground, do the objectives, leave with your people and cores.
**Operation:** one to three linked battles in one region. Losses, ammunition and ground carry over.
**War:** results move Claim on the map. Dockets give everyone a goal. Rewards improve the Tender, kit and veterans.

---

## 3. Camera and control [P1; later items tagged]

- Move, zoom, turn freely, and tilt within a small range. Camera speed is adjustable.
- Widest zoom becomes the **Command Map**: symbols, front, roads, known enemies. Orders work there [P2].
- Roofs and floors cut away; floor up and down keys [P2]. **Surface / Underground** key [P2].
- Pause and slow motion in solo, and in co-op if everyone agrees. Orders work while paused.
- Select by click, drag box, double-click for same type, Shift to add, number keys for saved squads.
- Drag a move order to set facing and width. **A ghost of each soldier** shows where he would stand and how he would use the cover.
- Shift queues orders. Waypoints can be dragged afterwards.
- **Alert key** jumps through recent events. An alert list shows them.
- **Pings** in co-op: look, attack, defend, help, going here [P2].
- **Through the sight:** snipers, missile teams and fixed guns have a quick aim view without taking the soldier over [P3].

### 3.1 Direct control
[P1 rough: one soldier on foot with one gun. P3 full: anyone, vehicles, drones]

Take over one person. The camera drops low behind him. The army carries on with its last orders, and solo play can slow to half speed.

**Why it is here:** commanding is one half of the game; being in the mud when your own shells land is the other.

| It must have | How |
|---|---|
| Weight | Running tires you. Armour weight changes it. Stance, movement and wounds change sway and kick |
| The dive | Dive any way, land prone, shoot from your back |
| Real loading | Reload early and the part-used magazine goes to your pouch, to be topped up at a crate. Two-person weapons load faster with a friend |
| Choices on the gun | Fire modes, sights, lights, heat, and a risky **overcharge** on some weapons that can hurt you |
| Hands | Dig with a trench pick, swap, pick up any weapon, throw, use an injector, drag a friend, dig, work a machine |
| Loss of control | Blasts throw you and you stay in view, tumbling. You can be buried, and dug out |
| Calls | You draw the stroke in the air, which only *chooses* the call, then throw the Marker. Where it lands sets the place, and the direction you throw sets the direction. You can walk while drawing, not shoot. You **don't** see the danger ring, only the smoke |
| Going down | You choose: hang on (crawl, fire a pistol, wait for help) or **let go**. After letting go or dying you choose within two seconds: back above the battle, or another living soldier. *(A third choice, the next elite soldier to arrive, waits for their design: 13)* |

He is no tougher than anyone else. In Operations, Skirmish and Dig In he can do everything his class can. Switching it off is a lobby option for versus.

**Seats:** vehicles can be driven, gunned or ridden, with different players in different seats [P3].
**Drones** can be flown by hand, with range limit and a picture that breaks up near jammers [P3].

### 3.2 Your own soldier [P3]
Each player has one **named soldier** with a chosen face door, voice, markings and title. He is your default body, and friends see your name on him. *Whether he is one of the elite troops, and what happens when he dies, waits for their design (13).*

---

## 4. Orders

The player says *what*. Soldiers work out *how*.

| Order | What they do | Phase |
|---|---|---|
| **Move** | Go by a safe route, firing back | P0 |
| **Run** | Shortest way, less careful | P1 |
| **Fight forward** | Advance cover to cover, fighting | P1 |
| **Attack / Suppress** | One target, or a patch of ground | P1 |
| **Hold** | Stay, use the best cover. Will not withdraw unless morale breaks | P0 |
| **Take and keep** | Clear a drawn area, spread out, hold it | P2 |
| **Fall back** | Break contact to a chosen line | P1 |
| **Get out** | Nearest base or aid post, any way | P1 |
| **Dig / Build** | Anything drawn | P0 |
| **Repair / Salvage** | Fix, or strip for supply | P2 |
| **Bring in** | Wounded first, or the dead | P1 |
| **Top up** | A thinned squad near a base or Picket draws new men from Manpower. The new men are green. Disbanding near a base returns the Manpower | P2 |
| **Occupy** | Building, roof, trench, bunker, wreck | P1 trench, P2 rest |
| **Take the building** | Let them choose, or pick the window to grenade, the way in and the first floor to clear | P2 |
| **Open a wall** | Blow a new way in | P2 |
| **Leapfrog** | Fire teams take turns | P1 |
| **Capture** | People, guns, vehicles | P3 |
| **Escort / Patrol / Follow** | | P2 |
| **Mount / Dismount / Tow** | | P2 |
| **Vehicles: Reverse, Fire from here, Dig in** | | P2 |

**Settings per squad**
- **Press:** *careful, normal, at all costs.* Careful squads stop when it goes bad. At all costs means exactly that, with a morale price later.
- **Fire:** at will, return fire only, hold until I say (ambush).
- **Casualties:** *rescue now, after the fight, medics only.* Attacks don't dissolve because one man fell.
- **Re-arm:** by themselves, only by a safe route. If there isn't one they stay and say so.
- **Save ammunition:** on or off.
- **Target first:** nearest, armour, crews, callers, aircraft.
- **Stance:** auto, crouched, prone. Smoke, grenades and rockets can be ordered by hand.

**Orders can be delayed or refused,** by pinned, broken or cut-off men, or when a shot would hit a friend. **The reason is always shown.**

**Squads** can be made, joined, split, renamed and disbanded. Standard is ten: three fire teams and a leader. The most experienced man leads, and the next takes over.

**Formations:** Auto, file, line, wedge, staggered, spread, ring.

---

## 5. How soldiers think [P0 core, P1 full]

If this isn't good, nothing else matters. **The behaviours themselves, for soldiers and for bugs, are in [TACTICS.md](../TACTICS.md) sections 2 to 4,** with what today's code does in section 6. Where the two disagree, TACTICS.md wins.

### 5.1 What he knows
Only what he or his squad has seen or heard, or been told. Knowledge fades. Sound gives a rough direction.

### 5.2 What he does with it
A few times a second he compares his options: stay, move, shoot, reload, help, hide. *Example: Private Osei is ordered to a wall. Fire comes from the left, where the wall won't help. A crater is six metres away. He is calm, the crater covers the left, and his mate is already in it. He slides into the crater, shouts the direction, and fires back. If he were green and alone, he might have frozen.*

**Cover**
- Read from real shapes: walls, windows, doors, trenches, craters, trees up or down, rubble, vehicles, wrecks, crates.
- Judged by direction. **Cover** stops bullets. **Hiding places** (bushes, smoke, nets, dark) only hide.
- Low: crouch and rise. Tall: lean out. Trench: fight from the wall and corners. They move when flanked or when it is destroyed.

**Moving:** walk, run, crouch, crawl, roll, dive, slide, vault, climb, ladders, ropes, slow swimming. Head turns first.

**Danger:** dive from grenades, sometimes throw one back, scatter from shellfire, hear a drone and shoot or dive, warn each other, keep apart.

**Reacting to your strikes is not automatic.** A man runs from a falling call only if he heard the warning, isn't pinned, deaf or busy dragging someone, and is quick enough. Veterans nearly always get clear. Green men often don't. That is why "too close" means something.

**Shooting:** aimed, bursts, suppressing, blind round corners, pistol when hurt or empty, hand to hand with bayonets, rifle butts and trench picks. Jams happen. They shoot less when low.

**Ammunition is shared:** the ammunition bearer or a free man fetches a box and hands it out. They search the dead for ammunition, and take a better weapon if they find one. With none left, a squad falls back to re-arm. Cut off, it may give up.

**Near misses pin them.** A pinned man keeps his head down for a few seconds.

**Talking:** sightings, reloads, wounds, fear, and which side to go round. Shown as small text up close. A one-line **report feed** carries the important ones with squad number and name at any zoom; click to go there. All written in advance, all can be hidden. `[LINE SLOTS]`

### 5.3 Morale
**Steady, shaken, broken.** (*Pinned* is separate: it comes from near misses and passes quickly.)
Fear: losses, flanks, fire, dark, monsters, being cut off, friendly strikes, seeing the dead left behind, being hit, running low on ammunition, and armour close by with nothing to stop it. Courage: leaders, cover, winning, rescues, veterans and elite troops nearby.
Broken men run or hide, and recover near friends. Cut off outdoors, they may surrender to human enemies (section 9). Nobody surrenders inside a building or to the Heave, Lien or Standing.
*Whether the elite troops can break waits for their design (13). They can be pinned.*

### 5.4 Who he is
- A name, a job, a rank, kills, rescues and wounds.
- **Temperament:** four hidden values set at birth: boldness, discipline, patience, quickness. They nudge every choice, so no two men react the same. His card shows one plain word, such as *steady* or *hot-headed*.
- **Ranks:** green, seasoned, veteran, hardened, legend. Higher ranks see sooner, aim better, stay calmer, lead better. They look it, and they fit their own sights and lights. **Rank comes from fighting, rescuing, treating, digging under fire and taking prisoners,** not only from kills.

### 5.5 Proof, by test
Hundreds of small fights run overnight without pictures. Targets for P1:
- 90% of a squad in useful cover within 4 seconds of contact, if cover exists
- Under 1% stuck for more than 5 seconds
- At least half of downed men near friends are reached alive
- Never more than two failed rescue tries for one man without an order
- From P2, the same for vehicles: no driving into rocket range when the gun out-ranges it, and no jams on fences or friends

**A key saves the last 30 seconds** of any strange behaviour as a repeatable test fight.

---

## 6. Drills

*(Each drill as trigger, steps and failure, human and bug: [TACTICS.md](../TACTICS.md) section 4.)*

Real small-unit moves with parts for each man. On **Auto** the squad picks one, and the interface names it and the step it is on. You can choose instead.

| Drill | When | Phase |
|---|---|---|
| **Win the firefight** | First contact | P0 |
| **Pin and go round** | One team shoots, one flanks | P1 |
| **Leapfrog** | Open ground | P1 |
| **Break away** | Smoke, fire, peel back | P1 |
| **Crowd fight** | Swarms: tight line, crossed fire, reload in turns | P1 |
| **Cover the rescue** | Firing while two go out | P1 |
| **Straight in** | Suppress, grenade, charge | P2 |
| **Both sides** | Enough men to go round twice | P2 |
| **Punch through** | Break one point and keep going | P2 |
| **Slip past** | Quietly, unseen, no firing | P2 |
| **Clear the trench** | Corner by corner, grenades first | P2 |
| **Clear the house** | Peek, entry, rooms, stairs, roof | P2 |
| **Cut a lane** | Through wire and mines | P2 |
| **Ambush / Out of an ambush** | | P2 |
| **Two lines** | Defend, drop back, defend again | P2 |
| **Hunt armour** | Unseen, side shot, move | P2 |
| **Clear the tunnel** | Light, shield, flame | P2 |

A drill that is clearly failing is dropped for *Break away*, unless the squad is on **Hold** or **at all costs**.

---

## 7. Combat model [P1 basics, P2 full]

- **Bullets are real** and hit whoever is in the way. They go through thin things. **Friendly fire is always on.**
- **Armour and penetration run from 0 to 10.** *Example: armour 4. A penetration 3 rifle bounces (no damage). Penetration 4 does half. Penetration 5 or more does all of it.* Bounces are seen and heard and can hit someone else.
- **Parts.** Big enemies and vehicles have parts with their own armour: tracks, guns, jaws, cables, anchor stones, crews. Breaking one changes what they can do.
- **Vehicles:** front, side, rear, top. A tank without a track is stuck, not dead.
- **Effects:** burning, choking, corroded (weaker armour), stunned, slowed, deaf, blinded, bleeding, knocked down, soaked, **buried**, clogged (weapon jams until cleared).
- **Wards** stop shots until worn down, then come back. Arc goes through. You can walk through.
- **Shrapnel** from blasts wounds at a distance. Dug-in men are much safer.
- **Ammunition is counted.** In squads, part-used magazines are pooled.
- **Being shot at, smoke, darkness and weather** make soldiers see less and hit less. Nobody aims through thick smoke.
- **Height** helps. **Dug-in vehicles** show only the turret.
- **Being seen** depends on stance, light, nets, weather, noise and whether cloth and paint match the ground.
- **Noise** travels above and below ground. Repeated noise with no people near it stops working as bait.
- **Ragdolls.** Blasts throw people, helmets come off, and survivors find their weapon and go on.
- **Anything dropped from orbit crushes what it lands on:** crates, turrets and vehicles.

---

## 8. Wounds, rescue and medicine [P1 core, P2 full]

**States:** fit, hurt (limp, bad arm, bandaged), down (bleeding, about 90 seconds), stable, dead.

**The wounded** bandage themselves, crawl, call, fire a pistol, use an injector if they have one.

**Friends, without being told**
1. Covering fire, and smoke if they have it.
2. Two go out. One drags, one walks backwards shooting.
3. If that can't work, **a rope thrown from cover**.
4. Treatment behind cover. Anyone can stabilise a man. Medics are twice as fast.
5. Anyone knocked flat gets a hand up from the nearest friend, and **the buried are dug out**.

*Whether friends risk themselves for a downed elite soldier waits for their design (13).*

They follow the squad's casualty setting. After one failed try nobody goes again without smoke, suppression or an order, and a *too dangerous* mark shows over the man. A wounded man can't be used to bleed a whole squad dry.

**Stretcher pairs** come from aid posts, and lift men out of trenches and tunnels. If one of the pair falls, the other drags.
**The Litter** collects several and treats them on the way.
**Recovery:** time in an aid post, then they walk back to their squad. Each time down makes a man weaker for that battle. The third time he needs evacuation.
**Injectors:** instant patch, short burst of speed, then tiredness. Veterans carry them.
**Crews** bail out, fight on foot and make their own way to the nearest base unless ordered otherwise. Pilots eject, and keep their rank if brought home.
**The dead** stay where they fall (section 12.6). Near the Heave, they are a danger.

**Lien:** tow the wreck, recover the ledger (section 12.8).

---

## 9. Prisoners and intelligence [P3; before that, broken human enemies flee]

- Cut-off, broken or wounded humans in the open may give up.
- Prisoners are walked back. They talk a little on the way and more at a **holding post**: where a base was, how many vehicles they saw, a tunnel mouth, a minefield. They only know what that man had seen, so it can be old or partial.
- Holdouts take prisoners **underground**. Getting yours back means going down there.
- Freed men return with their experience. Prisoners can be exchanged or evacuated for a reward. Killing them hurts morale and Claim and is never rewarded.
- **The Lien** impounds people in cages, to be won back. **The Standing** leave them asleep in rings, to be woken.
- Other sources: scouts, drones, radar, terminals, papers, listening posts.

---

## 10. Trenches and fortifications [P0 trench, P1 basics, P2 full]

**Draw it and they dig it,** throwing the earth forward as a lip. The tool can zigzag for you, because a straight trench is deadly once someone gets to the end of it.

**Digging work** is counted in seconds of one ordinary soldier, for each metre, as totals:

| Stage | Work per metre | Gives |
|---|---|---|
| Scrape | 7 | Prone cover |
| Crawl trench | 22 | Crouched cover |
| Fighting trench | 50 | Standing cover, step, corners |
| Timbered trench | 80, plus supply | Survives shelling and wet, slows the Heave |

Diggers count as: soldier 1, engineer 2, Old Hand 3, Plough 40. *So ten Dirts dig 20 m of fighting trench in 100 seconds. The elite troops' figure waits for their design (13).*

**Digging well is now also the defence against liquid and gas:** drains, sumps, a sandbag step, and not putting the kitchen in a dip ([ARTILLERY.md](ARTILLERY.md) 4).

Soil matters: sand caves in, rock is slow, mud floods, scab heals shut, frost needs picks or blasting. Trenches can be shelled flat, flooded, filled, drained, driven over, blown in and captured.

| Build | Purpose |
|---|---|
| Sandbags, concrete wall, gate | Cover |
| Wire, tank traps (drawn) | Slow and channel |
| Mines: people, armour, fire, gas | Marked for you, deadly to everyone |
| Tank ditch, tank pit | Stop theirs, hide yours |
| Machine gun nest, mortar pit, gun pit, missile post | Crewed weapons with limited arcs |
| Bunker | Strong roofed position |
| Watchtower, floodlight, listening post | Seeing and hearing |
| Camouflage net / catch net | Hides from above / stops drones and Chaff |
| Dugout | Safe from shelling |
| Drain, timber floor | Against water, slurry and Slips |
| Field phone | Orders work when radio is spoiled |
| Decoys | Fake guns, tanks, trenches |
| **Buried bomb** (Holdouts) | Hidden. Set off by hand or by weight |
| **Fortified house** | Any building can be boarded, sandbagged and loopholed, and can hold an aid post, store or holding post (holding post P3) |
| **Saved works** | Place your own pattern of trench, wire and guns with one drag |

### 10.1 Pickets [P2]
A small ready-made strongpoint: a short trench, a sandbagged core and six crew slots. **Drag to face it. It must link to a forward base.** Click it to buy crew: machine gunners, spotter, mortar, medic, drone operator, runners. They belong to the Picket and don't clutter your squad list. Pickets are what your front line is made of. Runners carry ammunition from the base. Lose the link and it slowly runs dry.

**Limits:** each base supports three Pickets. Crews cost Manpower and count toward the unit limit. A Picket is strong to the front and weak behind. An emptied Picket belongs to nobody: you can man it if it links to your base, or tear it down. It never blocks your own links.

---

## 11. Underground [P2 tunnels, P3 caves and break-ins]

Tunnels have their own layer and a tile tool. Earth must go somewhere, so digging makes a spoil heap that scouts can spot.

**Pieces:** tunnel, junction, stairs, hatch (hidden, plain or **inside a house**), aid post, barracks, store, workshop, holding post, command room, blast door, charge, listening room, air pump, timber floor.

**Depth:** two levels. *Shallow* is safe from small arms and mortars, not heavy shells. *Deep* is safe from all but the Deep Bore, and costs more air and time.

**Who digs:** Holdouts from the start and cheaply. Registry with engineers after research. Lien bore straight, wide and loud.

**Break-ins:** when two networks meet, the wall opens into a close fight.
**Undermining:** dig below a bunker and drop it.

**Caves:** natural maps made to fit their world's biome: dark, branching, full of nests. **No Overhead** unless you open a shaft to the sky. Supply on foot. Light matters.

**How each enemy attacks digging:** the Heave fills and floods it from below; the Lien shells it, then tows away your guns; the Standing tip it over or lift the roof off; the Holdouts come through a hatch you missed.

---

## 12. Bases, economy and supply [P2; Holdout and Lien columns in 12.8, aircraft pad, holding post and bore rig P3]

Full in Skirmish, The Line and The Long Claim. Operations are light: you land with a stock and whatever you can hold.

### 12.1 Resources
| Resource | From | For |
|---|---|---|
| **Supply** | Trucks, points, salvage, crates | Units, buildings, ammunition |
| **Manpower** | A pool that **always refills slowly**, faster with towns and recovered men | Human units |
| **Authority** | Time, points, objectives | Overhead and elites, **base modes only** |
| **Research** | Research post, samples, captured things | Unlocks in this battle |

**Catch-up:** the side holding fewer points gets better Manpower refill and cheaper Pickets, up to a limit. Goodwill and scrap follow the same rule: a slow refill that never stops, and the same catch-up.

### 12.2 Buildings
Forward base, barracks, vehicle shed, aircraft pad, research post, aid post, supply dump, repair yard, radio mast, anti-air post, holding post, Plot, bore rig (section 19).

- The starting force includes a **Plough**. It builds fastest. Soldiers can build too. Either way **somebody must go there and do it**, under fire if need be.
- Build inside a base's area, shown on the ground. Bases must be a minimum distance from each other and from enemy bases.
- A new base raises your unit limit and opens a road.
- **Each base shows its ammunition stock** and can run dry.
- **Capture** takes at least five soldiers or machines, a minute, and no defenders in the core. Everyone is warned. The first base starts with defenders and a wall.

### 12.3 Roads and trucks
- Supply starts at a **depot on the map edge**. Each base builds a road to the last one.
- **Trucks are your income.** A base comes with one Mule, and you can buy up to three more for it. Longer roads mean slower money and more risk.
- Cut the road or kill the trucks, and everything past that point goes short.
- Soldiers or a Plough can repair a cut road. Broken bridges need engineers, a Span or a Bridge Kit.
- Trucks can be escorted, re-routed, armoured and fitted with a drone jammer.
- The **Pannier** parks behind the line. Squads re-arm from it. It refills itself by a safe route.
- Airdrops are the expensive way round a cut road.

### 12.4 Points
Real places: village square, farm, pump station, strongpoint. Each gives Manpower, supply, sight or something special, and all of them count toward winning.

### 12.5 Research
A short tree for each side, with three branches (people, machines, ground) and choices that exclude each other. It unlocks heavier guns, aircraft, deep tunnels and stronger calls. **Artillery is capped per side.**

### 12.6 The Plot
The Burial Law in play. Registry and Holdouts only.
- Every **Dirt, Holdout or civilian** death costs a little Claim. **Burying your dead in a Plot wins back most of it, never more.** So a death is always a loss, and leaving the body is a worse one. Elite troops count like anyone else until their design says otherwise.
- In modes that don't move the War, read *Claim* as tickets in Skirmish, held ground in The Line, and a region's loyalty in The Long Claim.
- The other side's dead can be handed back, for morale and a better chance of prisoner exchange.
- Each burial steadies troops nearby.
- Near the Heave, unburied dead are raised against you. Large Plots slowly draw it. The game never says why.
- The Standing don't cross a marked grave. The game never says why.
- Plots can be fought over. Names stay on them. You can visit.

### 12.7 Which rules each mode uses
| | Operations, Dig In | Skirmish, The Line, Long Claim | Patrol, Disputed Plot |
|---|---|---|---|
| Overhead limited by | Cooldown and uses. **Free** | Authority and cooldown | Fixed number each |
| Elites limited by | *Waiting for their design (13)* | Authority and a cap | Fixed |
| Bases | Light | Full | None |
| Unlocks carried in | Yes (co-op) | Solo and co-op: yes. **Versus: never** | Never |

Silent operations use their own rules, in 20.1.

**In versus, everyone has the same fixed roster.** No veterans, upgrades or unlocked kit carry in. Only looks do.

### 12.8 How the playable sides differ
| | Registry | Holdouts | Lien |
|---|---|---|---|
| **Strength** | All-round, Overhead, engineering | Tunnels, ambush, surprise | Armour, artillery, theft |
| **Weakness** | Slow, expensive | Weak in the open | Slow to adapt, needs masts |
| **People resource** | Manpower | Goodwill from villages they protect | Scrap from wrecks and stolen goods |
| **Elite** | The elite troops *(to be chosen, 13)* | Old Hands, arriving by tunnel anywhere near a hatch | Magistrate group, lowered by balloon |
| **Support calls** | Tender guns, flights, crates | Racks, catapulted smoke, hidden caches, prepared bombs, borrowed drones | Gavel fire, deliveries, floodlights, jamming |
| **Who calls** | Signaller or leader | Anyone near a field phone or hatch | Any machine linked to a mast |
| **Losses** | Rescue, aid post, burial | Rescue, underground aid, burial | Tow the wreck, recover the ledger |
| **Morale** | Yes | Yes, higher near home | Network instead |
| **Base** | Forward base | Underground, reached by hatches. Its one surface part is an ordinary-looking house that enemies must find | Compound with mast |
| **Buildings and trenches** | Full | Full | Clerks, Porters and Slingers enter and clear them; bigger machines break them open |
| **Special** | Fire drawn on the ground (18.1) | Stacking, traps, prisoners. **Holding fire in cover, they are much harder to see, even up close, until they shoot** | Clamp, tow and reuse enemy vehicles |
| **Last resort** | Deep Bore by bore rig | Deep Bore by tunnel | Deep Bore by towed drill |

---

## 13. The elite troops: to be designed
**The user's decision (4 December 2026)** ✔: everything Gravedigger is out, and the elite troops start again from nothing. They are heavy trench infantry like the rest of our soldiers: thick layered chest, shoulder and shin plates, a sealed full-face helmet, a long armoured coat.

**Two ideas wait for the user's choice,** with looks, kit, weights and costs, in [ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md) section 4:
- **The Beaters** *(recommended)*: walk close behind our own shells and kill the bugs in their holes before they can come up. No craft.
- **The Fettlers:** lay light rails up to a strongpoint and push one heavy thing along them.

Until then every file says only *the elite troops*. In both ideas they are living people, few, proud, and spent without much thought.

### 13.1 Waiting for the elite troops' design
Old rules that only made sense with the coffins, or with soldiers who were already dead. **None of them is in force.** Each is kept here so that nothing is lost by accident. Once the user chooses, each line is answered or struck out.

| Old rule | Was in | What the new design must answer |
|---|---|---|
| Four to a squad, never break, dig five times faster, carry heavy kit | 5.3, 10, 13 | Squad size, nerve, digging, weight |
| Arrive from orbit, steered, about three seconds after the rings appear | 13, 14 | How they get to the fight. *Neither new idea drops* |
| Coffins landing in a pattern (wall, box, spread, on target) | 13 | Nothing, unless they bring cover with them |
| Coffins as walls that stop bullets: sides always, front to the waist, back when shut, skirts closing the gaps | 7, 12.8, 13 | Nothing. The wall of coffins is gone ✔ |
| Crushing landings, and no landing near bases, bridges and pads | 7, 13 | Crates, turrets and vehicles still crush |
| The ride down, seen from inside | 13 | Whether they have a first-person moment at all. *A Walk behind the shells could be one* |
| **The Contract:** six replacements each, then one every 90 seconds, free | 12.7, 13, 20, 30.4 | What limits them. In the colony game, the people in your towns |
| **Replace,** a standard call needing only one living person | 14.3, 30.3 | Whether anything replaces it, so that losing a Signaller never ends a battle |
| Your own named soldier, who carries on as the next one out | 3.1, 3.2 | What you lose when he dies |
| Their dead cost no Claim and win none back, and friends don't risk themselves for them | 8, 12.6 | Their place in the Burial Law. *As living people they would count like anyone* |
| **The second contract:** a dead legend comes back as one of them | 13, PEOPLE.md 4, COLONIES.md 4.3 | Where they come from, and what the town thinks |
| Sleepers in old coffins, as replacements in Silent operations | 20.1 | Another way to replace a loss there |
| Coffin lids, the coffin bay, coffin steering. Coffin fittings: fire, smoke, gas and shock landings, an armed coffin, rockets or trench liner in every coffin, faster replacement, a bigger Contract | 13, 23, 24 | Looks and rooms of their own |
| Three bug lessons learned from their bodies | BUG_LESSONS.md | What their dead teach. *For Beaters: when our guns will lift* |
| *Elite armour* and *Elite craft* in the factory, and the study *Elite craft* | FACTORY_TABLES.md, RESEARCH_TABLES.md | Recipes. They are the old ones under neutral names. *Neither idea needs the craft* |

### 13.2 Fittings that don't depend on them (one per player, shared by the team)
Extra ammunition; extra injectors; stronger limbs; less tiredness; easier rough ground; better night sight; scanner pulse; quicker pick-up; fewer patrols; richer cores; fires go out fast; a Hound with a chosen fit for the squad [P3].

---

## 14. Overhead
[P1 five calls, P2 about 20, P3 most, P4 all]

**Everyday fire belongs to the guns your factory feeds (18.1).** Orbital shelling is the biggest strike there is, and rare: one or two a battle, with bells and 30 to 45 seconds of orange smoke on the spot. It uses the same shapes on the ground as the guns. The cooldowns and delays below are older than this and will be set again *(proposal, [ARTILLERY.md](ARTILLERY.md) 5)*.

### 14.1 Making a call
1. **Pick** one of the **four calls** you brought, or a standard one.
2. **Draw it.** Every call has its own simple **stroke**, drawn on the ground where you want it. A line for bombs, a hook for creeping shells, a closing circle for a drop. The stroke both chooses and aims: it starts where the strike starts and points where it goes. Size is fixed for each call.
3. **A Signaller makes it real.** The nearest one with sight of the place throws a Marker or aims a light. He is standing up while he does it.
4. **Wait.** The ring fills. People who hear the warning run.
5. **It lands,** on everybody.
6. **It cools down,** or a use is gone.

**The skill:** draw it clean and quick and the Signaller is exposed for a third less time. Botch it and he has to start again, in the open. You see him waiting for you. With practice you draw without opening a menu.

**Access and fairness:** a setting swaps strokes for a plain click with the middle exposure time. A stroke drawn while paused counts as a click. Versus uses that middle time for everyone.

**Any squad leader can call,** at twice the exposure time. If nobody can see the target, the call can go in blind and wild.

**Markers** bounce, stick to big things, can be thrown by hand in direct control, and can be shot or carried off. Porters will take them.

### 14.2 What gets in the way
Jammers (mufflers, quiet stones) add delay and scatter, and stop calls completely only within about 30 metres. Storms scatter. Anti-air stops aircraft, not guns. Caves need a shaft.

### 14.3 The list
**Standard, always there:** Replace *(waiting, 13)*; Resupply; Reload flight (send the strike craft home to rearm); Open channel (ask for players); Pick-up; Light (illumination flare).

**Guns.** Long cooldown, no use limit
| Call | Effect |
|---|---|
| Spike | One exact, armour-killing shot |
| Rake | Fast cannon along a short lane |
| Hail | Bursts in the air over light troops |
| Drumbeat | Tight, heavy shelling |
| Long Drumbeat | Very heavy, wide and wild |
| Furrow | Shelling that walks forward. Advance behind it |
| Slow Burn | Wide, lasting fire |
| Choke | Lasting gas that confuses |
| Static | Stuns everything |
| Curtain | Smoke wall |
| Burning Glass | A beam that tracks the biggest target. Few uses |
| Reckoner | Finds the toughest enemy near the mark |

**Flights** (Harrow craft). Quick, few uses, then rearm
| Call | Effect |
|---|---|
| Strafe | Cannon along a line |
| String | Bombs across a line |
| Scatter | Many small bombs |
| Fire, Smoke and Gas String | As named |
| Rocket Pass | Hits the nearest armour |
| Anvil | One very large bomb |
| Thresher Run | Wide bombing you drag to aim. Slow, can be shot down |

**Earthworks.** Ours alone
| Call | Effect |
|---|---|
| Trencher | A line of charges blasts a rough trench in one go |
| Berm | Throws up a bank of earth as instant cover |
| Liner | Drops timber and steel to finish a trench at once |
| Plug | Collapses a tunnel mouth or nest |
| Shaft | Opens a cave or deep tunnel to the sky |
| Flood | Breaks a bank or pipe and fills low ground |
| Culvert | Drops a tunnel section under a road or wall |
| Bridge Kit | A quick crossing |

**Heavy weapon crates** (two of each where sensible; **a friend can take the second**)
Light, medium and heavy machine guns; rotary gun (pack); anti-armour rifle; throwaway rockets, fire rockets and heavy rockets; recoilless gun; twin missile tube; lock-on missile; homing missiles for flyers; airburst launcher; autocannon; grenade launcher; shock grenade launcher; flamethrower; gas sprayer; arc gun; beam cannon; charged plasma cannon; plasma burst gun; needle gun (can overcharge); harpoon gun; breaching hammer.

**Packs:** ammunition; jump; hover; step (short teleport from a Standing find) [P4]; gun, beam, arc and gas drones; hand plate; ward bubble; ward wall; medic; radio (one extra call); **satchels** (stick or throw, set off on command); one carried demolition charge.

**Automatic guns:** machine gun, rapid gun, autocannon, rocket, mortar, shock mortar, gas mortar, arc tower, flame, beam, anti-air. They shoot through anyone in the way.

**Crewed and fixed:** heavy machine gun, anti-armour gun, grenade gun, **guided rocket silo** (one missile, steered by whoever holds the hand sight), ward dome, the four mine types, ready-made bunker, decoy beacon, floodlight mast.

**Machines:** the four Hods, Hound (gun, flame or supply), Bull, Badger, Plough. Limited each battle.

**Morale item:** the **Stake**, a steel Claim marker. Plant it and nearby Dirts stand firmer. It is also a melee weapon.

**Given by missions:** demolition device, drill rig, data unit, Claim pillar, colony guns (after you capture and load them), fuel lifter.

### 14.4 Together
Gas and fire explode. Shock then Anvil. Smoke then a drop. Friends see each other's rings.

---

## 15. Destruction and the lasting battlefield [P1 craters and cover, P2 buildings, P3 rest]

Walls break where hit. Rooms, floors and roofs fall separately, and tall buildings collapse. Rubble shelters, blocks and can be climbed. Trees fall; forests and crops burn. Craters can be fought from. Wrecks stay as cover and salvage. Bridges drop what is on them, and heavy gear drowns. Tanks go through walls. Fuel, ammunition, gas and power react. Water and mud fill low ground. Smoke drifts with the wind. In operations and The Long Claim, a place you return to keeps its scars and graves.

---

## 16. Conditions and modifiers [P2 a few, P3 most]

| Condition | Effect |
|---|---|
| Blizzard, fog, sandstorm, dust | Short sight, quiet approach |
| Extreme cold / heat | Tiredness; beam weapons run cool / hot |
| Electrical storm | Calls scatter, vehicles stall |
| Meteors, volcanic bombs | Warned impacts |
| Acid rain | Armour weakens |
| Heavy rain, flood | Mud, flooded trenches, fires out |
| Fire whirl | Roams and ignites |
| Tremor | Knocks down, collapses weak tunnels |
| Geyser | Throws people and cars |
| High wind | Smoke, gas and Chaff drift |
| Night | Lights and flares. Time can pass in battle |
| **Standing storm** [P4] | Grows until its weather stone is laid flat |

**Gravity is not a condition** ✔. It is 0.9 of Earth's everywhere on Tilth. Weight falls by a tenth and mass doesn't, so nobody leaps about: people can carry about 12 kg more kit for the same load on the legs, lobbed shells fly about 11% further before air drag, and grip and recoil are slightly worse (PLANET.md).

Plants and ground too: bursting pods, deep snow, thin ice, quicksand, clinging brush, stinging vines.

**Battle modifiers:** slower calls; longer cooldowns; one call fewer; **smudged strokes** (strokes are mirrored); heavy anti-air; poor map; more patrols; two enemy factions fighting each other and you; one faction's special version; a roaming titan; low supply; no Dirts; **friendly Dirts fighting across the map**; civilians present; a named enemy commander.

**Civilians** run, hide, follow soldiers who lead them, and can be carried. Those you kill cost Stipend, Claim and morale.

**Friendly Dirts** arrive by Dray in named squads. They fight by themselves, help your wounded, open doors, answer a ping to follow, hold or attack, and answer gestures.

---

## 17. Enemy behaviour
[P1 Heave basics, P2 Heave full and computer-run Holdouts, P3 Lien, P4 Standing]

Rosters are in the bible, sections 6 to 9.

- **Patrols** walk the map. **Sites** (nests, sheds, rings) come in three sizes and keep sending more until destroyed. **Each has an opening that one person can finish with a charge,** a grenade or one very good shot.
- **Alert:** unaware, searching, fighting, calling. Each side has a unit that calls for more, and killing it in time stops the call. Then a cooldown.
- **More arrive by:** upwelling, delivery, rising, hatch.
- **Pressure** climbs with time, noise and objectives, peaks, then eases. Nothing appears in sight, or inside finished works, unless it truly dug there.
- **Every normal unit has a warning sign, a weakness and an answer a Dirt squad can give.** Titans and apex events are exceptions: they need heavy weapons, calls or a plan, and announce themselves.
- **Enemies hurt each other.**
- **Persistent hunters** (Sleeper, Slinger) strike, leave and come back until their source is found.
- **Named commanders** remember how you fight and withdraw when losing.

| Site | Heave | Lien | Standing | Holdouts |
|---|---|---|---|---|
| Makes units | Bed | Assembly shed | Ring | Tunnel barracks |
| Spots and summons | Nurse ground | Mast | Plumb row | Bell tower |
| Spoils calls or map | Dust vent | Muffler | Quiet stone | Jammer van |
| Makes flyers | Seed bank | Crane rack | Skimmer shore | Drone shed |
| Stops aircraft | Seed plume | Flak yard | Skimmer court | Rooftop sky post |
| Hits from afar | Cough mound | Gun yard | Trebuchet court | Rack farm |
| Hidden attackers | Sleeper pit | Slinger post | Skip pair | Ambush cellar |
| Holds or uses people | Grave field | Cage lot | Sleeping ring | Holding cellar |
| Changes the map | Scab heart | Scrap mill | Hinge, weather stone | Minefield |
| Fortress | Great bed | Compound | Great court | Dug-in village |

Destroy the site that stops aircraft, and flights return.

**Crowds** (Crumbs, Scree) always share one simple brain that moves the mass. The nearest 60 to any human get better individual behaviour.

---

## 18. Vehicles and aircraft
[P2 Plough, Mule, Pannier, Litter, Badger, Ox, Midge, Wren, mortars. P3 the rest. P5 Ferry]

**A vehicle left alone acts like a sensible crew.** It fires from its longest useful range, keeps its front to danger, finds low ground, pops smoke, reverses out, and doesn't charge. Vehicle guns out-range infantry rockets in the open. Towns are where rockets win.

- Main gun reload about 7 seconds. Damage by part. Field repair by engineers, full repair at a yard.
- Crews have names and ranks. Abandoned vehicles can be taken.
- **Carriers** pop smoke as troops get out. Squads can **ride on top and shoot**, rockets included, and get hurt up there.
- They crush wire, walls and people. Fuel is not tracked. Ammunition is.
- Branches, nets, sandbags and cage armour cost supply.

**Drones:** the operator is helpless while flying. Give him an area and target types, or fly by hand. His remaining drones are shown. Answers: shooting, diving, nets, smoke, jammers, killing the operator.

**Aircraft** need pads and turnaround time. They dodge and drop flares by themselves. Anti-air comes as missile pairs, Thatches and fixed posts, and it is available before aircraft are.

**Artillery** has its own section, next.

### 18.1 Artillery
**The user's direction** ✔: *"Artillery should be as fun to use as it is in Defilade."* Both sides have it. The whole design is in **[ARTILLERY.md](ARTILLERY.md)**, which wins. In short, and all proposals:

- **Humans: drag a shape on the ground, and twelve seconds later it comes true, all at once, and stays for ever.** Press G, drag, done. Four shapes: *Field* (a block), *Spot* (one place), *Walk* (a wall of bursts that steps forward while squads follow), *Hold* (laid beforehand, falls when somebody crosses the line).
- **Four guns:** Pestle mortar, Drum field gun, Sower rockets, and later the Stamp siege mortar. Crews do the fiddly part.
- **Eyes make it better.** Somebody watching talks each salvo closer. Blind fire works, and never improves.
- **It is made.** Every shell comes off a press and up a line. The tag shows what is at the guns and what is coming.
- **Firing gives you away,** a third at a time, to anyone near enough to hear. Two pits joined by rail let a battery move.
- **Bugs: press on the place, drag towards home.** Their batteries are bodies with a trade at home. They **close** a place with thorns, **fill** it with water or resin, **quieten** it with gas, and open a clean lane for their carriers. They gather nearly all of it up again.
- **What stays:** ours leaves holes and dead ground. Theirs leaves a pond, a hedge and a floor, and the grass is still green.
- **Fire close to your own** is allowed: hold the key one second more. No question, no lecture.
- **First thing to build:** a ten-minute toy with one gun and one drag. If it isn't fun, stop and repair it.

**Holdout stacking:** every vehicle has mounting slots. Fill them with any mix of rocket, gun and sky crews, all firing. Too much weight makes it slow and tippy.

**Lien towing:** a disabled enemy vehicle can be dragged home and used.

---

## 19. The last resort: the Deep Bore [P3]

Late in Skirmish and The Line, a side can sink a **Deep Bore**, a huge bomb driven deep under a target.

1. The **bore rig** is expensive, loud and visible to everyone once it starts.
2. **Three minutes** of drilling. The path shows on the map as the ground humps and cracks toward its target. Destroy the rig to stop it, or dig down and cut the bore.
3. The target's ground cracks, wells empty, animals run. People leave or shelter.
4. Light comes up through the cracks. The ground lifts, a wall of dust and a shock wave roll out, and a district falls into a crater that fills with water.
5. Deep tunnels right under it are gone. Those further off may hold.

**The same cost, time and warning for every side.** The rig, the Holdout digging crew and the Lien drill are each one thing you can destroy. **It can't end a match alone:** a side that loses its last base to it gets 3 minutes and free supplies to set up another. Lobbies can turn it off. The computer commander can use it.

---

## 20. Modes

| | Mode | What it is | Who you can play | Moves the War? | Phase |
|---|---|---|---|---|---|
| 20.1 | **Operations** | Linked missions, difficulty 1 to 10, loadouts, pick-up. Solo or co-op | Registry | Yes | P1 one battle, P3 full |
| 20.2 | **Skirmish** | Build, hold points, break the enemy | All three. Computer enemies include the Heave | No | P2 vs computer, P3 vs players |
| 20.3 | **The Line** | Huge map, live front line | All three | Weekly events only | P3 |
| 20.4 | **Patrol** | One or two squads each, no bases | All three | No | P3 |
| 20.5 | **Disputed Plot** | Short rounds: plant or stop a charge under a graveyard | Registry, Holdouts | No | P3 |
| 20.6 | **Dig In** | Time to dig, then waves | Registry, then all | Yes | P2 |
| 20.7 | **The Long Claim** | Campaign | Registry, with a choice | No | P4 |
| 20.8 | **Proving Ground** | Sandbox | All | No | P0 as our test tool, P3 polished |
| 20.9 | **Editor** | Maps, missions, waves | All | No | P4 |
| 20.10 | **Training** | Lessons in real little fights | Registry | No | P2 |

### 20.1 Operations
1. On the Tender, choose world, region, operation and difficulty.
2. Choose four calls, squad and roles, fitting and Dirts.
3. Choose a landing site.
4. Land. Main objectives, optional ones, places to search, enemy sites.
5. **Pick-up.** Call the Dray to a pad. It arrives after two minutes, and another lands every 45 seconds. Each takes 12 seated and 4 stretchers, wounded first; co-op sends one per player side by side. **They make only as many trips as your force needs, plus one.** Pressure rises with each trip, and the last is announced. On that last flight, the first player aboard starts a 20-second *wait or go* clock that friends can hold. Whoever misses it is left behind. **What is aboard is banked.** An optional objective can open a second, safer pad. Friendly computer Dirts have their own transport.
6. **Battle clock.** At zero the Tender moves off: no more calls, pressure climbs, one last Dray comes.
7. **Results:** objectives, survivors, the dead, rewards, Claim, odd moments.

**Claim:** finishing the objective gives half. The other half is shared across the Dirts you landed with: each one who gets out pays a full share, each one buried pays 60% of a share, and each one left behind pays nothing. Rushing in to die still counts, but it is never the best way.

**Dirts in an operation:** 40 solo; 25 each for two players; 18 each for three; 14 each for four. Plus a squad of elite troops each *(waiting, 13)* and up to 28 friendly computer Dirts. P1 uses 20.

**You lose if** the main objective is unfinished when nobody is left alive and no replacement can come, when it becomes impossible, or when the last Dray leaves. If it is finished and nobody gets out, that is a **half win**: the objective's half of Claim, but no cores or survivors. Losing the elite troops doesn't end it while Dirts live.

**Length types:** *long* (40 minutes), *short* (15, one hard objective, no slack) and *stand* (12, hold or cull).

**Difficulty 1 to 10** adds enemy types, bigger sites, modifiers, better cores and longer operations. Clear one to open the next. Leaving an operation early loses its bonus.

**Silent operation** [P3]. One squad of four, or four players with one soldier each. The Tender can't be seen there, so you get **two calls in total**, whenever you choose. No Dirts. *How you replace a loss waits for the elite troops' design (13).* Every alarm raises the threat for good. Objectives are a set of graves to photograph, a ledger to swap for a false one, or a person to walk out.

### 20.2 Skirmish
**Tickets:** both sides start with a number, and the side holding fewer points loses them steadily. Zero loses. So does having no base, and none being built, for three minutes. Typical match: 35 minutes.
**Setup:** map and size, tickets or last base or no limit, opening calm time, income for each side, unit limit, bans (drones, aircraft, artillery, Deep Bore), commander style and level, weather, day or night. After a win you can keep playing.
**Against the Heave,** its great beds count as its bases, and scab over a point counts as holding it. It has no tickets: you win by destroying every great bed.
**Fixed Force** variant: no bases. Both sides get the same points to buy an army, then fight over the points.

### 20.3 The Line
The front is worked out from who controls each patch of ground. Ground you hold with supply becomes yours. Cut-off pockets weaken. Reserves, artillery and roads are run from the Command Map. Win by taking the enemy's rear base, or by holding more when the clock ends. A tie goes to whoever lost fewer people.

### 20.4 Patrol
Each player picks one or two squads from a fixed list. Win by points held, or by being the last with anyone standing.

### 20.5 Disputed Plot
Best of seven. **A two-minute dig phase** where both sides prepare, then four minutes. Attackers must get a charge under one of two graveyards; defenders stop it. Tunnels are limited to the same length for both. Swap sides. No replacements.

### 20.6 Dig In
Choose an enemy and a place, prepare, hold. Fixed or endless. Between waves: repair, rescue, bury.

### 20.7 The Long Claim
One continent, caught between the Registry, the Holdouts and what wakes underneath. One company of named Dirts.
- **Turns on a campaign map, fights in real time.** Each turn is a few days: move, rest, dig, scout, supply, choose a fight. An enemy commander takes turns too.
- **Regions help:** an airfield makes aircraft cheaper, a mine gives tunnels, a hospital heals faster.
- **Death is permanent.** Soldiers carry rank, wounds, friends and gear.
- **Holdout villages** can be protected, ignored or cleared, and they remember. Alliances are possible.
- Ground keeps its scars and graves.
- Several endings, including changing sides. Normal saves, or one save only.

### 20.8 Proving Ground
Place anything, pause, switch sides, change weather, test calls, set units to never die. **Both sides can be computer-run while you watch with a free camera** [P2, with the commander].

---

## 21. Objectives [P1 two, P2 several, P3 most]

Objectives are **real people doing real things**. Turning a valve takes a person, who can be shot. Carried objects take both hands, can be dropped or thrown, and need escorts.

**Main**
| Objective | In short | Length |
|---|---|---|
| Burn the bed / Break the sheds | Destroy enemy sites | Long |
| Core sample | Place drill rigs, guard them | Long |
| Cull | Hold a spot until they stop coming | Stand |
| Heavy lift | Fuel, align and launch a colony rocket | Long |
| Recover the records | Reach an archive, copy it, carry the box to a mast | Long |
| Fuel run | Pump, turn valves, load the lifter | Long |
| Bring out the settlers | Open shelters, guard the road, load Drays | Stand |
| Bring out the staff | Defend in lines, falling back as gates go | Stand |
| Open the field | Restore a landing field for reinforcements | Long |
| Set the stones | Survey and place Claim pillars in three places, with a person to witness each | Long |
| Wake the big gun | Power a port's gun battery, load it, bring down the Shawl or Lien balloon fleet overhead | Long |
| Titan | Stop a Sinkhole, Shawl or Long Tow [P3], or a Lifted Field [P4] | Long |
| Sabotage | Supplies, crane racks, guns, power | Short |
| Cut the road | Bridge, rail or supply route | Short |
| Hold the town / Take the town | District by district | Long |
| **The Impound** | Break into the Lien's city and take it apart building by building | Long |
| **Break the weather** | Survey the storm from three high points to find its still centre, carry a marked gravestone there, and hold while the ring lies down [P4] | Long |
| Escort | Convoy, drill crawler, slow lifter | Long |
| Cave charge | Fight down a cave, plant, get out | Long |
| Stop the heart | Carry a device through deep chambers against huge numbers | Short |
| Relieve the company | A cut-off group of Dirts is running out of time | Short |
| Bring them home | Recover the dead from an old battlefield | Long |
| Raise the ward | Restore a colony's shield | Stand |
| Take it whole | Capture a machine or officer [P3], or a stone [P4] | Short |
| Photograph the graves | Someone must stand up and photograph several graves | Silent operation |

**Optional:** radar station (shows the map); colony gun battery; any special site from section 17; lost crate with records; research site gone wrong; pirate radio; shelter; broken anti-air; stuck train; ammunition works; unburied dead; live bomb; trapped squad; enemy convoy passing through; sleeping titan; **live cutting** (carry a piece of Heave out while it calls to the rest); second pick-up pad.

**Places to search** [P2]: crashed ship, two-person vault, buried crate, wrecked truck, old trench, lit beacon, farmhouse, roadside shrine, downed aircraft. They hold Stipend, Merit, cores, heavy weapons, packs, Field Notes, logs and trouble. In P2 they hold only weapons, packs, supply, Field Notes and logs.

**Hand puzzles** in direct control, short and under fire: match pressures, tune a signal, align a dish, wire a panel, wind a generator in rhythm, sort index cards. Left to the soldiers, it takes a set time based on skill.

---

## 22. The War [P3 simple, P4 full]

One shared map, and a private offline copy for anyone who wants it.

- **Sectors, worlds, regions.** Regions fall one by one. Cities count most.
- **Claim 0 to 100%.** Won battles raise it, scaled to how many people are playing. Enemy pressure lowers it.
- **Attack** and **defence** campaigns, defence with a deadline.
- **Lanes** link worlds. You attack along them, and a cut-off world weakens. **Take the world an attack comes from and the attack stops.** Players get to argue about that gamble.
- **Enemy moves:** invasions, raids, spreading scab, new versions, Fallow and Turned worlds, whole worlds lost.
- **The Docket:** a shared order for a few days, sometimes a real choice where taking one loses the other. Winning can unlock a new call for everyone.
- **Cases:** three to five linked Dockets over one to three weeks, with branches, stage rewards and a permanent record of who took part.
- **The Allotment:** on a few great campaigns, **every replacement soldier in every battle comes from one shared number.** At zero, everyone withdraws. Every careless death is everybody's.
- **The Great Work:** a giant earthwork the whole community pays into and votes to place: a fortress line, a shaft, a lift, a dam. While it runs, that world gets one of several effects the community pays for: extra heavy guns, blocked enemy reinforcement, free flights, better supply. **It stays on the map for good,** but only one is *manned* at a time: every few days players vote which, and only that one gives its effect, to its own world and those one lane away. Once in a while players may vote to blow one up for a huge effect, and it is gone.
- **World bonuses** for what you hold, such as cheaper crates.
- **Errands:** small personal goals. They stack up if you are away. **Lodge goals** for clans.
- **War Desk:** orders, Cases, history, maps, statistics, lost worlds.
- **Live tools:** the developer can move the map, start events and send broadcasts without a patch. The Lien and Holdouts can **break into broadcasts** and send false orders. `[LINE SLOTS]`
- **Checks:** the War service ignores impossible results.
- **Small numbers are fine.** The War adjusts. **If the servers close, the offline War remains.** Designed for from the start.

---

## 23. Progression and rewards [P3; P2 has a fixed unlocked set]

**No pay to win, no loot boxes, nothing you earned or bought ever expires.**

| Reward | From | For |
|---|---|---|
| **Experience** | Everything | Officer level, titles, opening calls |
| **Stipend** | Battles, searching | Calls, basic kit |
| **Merit** | Objectives, Errands, Dockets, rare finds | Pages in **Kit Books** |
| **Cores:** *Topsoil, Bedrock, Deepstone* | Carried out by a living person. Better at high difficulty | Tender upgrades |

- **Cores are physical.** Drop them and anyone can pick them up. The team shares what gets out.
- **Kit Books:** themed sets of weapons, armour, calls, fittings and looks. Always available, any order.
- **Mastery:** weapons improve with use and open sights, barrels, suppressors (quieter, less reach), magazines, grips, ammunition types and paint.
- **Company roll:** your named people, their records and graves. Dirts killed in Operations are dead. A setting can soften that outside The Long Claim.
- **Looks:** armour paint, helmet and shoulder marks, vehicles, ship rooms, banners, cards, gestures, voices.
- Achievements, records, replays with a free camera [P4].

---

## 24. The Tender [P2 as menus, P3 as a place]

A cutaway ship seen from the game's own camera, with the crew at work.

**Rooms:** war table; armoury; *a ready room for the elite troops (waiting, 13)*; records room; mess (soldiers between battles, emptier after a bad day); Proving Ground. You see your ship's guns flash overhead in battle, and the Dray flies you home with whoever is left, talking or not. Friends can visit and drop from your ship.

**Upgrades are people and rooms, not a shop.** Cores refit a room, and each refit brings a new crew member who changes how it works.

| Room | What its refits improve |
|---|---|
| Magazine | Heavy weapon crates |
| Gun deck | Shelling: tighter, faster, longer |
| Flight deck | Rearming, loads, arrival |
| Plotting room | Call speed, scanning, tighter drops |
| Workshop | Packs, wards, Hods, vehicles |
| Foundry | Automatic guns, mines, emplacements |
| Drafting office | Earthwork calls, digging, saved works |
| Sick bay | Recovery, injectors, aid posts |

---

## 25. Kit [P2 basics, P3 wide]

*(The first set, with shapes, weights and reasons, is [ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md) sections 2 to 3. It wins. The long lists here are what might follow.)*

**Main weapons:** service rifle, carbine, marksman rifle, shotgun, submachine gun, automatic rifle, explosive rifle, silent bolt thrower, beam rifle, plasma gun, arc gun, flame carbine, gas carbine.
**Sidearms:** pistol, heavy pistol, machine pistol, pocket launcher, beam pistol, trench pick, hatchet, shock baton, spear.
**Thrown:** blast, heavy blast, sticky, fire, gas, smoke, shock, stun, anti-armour, knife, decoy, small drone, instant sandbag, seeking mine, stick charge.
**Armour:** light, medium, heavy, with one trait: extra grenades, extra injectors, longer healing, steadier aim, more ammunition, proof against blast, fire, slurry, gas or arc, quiet, longer throws, better scanning, faster digging, may survive a killing hit, stronger limbs, fights on briefly after death, melee, weather, harder to bury.
**Weapon numbers:** damage, penetration, rate, kick, handling, magazine, spread, noise, heat, fire modes.

**Dirts are equipped by squad plan,** not one by one, and veterans add their own touches. Elite troops can be equipped one by one. Holdouts use mixed and captured weapons. Lien units fit modules.

---

## 26. Multiplayer [P2 two-player co-op, P3 four players and versus]

- **Co-op 1 to 4** in Operations, Dig In, Skirmish and The Line. Join in progress, invite, quick match, open channel, crossplay between supported systems, LAN.
- **Versus** 1v1 and 2v2. Ranked when balance is proven [P4].
- **Shares:** each player has their own squads, calls, replacements and supply share, and can give any of them. Control can be lent.
- Friendly fire is on. Vote to remove, block, report.
- Battles scale with players.
- **If a guest leaves,** the computer looks after their troops, and they can return within five minutes. **If the host leaves,** the battle saves and another player can reopen it.
- Text, voice, pings and call-outs, all can be muted.
- **Gestures:** an eight-slot wheel, for one soldier or a whole squad, including paired ones (salute, hand up, share a drink, *striking the number*: bible section 3, a proposal). Friendly Dirts answer, and it steadies them a little.
- **Lodges** with a name, banner and shared memorial [P4].

---

## 27. The computer commander [P2, better each phase]

Runs Registry, Holdout and Lien armies and friendly forces. Goal: **it should feel like a person across the table.** How it decides, what it may know and how it fights are in [TACTICS.md](../TACTICS.md). What each side adds up before it acts is in [DOCTRINE.md](DOCTRINE.md) 6.

**Its nature** *(the direction is the user's* ✔*, the workings are a proposal)*: the human commander leans towards scorched earth, more weight and spent lives, more or less by its temper. The bugs' computer is another mind altogether: it asks what can be carried home, keeps a spare link, and leaves when its carriers are full. Never give one the other's plan.

**Fair:** it acts only on what its soldiers know, with the same income and rules. Harder levels plan better. Only the top level gets extra resources, and says so. After a battle, a chart shows both sides' income and losses.

**Plan:** it picks an aim, such as a road, a point or your weakest Picket; keeps a reserve; chooses when to spend people; and changes the aim when the cost is too high. It protects its own trucks before hunting yours. It adapts to your army and to ground that went badly. It resigns when it can't win.

**Styles:** careful, bold, sneaky, grinding. A careful one shells longer. None of them spares the ground.

**Tested:** does it guard trucks, keep a reserve on its flanks, survive an early rush, and use its drills? A debug view shows what it knows and why it chose.

---

## 28. Interface, learning and access [P1 simple, P2 proper]

**The idea: the interface follows the front line, not the edges of the screen.**
- **Front ribbon** along the top: your line drawn left to right, with each squad, Picket and gun where it really stands. It swells where pressure is building. Click to go there. **Where there is no front** (caves, swarms all round, Silent operations) it becomes a plain numbered squad strip, and you can switch to the strip at any time. Units in reserve, in the rear or underground always sit at its end.
- **Order wheel** at the cursor: only what makes sense for what you point at. Keys for everything.
- **Squad card** beside the selected squad: **people left, big**; separate marks for wounded, pinned, low ammunition, out of action; the drill and its step; settings.
- **Calls** as paper slips on the right, each showing its stroke.
- **Build** opens as a drafting sheet on the ground itself.
- **Stock line** at the lower left: supply, people, Authority, tickets, clock.
- **Report feed** at the lower right. **Map** can dock anywhere.
- Everything can be moved, scaled or hidden.

**It explains itself:** hover a soldier to see what he is doing and why. Cover preview by direction. After losing a squad, a short replay shows how. The enemy guide fills in as you meet things.

**Learning:** five short lessons (move and cover, dig, rescue, calls, push). **Nothing moves on until you have done it, and every text can be read again.** The first three operations add one idea each.

**Settings:** resolution, graphics, window mode, ultrawide, interface size, camera speed and effects density are all separate.

**Access:** all keys change; controller [P3]; text size; subtitles with speaker and direction; colour-blind shapes; hold or press; slow speed; click instead of strokes; less flash, shake and gore; simpler Heave shapes for those who need them; screen-reader labels for menus where the engine allows.

**Languages:** English first, all text in files. **Photo mode** [P3].

---

## 29. Technology and build plan

### 29.1 In plain words
- The **battle rules** and the **pictures** are separate programs inside the game. The rules can run alone, fast, so the computer can fight itself all night and we read the results.
- **Scars are painted into the ground,** not added as objects, so thousands cost little. Weak PCs can thin out wrecks nobody is using as cover.
- **Online,** one player's PC runs the battle and tells the others. Simple and cheap. The War needs one small web service.
- **Maps** are built by rules that place roads, points, cover and water, then check that both sides are fair and every point can be reached. Some maps are handmade.
- Every unit, weapon, call and cost is in a text file that anyone can edit. Mods use the same files [P4].
- Save any time in solo.

**For agents:** plain C# simulation at a fixed 20 ticks a second, no engine types, seeded random, headless runner. Utility scoring per soldier, role-based squad plans, shared influence and cover fields, work spread across ticks. Grid height and mark data sampled by the terrain shader. Buildings as room and wall-piece graphs. Host-authoritative networking with quantised snapshots; no lockstep. Versioned saves from the first build. Crowd bodies use flow fields.

**Engine** ✔ *(decided 4 December 2026)*: C# on BRUTAL, rules and picture both. Reasons and measurements are in [ENGINE.md](../ENGINE.md).

**Speed target:** 200 thinking soldiers and 300 crowd bodies at 60 frames a second on an RTX 3060 at 1080p, and 30 on a GTX 1650.

### 29.2 Phases
Each ends with a question. **If the answer is no, fix it or stop.**

| Phase | Build | Question |
|---|---|---|
| **P0 Proof** | Grey shapes. 20 Dirts, cover, shooting, dragging the wounded, one trench tool, Crumbs and Stoops, overnight tests, a 500-body speed test, rough Proving Ground | Is it interesting to *watch* with no orders? |
| **P1 First playable** | Section 30 | Does a stranger want a second go? |
| **P2 Demo** | Operations in two biomes, Dig In, Skirmish against the computer, bases, Pickets, tunnels, buildings, nine vehicles and weapons teams, computer-run Holdouts (tunnels, ambush, bombs), two-player co-op, training | Do people finish it and tell friends? |
| **P3 Early access** | Lien, all three sides playable, The Line, Patrol, Disputed Plot, versus, four-player co-op, aircraft, full direct control, prisoners, Deep Bore, caves, conditions, progression, the Tender, simple War, Silent operations | Do people still play after a month? |
| **P4 Full release** | The Standing, The Long Claim, editor, full War, all calls, ranked | Is it finished? |
| **P5 After** | Campaign co-op, playable Heave, river boats, bigger battles | What do players ask for? |

### 29.3 Art and sound
- [ART.md](../ART.md) sets shapes and colours. The old `STYLE_ANCHOR.png` is rejected ✔. The look trends towards `art/concept/60_approved_wide.jpg` ✔.
- Show one finished-looking screen before making lots of anything.
- Free kits first, then Blender, then generated models cleaned up in Blender. Price before anything paid.
- Movement decides whether soldiers feel alive: motion-capture libraries, or Kimodo (free, local).
- Guns from licensed recordings. Voices need a real plan; text first is fine.
- Steam asks developers to declare AI-made content. Read its current rules before the store page.

---

## 30. P1, exactly

One map, one operation, solo. **20 Dirts (two squads) and one squad of elite troops *(waiting, 13)* against the Heave. 15 to 20 minutes.**

**In:** the squads, Heave, calls and builds below. Objectives: *Burn the bed* (three beds) and *Core sample* (one rig). Drills: those tagged P0 and P1. A Plot. A scripted Dray. Rough direct control of one soldier: run and tire, dive, shoot prone, reload, injector, grenade, dig, throw the Marker.
**Not in:** tunnels, bases, trucks, player vehicles, online, progression, the War, prisoners.

**All numbers are first guesses, for testing.**

### 30.1 People
**Squad 1:** leader, Signaller, medic, engineer, rocket, two automatic rifles, three riflemen. **Squad 2:** the same, but a two-person machine gun team replaces one automatic rifle and one rifleman. **Elite troops:** *waiting (13).* The numbers below are a stand-in until then. *(The trench suit also changes the armour column and the speeds, and there is no automatic rifle in the first version: ARMS_AND_ARMOUR.md 2, 2b and 8, which win.)*

| | Health, armour | Weapon | Damage | Penetration | Range good / most | Magazine, carried | Shots a second |
|---|---|---|---|---|---|---|---|
| Rifleman, leader, Signaller, medic, engineer | 100, 1 | Service rifle | 34 | 3 | 60 / 140 m | 30, six | 2 aimed |
| Automatic rifle | 100, 1 | | 30 | 3 | 60 / 150 m | 100, three | 8 |
| Machine gun team | 100, 1 | | 38 | 4 | 100 / 220 m | 200, four | 10 |
| Rocket | 100, 1 | Launcher | 450, blast 5 m | 7 | 40 / 120 m | 1, three | one in 6 s |
| Elite *(stand-in)* | 130, 3 | Carbine | 36 | 4 | 45 / 110 m | 40, six | 6 |
| Everyone | | Pistol | 25 | 2 | 15 / 40 m | 12, two | 3 |

**Carried:** 2 grenades each (150, blast 5 m, penetration 3), 1 smoke (8 m, 25 s). Engineers and elite troops: 2 charges (1500, blast 4 m, penetration 8, 5 s fuse). Elite troops: 2 injectors.
**Speed (metres a second):** crawl 0.7, crouch 1.5, walk 2, run 5 for 15 s and then 3.5, dragging 1.
**Sight:** 150 m by day; 50 m for a still person in cover. **Hearing:** gunfire 400 m, digging 60, running 30.
**Chance to hit a standing man at good range:** green 35%, seasoned 45%, veteran 55%. Halve it at most range, halve against low cover, quarter against a trench, halve when shaken, a tenth when pinned. These set the spread; bullets stay real.

### 30.2 The Heave
| | Points | Health | Armour | Speed | Attack |
|---|---|---|---|---|---|
| Crumb | 1 | 30 | 0 | 5 | Clings, 5 a second. Three on one man pin him; buried after 5 s |
| Slip | 4 | 120 | 1 | 8 under, 5 up | Bursts up: 40 and knockdown, once in 10 s |
| Stoop | 5 | 220 | 1 | 3.5 | Grabs at 1.5 m, 15 a second while dragging, under in 6 s unless shot or cut |
| Spout | 10 | 300 | 1 | 1 | One shot in 6 s, 70 m, 4 m splash: slows, clogs, fills 1 m of trench |
| Nurse | 15 | 400 | 2 | 2 | Raises bodies within 15 m, one in 8 s. Upwelling after a 6 s pulse |
| Slump | 25 | 1500 | 2; one side 6 | 6 | 60 and knockdown, crushes light cover, fills 8 m of trench |

- **Slump:** only one side is hard at a time, the one most damaged in the last 2 s. Changing side takes 1 s.
- **Nurse:** a dead person rises as a Stoop, three dead Crumbs as three Crumbs, a dead Stoop as two Crumbs. Each body once. Burned or buried bodies never.
- **Upwelling:** 20 points over 20 s. Closed by a charge, two grenades or Slow Burn. 90 s before the next.
- **Bed:** 3000 health, armour 4. Sends 10 points every 60 s while anyone is within 80 m. Its mouth opens for 5 s each time, and one charge or Spike inside kills it.
- **Pressure:** waves of 30 to 80 points, every 2 to 4 minutes, with 60 s of quiet after each. At most 120 bodies at once.

### 30.3 Calls
All five are available, so any four can be tested together. Hold the Call key and drag. The call starts at the stroke's first point. Only calls you brought can match; no match is a botch.

| Call | Stroke | Delay | Cooldown or uses | Damage | Penetration | Area | Ground |
|---|---|---|---|---|---|---|---|
| Spike | Short tick | 3 s | 75 s | 2500 within 1 m, 300 to 5 m | 10, then 3 | 5 m | 3 m crater |
| String | Straight line | 4 s | 2, then Reload flight (120 s) | 8 bombs of 400, blast 6 m | 5 | 45 × 12 m | 8 craters |
| Furrow | Line with a hook | 5 s | 200 s | 30 shells of 300, blast 5 m, over 15 s | 4 | 60 × 25 m | Craters, fills trenches |
| Trencher | Zigzag | 4 s | 120 s | 250 along the line | 4 | 25 × 6 m | 25 m of fighting trench |
| Slow Burn | Spiral | 5 s | 220 s | 25 a second for 25 s, and 5 s after leaving | Ignores armour up to 3 | 18 m | Burns cover |
| Replace | *Waiting for the elite troops' design (13)* | | | | | | |
| Resupply | Closed square | 6 s | 150 s | Crushes | | 1.5 m | 12 loads |
| Pick-up | Closed triangle | 120 s | Once | | | Pad | |

Blast falls to a quarter at the edge. In a fighting trench take half, in a timbered one a quarter.

### 30.4 Rules
| Rule | Start value |
|---|---|
| Marker | Thrown 45 m, or light aiming to 150 m with sight |
| Signaller exposed | Stands when you start drawing. After the stroke: 3 s if clean and drawn in under 1 s, 4.5 s if readable or clicked. A botch means draw again while he stays up. A leader takes double |
| Signaller hit | Before the Marker is lit (the last 1 s): nothing spent, no call. After: it drops at his feet, comes there, and is spent |
| Killing hit | 65% down, 35% dead. Blast 50/50. Direct Spike or dropped crate: dead |
| Down | 50 health, no armour. Bleeds out in 90 s. Stabilise 8 s, medic 4 s. Enemies prefer standing targets, except the Stoop. Third time down kills, as P1 has no evacuation |
| Buried | 60 s of air, 10 s of digging by one person |
| Morale, 0 to 100 | Starts 70. Shaken under 50: half accuracy, won't advance unless *at all costs*. Broken under 20: runs to a leader or aid post until back above 35. Squad mate dead −12, leader dead −20, own strike within 15 m −15, rescue +10, burial +5. Recovers 2 a second in cover out of contact, 1 more near a leader |
| Pinned | 4 bullets within 1 m, or a blast within 8 m, in 2 s. Lasts 2 to 5 s |
| Build (supply, work) | Trench: section 10. Sandbags 3 and 10 a metre; wire 2 and 5 a metre; timber 4 a metre; machine gun nest 60 and 300; aid post 100 and 400, holds 6 for 60 s each; Plot free and 100, then 20 work a burial. Salvage returns half |
| Stock | 400 supply and a dump of 60 loads. One load refills one soldier. The search site has 100 supply and 20 loads, and is the only income |
| Rig | 10 s to start, 240 s to drill, stops below half health. 1500 health, armour 3. An engineer repairs 30 a second. Gives a core one person must carry to the Dray |
| Elite replacements | *Waiting (13). Was 6, then one more every 90 s* |
| Dray | Scripted, can't be destroyed. First at 120 s, then every 45 s, for as many trips as needed plus one |
| Battle clock | 25 minutes |
| Win | Both objectives and at least one person out. Both and nobody out: half win. Leaving early: loss |

**P1 passes if** 7 of 10 strangers start a second battle unasked, 7 of 10 can tell one story about a soldier, and 8 of 10 can explain how they lost their first squad.

---

## 31. Risks and decisions

### 31.1 Risks
| Risk | What we do |
|---|---|
| **It is enormous** | Phases. P1 is the only promise |
| **Thinking soldiers are hard** | P0 proves it first. Tests from week one |
| **Too busy, too fast** | Pace rules, reasons always shown, Auto everywhere |
| **Slow on normal PCs** | 500-body test in P0, before art |
| **Looks like a copy** | Bible section 14, and the list in COVERAGE.md of what we changed on purpose |
| **Online costs** | Player-hosted, one tiny service, offline War |
| **Explosions hide the fight** | Outlines through smoke, effects slider |
| **Others get there first** | Graves, living ground and two sides with different natures are ours |

### 31.2 The game's name is already in use
- **Dirtside** ✔ is also a series of science-fiction ground-combat tabletop games (*Dirtside*, 1989; *Dirtside II*, 1993; Ground Zero Games). Nothing here comes from them.

It is fine as a working name. **Choose a new public name, or get proper legal advice, before a store page, trailer or public post.** *(The elite troops' old name was also taken, by a Warmachine army. That unit is gone.)*

### 31.3 For the user to decide
| | Question | Recommendation | If not |
|---|---|---|---|
| 1 | Public game title | New name, keep *Dirtside* inside the team | Legal check first |
| 2 | Which elite troops: Beaters or Fettlers ([ARMS_AND_ARMOUR.md](ARMS_AND_ARMOUR.md) 4) | Beaters | Two more ideas, from nothing. Everything in section 13 waits |
| 3 | The Burial Law as the premise | Yes. It ties story and rules together | The Plot and the satire need replacing |
| 4 | ~~The four enemies~~ | *Settled: nine broods of bugs* ✔ *(BUG_WORLD.md), and the Holdouts* | |
| 5 | ~~First enemy~~ | *Out of date. The Sextons come first (COLONIES.md 10.2)* | |
| 6 | Dirts die for good in Operations | Yes, with a softer setting | They recover between battles |
| 7 | Money | One price, no cash shop, bigger paid expansions later | Decide before P3 |
| 8 | Co-op before versus | Yes | Versus needs balance and servers sooner |
| 9 | Draft lines in bible section 15 | Yours to write or clear | |

---

## 32. Plain meanings

| Word | Meaning |
|---|---|
| Airburst | Explodes above the ground |
| Counter-fire | Shooting back at guns you can hear but not see |
| Fire step | The ledge in a trench that you stand on to shoot |
| Fire team | Three or four soldiers inside a squad |
| Hull-down | A tank with only its turret showing |
| Peel back | Leaving one at a time while the others shoot |
| Recoilless gun | A big shoulder gun that blows out of the back instead of kicking |
| Suppress | Shoot near people so they keep their heads down |
| Headless | Running the game's rules with no pictures |
| Host | The player whose PC runs an online battle |
| Tick | One step of the game's rules, twenty a second |
