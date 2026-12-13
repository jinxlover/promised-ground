# Notes for whoever works on the next patch

For every agent on every PC. The owner, 12 December 2026: *"You'll always along the way create notes for future patches as you go to make the job of the other developer agents easier."*

**How to keep it:** when a job teaches you something the next agent would have to find out again, add a short line under its heading **in the same pull request**. Delete what stops being true. Keep it under about 48 KB: shorten older parts. What a track built goes in `docs/reports/`. No private details: this repo is public.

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
- **A review of the whole release comes before the crash check:** for each area one who looks for faults and one who tries to refute them; then the mends are read once more. In v0.3.10 it found 61 faults after every pull request had been reviewed clean, and reading the mends 13 more.
- **A new kind of field in a record that goes over the wire needs its Put and its Get in `PackerMake`** (`Net/FrameWriter.cs`): it builds without, and only a war played host and guest in one program shows it. Put one in every crash check: no online war could start from v0.3.5 to v0.3.9.
- `tools/release_needs.txt` with `tools/release_needs.d/*.txt` (read both: `release_needs.lines()`) must name **every** new file the game opens, or the publish script can't notice one is missing. `assets/volumes` is not in git: the share has it, and both publish scripts pack it (33 MB instead of 1.6 GB; `--pack-volumes` keeps the packed ones in the cache folder that `publish_play.py` names). Publish from a checkout that has them.
- **`tools/publish_play.py` puts the owner's copy in `Promised Ground\play` in the user's folder** (since v0.3.11: a USB hard disk made every start slow). Another folder: name it.
- A new data file outside `data/battle` also goes in the `DATA` list of `tools/publish_itch.py`, or it is never copied.
- The lobby must let the new build in: `GAME_BUILDS` in `server/wrangler.jsonc`, and the protocol in `server/src/common.ts`.
- The store page has to say the game holds AI-made sounds.

**Smaller things:** all agents of a session share the scratch folder: work in a folder named after your track. The files have Windows line endings: `sed -i` in Git Bash drops them (use Python with `newline=''`). After an edit by script check that the replacement matched.

## How to check without breaking the owner's rules
- Build: `dotnet build Dirtside.sln -c Release`: 0 errors, 18 old warnings (a part build shows fewer).
- **One crash check per update,** rules only, after every track is in, 3 minutes at most, then deleted. Set the scenes up directly (fields of men, squads, buildings) and log which really happened: twice a check passed while half its scenes had never come up. Break it on purpose once.
- **Running the game needs the owner's yes for that build.** With it: `python tools/run.py --gpu --max 5 -- <exe> --play-smoke OUTFOLDER --script FILE`. Units move between two script lines: `click Pause` before pointing at one. `words` prints every word on the window. A frame counts as 1/60 s there, whatever it took: `real`, then `minutes N`, go by the clock.
- **Proving a release on a PC** (owner's yes first): `python tools/run.py --gpu --max 15 -- python tools/try_itch.py ZIP WHERE -- --play-smoke "{out}" --script <full path>/tools/spectate10.smoke.txt`: the download itself, unpacked as on a stranger's PC, over ten minutes of Spectate by the clock.
- **Never leave a test copy of the game in a temp folder:** Windows cleans old files out of it, and the copy then fails for want of a file nobody removed.
- **Numbers and their settings lines:** a ten-line console program that loads `Dirtside.Sim.dll` and prints `BattleNumbers.Own(0, 0).Faults`. It names 266 old ones: compare with main's.
- **What a save would miss:** `Dirtside.Tool save --faults`: 1 old one, `s_postsFull`. Whether this build opens a save: `save --look FILE`.
- **Shaders aren't compiled by the build.** A small program that loads `Dirtside.dll`, sets `APP_CONTEXT_BASE_DIRECTORY` to the build folder and calls `ShaderLoader.CompileAll(folder, null, true)` does it without a graphics card: run it after touching one.
- `python tools/blender/check_assets.py` fails 64 old things on main. Compare.
- **Aircraft without an hour's war:** F12, Cheats, "Airstrip, hangars and aircraft here" (`War/BattleSim.War.AirfieldCheat.cs`). `StripWhole` lays a strip at once, `PlaneIn` puts a ready aircraft in a bay.

**How fast it runs**
- **Measure at the owner's settings:** quality high, scale 0.76, 2560 x 1440. `tools/measure.smoke.txt` does it over ten minutes of Spectate (its first lines say how). One version after the other, with the PC quiet. v0.3.10's proof ran on normal at 300 m, and neither what high costs close up nor the stutter was noticed.
- **The log's "The last minute" line, once a minute of battle,** has the true counts: frames a second, the worst, how many over 25 and 50 ms, the card, the rules, the collector, the picture's size, how many live and lie.
- **"A slow frame" names its three longest parts,** each with what it usually takes, the rules beside it, and whether memory was tidied. **It is written at most once in 2 s: the number of lines is not the number of slow frames.** That hid a stutter that came five times a second. "The card" in it is how long the processor waited, for the screen too, not how long the card drew.
- **`clock on` ... `clock off WORDS` in a script writes every frame to `frames N.txt`:** its length, how far the picture went on, its longest part, the tick, the card's passes. Even steps matter as much as the average (`PlayApp.Even`): at a steady 60 a second only 47% of the pictures went on by about a frame's time; now 99.5%.
- **`Loading the picture:`** says where a start's time went. Time your own step with `LoadTimes.Lap("name")` on the main thread. A second run reads from Windows' memory: for a cold one take a checkout nobody opened lately.
- "Waited for the card outside a frame's turn" in play: something was loaded or rebuilt in the fight. Match its tick with the next slow frame.
- Averages hide one tick in ten: look at what runs every 10 or 20 ticks by itself. Counts hide too: a battle looks alive in its numbers while half the tanks stand wedged. Follow single vehicles and wall pieces over the whole run (`_drive[t]`, `DriveBlocked`).
- **Timing without the game:** the rules from a console program named `Dirtside.Tests` (it sees their internals; `_clock`, `_warClock` hold each part's time). The picture's code: `RuntimeHelpers.GetUninitializedObject`, fill the fields, drive it with `StandIn`, count with `QueryThreadCycleTime`, as other work on the PC spoils a stopwatch.

## Aircraft
**Read `docs/v0310/30-aircraft-notes.md` before you touch an airstrip, a hangar, an aircraft, a strike, a Lift or the Rocket bug:** which file does what, and the traps in their rules. How they are drawn and heard stands here, under Picture, Window and Sound.

## Traps in the rules (`src/Dirtside.Sim`)
**Slots and saves**
- **A body, squad or building slot is reused.** Every array kept beside `_b` by slot must be cleared or carried wherever a slot moves, is freed or is filled again. One place does it: `Clears` (`Battle/BattleSim.V0310.cs`). Keep your array, implement a `...Clears` hook, and every raise, move and free calls it. Older arrays: `NewSquad`, `MergeInto`, `Fresh039`, `RaiseSquad`.
- **A body's Id in a war is its place | uses << 16** (`BattleSim.NewId`). Never size or index an array by it: take `Id & 0xFFFF` and check the Id found there.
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
- What only ever rises to a top (`Sight.Seen`) should pass over what has reached it: `IndexOfAnyExcept` along the row made our eyes 17 times cheaper.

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
- **Walls and gates:** a shut gate is a way through for people (`Footing.Way` leads to it, and it opens). Anything but a gate's leaves that stands or falls near a wall throws away the tables of corners round it (`Footing.Stand`), up to nine squares of 128 m. A crib stands again only with nobody in its box: whoever mends a breach stands behind it (`MendMetre`), and Engineers do every outline in reach first, so a breach needs an order (`Mend` with the wall's number).
- **`DriveKind.Wheels` false is a turning circle of 0:** a test against the circle is true at once. That kept every tank caught at a wall there for good.
- **The ground's height is dear:** `Earth.Height` 0.2 microseconds and more on shelled ground, `Land.Sample` over 1. For a whole page `PageHeights`.
- **Liquid:** the rules step it five times a second (`war.json` `stepEvery`), over wet cells and those beside them. A tile's `Ground`, `Soak` and `Water` are true only in the squares marked in `Ready`: pour through `Add`, change the ground through `Reground`.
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
- Rules in `src/Dirtside.Sim/War/BattleSim.War.*.cs`: `Spectate`, `SpectateFort` (the fortress: laid, kept up, the Ox tanks' sallies), `SpectateScenes` (calls from orbit, special nests), `SpectateAir` (the steps), `SpectateFleet` (strip, hangars, aircraft), `SpectateOn` (how it goes on). `src/Dirtside.Sim/Spectate*.cs`: what `data/spectate.json` says. Neither mind plays there.
- Our side holds a fortress of Age 4, whole from the first picture: one more building is one line in `fort.parts` of `data/spectate.json`. The script mends and rebuilds it with a player's own orders. `goesOn.livingMost` is the most both sides may have alive before it sends more.
- A new scene is a step there. A new kind of step: `SceneDoes`, its name in `SceneLays`, its line in `SceneNext`; it returns true when done, and patience and repeats are there already.
- Ask before you order (`GuessCall`): every order stands in the recording, refused or not. Look at a line in `_calls` four times a second: its place is soon emptied.
- Before the first tick `CountNear` knows nobody. `Ox` and `Howitzers` name squads by place: `SceneTankList` before each use.
- **A wall laid at once:** place the line unfinished, `WallPlaced`, finish gates and towers on it, then `Built = 1`, `Lay`, `Finish`, then `FormPieces`. The other way round its ditch and step run through the gates.
- **Vehicles go through a gate in file,** by a point before and one behind it, with no bug within 22 m: two side by side wedge. Men on a wall's step are in the way of whoever walks along it: a team goes to the gate first, then out (`SceneOut`).
- Sky guns are blind at night but for the ship's mast (`MastSpots`). Bomber bugs raised by a script need their first stones (`Load`) and a place of the Hive (`PlaceOf` 0), or they never drop. Hill bugs reach a manned wall only two or three together, put down some 160 m out.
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

**What a frame may cost**
- **Nothing that runs for each happening may go through `Bodies`:** note the places once a tick (`PlaySound.PlaceOf`, the table in `EffectsPart`). `IWar.War` counts every body once a tick: dear beside `Building` or `Tally`.
- **`Sim.Ground` asked often: `GoreHeights.At`,** which keeps its points, up to 10 s old out of sight. The main thread only.
- **A buffer's changed pieces are cheap up to its `mostRanges`** (`UploadBuffer`, `LiveBuffer`: 32 unless told otherwise, the gaps between go too). Past it every further one looks through all: that was the blood's stutter. Few, large pieces, sent in rising order; lay data out so that what changes together lies together.
- Work spread over frames and begun anew at each step leaves a share for what waits at the end, or that never comes in fast time (`LiquidSeen`).
- **A new buffer or ray mesh in play goes through `GpuContext.Soon`,** never `SubmitAndWait`; what it fills is freed after `FinishSoon`. A model that a war brings later and that isn't in `CrowdPass`, `FxRounds` or `AirPass`: `MeshPass.Ready` in its part's constructor, or its textures load at first sight (0.7 s once).
- A body a man is newly drawn in has its gore file read while loading only if its kind is in `_kinds` when the crowd is made (`CrowdPart.GoreFiles`).
- A lambda that captures a local makes garbage when its method begins, also when that returns early.

**Loading**
- **A hard disk is fastest with one file at a time** (the owner's copy stood on one until v0.3.11, players' may): big files through `AssetFiles.Read`, long ones in `AssetFiles.Turn`. It reads ahead in the order of the last start.
- A pass that needs models' pictures calls `MeshPass.LoadSets` for all of them first; `Resolve` alone loads one set at a time. Materials and sets stay on the card between battles (`GpuContext.Kept`): whoever makes a picture calls `Kept.Clear()` when it stands.
- `AnimClip`s and a `CrowdKind`'s `Rows` are shared between kinds: never write to one. Pixels from `TextureLoad.Decode` may be `PixelRoom`'s: give them back only when nobody reads them.

**Light, smoke, liquid**
- **A surface with roughness under 0.68 shines in full** (`look.light.sheenFrom`). Look at a new texture's own (blue of `*_n.png`): `mud_n` and `ashmud_n` are 0.52. White ground at night: compare a picture with the moon opposite and one with it aside before touching colours. If it goes, it is shine (`farMatte`).
- Far ground is shaded once for 2x2 or 4x4 pixels: in `ground.frag` divide `dFdx` by `shadeRate` for what is measured in pixels, never for the width of an edge. The smoothing can't mend a hard edge inside such a block. `lightingHelper()` stays round the smoke and clouds of `lightingSunGiven`.
- **Change what the smoke march draws** (`volumeShapeDensity`, the noise in `sampleVolume`) **and `clearAhead` and `detailMost` in `volume.comp` must follow,** or smoke goes missing in blocks. Its shaping may only take away.
- The card's liquid cells are `LiquidSeen`'s alone to write. Their order stands twice: `coarseIndex` in the shader, `PlaceOf` in `LiquidSeen`.

**Ground and places**
- **Floors are drawn 12 cm above the rules' ground** on strip and hangar, 16.5 on the link. Anything new drawn at `Sim.Ground` that can lie there must add `StripGround.Over(x, z)`.
- A strip's piece has three drawings (whole, far, in cells within `look.strip.near`): what one gets, all need. Whole and mended pieces' lamps burn low all night (`lampLow`), in full where an aircraft needs them.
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
- Work a thing out once a frame, not inside a loop over pairs (`WarMarks.Apart`). Lines on the ground (`Line`, `Ring`, `DashedRing`, `Fan`) keep their points in `Ui._run`: so should a new shape.
- Aircraft: `AirBook.Of(c).Craft(war)`, once a tick for everybody. Strips and hangars with their words: `StripBook.Of(c)`, every 5 ticks; it also gives hangars only ordered, so ask `Building(number).Built`.
- `IWar.BuildingKinds`, `Makes` and `Recipes` make the whole list anew each time: in anything per frame or aircraft read `c.Sight.Kinds` or `Recipes`.
- Lists kept by tick don't change in a pause, but orders are carried out in one: after an order call the book's `Stale()`, and judge "refused" by ticks passed as well as seconds.

**The picture's clock** (`PlayApp.Even`, `Step`, `On`, `StepAhead`)
- The picture goes on by even steps, not by the loop's own uneven ones. `_dt` is that step; nothing is lost over time, at most 0.1 s is owed. Whoever needs the true length of one frame reads the clock itself.
- **The frame and the step ahead must ask the same sum:** what changes how far a frame goes on belongs in `Step` or `On`, never only in `Advance`. The next tick is asked for by how long this very frame took (`ThisFrame`); one ready too soon is shown at once (`Ahead`).
- **A picture tick may cover several ticks, at 1x too,** after a long frame: ask `c.Live.Due(tick, n)`, never `Tick % n == 0`, and scale what does a fixed amount a call by `c.Span`.
- Bodies may be read only while nothing steps: after `_picture.Draw` the rules are already running.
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
- Every piece of one craft wears its hull's maps (`own.body@<hull>`) and paint. After moving a seat or a gun change the constants in the rules too ("Men carried" in `docs/v0310/30-aircraft-notes.md`).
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

## To watch when the owner plays
Every size, pace and level of v0.3.10 and v0.3.11 is a first number. The owner judges by playing. Delete a line once it is settled.
- **Spectate's fortress:** nobody had seen it when this was written: the opening view, four spotlights' cost, bugs that slip round the ends to the guns (50 to 100 at a time).
- **Pools, stains and far blood after a jump of the camera:** a fault in the new order of cells shows as squares of 32 m in the wrong place.
- **Night:** trodden ground, far shadows, the strip's low lamps.
- **Strip and hangar:** 165 s to load a Sparrow from nothing, eight labourers on 600 m: too slow? If drawing a long strip stutters, lower `interface.json` `airstrip.asks`; a small pause once a second near a jammed strip is `AsidePlace` and `BesidePlace`.
- **Aircraft:** does the Sparrow find its line while the smoke stands? A Billygoat's circle of 60 m; the queue at the ramp, four stretchers in the 60 s the doors stay open.
- **Bugs and minds:** if a Rocket bug misses low aircraft nearer than 240 m too often, change `snuffer.least` or `turn`. Does the computer get a strip up without starving?
- **Asks and comments:** too many or too few? **Sound:** likely weakest are `sparrow_hurt`, `sparrow_fall`, `aamissile_*`, `fire_bomb_near`, `clinker_drop`, `lifter_touch`, `rope_out`, `aabug_grow`, `aabug_idle`.

## Left over, for a later patch
**Speed** (v0.3.11, measured on the owner's PC before the fortress and the even steps were in: 60 a second at 300 m, 53 to 57 at 45 m)
- **Close up on high the card is the limit:** 17.6 ms at 45 m, of it 6.8 the ground ("terrain"), 2.4 the smoke (more when it fills the view), 1.9 each the first pass and the models. High marches four times normal's rays through smoke; half the pixels a frame would about halve that, but changes what "high" is: the owner's call.
- Up to 300 frames a minute still last 25 to 40 ms: the loop waits for the card and the screen by turns. The even steps hide it. Now and then "crowd, placing bodies" takes 25 ms.
- When the processor is the limit the rules still stand in the frame: choosing what to draw reads the Earth. A second copy of what the picture reads would free 5 ms every third frame.
- What flies of blood and pieces costs 1 microsecond each a tick, on one thread. Online a tick ready too soon still waits a frame.
- Loading: the packed smoke is unpacked for every battle (1 to 2 s; `VolumeAsset.TakeBlocks` gives its data away once). The battle waits for the sounds if the disk isn't through. Compiling ahead (ReadyToRun) would take the first minutes' stutters; its package isn't on this PC: ask.
- Trucks, by reading, can stay caught at a wall much as tanks did. Dried blood near by shines by a formula of its own (`gore_stain.frag`). The Billygoat's lamp is a solid white cone (issue 143).

**Men and clips**
- **Every man stands on his toes** (needs its own issue): boots point 26 degrees down and he is about 10 cm too high. `retarget` in `tools/blender/mixamo_clips.py` lines each foot up with Mixamo's bone at rest, which falls 39 degrees where ours falls 13. For `LeftFoot` and `RightFoot` take only the turn about the upright in `A[j]` (tried: flat within 2 degrees). Convert all clips together (upstairs PC), then look at all that was fitted to the tall man: muzzles, eyes, crates, crews, stretchers, seats, `fp_clips.py`.
- No hammer is drawn for pinning planks (`PinPlank`). The flyers' harness is hooked to nothing.
- The ordinary labourer has ragged armholes, a hole in his nape (the soldiers too) and cut-off ears: build `worker.glb` again with today's `suit.py`.

**Strip, hangar**
- "People on the strip" can stay up as the reason when the last Sparrow has left it. Three waits are typed in code (10 s before a stuck aircraft tries again, 8 m past a lane's end, 5 s in `PeopleStay`).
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
- Puddles may show on steep bare slopes: ask the owner. A man healing in the yard who is told alone to walk off keeps healing wherever he goes.
- `README.md` says a 4 GB card is enough: not measured. On a 12 GB card the log says 3.9 GB for models' own pictures alone (small cards load them at half size). BC7 for all pictures is the lasting cure.
- In the constructor of `Ground/WarGround.cs` a `//` swallows the rest of its line: battles without a base have no old paths and litter.

**Docs and tools**
- The full play-through script: six checks fail and it stops at `PlaySmoke.Commands.cs`. Same on v0.3.7.
- About 30 older groups of the settings page (Howitzers, Mortars, Gates, Driving and more) stand under another tab than they name: `oneTab`.
