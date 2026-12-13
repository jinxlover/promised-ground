# v0310-hand (issue 90)

Everything the player touches of the aircraft, the strip and the requests. Branch `upstairs/v0310-hand`.

| Part | State |
|---|---|
| **1. The strip** | Done, below |
| 2. Calls: Strike, Cover, Lift; the loads row; the faults in `CallMarks.cs` and `CommandsCalls.cs` (ONLINE 16.2, hand) | Not begun |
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
| `WarBar.cs` | The tool held (one field), `StripHand`, its ghost and marks (a call each), the page's name, price per piece, help line; strips left out of the plain lines' outline and hover; `Over` as wide as the line; a snapped ghost and its undo spot |
| `WarPanels.cs`, `WarMap.cs` | One calling line; one and one |
| `Commands.cs` | `House`: a strip is under the mouse anywhere along it |
| `CommandsIntent.cs` | "Mend this" (two places); a meeting point on a finished strip is the spot, not its middle |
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
| `StripGhost` (one answer, two lots of boxes; static) | nothing | `GhostHand.Clear`, every frame and when nothing is in hand; the lots are emptied at each `Draw` |
| the panel's words, the label's words | the Number they were made for | made again when the strip or what they say changes |

## Checked
Release build, whole: 0 errors, 18 warnings, as main. Number check: the same 266 old faults, none about strips. **Not run:** tests and the game.
**Garbage:** none made in a frame by the new files, by reading; words are made when the answer or the state changes.

## For DEV_NOTES
- `StripBook.Of(c)` has the strips and hangars for every part of the window, asked once every 5 ticks, and their words. Use it; don't copy them again.
- The land under the mouse is the old ground. To draw on a plane that isn't there yet, give `Ui.Project` the lift `height - c.Battle.Ground(x, z)`: both are metres above sea level (`StripTool.Stroke`).
- `IUi.Line` and `Ring` make a little garbage at each call (a lambda); `Line2`, `DashedRing` and `Fan` don't.
- A building that may be built gets a place in `BuildingKinds`, the copy tool, the pipette, undo and the Field book by itself. One that has an order of its own must be left out of the copy tool, and refused as a `Build` at the host.
- `BuildingInfo.Cost` 0 reads "Free" on the tile: a thing with a price of its own gets it in `BuildingKinds`.
