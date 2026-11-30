# Winter Line: military tactics for the stage 3 AI

Written 2026-11-30 at the user's request: "Read this guys transcripts to understand military tactic implementation
... and then add it into the game AI" (channel: https://www.youtube.com/@EuroDefenceYT, "Euro Defence").
A design document. No game code exists for any of this yet. Everything here is the agent's proposal **(call)**
unless it quotes the user, and builds on `2026-11-28-winterline-design.md` ("the design"),
`animation-catalogue.md` ("the catalogue") and `crater-cover-and-vehicle-damage.md` ("the crater plan").

**Scope update (user, via the coordinator, 2026-11-30):** the first factions are **1944 USA and Germany, period
accurate**; other periods and wars come later. So every behaviour below is tagged:
- **[1944]** works in 1944 as written, and a transcript ties it to WWII or earlier.
- **[1944-adapt]** usable in 1944 after a change, which is stated. Where the channel's example is modern, the 1944
  version is the agent's adaptation and is **not** claimed as 1944 practice; check a period source before calling
  it period accurate.
- **[modern]** depends on modern kit (drones, jamming, thermal sights, guided missiles). Kept for later periods.

## How much to trust this
- It is **one commercial channel's analysis**, made as short animated explainers (6 to 9 minutes each), with
  sponsor segments. It is not doctrine and gives no sources on screen in the transcripts. The channel's own
  numbers (for example "about 3 to 1" for attackers) are its claims.
- Most videos are framed around **current wars** (drones in nearly every one). Only one video is about 1944
  directly ("How D-Day Was Actually Defended"). A few mention older history in passing (Napoleon, Blitzkrieg,
  the Winter War and Continuation War, Barbarossa, the Battle of the Atlantic).
- Confidence notes per principle: **high** = repeated in several videos and simple, common-sense; **medium** = said
  clearly in one or two videos; **low** = a single remark or a modern-only claim.
- The channel's creator says (in the night, city and D-Day videos) that he is making his own **top-down tactical
  game** with infantry and armour, "still very early". It is not something Winter Line could use; noted only
  because the handbook asks agents to flag similar projects.

## Videos read (all 16 on the channel's Videos tab on 2026-11-30)
Read through YouTube's own "Show transcript" panel in the built-in browser (auto-generated captions, so some words
are misheard, such as "enalade" for enfilade). Video muted and paused; no sign-in, nothing downloaded, no popups
seen. Sponsor segments ignored.

| # | Title | URL | Used for |
|---|---|---|---|
| V1 | How Trench Assaults Actually Work | https://www.youtube.com/watch?v=zFcpLqhB0EQ | trench assault, breach, foothold |
| V2 | How an Infantry Squad Actually Works | https://www.youtube.com/watch?v=KEHf-l5u3qs | squad roles |
| V3 | How Armoured Warfare Actually Works | https://www.youtube.com/watch?v=fG73tjmYSaU | tank-infantry, bounding overwatch |
| V4 | How to Actually Defend Any Terrain | https://www.youtube.com/watch?v=abH4q5jMW3k | terrain, open ground, beach, choke points |
| V5 | How to Actually Defend When Outnumbered | https://www.youtube.com/watch?v=0SBBCOAjvlM | depth, enfilade, obstacles, defence phases |
| V6 | How to Actually Attack When Outnumbered | https://www.youtube.com/watch?v=XCiAGx-0XcQ | concentration, tempo, commander |
| V7 | How Ambushes Actually Work | https://www.youtube.com/watch?v=DdY8mHuuQug | kill zone, fire discipline, reacting |
| V8 | How Encirclement Actually Works | https://www.youtube.com/watch?v=ZqT6KyjIHAA | pockets, roadblocks, two-way perimeter |
| V9 | How to Actually Counter Drones | https://www.youtube.com/watch?v=zYZEOp9YiGc | dispersion, signatures, alternate positions |
| V10 | How to Actually Fight at Night | https://www.youtube.com/watch?v=XAjz7boqj14 | light, flash, silhouette, night |
| V11 | How Urban Combat Actually Works | https://www.youtube.com/watch?v=EXazyHHmpno | cover vs concealment, pairs, rooms |
| V12 | How Military Vehicles Actually Work | https://www.youtube.com/watch?v=Ap_c9BEfwss | vehicle roles, recon, engineers |
| V13 | How D-Day Was Actually Defended | https://www.youtube.com/watch?v=Vbr9Ld0Y-wc | **1944**: beach, exits, bunkers |
| V14 | How to Actually Defend a City | https://www.youtube.com/watch?v=a5uZZ6gSSoU | positions, kill zones, tanks in defence |
| V15 | How Military Logistics Actually Works | https://www.youtube.com/watch?v=KFHXdPzYnZY | supply, consumption |
| V16 | How Guerrilla Warfare Actually Works | https://www.youtube.com/watch?v=Ag3jmzRJ-6k | rally points, initiative, exits |

Not read: the channel's Shorts and community posts (not checked), video descriptions and comments (deliberately
skipped), and the paid guides the videos advertise. No video could not be read. The channel has **no video about
winter warfare, mortars or artillery on their own, medics on their own, or withdrawal on its own**; those topics
appear only inside the videos above.

## How the AI is organised (so the behaviours have somewhere to live)
Three levels, all using the same rule from the design: each knows **only what has reached it** (own sight, voice,
radio with delay, runner).
- **Soldier:** stance, cover, aim, suppression state (alert, pressed, pinned, panicking), wounds, self-preservation.
- **Squad (or crew, or vehicle):** roles, fire teams, drills, threat memory, reports and requests.
- **Commander (one per side):** a picture of contacts (with age), the front grid, supply, reserves; plans attacks
  and defences and hands squads intent ("take that trench section", "hold here, counterattack there").

Shared systems several behaviours need, named once here:
- **S1 threat memory** (design: "knowing where the fire comes from").
- **S2 cover reading** with protection by direction and material (design, crater plan; catalogue system 3).
- **S3 danger map:** per grid cell, known fields of fire, registered fire, recent impacts, obstacles (design:
  "routes weigh danger").
- **S4 signature:** how visible a soldier or vehicle is: moving, firing (flash, tracer), silhouette, noise, group
  size.
- **S5 reports and requests** (design: "report to teammates", "request").
- **S6 role tags** on soldiers and squads (rifleman, MG, leader, radio, medic, AT, marksman, grenadier).

Each behaviour below lists: **source** (videos) and **confidence**, **period tag**, **trigger**, **perceives**,
**decides**, **does**, **limits**, **test**, **needs** (systems, catalogue sections).

---

## A. Fire and movement

### A1. Suppress, then move (the base drill)
- **Source:** V2 (machine gunner's job is to keep a position from being used so riflemen can cross; it makes
  movement possible, not safe), V11 (move in pairs, one covers while the other moves; never both at once), V3
  (bounding overwatch between vehicle groups), V7 (break contact in small groups covering each other).
  **Confidence: high.**
- **Period: [1944-adapt].** The idea is timeless, but the channel's examples are modern (73 Easting, Fallujah,
  current squads). Period squad structure and drill names (US rifle squad around the BAR, German squad around the
  MG 42) must come from a period source; the AI should use roles, not modern drill names.
- **Trigger:** a squad must cross ground that a known or suspected enemy can see (S3 says the route is dangerous),
  or it is in contact and ordered to move.
- **Perceives:** known enemy positions and their age; which of its own men can see each; cover along the route.
- **Decides:** split into a base-of-fire team (MG and some riflemen) and a moving team; the moving team's next
  cover point is **chosen before it leaves** (V11); bound length is cover to cover, short rushes, never a long
  straight sprint in the open.
- **Does:** base team fires at the enemy position (aimed at the position, not only at seen men), moving team rushes;
  swap. Shout and signal at each swap.
- **Limits:** if no member can see the enemy, the base team fires only at a confirmed position, or not at all (no
  blind ammunition waste). If ammunition is low, shorter bursts and fewer bounds. Never both teams moving while in
  contact unless ordered to rush.
- **Test:** headless: enemy MG at 200 m, squad crosses 150 m with three cover points: at every moment at least one
  team is stationary and firing; time exposed per man is lower than a straight run; no man moves without a chosen
  next point.
- **Needs:** S1, S2, S3, S6; catalogue 2 (start, stop, sprint), 3 (combat drop), 4 (bound cover to cover), 12
  (hand signals, shout), 5 (fire bursts).

### A2. The machine gun's job is ground, and firing gives it away
- **Source:** V2 (the gun controls space but its noise and flash make it easy to find), V5 and V13 (guns sited to
  fire across the front of other positions), V9 and V14 (have more than one position; shift before you are fixed),
  V10 (flash and tracers show where fire comes from). **Confidence: high.**
- **Period: [1944]** for siting along the front: V13 says German guns at Normandy were often angled to fire along
  the beach and supported each other. Moving between prepared positions is **[1944-adapt]**: the channel ties it to
  drones and modern city fighting; in 1944 the threat that finds the gun is enemy observation, mortars and
  artillery.
- **Trigger:** MG team ordered to support, defend or set up.
- **Perceives:** danger map, likely enemy routes, own exposure (S4 rises with every burst and with tracers, which
  the design already says reveal the shooter).
- **Decides:** fire along the enemy's line of movement where possible; pick a main and an alternate position
  covering roughly the same ground, with a covered route between; move after a set amount of firing or when
  incoming fire or indirect fire lands close.
- **Does:** sustained fire on movement and firing points; stops when the target is gone to go quiet; moves to the
  alternate when "fixed".
- **Limits:** relocation takes time (pack, carry, set up), so it is not free; a hold-position order keeps it in
  place with a warning shown.
- **Test:** after N bursts from one place with enemy mortars available, the AI MG survives longer when relocation is
  on than off over many seeded runs; its fire crosses friendly frontages rather than straight ahead.
- **Needs:** S3, S4, tracer data (design); catalogue 13 (MG team set up, carry, change belt).

### A3. Spread out; never bunch, even in good cover
- **Source:** V4 (crowding a room, trench or bunker makes one target), V3 (spacing collapses at bridges, gaps and
  wrecks), V1 (a queue at the breach), V9, V10, V11, V14. **Confidence: high.**
- **Period: [1944]** in principle: the threats named include machine gun bursts and artillery, not only drones
  (V4: if attackers crowd, "a simple burst" does the job). The modern drone reasons are not used for 1944.
- **Trigger:** always on; strongest at choke points (wire gaps, doors, trench entries, vehicle exits).
- **Perceives:** friends within a radius; known indirect fire and MG lanes.
- **Decides:** minimum spacing by threat (wider under known artillery); at a choke point, wait in spaced cover and
  go through one by one rather than stacking in the open.
- **Does:** spacing in formations; crater and cover capacity limits (crater plan already caps capacity by room).
- **Limits:** trench and building spaces force closeness; then limit how many enter one bay or room.
- **Test:** an artillery round on a squad crossing a wire gap: average casualties with the rule on are lower than
  with it off; no more than K men inside a set radius at the gap.
- **Needs:** S2, S3; catalogue 2 (wait in a queue).

### A4. Cover against concealment
- **Source:** V11 (stone and concrete stop rounds; wood and cars do not), V14 (a hedge hides you but does not stop
  rounds; stay back from the window, use a smaller opening), V11 (do not hug walls: rounds throw fragments off the
  surface). **Confidence: medium-high.**
- **Period: [1944]** as physics; the game already simulates material and penetration (design: "Hit rate, accuracy
  and damage"). Not tied to a period by the channel.
- **Trigger:** choosing a position (S2 cover scoring).
- **Perceives:** material and thickness of what is between soldier and known threats.
- **Decides:** concealment counts only for not being seen (lowers S4); protection counts only for material that
  stops the threat's weapon. Inside buildings (later), fire from back in the room. Prefer a step off a hard wall
  over touching it when not firing over it.
- **Test:** cover scoring ranks a stone wall above a hedge of the same height against rifle fire, and the hedge
  above open ground only for being seen.
- **Needs:** S2 with material data; catalogue 4 and 7.

---

## B. Defence (the defender's preparation phase and AI defence)

### B1. Defence in depth, economy of force, reserve that counterattacks
- **Source:** V5 (trade space for time; several lines; forward elements detect and delay and report; main power
  back; a fresh reserve counterattacks when the attacker is disorganised and low on ammunition; planned withdrawal
  is not defeat), V4 (one line breaks), V14 (withdraw from a building before you are trapped). **Confidence: high.**
- **Period: [1944-adapt].** The channel presents it as modern doctrine; V13 says German coastal troops slowed the
  landing but the concentrated counterattack never came. The two-trench map in the design fits this.
- **Trigger:** defender AI commander's preparation phase and battle.
- **Perceives:** map lines, approaches, own strength, attacker contacts.
- **Decides:** a thin forward screen (observers and a few squads) that reports and falls back; the main body on the
  second line or in covered positions; a reserve (squad plus any vehicle) placed centrally with covered routes;
  counterattack when an attacked section has been entered and the attackers there have taken losses or have
  stopped to reorganise.
- **Does:** forward units withdraw on a planned route when pressed (not wiped out in place); reserve moves to block
  or retake.
- **Limits:** the reserve cannot be committed twice; pockets in the design's moving front stop supply, so a
  withdrawal must be ordered before the route is cut.
- **Test:** many AI vs AI battles: defender with depth and a reserve holds longer than a single-line defender of
  the same size; the reserve is committed after (not before) the attacker enters a section.
- **Needs:** commander AI, front grid and supply (design), S5.

### B2. Interlocking fire across the front (enfilade)
- **Source:** V5 (machine guns sited at an angle across the front of neighbouring positions), V7 (fire along the
  length of the kill zone), V13 (German beach positions fired along the beach and covered each other's dead
  ground), V4 (a position firing along the beach reaches ground that looks safe from the front).
  **Confidence: high. Period: [1944]** (V13).
- **Trigger:** placing MGs in preparation; re-siting during battle.
- **Perceives:** terrain, trench geometry, approaches.
- **Decides:** score each MG spot by how long and how much of each likely approach it sweeps from the side, and
  whether its arc covers the dead ground in front of another position.
- **Does:** automatic MG siting for AI defenders; a hint overlay for a player defender (shows arcs and gaps).
- **Test:** the auto-placer covers more of each approach length than straight-ahead placement; no approach left
  without any MG arc.
- **Needs:** line-of-sight sampling over the map; S3.

### B3. Obstacles to channel, fire waiting where they channel to
- **Source:** V5 (wire slows infantry, ditches and obstacles steer vehicles; "canalize"), V13 (wire, mines and
  obstacles on the beach slowed troops for the guns; exits prepared with wire, mines, MGs and AT weapons; mortars
  and artillery covering likely gathering spots), V4 (choke points, exits off the beach), V10 (obstacles found at
  the last moment stop attackers where you want). **Confidence: high. Period: [1944]** (V13).
- **Trigger:** defender placement of wire, mines and tank traps (already in the design's preparation phase).
- **Decides:** obstacles placed so the remaining gaps fall inside MG arcs and AT reach; indirect fire
  **registered** on the gaps, exits and natural gathering spots (sea wall, wire line, dead ground).
- **Does:** creates registered target points the defender's artillery can hit fast and accurately (new mechanic:
  a registered point gets quicker, tighter fire than an unregistered one).
- **Test:** attackers' measured time in the gaps; with registration, fire arrives faster and closer on those
  points than on others.
- **Needs:** preparation phase, artillery model (design: limited strike), S3. New: registered points.

### B4. Hold fire until the kill zone is full
- **Source:** V7 (nobody fires before the commander's signal), V14 (let the first few through; fire too early and
  the rest stop), V10 (do not fire at the first movement), V4 (firing before they enter the prepared ground warns
  them). **Confidence: high. Period: [1944-adapt]**: not tied to a period; a fire-discipline rule.
- **Trigger:** a defending squad in an ambush or kill-zone position with "hold fire until" set (by commander, or
  the player's V hold-fire order plus a trigger).
- **Perceives:** enemies entering the zone, count, whether the squad itself has been spotted.
- **Decides:** open fire when (enough enemies inside **or** the lead reaches a trigger line **or** the squad is
  discovered **or** a friend is fired on). The first to fire is the leader or a chosen heavy weapon; others then
  open together.
- **Does:** all fire on one signal; AT weapons first on the lead and rear vehicles when vehicles are in the zone
  (V7).
- **Limits:** a soldier fired upon directly may shoot in self-defence (a reaction roll weighed by morale and
  experience), which is how ambushes are sprung early in practice; it is a rule, not a bug.
- **Test:** scripted column walking into a zone: fire opens within a set time of the trigger, by all members; with
  low-experience troops, early firing happens more often.
- **Needs:** S5 (signal), orders (design: V hold fire), catalogue 12 (signals).

### B5. Hidden, not obvious; prepared routes out
- **Source:** V4 (the highest ridge and strongest building get searched first; tracks and repeated routes lead the
  enemy to you), V14 (avoid the obvious window; plan a covered escape route), V16 (choose ground with an exit),
  V5 (camouflage; uncamouflaged positions draw shelling before the attack). **Confidence: high.**
- **Period: [1944-adapt]**: the channel mostly argues it against drones; the 1944 version is enemy observers,
  aircraft and pre-attack bombardment (V5 makes the bombardment point without drones).
- **Decides:** position scoring adds penalties for the most obvious spot, for exposure from above, and requires a
  covered route to a fallback; snow footprints on a route raise its visibility to enemy observers
  (**the agent's addition**, not a channel claim for 1944; the design already draws footprints).
- **Test:** placer avoids the single highest point when a lower spot covers the same ground; every placed position
  has a fallback reachable through cover.
- **Needs:** S2, S3, S4, footprint data from stage 2.

### B6. Tanks in defence: shoot and pull back
- **Source:** V14 (a tank comes out of cover to give heavy fire, then pulls back before every enemy weapon looks for
  it; keep infantry around vehicles; never park vehicles together), V13 (a tank brought up to deal with a building
  can be hit by a hidden AT gun further back). **Confidence: medium. Period: [1944-adapt]** for the shoot-and-back
  move (V14 is modern); V13's lesson that the obvious tank move exposes it to a hidden AT gun is **[1944]**.
- **Trigger:** defender vehicle with infantry asking for fire on a target.
- **Decides:** pick a hull-down or corner firing spot, fire for a short time, reverse to cover; change spot next time.
- **Test:** vehicle exposure time per engagement stays under a limit; it never ends an engagement parked in the
  open.
- **Needs:** vehicle driving, crater/terrain hull-down reading.

---

## C. Attack

### C1. Find the weak section first; nothing assumed
- **Source:** V1 (map every firing position, its arc and the gaps; find the section with least mutual support and
  least depth; guessing costs soldiers), V6 (concentrate on the weak point, not the strong point), V8 (weak flank,
  small reserve, single route). **Confidence: high.**
- **Period: [1944-adapt].** The channel's recon tool is the drone. In 1944 use scouts, observation from high ground,
  binoculars, recon vehicles (V12 describes recon vehicles finding, tracking and reporting), probing attacks and
  reports from contact.
- **Trigger:** attacker commander at battle start and after each failed push.
- **Perceives:** only reported contacts (design rule), with age and confidence.
- **Decides:** score each defender sector by known guns covering it, depth behind it, and how many neighbours can
  fire into it; prefer the weakest; send scouts first when the picture is too thin.
- **Does:** recon tasks to squads ("observe sector X from Y for Z seconds"); a probing squad if needed.
- **Limits:** the commander never sees unreported positions; recon squads value their lives (design: observe from
  hidden spots, fall back if spotted).
- **Test:** with a deliberately weak sector, the commander picks it in most seeded runs, and only after recon has
  reported it.
- **Needs:** commander AI, S5, catalogue 12 (binoculars, map check).

### C2. Isolate the chosen section, then go
- **Source:** V1 (hit the neighbouring positions that can fire into the chosen section and the reserves' routes, so
  it fights alone and is suppressed while the assault forms), V6 (strikes and the assault land together, not
  earlier), V8 (a fixing attack holds the rest in place). **Confidence: high.**
- **Period: [1944-adapt]**: replace strike drones with artillery, mortars, MG fire and smoke on the neighbours
  and the reserve routes. Timing the fire to the assault is the channel's general point; 1944 fire-plan detail
  needs a period source.
- **Decides:** fire plan: smoke or HE on the neighbours, MGs on the target section, smoke on the reserve route;
  start the assault as the fire lands, not long after.
- **Does:** commander books the side's limited artillery (design) for the neighbours; squads take support-by-fire
  positions.
- **Test:** assaults with an isolating fire plan reach the trench with fewer losses than without, over many runs.
- **Needs:** artillery model, smoke, S5.

### C3. Crossing: small groups, use the ground, never stop at the gap
- **Source:** V1 (cross in small spread groups using smoke, shell holes, dead ground; the obstacle belt narrows them
  into a queue at the gap; the obvious clean gap is often watched; a lead group that stops makes everyone stack up;
  the approach is a race), V3 (stopping under fire was more dangerous than pushing through, at 73 Easting).
  **Confidence: high. Period: [1944-adapt]**: shell holes, smoke and wire gaps are period-neutral; the channel's
  examples are modern.
- **Decides:** route by S3 danger; prefer craters (crater plan) and dead ground; distrust the single obvious gap
  (raise its danger score); at a gap, keep moving unless pinned.
- **Does:** crater to crater bounds (crater plan already plans this); smoke between groups and the threat.
- **Limits:** pinned soldiers can still freeze (suppression states); that is the cost the AI must manage by
  sending more fire, not by ignoring it.
- **Test:** mean time stopped at the wire gap; share of men inside the gap radius at once; both lower with the
  rule.
- **Needs:** S3, crater cover, smoke, catalogue 8 (wire), 4 (bound), 5.

### C4. Taking the trench: foothold, clear section by section, turn it round
- **Source:** V1 (enter fast at a bend, damaged part or suppressed spot; protect the entry point; every corner and
  dugout is its own problem; grenades help but do not clear it alone; do not bypass dugouts; silence is not safety;
  once cleared, turn firing positions round, bring ammunition, move casualties, secure the route back; a
  counterattack is coming; sitting still is the last trap), V5 (zigzag trenches: each turn is a fighting point),
  V2 (only someone standing there holds ground). **Confidence: high. Period: [1944-adapt]**; trench clearing is old
  practice but the channel's frame is current; check period detail before calling it accurate.
- **Trigger:** first assault team reaches the trench edge.
- **Perceives:** trench graph (bays, traverses, dugout entrances, communication trenches), known and suspected
  enemies.
- **Decides:** entry point; then a stepwise plan: hold the entry, clear one bay at a time toward the objective,
  check each dugout entrance, mark cleared bays; stop expanding when ammunition or men fall below a limit.
- **Does:** grenade around the traverse, then move; a man watches back down the cleared part; once the section is
  held: re-face firing positions toward the enemy side, call follow-up and ammunition, send wounded back.
- **Limits:** a quiet dugout stays "suspected" until checked; uncleared side trenches keep a watcher on them.
- **Test:** trench clearing scenario: no enemy left alive behind the attackers in cleared bays; positions re-faced
  within a set time; a scripted counterattack meets a facing defence.
- **Needs:** trench graph (new, from the trench mesh), S2, catalogue 6 (trench moves, corners, grenades, close
  fight), 9 (grenades).

### C5. Bunkers: blind the openings, close in, or go round
- **Source:** V13 (naval guns on some; tanks firing into the embrasure; everyone fires at the openings while a small
  group closes with demolition charges, flamethrowers or grenades; sometimes bypass and attack from side or rear;
  behind a bunker there may be more positions). **Confidence: medium. Period: [1944]** (V13 is about Normandy).
- **Trigger:** a hard point blocks the advance and small arms cannot hurt it (design: "attack orders": assess
  whether the squad can hurt it).
- **Decides:** (a) request a tank or gun to fire at the opening; (b) suppress the openings with all available fire
  while an assault pair closes from the blind side; (c) if a way round exists, bypass and hit from the side or rear;
  (d) if none of this is possible, observe and request (design already says so).
- **Does:** for this game, an abstract **demolition or close assault action** with a time and a hit chance; no
  construction or real-world detail is modelled.
- **Test:** with a tank available, the squad requests it before trying a close assault; the close-assault pair
  approaches only from angles outside the embrasure's arc.
- **Needs:** bunker or strongpoint objects (not yet in the slice; trench MG nests can stand in), arcs of fire per
  opening, catalogue 9, 13.

### C6. Concentrate, keep tempo, do not overextend
- **Source:** V6 (pick one section and put the force there, hold elsewhere lightly; speed decides whether the
  defender's reserves arrive in time; small-unit leaders act without waiting; after a breakthrough do not pause,
  but do not push so deep you outrun support; keep the battlefield narrow; avoid strong points), V15 (outrunning
  the supply line), V8 (the flanking force must not outrun its support). **Confidence: high.**
- **Period: [1944-adapt]**; V6 cites Blitzkrieg and the Continuation War as examples, so the principle is given an
  older history, but the specific methods it shows are modern.
- **Decides (commander):** one main effort; others hold. After taking a section: push the next bound only while
  that ground is supplied (the design's connected-cells rule) and reserves are available; otherwise consolidate.
- **Test:** AI vs AI: an attacker with concentration beats a spread-out attacker of the same size more often; the
  attacker rarely creates its own pocket.
- **Needs:** commander AI, front grid supply (design).

### C7. Delegated initiative and rally points
- **Source:** V6 (junior leaders need authority to act without waiting), V16 (every fighter knows the objective and
  the rally point; if the leader falls the next man takes over at once; an alternate rally point is known), V2
  (the leader is a priority target; his behaviour gives him away). **Confidence: medium.**
- **Period: [1944-adapt]**: chain of command and succession are general; the cell structure in V16 is guerrilla
  and not used.
- **Does:** each squad order carries intent, an objective and a rally point; a succession list per squad; when the
  leader is lost, a short pause (shock, scaled by experience) then the next leader continues the intent.
- **Test:** kill the leader mid-attack: the squad continues toward the objective or the rally point within a set
  time and does not freeze indefinitely.
- **Needs:** S6, morale.

---

## D. Reacting to contact

### D1. Ambushed: close and fight through, or break contact
- **Source:** V7 (going back the way you came walks into the security element; dropping in place is still in a
  chosen kill zone; for a near ambush, push hard at the ambushers; for a far one, beyond roughly 50 m in the
  channel's example, return fire then break contact in small groups covering each other; it only works if
  drilled). **Confidence: medium** (one video, clearly stated).
- **Period: [1944-adapt]**; the channel does not date it. The 50 m number is the channel's example, used as a
  tunable starting value.
- **Trigger:** a moving squad takes fire from several directions or from close range by surprise.
- **Perceives:** distance to the fire sources, cover nearby, own casualties.
- **Decides:** near and from one side: assault toward the fire; far: return fire and bound away **not** on the
  approach route; troops with low experience may fail the drill and drop in place (that is a realistic cost).
- **Test:** scripted near and far ambushes: reaction choice matches distance in most runs; the escape route avoids
  the route walked in.
- **Needs:** S1, A1 (bounding), catalogue 5, 12.

### D2. Contact while moving under an order (keeps the design's rule)
- **Source:** V11 (scan in all directions including up and down; tunnel vision after contact is a common failure;
  call what you see), V3 (fighting separate battles breaks the formation). **Confidence: medium.**
- **Period: [1944-adapt].**
- **Does:** design's "return fire, cover, report, then continue, wait or ask" stays; add **arc keeping**: after
  contact at least one soldier keeps watching each other arc (prevents everyone staring one way).
- **Test:** after contact from the front, a second enemy from the flank is seen sooner with arc keeping on.
- **Needs:** S1, design's arc sharing.

### D3. Quiet is not safe; things left lying are suspicious
- **Source:** V1 (quiet trench may hold defenders in dugouts), V11 (unsecured space may be trapped; spaces that
  feel too quiet or clean; leave abandoned equipment alone). **Confidence: medium.**
- **Period:** the general caution is **[1944-adapt]**; booby traps are out of the slice. No trap or device design
  is included here.
- **Does:** uncleared trench bays and dugouts stay "suspected" in squad memory until checked; squads approach them
  ready and do not bunch there.
- **Needs:** trench graph, squad memory.

---

## E. Combined arms

### E1. Tank and infantry protect each other (dead ground by the hull)
- **Source:** V3 (a tank's gun cannot depress far enough to hit close targets; the area by the hull is its blind
  space; crews see through narrow optics; the infantry and the fighting vehicle watch that space, flanks, tree
  lines and windows; infantry dismount in close terrain; vehicles must not outrun their support; losing track of
  dismounts breaks the team), V12 (a tank alone is vulnerable to hidden AT teams). **Confidence: high.**
- **Period: [1944-adapt].** The channel's three-part team uses a modern infantry fighting vehicle; in 1944 the
  close escort is infantry on foot (and halftracks or carriers moving them). Gun depression and crew vision limits
  are physics and apply. V13's 1944 point: the tank brought to break a position can be hit by a hidden AT gun.
- **Perceives (tank AI):** own blind zone (from real gun depression and vision slits or periscopes), where its
  infantry are. **(Enemy AT team AI):** the tank's facing and blind zone.
- **Decides:** tank stays inside the infantry's reach, halts when they lag; infantry escort positions around and
  ahead of the tank in close terrain; enemy AT teams try to approach through the tank's blind zone and away from its
  infantry.
- **Test:** a lone tank against a hidden AT team loses far more often than a tank with escort; escort keeps a set
  distance band.
- **Needs:** vehicle vision data, tank turret limits (tank exists), catalogue 14 (shelter behind a moving
  vehicle), 13 (AT team).

### E2. Bounding overwatch between groups
- **Source:** V3 (group A moves while group B is halted, already looking; then swap; breaking this for speed exposes
  the lead group). **Confidence: high. Period: [1944-adapt]** (examples modern).
- **Does:** same as A1 at the level of two tank-plus-infantry groups.
- **Test:** at every moment one group is halted and covering.

### E3. Transport: drop them close, then get out of the way (tension with the design)
- **Source:** V1 (the vehicle cannot get too close or stay; it is big, visible and attracts fire; a hit vehicle
  can block the route), V12 (a light carrier pushed into a defended position loses itself and the men inside),
  V14 (hit the carrier while it unloads to catch both). **Confidence: medium-high.**
- **Period: [1944-adapt]**: the channel's reasons are drones and artillery; in 1944 artillery, AT guns and close AT
  weapons remain.
- **Decides:** carriers unload at the last covered spot short of the enemy's AT reach, then pull back to cover
  unless the squad needs it as cover and no AT threat is known.
- **Conflict:** see "Conflicts" (design's "advance with vehicle" and "vehicle as cover").

### E4. Ask for the right tool
- **Source:** V2 (if the squad cannot solve it, the radio calls artillery or more support; in the worked example
  the leader calls extra grenadiers before moving because the enemy vehicle is the biggest threat), V12 (artillery
  hits targets beyond direct fire; recon finds and reports; engineers open routes). **Confidence: high.**
- **Period: [1944-adapt]**: the roles map to 1944 (artillery, AT teams, engineers); drone operators do not.
- **Does:** the design's "request" step: AT team, artillery, tank, engineers to clear wire. No change, it agrees.

---

## F. Casualties, leaders, communication

### F1. A wounded man pulls others out of the fight; manage it
- **Source:** V2 (a casualty slows the route and draws people out of position; the medic keeps one hit from
  spreading through the fight; in the example the medic is close enough to pull the man back without stopping the
  attack), V1 (medics and follow-up troops behind the assault), V9 (people who run to a hit man can be hit next, in
  a drone context). **Confidence: medium-high.**
- **Period: [1944-adapt]**: the second-strike remark is about drones; for 1944 apply it only to known fire
  (MG lane, sniper, registered artillery).
- **Decides:** who helps (nearest medic or buddy with covered access), who covers, whether the squad continues;
  no rescue across a known fire lane without suppression or smoke.
- **Agrees with** the design's rescue rules; adds the covered-access check and the "rest continue" choice.
- **Test:** design's rescue test, plus: no rescuer enters an active MG lane without smoke or covering fire.

### F2. Leaders and radios are targets; losing them isolates
- **Source:** V2 (the leader and radio operator are priority targets; behaviour gives them away; lose the radio and
  the squad gets no support and nobody knows its state). **Confidence: medium.**
- **Period: [1944-adapt]**: radio scale and who carried one differ in 1944; set per faction from period sources.
- **Does:** enemy target choice raises priority on soldiers seen signalling, using a radio or binoculars (only if
  seen doing it); radio loss switches the squad's reports to runner or voice (design already).
- **Test:** marksmen pick a seen leader over a rifleman at equal risk; radio loss delays reports.

---

## G. Pockets and encirclement (fits the moving front)

### G1. Making a pocket
- **Source:** V8 (find a weak flank and a position fed by one road; a fixing attack keeps them busy; the flanking
  group blocks the road with whatever is heavy, wrecks included, faces both ways, reports and calls for help; the
  reserve sits between both faces), V6. **Confidence: medium-high.**
- **Period: [1944-adapt]**: V8's method minus the drone section. The design's front grid already makes pockets.
- **Commander decides:** when a defender area's supply depends on one corridor of cells, plan fix + flank to cut it.
- **Squads do:** a roadblock action (park a wreck or vehicle across a route, wire if available), a two-facing
  perimeter, a central reserve.
- **Test:** scenario with one supply corridor: the AI tries a cut; the blocking group faces both directions.

### G2. Inside or around a pocket
- **Source:** V8 (time works against the trapped side; some surrender when no relief comes; do not assault the
  pocket too soon; when you do, break in at one point and split it, then beat the halves in turn; watch for the
  relief force). **Confidence: medium.** **Period: [1944-adapt].**
- **Agrees with** the design (pockets lose ammo and morale, may surrender). Adds: the AI does not rush a pocket;
  splits it; the trapped AI concentrates on one breakout point toward its own line (the counter-lesson).
- **Test:** besieger waits a minimum time before assaulting unless the pocket is weak; trapped AI breakout targets
  the thinnest section.

---

## H. Supply and consumption

### H1. Ammunition runs out; bring it forward
- **Source:** V1 (ammunition runs low fast; bring it forward after taking a section), V15 (combat consumes fuel and
  ammunition all the time; outrunning supply stops advances; dispersed small dumps over one big one; supply convoys
  are targets; a logistically broken force should consolidate), V5 (positions that run dry are overrun), V14 (do
  not pile all supplies in one room). **Confidence: high.**
- **Period: [1944-adapt]**: V15 cites Barbarossa and the Battle of the Atlantic as history; the methods it
  describes for today include drones.
- **Does:** per-soldier ammunition (design); squads request ammunition (design); a resupply action by a supply
  truck or carriers; AI commanders keep supply dispersed and hunt enemy trucks seen on supply routes.
- **Test:** squads below an ammunition limit stop expanding and request; the attacker AI consolidates when its
  front squads are low.
- **Needs:** the Task 8b supply truck, supply grid.

---

## I. Indirect fire

### I1. Hit them while they gather
- **Source:** V5 (artillery hits assembly and forming-up areas to break timing, not to destroy), V13 (mortars and
  artillery covered places troops would shelter or gather), V11 (artillery near friends has a small margin).
  **Confidence: medium-high. Period: [1944]** for covering gathering spots (V13); hitting forming-up areas is
  **[1944-adapt]**.
- **Defender commander:** when reports show attackers massing (several squads in a small area, or at registered
  points), spend artillery there; check friendly distance (design already requires it).
- **Soldiers:** on incoming fire, the design's dive and cover rules; do not regroup in the obvious hollow.
- **Test:** artillery is spent more on massed reported attackers than on single squads; never within the friendly
  safety distance.

---

## J. Modern only, kept for later periods [modern]
None of these are built for 1944:
- Scout drones, strike and bomber drones, loitering munitions, drones that wait on roads, drone-laid mines,
  drone resupply (V1, V7, V8, V9, V11, V14, V15, V16).
- Jamming and fiber-optic drones; anti-drone shotguns and rifle rounds; interceptor drones; anti-drone vehicles
  (V9, V11, V14).
- Decoys aimed at drone operators; hunting the enemy drone team (V9). The decoy idea may come back as decoy
  positions against artillery observers later; not claimed as 1944 practice.
- Thermal sights and night vision, IR lasers (V10). Night fighting itself (light and noise discipline, flares,
  silhouettes) is not tied to modern kit, but the slice has no night: keep for when night is added.
- Guided anti-tank missiles hitting vehicles kilometres out (V5); modern infantry fighting vehicles (V3, V12).
- Overhead cover against weapons above: in 1944 it still matters against artillery airbursts (V5 says overhead
  cover is for airbursts); the drone part is modern.

## Winter
The channel has no winter video. The only winter-relevant lines are V9's warning that in snow the path behind you
can be easier to see than the position, and historical mentions of the Winter and Continuation Wars (V6, V7)
without winter detail. Winter behaviour (cold, snow depth, tracks) stays as the design and the catalogue already
have it; tracks raising visibility (B5) is the agent's idea.

---

## Stage 3 build order, prioritised for 1944
Fits the design's order (cover, squads, staying alive, commander, looking after each other, surrender, bodies).
Each step is shown working before the next.

| Step | Behaviours | Why first | Depends on |
|---|---|---|---|
| 1 | S2 cover reading with material (A4), A3 spacing, S1 threat memory | everything uses them | combat model |
| 2 | A1 suppress-then-move, A2 MG ground and enfilade siting (with B2), D2 arc keeping | the core of every fight; B2 is 1944-sourced | step 1, suppression |
| 3 | B3 obstacles and registered fire, B4 hold fire, B5 hidden positions, B1 depth and reserve | defender prep is the start of every battle; 1944-sourced parts (B2, B3) | prep phase |
| 4 | C1 recon and weak point, C2 isolate, C3 crossing, C4 trench taking | the attack the map is built for | trench graph, artillery, smoke |
| 5 | E1 tank-infantry, E3 transport drop-off, E4 requests, C5 bunkers | combined arms; needs vehicles in battle | vehicle AI, attack orders |
| 6 | D1 ambush reaction, C7 initiative and succession, F2 leader and radio | robustness under surprise and losses | squads, S5 |
| 7 | C6 concentration and tempo, G1-G2 pockets, H1 supply, I1 artillery on gathering | commander level; tie into the moving front | commander AI, supply |
| 8 | F1 casualty management with the design's rescue animations | heaviest animation work, so last as the design says | catalogue 10-11 |
| later | B6 tank shoot-and-back, night (J), all drone items | not needed for 1944 day battles, or modern | - |

## Conflicts and tensions with existing documents
1. **Vehicles are modern, factions are 1944.** The design's tank (T-72 family, 125 mm) and troop carrier (Stryker /
   LAV III 8x8), recorded in the crater plan section 2b, do not fit 1944 USA and Germany. Not this document's
   decision; flagged for the user. The D-Day scene already plans 1944 vehicles.
2. **"Advance with vehicle" and "vehicle as cover"** (design) against E3: the channel says a carrier should not
   linger near the enemy line. Proposed rule: vehicle-as-cover only while no AT weapon, AT gun or registered
   artillery is known to cover that spot; the design's own exception for AT threats already points this way, so
   it is a tightening, not a reversal.
3. **Design's attack-order list of drills** (react to contact, bound, flank, break contact, clear trench) lacks the
   **near-ambush assault-through** (D1). Add it.
4. **Defender preparation phase** lists squads, MGs, AT teams, wire, mines and tank traps but no **registered
   artillery points** or **alternate MG positions** (B3, A2). Add both to the placement tools.
5. **Fire modes:** the design has fire at will, return fire, hold fire. B4 needs **hold fire until a trigger**
   (count, line, discovered). A small extension.
6. **Design left out FPV drones** with artillery standing in: agrees with J. Most of the channel's current
   examples are drone-based, so lessons were re-expressed for observers and artillery; those are marked
   [1944-adapt], not claimed as period fact.
7. **Front grid and pockets:** agrees; G2 adds that the AI should not storm pockets early. No conflict.
8. **Crater plan:** agrees (crater to crater, capacity limits). C3 adds raising danger on the single obvious gap.
9. **Commander "pulls back and tries another side"** (design) agrees with C1 and C6.

## How it all gets checked
Same rules as the design: headless behaviour tests per item (listed above), many seeded AI vs AI battles, results
reported as bot results, and the user watching. Comparisons to real practice are claimed only where a period
source has been checked; this channel alone does not count as one for 1944 except V13.
