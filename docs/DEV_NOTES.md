# Notes for whoever works on the next patch

For every agent on every PC. The owner, 12 December 2026: *"always along the way create notes for future patches as you go to make the job of the other developer agents easier"*.

**How to keep it:** when a job teaches you something the next agent would have to find out again, add a short line here **in the same pull request**. Delete what stops being true. What a track built goes in `docs/reports/`, not here. No private details: this repo is public.

## Traps in the rules (`src/Dirtside.Sim`)
- **A body, squad or building slot is reused.** Every array kept beside `_b` by slot must be cleared or carried wherever a slot moves, is freed or is filled again: `NewSquad` and `MergeInto` (`Battle/BattleSim.Detach.cs`), `Fresh039` (`Battle/BattleSim.V039.cs`), `RaiseSquad` (`War/BattleSim.War.cs`), labourers and crews raised, bands topped up. The crash v0.3.9 nearly shipped: a medic split off on his way to a patient left `_medicJob` behind. Use `CareMoves` as the pattern.
- **Many statements stand on one line.** Never put a `//` comment in the middle of one: it swallows the rest. Use `/* */`.
- **Threads:** squads and men think on many threads and write only their own data. Reading a neighbour's fresh stamp there gives different answers on different PCs. Do cross-squad work once a second on one thread (`SelfCareTick`'s phases).
- **A saved field** is saved by itself; mark `[Made("why")]` what is worked out again. Old saves may break, but must be refused cleanly, never crash. `WarSave.Fits` compares named data lists **by position**: a row put in the middle of `war.json` `makes` (or any named list) turns away every older save. Add rows at the end.
- **`SelfCareTick` runs by phases of the second** (tick % 20): look at which are taken before adding one.
- **`Used` is not a head count**: men's places are addressed by it. For "how many it should have", use `HadMen` (`War/BattleSim.War.Kit.cs`).
- **Building and mending orders never reach `GiveSquad`** (`GiveWarBand`, `GiveWar`), so a hook there doesn't see them.
- **Moves the rules give themselves** go through `GiveHands` too. If something must answer only to the person, test `_byHand`.
- **Walk, Drawn, Surface** (`Battle/Footing.cs`): `Walk` roofs trenches over, `Drawn` is what the eye sees. A height for the picture is measured with `Drawn` at every end, or things float and sink at trenches.

## Traps in the picture and online
- **`Pick` (`Play/PlayApp.cs`)** measures to a body's middle, and to its whole body only when nothing else is near.
- **Everything written on the land goes through `Labels`.** Reserve room with `Keep`; say your words with `Say` and an importance. Nothing may overlap (the owner).
- **Work a thing out once a frame**, not inside a loop over pairs (`WarMarks.Apart`).
- **A new order, view field or message** needs `docs/ONLINE.md` first, `Wire.Protocol`, the same number in `server/src/common.ts`, and one bump for the whole update. `War/BattleSim.War.Online.cs` drops an order whose `Dir` is over 3: widen it with the order.
- **A round in the picture is a fall, drawn once** (`RoundsPart`, `Effects/FxRounds.cs`): a Serial seen before is skipped, its end is put on the ground each tick (but for Sky), and nothing is drawn before its Left, while the frame drawn is always a tick behind. Anything that steers or sends a new leg needs its own lines there (`docs/ONLINE.md` 16.7). A new `RoundKind` counts as the ship's until `CopyRounds` names it as the bugs'.
- **28 Groups sends a bug player every squad whose place he watches.** Hiding the men (a new `Where`) doesn't hide their squad: `NetHost.cs`, `Panel.Groups`, needs its own test.
- **`CallInfo.Left` shades the whole tile and `_callReady` refuses the whole row.** A wait for one choice inside a row travels another way.
- **`recipes` are set with `Switch` (one for the building); `makes` are queued and repeated with `Make`.** An order's `what` is a place in one list or the other.
- **Offline only:** the F12 panel. Never send thoughts online.
- **New files the game opens** must be listed in `tools/release_needs.txt`, or the publish script can't notice they are missing. `assets/volumes` is not in git: the share has it.

- **Online, an aircraft is named by a number that is never used again,** not by its place in the list: a late order must not reach the next aircraft in that place (`docs/ONLINE.md` 16.1).
- **The highest `Dir` of an order depends on its kind** (16.2). A new order that needs more than 3 is dropped without a word until it is named there.

## Traps in the docs
- `docs/design/FACTORY_TABLES.md`, `RESEARCH_TABLES.md`, `data/recipes.json` and `data/research.json` are made by `data/build_recipes.py`, then `data/build_research.py`. Change the script and run both.
- Reason lines in `GAME_BIBLE.md` section 8 for v0.3.10: 8.55 aircraft, 8.56 Rocket bug, 8.57 strip and hangar, 8.58 the list of every model. The next free one is 8.59.

## How to check without breaking the owner's rules
- Build: `dotnet build Dirtside.sln -c Release`. On v0.3.9 a full build gives 18 old warnings. A part build shows fewer.
- **One crash check per update**, rules only, after every track is in, 3 minutes at most, then deleted. Set the scenes up directly (fields of men, squads, buildings) and log which really happened: twice a check passed while half its scenes had never come up. Break it on purpose once.
- **Running the game needs the owner's yes for that build.** With it: `python tools/run.py --gpu --max 5 -- <exe> --play-smoke OUTFOLDER --script FILE`. Units move between two script lines: `click Pause` before pointing at one. `words` prints every word on the window.
- **A whole-release review before every release**, one reviewer per area and a second one who tries to refute each finding. It found a crash in ordinary play that fourteen clean reviews had passed.
- Edits by script: some files have Windows line endings. Check that a replacement really matched.

## Two PCs
- Main's history was rewritten on 11 December 2026. Never push or merge a branch made before that; take single commits across instead.
- The basement PC: 6 GB graphics card, little room on C:, plenty on E:. The upstairs PC: 12 GB card, releases.

## Left over, for a later patch
- A nest asleep inside a new building's block walks out only when it wakes; men standing exactly on a new wall piece are not moved.
- Men closer together than about 1.1 m have rings that cross.
- A man healing in the yard who is told alone to walk off keeps healing wherever he goes.
- Wide views still cost the card 0.35 to 0.5 ms more for the ground than v0.3.7 did.
- Hillside puddles may show on steep bare slopes: the owner hasn't said whether they mind.
- Old fault in the full play-through script: six checks fail and it stops at `PlaySmoke.Commands.cs`. Same on v0.3.7.
