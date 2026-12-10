# ARTILLERY, BOTH SIDES
4 December 2026. The one artillery document.
✔ marks what the user decided. **Everything else is a proposal, and every number is a first guess.** Nothing here has been built or played.

**What the user decided** ✔
- *"Artillery should be as fun to use as it is in Defilade."* Both sides get artillery.
- Humans: scorched earth, destruction, expendable lives. Bugs: recycling, re-use, symbiosis ([DOCTRINE.md](DOCTRINE.md)).
- Bug weapons are parts of their bodies. *"Look to tyrannids for these designs."*
- **Gas means retreat.** Our people have *"no air filters"* and nothing else that resists it: *"their method is to retreat once a gas bug gets close enough to fill their trench section with gas."*
- Every design has a practical reason. Gravity is 8.83 m/s2. Humans give bugs dull names.

| The promise to a human player | The promise to a bug player |
|---|---|
| **Drag a shape on the ground. Twelve seconds later it comes true, all at once, and it stays for ever** | **Press on a place and drag towards home. The place closes, fills, and opens for your carriers** |
| Guns **break** a place | Batteries **close it, fill it or empty it with gas,** then carry everything home |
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
| **Field** (the normal one) | Drag its width | A block. **Six Drums fill about 35 by 25 m in one salvo. Drag wider and it gets thinner,** so a long drag is a line along a trench or road. Past 97 m the end goes grey | A crowd |
| **Spot** | Click | One asking shell, then all on one place | A great body, a tower |
| **Walk** | Drag the front, click where it ends | Steps away from you, 20 m every 21 s. Squads follow 40 m behind | Attacking |
| **Hold** | Drag where the shells should fall | Laid and loaded. Falls when somebody crosses the trip line | Defending |

- **More on the same hand.** G again: *Short, Full, Until I say.* Keys while aiming follow [CONTROLS.md](../CONTROLS.md) section 2: Z X C V the shape, B smoke, N the next shell; *again* and *keep this point* are small buttons by the cursor (T stays fall back, Space stays pause). Built so far: G, G again, Shift+G for smoke.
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

**Short and Full.** Short is 2 shells a gun. **Seen, the second salvo waits for the lookout's answer,** and lands at 22 s. **Blind or Prepared, nobody waits:** it goes as soon as the guns are loaded, 7 s after the first. Full is 6: 36 from six Drums, landed within 50 s. **A Full opens double.** Each gun sends one shell up a tall curve and one up a low curve, and both land together, as real gunners do. **Twelve at once,** for 5 seconds more waiting. It needs 270 m, because the two curves must differ by one reload. Nearer, six land.

**Hold.** You draw where shells should **fall.** The game lays the **trip line** further out, so the shells land on them and not behind them:
`metres beyond the far edge = fastest bug's run × (flight + report) + 4`
- *Fastest bug:* the quickest kind your side has seen in this battle. Before that, the Hurrier (Blade bug), 6 m/s in `bodies.json`. *Flight:* section 8. *Report:* 2 s by wire, 1.5 by signaller, 6 by runner.
- Drums 280 m away, by wire: 6 × (8 + 2) + 4 = **64 m.** Both are drawn, pegs far out, stakes close in.
- One of ours must see the line crossed. In smoke or darkness it needs a real wire with a flare, put out beforehand. Three quick salvos, then one every 10 s until nothing has crossed for ten seconds.

**Walk.** Two shells a gun a step, about 1 m a second. Cold barrels last 12 steps, 240 m. A 180 m Walk by six Drums is 9 steps, 3 minutes, 108 shells. **It is at most 10 m wide for each Drum** and 4 m for each Pestle: six Drums, 60 m. Drag further and the end stays grey. Narrower is thicker.

**Built in v0.3.2 (track v032-guns, 10 December 2026).** Hold and Walk are in the game for the gun pits' batteries: **C** walk and **V** hold line while aiming (**Z** field), and the guns' panel buttons. What was built, where it differs from the lines above:
- **Hold.** The trip line lies `fastest seen kind's run × (flight + hold.report + gunCrew.ready) + hold.margin` beyond the block's far edge (the crew's making ready is part of the wait), `hold.side` metres past the block each side. Nothing tripped in the band between the line and the block counts too. One of ours must see the bug (the same `Watched` test as every gun); no wire flares this build, so night and the bugs' smoke blind a Hold. A Field or Walk given to holding guns runs over it, then the guns go back onto the Hold. Stop, Cease and Auto lift it; Hold fire lifts it too and lets a Walk or Field already under way finish.
- **Walk.** The front is drawn, then the end clicked; it always steps away from the guns. `walk.most` steps at most (the 12 cold-barrel steps, kept as a number: barrel heat isn't built). The guns' reach and the map's edge end it sooner. The squads in hand when it is given follow `walk.follow` metres behind the falling line (never nearer than `walk.clear` past the next salvo's danger edge, so the crews never wait on them), each on its share of a line across it, fighting as they go; when it ends they hold.
- **The Sower** (this file said it can't Hold): a Hold line lays its whole rack on a spot or a line and ripples it once when the trip line is crossed; then it scoots as after any salvo, unless told Hold. Its Walk stays its fire mission's line. **The howitzer tank** holds a spot (three quick shells, then one every 10 s while bugs cross); it has no Walk (one gun makes no front). The Ox holds no line.
- **Ours inside.** A Hold or Walk given with the one-second hold fires with ours inside; otherwise its crews wait while ours stand in the next salvo's edge.
- **The computer player** holds a line with its mortars in front of its base while it defends (war.json `humanAi.holdOut`, `holdMortars`); its howitzers stay on their own fire.
- **Numbers' homes:** weapons.json `hold` (report, margin, quick, every, quiet, side) and `walk` (step, seconds, shells, most, follow); `howitzer.walkFront`/`walkDeep`, `mortar.walkFront`/`walkDeep`. Each has a settings line (F1, Artillery).
- **A gun by hand** (T on a pit) and **the Ox's three heads** (section 3's plain shells with a head screwed on at the gun: piercing, blast, smoke; armour.json `oxShells`) were built beside them: CONTROLS.md 1h.4, GAME_BIBLE.md 8.34.

**Close to our own.** Crews won't fire by themselves inside the safe distance. **Press fire again and hold it one second,** while the tag shows *ours inside: 11*. No second question, no lecture. It is stamped *Accepted*. A doomed squad with a signaller may offer its own place: a blinking ring, yes or no.

**The exact rules of a Field** *(step A needs these)*
- **Area.** Guns × `field_m2`, always filled. Wider means thinner.
- **Which way it faces.** The line you drag is the **middle** of the block, and its width runs along it. Half the depth is in front, half behind. It doesn't matter where the guns stand. **A click, or a drag under 10 m,** gives the natural shape, with its long side square to the line from the guns.
- **Natural shape:** `width = 1.2 × √area`. Narrowest: `√area ÷ 1.2`. Widest: `area ÷ thinnest`. Six Drums: 35 by 25 m, then 25 by 35, then 97 by 9.
- **Stakes, one for each gun.** `rows = √(guns × depth ÷ width)`, rounded, at least 1. Share the guns between them. Each stake stands in the middle of its own cell. Six Drums: three by two, or one line of six when dragged wide.
- **Scatter.** Each shell falls by itself round its own stake: one sigma each way, `error` for the first salvo, `settled` from the second if watched, `blind` if nobody sees the place. The six share no common miss. `ask_error` and `miss_left` are only for a Spot.
- **Watched** means a living squad's lookout sees the middle of the block, checked as each salvo is fired (`SeenBy` and `Eyes()` in today's code).
- **Salvos 2 to 6 fill the gaps.** Every stake moves together, by this share of a cell (along, deep): salvo 1 none, 2 (−¼, −¼), 3 (+¼, +¼), 4 (+¼, −¼), 5 (−¼, +¼), 6 none. A double opening fires 1 and 2 at once. A Short is 1 and 2.
- **Snap.** A seen crowd (8 bodies for Drums, 5 for Pestles) pulls the **middle** of your shape, never its width or direction. Within 8 m it goes all the way. From 8 to 20 m the pull fades to nothing, so your shape never moves more than about 8 m. It never snaps onto a place where more of ours are in danger than where you put it. Hold Alt for no snap.
- **Smoke (Hide) on a Field** ignores depth. The stakes stand in one line along your drag: 15 m of wall for each Drum, 8 for each Pestle. It thickens for 6 s and stands 60. A Short puts the second salvo on the same stakes 45 s later, so the wall stands about 1¾ minutes. It slides with the wind at half its speed.
## 3. The human guns
**First version: Pestle, Drum, Sower. With towers: Stamp.**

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

**Orange smoke means one thing: something is coming from orbit.** Star shells come with night.

**The factory feeds it.** One Full is 36 shells, and one press makes 80 a day. A lively battle is **6 to 8 shoots and 200 to 300 field shells,** about three days of one press. Today's tables plan 60 a day for three garrisons and 300 a day for a full planet. They need 200 to 300 *for each garrison battle,* and presses to match. The tag shows what is at the guns and what is coming: *31 here · 120 in 4 minutes.* Cut the line, and the guns go quiet a little later.
## 4. The bug batteries
**First version: Paling, then Stoup (water, then resin). Next: Vigil. Then Engraver, and Crucible when the Hearth comes.** A trench filled with crude and lit is **not** something they plan, because it burns what they came for. It happens by accident, from wild ones, or because humans lit it.

**How a body throws far.** It always did, and never for war: terraces to hedge, cisterns to fill, the hurt to keep asleep. Insects solve *weak muscle, huge throw* by squeezing slowly, holding it with a catch, and letting go at once. So every thrower **braces, winds up with wet muscle swelling between the plates, stops dead for one second, and lets go with a crack.** The stop is the warning. They are this big because they *pump* air through breathing slits, lay metal into their shells, and lie down to work so the ground carries them. Not because of gravity.

| Battery | Throws | Job at home | Who it needs | The human answer |
|---|---|---|---|---|
| **Paling (Nail bug)** | Fans of barbed claws that land **standing up,** as a hedge | Plants living hedges on terraces | A Porter (Basket bug) with claws, two Riders (Ticks) who set them | Pull them, lay boards, send a tank. A second way out. **Collect them, and they can't be thrown again** |
| **Stoup (Flood bug)** | Skins of water or resin that **burst as a long tongue down the trench** | The waterworks: cisterns, terraces, cast floors | Two Shovellers (Shield bugs) to dig its pit, two Casks (Fuel bugs) to fill it | Drains, sumps, a sandbag step, high ground. Shoot the Casks, or march on the pit |
| **Vigil (Gas bug)** | **Walks to within 30 m.** Then five pale rings a breath, which roll low over grass, tip at an edge and pour in | Sits up with the hurt and the unborn | A Cask and a Porter with salt to fill it. Shovellers, Hurriers and a Biter (Chewer bug) to get it there | **Stop it on the way, or leave** ✔. Guns, marksmen, wire, fire |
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

**The sleep (Vigil).** ✔ *Our people have nothing against gas. They leave.* So it takes ground by walking, and everybody can see it coming.

**What it can do**
- It walks at **1 m a second** and can't hurry. From 200 m that is nearly three minutes.
- **Reach: 30 m in still air,** 20 against the wind, 40 with it. From there it stops, opens five lids for 6 s, and breathes out. The rings take 6 s more.
- **Five lids, five rings, 5 m of trench each. One breath empties 25 m.** Gas is heavy: it lies on the floor, or on the water if there is any, and runs to the lowest place first, dugouts included. It stays 90 s, or 150 s in a dip or dugout. In the open, 15 s.
- In gas above his mouth a man is slow after 4 s, stumbling after 8, down after 12. **Alive,** and asleep until 90 s after the air clears. The hurt, lying on the floor, go first.
- It holds four breaths. Then it walks home to be filled. Two go together: one breathes, the other follows 60 m behind and takes over.

**What everybody sees, and what the squad does by itself.** Round every seen Gas bug lies a thin pale ring, its true reach, leaning with the wind. The stretch it will empty is hatched, **with a clock.** If it stops walking, or stands waiting with its lids shut, the clock stops.

| It is | Clock | On the ground | The squad |
|---|---|---|---|
| **30 m outside its reach** | **0:42** | A rattle. Hatching, faint | **The hurt go first,** with whoever drags them, and the ammunition bearers with what they can hold. The rest shoot |
| **15 m outside** | 0:27 | Hatching solid | Half the riflemen and any mortar crew go |
| **At its reach. Lids open** | 0:12 | A whistle. **From now the place can't change** | The machine gun, the sergeant and the rest fire into the open lids for three seconds, then run |
| **The rings tip in** | 0:00 | A low pale haze | Nobody who could walk and was let go |

- **Where they stop:** 15 m past the hatching, along the trench, at the uphill or upwind end. If that is shut or full, the other end, then the way back to the next line, and over the top last.
- **They turn round there.** The machine gun goes with its gunner and now looks along the empty trench. **What gas empties becomes a killing ground.**
- **What stays:** boxes, stores, anything two hands can't hold. *Wreck it* costs one man ten seconds.
- **Coming back:** when the air is clear, unless a Gas bug with breath left is within 15 m of reach. One man steps in and stands for five seconds. The rest follow, unasked. If bugs are in there, it is a counter-attack and somebody must order it.
- **A friend who fell** within 6 m of the edge gets one try from one man. He has the same twelve seconds.
- **Green squads** go all together, at the rattle or at the whistle: too early or too late. **Veterans** all stay shooting until the whistle and still get out. In knee-deep water everybody starts sooner, if the water was there first.

**What a player can order instead**
- **Go now.** Everybody out, with most of the stores. Nobody shoots at it.
- **Stay.** Hold the key one second, as for fire on your own. *Accepted.* **The moment they should run is the moment it is softest:** a whole squad firing into the open lids takes about a quarter of its life. Then they fire until they drop. Kill it and they can walk out. If not, they lie asleep in a row, and the Carriers (Body snatchers) are on their way. One green man in three runs anyway.
- **Take it back.** A counter-attack, timed for when the air clears.

**What the human computer orders.** Most squads may go. Some are told to stay: when guns, a dump or a crossing behind them can't be moved in time, when the Gas bug is down to a third, or when the timetable needs the minute. **It picks the greenest squad, because it costs least.** Once bugs are in the emptied trench it may put a Field on it, sleepers and all. It counts them as lost already.

**Stopping it** *(rough sums with today's damage rule)*

| With | How well |
|---|---|
| **Drums** | A Full it stands in the middle of takes about two thirds of it. Inside 34 m of ours, they need the held key |
| **Pestles** | Four need about a minute. **They may still fire when it stands 30 m away** |
| **Machine gun** | Skates off the front. From the side, about a minute. So a gun that looks **along** the line is worth three that look out |
| **Marksman** | Every hit on an open lid tears it: one ring less, 5 m less, until it is mended at home |
| **Launcher** | Five rockets |
| **Wire, and their own hedge** | Its soft belly drags, so it won't cross. Wire **35 m or more in front** keeps it out of reach, unless a strong wind is behind it, until a Biter opens a lane, about 40 s |
| **Fire** | It won't walk through, and heat lifts the rings over. A flame trooper must go and meet it |

- **So it is worth escorting.** Over open ground it dies. From a fold 80 m out it has 50 s to cross: just too little for four Pestles alone. Shovellers cover its legs and belly, but the staircase shows above them. Hurriers keep people off its sides.
- **Killed, it sighs,** and lies in its own haze for 15 s. It never explodes.
- **Bugs shut their breathing slits for 30 s.** Long enough for a Carrier to fetch a sleeper. Not to hold the place.
- **A feint works.** Walk it to the second mark, half the rifles leave, turn away.

**Field gun crews** leave the gun and go upwind, carriers too. The gun stays whole and silent until they are back. The second pit on the rail (section 5) is the way to keep shooting, if they start at the rattle.
**Gas from below.** Given time, an Underminer (Digger bug) drives a gallery up to 200 m long to a gun pit, and a Vigil breathes into the far end. One breath fills about 75 m, so it takes three, and the fourth comes up through the floor. **Gas only runs downhill: a pit higher than the gallery's mouth can't be reached.** Half a minute before, the ground knocks and loose earth trickles inwards. Then the floor drops, and the crew has ten seconds.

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
| **Quiet** | A Vigil stands at its reach, lids shut, wind right | Nothing is shut behind them. They stroll out, and back in 90 s | The Pestles have found it |
| **Go** | Lane clean, carriers behind shields | The gas is thick: 30 s of held breath, no more | The air is clear, and so are the men's heads. They are back |

**Retreat makes this better, because Close now decides what you get.** Quiet alone takes the **ground:** they leave, you walk in, few are hurt. Close first, and you take the **people:** the way back is thorns, so some are still there when the rings tip in. But trapped men shoot into the lids to the end. Water first makes them slow, and lifts the gas to their mouths. The Vigils start walking when you order Close, with their own clock, so you see when Quiet will be ready.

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

**A psy tower is a battle of its own.** **Eight good hits** from Stamps. *(The Hive, their headquarters, is far tougher ✔, and how tough is a setting. First guess, 24: a quarter of an hour for two Stamps, and more shells than they hold, so it needs a road behind it.)* Two Stamps make one every 34 s: about **4½ minutes** if nobody mends it. Masons (Cement bugs) mend one hit in 90 s, only while one is alive at the break, and then it takes 7. Pestles and a Field keep them off. You see two stages: the ribs open, then it leans. A Drum hit counts a tenth. A sensible household has Psybugs to spare, so **hardly anybody goes wild.** You have won ground, not a switch.

**Orbit is the biggest strike, and rare:** one or two a battle, the same shapes, **bells and 30 to 45 seconds of orange smoke on the spot.** The enemy stops it by killing the Marker, or gets under a roof. Everyday fire belongs to the guns your factory feeds.

**Built in v0.3.2 (G01):** orbital shelling and a bombing run, each marked by a man who sees the spot and an orange smoke canister from the ship; kill the man before the canister falls and the next one must start again, or it is called off. The shapes are a circle (a click) and a line (a drag), fixed in size.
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

A Short, seen, is one salvo at 12 and one at 22. **When big guns fire, small sounds step back, then return one at a time.** Far shots are dull and late, a third of a second for each 100 m. Zooming out muffles it all.

| A bug assault on a dip | What the human player sees and hears |
|---|---|
| **-2:00** | Loaded Fuel bugs going into a far fold, empty ones coming out |
| **0:00 to 0:35** | Dry clicks. Glitter goes up, hangs, tips over. Claws come down **behind** the trench. The hooks catch the light in one line, and the runner stops |
| **0:45** | Three paddles stand up out of the earth. Plates open like fans. **Low sun goes straight through what swells between them.** One second with nothing moving |
| **0:52** | Three skins, slow and wobbling, with the sun inside. One slap like a barn door. A wave runs along the floor, round each corner, towards the dip |
| **1:05** | **A Gas bug comes over the last rise, eighty metres out, big as a lorry. It doesn't hurry.** Every gun that can turn, turns |
| **1:25** | Rattles. The hurt go first, dragged along the boards |
| **1:30** | Waist deep in the dip. Men call depths. They climb out backwards, towards the thorns |
| **1:55** | It stops. Five lids lift, one behind the other. A whistle. The last ones fire into it, and run |
| **2:07** | Soft thumps. Pale rings come over the wire, each with its shadow, touch the parapet, tip, and pour. **Nobody is there.** Or somebody was told to stay |
| **2:15** | **It stops.** The water is flat, and you can see the sky in it. One low tone was there all along. Forty metres along, men lie behind a machine gun and look at an empty trench |
| **2:40** | Up the one clean lane they come, in step, carriers between shields |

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
- **How many:** one throwing body for about every 150 bugs. In a battle of 3,000: 8 Palings, 6 Stoups, 4 Vigils, 2 Engravers, 25 m apart or more, in different folds. Vigils go in two pairs.
- **The hive sends a Vigil only** if a fold reaches within about 80 m, the wire is open or a Biter is with it, and something else keeps the Pestles busy. Otherwise it waits. If it is down to half before its first breath, it turns round.
## 8. Numbers
**Flight, one rule for both sides:** `seconds = arc × √metres`. Low 0.48, high 0.67, from 8.83 m/s2 without air. The double salvo uses 0.36 and 0.79. It replaces the fixed `fly` in the code. Units as in `data/battle/weapons.json`: metres, seconds, kg, armour and penetration 0 to 10, spreads one sigma. `error` is the first salvo, `settled` from the second when watched. Pestle and Drum keep today's `kg`, `damage`, `pen`, `reload`, `rounds`, `least`, `clear`. A Spot's asking shell keeps today's `error`, 15 and 24.

```json
{
  "mortar":   { "calibre": 81,  "kg": 1.1, "damage": 320,  "pen": 3.5, "least": 45,  "most": 1200, "arc": 0.67, "reload": 5.5, "heat": 11, "cool": 10, "rounds": 40, "error": 7, "ask_error": 15, "settled": 4, "blind": 18, "clear": 24, "field_m2": 48, "thinnest": 5, "walk_front": 4, "smoke_wall": 8, "snap_crowd": 5, "crew": 4, "set_up": 10, "pack": 8 },
  "howitzer": { "calibre": 155, "kg": 6.8, "damage": 700,  "pen": 5.0, "least": 120, "most": 5000, "arc": 0.48, "reload": 7, "heat": 12, "cool": 20, "rounds": 34, "error": 8, "ask_error": 24, "settled": 5.5, "blind": 25, "clear": 34, "field_m2": 145, "thinnest": 9, "walk_front": 10, "smoke_wall": 15, "snap_crowd": 8, "crew": 4, "set_up": 40, "pack": 30, "pit_move": 35, "double_from": 270 },
  "sower":    { "calibre": 130, "kg": 4.5, "damage": 450,  "pen": 4.0, "least": 220, "most": 2500, "arc": 0.48, "reload": 120, "each": 24, "over": 6, "rounds": 48, "error": 8, "settled": 8, "blind": 30, "clear": 70, "field_m2": 1800, "crew": 3, "set_up": 25, "pack": 15 },
  "stamp":    { "calibre": 300, "kg": 45,  "damage": 2400, "pen": 9.0, "least": 220, "most": 2000, "arc": 0.67, "reload": 40, "shots_then_jack": 12, "jack_up": 60, "rounds": 12, "error": 22, "settled": 6, "blind": 40, "clear": 60, "crew": 8, "set_up": 720, "pack": 900 },
  "orders":   { "lay": 4, "lay_prepared": 2, "answer_signaller": 1.5, "answer_wire": 2, "answer_runner": 6, "miss_left": 0.35, "miss_left_near_link": 0.6, "short": 2, "full": 6, "salvo_within": 0.35, "field_shape": 1.2, "field_click": 10, "shift": [[0,0],[-0.25,-0.25],[0.25,0.25],[0.25,-0.25],[-0.25,0.25],[0,0]], "snap_full": 8, "snap_none": 20, "numbers": 4, "number_shells": 2, "holds": 1, "walk_step": 20, "walk_seconds": 21, "walk_shells": 2, "follow": 40, "hold_quick": 3, "hold_every": 10, "trip_margin": 4, "trip_speed_unseen": 6, "kept_back": 0.33 },
  "smoke":    { "kg": 0.4, "damage": 60, "pen": 1, "thickens": 6, "seconds": 60, "again": 45, "tall": 5, "see_through": 6, "wind_share": 0.5, "blocks_link": false },
  "far":      { "call": 25, "spread_base": 20, "spread_a_km": 5, "shape": "field", "shells": 2, "needs": "number and watcher" },
  "found":    { "within": 250, "patch": 60, "best": 8, "pit_move_keeps": 0.33, "walk": 2, "sower": 3 }
}
```
```json
{
  "paling":   { "reach": 140, "least": 35, "arc": 0.48, "wind_up": 2.5, "pause": 5, "each": 8, "rounds": 6, "error": 4, "across": 1.2, "along": 3, "damage": 60, "pen": 3.4, "splash": 0.6, "clear": 14, "gather": 0.9 },
  "stoup":    { "reach": 220, "least": 50, "arc": 0.48, "wind_up": 5, "pause": 7, "open": 2, "each": 1, "rounds": 9, "error": 5, "across": 1.2, "along": 4, "m3": 2.0, "tongue": [9, 2], "damage": 70, "pen": 1, "clear": 30, "fill_by_casks": 180, "dig_in": 180, "gather_resin": 0.8 },
  "vigil":    { "reach": 30, "wind_gives": 2, "reach_least": 20, "reach_most": 40, "ring_speed": 5, "lids": 5, "wind_up": 6, "pause": 20, "rounds": 4, "error": 2, "ring_m3": 30, "into_trench": 0.4, "trench_a_ring": 5, "refill": 150, "clear": 40, "fold_within": 80, "follows": 60 },
  "engraver": { "reach": 300, "least": 60, "arc": 0.48, "wind_up": 4, "pause": 12, "each": 1, "rounds": 8, "error": 8, "settled": 1.2, "splash": 1.6, "damage": 45, "pen": 1.5, "clear": 18, "kg": 40 },
  "crucible": { "reach": 110, "least": 30, "arc": 0.48, "wind_up": 3, "pause": 10, "each": 3, "rounds": 4, "error": 9, "settled": 5, "splash": 2.5, "damage": 240, "pen": 3, "clear": 24, "kg": 60, "freezes_after": 60, "gather": 0.7 },
  "hedge":    { "claws_per_m2": 2, "deep": 4, "cross_speed": 0.4, "hurt": 0.15, "pull_seconds": 5, "wheels": "stop", "tracks": "cross" },
  "acid":     { "rate_after_one": 0.5, "spread_after_one": 2, "stops_after": 2, "scrape": 15, "barrel_lost": 90 },
  "gas":      { "slow": 4, "stumble": 8, "drop": 12, "sleep_after_clear": 90, "mouth": { "standing": 1.5, "crouching": 0.9, "lying": 0.2 }, "open_ground": 15, "trench": 90, "dip": 150, "bugs_hold_breath": 30, "gallery_a_breath": 75, "gallery_most": 200, "floor_warning": 30 },
  "retreat":  { "rattle": 30, "half": 15, "last_shots": 3, "past_edge": 15, "scout_stands": 5, "fetch_within": 6, "wreck": 10, "green_run_anyway": 0.33, "order_stay_below_health": 0.33, "order_stay_most": 0.25 },
  "liquid":   { "steps_a_second": 5, "most_cells": 20000, "water": { "flow": 1, "soak_mm_s": 1, "chalk": 3 }, "resin": { "flow": 0.17, "set": 40, "free": 10 }, "ankle": 0.25, "knee": 0.5, "waist": 1.0, "chest": 1.3, "drown_helpless": 30, "sump_m3": 4 },
  "comb":     { "hits_by_stamp": { "comb": 8, "great_comb": 24 }, "good_within": 8, "drum_share": 0.1, "mend_one": 90, "mend_needs": "bug_mason", "stages": 2 },
  "muster":   { "bugs_per_thrower": 150, "engravers_per_heavy_gun": 0.33, "apart": 25, "no_spotter_seconds": 20, "next_step_alone": 20 }
}
```

| Body | Radius, height | **Tonnes** | Health | Armour front / side / rear / top | Walk / run | Triangles |
|---|---|---|---|---|---|---|
| Paling | 1.1, 1.8 | 0.6 | 260 | 2.4 / 1.8 / 1.2 / 2.0 | 1.6 / 3.6 | 6,000 |
| Engraver | 1.5, 2.4, snout up 4.5 | 5 | 420 | 3.2 / 2.2 / 1.0 / 2.4 | 1.4 / 2.8 | 12,000 |
| Crucible | 3.2, 4.5 | 30 | 2200 | 4.4 / 3.6 / 3.0 / 4.0 | 1.1 / 2.0 | 12,000 |
| Vigil | 2.6, 4.2 | 35 | 2600 | 4.4 / 3.0 / 2.0 / 3.4, **open lids 1.0** | 1.0 / 1.0. Going home empty 1.4 | 12,000 |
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
| **Vigil** *(peat moss, which pushes out spores in rings)* | **A staircase of open lids** | Five back plates hinged like lids, each higher than the one in front, with thick soft rims. Deep bellows flanks, short legs, a pale soft-haired belly | A smooth round lip makes a clean ring. Steps, so rings don't collide. Made for lying beside the sick. Short wide legs carry 35 tonnes over soft ground. *Rings that hold together for 30 m are a stretch, for the picture* | Can't hurry. The belly hangs too low for wire. Lids open, it is soft |
| **Engraver** *(acorn weevil)* | **A quill** | Snout longer than its body, two limbs propped under it, eyes far back, yellow in the seams, polished front plates | A long smooth run starts a tidy jet. **A little resin in the acid keeps it one string,** the velvet worm's trick. *300 m is a stretch, and we say so* | Must lie within 135 m of our trench |
| **Crucible** *(bombardier beetle)* | **An oven, smoking** | Tall chimneys, domed back, hanging glowing belly, lipped spout at the lowest point, rake limbs | Draught. A dome holds heat with the least shell. **Masons renew a clay lining,** like a foundry ladle. Without draught the spout skins over in a minute, and she won't risk it | Seen for miles |

**Keep clear of**
- **The plasma bug of Starship Troopers.** The Stoup never turns its back, never raises its belly, and nothing glows by itself. Judge it at 60 pixels with people who haven't read this. Our own **Cask** is a plain round flask: no paddle, no plates that open.
- **Tyranid strangler weapons** (pods that burst into tendrils) and Hive Guard spikes, named from memory. Our claws are separate, dead, stiff, in straight rows like a planted hedge. Nothing sprouts, coils or grabs. **Always show Porters pulling them up again.** Also no floating mines, no Dactylis arms, no Barbgaunt launchers.
- **Helldivers' web-spitting Terminids** (new in November 2026). Resin is a heavy liquid that follows the ground and sets as a floor. No strands, no spray from a mouth, no popping sac.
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
| **G. Vigil** | Wind, gas, the reach ring and clock, leaving in order, coming back, *Stay* | A section empties in front of you, in order, and is taken back |
| **H. With their partners** | Stamp and Comb. Engraver and scraping. Crucible with the Hearth. Burn. Off-field batteries. Gas from below. Lessons | May fall after W2 |

**What step A leaves out, so that nobody has to ask**
- **Where:** the battle code is in branch `join/w1` (`E:/Dirtside-data/wt/join`), not in the main folder. Start from `--live battle`: 300 people, six howitzers 165 m behind the front trench. 280 m from the guns is about 115 m in front of it.
- **Orders:** a Field, always a Short, plain shells, seen or blind. No pictures by the cursor, T, Space, numbers, heat, double salvo or lookout's arrow.
- **The player owns all six Drums,** from the first second. The computer keeps the mortars and everything else.
- **Guns turn freely, and the pile never runs out.** Otherwise it is 17 Shorts and then silence.
- **Too close to ours:** they light up, the tag says how many, and the guns refuse. The held key comes with B.
- **Keys:** G is free. Today 1 to 3 change the view and Space replays, so B has to move those.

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
| Vigil alone, seen from 200 m, four Pestles | Dead before its first breath 8 times in 10 |
| Vigil with escort, from a fold 80 m out | Breathes 4 to 7 times in 10 |
| Leaving, ways open | The hurt out first. Under 5 in 100 asleep. The machine gun is with them and looks back along the trench. All back within 20 s of clear air, if it is empty |
| Leaving, a hedge behind and water in it | 25 to 50 in 100 asleep, and the Vigil dies more often |
| *Stay* | Kills it clearly more often than leaving. If it lives, the squad is lost |
| Uncut wire 35 m out, still air. Then wind against | No gas reaches the trench. Reach 20 m, not 30 |
| Gun pit above the gallery's mouth | No gas. Below it: the crew is out in ten seconds |
| Tower, two Stamps | 4 to 6 minutes with Masons kept off |

**One paired run:** five seeds, 300 against 3,000, three settings, about 8 minutes by estimate. *Wanted:* 15 to 30 in 100 bugs killed by shells (more, and infantry is scenery) · 200 to 300 shells used · under 2 in 100 of our losses from our own shells unordered · batteries that use their second pit clearly outlive those that don't · never more than a third of our guns stopped by acid · no battery gone wild · the human computer orders *Stay* in 5 to 25 in 100 of the sections gas reaches.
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
- [ ] When the Gas bug came over the rise, I told somebody to shoot it, out loud.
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
| 4 | Ordering people to stay in gas, with the same held key. The computer does it too, and picks the greenest | Yes. Otherwise gas is only a chore |
| 5 | The Gas bug must walk to within 30 m, and shows its clock | Yes. Frightening and fair |
| 6 | Sleeping men can be carried off, and nobody finds out what happens to them | Yes |
| 7 | Helpless wounded can drown in a flooded trench (off with the gore switch) | Yes, briefly and seriously |
| 8 | The Settle shell, made from waste brine | Yes, later |
| 9 | Names: Pestle, Sower, Stamp · Paling, Stoup, Vigil, Engraver · Nail, Flood, Gas, Acid bug | As working names. A trademark check before anything is public |
## 13. Sources
**Tyranid design:** the Warhammer studio on [towering Tyranids](https://www.warhammer-community.com/en-gb/articles/3Kx9Sw2k/the-hive-mind-speaks-how-the-warhammer-studio-created-such-towering-new-tyranids/) and [updating the classics](https://www.warhammer-community.com/en-gb/articles/AaqhM4th/the-hive-mind-speaks-how-the-warhammer-studio-updated-classic-tyranids/), read today as machine summaries. "Why it works on the eye" is our own reading. Defilade facts come from the brief.
**Real things,** mostly from search summaries: [built-up barrels](https://en.wikipedia.org/wiki/Built-up_gun) · [bearings on gun flashes](https://www.awm.gov.au/index.php/Wartime/84/article-three) · [walking barrages](https://www.longlongtrail.co.uk/how-the-british-artillery-developed-and-became-a-war-winning-factor-in-1914-1918/) · [click beetle](https://pmc.ncbi.nlm.nih.gov/articles/PMC7865152) · [skipper caterpillar](https://cob.silverchair.com/jeb/article-pdf/201/1/121/3364940/jexbio_201_1_121.pdf) · [peat moss rings](https://arxiv.org/abs/1010.4266) · [acorn weevil](https://link.springer.com/10.1007/s00339-021-04353-8) · [velvet worm](https://www.ncbi.nlm.nih.gov/pmc/articles/PMC5645397/) · [bombardier beetle](https://www.nationalgeographic.com/science/article/how-this-beetle-creates-500-explosions-per-second-in-its-bum).
**Names** were searched on the web, tabletop games and Steam: no unit or creature clash for those kept. Engraver beetles are real bark beetles. Death Guard has a rule called *Sower of Corpses*, so never join our Sower with corpses or plague. **Not a trademark check.** 
