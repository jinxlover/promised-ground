# Notes for whoever works on the next patch

For every agent on every PC. The owner, 12 December 2026: *"You'll always along the way create notes for future patches as you go to make the job of the other developer agents easier."*

**How to keep it:** when a job teaches you something the next agent would have to find out again, add a short line under its heading **in the same pull request**. Delete what stops being true. Keep it to about 45 KB. What a track built goes in `docs/reports/`. No private details: this repo is public.

## How we work
**Two PCs.** `docs/TEAMWORK.md` has the steps. Upstairs: 12 GB graphics card, releases. Basement: 6 GB card, little room on C:, plenty on E:. An issue belongs to one PC and one session: comment "taking this" first. Main's history was rewritten on 11 December 2026: never push or merge a branch made before that; take single commits across.

**Pull requests and their review**
- **GitHub gives no diff of more than 300 files, so the review can't run.** Split a pull request with many assets: the assets first, the code after it.
- The review reads only the changed lines, `CLAUDE.md` and the first 8,000 letters of `docs/PLAN.md`. What the owner newly allowed must stand there or be quoted in the pull request.
- **It is sent back** when a number the player can feel stands in `src/Dirtside.Sim` instead of `data/` with its `settings.json` line; when `src/Dirtside` reads a constant of the rules that isn't in `View.cs` or `WarView.cs`; and when something goes against the owner's words. What may stay in code: places of a model, lengths of clips, guards, sizes of lists, each with a name.
- Every push is reviewed again, also a plain merge of main.

**Several tracks at once** worked well in v0.3.10:
1. One **contract** first: every shared enum, view field, hook and the online number, all empty, merged before anybody starts. Online changes once.
2. Each track in its own worktree, with files of its own, and a report that says which shared files it touched.
3. Joined one by one. A second agent checks the **seams** between tracks: that is where the faults were.
4. **They clash where everybody appends:** `war.json` `calls` and `makes`, `settings.json`, the end of `CraftWhy`, the lines of `craft.json`, `tools/release_needs.txt`, the icon sheet. Give each track a block of its own there.
5. **Long single lines in JSON and C# clash:** one block a line for each track. Two branches that need the same new field write it word for word the same.
6. After joining art branches run `python tools/icons/make_icons.py` once: each branch has its own sheet. In `release_needs.txt` keep both lists.

**Before a release**
- **A review of the whole release comes before the crash check:** for each area one who looks for faults and one who tries to refute them; then the mends are read once more. In v0.3.10 it found **61 faults in ten areas after every pull request had been reviewed clean,** two of them crashes after a load: a `[Save.Made]` array is empty after a load until its maker has run ("Slots and saves"). Reading the mends found 13 more.
- **The one crash check then found two more:** an empty pour on dry ground (0 / 0) left a man nowhere, and no online war could start since v0.3.5 (`BuildingInfo.Digs`; read in the old code, not run). **A new kind of field in a record that goes over the wire needs its Put and its Get in `PackerMake`** (`Net/FrameWriter.cs`): it builds without, and only a war played host and guest in one program shows it. Put one in every crash check.
- `tools/release_needs.txt` with `tools/release_needs.d/*.txt` (read both: `release_needs.lines()`) must name **every** new file the game opens, or the publish script can't notice one is missing. `assets/volumes` is not in git: the share has it. A new data file outside `data/battle` also goes in the `DATA` list of `tools/publish_itch.py`, or it is never copied.
- The lobby must let the new build in: `GAME_BUILDS` in `server/wrangler.jsonc`, and the protocol in `server/src/common.ts`.
- The store page has to say the game holds AI-made sounds.

**Smaller things:** all agents of a session share the scratch folder: work in a folder named after your track. The files have Windows line endings: `sed -i` in Git Bash drops them (use Python with `newline=''`). After an edit by script check that the replacement matched.

## How to check without breaking the owner's rules
- Build: `dotnet build Dirtside.sln -c Release`: 0 errors, 18 old warnings (a part build shows fewer).
- **One crash check per update,** rules only, after every track is in, 3 minutes at most, then deleted. Set the scenes up directly (fields of men, squads, buildings) and log which really happened: twice a check passed while half its scenes had never come up. Break it on purpose once.
- **Running the game needs the owner's yes for that build.** With it: `python tools/run.py --gpu --max 5 -- <exe> --play-smoke OUTFOLDER --script FILE`. Units move between two script lines: `click Pause` before pointing at one. `words` prints every word on the window. A frame counts as 1/60 s there, whatever it took: `real`, then `minutes N`, go by the clock.
- **Proving a release on a PC** (owner's yes first): `python tools/run.py --gpu --max 15 -- python tools/try_itch.py ZIP WHERE -- --play-smoke "{out}" --script <full path>/tools/spectate10.smoke.txt`: the download itself, unpacked as on a stranger's PC, over ten minutes of Spectate by the clock. `assets/volumes/*.wlvol` aren't in git: publish from the checkout that has them.
- **Numbers and their settings lines:** a ten-line console program that loads `Dirtside.Sim.dll` and prints `BattleNumbers.Own(0, 0).Faults`. It names 266 old ones: compare with main's.
- **What a save would miss:** `Dirtside.Tool save --faults`: 1 old one, `s_postsFull`.
- **Shaders aren't compiled by the build.** `ShaderLoader.CompileAll(folder, null, true)` does it without a graphics card: run it after touching one.
- `python tools/blender/check_assets.py` fails 64 old things on main. Compare.
- **Aircraft without an hour's war:** F12, Cheats, "Airstrip, hangars and aircraft here" (`War/BattleSim.War.AirfieldCheat.cs`). `StripWhole` lays a strip at once, `PlaneIn` puts a ready aircraft in a bay.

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
| **Spectate** | `Spectate`, `SpectateAir` (the steps), `SpectateFleet` (strip, hangars, aircraft), `SpectateOn` (how it goes on); `src/Dirtside.Sim/Spectate*.cs`: what `data/spectate.json` says. Neither mind plays there | |

Numbers: `data/battle/craft.json` (aircraft, `craftLoads`, `strike`, `cover`, `lifting`, `medicLift`, `asks`, `clinker`), `strip.json` (strip and hangar), `tactics.json` `snuffer`, `hive.json` `hiveAir` and `bugPlayer`, `war.json` (`calls`, `makes`, `humanAi.air`), `planet.json` `look.craft`, `look.strip`, `look.comments`.

## Traps in the rules (`src/Dirtside.Sim`)
**Slots and saves**
- **A body, squad or building slot is reused.** Every array kept beside `_b` by slot must be cleared or carried wherever a slot moves, is freed or is filled again. One place does it: `Clears` (`Battle/BattleSim.V0310.cs`). Keep your array, implement a `...Clears` hook, and every raise, move and free calls it. Older arrays: `NewSquad`, `MergeInto`, `Fresh039`, `RaiseSquad`.
- **Nought means nothing** in every v0.3.10 slot: a place in a list that can be 0 is kept + 1 (`Squad1`, `Medics`, `Mark1`). Better, name a thing by a number never used again: an aircraft's, strip's or trip's Number, a body's `Born`.
- **What is kept by a squad must ask three things:** does anybody of it live, where did its men go (`KeptBy.Body` with `from`: a remnant leaves an empty squad behind), is it in a band.
- **A man's place kept past this tick** (who pointed, who fired) must follow him: `KeptBy.Body` in `StrikeClears` (`PointerMoves`). Not so a rocket he fired himself: the picture ends it by the Id it was fired under.
- **A saved field** is saved by itself; mark `[Save.Made("why")]` what is worked out again. Old saves may break, but must be refused cleanly. `WarSave.Fits` compares named data lists **by position**: add rows of `makes`, `calls` and the like at the end.
- **A `[Save.Made]` array** gets a size check of its own: made inside the check of a saved one, it stays empty for good after a load. What is made once a second is missing for up to 19 ticks, and the window asks before the first tick: make it in `Warm` (`BattleSim.War.cs`), and fill it with -1, as 0 is a body.
- **`Used` is not a head count:** men's places are addressed by it. For "how many it should have" use `HadMen` (`War.Kit.cs`).

**Threads and time**
- Squads and men think on many threads and write only their own data. A neighbour's fresh stamp read there gives different answers. Do cross-squad work once a second on one thread. `SelfCareTick` goes by phases of the second (tick % 20): 9 to 15 are taken.
- **Work with a clock and men who walk to it:** let the clock wait for the men (`WorkGoes`, `HangarLoads`), tell their walks in the seconds, and give the wait an end.
- A bug at rest is stepped one tick in sixteen (`Still`): never gate its own thought by `_tick % n`; use its dice.

**Orders**
- Building and mending orders never reach `GiveSquad` (`GiveWarBand`, `GiveWar`): a hook there doesn't see them.
- Moves the rules give themselves go through `GiveHands` too. If something must answer only to the person, test `_byHand`.
- **A `Call` with a squad in Group doesn't take it back from the AI commander:** `TakeBack(in Told)` skips calls. Call `TakeBack(group)` yourself.
- **An order that was taken isn't a thing that happened:** a line can be called off, a trip turn back. Keep its Serial and look.
- **What a squad does of its own accord** (walk off, join, fetch, take a job) asks `WaitsForLift(q)` as well as `Carried`, and an order it gives itself goes through `DefendOrder`, never straight to `GiveToBand`: those who fly or wait for their Lift are left out.
- `GiveSquad` wipes what single men were told since. To carry out an older order use `SendsSquad`; whoever hands out places then skips `IsAlone` men (`_aloneStay`). An order into a building empties the queue: carried out late, it must put it back.

**Ground and ways**
- **`Walk`, `Drawn`, `Top`** (`Battle/Footing.cs`): `Walk` roofs trenches over, `Drawn` is what the eye sees: measure a height for the picture with it at every end, or things float and sink at trenches. `Walk` and `Top` make a ground page wherever they are asked: for far away use `Drawn`.
- **Two way finders, one hand-over:** far off the war's map (`WayMaps.Next`), which stops leading up to 109 m from the goal; near, `Footing.Way`, which looks about 150 m and knows walls but no rivers. `LongWay` (`BattleSim.War.cs`) is the one place that chooses.
- `WayMaps` keeps costs: tell it (`Changed`) also when something that isn't solid comes or goes. Only its 64 m squares know of woods: a wood changes which way is chosen, never how fast anybody walks.
- Who waits on purpose in `GoTo` must set `WalkOf(i).Since = _tick`, or the stall watch sends him round.
- `Footing.Fits` with a `Block` of your own asks for level, dry, free ground of any size. It knows no trees (`TreeWithin`), wire or trenches.
- Levelling (`GroundLevel`) wipes trench marks out to half its side slope: keep dug lines off it, or undo them (`UndoStretch`, `FillDitch`).
- **Trees are never kept:** they come from the seed (`PlanetLand.Trees`). What is burnt is a square of 64 m (`WoodBurnt`); whoever asks about trees must ask that too (`TreesHide` does).

**Buildings, lines, goods**
- A new kind of drawn line: `Purposes.IsLine`, `Solid`, and a look at every `Long > 0`. Its stretch length and work come from `LineStepOf` and `LinePer`. What is in `Lined(Purpose)` (`War.Wire.cs`) gets pieces of wire or traps.
- A building that isn't one box: `StandBlock`. One that snaps: answer `CanBuild` with `Snapped` and the spot, and move the order in `GiveWar` (`HangarSnapped`).
- **`recipes` are set with `Switch` (one for the building); `makes` are queued with `Make`.** Whoever asks a price by name must look in the right one (`RecipeIron`, `MakeIron`). Who may make things is read from `also`, not `at`: `HasLine` (`Muster`) drops a `Make` at a building no make names there, without a word.
- A row of `makes` with `"hidden": true` can't be made, learnt or seen; its place stays, as orders name makes by place. `PeopleWaiting` counts every line of ours: leave out a make that isn't people.
- `RoomFor` is 0 for coal at a hangar (coal is shared); use `HangarRoom`. `PayBack` loses ammunition that finds no room; `CratesBack` shows the way that doesn't.
- `NearestHand` has a price: with nobody free it makes a carrier drop his load. Find the work first.
- **Our ruins never go by time,** and nothing can be built on one: whoever rebuilds marks them (`Deconstruct`, the ruin's Number in Group). They stand in the wrecks' list too (`WreckKind.Ruin`).

**Writing and reading the code**
- Many statements stand on one line: a `//` comment in the middle swallows the rest. Use `/* */`.
- `BodyView.Legs` and `Rockets` mean something else by kind (a Sower, a Rocket bug): look at the kind first.
- `BodyJob.PullingBack` is a man pulling a wounded mate, not a squad falling back (`GroupInfo.Doing`). `Act.Throw` is a grenade, a smoke tin and a charge alike; his thought tells them apart.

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

## Bugs, the Rocket bug, the computer's minds
- **`Household.Able` is 0 while a whole nest is underground** (tunnel, summons, hiding from aircraft). It isn't dead: ask `Held(h.I)` too, count with `FightersIn`, `HomeBeadles`, `BelowIn`.
- An order to a nest out of the Hive's circle takes 10 minutes or more by Psybug: while `OrderOut(nest)` it stands at home and isn't late. One given on the spot voids its older letters (`FlushHand`).
- Whoever raises a nest that isn't the Hive's clears what the Hive keeps by that place (`SceneRaised`). A mixed nest's dead Tunnel bug holds its place for up to 20 minutes (`carcass.lies`).
- Every order to a nest ends in `GiveHouse`: what an order must end belongs there. A nest's first body is no name for it: use the household's slot and the `House` hook.
- The Rocket bug decides on one thread (`StepSnuffer`, from `StepDarts`); its own tick (`SnufferTick`, many threads) only does what `_snuff` says. Whether one could be grown but for the goods: `SnufferMay`.
- A new nest kind has six places: `NestMakeName` (`BattleSim.V033.cs`), `RaiseHouse`, the two clamps in `BugHand.cs`, the one in `CopyNestQueue`, `BugPanels.cs`. Its make needs a row in the names block of `settings.json`.
- A strip never falls (bugs only hole it, only the player takes it away): an attack on one is done by `AirDone`. A bug's bite at an aircraft is an `FxKind.Wall` with P below nought (-1 - its place in the list).
- **The computer ship's research list is an order,** and the next one blocks all after it (`humanAi.research`): list a row only when the computer can use what it opens.
- What the computer's humans spend on anything that isn't life goes through `HumanSpares`. An order of theirs lands 2.5 s after it was decided: what must hold then is asked in `HumanMay`, through our side's eyes (`Through`).

## The Spectate battle's script
- A new scene is a step in `data/spectate.json`. A new kind of step: `SceneDoes`, its name in `SceneLays`, its line in `SceneNext`; it returns true when done, and patience and repeats are there already.
- Ask before you order (`GuessCall`): every order stands in the recording, refused or not. Look at a line in `_calls` four times a second: its place is soon emptied.
- Before the first tick `CountNear` knows nobody. `Ox` and `Howitzers` name squads by place: `SceneTankList` before each use.
- The calls bar and the sergeant's radio line need the small map (`MapFrame`): not in Spectate.

## Online
- **A new order, view field or message** needs `docs/ONLINE.md` first, `Wire.Protocol`, the same number in `server/src/common.ts`, and one bump for the whole update. An order with a `Dir` over 3 gets its line in `MostDir` (`War.Online.cs`), or the host drops it without a word; `AskHost.TakeOrder` drops a question whose `Group` isn't the guest's.
- **Panel lists go 3 times a second.** What moves every tick needs a section in the frame (`Sec`, `Net/FrameWriter.cs`), as aircraft have. `Panels` in `NetHost.cs` runs to the last panel by name: move that end for a new one. The same for asks and `AskMore.Last`.
- **A panel and a frame that tell of the same thing don't come together, and either may be first** (a wreck comes later than its aircraft goes). Compare before you add them up: `AirPart.Works` is the pattern.
- **A guest shows a frame in two ticks.** What is drawn between two ends in a tick must be carried part way in `RemoteWar.One`, or it goes back and jumps. For what flies halve the height itself, never a height over the ground (`Lift`).
- A string in a frame section is made new each time it is read: send a number; strings belong in panels.
- `CopyGroups` gives a guest his own groups only (`FarAsking`). A new `Where` is shown to the bugs until `ShowBodies` leaves it out.
- **What the far side may not know:** a question answered for it (`FarAsking`) leaves out `Unfound` buildings and ground that isn't `WatchedAt`. A happening without a body is shown to both sides unless `Hides` (`War.Sight.cs`) says otherwise.
- **What the bug player knows leaves by several lists:** bodies (`ShowBodies`), squad signs (`StepBugSight`), Places (`ShowWar`), Buildings, wrecks (`CopyWrecks`), aircraft (`CraftOut`). Something new to hide needs a look at each.
- A guest's order is carried out without `ViewFrom`: `BugEyes` and `WatchedAt` are then the host's. Judge by `BugsSeated && BugSight.Watched(x, z)`.
- A list with fog shows things late and out of order: "first seen now" isn't "made now". Send the tick it was made (`WreckView.Fell`), never an age: a panel goes whenever it changes.
- A question is kept by its exact bytes (`AskCache`): with a place that moves each tick no answer is ever read. Hold one place until its answer is here (`RemoteWar.CanEnter`).
- `Steering()` is the answer to what was done a round trip ago. `DirectPart.Ask.cs` asks until the host has answered: use it for any new thing taken by hand.
- `CopyMan` and `CopyThought` give the last answer they hold: `RemoteWar.AnsweredAt`, read right after, says when it came. Never send thoughts (F12).

## Picture
**Aircraft**
- **A new aircraft needs no drawing code:** pieces, places, axes and ranges come from `assets/models/<craft>.vehicle.json`; what moves a piece is chosen by its name (`AirModel.MoveOf`: `arm*`, `fan*`, `door_*`, `leg*` and more). Any other name stands at its `rest`. Aircraft point along +X; rounds and the ship's own bombing craft (`AirPart.Ship.cs`) along +Z.
- **To draw something aboard** ask `AirPart.Current.HullOf(number)` and put it at `hull.At + Transform(place, hull.Turn)`; `InHull` turns a place of the rules into one in the hull. Never at the rules' X, Z and height: it bobs.
- **A man who is no body of the rules** (a crew) is drawn with `CrowdPart.Current.Aboard` (`CrowdCrews.cs`), each frame, after the crowd's Frame (Order 20).
- Aircraft are drawn from both sides: an eye inside a hull sees its inside. `AirPart.HiddenCraft` leaves one out and keeps its shadow. By hand the fade near the eye is off.
- **Whether an engine runs: `AirPart.EngineRuns`** (and `Backs`, drawn in by the winch), for picture and sound alike. Its Speed is above 0 behind the winch too.
- Work at a hangar goes on in steps of a second (`BayNow.Part`). Trolleys are worked out, not told: if `HandPlace` (`HangarLoads`) moves a place, look at `WorkTick` (`HangarWork.cs`).

**Rounds, smoke, happenings**
- **A round in the picture is a fall, drawn once** (`RoundsPart`, `FxRounds.cs`): a Serial seen before is skipped, nothing is drawn before its Left. What steers or flies into view late needs its own lines (`docs/ONLINE.md` 16.3, `FxRounds.Darts.cs`). A new `RoundKind` counts as the ship's until `CopyRounds` names it, and is drawn as a Glue bug's pod until `FxRounds.ModelOf` does.
- A What of a Shot that isn't named in `EffectsPart.OnTick` is drawn as a rifle's streak, and a Blast takes one of the 32 smoke clouds (`Clouded`). Name a new one in both.
- `LiveVolumes` takes a Smoke or Gas happening at a cloud it already draws as "so many seconds more". One is shortened by `BlownAway`, a fire by `PutOut` (Other -2, -3): whoever reads those kinds passes them over.

**Ground and places**
- **Floors are drawn 12 cm above the rules' ground** on strip and hangar, 16.5 on the link. Anything new drawn at `Sim.Ground` that can lie there must add `StripGround.Over(x, z)`.
- Anything that moves every frame among the places is drawn by its `Twin`. One `StillChanged` redraws the kept shadows of every place. A place that leans: `PlaceInstance.Cut` (rise along X, rise along Z, -1).
- Model pictures past 0.4 of the card's memory load at half size (`MeshPass.OwnShare`), parts in the order of their full names.

**Men**
- **A looped clip starts at a random point for each man,** so `ActTime` says nothing about his hands. One that a sound, spark or crank must keep time with is named in `CrowdPart.cs` beside `Hash(s.Born, 5)` (`TurnWinch`, `PinPlank`).
- A man drawn in another act or turn than the rules have him: `CrowdPart.StepDrawing` (a copy of his `BodyView`).
- **A man the picture turns from his `Yaw`** (a drawn trolley, `Slot.Swung`, `Crowd/CrowdTrolley.cs`) may only turn back by himself on his feet: think of dead, wounded, hurt, knocked, getting up, crawling (often the very next tick), held and carried. `Carrier` is -1 for a living man a bug drags off.
- **A new `Act`** needs three places: the end of `enum Act` (`View.cs`; a body file that names an act the enum lacks refuses to load), its chain in `CrowdKind.cs` for kinds without a clip, and `StowedFor` in `CrowdPart.cs` if his hands are busy.
- **`worker_hangar.body.json` must list the labourer's clips in the same order:** he changes body in the middle of a clip. Run `build_crew.py` after any change to `worker.body.json`.

## Window: labels, hands, panels, comments
**Labels**
- **Everything written on the land goes through `Labels`.** Reserve room with `Keep`; say your words with `Say` and an importance. Nothing may overlap (the owner). `Hush` only stops comments: use it for what shouldn't move a label. What is drawn after `Labels.Draw` must say its place in `PlayApp.KeepNotices`.
- **A mark on the land drawn while a panel is open is cut off at that panel** (`Ui._clip`): draw it before the first panel of the next frame (`WarPanels.RingHangar`) or after `EndPanel`.

**Once, not often**
- Work a thing out once a frame, not inside a loop over pairs (`WarMarks.Apart`). `IUi.Ring` makes a little garbage at each call; `DashedRing` doesn't.
- Aircraft: `AirBook.Of(c).Craft(war)`, once a tick for everybody. Strips and hangars with their words: `StripBook.Of(c)`, every 5 ticks; it also gives hangars only ordered, so ask `Building(number).Built`.
- `IWar.BuildingKinds`, `Makes` and `Recipes` make the whole list anew each time: in anything per frame or aircraft read `c.Sight.Kinds` or `Recipes`.
- Lists kept by tick don't change in a pause, but orders are carried out in one: after an order call the book's `Stale()`, and judge "refused" by ticks passed as well as seconds.

**The picture's clock** (`PlayApp.Even`, `Step`, `On`, `StepAhead`)
- The picture goes on by even steps, not by the loop's own uneven ones. `_dt` is that step; nothing is lost over time, at most 0.1 s is owed. Whoever needs the true length of one frame reads the clock itself.
- **The frame and the step ahead must ask the same sum:** whatever changes how far a frame goes on belongs in `Step` or `On`, never only in `Advance`. Asked by two sums, a steady 60 a second stepped one tick in seven in the frame itself (reckoned, online).
- A frame that drew nothing (hidden window, a picture made again) says nothing of how long one lasts: put `_usual`, `_owed` back and set `_lastFrame` to 0.

**Calls**
- **A call is known by its row** (`CallAim.Row`, `CallInfo.Number`), never its place on the bar: hidden rows are left out. Make its order with `CallAim.Orders`, ask with `CallAim.Ask`.
- `CallInfo.Left` shades the whole tile and `_callReady` refuses the whole row: a wait for one choice inside a row travels another way.
- What is about to be flown, aimed or asked for, is drawn in one place: `AirPicture` (`CallMarks.Air.cs`).
- **A sergeant's request in the window is `RadioLine.Of(c)`:** `Stands`, `Ask`, `Guess`; `Draws` with `At` and `Size` for what must stand clear; `Shown`: it is really on the screen. What Send would do is asked with the order itself (`GuessAsk`).

**Hands**
- **One aircraft is in hand at most:** `CraftHand.Of(c).Chosen`, kept by `CommandsCraft.cs`. From a panel set `Want`. `ClearAll` lets it go; so does `CraftAlone` at the end of each frame when anything else was taken.
- Men aboard have the aircraft's X, Z: leave them out wherever people are picked by their place on the land (`Commands.InCraft`), never in `ToMen`, which works on squads already in hand.
- What has no body has its own gun by hand (`DirectPart.Air.cs`): its calling lines come before everything that asks `_now.Body`. There `c.DirectBody` is -1 and `c.At` is where the commander last looked: take the aircraft's own place (`Steering().Craft`, `CraftHand.Find`).
- `c.Direct` is also set in the aim view (`DirectView.Aim`), which is the commander's camera: ask for First or Shoulder when you mean a man's eyes.
- A left button that went down on the ground is the ground's until it comes up, over panels and maps. **Only `LeftReleased` is a release:** `!LeftDown` is also true when F10, another tool or program took the button. A drag that sees `LeftGone` drops itself.
- Parts run in the order of `IPlayPart.Order`: the map sees what the hands decide a frame later.
- What is static and drawn in the world (`GhostHand`, `StripGhost`) is cleared in the `Dispose` of the part that writes it, or the next battle shows it.

**Building and making**
- A building with an order of its own must be left out of the copy tool and refused as a `Build` at the host; any other gets its place in the window by itself.
- The ship's panel and the Make bar take every make of ours but `Made.Craft`: leave out a new thing made at another building. Whether something may be taken down: `StripBook.WhyHeld`.

**What men say**
- All limits are in `CommentPart.cs` and nowhere else; `CommentAir.cs` only reads the views. A new value of `CraftDoing`, `CraftWhy` or `CraftTask`, or another meaning of an old one, needs a look there. A craft is its Number below nought wherever a man would be his `Born`.
- **A death names nobody: the Hit just before it does.** A burst's dead: a Hit with Other -1 right after the Blast, then that body's Death, in one step. Fire kills later, without a Blast. Ask `Hides` about the death too.
- **A Blast's Body isn't always who caused it:** for a mine, our Magazine and what comes from the sky it is who pointed, an aircraft's Number below nought, or body 0. A new burst of nobody's goes in the list in `CommentPart.Happens.cs`, as in `Nobodys`.
- A range checked when a file is read must hold the slider's ends (`settings.json`).

## Sound
- **One of our aircraft is heard from `IWar.CopyCraft` alone** (`PlayAirSound.cs`): what begins or ends is read from how its view changed since the last tick. A new `CraftDoing` needs its place in `Flying` and `Runs` there, or its engine stops.
- **A recording that must go along with something** is sent with `Ride` (`ISoundOut`), told each tick where it is and stopped when that is gone. A pass is sent seconds ahead; never move a plain `Add`. It ends when its aircraft turns (`audio.json` `passes.turned`, degrees); one that will brake is taken back (`Stops`). The mixer can end a ride by itself: ask `Sounding(handle)`.
- A steady sound (`LoopSet`) is kept by the thing's own number, or it is dragged across the sky.
- **One happening a round is not one sound a round.** A recording of a gun, a crackle or a fire is a whole burst: rest it (`Round`, `CrackleHeard`, `AddFire`), times the game's speed, as a recording runs in real time. Small sounds stop at 4x and from far out.
- A new munition (`What` of a Shot or a Blast) is silent, or a grenade, until `PlaySound.cs` names it.
- An engine heard only from afar keeps its far take in the far place (`NearEnd` 0). Long sounds (6 s and more) are Ogg, unpacked on spare threads: silence until ready.
- What a side may hear of a thing it doesn't watch is settled in `Hides`, once for sound, picture and online guest.
- The sound object outlives a war: empty what it keeps in `Hearing.StopAll`; it never holds on to the battle itself.
- `--audio-mix` needs `assets/volumes` beside the assets, and plays the old film scene only.
- New takes are made in `tools/audio/` (`fetch`, `cut`, `check`, `place`; levels are `loud` in `place.py`, then `place.py rows`). **Look whether the name is free first:** a new `smoke_pop` once overwrote an old one. Compare each take with the whole bank, at several tape speeds. Judge models may refuse, never rank.

## Art and Blender tools
**Men and clips**
- **A clip Mixamo has no move for:** put it on a Mixamo stance with keys (the comment over `keyed_moves` in `tools/blender/mixamo_clips.py`). A fist is put on a place in metres: ask for the handle's height first.
- **See a clip before you trust its numbers:** `tools/mixamo/clip_strips.py` (`side still fixed=0-20` shows a foot that slides, `props=FILE.json` what his hands should meet).
- **A new dress for our men** is a job in `tools/blender/humans/suit.py` (smallest example: `suit_crew.py`), painted by `build_soldiers.py --models NAME`; then `build_crew.py`. Look at him in his clips, from behind too, and at the middle level. Patches are cut out of the cloth (`sewn`), things hang by its weights (`on_cloth`), two sheets close together are thinned as one (`sewn_flat`, `fewer`, `fewer_pad`).

**Aircraft (`tools/blender/build_air.py`, `air_*.py`)**
- Every piece of one craft wears its hull's maps (`own.body@<hull>`) and paint. After moving a seat or a gun change the constants in the rules too ("Men carried").
- Stand men posed by the game's clips in every place, and turn every gun, door, hook and ramp through its whole range, **before** painting.
- A far level tears where thin plates lie on the skin: in `air_kit.py` tag what is bolted on `near` and the skin `skin` (`ak.tag`).
- `air_break.py` breaks any craft (`pierce`, `jag`, `soften`, `settle`, `one_body`, `heal`).

**Places and bugs**
- Strip and hangar: `tools/blender/war/build_strip.py`, `build_hangar.py` (`fit --craft ROOT` measures the aircraft in the bays). 28 of the 32 surface layers are used.
- The ragdoll drives 16 bodies: a bug with more, as the Rocket bug with its stems, dies by its own clips.

## Data and docs
- `docs/design/FACTORY_TABLES.md`, `RESEARCH_TABLES.md`, `data/recipes.json` and `data/research.json` are made by `data/build_recipes.py`, then `data/build_research.py`. Change the script and run both.
- A settings key is the field's name in `BattleData`: a block in a data file has the same name as its field, and no number may be called `looks` (the check skips that word). A row of `calls` or `makes` with a number in it needs its `who` in `settings.json`. A group whose `at` ends in a name `who` has lands on that one's tab, unless it says `"oneTab": true`.
- A row of `makes` at our own building needs `card.make.<name>` at once: `make_icons.py` stops for everybody until it is there.
- The next free reason line in `GAME_BIBLE.md` section 8 is 8.59 (v0.3.10 has 8.55 to 8.58).

## To watch in the first game
Nobody had seen or heard v0.3.10 run when this was written: every size, pace and level is a first number. The owner judges by playing. Delete a line once it is settled.
- **A small pause about once a second near a jammed strip:** `AsidePlace` and `BesidePlace` try the whole strip's length against every building. Look there first.
- **Strip and hangar:** eight labourers on 600 m, and 165 s to load a Sparrow from nothing: too slow? Does the hangar's tall panel read well at 1280 wide? If drawing a long strip stutters, lower `interface.json` `airstrip.asks`.
- **Aircraft:** does the Sparrow find its line, do the bombs fall while the smoke stands? A Billygoat's circle of 60 m and how often it goes home; the turn over the ropes, the queue at the ramp, four stretchers in the 60 s the doors stay open.
- **Bugs and minds:** if a Rocket bug misses low aircraft nearer than 240 m too often, change `snuffer.least` or `turn`. Does the computer get a strip up without starving? Do nests that hide, or come for planks, play well? A poor Hive's first Rocket bug may come up to 300 s late.
- **Asks and comments:** too many or too few; do the words fit the moment?
- **Picture:** smoke, dust, bent grass; a Bombing run from near, far and up a hill; half-size pictures on a small card. Nothing was measured: the target is 1.0 ms for the fight, 0.5 for the base.
- **Spectate:** the first bursts after the smoke, the marks for a lull (130 and 280 riflemen), how long the Rocket bug needs.
- **Sound:** all levels. Likely weakest: `sparrow_hurt`, `sparrow_fall`, `aamissile_*`, `fire_bomb_near`, `clinker_drop`, `lifter_touch`, `rope_out`, `aabug_grow`, `aabug_idle`.

## Left over, for a later patch
**Men and clips**
- From the last review: "People on the strip" can stay up as the reason when the last Sparrow has left that strip; three waits of the ground's fixes are typed in code (10 s before a stuck aircraft tries again, 8 m past a lane's end, 5 s shortest wait in `PeopleStay`).
- **Every man stands on his toes** (needs its own issue): boots point 26 degrees down and he is about 10 cm too high. `retarget` in `tools/blender/mixamo_clips.py` lines each foot up with Mixamo's bone at rest, which falls 39 degrees where ours falls 13. For `LeftFoot` and `RightFoot` take only the turn about the upright in `A[j]` (tried: flat within 2 degrees; `idle` then fails the loop check by a hair). Convert all clips together (`extract`, upstairs PC), then look at all that was fitted to the tall man: muzzles, eyes, crates, guns' crews, stretchers, seats, `fp_clips.py`; `rope_out` and `rope_land` are flat already.
- No hammer is drawn for pinning planks (`PinPlank`). The flyers' harness is hooked to nothing.
- The ordinary labourer has ragged armholes, a hole in his nape (the soldiers too) and cut-off ears: build `worker.glb` again with today's `suit.py`.

**Strip, hangar, loading**
- Coal carriers tip on the ground behind the bank, not from the model's stair (`fillWay` in `hangar.place`).
- After a save is loaded, or on joining, a trolley stands at the store though the rules may have it elsewhere, mended pieces look new, and trees are back where a strip or hangar once stood.
- A strip shows no blood. The Mend box (K) takes no lines: holes are mended by themselves or with a right click.
- A Sparrow out of coal comes down after some 4 minutes whoever lies on the plate, with no harm to either: the owner's to decide. Gun crews aren't sent off the plate.

**Calls and aircraft**
- One load for each line: with mixed loads ready only those with that load come. The Strike tile's seconds stop at 254.
- The ship's bombing craft flies at 70 m (`war.json` `flightHeight`); the plan says 45.
- A supply route whose lifter is lent or lost has no mark on the maps.
- A Build or Mend given to Engineers who wait for a Lift or fly is dropped when they land (it never passes `GiveSquad`). In a group only the head squad decides: those who land first don't man a defence until it is there.
- Ctrl+A takes squads inside an aircraft too, and a single man aboard ignores orders without a word.
- Old: once a recruit has the place of the man who pointed, the ship's, the howitzers' and the mortars' shells count for the recruit.

**Bugs and the computer**
- The computer lays one strip and never lengthens or moves it. It lifts no squads into battle.
- A nest all down its hole answers "Busy" to digging and summoning. A nest asleep inside a new building's block walks out only when it wakes; men exactly on a new wall piece are not moved.
- Old: a Flame bug's fire on the ground has no `By` (`Burn` in `BattleSim.Fight.cs`), so it counts as our side's. Setting it changes how bugs behave.
- The Rocket bug's clip `work` is never asked for. The soft white mark round a spent missile isn't painted: the ground has no white layer.

**Picture, sound, words**
- The ship's bombing craft has no sound of its own.
- Men you send a lifter for say nothing: there is no line for it. The `[LINE SLOT]`s stay silent.
- Wide views cost the card 0.35 to 0.5 ms more for the ground than in v0.3.7. Puddles may show on steep bare slopes: ask the owner. A man healing in the yard who is told alone to walk off keeps healing wherever he goes.
- `README.md` says a 4 GB card is enough: not measured with the aircraft (log: "The card's memory", "Model texture VRAM"). BC7 for all pictures is the lasting cure.
- In the constructor of `Ground/WarGround.cs` a `//` swallows the rest of its line: battles without a base have no old paths and litter.

**Docs and tools**
- The full play-through script: six checks fail and it stops at `PlaySmoke.Commands.cs`. Same on v0.3.7.
- About 30 older groups of the settings page (Howitzers, Mortars, Gates, Driving and more) stand under another tab than they name: `oneTab`.
