# v0.3.10 the bugs' half of picture and hand (issue 112)

**First part: what is seen.** The second part (marks and rings on both maps, the bug player's side, F12) comes in its own pull request.
**Built and read, never run:** nobody has looked at any of this in the game. Sizes, thickness and brightness are first guesses.

## What is seen now
| What | How | Where |
|---|---|---|
| A missile in flight | Its model, nose along its way, drawn between the places the rules sent | `Effects/FxRounds.Darts.cs` |
| Its trail | One thin white ribbon, lit by sun and sky, gone in 4 s, carried by the wind. Only where somebody of ours watched as it passed | `Effects/FxSmokeTrails.cs`, `shaders/smoke_trail.*` |
| Launch | Steam out of the sides of the stalk that fires. It drew a rifle's flash before | `Effects/EffectsPart.Darts.cs` |
| Burst | Wet salt and steam. It drew a fire explosion before | the same |
| Its bladders boiling over | A gush of steam over the 5 m it scalds | the same |
| A spent missile | Lies split on its salt; the last 64 are kept | `Ground/SpentDarts.cs` |
| Missiles on its back | One on each stalk it has ready; the next grows as a bud, then slides up out of the stalk | `Crowd/CrowdStems.cs` |
| Its death | Always by its own clips, to the end: no ragdoll, which can't carry the stalks | `Crowd/CrowdLive.Bugs.cs` |
| Hot clinker | Six glowing lumps that part as they fall. No model is needed. Nothing throws any until hangar is in | `Effects/FxRounds.Darts.cs` |
| Burnt woods | `dead_tree_a` to `_d` in the burnt squares, within a second of their burning down | `Ground/TrenchWorks.cs` |

## Not in it
- **The soft white mark, 3 m wide, round a spent missile,** and one where it fired: the ground has no white layer to paint. The salt that is seen is the model's own.
- **The act `Work`** (treading salt into the ash at home) is made, but the rules never ask for it. It lies in wait or grows missiles instead.
- **The seven loads of our aircraft** in `FxRounds.ModelOf` are picture's (89). Their models aren't in `assets` yet.
- **A missile turns onto its way at once** as it leaves (at least 34 degrees up), though its stalk stands at 85. Letting it rise first and then turn would change what it can hit, so the owner should see it first.

## Changed in the rules
A missile now leaves from the tip of the stalk that fires (`StalkTip`). Before, it left from the bug's middle, 5 m up. Three new numbers in `tactics.json` (`tipBack`, `tipUp`, `tipApart`), measured on the launch clips at 0.8 s: the nose is 0.8 m behind the middle, 4.5 m up, the stalks half a metre apart. Its speed, way and turning are as they were.

## Changed in shared files
`FxRounds.cs` (hooks, the model), `EffectsPart.cs` (partial, two cases), `CrowdPart.cs` (two models, one call, `Prop` takes a scale), `CrowdLive.Bugs.cs` (one test), `TrenchWorks.cs` (`Burnt`), `Picture.cs` (one call), `BattleSim.War.Snuffer.cs` (`SnufferView`), `BattleSim.War.Darts.cs` (`LetGo`), `V0310Data.cs`, `tactics.json`, `RoundsLookData.cs`, `planet.json`, `settings.json`.
**For contract:** the summary of `BodyView.Rockets` in `View.cs` still speaks of the Sower only. On a Rocket bug: the low three bits its missiles, the other five how far the next has grown.

## Every new array, and the line that clears it
None is kept by body, squad, building or aircraft.

| Array | Kept by what | Cleared by |
|---|---|---|
| `_darts` (32), `_spots` (32 x 128) | a missile's Serial | `DrawDarts`: `d = default` once its trail is gone; `OnTick` when an older save is loaded. A new missile starts with no places |
| `_lie` (64) | nothing: a ring of places | the oldest is written over; emptied in `OnTick` when an older save is loaded |
| `_burnt`, `_burntNow` | squares of the map | replaced whole in `Burnt` when the rules' list changes |
| `_jStem`, `_stemAt` (4) | stalk | never: worked out once from the model |

## Cost
Nothing is made per frame. The ribbon is one draw, about 80 pieces for each missile in the air (12 at most). Planting again after a wood burns down makes one new set and a new planting, as moving the camera does.
