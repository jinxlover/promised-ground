# v0310-spectate (issue 93)

Aircraft in the Spectate battle, and a battle that goes on for as long as somebody watches. Plan 20, section 6.8. Branch `upstairs/v0310-spectate`, on strike, cover, lift and the whole hand (#127).
**Built and read, never run:** no test and no game run, as the rules say. First numbers only, all in `data/spectate.json`.
Files: `src/Dirtside.Sim/SpectateAir.cs` (what the data says); in `War/`: `BattleSim.War.SpectateAir.cs` (the steps), `...SpectateFleet.cs` (strip, hangars, aircraft, guests), `...SpectateOn.cs` (how it goes on).

## The plan and the issue, line by line
| Asked | How |
|---|---|
| **Call** and **air** steps | `air.steps`: `call` strike, cover or lift; `air` medics, answer, rocketBug or wounded. Tried each second for `patience` seconds, then left out; with `every` it comes round again. No step waits for another |
| The script's calls stand for the commander's clicks | Each is one order of kind `Call` through the script's own door. What the rules refuse a player is refused here too. Nothing strikes by itself |
| A full strip with three hangars behind the line, from the start | Laid at tick 0 by the rules' own ways, crewed and filled. The place is looked for round `air.strip`, so it fits whatever the starter kit left free |
| One pass of each load in the first five minutes | Bombs at second 1, fire 8, small bombs 20, cannon 45, rockets 75, smoke 105, the big bomb 140. Each is tried for two minutes or more, so all are called by 260 s at the latest |
| A Billygoat over the trench | From second 30. It comes back by itself after each reload; a lost one is replaced |
| A Lifter Mach 1 lands one squad and ropes another | Second 20, landed behind the line; second 130, down the ropes into the front trench. **The plan says "onto the wall": this battle has no wall** |
| One with medics fetching wounded | A Medic team goes aboard at second 5. Four bandaged men lie beside the battle, more than 500 m from the ship. **Needs 83:** until it is in, the team only walks to the hangar |
| A sergeant's bubble that gets its strike | A request that has stood 5 s is sent with `AskSend`, as the window's Send does. Later on it goes before the script's own strikes. **Needs 84 (the request) and 91 (the bubble)** |
| One Rocket bug, clinker | From second 330, while the Billygoat is over the line; 45 s later Sparrows with rockets go for its mark and throw their clinker. One at a time, every 8 minutes. After 3 minutes it goes home |
| One aircraft nearly sure to come down | The Billygoat it comes for has 35 in 100 of its health, an engine out, no clinker, and is told to stay. If it gets away, the next one in reach is as badly off. Never one that carries people |
| Never on our own men | No line with one of ours in its danger and 6 m more, nor near a building of ours. If somebody walks in under it, the Sparrow is called home 4 s before |
| Never crashes | Every name, row, squad, strip, aircraft and nest is looked up and asked for; what is missing leaves its step out |

## It goes on
Before, the last wave came at 8.5 minutes, the stores ran dry, and a lost line stayed lost.
- **Waves:** after the last one another every 80 s, one nest for each 45 riflemen we have left (2 to 8). None while more than 1,400 of their bugs live; after 200 s it comes unless twice as many do.
- **A lull:** under 130 riflemen the bugs draw off, squads come out of the ship, and the same nests come back when 280 stand there, or after 4 minutes.
- **Kept up:** goods for ship and hangars, the ship's walls (so the battle never ends), labourers, Engineers, lost tanks and gun pits.
- **Aircraft:** a lost one is made again in its hangar, a fallen hangar is ordered again, by the player's own orders. Later there is a strike every 100 s, a lift every 150 s.
- **Nothing grows:** every list is as long as before or fixed; nests' entries are used again; dead bugs rot after 4 minutes, so there is always room for the next wave.

## Chosen here
- **Three guests.** Landings come one after the other, about a minute each, so three Sparrows can't fly six loads in five minutes (worked out on paper). Three more are in the air at first, fly one line each and leave over the map's edge, where they are taken away, as the ship's own craft are. If a bay is free, one stays.
- Sparrows are loaded in half the time in this battle (`numbers`), so one is ready more often.
- The strip runs across, some 500 m behind the line, between the ship and the guns.
- The fires, the lamp and flares are what our men see by at night. By dark the script's lines lie nearer, or nobody could point.

## Where the strip lies
Read from the map's own heights and ore with a small program of mine: no battle was made, nothing stepped. Of 14,265 places and ways, 822 take a full strip with three hangars and leave room to land, 277 of them well inside the map. With eight buildings put at random round the ship one of the 822 was always free in 400 tries, and one of the 277 in 97 of 100. So the script looks well inside the map first, then nearer the edge; with the real buildings, and in the same steps. If none fits at all, the battle has no aircraft.

## Every new array, and the line that clears it
All of it belongs to the script (`SpectateStage`), which is made with the battle, ends with it, and is never saved.

| What | Kept by | Cleared by |
|---|---|---|
| `SceneAir.Does`, `Due`, `Since`, `Turn`, `Loads` | step of the script | nothing to clear: no slot of anything. `Since` and `Due` are written as a step is done or given up |
| `SceneAir.Kept` | squad; holds its first man's Id + 1, never used again | `SceneLift` as it is flown; all at `air.keep` (300 s). Another man there: it counts for nothing |
| `SceneAir.Lifted`, `To` | squad; the same Id | `SceneLifted`: the trip is over, or the squad's place was used again |
| `SceneAir.Guest`, `Leaves` | a guest; an aircraft's Number, never used again | `SceneVisits`: gone, taken away at the edge, given a bay, or on the ground |
| `Rocket`, `Nest`, `Worn`, `Ask` | one each: an Id, a nest's number, two Numbers | `SceneRocket` when it is dead; `SceneRocketComes`; `SceneAnswer` |
| `SpectateStage.Nest`, `Aim`, `Ref` (old, now as long as the list of nests) | a nest of the waves | `Press` when it is dead; `SceneJoins` uses the entry again, and takes out an older one with the same number |
| `Ox`, `Howitzers` (old) | squads of tanks | `SceneTankList`, made again before each use |

## Report lines (files of others)
`tools/spectate.smoke.txt`: goes on to 15 minutes, three pictures more. Nothing else: no shared file of the rules or the picture, nothing on the wire.

## Checked
Release build, whole: 0 errors, the 18 old warnings. Number check: the same 266 old faults; `spectate.json` reads, and its three new `numbers` are known. Save check: the one old fault (`s_postsFull`).
Built once more in a throwaway copy with medics, asks, minds and picture as they stand today: the rules compile together. **Not run:** tests, the game, the steps, the strip's look on the real map.
**Cost:** once a second a look through the steps and our squads; a strike that waits for a place goes through all bodies up to about thirty times in that second. Four times a second each Sparrow on its way. Laying the battle out takes a little longer.

## Left
- Nothing of it was seen. Most likely to be off: how soon the first bursts fall after the smoke, whether 130 and 280 riflemen are the right marks for a lull, and whether the Billygoat really falls (two missiles, each a little better than even).
- An aircraft that set down hurt in the field is patched by its crew and flies home, as in any war. If it never can, it keeps its bay and isn't replaced.
- Guests vanish at the map's edge: a watcher who follows one there sees it go.

## For DEV_NOTES
- **The Spectate battle's script** is data: a new scene is a step in `data/spectate.json`. A new kind of step: `SceneDoes`, its name in `SceneLays`, its line in `SceneAirNow`. It returns true when done; patience and repeats are there already.
- A scene that needs an aircraft in the air at once: `SceneFlies` (circling, Task KeptUp, so any line may have it).
- Landing Sparrows take the strip for about a minute each, one after the other. Plan by that, not by loading times.
- Where people or bugs are put down before the first tick, `CountNear` knows nobody yet (the table of bodies is made in the step).
- `SpectateStage.Ox` and `Howitzers` name squads by place: make the list again before use (`SceneTankList`).
