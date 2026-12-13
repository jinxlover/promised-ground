# v0310-spectate (issue 93)

Aircraft in the Spectate battle, and a battle that goes on for as long as somebody watches. Plan 20, section 6.8. Branch `upstairs/v0310-spectate`, with main as of #137 in it: medics (83), asks (84), minds (85) and picture (89) too.
**Built and read, never run:** no test and no game run, as the rules say. First numbers only, all in `data/spectate.json`.
Files: `src/Dirtside.Sim/SpectateAir.cs` (what the data says); in `War/`: `BattleSim.War.SpectateAir.cs` (the steps), `...SpectateFleet.cs` (strip, hangars, aircraft, who comes home next), `...SpectateOn.cs` (how it goes on).

## The plan and the issue, line by line
| Asked | How |
|---|---|
| **Call** and **air** steps | `air.steps`: `call` strike, cover or lift; `air` medics, answer, rocketBug or wounded. Tried each second for `patience` seconds, then left out; with `every` it comes round again. No step waits for another |
| The script's calls stand for the commander's clicks | Each is one order of kind `Call` through the script's own door. What the rules refuse a player is refused here too. Nothing strikes by itself |
| A full strip with three hangars behind the line, from the start | Laid at tick 0 by the rules' own ways, crewed and filled. **Five hangars, not three:** the plan's three, and two more so that each Sparrow has a bay ("Chosen here"). The place is looked for round `air.strip`, so it fits whatever the starter kit left free |
| One pass of each load in the first five minutes | Bombs at second 1, fire 8, small bombs 20, cannon 45, rockets 75, smoke 105, the big bomb 140. **A load is done when something of it has fallen,** not when the line is given: called off first, it is laid again, until 230 to 270 s. The line lies ahead of the bugs, by as far as they walk until it is flown |
| A Billygoat over the trench | From second 30. It comes back by itself after each reload; a lost one is replaced |
| A Lifter Mach 1 lands one squad and ropes another | Second 20, landed behind the line; second 130, down the ropes into the front trench. Turned back on the way: flown again. **The plan says "onto the wall": this battle has no wall** |
| One with medics fetching wounded | A Medic team goes aboard at second 5. Four bandaged men lie beside the battle, more than 500 m from the ship. Its Lifter Mach 1 then goes by itself, by the rules of 83, for them and for whoever falls later |
| A sergeant's bubble that gets its strike | A request that has stood 5 s is sent with `AskSend`, as the window's Send does. Later on it goes before the script's own strikes. The request is 84's and is in. **The bubble's words are 91's:** until it is merged only the radio line and the mark show |
| One Rocket bug, clinker | From second 330, while the Billygoat is over the line; 45 s later Sparrows with rockets go for its mark and throw their clinker. One at a time, every 8 minutes. After 3 minutes it goes home. The Billygoat throws its clinker too |
| One aircraft nearly sure to come down | The Rocket bug fires at that one Billygoat until it is down, and grows a missile every 5 s. Its crew hold their place: two boxes of clinker, no diving away. **Nothing is wrong with it before it is hit;** the first hit leaves it 35 in 100, the second brings it down. Hit once and home: it is mended, comes back, and is fired at again. Never one that carries people |
| Never on our own men | No line with one of ours in its danger and 6 m more, nor near a building of ours. If somebody walks in under it, the Sparrow is called home 4 s before |
| Never crashes | Every name, row, squad, strip, aircraft and nest is looked up and asked for; what is missing leaves its step out |

## It goes on
Before, the last wave came at 8.5 minutes, the stores ran dry, and a lost line stayed lost.
- **Waves:** after the last one another every 80 s, one nest for each 45 riflemen we have left (2 to 8). None while more than 1,400 of their bugs live; after 200 s it comes unless twice as many do.
- **A lull:** under 130 riflemen the bugs draw off, squads come out of the ship, and the same nests come back when 280 stand there, or after 4 minutes.
- **Kept up:** goods for ship and hangars, the ship's walls (so the battle never ends), labourers, Engineers, lost tanks and gun pits. Our ruins more than 60 m behind the line are marked for labourers to clear, or nothing could be built there again; meanwhile a pit goes into a new row right behind.
- **Aircraft:** a lost one is made again in its hangar, a fallen hangar is ordered again, by the player's own orders; with no place for the hangar the aircraft are made all the same. One that has stood outside its bay with nothing to do for 4 minutes isn't counted any more, so another is made in the empty bay. Later there is a strike every 100 s, a lift every 150 s.
- **Nothing grows:** every list is as long as before or fixed; nests' entries are used again; dead bugs rot after 4 minutes. One thing lies longer: the one dead Tunnel bug of each mixed nest is a wall for up to 20 minutes (`carcass.lies`) and keeps its nest's place so long. That is some 90 places of about 175 at the most, so the next wave has room.

## Chosen here
- **Five hangars.** Landings come one after the other, about a minute each, so three Sparrows can't fly six loads in five minutes (worked out on paper). Before, three more came as guests and vanished at the map's edge; but aircraft live in hangars (the owner), so now all six live here, and all six are in the air at the start. One of the ten bays is empty.
- **One Sparrow comes home at a time;** the others circle over the ship until it is their turn. Six that wait for one strip at once would run out of coal (180 s and 60 more).
- **The first hit on the Rocket bug's mark counts for more** than 500 (`rocket.worn`): else three would have to hit. Only in this battle.
- The script's speed for a crowd is one number, 2.5 m/s (`air.pace`). Most loads so fall on ground the bugs are only coming to, where "Bugs gone" can't call them off.
- The work of loading a Sparrow takes half the time in this battle (`numbers`), so one is ready more often. Worked out anew for the hangar's waiting work (#137): hanging 7 s, belts 3.5, coal 2.5. The walks can't be halved: see below.
- The strip runs across, some 500 m behind the line, between the ship and the guns.
- The fires, the lamp and flares are what our men see by at night. By dark the script's lines lie nearer, or nobody could point.

## Loading since #137, on paper
- **One pass of each load in the first five minutes still holds, as no loading is in it:** all six Sparrows begin in the air, each with its load on and its cannon full; the Billygoat and the Lifters stand filled (`PlaneIn` gives them everything at once).
  Only a load whose Sparrow is lost before its pass has to be hung on another.
- **Later:** a full load from nothing takes some 140 s here (165 in a war; 70 before #137), one pass some 28. With the flight, the wait for the strip, the landing and the way in a Sparrow is back in some five minutes, so the six of them
  give one about every 50 s; the script asks for one each 100 s, and the sergeants for some.
- **Labourers:** five hangars want 3 each, and 15 are put there and tied to them before the first tick. Who falls is replaced from the others; the ship makes more when fewer than 40 are left.

## Where the strip lies
Read from the map's own heights and ore with a small program: no battle was made, nothing stepped. Of 14,265 places and ways, 745 take a full strip with five hangars on one side and leave room to land, 259 of them well inside the map (three hangars: 822 and 277). With eight buildings put at random round the ship one of the 745 was always free in 400 tries, and one of the 259 in 92 of 100. So the script looks well inside the map first, then nearer the edge; with the real buildings, and in the same steps. Room for fewer than five: so many are laid, and the Sparrows that are there fly the other loads later. If none fits at all, the battle has no aircraft.

## Every new array, and the line that clears it
All of it belongs to the script (`SpectateStage`), which is made with the battle, ends with it, and is never saved.

| What | Kept by | Cleared by |
|---|---|---|
| `SceneAir.Does`, `Due`, `Since`, `Turn`, `Loads` | step of the script | nothing to clear: no slot of anything. `Since` and `Due` are written by `SceneLooked` as a step is done or given up |
| `SceneAir.Line` | step; a line's Serial, never used again, or a squad's place + 1 | `SceneLooked` as the step is done or given up; `SceneStrike`: the line is off; `SceneLifted`: the trip is over |
| `SceneAir.Kept` | squad; holds its first man's Id + 1, never used again | `SceneLift` as it is flown; all at `air.keep` (300 s). Another man there: it counts for nothing |
| `SceneAir.Lifted`, `To`, `Goal` | squad; the same Id (`Goal` only counts with it) | `SceneLifted`: the trip is over, or the squad's place was used again |
| `SceneAir.Out`, `OutAt` | aircraft's place; holds its Number, never used again | `SceneStands`, every 10 s: it flies, is in its bay or gone, or another is there |
| `Rocket`, `Nest`, `Worn`, `Ask` | one each: an Id, a nest's number, two Numbers | `SceneRocket` when it is dead; `SceneRocketComes`; `SceneAnswer` |
| `SpectateStage.Nest`, `Aim`, `Ref` (old, now as long as the list of nests) | a nest of the waves | `Press` when it is dead; `SceneJoins` uses the entry again, and takes out an older one with the same number |
| `SceneAir.Look`, `First` | step; a tick | nothing to clear: written each time it is looked at |
| `Seeks`, `Load`, `Spots`, `Many`, `Next`, `From`, `Near`, `Soon`, `Through` | the one strike that looks for a place now | `SceneStrike` writes them all as it begins; `SceneNext`: `Seeks` is -1 when it is over |
| `SceneAir.Bugs`, `Hard`, `Built` | squares of 5 m before the line; our buildings' places | `SceneCounts`, made anew each time (at most once a second) |
| `Ox`, `Howitzers` (old) | squads of tanks | `SceneTankList`, made again before each use |

## Report lines (files of others)
- `BattleSim.War.CraftDodge.cs` (Rocket bug's): one condition in `LookOut`: the crew of the one aircraft the script's Rocket bug is after don't dive away (`SceneHolds`, false in every other battle).
- `tools/spectate.smoke.txt`: goes on to 15 minutes, four pictures more. Nothing on the wire.

## The review's findings
| Finding | |
|---|---|
| Gun pits never built again: ruins in the way | Real. Ruins are marked to be cleared, and there are two rows more to build in |
| A missing hangar stops new aircraft | Real. It goes on to the aircraft now; a hangar's place is looked for once a minute, for as many as stood at the start |
| Cover orders every second, refused and recorded | Real. Asked first |
| A strike or lift counted as done when given; no lead | Real. As in the table above |
| The Billygoat smokes before it is hit | Real. Nothing is done to it before a hit |
| "Nearly sure to come down" wasn't | Real. One bug, one mark, until it is down |
| A guest keeps the strip it booked | Real. `SceneKeepsUp` lets it go; it matters for the Sparrows that circle now too |
| Guests without a hangar vanish in the air | Real. No guests any more |

The second review (pull request 136):

| Finding | |
|---|---|
| Numbers in the code | All in `spectate.json` now, with the same values: `hangarAgain`, `there`, `sureAfter`, `soon`, `wall`, `hard`, `through`, `flock`, `waits`, and more in `rocket`, `wounded` and `goesOn`. What is left in the code are guards at the map's edge, tries and sizes of lists |
| Each strike went through all bodies and buildings | The bugs and our buildings are counted once in a second, for all strikes, and only in a second in which one looks for a place. A step is looked at in a tick of its own, and a strike tries one place a tick, so the rules are asked twice in a tick at the most. A line may be given up to a second later than before |

Found while at it: a squad whose trip had just ended, or a Rocket bug's nest just after its death, could have been taken anew before it was cleared up. A Medic team aboard its lifter was told again each time its men were all in bed; a team of another aircraft could be taken. Now an aircraft that has a team is left alone.

## The review of the whole release
The script was followed for thirty minutes of battle, with everything that can be lost being lost: strip, hangars, aircraft, nests, the line, the ship. Read only, never run.

| Finding | |
|---|---|
| A nest that hides in a hole from our aircraft counts nobody for a while, and the script took it for dead | Real, seldom. It would have stood where it came out for the rest of the battle: never sent on, never drawn off, not counted. `SceneNest` keeps it now, for the waves, the lull and the Rocket bug's nest |
| A wave's nest raised in the very second its place became free was still the Hive's own, or wild | Real, seldom. The script let go of it at once. `SceneRaised` clears what the Hive kept of the last nest there |
| For each aircraft that stands in its hangar the window made the whole list of building kinds twice in every frame (the mouse over the land), and for each labourer near a hangar whenever the ground crew may speak | Real: time and garbage, in every war, more with each aircraft. It reads the list `WarSight` keeps (`CraftHand.Roofed`, `CommentAir.Roofed`) |
| A labourer killed while he drew his trolley spun half round in one tick as he fell | Real. He falls the way he was turned (`CrowdTrolley`) |
| One who only went down wounded at his trolley still spun about on the ground | Real: only the dead were kept. Whoever can't turn himself (dead, wounded, hurt, thrown down, getting up) stays as he was turned. Crawling to cover he comes round slowly. Held, dragged, carried or aboard, he lies as the rules have him. A knock back or aside plays the fall that fits the way he is drawn |
| Strip gone: no more aircraft | Not real: nothing but the player takes a strip down. It is holed and mended |
| Lists that fill: aircraft, wrecks, rounds, darts, smoke, voices, labels, notes, log, recording | Not real: each is fixed or has an end, and says so when something finds no room |

## Checked
Release build, whole: 0 errors, the 18 old warnings. Number check: the same 266 old faults; `spectate.json` reads. Save check: the one old fault (`s_postsFull`). **Not run:** tests, the game, the steps, the strip's look on the real map.
**Cost:** a tick at most one step, and for a strike one place: our men once, and what the rules' guess costs, twice at the most. Once a second, if a strike looks, all bugs and buildings. Four times a second each Sparrow on its way. Once a minute our ruins. Laying the battle out takes a little longer.

## Left
- Nothing of it was seen. Most likely to be off: how soon the first bursts fall after the smoke, whether 130 and 280 riflemen are the right marks for a lull, and how long the Rocket bug needs: a fire on the ground before it draws its missiles off, and a hill hides the Billygoat.
- Six Sparrows need some six minutes to come down one after another, so the sky is full at first and thins out later.
- A lift that turned back in the later part of the battle isn't tried again at once: the next one comes after 150 s, and its squad walks.

## For DEV_NOTES
- **The Spectate battle's script** is data: a new scene is a step in `data/spectate.json`. A new kind of step: `SceneDoes`, its name in `SceneLays`, its line in `SceneNext`. It returns true when done; patience and repeats are there already.
- **An order that was taken isn't a thing that happened:** a line can be called off ("Bugs gone") and a trip turn back. Keep the line's Serial or the squad, and look at `CallSlot.Begun` or where the squad is. A line's place in `_calls` is emptied a few seconds after its last burst: look at least four times a second.
- **Our ruins never go by themselves** and nothing can be built on one. Whoever rebuilds by script must mark them (`Deconstruct` with the ruin's Number in Group).
- **Ask before you order** (`GuessCall`): every order given stands in the battle's recording and the log, refused or not.
- A scene that needs an aircraft in the air at once: `SceneFlies` (circling, Task KeptUp, so any line may have it). KeptUp burns no coal; one on its way home that waits does, 180 s and 60 more.
- Landing Sparrows take the strip for about a minute each, one after the other. Plan by that, not by loading times.
- Where people or bugs are put down before the first tick, `CountNear` knows nobody yet (the table of bodies is made in the step).
- `SpectateStage.Ox` and `Howitzers` name squads by place: make the list again before use (`SceneTankList`).
