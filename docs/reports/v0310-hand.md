# v0310-hand (issue 90)

Everything the player touches of the aircraft, the strip and the requests. Branch `upstairs/v0310-hand` (first half, merged as #120), then `upstairs/v0310-hand2`, then `upstairs/v0310-hand3` (last part, on strike, cover and lift).

| Part | State |
|---|---|
| **1. The strip** | Done, below |
| **2. The calls: Strike, Cover, Lift** | Done, below (1b). Cover and Lift show since hand3: `canCall` false is out of `war.json` |
| **3. The hangar** | Done, below (1c); Keep up since asks (84) joined |
| **4. An aircraft in hand, its gun by hand** | Done, below (1d) |
| **Review of the last part** | Nine findings, all real (two were the same one): mended, below |
| 5. Medics aboard | The window's half is done (1d); shows nothing until medics' lifter (83) answers |
| 6. Radio line | Done (1e): asks (84) is in, with it the rules' half and **Keep up** |
| 7. Keys page, Field book, hover words, F12 | Done, below (1f) |

**Built and read, never run:** nobody has seen any of this in the game.

## 1. The strip: what works
- **Build list, fourth page Aircraft, letter R: Airstrip**, with its price and time for each 30 m. Needs Flying (1c).
- **Drawing** (`Play/StripTool.cs`): press at the home end, drag, let go; or click and click. Whole pieces, whole degrees. Shift keeps it in hand. Right click or Esc: the line first, then the tool. Refused: the line stays, with the reason.
- **Its ghost** is what the rules answer (`GuessStrip`), piece by piece: planks on the **finished** ground (`Places/StripGhost.cs`), so one sees where it cuts in and where it is filled. Green; amber while goods are short; red with a cross where the ground won't do.
  Green edges where a hangar fits, on each side. The air before each end, red where something tall stands in it. What is in the way is outlined and named ("Bunkhouse in the way"). Words: "420 m: light loads", "600 m: full loads", shorter "no Sparrows"; price, time, earth.
- **Longer:** with it in hand the ends of every strip are ringed; a press on one draws on from there. **Longer** on the panel takes it in hand.
- **Who builds it:** the Engineers or Construction Vehicle in hand are sent there once it stands in the list, the labourers in hand too. Else the rules' own.
- **Mending:** by itself. Engineers or labourers in hand over a strip with holes: "Mend this".
- **Taking down:** its panel, or the Deconstruct tool; "Hangar on it" when a hangar stands beside it. "Cancel" and Ctrl+Z before any ground is levelled.
- **On the land:** what is ordered and not begun has a faint outline. Everything else is drawn only for the strip in hand: each piece by how it stands, a cross on a hole, its lanes. The mouse resting on it: one label.
- **Its panel** (`Play/WarPanels.Strip.cs`): the strip as a bar, a cell a piece (earth, stone and planks filling up, holes dark with red edges, a red spot for a red lamp), ticks where light and full loads begin; "Levelling, 12%", "Laying planks, 60%", "Light loads", "Full loads", "Strip cut";
  its length and how much is whole; what it waits for; why an aircraft was refused ("Bugs on the strip", "People on the strip", "Wreck on the strip", "Strip in use"...).
- **Both maps** (`Play/WarMap.Strip.cs`): a pale line at its true width, holes red, work amber, a bar at the home end. Name and words on the big one. The bug player sees the part his bugs saw.
- **It sends `StripDraw`, never `Build`.** Copy and paste leave strips out. The host now refuses a `Build` of a strip and ask 0 about one: they went round the 4 a second.
- **A hangar's ghost** already stands where the rules move it (`BuildGuess.Snapped`), for any building of ours that isn't put on a wall; undo looks there too. Its tile stays hidden with its row.

## 1b. The calls: what works
Strike's tile comes with the first Sparrow; Cover's and Lift's are there from the start, grey with "Needs Research", then "No Billygoat", "No Lifter Mach 1". That makes seven of the bar's eight places.

- **The bar** (`CallAim.Read`): Strike stands where the Bombing run stood, Cover and Lift come last (so 2, 6 and 7). The Bombing row is then load 8 and gives it its wait, price and why not. Nothing shades the Strike tile. Under it: "2 ready", "Hanging, 25 s", "None ready".
- **What is sent** is the tile's row number, not its place; with the load, or land or ropes; with the squad; and with the far end for Strike and Cover (`CallAim.Orders`, the one place for all of them).
- **The row beside the tiles** (`CallMarks.Air.cs`): the eight loads, each its number key, picture, name and how many are ready, seconds, or 0; or Land and Ropes. A column from the small map's top, so the hint line and the squads' cards stay clear; the Commander panel opens above them all.
  1 to 8 (Lift: 1, 2) or a click; the same load again is the crew's choice. With Ctrl, Alt or Shift, and while the bar is lit, the numbers mean what they did. The load goes back to the crew's choice when Strike is put away; land or ropes stays.
- **Strike:** drag, or click. Less than 7 points of mouse movement is a click, however far off the camera is. Before the click: the rules' own line at its width, its arrow, an arrowhead for each Sparrow, a thin red dashed edge as far as ours are in danger, red rings on ours inside, a white one on the man who will point; one label with the seconds or why not, the load, the bugs inside;
  the dashed ring of a known Rocket bug that reaches the line, and the line turns amber.
- **Cover:** click a place, drag for a wider or narrower circle, or click a squad (a man of it or its sign). **Lift:** the square (Land) or the ring with four ropes; a thin line from each squad in hand; "2 trips"; nobody in hand: "Supply route", with ropes "Crates only"; only guns or vehicles in hand: "Squads only". One order for each squad.
- **On a map:** a left click with one of these in hand gives it there. The mouse there shows the line, circle or square first, red when it can't; the words stand over the row, or in the big map's corner. **Never with ours inside a strike: "Ours are there".** A right click on a map now puts any call away (it sent the squads in hand there before).
- **What was told** stays on the ground and on both maps, faint: the Billygoat's circle, where a Lifter Mach 1 goes, a route's end (`CraftView.Task`). A Strike under way shows as a Bombing run does.
- **Why it came to nothing:** "Bugs gone", "Nobody could see it", "Hit, going home", "Ours were there", "Rocket bug" over its line for 5 s, in the place of "Called off".

**No strike without a click:** one click gives one `Call`. Online a click on a map waits up to 2 s for the host's answer about that very place, is then given once or dropped, and is dropped when the call is put away.

### What strike, cover and lift must do for it (also in `docs/ONLINE.md` 16.2)
| Track | What |
|---|---|
| strike | Name its row `strike` (`call.strike` is its picture). **Go on giving the Bombing row beside it in `CopyCallInfos`:** that is load 8. Fill `CallInfo.Ready` and `.Hanging`, `CallGuess.Load` and `.Sparrows`. An end less than 10 m from the start is a click |
| cover, lift | Rows `cover` and `lift`. A `Mark` in the guess (cover: the circle, round the squad when `group` is one). Lift fills `CallGuess.Trips`, and finds each of several squads sent to one spot its own room |

The four new fields stand at the ends of `CallInfo` and `CallGuess` (`WarView.cs`), filled by nobody yet: nought means "not told", and the window then leaves the words out.

## 1c. The hangar: what works
- **Build list, page 4, letter T: Hangar.** Dark, "Needs Research", until Flying is known; the strip is the same now.
- **In hand** (`Play/WarBar.Hangar.cs`): the ghost stands where the rules put it (`SnapX`, `SnapZ`, `SnapYaw`), also red. Its apron and the lane from the home end are outlined on the finished ground. Words: "12 s to the home end" (its way along the lane at `craft.taxi`), its price; or why not, what is in the way by its name and outlined. It no longer lines up with other buildings, and R can't turn its outline.
- **Its panel** (`Play/WarPanels.Hangar.cs`): the strip's bar and state, **Airstrip** (takes the strip in hand); **two bays**, a row each: the one or two bars of its roof, the aircraft, its load, the bay's sign, what is done to it ("Hanging fire bombs", "Mending", "Coaling") or what it waits for in the rules' words ("No shells", "No labourers"), the seconds until it is ready, its health;
  out: "On a strike", "Covering", "Coming home"... Then Make, its queue, its labourers (- and +), its store (red at 0), Deconstruct.
- **Fixing a load:** a click on a Sparrow's row opens eight tiles: Crew's choice and the seven loads, each with the price of one pass. The fixed one is underlined and its name on the row is orange. Also while it is out. A load not known yet is grey: "Needs rocketry". "Big bomb: full strip only" while that one is fixed and the strip is too short.
- **Make:** Sparrow, Billygoat, Lifter Mach 1 with the build letters, Shift for five, the right click, as at a Muster hall; several hangars in hand: the one with the fewest waiting that has a bay left for it, a full one only when all are full (Shift's five all go to that one). No meeting point. The Make bar has a tile for each hangar, as for each Muster hall. They are not among the ship's own tiles.
- **The strip's panel** has "2 ready" and the same two rows for every hangar beside it, or "Hangar, being built 40%" until it is finished; the mouse on a row rings that hangar on the land, a click takes it in hand. "2 ready" and "None ready" only once a hangar is finished.
- **The strip's sign:** "2 ready" over its home end (or where the strip is nearest to the middle of the window), only with that strip or a hangar of it in hand. It goes through `Labels`, so nothing overlaps.
- **Deconstruct says why not**, on both panels and with the tool: "Aircraft inside", "Hangar on it", "Aircraft on it". The rules say whether (`HangarNow.Held`, `StripNow.Held`).
- **Research:** Flying, Lifter Mach 1, Gunships, Heavy bombs and Ground crews are on the tree (ages 3 and 4). What a research opens names loads too ("Sparrow: rockets"). In Strike's row of loads an unknown one shows the research in the place of its name. **The computer does not learn them yet:** nothing in the rules lets it lay an airstrip, so they would cost it 1,200 s of its research line and buy nothing. They are out of `humanAi.research`; `hangar` may stay in its `works`, as it waits for Flying.
- **Online and the bugs:** a guest of the ship has all of it; his load tiles have no price, as he holds no battle data. The bug player has none of it.
- **Keep up** (the strip's panel, over the bays, once a hangar stands beside it): 0, 1, 2, the one asked for lit; beside the name "1 circling", "No coal", or at 0 "4 coal a minute each". Several strips in hand: each is told. No button more than `craft.keepMost`.

### Pictures
Drawn here (`tools/icons/v012/v0310hand.py`): `bay.empty`, `.building`, `.ready`, `.out`, `.loading`, `.mending`, `.waiting`. Everything else the hangar shows came with the aircraft's art (#121, `v0310air.py`): the three cards `card.make.*`, `craft.*`, `load.*`, `call.*`, `lift.*`,
and the five research cards, which both tracks had drawn: the ones already on main stay, mine are gone. `origin/main` is merged and the sheet made once more: everything has its picture, nothing is missing.

## 1d. An aircraft in hand: what works
Files: `Play/CraftHand.cs` (which one is in hand, for everybody), `Play/CommandsCraft.cs` (the hand), `Play/WarPanels.Craft.cs` (the panel), `Play/DirectPart.Air.cs` (the gun), `Play/DirectPart.Ask.cs` (the host's answer, for men and vehicles too).

- **Taking it:** a click on its hull (before the men aboard it), near it from far off when nobody else is there, on the edge of a Billygoat's circle, on the far end of a route or a lift. In its hangar the hangar answers; there a click on the row of a Billygoat or a Lifter Mach 1 takes it, and on a Sparrow's while it is out. One at a time: taking anything else lets it go. No box, no group number, no order keys.
- **On the land:** a ring round it at its own height, its name and what it does in one label with its health (through `Labels`), its circle or route stronger than the others', on both maps too. Under the mouse: a quiet ring and the same label.
- **Its panel,** where a building's stands: what it does, or why not in the rules' words; the seconds in its bay; health, engines out; whom its circle goes with; a Sparrow's load and cannon in passes, a Billygoat's rounds and rockets, clinker boxes; squads, wounded and crates aboard a Lifter Mach 1. **Come home** (grey when there is nothing to come home from), **Hangar**, and a Sparrow's loads, the same tiles as in its hangar.
- **Right click,** on the ground or a map: its circle goes there as wide as it was; a route's far end goes there. The rules don't say when a place won't do, so after 2 s without a change the window says "No room there" or "Off the map".
- **The camera:** twice, or the Follow key: it goes along. Look at selected too.
- **Its gun by hand (T):** with the mouse on it, or with it in hand and nobody else under the mouse. From over the gun's ball; right narrows the sight. T: from behind and above. The cross is the rules' own landing place; "Ours are there", "Dodging", "Turning", "No rounds" in the block at the bottom left, with rounds, rockets, metres and health. In the sight the aircraft isn't drawn, as an Ox isn't; its shadow is. It ends when the rules say so: it landed, or was shot down.
  **On its way home the gun stays in hand until it has landed:** that is how the rules have it.
- **Online:** frame 7 carries `Craft`, both ends. T waits for the host's answer, 2 s at most.
- **Medics aboard:** a Medic team in hand over a Lifter Mach 1, its sign, or the hangar it stands in: the rules are asked (`CanEnter` at its place). Only an answer that names that aircraft (`EnterGuess.Craft`, new) shows anything: "Medics aboard", or the shut door and why. Then one `Move`, `What` 2, for one team. Today no answer names one, so nothing shows and the click is a walk. **Medics out** is on its panel once `CraftView.Medics` names a team.
  The plan also names its row in the hangar's panel: that panel closes when a squad is taken in hand, so the hangar itself takes the click.

## 1e. A sergeant's request: what works
Files: `Play/RadioLine.cs` (the request as the window holds it, the line, the keys), `Play/WarMap.Asks.cs` (its mark), `War/BattleSim.War.AsksLay.cs` (asks': what Send would do). **With no request nothing is drawn.**

- **The line:** one plate at the small map's left edge, above the compass and the calls' name. Its picture, "Squad 4 asks for bombs", below it "Quarry, north side" or "240 m north of the ship", **Look** (9), **Send** (0) with the seconds, a thin line of the time left. Too long for its place: smaller letters.
  25 s, then only the map's mark is left until the minute is over; with the calls lit, or once he was looked at, the line comes back.
- **Its place is kept:** labels and the men's words stay off it, the Commander's panel goes above it, the online chat too. In a window so low that it would reach the Make bar it isn't drawn; the map's mark is.
- **Look:** the view glides there, near enough to see and wide enough for the whole line, which then lies on the land as Strike's own aim does: width, danger, bugs, ours in red, the known Rocket bug, the seconds or why not. The mouse on the plate shows the same.
- **Send:** one `AskSend` for one click; the button says "Sent" and takes nothing more for 2 s. Ours inside: red, "Ours are there", and the click looks there. It can't be flown: the reason, in red, and no click.
- **The seconds and the line are the rules':** the window asks `GuessCall` with the very order Send gives (the Number in `Group`, `Dir` 0: his own load), and asks' `GuessAsk` answers both. My stand-in for it (`AskLine.cs`) is gone.
  For wounded and ammunition it is one flight, not a route. When he asks for another load while the line stands, his words change.
- **On both maps:** his line, circle or square in a ring that breathes. A click looks there. The big map's key says who asks.
- Not at 16x and 64x, with the big map, the research tree or the menu open, by hand, or with the interface hidden (the marks stay on the maps, but for fast time).
- Left for others: his **bubble** (C4, 91); the one **click** of the radio (sound, 92): when `RadioLine.Of(c).Ask.Number` is a new one and `OnAir`.

## 1f. The rest
- **Keys page, Fixed keys:** the loads, land and ropes, 9 and 0, drawing, keeping a call in hand, the right click of an aircraft.
- **Field book:** health, speed and crew of the three aircraft; a card for each of the seven loads (what for, passes, danger to ours, the price of a pass); from what length the strip carries light and full loads; the Rocket bug's missiles and reach, once seen.
- **Hover words:** a man aboard the aircraft under the mouse says nothing beside its label. A squad in one says "Aboard Lifter Mach 1" wherever its doing stands ("Riding" before).
- **F12 Thoughts for an aircraft,** in Spectate too (`Play/DevThink.Craft.cs`, `War/BattleSim.War.CraftThink.cs`): told what, how far with it (its line, circle or trip), its way, why home, what it waits for, its bay, whom it goes for, whether it dodges, what it has left.
- **F12, Cheats, "Airstrip, hangars and aircraft here"** (`War/BattleSim.War.AirfieldCheat.cs`): from the place clicked it takes the first direction of 24 that will do, a full strip before a short one; lays it whole, two hangars, two Sparrows, a Billygoat, a Lifter Mach 1, all ready; and the research they and their loads need. All by the rules' own ways. The home end must still be near the base.
- **A lift or a circle that came to nothing** says why over its place for 5 s, as a strike does ("Bugs at the landing place", "Squad gone"): `AirBook.Trips`. A supply route doesn't: it tries again, and its panel says why.
- **"2 trips"** for two small squads that share a flight is "1" now (left over from lift's report): counted in seats, as the rules share them.

### Still to do
1. Look at every word and mark against what the rules really answer. The first that runs the game sees all of it for the first time.
2. "Medics aboard" and "Medics out" show by themselves once medics' lifter (83) answers. The aircraft's signs: picture (89).

### For others
- **medics' lifter (83):** `docs/ONLINE.md` 16.2: fill `EnterGuess.Craft` in every answer about an aircraft, refusals too; the order comes with the aircraft's own place at that moment, also when it flies.
- **picture (89):** signs: answer `IMarks.CraftUnder` (one line in `PlayPart.cs`, 0 until then) with the Number of the aircraft whose sign is there; the hand does the rest.
- *Done: asks (84).* An aircraft with Task KeptUp says "Circling", and Come home works on it as on any task.
- **An old fault, mended too:** an online guest's first T on a man or a vehicle always said "He can't be driven": `DirectPart.Enter` read `Steering()` before the host could have answered. It now waits, as for an aircraft's gun (`DirectPart.Ask.cs`).

## Left for others, or for this track's later parts
- **bugs and minds (85): with the computer's own airstrip, put the five back into `humanAi.research`** of `war.json`. They stood there so: `flying` after `rocketry`, `lifters` after `second_launcher`, `gunships` after `age_4`, `ground_crews` after `howitzer_tank`, `heavy_bombs` last.
- **picture (89): a laid strip has no planks on the land yet.** Until that is in, a finished strip that isn't in hand shows as levelled ground only (and on the maps). Its outline in `StripTool.Marks` is drawn only for pieces not begun and for the strip in hand, so nothing doubles when the planks come.
  `PlacesPart.Queue` already leaves it out.
- The end that is blocked while the other is open shows red, without a name: the rules name only what refuses the strip.
- The Mend box (K) takes no lines, so over a holed strip it says "Nothing to mend". Holes are mended by themselves, or with a right click.
- **Whoever runs the game first:** the hangar's panel is tall with loads open; it scrolls. Look whether the rows read well at 1280 wide.
- **Cost, not measured:** one question about a 600 m strip reads some 7,000 heights, hangar places included. It is asked at most `airstrip.asks` (8) times a second and only when the line changed. If it is felt while dragging, lower that number first.

## Shared files touched
| File | What |
|---|---|
| `WarView.cs` (the contract's) | Four fields at the ends of `CallInfo` (Hanging) and `CallGuess` (Load, Sparrows, Trips). Protocol 9 still |
| `Commands.cs`, `CommandsRts.cs`, `CommandsDraw.cs` | One line each: a map click armed with Strike, Cover or Lift in hand; `SendFromMap` hands it over; the hint line with a call in hand |
| `CommandsAide.cs` | The Commander panel stands above the calls and the aim's words over them; further left, above the compass, where the orders' block would reach it |
| `Ui.cs` | `Line` draws the same two passes without making garbage, for everybody |
| `CallMarks.cs`, `CommandsCalls.cs`, `WarMap.Calls.cs` | This track's own: changed throughout. `CallAim.InHand` is worked out from the row's number; `From` is gone |
| `interface.json`, `InterfaceData.cs` | Block `calls`: `row`, `rowWide`, `standing`, `noteSeconds` |
| `WarBar.cs` | The tool held (one field), `StripHand`, its ghost and marks (a call each), the page's name, price per piece, help line; strips left out of the plain lines' outline and hover; `Over` as wide as the line; a snapped ghost and its undo spot |
| `WarPanels.cs`, `WarMap.cs` | One calling line, and a fallen strip is let go; one and one |
| `Commands.cs` | `House`: a strip is under the mouse anywhere along it, after whatever stands or lies on it |
| `WarMap.cs` | A left button that went down on the ground is left alone over the map: for every tool, not only ours |
| `CommandsIntent.cs` | "Mend this" (two places); a meeting point, and labourers told "Go here", on a finished strip: the spot, not its middle |
| `CopyTool.cs`, `DeconstructTool.cs`, `FieldBook.cs` | Strips left out; "Hangar on it"; its price |
| `InterfaceData.cs`, `interface.json` | Block `airstrip` (13 numbers of the window; as everything in that file, no line on the settings page) |
| `GhostPass.cs`, `PlacesPart.cs` | `GhostHand.Clear` clears the strip's ghost; one call to draw it; strips left out of `Queue` |
| `war.json`, `V034Data.cs` | The airstrip's `canBuild`, page 4, slot 1; the page's name. The hangar's row: `canBuild`, page 4, slot 2; the five research rows without `hidden`, and out of the computer's list |
| `BattleSim.War.View.cs` | `BuildingKinds`: the strip's price and time are those of a piece |
| `BattleSim.War.Online.cs`, `docs/ONLINE.md` | The two refusals above. Nothing new is sent; protocol 9 |
| `docs/CONTROLS.md` 1n | What the mouse does |

Second half (the hangar):
| File | What |
|---|---|
| `WarView.cs` (the contract's) | At the ends: `StripNow.Held`, `BayNow.Hangs`, `HangarNow.Held`. Protocol 9 still; `docs/ONLINE.md` 16 |
| `BattleSim.War.Airstrip.cs`, `BattleSim.War.HangarBays.cs` | They fill those three |
| `BattleSim.War.Research.cs` | `Unlocks` names the loads |
| `BattleSim.War.BuildUi.cs` | R doesn't turn a hangar's outline: it would have turned its back to the strip |
| `WarBar.cs` | `partial`; two calling lines in the ghost, the help line, no edge snap |
| `WarPanels.cs`, `WarPanels.MakeBar.cs`, `WarPanels.Muster.cs` | Its panel (one line), letters, why Deconstruct won't; aircraft left out of the ship's tiles and bar; no meeting point |
| `CommandsIntent.cs`, `CopyTool.cs`, `FieldBook.cs`, `PlaySmoke.Panels.cs` | No meeting point; not copied; the three aircraft in the Field book; their tiles aren't the ship's |
| `interface.json`, `InterfaceData.cs` | Block `hangar` (5 numbers); `calls.rowWide` 142 to 160 |
| `assets/ui/icons` | The sheet: seven pictures added, none changed |

Last part (an aircraft in hand):
| File | What |
|---|---|
| `WarView.cs` (the contract's) | At the end of `CraftView`: `Rounds`, `Rockets`, `Passes`, `Belts`. Protocol 9 still |
| `Orders.cs` (the contract's) | At the end of `EnterGuess`: `Craft` |
| `BattleSim.War.Craft.cs` | Fills those four; nothing for the bugs' eyes |
| `BattleSim.War.CraftCoverHand.cs` | `ChinEye`: where the eye over the gun is, for the window |
| `FrameWriter.cs`, `FrameReader.cs`, `RemoteWar.War.cs` | Frame 7's last field; keys held are added up only for the same aircraft |
| `war.json` | `canCall` false out of `cover` and `lift` |
| `interface.json`, `InterfaceData.cs` | Block `craft` (12 numbers) |
| `Commands.cs` | Its tick, the right click, Esc, the two clicks, `ClearAll`, `OneHand`, what is followed: a call or a word each |
| `CommandsIntent.cs`, `CommandsOrders.cs` | Two wants (`Aboard`, `Fly`) with their badge and order; "Not for aircraft" |
| `CommandsCamera.cs`, `CommandsRts.cs`, `CommandsDraw.cs` | Look at, follow, "No numbers for aircraft"; a map's right click; its marks, the hint line; `NameOf` is static, for the panel |
| `PlayPart.cs` | `IMarks.CraftUnder`, with an answer of its own (0) |
| `WarPanels.cs`, `WarPanels.Hangar.cs`, `WarMap.Air.cs` | One calling line; the rows that take an aircraft in hand; the stronger circle |
| `DirectPart.cs` | Seven calling lines, one word in `Dispose`; the end of `Enter` is `TakenInHand`, for a guest's late answer |
| `BattleSim.War.CraftLift.cs` (lift's) | `TripTask`: a route that was moved while a trip still ends at the old place shows the new one |
| `AirPass.cs`, `AirPart.Pieces.cs` (picture's) | One aircraft may be left out of the picture and keep its shadow (`HiddenCraft`) |
| `docs/ONLINE.md`, `docs/CONTROLS.md`, `docs/DEV_NOTES.md` | What is sent; 1n; four notes |

Radio line and the rest (this part):
| File | What |
|---|---|
| `WarView.cs`, `CraftSlots.cs`, `BattleSim.V0310.cs` (the contract's) | `Load` at the end of `AskNow` and `AskSlot`, given on by `CopyAsks`. Protocol 9 still |
| `Overhead.cs` (strike's), `BattleSim.V032.cs`, `AskCache.cs` | `GuessCall` takes an `AskSend`: a line each |
| `BattleSim.Orders.cs` | One word: "Aboard Lifter Mach 1" |
| `Cheats.cs`, `BattleSim.Cheats.cs` | `CheatKind.Airfield`, the last; its line |
| `CallMarks.cs`, `CommandsCalls.cs`, `CommandsAide.cs` | A calling line each; the Commander's panel above the line |
| `CallMarks.Air.cs` | The aim's picture is `AirPicture` now, for a request too. Nothing else changed in it |
| `WarMap.cs`, `WarMap.Calls.cs` | A calling line each; the big map's key fits its words, and says "Calls and aircraft" |
| `OnlineWarPart.cs`, `PlayApp.Notices.cs` | The chat stands above the line |
| `DevPart.cs`, `DevThink.cs`, `HoverLabel.cs`, `FieldBook.cs`, `KeysPage.cs` | One tool; a calling line; one condition; three words; seven lines |
| `interface.json`, `InterfaceData.cs` | Block `radio` (12 numbers); the loads' words in `app.fieldBook` |

## Every new array, and the line that clears it
All are the window's: made anew with each battle or loaded save (`PlayContext`, its parts). None is kept by a slot of a body, squad, building or aircraft; a strip is named by its Number, never used again in a war.

| What | Kept by | Cleared by |
|---|---|---|
| `StripBook._strips` (16), `_hangars` (32) | place in this answer | written over by `CopyStrips`, `CopyHangars` every 5 ticks; only the first n are read |
| `StripBook._standing` (one, a bit a hangar) | place in this answer | made again with `_hangars` |
| `WarPanels._ringHangar` (one) | a hangar's Number | `Draw`, every frame |
| `WarPanels.RisingWords` (101, static) | per cent | never: the words for a number stay the same |
| `StripBook._needs` (8) and its words | load | made again each second while a row of loads is shown |
| `WarPanels._bayOpen` (one) | an aircraft's Number, never used again | a click on its row; a lost aircraft has no row |
| `WarPanels._hangWords`, `_offWords`, `_hangOf` (8) | load | made again when its name changes |
| `StripTool` (the line, the end held, the last answer, its words) | nothing: the one line in hand | `Forget`: laid, right click, Esc; `Close`: put away or another thing taken in hand |
| `StripTool._team` | a team's Number, 3 s at most | `Send`: told, or its time is over |
| `StripGhost` (one answer, two lots of boxes; static) | nothing | `GhostHand.Clear`, every frame, when nothing is in hand, and when the battle is left (`WarBar.Dispose`); the lots are emptied at each `Draw` |
| `CallAim._kept` (16, the rules' last answers), `_ask` (16), `Squads`, `SquadsAt` (16) | place among the squads in hand | `Let`: another call taken in hand, or put away. `_kept` holds for the very same question only, 5 ticks; the others are written over, only the first n are read |
| `CallAim.Infos` (12) | place on the bar | written over by `Read` every frame |
| `AirBook._craft` (64) | place in the list | written over by `CopyCraft` each tick |
| `AirBook._flown` (64) | an aircraft's Number, never used again | `Watch`, each tick: it flies another line, turned home, or is gone from the list; `Forget` when the tick goes back |
| `AirBook._notes` (8) | a ring; a call's Serial | shown until its tick; the oldest is written over; `Forget` |
| `CallMarks._rockets` (16), `Commands._callOrders` (16) | nothing | written over at each use |
| `Commands._mapCall` (one) | the click on a map | given, refused, 2 s over, or the call put away |
| `CallMarks._loadTips` (9), the aim's words | load; what they say | made again when that changes |
| the panel's words, the label's words | the Number they were made for | made again when the strip or what they say changes |
| `CraftHand.Chosen`, `.Over`, `.Want`, `Commands._airHand`, `_followCraft`, `_airClicked`, `_airToldN` | an aircraft's Number, never used again | `CraftTick`, each frame: lost, or another side played; `ClearAll`; `CraftAlone`; `AirMoved`. A followed one that is gone ends the following |
| `Commands._aboard` and what it was asked for | an aircraft's Number and a squad in hand | asked again when either changes or the hand does, and after an eighth of a second |
| `WarPanels._riders` (512) | place in the list of groups | written over each tick while the panel is open; only the first `_ridersN` are read |
| `DirectPart._air`, `_airAsk`, `_airTurnA`, `_airTurnB` | an aircraft's Number | `Leave`, `AirNot`; the turns at each taking |
| `DirectPart._manAsk`; `_askTill`, `_askOld`, `_old` | a body's Id, 2 s at most; nothing | taken, refused, Esc, `Leave`; set at each ask, `_old` runs out by itself |
| `Commands._airToldAt` | the order told last | written at each order |
| `RadioLine._asks` (1), `_groups` (512) | nothing | written over by `Read` each frame, by `Words` once a request |
| `RadioLine`'s words, `_looked`, `_sent`, `_said` | a request's Number, never used again in a war | made or asked again when the Number is another one; looked at only while `Stands` |
| `AirBook._went` (64) | an aircraft's Number, never used again | `Trips`, each tick: its task is over, or it is gone from the list; `Forget` when the tick goes back |
| `CallAim.SquadMen` (16) | place among the squads in hand | written over with `Squads`; only the first n are read |
| `DevPart._planes` (64) | place in the list | written over at each look; only the first n are read |
| `RadioLine._wordsLoad` | the request's load | with `_wordsOf` |
| `WarPanels._keepCoal` | the price a minute | made again when that number changes |
| `AskSlot.Load` (the rules') | the one request | `TakeAsk`, and `Fresh0310` when its squad's place is used again |
| `AirPart.HiddenCraft` (one, static) | an aircraft's Number | `DirectPart.Place`, every frame; `DirectPart.Dispose` |
| `Counted`, `PassWords`, `EngineWords` (static) | a number | never: the words for a number stay the same |

## Checked
Release build, whole: 0 errors, 18 warnings, as main, after each part. Number check: the same 266 old faults, none about strips, calls or hangars. Save check: the one old fault (`s_postsFull`). **Not run:** tests and the game. The same again after each part of hand3, the radio line, the rest and the review's fixes too: 0 errors, 18 warnings, 266 and 1.
**Garbage:** none made in a frame by the new files, by reading; words are made when the answer or the state changes.

## Faults the reviewers found, all seven real and mended
| Fault | Now |
|---|---|
| The ghost of a strip stayed in the next battle drawn (Spectate, behind the menu) | Cleared when a battle is left; the other ghosts in hand too |
| A strip taken down left an empty panel | It is let go |
| Several strips in hand: the buttons told one only | Deconstruct, Cancel and Keep it go to each. One with a hangar beside it is passed over; grey only when all have one. "Cancel" only when none has any ground levelled |
| A crate on a strip's middle couldn't be clicked | What stands or lies on a strip comes first |
| **A Strike being drawn flew when the mouse crossed the small map or the big one was opened, the button still down.** A long strip too | It waits for the button. Let go over the small map: to where it was last on the land, as over a panel. The big map opened meanwhile: the line goes, nothing is ordered |
| Labourers told "Go here" on a strip walked to its middle | To the spot |
| The Commander panel lay on the aim's words, and on the orders in a small window | Above them |

Then six more in the hangar, all real and mended:
| Fault | Now |
|---|---|
| The computer would learn the five researches and could use none | Out of its list until it can lay a strip (85) |
| The five research cards were drawn by two files; the sheet stopped after the merge | Main's stay; merged, the sheet made again |
| The ring of a row on the strip's panel was cut off by the panel | Drawn a frame later, before any panel, so it also lies under them |
| Several hangars in hand: a make could go to a full one and wait for good | One with a bay left comes first; one that comes down last |
| A hangar being built read "None ready", "Empty bay" twice | One line with its per cent; it counts for "ready" only when finished |
| "Meeting point" stayed armed when a hangar was taken in hand from the Make bar | Let go when what is in hand has none |

Then nine in the last part (one was found twice), all real and mended:
| Fault | Now |
|---|---|
| **T on a Billygoat never gave its gun in a single-player war,** nor to the host: let go in the same frame, "Left direct control" | `DirectPart.Steer` ends there when the press was about an aircraft; `Leave` clears all of it |
| With an aircraft in hand and the guns' aim open, a click on a map went to the aircraft | The aircraft takes it only with no other tool in hand |
| A guest who left the gun and pressed T again at once was thrown out: the old answer was taken for a new one | After a let-go no "yes" counts until a frame has named nobody, 1 s at most |
| The panel made "Vehicle 5" anew each frame | From a table |
| In a pause a moved circle stayed where it was on the screen, and "Off the map" was said though it was taken | Aircraft are asked afresh after every order; the verdict waits for five ticks too |
| A route moved while its Lifter Mach 1 unloads, hangs or rolls out: "No room there", though it was taken | The rules show the place told (`TripTask`) |
| From far off a click or T on a building took an aircraft flying near the mouse | Only when no man, gun or building of ours is under it. On its hull itself it still comes first |
| Keys page: "1 to 8 (calls lit)" | 1 to 7: there are never more |

Left as it is: in a very small window with the largest letters and many men's cards open, the Commander panel may still touch the Make bar or the orders.

## For DEV_NOTES
- What is drawn on the land while a panel is open is cut to that panel (`Ui._clip`). Keep what to mark, and draw it before the first panel of the next frame (`WarPanels.RingHangar`).
- `CopyHangars` gives hangars that are only ordered too: `StripBook.Ready` counts the finished ones; ask `Building(number).Built` before you speak of bays.
- `StripBook.Of(c)` has the strips and hangars for every part of the window, asked once every 5 ticks, and their words. Use it; don't copy them again.
- The land under the mouse is the old ground. To draw on a plane that isn't there yet, give `Ui.Project` the lift `height - c.Battle.Ground(x, z)`: both are metres above sea level (`StripTool.Stroke`).
- `IUi.Ring` makes a little garbage at each call (a lambda); `Line`, `Line2`, `DashedRing` and `Fan` don't.
- A call in hand is known by its row (`CallAim.Row`), never by its place on the bar: places move when a row appears. Make its order with `CallAim.Orders` and ask the rules with `CallAim.Ask`, which keeps the answer for 5 ticks.
- Aircraft for the window: `AirBook.Of(c).Craft(war)`, asked once a tick for everybody.
- What opens at the bottom left must stand above the small map (`CallAim.MapAt.Y`, less 28 for the words over the calls): the bar grows to the right with each call.
- A left button that went down on the ground is the ground's until it comes up, over panels (`Ui.Begin`) and over both maps (`WarMap._leftHere`). Whoever eats `LeftDown` in the middle of somebody else's drag makes the hands think it was let go.
- What is static and drawn in the world (`GhostHand`, `StripGhost`) is cleared in the `Dispose` of the part that writes it: the next battle may be drawn without that part (Spectate, behind the menu).
- The parts' `Update` and `Draw` run in the order of `IPlayPart.Order`: the maps (20) before the calls (48) before the hands (60). What the hands decide is seen by the map one frame later.
- A thing made at another building than the ship (`Made.Craft`) must be left out of the ship's tiles and the Make bar: both take every make of ours.
- Whether something may be taken down is the rules' to say: `StripBook.WhyHeld` has the words, `Held` in the view the answer.
- A building that may be built gets a place in `BuildingKinds`, the copy tool, the pipette, undo and the Field book by itself. One that has an order of its own must be left out of the copy tool, and refused as a `Build` at the host.
- `BuildingInfo.Cost` 0 reads "Free" on the tile: a thing with a price of its own gets it in `BuildingKinds`.
