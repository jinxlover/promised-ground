# Notes for whoever works on the next patch

For every agent on every PC. The owner, 12 December 2026: *"always along the way create notes for future patches as you go to make the job of the other developer agents easier"*.

**How to keep it:** when a job teaches you something the next agent would have to find out again, add a short line here **in the same pull request**. Delete what stops being true. What a track built goes in `docs/reports/`, not here. No private details: this repo is public.

## Traps in the rules (`src/Dirtside.Sim`)
- **A body, squad or building slot is reused.** Every array kept beside `_b` by slot must be cleared or carried wherever a slot moves, is freed or is filled again: `NewSquad` and `MergeInto` (`Battle/BattleSim.Detach.cs`), `Fresh039` (`Battle/BattleSim.V039.cs`), `RaiseSquad` (`War/BattleSim.War.cs`), labourers and crews raised, bands topped up. The crash v0.3.9 nearly shipped: a medic split off on his way to a patient left `_medicJob` behind. Use `CareMoves` as the pattern.
- **Many statements stand on one line.** Never put a `//` comment in the middle of one: it swallows the rest. Use `/* */`.
- **For v0.3.10 and later there is one place for that** (`Clears`, `Battle/BattleSim.V0310.cs`): keep your array, implement your track's `...Clears` hook, and every raise, move and free calls it. All bodies are put in a place through `NewId`.
- **Threads:** squads and men think on many threads and write only their own data. Reading a neighbour's fresh stamp there gives different answers on different PCs. Do cross-squad work once a second on one thread (`SelfCareTick`'s phases).
- **A saved field** is saved by itself; mark `[Made("why")]` what is worked out again. Old saves may break, but must be refused cleanly, never crash. `WarSave.Fits` compares named data lists **by position**: a row put in the middle of `war.json` `makes` (or any named list) turns away every older save. Add rows at the end.
- **`SelfCareTick` runs by phases of the second** (tick % 20): look at which are taken before adding one.
- **`Used` is not a head count**: men's places are addressed by it. For "how many it should have", use `HadMen` (`War/BattleSim.War.Kit.cs`).
- **Building and mending orders never reach `GiveSquad`** (`GiveWarBand`, `GiveWar`), so a hook there doesn't see them.
- **Moves the rules give themselves** go through `GiveHands` too. If something must answer only to the person, test `_byHand`.
- **Two way finders, one hand-over:** far off, the war's map (`WayMaps.Next`), which stops leading 64 m from the middle of its goal's 64 m square, up to 109 m from the goal itself; near, `Footing.Way`, which looks about 150 m and knows walls but no rivers. `LongWay` (`War/BattleSim.War.cs`) is the one place that chooses.
- **Walk, Drawn, Surface** (`Battle/Footing.cs`): `Walk` roofs trenches over, `Drawn` is what the eye sees. A height for the picture is measured with `Drawn` at every end, or things float and sink at trenches.

## Traps in the picture and online
- **A man the picture turns from his `Yaw`** (a drawn trolley, `Slot.Swung`, `Crowd/CrowdTrolley.cs`) may only turn back by himself on his feet: think of dead, wounded, hurt, knocked, getting up, crawling, held and carried. A living man whom a bug drags off has `Carrier` -1 in the view.
- **`Pick` (`Play/PlayApp.cs`)** measures to a body's middle, and to its whole body only when nothing else is near.
- **Everything written on the land goes through `Labels`.** Reserve room with `Keep`; say your words with `Say` and an importance. Nothing may overlap (the owner).
- **Work a thing out once a frame**, not inside a loop over pairs (`WarMarks.Apart`).
- **A new order, view field or message** needs `docs/ONLINE.md` first, `Wire.Protocol`, the same number in `server/src/common.ts`, and one bump for the whole update. An order that needs a `Dir` over 3 gets its line in `MostDir` (`War/BattleSim.War.Online.cs`), or the host drops it without a word.
- **One aircraft is in hand at most:** `CraftHand.Of(c).Chosen`, kept by `CommandsCraft.cs`. To take one in hand from a panel set `Want`. `ClearAll` (`Commands.cs`) lets it go; `CraftAlone` at the end of each frame lets it go when anything else was taken, so a panel may go on setting `c.ChosenBuilding`.
- **What has no body has its own gun by hand** (`DirectPart.Air.cs`): its calling lines in `DirectPart` come before everything that asks `_now.Body`, and a press that was about an aircraft returns at once: what follows lets go of everything without a body.
- **Online `Steering()` is the answer to what was done a round trip ago.** `DirectPart.Ask.cs` asks until the host has answered, and after a let-go takes no "yes" until a frame has named nobody. Use it for any new thing taken by hand.
- **Lists kept by tick don't change in a pause, but orders are carried out in one.** After an order call the book's `Stale()` (`AirBook`, `StripBook`), and judge "it was refused" by ticks passed as well as seconds.
- **By hand the picture's fade near the eye is off** (the lens has a far end), and aircraft are drawn from both sides: an eye inside a hull sees its inside. `AirPart.HiddenCraft` leaves the aircraft out and keeps its shadow.
- **An aircraft's `Why` stays with it on the ground** until it flies again: in its bay it is the last flight's reason, not why it waits.
- **Panel lists go 3 times a second** (`match.panelsPerSecond`). What moves every tick needs a section in the frame (`Sec`, `Net/FrameWriter.cs`), as rounds and aircraft have.
- **A round in the picture is a fall, drawn once** (`RoundsPart`, `Effects/FxRounds.cs`): a Serial seen before is skipped, its end is put on the ground each tick (but for Sky), and nothing is drawn before its Left, while the frame drawn is always a tick behind. Anything that steers, sends a new leg or flies into view late (an old Serial) needs its own lines there (`docs/ONLINE.md` 16.3). A new `RoundKind` counts as the ship's until `CopyRounds` names it as the bugs', and is drawn as a Glue bug's pod until `FxRounds.ModelOf` names it.
- **A guest's 28 Groups holds his own groups only:** `CopyGroups` drops the rest when the far side asks (`FarAsking`), so the branch for the other side's groups in `NetHost.cs` never runs. The men are another matter: a new `Where` is shown to the bugs until `ShowBodies` leaves it out.
- **A string in a frame section is made new each time it is read** (`PackR.Str`), 10 times a second. Send a number and keep the words in a list; strings belong in panels, which go only when they change.
- **`CallInfo.Left` shades the whole tile and `_callReady` refuses the whole row.** A wait for one choice inside a row travels another way.
- **`recipes` are set with `Switch` (one for the building); `makes` are queued and repeated with `Make`.** An order's `what` is a place in one list or the other, and whatever asks a price by name (`RecipeIron`) must look in the right one.
- **A call's place on the bar is not its row:** `CopyCallInfos` leaves hidden rows out. Send `CallInfo.Number`.
- **A mark on the land drawn while a panel is open is cut off at that panel's edge** (`Ui._clip`): draw it before the first panel, or after `EndPanel`.
- **What our men say about aircraft is in `Play/CommentAir.cs`,** and it only reads: `CraftView.Doing`, `Why` and `Task`, the calls, the bays, the wrecks, `AskNow`. A new value of those enums, or another meaning of an old one, needs a look there. A craft is its Number
  below nought wherever a man would be his `Born`.
- **A burst's dead name nobody:** a Hit with Other -1 right after the Blast is the burst's, and the Death of that same body after it, all in one step. A Shot or a Bolt between ends it. Forget it at the next step, and look where he died: a man who burns somewhere else is written down the same way.
  Fire kills later, without a Blast. A rocket's Blast has its aircraft's Number below nought in Body; a shell's or a bomb's has only who pointed.
- **A wreck comes to an online guest later than its aircraft goes** (panels 3 times a second, aircraft every frame). Look for the wreck when you need it, not in the moment the aircraft is missing.
- **In the view through an aircraft's gun `c.DirectBody` is -1** and `c.At` is where the commander last looked. The aircraft's own place: `c.Battle.Steering().Craft`, then `CraftHand.Find`.
- **The computer ship's research list is an order, and the next one blocks all after it** (`humanAi.research`, `HumanResearch`). A row taken out of `hidden` is learned from then on: list it only when the computer can use what it opens.
- **Offline only:** the F12 panel. Never send thoughts online.
- **New files the game opens** must be listed in `tools/release_needs.txt`, or the publish script can't notice they are missing. `assets/volumes` is not in git: the share has it.
- **A sergeant's request in the window is `RadioLine.Of(c)`** (read once a frame by the calls, order 48): `Stands`, `Ask`, `Guess`, `Draws` with `At` and `Size` for whatever must stand clear of it. What Send would do is asked with the order itself (`GuessCall` of an `AskSend`, its Number in `Group`, `Dir` 0), and `GuessAsk` (`BattleSim.War.AsksLay.cs`) is the one place that answers: `AskSendOrder` asks it again before anything flies.
- **What is about to be flown is drawn in one place:** `AirPicture` (`CallMarks.Air.cs`), from a `Flight` and the rules' `CallGuess`. The aim and a request both use it.
- **Work with a clock and men who walk to it:** let the clock wait for the men (`WorkGoes` in `BattleSim.War.HangarLoads.cs`), put the walks into the seconds you tell, and give the wait an end. A clock that starts when the work is chosen makes the picture cheat.
- **A look at aircraft without an hour's war:** F12, Cheats, "Airstrip, hangars and aircraft here" (`BattleSim.War.AirfieldCheat.cs`). `StripWhole` lays a strip at once, `PlaneIn` puts a ready aircraft in a bay; a scene that is set up can use both.
- **An aircraft is named by its Number** (1,000,000 and up, never used again), not by its place in the list. A body's Id can be that same number: read `Where` before `Within`, and never put an aircraft where a body's Id belongs.
- **An online guest shows a frame in two ticks.** What is drawn between two ends in a tick (aircraft) must be carried part way in `RemoteWar.One`, as bodies are, or it goes back and jumps.
- **A row of `makes` at our own building needs `card.make.<name>` at once:** `make_icons.py` stops for everybody until it is there. The ship's panel and the Make bar show every make of ours but `Made.Craft`.
- **Who may make things is read from `also`,** not `at`: `HasLine` (`War/BattleSim.War.Muster.cs`) drops a `Make` at a building that no make names in its `also`, without a word.
- **`Panels` in `NetHost.cs` runs to the last panel by name.** A new one is never sent until that end is moved; the same for asks and `AskMore.Last`.

## Traps in the docs
- `docs/design/FACTORY_TABLES.md`, `RESEARCH_TABLES.md`, `data/recipes.json` and `data/research.json` are made by `data/build_recipes.py`, then `data/build_research.py`. Change the script and run both.
- **A new aircraft needs no drawing code** (v0.3.10, `src/Dirtside/Flight`): its pieces, places, axes and ranges come from `assets/models/<craft>.vehicle.json`; what moves a piece is chosen by the name the file gives it (`AirModel.MoveOf`): `arm*`, `fan*`, `flap*`, `brake*`, `door_l/r`, `leg*`, `ramp`, `turret`, `gun`, `clinker`. Any other name stands at its `rest`. Aircraft point along +X, rounds along +Z. The ship's bombing craft is drawn by the same pass from the call alone (`Flight/AirPart.Ship.cs`), and it points along +Z.
- **A thing dropped in a fixed time leaves upward if its landing place is higher than that time allows for** (`RoundPath` joins start, end and time, whatever it takes). Work the time out from the drop, once, in the rules, and tell it to the picture: `RunLevel`, `CallNow.Fall`.
- **A far level tears where thin plates lie on the skin.** In `air_kit.py` tag what is bolted on `near` and the skin under it `skin` (`ak.tag`): the far level then leaves the plates out and the skin is kept whole. `char` in the painter's `how` lets soot hide rust and heat colours.
- Reason lines in `GAME_BIBLE.md` section 8 for v0.3.10: 8.55 aircraft, 8.56 Rocket bug, 8.57 strip and hangar, 8.58 the list of every model. The next free one is 8.59.

- **A new `Act`** needs three places: the end of `enum Act` (`View.cs`; a body file that names an act the enum lacks refuses to load), its chain in `CrowdKind.cs` for kinds without a clip, and `StowedFor` in `CrowdPart.cs` if his hands are busy.
- **A clip Mixamo has no move for:** put it on a Mixamo stance with keys (`grips`, `hips`, `bend`, `feet`: the comment over `keyed_moves` in `tools/blender/mixamo_clips.py`). A fist is put on a place in metres, so it meets the model's handle: ask for the handle's height first. `mixamo_clips.py acts` now measures the paces on the clips themselves, so it is safe on any PC.
- **A new dress for our men** is a job in `tools/blender/humans/suit.py` (`suit_crew.py` is the smallest example), painted by `build_soldiers.py --models NAME`; then `build_crew.py` for the body file. Look at him in his clips, not at rest: coats and belts come apart there. A patch on cloth is cut out of the cloth itself (`sewn`), or the cloth shows through it when he bends. **Look from behind too, and at the middle level.** Hang a thing by the weights of the cloth right under it (`suit_crew.on_cloth`), never wholly on one bone beside a joint, and cut away what it hides. Two sheets close together, thinned each for itself, cross: thin them as one (`build_soldiers.sewn_flat`) or by rows and columns (`fewer`, `fewer_pad`).
- **`worker_hangar.body.json` must list the labourer's clips in the same order:** he changes from one body to the other in the middle of a clip. Run `build_crew.py` after any change to `worker.body.json`; if you forget, the log says so and he keeps his own clothes.
- **A man who is no body of the rules** (an aircraft's crew) is drawn with `CrowdPart.Current.Aboard` (`Crowd/CrowdCrews.cs`), each frame.
- **A looped clip starts at a random point for each man** (`CrowdPart.cs`, `Hash(s.Born, 5)`), so `ActTime` says nothing about where his hands are. A one-off clip follows `ActTime`. A looped act that a sound, spark or crank must keep time with is named beside that line (`TurnWinch`, `PinPlank`).
- **See a clip before you trust its numbers:** `tools/mixamo/clip_strips.py` with `side still fixed=0-20` shows a foot that slides; `props=FILE.json` draws the bar or rack his hands should meet. The converter's `sole_cm` measures the slide on the boot itself.

## How to check without breaking the owner's rules
- Build: `dotnet build Dirtside.sln -c Release`. On v0.3.9 a full build gives 18 old warnings. A part build shows fewer.
- **One crash check per update**, rules only, after every track is in, 3 minutes at most, then deleted. Set the scenes up directly (fields of men, squads, buildings) and log which really happened: twice a check passed while half its scenes had never come up. Break it on purpose once.
- **Running the game needs the owner's yes for that build.** With it: `python tools/run.py --gpu --max 5 -- <exe> --play-smoke OUTFOLDER --script FILE`. Units move between two script lines: `click Pause` before pointing at one. `words` prints every word on the window.
- **A whole-release review before every release**, one reviewer per area and a second one who tries to refute each finding. It found a crash in ordinary play that fourteen clean reviews had passed.
- **Are the numbers' settings lines right?** `BattleNumbers.Own(0, 0).Faults` names every number without one or outside its range. On v0.3.10's start it names 266 old ones: compare, don't read. `Dirtside.Tool save --faults` does the same for what a save would miss (1 old one).
- Edits by script: some files have Windows line endings. Check that a replacement really matched.

## Men carried by something
- `Squad.Carried` is true on a truck and in an aircraft. Use it, not `Truck >= 0`, when you mean "this squad is on foot and may be given something to do".
- `Body.Riding` does not mean there is a truck: in an aircraft (`Where` 7) `Carrier` is -1. Look at `Where` before you look up `Carrier`.
- `Footing.Walk` and `Top` make a ground page wherever they are asked. For a height far away or far ahead ask `Footing.Drawn`.

## Woods
- Trees are never kept: they come from the seed each time (`PlanetLand.Trees`). What is burnt is a square of 64 m (`WoodBurnt`); whoever asks about trees must ask that too (`TreesHide` does).
- Only the 64 m squares of `WayMaps` know of woods; the 8 m ones never did. So a wood changes which way is chosen, never how fast anybody walks.

## The Rocket bug
- Its missiles are not in the list of falls: `Effects/FxRounds.Darts.cs` keeps them by the places they passed. `Effects/FxSmokeTrails.cs` draws any thin smoke ribbon from such a list: use it for aircraft too.
- The build doesn't compile shaders. `ShaderLoader.CompileAll(folder, null, true)` does, with no graphics card: run it after touching one.
- Its decisions are made on one thread (`StepSnuffer`, from `StepDarts`); its own tick (`SnufferTick`, many threads) only does what `_snuff` says. A new thought of its own goes in the first.
- An aircraft that flies somewhere steers by `Around` (`BattleSim.War.CraftDodge.cs`), or it flies through the known rings. What falls keeps where it left in `Flying.FromX` and when in `Left`: `RoundPath.At` gives where it is now.
- `BodyView.Legs` and `Rockets` mean something else by kind: a Sower's legs and rack, a Rocket bug's stem and darts. Look at the kind first.
- A new nest kind has six places: `NestMakeName`, `RaiseHouse`, the two clamps in `BugHand.cs`, the one in `CopyNestQueue`, `BugPanels.cs`. Its make needs a row in the names block near the top of `settings.json`.

## Sound
- **One of our aircraft is heard from `IWar.CopyCraft` alone** (`Play/PlayAirSound.cs`): what begins or ends is read from how its view changed since the last tick. A new `CraftDoing` needs its place in `Flying` and `Runs` there, or its engine stops.
- **A recording that must go along with something** is sent with `Ride` (`ISoundOut`), told each tick where it is and stopped when that is gone. A pass is sent seconds ahead; never move a plain `Add`.
- **The steady sounds are kept in a `LoopSet`** by a key and a sound. A key that moves from one thing to another drags the sound across the sky: use the thing's own number.
- **One happening a round is not one sound a round.** A recording of a gun, a crackle or a fire is a whole burst or line: rest it (`Round`, `CrackleHeard`, `AddFire`).
- A new munition (`What` of a Shot or a Blast) is silent, or a grenade, until `PlaySound.cs` names it. An aircraft's Shot and rocket Blast carry its Number below nought as Body.
- Small sounds stop at 4x and from far out. A cue's time is battle time, a recording runs in real time: a rest in battle seconds is multiplied by the game's speed.
- A pass keeps the level of the place it was made for. Anything that moves the view far must go through the camera, so `Looks` sees the jump.
- **An engine heard only from afar** keeps its far take in the far place (`NearEnd` 0). As a near take it goes through the distance filter and is dulled twice.
- **Whether a line or plate is on the screen** only its drawing knows: `RadioLine.Shown`. The request alone says nothing of the big map, the hidden interface or the menu.
- What a side may hear of a thing it doesn't watch is settled in `BattleSim.Hides`, once for sound, picture and online guest. A happening with no body of either side (-1, -1) needs a line of its own there.
- The sound object outlives a war: what it keeps of one is emptied in `Hearing.StopAll`, and it never holds on to the battle itself (`_heardSim` is weak).
- `--audio-mix` needs `assets/volumes` beside the assets, and plays the old film scene: none of the live game's hooks.

## Two PCs
- Main's history was rewritten on 11 December 2026. Never push or merge a branch made before that; take single commits across instead.
- The basement PC: 6 GB graphics card, little room on C:, plenty on E:. The upstairs PC: 12 GB card, releases.

## Left over, for a later patch
- **Every man stands on his toes** (needs its own issue). `retarget` in `tools/blender/mixamo_clips.py` lines each foot up with Mixamo's bone at rest, which falls 39 degrees from ankle to toe where ours falls 13: so every boot points 26 degrees down and every man is about 10 cm too high. The way: for `LeftFoot` and `RightFoot` take only the turn about the upright in `A[j]`, not the tilt (tried on four clips without keeping them: soles flat within 2 degrees, and the walk's toe slide went from 11.5 to 2.2 cm; `idle` then fails the loop check by a hair); extract every Mixamo file named in `clips.json` (`mixamo_clips.py extract`, upstairs PC) and convert all clips together, never a few. Then look at everything that was fitted to the tall man: muzzle and eye heights, crates, guns' crews, stretchers, seats, the first person's clips (`fp_clips.py`), and the keys of `rope_out` and `rope_land`, whose boots are flat already.
- A nest asleep inside a new building's block walks out only when it wakes; men standing exactly on a new wall piece are not moved.
- Men closer together than about 1.1 m have rings that cross.
- A man healing in the yard who is told alone to walk off keeps healing wherever he goes.
- Wide views still cost the card 0.35 to 0.5 ms more for the ground than v0.3.7 did.
- Hillside puddles may show on steep bare slopes: the owner hasn't said whether they mind.
- Old fault in the full play-through script: six checks fail and it stops at `PlaySmoke.Commands.cs`. Same on v0.3.7.
- Floors drawn above the rules' ground (airstrip, hangar: 12 cm) are in `Ground/StripGround.cs`: whatever is stood on the ground by `Sim.Ground` in the picture must add `Lift`.
