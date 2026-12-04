# ARTILLERY, BOTH SIDES
4 December 2026. The one artillery document. It replaces both files in `drafts/`.
✔ marks what the user decided. **Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played.

**What the user decided** ✔
- *"Artillery should be as fun to use as it is in Defilade."* Both sides get artillery.
- Humans: scorched earth, destruction, expendable lives. Bugs: recycling, re-use, symbiosis ([DOCTRINE.md](DOCTRINE.md)).
- Bug weapons are parts of their bodies. *"Look to tyrannids for these designs."*
- Every design has a practical reason. Gravity is 8.83 m/s2. Humans give bugs dull names.

| The promise to a human player | The promise to a bug player |
|---|---|
| **Drag a shape on the ground. Twelve seconds later it comes true, all at once, and it stays for ever** | **Press on a place and drag towards home. The place closes, fills, and opens for your carriers** |
| Guns **break** a place | Batteries **close it, fill it or put it to sleep,** then carry everything home |
| You can always see the join: bolts, hoops, a machine with small replaceable people round it | You can't find the join. The weapon is somebody, with a job at home |

**Names:** *own name (what our soldiers say)*. The human player sees only the second. Human guns show their plain word too: *Pestle mortar, Drum field gun, Sower rockets, Stamp siege mortar.*
## 1. The feel
Defilade, from what is public: quick to order, the men do the fiddly part, you aim a shape with one drag, you wait a few tense seconds, and the payoff is huge, loud and permanent. We take those five things, and none of its screens, units or looks.

| | Humans | Bugs |
|---|---|---|
| **Hand** | One key, one drag | One key, one drag, then one key for *now* |
| **Eye while aiming** | The shape on the true ground, a small stake where each first shell should fall | The stain where water will really run, moving over the ground with the hand |
| **The second you shout at** | **The whole first salvo lands inside a third of a second** | **Every first skin lands together, the trench answers with one slap, and a wave runs down it** |
| **Skill** | Where, when, how many, how close to your own | Order, timing, slope, wind, thrift |
| **Eyes make it better** | A lookout talks each salvo closer | Any linked bug that sees the place |
| **Ammunition** | A press, a train, a pile you watch shrink | What its partners carry up and it swallows. Most is gathered again |
| **Preparing pays** | Four numbered points a battery | Pits dug, bellies filled, a lane kept clean |
| **Firing gives you away** | An eye over the gun fills in thirds | Glow, dust, traffic, two bearings that cross |
| **Safety** | Two pits joined by rail | Digging in. Small ones walk |
| **The clever kill** | Shoot the feeders, not the great body | Close the ammunition road, not the gun |
| **Worst surprise** | Empty guns | A drain you didn't see |
| **The bill** | Dead ground, Hunger, presses that never stop | Sap, and bodies far from home |
## 2. Aiming, human side
**A beginner needs two actions: press G, drag.** The game picks the guns, plain shells and a *Short*, and fires. Right click cancels. The wheel stays zoom, and W stays the camera. G also puts four pictures by the cursor. Click one, or press 1 to 4.

| Shape | Hand | What happens | For |
|---|---|---|---|
| **Field** (the normal one) | Drag its width | A block. **Six Drums fill about 35 by 25 m in one salvo. Drag wider and it gets thinner,** so a long drag is a line along a trench or road. Past 100 m the end goes grey | A crowd |
| **Spot** | Click | One asking shell, then all on one place | A great body, a tower |
| **Walk** | Drag the front, click where it ends | Steps away from you, 20 m every 21 s. Squads follow 40 m behind | Attacking |
| **Hold** | Drag where the shells should fall | Laid and loaded. Falls when somebody crosses the trip line | Defending |

- **More on the same hand.** G again: *Short, Full, Until I say.* T: next shell. Space: again. Shift while letting go: keep it as a numbered point. All keys are guesses until they meet the camera keys.
- **It works from the first Pestle,** early in a colony. Four Pestles fill 16 by 12 m, with the same stakes, ring and shared salvo.

**What the ground shows**
- **Outline and stakes** on the true ground, over holes and banks. Loose stakes mean loose shooting. It never promises more than those guns can fill.
- **A ghost of the crowd:** the *seen* enemies, faint, where they will be when the shells land, from their last reported direction. The shape snaps to it. The computer already does this sum (`Ahead` in `BattleSim.Squads.cs`).
- **One thin ring** that fills until the first shell lands. **Grey ground** that can't be reached, and grey on a Walk's arrow where the barrels would give out.
- **A small tag:** *seconds · shells, and how many are left · enemies known there · ours inside.*
- **Every one of your own people inside the danger edge lights up in outline.**

| | First salvo lands | How good |
|---|---|---|
| **Seen.** Somebody is watching | **12 s** | A little loose, then **tight from the second,** because the lookout's arrow draws itself from the holes to where you wanted them |
| **Prepared.** A numbered point | **10 s** | Tight from the first |
| **Blind.** Nobody can see it | 12 s | About 25 m of spread, and it never gets better. Dashed outline, scattered stakes |

*For a Drum 280 m away: 4 s to lay (2 if prepared), 8 s of flight.* Eyes are never slower than blindness, and every watched salvo is better than the last. Only a Spot sends one asking shell first: there it is tense, and the target can't run. If the lookout is shot, the arrow stops half drawn. Near a Comb (psy tower) or a Beadle (Psybug) his hands are slow and his arrows poor. Each battery has **four numbers, two shells each, and one Hold.** They belong to the pit.

**Short and Full.** Short is 2 shells a gun. Full is 6: 36 from six Drums, landed within 50 s. **A Full opens double.** Each gun sends one shell up a tall curve and one up a low curve, and both land together, as real gunners do. **Twelve at once,** for 5 seconds more waiting. It needs 270 m, because the two curves must differ by one reload. Nearer, six land.

**Hold.** You draw where shells should **fall.** The game lays the **trip line** further out: the fastest bug seen, times the flight, plus a little. For Drums 280 m away against Hurriers (Blade bugs, 6 m/s in `bodies.json`) that is about 52 m beyond, plus whatever the lookout's report takes. Both are drawn, pegs far out, stakes close in. So it lands on them, not behind them. One of ours must see the line crossed. In smoke or darkness it needs a real wire with a flare, put out beforehand. Three quick salvos, then one every 10 s until nothing has crossed for ten seconds.

**Walk.** Two shells a gun a step, about 1 m a second. Cold barrels last 12 steps, 240 m. A 180 m Walk by six Drums is 9 steps, 3 minutes, 108 shells. If the user chooses elite troops who follow closer, they go at 30 m. That is inside the Drum's safe distance, so it is a written exception the player turns on.

**Close to our own.** Crews won't fire by themselves inside the safe distance. **Press fire again and hold it one second,** while the tag shows *ours inside: 11*. No second question, no lecture. It is stamped *Accepted*. A doomed squad with a signaller may offer its own place: a blinking ring, yes or no.
## 3. The human guns
**First version: Pestle, Drum, Sower. With towers: Stamp.** *Cut:* the Dibber (it can't be aimed, and Hold does its job). *Parked:* the Furlong railway gun (it is never in the battle it fights).

| Gun | Job | Can't |
|---|---|---|
| **Pestle**, 81 mm mortar, four people | The squad's own gun, and the first thing a colony can draw with | Hurt iron shells much. Fire nearer than 45 m |
| **Drum**, 155 mm towed field gun, four people and a chain of carriers | Everything you draw | Fire under 120 m. Swing past 30 degrees without lifting its trails |
| **Sower**, 24 rockets on a towed trailer, three people | **The six-second spectacle.** A block 60 by 30 m, all of it, once. The best answer to a crowd that runs | Be exact, Walk, Hold, or hide. Two minutes to reload |
| **Stamp**, 300 mm siege mortar, eight people | Breaks what nothing else breaks | Hurry, or leave. Twelve minutes to dig in |

**Heat.** A shot adds one step, and one step goes every 20 s. At twelve the gun must slow down: about 18 quick shots from cold. The barrel goes from black to dull red and the air above it shakes.

**Shells** are plain, with small **heads** screwed on at the gun.

| | Does | Bugs | When |
|---|---|---|---|
| **Break** | Kills, smashes, digs. The crew sets the fuse: in the air, at a touch, or late for roofs | Spread, go under, use the holes | First |
| **Hide** | A wall of smoke for 60 s. **Doesn't stop the link** | Walk through it | First |
| **Burn** | Fire for 40 s. Spreads in dry growth and in the dead. **Nothing burned here goes home** | Go round it, and come for whoever is burning | Later |
| **Settle** | Made from waste **brine**, "to settle the ground". Nothing grows there again, their gardens or our crops | Never come back to it | User to decide |

*Cut:* a separate digging shell (the fuse does it) and an orange warning shell. **Orange smoke means one thing: something is coming from orbit.** Star shells come with night.

**The factory feeds it.** One Full is 36 shells, and one press makes 80 a day. A lively battle is **6 to 8 shoots and 200 to 300 field shells,** about three days of one press. Today's tables plan 60 a day for three garrisons and 300 a day for a full planet. They need 200 to 300 *for each garrison battle,* and presses to match. The tag shows what is at the guns and what is coming: *31 here · 120 in 4 minutes.* Cut the line, and the guns go quiet a little later.
## 4. The bug batteries
**First version: Paling, then Stoup (water, then resin). Next: Vigil. Then Engraver, and Crucible when the Hearth comes.** *Parked:* the Catafalque (house-sized, 25 days to grow, about seven bugs thrown every 75 s). *Cut:* wet clay, flint and smouldering claws. A trench filled with crude and lit is **not** something they plan, because it burns what they came for. It happens by accident, from wild ones, or because humans lit it.

**How a body throws far.** It always did, and never for war: terraces to hedge, cisterns to fill, the hurt to keep asleep. Insects solve *weak muscle, huge throw* by squeezing slowly, holding it with a catch, and letting go at once. So every thrower **braces, winds up with wet muscle swelling between the plates, stops dead for one second, and lets go with a crack.** The stop is the warning. They are this big because they *pump* air through breathing slits, lay metal into their shells, and lie down to work so the ground carries them. Not because of gravity.

| Battery | Throws | Job at home | Who it needs | The human answer |
|---|---|---|---|---|
| **Paling (Nail bug)** | Fans of barbed claws that land **standing up,** as a hedge | Plants living hedges on terraces | A Porter (Basket bug) with claws, two Riders (Ticks) who set them | Pull them, lay boards, send a tank. A second way out. **Collect them, and they can't be thrown again** |
| **Stoup (Flood bug)** | Skins of water or resin that **burst as a long tongue down the trench** | The waterworks: cisterns, terraces, cast floors | Two Shovellers (Shield bugs) to dig its pit, two Casks (Fuel bugs) to fill it | Drains, sumps, a sandbag step, high ground. Shoot the Casks, or march on the pit |
| **Vigil (Gas bug)** | Five pale rings a breath, which roll low over grass, tip at an edge and pour in | Sits up with the hurt and the unborn | A Cask, a Porter with salt | Shut helmets, and pay for it. Wind, fans, high ground, fire. A burst breaks a ring |
| **Engraver (Acid bug)** | A long string of straw-yellow acid at a gun's breech and sights | **Writes the names of the dead into the name wall** | A Porter with salt and copper, a Shoveller in front | Scrape it, throw chalk, sheet the breech. Marksmen when the snout comes up |
| **Crucible (Oven bug)** | Gouts of slag. Four bursts, then she is led to another hollow | Melts ore | Four Porters with coal and ore | Distance, earth, breaks in the timber. Shoot the Porters |

*What ruins our guns is the part that writes their names, ours too. Nobody on our side knows.*

**The hedge (Paling).** Four Palings carry 192 claws and lay **24 m by 4 m in about 35 seconds,** two to every square metre, each with hooks as wide as a dinner plate. There is nowhere to put a foot.
- **It stops a run.** Picking through takes a person 10 s. A lane takes one person 40 s to clear, two people 20. **Wheels stop dead.** Computer soldiers treat it as closed unless ordered.
- **You see it close.** When the last fan lands, the hooks catch the light in one line, and the men behind it turn round.
- Linked bugs step over every claw, because all of them know where each one stands. Nine in ten are pulled up, carried home and thrown again.

**The flood (Stoup).** Each skin is 2 m3. The player draws the line, and it bursts along it, a tongue about 9 m by 2 m. By my sum about **four tenths** gets into a trench 1.4 m wide.
- **Three Stoups, nine skins each, all landing together every 7 s:** 20 m of trench knee deep in about 40 seconds, thigh deep in a minute. **A 10 m dip is waist deep in about 40 seconds.** That is in soil or clay. Chalk soaks three times as fast: there they bring a fourth, or line it with resin first.
- **It can't outrun a gun, so it digs.** The belly sits below ground and five back plates shut over it. A Drum shell on shut plates does nothing. They stand open 2 s in every 7. One aimed salvo from six Drums has about **1 chance in 4** to burst it, a Full about 7 in 10. Cutting its feeders or walking up to it is cheaper.
- **Killed, the belly tears and pours downhill.** It never explodes. Above its own feeders it washes them away. Above your trench it does their work.
- Resin sets in 40 s with legs in it. Ten seconds with a rifle butt frees a friend. It becomes a floor, and the trench is theirs.

**The sleep (Vigil).** Without a shut helmet: slow after 4 s, stumbling after 8, down after 12. **Alive,** asleep until 90 s after the air clears. Some are gone by then.
- **The shut helmet is the cost.** Shut, people see 60% as far, shoot at 70% speed, reports take twice as long, crews load at half speed. Helmets shut by themselves in 3 s.
- **A filter lasts 2 minutes in thick gas.** One fitted, one spare. Six seconds to change with a friend, twenty alone. One clock for each squad. One Vigil costs a squad its first filter. Two taking turns outlast the second.
- **Field gun crews** breathe through short tubes from one filter box at each gun, so only while they stand at their places. Their carriers have nothing.
- **Gas reaches the guns from below.** 160 m is too short to throw it there, so an Underminer (Digger bug) opens the pit floor and it comes up.

**Liquid and gas on the ground.** Trenches are a chain of 1 m pieces whose floor follows the land. Open ground is 1 m squares, only where something is wet. Each remembers floor, amount, kind, set thickness and gas. **Five times a second, liquid moves to any neighbour whose surface is lower.** A crater that broke the parapet is a gate. No waves in the rules: the picture adds them. One wind for the whole battle, shown by flags, smoke and grass. It clears open ground in 15 s and hardly touches a trench floor.

| Depth | A person | Dug beforehand |
|---|---|---|
| Ankle, 0.25 m | Slower | **Sump:** holds 4 m3 |
| Knee, 0.5 m | Half speed. Helpless wounded drown in 30 s unless lifted | **Drain:** empties a bay, if there is lower ground |
| Waist, 1.0 m | A third of his speed. Mortars and stores are under | **Sandbag step:** holds it in one bay. 15 s in an emergency |
| Chest, 1.3 m | Climbs out by himself, under fire or not | *Select a trench, and where water would gather is drawn faintly* |
### Aiming, bug side
**Press on the place. Drag towards home. Let go.** Where you press gets closed. The line is the way your carriers will walk, kept clean of claws and acid. While you hold, you see the hedge behind the place, the stain moving over the true ground, the haze leaning with the wind, and two numbers: **what goes out, and what should come home.** **Then the timing is yours.** Each step gets ready and waits. **Space says *now*.**

| Step | Ready when | Too early | Too late |
|---|---|---|---|
| **Close** | Palings wound up | The reserve is still out, and comes another way | They have already run |
| **Fill** | Skins blown, all together | The bay is empty of people | They have opened the drain |
| **Quiet** | Vigils have breathed in, wind right | The filters are fresh | Your own are in it |
| **Go** | Lane clean, carriers behind shields | They are still shooting | Filters changed, sandbags up |

A player who doesn't care presses *drag, Space, Space, Space.* Left alone, the hive does the next step 20 s after it is ready, adequately. With one battery selected, the same drag lays only that battery's shape. One kind always lands together. **The late lesson *All at once*** lets **different** kinds land in the same second.
## 5. The duel
**One rule for both. Nobody gets an exact answer for free.**

| Shoots since it last moved | The enemy has |
|---|---|
| One | A direction |
| Two | A patch about 60 m across |
| Three | The place, to about 8 m |

- A *shoot* is one order: a Short, a Full, or a minute of Hold. A Walk counts as two, a Sower as three. **A gun is found only if a linked bug within 250 m sees or feels it fire.** Your crew shows an eye over the gun that fills in thirds, by what *you* could guess. A decoy pit, with a pipe and a man lighting powder, fools it.
- **Moving is worth it.** A prepared battery has **two pits joined by 40 m of pit rail.** One click: trails up, push, drop, **35 seconds.** The eye empties by two thirds, and two of the four numbers still work, because both pits were laid on them. Without the rail, moving costs 70 s and every number.
- **Finding theirs: watch posts.** Two surveyors, a brass instrument, a wire. When something throws, each post draws one thin line on your map. **Two lines cross: a patch. You choose where the posts stand.** Other signs: loaded traffic going into a fold and empty bugs coming out, light through a belly as it throws, grass leaning the wrong way, static on a signaller's set. A patch fades in 40 s for small kinds, in several minutes for a Stoup, which sits in a hole.
- **How they hunt ours, first version:** a hedge across the ammunition road, a household that goes round to the guns, fighters on the carriers and watch posts. A gun without shells is as good as dead, and still whole. **Later:** Engravers, and gas from below.
- **An Engraver's lash halves a gun's rate and spoils its aim.** Only a second lash before scraping stops it. Scraping takes one man 15 s, and you see him and the yellow smoke. Unscraped for 90 s, the barrel is lost. Never more Engravers than a third of our heavy guns.
- **Crews taken alive** teach the hive *between* battles, not during one: next time it knows your numbers there and walks round them.

**The battery behind the horizon can't simply win.** Off the battlefield a Drum fires **only a Field, only a Short, only on a number, and only while somebody watches.** First salvo after 25 s of telephone plus the flight: about 40 s at 1 km, 60 s at 5 km. Spread 25 m at 1 km, 45 m at 5 km. It is a real place with an ammunition road, and the bug player has one order for it: **send a household to the guns.** Guns on the field are quick and exact because they are in danger.

**A psy tower is a battle of its own.** **Eight good hits** from Stamps. Two Stamps make one every 34 s: about **4½ minutes** if nobody mends it. Masons (Cement bugs) mend one hit in 90 s, only while one is alive at the break, and then it takes 7. Pestles and a Field keep them off. You see two stages: the ribs open, then it leans. A Drum hit counts a tenth. A sensible household has Psybugs to spare, so **hardly anybody goes wild.** You have won ground, not a switch.

**Orbit is the biggest strike, and rare:** one or two a battle, the same shapes, **bells and 30 to 45 seconds of orange smoke on the spot.** The enemy stops it by killing the Marker, or gets under a roof. Everyday fire belongs to the guns your factory feeds.
## 6. Second by second
| A human Full, seen, 280 m | Near | From the high camera |
|---|---|---|
| **0 to 4 s** | A field telephone. A hand grabs a board. Breeches shut, one after another | The outline sinks into the ground like ink. Six hoods turn together, like heads |
| **4** | **Six thuds,** barrels steep. Dust rings, guns rock, boxes spill earth | A ripple of flashes. The sound comes late |
| **11** | **Six more,** barrels low. Men in the trench go flat by themselves | A long door closing. Then nothing: **the best silence in the game** |
| **17** | White, no sound at all, then ringing | **Twelve at once.** The shape stands up as you drew it. A pale ring runs through the grass and shoves the old smoke flat |
| **18 to 22** | Clods drum on helmets. Something lands that isn't earth. Bugs roll over and get up facing the wrong way | Columns lean together. The lookout's arrow draws itself |
| **27 to 48** | Four more salvos, seven seconds apart, tighter | A heartbeat under everything |
| **50** | Hearing comes back: first the wind, then everything that is hurt | Smoke slides off. **A brown block in a green field** |

A Short is one salvo at 12 and one at 22. **When big guns fire, small sounds step back, then return one at a time.** Far shots are dull and late, a third of a second for each 100 m. Zooming out muffles it all.

| A bug assault on a dip | What the human player sees and hears |
|---|---|
| **-2:00** | Loaded Fuel bugs going into a far fold, empty ones coming out |
| **0:00 to 0:35** | Dry clicks. Glitter goes up, hangs, tips over. Claws come down **behind** the trench. The hooks catch the light in one line, and the runner stops |
| **0:45** | Three paddles stand up out of the earth. Plates open like fans. **Low sun goes straight through what swells between them.** One second with nothing moving |
| **0:52** | Three skins, slow and wobbling, with the sun inside. One slap like a barn door. A wave runs along the floor, round each corner, towards the dip |
| **1:30** | Waist deep. Men call depths. They climb out backwards, towards the thorns |
| **1:35** | *With Gas bugs:* grass on the far slope leans away from us. Soft thumps. Pale rings come over the wire, each with its shadow, touch the parapet, tip, and pour |
| **2:00** | **It stops.** The water is flat, and you can see the sky in it. One low tone was there all along |
| **2:05** | Up the one clean lane they come, in step, carriers between shields |

**What stays.** *Ours:* holes (Pestle 1.5 m, Drum 2.6, great shell 4.7), stumps, pale clay, a fan of dead ground before every muzzle, a hill of brass, and a report that says *Ground cleared: 2.4 hectares,* with a tick. *Theirs:* thorns with scraps of coat, a glossy amber floor, a pond with reeds some weeks later. **The grass is still green.**
**The bill comes later and never scolds.** Less timber and crops, rising Hunger, the starving moving together. The soil's share goes into a store called *spoiled ground* in `data/bug_cycle.py` that returns very slowly, so the circle still adds up. Click on why, and it says *soil fatigue, east side.*
## 7. What the computers do
Both know only what their side has seen or been told, obey the same flight times and stocks, and give their reason in one line. Both are meant to be fooled.

| | Human commander | Hive |
|---|---|---|
| **Its sum** | `+` enemies thought to be there, less as reports age · `+` ground the plan wants · `+` the timetable · `+` their dead that will burn · `−` shells · `−` our own inside, a small number | `+` what carriers can reach because of it · `−` the load, less what can be gathered · `−` living ground or stores spoiled |
| **Opens with** | Four numbers, a Hold, two watch posts. A Walk by the clock for every attack | Pits dug, bellies filled, spare links checked |
| **Fires** | A Field on a crowd two squads report, or one sure fresh report. On a trench that is lost anyway | Close, fill, quiet, open. A small household only closes and opens |
| **Stops** | Objective taken, or a third of its shells left, kept for the Hold | The place is open, the loads are full, somebody is carrying a body there, the wind turned, or no spotter for 20 s |
| **Its fault** | Keeps to the hour, shells what looks important, answers failure with a longer one | Goes where there is something to carry, so it can be baited |

- **Left alone by a player:** Pestles serve their squad. Drums take the best reported crowd, fire Shorts, and answer the Hold. A Sower waits for a large crowd two squads see, fires once, and leaves. Stamps wait for orders. One click, *Guns first*, makes a battery answer enemy throwers before anything else.
- **Being shelled:** a warned crowd spreads within 4 s of the first burst and should lose about **a third** to a Full. One that stays loses nine in ten.
- **Batteries and the link:** they carry no circle, so they lie inside a Comb's circle and near a Psybug. Cut off, they stop and turn back. Wild, they empty themselves wherever they face. In a sound plan nobody sees it.
- **How many:** one throwing body for about every 150 bugs. In a battle of 3,000: 8 Palings, 6 Stoups, 4 Vigils, 2 Engravers, 25 m apart or more, in different folds.
## 8. Numbers
**Flight, one rule for both sides:** `seconds = arc × √metres`. Low 0.48, high 0.67, from 8.83 m/s2 without air. The double salvo uses 0.36 and 0.79. It replaces the fixed `fly`. Units as in `data/battle/weapons.json`: metres, seconds, kg, armour and penetration 0 to 10, spreads one sigma. `error` is the first salvo, `settled` from the second when watched. Pestle and Drum keep today's `kg`, `damage`, `pen`, `reload`, `rounds`, `least`, `clear`. A Spot's asking shell keeps today's `error`, 15 and 24.

```json
{
  "mortar":   { "calibre": 81,  "kg": 1.1, "damage": 320,  "pen": 3.5, "least": 45,  "most": 1200, "arc": 0.67, "reload": 5.5, "heat": 11, "cool": 10, "rounds": 40, "error": 7, "ask_error": 15, "settled": 4, "blind": 18, "clear": 24, "field_m2": 48, "crew": 4, "set_up": 10, "pack": 8 },
  "howitzer": { "calibre": 155, "kg": 6.8, "damage": 700,  "pen": 5.0, "least": 120, "most": 5000, "arc": 0.48, "reload": 7, "heat": 12, "cool": 20, "rounds": 34, "error": 8, "ask_error": 24, "settled": 5.5, "blind": 25, "clear": 34, "field_m2": 145, "crew": 4, "set_up": 40, "pack": 30, "pit_move": 35, "double_from": 270 },
  "sower":    { "calibre": 130, "kg": 4.5, "damage": 450,  "pen": 4.0, "least": 220, "most": 2500, "arc": 0.48, "reload": 120, "each": 24, "over": 6, "rounds": 48, "error": 8, "settled": 8, "blind": 30, "clear": 70, "field_m2": 1800, "crew": 3, "set_up": 25, "pack": 15 },
  "stamp":    { "calibre": 300, "kg": 45,  "damage": 2400, "pen": 9.0, "least": 220, "most": 2000, "arc": 0.67, "reload": 40, "shots_then_jack": 12, "jack_up": 60, "rounds": 12, "error": 22, "settled": 6, "blind": 40, "clear": 60, "crew": 8, "set_up": 720, "pack": 900 },
  "orders":   { "lay": 4, "lay_prepared": 2, "answer_signaller": 1.5, "answer_wire": 2, "answer_runner": 6, "miss_left": 0.35, "miss_left_near_link": 0.6, "short": 2, "full": 6, "salvo_within": 0.35, "thinnest": 9, "numbers": 4, "number_shells": 2, "holds": 1, "walk_step": 20, "walk_seconds": 21, "walk_shells": 2, "follow": 40, "hold_quick": 3, "hold_every": 10, "trip_margin": 4, "kept_back": 0.33 },
  "far":      { "call": 25, "spread_base": 20, "spread_a_km": 5, "shape": "field", "shells": 2, "needs": "number and watcher" },
  "found":    { "within": 250, "patch": 60, "best": 8, "pit_move_keeps": 0.33, "walk": 2, "sower": 3 }
}
```
```json
{
  "paling":   { "reach": 140, "least": 35, "arc": 0.48, "wind_up": 2.5, "pause": 5, "each": 8, "rounds": 6, "error": 4, "across": 1.2, "along": 3, "damage": 60, "pen": 3.4, "splash": 0.6, "clear": 14, "gather": 0.9 },
  "stoup":    { "reach": 220, "least": 50, "arc": 0.48, "wind_up": 5, "pause": 7, "open": 2, "each": 1, "rounds": 9, "error": 5, "across": 1.2, "along": 4, "m3": 2.0, "tongue": [9, 2], "damage": 70, "pen": 1, "clear": 30, "fill_by_casks": 180, "dig_in": 180, "gather_resin": 0.8 },
  "vigil":    { "reach": 160, "least": 25, "speed": 13, "wind_up": 3, "pause": 14, "each": 5, "rounds": 4, "error": 6, "settled": 6, "gas_m3": 30, "clear": 60 },
  "engraver": { "reach": 300, "least": 60, "arc": 0.48, "wind_up": 4, "pause": 12, "each": 1, "rounds": 8, "error": 8, "settled": 1.2, "splash": 1.6, "damage": 45, "pen": 1.5, "clear": 18, "kg": 40 },
  "crucible": { "reach": 110, "least": 30, "arc": 0.48, "wind_up": 3, "pause": 10, "each": 3, "rounds": 4, "error": 9, "settled": 5, "splash": 2.5, "damage": 240, "pen": 3, "clear": 24, "kg": 60, "freezes_after": 60, "gather": 0.7 },
  "hedge":    { "claws_per_m2": 2, "deep": 4, "cross_speed": 0.4, "hurt": 0.15, "pull_seconds": 5, "wheels": "stop", "tracks": "cross" },
  "acid":     { "rate_after_one": 0.5, "spread_after_one": 2, "stops_after": 2, "scrape": 15, "barrel_lost": 90 },
  "gas":      { "slow": 4, "stumble": 8, "drop": 12, "sleep_after_clear": 90, "shut": 3, "shut_sight": 0.6, "shut_rate": 0.7, "shut_reports": 2, "shut_loading": 0.5, "filter": 120, "filters": 2, "change_helped": 6, "change_alone": 20, "open_ground": 15, "trench": 150 },
  "liquid":   { "steps_a_second": 5, "most_cells": 20000, "water": { "flow": 1, "soak_mm_s": 1, "chalk": 3 }, "resin": { "flow": 0.17, "set": 40, "free": 10 }, "ankle": 0.25, "knee": 0.5, "waist": 1.0, "chest": 1.3, "drown_helpless": 30, "sump_m3": 4 },
  "comb":     { "great_hits": 8, "good_within": 8, "drum_share": 0.1, "mend_one": 90, "mend_needs": "bug_mason", "stages": 2 },
  "muster":   { "bugs_per_thrower": 150, "engravers_per_heavy_gun": 0.33, "apart": 25, "no_spotter_seconds": 20, "next_step_alone": 20 }
}
```

| Body | Radius, height | **Tonnes** | Health | Armour front / side / rear / top | Walk / run | Triangles |
|---|---|---|---|---|---|---|
| Paling | 1.1, 1.8 | 0.6 | 260 | 2.4 / 1.8 / 1.2 / 2.0 | 1.6 / 3.6 | 6,000 |
| Engraver | 1.5, 2.4, snout up 4.5 | 5 | 420 | 3.2 / 2.2 / 1.0 / 2.4 | 1.4 / 2.8 | 12,000 |
| Crucible | 3.2, 4.5 | 30 | 2200 | 4.4 / 3.6 / 3.0 / 4.0 | 1.1 / 2.0 | 12,000 |
| Vigil | 2.6, 4.2 | 35 | 900 | 3.0 / 2.0 / 2.0 / 3.4, lids open 1.0 | 1.2 / 2.0 | 12,000 |
| Stoup | 4.0, 5.5 | 60, full 78 | 3000, belly 700 | 5.0 / 3.6 / 3.6 / **shut 6.0, open 0.8** | 1.0 / 1.6, full 0.6 | 40,000 |

- `mass` in `bodies.json` has no stated unit (a man and a Hurrier are both 1, a Bier 90). Add `tonnes` for throws and kick, and leave `mass` until the battle builder sets one rule. The cap on hole size in `Blast` goes from 3.4 to 5 m. A Paling's claws are **one part in three states** (full, half, empty), not eight parts.
- **What the sums say.** A small sum with today's `Blast` rule: Hurriers in the open, a crowd exactly as big as the block, aimed right. Not a battle. First salvo kills **10 in 100 blind, 39 seen, 48 prepared, 65 if double.** A Full: 92 if they stay, about 41 if they run. One Sower: 47, in six seconds.
## 9. What each model must look like, and why
Copy these rows into the register in `GAME_BIBLE.md`. No row, no model.
**On every human gun.** *Hoops:* a small press can't forge a thick tube, so rings are shrunk onto a thin one. Count them and you know the weight (Pestle 1, Drum 3, Stamp 5). *Earth boxes:* ballast dug on the spot needn't be hauled, and 0.9 g holds a gun down a tenth less. *One orange plate on the breech:* a runner must find it in smoke. *Black ground in front:* blast strips it, and crews burn the rest so it can't catch.

| Gun | Shape | Practical reason | Price |
|---|---|---|---|
| **Pestle** | A **round** base plate, short steep tube, two folding legs, a ring of standing bombs. Carried by four: the dish, the pipe, the legs, the rack | Round, so it turns any way without digging in again. Wide, because the kick goes down into soft ground. Four loads, because no one person can carry it | Four people for a small gun |
| **Drum** | The barrel comes out of a **fat round drum** set low. Long spread trails, an earth box at each foot, a sloped iron hood with a bone-white rim, plain disc wheels | It is built **light so a Mule can tow it.** A light gun needs a long soft brake, and cast iron and poor oil only work at low pressure, so the brake is fat. Hood: acid and splinters come from above. Rim: so a crew running in smoke doesn't hit its head. Discs: jaws pull spokes out. At this range it **rocks and throws dust, it doesn't leap** | Nose-heavy to tow. Crew see little |
| **Sower** | **One flat row, 8 m wide,** opened from both sides of a narrow trailer like a hay rake. Feet drop from the tips | One row, so no rocket lights its neighbour. Folds, because roads are narrow. Feet, because long wings droop and shake | Wide, and its smoke stands over it for a minute |
| **Stamp** | **A squat iron bell, mouth to the sky, sunk to its waist,** under a three-legged crane. It nods flat to load | It fires almost **straight up, so the kick goes straight down** and would punch wheels into soft ground. The bed sinks a little each shot. The crane lifts 230 kg shells | Can't leave. The crew blow it up |
| **Pit rail** | Two pits, 40 m of light track, a low truck | Four people can push three tonnes on rails, and not in mud | Dug beforehand, seen from above |
| **Watch post** | A brass instrument on three legs, two people, a wire | One bearing is a direction, two are a place | Two people in the open |

*Furlong, if it ever comes:* our steel and garden powder push gently, so they must push for a long time. That is why the barrel is absurdly long, sags, and hangs from a bridge of struts. The hoops clamp its short pieces together. You aim it by laying curved track.

**What we take from the Tyranids** ✔ **openly, and what is ours**

| Principle | Why it works on the eye | Ours |
|---|---|---|
| Fused weapon | You look for the join and can't find it | One step further. Their studio describes the Biovore's gun as a second creature clinging to the first. **Ours has no second animal:** the weapon *is* the waist, the snout, the back or the belly |
| Flesh between hard plates | Hard against soft shows force held back | Wet red muscle pushes pale-rimmed plates apart. They clap shut |
| Sacs, vents, tubes | You read the danger first | From above you see how full, and with what |
| One body, one purpose | One big shape, even far away | Five outlines that can't be confused |
| A few fixed marks, all else varies | One family at every size | The five marks in `ART.md` 4. Always four legs and two working limbs, here turned into anchors, props or presses. **Nothing is thrown with the arms** |

| Bug | At 60 pixels | Shape | Practical reason | Price |
|---|---|---|---|---|
| **Paling** *(click beetle)* | **A rake** | Deep notch at the waist, a pale peg as thick as an arm. Long flat hind body with a comb of claws standing at the tail. Broad hooks dug in | Peg and catch: it slips, and the body folds like a slammed book. A longer arm throws further. Without hooks it would throw itself. Claws are heavy at the root, so they land standing | Thin, and empty after six fans |
| **Stoup** *(honeypot ant, and the skipper caterpillar's latched tail plate)* | **Bowl and paddle,** sunk in a pit | A wide see-through belly on the earth. **A broad paddle standing up behind it, as tall as the body, black against the sky.** Five plates fan open round the swelling skin. Head low in front, **facing where it throws** | The belly is the tank, and rests on the ground because legs couldn't carry it and throw too. Clear, because stretched shell is thin and a crack must be found fast. The paddle is a spring with a catch and swings over the top. Plates shut, because one crack empties it | Can't leave its pit full |
| **Vigil** *(peat moss, which pushes out spores in rings)* | **A staircase of open lids** | Five back plates hinged like lids, each higher than the one in front, with thick soft rims. Deep bellows flanks, short legs, a pale soft-haired belly | A smooth round lip makes a clean ring. Steps, so rings don't collide. Made for lying beside the sick. *How far rings go is a stretch, for the picture* | Can hardly run. Lids open, it is soft |
| **Engraver** *(acorn weevil)* | **A quill** | Snout longer than its body, two limbs propped under it, eyes far back, yellow in the seams, polished front plates | A long smooth run starts a tidy jet. **A little resin in the acid keeps it one string,** the velvet worm's trick. *300 m is a stretch, and we say so* | Must lie within 135 m of our trench |
| **Crucible** *(bombardier beetle)* | **An oven, smoking** | Tall chimneys, domed back, hanging glowing belly, lipped spout at the lowest point, rake limbs | Draught. A dome holds heat with the least shell. **Masons renew a clay lining,** like a foundry ladle. Without draught the spout skins over in a minute, and she won't risk it | Seen for miles |

**Keep clear of**
- **The plasma bug of Starship Troopers.** The Stoup never turns its back, never raises its belly, and nothing glows by itself. Judge it at 60 pixels with people who haven't read this. Our own **Cask** is a plain round flask: no paddle, no plates that open.
- **Tyranid strangler weapons** (pods that burst into tendrils) and Hive Guard spikes, named from memory. Our claws are separate, dead, stiff, in straight rows like a planted hedge. Nothing sprouts, coils or grabs. **Always show Porters pulling them up again.** Also no floating mines, no Dactylis arms, no Barbgaunt launchers.
- **Helldivers' web-spitting Terminids** (new in November 2026, says the sense critic). Resin is a heavy liquid that follows the ground and sets as a floor. No strands, no spray from a mouth, no popping sac.
- No neon. Acid is straw-yellow and smokes, resin amber to black, gas a low pale haze. No box of rocket tubes on a tank, no skulls, no real army's gun.
## 10. Build order
**The test of fun comes first, with a mouse, before any new model.**

| | Build | Done when |
|---|---|---|
| **A. The toy** *(right after step 0 in TACTICS.md 8)* | G, one drag, six Drums with today's model, a Field, stakes, ghost, ring, flight rule, shared first salvo, lasting holes, the sound. On today's battle. **Nothing else.** *It needs one thing first: today the battle (`--live`) is only drawn to pictures and film. The window with mouse and sound (`WindowApp.cs`) still shows the old test scene. The battle has to run in it* | **The user plays ten minutes and draws a second Field without being asked.** If not, stop and repair this |
| **B. The human set** | Pestle on the same drag. Spot, Full with the double salvo, Hold, Walk, Hide. Heat, numbers, the lookout's arrow. The computer uses the same orders | A player holds a line with it, and so does the computer |
| **C. Sower** | 24 bursts in six seconds. Effects have 32 big slots, so half the bursts are the cheap kind | The user shouts |
| **D. Paling** | Shares worker legs, plates and walk. New: the waist, the claw comb, claws that stand and can be picked up. The Censer's `spray` already flies and lands | Men turn round at the hedge |
| **E. Stoup, water, then resin** | Shares the Bier's frame and the Cask's belly. The liquid layer. The bug drag and *now* | A dip fills and people leave it |
| **F. The duel** | The eye, pit rail, watch posts, decoys, a household sent to the guns | Moving pays |
| **G. Vigil** | Wind, gas, filters, shut helmets | A cook-house sleeps, the line doesn't |
| **H. With their partners** | Stamp and Comb. Engraver and scraping. Crucible with the Hearth. Burn. Off-field batteries. Gas from below. Lessons | May fall after W2 |
| **Not planned** | Furlong, Catafalque, Dibber, Settle, a player's plan by the clock | |

A to E are the W2 promise. **If time runs short, cut G before F, and never the Sower.**
## 11. Checking it
**Headless, inside the testing rule** ✔. Only for large batches, none designed over 15 minutes, `python tools/run.py --max 20 -- …`, cut off means reported. Each check is broken on purpose once. **Scenes** take under 10 s each. Run only those of the step you built.

| Scene | Pass |
|---|---|
| Time to land at 280 m: seen, prepared, blind | 12, 10, 12 s, and **seen always kills more than blind** |
| First salvo | All inside 0.35 s. Double: twelve, from 270 m |
| Full on a crowd | Stays: over 80 in 100 lost. Warned and running: 25 to 40 |
| Hold against running Hurriers | First bursts within 12 m of the leaders, not behind them |
| Hedge | A man takes 8 to 12 s. A computer squad goes round. Over 7 in 10 claws go home if bugs keep the ground |
| Three Stoups, 10 m dip, soil | Waist deep in 35 to 60 s. With a drain, two sumps and a step, it can still be fought from |
| Six Drums, one dug-in Stoup | One salvo kills it 15 to 35 times in 100 |
| Liquid | Never made. Lost only by soaking or setting. Same seed, same puddles |
| Gas | An awake squad fights on through one Vigil, and is worse for it. Two taking turns beat it |
| Tower, two Stamps | 4 to 6 minutes with Masons kept off |

**One paired run:** five seeds, 300 against 3,000, three settings, about 8 minutes by estimate. *Wanted:* 15 to 30 in 100 bugs killed by shells (more, and infantry is scenery) · 200 to 300 shells used · under 2 in 100 of our losses from our own shells unordered · batteries that use their second pit clearly outlive those that don't · never more than a third of our guns stopped by acid · no battery gone wild.
### The play checklist: *as fun as Defilade?*
**Before locking the controls,** somebody plays or watches its demo, if it is out (I found no account of one today), and writes down five numbers: clicks to fire, seconds to land, shells in a salvo, size on screen, how long the mark stays. Then the user plays ours and ticks.

**After step A, ten minutes**
- [ ] I fired within a minute, without being told how.
- [ ] The first one hit something.
- [ ] I leaned in during the silence, and said something out loud when it landed.
- [ ] I drew another one straight away.
- [ ] I zoomed out to look at the shape I had made.

**After step E, one battle on each side**
- [ ] I could tell at a glance whose artillery had been there.
- [ ] When it came at me, I saw it coming and there was something I could do.
- [ ] I ran out of something, and knew why.
- [ ] Something I prepared in the quiet saved me later.
- [ ] As the bugs, I pressed *now* at the right moment and felt clever.
- [ ] As the bugs, I liked watching them carry it all home.
- [ ] **It was as much fun as Defilade's.** If this one isn't ticked, the rest doesn't count.
## 12. For the user to decide
| | Question | I recommend |
|---|---|---|
| 1 | Build the ten-minute toy (step A) before anything else | **Yes** |
| 2 | Four shapes on one drag, the same for guns and orbit, with orbit rare and slow | Yes |
| 3 | Ordering fire on your own people with one held key and no lecture | Yes. The theme in one gesture |
| 4 | Sleeping men can be carried off, and nobody finds out what happens to them | Yes |
| 5 | Helpless wounded can drown in a flooded trench (off with the gore switch) | Yes, briefly and seriously |
| 6 | The Settle shell, made from waste brine | Yes, later |
| 7 | Names: Pestle, Sower, Stamp · Paling, Stoup, Vigil, Engraver · Nail, Flood, Gas, Acid bug | As working names. A trademark check before anything is public |
## 13. Where I didn't follow the critics exactly
- **Hedge 8 m deep:** 4 m. Eight takes about twice the claws four Palings carry. The 10 s to cross is kept.
- **Filters,** 75 s each (fun critic) or about 4 minutes in all (sense critic): two of 2 minutes. The shut helmet costs you at once, so gas matters from the first second.
- **25 to 40 in 100 kills by shells:** 15 to 30. My sum gives 1.5 to 3 bugs a shell, not 3 to 5.
- **A light early Drum:** no. Pestles on the same drag do that job without another gun.
- **Depth by pulling the mouse back:** width alone sets it, so it is one movement. Line became a wide Field.

**Other files that must follow** (not mine to edit)
- `TACTICS.md`: step A before step 7; batteries as in section 7 here. `BODIES.md`: the five batteries. `GAME_BIBLE.md`: section 9's rows.
- `ARMS_AND_ARMOUR.md`: filters of 2 minutes, two each; a filter box at each field gun; the Walk's numbers.
- `FACTORY_TABLES.md`, through `data/build_recipes.py`: shells for each garrison battle, smoke and fire heads, great shells, filters, and rockets (2 from 2 steel, 2 pipe, 7 powder).
- `BUG_LESSONS.md`, through `data/bug_research.py`: *All at once* (4 Gunners, 1 Signaller), *Where the gun stands* (2 Gunners, 1 Miner: the eye fills one step faster), *Their numbers* (2 Gunners).
- `BUG_FACTORY.md`: the chamber called *Drum* needs another name. `DESIGN.md` 14 and 30.3: orbital shelling slow, warned and rare. `PLANET.md`: off-field batteries.
## 14. Sources
**Tyranid design:** the Warhammer studio on [towering Tyranids](https://www.warhammer-community.com/en-gb/articles/3Kx9Sw2k/the-hive-mind-speaks-how-the-warhammer-studio-created-such-towering-new-tyranids/) and [updating the classics](https://www.warhammer-community.com/en-gb/articles/AaqhM4th/the-hive-mind-speaks-how-the-warhammer-studio-updated-classic-tyranids/), read today as machine summaries. "Why it works on the eye" is our own reading. Defilade facts come from the brief.
**Real things,** collected by the drafts' authors, mostly from search summaries: [built-up barrels](https://en.wikipedia.org/wiki/Built-up_gun) · [bearings on gun flashes](https://www.awm.gov.au/index.php/Wartime/84/article-three) · [walking barrages](https://www.longlongtrail.co.uk/how-the-british-artillery-developed-and-became-a-war-winning-factor-in-1914-1918/) · [click beetle](https://pmc.ncbi.nlm.nih.gov/articles/PMC7865152) · [skipper caterpillar](https://cob.silverchair.com/jeb/article-pdf/201/1/121/3364940/jexbio_201_1_121.pdf) · [peat moss rings](https://arxiv.org/abs/1010.4266) · [acorn weevil](https://link.springer.com/10.1007/s00339-021-04353-8) · [velvet worm](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC5645397/) · [bombardier beetle](https://www.nationalgeographic.com/science/article/how-this-beetle-creates-500-explosions-per-second-in-its-bum).
**Names** were searched by the drafts' authors on the web, tabletop games and Steam: no unit or creature clash for those kept. Engraver beetles are real bark beetles. Death Guard has a rule called *Sower of Corpses*, so never join our Sower with corpses or plague. **Not a trademark check.** I added no new creature or gun names.
