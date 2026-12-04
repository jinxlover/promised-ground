# Winter Line: design for a winter trench vertical slice

Date: 2026-11-28. Status: approved by the user on 2026-11-28, with the look ranked above 60 fps. Stage 1 look approved 2026-11-29 ("look is good enough"); style anchor: artSTYLE_ANCHOR.png. Stage 2 not yet started. "Winter Line" is a working name (builder's call).

Lines marked **(call)** were decided by the agent, not the user. Change any of them.

## Intent
The user wants an example game, built on the BRUTAL C# framework, that looks like Defilade's winter trench
scenes: a small vertical slice with volumetric 3D explosions and smoke. For local use only.

## What the user asked for
- BRUTAL, winter trench, vertical slice.
- High quality custom Blender assets.
- Match Defilade's look 1:1, **including at extreme zoom**.
- An attack and defend Frontlines mode, as in Call to Arms: Gates of Hell.
- A **fully moving front** (chosen over fixed capture zones).

## Goals, non-goals, anti-goals
Goals, in order: (1) the look, (2) the explosions and smoke, (3) a playable attack/defend battle.

Not in the slice **(call)**: multiplayer, campaign, tunnels, buildings, player-dug trenches,
direct unit control, unit inventories, more than one map, more than two factions.
(Medics and rescue were moved into the slice on 2026-11-29: see "Soldier AI, matching Defilade's claims".)

Failure, even if it runs: it looks like placeholder art; explosions look like flat sprites or repeat obviously;
it falls apart when zoomed in; it is a pretty scene with no battle.

**Never:** copy Defilade's assets, textures, sounds, logo or name into the project. Reference images are for
looking at only. No publishing.

## Soldier AI, matching Defilade's claims (user, 2026-11-29: "try to do that as well")
Sources, read 2026-11-29. These are the developer's own claims; they have not been verified in play.
- Steam page: https://store.steampowered.com/app/5246700/Defilade/
- Developer's update post of 2026-10-22:
  https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/1847286114032316
- Developer's ModDB page: https://www.moddb.com/games/defilade

The grouping, order and what is left out are the agent's choices **(call)**. Built in stage 3 (battle). The body
movements these need are animation work that starts in stage 2.

1. **Cover from the real world.** Soldiers read cover from the actual geometry (trench walls and corners, craters,
   trees standing or felled, vehicles and wrecks, obstacles), not hand-placed spots. They go to it by themselves,
   lean or blind-fire round corners, fight from the trench wall, vault low cover.
2. **Squads.** Player-made squads on number keys; formations with an automatic choice for the ground; squads split
   into fire teams so one covers while the other moves; fight cover to cover to the ordered point; attack-move,
   secure-area, waypoints. The AI picks a suitable drill for the situation (react to contact, bound forward, flank,
   break contact, clear a trench).
3. **Staying alive.** Suppression and morale; dive, crawl and roll prone; dive away from incoming artillery; throw
   grenades back; close fights from the ground.
4. **Looking after each other.** Wounded state; self-bandage with a visible bandage; limp after a leg wound; buddies
   drag the wounded to cover; rope rescue from cover when a normal rescue fails; medic pairs carry stretchers, and
   if one is hit the other puts it down and drags; help each other up after a blast.
5. **Surrender.** Cut-off or overrun soldiers may give up and are taken to the rear; own captured men can be freed.
6. **AI commander.** Knows only what its own soldiers have seen; scouts, gathers and attacks together; pulls back
   when losing and tries another side; counters the player's force; remembers where it lost men.
7. **Bodies.** Physics falls and blast throws (BRUTAL has Jolt bindings).

Left out for now, because the slice lacks what they depend on: digging trenches, tunnels, FPV drones (artillery
stands in for the dive), buildings and rooftops, vehicle-riding teams, interrogation intel (the slice has no fog of
war for the player, so the intel would reveal nothing), and rebel-only tricks.

Consequences:
- The commander's "only what it has seen" needs sight and memory for the AI side even though the player's front
  map shows everything.
- Soldiers must be animated for each behaviour. Dragging, stretchers, rope and vaulting are the hardest, because
  two bodies or the world must line up. They come after cover, squads and suppression work.
- This makes stage 3 much bigger than the approved design: many more sessions and tokens. Order of building: 1, 2,
  3, 6, 4, 5, 7, each shown working before the next.
- How it is checked: behaviour tests without graphics for each item (for example: a wounded soldier in the open
  gets rescued when a rescuer has covered access), many AI against AI battles, and the user watching.

## Buildings, whenever they are added (user, 2026-11-29)
Every isometric building needs a **cutaway version**, shown when the camera zooms in on it, so soldiers inside
(at windows, in rooms) can be seen. So each building asset is made from the start with an intact version and a
cutaway version (roof and view-blocking walls or upper floors removed, interior modelled, window positions soldiers
can use). Defilade's screenshots show open-topped buildings with visible rooms. Buildings are still not in the
current winter trench slice.

## Reference
- Store page: https://store.steampowered.com/app/5246700/Defilade/
  - Screenshot 1: the winter trench with explosions. This is the main target.
  - Screenshot 3 and the first description clip: snow road, trench, hedgehogs, white smoke.
  - Third description clip: the closest zoom seen (soldiers by a building, burning wreck). This sets the quality
    bar for extreme zoom. The slice has no buildings.
  - Fifth description clip: the front map (red and blue territory, round pockets, a bar on top).
- Their disclosure says soldier models are human made, about 99% of animation is from real mocap, and most
  explosions and smoke are simulated in their own 3D particle tool, tuned against real footage.
- Not yet watched: the main trailer.

What is seen in the screenshots: high angled camera, long-lens look, low warm sun with long blue-grey shadows,
muted grade, plough furrows in snow, dark wet trench cuts, frosted bare trees, falling snow, depth of field when
close, small soldiers, white-orange blast cores with dirt streaks and lumpy lit brown-black smoke, thick white
smoke, curling pale missile trails.

## Honest limit on "1:1"
The target is as close as can be made, judged by the user. It cannot be promised. Explosions, snow, lighting and
trees have a good chance of getting close. Soldiers up close are the hardest part, then vehicles. The agent never
reports "matches 1:1"; it shows side-by-side sheets and the user decides.

## Approaches
1. **BRUTAL + true volumetric explosions (picked by the user).** Real 3D smoke that holds up as the camera moves.
   Most work; many blasts at once need tuning.
2. Godot. Quicker renderer, but does not use BRUTAL. Not picked.
3. BRUTAL + pre-rendered flat explosions. Cheap and can look real, but not truly 3D. Not picked.

For the front: Gates of Hell fixed zones with a front-style map (agent's pick: easier to balance), or a **fully
moving front (picked by the user)**.

## Constraints
- PC: Windows 10, RTX 3060 12 GB, .NET 10 SDK, Blender at `E:\Blender\4.2\blender.exe`. C: has about 47 GB free.
- BRUTAL has no renderer, editor or scene system. All of that is written here. Packages are on NuGet
  (`Ahwoo.Brutal.*`); repo https://github.com/ahwootech/BRUTAL (readme: free incl. commercial, asks credit).
- Handbook rules (`Desktop\AI STUFF\AAAGENTSLOOKHEREFIRST\AgentInstruction.md`): check `Desktop\AI STUFF\Tools`
  first; free kits before generating; clean any generated model in Blender; no paid generation; test invisibly and
  muted; ask before every download (file, source, size).

## Picture: how it is made **(call)**
- **Renderer:** Vulkan. Physically based materials, soft sun shadows, ambient occlusion, bloom, depth of field,
  colour grade, anti-aliasing.
- **Camera:** perspective with a narrow field of view. Pan, rotate, and smooth zoom from about 150 m across the
  screen to about 12 m.
- **Explosions and smoke:** simulate fire and smoke in Blender (Mantaflow), save as sequences of 3D volumes, and
  ray-march them in the game with sun self-shadowing, glow from the fire, shadows on the ground, and light cast
  on the surroundings. Several variants, randomly turned, scaled and timed so repeats are hard to spot. Added on
  top: dirt streaks, sparks, thrown clods and snow, missile trails, lingering drifting smoke, craters and scorch
  marks that stay.
- **Ground:** terrain with trenches cut in, snow with furrows, ruts and footprints, craters that dent it.
- **Assets:** built or cleaned in Blender, scripted where possible so they can be rebuilt. Two invented factions.
  Soldiers, 1 tank, 1 troop carrier, 1 burning wreck (scenery), rifles, machine gun, anti-tank launcher, trench
  walls, barbed wire, tank traps, sandbags, frosted trees and bushes, power poles, debris.
- **Textures and base meshes:** free CC0 sources first (for example Poly Haven), downloaded only after approval.
- **Animation:** free motion capture first (candidates: CMU mocap, or NVIDIA Kimodo run locally, which is a large
  download needing approval); hand fixes in Blender. Licences checked before use.
- **Sound:** simple original or CC0 gunfire, blasts and wind. Lower priority than the picture.

## The battle: Frontlines, attack and defend
From Gates of Hell (official devblog 153,
https://store.steampowered.com/news/app/400750/view/537714130212094028): the sides are unequal, the attacker has
more manpower and command points, the defender gets a preparation phase to place defences, it is one round against
a timer. Its fixed capture zones are replaced by the moving front.

The player picks attack or defend; the AI takes the other side. 1 player against AI **(call)**.

All rules and numbers below are **(call)** and will be tuned by playing.

- **Map:** one, about 400 x 250 m. Attacker rear edge on one side, defender HQ near the other. Two trench lines.
- **Preparation, 3 minutes (skippable):** defender places squads, machine guns, anti-tank teams, wire, mines,
  tank traps in own territory. Trenches come pre-built. Attacker buys the first wave and picks where it enters.
- **Battle, 25 minutes.** Manpower buys units over time; command points limit how many are alive. Attacker gets
  about 1.5 times the defender's.
- **Units:** rifle squad, machine gun team, anti-tank team, troop carrier, tank. Attacker also gets a limited
  artillery strike; defender gets a smaller one.
- **Orders:** select, move, attack-move, hold, take cover, smoke, grenade, artillery target.
- **Soldier AI:** moves in squads, finds cover and trenches, goes prone when suppressed, picks targets, throws
  grenades, retreats when broken. Both sides use it. A commander AI plays the other side.

### Moving front
- The map is a fine grid. Each cell is attacker, defender or empty ground.
- Living units press control into cells around them. A cell changes hands only when one side clearly outweighs
  the other there for a few seconds. Ground with nobody near keeps its owner, so the line does not flicker.
- **Supply:** a side's ground is supplied if it connects to its rear edge (attacker) or HQ (defender) through its
  own cells.
- **Pockets:** cut-off ground gets no reinforcements. Units inside lose ammo and morale over time and may
  surrender. Reconnecting restores them. A pocket with no units left flips to the enemy.
- New units arrive only through supplied ground, so retreating the line moves spawn points with it.
- **Attacker wins** by holding the defender HQ area, uncontested, for 60 seconds. **Defender wins** if the timer
  runs out first. Either side also loses if it has no units and cannot buy any.
- **Front map** (one key): tilted tactical view with red and blue territory, smooth front edges, pocket outlines,
  unit icons, and a top bar showing each side's share of ground. It shows what each side holds; no fog of war in
  the slice.

## Build order **(call)**
Each stage ends with something the user looks at. A stage does not start until the one before is approved.

1. **Look test.** One still-ish patch of the winter trench in BRUTAL: snow, trench, trees, one tank, a few
   soldiers, one looping explosion and one smoke cloud. Side-by-side sheets with the reference at three zoom
   levels: wide, medium, extreme. If it cannot get close enough, stop and say so before spending more. The
   approved frame is saved as `art\STYLE_ANCHOR.png`.
2. **Effects and life.** Full explosion set, trails, craters, soldier animation, moving vehicles, performance.
3. **Battle.** Units, orders, soldier AI, moving front, front map, commander AI, prep phase, win rules.
4. **Polish.** Balance, sound, final comparison sheets.

## How it gets checked
- Screenshots rendered without a visible window, compared side by side with the reference.
- Frame rate on this PC: target 60 fps at 1080p with 8 explosions on screen and about 120 soldiers.
- Front rules tested without graphics (pockets, supply, flipping, win and loss), plus many AI against AI battles
  to catch stalemates and one-sided results.
- Feel, fun and likeness are judged by the user; bot results are reported as bot results.
- The graphics card is shared with other work: check what is running before heavy simulations.

## Risks
- Extreme-zoom soldiers may stay clearly below the reference.
- Volume sequences use lots of memory and disk; resolution and variant count may have to drop.
- A fully moving front can stalemate or snowball; expect tuning.
- This is large: many sessions and a lot of tokens. Stage 1 is the cheap point to stop or change course.

## Settled after the reviewer's check
- **Speed against look (proposed, needs the user's word):** the look wins. 60 fps stays the target for the normal
  setting. If the two clash, add a lower setting before cutting the look. Comparison sheets state the setting and
  frame rate they were captured at, so nothing is approved at a speed that was never shown. **(call)**
- **If stage 1 is close at wide and medium zoom but close-up soldiers are not:** say so with the sheets; the user
  chooses whether to continue, limit the closest zoom, or stop. **(call)**
- **"Custom Blender assets":** made in Blender, or free base meshes heavily reworked there. CC0 first; free
  attribution licences are acceptable and credited. Nothing bought, and no ripped game assets. **(call)**
- **Judging likeness:** still sheets and short video clips from the running game, because motion, repetition and
  zoom changes matter. **(call)**
- **Disk:** simulation caches and source files go on E: (about 189 GB free), up to about 30 GB. Keep the project
  folder on C: under about 5 GB. **(call)**
- **Stage 1 size:** one focused pass and up to two rounds of fixes against the sheets, then stop and show the user
  where it stands. Build the renderer and asset steps to be reused, not thrown away. **(call)**

## Left to the builder
Code structure, libraries beyond BRUTAL, file formats, exact numbers, interface layout (original art).

## Saved for stage 3 (user, 2026-11-29: "save all that for stage 3")
Medic carry and evacuation work, both the movements and the behaviour, in this suggested order (agent's call):
1. Dragging a casualty: crouched backwards walk, medic's hands locked to the vest straps, ragdoll body pulled along.
2. Two-person stretcher: carriers in step, hands locked to the handles, casualty resting on it; if one carrier is
   hit, the other puts it down and drags.
3. Armoured ambulance with an opening rear door (same driving system as other vehicles), including loading. New.
4. Over-the-shoulder carry (kneel, lift, walk, lower); casualty posed to match, only limited ragdoll motion. New.
5. Picking someone up: matched two-person animation, with hand edits likely.
None of this is in stage 2. A fully loose ragdoll is not suitable for lifting or shoulder carries.

## Control scheme: modern RTS (user, 2026-11-30: "control scheme modern RTS")
The key choices are the agent's; keys must be rebindable in a plain settings file.

**Camera (stage 2, live window):** WASD or arrows and screen edge pan; middle-mouse drag grabs the ground and pans;
wheel zooms toward the cursor, smoothly; Q/E rotate, or Alt + middle drag; Home resets the view; pan speed scales
with zoom. Demo-only keys move off battle keys: F5 replay, F6 pause, `,` `.` slower and faster, F1-F3 view presets.

**Selecting (stage 3):** left click; drag a box; Shift adds or removes; double click selects all of that type on
screen; Ctrl+1..0 sets a group, Shift+number adds to it, number selects it, number twice jumps to it; selecting a
soldier selects the squad.

**Orders (stage 3):** right click is context aware (move, attack, enter cover or trench) with a cursor that says
which; right drag sets facing and spreads the formation, with a preview; Shift queues waypoints, drawn on the ground;
F then click attack-move; X stop; H hold position; C crouch; Z prone; G grenade; T smoke; R fall back; B build or
place defences in the preparation phase; V toggles hold fire; hovering over cover shows where soldiers will go.

**General (stage 3):** Space jumps to the latest alert; Tab or M opens the front map; P pauses, and orders can be
given while paused; Esc cancels the current order, then opens the menu; on-screen command card showing each key, with
tooltips; selection rings, health and suppression marks, minimap clicks move the camera or give orders.

## Vehicle mount, dismount and fighting from behind vehicles (user, 2026-11-30)
"For vehicles a mount/dismount system including intelligent dismounting away from direction of enemy fire with
vehicle as protection from small arms fire and peeking behind transport and firing like real life tactics".
Stage 3 (it needs orders, soldier AI and a transport that moves). Details below are the agent's proposal.

**Mount and dismount**
- Right-click a transport to mount; a dismount command and key; seats and capacity per vehicle; each seat has a
  door, hatch or ramp it uses. Soldiers queue and use doors one at a time; crew stay or leave separately.
- The squad can only use exits that exist on that vehicle and are not blocked by terrain or walls.

**Knowing where the fire comes from**
- Threat direction is built from incoming hits, near misses, seen muzzle flashes and sighted enemies, weighted
  towards the newest, with memory that fades. Only what the squad could know.
- **Dismount on the protected side:** pick exits and a gathering side that put the vehicle between soldiers and the
  main threat. With only a rear ramp, exit and swing to the safe side. If the only exit faces the fire, the driver
  turns the vehicle first, or the squad throws smoke, before dismounting.
- Threat unknown: dismount and cover all round. Two threat directions: use the corner that shields from both, or
  say the vehicle is not safe cover and move to other cover.
- Under threat the transport may halt side-on or angled to give more cover, and hull-down behind ground.

**The vehicle as cover**
- It blocks **small-arms fire** where the real geometry blocks it: heavier cover at the engine and wheels or tracks,
  gaps underneath and through windows. It is not protection from anti-tank weapons or heavier guns; if such a threat
  is known, soldiers do not bunch against it, and spread to other cover.
- Positions along the safe side: both ends, wheel or engine positions, over the hood or deck, kneeling or prone to
  see underneath. Numbers per position are limited so they do not stack inside each other.
- **Peek and fire:** lean out from an end (left and right versions), rise over the deck, fire from low underneath;
  duck back, reload behind it; suppression applies. One covers each end and the rear.

**Moving with it**
- "Advance with vehicle": soldiers walk on the protected side, keeping pace, leaving room for tracks and a reverse;
  they warn and step clear when it reverses or turns; they switch sides when the threat moves.
- If it is hit, burns or speeds off: leave it, move to other cover; crew bail out and become soldiers.
- Remount when ordered, the rest covering while others board.

**Needs:** troop carrier with doors, ramp and hatches (stage 2 builds the vehicle only), cover reading on moving
objects, threat memory, and the animations in the catalogue (section 14, plus the cover peeks in section 4).
**Checks:** automated cases (fire from each side leads to exit and positions on the other; ramp-only vehicle; two
threats; vehicle moves or burns), then the user watching.

## Ragdolls with vehicles and buildings (user, 2026-11-30)
"ragdolls are good just make sure they appropriatley e interact with vehicles and buildings going forward".
Requirement for every vehicle and building from now on. Methods below are the agent's proposal.
- Every vehicle and building asset ships with **simple collision shapes** (hull, tracks or wheels, deck, turret,
  ramp and doors; walls, floors, roof, stairs, window and door openings) that ragdolls and dropped rifles hit.
- Bodies fall against, onto and over them: slump on a hull or against a wall, lie on a deck, roof or stairs, hang or
  drop at a ledge or window sill, pass through real openings only. No sinking in or passing through.
- Moving vehicles: a body resting on one rides with it or slides off; a vehicle that drives into a body shoves it
  instead of passing through; opening ramps and doors push bodies aside.
- Buildings: collision follows the **intact** building even while the cutaway view is shown; when parts are
  destroyed, their collision goes too and bodies there fall.
- A body that would start inside geometry (shot while touching a wall or boarding) must not be flung out.
- Acceptance: test cases for each (against hull, on deck, moving vehicle, wall, window, stairs, roof edge), plus a
  clip the user judges.

## Final proof before the project is done (user, 2026-11-30)
"We want to see a supply truck hit with a rocket and a subsequent cookoff looking correct before we consider this
project done btw, thats a final video clip to \"prove\" just do the work to get us tehre by that time."
**The project is not done until the user accepts this clip**, whichever stage it is then in. "Looking correct" is
judged by the user. It must be captured from the running game, not made in Blender or edited together.

## Final performance test: D-Day, storming Normandy (user, 2026-11-30)
"The final performance test should be an in engine game scene of D-day storming the beaches of normandy. With that
saved as a test scenario as well." It runs the invasion, including storming and capturing the beach "for now".
It is a saved, repeatable scenario in the game and the scene the 60 fps gate is measured on, after everything else
is combined. Details, the agent's reading of "for now" and the list of new work are in the stage 2 plan.

## Hit rate, accuracy and damage (approved by the user, 2026-11-30: "sure")
Stage 3. Question: "what solution for calculatin soldier hit rate/accuracy and damage will we go with to provide
the most accurate simulation for this?" Approved proposal:
- **Every projectile is simulated**; no fixed hit percentage. The shooter aims at what they perceive (range and lead
  errors). Dispersion comes from weapon plus soldier state: stance, support, skill, movement, fatigue, cold, injury,
  suppression, aiming time, visibility; recoil in automatic fire.
- **Flight:** travel time, drop, drag, wind; traced against ground, walls, vehicles and bodies. Material, angle and
  speed decide stop, pass-through with less energy, or ricochet. Cover is its real shape and material. Near misses
  suppress and reveal the fire's direction.
- **Damage:** hit zones follow the animated skeleton; armour covers only its real areas against its rated threats;
  wounds from location, energy and seeded chance become states (bleeding, aim penalty, limp, unconscious, dead), not
  hit points. Bandages and medics treat some. Incapacitated or dead: ragdoll.
- **Explosions:** blast pressure and fragments separately; cover, distance, posture and munition (the same table as
  the effects) matter; fire, collapse and being thrown injure separately.
- **Honesty and checks:** public sources with uncertainty marked in editable data files; range accuracy is not
  combat accuracy; thousands of automated trials for dispersion, flight, penetration and outcomes; seeded and
  repeatable; debug view of paths, impacts and wounds. No tissue-level simulation. Realism settings stay separate
  from game-balance settings. Behaviour, stress and injury are the hardest parts to validate.

## Tracers (user, 2026-11-30: "make sure the proper number of tracer rounds exist in combat not overly but not none")
- A tracer is a real round in the weapon's **ammunition loading pattern**, not a random effect: each weapon's data
  says which rounds in a belt or magazine are tracers, so the number seen follows from who fires what.
- Research real loadings per weapon type before setting them. Starting points to verify: belt-fed machine guns
  commonly mix about one tracer in every five rounds; riflemen mostly load few or none, apart from uses such as
  marking targets for others or signalling a nearly empty magazine; autocannon rounds follow their own types. Allow
  faction differences.
- Look: only tracer rounds streak; they fly the simulated path (drop, ricochets), light up after leaving the muzzle,
  burn out with range, differ in colour by ammunition type, and are fainter in bright daylight over snow than at
  dusk. Other rounds show only flash, impact and sound.
- Tracers reveal the shooter's position to the enemy (threat direction).
- Checks: count tracers against rounds fired per weapon in a test battle; the user judges the look.

## Attack orders and self-preservation (user, 2026-11-30)
"troops ordered to attack another unit intelligentally do so, if they have no equipment to effectively engage they
simply set up eyes on target and watch it, reporting to other teammates and requesting for proper supplies, fire
mission or units to assist so intelligent units that listen to your guidance but value their lives".
Stage 3. The details below are the agent's proposal.

**An attack order states intent** ("deal with that target"), and the squad chooses how.
1. **Assess, using only what it knows:** what the target seems to be (with uncertainty), whether anything the squad
   carries can hurt it from a reachable angle and range (same weapon, armour and parts data as the combat model),
   ammunition left, strength, wounded, cover on the way, other threats, friends nearby.
2. **Choose:**
   - **Can hurt it, acceptable risk:** attack properly: find a position, suppress with some while others flank, hit
     weak faces, use cover, break off if it turns bad.
   - **Can hurt it only from elsewhere:** move to flank, rear or high ground first, or wait for a better moment.
   - **Can only partly help:** damage what is reachable (optics, tyres, tracks, infantry with it) or pin it, only if
     it does not give them away for little gain.
   - **Cannot hurt it:** do not attack. Move to a **hidden observation position** with a way out, hold fire, keep
     eyes on it, report, and request what is needed. Relocate if spotted; fall back if it closes in.
3. **Report to teammates:** type, position, heading, strength, state, last-seen time. Reports travel by voice nearby
   or by radio with a short delay; no radio means a runner or nothing. Other units and the AI commander know only
   what has reached them; contacts fade and show as old.
4. **Request:** anti-tank team or weapon, ammunition or a supply drop, artillery or mortar fire mission (with
   friendly-distance check and adjustment from what the observer sees), vehicle or infantry support, medics. The
   player sees the request with the squad's reason and can **approve, send something, or refuse** in one click; an
   option lets squads call some support themselves within set limits. When help arrives, the observers guide it and
   attack together.

**They value their lives:** each choice weighs expected effect against expected loss; morale, suppression, losses,
experience and isolation change how much risk they take. They will not walk into the open for no effect.

**They listen to you:** orders set the goal, area, urgency and stance, which shift how much risk is accepted:
cautious, normal, or **press the attack**. A separate forced order makes them try anyway after warning that they
expect it to fail; badly broken troops may still hold back. Hold fire and observe-only are orders too.

**They say why:** a short line and icon on the squad ("can't penetrate it: watching, need anti-tank"), and a marker
for the observed target, so the behaviour never looks like ignoring the order.

**Checks:** automated cases (rifle squad ordered at a tank observes and requests; same squad with anti-tank
attacks from a sensible angle; flank-only weapon moves first; no radio delays sharing; forced order overrides;
support request approve and refuse; friendly-fire distance on fire missions), then the user playing.

## Smart movement and cover (user, 2026-11-30)
"this kind of "smart" behavior should factor in with move orders and taking cover as well look to how call to arms
does it, defilade is saying they will do it etc and see if you cant do more or the same". Stage 3. Extends "Attack
orders and self-preservation": every order is intent, carried out with self-preservation, and soldiers say why.

**Reference (researched 2026-11-30; weak sources: player forum posts, a third-party copy of the manual, no official
AI notes; may be outdated)**
- Call to Arms: Gates of Hell: players describe stance settings (hold position by default, free movement) and fire
  modes (fire at will, return fire, hold fire); cover shown on hovering over terrain; right-drag to spread a squad
  into positions facing a chosen way; double right-click sprint that ignores threats. Complaints: pathfinding, some
  soldiers lagging stuck in cover while the squad moves, poor cover chosen (low sandbags leaving torso exposed),
  move orders stopping soldiers from shooting back or waypoints breaking under fire, units not watching their arcs.
  Replies say cover use works reasonably, especially in free movement.
  https://steamcommunity.com/app/400750/discussions/0/3117046824729497062/
  https://www.scribd.com/document/786289864/CtA-GoH-Game-manual-1-0
- Defilade (developer's claims, unverified): almost any object, vehicle or tree as cover; squads fight cover to cover
  to the ordered point; fire teams cover each other; formations chosen for the ground; waypoints.

**Match** (what both describe): cover from real objects with a preview; drag to set facing and spread; move, attack
move, sprint, secure area, waypoints; fire modes; stance choice; fire teams bounding.

**Aim to do better** (the agent's goals, aimed at the complaints above; not a promise until tested):
- **Routes weigh danger,** not only distance: known fields of fire, cover along the way, open crossings, obstacles,
  vehicles. Known lanes are avoided or crossed with smoke and covering fire. A preview shows the route and its risky
  stretches before confirming.
- **Move styles:** cautious (cover to cover, one team always covering), normal, rush, and force sprint (ignores
  threats, only when ordered, with a warning). Quiet, hold-fire movement stays hidden.
- **Contact on the way:** return fire, get to cover, report; then continue, wait or ask, according to the order and
  how bad it is. The order and waypoints are kept and resumed. No soldier is silently left behind: stragglers
  rejoin, or the squad says why (pinned, wounded, path blocked) and covers or helps.
- **Cover that protects:** scored by how much of the body it hides from known threats in the posture used, its
  material, firing ability from it, escape route and crowding; re-scored as threats, damage, craters and vehicles
  change. If nothing is good, say so, go prone, use smoke or fall back.
- **Arcs:** positions are shared out so the squad watches all threatened directions.
- **Respect the player:** an exact spot chosen by the player is used (with a warning if exposed); small automatic
  adjustments stay within a visible radius; hold position means hold.
- **Pathfinding** that handles trenches, craters, doors and moving vehicles, with stuck detection and recovery.

**Checks:** automated scenarios (machine gun covering the direct route leads to a covered one or smoke; contact
mid-move then resume; no straggler without a reason; chosen cover hides more than the alternatives; blocked path;
force sprint obeys), measured over many runs, and side-by-side judgement by the user. Comparisons with either game
are only claimed for behaviour actually tested here.

## What "done" means, and the factions (user, 2026-11-30)
"Done is considered done with full scale axis forces vs full scale allied forces, start with 1 faction each USA and
Germany (best because those assets will be used in d day scene) stay period accurate game will feature multiple
periods, wars, factions when fully finished but for now we zoom in."
- **Done:** a full-scale Axis force against a full-scale Allied force, starting with **Germany** and the **USA**,
  period accurate. With D-Day this means 1944. The cook-off clip is still required as well.
- **Later (not now):** more periods, wars and factions. So factions, units, weapons, vehicles, uniforms and sounds
  are data that can be added, not hard-coded.
- **The agent's reading (change if wrong):** "full scale" is each side's whole fighting force for that period
  (infantry and support weapons, mortars and artillery, anti-tank, tanks, half-tracks, trucks, and the air or naval
  support the battles used), listed in `docs/ww2-roster-1944.md` with what is built first. The present-day soldiers,
  weapons and vehicles are placeholders to be replaced. The winter battlefield can stay as a winter 1944 map.
  Effects, ground, ragdoll, vehicle and sound systems carry over.
- Own models based on the real equipment with small details changed; no swastikas, SS runes or other hate symbols,
  even for accuracy (military crosses and unit-neutral markings only).
