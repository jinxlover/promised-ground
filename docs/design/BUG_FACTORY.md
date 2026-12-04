# THE KEEPING: the bugs' own factory

**The user's direction (4 December 2026)** ✔: the bugs have their own asymmetric factory. The computer runs it first. Players can run it later.

Everything else is a proposal, and all numbers are first guesses. Part of [COLONIES.md](COLONIES.md). The peoples and species are in [BUG_WORLD.md](BUG_WORLD.md). What they want, and the hive link that holds them together, are in [DOCTRINE.md](DOCTRINE.md), which wins. Names in brackets are what our soldiers say.

---

## 1. The idea

**A human factory is a line. A bug factory is a circle.**

| | Humans | Bugs |
|---|---|---|
| **Shape** | Dig → make → use → bury | Live → die → share → live |
| **Limit** | How fast you can dig and build | How much matter the country holds. It can't be made, only moved |
| **Machines** | Built, and minded by people | **The workers are the machines.** Each kind has a body for its job |
| **Moving things** | Belts, trains | Trails, walked by whoever is free |
| **Power** | Water, steam, wires | Sap from gardens, and the warmth of living bodies |
| **Buildings** | Placed, finished in minutes | Grown over days, warm, damp, alive |
| **Layout puzzle** | Space and flow rates | **Heat, damp and air,** in three dimensions |
| **Waste** | Slag, smoke, brine | None. Anything left over rots and makes everyone ill |
| **Research** | Uses up goods | **Comes from the dead** |
| **Losing a veteran** | A disaster | A gift, if he comes home. A disaster if he doesn't |
| **Upgrades** | A better machine | The same person, moulted into a new form |
| **Growing** | Found a new colony | A household walks out and takes its share of the country |
| **Attack** | To take ground | To bring something home. First of all, somebody |
| **You are** | A commander | The hive: all of them, linked, agreeing. There is no queen |

Neither side can copy the other's way of playing.

---

## 2. Four things, and one rule

| | What it is | Where it goes round |
|---|---|---|
| **Shell** | Bodies and walls | Ground → body → ground |
| **Salt** | What makes soil grow and nerves work | Ground → garden → body → ground |
| **Sap** | Food and warmth. **The only thing made new,** from weak sunlight | Garden → larder → everyone |
| **Memory** | What a life learned | Body → whoever shares it |

**The rule: shell and salt are never created.** Every bug alive is matter borrowed from the country. More bugs means thinner ground, thinner ground means poorer gardens, and poorer gardens means fewer bugs. Left alone, it balances.

### It works: one Sexton district, simulated
Made by `data/bug_cycle.py`, which stops with an error if matter is ever created or lost. 750 bugs at the start.

| What happens | Bugs on day 40 | Day 100 | Day 200 | Ground on day 200 |
|---|---|---|---|---|
| Left alone | 759 | 750 | 750 | 100% |
| Fought every five days, and the dead go home | 461 | 418 | 417 | 100% |
| Fought every five days, and the dead are burned | 452 | 364 | 274 | 79%, and **nearly every old memory gone** |
| One human scraper from day 8 | 432 | 17 | **0** | 0% |
| One scraper, stopped on day 30 | 485 | 365 | 362 | 48%, and it never heals by itself |
| The same, then a Return yard gives some back | 498 | 620 | **749** | 100% |

One scraper lifts 400 barrow earth a day, which is 300 shell and 300 salt. With one, the country is hungry by day 17. With three, by day 11.

**This replaces the invented "Hunger" number in COLONIES.md section 6.** Hunger is now simply how much is missing from the ground. The humans' map still calls it *soil fatigue*.

---

## 3. The parts of a Keeping

| Chamber | Does | Wants |
|---|---|---|
| **Turning place** | Opens the dead with care. Gives shell, salt, some sap, and memory. Makes heat | Air |
| **Garden** | Salt and light in, sap out. On the surface, or on lamps and fungus below | Damp, light or cold light |
| **Larder** | Keeps sap | Cool, still |
| **Nursery** | Two parents and a ball of food for each brood. Raises new bugs | Steady warmth, quiet |
| **Moulting hall** | Turns somebody into another kind, using shell, salt and sap. Keeps who they are | Damp, dark, undisturbed |
| **Store** | Shell and salt, sorted and stacked | Dry |
| **Great Comb** (the Hive) | **Their headquarters** ✔, one on the planet, at the great court. Losing it is defeat ([DEMO.md](../DEMO.md)). Other nests have an ordinary Comb. Work, warnings, meetings and decisions all pass through its circle, mind to mind ✔. Cost in 3.4 | Hard high ground, copper, sap |
| **Comb** (psy tower) | The same, smaller, for works, gardens and roads further out | The same |
| **Listening floor** | Feels digging and trains far off | Deep, silent |
| **Name wall** | One mark for each of the returned. Steadies everyone near it | Nothing. They build it first |

### 3.1 The puzzle
Chambers are dug in three dimensions and connected by tunnels and shafts. **Every chamber gives off or wants heat, damp and air.**
- Turning places are hot and foul the air. Nurseries need warmth. Put them close and you save sap. Put them too close, and the brood sickens.
- Warm air rises. Shafts pull it through the mound. One well-placed chimney can heat a nursery, dry a store and cool a larder.
- Rain, winter and human shelling change all of it.

A player who loves belts will recognise the feeling: a working mound **breathes,** and you can always make it breathe better.

### 3.2 Trails
- Workers choose the strongest trail. **A trail grows stronger by being used,** because the hive remembers it being used, and fades when it isn't. Busy routes widen by themselves.
- Two busy trails that cross slow each other: the loaded wait for the loaded. Separate them by level or by time.
- Rain turns open trails to mud, and the hive stops choosing them. Covered ones last.
- **Outside every circle nobody remembers a road.** A trail worth having gets a Comb, and then a second.
- There are no belts to jam. Instead, a bad layout slowly becomes a habit, and habits are hard to change.

### 3.3 Workers
**Keepers** do everything slowly. Other kinds do one thing well, in peace as well as war:

| Kind | In war | At home |
|---|---|---|
| Shoveller (Shield bug) | Moving cover | Digs chambers |
| Underminer (Digger bug) | Brings down bunkers | Shafts and deep tunnels |
| Censer (Glue bug) | Resin that sets hard | Seals walls, preserves stores |
| Bier (Truck bug) | Troop carrier | Heavy loads between districts |
| Mourner (Bomber bug) | Drops stones | Carries the dead home from far away |
| Beadle (Psybug) | The moving link, 80 m, for going beyond the Combs | The same, for parties working far out |
| Vigil (Gas bug) | Walks up to a trench and empties it with gas | Sits up with the hurt and the unborn, and lets them sleep |
| Verger (Hill bug) | Buries trenches | Plants whole hillsides |

**So every attack stops something at home.** The humans feel the same thing when they call up the millers.

### 3.4 What a body costs
| Kind | Shell | Salt | Sap | Days |
|---|---|---|---|---|
| Keeper | 2 | 1 | 2 | 1 |
| Rider | 1 | 0 | 1 | 1 |
| Carrier | 3 | 1 | 3 | 2 |
| Hurrier | 4 | 1 | 4 | 2 |
| Censer | 6 | 2 | 8 | 3 |
| Shoveller | 8 | 2 | 4 | 3 |
| Underminer | 8 | 2 | 6 | 3 |
| Mourner | 8 | 2 | 8 | 3 |
| Lych | 10 | 2 | 4 | 3 |
| Beadle | 10, and 4 copper | 4 | 8 | 6 |
| Bier | 30 | 6 | 12 | 6 |
| Verger | 400 | 80 | 120 | 20 |

The attack on the tenth night ([FIRST_TEN_DAYS.md](FIRST_TEN_DAYS.md)) costs them **284 shell, 57 salt and 192 sap**. That is about four days of everything their gardens can spare. They mean it.

**What a Comb costs.** First guesses, kept in `data/bug_cycle.py`.

| | Shell | **Copper** | Salt | Sap | Days, six Masons (Cement bugs) | Circle |
|---|---|---|---|---|---|---|
| **Comb** (psy tower) | 120 | **60** | 20 | 60 | 2 | 250 m |
| **Great Comb,** the headquarters, there from the start and never built again | 800 | **400** | 120 | 300 | 12 | 2 km |

- **Why copper:** it is what carries the link. So a copper seam is worth a war to them, and a household without one plans its towers one at a time.
- **It is useful before it is finished.** After a quarter of a day it carries a circle of 80 m, like a Beadle. That is what a household grows as soon as it holds new ground.
- **It is fed.** It drinks a little sap each day (2, the great one 8). Forgotten for three days, its circle shrinks.
- **Nothing is wasted.** A Comb they give up is taken down and carried home, copper first. One that we break is gathered up again, unless we carry off the copper or keep firing at whoever comes for it.
- **Which one next, and is there a spare?** That is the question of every bug plan. Staying linked is the normal state, and good planning is never seeing a wild bug ([DOCTRINE.md](DOCTRINE.md) 3b, [TACTICS.md](../TACTICS.md) 3.1).

---

### 3.5 Their ground
The great court has its own starting pool, and the rest of their living ground is placed anew on every planet, as ours is ([PLANET.md](PLANET.md) section 4). They walk the same distances we do.

---

## 4. Memory: research from the dead
✔ **Bugs research by returning corpses to their research building,** which is the **turning place.** It is not a pack system: they can't mass-produce corpses, so what matters is **which** dead come home.

- **The job a human held** decides what the body teaches: a soldier, a gunner, a builder, a researcher.
- **A few bodies settle a lesson.** One rifleman teaches what a rifle is. The tenth teaches nothing new.
- **Their own old dead always teach,** slowly, so they can never be shut out.
- **A sealed, burned or lost body teaches nothing, ever.** A lesson dies out if all who hold it are lost.
- **The better humans get, the more their dead know.**

**The link and the lessons are two things.** Through the hive, everybody linked knows what is happening **now.** What a life **learned** goes deeper: it lives in the bodies that took it in at the turning place. Linked neighbours can be told, and act on it for that fight. Only those who shared the dead keep it. *(A proposal, so that forgetting and trading lessons in RESEARCH.md 4.4 still work.)*

So bugs don't choose from a research tree. They go and fetch it. The lessons, the balance against human mass production, and the simulation are in [RESEARCH.md](RESEARCH.md) and [BUG_LESSONS.md](BUG_LESSONS.md).

---

## 5. Deciding: the hive, and no queen

**The hive is the partnership of all of them** ✔ *(the user, 4 December 2026; the rules are in [DOCTRINE.md](DOCTRINE.md) 3b)*. Inside any circle, of a Comb (psy tower), a Beadle (Psybug) or a great body, a bug is linked to all the others, mind to mind, at once. Nobody sits at the top of it.

Real honeybee swarms choose a new home by scouting, arguing for places, and moving when enough agree. Linked bugs decide everything that way, only faster.

- Anyone linked may **propose:** dig there, go there, stop. Everyone has it at the same moment.
- Those who have seen the place add to it or let it fade. Each household adds its own sum: what could be carried home, less what it would cost.
- When enough agree, it happens. This is **Accord**.
- Beadles and Combs don't give orders and don't decide. They are what lets the others hear each other. Lose one, and the circle next to it carries on.
- **Outside every circle there is no Accord.** Nobody can propose, agree, or weigh anything. They waver and turn back towards the last circle they knew. Only if nothing reaches them do they go **wild:** nobody carries, spares or looks after anyone. It is rare, and it comes from poor planning.

**For a future player:** you are the part that proposes. You place wants and weigh them, and **you place the Combs.** The broods follow quickly when a want makes sense to them, and slowly when it doesn't. The game shows every circle, every group with no spare link, and warns early.

| | Accord needed |
|---|---|
| Fetch our dead | Almost none. Many are already going |
| Dig, plant, raise | Little |
| Defend | None |
| Raid for salt when the gardens are failing | Some |
| Attack a town for no reason they can see | Nearly all of it, and it costs you for days |
| Abandon a name wall | They won't |

In battle you lead **linked groups** with clear, direct orders, so it still plays like a real strategy game. A group outside every circle stops answering. **Accord decides what you can start. It doesn't get between you and the fight.**

---

## 6. Nine peoples, nine circles

Same four things, same rule. Each brood turns the circle in its own way.

| Brood | What is different about their factory |
|---|---|
| **Sextons** | The plain circle, done best. Underground, patient, deep stores |
| **Paperers** | Build upward, with pulp. Fast, light, flammable. Walls are their memory |
| **Drowned** | The river is their trail. They set gates, and water does the carrying |
| **Dressers** | Almost no shell of their own. They live on what others cast off. Ours is better and there is more of it, so once we leave things lying they move in beside us |
| **Lamplings** | Gardens run on cold light. Every lamp fed is food not eaten |
| **Sifters** | Nothing stays where it was put. They hold a pattern in moving sand, not a place |
| **Orchard** | Chambers are plants. They grow, fruit, die back, and can't be hurried |
| **Choir** | Work goes to one beat, held in the hive and felt by all. Faster beats do more and wear everyone out |
| **Kiln** | Nearest to our way: fire, brick, specialised works. They turn heat into everything |

---

## 7. The computer runs it first

**The one promise that makes this buildable: the bugs' computer player uses the same rules, costs and orders that a person will use later.** No free waves and no bugs from nowhere.

### What it wants, in order
1. Bring the dead home.
2. Keep the brood fed.
3. Keep the ground whole.
4. **Stay linked, with a link to spare.** Nothing starts without one.
5. Protect name walls and nurseries.
6. Get back what was taken.
7. Learn. *About us, from nothing: they had never seen a human.*
8. Grow, if the country can bear it.

Temperament differs between households, as it does between towns. Some are cautious, and some have lost too much.

### What human players can do about it
Because it is real, it can be understood, and that is new kinds of play:
- **Scout it.** Full larders, and nobody gathering at the great Comb, mean a quiet week.
- **Count its towers.** They show how far the hive reaches. Losing one costs it ground and sight, long before anybody's mind.
- **Forecasts are true.** Watchers see real gathering.
- **Every attack has a price** they must recover from.
- **Starve it, burn it, or leave it alone,** and each has its own result, as in section 2.
- **Let the Carriers work,** and they lose fewer memories, recover sooner, and come less often.
- **Give something back.** They notice. They have always noticed.

### In stages
| Step | What is real |
|---|---|
| **P0-C** | One attack, with a fixed cost |
| **P1** | **The ledger.** One Sexton household keeps true stocks of shell, salt, sap and bugs, as in the simulation. Attacks are paid for. Scraping is felt. Its chambers are only scenery |
| **P2 Demo** | **The mound.** Chambers, trails and Carriers are really there, and can be found, watched, damaged and spared. Layouts come from designs made by hand |
| **P3 Early access** | Three broods. The computer digs its own layouts. Memory and customs |
| **P4 Full release** | Nine broods as neighbours. **Sextons playable by people,** alone against a computer-run human colony, or against friends |
| **P5 After** | More playable broods, one at a time. Two broods together in co-op |

**Cost to plan for:** a playable brood needs its own interface, tutorial, sounds and balance. It is close to a second game. Doing the rules honestly from P1 is what keeps the cost from doubling.

---

## 8. Playing as the bugs, later

**A day as a Sexton household:** morning warmth, gardens open. The trails show you where people are struggling. You move a turning place closer to the nursery and watch the heat find its way. Scouts bring a want you didn't place: *the third mound is hungry.* At dusk a Mourner returns with someone you lost last season. Many come to share. By morning a few of them dig in zigzags.

**The big decisions are the mirror of ours.**

| Humans ask | Bugs ask |
|---|---|
| Wool and steel for coffins, or for coats and guns? | Share this memory widely and thinly, or among a few, deeply? |
| Open the rich ground? | Grow this year, or let the ground rest? |
| Who do I call up? | Who do I ask to moult, and stop being what they were? |
| Can we hold? | Is anyone still out there? |

**Winning as bugs** isn't killing every human. It is bringing the country back into the circle. That can mean driving the humans out, or finding the few who will open their graves.

**Humans seen from the other side:** loud, hot, moving in straight lines, never giving anything back. Their names appear only once somebody has shared them.

---

## 9. Risks

| Risk | What we do |
|---|---|
| **Starving them is too easy a win** | Hungry broods attack together and early, well before they collapse. Neighbours take in the survivors and come angry. A dead country gives no more living goods, so you have also ended your own supply |
| **The circle runs away or dies by itself** | The simulation stays as an overnight test. Every brood must live 200 days untouched |
| **Accord feels like the game refusing you** | It limits beginnings, never battles. Reasons always shown |
| **Too strange to learn** | Four materials only. One brood playable first. The heat view is as clear as a weather map |
| **Two games' worth of work** | The computer side comes first and pays for itself in better human play |
| **Looks like another game's living bases** | No creep, no queen, no larvae turning into armies at a click. Matter is fixed, the dead matter, and decisions are shared |

---

## 10. For the user to decide

| | Question | Recommendation |
|---|---|---|
| 1 | A circle with fixed matter, against the humans' line | Yes. It is what makes the two sides truly different |
| 2 | Research comes from returned dead, including ours | Yes |
| 3 | No queen: the player proposes, the linked brood agrees | Yes, for building and starting things. Battles have direct orders |
| 3b | What a Comb costs, and that it carries a small circle after a quarter of a day | Yes, as a first guess |
| 4 | The computer obeys the same rules from the first playable version | Yes. It is what makes "playable later" possible |
| 5 | Sextons first as the playable brood | Yes |
