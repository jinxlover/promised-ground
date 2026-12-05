# Everything the next demo must have, and where it stands

From `DEMO.md` and `PLAN.md` section 1, 4 December 2026. **Done** = seen working at the join (`reports/loop.md`). **Stand-in** = there, but plain or by simple rules. Tracks: works, build, hive, hands, panels (`LOOP.md`, `CONTRACTS.md`). Whoever finishes a line marks it here.

| The user's wish | State | Track |
|---|---|---|
| Destroy their headquarters, keep yours; nothing else ends the war ✔ | Rules end the war; headquarters hurt only by simple rules | build |
| Bugs have a headquarters with the largest link circle, 2 km ✔ | The Hive stands, 2 km on F1; the link does nothing yet | hive |
| Both headquarters very tough ✔; losing theirs breaks every link and its bugs go wild ✔ | 400,000 each; going wild missing | hive |
| A long war over the surface of one planet; campaign and missions shelved ✔ | Done | base |
| The full planet from a seed: 32 km, headquarters 15 to 22 km apart, small and vast ✔ | Done: menu, preview, rules, window | base |
| Resources generated: pool by each start, rest by chance, richer further out, fair; seed, size, how common, how rich, a map shown ✔ | Done; ore is found by going there | base |
| Changes of size, distance and length in the menu; settings: size, distance, starting stock of each side, each headquarters' health, armour and price of people, link range, how boldly bugs expand and attack ✔ | Done (panels): the New war page sets size, distance, both sides' stock, both headquarters' health and armour, the price of people, link range, how fast the Hive spreads; 'how fast they change' waits for the Hive | panels |
| Every balance number on a slider ✔ | Rule for every track | all |
| Dig, make ammunition and the big things: artillery pieces ✔ | Done (works): mines and farms dig into their own store, faster on richer fields; workers walk to buildings by themselves; works make from what trucks bring. The ship keeps 100 of each ore for building (`supply.shipKeeps`, added at the join) | works |
| Carry ammunition to the front and go short when you don't; ammunition looks after itself; few kinds, short chains; you choose depots and what is first ✔ | Done (works): trucks with nobody's orders; depots make a chain by themselves, ore goes the short way, shells first, a lost truck cuts its line for a while; each depot says the minutes of fighting it holds | works |
| Soldiers arrive armed; their guns are never made or refilled ✔ | Done | base |
| Artillery pieces made in their own building, researched first ✔ | Done (build): artillery researched, then the gun works, then a howitzer or mortar made there, then a pit built by Engineers. A pit taken down gives its gun whole to the nearest store: that is how artillery moves | build |
| Research ✔; keep the first list short | Done (build): five entries spaced by price (artillery, bigger trucks, officers, listening post, deeper mines), each unlocking names or raising one number; the list grows at its end. Its own line at the ship, beside the line for people | build |
| Engineers build everything, defences and works ✔; every squad's own engineer builds field defences only ✔ | Done (build): an outline rises only while Engineers work on it; idle teams go to the nearest (the one put first before all), ride when far, mend what is hurt; three teams count in full. Trench line and bunker as plain stand-ins. Each squad's engineer heaps banks where it stands and helps with banks and trench lines near it, nothing else | build |
| People and Engineers ordered for a price at the headquarters; no civilians ✔ | Done (build, hands): squads, Engineers, workers, trucks, officers (after research; refused when every squad has one), and "Fill a squad": one man for the thinnest squad, who walks to it | build |
| The Hive grows by itself, the same way its own way, and leaves you alone until your side attacks ✔ | Passive until hurt; grows nothing; three nests at the ship | hive |
| Its own logic: bugs recycle and carry the dead home; humans burn and spend ✔ | Humans: mines and works scorch their ground for good (works). Bugs: missing | hive, works |
| Humans give bugs dull names; the player sees only those ✔ | Rule for every track | all |
| Besiege their headquarters ✔ | Rules (build): howitzers do most; rifles and machine guns of an attack with no bug in sight fire at the building in reach, a quarter of their damage before armour (F1). A pit with no depot near says so | build, hive |
| Our units fire by themselves at any bug in range ✔ | Done | base |
| Green squads fire early, far and badly; veterans and officers hold their fire and hit more; both on the label ✔ | Done (hands): green open fire far and miss more, veterans and officers wait and hit more; experience is bugs killed; green, seasoned, veterans and officer on the label | hands |
| Classic orders and hotkeys of `CONTROLS.md` ✔ | Some; keys by deed in the contract | hands |
| Placing by ghosts that tell the truth, and a formations button ✔ | Contract only | hands |
| Middle button turns, wheel zooms out to the whole map, markers when small ✔ | Done | base |
| A war lasts tens of hours; nothing cut to fit an evening ✔ | Fast time 16x and 64x in the window, stops by itself when a fight starts (panels). The Hive doesn't grow (hive track waited for the owner) | panels, hive |
| Saving and loading: any time, several, every few minutes, old saves open after an update where possible; same hash ✔ | Done, also on the planet | base |
| Every new part saves itself from its first day ✔ | Rule: `EverythingIsSavedOrMarked` | all |
| Enough to do for that long: room to grow, richer far out, research, a Hive that grows with you ✔ | Planet yes; the rest missing | works, build, hive |
| F1 and F12 ✔ | Done; each track adds its numbers and its F12 lines | all |
| Words readable: one label per group, none overlapping, plates, nothing under panels, F12 opens quiet, numbers only from far ✔ | Done at the base join (50 squads, 10,000 bugs). Not checked again after the panels joined | base |
| The tutorial: for somebody new to RTS, one step at a time, lit and pointed at, in Comic Sans, ends with the goal, skip and restart, offered on first start, saved with the war ✔ | Done (panels): 25 steps in Comic Sans, lit and pointed at; walked again to its end with the real rules at the join, hidden (52 checks, 0 wrong). Its one line on the gun truck is in the orders step | panels |
| 10,000 bugs and 600 soldiers in one fight, anywhere, several places busy at once ✔ | Done in the rules: 4.4 ms a tick | base |
| Everything a player sees says Promised Ground ✔ | Done | base |
| Gameplay before looks: plain readable stand-ins, no new models ✔ | Rule | all |
| Vehicles and supply are in ✔ | Trucks carry for real. One armed vehicle ✔: the gun truck, made at the gun works (artillery researched first), crew of three, takes squad orders, fires by the soldiers' rules, drives to a store within 250 m for a crate when low. Seen in a hidden window: made, labelled, chosen, sent by a right click. Stand-in look: a supply truck with three people on it. No tanks | works, build, hands |
| The arms race is the feel of the whole game ✔ | Planned as the smallest stand-in: new nests lean to what does best, `hive.change` (0 is off); question to the user | hive |
| Players can change the colour scheme ✔ | With the models, later | later |
| The last test: push it until it breaks ✔ | After everything else | at the end |
| The final check by an agent who has never played an RTS ✔ | After the breaking test | at the end |
| The whole war played once, from landing to a headquarters falling, by orders only, before the user gets it | Done (`reports/loop-whole.md`): won by orders at 15:57, lost by doing nothing at 2:32. Not the war of LOOP.md: the Hive attacks once and then nothing defends it; Engineers aren't needed. Two faults fixed on the way (a howitzer pit crashed the war; a depot chain carried 100 at a time) | at the end |
| Limits shown where they bite (squads, guns, trucks, workers, buildings) | 128 squads, 48 howitzers, 48 mortars, 80 trucks, 240 workers, 16 gun trucks, each said with the count where it bites ('Most howitzers: 48 of 48'); buildings give their place back | base, build, panels |
