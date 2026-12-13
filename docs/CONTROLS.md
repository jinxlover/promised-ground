# CONTROLS

**The user's direction (4 December 2026)** ✔: *"troops need classic orders, hotkeys from other RTS games, search up those common commands and make sure ours has the same"*. And: *"The way call to arms has you drag and each troop shows a ghost of itself taking cover or wherever they will be whne you release the click is a good way to do things ... as well as having a formations button a-la Total War Warhammer"*.

**Built (loop/hands, 5 December 2026):** sections 1 to 4 and 6 for squads, Engineers and the gun truck: every key through the key map in both layouts, A and S tapped in Classic, Shift queue of 8, Stop, Hold, Hold fire with suspend, Patrol, Fall back away from the bugs, Face, Follow, formations (keys and buttons), ghosts from the rules sent as each man's place, right button on release, the one-second hold, red and yellow marks, Ctrl+A, idle keys, Tab, Shift+number, Ctrl+U, the keys page and the first question. **Not yet then; all built since:** moving guns (5.7), meeting points, minimap orders, Alt for orders and health, guns' Hold fire, the build bar's own rules, aiming keys for guns. Report: `reports/loop-hands.md`.

**Built (Build 4, 5 December 2026):** direct control on T (section 1b), Fall back on O, the research tree on I, the Power tab, the Works tab with the belt drag and R turning grid things, the sonic fence, the hide key rebindable (section 1c). *Belts, inserters, poles, pipes, power and the sonic fence were removed in v0.1.2.* Reports: `reports/b4-steer-look.md`, `b4-ox.md`, `b4-research.md`, `b4-power.md`, `b4-yards.md`, `b4-gaps.md`, `b4-yards-look.md`.

**Built (Build 5 / v0.1, 6 December 2026):** single men and Ctrl+number squads, the command panel bottom right with Build above it, double-click follow, Ctrl+click, forced double right-click, ghosts like Factorio's (R / Shift+R, drag rows, waiting ghosts), influence, Deconstruct on U for everything, the hammer and wrench cursor, the Sower and its fire mission, the Plough on T (section 1d). Reports: `reports/b5-select.md`, `b5-men.md`, `b5-place-rules.md`, `b5-ghosts.md`, `b5-sower.md`, `b5-vehicles-wire.md`.

**Built (v0.1.2, 7 December 2026):** section 1f. **Built (v0.1.1, 6 December 2026):** section 1e. One man clicked takes orders alone, the squad's card takes the whole squad; a command panel for every kind; Home = headquarters; no hold to start the war; the build list without tabs, Shift+click, right-drag aims a building, no rows of copies; the Keys page with only changeable keys, camera pictures and Reset to default keys; panning speed; direct control keys changeable, no 1-9, every vehicle driven; the Plough is the Construction Vehicle. Reports: `reports/v011-select.md`, `v011-keys.md`, `v011-buildbar.md`, `v011-direct.md`, `v011-contracts.md`. **Where this file says otherwise further down, 1f wins, then 1e.**

✔ is the user's. The rest is a proposal, and every number is a first guess and a setting. **This is a plan: "exists" means in the battle build today, "change" and "new" are still to be built.** It wins over older key lists. **A newcomer needs only left click, right click and Space.**

Games: **SC2** StarCraft II, **WC3** Warcraft III, **AoE2 / AoE4** Age of Empires, **RA2 / CCR** Red Alert 2 and C&C Remastered, **CoH** Company of Heroes, **DoW** Dawn of War, **GoH** Call to Arms: Gates of Hell, **BAR** Beyond All Reason, **TW** Total War: Warhammer. A game is named only where the key or action was looked up (section 7).

## 1. Orders and keys
**True all the time:** our people shoot by themselves at any bug in range ✔. Green squads open up early and badly. Veterans, and squads with an officer, let them come closer and hit more ✔. The bugs do nothing until attacked ✔, so **an attack order or one stray shot starts the war.** Only F holds them. **S, and the end of any move, bring automatic fire back,** unless F is on.

| Order | Key | What the troops do exactly | Guns | Same in | Ours |
|---|---|---|---|---|---|
| **Move** | Right click, or M then click | Go there, fighting through bugs that stand in the way, then go on (v0.3.9). Then take cover, and automatic fire is back. Double right click on the same spot: go and don't stop | Section 3 | SC2, WC3 | Change: right click guesses today |
| **Line up there** | Right-drag | Section 6 | Same | TW, BAR, GoH | New ✔ |
| **Attack-move** | A, then click or drag | Advance and fight whatever they meet, half moving while half shoots. Veterans go closer before they fire | Follow behind, set up once in range | SC2, WC3, CoH2, DoW, AoE4 | Rule exists, key new |
| **Attack this** | Right click a bug, or A then click it | Follow it and fight until it is dead, shooting others on the way | In range: a short shoot. Else they say why not | SC2, WC3 | Exists |
| **Stop** | S | Drop every order and halt. Later they may shift to better cover or give ground | Stop firing at once, and stop packing up | SC2, WC3, RA2, CCR, CoH2 | New for squads |
| **Hold** | H | Use the cover here, never chase, never give ground by choice. Keep shooting | Finish this shoot, then start none by themselves. Label: *S stops, F holds fire* | SC2, WC3 | Change: guns stop at once today |
| **Hold fire** | F, on or off | Start nothing. Once they or a squad right beside them are attacked they fight freely until it is calm, then go quiet again (v0.3.9) | Start nothing by themselves. G still fires | AoE2 (F is "no attack") | New |
| **Patrol** | P, then click | Back and forth, fighting what they meet. With hold fire on they only walk and look. They refill when low, then go on | Stay: *guns don't patrol* | SC2, WC3 | New |
| **Fall back** | O | Run to the fall-back flag if one is set and it is safe (v0.3.2), else to the nearest trench or supply depot of ours, away from the bugs. With none, to headquarters. O again: one further | Pack up and leave. The label shows the seconds | CoH1, CoH2 (theirs goes to base) | Change: was T (Build 4), before that B |
| **Direct control** | T | Take one man (or a vehicle) by hand. T: through his eyes; T again: over the shoulder; T a third time: back to commanding. Esc also leaves. Inside: W A S D, mouse, Shift sprint, C crouch (C while sprinting: slide), Z prone, R reload, G grenade, Space vault, middle click orders the squad. v0.1.1: every key but Esc can be changed on the Keys page; 1-9 no longer switch men; T takes the man or vehicle under the mouse, else the man in hand, else a random man of the squad in hand | Vehicles: the gunner's sight, then the chase camera. The howitzer tank and the Sower: their top-down aim view, then the chase camera. The Construction Vehicle: the cab, then the chase camera | Call to Arms | New (Build 4) |
| **Research tree** | I, or its button | Opens the research tree: cards, prerequisites, a queue | | Factorio | New (Build 4) |
| **Hide the interface** | F10 (unless changed in Menu > Keys; function keys only: F3-F8, F10) | For pictures. The same key or Esc brings it back | | | Build 3; rebindable Build 4 |
| **Face this way** | Right-drag that starts **on** a selected squad or gun. Also a button | Turn on the spot, all of them the same way. Nobody leaves cover | Turn in place, slowly, without packing up | GoH (has the order, on R) | New |
| **Do this next** | Hold Shift | One order after another, up to 8 | Same: move, **then** shell | SC2, WC3, CoH, DoW, GoH, BAR | New for squads |
| **Fire** (v0.3.3: one word for G everywhere; was "Artillery") | G, then left-drag | Works with nobody selected | Shell along the line. G again: more shells | WC3, CoH2, DoW ("attack ground") | Exists |
| **Smoke** | G, then B or its picture | | A wall of smoke. It never starts the war | Ours | Change: was Shift+G |
| **Formation** | Z X C V, or buttons | Section 6 | Behind the infantry | AoE2: same four keys, partly other shapes | New ✔ |
| **Build** | B, then the letter on the tile; or Build on the command panel (bottom right), which opens the list above it | Each builder its own list: Engineers and the Construction Vehicle everything researched, in one list (v0.1.1); workers trench line, bank and Deconstruct. Rifle squads (v0.3.3): **Build (B)** opens their own list with the trench line already in hand (so B then a click digs a trench); barbed wire is the other tile (their engineer builds it). Putting the tool back (right click or Esc) closes a squad's list too, so the squad takes orders again at once. Headquarters and works: what they make, on their own panels | | SC2, WC3, DoW | Build 5: per builder; v0.1.1: one list, no tabs |
| **Meeting point** | Select a building, right click | New people go there. F works on the building too, and new people copy it | Same | SC2; AoE2 and WC3 on other keys | New |
| **Back to the computer** | Ctrl+U, or its button | Label: *the computer commands them*. Before the war they stay inside our own ground, keep hold fire and never advance | Find their own targets. Before the war, none | Ours | Change: U today, and it may send them to the front |
| **Hand to the commander** (Build 3, item 21) | In a war: Ctrl+U or the Commander button opens a strip: Advance or Defend. Advance then asks for one click on the ground (right click: its own goal). Ctrl+U twice repeats the last choice | Squads, Engineers and Sowers. Teal C badge on their cards; its lines and arrow on the ground and map; one status line above the squad bar | Advance: dig a line, man it, then dig the next one further on. Defend: hold and strengthen. Build 5: Defend at the base digs a base line all round it, in depth; Advance leaves a quarter at home. Never spends, never makes troops. **Any order you give a squad takes it back;** Take all back gives back every one | Ours | New ✔ |

**Hold fire is never lost by accident.** Being attacked only **suspends** it: they fight back, and it returns by itself once it is calm (v0.3.9). If some selected squads hold fire and some don't, F turns it **on** for all. Only a second press turns it off.

**Removed in v0.1.1: starting the war no longer takes one second; every order is instant.** What it was: until it had begun, every order that attacks needs the button **held on the target for one second** while a red ring fills. It is the gesture we already use for firing near our own people.
- **Right click on a bug:** hold it. A short click only sends them near, stopping where they won't open fire.
- **A, G, or a patrol that passes bugs:** hold the left button. After a drag, let go first, then hold on the line. Let go too soon and nothing is sent.
- Afterwards everything is instant. It can be switched off.

| Finding things | Key | Same in | Ours |
|---|---|---|---|
| Save a group / pick it / go there | Ctrl+1 to 9 / 1 to 9 / twice | SC2, WC3, RA2, CCR, AoE4, CoH2 | Exists |
| Add the selection to a group | Shift+1 to 9 | SC2, AoE2, AoE4, CoH3 | Change: today it adds the group to the selection |
| Whole army, guns too, not Engineers | Ctrl+A | TW; AoE4 (on screen) | Change: no guns today |
| Next idle Engineers / next idle squad | full stop / comma | AoE2, AoE4, DoW | New |
| Next kind in a mixed selection | Tab | SC2, WC3, AoE4, CoH2 | New |
| Headquarters (the ship) | Home (v0.1.1; alerts and "last alarm" are gone, Backspace is free). In a plain battle Home goes to the fighting | SC2, WC3 | Exists (war) |
| **The whole map** | L, or Esc to close | Ours | Exists (war) |
| Save a view / go back to it | Ctrl+F5 to F8 / F5 to F8 | SC2 (saving found for F5 only) | Exists (war) |
| Save the war quickly / back to that save | Ctrl+S / F9 | Ctrl+S in most programs; F5 belongs to the views above | Exists |
| Show everybody's orders and health | Hold Alt | SC2 (health); TW uses Space | New |
| Show every building's label | Hold Alt | Factorio (alt-mode) | New (Build 3) |
| Join selected squads into one / split a joined squad | J / K (both layouts; one kind only, any number) | Ours | New (Build 3) |
| Hide the interface for pictures | F10 unless changed in Menu > Keys, function keys only (that key or Esc brings it back) | TW uses K | New ✔ (Build 3, item 3; rebindable Build 4) |

**Key precedence (Build 3).** When one key could mean two things, the first of these that is active takes it: **Hide-interface mode** (F10 unless changed in Menu > Keys; function keys only. Only that key and Esc work; camera, pause and speed keep working), then **the build bar** (a line being drawn), then **the hands** (orders: Shift queues), then **the menu** (Esc). Shift = queue an order, and held it shows ghosts of where squads on their way will stand; Alt = show orders and health, and every building's label.

Building labels show when the mouse rests on a building; an amber ! marks ours with a problem.

**F12, developer panel (Build 3):** the Cheats tab in a war has *Teach the hive*, one button per lesson (smoke, soak waves, Flame bugs, gas, HE), to see what the bugs learn without waiting.

**Left out on purpose (when commanding):** guard, crouch and prone, grenades by hand, reinforce. Our people do most of it themselves. Crouch, prone and grenades by hand exist only in direct control (section 1b).

## 1b. Direct control (Build 4)
**The owner's ask (5 December 2026):** *direct control, the same as Call to Arms.* Take one man or one vehicle by hand; everybody else goes on fighting by themselves.

**T cycles three views.** Rest the mouse on one of our men or vehicles (or select a squad) and press T. v0.1.1: T takes the man or vehicle under the mouse, else the man clicked last, else a random man of the squad in hand.

| Press | A man | The Ox | Howitzer tank, the Sower |
|---|---|---|---|
| T | Through his eyes | The gunner's sight | Its top-down aim view |
| T again | Over the shoulder | The chase camera | The chase camera |
| T a third time | Back to commanding, the view where you left it | Same | Same |

**Esc** also leaves. The Construction Vehicle (the Plough until v0.1.1) is driven from its cab, arm stowed: it works only when let go. **Can't be taken** ("It can't be driven"): workers, the wounded and the asleep, men in a room or on a truck (leave it first). v0.3.2: a gun pit's crew give the pit by hand, and men inside a bunker the machine gunner's sight (1h.4). Taking a man takes his squad, and his whole joined band, back from the AI commander.

**A man (infantry)**
| Key | Does |
|---|---|
| Mouse | Look |
| Left button | Fire. A rifle fires once a click; a machine gun and a flamer while held |
| Right button | Aim down the sights: the view narrows and eases in, the crosshair hides. Each shot kicks the aim up a little and it comes back |
| W A S D | Walk |
| Shift | Sprint (it stands him up) |
| C / Z | Crouch / lie down (each press switches it) |
| C while sprinting | Slide (Build 5): a short fast slide that ends crouched; Shift stands him up |
| R | Reload |
| G | Throw a grenade where you look. Look higher to throw further |
| Space | Vault out of a trench, or into one he stands on |
| Q or the wheel | The launcher man raises his rocket tube. His sight finds the range: the rocket comes down where you look |
| Middle button held | Ghosts show where the squad would stand at the crosshair. Let go: they go there and stay until you walk back to them |

His squad follows when he walks more than 15 m from them. If he falls, you go into the next man of his squad, then of his band. With nobody left you are back in command. **Your rounds can hit our own men** in your line of fire. With the rocket tube up, anyone of ours within 3 m behind it is hurt: red strokes on the ground mark the danger.

**Vehicles: the Ox (battle tank)**
| Key | Ox |
|---|---|
| W A S D | Drive: A and D turn on the spot |
| Mouse | The turret and gun turn at their own speed; a ring shows where they are going |
| Right button | Scope (12 degrees), from either view |
| Left button | One round a click. It says why not: loading, no shells |

**The Sower (rocket truck, Build 5)**
- First T: its aim view. Two rings (least 150 m, reach 900 m), the rack's line, the oval where the rockets may land (red when ours are in it or near), the arc, and by the cursor metres, seconds, rockets and one word. A red wedge behind the truck when ours stand in the back-blast.
- **Space:** legs down or up. It fires only stopped with its legs down, and drives only with them up.
- **Hold left:** ripple, one rocket every quarter second. Drag the cursor while it fires and the salvo walks. The rack turns only a little: past that it says "Turn the truck".
- Right-drag moves the view. W A S D drive.
- Second T: chase camera; hold left ripples at the crosshair. The HUD shows 16 rocket marks, the reload bar, the legs and speed.

**The Construction Vehicle (was the Plough):** W A S D drive it, arm stowed; a plain screen with speed, the hull arrow and one word. T again: chase camera.

**The cargo truck (v0.1.1):** point at it and press T. W A S D drive it; it keeps its job and load and goes on when let go.

**The howitzer tank's aim view**
- The cursor on the ground is the aim point; the turret follows it at its own speed.
- Two rings: the least range (120 m) and the reach (700 m). A circle where the shells may land, an arc of the shell's flight, a thin line where the barrel points.
- By the cursor: distance, flight seconds and shells left, red when it can't fire, and one word: Moving, Settling, Turning, Loading or Ready.
- **Right-drag moves the view; the gun keeps following the cursor.** Edge, arrows and wheel work as always.
- **Left click fires, only when it is stopped and settled** (2 s). W A S D drive it.

**While you drive**
- Speed is 1x. **P** (or Pause) pauses, because Space vaults.
- The order keys do nothing. F9, F11, F12 and the hide key still work.
- The mouse is caught. Esc, the menu or Alt+Tab let it go; a click in the window catches it again (that click doesn't fire).

## 1c. Research, works and power (Build 4)
*Gone since v0.1.2: the Works and Power tabs, belts, inserters, electric machines, poles, pipes, pumps, boilers, steam engines, the power view and the sonic fence. Only the research tree, the hide key and the menu lines below still hold.*
- **I**, the Research button, or the ship's "Research tree" button: the research tree. Drag to move it, wheel to zoom, click a card. Green: known. Amber: can start now. Red: needs something first. The card's buttons: **Research** (adds it, and what it needs, to the queue), **Research this first**, **Take it out of the queue**. The queue runs along the top. I or Esc closes it.
- **Build bar tabs: Buildings, Works, Power.** *(v0.1.1: the tabs are gone; one list, section 1e.)*
  - **Works:** belt, inserter, electric mine, electric furnace, hand furnace. **Belts: click and drag on the grid**; the path bends once, like an L. Dragging over a belt turns it your way. **R turns** an inserter, belt or machine a quarter while its ghost is in hand, **Shift+R** back. **Deconstruct** (U, or the button on every tab): see 1d. The hand furnace moved here from the Buildings tab.
  - **Reading a belt:** amber arrows moving = running; grey and still = no power; dull amber and still = stuck (full at the end). Rest the mouse on a belt or inserter for what it carries and why it stops. Alt (or the Works tab) shows belts green or red by power.
  - **Power:** offshore pump (only on a shore; R so its arrow faces the water), pipe (drawn as a line), boiler, steam engine, small, medium and big poles. **Poles: click for one, hold and drag for a line.** Poles come down with Deconstruct (1d).
  - **The power view** comes by itself while a power thing is in hand or chosen, or the Power tab is open. **Hold Alt** to see it any time. Each pole's square is tinted by its grid; steam engines say "Grid: 640 of 900 kW".
- **Sonic fence** (research "sonic fence"): drawn as a line, like a trench. Its thump posts need power from a pole, so run poles along it (Alt shows their squares). The ground line is orange where the fence holds and grey at a gap; a dull cap means no power.
- **Hide the interface:** F10 unless changed in Menu > Keys (function keys only: F3 to F8, F10).
- **Menu > Graphics > Gore:** Off, Less or Full (Full at first). **Menu > Sound:** a slider each for Master, Effects, Music, Interface, Ambience and (v0.3.10) Aircraft: their engines, passes, starts and falls. Their guns and bombs are Effects.

## 1d. Build 5 (v0.1)
**Selecting**
| Do | Happens |
|---|---|
| **Click or box** riflemen or Engineers | Only those men. Never those inside an aircraft (v0.3.10): they are taken by their card, number or own sign. Shift adds or takes out. A squad's card or map icon takes the whole squad. Broken (running) men have no white circle and can't be picked |
| **Any order to loose men** | *v0.1.1: no longer; the man ordered stays in his squad (1e).* Build 5: they split off first as a new squad ("3 men split off as Squad 14"); their old squad keeps its orders. Men in a bunker, truck or hospital: "Get them out first" |
| **Ctrl+number** on loose men | A new squad on that number. Over 9 men: several squads joined as one band. Riflemen and Engineers together: two squads on the same number. On whole squads it still saves a group |
| **Ctrl+click** a man | Every man of that job on screen (riflemen, gunners, Engineers ...). **Shift+Ctrl+click** adds them. On a gun, truck or Construction Vehicle: every one of that kind on screen |
| **Double left-click** a man, card or map sign | Selects it and the camera **follows**. Moving the camera, a jump (map, Home, a number twice) or Esc stops it |
| **Double right-click** | The same order, **forced**: no stopping for cover, no breaking off, no going to ground until they arrive. Orange ghosts and line. Broken men still run |
| **Right-drag a Ring** | The start is the middle; the drag sets the size ("Ring 24 m"). Every formation's men take the nearest cover near their place. A drag with many squads is one shape for all of them, the whole length |

**The command panel** (bottom right). *v0.1.1: every kind has its own panel (1e).* Build 5: the header is the name only. *v0.3.3: three buttons to a row, the key in each corner, every order in the same place on every panel; switches (stances, formations, crate kinds, the Ox's shells) sit on slim rows under the grid; one Build (B) for every builder; see 1i.2.* **Build opens the menu above the panel.** No Back button: click off the unit. Cards above the grid show each picked man: job, rank, health, ammunition, kit; click one to take only him. The Plough: Move, Stop, Hold, Build. The Sower: Move, Attack move, Stop, Hold, **Fire** (v0.3.3; was "Fire mission"). Guns and tanks: no Build. Workers: Build and Deconstruct (they go where the work is).

**Building**
| Do | Happens |
|---|---|
| A building in hand | Its ghost: green where it may go, red with the reason where it can't (what is in the way is outlined), amber where it would wait for goods |
| **R / Shift+R** | Turn it a quarter one way / back |
| **Hold left and drag** | *v0.1.1: no rows; Shift+click places more, hold right and drag aims (1e).* Build 5: a row of that building |
| Place it without the goods | It waits as an amber ghost with a flashing **!** while its goods are short; rest the mouse on it for what is short. It is paid when the builders start. Once the goods are there the **!** goes and the hover says "Waiting for builders" |
| Outside the **influence** | Refused: "This area is outside your influence, build more buildings nearby to expand influence", and the edge shows on the ground. Trenches, banks, bunkers and gun pits may go anywhere |
| Locked | Grey, "Needs research: ..." |
| **U** (Deconstruct) | Drag a square. **Where the drag starts decides:** on a wreck, only wrecks; on a kind of building, only that kind; on empty ground, everything of ours (never the ship). A click marks one; a click on a marked thing unmarks it. Workers take it down; part of the price comes back. Outlines and waiting ghosts are cancelled at once. Wrecks are cleared |
| Engineers selected, mouse on an outline or something hurt | **Hammer:** right-click and they build or mend it, however far. On a hurt vehicle: repair |

**Vehicles**
| Do | Happens |
|---|---|
| **G** with only Sowers selected, or **Fire** (v0.3.3; was "Fire mission") | Click a spot, or drag a line to walk the salvo. It turns to face it, puts its legs down and ripples. Hold fire makes it wait |
| A vehicle selected, mouse on our repair depot | **Wrench:** "Repair here" |
| **T** on a Sower or a Construction Vehicle | Section 1b |
| A truck, Sower or Construction Vehicle hurt | Thin grey smoke over it, thicker when nearly dead; a new wreck smokes black for about a minute |

**First person:** the commander's side panels, build bar and map hide; **T** back to commanding brings them back. **C while sprinting** slides. v0.3.1: if a Biter snaps your weapon, the screen says "No weapon": walk to an ammo crate, supply depot or the ship and stand still there; it says "Re-arming", and after a few seconds you hold a new one. (Not in yet: the launcher's tube in your hands, and first-person arms for anyone but the rifleman: the others use their own body's arms.)

## 1e. v0.1.1
**The owner's rule (6 December 2026):** *"A click on the squad icon selects the entire squad a click on a single man selects the single man. If you order a single man the single man takes the order if you click the squad icon and try to order it the whole squad takes the order, its simple really."*

**Selecting**
| Do | Happens |
|---|---|
| **Click one man** | Only he is selected. An order goes to him alone. He stays in his squad and on its card: nothing splits off |
| **Click a squad's card** (or its map sign), or box round all of it | The whole squad, in its shape. Its order goes to everyone, and a man ordered alone comes back into the squad's order |
| **Several single men**, then an order | Each takes it alone, side by side at the spot |
| **Ctrl+number** on loose men | The only way to make a new squad. No "brings them back" line. The number twice: the view goes there |
| **T** | The man clicked last |
| **Shift+order** to one man | Queued after what he is doing, as for a squad (up to 8; numbered on the ground). Without Shift his queue goes; an order to his whole squad takes him back |
| **Click a cargo truck** | Only it. Shift adds or takes out, Ctrl every cargo truck on screen, a box over trucks alone takes them, twice follows it. Taking anything else lets them go |

A man alone takes Move, Attack, Patrol (back and forth), Follow (keeps within 6 m), Hold, Stop, Fall back, Face and Hold fire. Build, Join, Commander and a bunker's seats go to his whole squad. One man selected: "One man.  Right click: go there" (v0.1.1b: hint lines name no keys; Ctrl+1 to 9 is on the Keys page).

**Command panels, one per kind** (each button: icon beside the word, key in the corner; full table `CONTRACTS.md`, v0.1.1)
| Kind | Buttons |
|---|---|
| Rifle squad | *v0.3.3: see 1i.2.* (v0.1.1: Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Trench, Build, Join, Split, Commander; formation row Auto, Line, Loose, Column, Ring. The squad's list holds trench line and barbed wire, no ammo crate) |
| Engineers | Move, Attack move, Stop, Hold, Build (v0.3.2: Land mines), Deconstruct |
| Construction Vehicle | Move, Stop, Hold, Build, Deconstruct |
| Workers | Build, Deconstruct *(v0.3.2: and Back to work; labourers are picked one by one and sent with a right click, 1h.2)* |
| Sower | Move, Stop, Hold, Fire, Hold fire |
| Battle tank (Ox) | Move, Attack move, Stop, Hold, Hold fire |
| Howitzer tank | Move, Stop, Hold, Fire, Hold fire |
| Guns | Fire, Stop, Hold fire |
| CX-12 Troop Transport (v0.1.2; it carries one squad and no goods) | Move (M, or right click), Stop, Unload, Reverse, Face, Tow (End, then a click on a packed gun) |

**Finding things**
- **Home: the headquarters (the ship).** The alerts box, its button and "last alarm" are gone. Backspace does nothing.
- A press on the small map takes the view there, even while following.
- No hold before the war: every order is instant. The red marks where men would open fire by themselves stay.

**Building**
| Do | Happens |
|---|---|
| **B**, or Build on the panel | One list, no tabs: only what research has unlocked; unpaid kinds show (they wait for goods). Most used first. Picture tiles with prices; rest on one for its card |
| **Click** | Places one and lets go |
| **Shift+click** | Places one and keeps it in hand |
| **Hold right and drag** | Turns the building's front (door arrow) to face the drag, any angle (a quarter at a time on a yard's grid). Let go: it stays turned |
| **Quick right click** | Puts it back |
| **R / Shift+R** | A quarter turn one way / back |
| Trench lines, banks, wire, traps | Still drawn as lines |
| A mine off its ore | Red, "No ore here"; nothing is ordered |
No rows of copies by dragging.

**Keys page**
- Only keys you can change: the commander's, then "Direct control". No Commanding / Looking lists.
- "Camera control:" two key pictures (arrows; W A S D), the one in use lit. **Reset to default keys** at the bottom.
- Gone: "Before the war: hold one second to start it", "Drag with one squad: only point the way they look", "Hints by the cursor" (hints are always on; a drag lays the shape out).
- Keys can also be Space, Shift, Ctrl, Alt, Tab, Backspace, Home, End, Insert, Delete, Page Up, Page Down and the arrows. The commander's deeds refuse Shift, Ctrl, Alt and the arrows. Esc while listening cancels.
- **Panning speed (%)**, 25 to 200 (start 60): arrows, W A S D and the screen edge alike.

**Direct control keys** (Keys page, "Direct control"; the same in both layouts)
| Deed | Default |
|---|---|
| Forward, Back, Left, Right | W, S, A, D |
| Sprint | Shift |
| Crouch / Lie down | C / Z |
| Reload | R |
| Grenade | G |
| Vault (the Sower: legs) | Space |
| Launcher | Q |
Esc always leaves; P pauses. They may share a key with a commander key (they act only while driving), never with Esc, P, Pause, F9, F11, F12, the hide key or T. **1-9 no longer switch men.** The hints on screen show your keys. Every vehicle can be driven: cargo truck, Sower, Construction Vehicle, Ox, howitzer tank.

## 1f. v0.1.2
**Built (v0.1.2, 7 December 2026; never run by an agent):** every key below works in both layouts and can be changed on the Keys page. The owner's rules: E entrenches only with a squad selected and then never turns the view; a key clash must be settled before carrying on, so no deed is left without a key; building keys by position, a second page past twelve; Reverse is a button and key only; no per-kit buttons; Tab works as before.

**New keys** (Classic / W A S D)
| Deed | Keys | What it does |
|---|---|---|
| Entrench | E / E | Soldiers or Engineers selected: one trench round them in their formation's shape; one man alone: a foxhole. Shift+E: once there. Nothing selected: E turns the view |
| Stand, Crouch, Lie down | [ ] \ / the same | The squad's stance. Set crouched or lying, a one-click move walks crouched or crawls; otherwise men stand up and run |
| Get crate | W / ; | Then a click on a supply depot (or a crate on the ground): four men fetch it |
| Unload | D / ' | Crate carriers: then a click where it goes. Transports: everyone out over the tailgate |
| Reverse | Delete / Delete | Then a click: the vehicle backs there, nose kept. Works with Shift |
| Same building | Backspace / Backspace | Over one of ours: that kind in hand, facing the same way |
| Floor up, Floor down | PageUp, PageDown | A chosen building with floors: the cut steps a floor |
| Pack up gun | Insert / Insert | The chosen pit's gun, or the battery's |
| Tow | End / End | Transport, Construction Vehicle or Ox: then a click on a packed gun |
| Kit | N / N | The kit panel of the man clicked (a squad: its sergeant). In direct control too |
| Next idle labourer | / (slash); Ctrl+/: every idle labourer | v0.3.2 (1h.2): the camera goes to him |
| Next idle building | ' / keypad point | |
| Drop last waypoint | Enter / Enter | Strikes out the last waiting order of each group or man in hand |

**Camera deeds** (now changeable; the same in both layouts): Turn left Q, Turn right E, Reset view `, Look at selected F3, Follow F4, Camera spots F5 to F8 (Ctrl+F5 to F8 keeps one).

**Mouse**
- **Right click a bug:** the squads in hand engage it. **Right click a Warren, the Hive or one of our enterable buildings:** go in (clear, or take the windows). **Double right click a Warren's wall:** breach it (charges).
- **Several whole squads, one plain right click:** a line across the way, each squad beside the next, facing the way they go. A drag still lays the line by hand.
- **Right click a numbered waypoint:** strike it out; **right-drag it:** move it. **P, then Shift+clicks:** a patrol loop.
- **Ctrl+click a building:** every one of that kind on screen. **Ctrl+number** with a building chosen keeps it on the number.
- **Alt:** health bars, paths and queues for all. **Hover a man:** his job in a few words.

**Command panels** (an icon beside each word, key in the corner)
| Kind | Buttons |
|---|---|
| Rifle squad | *v0.3.3: see 1i.2* (14 buttons and three switch rows) |
| Engineers | Move, Attack move, Stop, Hold, Build, Deconstruct, Entrench, Mend (v0.3.2: the Mend box) |
| Construction Vehicle | Move, Stop, Hold, Build, Deconstruct, Reverse, Tow, Mend (v0.3.2) |
| Labourers | Build, Deconstruct, Back to work (v0.3.2) |
| Sower | Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Face, Reverse, Fire |
| Battle tank (Ox) | Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Face, Reverse, Tow, Fire |
| Howitzer tank | Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Face, Reverse, Fire |
| Guns | Fire, Walk, Hold line, Stop, Hold fire, Pack up, Set up (v0.3.2: Walk, Hold line; the word is Fire, 1i.2) |
| CX-12 Troop Transport | Move, Stop, Unload, Reverse, Face, Tow |
| Spotlight | Point, Sweep |
| A works | Recipes, Stop production; a Home or Bunkhouse: Improve |

**Building**
| Do | Happens |
|---|---|
| **Hold left, drag, let go** | Placed where the press was, its front turned to the drag. A quick click places it as last turned |
| **Shift** as you let go | Another stays in hand |
| **Right click** | Puts it back |
| **Tab** in the build list | The next twelve; every building has a letter by its place |
| **Ctrl+C**, drag; **Ctrl+V** | Copy our buildings; place the last copy. R / Shift+R turn it |
| **Ctrl+Z** | Undoes the last placing, line piece, paste or Deconstruct box, if not begun |
| **R** over an unstarted outline | Turns it a quarter |
| Right click a make tile | Repeat (none waiting) / take one back / stop repeating. Shift+click queues five |
| Ore Mine in hand | The found fields' edges light up; its middle must be on the ore |

**Keys page:** a heading for the commander keys. Taking a key another deed uses opens a box: "G is used by Artillery", then "New key for Artillery"; **Keep** appears only once that deed has a new key, **Back** undoes both. Also: Edge panning, look speed, invert look, zoom speed, small map size.

**Gone:** Ctrl+right click for reverse, "Back to work" (End) for trucks, the alarm keys, the tutorial.

## 1g. v0.2.1: playing the bugs
**Built (v0.2.1; never run by an agent):** a war chosen as the bugs on the New Game page. The words on screen are the bugs' own (data/bug_names.json; the owner may change any of them). Every bug order lands at once.

| Where | What | What it does |
|---|---|---|
| A household in hand | Move, Attack, Stop, Hold, Fall back | As for a squad. With no Beadle it takes orders only inside the circles; outside it says "Out of reach: no Beadle" |
| | Add a Beadle | One is grown at the nearest place and walks to the household (its price beside the buttons). With one, the household takes orders anywhere |
| | Add a Chrism *(v0.3.1)* | One Chrism (our men call it the Medbug) is grown and walks to the household; it heals the household's hurt. Up to 10 a household; its price under the buttons |
| | Double right-click *(v0.3.1)* | The same Move or Attack as a charge: "Charging" on the label, a solid orange line. No cover, no going round danger, no holding, no falling back, no tunnels: straight in. A Move's charge ends when they get there; an Attack's when the fight there has been quiet 10 s. One right-click: they use all their sense |
| | Patrol *(v0.3.2)* | P, then a click: to and fro between where it is and the click, fighting what it meets. Shift+clicks add points, up to six, looping. Any other order ends it |
| | Grow a Lych *(v0.3.3)* | One Lych (our men call it the Pit bug) is grown at the nearest place and walks to the household, once the lesson Lychs is learnt. Up to 3 a household; its price under the buttons. "Not learnt yet", "No room" |
| | Lie in wait *(v0.3.3)* | Then a left click on the ground: the household's nearest free Lych walks to a point out of their reach, digs in and goes under to lie there. It strikes by itself. "No Lych free", "Not there" (a trench, a building of theirs, water) |
| | Summon *(v0.3.2)* | One of its Beadles rears up and summons where it stands; after a few seconds the nearest household at rest within reach comes up through the ground beside it. Kill the Beadle first and nothing comes. "No Beadle free", "Summoned lately", "Busy" |
| | Found here | Then a click on a field the bugs have found: the household goes there and founds a colony (its Burrow and its Comb) |
| | Dig | Then a click where it goes under (on a lone bug hole: that hole) and a click where it comes up |
| | Back to the swarm | It goes home and looks after itself again |
| B, or Grow in the corner | The grow bar | Seam, Gardens, Burrow, Comb. Placing as for our buildings (hold and drag to turn, Shift places more) |
| The Great Comb or a Burrow in hand | Raise a household | A tile for each shell, Mixed, and once Tapers are known the Taper household switch; *(v0.3.3)* once Vergers are known, the Verger tile (at the Great Comb only) and "Vergers 1 / 2" under its counts. Click a waiting household to take it back |
| Another bug building in hand | Take back | Not grown yet: all back; grown: half back |
| I, or Lessons in the corner | The lessons page | Points from bodies carried home. Learn under each card, lit when it can be learnt; one at a time |
| The swarm (corner) | The Hive at a glance | Households, bugs, Beadles, cut off, out of reach, places, Combs, points, stores; a click on a place looks at it |
| The red line under the top bar | Households out of reach | A click looks at the first |
| The line "A household joins another" (v0.3.1) | A weak household's bugs ran to join another | A click looks at where they run. The household they joined takes its place in hand and in the number groups |
| Esc or right click | | Puts Found here or Dig away |

**On the ground:** the link's circles (purple), each household's Beadle circle (amber), a dim ring over a chosen household with no Beadle, and a red cross under the mouse where an order would be out of reach.

## 1h. v0.3.2
**Keys settled by the v0.3.2 contract (each acts once its track lands):** **Y** (Classic) or **Caps Lock** (W A S D) lights the call bar for calls from orbit; while it is lit **1 to 4** pick a call (not the groups). While artillery is aimed (G), **Z** field, **C** walk, **V** hold line (they share the formation keys on purpose: the formations act only when nothing is aimed). **/** is the next idle labourer (Ctrl+/: all). The bug player's household **Patrol** stays on **P**. No other new keys: every other new thing is a click or a panel button.

Each track writes its own part below, under its own heading, and nothing else in this section.

### 1h.1 v032-playtest: the map, the hand, the speed
- **The compass** sits just above the small map's top-right corner, off the map, so every spot of the map takes a click. Click it (or `): reset the view.
- **Orders on the small map:** the attack-move key then a left click attack-moves there; G (or Fire) then a left click fires the guns there (if our own people are inside, the map says so: aim on the ground to hold the second); the Sower's fire mission then a left click. Right click with nobody selected and the ship or a troop building chosen: its meeting point (each one chosen with it too). The building panel's Meeting point button, then a left click on the map. Crates, Face, Tow and the bug player's Found and Dig still need a click on the ground.
- **The small map shows:** every group of ours always (squads bright blue, guns grey, vehicles larger, Engineers amber, the selected bone), a ring round each found field with a mine of ours on it, their places once seen (red rim; "Hive" beside it), bugs in sight bright and where they were last seen dim, a wider view box. A fight's mark fades over about 20 seconds.
- **An empty number key keeps what is in hand.** "Nothing on 4. Ctrl+4 sets it" and nothing else changes. A key is emptied only when its groups are all dead; a squad lying wounded keeps its number ("None able on 4").
- **A building in hand owns the left button:** a click where the pointer finds no ground (the sky) says "Not on the ground" and keeps both the building and the selection. Seen from far off the building's picture shows at the pointer, green, amber or red.
- **Slowed:** when the war slows fast time to 1x by itself, the speed you chose keeps a dim amber line under its button and a short word under the buttons says why: "Slowed: bugs in sight", "Slowed: fighting", "Slowed: losses". Picking a speed, pausing, + or - clears it.
- **Double-click a man's card:** he alone is selected and the camera follows him.
- **Key tips:** resting the mouse on a formation button, the compass, Research, Pause, a speed or Menu shows its key, nothing more.
- **"Hand to hand":** a squad whose men a bug struck in the last two seconds says so on its card (red).
- **The top bar's bug count is "Bugs in sight"** (seen now). **Records** add "Lost to" (bites, bug fire, glue, blasts, our own fire, carried off, in vehicles, falling walls; only those that took somebody), "Vehicles lost" and "Bugs seen" in the whole war; the end Numbers have them too. People lost counts people only.

### 1h.2 v032-workers: labourers by hand, idle labourers, research, the Mend box
**Picking labourers** (they were taken all at once before)
| Do | Happens |
|---|---|
| **Click a labourer** | Only he is in hand. **Shift+click** adds him or takes him out. **Ctrl+click**: every labourer on the screen (Shift: added). **Twice**: him, and the camera follows him |
| **Box** | The labourers inside. A box over soldiers and labourers takes the soldiers |
| **/** | The next idle labourer alone in hand; the camera goes to him. **Ctrl+/**: every idle labourer (the camera stays). Idle: nothing to do, or waiting where he was sent |
| **Idle labourers button** | The third button below the small map, with the count: click the next, Ctrl+click all. Its tip says the keys. Not for the bug player |

**Right click with labourers in hand** (the words by the pointer say what will happen)
| Under the pointer | Words | What they do |
|---|---|---|
| Ours marked for Deconstruct | Take it down | Take it down |
| An outline of ours | Build this (a trench or bank line: Dig this) | Build it, slower than Engineers (`builders.handBuild`); when it is done they go on to the next outline placed near them |
| Ore mine, farm, furnace, works | Work here | Join its crew, as many as it has room for; its crew number rises to take them |
| Supply depot, the ship, repair depot | Carry here | Carry goods to it: piles, a works' ammunition, what mines and farms dig, ammunition from other stores (a forward depot), rockets to a repair depot. Nothing to carry: they wait by it |
| A wreck | Clear this wreck | Clear it |
| Any other building of ours | Go here | Wait round it |
| The ground | Go here | Walk there and wait, each at his own spot |

Labourers sent by hand **keep that job**: the automatic share never takes them. They leave it when sent elsewhere, on **Back to work** (panel button), when the crew number is lowered below them, or when the job is gone. They still run from bugs, and go back after.

**The panel**: "Labourers: 5", then Build, Deconstruct, **Back to work**. A card for each labourer above it: his picture, or while he carries, the good and how many. The hover over a carrier: "Hauling 10 iron".
**Build with labourers in hand**: the build list shows what Engineers build, and the trench and bank lines. What you place is built by the labourers in hand (a line: from its first piece on).
**Crew number** on a mine, farm, furnace or works of ours: "Labourers 3 of 5" with **-** and **+** (0 up to its kind's crew). The automatic share fills it to that number; those sent by hand count first. At 0 it says "Crew set to 0".
**The ship's meeting point** on a site: new labourers go straight to work there; on a store they carry to it; on an outline they build it. The pointer says so ("New labourers work here").
**Research** moved behind another keeps what it was paid and how far it got; its bar stays. Taken out of the queue, its price comes back and its progress is lost.
**Mend box** (Engineers or the Construction Vehicle in hand): the panel's **Mend** button, then drag a square (or click: the buildings round the pointer). Every hurt building of ours in it is mended, nearest first, one after another (shared among the teams in hand; at most 9 for a team). **Shift** at let go: after what they do now. Right click or Esc: closed. No key.

### 1h.3 v032-field: mines, the fall-back flag, flares, depots
No new keys. Everything here is a click, a panel button, or something squads do by themselves.

| Thing | How | What happens |
|---|---|---|
| **Land mines** | Engineers: Build, **Land mines** (needs Research: charges). Draw it like barbed wire: a click lays the smallest belt | A belt of mines in two staggered rows, hidden from the bugs. A bug treads on one: it bursts (it hurts our men near it too). The bugs then know that part of the belt. Biters find mines by smell, dig them out and carry them home as iron. Engineers mend a belt (lays mines again) like wire |
| **Fall back here** | Panel of our finished trench line, bunker or supply depot: **Fall back here** | One flag for our side. Pressing it on another building moves it; on the flagged one takes it down. O, a squad's own fall back, broken men and gun crews go there first while it is safe. A flag shows on the building's map sign |
| **Flares** | Nothing to press | At night a squad that hears bugs it can't see fires a flare over them. It lights the ground round it for half a minute and sinks. Never while the squad holds fire. The sergeant carries two and takes more from our dead. **v0.3.9: shelved.** Nobody is given flares, so none are fired |
| **Running short** | Nothing to press | A supply depot's map sign has a stock bar: pale when fed, amber when running short of ammunition, red when empty. Its panel says "Running short" or "No ammunition" |
| **The squad's drill** | Nothing to press | The squad card says what the sergeant is doing: Breaking away, Firing a flare, Throwing smoke, Covering a rescue, Clearing a bug hole, Bounding, Engaging, Suppressing, Fighting a swarm, Taking cover |
| **Smoke when pinned** | Nothing to press | A squad pinned in the open throws smoke between it and the bugs, then breaks away (unless it was told to Hold) |

### 1h.4 v032-guns: Hold line, Walk, a gun by hand, the Ox's shells
**The G family (aiming the guns).** G opens the aim as before (the guns in hand, else every gun); G again: short, long, until stopped; Shift+G: smoke (a field only). While aiming:
| Key | Shape | What you do |
|---|---|---|
| **Z** | Field | As before: drag (or click) where the shells fall |
| **C** | Walk | Drag the **front**, let go, then move the mouse away from the guns and **click where the walk ends**. The steps and the time show ("9 steps, 3 min"); past the guns' reach the end turns grey and stops there. The squads you had in hand **follow** the walk, a field behind it, fighting as they go. A Walk can't be given on the small map ("Walk: on the ground") |
| **V** | Hold line | Drag where the shells should fall. The guns lay and wait; a dashed trip line shows further out. No shell is spent until a bug one of ours sees crosses it; then three quick salvos, then one every 10 s while they keep crossing. Stop, Hold fire or Auto lifts it. A Field or Walk given to holding guns runs over it, then the guns go back onto the Hold |

The guns' panel has **Walk** (C) and **Hold line** (V) beside **Fire**. Ours inside the mark: hold the button one second, as before; a Hold or Walk given that way fires even with ours inside, otherwise the crews wait. The Sower and the howitzer tank have **Hold line** too: press it (or **V** while their fire click is armed), then click a spot or drag a line; the Sower ripples its whole rack once when the line is crossed, the howitzer tank fires as the pits do. The Ox holds no line ("Gun pits only").

**A gun by hand (T).** T on a howitzer or mortar pit (on its crew, or the mouse on the gun): the howitzer tank's aim view at that gun. The gun turns to the cursor; **left click** fires one shell when it is laid and loaded (the crew make ready first); **Q** plain or smoke shells; right-drag moves the view. T again: low behind the gun. T a third time or Esc: back to commanding; the gun goes back to its battery.
T on a bunker of ours (on one of its men, or the mouse on it): the **machine gunner's sight** at its nest's slit. The mouse turns the gun across the slit's arc; **hold left** fires; right: the narrower sight; **R** reloads. T or Esc leaves. T on a squad's **machine gunner in a trench** sets his gun on the lip: the same sight, steadier, across 120 degrees; **W A S D** or **Space** lifts the gun off and he is ordinary first person.

**The Ox's shells.** Its panel: **Piercing**, **Blast**, **Smoke**. None lit: the crew choose (piercing for Shield and Tunnel bugs, blast for the rest, never smoke). Click one: they load it from now on; click the lit one: the crew's choice again. Shift+G on an Ox now fires smoke rounds on the spot. In its gunner's sight **Q** or the wheel steps the kind; changing the round in the breech takes half a reload ("Changing shells").

### 1h.5 v032-orbit: calls from orbit
The call tiles stand against the small map's right edge (only for the side playing the ship, in a war). Each shows its picture, its key number, and the time left until it is ready; grey when it can't be called (the tip says why and what it costs). *v0.3.3: each tile has its name and price under it, and a "Calls (Y)" label stands over them (1i.2).*

| Key or click | What it does |
|---|---|
| **Y** (Classic) / **Caps Lock** (W A S D) | Lights the bar for one pick (again: puts it out). Puts the guns' aim away. *v0.3.3: it goes out after a pick, on Esc, a click, G, or after 6 s* |
| **1** to **4** while the bar is lit | Picks a call (the group keys don't see them then). *v0.3.3: 1 to 9, as many as there are calls; the other numbers stay groups* |
| Click a tile | Picks that call, lit or not |
| Left click on the ground | Calls it there. Orbital shelling, Ammunition drop, Weapon drop: a click |
| Press and drag | Bombing run: press where the run starts, drag the way it goes (a short drag: away from the ship). *v0.3.10: the tile becomes **Strike** with your first Sparrow (1n)* |
| **Shift** with the click | Keeps the call in hand |
| Right click or **Esc** | Puts the call away. **G** (artillery) also does |

With a call in hand the ground shows where it lands, the man who will point it out, red rings on ours inside, and the seconds (or why not, in red). Once called, the nearest of our men who can see the spot points it out; the ship drops an orange smoke canister there, and a ring fills until it lands. Ours inside are hit too. If nobody can see the spot any more before the canister falls, it is called off and paid back. The bug player sees the smoke and the ring too.

### 1h.6 v032-bugs: the bug player's Summon and Patrol
**Our side:** no new keys or clicks. A patrol's Beadle that sees us rears up, comb fanned, feelers raised and shaking: hover it for "Summoning". Right-click it (Attack this), take a man with T and shoot it, or shell it. Too late and the ground heaves near it: shell the hole or get out. Hovering a patrol's bug says "Patrolling".
**The bug player (household panel):** **Patrol** (P, then a click; Shift+clicks add points, up to six) and **Summon** (a panel button, no key): see the household table above.

## 1i. v0.3.3
**Keys settled by the v0.3.3 contract:** no new key and no new deed. The calls key (**Y** in Classic, **Caps Lock** in W A S D) lights the call bar for one pick; while it is lit
**1 to 9** pick a call (v033-panel). With only guns in hand and nothing aimed, **C** opens their aim as a Walk and **V** as a Hold line (v033-panel; they stay formations with any squad or
Engineers in hand). The new bug player's buttons (Grow a Lych, Lie in wait, the Verger and Mourners tiles, the Flight panel, Grow) are panel buttons and clicks only.

Each track writes its own part below, under its own heading, and nothing else in this section.

### 1i.1 v033-playtest: the New Game page, the landing's keys, the small map, a full store
- **New Game page:** **Quick battle**, **Standard** and **Long war** at the top set the page's values (the matching one is underlined). Difficulty opens at Normal. The rarely used
  settings are under **More settings** (click to open or shut; shut, a line names what is changed there). **Play as** and **Begin** are on their own row at the bottom, always in sight.
- **Landing:** the rifle squads that land are on **1** and the Engineers on **2** (only keys still empty; Ctrl+number sets them again as usual). Not in a war played as the bugs.
- **Small map:** opens a few km round the view (its width written under it, at the left); the **wheel** over it goes closer or wider, out to the whole planet; **L** opens the planet.
  The view box is drawn under the ship, buildings and squads.
- **Top bar:** a store that can take no more says **full** in its rate's place (its tip too). The bug player's word is "brimming". No sound, no flash.

### 1i.2 v033-panel: the command panels, the Make bar, the call bar
**The command panels.** Three buttons to a row, the key in each corner, words on every button. Every order keeps its place on every panel: row 1 is always **Move, Attack move, Stop**
(an empty cell where a kind has no Attack move), then **Hold, Hold fire, Patrol**, then **Fall back**, then the kind's own main deed (**Build** for builders, **Fire** for guns and gun
vehicles), then the rest. **Switches** (stances, formations, crate kinds, the Ox's shells) are not orders: they sit on slim rows under the grid, behind a hairline, lighter (no plate until
the mouse is on one), the lit one underlined. A switch with a key shows it when the mouse rests on it. **G is "Fire" everywhere** (button, what it says, Keys page).

| Kind | Grid (three to a row) | Switch rows under it |
|---|---|---|
| Rifle squad | Move, Attack move, Stop / Hold, Hold fire, Patrol / Fall back, **Build (B)**, Entrench / Get crate, Unload, Join / Split, Commander | Stand, Crouch, Lie down / Auto, Line, Loose, Column, Ring / Cartridges, Shells, Rockets |
| Engineers | Move, Attack move, Stop / Hold, Build, Deconstruct / Entrench, Mend | none |
| Construction Vehicle | Move, (empty), Stop / Hold, Build, Deconstruct / Reverse, Tow, Mend | none |
| Labourers | Build, Deconstruct, Back to work | none |
| Sower | Move, Attack move, Stop / Hold, Hold fire, Patrol / Fall back, **Fire**, Hold line / Face, Reverse | none |
| Ox | Move, Attack move, Stop / Hold, Hold fire, Patrol / Fall back, **Fire**, Face / Reverse, Tow | Piercing, Blast, Smoke |
| Howitzer tank | Move, Attack move, Stop / Hold, Hold fire, Patrol / Fall back, **Fire**, Hold line / Face, Reverse | none |
| Guns | Fire, Walk, Hold line / Stop, Hold fire, Pack up / Set up | none |
| Transport | Move, (empty), Stop / Unload, Reverse, Face / Tow | none |
| Bug household, Flight | as before | its Beadle lines |

**Build (B) for a rifle squad** (was: B and a Trench button took the trench; a second Build button opened a list that never showed and held the order keys while "open"). B, or the Build
button, opens the squad's own list above the panel ("Build: rifle squad") **with the trench line already in hand**: B then a click still digs a trench. A click on the barbed wire tile takes
the wire instead. B again (or the button) closes everything; Esc and right click work as for any builder. The list's letters act only with nothing in hand, so B then R turns the trench.
Grey "Needs the squad's engineer" when the engineer isn't in hand.

**C and V with only guns.** With nothing aimed and only guns in hand (alone or with gun vehicles), **C** opens their aim as a Walk and **V** as a Hold line. With only Sowers and howitzer
tanks, **V** arms their Hold line (an Ox among them: V is Ring). With any squad, Engineers, the Construction Vehicle, loose men, labourers or a transport in hand they stay formations.

**The Make bar** (top left, under the top bar; humans only, never for the bug player or in Spectate). One small tile per thing the ship can make now (nothing locked by research), a gap,
then one tile per gun works of ours. No key and no words: rest the mouse on a tile for its card.

| Click | On a ship tile | On a gun works tile |
|---|---|---|
| Left click | Make one | Its panel opens (it is the building in hand; the camera stays) |
| **Shift**+click | Make five (war.json builders.queueMany) | |
| Double click | | The camera goes there too |
| Right click | Take the last one back; none waiting: keep making it; repeating: stop repeating | |

A ship tile shows how many wait, the loop mark when it repeats, an orange line under the one being made (the ship's panel now underlines it too), and is grey when it can't be made now.
A gun works tile shows what it makes and how far along; dim while nothing is chosen or it stood down. The bar hides with the research tree, Records, the big map, first person and F10.

**The call bar.** Each call is a cell: its tile (picture, key number, the cooldown's shade and clock), its **name** under it, then its **price** (red where the stores are short). The
cells stand in columns down the small map's right edge. A label **"Calls (Y)"** stands over them ("Calls (Caps Lock)" in W A S D).

| Key or click | What it does |
|---|---|
| **Y** / **Caps Lock** | Lights the bar **for one pick**: orange frames, larger orange numbers, an orange label. Again: out. It works with a build list open too |
| **1** to **9** while lit | Picks that call (only as many numbers as there are calls; the other numbers stay groups). The bar goes out |
| A click on a call | Picks it, lit or not. The bar goes out |
| **Esc** while lit | Puts the bar out (nothing else happens) |
| Any click (on the ground, a panel, the small map or another call), or **G** | Puts the bar out; the click or G still does its own job (a click on a call also picks it) |
| 6 seconds with no pick | It goes out by itself (interface.json calls.litSeconds; 0: never by time) |

A click on a call never also puts down a building in hand under it.

### 1i.3 v033-ages: ages and the Hive's growth
No new keys. **Our side:** the top bar's last cell shows the age (its picture and "Age 2"); hover it for the next step, its price and "At the ship". The research tree (I) is laid out by age,
a heading over each; an age's step is the card with the heavy frame and its number in the corner (Age 2, Age 3, Age 4: research them like any card). While a step is researched its
section's landing spot shows as an amber ghost beside the ship; nothing can be built there ("Landing here"), and our men step out of it while the section comes down. A section's
panel has no Deconstruct. Orbital shelling waits for Age 3 ("Needs Research").
**The bug player:** the top bar's last cell is the Growth ("2 / 4"; hover: the next work and the dead home it needs). The Grow bar lists the three works after the four kinds: pick the
next one and click in the Great Comb's ring to put its outline down (red with why where it can't: "Not enough dead home", "Grow the one before first", "Too far from the Great Comb");
Masons raise it. A grown work is never taken back. The Great Comb's panel and the swarm panel show the growth; a lesson that waits for a work says "Needs the" and the work.
**F12 (developer):** "Next age now" and "The Hive grows now" under Ages.

### 1i.4 v033-pit: the Pit bug
**Our side:** no new keys or clicks. A Pit bug lies under worn ground. Men near a man it takes pull him out by themselves (two pull, the rest fire); you can also right-click it
(Attack this), take a man with T and shoot, or shell it. While it digs in and travels, squads and listening posts feel it as a tunnel (the tremor mark). Settled, a faint ring of
cracked earth shows where somebody of ours looks: shell or burn the ring. Hovering one says "Pit bug" and "Digging in", "Burrowing", "Fighting", "Coming up" or "Spent".
**The bug player (household panel):** **Grow a Lych** (a button, no key) and **Lie in wait** (a button, then a left click on the ground; right click or Esc puts it away): see the
household table above.

### 1i.5 v033-hill: the Hill bug
No new key. Playing the bugs: once **Vergers** is learnt (lesson points), the Great Comb's panel has a **Verger** tile (its price and time on the card); "Vergers 1 / 2" says how many live, of the most. A raised Verger household is ordered like any household (Move, Attack, Hold, Fall back, Back to the swarm). Sent within 40 m of one of the men's trench or bank lines, its Verger takes that line, walks it and fills it; on its way it takes any line it meets ahead of it. Hold stops it where it stands (its blade still works there). Its hover says "Filling in" while it fills.

Playing the men: nothing new to press. A Hill bug walks along a trench line and fills it: men in the trench are thrown out to both sides, and the line is an outline for Engineers to dig again. Launchers pick it out by themselves and aim behind its head; hit it from the side, from behind or from above (shells, calls from orbit, mines).

### 1i.6 v033-bomber: the Bomber bug
No new key. Playing as the bugs, once the lesson "Mourners" is learnt, a place whose dig stands has a **Mourners** tile beside the households: it raises a flight of five Mourners
(queued like a household; "Flight" in the queue line). A flight takes **Move** (fly there and land), **Attack** (drop a stone on whatever has been firing there, home for another,
again, until told otherwise), **Patrol** (fly the round, drop on what is seen firing), **Stop** (land where it is) and **Back** (home to its roost); right-click on the map as for a
household. It lands at its roost to take a stone. Idle at its roost, two of a flight bring home the dead nobody can walk to, by themselves. The swarm panel says "Mourners" and how
many. Playing our side: nothing new to press; rifles and machine guns shoot Bomber bugs down.

## 1j. v0.3.4
**Keys settled by the v0.3.4 contract:** one new deed, **mend** ("Mend") on **K** in both layouts, shared by design with **part** (Split squad): it acts only with menders in hand
and no squad chosen, or with the build list open (KeyMap.SharedByDesign; v034-hand). With the build list open, **Shift+Tab** turns a page back (Tab still turns on). With one of our making
buildings chosen alone (no men in hand, the list shut), the build list's twelve letters **R T F G H J Z X C V N M** make its tiles in the order drawn, **Shift** + letter queues five; T and R
(an outline under the mouse) yield to them then (v034-hand). Playing as the bugs, **Ctrl+Z** takes back the last growing not yet begun (v034-hand). A line drawn by **press, drag, let go**
lays one piece (clicks unchanged). Every other v0.3.4 thing is a click, a right-click or a panel button: walls on the line tool, a gate or gun tower put onto a wall, squads right-clicked onto a
wall, Back to the ship (Workers panel), a Sky gun or a Gun nest or a Thatch taken by hand with **T** (as a gun pit; the Thatch drives with W A S D, held left fires). None of the twelve
letters is in W A S D; nothing takes a key of KeyMap.Reserved.

Each track writes its own part below, under its own heading, and nothing else in this section.

### 1j.1 v034-stores: stone, the Quarry, the Magazine, Goods yard, gather upgrades, labourers mend, Back to the ship
No new keys.
- **Quarry:** B, page Work. With it in hand only stone fields light up; elsewhere it says "No stone here". Its crew and carriers come as a mine's.
- **Magazine:** B, page Work. Click it to see what it holds. Right-click it with labourers in hand: "Carry here".
- **Goods yard, Deep shaft, Ploughed farm:** choose a supply depot, a mine or a farm, then its panel's **Improve** (as before).
- **Labourers mend:** labourers in hand, right-click a hurt building of ours: "Mend this" (they mend it slowly, for iron).
- **Back to the ship:** labourers in hand, the Workers panel's **Back to the ship** button. They walk to the ship and are gone; their beds are free. No key.

### 1j.2 v034-garrison: the gun tower, the Muster hall, the sections' jobs, the plated bunker
No new keys. **Gun tower:** right-click it with a squad chosen to send them in (as a bunker); "Leave" in its panel. **T** on the ring's gunner takes the ring by hand: it turns all
round, held left fires. **Muster hall** (and the Quarters): choose it; its panel's Make tiles click as the ship's (Shift: five, right-click: repeat or take one back), and the build list's
letters make its tiles; "Meeting point", or right-click the ground or a building. With several halls chosen a tile goes to the one with the fewest waiting. Each hall and the Quarters
has a tile on the Make bar: click takes it in hand, double click goes there. **Plated bunker:** "Improve" in a bunker's panel once Plating is known; the squad inside stays in.

### 1j.3 v034-walls: the wall, the gate, the Ridge
No new keys. **Wall** (build list): drawn like wire: click where it starts, click each corner, right-click to end; Shift straight, Ctrl no snap. All of it must lie inside our
influence ("Outside our influence"). It is built stretch by stretch by Engineers, labourers or the Construction Vehicle; a ditch is dug outside it and a step heaped inside.
**Gate** (build list): point at one of our walls and click: it snaps onto the wall, across it, facing out. Off a wall: "Put it on a wall". It opens for our men and vehicles and shuts by
itself when bugs come near; there is no button. Its label says "Sealed" when Glue resin holds it shut: send Engineers (Mend) to clean it.
**Men on a wall:** select squads and right-click on or near a wall: they go up on its step, facing out, along the whole joined wall (as a trench). **O** with the fall-back flag on a wall:
they fall back onto its step. **Mend** (Engineers) on a wall stands breached cribs again (once the gap is empty) and digs a filled ditch again.
**Playing as the bugs:** **Ridge** (grow list): drawn like a line; each end inside the Hive's circles or near a nest with a Psybug. Builder bugs grow it from its start; it costs
nothing. Take it back as any growing (it becomes turf again). Against our walls: Attack a wall or gate (the nest cuts it, Biters fastest), send a Verger household along it, Dig under it.

### 1j.4 v034-hive: housing warrens, the Cistern, the Listening floor, husks and ruins, Wide baskets
No new keys. Playing as the bugs, the Grow bar has four more cards: **Warren**, **Tall warren** (after the Hearth), **Cistern** (inside a link circle) and **Listening floor**, placed
with a click as every bug work; one Cistern and one Listening floor a place, six warrens a place. A card held over an unburnt husk of its kind jumps onto it and costs less. **Take back** on a
grown work gives back part of its price (all of it while it is still growing); only warrens grown as housing can be taken back. Masons mend hurt works by themselves while it is quiet.
Playing as us: **Deconstruct** dragged over (or clicked on) one of our ruins marks it, and labourers clear it as they clear a wreck.

### 1j.5 v034-sky: the Sky gun, the Gun nest
No new keys. Both are built from the build list like any defence (the Sky gun after the research "Guns against the sky"), and each gets its own crew when finished.
- **T** with the mouse on one of a Sky gun's crew: the Sky gun by hand. The mouse lays the guns (they follow at the crew's pace and never come below 8 degrees); hold **left** to fire;
  each round bursts at the range of the flyer nearest the crosshair. **Right** narrows the sight. **T** again: low behind the mount; **T** once more or **Esc**: back to command.
  The panel shows the rounds ready, where the guns point now (a ring), and the range the next round bursts at.
- **T** with the mouse on one of a Gun nest's crew: its machine gun by hand, across its arc only. Hold **left** to fire, **right** for the sight, **R** for a new belt;
  **T** or **Esc**: back to command.

### 1j.6 v034-thatch: the Thatch
No new key. **Making one:** once "Research: guns against the sky" is known, the gun works' Make bar has a **Thatch** card (it costs steel); it rolls out with three men aboard
to the meeting point. **Orders:** every squad order a vehicle takes (Move, Attack, Stop, Hold, Hold fire, Patrol, Back, Face, Reverse); squads can Follow it. It fires at flyers by
itself, on the move too; **Hold fire** keeps it quiet (and a quiet Thatch is not marked for the stones). **Fire** and the shell switches are off for it ("Fires only at flyers").
**By hand (T):** W A S D drive, the mouse lays the hood (it turns at its own pace, slower on the move), **held left** fires bursts; right narrows the view; T: the spotter's slot,
T again: the chase view, T a third time or Esc: back to commanding. The panel shows speed, rounds aboard, the word, the hood's angle and the range the next round bursts at.
Crewless, it is a wreck; if it is lost with its crew alive they get out. **The bugs** learn "Round the guns" (a lesson, bought with points when playing them) after losing Bomber
bugs to sky rounds: then their flights fly round the sky guns they have seen or felt instead of over them.

### 1j.7 v034-hand: reach rings, the fixed build list, time left, onto a wall and drag, the bug hand, the small fixes

| Where | Classic | W A S D | Does | Why no clash |
|---|---|---|---|---|
| Build list open | **Shift+Tab** | **Shift+Tab** | Page back (Tab: on) | Tab's other deed (next in selection) is not read while the list is open; Shift is tested first |
| Build list open (Engineers, Construction Vehicle or labourers), or Engineers / a Construction Vehicle in hand with nothing merged | **K** | **K** | The Mend box (the list closes for it; nobody to mend: "Choose Engineers first") | Shared with Split by design: anything merged in hand (squads or Engineers) splits instead; a squad's own list ignores K |
| A making building alone in hand (the ship, a works, the Muster hall; as the bugs the Great Comb or a Burrow) | **R T F G H J Z X C V N M** | same | Make its tiles in the order drawn, the letter in each tile's corner; **Shift**+letter queues five | No men in hand, so no order letter acts; T (first person) and R (turn an outline) yield; the panels take G and N before the guns' aim and the Kit panel |
| Playing as the bugs | **Ctrl+Z** (and Undo on the Grow list) | same | Take back the last growing not yet begun, all paid back | As ours |
| A line in hand | press, drag, let go | same | One piece from the press to the release (from the chain's end when the press is on it); the chain goes on | A press moved less than drawing.dragPixels (9) is a click as before; clicks now act on the release |
| A building of ours | double click | double click | Every one of its kind on screen (as Ctrl+click) | Units keep "select and follow" |
| The Great Comb or a Burrow in hand (bugs) | right click | right click | Meeting place: its new households walk there and wait | As our ship's meeting point |

No new key otherwise. Mouse only: a **gate** in hand jumps onto the nearest wall of ours under the pointer (within drawing.wallSnap 6 m), across it, its front away from the ship; a **gun tower** may stand on a wall
too, and takes a piece's end within 3 m (a joint). A free building in hand within drawing.edgeSnap 2.5 m of standing flush beside one of ours turns to its facing and lines up (move on to let go; R still
turns it). With a kind in hand its **reach** is drawn (guns' fire reach and least range, a fan where they turn only so far; the Sky gun's dashed sky ring; the spotlight's beam; stores, posts, the
fitting hall, the bugs' towers, floors and cisterns), and every one of that kind already ours draws it faintly. The build list keeps every kind on its own square (pages Work, Army, Defences; the
bugs' Places, Growths): a kind not researched yet is a dark square that says Needs Research (v0.3.5), so no letter ever moves. A site's label and panel say "Being built, 40%, about 35 s" and the label's bar fills. The building panel
says **Cancel** on a site not built yet (all paid back). The Keys page lists Mend under Building and the new fixed lines.

## 1k. v0.3.5
**Keys settled by the v0.3.5 contract:** one new mouse order, **Ctrl+right-click** on the ground with squads of ours in hand: **Fire here** (their riflemen, leader and machine
gunner fire at that spot for a while; any move ends it; v035-orders). It was free ("Gone: Ctrl+right click for reverse", 1g), it is not a key of KeyMap (Ctrl is a held modifier, the button
a mouse button), and it is the same in Classic and W A S D. Every other v0.3.5 thing is a click or a panel button: **Crew it again** on a silent Sky gun's or Gun nest's panel, **Plug** on the
calls bar, **Improve: Plated wall** on a wall's panel (or the Plated wall from the build list clicked on a wall of ours), **Take alive** on the squad panel (the free cell of row 5), then a
click on a bug Warren. No new key. Nothing takes a key of KeyMap.Reserved.

Each track writes its own part below, under its own heading, and nothing else in this section.

### 1k.1 v035-shipai: the ship's computer player's stone, its outlines' price, its walls round its base, its gun towers
No new keys or clicks. When the computer plays the ship: it builds its quarry early (stone is second in its mine list, and a depot that won't fit no longer stops the rest); it counts what its own unpaid outlines are owed before it places more; its walls go round its base on the side the bugs come from, clear of its own buildings, with the ship inside; and it puts gun towers on its wall's ends.

### 1k.2 v035-siege: buildings that burn, the plated wall
No new keys.
- **Burning:** a building of ours that is on fire says Burning (red, on its label and its panel; a red mark from far off). Nothing to press: idle Engineers and labourers near it go and
  beat it out first. Our own shells, bombs, rockets and burners set our buildings alight as well as the bugs' flame does.
- **Plated wall** (Army page, needs Plating): on a wall's panel, **Improve: Plated wall**; or take the Plated wall from the build list and click on one of our walls. Engineers plate it
  stretch by stretch while the old wall stands. Drawn on open ground, it lays a new plated wall as any wall (click each piece, or drag).

### 1k.3 v035-bugs: the Hive's floors after its turn, its ridges, the big dead as walls, Masons heal craters
No new keys or buttons. A dead Bier or Hill bug lies as a low wall (cover for both sides, in the way) until Biters strip it home for iron; our labourers may clear it like a wreck
(Deconstruct over it, or right-click near its middle with labourers in hand: "Clear this carcass"; the iron lies as a pile). Builder bugs fill craters near their places with turf while it is quiet there (hover word "Healing").

### 1k.4 v035-orders: Fire here, Crew it again, Plug
- **Ctrl+right-click** on the ground with rifle squads in hand: **Fire here**. The pointer's badge says "Fire here". Their riflemen, leader and machine gunner fire at that spot for
  fireHere.seconds (first number 30 s); a man with a bug to shoot shoots the bug; they hold fire while one of ours is in the way. The card says "Firing here" and a small orange cross marks
  the spot. Any move, stop, hold or fall-back order ends it (Hold fire pauses it; its places, its stance and Face keep it); it ends when they see a bug within fireHere.near (40 m). Engineers
  and vehicles don't take it (vehicles have G). The Keys page lists it among the fixed mouse lines.
- **Crew it again**: a button on a Sky gun's or Gun nest's panel when its crew are all dead or gone ("No crew"). It costs recrew.food (10) food a man and room under the population cap
  ("Needs homes", "Not enough food" when it can't); a new crew comes out of the ship and runs to the gun ("Crew coming"). The ship's computer player does the same.
- **Plug** on the calls bar (a click on the spot, as the other calls): a bore charge falls in the ring and shuts every bug hole there, brings down a tunnel being dug under it and buries a
  Pit bug lying in wait. A small blast, no fire.

### 1k.5 v035-raid: Take one alive
- **Take alive** (squad panel, row 5's right cell, no key), then a click on a bug Warren we know: the squad goes in and clears it. In its nursery its first man takes one young alive
  instead of breaking it (the other eggs are broken as before); the young is set down in its cradle outside the Warren. "Not a warren", "No young left", "One at a time" or "Too few men"
  when it can't. Lit when a squad in hand has more men than a carrying team and carries nothing.
- Once the squad is out of the Warren (any move takes it out) and near the cradle, four of its men take it up and carry it after the squad, slowly. A carrier who falls sets it down; the
  next ones take it up again by themselves. **Unload**, then a click, sets it down there (it is not taken up again by itself); **Get crate** on the cradle takes it up again, as a crate.
- **Unload on the ship** (a click on or beside the ship): it is set down beside the ship and studied. The ship's panel says **Study 2:10** (minutes and seconds left). When it is over the
  cradle is gone and the research being made gains part of its work. Taken up again before then, the study stops.
- Left with none of ours near, the bugs come for it and carry it home. It can be destroyed, by them or by us. Nothing else on screen says any of this.

### 1k.6 v035-hand: the commander's lines, the map key, locked squares
No new keys or clicks. Playing the bugs, the ship commander's planned lines are no longer drawn on the ground. The map's key names stone, and every ore mark in it has a
pale rim, so coal shows. On the map, grey stone gets the pale rim coal has, and the found fields next to the Ship mark are drawn over it. A locked square on the build list says
Needs Research (still dark, no picture, name or letter; its letter does nothing).

## 1l. v0.3.6
**Fixes only** (the owner, 11 December 2026): no new key in KeyMap, and nothing takes a key of KeyMap.Reserved. Two existing keys now work for the bug player too:
- **Bug player, the idle squad key** (Comma, both layouts): the next idle household; Ctrl: all of them (v036-bughand). The bug player's idle button counts households.
- **Bug player, the idle building key** (Apostrophe in Classic, Keypad . in W A S D: the same deed, `idle.building`): the next Great Comb or Burrow raising nothing (v036-bughand).

Each track writes its own part below, under its own heading, and nothing else in this section.

### 1l.1 v036-minds: the ship's computer builds what it decides
No new keys or clicks. One change for every player: Engineers no longer stand at an outline that has no beds for its crew (it says "Needs homes"); they go to other work and come back once a home is built.

### 1l.5 v036-bughand: the bug player's idle buttons and Records
- **Idle households** (the button by the small map; Comma, Ctrl+Comma: all): a household of yours with nothing left to do, standing at its point or resting. Not one under ground,
  answering a summons, regrouping, founding, patrolling or scouting. The swarm's own households never count. The Engineers button is gone for the bug player (it has none).
- **Apostrophe** (Keypad . in W A S D): the next Great Comb or Burrow with no household waiting to be raised, in hand and looked at.
- **Records** now opens for the bug player: the Hive's goods gathered and used, bugs lost and grown, the men killed, their buildings wrecked, and for the whole war households raised,
  loads taken home, places grown and lost, craters healed. Its words are in `data/bug_names.json` (`records.*`, `idle.*`). The end's Numbers are unchanged.

## 1m. v0.3.9
What the orders mean once v0.3.9 is in (`docs/v039-contract.md`). No new key.
- **Right click the ground:** they go there, fight through what stands in the way, then go on. **Double right click the same spot:** go and don't stop. It works on buildings too.
- **Right click a wall or a Gun nest with no crew:** they man it, one squad or several.
- **Hold fire (F):** they start nothing. Once they or a squad beside them are attacked they fight until it is calm, then go quiet.
- **Fallen back by themselves:** once steady and calm they go back to your last order. If the spot is lost they wait near it.
- **Idle squads** man an empty defence when bugs come near, and go after bugs they can see, then walk back.
- **The sergeant** steadies his men. If he falls, the squad joins a sergeant near by, or the most senior man leads. Groups you split with K or Ctrl+number stay split until J.
- **Routed squads** run to a steady sergeant, else to the hospital (none: the ship), heal, and join up or wait in reserve.
- **Guns** pick their own targets again after a shoot you ordered. Hold (H) and Hold fire (F) keep them quiet; Stop (S) frees them at once.
- **Damaged idle vehicles** drive to a repair depot near by and back. Hold (H) keeps them where they are.
- **Squads low on ammunition** fetch a crate by themselves when the way is safe.
- **F12:** the developer panel, in Spectate too (there without its cheats). Tick Thoughts at its top, then point at a unit to read what it is thinking; it stays on when the panel is closed.

## 1n. v0.3.10
Human aircraft. What they are and why: `docs/v0310/20-aircraft-plan.md` 3 to 6. **No new key.** *Built by the track "hand" as each thing is merged: the Airstrip, the Hangar with its panel, Strike, Cover and Lift, an aircraft in hand, a Billygoat's gun by hand, the sergeants who ask, with their line, and Keep up are in. Cover and Lift are on the bar from the start, grey with why not. "Medics aboard" shows once the rules answer it.*
**No aircraft strikes without your click, every time.** There is no order that keeps striking a place by itself.

**Strike (the second call tile; it was Bombing run until you have your first Sparrow)**
| Do | What happens |
|---|---|
| **Y** (Classic) or **Caps Lock** (W A S D), then **2**. Or click the tile | Strike is in hand. A slim row of loads shows beside the bar, each with how many Sparrows have it hung |
| **Press, drag, let go** | The line, flown the way you drag. One Sparrow for each 80 m, up to four and up to what is ready |
| **A plain click** | One Sparrow. The crew choose the way in |
| **A plain click on a known Rocket bug** | The line goes over it, with rockets if any are hung. Nobody has to see it: its own trail shows where it stands. If it walks on, the line goes with it until the Sparrow runs in |
| **1 to 8** while Strike is in hand | The load: 1 Cannon, 2 Bombs, 3 Small bombs, 4 Fire bombs, 5 Smoke, 6 Rockets, 7 Big bomb, 8 From the ship (the Bombing run, with its own five minutes). The same number again: the crew choose |
| **Shift** as you let go | Keeps Strike in hand for the next line |
| **Right click** or **Esc** | Puts it away |
| The big map opened with the button still down | The line goes, nothing is sent. Strike stays in hand |
| Left click on the small or the big map | The same, the crew's way in. Refused with "Ours are there" if any of ours is inside. The mouse on the map shows the line first, with the seconds or why not (over the loads, or in the big map's corner) |

The ground shows the line at its true width with an arrow, the man who will point, bugs inside, **ours inside in red rings,** and the seconds, or why not: "Nobody sees it", "No Sparrow ready", "No shells", "Strip cut", "Bugs on the strip", "No labourers". A thin red dashed edge shows how far it is dangerous to ours. A known Rocket bug near turns the line's edge amber. You may still send it.
Under the tile: "2 ready", "Hanging, 25 s" or "None ready". Each load in the row has the same: a number, seconds, or 0; one that isn't known yet says which research it needs. The load goes back to the crew's choice when Strike is put away. A strike flown for nothing says why over its line for a few seconds: "Bugs gone", "Nobody could see it", "Strip cut", "No shells", "Couldn't line up". Come home on a Sparrow that is rolling already: it takes off, lets the line be and comes round to land.

**Cover (Y, 6) and Lift (Y, 7)**
| Do | What happens |
|---|---|
| **Cover, click the ground** (drag: wider or narrower, 40 to 90 m) | A Billygoat stays over that circle, goes home to reload and comes back, until you stop it |
| **Cover, click one of your squads** | The circle goes with the squad. Split: with those who stay. Joined to another: with them. Nobody left: "Squad gone", and it goes home |
| **Lift:** **1** Land, **2** Ropes | How they get down. The last one used stays lit |
| **Lift with squads in hand, click** | A Lifter Mach 1 fetches them where they stand and takes them there. More than twelve: "2 trips". A man you have in direct control isn't waited for: walk him to the foot of the ramp and he gets in, and you are back to commanding |
| **Lift with nobody in hand, click** | A supply route: ammunition out, wounded back, until you stop it (**Come home** on its Lifter Mach 1). One route for each Lifter Mach 1. With Ropes lit, crates only |
| **Cover or Lift, left click on a map** | The same there: a circle of the first size, or where they go |

As above, **Shift** keeps it in hand, **right click** or **Esc** puts it away. What was told stays on the ground and on both maps, faint: the circle, the square (Land) or ring (Ropes), the route's two ends. A lift that came to nothing says why over its place for a few seconds: "Bugs at the landing place", "No room to land", "Nobody came"; a circle whose squad is gone: "Squad gone".
Guns or vehicles in hand and no squad: "Squads only".

**A sergeant asks** (his bubble up close, and one radio line over the small map at any zoom: who asks for what, where by the nearest building or from the ship, Look, Send with the seconds)
| Do | What happens |
|---|---|
| Click the line's words, **Look** or the mark on a map, or **Y, 9** (Caps Lock, 9) | The view goes there and his line lies on the ground, with the bugs and ours in it, until the request is over. The mouse on the line shows it too. While he asks it moves with the bugs |
| Click **Send**, or **Y, 0** (Caps Lock, 0) | It flies exactly that line, once. If ours have walked in, Send is red, "Ours are there", and takes you there instead. Can't be flown now: it says why |
| Draw your own line (or send a Billygoat, or give a Lifter Mach 1 a supply route there) | Yours counts, and answers him |
| Nothing | Fine. The line goes after 25 s, the mark after a minute, both sooner when the trouble is over or your own guns fire there. Until then **Y** (Caps Lock) brings the line back. Let three pass and they ask less often, until you answer one |

He asks for bombs (or the cannon, with ours close), smoke, a Billygoat, or a Lifter Mach 1 for his wounded or with ammunition. A Lifter Mach 1 sent this way makes one flight; it isn't a route.
The line stands above the compass and the calls; the Commander's panel and the online chat make room for it. Not in fast time (16x, 64x), with the big map, the research tree or the menu open, by hand, or with the interface hidden. The big map has the mark, and its key names it.

**Building (Build list, page 4: Aircraft)**
| Do | What happens |
|---|---|
| **Airstrip: press at the home end, drag, let go** (or click at the home end, then click where it ends) | Laid in pieces of 30 m. Its planks show on the finished ground. The length shows: "420 m: light loads", "600 m: full loads"; shorter: "no Sparrows". Then price, time and earth. Red pieces with a cross won't do, and the words say why. Green edges show where a hangar will fit. The air before each end shows faint, red while something tall stands in it; what is in the way is outlined and named |
| **Shift** as you let go | Keeps the Airstrip in hand |
| **Airstrip in hand, press on either end of a strip, drag on** | Makes it longer, straight on. The ends are ringed. **Longer** on the strip's panel takes the Airstrip in hand |
| **Right click or Esc** | First the line goes, then the Airstrip is put away |
| **Engineers in hand, right click on a strip** | "Build this", or "Mend this" where it has holes. Holes are mended without being told too |
| **Deconstruct** (its panel, or the tool) | Takes the strip down. "Hangar on it": take the hangar down first. Before any ground is levelled: **Cancel**, or Ctrl+Z |
| **Hangar** (T on the Aircraft page) | Needs the research Flying, as the strip does. Snaps to a long side of the strip, either side, one to a piece of 30 m. Its ghost has the outline of its apron and lane, and "12 s to the home end", or why not: "Put it beside an airstrip", "Lay the airstrip here first", "Too steep", "Ore here", "Hangar in the way" |
| **Click the strip** | Its panel: the strip as a bar, how many aircraft are ready, then two rows for each hangar beside it: the bay, the aircraft, its load, what is done to it or what it waits for, seconds, health (one line, "Hangar, being built 40%", until it is finished). The mouse on a row rings that hangar; a click takes it in hand |
| **Keep up: 0, 1, 2** (the strip's panel, over those rows, once a hangar stands) | So many Sparrows circle over the ship with their loads, 6 minutes each, then the next takes over. They attack nothing: your next line is flown by one of them, at once. 4 coal a minute each, from the hangar's store. Beside it: how many circle now, or "No coal" |
| Nothing: Bomber bugs come near a strip | Whatever is ready there leaves the ground, circles over the ship, and lands when they are gone |
| **Click a hangar** | Its panel: the same bar (**Airstrip** takes the strip in hand), its two bays, Make, its labourers (- and +), its store. Deconstruct is grey while an aircraft is in it, on its way in or out, or being made: "Aircraft inside" |
| A strip or a hangar in hand | The strip's sign on the land: "2 ready". With nothing of it in hand there is none |
| **Make tiles** on a hangar | Sparrow, Billygoat, Lifter Mach 1. The twelve letters, Shift for five and the right click (keep making, or take the last back) as at any building that makes. Both bays full: it waits, "No empty bay" |
| **Click a Sparrow's row** in the hangar's panel | Opens its loads, each with the price of one pass. One of them fixes that bay to it (its name turns orange); **Crew's choice** leaves it to the ground crew, who mix them. One not known yet is grey: "Needs rocketry" |
| **Click a Billygoat's or Lifter Mach 1's row**, or the row of a Sparrow that is out | Takes that aircraft in hand, below |

**An aircraft in hand**
| Do | What happens |
|---|---|
| **Click it, its sign, the edge of its circle or the end of its route** | It is in hand: a ring round it, its name and what it does, its circle or route stronger. Its panel: what it does or why not, health, engines out, load, rounds and rockets, clinker boxes, who is aboard, **Come home, Hangar**; a Sparrow's loads too. Under its hangar's roof the hangar answers the click: take it by its row. From far off a click near it is enough, but not on a man, a gun or a building of yours: those come first |
| **Right click on the ground or a map** | A Billygoat's circle goes there, as wide as it was (one that went with a squad stays there from now on); a supply route's far end goes there. Also in a pause. "No room there", "Off the map": it stayed. While its Lifter Mach 1 still unloads at the old place the mark stands at the new one already. With the guns' aim open (**G**) the clicks are the aim's. One with neither: "Use Cover", "Use Lift", "Use Strike" |
| **Click it twice**, or the Follow key | The view goes with it. Esc ends it |
| **Medic team in hand, right click on a Lifter Mach 1**, its sign, or the hangar it stands in | "Medics aboard". They walk to its bay and get in. From then on that one goes for the wounded by itself: those nobody on foot will bring in soon. One team to an aircraft. Any other squad: "Use Lift" |
| **That team in hand, right click on a wounded man** | Their Lifter Mach 1 goes for him next. One with a light wound is bound where he lies |
| **Medics out** on its panel, or any order to the team | They get down the next time it stands at home |
| **Come home** with wounded aboard | It brings them to their beds first |
| **T** with the mouse on a Billygoat, or with one in hand | Its gun by hand; the crew go on flying. The mouse aims, hold left: fire, right: sight. The cross stands where its rounds land, the dot is where the gun is turning to. T again: from behind. T again or Esc: back. It ends by itself when it lands or is shot down. A Sparrow, a Lifter Mach 1: "No gun to take". **Online,** T on anybody, a man or a vehicle too, waits for the host's answer, 2 s at most; Esc ends the wait |

Aircraft can't be boxed, and take no group number ("No numbers for aircraft"; the number keeps what is on it). Order keys: "Not for aircraft".

**Playing the bugs:** Make tile **Snuffer** on the Great Comb's page ("Needs a Hearth", 3 at most). Right click sends it; it settles, feels and fires by itself. Right click on an aircraft in sight: that one first. Its ring shows while it is in hand.
With its household in hand its missiles' reach shows as a dashed ring, on the land and on both maps; an aircraft under the mouse gets an orange ring and "That one first".
Each aircraft your bugs see or feel: a red point on both maps, and an arrow at the window's edge while it is out of the view. A household under a line has an orange edge on its sign.
**Playing the men:** a known Rocket bug stands on both maps with its picture and a dashed ring, fainter as it gets older, gone after three minutes. Only heard, its ring has fewer dashes and the big map says "near here".
**F12, Thoughts:** on a Rocket bug also its stage, its missiles, and what it would fire at. On an aircraft (in Spectate too): what it was told and how far it is with it, its way, why it goes home or waits, its bay, what it goes for, what it has left.
**F12, Cheats, Aircraft:** "Airstrip, hangars and aircraft here", then a click near the base: a finished strip that way round where it fits, two hangars, two Sparrows, a Billygoat and a Lifter Mach 1 ready in them, and the research for them and their loads.
**Field book:** the three aircraft, the Airstrip and the Hangar, each load of a Sparrow, and, once seen, the Rocket bug.

**Why nothing clashes**
| Key | Its other meaning | Why it holds |
|---|---|---|
| 1 to 8 | Groups | Only with Strike in hand, and the loads row is lit while that holds. Ctrl or Shift with a number is always groups |
| 1, 2 | Groups | Only with Lift in hand |
| 9, 0 with the bar lit | Groups | Only while a sergeant's line shows. With Shift, Ctrl or Alt they are always groups |
| T | Direct control | The same meaning |

## 2. Two layouts, and no clashes
**The first start asks** under "Camera control:", with two key pictures to click: the four arrow keys, or W A S D (v0.1.1). The game doesn't choose for you.

| | **Classic** (the standard one) | **WASD camera** |
|---|---|---|
| Move the view | Arrows, screen edge, minimap, Alt+middle drag | The same, and W A S D |
| Turn | Hold middle ✔, or Q and E (v0.1.2: with soldiers selected E is Entrench and doesn't turn) | The same |
| Attack-move / Stop | **A / S** | **R** (also AoE2's key) **/ Y** |
| Everything else | Same | Same |

**For WASD habits in Classic:** A and S count when **tapped.** Held longer than 0.3 s they do nothing. While A is armed, a left click on our own squad or building selects it and drops the aim.

**Menu > Keys** (v0.1.1) shows only the keys you can change: the commander's, then "Direct control". *v0.3.3: the commander's are in short headed groups (Orders, Squads, Guns and calls, Building, Finding, Pages), and a read-only "Fixed keys" list follows at the bottom (Space, + and -, Esc, Ctrl+A, the numbers, Shift, the mouse, Ctrl+C/V/Z, Ctrl+S, F9 and the rest).* "Camera control:" with the two key pictures, the one in use lit. Click a key, press another. If it is taken, the menu says by what and offers to swap. **Reset to default keys** at the bottom puts every key back for the layout in use. The note that named another game is gone.

**Checked, one by one. Letters mean one thing at a time:**
- **Normal.** Orders use A B F G H M O P S Z X C V; T is direct control and I the research tree. The camera uses Q and E. R turns a building in hand, a copied layout, and an outline not yet begun under the mouse (Shift+R back), in Classic too (v0.3.2: Y is the calls from orbit; in W A S D, Caps Lock).
- **E (v0.1.2, the owner).** With soldiers or Engineers selected, E is **Entrench** (Shift+E: once there) and the view does not turn at all; with nothing selected E turns the view. Stances: **[** stand, **]** crouch, **\** lie down. Engineers given jobs or moves with Shift do them in order, first to last.
- **Who wins a key** (Build 4): direct control first (its own keys, above), then hide mode, the build bar, the hands, the menu.
- **Build bar open.** Its letters win: R T, F G H J, Z X C V N M. B or Esc closes it. The bar has a clear frame and the other order buttons go grey. **Its letters avoid W A S D, Q, E and Y, so the view and Stop always work in both layouts.** The bar closes by itself after placing a building (unless Shift is held). **Trench lines and banks:** click where it begins, then each click puts a piece down and the next starts at its end. Ends snap onto lines of the same kind (6 m); Shift: straight on or in 15 degree steps from the piece before; Ctrl: no snapping; right click or Esc ends the line, and again puts the tool away. The bar also closes when the selection changes, on a right click on the ground, and when the selected squad is attacked.
- **A making building chosen (v0.3.4).** With one of our making buildings alone in hand (no men) the build list's twelve letters make its tiles (Shift: five); T and R wait. A deed the player
  moved onto one of the twelve letters loses to them while such a building is chosen, as it does while the build list is open. **K** is Mend with menders in hand and no squad, Split with squads.
- **Building or making.** A letter for a building only picks it up. Nothing is spent until the click. For people and guns the letter orders one, the bar stays open, and a right click on the picture takes one back.
- **Placing a building.** The bar's letters are off. R turns it a quarter, Shift+R back; hold right and drag to aim it, Shift+click to place more (v0.1.1, no rows). A left click always belongs to placing while a building is in hand (v0.3.2): it never selects or lets the selection go.
- **Aiming guns.** Z field, C walk, V hold line pick the shape while aiming (v0.3.2); Shift+G is smoke. O still means fall back and drops the aim. *v0.3.3:* with only guns in hand and nothing aimed, **C** opens their aim as a Walk and **V** as a Hold line (as G then C or V); with only Sowers and howitzer tanks, **V** arms their Hold line. With any squad, Engineers, the Construction Vehicle, loose men, labourers or a transport in hand, C and V stay formations.
- **ARTILLERY.md must change in the same build.** Its keys 1 to 4, T for next shell, Space for again and Shift for keeping a point all clash. *Again* and *keep this point* become small buttons by the cursor.
- **Numbers** are always groups, but for the few moments when a call is being picked or is in hand (1h.5, 1n).
- **Shift** on a click or order means *next*, on a number *add*. It also speeds up the camera keys, which disturbs nothing.
- **Space** stays pause (exists; CoH3). In direct control Space vaults and P pauses. In SC2, WC3, AoE4 and RA2 it goes to the last alert. Ours is Home.
- **F1** balance, **hold F2** compare, **F11** windowed and back to the full-screen kind chosen on the Graphics page (Borderless or Full screen), **F12** developer panel, **Ctrl+F12** report: all stay. So idle Engineers and the army are not on F1 and F2 as in SC2.
- **Online war (v0.3):** F1, F2 balance and F12 are off. **F2** opens the chat to your opponent (Menu > Keys can move it); Enter sends, Esc closes, and while it is open no other key reaches the war. No speeds: Space or Pause asks for one of your pauses, and either player may go on.
- **Ctrl or Alt held:** plain letters do nothing. Only Ctrl+A, Ctrl+U and Ctrl+S (quick save) are used. Ctrl+number: on whole squads a group, on loose men a new squad (1d).
- **Esc** goes back one step: aim, bar, menu. **- and +** stay the speed.

## 3. Mouse
| Do | On | Happens |
|---|---|---|
| Left click / left-drag | Soldier, gun, building / ground | Riflemen and Engineers: **only the men you click or box** (Build 5); a squad's card or map icon takes the whole squad. Guns, crews, vehicles and workers: whole. People before buildings |
| Shift+click | Same | Add, or take away |
| Double click | Soldier, gun or vehicle | Select it and follow it with the camera (Build 5, 1d) |
| Double click | Our building | Every one of its kind on screen, as Ctrl+click (v0.3.4) |
| Ctrl+click / Shift+Ctrl+click | Soldier | Every man of that job **on screen** / add them (Build 5, 1d) |
| Double right click | Ground | The same order, forced (Build 5, 1d) |
| Right click | Ground | Move |
| | Bug | Attack |
| | Own squad or gun | Go with it and fight beside it |
| | Own building | Go in if it holds people, else stand by it. Engineers: repair or finish it |
| | Supply depot | Take ammunition now, then wait there. *Normally they fetch it by themselves* |
| | Wreck | Workers: clear it (some iron back). Wrecks are not cover (Build 5) |
| | Outline, hurt building or vehicle (Engineers or a Construction Vehicle selected) | **Hammer:** build or mend it, however far (Build 5) |
| | Our repair depot (a vehicle selected) | **Wrench:** "Repair here" (Build 5) |
| Right-drag | Ground / a selected squad or gun | Ghosts, section 6 / turn on the spot |
| Right click | While aiming or placing | Cancel |
| Wheel / hold middle | Anywhere | Zoom out to the whole map ✔ / turn and tilt ✔ |
| Minimap | Left / right / attack-move key then left | Look there / move there / attack-move there (built; the key is A, or R with the W A S D camera). G (or the Fire button) then left: the guns fire there; the Sower's fire mission then left: its salvo there. Nobody selected and the ship or a troop building chosen: right click (or the Meeting point button, then left) sets its meeting point. Wheel: closer or wider (it opens a few km round the view, written under it; wheel out to the whole planet; L: the planet) |

**Guns and right click.** Moving a gun means pack up, drag, set up, and no firing meanwhile. So in a **mixed selection, guns that already reach the new place stay and support.** They move only if out of range, if only guns are selected, or if you hold **Alt** while clicking. The ghosts show which guns will pack, and for how long.

The cursor changes **before** the click, so you know what it will do.

**Build 3, the hands:**
- **Badges by the pointer:** a faint shield (green high cover, red low, hollow none) where a right click sends them. An open door means they go in (bunker or truck), with "N go in" when not all fit. A shut door gives the reason. A flag means the meeting point. The badges are always on (v0.1.1: the option is gone).
- **Meeting point:** select the ship or the gun works, then right-click the ground or a building. A flag and line show while it is selected. On a bunker: soldiers go in, the rest take cover round it. On an unfinished building: new Engineers build it. On another building: cover round it. If it is lost they go to where it stood.
- **Bunkers:** right-click a bunker of ours (open door): the squad goes in at the back door; who doesn't fit takes cover behind it. Any move takes them out by the door; Stop and Hold keep them in. O falls back into a bunker with room. The bunker's panel has **Leave**.
- **Trucks:** right-click our cargo truck: they climb in; the next move is driven; Stop or Hold lets them off.
- **Squad bar:** move the mouse to the bottom to show it. Arrows or the wheel slide it. Dead squads leave it. `xN` = joined squads, amber bars = veterancy.
- **Hold Shift:** ghosts of where squads on their way will stand.
- **Idle squads** go into new cover within 25 m by themselves (a trench, a bank, a bunker, a wall step, behind a building), unless told Hold (H). v0.3.9: when bugs come near, they also man an empty defence within 40 m, and walk back once it is calm.
- **The Construction Vehicle** (was the Plough; research Steel, then the Construction Vehicle, then make it at the ship for 30 steel; 2 idle workers crew it): v0.1.1 it builds everything Engineers build, faster. It digs and builds outlines by itself within its reach. Select it and right-click an unfinished outline (hammer), or select it before drawing a trench line, and it digs that, scoop by scoop. Bugs within 80 m: it backs off; under Hold it stays with its arm folded.
- **Kit:** click a Fitting hall. Squads near it get a button per kit (two kits a squad). A selected squad further off gets **Come here**. Veterancy is never bought: the amber bars on the card come from fighting.

## 4. What every order gives back, at once
Also while paused.
- **Marker** on the spot: white move, orange attack, blue hold, grey fall back. The shape differs as well as the colour.
- **Line** from each squad to it. Queued orders are numbered and stay visible while the squad is selected.
- **Sound slot** for each: accepted, attack, can't, done. One answer for a selection, not twenty. Spoken words are `[LINE SLOT]`.
- **Label** on the squad: what it does, its experience and officer ✔, a crossed-out muzzle for hold fire (hollow while suspended).
- **Why not,** by the cursor: *can't get there · no room in this trench, 6 stand behind it · no ammunition · too close for these guns · out of range · packing up, 20 s · pinned down, they go when they can · nobody selected*. If only some can, those go and the rest say why.
- **Before the war, red:** a mark wherever an order would bring a squad close enough to open fire by itself. It checks **the whole way:** every queued point, both ends of a patrol, and known bug roads. It also shows during a right-drag. A plain move is only warned about, never stopped.
- **Before the war, yellow:** a bug is walking up to a squad. *About to open fire. F holds them.*

## 5. What the builder must add, most important first
1. **Places** (section 6): the question, the order that carries its answer, a facing, a formation. The right button acts on **release;** today it acts on press.
2. **Right click always moves; A attacks.** Remove the fixed directions: "bugs are west" in `Commands.cs` and in `PostsInCover`, and "behind is east" in `BattleSim.Orders.cs`. Behind means away from known bugs, towards our own.
3. **Hold fire** on every group and building, with suspend and return. **Has the war begun,** told by the rules, for the one-second hold and the warnings. `Auto` stays home before the war.
4. **Keys in a file,** two layouts, the first question and the menu page. Do this before adding many keys.
5. **A queue** for each squad. Today it has one order. Fixed size, nothing allocated each tick.
6. **Stop** for squads (`Cease` exists but they ignore it), the new Hold for guns, and **turning on the spot.**
7. **Moving guns:** pack, drag, set up, and stay if in range.
8. **Minimap** with orders on it. **Order buttons** with their keys.
9. **Build bar, meeting points,** idle keys, alerts, headquarters key, together with the works and Engineers.
10. **Patrol,** then going with a friend, then saved views.

Every order is part of the battle's record: same seed and orders, same battle. `HOW TO PLAY.md`, the in-game key page and the key line in ARTILLERY.md change in the same build.

| Setting | Start | | Setting | Start |
|---|---|---|---|---|
| Between men, line | 2.6 m (today's) | | Drag counts from | 8 screen pixels, at any zoom |
| Between men, loose | 7 m | | One squad: facing, not line, below | Its tightest line, or 40 pixels if that is more |
| Tightest, widest | 1.5 m, 8 m | | Most rows of squads | 4 |
| Looks for cover within | 3 m (today's) | | Ghosts show after holding | 0.2 s |
| Gets into a trench within | 7 m (today's; right-click on or near a dug trench: they fill it, a place every 1.6 m, facing the bugs; who doesn't fit stands 3 m behind; v0.1.1: they go along joined trenches, then any trench within 10 m, then other cover, never the heaped edge) | | Hold to start the war | gone (v0.1.1) |
| Between squads, rows | 20 m, 14 m (today's) | | A and S count as tapped below | 0.3 s |
| Gun: pack, set up | 20 s, 30 s | | Yellow mark | A quarter beyond opening range |
| Orders in a queue | 8 | | Group keeps its layout if within | 150 m |

## 6. Placing by ghosts, and the formations button ✔
**The hand**
1. Select. **Hold the right button** where the **left end** should be. Ghosts appear.
2. **Drag to the right end.** The line you draw is the line they stand on. Longer is looser, shorter is tighter, then in more rows. Past the widest, the rest goes grey.
3. **Facing:** drag left to right and they look away from you, right to left and they look towards you. An arrow always shows it.
4. Z X C V or a formation button changes the ghosts while you hold.
5. **Let go: they go.** Left click or Esc while holding: cancelled.

**A short drag with one squad only points.** They stand round the spot you pressed and look where you dragged, as in CoH. The cursor says *facing* or *line*, so you see which before letting go. With several squads, a line too short to hold them counts as a plain click. *(v0.1.1: the Keys page option for this is gone; a drag always lays the shape out.)*

**A, then left-drag** is the same as an attack-move. With Shift it is done next.

**A plain right click** moves the selection as it stands now, facing the way it goes, or the bugs if it sees any. Squads far apart come together side by side. Hold still without dragging to see those ghosts first.

| | What you see |
|---|---|
| **One squad** | Every soldier's own ghost, see-through, standing, kneeling or in the trench. One colour in cover, another in the open, red if he can't get there |
| **Twenty squads** | Each gets its stretch, in the order they stand now, so nobody crosses over. From far away: a dot for each man and a bar for each squad |
| **In a trench** | Drag along it (60% of the line along a dug trench counts). They fill its places and face the side you chose. Those who don't fit stand behind it, and the number is shown |
| **In the open** | Each takes the best hole or bank near his place. The line bends to the ground |
| **Guns** | A ghost gun with its arrow and how far it can swing. Guns that stay show no ghost, only *stays, in range* |
| **With Shift** | Earlier ghosts stay, numbered and faint. Draw the next. Letting go of Shift changes nothing |

**The formations button.** A row of five by the order buttons. The lit one is in use, and pressing it again goes back to Auto. Troops in the open change at once. Troops in a trench or building stay and use it for the next order.

| Formation | Key | Use |
|---|---|---|
| **Auto** (start) | | The game picks: column for a long way, line near bugs, the trench if there is one. A beginner never needs another |
| **Line** | Z | Most rifles forward. Holding and attacking |
| **Loose** | X | Wide gaps, so one blast hits fewer. X is also *scatter* in RA2 and CCR |
| **Column** | C | Two abreast, for roads, gaps and long walks. Drag from tail to head |
| **Ring** | V | Facing out all round, guns that came along in the middle. Drag from the middle outwards |

No wedge and no "guns in front": more buttons, no real choice.

**On the way**
- **Walking:** they keep the formation at the pace of the slowest squad. Guns come behind at their own pace.
- **Shot at:** they drop it and fight from cover as the order says. Afterwards they go on to **their own ghost places.**
- **On arrival:** the facing stays until you change it. They may shoot sideways, then turn back. Troops turning away by themselves is a common GoH complaint.
- **Losses:** the living fill the best places first.

**The one question the rules must answer:** *"If this order were given now, to these squads together, exactly where would each person stand, in which pose and facing, and who can't?"* Asking changes nothing in the battle, like `Guess` and `CopyStakes` for artillery.
- **The same code answers the question and carries out the order.** Today `PostsInCover` writes straight into one squad, and trenches are handled separately. It must become one calculation for all selected squads, or two ghosts share a hole. Done in Build 3: one cover score for ghosts, men and the shield.
- **The order sends the places you saw,** not the line.
- If a place is destroyed before he gets there, the rules pick another and its marker visibly moves.
- Ghosts use only what the player has seen, so they can't be used to spy.
- If many squads take longer than one picture, missing ghosts stay faint dots and the order waits for the full answer.
- **The check:** give an order in a quiet battle and compare every soldier with his ghost. Break it once on purpose.

## 7. Sources
Looked up 4 December 2026. Nothing was tried in a running game.

| | From |
|---|---|
| **SC2, WC3** | Key tables in jcfieldsdev's hotkey editors (GitHub); Blizzard's guides (news.blizzard.com 4552955 and 4552956; classic.battle.net/war3/basics) |
| **AoE2** | Fan lists: diamondlobby.com, keycombiner.com. Queueing and meeting points: search results only |
| **AoE4** | Xbox Wire list, 22 October 2021. A for attack-move: fan pages, and one other says Q |
| **RA2, CCR** | Fan lists: magicgameworld.com, defkey.com; Steam posts |
| **CoH1, CoH2** | Official manuals (CoH2: Feral's, for Mac) and gameplay.tips |
| **CoH3** | magicgameworld.com and Steam posts. Its full order keys: not confirmed |
| **DoW** | Official Soulstorm key card (segaretro.org) |
| **GoH** | The game's own key file and texts on this PC, read only; a Steam guide and forum threads |
| **BAR** | The game's own key file (GitHub) and beyondallreason.info |
| **TW** | Xbox Wire, 16 February 2022; Feral's manual for the first game; forum posts. Formation dragging and buttons: second hand |
| **WASD habit** | Factorio: wiki.factorio.com/Controls. Defilade: players' Steam posts |
| **Ours** | Code in `E:/Dirtside-data/wt/play` at 7da6e74 (`Orders.cs`, `BattleSim.Orders.cs`, `BattleSim.Fires.cs`, `Commands.cs`, `PlayCamera.cs`), `data/battle/weapons.json`, [DEMO.md](DEMO.md), [ARTILLERY.md](design/ARTILLERY.md) |

**Our own choices, not looked up:** the one-second hold before the war, the build bar's letters, R to turn a building, the letters while aiming guns, Ctrl+U, and Alt to bring the guns along.

**Not confirmed:** whether GoH redraws every soldier's ghost during the drag. Its texts confirm ghosts near cover, and the drag; the rest is the user's own play. Also ghost colours in any game, TW Warhammer III's formation buttons today, and a full Defilade key list. Dota 2's keys were not looked up.
