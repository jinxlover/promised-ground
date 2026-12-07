# v0.1.2 artillery (wave 2)

Branch `track/v012-artillery`, worktree `E:/Dirtside-data/wt/v012-artillery`, cut from `v012` after the wave 1 join (dc3a79a).
Plans: B8 with the owner's q29-q31, B1 2.9 with q4, B13 gap 14 with q44. Done; every item built.

## What was built
- **Misses grow with range (real drift, q29).** Each shell's miss is `base + perKm x distance / 1000` (howitzer 6, mortar 10). This covers gun pits, the howitzer tank and the computer's own guns, both their first error and their settled miss. The Sower already scaled with range and is unchanged.
- **The edge holds every shell (q31).** `Scatter` redraws a shell that would land past `fire.sure` (2.5) times its miss, at most 8 tries, then pulls it in to the edge. It replaces the old per-axis spread (a square of 3 sigma) for pits, the howitzer tank and the computer's guns.
- **Marks:**
  - **Gun pits, a click (q30):** the shells still fall over today's oblong patch. Only the mark is a circle: the smallest circle round the patch, grown by `fire.sure` x the miss at the farthest gun to the far corner.
  - **Gun pits, a drag:** the long patch, with rounded corners. Smoke gets a rounded line.
  - **Howitzer tank:** a circle.
  - **Sower:** its oval for a spot, or the strip its salvo walks for a drag.
  - Each mark is drawn on the map while aiming, while shells fly, and for the "next" fire. The Fire mission hand now draws each chosen howitzer tank's and Sower's mark at the cursor (or along the drag), not the 2 m ring.
  - The howitzer tank's aim view draws the same circle.
  - The tag says "falls within N m". The red halos on our men use the rules' own `Holds`, so the count and the halos agree.
  - "Ours inside", the enemy count and the snap onto a reported crowd all test the mark.
- **Gun turning (B1 2.9, q4: every crewed gun):** gun pits, the howitzer tank's turret, the Ox's turret and the Sower's rack turn at their rate x the share of crew able, never below `guns.turnLeast`. Pits fire only once on the bearing, and their waiting time includes the turn. The computer's guns no longer snap round: they turn, then fire. The battery label says "Short of crew" when it could fire.
- **Gun pits move (q44), new `War/BattleSim.War.Tow.cs`:**
  - **Pack up** (button, Insert key): the gun of the pit you clicked, or every gun of the battery. The crew work `packSeconds`. The pit goes and its shell stack is set down as a pile. The gun stands on its wheels with its crew.
  - **Drag:** right click (or M) with the battery in hand. The crew pull it by the trail at `dragPace` (a crawl), side by side, with at least `dragLeast` men at the trail. The crew play `Act.Drag` and their hover job is Dragging.
  - **Tow:** the Tow button (End key) on the CX-12, the Construction Vehicle or the Ox (`guns.towBy`), then a click on the gun. A right click with one of those vehicles onto a packed gun does the same. The vehicle drives past the gun and hooks it on. The gun then follows the hitch, a trail's length behind, and the crew run after it. No fuel.
  - **Set up** (button): every packed gun of the battery becomes a pit where it stands, after `setSeconds`, wherever a pit may be built. The pit keeps its own crew and shells. If it can't, the label says why for a few seconds.
  - The new state saves and loads.
- **Icons** (`tools/icons/v012/artillery.py`): order.packup, order.setup, order.tow. They are drawn, and copied to `assets/ui/icons`.
- **Data:** the `war.json` guns block (turn, turnLeast, packSeconds, setSeconds, dragPace, dragLeast, dragApart, hitchGap, hitchReach, trail, pick, towBy), each with a settings line. The settings line for `turn` lost its wrong "%" unit, and fire.sure now reads "Shells land within this many times the miss".

## Joint files and others' files changed (one line each, for the join)
- `Orders.cs`: GroupInfo gains trailing `int Packed = 0`; the PackUp/SetUp/Tow comment says what What means (the place + 1, or 0 for all or nearest). LandMark, FireGuess.Mark/Danger and FireNow.Mark are used as C0 laid them.
- `Battle/State.cs`: FirePlan gains `bool Click`.
- `Battle/BattleSim.Orders.cs` (entrench W2): `Give`, first line, routes a Move through `GunMoveOrder`; battery `Doing`, one line, adds the moving and short-of-crew words; `CopyGroups`, battery line, adds `Packed`.
- `War/BattleSim.War.Build.cs` (entrench W2): `GiveWar` gets one case line for PackUp, SetUp and Tow.
- `War/BattleSim.War.cs`: `SetGun`, first line: `if (SetUpGun(s)) return;`.
- `Battle/BattleSim.Men.cs` (lasers W2): `Served`, one line: `GunCrewMoves`.
- `Play/Commands.cs`: `Walkers` takes a battery with packed guns; the packup and tow keys (one line).
- `Play/CommandPanel.cs`: CTow added to the Truck, Plough and Tank rows. Pack up, Set up and Tow call `CommandsGuns.cs`. (V011SelectTests' table already differed after C0.)
- `Crowd/CrowdKind.cs`: Act.Drag falls back to Walk, then Idle.
- View.cs: not changed.

## Crash checks (`tests/Dirtside.Sim.Tests/V012AimCircleTests.cs`, each seen failing once)
1. Holds, in and out, for every shape. Broken with Wide and Deep swapped.
2. Scatter: 20 000 draws stay inside `sure x sigma`, and the miss grows with range. Broken with the old per-axis spread.
3. A click fire by two pits over six salvos: the mark is a Disc, and every shell lands inside the shown mark (`MarkMisses` 0). A drag gives a Block. Broken with the grow left at 1 sigma and no drift: 5 shells landed outside.
4. A gun with 4, 2 and 1 of its 4 crew turns at full, half and least. Broken with the share left out.
5. Pack up, drag, tow by the CX-12, save and load mid-tow, keep towing, set up again as a pit with its own crew. Broken with the hook-on never happening.

All 5 pass. I also ran C0's `Every_number_has_its_settings_line` once for my new numbers; it passes. Release build: no new warnings.

## Not done here, on purpose
- The icon atlas isn't regenerated: `make_icons.py` stops while other tracks' icons are missing. Run it at the join; my three PNGs are in `assets/ui/icons` and `tools/release_needs.d/artillery.txt`.
- The `docs/design/ARTILLERY.md` lines (B8 item 7) are left for textdocs W6.
- The vehicle doesn't back up to the gun; it drives past it and hooks on (drive W3 makes the driving real). Crew run after a towed gun and fall behind a fast vehicle.

## Clips for the humans track
- `drag` (Act.Drag, a gun crew pulling its gun by the trail): Mixamo 0932 "Pull Heavy Object" (in place, loops). Start 0934, stop 0933.

## Please try (the owner)
1. Select the howitzers and press G. Click on the ground: a circle with crosses inside, and the tag says "falls within N m". Watch every shell land inside it. A farther click gives a bigger circle.
2. Drag a line with G instead: a long patch with round ends.
3. Select a howitzer tank, then a Sower, and use Fire mission. Their circle or oval shows at the cursor and stays on the map while they fire.
4. Kill two of a pit's four crew. It turns more slowly and its label says "Short of crew".
5. Click a gun pit and press Pack up. When it says "Packed up", right click somewhere near: the crew drag the gun slowly.
6. Select the CX-12, press Tow, and click the packed gun. It drives over, hooks the gun on and tows it where you send it. Then select the guns and press Set up.

## Questions for the owner
1. **A drag with gun pits:** you said "only the mark becomes a circle". I took that for a click. A long drag keeps a long patch with rounded ends, because a circle round a long line would cover far more ground than the shells. Should a drag's mark be a circle too?
2. **Which vehicles can tow a gun:** I picked the CX-12, the Construction Vehicle and the Ox (`guns.towBy`; the howitzer tank and the Sower are guns themselves). Is that right?
3. **Gun crews and a fast tow:** the crew run after a towed gun. Should they ride on the towing vehicle instead?

## Review
Checked against the owner's q29-q31, q4 and q44: drift with range (pits, howitzer tank, the computer's guns), oblong patch kept with only the mark a circle, bounded Scatter, marks for the howitzer tank and the Sower on the map and in the aim view, crew-share turning, pack up / drag / tow / set up. All there. Fixed:
1. **Tow with cargo trucks:** Tow then a click sent the trucks a plain Move, side by side, so the gun was hooked only if the click landed within half the pick distance. It now sends each truck a Tow order (`TrucksTow`, CommandsGuns.cs; one line in CommandsOrders.cs `ArmedPress`).
2. **Tow key with no vehicle in hand** armed a hand that did nothing. Now it needs a vehicle or truck in hand.
3. **A tow that never came:** a gun waiting for a vehicle that was sent elsewhere stayed "Waiting for the tow" forever, and was hooked on later by that vehicle just driving past. Now, once the vehicle has stood still away from the gun for `guns.towWait` s (6, with a settings line), the gun is let go and the label says "No tow".
4. **Drag with too few crew:** a gun with fewer able crew than `dragLeast` never moved but said "Dragging the guns". It now stops and says "Too few to drag".
Build clean (no new warnings). `V012AimCircleTests` (5) and the settings-line check pass.
