# v0.1.1 track select (wave 2): report

Branch `track/v011-select`, worktree `E:/Dirtside-data/wt/v011-select`, cut from `v011` at 7fcb91e (after the wave 1 join).
Plan: A3 notes 6, 10, 14, 24, 28, added point 11, memory item 4; A3.1 and A3.3 from the owner's answers (EXEC011 sections 0, 6, 7 q1).

## Status: done

## Done
- **A3.1 selection.** A click on one man selects him alone; a squad's card (or sign), or a box round all of it, selects the whole squad. An order goes to what is selected: one man (or several single men) take it alone, each in his own squad, side by side where it sends them (their ghosts show the same spots). Nobody is split off: he stays in his squad and on its card. The next order to his whole squad brings him back into its order. Only Ctrl+number makes a new squad.
  - Rules (`Order.Man`, `BattleSim.Orders.cs`): a man alone takes Move, Attack, Patrol, Follow (walks to them), Hold, Stop, Fall back, Face and Hold fire. Other orders (build, join, commander, enter a bunker's seats) go to his whole group. A runner told alone stops being the runner. A man alone isn't picked as runner or rescuer, doesn't hold back his squad's "arrived", and isn't waited for when it digs in. Saved with the war.
  - T (`ChosenMan`) is the man clicked last, if he is still in hand.
- **A3.3 command panels**, one per kind (table below; `RowOf` in `CommandPanel.cs`). Rifle squads keep the formation row; nobody else has it.
- **Item 11, squad cards invisible.** Cause: each card was drawn at the strip's top plus the strip's height again (`_stripAt + (x, y)` with `y` already a window height), so a whole window lower, off the screen. The arrows used `y` alone and showed. Fixed (`CardPlace`).
- **Note 6:** the strip is named (`squads.strip`) where it is drawn now; `Commands.HoldStrip` keeps it up (for the tutorial track to set).
- **Note 10:** "Engineer team N" on the panel header and labels, "E N" on the strip card. N is given once and kept; a group that stops being Engineers or has nobody left gives its number up. Worked out again after a load.
- **Note 24:** squad and gun labels lose "ammunition N%" / "shells N%" and steady/uneasy/shaken/breaking. The sign's "Short of ammunition" is "Low on ammo". Full labels already stay out of every panel and the tutorial box (`Labels.Draw` keeps all panels' places).
- **Note 14:** one man selected: "One man.  Ctrl+1 to 9: a new squad". Hover help shortened.
- **Item 4:** a double tap of a number brings the view to the group (it existed; now also a jump that ends a glide). Checked.

## Panel table as built (corrections to docs/CONTRACTS.md, fixed there too)
Rifle squad: Move, Attack move, Stop, Hold, Hold fire, Patrol, Fall back, Trench, Build, Join, Split, Commander + formations. Engineers: Move, Attack move, Stop, Hold, Build, Deconstruct. Construction Vehicle: Move, Stop, Hold, Build, Deconstruct. Sower: Move, Stop, Hold, Fire, Hold fire. Battle tank: Move, Attack move, Stop, Hold, Hold fire. Howitzer tank: Move, Stop, Hold, Fire, Hold fire. Guns: Fire, Stop, Hold fire.
- **Workers: Build, Deconstruct** (table said Move, Stop, Build): workers aren't a group the rules send anywhere.
- **Truck: no panel**: cargo trucks can't be selected and the rules have no Unload order.
- Guns' Hold fire gives the rules' Hold for guns (they start no shoot by themselves). Howitzer tank Fire: click a spot (the rules' Fire). Names: `order.fire` (guns, howitzer tank), `order.firemission` (Sower).

## Not done / for other tracks
- The rifle squad's Build button sends "build" to the build bar; today the bar answers a squad with the trench line. The field list (trench line, earth bank, ammo crate) is the build bar's (buildbar W2, `WarBar.cs`).
- Tutorial (W3): set `HoldStrip` while a step points at `squads.strip`; step "men" still speaks of the old splitting.
- `CommandTests.What_the_pointer_says_is_what_the_right_click_orders` fails at line 92, **already at 7fcb91e before my work** (checked): a right-click soon after the Face drag counts as a double right-click (forced) and says nothing. Not changed.

## Joint lines and lines outside my files
- `Orders.cs`: `Order.Man` comment filled in; `ICommanded.ManHoldsFire(body)` appended (default false).
- `War/BattleSim.War.DigIn.cs`: a man told alone is skipped when a squad counts who has arrived to dig in (one line).
- `docs/CONTRACTS.md`: panel table rows corrected (above).
- `tests/Dirtside.Tests/B5PanelTests.cs`: rig gains words/boxes/places, `FrameAt`, `Desk(engineers)`, `Riding(kind)`; expectations follow the new panels; the Construction Vehicle's menu now has every building (C0's rule, the old line was stale).

## Checks and how each was broken (each run with `tools/run.py --max 3`)
`tests/Dirtside.Tests/V011SelectTests.cs` (Desk rig) and `tests/Dirtside.Sim.Tests/V011AloneTests.cs`:
1. One man then an order: he alone goes, mates stay, squads unchanged; then the card and an order: the whole squad goes, him too. Broken: the rules gave Man orders to the whole squad: "a mate went with the man ordered alone".
2. Ctrl+number makes a squad; a double tap looks at it. Broken: Ctrl+number didn't split (count failed); and the double tap removed ("didn't bring the view").
3. T takes the clicked man. Broken: first man in hand: failed.
4. No label says ammunition/steady. Broken: old words back: failed.
5. Each panel kind shows its row. First version compared the code with itself and passed while broken; now holds the table. Broken: Patrol added to Engineers: failed.
6. Strip cards draw inside the strip while up. Broken: old card place: "only 0 boxes drawn".
7. Engineer team keeps its number. Broken: counting live teams: failed.
8. Alone man saved and loaded; his squad's order brings him back. Broken: no rejoin: failed.
Also run once: B5PanelTests, CommandTests, B3IdleTests, DirectTests (only the old failure above), SaveTests. No new build warnings.

## Please try this in the game
1. Click one rifleman, right-click somewhere: only he goes; the squad's card still counts him.
2. Click that squad's card at the bottom, right-click: the whole squad goes, him with it.
3. Click one man, press T: you take that man.
4. Hover the bottom of the screen: the squad cards show between the arrows.
5. Select each kind (rifles, Engineers, Construction Vehicle, workers, Sower, battle tank, howitzer tank, guns): each panel shows its own buttons.

## Questions for the owner
1. A man ordered alone stays alone until his whole squad is ordered (by its card). Shift+click several men gives each his own spot. Is that right?
2. Cargo trucks: you can't select them today, so they have no panel. Should they become selectable (Move, Stop, Hold, Unload)?

## Review (6 Dec 2026)
Read the whole diff against v011. Item 11's cause checked (cards placed at `_stripAt + (x, StripY)`, a window lower); fix and the rest of A3.1, A3.3, notes 6, 10, 14, 24, item 4 hold.
- **Fixed: a man told alone on Patrol walked once to the far end and stopped there**, and one told to Follow walked once to where the squad stood and stayed. The owner's rule is that the man takes the order itself: now a man alone patrols back and forth between where he stood and the spot (fighting), and one told to follow keeps within 6 m of that squad until it has nobody standing (`Alone.Patrol/FromX/FromZ/Follow`, `BattleSim.Orders.cs`). Saved with the war like the rest of `_alone`.
- Check added: `V011AloneTests.A_man_patrolling_alone_turns_at_the_end`. Broken once (the turn taken out): failed; restored: passes.
- Left as they are, for the owner (below): Shift-queued orders to a single man replace his order instead of queueing; Engineer team numbers are kept in the interface, so after a load they are counted again from 1.

### More questions for the owner (review)
3. Shift+order to one man alone: today the new order replaces his last one (squads queue up to 8). Should single men queue too?
4. "Engineer team N" keeps its number while you play, but a loaded save numbers the teams again (team 3 may come back as team 2). Keep it so, or should the number be saved?
