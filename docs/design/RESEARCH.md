# RESEARCH, for both sides

**The user's direction (4 December 2026)** ✔
- Humans progress through **science packs, as in Factorio.**
- Bugs research by **returning corpses to their research building.** It can't work one-for-one like packs, because humans can mass-produce science and bugs can't mass-produce corpses.
- Human colonists work **jobs, and the job decides what their corpse teaches.**
- Regions give no research advantage.

The rest is a proposal with first-guess numbers. Full lists, made and checked by programs: [RESEARCH_TABLES.md](RESEARCH_TABLES.md) (human) and [BUG_LESSONS.md](BUG_LESSONS.md) (bug).

---

## 1. The two systems side by side

| | Humans | Bugs |
|---|---|---|
| **Fed by** | Packs from a production line | Bodies carried home |
| **What counts** | **How many** | **Which ones** |
| **Speed** | As fast as your factory | A few of the right bodies, then time to share |
| **Choice** | Pick anything on the ladder | You can only learn from who you have |
| **Repeats** | The thousandth pack is worth the same as the first | The third rifleman teaches little. The tenth, nothing new |
| **Can be stopped by** | Cutting the line that makes a pack | Recovering the dead, or burning them |
| **Catching up** | Build more | **The better the humans get, the more their dead know** |

---

## 2. Humans: five packs

Each pack needs a longer line than the last. A study uses some of every pack up to its level, so **old lines never retire.**

| Pack | Made from | What it asks you to build |
|---|---|---|
| **1 Field study** | Cog, linen, brick | Your first works |
| **2 Works study** | Copper, steel, nitre | Smelting, and somewhere to get nitre |
| **3 Line study** | Shell plate, rubber, wax | Barrow earth, crude, pipes and stills |
| **4 Wire study** | Motor, cold-light cell, paper | Chemistry and wiring |
| **5 Heavy study** | Heavy steel, nickel, fire brick | Heavy ore from far away, and alloys |

- **107 studies,** costing about **40,000 packs** in all.
- The starting zone and Field studies alone give 18 days of research at 60 packs a day. **The first two packs, made entirely near home, finish 77 of the 107 studies.** The third needs crude, and the fifth heavy ore, so you travel when you are ready and not before.
- **Six studies repeat for ever,** each time half as dear again: better drills, quicker machines, longer trains, straighter guns, deeper healing, faster hands.
- There is always more than one sensible next study. Nothing is hidden: the whole ladder can be read from day one.

### 2.1 Study houses
Packs are used up in **study houses by researchers.** One researcher uses about 30 packs a day. Sixty packs a day needs two people; a year-three programme needs forty. They are colonists with names, and they are the people the bugs would most like to meet (section 4).

### 2.2 Field Notes and the other way
**Field Notes** come from looking, not making: watching a brood, sparing Carriers, keeping what they leave at the fence, standing by while they work. They pay for a small, separate branch called **Listening**, which leads to Return yards and opened graves. No factory can speed it up.

### 2.3 Themes
Making, Power, Living, Moving, War, Great Works, Listening. No theme belongs to a place. A test tries 2,000 random orders of finding materials, to prove that **no planet can leave you stuck.**

---

## 3. Your job is what your body teaches

Every colonist has a job. **The last job held for at least two days** decides what they know, in life and afterwards.

| Job | They do | What their body can teach |
|---|---|---|
| **Unassigned** | Carrying, fetching, filling in | Little: who is dangerous, what people are |
| **Field hand** | Crops, ponds, pens | Where food comes from, better gardens |
| **Miner** | Drills, wells, scrapers | Where we dig, richer ground |
| **Minder** | Machines | The one machine that stops a works |
| **Builder** | Building, repair, track, trenches | Weak walls, railways, stronger chambers |
| **Researcher** | Study houses | **What we are studying, and the answer to it** |
| **Medic** | Aid posts | Saving their wounded |
| **Soldier** | Rifles | Cover, reloads, trenches |
| **Gunner** | Machine guns, mortars, launchers, field guns | Going round guns, killing crews first |
| **Flame trooper** | Flamethrowers | Scattering early, damp shells |
| **Signaller** | Radios, telephones, balloons | False signals, knowing when a call is drawn |
| **Crew** | Trains, vehicles, aircraft | Weak points, stopping engines |
| **Veteran** *(as well as the job)* | Anyone of veteran rank | Patience, drills, somebody's habits |

**There are no children or other civilians** ✔. Everybody has a job, so every body teaches something.

### What this does to human play
- **Who stands where matters.** Builders laying track far out, and signallers on hills, are the knowledge you risk.
- **A lost researcher is a disaster** of a new kind. Keep study houses deep, and think before sending one to look at something interesting.
- **Recovering bodies is defence.** So is an orderly retreat. Our people also burn the bugs' dead where they lie, so that nothing goes home. It works, and the district pays for it later (DOCTRINE.md 2).
- **Emptying a trench of specialists before a bad night** is a real choice, and it leaves the rest weaker.
- You are told which jobs were among the dead who were carried off. You are not told what was learned, until you see it.

---

## 4. Bugs: lessons

### 4.1 The turning place is their research building
1. A Carrier brings a body in. **It has to be physically carried home,** and can be stopped on the way.
2. The body is opened with care. Shell, salt and some sap go back into the circle.
3. What it knew is taken into the hive there. Those who were nearest take in the most. This takes about a day.
4. When enough of the **right kind** have been shared, the **lesson settles** and everyone in that household knows it.

### 4.2 Forty-five lessons, few bodies each
**On the day we land they have none of them** ✔. They have what they always had: tunnels, moving banks of earth, partners, resin, the hive's shared sight, and a spare link. That is enough to make the first night hard (FIRST_TEN_DAYS.md). Every human trick they ever use was carried home by somebody you lost.

Most need one to eight bodies of one kind. *One* soldier teaches what a rifle is. *Three* teach waiting for the reload. *Five* teach zigzag trenches. After that, more soldiers add nothing.

| Depth | From | Example |
|---|---|---|
| **1** | Their own old and fallen. **Always available,** slow and steady | Warmer nurseries, longer trails |
| **2** | First meetings with us, or with other broods | What a rifle is; carrying the hurt |
| **3** | People with a trade | The iron road; false signals; the answer first |
| **4** | Those who mattered | Where the gun stands; somebody's habits |

**For a bug player** this makes every raid a question: *who do we need, and where do they work?* A night's target may be one signaller on a hill.

### 4.3 Why it keeps pace with mass production
Tested by `data/bug_research.py`: how much of their own list each side has finished.

| | Day 20 | Day 40 | Day 60 | Day 80 | Day 100 |
|---|---|---|---|---|---|
| **Humans,** with a growing factory | 5% | 31% | 81% | 100% | 100% |
| Bugs, if all our dead are carried off | 29% | 56% | 82% | 92% | 96% |
| **Bugs, if half are** | 20% | 41% | 62% | 76% | 85% |
| Bugs, if one in ten is | 12% | 21% | 31% | 38% | 44% |
| Bugs, if none are | 11% | 15% | 22% | 22% | 22% |

- **Early, bugs learn faster.** Later, humans pull ahead by sheer output. The dangerous middle is around days 20 to 50.
- **Farming bodies doesn't pay.** Taking *all* the dead instead of *half* adds only 16 points by day 80.
- **They can't be shut out.** Their own old dead always teach something.
- **Guarding your dead really works.** It is the strongest research weapon humans have.

### 4.4 Forgetting
The hive tells everyone linked what is happening **now.** A **lesson** goes deeper: it belongs to a household, carried in the bodies of those who shared the dead ([BUG_FACTORY.md](BUG_FACTORY.md) 4). Destroy or scatter them without return and it is gone, unless it was shared with a neighbour first. Bugs can trade lessons by giving each other their dead, which is the highest courtesy they know.

---

## 5. Building it
| Step | Humans | Bugs |
|---|---|---|
| **P0-B** | One pack, five studies | - |
| **P1** | Field and Works packs, about 35 studies, one study house | Depth 1, and six lessons from soldiers and gunners. The computer uses them |
| **P2** | Line pack, about 60 studies | Real Carriers and turning places that can be found and stopped. Depths 1 to 3 |
| **P3** | Wire pack | All jobs, forgetting, trading between households |
| **P4** | Heavy pack, Great Works, Listening | Depth 4. Playable Sextons |

## 6. For the user to decide
| | Question | Recommendation |
|---|---|---|
| 1 | Bugs need a few of the right bodies, not many of any | Yes. It answers the mass-production problem |
| 2 | Their own dead give a slow base that can't be stopped | Yes |
| 3 | Two days in a job before it counts | Yes. Stops last-minute swapping |
