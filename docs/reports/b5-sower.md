# b5-sower (wave 3): the Sower, item 20

Worktree `E:/Dirtside-data/wt/b5-sower`, branch `track/b5-sower`, cut from build5 after the wave 2 join (3ac8c36).

## Done
- **The gun truck is gone; the Sower replaces it** (same recipe key `gun_truck`, shown "Sower", behind Rocketry). Crew of 3 from idle workers; comes with 16 rockets; most 6.
- **Fires over the cab.** The rack faces forward and turns only `traverseMost` (0.26 rad) either way. Past that the word is "Turn the truck"; left alone it drives a few metres at a time (`turnAhead` 15 m) until it faces the target.
- **Legs.** It fires only stopped with its legs down (`settle` 3 s); legs up (`unsettle` 2 s) before it can drive. While they are down nothing turns or shoves the truck.
- **Ripple.** 16 rockets, one every 0.25 s, 150-900 m. Each lands at a random point in a loose long oval round the laid point (6% along by 2.5% across the distance). The first rocket waits for the rack to be laid; later ones follow a moved aim at the rack's rates, so a salvo walks (a G line, or the cursor in direct control).
- **Rockets really fly** (salvo motor, a lofted arc of about 8-32 degrees, 2-11 s). Each bursts through `Blast` (`SalvoRocket`) and leaves a fire (`fireR` 3 m, 8 s) that burns bugs and our men alike, burns our wounded lying in it, and ashes the bug dead in it (nothing left for the carriers). The back-blast cone is behind the truck and hurts ours there. Friendly fire is real: a rocket meets any body in its way.
- **Reload** only stopped beside a supply depot or repair depot holding rockets (`TakeRockets`), rocket by rocket (30 s a load). Under half, left alone, it drives only to one of those two.
- **AI.** Left alone it fires a full salvo at the biggest reported crowd (25+) in reach with none of ours near the oval, then moves off 80 m (shoot and scoot), then goes to reload when under half.
- **Hold means hold:** no scoot, no drive-off to reload, the legs stay down. **Hold fire:** it doesn't fire (a fire mission waits, saying "Hold fire is on").
- **Orders.** Fire / Fire mission (G, the panel): a spot, or a line to walk the salvo; G's short fire is half a rack. Cease ends it. Smoke: "It carries no smoke rockets".
- **Direct control (T).** First T: the aim view: least and reach rings, the rack's line, the landing oval (red when ours are in it or within `dangerClose`), the arc, metres / seconds / rockets and the word by the cursor; a red back-blast wedge when ours stand behind it. Hold left ripples; Space legs down/up; right-drag moves the view. Second T: chase camera, left ripples at the crosshair. HUD: 16 rocket marks, reload bar, legs, speed. The camera trembles with each launch.
- **Stand-in** (until the model is approved): truck boxes, slatted blast plate behind the cab, a turntable post, a 4 x 4 box rack that turns and tilts with the rules' rack, 16 dark rods that go as it fires, two legs that come down.
- **Caps:** rockets in the air 256 -> 384; fires on the ground 128 -> 256 (a full list replaces the soonest to go out, counted); picture rockets 64 -> 128, rocket blocks 192 -> 256, drawn fires 48 -> 96.
- Self-care: men W2's danger list already reads the Sower's fires and its back-blast while `Rippling`; the Sower now sets `Rippling` from the moment its legs start down for a salvo.

## Joint and outside-my-files lines (smallest changes)
- `View.cs`: `BodyView.Rockets` and `BodyView.Legs` appended (the stand-in reads them). `BattleSim.cs` Show: one line fills them.
- `BattleSim.Orders.cs`: the Sower takes its orders first (`SowerOrder`); its group's Ammo is its rockets.
- `BattleSim.War.Build.cs` GiveWar: `FireMission` goes to the Sower.
- `BattleSim.War.Rides.cs`: `StepSowers()` every tick.
- `BattleSim.Steer.cs`: the truck mode is the Sower (`SowerNow`, `SowerHands`); a Sower with its legs down can't be driven; taking the hand ends its mission. The dead gun-truck gunner blocks are gone.
- `EffectsPart.cs` (salvo shot 11 flown with the salvo motor, burst 10 ends the drawn rocket), `PlaySound.cs` (shot 11 uses the rocket launch sound until the Sower sounds are approved).
- Player words: `CommandsDraw.cs` strip name "Vehicle N", `WarMarks.cs` "Vehicle", `CommandsAide.cs`, `CommandsIntent.cs`, `Garrison.cs` ("Sowers have no seats"), `PlaySmoke.Panels.cs` (recipe shown "Sower").
- Data: `war.json` `armed` removed, `rocketTruck.fireLeast` 0.14 and `turnAhead` 15 added, gun works text; `weapons.json` salvo motor boost 25, coast 2, sustain 115, burn 1.6, maxSeconds 16 (a visible arc; the planned 320 m/s flew nearly flat at 3 degrees and would hit hills, and below 8 degrees the rockets strike the plate behind the cab); settings lines added and renamed, the gun truck group removed. `Build5Data.cs`, `WarData.cs`, `BattleData.cs` records to match.
- Tests: `WarArmedTests.cs` removed (it tested the gun truck); the `WarOrdersTests` gun truck test now moves and stops a Sower.

## Checks (RocketTruckTests), each broken once on purpose
1. A full ripple: 16 rockets 5 ticks apart, all inside the oval (+10%, +3 m). Broken: ripple doubled -> failed.
2. Refuses unsettled, moving, too near, too far; such orders end with nothing fired. Broken: legs ignored -> failed.
3. Reload only from a stocked supply depot (ship and empty depot give nothing; 16 come, 16 leave the depot). Broken: rockets from nowhere -> failed.
4. Hold stops the scoot (and the legs stay down); left alone it moves off. Broken: Hold ignored after a salvo -> failed (the first version passed when broken; strengthened).
5. Six Sowers rippling: rocket and fire lists never overflow (48+ rockets up, 48+ fires). Broken: fire list 48 -> failed; rocket list 40 -> failed (the first version passed when broken; strengthened).
Run once at the end with SaveTests, the settings check and the changed WarOrders test: 14 passed. The solution builds with no new warnings.

## Not done (owned elsewhere)
- The model art (rack, legs, wreck) and the band in the scheme's colour: vehicle-models W1 / vehicles-wire W4. The stand-in's band is plain orange; `CrowdKind.Sower` is the one place to swap for the model.
- New ripple and howl sounds: sound-final W5 (audio.json `sowerRipple`, `sowerHowl` wait silent).
- The commander's own Sowers: commander W4. Docs (CONTROLS, HOW TO PLAY): docs W5. The name check: docs W5.

## Please try this in the game
1. Research Artillery, then Rocketry. Make a Sower at the gun works. Send it near a big bug crowd. Does it turn to face them, put its legs down, ripple and then drive off?
2. Select it, press G and drag a line along a column of bugs. Does the salvo walk down the line?
3. T into it: put the oval on a crowd, Space for the legs, hold left. Drag the cursor while it fires. Then T again for the chase view.
4. Stand a squad close behind it, and fire near your own trench. Is the danger clear (red oval, red wedge)?
5. Look at what is left: fires, no bug dead for the carriers.
6. Fire it empty, park it at a supply depot with rockets. Does it reload? Is it fun? Louder, slower, more rockets, wider?

## Questions for the owner
1. When its whole crew is gone the Sower becomes an ordinary cargo truck again (as the gun truck did). Or should it stand empty until a new crew comes?
2. Hold fire: an ordered fire mission waits until Hold fire is lifted. Or should your own G order fire anyway?
3. Attack move: it drives there, then fires at crowds by itself; it doesn't stop on the way. Right?
4. The rockets now fly a visible arc (about 2 s at 150 m, 11 s at 900 m) instead of the planned near-flat shot. Keep?

## Review (wave 3 reviewer)
Read the whole diff against build5 (rules, rockets, fires, steer, orders, picture, HUD, data, checks) for crash risks, logic bugs and missing or misread owner items.
- **Fixed: Hold now fully holds when it picks a target by itself.** Under Hold, the Sower's own targeting could pick a crowd outside the rack's small turn, and then drive the truck round to face it. Now under Hold it only picks crowds the rack already faces. Your own fire orders still turn it.
- Checked and sound: 16 rockets, 0.25 s apart, 150-900 m, the oval, a salvo walked along a line, the back-blast behind, fires that burn bugs, our men and our wounded, bug dead burnt to ash, reload only at a stocked supply or repair depot, Rocketry needed, crew of 3 from idle workers, the panel's Fire mission (no Build), higher list limits, and the self-care danger list. Nothing found that would crash.
- Left for its owner: the band is still fixed orange on the stand-in. The scheme colour comes with the model (vehicle-models W1 / vehicles-wire W4).
- Ran RocketTruckTests once after the fix: 5 passed. Both projects build.
