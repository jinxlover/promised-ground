# v0.3.10 plan: human aircraft (third version, every question answered)

12 December 2026. Planning only: nothing in the repo was changed, no war was run. Re-read on `main` at `5fa35370` (v0.3.9, released).
The first version is not in the repo, and nothing in it counts. Studies: `10-what-we-have.md`, `11-strike-craft-study.md`, `12-rts-air-lessons.md`, `13-bugs-and-picture.md`. Where they disagree with this file, this file wins. Where this file disagrees with the owner's words below, **his words win.**
**(answers)** marks what the owner's second set of answers changed the same evening: crews die, no standing strikes, the medics' Lifter Mach 1 (5.7), the names and the sounds. Nothing in this plan waits for an answer any more.
The order: *"plan the next version around releasing aircraft for humans look at the helldivers strike craft and call ins"*. The soldiers' comments are the other half of this version and have their own plan, `21-comments-plan.md`.
**Every number is a first number, lives in `data/` with a settings line, and belongs to the owner.** Re-check every file and line before editing.
**(critic)** Checked the same evening against the owner's eight answers, the code at `5fa35370` and the sums. Every change is marked "(critic)" and listed in section 16.

### The owner's answers, word for word (12 December 2026)
| # | His words | Where it is in this plan |
|---|---|---|
| 1 | *"Airstrip is proper scale, aircraft live in hangers you build as add-ons to the airstrip."* | Section 4, and the aircraft's own sizes in 2 |
| 2 | *"sure"* (strike craft, gunship, lifter now; heavy bomber and drones later) | 2, 11 |
| 3 | *"They can be shot down by a new Anti Air bug that fires heat seeking missiles. It's rare and expensive for the bug side"* | 6 |
| 4 | *"No, airstrikes are decisions the commander makes, they can request an airstrike with speech bubbles and radio calls from you the player but they dont do it themselves"* | 5 |
| 5 | Crews of a shot aircraft. First *"clarify this question I didnt understand"*, then, asked in plain words: *"They die ."* | 7.2. Men carried in a Lifter Mach 1 die too |
| 6 | *"Sparrow, Billygoat, Lifter Mach 1. Those are the new names"* | Everywhere |
| 7 | *"Lands them and ropes, you can choose."* | 5.5 |
| 8 | *"Go find a better sound pipeline and make the sounds and put them in without me checking."* The sound model, its licence and the two judge models: yes | 8.6 and `16-sound-pipeline.md` |
| 9 | May a line you drew once be bombed again and again, without asking you each time? *"No"* | 5.1. **Every strike is his own click. No standing strikes, no automatic ones, of any kind** |
| 10 | May a Lifter Mach 1 fetch wounded men by itself? *"No only when crewed by medics"* | **5.7.** One with a Medic team aboard does. Any other flies only when told, or on a route he set |
| 11 | Rocket bug (our men's name) and Snuffer (its own): yes | 6 |
| 12 | The soldiers' lines as written: yes | `soldier-lines.md`, 5.2. The [LINE SLOT]s stay silent |

---

## 1. For the owner: what you will be able to do

(critic: rewritten; how each works is in sections 2 to 8.)

1. Draw an airstrip at true size, 600 metres long. Men and machines level the ground and lay it piece by piece. At 420 metres light loads can fly already, and you can make it longer later.
2. Build hangars that snap onto its side. Your aircraft live in them, two to a hangar. More hangars, more aircraft.
3. Press Y, then 2 (Caps Lock, then 2, with the W A S D camera), and draw a line on the ground. A Sparrow takes off, flies that line the way you drew it, and goes home by itself. The first burst comes about 40 seconds later if the target is 1 km from the strip.
4. Pick what it drops: cannon, bombs, small bombs, fire bombs, smoke, rockets or one big bomb. Or don't pick, and the crew choose. A longer line brings more Sparrows, up to four.
5. Tell a Billygoat to cover a place or a squad. It hovers over them, goes home to reload, and comes back until you stop it.
6. Send a Lifter Mach 1 with a squad. You choose: land, or down ropes onto a wall or into a trench. Or set a supply route once: ammunition out, wounded men back, again and again. Put a Medic team aboard and that one goes for the wounded by itself.
7. No strike flies unless you click it, every time. Sergeants ask, with a speech bubble up close and one radio line anywhere on the map. One click to look, one click to send, or ignore it.
8. The bugs get one new answer, rare and dear: a Rocket bug that fires heat-seeking missiles. Your crews dive and throw out something hotter to fool them. Find it and kill it, and the sky is yours again.
9. Bugs can crater the strip, steal its iron and burn the hangars. An aircraft shot down comes down where it was hit, burns, and leaves a wreck.
10. Engines, guns, bombs, crashes, the missile and the radio all get new sounds, made and put in without asking you to check them.

---

## 2. The aircraft

| | Job in one line | Nothing else does this because |
|---|---|---|
| **Sparrow** (strike craft) | Hits one line, hard, then leaves | Guns take minutes to walk onto a target and reach only so far; shelling from orbit is dear and comes every 20 minutes |
| **Billygoat** (gunship) | Stays over men and shoots down at what is near them | Nothing of ours fires from above, where a Shield bug's armour is 3.2 and not 5.3 |
| **Lifter Mach 1** (lifter) | Moves men, wounded and ammunition over ground you don't hold | The CX-12 needs a way through, and drops from orbit only go down |

- The names are the owner's and replace the three older farm-tool names everywhere but the studies `10-` to `13-`: `GAME_BIBLE.md` 5.3 and 8.7, `DESIGN.md:482` and `:582`, icons, files. Shown in full: "Lifter Mach 1", never "Lifter" alone on a button. The bible's "aircraft after farm tools" rule (5.3) gets his change written beside it.
- Common to all: black plate, white and orange marks, one orange plate on top (our own guns know us by it, 8.7), paint masks from the start, a crew, **coal-dust engines and brown smoke that hangs behind them.** Never the brown of the old painted sheet of aircraft (`bible_art/05_aircraft.png`, not in the repo).
- Coal is the reason for much below: fuel carried by labourers, smoke you can see, and a fire hot enough for a bug to feel.

### 2.1 Sparrow
- **Bigger than in version 1, because the strip is now true scale.** 9 m was too small for two seats, engine, plate, bombs and wheels. Now **12.0 m long, 10.5 m across, 3.8 m tall, wing 24 m2, 7.5 t full, 6.0 t home and empty, engine 34 kN** (about the size and weight of a real two-seat light attack jet).
- **Practical reason:** bugs mass and move on. A Sparrow brings six bombs to a line the men can see while the bugs are still on it. It flies low because its crew aim by eye.
- **Shape:** blunt eight-sided thick-nosed hull; two crew one behind the other under a slit of thick glass set high; short straight thick wings with a bomb rail each and flaps the whole length of the wing; two 30 mm barrels low in the nose; engine on its back, away from dust and ground fire. **Three short legs with fat soft tyres** and two plate air brakes on the tail, because its field is iron plank on rolled stone. **Model the belly well:** it is the side seen from the ground.
- **Gone from version 1:** the steam ram and the swivelling side nozzles. A true runway does their job.
- **Price of the shape:** it can't leave the ground without 420 m of sound strip.

**Loads.** The cannon is always aboard, three passes. Under the wings one load, two passes (big bomb: one).

| # | Load (player's word) | Job | One pass, 80 m of line | Needs |
|---|---|---|---|---|
| 1 | **Cannon** | Small bugs near our own men. The narrowest, safest load | Two 30 mm, a strip 6 m wide. No craters | Flying |
| 2 | **Bombs** | The all-rounder; buildings, holes, crowds | 6 bombs of 12 kg | Flying |
| 3 | **Small bombs** | A wide loose swarm. Weak on armour | 24 bomblets over a strip 30 m wide | Flying, grenade baskets |
| 4 | **Fire bombs** | Shut ground; burn a wood the bugs hide in | 4 fires along the line | Flying, burners |
| 5 | **Smoke** | Hide men who are pulling out | A wall of smoke along the line | Flying, smoke tins |
| 6 | **Rockets** | Shield, Tunnel and Hill bugs, and the Rocket bug | 6 rockets at the largest armoured bug within 40 m of the line | Flying, rocketry |
| 7 | **Big bomb** | One hard thing: a Hill bug, a warren, a dig | One 250 kg bomb. It sticks in the ground, two and a half seconds pass, then it goes | Heavy bombs; a full-length strip |
| 8 | **From the ship** | The Bombing run you have today, three craft from orbit | As now: 120 m, 12 bombs, 30 shells and 30 coal, 300 s wait | Nothing |

- The big bomb waits because it is let go from 45 m; the slow fuze gives the craft 175 m and lets the bomb bury itself. Its splinters reach 45 m, and the red rings with them.
- **8 is new.** Version 1 took the ship's run away once you owned a strike craft. With a true strip that craters can shut, that could leave a player with nothing. So it stays, in the same tile, never a second button. **(critic)** Its 300 s wait must belong to this load alone: today the wait belongs to the whole row (`_callReady[o.What]`, `BattleSim.War.Overhead.cs:194`), so one run from the ship would shut every Sparrow out for five minutes.
- The jobs are like a known game's because the owner pointed us there; words, shapes, sounds and way of calling are ours. No typed codes, no coloured beam, no pilot's catchphrases.
- **Costs:** 60 iron, 25 copper, 15 steel, 2 people; then shells, coal or rockets for each load hung. Loads are paid for when they are hung, so a ready Sparrow is a strike already paid for. A load taken off goes back to the stores.
- **How it is lost:** two darts of a Rocket bug; Bomber bugs' stones or Blade bugs while it stands on the ground; its hangar falling on it.

### 2.2 Billygoat
- **Practical reason:** men in a trench see the first row of bugs. A gun that stands in the air over them hits the rows behind, from above.
- **Shape (11 m long, 9.5 m across the fans, 3.4 m tall, about 6.5 t):** thin body, so the gunner sees down on both sides; two big ringed fans, 3.2 m across, on arms that tilt, **two engines with one shaft between them** so either can keep both fans turning; rings keep the blades off wire, trees and men; one 30 mm gun on a ball under the chin; a rocket pod on each arm; a lamp beside the gun; skids; sloped plates over the gearboxes.
- **Weapons:** chin gun, reach 250 m, 450 rounds; 12 rockets for armour. It never fires within 8 m of one of ours.
- **Its wind:** fans that small under that weight throw air down at about 50 m/s near the ring. It flattens grass, throws dust, thins gas and smoke below. So it clears bug gas from a trench, and blows your own smoke away.
- **Costs:** 90 iron, 35 copper, 25 steel, 3 people; shells, rockets and coal each time it reloads.
- **How it is lost:** slow, low and hot, so it is the Rocket bug's best target. Three darts.

### 2.3 Lifter Mach 1
- **Practical reason:** a cut-off outpost dies of thirst for ammunition and of wounded men nobody can reach. Wheels can't get there.
- **Shape (15 m long, 11 m across, 4.2 m tall, about 9 t loaded):** a square box with rounded shoulders, wide door each side, a ramp at the back at stretcher height; four ringed fans, 3.4 m, at the corners, each with its own engine, so it stays level while armoured men move about inside; twelve seats, four stretcher racks, rope drums over the doors, a machine gun at each door, broad skids; the medics' white square on the side doors.
- **Loads:** twelve people, or two ammunition crates, or four stretchers and six sitting wounded. With a Medic team aboard (5.7) the four of them take four seats: eight people, or two crates, or four stretchers and two sitting.
- **Costs:** 70 iron, 25 copper, 20 steel, 3 people; coal for every trip.
- **How it is lost:** on the ground with its doors open, or three darts. It leaves 20 s after touching down with whoever is aboard.
- "No drop pods for men" stands. Nobody falls from orbit. The owner has now said men may land and rope from this aircraft.

---

## 3. A strike, from the hand to the crater

### 3.1 One tool
The calls bar already has the click, the drag, the pointing man, the smoke, the red rings and the map. Its second tile changes from **Bombing run** to **Strike** when you have your first Sparrow, and stays so if you lose them all (critic). Two tiles are added, **Cover** and **Lift**: seven of the bar's eight places.

**New work in the hand track, not "already there":**
- A click on the small map does nothing for a call today (`CommandsCalls.cs:55` stops over any panel).
- The bar's number is used as the row's number (`CommandsCalls.cs:60`; `CallMarks.cs:126`) and `CopyCallInfos` leaves out hidden rows (`Overhead.cs:454`). The hand must send `CallInfo.Number`, and the changed tile keeps its place.

| Do | What happens |
|---|---|
| **Y** (Classic) or **Caps Lock** (W A S D), then **2**. Or click the tile | Strike is in hand. A slim row of the eight loads shows beside the bar, each with how many Sparrows are ready with it. Nothing covers anything |
| **Press, drag, let go** | The line. It starts where you press and goes the way you drag: that is the way the Sparrow flies |
| A longer drag | One Sparrow for each 80 m, up to four and up to what is ready |
| **A plain click** | One Sparrow. The crew choose the way: along the bugs' front, not over our men, away from any Rocket bug they know of, quickest home |
| **1 to 8** while Strike is in hand | Picks a load. The same number again: crew's choice |
| **Shift** as you let go | Keeps Strike in hand for the next line. They follow 8 s apart |
| **Right click** or **Esc** | Puts it away |
| Left click on the small or big map | The same, crew's choice of way. Refused with "Ours are there" if any of ours would be inside |

**Crew's choice is only how, never whether.** An armoured bug, rockets; a building or a hole, bombs; a wide swarm, small bombs; bugs among trees, fire bombs; our men close by, cannon. Never smoke, the big bomb or the ship. If no Sparrow has that load hung, the tile says "Hanging fire bombs, 25 s", and the seconds shown always include it.

| Key | Other meaning | Why it doesn't clash |
|---|---|---|
| 1 to 8 | Groups | Only while Strike is in hand, and the loads row is lit while that holds. 9 and 0 stay groups; Ctrl or Shift with a number is always groups. Take them before `Commands.cs:117` |
| 1, 2 | Groups | With **Lift** in hand: Land, Ropes (5.5) |
| 9, 0 while the bar is lit (Y, or Caps Lock with the W A S D camera) | Groups | With a sergeant's request standing: 9 look, 0 send (5.2). With none standing they are groups. (critic) The bar shows seven calls and takes only 1 to 7 today (`CommandsCalls.cs`, `most`), so 9 and 0 are new lines there, before the group keys |
| T | Direct control | Same meaning, on an aircraft under the mouse |

**No new key.** `CONTROLS.md` gets a section 1n.

### 3.2 What you see before the click
- The true line and true width of what will land, an arrow the way it flies, a small mark for each Sparrow coming.
- The man who will point. Bugs inside, counted. **Ours inside, in red rings.**
- The seconds to the first burst, or why not in two or three words: "Nobody sees it", "No Sparrow ready", "No shells", "Strip cut", "Bugs on the strip".
- If a Rocket bug is known near: its dashed ring, and the line's edge turns amber. You may send it anyway.
- It never waits for a second click.

### 3.3 The seconds, worked out again for a true runway
Sums from the aircraft's own weights and speeds (4.1); not run in the game.

| To the first burst | Target 1 km from the strip | 2 km | 3 km | 5 km |
|---|---|---|---|---|
| **Sparrow already circling** (Keep up, 5.3) | **about 17 s** | 26 | 35 | 51 |
| **(critic) Sparrow waiting beside the strip's head,** off the plate, at the end of the lane (the first ready one, unless Bomber bugs come) | **about 39 s** | 49 | 58 | 75 |
| **From a hangar within 100 m of the home end** | **about 58 s** | 68 | 77 | 94 |
| (critic) Each further piece of strip its hangar stands from the home end | 5 s more | 5 | 5 | 5 |
| Each Sparrow after the first in a line | 8 s more | 8 | 8 | 8 |

- **(critic)** The draft stood the waiting Sparrow **on** the plate at the home end, where landings finish: it would have been run into, or shut the strip. It now waits beside it, engine turning over, and needs 3 s to roll on. It still lives in its hangar bay; this is the one on duty. The draft's 58 s from a hangar also forgot that rolling is 6 m/s: 100 m of lane is 17 s, 300 m is 50. So **the first hangars belong near the home end,** and the hangar's ghost shows the seconds from there.
- Version 1 said 15 s. **That was the steam ram's number.** True scale costs 14 s of roll and a slower climb. "Keep up" buys it back for coal, as your own decision.
- The ship's shelling takes 35 s every 20 minutes, its Bombing run 17 s every 5. Sparrows come again and again, and carry what you choose. Each keeps its job.

| Seconds before the first burst | On the ground | In the air |
|---|---|---|
| Any time | The nearest man who sees it is chosen and watches, head down. **(changed)** He doesn't stand up until the craft is close, so he isn't exposed for half a minute, and the bugs aren't warned for half a minute | Rolls, takes off, swings wide on our side |
| 14 | He stands and points (3 s). Killed, the next man does it; nobody left, it is called off | Lining up. If the pointing takes longer it waits over our side, up to 60 s, for this line or your next |
| 11 to 8 | The canister falls; orange smoke. The line fills. Ours inside run out the short way; bugs that see it do too | Drops to its pass height; its shadow runs ahead |
| 3 | Men still near go flat | Pass at 70 m/s, just over a second for 80 m |
| 0 | Bursts march along the line. Pits and burnt ground stay | Climbs away showing its belly. Home, or your next line if it has a load |

- Never less than **8 s** between the smoke and the first burst, so a person playing the bugs can move.
- Bombs leave with the craft that drops them. Lost first, they don't fall there (today all are booked when the smoke starts, `Overhead.cs:285`).
- The bugs' dead under bombs, fire and the big bomb are burnt to ash as today (`AshRing`). Cannon, rockets and smoke leave them, and carriers take them home.

### 3.4 Our own men
Red rings before the click. They run clear by themselves from the smoke on (`CallDangers`; cannon and rocket strips join it). Men in a trench beside it duck. Whoever is left is hit, and counted in the Records as today. A sent request or a map click never fires with one of ours inside.

### 3.5 Home again
- Home when its load is spent, when hit, when nothing is left to bomb, or when you say so. Never circles over the bugs with one bomb left. With a load left and a new line from you, it flies that one.
- (critic) On a full strip it touches down well in, not at the far edge, so its roll ends by the lane near the hangars and it is off the plate in 20 s. Touching at the far edge it would have to taxi 200 m down the runway first.
- It can land with bombs aboard: 440 m of roll at 7.5 t, inside a full strip. On a short strip it drops them on open ground first, away from ours; so does a hurt one.
- **It always says why** it came home without dropping: "Nobody could see it", "Bugs gone", "Hit, going home", "Ours were there", "Rocket bug". On its line in the panel, and by a small mark over the line for a few seconds.

---

## 4. The airstrip and its hangars

### 4.1 How long, and why
Worked out with gravity 8.83 m/s2 and air of 1.22 kg/m3. The bible gives no number for the air; our people breathe it with open faces, so Earth's is taken. A tenth less gravity lowers the take-off speed by about a twentieth and the roll by about a tenth.

| | Sparrow, full (7.5 t) | Sparrow, light (6.6 t: one pass, half its coal) | Sparrow coming home (6.0 t) | Billygoat, Lifter Mach 1 |
|---|---|---|---|---|
| Slowest it can fly, flaps down (critic: half down to leave, all the way to land, which is why 41 is lower than its weight alone gives) | 50 m/s | 47 | 41 | hover |
| Leaves or meets the ground at | 55 m/s | 52 | 47 (52 if full) | straight up and down |
| **Roll** | **392 m, 14 s** | **299 m, 11 s** | **357 m** (full: 441 m), braking at 0.4 g on dry plate | **none** |
| Clear of things 15 m high, from the start | 546 m | 439 m | - | - |
| **So the strip must be** | **600 m** (half as much again) | **420 m** | 420 m | one hangar apron, 30 by 20 m |

- **A full strip: 600 m long, 24 m wide, 6 m of rolled shoulder each side (36 m levelled).** 24 m is a little over twice the Sparrow's span: room to be blown sideways and still stay on the plate.
- **A short strip: from 420 m.** Sparrows leave light from it: cannon and **one** pass instead of two, and no big bomb. Nothing else differs.
- **Longest: 900 m.** It flies no better, but any sound 600 m of it will do, so it takes more craters to shut. A real choice, not a level.
- **Billygoat and Lifter Mach 1 don't need the runway.** Their fans hold them up from the apron. They live here because the hangars, coal, shells, trolleys and menders are here, and because the plate keeps their own wind from blinding them with dust. So **they still fly when the strip is cut, and while it is still being built.** That is worth owning both sorts for.

### 4.2 Does it fit? Checked on the real land
- Maps are 16, 32 and 48 km across and the headquarters stand 7.5 km or more apart. 600 m is little on the map. **In the base it is a lot:** the ship's influence is a circle of 200 m, plus half a metre for each building.
- **So only the home end must lie in your influence.** The rest may run out of it, as trenches do (`NeedsInfluence`, `BattleSim.War.Influence.cs:16`; lines skip it, `BattleSim.War.Build.cs:148`): a strip is ground work. Hangars need only the strip. Neither gives any influence, or they would be a cheap way to spread the base.
- I sampled the game's own land round the ship on 16 maps (8 seeds, small and standard, with the repo's height exporter; no war run) and tried 36 headings from many spots:

| | 420 m | 600 m |
|---|---|---|
| Maps with room | 16 of 16 | **16 of 16** |
| Best place: the deepest cut or highest fill | 0.4 to 0.6 m | 0.5 to 1.8 m |
| Best place: earth moved | 1,500 to 2,500 m3 | 2,900 to 8,700 m3 |
| Places tried that need no more than 2.5 m | 42 to 100% | 3 to 100%. On the roughest maps the player must look for the spot |
| Headings with at least one such place | 36 of 36 | 14 to 36 of 36 |

- That first look left out ore fields and what the player has already built. The second look below counts the ore. The preview shows both.
- **(answers) The hangars fit too: checked, so their depth stays.** Lane 14 m, apron 20 and hangar 22 reach 74 m to one side of the middle line, where the first look went to 18. Looked at again on the same 16 maps: the repo's height exporter, 36 headings, the home end at spots 50 m apart within 200 m of the ship, a 600 m strip. This time ore fields and everything within 80 m of the ship (its next sections) count as taken.

| On the 16 maps | Result |
|---|---|
| Spots tried that take a 600 m strip | 7 to 35 in 100; every map has some |
| Of those, with room for **four hangars on one side** in the ten pieces nearest the home end | **98 to 100 in 100** |
| Hangar places in those ten pieces, both sides together (20 at most) | 18 to 20 on the middle strip |
| The strip that moves the least earth | 10 to 20 places on every map |
| Deepest cut or fill under the four flattest of them | 0.4 to 0.7 m on the middle strip |
| Earth for one of those four | 260 to 470 m3 on the middle strip, 2,500 m3 at the very worst |
| The same look with a limit of 1 m instead of 2.5 | 3 to 18 places: the check can say no |

- So the 2.5 m rule holds for hangars as it does for pieces, and so does the side: **either side, the player's choice.** Lane, apron and floor lie in the strip's own plane; earth is paid as for a piece (the middle one is about 75 team-seconds). Round its open sides the same 6 m of slope.
- About 1 strip in 100 has hardly any room beside its home end. So the strip's ghost shows **on both sides, piece by piece, where a hangar will fit** (green edge) before you let go, and a hangar's ghost says "Too steep", "Ore here" or "In the way".
- A lane must be laid from the home end to the hangar without a gap: a piece whose lane doesn't fit ends that side there.
- Still not counted: what the player has already built. Points were 4 m apart, so a sharp gully narrower than that is not seen.

### 4.3 Placing it
1. Build list, fourth page **Aircraft**: **Airstrip** and **Hangar**. (All twelve squares of the other three pages are taken; `war.json` buildPages and `WarBar.cs:60`.)
2. **Press at the home end, drag, let go.** It lays itself in pieces of 30 m, and the length shows: "420 m: light loads", "600 m: full loads".
3. The ghost lies on the **finished** ground, not the old: a straight plane, at most 1.5 in 100 along, level across. Pieces that need more than 2.5 m of cut or fill are red: "Too steep". 2.5 m is the depth our ground can be dug anyway (`ground.maxDepth`), and 6 m of slope each side keeps the banks walkable.
4. Refused on: water, an ore field, a building, a trench, a bank or a wall of ours, a Ridge or a bug hole, **(critic)** and a spot kept for the next section of the ship (Ages 3 and 4 fall within about 75 m of it). The game keeps those from buildings only, never from lines (`AgeSpot`, `BattleSim.War.Ages.cs:132`), so the strip asks for itself, for all its length, and a section that finds its spot taken must look further. Trees under it and 12 m beside it are cleared as it is levelled.
5. **One end must be open:** nothing of ours taller than a twelfth of its distance, 30 m to each side, for 300 m out. The ghost shows the cone and names what stands in it: "Block in the way". If only one end is open they use that one both ways.
6. Walls and wire go round it. 600 m is long, and so is its far end from your guns. **Where it points is the decision:** behind the ship is safe and slow, toward the front is quick and raided.

### 4.4 Building it
- **(critic)** A line of ours may be at most 300 m today (`builders.longest`, refused in `BattleSim.War.Build.cs:152`) and steps every 10 m (`lineStep`). The strip has its own longest (900) and step (30) and must not change those two, or every trench and wall changes with it.
- Like a trench line: cut into stretches (`LineStretches`, up to 64), one team to a stretch, **from the home end outward**, by Engineers, labourers or the Construction Vehicle (as fast as several teams, its line work today).
- **Three stages you can see:** earth cut and filled, bare and brown; stone rolled in; iron planks pinned down, one by one.
- **A piece:** 4 iron, 8 stone, 60 team-seconds, and 1 more for each 5 m3 of earth. Full strip: 80 iron, 160 stone.
- **It opens as it grows.** A hangar may go up as soon as the piece beside it is laid, so Billygoats and Lifter Mach 1s can work first. Sparrows fly light from the 14th piece, full from the 20th.
- **Longer later:** Airstrip in hand, press on either end and drag on. It only goes straight on. The old part stays open meanwhile.
- **More than one strip** is allowed, no number fixed.
- New in the ground: one operation, **Level** (a long box set to a plane with sloped sides), beside Crater, Trench and Fill, through the same record so a guest's ground does the same (`GroundOpKind`, `BattleSim.Ground.cs`). **(critic)** One operation for each piece, never one for the strip: a guest drops any change longer than 256 m and any kind after Scorch (`src/Dirtside.Sim/Online.cs:122`, `:125`), and his ground would no longer match, without a word.

### 4.5 Hangars
- **One kind.** It holds **two aircraft of any kind,** one in each bay. Two kinds of shed for three aircraft would only be a trap to build the wrong one.
- **It snaps to the strip's long side, one to a piece, either side.** 30 m wide (one piece), 22 m deep, 9 m tall. Between it and the strip: an apron of 30 by 20 m, and a lane 14 m wide along the strip back to the home end, laid with it. So aircraft rolling out never block the runway.
- **Reason and shape:** a thick earth-banked wall between and around the bays, so one burning aircraft doesn't burn the next; an iron roof over the back two thirds only, held by slanted ribs, because smoke and steam must get out; **no doors, so the noses always stand out in the open.** You count your aircraft from above without opening anything. A lamp over each bay: lit, ready; blinking, loading; dark and empty, out or gone.
- **Price it pays:** open in front, so stones and Blade bugs get in; full of coal and shells, so it burns well.
- **Cost:** 45 iron, 10 copper, 20 stone, 10 steel, 3 labourers. With fewer, loading is slower; with none, nothing is loaded. Its own small store: 120 shells, 80 coal, 24 rockets, filled by carriers from the shared stock as a works is.
- **Aircraft are put together in an empty bay** (Make tiles on its panel, letters as every making building; right-click keeps making, so losses are replaced while stores last).
- **More hangars = more aircraft, and the rules fix no number.** What slows you is real: people for crews and labour, iron, coal, and **the strip itself: one take-off every 8 s, 20 s for each landing.** About six Sparrows flying without pause keep one strip busy. Then you build a second strip. (A list in a program must end somewhere: 64 aircraft, 32 hangars, past what a colony can feed. Its end says "No room for more" plainly.)

**Turn-round, where you can see it:** it lands, rolls in along the lane, turns on the apron and is backed into its bay by a hand winch. Labourers push trolleys out of the store: coal into the back, cannon belts into the nose, bombs hung in pairs under the wings. It mends under the roof. About three minutes from one strike to the next when the target is near. One aircraft loading never stops another.

| Who goes first | Why |
|---|---|
| 1. Coming in hurt or out of coal | It can't wait |
| 2. Taking off for a strike you called | You are waiting |
| 3. Coming in | Each can circle 3 minutes. One that has waited 60 s goes before 2 |
| 4. Keep up | No hurry |

They take off outward from the home end and land toward it, so both rolls end or begin near the hangars. Sparrows on one line start 8 s apart, one behind the other down the strip.

### 4.6 When it goes wrong
| What | Then |
|---|---|
| **A crater** 1 m or more across in a piece, ours or theirs, or a hole from below. (critic) **Listen in `GroundCrater` itself** (`BattleSim.Ground.cs:32`), not in `CraterNoted`: that one is never told of most holes the bugs dig (Pit bugs, tunnel mouths), so a strip could have had a pit in it and still been "whole" | That piece is out. **One rule covers it all: Sparrows need an unbroken 600 m to fly full, 420 m to fly light.** A full strip hit near one end still flies light; hit in the middle, not at all ("Strip cut") |
| **Mending** | The nearest labourers and Engineers fill it without being told, as they mend anything: 20 team-seconds, 1 iron, 2 stone a piece. The piece that opens the most strip first. (critic) Builder bugs heal old craters outside your influence (`BattleSim.War.Heal.cs`); not ones in a strip |
| **Chewer bugs** | They lift the planks and carry the iron home, as they strip wrecks today. A raid with no explosion at all |
| **Bugs on it** | Nobody rolls or lands. Aircraft in the air circle over the ship. The panel says "Bugs on the strip". You may call a strike on your own strip |
| **Our own men and trucks** | They cross anywhere, and wait at the edge while a lamp at the piece is red (a roll within 12 s). An aircraft never starts with somebody on the plate; one coming in goes round again. Men under fire don't wait. **It is not a road** in the way maps, or every carrier would walk down it |
| **A hangar falls** | What is in its bays is hurt with it, usually lost. On the apron it lives. An aircraft out flying comes back, stands on the lane and can't load or mend until a bay is free; the first free bay takes it |
| **No strip to come home to** | A Sparrow lands on the longest sound run, else wheels up beside it: lost. The others set down on any apron or by the ship |
| **Deconstruct** | Refused for a hangar with aircraft in it ("Aircraft inside"), and for a strip piece with a hangar on it |
| **Night** | Two rows of lamps along the strip, lit only while something rolls or lands. Light draws bugs |

### 4.7 Seeing it all
- Click the strip or any hangar: one panel. The strip as a bar at the top, its broken pieces dark; under it each hangar's two bays: kind, load, what it is doing, seconds, why. **Keep up: 0, 1, 2** (5.3). Click an aircraft to fix its load, or leave it to the ground crew, who mix them.
- Far out, the strip is the clearest line in the base. Its sign shows one number: ready aircraft.

### 4.8 Ages and research
| Age | Research | Gives |
|---|---|---|
| 3 | **Flying** (new; needs Age 3, steel) | Airstrip, Hangar, Sparrow, cannon and bombs |
| 1 to 3 | Grenade baskets, smoke tins, burners, rocketry: all exist | With Flying: small bombs, smoke, fire bombs, rockets |
| 3 | **Lifter Mach 1** (new; needs Flying) (critic: was "Lifters") | Lifter Mach 1 |
| 4 | **Gunships** (new; needs Flying, Age 4) | Billygoat |
| 4 | **Heavy bombs** (new; needs Flying, charges, Age 4) | The big bomb |
| 4 | **Ground crews** (new; needs Flying, Age 4) | Loading a quarter quicker, one more pass of every load but the big bomb |

Five cards: places in the tree, icons, and rows in `war.json` humanAi.research, or the computer never learns them.
**Crews** are people of the colony and count in the population: 2 in a Sparrow, 3 in the others.

---

## 5. The commander decides, the crews do the rest

**The test for every line:** make the order, look away for two minutes, and it goes as well as if you had watched. **And his answers 4 and 9: nothing flies at the enemy unless you clicked it, that time.**

### 5.1 Every standing order, looked at again
| In version 1 | Who decides | Now |
|---|---|---|
| **Answer squads: None, Half, All** | The troops | **Removed,** with its panel row, its data and its marks. Replaced by requests (5.2) |
| **Gunship with no order covers the field when bugs come near** | The aircraft | **Removed.** Want that? Cover your own strip, once |
| **Lifter with no order fetches wounded** | The aircraft | **Only one with a Medic team aboard** (answer 10; 5.7). Any other: the sergeant asks, you click, or your route does it |
| **A line bombed again and again once you had drawn it** | You, beforehand | **Cut** (answer 9). No key, no tile, no mark, no data. The guns keep their own order of that kind; it was never about aircraft |
| **Cover a place or a squad** | You | Kept: it is an escort you send to a place, not a strike. Inside your circle the gunner picks targets; he never leaves it. See 12 |
| **Supply route** | You | Kept |
| **Keep up** | You | New (5.3) |
| Ready aircraft leave the ground when Bomber bugs come | The crew, to save the aircraft | Kept. They circle over the ship and fire at nothing |
| Crew's choice of load and way in | The crew: how, not whether | Kept |
| Ground crew mix the loads | The ground crew | Kept. Getting ready isn't striking |
| A load left over flies your next line | You drew it | Kept |
| Dodging, diving, clinker, turning back | The crew | Kept (6.4) |
| The Ctrl+U commander | - | Never uses aircraft. Parked |
| The computer playing the humans | It is the commander of its side | Uses them by the same rules, and hears its own sergeants' requests |

### 5.2 Men and sergeants ask
**Who:** the sergeant of a squad (or whoever took over). Nobody else.

| He asks for | When, for 5 s without a break |
|---|---|
| **Bombs** | His squad is pinned or broken with 25 or more bugs within 80 m; or he sees 40 or more gathering within 300 m; or something his men can't deal with within 400 m: a Hill bug, a Tunnel bug, a warren, **a Rocket bug** |
| **Smoke** | He was told to pull back and is being chased |
| **A Billygoat** | The same place has been pressed twice in three minutes |
| **A Lifter Mach 1** | Three or more wounded no medic will reach in two minutes, and no Lifter with medics on its way to them (5.7); or under a quarter of his ammunition and no store that reaches him |

**Only if it can be done:** an aircraft of yours that could do it and leave within 90 s. No airstrip, no such talk.
**His line** is laid on the rows behind the bugs that are on top of him, never with ours inside: a 12 kg bomb's danger reaches 16 m. Closer than that he asks for the cannon.

**How you hear it**
- **Zoomed in: a speech bubble** over the sergeant, in the comments' own look and rules. **Joined to `21-comments-plan.md` by one thing, `AskNow`.** The rules keep it, the request track (10) fills it, the comments (C4) and the radio line (13) only read it:

| `AskNow` holds | For |
|---|---|
| `Number` | Grows with each request, so nobody says the same one twice |
| `Squad`, `Who` (the sergeant's body, by its `Born` number, so a new man in an old place is never taken for him) | Whose bubble |
| `What`: Bombs, Smoke, Billygoat, Wounded, Rounds | Which line he says, which icon |
| `X, Z` to `ToX, ToZ` | The line as he would lay it |
| `Since`, `Until` | 25 s for the line, 60 s for the mark |
| `State`: None, Asking, Sent, Answered (you drew your own), Over | Asking: he asks. Sent or Answered: "They're sending one." Over: nothing more is said |

  There is one `AskNow` at a time, as there is one radio line. If `Who` dies, goes down or leaves the squad, the state is Over. The bubble is a kind of its own, **Ask** (plan 21, 2.1): always said, never left to chance, at most five words, the words of `soldier-lines.md` A2. His arm act "Signal", which exists, goes with it.
- **Anywhere on the map: one radio line.** A single plate over the small map's top edge, with its own reserved place so nothing lies under it: `Squad 4 asks for bombs · Quarry, north side`  **Look**  **Send 39 s**. Who, what, and where by the nearest building, or "240 m north of the ship".
- **A mark on both maps** where he wants it, with the line as he would lay it.

| Do | What happens |
|---|---|
| **Click the line's words or the map mark**, or **Y, 9** (Caps Lock, 9) | The view goes there. His line lies on the ground with everything from 3.2: width, bugs, ours in red, seconds |
| **Click Send**, or **Y, 0** (Caps Lock, 0) | It flies exactly that line, with what he asked for. The sergeant himself points. If ours have walked in, Send is red and says "Ours are there": look first |
| **Draw your own line instead** | Yours counts, and answers him |
| **Nothing** | Fine. Nobody sulks, nothing is counted |

**It must never nag.** First numbers:
- One radio line at a time. It stays 25 s; the map mark 60 s.
- 30 s of quiet between two lines, whoever asks. A squad asks at most every 2 minutes.
- If several want something, the worst off is heard: overrun, then wounded, then what can't be dealt with, then a crowd, then ammunition. The rest are dropped, never queued.
- One request for one place: none within 150 m of a strike already coming or a request already standing.
- It goes away by itself when the trouble ends, when the squad is gone, or when anything of yours lands there.
- **Ignore three running and the quiet doubles, up to 4 minutes, until you send one or draw a strike near one.** No on/off switch; what you do sets it.
- Nothing at 16x and 64x, with the big map or a menu open, or with the interface hidden. One radio click when a line comes up (8.6).

### 5.3 Keep up
On the strip's panel: **Keep up 0, 1 or 2 Sparrows.** They circle over the ship with their loads, 6 minutes each, then the next takes over. Your next line is flown by one of them: about 17 s at 1 km. It costs 4 coal a minute each, takes the strip's time, and their smoke can be seen from far off. They attack nothing by themselves.

### 5.4 Cover (Y, 6)
Click the ground: a circle 60 m round (drag: 40 to 90). Click a squad: the circle moves with them. The Billygoat stays, reloads, comes back, until you stop it. It shows what is inside its circle and lifts no other fog; a Sparrow shows nothing, so a strike is never also a scout.

### 5.5 Lift (Y, 7): land or ropes, your choice
A row beside the bar, like the loads: **1 Land, 2 Ropes.** The last one you used stays lit, so it costs **no extra click, or one.** The mark on the ground changes shape with it. It never swaps by itself.

| | **Land** | **Ropes** |
|---|---|---|
| Place | 16 m square, level, no trees, no wire | A clear hole 6 m across: **onto a wall, into a trench, between trees** |
| Time there | 20 s at most; men are out in 6 | 12 s hovering at 8 m; four ropes, three men to a rope |
| Good for | A whole squad ready at once. **Wounded, crates, and picking up again** | Holding a wall or a trench from inside. Places a Lifter Mach 1 can't stand |
| Bad for | It sits with its doors open where bugs can reach it | Men come in strung out and can't shoot on the rope. No wounded, no picking up; crates are lowered one by one. It hangs still and hot for a Rocket bug |
| Not possible there | "No room to land" | "Trees in the way" |

- **With squads in hand, click:** it comes for them where they stand (always landing), and takes them there. More than twelve: "2 trips".
- **With nobody in hand, click:** a supply route: ammunition out, wounded back, until stopped. It flies when the place is under half its ammunition or has wounded. With Ropes lit, crates only.
- It won't land with 10 or more bugs within 60 m: "Bugs at the landing place". It waits high and tries again for 60 s, then goes home and says so.
- It never goes for wounded men by itself. Only one with medics aboard does (5.7).
- The landing test must look at trees itself: `DropFits` (`Overhead.cs:168`) doesn't.

### 5.6 The hand
**Click an aircraft, its sign or its circle:** its small panel: what it is doing, its load, **Come home.** Right click then moves a circle or a route. **T with the mouse on an aircraft:** its gun by hand, the crew flying; T again, the view from behind; T again or Esc, back. For fun; it gives nothing the crew wouldn't get.
Aircraft are **called, not herded:** no group numbers, no box, no squad bar.
**One trap:** a Call order that names a group is thrown away today for the computer (`BattleSim.War.HumanMind.cs:77`) and online (`BattleSim.War.Online.cs:125`). Both gates are open for Cover and Lift since the contract (issue 74). (critic) The files are `BattleSim.War.HumanMind.cs:77` and `BattleSim.War.Online.cs:125`; there is another `Online.cs` one folder up.

### 5.7 The medics' Lifter Mach 1
The owner: *"No only when crewed by medics"*. **(answers)** A Medic team (four medics, made at the ship, the Muster hall or the Quarters) goes aboard and stays. From then on that aircraft looks for the wounded by itself, as the team does on foot. The three who fly it are still its own crew.

**Going aboard**
- **Medic team in hand, right click on a Lifter Mach 1** (the aircraft, its sign, or its row in the hangar panel). The pointer says "Medics aboard". It must be on the ground; if it is out, they walk to its bay and wait there.
- It is the same order that puts a squad in a truck (Move onto it, `What` 2), so there is no new key. Any other squad right-clicked onto one gets "Use Lift".
- One team to an aircraft. They sit in four of the twelve seats, keep their own name, number and row in the squad list ("Aboard Lifter Mach 1"), and stay aboard in the hangar, so they are ready at once. The aircraft shows the medics' white square on its sign.
- **Off again:** give the team any order, or click "Medics out" on the aircraft's panel. They get down the next time it stands at home.
- You can still send it anywhere with Lift, like any other. **Your order comes first, then your route, then its own work.** It finishes the trip it is on if wounded are aboard.

**What it does by itself**
1. Once a second it looks at the same one list of wounded all medics share (`War/BattleSim.War.Rescue.cs`). It takes men who are down, or bound and still to be carried, **whom nobody on foot will bring in soon:** no bearer has them after 10 s, and the nearest bed is over 300 m away.
2. It takes the nearest group: everybody like that within 40 m of one landing place, up to four lying and two sitting. The carrying of those men is then its job and nobody else's, so medics on foot don't run the same way. A squad's medic who is near still binds the bleeding.
3. It flies there at 25 m and **lands.** Never ropes: no wounded man goes up one.
4. The team gets out in two pairs, with stretchers, and brings them in. Doors open **60 s at most** (others: 20). It leaves sooner when all are in.
5. On the way the medics bind who still bleeds, one each. Nobody aboard is healed.
6. It sets down by the nearest hospital with a bed free for them, else by the ship's bay, within 40 m of the door. The team carries them in and gets back aboard.
7. Next group, or home for coal.

**Its limits**
| | First number |
|---|---|
| How far from its own strip it goes by itself | 4,000 m |
| Bugs near the landing place: won't start, or won't set down | any within 80 m that our side sees |
| On the ground and bugs come: the team runs back in, then it goes with whoever is aboard | 5 within 60 m; it waits 8 s for them |
| One aircraft to a group; the same place again after it had to turn back | 180 s |
| Won't start with | under 60 in 100 health, no coal for there and back, a Rocket bug's ring with no way round, a strike of ours or shells about to land there |
| Medics needed for a stretcher | 2. One alone drags. With none left it is an ordinary Lifter Mach 1 again |

- It attacks nothing. The door guns fire only at bugs that come at it while it stands.
- Medics left behind when it has to go are a Medic team on foot where they stand, and do what one does. It comes back for them as it does for wounded, when the 180 s are over.
- It says what it does or why not: "Fetching 3 wounded", "Bringing 3 in", "Bugs near them", "Rocket bug near them", "No room to land", "Too far".
- A sergeant doesn't ask for a Lifter Mach 1 while one is on its way to his men.

**A Rocket bug**
- A known one: round its 700 m ring, out and back. No way round: it doesn't go, and says so. You may still send it, with a click.
- One that fires on the way **out**: it drops low toward our side, throws clinker, and turns home (6.4). That place is left alone for 180 s, or until the Rocket bug is dead.
- One that fires on the way **back**, with wounded aboard: the same dodge, then on to the hospital by a way outside the ring. It never turns round over the bugs with wounded men in it.
- Hit once, it flies slower: to the hospital if it has wounded, else home. Hit twice, it sets down or turns home as any other (6.1).

**When it is lost**
- Shot down: **everybody aboard dies,** the three who fly it, the medics and the wounded (answer 5). Medics who were out on the ground live and carry on on foot.
- Destroyed while it stands, in its bay or at a landing place: it isn't a crash. Those aboard get out hurt, as from a truck.
- The team is gone from the squad list like any team that died; the Records count medics, crew and wounded. Every wounded man on the ground who was its job is called again at once. A new aircraft may be made by itself (4.5); **a new Medic team is put aboard by you.**
- For the builder: the team's men, their `Within`, every job they hold, every man whose job they hold and the team's `_tendTo` are cleared in one place, whichever way the aircraft goes (lost, taken down, its slot reused, the team split, merged or disbanded aboard). v0.3.9's one crash was a medic who was moved with his job left behind.

**The computer's humans** put one Medic team in one Lifter Mach 1 once they have two of them.

---

## 6. The Rocket bug

The one thing that can shoot an aircraft out of the sky: the owner's *"new Anti Air bug that fires heat seeking missiles"*. (critic) **Its missile is called a dart in this plan and a missile to the human player;** the bug player's word is stalk. Version 1's Glue bugs spitting up, the resin on aircraft and the lessons "Spitting up" and "Holding the sky" are **gone**, and Bomber bugs no longer fly a screen.

### 6.1 What it is
*For `docs/BUG_INDUSTRY.md` 3 and a new table in the `GAME_BIBLE.md` register (next free number 8.55). The owner agreed to both names.*

| | |
|---|---|
| **Our word; its own** | **Rocket bug; Snuffer** (the one who puts the candles out after the service. It belongs beside the Taper, who lights them) |
| **Real animals behind it** | The [black fire beetle](https://pmc.ncbi.nlm.nih.gov/articles/PMC4685094), which finds burning woods by their heat from kilometres off and lays its eggs in the burnt trees; the bombardier beetle, which mixes two liquids in its tail and fires boiling spray |
| **Its job at home** | **It puts out fires and plants the ash.** When a wood, a coal seam or cracked ground burns, it raises a long hollow stalk from its back and sends it off. The stalk flies to the hottest place, bursts, and covers it in wet salt paste with spores in it. The fire dies and something grows there |
| **In war** | The hottest thing in their sky is our engine. It does exactly what it does at home |
| **Why it fits the rules** | The weapon is a part of the body, the part that does the work (`DOCTRINE.md` 3d). Nobody is spent: a dart is a grown stalk, like a lizard's tail, not somebody. And it shows what we are without a word: they grew a creature to put out fires, and it found us |

**How the living heat-seeker works**
- **It feels** heat, not light. On the dart's tip sit two cool pits, as on a pit viper, each looking a little to its own side. A strip of muscle from each turns the fins toward its own side. The warmer pit pulls harder, so the dart turns until both are equally warm. That is all the mind it has.
- **So it chases, it doesn't aim ahead.** It follows a turning aircraft round the outside, it loses it behind a hill, and **anything hotter than the engine takes it away:** a burning wreck, a fire bomb, hot clinker.
- **It burns** two liquids kept apart in clear bladders at the stalk's root. They meet in the tail and go off as steam. So its trail is **white and thin,** where ours is brown and thick. You always know whose is whose.
- **How fast:** leaves at 60 m/s, two and a half seconds of push to about 220, then it slows. 200 m in 1.7 s, 400 in 2.7, **700 m in 4.4 s**, where it is down to 150 m/s and spent.
- **How far:** 700 m along the slope; the Rocket bug feels an engine 900 m off by day, 1,200 at night when everything else is cold. Nothing nearer than 60 m. Beyond 250 m it can't feel one lower than 15 m over the ground: the warm earth hides it.
- **What a hit does:** wet salt into a white-hot engine. It goes out and cracks. No great burst.

| Darts | 1st | 2nd | 3rd |
|---|---|---|---|
| **Sparrow** (one engine) | The pilot relights it at half power; drops its load, limps home | Down | |
| **Billygoat** (two) | Slower, goes home | Can't hover, sinks to the nearest open ground on our side | Down |
| **Lifter Mach 1** (four) | Slower, carries on | Turns home, or sets down with those aboard | Down |

**Body**
- 4.5 m long, 2.6 m wide, 1.8 m at the back; **5 m tall with its darts up.** Six short legs; the back four splay and dig in before it fires.
- **Four pale stalks, 2.2 m long, as thick as a thigh,** in a row across its back. Walking, they lie flat and you take it for a Basket bug with a load. Hunting, they stand up one by one, **like four candles on a low altar.** That is the silhouette, and nothing else of theirs has it: not the Nail bug's folding rake of claws, not a raised glowing tail, not a gun on a hunched back (`GAME_BIBLE.md` 14).
- Dark brown shell with green in the seams: **copper-fed, because copper is what feels.** Eight dark dry pits in two rows under the six small eyes. Clear amber bladders at the stalks' roots. Nothing on it glows.
- Health 900. Armour front 3, sides 2, back 1, top 2. Walks 1.4 m/s, runs 2.6. **Its bladders are its weak side:** hit there from behind with darts up, they boil over, kill it and scald what stands within 5 m.

### 6.2 Rare and dear
| | First number | Beside what they pay today |
|---|---|---|
| Price (critic: was 30, 60, 60, 300, **less than a Hill bug household,** so not "expensive") | 80 iron, **120 copper**, 80 coal, 500 food | Now the dearest living thing they grow. A Psybug 10 copper, 30 food. A whole Hill bug household 150 iron, 20 copper, 40 coal, 500 food. Their Hearth 150 copper |
| Grown | At the Great Comb, 480 s as a Hill bug household (critic: was 300), **only while a Hearth stands** (growth 3) | (critic) **Not tied to your ages:** the Hearth needs 400 dead carried home and 40 minutes of growing (`hive.json` growths, `war.json` hearth). In some wars you own the sky for a while first, in others it is waiting for you |
| A new dart | 90 s each, 10 coal and 15 food, brought by a Basket bug | After four darts it is harmless for a while |
| Alive at once | **3** for a whole Hive, the computer's or a person's | 2 Hill bugs, 12 Pit bugs |

- **No lesson, no learning.** Price and age only. The computer Hive pays for its first once its bugs have seen an aircraft of yours, as a person would, and grows the next only after 10 minutes.
- **Two ways to clear the sky without firing upward:** take their copper, and burn the Smoke hole (our word for the Hearth): no new Rocket bugs, no new darts.

### 6.3 How it fights
- It goes with an ordinary household and stands **150 to 300 m behind the front,** near a Psybug. Two darts at a time at most, 3 s apart; linked ones don't fire at the same aircraft. Then it walks 80 m and settles again.
- The computer puts one where your aircraft have passed most, or keeps it by the Hive.
- It fires at aircraft in the air only, the hottest and nearest first. Not at men, tanks or parked aircraft.
- **At home** it does its work: fires near its nest get a dart now and then and go out. You can see that in a quiet hour and not know yet what you are looking at.

### 6.4 What your aircraft do about it, by themselves
1. **Known ones are kept clear of:** way in, way out, circles and routes go round the 700 m ring if there is any other way.
2. **Seen launching, they break:** a Sparrow rolls hard across the dart's way and dives to 12 m, where the warm ground and the hills hide it. A Billygoat or Lifter Mach 1 drops low toward our side.
3. **They throw out something hot.** Every one of them burns coal, and a coal fire leaves clinker. A flap under the tail opens and **a box of glowing clinker** falls out. For two seconds it is three times as hot as the engine, and a dart still 100 m off or more goes for it. Sparrow 2 boxes, the others 4, filled again at the hangar. No button.
4. **The clinker lands.** It burns a few seconds where it falls: on grass, on a wood, on our own men. Nobody aimed it.
5. **Then they decide plainly:** load not yet let go and a box left, round once more from another side; no box left, or hit, home. It says "Rocket bug".
6. **So what usually happens** to one Sparrow near one Rocket bug: two darts, two boxes, no harm, and no strike. Against four Sparrows on one line, four darts can't stop them all. **Numbers, another direction, or the men on the ground open the sky.** Not a button.

### 6.5 How you find it, and how the men deal with it
- **You see it by** the white trail, whose foot is where it stands; four tall pale candles over a low crowd; and a patch of white salt on the ground wherever it has fired.
- **Once seen, it goes on both maps** as a mark with a dashed 700 m ring, dimming as the sighting gets old. The Mast (Age 4) hears a launch and marks it roughly, without any man seeing it.
- **The men do by themselves:** launchers and marksmen take it before anything but a bug in their faces; machine gunners and riflemen next when it is in reach; they aim for the bladders from the side. They don't leave their posts to hunt it. A sergeant who can't reach it **asks** (5.2).
- **You decide:** shells or mortars on the mark (it is slow), a squad or the Ox round the side, four Sparrows on one line, or nothing over there for now.
- Its body is carried home like anyone's.

### 6.6 The bugs' other answers (no new lesson for any)
| Answer | Who | Status |
|---|---|---|
| **Scatter** off the line and come on again | Every household that sees the smoke or the craft | Exists; written again for the craft's line |
| **Under the trees** by day. Men on the ground still see them, aircraft looking for themselves don't | Households waiting | New, small. Burn the wood and it is over (7.3) |
| **Down a hole** until it has passed | Households beside an open hole | New, small |
| **Smoke over themselves,** against the Billygoat and rockets | Glue bugs, who throw smoke from the start | New use of an old throw. It hides; it can't hurt an aircraft |
| **Raid the strip and the hangars** | Bomber bugs with stones (lesson "sky", which our bombs feed as now), Chewer bugs, the ground attack | A parked aircraft, a hangar and a strip join what they aim at (`Mourner.cs:301-320`, `WorthOf` in `HiveWar.cs:89`) |
| **Follow them home** | The Hive, along the way it saw one leave | New, small. Never told where the strip really is |
| **Kill the man who points** | Whoever is nearest | Works today |

Every new load must be named in `FarKilled` (`Mourner.cs:404`) or the Hive learns nothing from it.

### 6.7 A person playing the bugs
- **Make tile "Snuffer"** on the Great Comb's page: price, 3 at most, "Needs a Hearth". Right click sends it; it settles, feels and fires by itself. Right click on an aircraft in sight: that one first. Its panel: darts ready, the next one's seconds. Its 700 m ring shows while it is in hand.
- Sees the orange smoke, the line with its arrow and the seconds, at least 8 s ahead (exists). **New:** an aircraft that comes without smoke (a Billygoat, a Lifter Mach 1, one on its way, one kept up) is shown when a linked bug sees it: 1,200 m by day, 40% at night unless lit; a Snuffer feels it at its own distance. An arrow at the edge of the screen and a mark on the map. A household under a line gets a thin orange edge on its sign.
- **Never shown to him:** loads, numbers ready, requests, who has medics aboard, the strip's state.
- Words in `data/bug_names.json`: `kind.snuffer`, `doing.feeling`, `doing.growing`.

### 6.8 The computers, Spectate, online, saves
- **The computer's humans:** Flying at Age 3; a strip laid by trying headings round the ship for the least earth, pointing away from the Hive if there is a choice; a hangar or two, more as people allow; Keep up 1 when rich in coal; strikes where its sergeants ask and on crowds; Cover for the squad in most trouble; one route to the furthest outpost; guns on a known Rocket bug. Each new call kind needs its own line in `HumanCalls.cs:19-26`.
- **The computer's Hive** knows only what its linked bugs see. A push that was bombed lately waits for night or goes by the woods.
- **Spectate:** `data/spectate.json` learns **call** and **air** steps. The scene gets a full strip with three hangars behind the line, a Billygoat over the trench, a Lifter Mach 1 landing one squad and roping another onto the wall, one pass of each load in the first five minutes, a sergeant's bubble that gets its strike, one Rocket bug, clinker, and one aircraft nearly sure to come down. It opens at 300 m wide and tilted low (24 degrees), so look there first.
- **(critic) Online, three gates that would have dropped orders without a word:** every order with `Dir` over 3 is refused (`BattleSim.War.Online.cs:80`), so for a guest loads 4 to 8 would do nothing; raise it to 8 and check each kind in its own line. (Done: `MostDir`, issues 66 and 74.) `OrderKind.Tend` is named there as the last kind. And `Where`, `Level` and the new kinds need their own checks. (The same line already breaks something today: an online guest's "Back to the ship" for labourers is `Dir` 4 and never arrives. It is fixed by the same edit.)
- **Online:** protocol 8 to 9, once. `docs/ONLINE.md` first, then `Wire.cs:15` and `server/src/common.ts`; the lobby is deployed only with the release. Sent: every aircraft, whole, in every frame while there is one; strips (two ends, broken pieces, built pieces); hangars' bays and requests to the human's side only; the Level ground operation; burnt woods; darts as rounds; the Rocket bug as a body like any. A bug guest gets only aircraft his bugs see.
- **Saves:** v0.3.9's won't load (the owner allows it); the patch notes say so.

---

## 7. How the rules hold it

### 7.1 An aircraft
- **A list of its own,** `Craft[64]`, beside calls, wrecks and crates. Not bodies: a body carries stride, cover, morale, trenches and pushing, and "flying" today means one bug (`V033.cs:51`). `Flies()` and the Sky guns' picking are not touched, so our own guns never hurt ours.
- **The crew are part of the aircraft, not men on the field (changed).** With no fixed number of aircraft, a squad place for each crew would eat the war's 128. They are counted in the population. **(critic)** A shot must still be **"by" a body**: `Blast` reads `_b[by]` at once (`BattleSim.Fight.cs:309`), so a craft's number there credits a stranger or reads past the list. "By" is the man who pointed, else body 0, as our Magazine does (`BattleSim.War.Stores.cs:43`), and the craft's number goes in a field of its own in `Flying`. Every new load is also named in `OursBurst` (`BattleSim.V032.cs:37`) and `FarKilled`.
- **Passengers are men.** A riding man carries his truck's number and the rules look that truck up without asking (`Rides[q.Truck - FirstTruck]`, `Rides.cs:46`): with an aircraft there it reads past the list and crashes. So a new place, **`Where` 7 (critic: 6 is taken too, a room in a building, `WhereIs.cs:7`; the note in `State.cs` stops at 5. With 6, men in a Lifter Mach 1 would have been hidden as if behind walls)**, `Within` the craft, `Truck` -1, moved with it each tick. The picture's list (`ShowBodies`, `BattleSim.cs`) must then learn both that `Within` is a craft and not a building, and that their height is the craft's: riders sit at a fixed 1.1 m today. The craft track reads every use of `Riding`, `Where` and `Truck` (about 150 of `Riding` alone) and lists what it changed.
- The Mourner's flight step (`Fly`, `Mourner.cs:267`) is copied, not shared: turn rate, speed, look ahead for high ground **and tall buildings**, climb and sink.
- **A strip** is a line building (`LineStretches`) with a plane, a bit for each piece laid and each piece broken; its longest sound run is worked out only when a bit changes. `GroundCrater` (`BattleSim.Ground.cs`) tells it (critic, 4.6).
- **A dart** is a round that steers (new, beside `BattleSim.Rockets.cs`, which flies straight): only while one is in the air, at most 12 in the war.
- **Standing orders don't sit in the call list** (8 places, 4 on their way, `Overhead.cs:71`). Strikes by your own Sparrows no longer count toward those four; they are limited by Sparrows and by 8 lines flying at once.

### 7.2 Shot down, and the crew
1. Hurt: the smoke behind it goes black, it drops its load where it is and turns for home.
2. Lost with the engine gone: it glides about four metres for each metre of height, toward open ground: 180 m from 45 m up. With a wing gone: it spirals in.
3. It crushes a strip of ground, ours too, tears a scar, burns. Bombs aboard go up 4 to 12 s later.
4. The wreck gives iron to your labourers, or Chewer bugs strip it and carry it home.

**The crew (answer 5: "They die .").** Everybody aboard dies in the crash: the two or three who fly it, and whoever a Lifter Mach 1 carries, medics and wounded too. Nobody climbs out, nobody waits by the wreck, there is no rescue. The Records get a line. Men already on the ground, or who have let go of the rope, live.
- It counts as a crash from the moment it can no longer fly, so a Lifter Mach 1 or Billygoat that is hit and still **sets down** (6.1) has lost nobody.
- For the builder: passengers die by the ordinary way a man dies (population, squad counts, sergeant's lead passing on, jobs let go), one after another in one tick, with no bodies left outside the wreck. The squad may be wholly gone.

**No war is won from the air.** The headquarters has 400,000 health; aircraft bombs do a fifth there (`vsHeart` 0.2). Read how armour already dulls a hit in `HurtWall` first, so the two aren't counted twice.

### 7.3 Burnt woods
Nothing can burn or fell a tree today (woods come from the seed, `PlanetLand.cs:87`, `:183`). New: a fixed list of burnt 64 m squares (`ILand.TreeCell`). 30 s of fire in a square marks it: any fire, ours, theirs, a wreck's or a box of clinker. A burnt square hides nobody and is easier to walk. The picture stands the dead trees there that exist (`dead_tree_a` to `_d`). Saved, sent online. A strip clears its own box of trees exactly, not by these squares.

### 7.4 What it costs each tick (critic: sums, not measured)
| Part | Work | Rule that keeps it small |
|---|---|---|
| Aircraft | 64 at most, one flight step each, on one thread | Parked ones only count seconds |
| Darts | 12 at most. Each looks at up to 64 engines, the clinker, and every fire and wreck in reach (256 of each can exist) | It **chooses** its heat 5 times a second and **steers** every tick. The fires and wrecks come from a list made once a second, not from the full ones |
| What a dart meets | Ground, then its one target, by true distance along its way in the tick (11 m at 220 m/s, about a Sparrow's length) | Swept, never "is it near now", or it flies through |
| Cannon | Four Sparrows: about 100 rounds a second, for a second | The round list (2,048) holds them |
| Requests | 128 squads | **From what each squad already reported** (`Told`), an eighth of them each look. Never a walk over every body for each squad |
| "Can it be done" | `GuessCall` walks every body twice | One a look at most, for the worst-off squad only. The computer's player already keeps this rule (`HumanCrowdCall`) |
| Lifters with medics | a few | One look a second over the list the medics already keep; landing places tried 8 a look at most, the nearest first |
| Men on the plate | The strip's box in the body grid | Only while a roll or a landing is due |

---

## 8. The picture

### 8.1 Two faults to fix first
1. With ray tracing, aircraft, falling bombs, drops and falling ship sections cast **no sun shadow,** because `FxRounds` isn't an `IRayCaster` (`FrameRenderer.cs:426`). The new air pass is one, marked still and rigid; `FxRounds` gets the same fix.
2. The ship's own craft is 402 triangles. It gets a better model too, since it still flies.

### 8.2 Height decides what you see
| Pass | Height | Seen straight over the middle from a view this wide |
|---|---|---|
| Cannon, rockets, Billygoat, Lifter Mach 1 | 25 m | 76 m |
| Bombs, small bombs, fire, smoke, big bomb; the ship's craft (was 70 m, 191 m) | 45 m | 128 m |

No fake dark blob. Only an aircraft **in flight** about to pass through the commander's eye fades, and its shadow stays. On the ground, in first person and by hand it is always drawn.

### 8.3 At each zoom
| View | What carries it |
|---|---|
| 12 to 60 m | The shadow sweeping over the men, heads turning, dust in a line. A Sparrow in view must stand a hero shot: rivets, soot, the pilot behind glass |
| 100 m | The whole cannon pass; bank tells you what it will do (up to 50 degrees, which it can hold at 70 m/s with flaps) |
| 300 m | The best view of a bombing run. Ours short, blunt and thick; a Bomber bug thin straight wings. Brown smoke against a white dart |
| 600 m | The smoke line, tracers. **The whole strip in one view:** aircraft rolling, labourers on the aprons |
| 600 to 900 m and out | A sign fades in, pointing the way it flies, for aircraft flying for you now or chosen. It moves aside for other signs, never over them |
| The map | Line and arrow, circle, route, strip, requests, Rocket bugs' rings |

### 8.4 Models
| Model | Triangles, near / middle / far | Moving pieces |
|---|---|---|
| Sparrow | 30k / 8k / 1k | Three legs and wheels, flaps, air brakes, bay doors, clinker flap, loads on the rails |
| Billygoat | 32k / 9k / 1.2k | Two tilting arms, blades, chin gun, lamp, rockets |
| Lifter Mach 1 | 40k / 12k / 1.5k | Four fans, doors, ramp, door guns, ropes, seats and racks |
| The ship's craft, remade | 12k / 4k / 600 | Bay doors |
| **Strip piece, 30 by 36 m** | 1.5k / 300 / 40; four looks; three building stages; broken; planks lifted | Two lamps, the red crossing lamp |
| **Hangar with apron and lane** | 30k / 9k / 1.5k, with stages, hurt, burnt, ruin | Winch, two lamps, four trolleys |
| **Rocket bug** | 16k / 5k / 1k, its parts, dead | Four stalks rising and lying down |
| Its dart; one burst and salted on the ground | 1k / 200 | Fins |
| Each aircraft hurt and wrecked; seven loads; clinker box | as their middle level; 0.5k to 2k each | - |

- **Every model needs its register line first** (`GAME_BIBLE.md` 8.55 on): strip, hangar, the air and ground crews' dress, the three aircraft as built, the loads, the clinker box, wreck and scar, the Rocket bug, its dart. Row 8 of 8.12 and the 8.7 lines are brought up to date. `BUG_INDUSTRY.md` 3 and the names table in 4.1 get the Snuffer. `asset-conventions.md` gets a row for aircraft.
- **Clips:** pilot and gunner seated; hanging a bomb in pairs; pushing a trolley; turning the winch; lifting a stretcher in at the ramp and out again; pinning planks; sliding down a rope; door gunner. Mixamo first. The Rocket bug: walk, dig in, stalks up, lean and let go, feeding, death (its own rig).
- Also in the same change: Field book cards (three aircraft, strip, hangar, Rocket bug), hover words, F12 Thoughts for an aircraft and a Rocket bug, Records lines, the Keys page, every file in `tools/release_needs.txt` (the lore story "the missing fire").
- **Icons (`tools/icons/make_icons.py`):** three aircraft, airstrip, hangar, Strike, Cover, Lift, seven loads and From the ship, crew's choice, Land, Ropes, Keep up, medics aboard, five researches, Rocket bug, request (bombs, smoke, Billygoat, Lifter Mach 1), strip cut, loading, coming home.

### 8.5 Effects and the frame rate
| Part | Rule |
|---|---|
| Trails | One ribbon for each aircraft, laid by the card: brown, black when hurt; a thin white one for a dart, gone in 4 s. The 16 nearest the view get one, however many fly. Never puffs |
| Bombs | One thick smoke cloud for every third bomb, at most 4 a strike, of the 32 there are |
| Fire and clinker | 4 fires a pass; a clinker box 1 small fire of 6 s. Of the 256 in the war |
| Cannon | Tracer every third round, small spurts, **no crater for a shell** (`Blast` always digs one, `Fight.cs:315`, so shells strike by a way of their own) |
| Fan wind, take-off dust | Small puffs inside the vehicles' budget, only near the view, only under 30 m |
| Light | One lamp and one engine glow in all. Strip lamps shine but light nothing: 40 lights would fill the 32 places |
| The strip | Pieces drawn many at once from four looks, a few draws in all; levelled ground is stored in the Earth's pages: about 150 of 16 m, once |
| Hangars, parked aircraft | Middle level past 150 m, far past 500 m. Trolleys and clips only near |
| Camera shake | Small, near and heavy bursts only, never while you draw a line |
| Memory | Fixed lists. Nothing made each tick or frame |

**Target for the owner's run:** two strikes, a Billygoat and two darts in view add no more than **1.0 ms** of card time to the same fight; the base with a full strip and six hangars no more than **0.5 ms** over the same view without; the rules' tick no more than **0.15 ms** (was 0.1: steering darts, the strip's queue, requests twice a second). Targets, not measurements. F12 shows them; the owner flies it and reports.

### 8.6 Sound: made and put in, without asking
The owner's answer 8 ends the silent slots. **How** they are made, and every name, is `16-sound-pipeline.md` section 6; this table is only the moments, as a check that none is missed. Origins and licences go in `assets/CREDITS.md`, and in `data/credits.txt`, which players see. (critic: the two files were compared both ways, and the missing clinker, digging-in and strip sounds added there. The hangar has no doors, so its door sounds are gone.)

| Moment | Needs |
|---|---|
| Sparrow: start, roll, pass overhead (the one that matters most), climb, landing | 5, the pass with several takes |
| Billygoat and Lifter Mach 1 fans: near, far, rising, settling | 4 each or shared |
| Cannon from the air; the chin gun | 2 |
| Rockets, bombs, fire bombs, smoke | New, all of them (critic: the pipeline makes them) |
| Big bomb: the thud, the held breath | 2 |
| Engine going out, the fall, the crash | 3 |
| Clinker flap and the fall of hot clinker | 1 |
| Rocket bug: digging in, a stalk rising, the launch (steam, not powder), the dart passing, the wet hit | 5 |
| Strip: planks laid (earth and stone use the digging sounds we have); trolleys, winch | 3 |
| Radio: a click as a request comes up, sent, refused | The request line only. Ordinary comment bubbles stay silent |

No spoken words: requests are text and a click.

---

## 9. First numbers
All with a line in `data/battle/settings.json`. `craft.json` and `strip.json` are new files in `data/battle/`.

| What | First number | File |
|---|---|---|
| Strip: piece, width, levelled, short, full, longest | 30 m; 24; 36; 420; 600; 900 m | `strip.json` |
| Strip: slope along, most cut or fill, open end | 1.5 in 100; 2.5 m; a twelfth, 300 m out | `strip.json` |
| A piece: cost, team-seconds, earth, mending | 4 iron 8 stone; 60; 1 for each 5 m3; 20 s, 1 iron 2 stone | `strip.json` |
| Crater that breaks a piece | 1 m across | `strip.json` |
| Take-off gap; landing holds the strip; crossing lamp; (critic) line step, longest line | 8 s; 20 s; 12 s; 30 m; 900 m, its own, not `builders` | `strip.json` |
| Hangar: cost, labourers, health, seconds, own store | 45 iron 10 copper 20 stone 10 steel; 3; 7,000; 90; 120 shells 80 coal 24 rockets | `war.json` buildings; its own store `strip.json` hangar |
| Sparrow: cost, people, seconds, health | 60 iron 25 copper 15 steel; 2; 100; 900 | `war.json` makes, `craft.json` |
| Billygoat: same | 90, 35, 25; 3; 140; 1,300 | same |
| Lifter Mach 1: same | 70, 25, 20; 3; 120; 1,500 | same |
| Sparrow: full, light, home weight; lift-off; roll | 7.5, 6.6, 6.0 t; 55, 52 m/s; 392, 299 m (14, 11 s) | `craft.json` |
| Speed on the way / in the pass | Sparrow 120 / 70 m/s; Billygoat 35 / 8; Lifter Mach 1 40 / hover. Rolling to the strip 6 | `craft.json` |
| Pass height | 25 m cannon and rockets; 45 m the rest; the others 25 m | `craft.json` |
| Smoke before the first burst never under; waits for a line | 8 s; 60 s | `craft.json` |
| Length for each Sparrow; most in a line; lines flying | 80 m; 4; 8 | `craft.json` |
| Passes: cannon / racks / big bomb; on a short strip | 3 / 2 / 1; racks 1, no big bomb | `craft.json` |
| Cannon | 24 rounds a second, 300 damage, piercing 5, strip 6 m | `craft.json` craftLoads |
| Bombs; small bombs | 6 of 12 kg, 1,200, piercing 4; 24 of 0.4 kg, 190, piercing 3, 30 m wide | same |
| Fire bombs; smoke | 4 fires, 5 m, 40 s; 6 tins, 80 m, 30 s | same |
| Rockets; big bomb | 6 (520 damage, piercing 7.5), looks 40 m round; 250 kg, 6,000, piercing 7, 2.5 s | same |
| Against a headquarters | a fifth | `craft.json` vsHeart |
| Price of one pass hung | Cannon 4 shells. Bombs 15 shells 10 coal. Small 20 shells. Fire 5 shells 20 coal. Smoke 5 shells 10 coal. Rockets 6 rockets. Big 60 shells 20 iron | `craft.json` craftLoads |
| Coal a flight; Keep up | Sparrow 5, Lifter Mach 1 10, Billygoat 15; 4 a minute, 6 minutes | `craft.json` |
| Ground work: rack pass / cannon / clinker box / mending | 25 s / 15 s / 5 s / 15 health a second | `craft.json` |
| Billygoat: circle, time over it, reach, rounds, rockets, reload, from our men | 60 m (40 to 90); 120 s; 250 m; 450; 12; 60 s; 8 m | `craft.json` |
| Lifter Mach 1: seats, stretchers, crates, on the ground, landing square, rope hole, rope height, rope time | 12; 4; 2; 20 s; 16 m; 6 m; 8 m; 12 s | `craft.json` |
| Won't land with bugs near; route flies at | 10 within 60 m; half its ammunition, or 1 wounded | `craft.json` |
| Requests: trouble; crowd; can't deal with; wounded; ammunition | 25 within 80 m; 40 within 300; 400 m; 3 for 120 s; a quarter | `craft.json` asks |
| Requests: shown, marked, quiet, same squad, apart, ignored | 25 s; 60 s; 30 s; 120 s; 150 m; doubles after 3, most 240 s | `craft.json` asks |
| **Medics' Lifter:** how far by itself; nobody on foot after; a bed further than; group; doors open; waits for the team | 4,000 m; 10 s; 300 m; 40 m; 60 s; 8 s | `craft.json` medicLift |
| Medics' Lifter: no bugs within; goes when bugs come; that place again after; least health; by the door | 80 m; 5 within 60 m; 180 s; 60 in 100; 40 m | `craft.json` medicLift |
| Flying / Lifter Mach 1 / Gunships / Heavy bombs / Ground crews (iron, copper, coal, steel) | 120 50 40 20 / 80 40 20 20 / 150 60 40 40 / 100 20 60 20 / 100 40 0 20 | `war.json` makes |
| **Rocket bug:** price, seconds, most, again | 80 iron 120 copper 80 coal 500 food; 480; 3; 600 s (critic) | `war.json` makes, `hive.json` |
| Its body | Health 900; armour 3, 2, 1, 2; 1.4 and 2.6 m/s | `bodies.json` |
| Its darts: carried, regrown, price, gap, in the war at once | 4; 90 s; 10 coal 15 food; 3 s; 12 | `tactics.json` snuffer |
| Dart: speed, push, reach, least, turn, damage | 60 to 220 m/s; 2.5 s; 700 m; 60 m; 1.2 rad/s; 500 | `tactics.json` snuffer |
| It feels an engine at; not below | 900 m, 1,200 at night; 15 m up beyond 250 m | `tactics.json` snuffer |
| Clinker: boxes, heat, seconds, too late under, its fire | 2, 4, 4; 3 times; 2; 100 m; 6 s | `craft.json` |
| Wood that hides; fire that burns a square | more than half covered; 30 s | `tactics.json` |
| Bug player sees an aircraft | 1,200 m by day, 40% at night unless lit | `hive.json` bugPlayer |
| Glide; load goes up; wreck burns; iron back | 4 m a metre; 4 to 12 s; 60 s; a quarter | `craft.json` |

---

## 10. Tracks
As `docs/v039-contract.md`: one pull request a track, merged by its builder on `REVIEW: CLEAN`, one report each. **New code in new files; a shared file is touched only by the track named for it.** No behaviour tests. One crash check, at the join, then deleted.

**Merge order:** 0, 1; then 2, 3 and 11 side by side; 4; 5 and 6; then 7, 8, 9; 9b; 10; 12; 13; 14, 15; a review of the whole release; 16; 17. The sound track (S) joins any time after 12. Cover and Lift tiles stay hidden (`canCall` false) until 13.

| # | Track | Owns | Needs | Done when |
|---|---|---|---|---|
| **0** | **docs** | `docs/v0310-contract.md`, `PLAN.md` section 1 with the owner's answers, `GAME_BIBLE.md` 4.1, 5.3, 8.7, 8.12, 8.55 on, `BUG_INDUSTRY.md` 3, `CONTROLS.md` 1n, `ONLINE.md`, `asset-conventions.md` | Nothing | Merged first: the review bot reads the top of PLAN.md |
| **1** | **contract** | `BattleSim.V0310.cs` (empty hooks), `V0310Data.cs`, `craft.json`, `strip.json`, `WarView.cs` and `Orders.cs` lines, `Wire.cs` protocol 9, `GroundOpKind` Level, body kind 22 (the Rocket bug) and every fixed list by kind, `WreckKind` values **with their places** in `CrowdVehicles.cs:19` (the list is full), `Wrecks.cs:42`, `:52`, `Shelter.cs:25`; munitions from 22 on; `Where` 7 (critic); `AskNow`; burnt woods; the two order gates of 5.6 and the three of 6.8 (critic) | 0 | Builds in Release, plays as v0.3.9, every hook empty, the save holds the new lists |
| **2** | **craft** | `Craft.cs`, `CraftFly.cs`: list, flight, roll, hover, terrain, passengers aboard, health, going home and why | 1 | One rolls, flies to a point and back, is saved and loaded, makes nothing per tick |
| **3** | **strip** | `Strip.cs`, `Earth.Level`, its placing, pieces, breaking, mending, crossing, way maps | 1 | Drawn, levelled, built in stages, lengthened, broken and mended; the longest run is right after each |
| **4** | **hangar** | `Hangar.cs`, `StripQueue.cs`; rows in `war.json` (hangar; at the end of `makes`: the three aircraft, which are not recipes, and five researches) | 2, 3 | Snaps, is crewed and fed, makes the three, loads, mends, burns, falls with aircraft in it; who goes first |
| **5** | **strike** | `Overhead.cs` (alone), `CraftStrike.cs`, `CraftLoads.cs` | 4 | All loads fall from the craft; lines up to four; From the ship; every one flown by a click; called off, refused and come home each with a reason |
| **6** | **down** | `CraftDown.cs`, wreck rows | 2 | Glide, spiral, scar, load going up, wreck cleared or stripped |
| **7** | **Rocket bug** | `Snuffer.cs`, `Darts.cs`, `CraftDodge.cs` (6.4), men's choice of target in `BattleSim.Men.cs`, `hive.json`, `tactics.json`, `bug_names.json`, the Make row | 2, 5, 6 | Grown, paid, fed, fires, steers, is fooled, puts out fires at home; aircraft dodge by themselves |
| **8** | **cover** | `CraftCover.cs` | 4 | Circle or squad, wind, lamp, reload and back, stop |
| **9** | **lift** | `CraftLift.cs` | 4 | Land and ropes, two trips, routes, refuses with a reason |
| **9b** | **medics' lifter** | `CraftMedics.cs` (5.7), its lines in `BattleSim.War.Rescue.cs` (a carrying job may be an aircraft's) and `BattleSim.War.Garrison.cs` (the team boards) | 6, 7, 9 | All of 5.7: boards, goes by itself, its limits, the two ways home from a Rocket bug, is lost with nothing left behind |
| **10** | **bugs and minds** | `Woods.cs`, `Mourner.cs`, `MournerHive.cs`, `SkyWorth`; `Asks.cs` (5.2); `CraftSelf.cs` (Keep up, off the ground in a raid); `HumanAir.cs`, `HumanCalls.cs`, `HumanMind.cs` | 5, 7, 8, 9, 9b | 6.6 works; sergeants ask within the limits; **nothing attacks without an order;** the computer's humans build, fly and answer |
| **11** | **models** | `build_air.py`, `build_strip.py`, `build_hangar.py`, the Rocket bug in `tools/blender/bugs`, clips, icons | 0 | `check_assets.py` passes them; every register line written before its model |
| **12** | **picture** | `AirPass.cs`, `AirTrail.cs`, rays for `FxRounds.cs`, `Ground/StripDraw.cs`, trees in `TrenchWorks.cs`, signs in `WarMarks.cs` | 5, 6, 7, 8, 11 | Three levels, bank, wheels, shadow in both light paths, ribbons, within 8.5 |
| **13** | **hand** | `CommandsCalls.cs`, `CallMarks.cs`, `WarMap.Calls.cs`, new `StripTool.cs`, `WarPanels.Strip.cs`, `RadioLine.cs`, `CraftHand.cs`, `DirectPart.Air.cs`, `BugPanels.Snuffer.cs`, `WarBar.cs`, `KeysPage.cs`, `FieldBook.cs`, `HoverLabel.cs`, `DevThink.cs` | 5, 8, 9, 10 | Everything in 3.1, 4.3, 5 and 6.7 with the mouse and keys said there; nothing covers anything |
| **S** | **sound** | `16-sound-pipeline.md`: the mixer (`Audio/`), `data/audio.json`, the files, both credits; then the wiring, `PlayAirSound.cs` and the sound names in `PlaySound.cs` | Nothing for the mixer and the files; 12 and 13 for the wiring | Every name of 8.6 has a file that passed its checks. In without a board |
| **14** | **comments** | Tracks C0 to C4 of `21-comments-plan.md`. C1 to C3 may go in as soon as 1 is merged (only C2 edits `Labels.cs`; 12 and 13 here just call it). C4, the aircraft lines and the requests, comes last | 1; C4 needs 5 to 10 and 13 | C4 reads `AskNow` as its class **Ask** (plan 21, 2.1 and A2) |
| **15** | **spectate** | `Spectate.cs`, `data/spectate.json` | 12, 14 | The scene of 6.8 is in the script |
| **16** | **join** | The one crash check, fixes | all | It failed when broken on purpose, passed once, is deleted, and its report says what it did not reach |
| **17** | **release** | Version, patch notes, needs list, play copy, zip, lobby, GitHub, the message | 16 | The owner says go |

(Rule files go in `src/Dirtside.Sim/War/` as `BattleSim.War.<name>`.)

**Every track, the lesson of v0.3.9:** each new array kept by body, squad, building, craft, bay or strip piece is cleared wherever such a slot is moved, freed or used again (`NewSquad`, `MergeInto`, `CareMoves`, a fallen building's slot, a lost craft). The track's report lists its arrays and the line that clears each.

**The contract's lines** (as merged, with every field and number, and what each track must still add: `docs/ONLINE.md` section 16)
- `CraftView`: number, kind, place and height at both ends of the tick, speed, heading, nose, roll, doing, health share, engines out, wheels, doors, firing, load shown, boxes left.
- `StripNow`: ends, heading, plane, pieces laid, pieces broken, longest run, state, who rolls, Keep up. `HangarNow`: two bays with kind, state, load, seconds, why.
- `AskNow`: the fields of 5.2. `CraftView` gains the Medic team aboard (its group, -1 none) and how many wounded; a squad's own view says which craft it is in. `CallInfo` gains ready Sparrows for each load; `CallNow` gains load and craft numbers.
- Orders: `Call` carries the load, or Land or Ropes, in `Dir` (0 to 8, the online gate lets it through since the contract; Land is 0, Ropes 1), the squad in `Group`. New kinds at the end: `StripDraw` (new or longer), `CraftDo` (come home, fix a load, Keep up, move a circle or route, medics out), `AskSend`. A Medic team goes aboard by `Move` with `What` 2 onto the aircraft, found as a truck is; the online gate already lets that through, and the rules check that it is our Lifter Mach 1 and has no team.
- `CallKind` gains Strike, Cover, Lift. `RoundKind` gains craft cannon, small bomb, fire can, smoke can, big bomb, dart, clinker.

**What the crash check walks through** (one small war, 3 minutes): a strip laid half and its builders killed; lengthened; cratered under a rolling Sparrow; a hangar destroyed with one in, one on the apron and one out; a landing with no strip left; four on one line with one lost; a dart whose target is gone, one fooled, one with its Rocket bug dead; a Rocket bug killed with darts up; a Lifter Mach 1 lost with a squad aboard and one with men on the ropes; a passenger dying aboard; a request whose sergeant dies, and one sent after it ended; a Medic team aboard a Lifter Mach 1 that goes for wounded by itself, then: lost with medics and wounded aboard, lost while two medics are out, gone with one left behind, its team split, merged and ordered off in the air, its hospital destroyed on the way, its slot used again by a new aircraft; the wreck list full; Deconstruct refused; save and load in mid-roll, mid-pass, mid-rope and with a dart in the air.

**Which PC:** `docs/v0310-contract.md`. The basement PC builds the code; the upstairs PC makes the models, pictures, clips and sound, and releases. Mixamo moves neither PC has need the owner to sign in; everything else first. **The owner flies it:** anything that runs the game is a short written request.

---

## 11. Later, not in this version
- **Thresher** (heavy bomber), **Wren and Midge** (drones), as he agreed. Gas bombs of ours.
- The Snuffer's planted ash growing back into living ground, so woods we burnt return where they hold the land.
- The Lifter Mach 1 carrying a gun under it. A Billygoat that goes with a convoy. Spoken crews. The Ctrl+U commander using aircraft.

## 12. Built by default, not asked
Say so if any is wrong.
- Low flight, 25 and 45 m; the ship's own craft come in at 45 m too, so you can see them. Our bombs, and our clinker, hurt our own men.
- The ship's Bombing run stays for good, as load 8 under Strike. Its craft come from the ship and live in no hangar.
- (critic) **Keep up,** which was a question: you may keep one or two Sparrows circling over the base, burning coal, so a strike takes about 17 s and not 39. They attack nothing until you draw a line. The ready Sparrow waits beside the strip, not in its bay.
- (critic) The Billygoat never goes anywhere by itself: it attacks, so your answer 4 covers it. **(answers)** Cover is one click for one place: it fires only at bugs inside that circle, goes home to reload and comes back to the same circle until you stop it. If answer 9 was meant for this too, it becomes one visit for one click: one line in track 8.
- (answers) Medics' Lifter: the team sits aboard in the hangar, lands and never ropes, and goes at most 4 km by itself. An aircraft destroyed while it stands lets those aboard out hurt; only a crash kills them all.
- One kind of hangar, two aircraft each. Only the strip's home end must be in your influence. The strip is not a road.
- Aircraft can't be boxed or put in number groups. Strikes show you nothing your men can't see.
- Flying is Age 3; Billygoat and big bomb Age 4. Aircraft bombs do a fifth of their harm to a headquarters.
- Only the Rocket bug shoots aircraft down. Bomber bugs, Chewer bugs and Blade bugs only get them on the ground.
- Any fire can burn a wood. Bugs hide from aircraft under trees.
- The computer's humans fly too. Requests use only text and one radio click.

## 13. Not known yet
- Nothing was run. The seconds, rolls and dart times are sums; the view widths come from the camera code; the frame numbers are targets.
- The strip's and the hangars' fit was checked on 16 maps' land and ore fields, points 4 m apart: not with the player's buildings, and not on a vast map.
- Whether 600 m of plank looks right in our light from above, and whether placing it feels good on the rough maps. The owner's eye.
- Whether clicking an aircraft drawn above its ground point feels right. The hand track should pick by the picture.
- **Names.** A quick web search found no unit called Rocket bug, Dart bug or Snuffer in the games it turned up. Heat bug, Cresset and Acolyte were not searched. It was not the full check of Steam, tabletop and trademarks that `GAME_BIBLE.md` 13 wants before anything goes public. Sparrow is also a real missile's name; the owner chose it, so it stands.
- What reading every use of `Riding` and `Where` turns up. If it is worse than it looks, the craft track says so before building further.

---

## 14. Questions for the owner
None open. All four were answered on 12 December 2026:
1. **The crew:** they always die, and so does everybody a Lifter Mach 1 carries (7.2).
2. **A line bombed without asking each time:** no. Cut (5.1).
3. **Wounded men:** a Lifter Mach 1 fetches them by itself only with medics aboard (5.7).
4. **The names:** Rocket bug and Snuffer, both kept (6.1).

---

## 15. What changed from version 1
1. **The deck with a steam ram** is replaced by a true runway of 600 m (420 m to start, 900 m longest), levelled and laid in 30 m pieces, that can be cratered, stripped, crossed and mended.
2. **Four stands** are replaced by hangars that snap on, two aircraft each. "Four airfields, sixteen aircraft" is gone.
3. **The Sparrow** grew from 9 to 12 m, with wheels, flaps and air brakes; ram and side nozzles cut. Strike times worked out again: slower from the ground, "Keep up" to buy them back.
4. **The pointing man** stands up only when the craft is 14 s out.
5. **The ship's Bombing run** stays as a load, where it used to vanish.
6. **Glue bugs spitting up, resin on aircraft, "Spitting up", "Holding the sky" and the Bomber bugs' screen** are removed. One new creature instead, the Rocket bug, held back by price and age only.
7. **Answer squads** and two things aircraft did unasked are removed. Requests by bubble and radio line instead.
8. **Land or ropes** is the player's choice, not the ground's.
9. **Crews** are no longer squads aboard, and they die with the aircraft.
10. **Sound** is made and put in, where it used to be silent slots.
11. Names everywhere. Budget, tracks, crash list, Spectate, online and saves brought into line.
12. **(answers)** The standing strike line is cut. The medics' Lifter Mach 1 is new (5.7). The hangars' ground is checked (4.2).

---

## 16. Critic (12 December 2026)
Read against the owner's answers, the repo at `5fa35370` and the sums. Nothing was built, run or changed there.

**Against his answers**
1. *"expensive for the bug side"*: the Rocket bug cost less than a Hill bug household. Now the dearest living thing they grow (6.2, 9).
2. *"heat seeking missiles"*: the words he used were not in the plan he reads. They are now (1, 6).
3. His new names: one research card still said "Lifters" (4.8).
4. *"clarify this question"*: the crew question was one unexplained line under the questions. It was asked again in plain words, and he has answered (7.2).
5. *"speech bubbles"*: a request could have come with no bubble, half the time (5.2).
6. *"make the sounds and put them in"* was not among the ten lines (1), and the two files did not agree on which sounds (8.6).

**Would have gone wrong in the game**
7. The waiting Sparrow stood where landings end (3.3). Hangars far down the strip are much slower than the table said (3.3).
8. Hangars need four times the width of flat ground the map check looked at. Since checked: they fit (4.2).
9. The ship's five-minute wait would have shut out your own Sparrows (2.1, load 8).
10. Men in a Lifter Mach 1 would have used a number already taken by rooms and been hidden (7.1).
11. A shot "by" an aircraft's number would have named the wrong body, or crashed (7.1).
12. Online, loads 4 to 8 would have done nothing, and one long levelling would have left the guest's ground different (4.4, 6.8).
13. A pit dug by a bug in the strip would not have been noticed (4.6). Lines are held to 300 m (4.4). The next section of the ship could have landed on the strip (4.3).
14. Costs each tick were one total with no rules behind it (7.4).

**Checked and left:** take-off and landing rolls, lift, the dart's flight times, the bank at 70 m/s, bomb reaches, the Billygoat's wind, the glide: all come out as written within a few percent. Keys 1 to 8 and T against `CONTROLS.md` and the code: they hold, in both layouts. `GAME_BIBLE.md` 8.55, body kind 22 and munition 22 are free. No deck, ram, pad, glue on aircraft or squads calling strikes left, outside the lists of what changed.
**Not checked:** anything in a running game, and the name search in 13.
**`21-comments-plan.md`** has since been brought into line with this file and with `soldier-lines.md`.
