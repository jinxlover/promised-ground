# THE PLAN

Written 4 December 2026. Kept current by whoever runs the work. **Done is marked only when it was seen working.**

## 1. What the user has asked for, newest first (these win over everything)
**v0.1.1 (6 December 2026, branch `v011`, worktree `E:/Dirtside-data/wt/v011`).** The update after v0.1, every item in full: the owner's list and answers are the memory note v011-notes (items 1-21; item 20, the answers to the board, wins). Plan `E:/Dirtside-data/v011-prep/EXEC011.md`, plans A1-A6 beside it. The game shows **v0.1.1**. The short play sheet: `docs/V011_TRY.md`; what to try, line by line, and every open question: `docs/BUILD011_TRY.md`. Patch notes: `docs/PATCH_NOTES_v0.1.1.md`. Keys: `docs/CONTROLS.md` 1e.
- **Built in code (6 December 2026, contracts then four waves joined into `v011`; never run by an agent, the owner plays it):** a starter kit by the ship in every war; bug colonies on rich ore fields, sized by their field, each waking and fighting alone; three watcher groups; the Hive turning to war when attacked, when half its colonies fall, or after two hours; Builder bugs that raise bug buildings; the Listening Post's red dots; bug holes that stay open until blown in or filled by Engineers; every weapon hurting buildings, flame burning them, char only under burnt bug works, the dig cut into the ground; the bug works drawn by growth order (stand-ins in bug colours until the art is merged); the supply depot that only holds goods, ammo crates filled by runners, gun crews stacking 10 shells, belts or workers carrying ammunition to the supply depot, no trucks for ammunition; steel, the advanced furnace and research Steel; the Plough renamed the Construction Vehicle that builds everything, with steel on it and on the two tanks; icons for every good and button, the icon sheet, picture tiles and cost cards, red numbers when short; one man clicked takes orders alone, the squad's card takes the whole squad; a command panel per unit kind; the squad strip's cards visible; Home goes to the ship; no hold to start the war; one build list with no tabs, Shift+click, right-drag aims, no rows of copies, mines only on their ore; the Keys page with only changeable keys, camera pictures, Reset to default keys and panning speed; direct control keys changeable, no 1-9, T picks the man under the mouse, every vehicle driven; foxholes in one joined line across the front, no men on a trench's edge; vehicles that become wrecks with their crew; the tutorial around the starter kit; every text cut short ("Waiting for X"). Reports: `docs/reports/v011-*.md`.
- **Bug building art:** made and rendered (`E:/Dirtside-data/v011-prep/bug-building-renders`, rounds 1-6) on `art/v011-bugs`. The owner, 6 December: *"keep doing what you're doing dont worry about showing me any more renders"*, taken as the yes: the lead merges it at the end.
- **Final pass (6 December 2026):** the whole game builds in Release with no new warnings; the crash checks pass (settings, places, Build 3, 4 and 5's wars, and v0.1.1's own war with each new rule once: the starter kit smelting, colonies, a Listening Post hearing one, Builder bugs, a runner filling a crate, a gun crew stacking shells, steel on power, a Construction Vehicle paid in steel building a hospital, one man ordered alone, a Sower dying with its crew, the two-hour clock forced early; saved and loaded; and on the window side one man or the squad's card selected and ordered, Home to the ship, T's pick, no rows of copies). The bug building art (`art/v011-bugs`) merges with no conflict and its files load (checked in a throwaway copy). Five old `WarBuildTests` (pace and economy checks from before v0.1.1, not crashes) fail and are left for the lead. Report: `reports/v011-final.md`.
- **Not built, or only part (still owed, not dropped):** the planet has no night, so the vent glow shows only with a low sun; a bug hole filled by Engineers may draw as blown in; the howitzer tank has no model (its picture is its boxes); cargo trucks can't be selected (no panel); "Waiting for Engineers" shows when a Construction Vehicle will build; the tank researches don't need Steel; single men don't queue Shift orders; Engineer team numbers restart after a load.
- **Parked by the owner (not in v0.1.1):** AI commander work, its squads swinging between two jobs included (item 15: waits until the mechanics and the game loop are done); Trencher bugs and the bugs learning to dig from a captured Engineer; bug trenches (A6.7: the bugs have no reason to use them yet); old-save compatibility (A5.4).

**Build 5 = v0.1 (5 December 2026, built on branch `build5`).** Every item of the owner's Build 5 list as one update, nothing scaled back; plan `E:/Dirtside-data/build5-prep/EXEC5.md`, the owner's list and answers in the memory note build5-notes. The game shows **v0.1** (`Directory.Build.props` 0.1.0); fixes bump to v0.1.1, v0.1.2 ...; only the owner calls v0.2. Contracts first: `reports/b5-contracts.md`. What to try, line by line: `docs/BUILD5_TRY.md`. Keys: `docs/CONTROLS.md` 1d.
- **Built in code (6 December 2026, joined wave by wave into `build5`; never run by an agent, the owner plays it):** blood and purple bug juice that flow, fill craters and trenches (flooded at 0.5 m: no cover), soak, dry and plume into rivers (item 1); one kept pose out of cover, poses change aim and hits (2); Engineers' reach and far jobs, the hammer (3, 34); the command panel bottom right with Build above it (4); diggers in 10 m stretches (6); seats for 11, wrecks that stay until cleared, the Plough on T (7); building models and hand-made ruins drawn as soon as the art is merged, ruins fade (8); ghosts like Factorio's, R / Shift+R, drag rows, waiting ghosts with a flashing "!", "Needs research: ..." (9); inserter, Deconstruct, Supply depot (10, 16); smart Deconstruct on U (11); icons on their units (13); fog of war for every bug drawing, last-seen buildings (14); the commander's base line in depth with a garrison on Advance (15); base influence (19); the Sower, rockets as a good, Rocketry, the repair depot (20); research Find and a tighter tree (22); no yard box (23); single men, Ctrl+number squads, double-click follow, Ctrl+click (24, 31); no Fill a squad: medics and hospitals, a healed man with no squad becomes a worker, crews from idle workers (25); self-care, Hold means hold, forced double right-click, ring by drag, big-group drags (26-29); no jitter in direct control (30); the planet's look read from data (32); foxholes that join into a trench (33); the Plough's scoop-by-scoop dig with its spoil bank (35); visible tunnels and a smooth pour (36). The tutorial's ammunition steps (17) and the sound wiring (18) are wave 5's, joined with these docs. The Sower's name was checked: `reports/b5-sower-name.md`.
- **Art approved and in (6 December 2026, the owner: "those assets are fine for now"):** the planet look, the truck, the Sower, the Plough, the gothic buildings and their ruins, and the rifleman's first-person arms and legs are merged and drawn by the game (`docs/reports/b5-art-join.md`). **Still waiting on the owner:** only the new sounds for the Sower, the Plough, the moving heave and bugs growing a building (`art/b5-sound`, the listening board); they stay silent until the yes.
- **Final pass (6 December 2026):** the whole game builds in Release with no new warnings; the crash checks pass (saves, settings, the save list, Build 3's and Build 4's wars, and Build 5's own war with every new thing in it once: loose men split off on Ctrl+number and given the panel's orders and a forced move, influence refusing a building, a ghost waiting for iron then Deconstructed, the repair depot mending a truck and holding rockets, a Sower rippling, a Plough biting a line, a trench flooding with blood, a heavy wound bleeding out and a light one getting up, a bomb on a man, a squad digging in, a tunnel heaving, the commander's base line and garrison, the unseen Hive hidden; saved and loaded). Build 4 saves won't open. The art branches `art/b5-buildings`, `-fp`, `-look` and `-vehicles` were merged after the owner's yes; `art/b5-sound` waits. Report: `docs/reports/b5-final.md`.
- **Not built, or only part (still owed, not dropped):** men in a formation take cover beside a bunker but don't go into it by themselves (item 27; a right-click on the door still puts a squad in); first-person arms and legs are made for the rifleman only, and the launcher's tube is not in the held view (item 5); the far vent smoke is not a standing column (item 32); the Sower is silent at launch until its new sounds are approved (item 18).
- **Releasing v0.1 waits for the owner:** after the new sounds are approved and the owner has played it, the lead asks before any GitHub release or itch.io page. No date is promised.

**Build 4 built (5 December 2026, joined wave by wave into `build4`; never run by an agent, the owner plays it).** What to try, line by line, and every open question: `docs/BUILD4_TRY.md`. Keys: `docs/CONTROLS.md` 1b and 1c.
- **Built:** direct control on T for every soldier, the gun truck, the howitzer tank and the Ox (items 1, 2); the howitzer tank with its aim view; the Ox modelled in Blender (round 2 approved) and in the game; real CC0 sound takes with variation for every sound group, and the owner's four songs as OGG in a calm/battle playlist with two sliders (3, 4); rockets that really fly, with back-blast, a visible missile, trail and bursts by what they hit (5); bodies thrown by blasts, limbs from heavy blasts, splats, smears, remains on carriers, gore Off / Less / Full (6); ground worn by shelling with a 2.5 m floor, slumps, routes re-costed (7); iron ore, the hand furnace, workers going home, power like Factorio (pumps, pipes, boilers, steam engines, three poles), yards with belts, arms, electric mines and furnaces, the research tree like Factorio's (8); bug tunnels, bug holes, tremor marks (9); probes and the confident offensive (10); the worker's own body (11); everyone digs, shovels in hand only while digging (12); bunker runners, bands take cover, the commander fills bunkers, the hide key rebindable (13); the old switches removed (14).
- **Final pass (5 December 2026):** the whole game builds in Release with no new warnings; the crash checks pass (saves, settings, Build 3's war, and Build 4's own war with every new thing in it at once, saved and loaded). Build 3 saves won't open. Report: `reports/b4-final.md`.
- **Wave 5, joined:** painted belt tiles with moving arrows, far belts as strips, swinging arms, the Works tab, belt drag and take-up tool (yards-look); blasts break belts into wrecks Engineers mend, Basket bugs raid loaded belts and carry wrecks home (belt-bugs); the sonic fence on power, whose bands turn tunnels round it (fence). See their reports.
- **Not built, or only part:** the tutorial has no hand furnace step; a mine on iron is labelled "Digs iron"; iron ore is not on the resource strip; the Ox's turret is not its own body in the rules, its crew ride outside, and its three shell kinds and smoke tins are missing; research put behind another starts over; first-person arms and weapon are boxes; past 1200 m in direct control things vanish rather than fade; no Freesound sounds (needs the owner's account).

**Build 4 decisions (the owner, 5 December 2026).** One update with every item 1-14 of the owner's notes; plan in `E:/Dirtside-data/build4-prep/EXEC4.md`.
- **No settings that switch between old and new behaviour**, now or later. Numbers the player tunes are fine, and so is the gore level (Off / Less / Full in the game menu, Full at first). The old switches are gone (item 14).
- **Direct control on T:** first press through his eyes, second over the shoulder, third back to commanding (Esc also leaves). Vehicles: the gunner's sight, then the chase camera; the howitzer tank: its top-down aim view, then the chase camera. **Fall back moves to O.** **I opens the research tree.**
- **Howitzer tank:** right-drag moves the view, the gun follows the cursor, it fires only when stopped. **Battle tank (the Ox):** modelled by us in Blender in our colours; the owner approves renders before it ships.
- **Everyone digs for real:** workers, riflemen beside their engineer, Engineers. **Workers** look like workers: knit cap, pale smock, tool roll, empty hands. **The digging tool is the one exception to "Everything Gravedigger is out":** a tool in the hands only while digging, never a badge. Build 5: everybody digs with the folding entrenching tool from the pack (no long shovel).
- **Factory and power like Factorio** (its mechanics may be lifted; never its files, art, sounds or names): painted belt tiles with arrows; lakes, offshore pumps, boilers, steam engines; small, medium and big poles with supply area and wire reach; power is map-wide and the sonic fence runs on it. **Research tree like Factorio's:** cards with icons, prerequisites, a queue.
- **Music:** the owner's four songs as OGG (NVorbis approved), calm songs in turn with cross-fades, battle music when fighting starts, separate Music and Effects sliders. **Downloads:** only the five free packs D3-D7 and NVorbis; Sonniss is not approved.
- **Levelling:** today's rate, with a 2.5 m floor. **Bugs** attack when they believe their force can beat the defences they have seen; they probe first. Defaults kept: no Digger bug body, back-blast and friendly hits on, idle workers go home after 180 s, a bunker counts as attacked if struck in the last 5 s, working names kept.

**Build 3 decisions (the owner, 5 December 2026).** The full list is items 1-23 of the Build 2 play notes; what was built is in `docs/BUILD3_TRY.md`.
- **Computer players never cheat** ✔: same rules, same sight, same prices. Difficulty is only how long each decision waits: Recruit 10 s, Easy 5, **Normal 2.5 (default)**, Hard 0.7, Expert 0. The Hive keeps its starting stock (it was here first).
- **Bugs learn in each war** ✔: smoke grenades first, then soak waves, Flame bugs, gas, HE. The bug that threw glue is the **Glue bug**; the new one is the **Flame bug**.
- **Gas puts men to sleep** ✔: they stay asleep until a medic carries them to a hospital, or the bugs take them. Bugs never carry in a fight: they mark bodies and carriers come once it is quiet.
- **Nitre is renamed Coal** ✔. **Trenches cost labour only** ✔. **F10 hides the interface** ✔.
- **An AI commander helps the player** ✔: it takes squads handed to it (Advance or Defend), never spends, never makes troops; any order takes a squad back.
- **Also built in Build 3** ✔ (joined 5 December): bunkers men go into (cut-away when zoomed in, a door bugs can't pass), boarding trucks, merge and split on J and K (any number of one kind), hover labels with an amber "!" and Alt for all, ore colours, line tools, destination ghosts, trenches used and idle cover within 25 m unless Hold, the cover shield and open-door badges, the squad bar, Engineers +50% each up to 4, meeting point on a building, the Plough, kit at the fitting hall and veterancy earned only in battle. Save compatibility doesn't matter until 1.0 (Build 2 saves don't open).
- **No Auto formation in Build 3.** Keep the current formations.

**Newest (4 December 2026, midday). These beat anything older in any file:**
- **THE ARTISTIC CORE: humans are destructive and evil natured,** and see themselves as the righteous good guys. Shown, never said. `docs/design/DOCTRINE.md` section 1. Every picture, system and story choice serves it.
- **Bugs are linked to the hive and go wild without it** (Tyranid-like). **The link is psionic.** A building (the Comb, or psy tower) makes a stable circle; Psybugs carry smaller ones. **Being cut off is rare, difficult and the result of poor planning.** `design/DOCTRINE.md` section 3b. This replaces every older line that says *no hive*.
- **Bug weapons are part of their bodies:** tooth, claw, acid, fire, liquids that fill trenches, gases that incapacitate. *"Look to tyrannids for these designs."* Their principles, never their models or names. `design/DOCTRINE.md` 3d, `ART.md` 4. Older bans on acid mean neon green spit only.
- **Humans give the bugs dull, unoriginal names:** a Beadle is a *Psybug*. The human player sees only those. List and rule: `design/DOCTRINE.md` section 3c. Every new bug thing needs both names.
- **Each side has its own logic.** Bugs: recycling, re-use, symbiosis. Humans: scorched earth, destruction, expendable lives. Tactics, artillery and both computer players follow from it: `docs/design/DOCTRINE.md`.
- **The planet's gravity is 0.9 of Earth's (8.83 m/s2).** Soldiers can wear slightly heavier armour than real ones, so armour may look heavy and sci-fi.
- **Every design needs a practical reason why it was made that way, written in the game bible.** People, weapons, vehicles, buildings, bugs. No reason, no model.
- **Everything Gravedigger is out:** the unit, the name, the drop coffins, the shovels and shovel emblem, the brown plate and brimmed miner's helmet (`STYLE_ANCHOR.png`). *The Burial Law, graves and what the bugs do with the dead stay.*
- **Soldiers: think Astra Militarum** (the user, later on 4 December): a mass army of ordinary people in thick plate and long coats. **Black, white and orange** ✔ (*"look good though I like that"*). **No breathing pipe, no air filters, nothing that resists gas.** Ours, not copied: no eagles, skulls or their regiments' helmets.
- **The soldier is `art/concept/73_infantry.jpg`** (the user: *"looks good"*, about the same squad in grey, and black, white and orange: *"I like that"*). Read it with one correction: **every** soldier has the orange left shoulder.
- **Players can change the colour scheme** ✔ (the user: *"make the color scheme a customizable option for players, they love it with warhammer"*). Black, white and orange is only the default. Every human model is built with paint masks from the start.
- **Who builds** ✔: Engineers, a builder unit as in Company of Heroes, build everything. Every infantry squad has one engineer of its own who builds field defences only. `design/ENGINEERS.md`. This replaces the Fettlers.
- **Vehicles and supply are in** ✔: vehicle crews, armed vehicles, sci-fi tanks, shells, logistics, making and using ammunition, resupply. `design/VEHICLES.md` and `design/SUPPLY.md` (being written).
- **GAMEPLAY BEFORE LOOKS** ✔: *"Goal is for mechanics, ideas, gameplay to be perfected before models, aesthetics, looks"*. New units, buildings and vehicles arrive as plain, readable stand-ins and stay that way until the user is happy with how they play. No new models, effects, look judging or polish rounds until they say so. This replaces the older rule that graphics had to beat the Defilade video first (section 4): that bar returns later.
- **THE DEMO** ✔: destroy the enemy headquarters while protecting your own, in a long war across the planet. **The bugs have a headquarters too, with a very large link range. Campaign and missions are shelved.** `docs/DEMO.md` holds the goal and the order of builds, **and wins over the workflow table in section 3 where they differ.**
- **A build in the user's hands comes first, and balance is theirs** ✔ (*"prefer getting a build into my hands to balance and use"*). No internal balancing rounds. Every number is a setting they can change in the game.
- **The feel of the whole game is an arms race** ✔: we research them, they evolve under what kills them. *Not a mode or a separate version.* Ideas in `design/ARMS_RACE.md`. Scripted story missions come after the proof of concept works.
- **In single player, humans have just arrived when the game starts** ✔ (*"no random villages of people this breaks lore we just arrived when the game starts in single player"*). No human towns, settlements, ruins, graves, roads, old war or rebels on the planet but what the player makes. **The main headquarters recruits people** ✔ (*"Main headquarters for humans shoudl do this job"*); there is no separate muster hall. **Losing it is defeat** ✔, and it is a very high HP structure that is hard to bring down. How hard is a setting.
- **The public name is Promised Ground** ✔ (4 December 2026). *Dirtside* is already a series of tabletop games, so it stays only as the working title in code and folders. Everything a player sees says Promised Ground. It goes on the user's itch.io page as a free early build, once it is confirmed to run without crashing ✔.
- **No browser version** ✔ (4 December 2026): *"dont make a web demo version then if it cant be brutal"*. BRUTAL runs on Windows and Linux only. The itch.io page has the Windows download.
- **The next demo has one armed vehicle** ✔ (4 December 2026, *"Add one armed vehicle"*): a truck with a gun and a crew, made at the gun works. No tanks yet.
- **No civilians at all** ✔: *"everyone has a job and cost to make new people"*. No children, births, refugees or free arrivals. New people are ordered at the headquarters and paid for (`design/PEOPLE.md` 6).
- **No elite troops.** The user removed the Beaters (*"i'd just remove that unit"*): their back board had no good reason. Don't design a replacement unless asked. Anything in older files that waits for "the elite troops" goes.
- **Gas means retreat.** When a gas bug gets close enough to fill a section of trench, the soldiers leave that section. They have no other answer of their own.
- **Artillery is designed for both sides, bug artillery included, and must be as fun to use as Defilade's.**
- **WinterLine's military tactics research is ported** for this game: `docs/TACTICS.md`.

0. **Things should trend towards the look of** `art/concept/60_approved_wide.jpg`, which the user loved. A direction, not a rule or a limit.
1. **Art: Defilade and Warhammer combined. Bugs: Tyranid and Helldivers' bugs combined,** heavily.
2. **Tests:** none designed over 15 minutes; a hard cutoff; only for major changes, large batches, or changes likely to break everything.
3. **The film shows late game,** proving everything works.
4. About five minutes, in engine, 1x, AI against AI, unscripted, both bases, industry, supply lines, the train. Every "why is that there?" answers itself.
5. Bugs are high quality, read as bugs, rule a planet, and have industry with logical jobs and bodies made of resources.
6. Plan it all with many agents and begin.
7. BRUTAL, starting from WinterLine's code.
8. Effects better than the Defilade demo, heavy gore, large numbers, the whole processor and graphics card used well. **The prototype isn't done before that.**

Earlier decisions are in `docs/design/` (marked ✔).

## 2. How the work runs
- **One workflow at a time,** each with about six to ten agents. I look at the result myself before the next one starts.
- **Contracts first.** Before a workflow I write the files where tracks meet (`View.cs`, `Live/LivePart.cs`, `BODIES.md`), so nobody waits for anybody.
- **Each track: own folder, own branch, own report.** Then one integrator joins them, then people who didn't build it judge it, then one round of repair.
- **If three agents fail in a row the run stops** and is picked up from the reports.
- Testing follows `CLAUDE.md`.

## 3. The workflows
Worked backwards from the film.

| | Workflow | Tracks | Finished when |
|---|---|---|---|
| **W0** | Ground laid ✔ | Project, rules, contracts, live harness, stand-in battle | Done |
| **W1** | **The look and the engine room** | Crowd · effects from live events · gore · ground · first bugs · first humans and bastion · battle rules · factory rules | **Graphics gate** (section 4) |
| **W2** | **Two armies that think** | **Soldiers remodelled as heavy trench infantry; coffins, shovels and the old soldier removed** · **gravity 8.83 in one place, used by rules, effects, gore and shaders** · **each side's own sums and habits, from `design/DOCTRINE.md`** · squads, cover, suppression, morale, medics, from `TACTICS.md` · **artillery for both sides, from `design/ARTILLERY.md`** · **liquids and gas that follow the real shape of trenches and craters** · **the first two vehicles and their crews** (`design/VEHICLES.md`) · **ammunition used, carried and resupplied in battle** (`design/SUPPLY.md`) · **the squad engineer and his field defences** (`design/ENGINEERS.md`) · bug fighters (Censer, Lych, Underminer, Mourner, Beadle, Verger) and how they decide · trenches and tunnels · voices of both | **The user says the artillery is as fun as Defilade's.** Two AI armies fight for 15 simulated minutes, and neither does anything a watcher calls stupid more than once a minute. 3,000 bodies, 45 fps |
| **W3** | **Two industries that work** | **The headquarters: new people ordered there and paid for** (its look and its reason come first) · **Ammunition made in the works, and only what was made can be fired** · **Engineers who build everything you draw** (`design/ENGINEERS.md`), Masons for the bugs · Human machines, belts, pipes, power, jobs, people's days · the buildings · bug trades, trails, seam, Hearth, Cistern, Moulting hall · the bug workers · both computers as builders | Each side, left alone, grows from day 1 to day 10 and arms itself only from what it dug |
| **W4** | **Lines and planet** | Maps from a seed, whole planet drawn near and far · railway, stations, promises · research on both sides · colonies, expansion, strategy of both computers | A headless match reaches late game. A cut line hurts, both ways |
| **W5** | **Late game at full size** | Balance from many fast matches · saving and loading · speed · weather and time of day · sound | A late-game save that has everything in `FILM.md` 1.5. Heaviest moment 30 fps live, aim 60 |
| **W6** | **The film** | Camera director · rendering · sound mix · **the interrogation** · repairs, two or more rounds | `FILM.md` passes, and the user says yes |
| **W7** | **A game to play** | Commands, building by hand, the map, the interface, first ten days, co-op, players as bugs | The user plays the first ten days |

W7 needs nothing from the film, so its interface parts can begin beside W5.

### W2 opens with these, in this order
1. **Clean the picture:** coffins, spade signs, the old soldiers and WinterLine's Second World War models out; gravity 8.83 in one place (exact places: GAME_BIBLE 17, and the cold reader's list in the design commit).
2. **The battle in a window:** real speed, mouse to ground, lines drawn on the ground, sound, pause. Today it is only drawn to pictures and film. One owner.
3. **The ten-minute artillery toy** (`ARTILLERY.md` 10, step A). **The user plays it.** No new gun or bug battery is modelled before they like it.
4. The rest of W2, by the tables in `TACTICS.md` 8 and `ARTILLERY.md` 10. **Fix first:** today's bug AI knows things it hasn't seen, and killing one Psybug stuns its whole household.

**Owed before they are needed:** what colonists wear, before W3 · everything in GAME_BIBLE 8.12.
**Speed is measured only when nothing else uses the graphics card.** The bench's SSAO time is the check: about 0.85 ms on a free card.
## 4. The graphics gate (end of W1)
One running battle, offscreen on the RTX 3060 at 1920x1080. All from the simulation's events, nothing timed by hand.

| | Pass |
|---|---|
| Bugs on screen, animated, with shadows | **3,000,** aim 10,000 |
| Soldiers firing | 200 |
| Large explosions at once | 10, casting shadow and light |
| Deaths a second, with parts, spray and lasting stains | 50, aim 100 |
| Speed | **45 fps or better** during it; aim 60 |
| Looks | `ART.md` section 7, against the reference stills, by judges who didn't build it. **Then the user** |

## 5. Who owns which files in W1
| Track | Owns | Must not touch |
|---|---|---|
| `crowd` | `src/Dirtside/Crowd/*`, `shaders/crowd*` | |
| `effects` | `src/Dirtside/Effects/*`, `VolumePass`, `VolumeAsset`, `ParticlePass`, `TrailPass`, `DynamicFx`, `volume*`, `particle*` shaders | |
| `gore` | `src/Dirtside/Gore/*`, `shaders/gore*` | particle shaders: ask `effects` through your report |
| `ground` | `src/Dirtside/Ground/*`, `TerrainPass`, `GroundMarks*`, `FrameRenderer`, `LiveRun`, `OrbitCamera`, `terrain*`, `trench*`, `ground_marks*`, `lighting.glsl`, `PostPass` | |
| `bugs` | `tools/blender/bugs/*`, `assets/**/bug_*` | |
| `humans` | `tools/blender/humans/*`, `assets/**/{soldier_rifle,soldier_gunner,bastion_*,coffin*}`, `src/Dirtside/Places/*` | |
| `battle` | `src/Dirtside.Sim/Battle/*`, `data/battle/*` | |
| `factory` | `src/Dirtside.Sim/Factory/*`, `data/factory/*` | |

Small edits elsewhere are allowed when unavoidable. List them in the report so the integrator expects them.

## 6. Known risks
| Risk | Answer |
|---|---|
| Generated bug models look cheap | The look gate comes first. Blender builds from the approved sheets, judged beside them, rebuilt until they hold |
| One graphics card for many agents | One turn at a time through `tools/run.py`. Half the tracks don't need it |
| The computer players are dull to watch | W2 is judged by watching, not by win rates |
| Late game never happens by itself | Headless matches every workflow from W3 on |
| The name *Dirtside* is used by others. *(So was the old elite unit's, which is out)* | New names or legal advice before anything is public |
