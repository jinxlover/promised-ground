# Aircraft: notes for whoever works on them next

Part of `docs/DEV_NOTES.md` until v0.3.11, put apart to keep that file short. Kept the same way: add a line when a job teaches you something, delete what stops being true. Aircraft in the picture, the window and the sound stand in `DEV_NOTES.md`.

## Where things are for aircraft
Rules: `src/Dirtside.Sim/War/`, where `Airstrip` below means `BattleSim.War.Airstrip.cs`. Picture and window: `src/Dirtside/`. The plan is `docs/v0310/20-aircraft-plan.md`, what goes online `docs/ONLINE.md` 16, keys `docs/CONTROLS.md` 1n, each track's report `docs/reports/v0310-*.md`.

| Part | Rules | Picture and window |
|---|---|---|
| **The frame of it all** | `Battle/BattleSim.V0310.cs`: every hook, `Clears`, the order of the step (`Step0310`). `War/CraftSlots.cs`: the slots. `WarView.cs`: what is shown | |
| **Strip** | `Airstrip` (draw, build, cross), `AirstripPlace` (where), `AirstripHurt` (holes, planks, mending, lane), `AirstripAsk` (what an aircraft asks), `CraftRoom` (room on the ground) | `Places/StripDraw.cs`, `Ground/StripGround.cs` (the floor), `Play/StripTool.cs`, `StripBook.cs`, `WarPanels.Strip.cs`, `WarMap.Strip.cs` |
| **Hangar** | `Hangar` (building), `HangarBays` (bays, making, way in), `HangarLoads` (work, labourers), `StripQueue` (way out, who goes first) | `Places/HangarWork.cs` (trolleys, winch), `Play/WarBar.Hangar.cs`, `WarPanels.Hangar.cs` |
| **Craft** | `Craft` (raise, hurt, home, view, orders), `CraftFly` (how it moves) | `Flight/`, see Picture |
| **Strike** | `Overhead` (all calls), `CraftStrike` (the line), `CraftLoads` (the pass, what falls) | `Play/CallAim.Air.cs`, `CallMarks.Air.cs`, `Effects/FxRounds*.cs` |
| **Cover** | `CraftCover` (circle), `CraftCoverGuns`, `CraftCoverHand` (its gun by hand) | `Play/DirectPart.Air.cs`, `DirectPart.Ask.cs` |
| **Lift** | `CraftLift` (order, trips), `CraftLiftSpot` (where), `CraftLiftMen` (men aboard), `CraftLiftRoute` (routes, crates, wounded), `CraftDoorGuns` | `Crowd/CrowdAboard.cs`, `Places/CraftHold.cs` |
| **Medics' lifter** | `CraftMedics` (aboard, which wounded), `CraftMedicsTrip` (a flight), `CraftMedicsRack` (stretchers, round the hull) | `Play/WarPanels.CraftMedics.cs` |
| **Down** | `CraftDown`; the wreck in `Wrecks` | `DrawWrecks` in `Flight/` |
| **Rocket bug** (Snuffer in code) | `Snuffer`, `Darts`, `RocketMarks` (what our side knows), `CraftDodge` (dodging, clinker, round the rings) | `Crowd/CrowdStems.cs`, `Effects/FxRounds.Darts.cs`, `FxSmokeTrails.cs`, `Play/CommandsSnuffer.cs`, `WarMap.Rockets.cs` |
| **Asks** | `Asks` (who is in trouble), `AsksLay` (what would help, the answer), `CraftKeep` (Keep up, a raid) | `Play/RadioLine.cs`, `WarMap.Asks.cs` |
| **Minds** | `HiveAir`, `CraftBitten`, `HumanAir`, `HangarMind`, `Woods`; numbers in `MindsAirData.cs` | |
| **Picture** | `CraftPacked` (how full the crates are) | `Flight/AirModel.cs` (reads the `.vehicle.json`), `AirPart*.cs` (pieces, crew, wind, the ship's craft), `AirPass.cs`, `AirTrail.cs`, `Effects/EffectsPart.Craft.cs`, `Render/CraftWind.cs`, `Crowd/CrowdCrews.cs`, `CrowdTrolley.cs` |
| **Hand** | `CraftThink` (F12) | `Play/CraftHand.cs` (which is in hand), `CommandsCraft.cs`, `WarPanels.Craft.cs`, `AirBook.cs` (the list, once a tick), `WarMarks.Craft.cs`, `WarMarks.Aloft.cs`, `WarMap.Craft.cs`, `DevThink.Craft.cs` |
| **Sound** | `Sight` (`Hides`: what a side may hear) | `Play/PlayAirSound.cs`, `PlayRadioSound.cs`, `PlaySound.cs`, `Audio/AirData.cs`, `data/audio.json` block `air` |
| **What men say** | | `Play/CommentPart*.cs` (limits, when), `CommentWatch.cs`, `CommentLines.cs`, `CommentAir.cs`, `Labels.Speech.cs`, `data/comments.json` |
| **Spectate** | `Spectate`, `SpectateFort` (the fortress: laid, kept up, the Ox tanks' sallies), `SpectateScenes` (calls from orbit, special nests), `SpectateAir` (the steps), `SpectateFleet` (strip, hangars, aircraft), `SpectateOn` (how it goes on); `src/Dirtside.Sim/Spectate*.cs`: what `data/spectate.json` says. Neither mind plays there | |

Numbers: `data/battle/craft.json` (aircraft, `craftLoads`, `strike`, `cover`, `lifting`, `medicLift`, `asks`, `clinker`), `strip.json` (strip and hangar), `tactics.json` `snuffer`, `hive.json` `hiveAir` and `bugPlayer`, `war.json` (`calls`, `makes`, `humanAi.air`), `planet.json` `look.craft`, `look.strip`, `look.comments`.

## Aircraft in the rules
**Naming and stepping**
- An aircraft is named by its **Number** (1,000,000 and up), not its place. A body's Id can be that same number: read `Where` before `Within`.
- **The order of a tick:** strips, hangars, craft, strikes, covers, trips, medics' lifters, asks. An aircraft at nought health stays in the list until `StepCraft`: look at `Hp` first. Move an aircraft only inside `FlyCraft`, or it jumps in the picture.
- A flight of your own is one line in `FlyCraft` that returns when it moved the aircraft (`StrikeFlies`). It gives way while `Home` is set or `Breaks` is over 0, and steers by `Around` (`CraftDodge`), or it flies through the known rings.
- `OnFans` with a goal behind it turns round: to stop one, give it a goal its braking distance ahead. A goal close to a known Rocket bug counts as meant, and the way goes straight in: ask `RingAt`.
- A thing dropped in a fixed time leaves upward if its landing place is too high for it. Work the time out from the drop, once, in the rules, and tell the picture: `RunLevel`, `CallNow.Fall`.

**Task, home, leaving**
- **An aircraft leaves with `SendsOut`,** never `RollCraft` straight: the lane is one way at a time. Give it its Task at once, or the hangar pulls it back in (`BaysGiven`), and have a `...Stays` hook for when it can't leave after all.
- **Its `Task` must be empty on the ground at home,** or it never finds its bay, and must be something while men are aboard one on the ground. What it goes back to afterwards belongs in a list of the track's own. To show what one in its bay is kept for, set `Call` only.
- `HomeCraft` can come out of `HurtCraft` at any moment and empties Task and `Call`: read them before. `Home` and `Why` stand for the whole way home, and `Why` stays on the ground until it flies again: the last flight's reason. Why it waits is `Wait`, which the view shows first.
- To take one that is on its way home: `LetStripGo`, `Home` false, `NoTask`, `SendCraft` (`SentTo`). `CraftCame` is called after every landing, out in the field too.

**Strip and hangar**
- `War.Strip.cs` is Biters stripping wrecks (`hive.json` `strip`); the airstrip is `War.Airstrip*.cs`, `strip.json`.
- `StripSlot.Rolls` alone is no booking: `StripTaken` with a second, metres and an end is. A landing moves its booking each tick and holds the strip for about a minute: plan by that.
- **Keep places, not metres or piece numbers:** a strip made longer at its home end counts from the new end (`StripShift`, `StripPlace`). A lane is not always whole from piece 0: ask `LaneRound`.
- The bugs know a building by its middle (`BugSaw`). Something hundreds of metres long needs its own memory by piece (`StripSeen`).
- **Room on the ground is asked in one place,** `CraftRoom`: `RollShut` (what is in its way), `HullFits`, `AsidePlace` (where it may stand), `BlocksWhich` (whose way it is in: by where it stands, not its `Strip`), `CraftInBox` (nothing is built on it). Choose a place by the test that later stops the aircraft, or it waits for ever. One `InBay` of its own hangar is in nobody's way.
- Never park one beside a lane or near its end. The floor of a fallen hangar is kept free (`OnOldFloor`).
- **Every stage of `CraftGoes` that blocks others needs an end** (`GivesUpIn`, `InAgain`). Whoever stops one on its way out calls `StaysHere`: it lets go of the strip and of the load asked for once.
- The lamps are red over all that `StripAsk` looks at (`RunTaken`), or people further along never leave. A count that runs only while they are red needs its own way back to 0 (`_stripStays`).

**Calls and strikes**
- **Every strike is one click of the player's.** `StrikeGiven` is the only place that sends a Sparrow to strike, `AskSendOrder` the only one that flies a request.
- A call flown by our own aircraft never goes through the ship's rules (`FliesCall`). Ask with `GuessCall`: the order asks the same function, so ghost and order agree. Why a Sparrow can't take a load or leave: `Grounded`, one function for click, tile and wait. `LeavesIn` gives `float.MaxValue` for "no way": look before you clamp.
- **`GuessCall(Side, ..)` in `BattleSim.V032.cs` is what a guest's question comes to, with a gate of its own.** A new kind of question needs a line in both.
- A dragged line for more Sparrows than have that load is cut short from its **start**: look at `CallGuess.Sparrows` and lay it again.
- `Inside(mark, extra, Side.Bugs)` counts only bugs our men see now: nought doesn't mean the place is empty. A Rocket bug's mark moves: find it again by its Id.
- **Rounds no man stands behind: `By` -1** (`CraftBurst`, `Nobodys`). Never 0: body 0 is a man, and the Hive hears from `Stung` where he is. A happening with a Body below nought is an aircraft's, by its Number.
- A burst of no damage never reaches buildings (`BlastWalls` ends early): a munition that should must do it its own way.
- A munition that does no harm must be left out at the top of `Dangers` (`BattleSim.SelfCare.cs`), or our men run from it.
- An aircraft on the ground is no body: `Closest` never finds it. Whoever fires near ours asks `OursAt`.
- The watched land is squares of 64 m. A pool in `_lit` is an eye and a light; eyes without light: `LitCrew`.

**Men carried**
- `Squad.Carried` is true on a truck and in an aircraft, **also for those of the squad still on the ground**: use it, not `Truck >= 0`. For medics who live aboard ask `LivesAboard(q)` and `TeamWorks(i)` before you skip their men.
- `Body.Riding` does not mean a truck: in an aircraft (`Where` 7) `Carrier` is -1.
- `Squad.InCraft` names one aircraft, but a wounded man of it may lie in another: `AnyAboard(q, number)`. One who boards must not take his squad with him: put `InCraft` back (`WoundedIn`).
- `Body.Port` is his seat aboard and his place in a bunker or room: one told into a building while he flies gets no place there yet (`GoesInLater`, `_tripInto`).
- `Lift` is a `Call` and never passes `GiveSquad`: what an order of the player's ends there (a rout, manning, a kept order) `TripGiven` must end too.
- Nobody waits for the man in the player's hands (`_steerI`). He boards by walking to the foot of the ramp (`HandBoards`), and the hand lets go.
- `AboardCraft` counts the Medic team that lives in a lifter: for "must anybody be let out" use `OthersAboard`. Whose a wounded man is: `_medMen[v].Trip`; ask `CareToOf`, not `CareTo`.
- **A man in a lifter is placed by `TripRides`** from `_tripMan`, in the aircraft's own frame (X forward, Z right; `OnField`, `InFrame`). To move him give him a `TripDoes` with `T` 0; never write his X, Z. Every `TripDoes` needs somebody who ends it on every kind of trip, or the doors never shut (`Settling`).
- Men who move as one (`MedicMoves`) begin in one tick. The front bearer is always the way the stretcher faces.
- A new trip of any kind asks through `TripPlace` and `MayLand`. A route ends after one flight by `TripSlot.Ends` in the air, `RouteStops` on the ground.
- **Places inside an aircraft stand twice:** in the model's `.vehicle.json` and as constants in `CraftLiftMen`, `CraftDoorGuns` and `CraftMedicsRack` (the rules read no models). Move both.
