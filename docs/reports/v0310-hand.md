# v0310-hand (issue 90)

Everything the player touches of the aircraft, the strip and the requests. Branch `upstairs/v0310-hand`.

| Part | State |
|---|---|
| **1. The strip** | Done, below |
| **2. The calls: Strike, Cover, Lift** | Done in the window, below (1b). Their tiles show once the rules give their rows |
| 3. The hangar's row, its ghost's seconds, its bays and Keep up in the strip's panel, research cards | Waits for hangar (77) |
| 4. Radio line, an aircraft in hand, its gun by hand, medics aboard | Waits for strike, cover, lift, asks |

**Built and read, never run:** nobody has seen any of this in the game.

## 1. The strip: what works
- **Build list, fourth page Aircraft, letter R: Airstrip**, with its price and time for each 30 m. No research is asked for yet: the five research rows are the hangar's, which must then put `"needs": "flying"` in the airstrip's row too.
- **Drawing** (`Play/StripTool.cs`): press at the home end, drag, let go; or click and click. Whole pieces, whole degrees. Shift keeps it in hand. Right click or Esc: the line first, then the tool. Refused: the line stays, with the reason.
- **Its ghost** is what the rules answer (`GuessStrip`), piece by piece: planks on the **finished** ground (`Places/StripGhost.cs`), so one sees where it cuts in and where it is filled. Green; amber while goods are short; red with a cross where the ground won't do.
  Green edges where a hangar fits, on each side. The air before each end, red where something tall stands in it. What is in the way is outlined and named ("Bunkhouse in the way"). Words: "420 m: light loads", "600 m: full loads", shorter "no Sparrows"; price, time, earth.
- **Longer:** with it in hand the ends of every strip are ringed; a press on one draws on from there. **Longer** on the panel takes it in hand.
- **Who builds it:** the Engineers or Construction Vehicle in hand are sent there once it stands in the list, the labourers in hand too. Else the rules' own.
- **Mending:** by itself. Engineers or labourers in hand over a strip with holes: "Mend this".
- **Taking down:** its panel, or the Deconstruct tool; "Hangar on it" when a hangar stands beside it. "Cancel" and Ctrl+Z before any ground is levelled.
- **On the land:** what is ordered and not begun has a faint outline. Everything else is drawn only for the strip in hand: each piece by how it stands, a cross on a hole, its lanes. The mouse resting on it: one label.
- **Its panel** (`Play/WarPanels.Strip.cs`): the strip as a bar, a cell a piece (earth, stone and planks filling up, holes dark with red edges, a red spot for a red lamp), ticks where light and full loads begin; "Levelling, 12%", "Laying planks, 60%", "Light loads", "Full loads", "Strip cut";
  its length and how much is whole; what it waits for; why an aircraft was refused ("Bugs on the strip", "Men on the strip", "Wreck on the strip", "Strip in use"...).
- **Both maps** (`Play/WarMap.Strip.cs`): a pale line at its true width, holes red, work amber, a bar at the home end. Name and words on the big one. The bug player sees the part his bugs saw.
- **It sends `StripDraw`, never `Build`.** Copy and paste leave strips out. The host now refuses a `Build` of a strip and ask 0 about one: they went round the 4 a second.
- **A hangar's ghost** already stands where the rules move it (`BuildGuess.Snapped`), for any building of ours that isn't put on a wall; undo looks there too. Its tile stays hidden with its row.

## 1b. The calls: what works
**Nothing of it shows yet:** the rows `strike`, `cover` and `lift` of `war.json` `calls` come with their tracks. Until then the bar is as it was, and the four calls from the ship go the same new way.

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

### Still to do, once hangar, strike, cover and lift are in
1. Look at every word and mark above against what the rules really answer. The first that runs the game sees all of it for the first time.
2. Hangar: its ghost's seconds to the home end; its panel with the two bays and Keep up; Make tiles; research cards out of hiding, with a load's research named on its row ("Needs Research" now comes only from the aim).
3. An aircraft in hand: click it, its sign or its circle; its small panel, Come home; a right click moves its circle or route. The circles are drawn but can't be clicked yet.
4. Medics aboard and out. The radio line (9 looks, 0 sends), its bubble and its map mark. The Billygoat's gun by hand (T), with `Keep` and `Sight` called for its blocks and its sight.
5. The Keys page, the Field book, the hover words, F12 Thoughts for aircraft.
6. Merge `origin/main` (#115, #116 and later).

## Left for others, or for this track's later parts
- **picture (89): a laid strip has no planks on the land yet.** Until that is in, a finished strip that isn't in hand shows as levelled ground only (and on the maps). Its outline in `StripTool.Marks` is drawn only for pieces not begun and for the strip in hand, so nothing doubles when the planks come.
  `PlacesPart.Queue` already leaves it out.
- The end that is blocked while the other is open shows red, without a name: the rules name only what refuses the strip.
- The Mend box (K) takes no lines, so over a holed strip it says "Nothing to mend". Holes are mended by themselves, or with a right click.
- The strip's sign with the number of ready aircraft, Keep up and the bays: part 3.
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
| `war.json`, `V034Data.cs` | The airstrip's `canBuild`, page 4, slot 1; the page's name. **The hangar's branch adds a row after this one: the two lines will clash, keep both** |
| `BattleSim.War.View.cs` | `BuildingKinds`: the strip's price and time are those of a piece |
| `BattleSim.War.Online.cs`, `docs/ONLINE.md` | The two refusals above. Nothing new is sent; protocol 9 |
| `docs/CONTROLS.md` 1n | What the mouse does |

## Every new array, and the line that clears it
All are the window's: made anew with each battle or loaded save (`PlayContext`, its parts). None is kept by a slot of a body, squad, building or aircraft; a strip is named by its Number, never used again in a war.

| What | Kept by | Cleared by |
|---|---|---|
| `StripBook._strips` (16), `_hangars` (32) | place in this answer | written over by `CopyStrips`, `CopyHangars` every 5 ticks; only the first n are read |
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

## Checked
Release build, whole: 0 errors, 18 warnings, as main, after each part. Number check: the same 266 old faults, none about strips or calls. **Not run:** tests and the game.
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

Left as it is: in a very small window with the largest letters and many men's cards open, the Commander panel may still touch the Make bar or the orders.

## For DEV_NOTES
- `StripBook.Of(c)` has the strips and hangars for every part of the window, asked once every 5 ticks, and their words. Use it; don't copy them again.
- The land under the mouse is the old ground. To draw on a plane that isn't there yet, give `Ui.Project` the lift `height - c.Battle.Ground(x, z)`: both are metres above sea level (`StripTool.Stroke`).
- `IUi.Ring` makes a little garbage at each call (a lambda); `Line`, `Line2`, `DashedRing` and `Fan` don't.
- A call in hand is known by its row (`CallAim.Row`), never by its place on the bar: places move when a row appears. Make its order with `CallAim.Orders` and ask the rules with `CallAim.Ask`, which keeps the answer for 5 ticks.
- Aircraft for the window: `AirBook.Of(c).Craft(war)`, asked once a tick for everybody.
- What opens at the bottom left must stand above the small map (`CallAim.MapAt.Y`, less 28 for the words over the calls): the bar grows to the right with each call.
- A left button that went down on the ground is the ground's until it comes up, over panels (`Ui.Begin`) and over both maps (`WarMap._leftHere`). Whoever eats `LeftDown` in the middle of somebody else's drag makes the hands think it was let go.
- What is static and drawn in the world (`GhostHand`, `StripGhost`) is cleared in the `Dispose` of the part that writes it: the next battle may be drawn without that part (Spectate, behind the menu).
- The parts' `Update` and `Draw` run in the order of `IPlayPart.Order`: the maps (20) before the calls (48) before the hands (60). What the hands decide is seen by the map one frame later.
- A building that may be built gets a place in `BuildingKinds`, the copy tool, the pipette, undo and the Field book by itself. One that has an order of its own must be left out of the copy tool, and refused as a `Build` at the host.
- `BuildingInfo.Cost` 0 reads "Free" on the tile: a thing with a price of its own gets it in `BuildingKinds`.
