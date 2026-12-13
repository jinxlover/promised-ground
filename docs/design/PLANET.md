# THE PLANET: size, distance and how maps are made

**The user's direction (4 December 2026)** ✔
1. The map is large. **Reaching the enemy's base takes a long time,** until advanced late-game transit, which isn't in yet.
2. Resources work as in Factorio: **a starting pool in a starting zone, and the rest semi-random, so every match is different for both factions.**
3. **Regions are only looks.** They give no gameplay or research advantage, and any resource can appear anywhere.
4. Few things in the ground. Depth comes from refining them.
5. **Advanced resources lie far away,** so nobody needs them, or trains, early. A finished game never needs dozens of trains.
6. **Gravity is 0.9 of Earth's: 8.83 m/s2,** everywhere on the planet. People and loads weigh a tenth less. Mass doesn't change, so starting, stopping, turning and being knocked over are no easier, and grip and recoil are slightly worse. A lobbed shell flies about 11% further, before air drag.

7. **In single player nobody was here before you.** The map holds nothing human until you land.

Everything else is a proposal, and numbers are first guesses. Where another file disagrees about size, distance or what lies where, **this file wins.**

---

## 1. Size

| | Standard planet |
|---|---|
| Across | 32 km |
| Districts | 64, each 4 km square |
| Kinds of landscape | 10, **looks only** |
| From First Field (where you land) to the Sextons' great court, where the Hive stands | **15 to 22 km** |
| Patches to find | About 90, few and rich |

Settings: *Small* (16 km, for shorter matches), *Standard* (32 km), *Vast* (48 km). Distances between the two sides scale with it.

---

## 2. How long things take

Made by `data/distance.py`. A day is 40 minutes.

| | First hills, 1.5 km | Second colony, 9 km | Great court, 18 km | Far side, 30 km |
|---|---|---|---|---|
| On foot, stopping at night | 12 min | 2.8 days | **5.6 days** | 9.4 days |
| Mule, no road | 6 min | 1.4 days | 2.8 days | 4.7 days |
| Mule, road you built | 3 min | 19 min | 38 min | 1.6 days |
| Train, track you laid | 1 min | 8 min | 15 min | 25 min |
| Lifter Mach 1, 12 km hops between airstrips | 1 min | 4 min | 8 min | 12 min |

**A march on the great court is nearly four real hours at normal speed.** You build at home while it happens, and can speed time up when both are quiet.

**Distance is beaten by building, never by waiting for an upgrade.** Track to the court is 1,800 pieces: a month of a small works, or nine days of a good one. Every kilometre of it then has to be held.

### Late transit: reserved, not designed
Something after today's last stage will make the planet small. It is **deliberately left out for now**. Nothing in the current design may depend on it, and nothing may do its job early.

### Closing the loophole
If things from orbit could land anywhere, distance would mean nothing. So **orbit has a reach.**
- Strikes, crates and anything else from orbit work only within **4 km of a working beacon mast.** The headquarters carries the first on its roof.
- Later masts need radios (stage 4), power and people, and can be lost.
- An expedition may carry **one field beacon:** heavy, two people, one use. It is for the worst moment of the march.
- Beyond reach, you have what you carried, and the guns you towed.
- **Guns reach from where they really stand.** A battery off the battlefield can help over up to 5 km, slowly and loosely, only on a place that was prepared, and only while somebody watches. It can be walked to and taken ([ARTILLERY.md](ARTILLERY.md) 5).

---

## 3. An expedition
Far marches are a main part of play, not empty time.

- **Plan:** who goes, what they carry, where they sleep. A soldier carries about two days of food and one hard fight. The rest goes on Mules.
- **Camps each night.** They dig in by themselves. Nights are when things happen.
- **Leave something behind you.** A Picket every few kilometres gives beds, stores and a way home. A chain of them becomes a road, and then a railway.
- **Wounded** must be carried back, or held somewhere. Two days out is a different war from ten minutes out.
- **Turning back** is often right, and always allowed.
- **Going deep changes people** (PEOPLE.md, *Coming home*).

### The same for them
Bugs walk too. A great force from the court needs **more than four days** to reach First Field, by trails, tunnels and dark.
- So forecasts are honest: watchers, balloons and Pickets see real movement, days ahead.
- **Distance is your best early wall.** What attacks in the first weeks is the nearest household, not the court.
- As you build toward them, you build them a road to you.
- **They grow towers as they come.** A Comb (psy tower) behind them keeps them linked to the hive, and a march past the last one is a risk they plan for. Scouts who find a new tower have found where the next attack starts.
- **You can see from above whose ground it has been.** What bugs hold gets greener. What we hold gets greyer.

---

## 4. How a map is made
Same seed, same planet. `data/map_gen.py` proves the rules.

### 4.1 Always there
| | Humans | Sextons |
|---|---|---|
| **Starting zone** | First Field, near one edge | The great court, 15 to 22 km away |
| **Starting pool,** all within 800 m | Iron 90,000, copper 50,000, coal 50,000, stone 50,000, water, trees, fields | Barrow earth 45,000, garden ground |
| **How long it lasts** | Iron about 80 days at day-ten use, and less once you grow. Long enough to need nothing else early | For ever, if the circle isn't broken |
| **Clear ground around it** | Nothing else within 2.5 km | The same |
| **First temptation** | Barrow earth in low hills, 1.2 to 2 km out | The people in our graves, whom nobody has brought home |

Pools vary by a tenth either way.

### 4.2 Different every time
| In the ground | Chance in each 4 km district | Nearest to the humans, on 400 planets |
|---|---|---|
| Iron ore | 25% | 2.5 to 8 km |
| Barrow earth | 27% | The first hills, at 1.2 to 2 km. More from 2.5 km |
| Copper ore | 21% | 2.5 to 12 km |
| Coal | 20% | 2.5 to 12 km |
| Stone | 17% | 2.5 to 12 km |
| **Crude** (advanced) | 17% beyond 9 km, none nearer | **9 to 15 km,** 11 on average |
| **Heavy ore** (advanced) | 16% beyond 14 km, none nearer | **14 to 21 km,** 16 on average |

- **Richer with distance,** as in Factorio. Iron patches average 73,000 near a start and 132,000 far out. The largest passed 360,000.
- Also different: landscape, rivers, hills, the bugs' own roads and towers, households, and which brood lives where.
- **Never placed** ✔: human towns, roads, graves, trenches or wrecks. Every one you find later, you made or lost. *(Multiplayer maps may differ.)*

### 4.3 Fair to two different sides
Each side is measured by **its own needs:** minerals for humans, barrow earth for bugs. A layout is thrown away if
- either side's first 9 km is poor, or far better than the other's
- no second iron lies within 8 km of the humans, or no second barrow within 8 km of the court
- crude is not between 9 and 15 km from the humans, or heavy ore not between 14 and 21
- more copper, coal or stone is over 12 km away

More than half of all layouts are thrown away. All 400 test planets had a fair map within 11 tries.

![Four planets made by the test generator](map_examples.png)

### 4.4 Colonies need each other
A good colony site reaches **3.4 of the 7** things on average, and nearly half of all sites reach exactly three. Six colonies between them reach everything on 99% of planets. An earlier, denser setting let two colonies do it all, so it was changed.

### 4.5 What you need, and when
| Stage of play | You need | How far | How it travels |
|---|---|---|---|
| **Opening,** days 1 to 10 | The starting pool, then the first hills | Under 2 km | Belts, carts |
| **Building up,** to about day 35 | The same, and a second iron or copper patch if you grow fast | 2.5 to 12 km | Mules on roads |
| **Reaching out** | **Crude** | 9 to 15 km | Your first railway, or a pipeline |
| **Late** | **Heavy ore** | 14 to 21 km, as far as the enemy court | The same railway, longer |

**Without crude or heavy ore you can still finish 77 of the 107 studies and make 128 of the 201 items,** including engines, trucks, machine guns, mortars, the first trains and everything a town needs. Crude opens about 50 more items. Heavy ore opens the last 20.

### 4.6 What you can set
Size; how common patches are; how rich; starting pool size; distance between sides; water; weather; temper of the broods; seed to share. A **mirror start** gives both sides the same quality of ground, for serious versus.

---

## 5. The story on a random planet
The places the story needs are put there by rule: clean grass to land on, the nearest household and its planted spiral in the first hills, the great court. The rest of the story is what happens to you ([BUG_WORLD.md](BUG_WORLD.md) 4). The surroundings change. The truth doesn't.

*The painted map of Tilth in the concept art is an early idea. Its nine countries are now only landscapes and peoples, in different places each time.*

---

## 6. Building it
| Step | Map |
|---|---|
| **P0-B** | One flat 500 m field |
| **P1** | One district and the first hills, made from a seed. Starting pool and patches random by these rules |
| **P2 Demo** | 12 km across, made from a seed. First expedition |
| **P3 Early access** | 24 km, with crude |
| **P4 Full release** | All three sizes, all landscapes |

**For agents:** only touched ground is stored; everything else comes again from the seed. Positions are kept as district plus offset, so far places stay exact. Paths are found district first, then in detail.

---

## 7. For the user to decide
| | Question | Recommendation |
|---|---|---|
| 1 | 32 km and 15 to 22 km between sides as standard | Yes. Change it after the first real march is played |
| 2 | Orbit only reaches 4 km from a beacon mast | Yes. Without it, distance is meaningless |
| 3 | Speeding up time while armies march, when playing alone or if all agree | Yes |
| 4 | A small, shorter match size as well | Yes, for versus and evenings |
