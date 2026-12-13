# 13. The bugs' answer to aircraft, the picture, and a plane shot down

*A study, kept as it was written. The owner has since named the aircraft: where this says Harrow, Billhook and Dray, read Sparrow, Billygoat and Lifter Mach 1.*

Planning only, 12 December 2026. Read on `main` at adf23ae5 (v0.3.9). No game, build or test was run: pixel and geometry figures are worked out from the code, and **no frame time below was measured**.
Line numbers are for `src/...` in the repo. `Sim` = `src/Dirtside.Sim`, `Pic` = `src/Dirtside`. Where another v0310 file owns the planes themselves (names, pads, calls), it wins; this file says what the bugs and the picture need from it. Every number marked (first) goes in `data/` with a settings line and is the owner's.

## 0. The short version
1. **A plane is already drawn, but it does not exist in the rules.** The Bombing run (v0.3.2) draws three craft from the call's clock alone; nothing can see them, hit them or stop them, and all twelve bombs are booked the moment the orange smoke starts. Real aircraft start by changing that.
2. **The bugs already have most of an answer.** Glue bugs throw; Bomber bugs fly and raid guns; Glue bugs lay smoke; bugs walk out of marked ground; the Hive learns from what kills it, and planes' kills already count towards it learning Bomber bugs.
3. **One new thing the bugs do:** Glue bugs spit up at low planes, learnt from losses. Plus Bomber bugs rising as a screen and raiding the airfield, and households scattering, smoking or going under trees and into holes.
4. **Two picture faults to fix first:** on cards with ray tracing the craft casts **no shadow at all**, and the craft model is **402 triangles** (a tank hull is 28,500).
5. **Height decides whether the player sees the plane.** At 70 m up, a plane right over the spot you look at is off the top of the screen until the view is about 190 m wide. Gun passes at about 25 m, bombs let go at about 45 m.
6. **Shot down:** it spirals or belly-lands with its way and its load, cuts a scar, burns, leaves a wreck with iron in it. The crew ride it down; those alive become wounded men that Medic teams go out for and bugs may carry home. All of that is today's rules joined up.

---

## 1. What exists today (facts)

### 1.1 Our craft
| Fact | Where |
|---|---|
| Bombing run: 3 craft, 70 m up, 90 m/s, 10 m apart, drawn 1200 m before and after, coming down from 400 m higher; 12 bombs of 12 kg, 12 s of orange smoke, every 300 s | `data/battle/war.json:247`, `:252` |
| All bombs are launched into the rounds list at once when the marker canister lands, each with its own let-go moment | `Sim/War/BattleSim.War.Overhead.cs:285-300` |
| "The rules never move them (nothing ticks for them)": place worked out by the picture each frame | `Pic/Effects/FxRounds.cs:95-117`, `:129-135` |
| The craft are drawn with no test of who can see them, for either side | `Pic/Effects/FxRounds.cs:100-117` (pods and stones are tested, `:75`) |
| The call's marked ground is written as danger on the Hive's near map once a second; bugs that see it go round or out. No check of who plays the bugs | `Overhead.cs:225`, `:309-315` |
| Our own men are warned out of the same ground | `Overhead.cs:317-327` |
| A man must point for 3 s; killed, the next man who sees it starts again | `Overhead.cs:247-262`, `war.json:246` |

### 1.2 Bugs that fly
- **Bomber bug (Mourner)**: flight of 5, 25 m over the highest ground ahead, 6 m/s, climbs 2 m/s, sees 300 m, 180 health, raids within 3000 m, at most 6 flights (`data/battle/tactics.json:60-62`, `bodies.json:24`). Ticks in `Sim/War/BattleSim.War.Mourner.cs:41-249`; flights and raids in `BattleSim.War.MournerHive.cs`.
- Its target is whatever of ours **fired lately** within its sight, then a firing bunker, then a known gun building (`Mourner.cs:295-322`). A parked plane is none of these today.
- The raid's goal is the newest "far lead", else the nearest known gun (`MournerHive.cs:225-243`).
- "Is it a flyer" means "is it a Mourner" in one place: `Sim/Battle/BattleSim.V033.cs:51-53`.
- A wing lost aloft: it spirals down, a hard landing kills it, a soft one leaves it lame (`Mourner.cs:162-172`). Killed aloft it falls (`:411-420`).
- The Haze, Spark, Darner, Duster and Streamer (flying kinds of other peoples, `docs/design/BUG_WORLD.md:189-317`) are not built, and belong to peoples who aren't in the game.

### 1.3 Bugs that spit or throw
- **Glue bug (Censer)**: reach 46 m, least 12 m, 1.4 s in the air, 5 s between throws, one at a time at a lookout spot of ours (`weapons.json` spray; `Sim/Battle/BattleSim.Bugs.cs:230-237`). It throws smoke from the start, then gas, then blasts as the Hive learns (`:241-247`, `hive.json` lessons). The throw already leaves its mouth angled up (`BattleSim.Fight.cs:223-228`). About 3.5% of a household (`tactics.json:3`), so about 4 in 125.
- **Flame bug (Taper)**: 25 m, flat. Too short for planes.
- **Nothing the bugs have can hit something in the air today.** Every burst and gout lands on the ground.
- The batteries of `docs/design/ARTILLERY.md` 4 (Nail, Flood, Gas, Acid, Oven bugs) are designed, not built.

### 1.4 Hiding
- **Smoke** blinds along a line on the ground (`Sim/Battle/BattleSim.Fires.cs:252-260`). For our sky guns, a flyer lower than 10 m is hidden by it (`SkyGun.cs:76`, tactics `overSmoke`). There is no "seen from above" test.
- **Trees hide nothing in the rules today.** Woods only cost time to cross (`Sim/War/PlanetLand.cs:145`); no sight test reads them.
- **Holes** hide completely: bugs in a tunnel or a Warren are out of the open.
- **Night**: our men see bugs at 40% of their day range unless there is light on them (`BattleSim.War.Night.cs:48`). Glue bugs see further at night (`:59`).

### 1.5 What the Hive already learns from planes
- A bug killed by a flight bomb counts in `FarLost` (`Mourner.cs:404-408`), which teaches **"sky"** at 250 dead (`hive.json:20`): **our air raids already bring the Bomber bugs.** Keep it.
- `FarStung` keeps 16 marks of where far fire came from and its way (`MournerHive.cs:248-254`); flights are sent along it. Ready-made for "they follow our planes home".
- "Round the guns" is the pattern for a lesson taught by losses in the air (`SkyLesson.cs:24-38`).
- `Lesson` uses 11 places; `LearnAt` has 16 (`HiveState.cs:233-237`). Two more fit.

---

## 2. The bugs' answers

Rule for choosing: **every way of attacking needs at least one answer the bugs can give at home before it lands, and one they can give with their bodies.** The answers grow out of the job at home, as `DOCTRINE` 3d asks. Nothing is held, nothing is built.

| # | Answer | Who, and why that body | Beats | What it costs them | New or half there |
|---|---|---|---|---|---|
| **A** | **Spit up** | **Glue bug.** At home it throws wet resin onto high walls and roofs to seal them, so it can already throw high. Resin drawn into an engine or set on a wing is weight and a blocked intake | Low passes, hovering craft, anything below about 45 m | They must stand still and upright in the open to do it, so they are the first thing the next pass sees | Throw, flight, resin picture exist. New: aim at a moving thing in the air, and the plane's resin state |
| **B** | **The screen** | **Bomber bugs.** A flight goes up over what the Hive wants kept and circles, spread out. A plane that meets one loses as much as the bug does | A straight bombing line at 25-50 m. Crews see a screen and swing the line, which spoils the aim | A flight in the air is meat for Sky guns and Thatches | Circling exists (`Mourner.cs:215-222`, `:242`). New: going up for this reason, and the collision |
| **C** | **The raid on the airfield** | **Bomber bugs with stones**, and the ground attack | Planes on the ground: the real answer to air power | A long flight past our Sky guns | Raid exists. New: a parked craft and a pad count as marks (`Mourner.cs:301-320`), the pad in `RaidPoint`, and in `WorthOf` (`HiveWar.cs:89-106`) through a hook like `SkyWorth` (`SkyLesson.cs:38`) |
| **D** | **Follow them home** | The whole linked hive sees which way a plane came and left | Always flying the same way in | Only as good as what they saw | `FarStung` with the plane's way. It must never be told where the pad truly is |
| **E** | **Scatter and come on** | Every household, by itself. Those under the line run sideways off it, then close up again and go on | Bombing lines and fire on a crowd | The push loses its shape for a while | `BugsBeware` exists. New: written again as the plane's line is known, and the plane's own sight line |
| **F** | **Smoke over themselves** | **Glue bugs** | Guns and rockets that need to see. Not bombs on a marked line | Their own ranged bugs are blind too | Smoke throw exists. New: a throw on their own ground, and one test: is the spot inside a cloud, seen from above |
| **G** | **Under the trees** | Any household waiting or walking in daylight | Planes that look for their own targets | Slower (woods cost) | New rule, cheap: `PlanetLand.Wood(x, z) > 0.5` (`PlanetLand.cs:87`, `:145`) means a plane sees only what moves fast or is on fire. **Burn the wood and the cover is gone**, which says what we are without a word |
| **H** | **Down the hole** | A household within reach of an open bug hole or its burrow | Everything from the air | Out of the fight until it passes | Going through holes exists (`HiveDig.cs`). New: going in to wait |
| **I** | **Kill the man who points** | Whoever is nearest | Anything called in on a mark | Nothing | Works already: he stands in the open for 3 s |

**Recommended for this version: A, B, C, D, E, F, G, H.** (I) is already there.

**Looked at and left out, with the reason**
- **Heat and sound lures.** Our calls go where a man points, so there is nothing for a lure to fool. The honest version is G and E: planes on patrol look for the biggest crowd, so the bugs stop being one. If the owner wants a lure: a Flame bug lights dead wood away from the household at night, and planes on patrol go to the fire.
- **Spore clouds that choke engines.** That is the Duster's and the Haze's trick, and they are another people's. Glue does the same job with a bug that stands on the field already.
- **The Nail bug as a sky battery.** Designed, not built, and it plants claws on the ground. It is the right new body **if** the owner wants planes that stay high (see question 1). It would need its line in the register, a model and two animations.

### 2.1 Spitting up, in rules
- **When:** a plane within the Glue bug's sight, below the reach of its throw (46 m along the slope), coming towards it or over it. It rears, plants its back pair and throws where the plane will be. Aim: the same two-pass lead as `SkyLead` (`SkyGun.cs:86-90`).
- **Not a wall of fire.** Each Glue bug throws once as the plane comes on, then needs its 5 s. A household has about four, so one household is a risk and four households in one place is a bad place to fly.
- **On a hit:** the plane takes a *gummed* step, not a health bar of its own. One: it trails amber threads and is slower. Two: one engine coughs black, it drops what it carries and goes home. Three: it comes down. (first) numbers in `tactics.json` beside `censer`.
- **Cleaned off at the pad**, by the ground crew. That is a real cost without a new number on screen.
- **Where it lands when it misses:** it comes down again as ordinary glue on whoever is below. Ours or theirs.
- **Picture:** the grown pod that flies today (`RoundKind.PodResin`, `FxRounds.cs:74-90`). It already reads as the bugs'.

### 2.2 What the Hive learns
| Lesson (working name, shown name) | Taught by | Does | Data |
|---|---|---|---|
| **"up"**, *Spitting up* | Bugs killed from the air: a new `AirLost` count beside `FarLost` | Answer A, F over itself, and H when a hole is near | `hive.json` lessons: after "smoke", airLost 120, settle 180, points 60, growth 2 (first) |
| **"screen"**, *Holding the sky* | Planes it has met while it already knows "sky" | Answer B | after "sky", airLost 400, settle 240, points 80, growth 3 (first) |

- C and D come with "sky", which planes already feed. E, G and I need no lesson: any animal runs.
- **The first planes should do what they promise.** Nothing shoots up in the first raids; the answer comes after the Hive has bled. That is the arms race of `docs/design/ARMS_RACE.md:3`.
- A person playing the bugs picks lessons with points as now (`HiveLearn.cs:37`).

### 2.3 The computer Hive
One place for it: once a second in `FlightHive` (`MournerHive.cs:104-109`) and `StepHive`.
1. **Knows** only planes its linked bugs see: position, height, way. A new ring of 16 sky sightings, as `SkyFelt` (`SkyLesson.cs:30-34`).
2. **Pad unknown:** send a flight or a scout along the newest way a plane left by. **Pad known:** worth in `WorthOf` grows with bugs lost from the air (hook like `SkyWorth`).
3. **A push** that has lost bugs to planes lately waits for night or goes by the woods. Night is already when the Hive is bolder (`Night.cs:9`).
4. Raids still go round sky guns it knows (`SkyBend`).
5. `War/Commander.cs` (Ctrl+U) is not touched. The **computer playing the humans** does need to use planes: that is `HumanCalls.cs:22-49`, already calling bombing runs.

### 2.4 A person playing the bugs: fair warning
The rule: **anything a person can lose a household to from the air, they can see coming in time to move it.** A bug runs about 5 m/s; leaving a 20 m wide line takes 3-5 s. So at least **8 s** (first) between the warning and the first burst.

| What they get | When | Today |
|---|---|---|
| Orange smoke on the ground | From the marker's landing, 12 s before a bombing run | Built |
| The line and its arrow on the small and big map, "Fire from above" | The same moment (`CopyCalls` gives bugs the Coming and Landing stages, `Overhead.cs:465`) | Built (`Pic/Play/WarMap.Calls.cs:26-34`, `data/bug_names.json:146`) |
| The line on the ground itself, its arrow and the seconds left | The same moment | Built (`Pic/Play/CallMarks.cs:94-111`, in the bugs' words) |
| **A plane that flies without a call** (patrol, or a craft circling over a squad) | As soon as any linked bug or a Comb sees it: 1200 m by day, 40% at night unless lit (first) | **New.** An arrow at the edge of the screen and a mark on the map, with the way it flies |
| The plane's shadow crossing the ground | By day | New, see 3.2. The nicest warning there is |
| Who is under it | While the line stands | Households under the line get a thin orange edge on their sign only, no words |

- **Cut off from the hive means no warning.** A household gone wild runs when the bombs land. That is the link doing its job.
- **No warning sound is added.** (No new sounds unless the owner supplies them.)
- **What they do about it** (macro first): households run, smoke and spit by themselves. The person's clicks are the big ones: send a flight (right-click works today), right-click the airfield to raid it, put Glue bugs where the planes come in, order a household into a hole (right-click the hole).
- Words (bugs' own): "Fire from above" stays; new `doing.spitting` "Spitting up". Ours: "Bugs spit at aircraft" belongs in the patch notes, not on the screen.
- **Mirror:** the human player sees a plane's state on its own panel only. No warnings over the field.

### 2.5 Traps in the rules
- **`Flies()` is a role test** (`V033.cs:53`). If our planes become bodies and `Flies` says yes for them, our own Sky guns' bursts will hurt them: the burst goes to every flyer in its circle (`SkyGun.cs:150-167`) with no side test. Either add the side, or keep planes out of the body table.
- **Recommended: planes are their own small fixed list,** as calls, wrecks and crates are, not bodies. At most 16. A body carries stride, cover, morale, trenches and pushing, and every one of those places would need "not if it flies". A list of 16 costs the rules nothing and bug throwers only ask it when one is near.
- **Bombs must leave with the plane,** not be booked at the start (`Overhead.cs:285-300`), or shooting it down changes nothing.
- **Damage and killing credit:** bombs go by the name of the man who pointed (`c.By`). Keep that for calls; crew names for the rest.
- **Online:** planes need their own list on the wire. Protocol is 8 (`Pic/Net/Wire.cs:15`); one bump, and the lobby's build list with it.

---

## 3. The picture

### 3.1 Where the plane is on the screen
The camera looks down a narrow lens (18 degrees, `Pic/Scene/OrbitCamera.cs:36-41`), from 12 m across out to about four map halves. Its tilt follows the zoom: 33 degrees at 12 m, 45 at 100, 54 at 300, 63 at 1,000 (`Pic/Play/PlayCamera.cs:31-34`), and the player can tilt it by hand. From that geometry (16:9, flat ground, tilt not touched):

| Height of the plane | Narrowest view that still shows it straight over the point you look at | Tilted right down (75) |
|---|---|---|
| 25 m | 76 m | 37 m |
| 35 m | 102 m | 51 m |
| 45 m | 128 m | 66 m |
| **70 m (today's bombers)** | **191 m** | 102 m |

- A war opens at 220 m across (`PlayApp.cs:238`), where a 70 m plane over the middle is just inside the top edge. **At a fighting zoom of 60 to 150 m today's bombing craft pass off the top of the screen**: you see bombs arrive and no plane.
- Below a 61 m view the camera is lower than a 70 m plane, which can fly through the eye (a 25 m plane: below 25 m). Needed: a plane nearer than about 25 m to the eye, or behind it, is not drawn. Its shadow still is.
- **So: gun passes at 25 m, bombs let go at 45 m, climbing out after.** It puts the plane on the screen when it matters, and inside the reach of 2.1. Both reasons pull the same way.
- **Speed.** 90 m/s crosses a 100 m view in 1.1 s. Suggested 70 m/s on the pass (first): 1.4 s at 100 m, 4.3 s at 300 m. Faster away from the target is fine.
- First person reaches 70 km (`steer.json` farClamp) and looks up: **the belly is the side most often seen close.** Model it.

### 3.2 Shadow on the ground
| Fact | Where |
|---|---|
| The craft is in the list of shadow casters | `FxRounds.cs:44` |
| With ray tracing, the old shadow maps are not drawn, and rays only hit passes that are `IRayCaster` | `Pic/Render/FrameRenderer.cs:426-452` |
| `FxRounds` is **not** one (crowd, gore, places, boxes and meshes are) | `FxRounds.cs:164` |
| So **on the owner's card the craft, falling bombs, drops and falling ship sections cast no sun shadow.** On cards without rays they do | from the above |
| Beyond 150 m from where you look, sun rays test only things marked still | `shaders/rt.glsl:78`, `:95`; `RayScene.cs:21` |
| Sun rays reach 600 m | `RayScene.cs:20` |

**Fix:** the aircraft pass adds its craft to the ray scene each frame, marked `Static | Rigid` so the shadow also falls beyond 150 m. The scene tree is rebuilt every frame anyway; up to 16 more among up to 32,768. Use the far model for the ray shape.

- **The shadow is not under the plane.** At a 24 degree sun, 25 m up it lies 56 m away; 70 m up, 157 m. A lower plane's shadow runs beside it and meets it as it dives. That is the thing that tells the eye how high it is.
- Below 6.7 degrees of sun a 70 m plane's shadow is past the ray's reach; at 25 m it holds to 2.4. Nobody will miss it: it would be half a kilometre off.
- Without rays, the close map reaches 300 m toward the sun (700 in wide views, `ShadowCascades.cs:115`): the same plane loses its shadow under about 12 degrees in close views.
- **Night and dusk have no shadow to read.** Then the engine's glow and one light on the ground under it do the job.
- **No fake dark blob.** The owner's rule is to fix the cause, not cheat the picture.

### 3.3 What exists for each part, what is missing, and the speed risk
Frame time now, for scale: the last full table is from before v0.2 (`docs/PERFORMANCE_FIXES.md` section 1): a fight was about 16 ms of card time, smoke and blasts about 3 ms of it. Planes add to fights, so smoke and fire are where the risk is, not the planes.

| Part | Exists | Missing | Speed risk |
|---|---|---|---|
| **The plane** | `flight_craft.glb`, 9 x 6 x 4.4 m, 402 triangles near, 174 far. Two levels at most (`FxRounds.cs:203`) | A real model: about 28,000 / 8,000 / 1,000 triangles in three levels, as the Ox hull has 28,504 / 8,280 / 272; own maps; bay doors, flaps and fans as moving pieces; hurt and wreck models. Banking: `turnWas = turn` today (`:113`), so a roll would smear | **Low.** 16 planes are 450,000 triangles if all are near, which can't happen on one screen; a Bomber bug alone is 5,798 |
| **Drawing it** | `FxRounds`: any turn in the air, velocity for the smoothing, both light paths | Its own pass beside it (copy the idea, as `MountDraw` did), with more levels and pieces, and rays. The crowd can't do it: its bodies stand on the ground by yaw | Low: one draw per level and piece |
| **Cannon fire** | The sky round: a tracer streak with no model, along a true path, at the rules' own speed (`FxRounds.cs:76`); flash (`EffectsPart.cs:387-392`) | A round that flies **down** and kicks up a line of earth: a new `RoundKind`, the strike from `Hit`/small blast. Every third round a tracer | Low to middle. Streaks have 1,024 places (`planet.json:59`); the rules' list of things in the air has 2,048 (`BattleSim.cs:36`). 4 planes x 2 guns x 15 a second x 0.5 s is 60. The dust does cost: see next |
| **Dust** | Small puffs: 4,096 kept, 1,600 drawn (`FxParticles.cs:131`). The falling ship section throws dust by height (`SectionFall.cs`) | The same for a low plane, below 30 m, only near the camera as `VehicleKicks` (280 m, 40 a tick) | **Middle.** A long burst can push other puffs out. One budget shared with vehicles, not a second one |
| **Bombs falling** | `round_flight_bomb.glb` (1,104 triangles), falls and points along its way, let go ahead by its own speed | Leave from the plane's real place. 1 m long: 22 px at 100 m, 7 at 300. Good enough with the burst after it | None |
| **Bursts and fires** | 32 marched clouds at once (`FrameLighting.cs:184`); the least seen gives way. 256 fires in the rules, 96 in the picture | Nothing. But today's run already asks for 12 clouds and 12 fires of 40 s; two runs and a burning wreck fill the 32 | **The highest risk here.** Bombs of one stick share clouds: every third gets a marched cloud, the rest earth, sparks and haze. Same damage, same craters |
| **Smoke behind it** | Damaged vehicles smoke from a point (`EffectsPart.cs:263-274`), every half second, within 450 m: at 70 m/s that is a puff every 35 m, so dots | A ribbon: a small ring of the last places of each plane, laid by the card as `FxRoundTrails` lays an arc (`FxRounds.cs:306-326`). Healthy: a thin brown line of coal smoke that hangs. Gummed: black | Low as a ribbon. **High as puffs**: 200 puffs a plane |
| **White vapour trails** | None | Don't. They form high in cold air, not at 45 m. The dirty exhaust is true, and says what we are | - |
| **Engine light at night** | One warm light for a falling section (`EffectsPart.cs:517-521`) | The same for the plane nearest the view. One, never one each | Low |
| **Wreck** | Wrecks with their own models, black column for 60 s, smoke points (`CrowdVehicles.cs`, `EffectsPart.cs:275-285`) | An aircraft wreck model and a scar. **Trap:** `_wreckKind` has exactly 8 places and `WreckKind` has 8 values (`CrowdVehicles.cs:19`, `WarView.cs:261`): a ninth kind needs a ninth place, or it writes past the end while loading | Low |
| **Seen by whom** | The craft is drawn for everyone always | Ours: always. Bug player: only when a linked bug sees it, with the 2.4 ranges | None |

**What keeps the speed:** fixed lists, nothing made per frame, one light, clouds shared in a stick, dust in the vehicles' budget. Its report should give the card time of the aircraft pass, the ray build and "volumes" with two runs at once, taken from a run the owner plays (F12 shows them).

### 3.4 Readable at each zoom
Sizes for a 9 m plane on the owner's drawn width of 2,188 pixels (`PERFORMANCE_FIXES.md`, probeA).

| View across | Plane on screen | What carries it |
|---|---|---|
| **12 m** | 1,640 px long, rarely in view | The shadow sweeping over the men, dust, the earth line of the cannon, cases falling. If the plane is in view it is the hero shot: rivets, soot, the pilot's head behind glass |
| **30 to 60 m** | 660 to 330 px, only when low or far off in the view | Shadow first, plane second |
| **100 m** (a usual fighting view) | 197 px | The whole pass at 25 m; the plane on its way in and out at 45 m. Turn and bank show what it is about to do |
| **300 m** | 66 px | The best view of a bombing run. Outline from above must be unlike a Bomber bug's: ours short, blunt and thick; theirs 6 m of thin straight wing. One orange plate on top (`GAME_BIBLE.md` 8.7: "our own aircraft" is its reason) |
| **600 m** | 33 px | The line of smoke behind it and its tracers |
| **1,000 to 1,600 m** | 20 to 12 px | A sign. Squads' signs fade in over 300-480 m, trucks' over 420-700 (`Pic/Play/WarMarks.cs:54`): aircraft **600-900** (first), since they stay readable longer. The sign points the way it flies |
| **4,000 m** | 5 px | Sign and the map. The call's line and arrow |

- Signs show only for your own planes in hand or a call in flight, in line with "icons only when selected, nothing overlapping".
- From the top, the bank is what tells a turn. Let it roll up to 50 degrees before it turns. The current craft never rolls.

### 3.5 Shown, not said
Coal smoke that stays hanging over a green valley after the plane has gone. A line of pits across a garden of the bugs' that Builder bugs spend the evening filling (they do this today, `hive.json` masons heal). Bomber bugs carrying their dead home under the sky our planes use. None of it needs a word.

---

## 4. When a plane is shot down

### 4.1 What happens
1. **Hurt.** Smoke ribbon goes from brown to black; it drops what it carries where it is and turns for home. The player isn't asked.
2. **Lost.** Two ways down, by what broke, with its real speed and height and 8.83 m/s2:
   - **A wing or the crew gone:** it rolls and spirals, as the Bomber bug does (`Mourner.cs:162-172`).
   - **The engine gone, the pilot alive:** it glides about four metres for each metre of height (first) and aims for open ground. From 45 m that is about 180 m: often on our side of the line, sometimes in the middle of them.
   - **Never a vanish and never a mid-air burst,** unless its bombs are hit.
3. **It lands on something.** Today's `Crush` (`Overhead.cs:395-403`) hurts everything in a circle, ours too. A glide crushes a strip instead: men, bugs, wire, walls. It leaves a scar of shallow craters (`GroundCrater`).
4. **Its load.** Bombs still aboard go up in the fire: one `Blast` by their weight, after 4 to 12 s (first). A fair moment to run.
5. **Fire.** `LeaveFire` for 60 s (first), the black column for a minute, light at night that shows bugs to our guns (a fire lights its surroundings, `Night.cs:35`).
6. **Wreck.** `AddWreck` with the plane's iron share. Then today's rules go on: our labourers clear it, or **Biters strip it and carry the iron home** (`BattleSim.War.Strip.cs`). It is low cover for both (v0.3.9). A wreck in the bugs' ground feeds the bugs.

### 4.2 The crew
- **Crew of two** (pilot, gunner), named, from the colony's people; they count as dead or wounded like anyone else.
- **They ride it down. No ejecting, no chute.** The reason is practical: at 25 to 45 m a chute does not open. The drops from orbit have none either (`GAME_BIBLE.md` 8.35). Nothing needs to be said about what that shows.
- **Who lives:** as when a truck is destroyed: each takes 10 to 120% of his health (`Rides.cs:94`), less after a glide, all of it after a spiral (first).
- **Alive, they get out beside the wreck** (`OxBailOut`, `Tank.cs:197-201`) and are a two-man squad with rifles that holds by the wreck. That costs two bodies and one squad place.
- **Down:** they are wounded men on the one list. Medic teams go any distance (v0.3.9, `Rescue.cs:9-15`). Their call is the icon in use today. Macro: the medics go by themselves as for anyone; the player may send a squad.
- **The bugs want them.** Once the fight is over carriers take the wounded and the dead home (`HiveLearn.cs:107-110`), and our men carried home teach the Hive gas (`hive.json:15`). So a crew down in the open is a small race with a real price, and no new rule.
- **No mission, no timer, no marker on the screen.** A line in the Records: name, machine, where.
- **The Dray (pick-up craft, `GAME_BIBLE.md:246`)** would be the natural way to fetch them if a transport is in this version. Not needed for it to work.

### 4.3 A Bomber bug and a plane
When one flies into the other both take it: the bug dies, the plane takes one gummed-or-worse step. A crew that sees a screen goes round it once, then drops where it is or goes home, by temper. The computer Hive never sends flights chasing planes: 6 m/s can't.

---

## 5. What the rules must give the picture
A fixed list, copied as calls and wrecks are. Per plane: Id, kind, side, place, height, speed (three ways), heading, pitch, roll, what it is doing (parked, rolling, on the way, in the pass, climbing out, going home, hurt, falling, down), health share, gummed 0-3, parts gone, bay open, guns firing, load left, crew alive, seen by this viewer. Place and turn **at both ends of the tick**, as bodies have, so it is smooth between ticks.

New happenings: cannon round's strike, resin caught on a plane, resin missed, ground torn in a line, load going up. New bug pose: the Glue bug reared and throwing up (`censer` clips in `tools/blender/bugs`), by the family's rule: brace, wind up, stop for a moment, let go.

Register lines to write before anything is modelled (`GAME_BIBLE.md`, next free number 8.55): the reared Glue bug, the gummed plane, the aircraft wreck and its scar, the crew. The plane's own lines belong to the plane's track.

Icons: "Spitting up" and "Holding the sky" for the lessons, on the sheet in the same change.

## 6. Tracks this splits into (no order of size)
1. **Contract:** the plane list, the view fields, `WreckKind` and its ninth place, two lessons, wire. Plays as v0.3.9.
2. **Planes are real:** they move by the rules, bombs leave with them, they can be hurt and fall. (Plane's track.)
3. **Bugs' answers:** A, E, F, G, H, then B, C, D, and the two lessons.
4. **Bug player:** sightings, warning, orders, words.
5. **Picture:** the pass with rays, model, ribbon, cannon, dust, light, signs. Rounds, drops and falling ship sections get rays at the same time, since the fault is the same.
6. **Down:** fall, scar, fire, load, wreck, crew.
7. **Join:** the one crash check. Likely crashers: a plane lost while landing, while its squad of crew is full, with the wreck list full (256), and saving mid-fall.

## 7. Questions for the owner (default built if unanswered)
1. **How high do planes fly?** Default: low, in reach of the bugs (25 m guns, 45 m bombs). If some stay high, the bugs need a new throwing body, and we suggest the Nail bug.
2. **May Glue bugs bring a plane down alone, or only spoil its run?** Default: three hits bring it down.
3. **The crew ride it down, no chutes.** Default: yes.
4. **Can bugs hide from planes under trees?** Default: yes, and burning the wood takes it away.
5. **Our own bombs and cannon hurt our own men under them.** Default: yes, as every call does today.
6. **Does the bug player see a plane only when one of their bugs does?** Default: yes, at 1200 m by day.

## 8. Not checked
- Frame times (no run). The cost of two bombing runs and a wreck at once is a guess from the limits in 3.3.
- The view widths in 3.1 are sums from the camera code on flat ground, not seen on a screen.
- Squaring with the other v0310 files, for whoever joins them:
  - `10-what-we-have.md` section 7 counts a height as in view when it is **below the camera**. That is needed but not enough: the plane must also be **under the top edge of the screen**, which is the stricter test and the table in 3.1 here.
  - `10` offers a crewed craft as a vehicle **body**. 2.5 here prefers a small list of its own. Either works for the bugs; as a body, every "is it flying" test needs a side.
  - `DESIGN.md:582` (quoted in `12`) wants the answer to aircraft to exist **before** aircraft. Here the bugs run, scatter and hide from the first day; raids come with "sky" (as now) and spitting with "up", both learnt. If the owner wants spitting from the start, set the lesson's need to 0 in `hive.json`.
