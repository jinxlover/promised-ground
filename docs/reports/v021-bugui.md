# v021-bugui: the bug player's screen (v0.2.1)

Brief: `E:/Dirtside-data/v021-prep/track-v021-bugui.md`. Branch `track/v021-bugui`, worktree `E:/Dirtside-data/wt/v021-bugui`. Built only; nothing run (testing rule).
Everything here shows only in a war played as the bugs (`ISideWar.PlayerSide == Bugs`), so until v021-side joins nothing changes on screen.

## Done
- **Contract** A, B, C, D copied byte for byte from the brief (first commit 7e45e604). No contract edits after.
- **Names**: `data/bug_names.json` (kinds, places, Sap, lessons, shells, every `why.*` key, `lessonwhy.1-5`, `count.*` incl. `count.nests/bugs/beadles/points/men`, buttons, panel words). `tools/release_needs.txt` has it.
- **Grow bar** (`WarBar.cs`): bug kinds with canBuild, bug words, bug stores for prices; no Deconstruct/copy/undo/turn-outline in a bug war (a bug building is taken back from its panel).
- **Panels** (`WarPanels.cs` + new `BugPanels.cs`): corner buttons Grow (B), Lessons, The swarm, Records. Great Comb / colony Burrow: bugs/room, households, its buildings, raise tiles (one per shell, Mixed, Taper switch once flame is known), queue with take-back. Other bug buildings: health, growth, Take back (`Remove`). The swarm panel: BugSummary, stores, every place (click looks at it).
- **Household panel** (`CommandPanel.cs`, `PanelKind.Nest`): Move, Attack, Stop, Hold, Fall back, Add a Beadle (`Psybug`, price shown), Found here, Dig, Back to the swarm (`Auto`); a line with its Beadles.
- **BugHands.cs** (Order 59): Found and Dig clicks (takes the click and release; right click/Esc disarms), refusal words after every order (`BugWhy`), the red "N households out of reach" line (click looks at the first).
- **LessonsPage.cs**: points, lessons in rows by their `after` chain, Learn under each card (lit when Why 0, else the reason). The research key and button open it in a bug war (handled in WarPanels; `ResearchTree.cs` untouched).
- **BugCircles.cs**: link circles, Beadle circles (hive.linkPsybug), dim ring over a chosen bare household, red cross under the mouse out of range.
- **HudStrip.cs**: the Hive's stores (iron, copper, coal, sap). **WarMap.cs**: ours/theirs by side, Beadle circles, bug key, words. **FieldBook.cs**: Bugs / Places / Lessons / Shells shelves in the bugs' words.
- **Icons/cards**: `tools/icons/v012/v021bugui.py` (order.psybug/found/dig/swarm/learn, lesson.*, shell.*), `wanted()` asks for them and for every bug canBuild building, the Great Comb and the nest make. Cards rendered on the CPU by `tools/blender/cards/v012_v021bugui.py` (loader needs the `v012_` prefix). `make_icons.py --check`: nothing missing (153 names). The sheet is now 4096 x 4096 (was 4096 x 2048).
- `docs/CONTROLS.md` section 1g.

## Not touched
The sim, View.cs, WarView.cs, Orders.cs (only the contract hunk), SideView.cs (only the contract), Commands*.cs other than CommandPanel.cs, ResearchTree.cs, DevDraw.cs.

## Notes for the joiner
- The household panel needs v021-side's "mine" (Commands' `Mine()` by side) so households can be chosen at all.
- Raise queue entries show "Household" only: `QueueNow` doesn't carry the shell.
- Choices: Found goes to the first chosen household; Dig uses the first chosen household with a free Tunnel bug, else -1; a click within 8 m of a lone bug hole of ours digs from that hole.
- Refusal words are told after any deed starting "order ", "place ", "make ", or "unmake", "learn", "remove".

## Review fixes (all six findings taken)
1. Small map in a bug war: the men's commander lines and supply lines are no longer copied (`WarMap.Ask`), so neither they nor their mouse-over words show through the fog. Worn roads stay (filtered by what was seen).
2. "Take back" only on buildings the player grows (`k.CanBuild`: Seam, Gardens, Burrow, Comb); warrens no longer offer it.
3. `bug_names.json` now has v021-side's top-bar keys (`count.*.short`, `count.psybugs` = Beadles, `sign.nest(s)`, `say.swarm`); `count.coming` is "Coming" (bugui lower-cases it inside "Beadles 2, 3 coming").
4. The Hive's word on the small map is "Great Comb" (`map.home`).
5. Every `map.*` and `book.*` word is in the file now.
6. Add a Beadle / Back to the swarm for several households: each refusal is read, the first is told with how many, e.g. "Not enough (2)".
Build: Release, 0 errors.
