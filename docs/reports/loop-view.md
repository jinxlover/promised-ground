# VIEW: seeing and finding your way on the planet (loop/view)

**State: built and looked at in hidden captures.** It runs on today's small war (2 km from the middle) inside a drawn planet of 32 km. Nobody has played it. No rules were changed.

**Try it:** `Dirtside --play --war --half 2000 --apart 3600`. Pictures: `E:/Dirtside-data/out/loop-view/final` and `.../f` (planet full of buildings).

## What there is
| | Where |
|---|---|
| Wheel from 12 m to the whole planet, towards the cursor (about 37 notches). Middle button turns and tilts, Alt+middle drags. Drawn round an origin that follows, in steps of 1,024 m | `Play/PlayCamera.cs`, `Picture.SetOrigin` |
| The land as one picture, for minimap, map and the ground from far; rivers never break | `Ground/LandMap.cs`, `LandMapGpu.cs`, `ground.frag` |
| What our side knows: land seen, bugs last seen, fights, alarms. Home, Backspace, F5 to F8 | `Play/WarSight.cs` |
| Signs that join as you zoom out; click, Shift+click, box and double click work | `Play/WarMarks.cs` |
| Minimap, and the map on L: left click looks, right click sends | `Play/WarMap.cs` |
| All buildings as plain boxes: front with door and path, colour, goods, lamps, rails while built, rubble | `Places/WarYard.cs`, `BoxPass.cs`, `WarLook.cs` |
| Labels: what, whose, doing what, lacking what, health bar when hurt | `Play/WarLabels.cs` |
| Scripts only: `--far` fills the planet with 34 camps that aren't real | `Play/FarWar.cs`, `PlaySmoke.War.cs` |

## Measured (1600 x 900, normal, RTX 3060; the user's other programs and other agents were running, so the card and processor were NOT free)
- 10,000 bugs and 593 people, at the Hive, 260 m wide, land behind it: **card 5.6 to 6.0 ms**, frames 16 to 18 ms (the window waits for a 60 Hz screen), worst 1% 35 to 84 ms. The bugs stood: no fight was measured.
- The whole planet with some 300 buildings and 5,600 bodies: card 6.1 ms, worst frame under 18 ms.
- Soldier to planet and back with 10,600 bodies: **16.7 ms on average, worst 1% 20 to 53 ms.** Standing still had spikes as long (71 ms), named as other programs.
- The land under the cursor strays 0.03 points at most in that zoom. The test for it was broken once and failed.
- The old battle: its whole window script once, 167 checks, none wrong. 116 tests of the parts touched pass.
- Not tried: Vulkan validation (no layer answered), a battle 16 km out with real bodies (the rules can't yet), other window shapes, high quality.

## For whoever joins
- **`PlayContext.At` is the place looked at. `Camera.Focus` is no longer map metres:** add `Live.OriginX/Z`.
- `PlayContext` is new: `Sight`, `Marks`, `Send`, `MapOpen`, `Corners`, `At`. `Commands.cs` got small hooks for signs, buildings and the map's right click; whoever rewrites it must keep them. `ChosenBuilding` is set now.
- **SAVE:** `WarSight.Seen` (256 x 256 bytes) and `WarSight.Bugs` are what our side knows. They live in the picture, so a loaded war would be dark again. Better kept by the rules.
- **MAP:** `PatchNow.Found` is always true today, so the map also asks `SeenAt`. Take that out when the rules decide. `Land.Folds`, the first battle's dry beds, still lie in the middle of a war's planet.
- **SCALE:** the view takes the larger of `HalfSize` and `Land.HalfSize`. `WarSight` holds 512 groups and 1,024 buildings.
- Bugs and their buildings are still drawn where nobody of ours sees them; only signs and map hide them. The rules' `OnlyKnown` switch could do it for bodies.
- How far our side sees on the map (350 to 600 m) is in `WarSight.cs`, not on F1: it belongs to the rules.
- The squads' strip is full at 50 squads. A then left click on the minimap waits for the new orders.
- No roads are drawn: there are none. Supply lines follow `CopyLineWay`, or go straight when it is empty.
