# THE DEMO

**The user's direction (4 December 2026)** ✔: *"bugs also need an HQ with a large synapse range the goal for the demo will be to destroy the enemy HQ while protecting your own in a protracted long term war played out over the surface of this 'planet' campaign and missions are shelved for now"*

✔ is the user's. The rest is a proposal. **Balance is the user's** ✔: every number here is a setting.

## 1. The game in one line
**Destroy their headquarters. Keep yours standing. It is a long war across one planet.** ✔

| | Humans | Bugs |
|---|---|---|
| **Headquarters** | The ship they landed in | **The Great Comb.** Our people call it *the Hive* |
| **Makes** | Every person, for bread, cloth, tools and a bed | Every young bug, for shell, salt and sap |
| **Also** | Sends out Engineers. Beacon for orbit | **The largest link circle on the planet** ✔: 2 km to start with. Inside it nobody goes wild |
| **Toughness** | Very high ✔ | Very high ✔ |
| **Lose it** | Defeat ✔ | Defeat ✔. Every link it held goes at once, and what is left of them runs wild. *Winning looks like that* |

**Why the Great Comb looks as it does:** the link rides on copper ribs that run hot, so they must stand tall in moving air, and more ribs reach further. That makes it the biggest thing they own and the best target for miles. Its nurseries sit round its foot, in its warmth.

## 2. How a war goes
1. **Landing.** Each side has its headquarters and the ground round it, 15 to 22 km apart. A rush on foot can't work.
2. **Growing.** Works, towns, gardens, nests. Scouts meet.
3. **The line.** Both reach for the same ore. Trenches, psy towers, artillery, supply.
4. **The arms race.** We study them. They change because of us.
5. **The push.** Railway, tanks and shells on one side. Towers, tunnels and great bodies on the other.
6. **The siege.** Bringing down a headquarters is the largest battle of the game.

It can be saved and come back to. Both sides can be ahead and fall behind again.

## 3. What is in, and what is shelved
| In the demo | Shelved for now ✔ |
|---|---|
| Playing the humans against the computer's bugs | **Campaign, story and missions** |
| One planet, made from a seed | The scripted opening. *(The rules behind it, such as Carriers and graves, may stay if they cost nothing)* |
| Factory, supply, research, vehicles, artillery | Holdouts, the other eight broods |
| Changes of size, distance and length in the menu | Playing as the bugs, co-op, versus. Later |
| Every balance number on a slider | |

## 4. The way there: builds you can open
Each one is in the user's hands before the next begins, and what they say changes what comes next. **Gameplay before looks** ✔: everything new is a plain stand-in until it plays well.

| Build | You can | New underneath |
|---|---|---|
| **1. The battle** *(done; the user: "this is a good little example")* | Command squads, drag artillery, change every number while it runs | Window, orders, settings, the new soldier, **the F12 developer panel: cheats, debugging and full logs** ✔ |
| **2. The real game loop** ✔ *(next: "get a demo of the real game loop in to my hands next")* | **Win and lose, headquarters against headquarters,** on one large map. Dig resources, **make ammunition and the big things: artillery pieces and the like ✔**, carry the ammunition to the front, and go short when you don't. Order people and Engineers for a price, build defences and works. The Hive does the same its own way and leaves you alone until your side attacks it ✔. Besiege it | Battle and factory rules become one world. Both headquarters. Supply. Engineers and building. The computer's bugs grow by themselves, and make war by themselves once attacked. Plain stand-ins for everything new |
| **3. More of it** | Whatever playing build 2 shows is missing: deeper works by hand, tanks, save and load | Vehicles, saving |
| **4. The long war** | Cross the planet: second towns, railway, research, bugs that come back changed. Save and load | Whole planet, both computers' strategy |
| **5. The demo** | All of it, start to finish, playing the way the user wants | **Now the looks:** models, effects, sound, then the film |

**The next demo has the full map** ✔ (4 December 2026): *"the next demo needs to feature the full map and map generation, resources and resource generation on top of the other requirements pre established"*.
- **The whole planet, made from a seed,** as in [PLANET.md](design/PLANET.md): 32 km across as standard, the two headquarters 15 to 22 km apart, small and vast as settings. No stand-in map of a few kilometres.
- **Resources are generated** by PLANET.md section 4: a starting pool near each headquarters, the rest different in every game, richer further out, fair to both sides. A new game asks for the seed, size, how common and how rich, and shows the map it made.
- **On top of everything already asked for,** all in the same demo: both headquarters and winning or losing · digging, making and carrying · ammunition that looks after itself · Engineers who build · research that unlocks the artillery building · people ordered for a price · a Hive that grows and is passive until attacked · officers and veterans who hold their fire · the classic orders, ghosts and formations of [CONTROLS.md](CONTROLS.md) · camera that turns on the middle button and zooms out to the whole map · saving and loading · F1 and F12.
- Parts may be built one after another and looked at by us, but **what the user is handed as the next demo has all of it.**
**The last test: push it until it breaks** ✔ (4 December 2026): *"After the demo is fully finished and ready to go add a final test 'push it to the crashing point and record how many units on screen it takes to make it crash/unplayable'"*. Once, at the very end, on the finished build, with the graphics card free.
- Add units in steps, **all of them in view and fighting,** until it crashes or can't be played. The F12 cheats put them there; the fixed number of places for bodies is lifted for this test, so that the PC is the limit and not a number in our code.
- Write down the units on screen at each point: below 60, below 30 and **below 15 frames a second (unplayable)**, when the war can no longer keep up with real time, and the crash, with what gave way: processor, graphics card, its memory, or a fault of ours.
- Two runs: bugs and soldiers fighting close together, and the same seen from far out. On Normal and on Low graphics.
- A crash from a fault of ours is repaired and the run repeated. A crash because memory is full becomes a plain limit or warning in the game, never a silent close.
- Each run fits the testing rule: 15 minutes, cut off at 20. The user gets one small table in plain words.
**Words on the battlefield must be readable, F12 most of all** ✔ (4 December 2026): *"f12 dev mode also has layers of overlapping text on units so we wanna remove that or make it clear and legible so fix that in future version"*. Why it happens: F12 writes its own label over the squad's ordinary one, letters stand on the bare ground, and nothing keeps labels apart.
- **One label per group, never two.** With F12 open its line joins the ordinary label instead of lying over it.
- **No two labels ever overlap.** One place decides for all of them, buildings and markers included: they move aside, and when there is no room the less important one goes (chosen first, then in trouble, then nearest the cursor).
- A dark plate behind the words. Nothing is written under panels or the bottom strip, and the line that names the cheats gets a plate too.
- **F12 opens quiet:** nothing written on units until a box is ticked. The *why* line shows only for what is chosen or under the cursor. Zoomed out: numbers only.
- Check it in a crowd: 10,000 bugs and 50 squads, everything ticked, looked at close and from far.
**Removed in v0.1.2. A new tutorial comes later (the owner, 6 December 2026).** The text below is kept as history.
**The tutorial** ✔ (4 December 2026): *"Demo should be heavily and tutorialized for a new player, requiring them to click teh appropriate things and assuming they are new to RTS games. It should only run so far as to teach them how to build things, train new units, and then tell them their goal, colle3ct resources build new things, and defeat their enemy, also cover unique mechanics to our game like the ammo and how troops think/behave, what your orders do. Write it all in comic sans for the tutorial text. seperate from the other UI text."*
- **It assumes somebody who has never played an RTS** ✔: what the mouse buttons do, how to look around, how to select, how to give an order.
- **One thing at a time, and it waits until they have done it** ✔. The right button, unit or spot is lit up and pointed at, and the rest is dimmed. A wrong click does no harm: the same step says again, in other words, what to click.
- **It teaches, in this order:** look around · select · move · build a mine and an ammunition works with Engineers · order new people at the headquarters · a depot, and ammunition that travels by itself · **what is special here** ✔: what an empty-box sign means, that soldiers take cover, shoot and look after themselves, why green ones shoot early and veterans and officers wait, what each order really does, ghosts and formations, hold fire, and that the bugs leave you alone until your side shoots.
- **v0.1.1 (the owner, 6 December 2026):** it starts from the starter kit (shown; v011b: lit together), then teaches building something the kit lacks (a hospital); ammunition is the supply depot, an ammo crate, and one step on how it moves (works, workers or belts, supply depot, runner, crate); no step restates a rule (how soldiers think, green men and rockets were cut); no hold before the war; the box sits top middle; steps say "Click Next"; time drops to 1x when a step ends. `reports/v011-tutorial.md`.
- **v011b (the tutorial-run notes, 6 December 2026):** the whole starter base is lit at once; the view goes to what a step is about before it asks anything and then stays put (it follows only the squad being ordered); the box moves aside from what is lit; the Engineers' card is pointed at; "build zone" is the one name and its edge is shown; a step already done when it begins offers Next; time dropping to 1x is said; Shift's queue, one man alone, and Ctrl+number each have their own step. `reports/v011b-tutorial.md`.
- **Then it stops** ✔ and tells them the goal: collect resources, build, destroy the Hive, keep your headquarters. No steps after that. The same war simply goes on.
- **Comic Sans, for the tutorial's words only** ✔, so they are never mistaken for the rest of the screen. Read from Windows when the game runs (`comic.ttf`, not shipped with us), and the next best friendly letters when a PC doesn't have it. The ordinary letters stay as they are.
- Plain short sentences, no jokes (the user writes those) ✔. Skip a step, skip it all, and start it again from the menu. Offered on the first start. Where it stands is saved with the war.
- **For the builders:** every button, panel and kind of unit needs a name the tutorial can point at and ask about ("has been pressed", "is selected", "stands"). Put that into the contract before the panels are made.
- **The final, final check** ✔: *"IT should be run through once by a agent 'player' questioning things as they go at the very end as a final final check."* After everything else, the breaking test included: one agent who built none of it and pretends never to have played an RTS goes through the whole tutorial once and on into the war, writing down every question it has at the moment it has it. What confused it is repaired before the user gets the demo.
**Keep it simple** ✔ (4 December 2026): *"dont have to make guns, just ammo lets not over complicate"*, then, making it clear: *"have to make artillery pieces etc but each individual soldiers gun isnt a supply item that needs to be filled up that would be tedious, its already bad enough to have to manage the ammo"*.
- **Soldiers arrive armed.** Their own rifles and machine guns are never made, stored, carried or refilled.
- **Artillery pieces are built in their own building, and that building must be researched first** ✔: *"artillery pieces ARE made still, as in they still require building in a specific building you have to research to unlock"*. So build 2 has research: research, then the building, then the guns. Later vehicles work the same way. Keep the first research list short.
- **Ammunition is made and carried, and must not be a chore.** Few kinds, short chains. Carrying, sharing out and refilling happen by themselves; the player decides where depots stand and what comes first, and acts only when something is wrong. No ammunition by the man or by the squad to manage by hand.
- When in doubt, leave it out. This wins over every longer chain in `docs/design`, the soldier's rifle and kit in PEOPLE.md included.

**How long a war lasts** ✔ (4 December 2026): *"Game length is not an issue, in fact 2 hours would be considered short, think about how long it takes to beat vanilla factorio. We can worry about PVP balance later"*.
- **A war is played over many evenings: tens of hours, not two.** Nothing is cut, hurried or made weaker to fit one sitting. This wins over every plan that says a war lasts one to three hours.
- **So saving and loading belong to the first version the user gets.** Save at any time, several saves, an automatic save every few minutes, and an old save still opens after an update where possible. Save the state itself: playing back tens of hours of orders is no save. Every new part of the rules must be able to write itself down and come back exactly (same hash) from its first day, because adding that afterwards is the expensive way.
- **There must be enough to do for that long:** room to grow, richer ground further out, a factory that gets deeper, research, a Hive that grows with you. The first version may hold only the beginning of it, but nothing in it may stand in the way: map size, counts, stores and the Hive's growth are not built for a short game.
- **Fairness between players is for later** ✔. For now it is one player against the computer's Hive.
**Who shoots first** ✔ (4 December 2026): *"make the enemy ai bugs passive until attacked by the player, but have the players units auto attack enemies in range, they wait longer to engage at a closer range (with more accuracy) if they are veterans or have commanding officers in the squad or nearby"*.
- **The bugs are passive until the player attacks them** ✔. They dig, carry, grow and walk past. They never start it.
- **The player's units open fire by themselves on any bug in range** ✔. So the war usually begins because our own people shot at something walking by. Nobody says so in words.
- **Green soldiers fire early, far and badly. Veterans, and squads with an officer in them or nearby, hold their fire, let them come closer and hit more** ✔. One rule for the range at which a squad opens up and its accuracy: experience plus officer. Soldiers earn experience by living through fights. Both show on the squad's label.
- *Proposals, all settings on F1:* attacked means shot at, shelled, or a building of theirs damaged, by hand or by itself. The nest that was hit answers at once and the link wakes the rest of the hive within a minute; after that it is war for good. An order "hold fire" lets the player delay it.

**Classic orders and hotkeys** ✔ (4 December 2026): *"troops need classic orders, hotkeys from other RTS games, search up those common commands and make sure ours has the same"*. Attack-move, stop, hold, patrol, queued orders with Shift, control groups, select all of a kind, rally points and the rest, on the keys RTS players already know. The list and the keys are in `docs/CONTROLS.md` (being written the same evening); it wins over older key lists.

**Placing troops: ghosts and formations** ✔ (4 December 2026): *"The way call to arms has you drag and each troop shows a ghost of itself taking cover or wherever they will be whne you release the click is a good way to do things for ordering troops around in certain formations as well as having a formations button a-la Total War Warhammer"*.
- **Hold and drag: every selected soldier shows a ghost of himself at the very spot he will take,** in cover where there is cover, facing the way you dragged. Let go and they go there ✔.
- **The ghost tells the truth.** The rules work out the places (one question to the rules that changes nothing, like `FireGuess` for artillery), the picture only draws the answer, and the order sends exactly those places. Standing, kneeling or in a trench: the ghost shows it.
- **A formations button** with a short row of formations for what is selected ✔. The ghosts change at once when you pick another.
- **Camera, the same evening** ✔: *"middle mouse hold lets you rotate the camera, allow for large zoom outs as well"*. Holding the middle button turns and tilts the view (it does **not** drag the land; that moves to the edges, arrow keys, minimap and Alt+middle). The wheel zooms out until the whole map fits on the screen, and bodies become clear markers when they are too small to see.
- *Proposal:* troops keep their formation while they walk and drop it for cover when shot at. Ghosts are the soldier's own model, see-through, one colour in cover and another in the open.
**How build 2 is made, its map, numbers and stages: `docs/LOOP.md`.**
Build 2 takes in what used to be two builds (headquarters, then the works), because resources and supply **are** the game the user asked for (4 December 2026: *"HQ vs HQ large map with resources, supply chain etc"*). **The itch.io page is on hold** ✔ until the game is that. The user plays with 10,000 bugs and 600 soldiers.

## 5. Settings in the menu from build 2
Planet size · distance between headquarters · each side's starting stock · each headquarters' health, armour and what it costs to make somebody · the Hive's link range · how boldly the bugs expand and attack · how fast they change.
