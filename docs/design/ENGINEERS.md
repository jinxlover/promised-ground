# WHO BUILDS WHAT

**The user's direction (4 December 2026)** ✔: *"a basic engineer style for the game more akin to Company of Heroes or other standard RTS games where a builder unit is responsible for all building, meanwhile infantry squads come with their own personal engineering guy who can build specific defenses that both engineer units have access to but the personal squad engineer guy cant build full on base buildings and others. Like look how Call To arms does it as well."*

✔ is the user's. The rest is a proposal, and numbers are first guesses. This file wins over every older line about who builds (DESIGN.md 10 and 12.2 said soldiers can build bases; they can't).

## 1. Two kinds of engineer ✔

| | **Engineers** | **Squad engineer** |
|---|---|---|
| **What** | A unit of their own: four people | One person in every infantry squad, there from the start |
| **Builds** | **Everything** ✔ | **Field defences only** ✔ |
| **You use them by** | Select, pick from the build bar, place. Like any RTS builder | Select the squad, the same build bar with the big things missing |
| **Speed** | The measure | About half. The squad digs along with him |
| **Runs out?** | Not beside a store or a Plough | Yes. A full kit is about one good position, then he fetches more |
| **In a fight** | Short guns. They lose to almost anything | He fights as a rifleman |
| **Come from** | The headquarters, a team at a time ([PEOPLE.md](PEOPLE.md) 6). You land with two teams. Or give four colonists the job | Every squad has one |
| **Lose them** | You can't build until the headquarters sends more out | The squad can only scrape holes until a mate picks up his kit |

**Every soldier, without any engineer,** scrapes a hole, uses craters and throws earth up in front of himself. That is staying alive, not building, and they do it by themselves.

## 2. The list

| | Squad engineer | Engineers |
|---|---|---|
| Foxholes, crawl and fighting trench, steps, sumps, drains | ✔ | ✔ |
| Sandbags and sandbag steps | ✔ | ✔ |
| Wire | ✔ | ✔ |
| A machine gun nest for the squad's own gun | ✔ | ✔ |
| Mines, a few | ✔ | ✔, whole fields |
| Boards over mud, wire and gaps. Cutting wire. A charge on a wall | ✔ | ✔ |
| Small repairs: a nest, a trench wall, a thrown track | ✔ | ✔ |
| Timbered trench, dugouts, bunkers, concrete, tank traps, ditches, watchtowers | | ✔ |
| Mortar and field gun pits, pit rail | | ✔ |
| **All base buildings:** halls, houses, stores, barracks, works, the headquarters' wings | | ✔ |
| **The factory:** drills, belts, inserters, pipes, machines, power | | ✔ |
| Track, stations, roads, bridges, tunnels | | ✔ |
| Full repair, vehicle repair | | ✔ |
| Taking down and clearing wrecks (Build 5: workers do it, with Deconstruct) | | |

**The test for anything new:** would a squad need it in the next five minutes to hold where it stands? Then the squad engineer may build it. Otherwise only Engineers.

## 3. How a factory gets built without a thousand clicks
Placing one building is like Company of Heroes. Placing four hundred belts can't be.
- **You draw. Engineers build.** Plans appear as outlines. Every Engineer team that has no order of its own goes to the nearest plan in its colony and works through it, carrying what it needs from a store.
- **You can always take a team by hand,** send it somewhere, and it stays yours until you let it go.
- **Order matters, so you can say it:** *this first*. Nothing else to manage.
- **More teams build faster together:** 2 squads build at 150%, 3 at 200%, 4 at 250%, and no more after 4 (Build 3).
- **Engineers are the front:** with bugs near, two of four keep building at half pace while the others fight, and they prefer work near bugs we see. The Plough builds in the rear.
- **Build 5, as built:** a team takes jobs on its own only within its reach (150 m) of where it was last sent. A building you place yourself, however far, gets the nearest idle team; with Engineers selected the hammer cursor sends them to any outline or anything hurt. Their own order of work: outlines, then far outlines you placed, then mending, then repairing hurt vehicles. A line is cut into 10 m stretches, one team a stretch, men 2 m apart. Waiting ghosts (short of goods) are not walked to until the goods are there. Workers take things down (Deconstruct) and clear wrecks. A new team of Engineers takes 4 idle workers at the ship.
- **The squad engineer's menu** is one button, **Trench**: a trench line he digs with his mates. A rifle squad that stops in the open with no cover digs **foxholes** by itself, and joins them into a trench if it stays.
- **The Plough** (a digger: a long arm and a scoop) belongs to them: it digs a trench scoop by scoop, and it is their store on wheels, so a team beside it never runs out.
- Engineers are colonists with the job *builder*. Losing four is losing four people from a town, and the bugs learn building from them (RESEARCH.md 3).

## 4. Why it is good
- **Anybody who has played an RTS understands it at once.**
- **A front can dig itself in** without calling people away from the factory.
- **A base needs somebody to go there.** Building forward is a risk with faces on it, and killing the Engineers stops an advance.
- **The squad's kit is a decision:** wire now, or a nest later.

## 5. Looks, with reasons
In the army's style (`art/concept/73_infantry.jpg`). Player paint applies.

| | Shape from above | Reason | Price |
|---|---|---|---|
| **Engineers** | A compact load on the pack (Build 5: folding entrenching tool, pick, wire cutters, rolled sandbags; never above the shoulders), big gloves, an apron of pockets. In fours, round a handcart | Both hands stay free. Tools are found by feel. The cart carries what four can't | Slow. No heavy chest slab, because they bend all day |
| **Squad engineer** | A rifleman with **a big coil of wire on his back and a bundle of stakes across it** | Wire and stakes are what he puts up most, and a coil is how wire is carried. You can see his job from the sky. *(It was a board. The user had already turned down a board on a back)* | Snags on everything. The coil is empty after one position |

*Never a shovel as a badge or on show: the user rejected that look. Tools are a mixed bundle. Build 4 (the owner, 5 December 2026): the trench shovel is in a man's hands only while he digs (GAME_BIBLE 8.13); Build 5: it is the folding entrenching tool from the pack (GAME_BIBLE 8.14), and everybody digs: Engineers, the riflemen beside their squad's engineer, and workers on the lines given to them.*

## 6. The bugs do the same, their way
| | Mason (Cement bug) | Shovellers (Shield bugs) in the household |
|---|---|---|
| **Builds** | Everything: Combs (psy towers), chambers, roads, walls | Field works only: earth banks, burrow mouths, turning a taken trench round |
| **Difference** | Made from paste, grows and mends by itself while fed | Uses what is lying there, dead bodies included. Nothing to run out of |

## 7. What this does to the elite troops
- **The Fettlers are dropped as elite troops.** Laying track is now ordinary Engineers' work. The armoured gun truck they push (`E:\Dirtside-data\refs\75_fettlers.png`) is kept as an idea for a vehicle.
- **The Beaters are out too** (the user). There are no elite troops. Regular squads, flame troopers and guns clear burrows.

## 8. The computer player
Uses the same two. It sends Engineers with an escort, keeps one team at the headquarters, and its squads dig in by the list in section 2 whenever they are told to hold. A squad with no kit left asks for more.

## 9. Building it
| When | What |
|---|---|
| **W2** | The squad engineer, his list, his kit, the squad digging with him. The computer uses it. Shovellers' field works |
| **W3** | Engineers, plans, automatic work, carrying, the Plough. Masons |
| **W7** | The build bar and hand orders for players |

**Tests, inside the testing rule:** a squad told to hold has wire, a trench and a nest within four minutes, and stops when the kit is empty · a squad engineer can never start a base building · one team and one store finish a small works with no further orders · with all Engineers dead, nothing big gets built until a new team walks out of the headquarters.

## 10. Where it comes from
Player guides and forum posts, not official rules, read as summaries on 4 December 2026. We take the split, not their lists or numbers.
- **Company of Heroes 3:** an engineer squad comes from the headquarters and does the building, and some line infantry can put up sandbags, wire or a fighting nest ([US units](https://gamerant.com/company-of-heroes-3-us-forces-units-buildings-guide/), [Wehrmacht units](https://gamerant.com/company-of-heroes-3-wehrmacht-units-and-buildings-guide/)).
- **Call to Arms, Gates of Hell:** ordinary infantry dig foxholes, engineers add heavier works, and build points limit them until an engineering truck refills them ([player thread](https://steamcommunity.com/app/400750/discussions/0/836123461384422958/)). Our kit and Plough follow that idea.
