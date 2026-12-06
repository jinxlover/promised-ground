# b5-select (wave 1): single men, Ctrl+number squads, the command panel, double-click follow

Branch `track/b5-select`, worktree `E:/Dirtside-data/wt/b5-select`, cut from `build5` (3edc932, after C0).
Items 24, 4, 31 (no Fill a squad text anywhere: none added). Plans: AA 3-6 + check5-AA, AE items 4 and 31, Z5-critic C1, EXEC5 select brief.

## Done
- **Single men (24).** Click or box on riflemen or Engineers takes those men only (Shift adds or takes out). Guns, crews, trucks, workers, Ploughs and tanks stay whole. A squad's card or map sign takes the whole squad or band. A box holding every man of a squad takes it whole. At most 64 men in hand (`int[64]`, no garbage).
- **Broken men** have no white circle, can't be clicked ("He is running: wait until he steadies"), drop out of the hand and are never split.
- **Ctrl+1..9 on loose men** makes a new squad on that number ("Squad 14 made: 3 men. 1 brings them back"). More than 11 men: several squads joined as one band. Riflemen and Engineers: two squads on the same number. On whole squads Ctrl+number still saves a group. A whole squad picked as men is not copied: it simply is the squad.
- **Any order to loose men** splits them off first as a new unnumbered squad ("3 men split off as Squad 14"); their old squad keeps its own orders. The split happens on the right button's press, so a **double right-click** (within `commands.forceWindow` 0.35 s) gives the NEW squad the same order with `Force` set (the rule that reads Force is men W2's).
- **Detach (sim, `Battle/BattleSim.Detach.cs`).** Men are copied in order into a free squad slot (job, kit, rank, ammunition, health travel on the man), their old places left as nobody; the officer goes with his men; the new squad copies hold fire, Hold, formation and steadiness, starts with Stop, is the player's (`Aide = 0`), in no band. Refused: in a bunker, truck, ward or bed ("Get them out first"); broken; down, asleep or carried; carrying a man; driven by hand; not riflemen or Engineers; no free slot ("No room for another squad": nothing moves). Only in a war. Nobody is made and nothing is paid. Small squads are never topped up.
- **`CopyMan` / `CopyMade` / `DetachWhy`** filled in. `ManInfo` gained `Ammo` (0..1).
- **Command panel (4), `Play/CommandPanel.cs`**, bottom right (left of the corner buttons). Header: the name only. Grid 4 x 3, key in each corner: Move, Attack move, Stop, Hold / Build (Engineers, Plough, workers) or Trench (rifle squads), Fall back, Hold fire, Patrol / Join, Split, Commander, Deconstruct. The Sower: Move, Attack move, Stop, Hold, Fire mission (click a spot or drag a line; G does the same with only Sowers in hand). Guns and other vehicles: no Build. Workers: their orders grey ("Workers go where the work is"), Build and Deconstruct live. Formations as a slim row under the grid. No Back button: clicking off closes it. Gone in first person. The old bottom-left buttons are removed.
- **Profile cards** above the grid for every man in hand (and the men of a selected squad): job tag (RF, MG, AS, LN, MD, EN, SG, OF ...), rank bars, health and ammunition bars, kit letters; hover for the words; click: only him; Shift+click: out. Up to `profile.most`, then "+n".
- **Build menu above the panel**, its width, growing upward, scrolling when the window is short. Each builder its own list from war.json `builtBy`: Engineers everything with the Buildings, Power and Works tabs and the Make list; Plough: trench line and earth bank; workers: trench line, earth bank and Deconstruct; rifle squads have no menu: Trench (or B) takes the trench line and their own engineer digs it with his mates (the squad walks to the line and holds). With nothing in hand B and "Build (B)" open the Engineers' menu as before.
- **Double left-click follows (31).** On a man, a card or a map sign: selected, and the camera follows it (keeps zoom and turn). Moving the camera (keys, edge, Alt+middle drag), a jump (small map, Home, a number twice) or Esc ends it; it ends by itself when what it followed is gone. "Following: Squad 7 (Esc)" at the top. **Ctrl+click** a man: every man of his job on screen (Shift+Ctrl adds); on a gun, truck or Plough: every one of that kind on screen.

## Joint and outside lines (one each)
- `Orders.cs`: `ManInfo` gains `float Ammo = 1` (last).
- `WarView.cs`: `BuildingInfo` gains `string[]? BuiltBy = null` (last) and `By(builder)`.
- `PlayPart.cs` (PlayContext): `Builder` and `PanelAsks` strings (the panel tells the build bar whose menu, and which button was pressed).
- `War/WarData.cs`: `BuildingData.BuiltBy`; `War/BattleSim.War.View.cs` passes it on.
- `War/BattleSim.War.Build.cs`: one line: a trench line given to a rifle squad goes to `SquadDigs` (in `BattleSim.Squads.cs`).
- `PlayApp.cs`: one line: the commands get the camera hand (`CameraHand`) for following.
- `WarPanels.cs`: one line: Alerts stand above the command panel.
- Data: war.json `bank` and `trench_line` rows gain `builtBy` (no new numbers, so no settings lines).
- Tests: `CommandTests` one assertion: a double click now selects one and follows (it took all of that kind).

## Checks (each run with `tools/run.py --max 3`, each broken once on purpose)
- `B5DetachTests` (3): three men split off with jobs kept and the old squad keeps the rest; 14 riflemen + 2 Engineers = a band of two plus an unjoined Engineers squad; bunkered, broken and driven men refused, and a whole squad is not copied. Broken by: old place not cleared, no band joined, broken men let through: all 3 failed; restored, all pass.
- `B5PanelTests` (4): every kind (nothing, Engineers, Plough, workers, rifleman, rifle squad's engineer, guns, vehicle, Sower) draws its panel and its own menu; each grid button gives the order its key gives; every name the tutorial points at in the hands and build bar still exists; the follow camera stops on a pan key, a jump, when gone, and on Esc. Broken by: lists ignoring the builder, Stop button giving Hold, renamed formation buttons, pan not ending the follow: all 4 failed; restored, all pass.
- `SaveTests` (7) pass (new sim fields are marked `Save.Made`). `CommandTests` and `B5ContractsTests` (word test) pass. Solution builds with no new warnings.

## Not done / for other tracks
- **T with men in hand** takes a man of their squad, not necessarily the one picked: `DirectPart.cs` is fp W1's (`c.Chosen` holds the man's squad).
- **The forced order's rules** (no cover, no breaking off) are men W2's: the hands already send `Force`.
- **The fire mission's rules** are sower W3's: the hands send `OrderKind.FireMission` (X, Z, ToX, ToZ).
- **Tutorial (W5):** "Click a soldier first" now selects one man, who splits off on the order; better "click the squad's card". The formations line says "bottom left": now bottom right. `recipe.*` names are the works' panel (untouched).
- **Docs (W5):** CONTROLS.md / HOW TO PLAY: the panel is bottom right with Build above it; rifle squads' Trench; a worker can be clicked for the workers' panel.
- `PlaySmoke` scripts (the lead's) that click a soldier and then send "his squad" will now move one man.
- Plain battles (not a war) keep whole-squad selection: Detach needs a war's free squad slots.

## Please try this in the game
1. Click one rifleman. Only he has a circle, and his card shows bottom right above the buttons.
2. Box 3 men of one squad and 2 of another, press Ctrl+1. A new squad of 5 gets its own card; the old squads keep the rest. Press 1: it comes back.
3. Click a squad card or map icon: the whole squad is lit, its men's cards show.
4. Pick 2 men and right-click: only they go. Right-click twice fast: they go forced.
5. Pick 14 riflemen and 2 Engineers, Ctrl+2: a joined squad and an Engineers squad, both on 2.
6. Pick men in a bunker and press Ctrl+3: "Get them out first".
7. Select Engineers, press Build: the menu opens above the panel with its tabs. A Plough: only trench line and earth bank. Click a worker: Build gives trench line, bank and Deconstruct. A rifle squad: Trench puts a trench line in hand; their engineer digs it.
8. Double-click a man or a card: the camera follows. Pan, or press Esc: it stops. Ctrl+click a gunner: every gunner on screen.
9. Select a Sower: Fire mission, then click: the order goes (the salvo itself comes with the Sower track).

## Questions for the owner
1. The header is the name only ("Squad 7", "Engineers #2"; several: "Squad 7 and 2 more"). Men picked from a squad show that squad's name. Fine?
2. Guns and tanks show no Build button at all (rather than a grey one). Fine?
3. A worker clicked selects "the workers" as one (their panel: Build, Deconstruct); they take no Move orders. Fine?
4. Riflemen riding a truck can be clicked, but an order to them is refused ("Get them out first"). Should a click on a riding man take his whole squad instead?

## Review (wave 1 review pass)
Read the whole diff against AA 3-6, check5-AA, AE items 4 and 31, Z5-critic C1 and the owner's item 24 answers. Two defects found and fixed; the rest holds.
- **Fixed: the squad cards lost their background.** In `CommandsDraw.cs` `Card`, a `//` comment added mid-line hid the card's own `ui.Box`, so every card in the strip was drawn with no box behind it. Now a `/* */` comment.
- **Fixed: a refused split was asked again every frame.** With loose men in hand and a building picked up (B, then a piece), `Commands.Update` called `Loose` each frame; if the men were refused (in a bunker, say) a Detach went to the rules and the refusal was said every frame. Now the refused men leave the hand once.
- Checked and right: Detach (refusals incl. ward/bed and broken, officer moves, Holds copied, Stop, Aide 0, band past a squad's places, riflemen and Engineers apart, no top-up, no allocation per tick, new state marked); single men vs whole icons (GroupOf gives the band head, so a box over one squad of a band takes men, not the band); 0.35 s forced double right-click on the new squad; panel grid, header, Sower, workers, formations row, first person; Build menu above the panel with each builder's list; follow and its stops; Ctrl+click. No "Fill a squad" text.
- Built clean (0 errors); `B5PanelTests` 4/4 pass after the fixes.
