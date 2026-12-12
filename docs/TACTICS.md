# TACTICS: how both computers fight

Written 4 December 2026. ✔ marks what the user decided. **Everything else is a proposal, and every number is a first guess.**
`design/DOCTRINE.md` says what each side wants. This file says how that looks in a fight, and what the battle code already does. W2 in `PLAN.md` builds from it. **Numbers for guns, shells, gas and floods belong to `design/ARTILLERY.md`.**
**The rule over all of it** ✔: humans burn, destroy and spend lives. Bugs recycle, re-use and depend on each other. Same idea, two different answers.

## 1. Where it comes from, and how far to trust it
Ported from WinterLine's `military-tactics-ai.md`. Its ids (A1 to I1, section J) are kept, so each line can be traced. A copy is in `engine-notes/`. Nothing was dropped without a reason (section 9).
- **It is one commercial channel's analysis,** [Euro Defence](https://www.youtube.com/@EuroDefenceYT): short animated films with sponsors, read from automatic captions. It is not doctrine and shows no sources. Its numbers are its own claims.
- **Confidence:** *high* = said in several films and plain common sense. *Medium* = said clearly in one or two. *Low* = one remark, or only true with modern kit. It belongs to the human idea only. **Every bug answer, and every line marked "Ours", is our own.**
- The 1944 and modern labels are gone. Physics stays: what stops a round, what a driver can't see.
- The channel's maker is building his own top-down tactics game, still early. It is no use to us, and is noted only because the handbook asks.

| The 16 films (read 30 November 2026) | | | |
|---|---|---|---|
| V1 [Trench assaults](https://www.youtube.com/watch?v=zFcpLqhB0EQ) | V2 [Infantry squad](https://www.youtube.com/watch?v=KEHf-l5u3qs) | V3 [Armoured warfare](https://www.youtube.com/watch?v=fG73tjmYSaU) | V4 [Defend any terrain](https://www.youtube.com/watch?v=abH4q5jMW3k) |
| V5 [Defend outnumbered](https://www.youtube.com/watch?v=0SBBCOAjvlM) | V6 [Attack outnumbered](https://www.youtube.com/watch?v=XCiAGx-0XcQ) | V7 [Ambushes](https://www.youtube.com/watch?v=DdY8mHuuQug) | V8 [Encirclement](https://www.youtube.com/watch?v=ZqT6KyjIHAA) |
| V9 [Counter drones](https://www.youtube.com/watch?v=zYZEOp9YiGc) | V10 [Fight at night](https://www.youtube.com/watch?v=XAjz7boqj14) | V11 [Urban combat](https://www.youtube.com/watch?v=EXazyHHmpno) | V12 [Military vehicles](https://www.youtube.com/watch?v=Ap_c9BEfwss) |
| V13 [D-Day defence](https://www.youtube.com/watch?v=Vbr9Ld0Y-wc) | V14 [Defend a city](https://www.youtube.com/watch?v=a5uZZ6gSSoU) | V15 [Logistics](https://www.youtube.com/watch?v=KFHXdPzYnZY) | V16 [Guerrilla warfare](https://www.youtube.com/watch?v=Ag3jmzRJ-6k) |

None is about artillery, medics, withdrawal or winter alone.

## 2. How each side is organised

| | Humans | Bugs |
|---|---|---|
| **One body** | Soldier: stance, cover, aim, fear, wounds | Bug: a trade, a partner, a load |
| **Group** | Squad or crew: roles, two halves, drills, reports | Household (about 125): fighters, carriers, two or more Psybugs |
| **Above it** | One commander with a plan, a clock and a map of reports | Nobody. Linked households share one picture and agree |
| **Knows** | What was seen, heard or told, and how old it is. Reports take time | **What any linked bug sees, at once.** A bug outside every circle knows only its own |
| **Chooses by** | Ground against the timetable, harm done, shells, then people | What can be carried home, less what would burn or be lost |
| **Stops when** | Objective taken, or nobody left to send | Loads are full, or the next minute costs more than it brings |

**Fairness:** nobody acts on what its side hasn't seen or been told. Section 6 lists where today's code does.
**Fear, in one soldier: four states.** It rises with near hits and friends falling, and sinks with quiet, a leader, and friends close by.

| Alert | Pressed | Pinned | Panicking |
|---|---|---|---|
| Does his job | Head down. Shoots badly, still moves when told | Stays in cover. Neither shoots nor moves. Covering fire or a leader frees him | Runs for the covered way back, or freezes. No orders until he is calm |

A linked bug has none of these. It prices the lane again (A1). Wavering and going wild are something else (3.3).
**Gravity 0.9** ✔: a lobbed shell goes about 11% further from the same gun, before air drag. Guns kick and slip slightly more. Running, stopping and turning are no easier.

**Shared systems** (S1 to S6 from the source, S7 to S9 new)

| | What | Humans | Bugs |
|---|---|---|---|
| **S1** | Memory of threats, with age | Squad, then commander by report | The hive's map. A copy goes with anyone who loses the link |
| **S2** | Cover, by direction and material | Can I shoot from it? Does it stop *this* weapon? | Can I get there, lift and leave? |
| **S3** | Danger map of fire, shells and obstacles | Routes avoid it, unless the clock says go | Lanes under fire become dear, and the stream bends |
| **S4** | How easily seen: moving, firing, skyline, noise, group, worn ground. **How a gun is found is one rule for both sides,** in `ARTILLERY.md` | Flash, tracer and shape | Size, dust, light from vents |
| **S5** | Reports and requests | Voice, whistle, field telephone, radio, runner | The hive |
| **S6** | Roles | Leader, gun, helper, launcher, medic, signaller, engineer, marksman | Trades and their partners |
| **S7** | **Links:** how many circles cover each place | A guess, from what was seen and heard (3.4) | Exact, for their own |
| **S8** | **Worth:** what lies where, and can it be carried | Only as something to deny | Ore, shells, wrecks, our dead, theirs, the hurt |
| **S9** | **Liquids and gas** on the real ground (`DOCTRINE.md` 3d) | A danger. Drains and high ground against water. **Against gas, only leaving** ✔ (B7) | A tool that can catch their own too |

**What bugs have learned changes what they do.** Entries below name the lesson in *italics* (`design/BUG_LESSONS.md`). Without it they do a plainer version. **In single player they begin with none** ✔: the first households come on upright and straight at the guns, and only the hive's shared sight, the banks, the tunnels and the partners save them.
In W2 a battle starts with a given list of lessons. Earning them from bodies carried home comes later. Inside one battle they learn only by seeing.

## 3. The link: keeping it, cutting it
✔ The link is psionic, not scent, touch or drumming. Circles come from the **Comb (psy tower)** and the **Beadle (Psybug)**. Being cut off is rare, difficult and the result of poor planning.
Circles, first guess: Comb 250 m, Great Comb (the Hive, their headquarters) 2 km, Psybug 80 m, **Bier (Truck bug)** and **Verger (Hill bug)** 20 m. Inside any circle, a bug is linked to the whole hive.

### 3.1 How the computer keeps its bugs linked
**The spare rule.** For each household, count the links covering its middle. A healthy Comb counts as two, and neighbours' circles count. **Take one away. What is left is its spare.**

| Spare | It may |
|---|---|
| 2 or more | Do anything |
| 1 | Finish what it is doing. Not go further out |
| 0 | Start nothing new. Ask a neighbour to move a Psybug over. No help within about 10 seconds: **lift what is near and turn back** |
| No link at all | Waver (3.3) |

A household has about four Psybugs today and its neighbours' circles overlap, so **losing one normally changes nothing.** This check comes before nerve and before losses. Turning back to keep a spare is good sense to them, not defeat.

**Going out.** Never fewer than two Psybugs. Three or more if the place lies beyond every Comb, or the stay will be long. They keep 35 to 50 m apart, so no one shell finds two, and each still covers everyone. Each walks behind its own **Shoveller (Shield bug)**, in ground no known gun sees, never in the front third, never two in one hollow.
**One hangs back** towards the nearest Comb. If things go wrong, that is the way they turn.

**Where the next tower goes.** Masons (Cement bugs) build, Porters (Basket bugs) feed them. Every possible place is scored:
`+` new ground covered that they work, walk or want · `+` a third of its circle overlaps another · `+` behind a rise, out of reach of known guns · `+` stone and copper already on a trail · `−` living ground spoiled · `−` a guard they can't spare.
- Never in the front line. With 250 m of reach it can stand far back.
- Started once the ground has been quiet for some minutes. **Until it stands, the ground is borrowed.**
- A far nest gets a second tower before it gets its second hundred bugs.
- Plain mounds that look like towers are decoys. They cost a little earth and draw a great many shells.

**Where the rare mistake comes from.** Bold or hungry households will start with one spare less. That is their temper (`Boldness`), and a risk they really took. Under 2 bugs in 100 should ever go wild in a battle between two sensible computers.

### 3.2 How Beadle, Accord and Say grow into this

| In the code now | Becomes |
|---|---|
| **Beadle:** one must be alive for a household to hear others. Each death stuns the whole household for 4 seconds and halves its agreement | **A circle of 80 m.** Losing one costs some spare, not their wits. Remove `shock` |
| **Say:** what a household tells neighbours within `signal` 130 m | **The hive's board,** read by every linked household at any distance. Same fields, plus: links, spare, what is worth lifting here, loads and hurt waiting, what kind is needed, who could lend. A household with no link can't write, so others see its last line growing old |
| **Accord:** a number that grows with time, Beadles, and neighbours who want the same place | **How far the sums agree.** Each linked household adds its own sum for that place. It rises while several are above zero and falls with losses. Below zero they leave. Still nobody's order |
| **Gun, Cost, Heat:** a private map for each household. `Learn` passes on sightings with no link at all | **One shared map,** fed by every linked bug. Scouts beyond the circles must come back inside one. A copy stays with whoever is cut off |
| **Copper:** `signal` 1.6 times | A copper household's Psybugs reach 100 m instead of 80 |

### 3.3 Wild: short, because it is rare
1. **Waver,** about 15 seconds. They stop striking, stop lifting, and walk to the last circle they knew. Any circle that touches them ends it. Most cases end here.
2. **Wild.** No sum, no carrying, no partners, a nerve that never breaks. What each kind does is the table in `DOCTRINE.md` 3b. They attack whatever moved last, never their own kind (the owner, v0.3.9).
3. **Back.** A link calms them in a few seconds. The hive sends one if the way is cheap, because partners are worth more than ground.

### 3.4 How humans use an overreach
**Not a standing plan. An opportunity the commander has to notice.** He keeps a list of links he has *been told of*: Psybugs seen, towers seen, and bearings from signallers, who hear a link as static within about 150 m, give or take 15 degrees. Each entry ages.

| Step | Rule |
|---|---|
| **Notice** | A group is beyond the last tower he knows of. Two links or fewer seen with it for a minute. None known behind it |
| **Doubt** | What he hasn't seen may be there. Below about 60% sure he only watches, and sends a Midge (scouting drone) or marksmen |
| **Prepare** | Every known link gets its own shooter or gun. All hold fire (B4). Shells are registered on the way back |
| **Do it** | All at once, inside 5 seconds. Then a wall of shells between them and home, for as long as the shells last |
| **Afterwards** | Loaded guns, wire, nobody in the open. If the wild ones would run into one of his own towns, he usually does it anyway |

It often fails: there was a third Psybug, or a neighbour's circle reached. A **tower** is a battle of its own, planned like any strongpoint (C1 to C5). The jammer comes after W2.

## 4. The behaviours
Source films and confidence follow each name. Where a line says **Ours,** it is where our humans part from the textbook.
**The seven big problems:** suppression A1 · enfilade B2 · obstacles B3 · depth B1, C6 · finding weak points C1 · encirclement G1, G2 · artillery I1, A3.

### A. Fire and movement
| | Humans | Bugs |
|---|---|---|
| **A1. Suppress, then move** *(V2 V3 V7 V11, high)* | **When:** a known or likely enemy can see the ground to be crossed. The gun, its helper and some rifles stay and fire at the *place*, not only at what shows. The rest rush from cover to cover, the next stop chosen before they leave. Then they change over, with a shout. Never both at once, unless told to rush. Nobody can see the enemy: fire only at a confirmed place. Low on rounds: shorter bursts, fewer rushes. **Ours:** the rush goes on time, even if the fire is thin | They don't frighten the gun. **They close it, and walk under cover that moves.** A Censer (Glue bug) seals the slit. Shovellers go in front, Hurriers (Blade bugs) close behind, others from hole to hole. **Their answer to our suppression:** a linked bug isn't pinned, it prices the lane again. The stream bends to the next fold within seconds, and you can see it bend. They rush a gun as it runs dry *(Waiting for the reload)* |
| **A2. The machine gun owns ground, and firing gives it away** *(V2 V5 V9 V10 V13 V14, high)* | Fires along the enemy's way, not straight at it. Has a main place and a second one covering much the same ground, with a hidden way between. Moves after so many bursts, or when resin or fire lands close. Goes quiet when there is nothing to hit. Moving costs time to pack and set up. A hold order keeps it there, and the player is warned. **Ours:** a doomed gun keeps firing if it buys the hour | Their owners of ground are the Lych (Pit bug), buried where nobody should walk, and the Crucible (Oven bug), who throws fire from a hollow. She glows and smokes when she throws, so after four bursts her Porters lead her to the next hollow, chosen before the first. Unfed, she goes cold in a minute. They go round our guns, not at them *(Fields of fire)*, and want them whole. A gun is good iron |
| **A3. Spread out, even in good cover** *(V1 V3 V4 V9 V10 V11 V14, high)* | A least distance between people, wider under shellfire. At a gap they wait in spaced cover and go through one by one. A bay, dugout or crater takes only as many as fit. If it's full, the next one goes elsewhere. **Ours:** men keep their distance, but whole waves go through the same gap by the clock | Partners must stay close to shield and lift, so they don't spread evenly. **They travel in knots.** A knot is one Shoveller and those behind it, with at least 15 m of empty ground to the next, because howitzer splinters reach about 14 m. They gather in several hollows, never one. Knots join only for the last 40 m |
| **A4. Cover is not the same as hiding** *(V11 V14, medium to high)* | Earth, stone and steel stop things. Hedges, planks and smoke only hide. Stand back from a window, and a step off a hard wall, which throws splinters. **New here:** what stops a round doesn't stop gas, acid or a flood. Against water and acid a roof, a step up and high ground are cover. Against gas nothing is, and a deep crater or a dugout is a trap. **Ours:** hedges that might hide the enemy get burned | Cover is whatever is there and can be used again. A dead Bier is a wall now and iron later. Banks stay standing for the next crossing. **What they're made of decides who goes first:** iron in front, stone to hold, crude never near anybody. Living cover is left standing, and they go round |

### B. Defence
| | Humans | Bugs |
|---|---|---|
| **B1. Depth, and a reserve that hits back** *(V4 V5 V14, high)* | A thin screen in front sees, reports, delays, and leaves by a planned way before it is cut off. The main body sits behind. A reserve, about one squad in five, waits where it can reach most places under cover, and is spent only once. **It strikes when the enemy has come in and got busy.** With bugs, that is when they begin to lift and carry. **Ours:** whatever is given up is wrecked. A post may be told to stay and buy an hour | No lines. **They defend by moving what matters out of reach.** Hidden Lychs notice first. Masons plug galleries. The oldest, the young, the stores and the dead go out by the back. Emptied ground is given up cheaply, with a listener left in it. They stand hard only for what can't be moved in time: a nursery, a name wall, a great Comb. Their blow comes from below, at whoever carries the fuel, while the rest are busy burning. Fighters called from work stop that work |
| **B2. Fire across the front, not out of it** *(V4 V5 V7 V13, high)* | Each gun place is scored by how much of each likely approach it sweeps from the side, and whether it covers the dead ground before its neighbour. No approach without a gun on it. A player sees the arcs and the gaps | **Enfilade needs a line, so they don't make one.** They cross a gun's arc where it is narrowest, Shovellers turned sideways with the shield to the gun, and leave banks standing there. The first gun they seal is the one that covers most others. **Their own enfilade is our trench.** Hurriers enter at a bend and run its length. A heavy liquid poured in at the high end does the same |
| **B3. Obstacles steer them, and fire waits there** *(V4 V5 V10 V13, high)* | Wire slows bodies. Ditches and traps steer great ones. **Wire lies 35 m or more out,** because a Vigil won't cross it and its gas reaches 30. The gaps left open lie inside gun arcs. Guns are **registered** beforehand on gaps and gathering hollows, so fire there comes faster and closer. Shells need seconds to arrive, so **the line that sets them off lies well out in front of where they fall.** Mines too. **Ours:** the ground in front is shelled bare | **An obstacle is stores.** Biters (Chewer bugs) take wire home in small pieces on quiet nights. A commander who notices missing wire has a true warning. In an assault a Bier presses it flat, or a Weaver (Web bug) ropes over it. They make their own gap and never trust ours. Their own obstacles lead us off living ground and onto soft earth where Lychs lie, and are taken in again after use |
| **B4. Hold fire until it counts** *(V4 V7 V10 V14, high)* | **Open when:** enough are inside, or the first reaches a line, or we are found, or a friend is fired on. The leader or a heavy weapon goes first, then all together. Launchers take the first and last great bug. A man under attack may shoot, and green troops open early. **Ours:** an outpost may be left to be overrun so that the ground fills up | They wait for the **right one,** not the most *(Patience)*. Riflemen walk over the Lych. She opens under the ammunition bearer or the signaller. **Open when:** somebody worth carrying is in reach *and* a Porter is near. All move in the same instant, with no signal. If found early they sink, lie still or go home. It is over in half a minute, and nobody is left lying there |
| **B5. Be hard to find, and have a way out** *(V4 V5 V14 V16, high)* | Not the highest ridge or the strongest building: those are searched first. Cover from above. A hidden way back from every post. Worn paths give you away, and our ground already remembers feet. **Ours:** when in doubt they cut down what hides them, for a better view | Doors open inside craters, under banks, behind their own dead. Every hollow has two ways out. No two walk the same line to an ambush. **A Comb can't be hidden,** so it stands behind a rise, among mounds that look like it |
| **B6. Heavy things shoot, then pull back** *(V13 V14, medium)* | An Ox (tank) or Badger (armed carrier) shows only its turret from a hollow or a corner, fires briefly, backs out, and uses another place next time. A hidden answer may be waiting for the obvious move. People stay round it. Two never park together. **Ours:** a stuck tank is burned by its own crew | **No duel.** A great body shows itself for one job: the Verger rises, buries a stretch of trench and goes down. Against a tank they remember where it backed out to, and are waiting there: a Lych, or resin on the track. **Stopped is worth more than burned** |
| **B7. Gas is coming: give up the section** ✔ *(ours, the user's rule. No source)* | They have nothing against gas, so they leave, **by themselves and in order.** A rattle when the Gas bug is 30 m outside its reach: the hurt and the bearers go. At 15 m, half the rifles. When its lids open, a whistle: the gun and the sergeant fire into them for three seconds and run. Along the trench, uphill or upwind, 15 m past the edge. **There they turn round, and the gun owns the empty trench.** Back when the air is clear. Everybody who can shoots at it first, from the side if possible. **Ours:** some are told to stay. The commander picks the greenest squad, when something behind can't be moved in time, the bug is nearly dead, or the hour needs it. Sleepers count as lost, so the trench may be shelled with them in it | **The Vigil takes ground by walking,** so it is the one everybody else looks after. Shovellers in front, Hurriers at its sides, a Biter for the wire, something else to keep the mortars busy, and a fold to within 80 m. Without those it doesn't start. Half dead before its first breath, it turns round. **They choose what they want:** gas alone takes the ground, and a hedge behind first takes the people. Carriers hold their breath and fetch the sleeping. The rest walk in as the air clears, before the men come back *(Where they fall back to: next time a Lych lies on the way out)* |

### C. Attack
| | Humans | Bugs |
|---|---|---|
| **C1. Find the weak place first** *(V1 V6 V8 V12, high)* | Scouts, balloon, Midge, then a probing squad. Each stretch is scored by what is known to cover it, its depth, and who can help it. Only reports count, with their age. **Scouts watch from hiding, and fall back if they are seen.** After a failure he looks again, and tries elsewhere. **Ours:** if the hour comes and the picture is thin, a wave goes anyway, and *that* is the scouting | They ask another question: **what is there for us, and can we carry it home?** Guns that guard nothing are left alone. The weak point is what the others lean on: the dump, the pump, the wire, the stretcher post *(The heart of a works)*. A place that cost them dear is feared, **and their dead lying there pull them back to it** |
| **C2. Cut it off from help, then go** *(V1 V6 V8, high)* | Shells and smoke on the neighbours that can fire in, and on the ways help would come. Guns on the place itself. **A smaller attack elsewhere holds the rest where they are.** The assault leaves **as** the last shells land. Smoke blinds eyes, not the link, so against bugs fire goes on tunnel mouths, trails and towers. **Ours:** the wave may be under its own shells | **Stop feeding it.** First the wire, then the bearers, then the pump. In the last minutes Censers seal the neighbours' guns and doors, water goes into the trench behind, and a Vigil (Gas bug) walks at the section next door, so it empties just as the rush goes in. No clock is needed: the hive knows when the last one is ready *(Silencing guns)* |
| **C3. Crossing: small groups, and never stop at the gap** *(V1 V3, high)* | Small groups, crater to crater, through dead ground and smoke. The one obvious gap is suspect. Stopping there is worse than going on. Pinned men do freeze, and the cure is more fire for them. New craters have to cool, and may hold gas or water: nobody jumps into a hazy one. **Ours:** the next wave leaves on time, whether or not the first is across | Their best skill. Every linked bug knows each gun that was seen and where others died. **The way over is chosen for the way back:** loaded Porters are slow and need gentle folds, so a lane is kept clear for them. Given time, an Underminer (Digger bug) makes the crossing unnecessary |
| **C4. Taking a trench** *(V1 V2 V5, high)* | In at a bend, a broken part or a quiet spot. Hold the way in. One bay at a time: grenade round the corner, then go. Every side door is checked or watched. Stop when people or rounds run low. Then turn the fire steps round, bring up rounds, send back the hurt, keep the way back open. A counter-attack is coming. **Ours:** galleries are burned and blown shut, not lived in. Nurseries too | In at two bends. A Shoveller corks the far end so help can't come, while Hurriers run the bays. **A sealed dugout is dealt with.** Who is inside can wait. Then, in minutes: roof it, turn the step, open a tunnel to it, strip it, take both sides' dead *(Zigzag trenches)*. They stay only where the link has a spare. Otherwise they take the boards too, and go |
| **C5. Strongpoints** *(V13, medium)* | The choices: a tank or gun at the slit; everybody fires at the openings while two close from the blind side with a charge or flame; go round and hit it from behind; or watch it and ask. There may be another behind it. Close assault is one action with a time and a chance, no real-world detail. Against a mound, the vents are the slits. **Ours:** flattening comes first, going round comes last | It is a house they would like to have. Seal slits and doors. Walk a Vigil to the steps and let gas run down: they come out, or they sleep. Take the floor away from below *(Where walls fail)*. **Then wait.** Nobody has to die at a slit. Acid goes on hinges and barrels only if the place is still calling down fire |
| **C6. One main effort, kept moving, not too far** *(V6 V8 V15, high)* | One stretch gets nearly everything, the rest hold thinly. Speed decides whether help comes in time. Keep going while the new ground is supplied and reserves remain, otherwise stop and dig. **Before each step he asks whether it could be cut off behind him.** **Ours:** a commander's temper decides how far he pushes past that. Overreach is the human fault, and the bugs bait it | They concentrate in **time.** Many households, one moment, many hollows, at most four on one place. **Success is when the loads are full, and then they stop.** Their speed is the Porters' round trip. They never go further than their spare link |
| **C7. Anyone can carry on, and everyone knows where to meet** *(V2 V6 V16, medium)* | Every order has an aim, a place and a rally point, with a second one. Each squad knows who leads next. When the leader falls there is a short shock, longer for green troops, then the next carries on with the same aim. Leftovers of broken squads join the nearest. **Ours:** with nobody left who knows why, the last order still stands | **Doesn't fit: there is no leader to lose.** What can be lost is the link (section 3) or a partner. So instead: a Hurrier without its Shoveller joins the next one, and a Crucible without Porters asks for some. Every bug always knows the way to the last circle. That is their rally point |

### D. Surprise
| | Humans | Bugs |
|---|---|---|
| **D1. Ambushed** *(V7, medium)* | Close and from one side: go straight at it. Far, beyond about 50 m: fire back and leave by turns, **not the way you came.** Green troops drop where they are, and pay for it. Caught by a Lych: two pull, the rest fire. **Ours:** afterwards the whole place is burned, ambusher or not | Close: the free ones are on it at once, and the loaded ones keep walking with a Shoveller between. Far: they never shoot it out. They drop into holes, the lane becomes dear for everybody linked, and if the sum is now below zero they go home. The place is remembered |
| **D2. Contact on the way, eyes all round** *(V3 V11, medium)* | Fire back, find cover, report. Then go on, wait or ask, by the order and how bad it is. The order is kept. **After contact somebody still watches each other side,** and the sky and the ground, for Mourners (Bomber bugs) and Lychs | Linked, what one sees all know, so the household has no blind side. The rule matters only outside the circles. There, every third bug looks outward, and they go slower |
| **D3. Quiet is not safe** *(V1 V11, medium)* | Bays, galleries and mounds stay *suspected* until somebody has looked. Come ready, don't bunch. Things left lying are suspicious, dead bugs most of all: a Lych may lie under them. No booby-trap detail. **Ours:** a grenade or flame first, and a look afterwards | Quiet is a question, so somebody small goes to see: a Rider (Tick). **This is where they can be fooled.** A rich store with no guard scores well. The first bait works. If one linked bug sees the trap close, every such place is marked down for days |

### E. Partners
| | Humans | Bugs |
|---|---|---|
| **E1. Big and small look after each other** *(V3 V12 V13, high)* | A tank can't see or hit what is close to its hull. People watch there, the sides and the holes. It stays within their reach and stops when they fall behind or are lost from sight. **In close ground, people get down from vehicles and walk.** **Ours:** late in a push the tank goes on without them | Being together is a plus in their sum, broken partners are a loss. **The strong one waits for the weak one.** Against a tank: Hurriers draw its people off, others come at the hull's blind side, a Weaver and resin stop the tracks *(Inside the shell, Stopping engines)*. Then seal it, wait, and take it apart |
| **E2. One group moves, the other is already looking** *(V3, high)* | A1 again, with two groups of tank and infantry. Breaking it for speed exposes the one in front. **Ours:** guns in the rear can be the group that stands still, firing by the clock | The household that stays behind isn't there to shoot. It lies in the next hollow **to receive:** the first falls back through it with its loads *(Drills)*. Then they change over |
| **E3. Set them down close, then leave** *(V1 V12 V14, medium to high)* | A carrier stops at the last hidden place short of the enemy's reach: a Hurrier's rush, a Crucible's throw, soft ground. Smoke, unload, back away. It stays as cover only while nothing that can hurt it is known. Mules (trucks) never pass the dump. A wrecked carrier can block the only road. **Against a Bier (Truck bug): keep a launcher back for the moment it opens, and hit the hinge.** That catches it and those inside together | The Bier opens in dead ground or at the lip, its hinge turned to friends. **Once it has cost them, it opens only behind a Shoveller** *(Opening behind a shield)*. They wait for ours to open too: people stepping out are people who can be carried. It doesn't leave. It becomes the wall, and then the cart: hurt, dead, iron. **Never comes empty, never goes home empty** |
| **E4. Ask for the right tool** *(V2 V12, high)* | A squad that can't hurt something doesn't attack it. It hides, watches, reports and asks: launcher or missile team, guns, tank, engineers, medic, rounds. Help is guided in and they strike together. It says why. A player can send, change or refuse. **Ours:** the commander weighs the shells before the people | A need is simply known. The nearest free one of the right kind comes if its own sum allows: Biter for wire, Mason for a breach, Censer for cracked plates. Nobody approves it. It is paid for at home, in work not done. **Cut off, they can't ask** |

### F. The hurt, and who is worth hitting
| | Humans | Bugs |
|---|---|---|
| **F1. A wounded man pulls others out of the fight** *(V1 V2 V9, medium to high)* | The nearest medic or friend with a covered way goes. Somebody covers. The rest carry on. No rescue across a known line of fire without smoke or covering fire. After one failed try nobody goes again without help. **Ours:** tender with their own, and it changes nothing. The plan doesn't move, and the enemy's hurt are finished | **The plan changes to cover it** *(Carrying the hurt)*. Porters and Carriers (Body snatchers) go under a Shoveller. A Censer seals wounds *(Mending)*. The order: their hurt, their dead, then those of our dead who would teach something new. The badly hurt lie still and plug a gap. If nobody fires at Carriers, attacks there slacken (the Quiet) |
| **F2. Leaders and radios are targets** *(V2, medium)* | Marksmen and guns prefer a Psybug they can see, and then whoever feeds a Crucible. Riflemen don't hunt them. Own leaders and signallers are picked out only if seen signalling. Without radio, reports go by telephone, whistle or runner, and later | **Doesn't fit as "kill the officer".** They go for the one the others depend on: bearer, pump, signaller *(Listening to wires)*. The signaller is wanted alive and whole, because few bodies teach as much. A man carrying a body is the last one they strike |

### G. Cutting off
| | Humans | Bugs |
|---|---|---|
| **G1. Making a pocket** *(V6 V8, medium to high)* | When a place lives on one road: one force keeps it busy, another goes round and blocks the road with the heaviest thing there, wrecks too, faces both ways, and keeps a reserve in the middle. **Earth isn't closed by a ring.** Galleries must be found and blown, and the tower over it taken. **Ours:** the ring is there to aim the guns | **They take things away until it is alone:** rail, wire, water, one bearer at a time *(The iron road)*. The ring is closed tunnels, low ground under water, and resin on the road. One way out is left open on purpose. An empty town is worth more than a dead one |
| **G2. Inside or round a pocket** *(V8, medium)* | **Outside:** time is on your side. Don't storm early. When you do, go in at one point, split it, take the halves in turn, and watch for relief. **Inside:** everyone to the thinnest place towards home. If that fails, they call fire on themselves. They don't give up to bugs. **Ours:** waiting costs timetable, so they tend to storm too soon | **Outside:** waiting is what they are best at. Each night something is gone. People who run are let go: chasing costs sap and brings little. **Inside:** linked, they aren't really alone. They dig. The oldest go first, then the young. If there is no way, they hide the memory and lie still |

### H and I. Supply and shells
| | Humans | Bugs |
|---|---|---|
| **H1. It runs out, so bring it forward** *(V1 V5 V14 V15, high)* | Rounds are counted. A squad that runs low stops advancing and asks. Bearers and the Pannier (ammunition carrier) bring it. Many small dumps, never all in one room. Hunt the enemy's carriers. The commander digs in when the front squads are low. **Ours:** he notices low shells before he notices low people | They run on sap, and their weapons on what they were fed. Acid, fire, gas and floods run dry, and Porters fill them again. So the lane is loaded both ways. The walk home is counted before they leave. **Our trucks and dumps are the best target there is,** and are taken, not blown up |
| **I1. Hit them while they gather** *(V5 V11 V13, medium to high)* | Several reported groups in a small area, or anything on a registered spot: spend shells there, not on single groups. It breaks their timing as much as it kills. **On a crowd the whole first salvo comes at once, with no single shell first to warn them.** Keep a distance from friends. Under fire: down, and don't regroup in the obvious hollow. **Ours:** ground is shelled before anyone walks on it, and the safe distance shrinks when the sum says so | **Being shelled:** spread, go under, and use the new holes as the way in. Shells cost us, so a few Hurriers moving about in an empty hollow are worth a barrage. They scatter when they hear it coming *(Knowing the stroke)*, and a crowd that does still loses about a third. **Their own** falls on our reserves and the way back, to close it, or to make people leave, never on what they mean to carry or on living ground. How it plays: `design/ARTILLERY.md` |

## 5. Section J again: what was "modern only"

| Idea | Here | Why |
|---|---|---|
| **Night, light and noise discipline, silhouettes, flares** | **In.** Humans: lamps out, flares by plan, shoot at what stands against the light, don't shoot at the first noise. Bugs: come at night, freeze under a flare, and use its light to count us. Crucibles and burning coal shells show in the dark, so they come last | Night is part of every day here |
| **Scout drone** (Midge) | **In.** It is C1's eyes. The operator is helpless while flying. Mourners take it, or they lie still once one linked bug has seen it | In our roster |
| **Attack drone** (Wren), and a drone that waits for a target | **In, few.** One target, then gone. Never a swarm | Shells must stay the star |
| **Hunting the drone's operator** | **In.** For bugs he is one the others depend on | Fits F2 |
| Drones that wait by roads, lay mines or fight drones; drone-only guns; fibre-optic drones | **Out** | They would replace the infantry and artillery fight. Any steady fire brings a Midge down |
| Drone resupply | Later, with the hauling drone | In our lists |
| **Jamming** | Human against human only: the Thatch, after W2. **The link isn't radio, and ordinary jamming does nothing to it.** The heavy psionic jammer is DOCTRINE 3b | Different things |
| **Field telephone** | **In.** Our answer to false signals, and a wire bugs can find | In our lists |
| Thermal sights, night vision, infrared lasers | **Out** | They would take away night, smoke and ambush at once |
| Missile teams that reach far | **In, with vehicles.** For Biers and Vergers. Few, dear, slow to set up | In our roster |
| Armoured carriers with guns | **In:** the Badger (E1, E3) | In our roster |
| **Cover from above** | **In.** Against stones from Mourners, lobbed fire and airbursts. Not against gas | More use here than it was there |
| Decoys | **In, both sides:** dummy guns, dummy towers | Both computers do sums, and sums can be fooled |

## 6. What the battle code does today
Read in `E:/Dirtside-data/wt/join`, 4 December 2026, the newest code. Files are `src/Dirtside.Sim/Battle/BattleSim.*.cs`, settings `data/battle/tactics.json`. I read it and didn't run it.

**Put right before anything is added**

| Found | Where |
|---|---|
| Bugs weigh **every real human lookout post,** seen or not, when they choose a place, a hollow, a scout's way or a retreat | `Agree`, `ChooseMass`, `SendScouts`, `Scouts`, `Retreat`, `DeadGround` |
| Bugs know where every dead human lies | `Burial`, second search |
| The human commander reads squads' true state at once. Only the guns wait for reports | `Command`, against `Tell` |
| A household shares what its members see with no link. Its comment says otherwise | `Learn` |
| One Psybug's death stuns a household, and every rifleman prefers a Psybug. Together that makes sniping them the main way to win, which the user ruled out ✔ | `Kill` in `Fight.cs` and `shock`; `Look` in `Men.cs`, `-35` |
| **No side has a sum.** Bugs weigh guns, cost and distance, never what they could bring home. `docs/reports/battle.md` there says they lose about 80% of an attack | `Agree`, `Attacking` |
| `holdFire` and `spacing` are loaded and never used | `squads` settings |
| People never attack, and bugs never defend | `Order`, `Plan` in `State.cs` |

**Behaviour by behaviour.** *Yes, partly, no* are for people / bugs. **Scene** and **Pair** are explained in section 7. Steps are in section 8.

| Id | People / Bugs | What is there, and what is missing | Test | Step |
|---|---|---|---|---|
| **A1** | partly / partly | `Bounds` swaps halves every 3.2 s, by odd and even numbers, so a gun and its helper part ways, and no next cover is chosen. Shield rows and `Hole` work. Resin scares men but closes nothing | Scene: gun at 200 m, squad crosses 150 m. One half is always still and firing, each rush has a chosen end, less time exposed than a straight run. Bugs: a gun fires down a lane, and half the stream has left it in 10 s | 3 |
| **A2** | no / no | The gun shares its squad's arc. No second place. Bugs notice firing by lookout (`_fired`, `Gun`) | Scene: after N bursts the gun moves to a place seeing 70% of the same ground. Pair: guns live longer. Crucible: never a fifth burst from one hollow | 3, 7 |
| **A3** | partly / partly | Posts are one trench point apart (1.5 m). `spacing` unused. Bug gathering places keep 24 m apart | Scene: a howitzer round on a queue at a gap. Never over 4 people in 5 m, never two knots inside 15 m, fewer hurt than with it off | 3 |
| **A4** | partly / partly | Cover is the real shape (`Footing.Clear`). No material, no hiding | Scene: earth wall beats hedge; hedge beats open ground only for being seen; a crater with gas loses to both | 3 |
| **B1** | yes / no | Outposts, second line, reserve, `Command` and `Spread` work. The reserve goes by numbers, not by moment. No wrecking. **Build 5:** at the base the commander digs a **base line** all round the HQ just outside the influence edge, in depth (support lines behind the threatened sides, communication trenches, a reserve trench, a screen squad), and its reserve hits back a few seconds after a side breaks (`War/Commander.Base.cs`) | Pair: depth holds longer than one line. Scene: reserve goes after they enter, not before. A nest is attacked: stores and young leave before the fighters do | 4 |
| **B2** | no / no | Guns sit at place 1 of each squad | Scene: placed guns cover more of every approach than straight ones, none uncovered. Bugs: the first gun sealed is the one covering most others | 4 |
| **B3** | partly / no | Wire is only drawn. A gun remembers its last target (`SpotX`), which is half of registering | Scene: registered fire is sooner and closer. Bugs: after a quiet night some wire is gone, and is in their store | 4 |
| **B4** | partly / no | `Opened`, `fireFrom` 85 m. No trigger, no shared first shot | Scene: a column walks in, and all open within 1 s of the trigger; green troops are sometimes early. A Lych lets five riflemen pass and takes the bearer | 4, Lych 6 |
| **B5** | partly / partly | Outposts sit in old craters. Everyone has a rear point, not a covered way. Bugs keep own lanes, no second exits | Scene: never the highest point if a lower one sees as much. Every post and hollow has a covered way out | 4 |
| **B6** | no / no | No vehicles. No great bodies but the Bier | Scene: shown under 12 s at a time, never ends in the open, never the same place twice running | 6 |
| **B7** | no / no | No gas, no Vigil. `Retreat` is for bugs. People leave outposts by `outpostLeave`, and that is the nearest thing to copy | Scene: the hurt are out first, the gun is with them and looks back, under 5 in 100 asleep when the ways are open. All back within 20 s of clear air. A squad told to stay stays. Pair: wire 35 m out, and lines lose fewer sections | 7 |
| **C1** | no / partly | Scouts, `Gun`, `Cost`, `Agree`, `Probe` are the best part of the code. They lack worth | Scene: one weak stretch, chosen in 8 of 10 seeds and only after a report. A scout who is seen falls back. Bugs: two equal places, stores in one, and they choose it | 5 |
| **C2** | no / partly | `SprayAt` and `Flank` exist but aren't aimed at the neighbours | Pair: assaults that cut off first lose fewer. Scene: while the holding attack lasts, the neighbours send nobody | 5 |
| **C3** | no / yes | `FindWays`, `Exposed`, `Heat`, `Drop`, `GoBehind`. Missing: the laden way back | Scene: less time stopped at the gap. The Porters' way home is gentler than the way out | 5 |
| **C4** | partly / partly | `Counter` walks in by halves, not bay by bay. Bugs `DropIn`, run along, `Exploit`, then leave. Nothing is turned round or stripped | Scene: nobody alive behind the clearers; steps turned in 60 s; a scripted counter-attack meets a defence facing it. Bugs: far end corked before the bays are run, loads leave within 60 s of quiet | 5 |
| **C5** | no / no | The bastion can't be hurt | Scene: asks for a tank first; the pair comes only from outside the slits' view. Bugs: garrison sealed in, under 5% of them lost | 6, 7 |
| **C6** | no / partly | `partners` 4, `Breach` calls, `Bound`, `spent`. They go on until nobody is left to find | Pair: one main effort beats a spread one, **and in 9 of 10 battles the attacker doesn't make its own pocket.** Scene: bugs turn home when loads are full, with an enemy still in sight | 8 |
| **C7** | partly / n/a | `TakeLead` is instant. No shock, no rally point, no merging | Scene: kill the leader mid-attack; the squad moves on again in 2 to 8 s, by skill | 6 |
| **D1** | no / no | Each man reacts for himself | Scene, near and far: right choice in 8 of 10, and the way out isn't the way in. Bugs: laden ones never stop | 6 |
| **D2** | partly / partly | One `Arc` for a squad; one man in three watches it. Orders are kept | Scene: a second enemy from the side is seen sooner than with it off | 3 |
| **D3** | no / no | `Empty` marks a place done when nobody *standing* is within 16 m | Scene: no bay is called clear unseen. Bugs take a bait once, not twice | 5 |
| **E1** | no / partly | Shovellers and Hurriers keep together, but don't wait | Scene: a tank with people outlives a lone one. In a wood or ruins nobody is still riding. Bugs: partners over 15 m apart under 10% of the time | 6 |
| **E2** | no / partly | `MovedUp`: the second row moves into places left empty | Scene: one group always still and looking. Bugs: a retreat passes through a waiting household | 6 |
| **E3** | no / partly | The Bier opens at 26 m, or when badly hurt, then fights on | Scene: a carrier is in reach under 15 s. A launcher with a Bier in sight waits for it to open, if it isn't about to be overrun. Of Biers that live, 9 in 10 go home with a load | 6 |
| **E4** | partly / no | Guns pick targets from reports. Nobody asks | Scene: riflemen facing a Verger hide, report and ask. Bugs: a breach brings a Mason | 6 |
| **F1** | yes / partly | `Assign` limits helpers, prefers medics, avoids bugs near. Doesn't know lanes or failed tries. Bugs fetch dead in lulls, theirs then ours. No hurt bugs | Scene: nobody enters a live lane without smoke. Bugs: of the hurt within reach, half get home | 6 |
| **F2** | partly / no | Everyone prefers the Psybug. Bugs take the nearest person | Scene: marksman yes, rifleman no; a lost radio delays reports. Bugs: bearer over rifleman at equal risk | 6, riflemen 1 |
| **G1** | no / no | No supply over the ground | Scene: a place with one road. People try to cut it and face both ways. Bugs take road, wire and water first, and one way stays open | 8 |
| **G2** | no / no | Nothing yet | Scene: a besieger waits its least time unless the pocket is weak. A breakout aims at the thinnest side | 8 |
| **H1** | partly / no | One dump, 90 boxes, `Fetcher`. Nothing is brought up to it. Bugs need nothing | Scene: low squads stop and ask. An unfed Crucible is cold in about 60 s | 7, 8 |
| **I1** | partly / partly | `Aim` likes crowds, aims ahead of them, checks friends. Bugs move a shelled gathering (`Shelled`). No bug artillery | Scene: most shells go on massed targets. **Of light bugs that stay under a full shoot, about 8 in 10 are lost. Of those that run when they hear it, about a third.** An empty hollow with a few Hurriers draws a barrage | 7 |
| **Link** | n/a / no | Section 3.2 | Scenes: kill one Psybug of a good plan, nobody wavers. Remove every link: waver, turn back, wild, and a link brings most back in 10 s. One Psybug and no tower: the spare rule refuses. Pair: under 2 in 100 ever wild | 1 |
| **Sums** | no / no | `DOCTRINE.md` 6 | Pair: most bug dead within reach go home. Swap the two sums: battles look wrong at once | 2 |

v0.3.9 adds the chain of command, orders as intent and manned defences: `docs/v039-contract.md`.

## 7. Testing, inside the user's rule ✔
*Test only major changes or large batches. None designed over 15 minutes. Cut at 20.*
- **Scene:** a small fixed fight in `tests/Dirtside.Sim.Tests/TacticsTests.cs`. At most 120 men and 900 bugs, 90 simulated seconds, under 10 seconds of real time. Run only the scenes of the step you built. All of them run once, at integration: about 5 minutes.
- ~~Pair runs and the `"off": ["A1"]` switch~~ struck (the owner, 5 December 2026): no settings switch a behaviour between old and new. A test breaks one rule on purpose inside the test itself to be seen failing once.
- Run through `python tools/run.py --max 20 -- <command>`. Cut off means reported, not rerun.
- `Dirtside.Tool battle --log` writes every choice and its reason. Each new behaviour adds its own `Choice` and `Why`.
- Results between computers are called that. The user watching is the real test.

## 8. Build order for W2
**0 and F come first. The user judges F before any new gun is modelled.** Then 1 and 2, in order. After them, people (3, 4), bugs (5) and shells (7) can go side by side, if one builder owns `State.cs` and changes to it are agreed first.

| Step | Build | Seen working when | Needs |
|---|---|---|---|
| **0** | The `off` switch, a `--pairs` option, a helper for scenes. Repair the unfair readings in section 6 (lookouts, the dead, the commander) | Same battle on 1 and 10 threads, still no allocation | |
| **F** | **The feel of one drag,** on today's battle and with today's guns. **G, drag, six field guns.** Stakes on the ground, the ring that fills, the whole first salvo together, holes that stay, the sound. Nothing else. This brings one small piece of W7 (commands by hand) forward, because two computers fighting can't show whether a drag feels good | **The user plays it for ten minutes and draws a second one without being asked.** If not, change it before going on | 0 |
| **1** | **The link.** Circles on a 64 by 64 map, refreshed as households think. Spare rule, shared map and Say, waver, wild, back. `shock` goes. Psybugs 35 to 50 m apart (today their places are 24 to 42 m behind the household and 16 m aside). Riflemen stop hunting them | The four Link tests | 0 |
| **2** | **Two sums.** Worth map: bodies, wrecks, dump, the hurt. Bugs: `Agree`, `Attacking` and going home use it. People: timetable, harm, shells, lives. A temper for each | Losses fall well below 80%, and they leave with loads | 1 |
| **3** | **People fight well.** S1 to S3 for squads, then A1, A2, A3, A4, D2. Bugs: lanes by price, knots | A squad crosses open ground and nobody calls it stupid | 0 |
| **4** | **Defence.** B2, B3 with real wire and registered spots, B4, B5, B1 with wrecking. A small nest on the map, and the bugs' way of defending it | Either side can be the one attacked | 2, 3 |
| **5** | **Attack.** People leave the trench (C1 to C4, D3). Bugs: worth, laden way back, cork, strip, hold or go | Trenches change hands both ways | 2, 4 |
| **6** | **Partners and tools.** Ox and Badger (E1 to E4, B6), Lych, Verger, Mourner, Underminer, C5, C7, D1, F1 with hurt bugs, F2 | Each fighter does the thing it is for | 5, models |
| **7** | **Shells, fire, floods and gas,** in the order `ARTILLERY.md` gives: few kinds first. I1, B7, the gas, resin and liquid parts of A2, A4, B2, C2 and C5, weapons that run dry (H1) | **The user says it's as fun as Defilade's** ✔ | F, 2, `design/ARTILLERY.md`, liquids on real ground |
| **8** | **The long battle.** C6, G1, G2, H1, the overreach plan (3.4), growing a Comb in battle | 15 simulated minutes, neither side stupid more than once a minute | 5, 7 |
| **9** | Night and flares, then Midge and Wren | The same battle reads clearly at night | 6 |

**Map note for step 1.** The battle map is 600 m across, bugs at one edge, our trench in the middle. A great Comb at home would cover all of it, and nobody could ever be cut off. So give the battle one ordinary Comb, at about x = -260. Its circle ends about 10 m before our trench. **Up to the line they are safe. Beyond it they live by their Psybugs.** No scene or story puts a tower nearer than about 260 m, unless it was grown there on captured ground.

## 9. Changed, left out, and carried over
**Left out, with reasons**

| What | Why |
|---|---|
| Period squad names, weapons and dates | Far future, our own army |
| The channel's "about 3 to 1" for an attacker | One source's claim, and bugs don't count that way |
| Cell structure of guerrillas (V16) | The source left it out too. Its rally points are in C7 |
| Prisoners and surrender | People don't give up to bugs (`DESIGN.md` 5.3). Human against human comes later |
| Booby traps, room fighting | No detail of devices, as in the source. Rooms come after W2 |
| Snow tracks (the source's own addition) | Kept as worn ground in B5. Snow comes with weather |
| Bugs defending in lines, with officers, orders, or sieges for a flag | Wrong for them. What they do instead is in B1, C7 and G1 |

**The source's nine conflicts.** Vehicles against period (1): gone. Carriers as cover (2): E3. The near-ambush charge (3), registered spots and second gun places (4), fire on a trigger (5): D1, B3, A2, B4. Drones (6): section 5. Not storming a pocket early (7): G2. The obvious gap (8): C3. Pull back and try another side (9): C1.

**From the neighbouring WinterLine plans,** so it isn't lost

| Idea | Used in |
|---|---|
| Craters are read from their real shape: back, lip and sides, room for so many. New ones must cool, flooded or burning ones are avoided, nothing protects from above | A3, A4, C3. Gas and water make it matter more |
| Vehicles break part by part: track, gun, sight, crew. Stopped isn't dead. Nothing just vanishes | E1, B6. **Bugs want the stopped ones** |
| An attack order is an aim, and the squad works out how: hit it, hit it from elsewhere, help a little, or watch and ask. A forced order warns first. It says why | E4 |
| Careful, normal, rush. Routes weigh danger. Stragglers rejoin or say why. An exact spot chosen by a player is respected | A1, D2, and W7 |
| Behind a vehicle: reload behind it, one man watches each end and the rear | E3 |
| Ground is yours when you outweigh them there, and supplied if it joins your rear | Humans: C6, G1, and W4. **Bugs use circles and trails instead** |

**Left to others:** everything about the weapons themselves (spreads, reach, batteries a kilometre back, how tough a tower or a Stoup (Flood bug) is) is in `ARTILLERY.md`.

**For the user to decide**

| | Question | Recommendation |
|---|---|---|
| 1 | No night vision or thermal sights for anyone | Yes. Night, smoke and ambush stay worth having |
| 2 | Bugs let running people go | Yes. It follows from their sum, and it is unsettling to watch |
| 3 | Human computer commanders overreach, more or less by temper | Yes. It is the theme, and it gives the bugs something to bait |
| 4 | Only marksmen and guns pick out Psybugs, not every rifleman | Yes. Otherwise cutting links becomes the easy way to win |
| 5 | The commander tells some squads to stay in gas, and picks the greenest | Yes. Cold, sensible, and it is who they are |
