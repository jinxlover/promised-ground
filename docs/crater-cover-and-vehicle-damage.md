# Winter Line: crater cover and vehicle damage

Written 2026-11-30. User: "plan for dyanamic cover within craters for infantry and wheels being blown off for trucks,
tracks falling off, variious injury states for vehicles, extensive vehicle health system with realistic part based
damage." A plan; nothing here is built. Details and numbers are the agent's proposals. Builds on the approved combat
model (design: "Hit rate, accuracy and damage"), the munition table (explosions) and "Vehicle mount, dismount".

## 1. Craters as living cover
- **Made by the battle.** The crater's size and shape come from the munition, fuze and ground (airbursts make none).
  Overlapping hits merge and deepen. The same changed ground is used for drawing, walking, bullets, fragments,
  ragdolls and cover.
- **Read from shape, not tagged spots.** For each threat direction the game tests which parts of a body would be
  hidden when lying, crouching or kneeling at points in the crater. Result: protected, partly protected, exposed.
  A shallow crater may hide only a prone man. Higher ground, rooftops or a close enemy can see into it.
- **Positions:** back (fully down), lip (peek and fire), side arcs. Capacity from real room, so soldiers do not
  stack. They shift around the bowl when the fire direction changes.
- **Behaviour:** new craters become candidates after they cool and the dust thins; under fire soldiers dash or crawl
  to the nearest worthwhile one, weighing the run's danger against what it gives; bound crater to crater; wounded
  crawl or are dragged into them; getting in and out takes time and animation (slide in, scramble out).
- **Limits:** poor against airbursts, steep falling mortar rounds landing inside, grenades, and fire from above.
  Burning, flooded or mine-suspect craters are avoided. No promise that a shell never hits the same hole twice.
- **Player view:** hovering shows where a squad will lie and how protected each man is from known threats.
- **Vehicles:** craters slow, tilt, bog or stop them according to size and type.

## 2. Vehicle damage, part by part
No single health bar. Each vehicle is a set of parts placed inside its real shape, each **intact, damaged,
disabled, destroyed or detached**.

| Group | Parts |
|---|---|
| Protection | armour or body panels by face (thickness, angle, material), windows, hatches, doors, ramp |
| Crew | each seat; crew use the soldier wound model |
| Mobility | engine, cooling, transmission, drive shafts, steering, each wheel and tyre, each track, sprockets, idlers, road wheels, suspension |
| Fuel and power | each fuel tank and line, battery, electrics |
| Fighting | turret ring, traverse and elevation drives, gun barrel, breech, loader, coaxial gun, sights |
| Awareness | optics, vision blocks, radio |
| Load | ammunition stowage by place, cargo, troops aboard |

**How damage happens**
- A hit is traced against the face struck: angle, thickness and the weapon decide ricochet, stop or penetration.
  A penetrating hit follows a path inside, with a spread of fragments behind the plate, damaging the parts and
  people it actually crosses. Small arms cannot harm armoured insides but can break glass, optics, tyres and soft
  bodies of trucks.
- Blast and fragments (from the munition table) damage exposed outside parts by distance and cover. Mines act from
  below, on the wheel or track that set them off.
- Fire spreads from part to part over time; crews and systems may put it out.

**Injury states and what they do** (combine freely)
- **Wheels and tyres:** puncture (slower, pulls to a side; run-flat types last a while); wheel blown off (the
  corner drops, drags and ploughs, steering suffers). A truck losing a key wheel stops or crawls; an eight-wheeled
  carrier keeps going with some lost, slower with each.
- **Tracks:** damaged (may throw when turning); broken or thrown (that side stops driving; if still moving, the
  vehicle slews toward it, then stops; the loose track unrolls and stays on the ground); sprocket or idler lost.
- **Engine and drive:** overheating, losing power, stalled, dead; transmission stuck in a gear or reverse only;
  steering jammed.
- **Turret and gun:** traverse slow or jammed, elevation stuck, barrel damaged, loader or breech out, sights blind.
- **Awareness:** cracked or lost optics, radio out (squad orders and shared sightings suffer).
- **Fire and explosion:** smoking, burning, fuel fire, ammunition cooking off, catastrophic explosion that can
  throw the turret, doors and debris. Not every penetration burns or explodes.
- **Crew:** shaken, wounded, dead; seats can be swapped; too few crew means slower or no driving or firing;
  crew may bail out and become soldiers.
- **Condition seen by the player:** operational, impaired, immobilised, firepower lost, abandoned, burning, wreck.

**Looking right**
- Detachable parts are separate pieces in the model with their own collision: wheels (can roll away), tracks,
  hatches, doors, side skirts, stowage, panels, turret. They land, stay, and block movement or bullets where real.
- Holes, scorching, broken glass, torn canvas, flat tyres, sagging corners, smoke colour and amount matching what
  is damaged, leaking fuel that can burn on the snow, sound changes per fault.
- Ragdolls and soldiers collide with the changed shape. Cover is recalculated: a missing wheel opens a gap,
  a burning vehicle is not safe cover.

**After the hit:** crew and field repair (a thrown track or changed wheel takes people, time and being out of fire),
recovery or towing later, abandonment and capture.

**Interface:** a small vehicle diagram showing each damaged part and why it cannot move or fire.

- **Nothing is just removed or made invisible** (the user, 2026-11-30: "if thats meant to be destroyed wheels we
  need a destroyed wheel well /hub model to replace destroyed wheels cant just make stuff invisible"). A destroyed
  or detached part is never just removed or hidden: a blown-off or destroyed wheel leaves a modelled wrecked wheel
  well/hub (broken hub, torn tyre remains); the same for tracks, hatches, panels and other parts (a modelled stump,
  mount or hole). The replacement models are built with Task 8b (truck, and the carrier's burnt state if it loses
  wheels).

## 2b. Vehicles are based on real counterparts

The user, 2026-11-30: "base vehicle models off of real life counterparts for logical sense but change minute details
for protections against stealing copyright".
- Each vehicle takes its size, proportions, wheel/track layout, steering, and where the engine, exhaust, driver,
  hatches, ramp and weapon sit from one real vehicle (public dimensions and layout only: no one's 3D models,
  textures, drawings or game assets are copied, nothing downloaded). It is not a scale replica.
- Small details are our own: panel lines, stowage, lights, hatch and sight shapes, markings. No real names, logos or
  unit insignia.
- The troop carrier: an 8x8 of the Stryker / LAV III family (done 2026-11-30, task-7-report.md). The tank: a 125 mm
  main battle tank of the T-72 family; its bursts come from the coaxial 7.62 mm machine gun (4:1 belt), the 125 mm
  round from the main gun (done 2026-11-30, tank-realism-report.md). The Task 8b supply truck is based on a real military truck. The D-Day landing craft and
  vehicles follow their 1944 counterparts.

## 3. How it stays honest and testable
- Parts, positions, armour and effects live in editable data per vehicle, with sources and uncertainty marked.
  Public information only; real armour and vulnerability figures are often unknown, so many values will be
  estimates chosen for believable outcomes. Realism settings stay separate from game balance.
- Seeded and repeatable. Automated cases: each part hit from set angles gives its states; losing wheel or track
  changes driving as described; small arms cannot damage protected insides; detached parts collide; crater
  protection changes correctly with threat direction, posture and height; many random trials for outcome spread.
- Debug view: shot paths, parts hit, crater protection by direction.
- The user judges how it looks and plays.

## 4. Build order (proposal)
| Step | What | When |
|---|---|---|
| A | Craters change the ground at impact (already stage 2, task 7) | stage 2 |
| B | Truck with separable wheels, doors, canvas, cargo and damaged and burnt states, **scripted** for the cook-off proof video | stage 2, task 8b |
| C | Cover reading from changing ground, crater positions and behaviour | stage 3, with cover and squads |
| D | Part data, states and effects on driving and weapons, without detailed penetration | stage 3 |
| E | Shot paths through armour and parts, fire spread, cook-off by damage | stage 3, after the combat model |
| F | Detaching tracks and wheels as physics objects with new driving behaviour | stage 3 |
| G | Repair, recovery, interface and tuning | stage 3 or later |

Main risks: driving that looks right with missing wheels or a thrown track; tracks as loose objects; cover that
updates fast enough with many craters and soldiers; unknown real-world values.
