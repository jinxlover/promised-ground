# THE LOOP (build 2)

**What the user asked for** ✔: *"get a demo of the real game loop in to my hands next"*. HQ against HQ, resources, supply, Engineers, a hive that does the same. This page says how. ✔ is the user's; everything else is a first choice, and every number is on F1. Where it disagrees with longer designs, this page wins for build 2.

## The loop
**Dig, make, carry, fight, run short, push, win or lose.**
1. Your ship has landed. A few squads, Engineers, workers, trucks, four mortars and a pile of crates came with it.
2. Engineers build a mine on ore and an ammunition works. Trucks carry by themselves.
3. You push out to the richer ore between you and the Hive, with squads and a depot.
4. Somebody of yours shoots at a line of bugs walking past. The nest that was hit answers at once; within a minute the whole hive is awake, for good ✔.
5. Squads shoot ammunition away. The depot empties, trucks die on the road, rifles fall silent. You guard the road, build another depot, make more.
6. You research artillery, build the gun works, and haul howitzers forward ✔.
7. You bring down the Hive, or they bring down your ship ✔. Nothing else ends a war.

## Map and time
- One map from a number, 2.4 x 2.4 km, headquarters **1.6 km apart** (menu: 0.6 to 3 km). About 6 minutes on foot, 3 by truck. *DEMO.md's 15 to 22 km stays the later goal; this is what can be played and finished in one sitting now.*
- Ore: a little iron and nitre near each side, copper further out, six rich fields in the middle. No river, no roads, no houses: nobody has been here before ✔.
- One clock: battle seconds. No days. Guess: a war takes one to three hours. It can't be saved yet.
- **Measured** (10,000 bugs and 570 soldiers, every one marching or fighting, 4 threads, while the PC was in use): **7.0 ms a tick, 99 in 100 under 26, worst 51; the budget is 50.** The same on a 3.6 km map: 7.2 ms. A sleeping hive of 4,000: 2.5 ms.

## The two headquarters
| | Our ship | The Hive |
|---|---|---|
| Makes | Squads, refills, Engineers, workers, trucks, **research**, for food and iron, one thing at a time | Nests of 125 bugs, for iron, nitre and sap |
| Health | 400,000, armour 7. Engineers mend it for iron | 400,000, armour 6. They mend it |
| What hurts it | Bug blades, a hundred for several minutes | Howitzers best, then mortars and rockets. Rifles hardly |
| Also | Serves squads near it like a depot | Link circle of 700 m. Outside it a nest needs a living Psybug or it loses heart |

Both health bars are always on the screen. The ship calls from the first bite.

## Making and carrying
- **Dug or grown:** iron, copper, nitre, food. **Made:** rounds (one crate fills everything a squad carries, rockets and grenades too) and shells. Soldiers arrive armed; their guns are never made ✔.
- **Buildings:** mine, farm, ammunition works, depot, gun works, howitzer pit, mortar pit, earth bank. A pit needs a finished gun, and the gun has to be there.
- **Trucks need no orders:** emptiest first, or what you marked **First**. They are real: kill one and its load and driver are gone. Workers carry by hand between buildings close together.
- **Squads and guns draw by themselves** from a depot within 250 m. Beyond that they have what they carry. One sign over whoever is short, and one plain sentence why.
- A full battle of 600 men fires about 11 crates a minute; one works makes 6. Great battles must be saved up for.

## Building
Engineers build everything; you draw outlines and choose what is first ✔. Every squad has one engineer of its own who heaps banks where the squad stands, and can't build anything else ✔. With all Engineers dead nothing is built until the ship makes new ones.

## The Hive
It digs the same ore, carries it home in baskets, grows sap, and makes its nests from that. Its carriers fetch the dead of both sides, and part of their price comes back: whoever holds the field matters. Awake, it keeps a share at home and sends the rest where it pays: roads, depots, mines, lone squads, the ship. It calls attacks back and tries elsewhere. It knows only what its bodies have seen. No free waves.

## By hand, and by itself
| You | By itself |
|---|---|
| Where to build, what is first, what the ship makes, what a works makes | Digging, making, hauling, refilling, mending, digging in |
| Squads, with the classic orders, ghosts and formations ✔ (`docs/CONTROLS.md`). Artillery as before | Cover, rescue, running for ammunition, opening fire on any bug in range ✔ |
| **Hold fire**, if you want to choose the moment | Green squads fire early and badly, veterans and squads with an officer wait ✔ |

If you do nothing, the base keeps running and squads defend themselves. The computer never builds for you.

## How it is made, and why this way
**The battle grew a war; the factory was not joined to it.** One list of bodies, one ground, one clock, the same soldiers, bugs, guns, orders, F1, F12 and recordings the user already plays. The other way (both worlds joined body by body) would have risked days before anything could be fought over, and its machines need hours to make the first crate. The factory rules stay whole for the deeper works. The old battle stays in the menu and gives exactly its old numbers.

## Stages
1. **The loop, thin but whole.** Everything above except the last line of this page. Plain labelled boxes. In the user's hands before stage 2 begins.
2. **The long war.** What the user says first. Then: psy towers and a hive that spreads, trenches and wire dug in play, machine-gun nests, guns that move.
3. **Deeper works by hand** (belts, on the factory rules), saving, tanks.

**Left out of stage 1:** belts, power, smelters, long recipes, sleep and moods, tanks, saving, trenches dug in play (banks and shell holes give cover), water, playing the bugs, new models, effects, sounds, balance rounds.
