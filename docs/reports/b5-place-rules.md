# b5-place-rules (wave 3): influence, waiting ghosts, smart Deconstruct, the Intent cursor

Branch `track/b5-place-rules`, worktree `E:/Dirtside-data/wt/b5-place-rules`, cut from `build5` at 3ac8c36 (after the wave 2 join).
Items: 19 (rules), 9 (rules: waiting ghosts, R, locked), 11 (smart Deconstruct), 34 (the hammer), the one Intent cursor (C5, C6). All done in code.

## Done
- **Influence (19)** `War/BattleSim.War.Influence.cs`: a circle round each finished, standing building of ours (row's `influence` m, x `edgeBonus` for an edge building,
  + `perBuilding` per such building up to `countMost`). Edge decided once at Finish (within `edgeBand` of the others' edge), saved on `Structure.Edge`. Version bumps on Finish and
  on falling (ruins give none; a ruin fading changes nothing). Circles in fixed arrays, formed again only when the version moved (and after a load); no allocation (checked).
  CanBuild order (C6) unchanged from C0: lock, poles, influence, grid and ground; lines skip it; exempt kinds as the owner said. `InfluenceEdge(bearing)` for the commander.
- **Waiting ghosts (9)**: an order is placed unpaid (`Structure.Waiting`); once a second its shortage is worked out (`Short`, and `Why` = "Waiting for iron" for the hover);
  when builders' work lands on it, it is paid, oldest first (an older one short of a good holds that good back). Teams don't walk to a ghost short of goods (one put First they do).
  Given up unpaid: nothing back. Same for belt and inserter ghosts (`YardGrid.Unpaid`, paid when Engineers start) and poles (rise once paid). `PlaceView.Waiting/Short` filled.
  R / Shift+R and "Needs research: ..." were already in (C0). Far placing is allowed (builders W2 walk there).
- **Smart Deconstruct (11)** `War/BattleSim.War.Deconstruct.cs`, `Play/DeconstructTool.cs`: where the drag starts decides (belt / inserter / pole / wreck / a building kind /
  empty ground = everything of ours, never the ship); a click marks one; starting on something marked takes marks off. Outlines and ghosts are cancelled at once (full price back,
  nothing if unpaid); what stood is Doomed and workers take it down (buildings and wrecks: builders W2's gangs; belts, inserters, poles: one worker each, here). Share back below a
  whole piece is carried (`_owed`), so belts give something. A commander work marked is Left in its plan (never laid again). The tool draws the square and red crosses from the
  rules' own answer (`GuessDeconstruct`), and red crosses stay on everything marked. The building panel's "Take it down" is now "Deconstruct" / "Keep it".
- **Intent cursor (C5, 34)** `Play/CommandsIntent.cs`: hammer = build or mend (Engineers or a Plough on an outline, a hurt building, a belt or inserter ghost or wreck;
  Engineers on a hurt vehicle = Repair); wrench = "Repair here" (vehicles to our repair depot); clear (workers on a wreck); enter and attack as before. Workers in hand can now
  right-click (hammer on a trench/bank line: they dig it). Double right-click sends the same order forced. `CursorNow` / `IntentWords` give the answer.

## Joint and outside-the-list lines (one each)
- `WarView.cs` (IWar, defaults change nothing): `CopyInfluence`, `GuessDeconstruct`, `CopyDoomed`, `GhostHere`; new `DeconstructGuess` record.
- `War/BattleSim.War.View.cs`: one line, PlaceView `Waiting`/`Short` from the building.
- `War/BattleSim.War.Jobs.cs` (builders W2): TakeDown gives nothing back for an unpaid ghost; `CodeAt` and the workers' keep check know the new Deconstruct codes.
- `Play/CommandsOrders.cs`, `CommandsDraw.cs`, `Commands.cs` (men/select): the intent is kept at right-down and carried out at let-go; the hint line; workers may right-click.
- `Play/WarBar.cs` (ghosts W3 this wave: expect a small join): the take-up tool now runs `DeconstructTool`; red marks drawn; the keys line and the tool's words.
- No new data keys (all were C0's). View.cs, Orders.cs, PlayPart.cs untouched.

## Checks (`tests/Dirtside.Sim.Tests/B5PlaceRulesTests.cs`, each broken once, all four plus SaveTests pass)
- Rim supply depot 185 m out widens that side, not the other; outside refused with the owner's sentence, a trench there allowed; no allocation; ruin shrinks it, fading changes
  nothing. Broken by making everywhere inside: failed.
- Waiting ghost: short of iron, waits and nobody goes; iron arrives, not paid until Engineers start; paid once; an unpaid one given up gives nothing. Broken by paying without
  builders: failed.
- A drag from a belt marks only belts (not the pole), a click on a marked belt unmarks it, from empty ground the pole too; workers take belts up and a share comes back. Broken by
  ignoring belts at the start point: failed.
- A deconstructed commander trench (and an undug one) is left in the commander's plan. Broken by not leaving it: failed.
- Whole solution builds; no new warnings.

## Not done / for the join
- Belt, inserter and pole ghosts wait for goods but have no "waiting" flag in their views (only buildings' PlaceView has one), so no flashing icon over them.
- Older checks that place buildings far from the ship (e.g. B4BeltBugsTests' yard 212 m out), or that expect the price to be taken when an order is placed, will now fail by
  design (influence, waiting ghosts). Not run here (testing rule); the join's whole-suite run will show them: move their spots inside 200 m, or step until paid.

## Please try this in the game
1. Pick a supply depot and sweep it away from the ship: past about 200 m it turns red with "This area is outside your influence...". A trench, bunker or pole there is allowed.
2. Build a supply depot near the rim; once finished, the rim on that side is much further out.
3. Spend all iron, then order a building: it waits; hover says "Waiting for iron". Bring iron: Engineers go, and only then is it paid.
4. Press U (or Deconstruct): drag from a belt over belts and a pole: only belts get red crosses. Drag from empty ground: everything. Click a marked thing to unmark it. Workers come.
5. With Engineers selected, hover an outline, a hurt building, a hurt truck: hammer badge; right-click: they go. With a Sower selected, hover a repair depot: wrench.

## Questions for the owner
1. Deconstructing something not finished gives back its whole price (as Factorio cancels ghosts), even if half built. Keep that?
2. A ghost short of goods is not walked to by Engineers until the goods are there (one marked "First" is). Fine?
3. A drag started on the ship counts as empty ground (everything else in the square goes, never the ship). Fine?

## Review (adversarial pass, by reading)
Read the whole track diff against build5: influence, waiting ghosts (buildings, lines, belts, inserters, poles), smart Deconstruct (walk, marks, workers, commander's lines), the Intent cursor.
Found and fixed (`Play/WarBar.cs`, builds clean, no new warnings):
- **"Take down a pole" was still on the Power tab** (an instant take-down beside Deconstruct; the owner: one Deconstruct for everything, "Take it down" goes). It is now the Deconstruct
  button, shown on every tab of the Engineers' bar (it was only on Works), and opening it no longer jumps to the Works tab. Poles were already handled by Deconstruct's walk.
- **Shift+R did not turn a belt back** (only buildings had it): now R a quarter on, Shift+R a quarter back, for belts too.
Checked and fine: Slot is the list index (PayWaiting); goods counted and paid the same way (Stored/Pay); new fields saved by the save's own walk; nothing made per tick; the
"any thread" readers run between steps (the step-ahead waits before the parts draw); the bar's refusal of unpaid placing is lifted by ghosts W3 (their branch), so the join needs both.
Left for the join (not defects here): `Orders.cs`'s comment on Deconstruct still says Dir carries the start kind (the rules decide it from the start point; Group = a building's
number marks just that one). Joint file, comment only: the lead may correct it at the join. The old `OrderKind.Remove` take-down paths stay in the rules but no button sends them.
