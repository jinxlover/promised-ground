# v0.3 contract (Wave 0): report

Online war, Wave 0, on `main-dirtside` in the main checkout. Plan: `E:/Dirtside-data/mp-prep/00-plan.md` section 4. Owner's go
9 December 2026: every R answer of plan section 10 is decided. What Wave 1 builds against: `E:/Dirtside-data/mp-prep/contract.md`.

## Status
- [x] docs/ONLINE.md: routes, every lobby message, every match frame with its bytes, limits, why words, close codes, tokens, flows
- [x] data/online.json: every number; server address placeholder `https://promised-ground-online.REPLACE.workers.dev` (lead replaces after deploy)
- [x] Net/Wire.cs, Net/IPipe.cs (+ LoopPipe, real), Net/OnlineData.cs (built-in fallback), Net/OnlineWar.cs (OnlineStart, IMatchLink)
- [x] stubs: Net/WsPipe.cs, Net/NetHost.cs, Net/RemoteWar.cs (mp-netwar fills)
- [x] rules stubs: WarSetup.Far and Seat, PlayedByPerson, GiveAs, SteerAs, SteeringOf, ShowFor into SideShown (hooked in Step), GroundBook,
      GroundOps.Replay, the side asks, ViewFrom, PersonLeft/Back, GroundOf, Earth page heights
- [x] PlaySetup.Online, PlayApp.BeginOnline and Link, PlayMenu.Page.Online and OpenLobby, three IUi additions with defaults
- [x] release lists (publish_itch.py DATA, release_needs.txt), .gitignore server/node_modules/ and server/.wrangler/
- [x] build: `dotnet build Dirtside.sln -c Release`, 0 errors, no new warnings
- [x] E:/Dirtside-data/mp-prep/contract.md

## Joint-file lines
- View.cs: unchanged.
- WarView.cs: `WarSetup.Far` (Side, default Nobody, saved with the war) and `WarSetup.Seat(Side)`.
- SideView.cs: `ISideWar.PlayedByPerson(Side)` (default: side == PlayerSide).
- Battle/BattleSim.cs Step: `ShowFor(Online.Far, FarShown)` right after Show, only while `Online` is set.
- Earth/Earth.cs: made `partial` (Earth.Online.cs).

## Behaviour
Nothing calls the new code outside an online war, and no online war can start yet (BeginOnline is a stub), so a war against the
computer, as humans or as bugs, is exactly v0.2.1's. Saves gain one field (`WarSetup.Far`); old saves may break (no save
compatibility yet, by the owner's rule).

## Changes from the plan
In contract.md section 5: the token as a header; Again and Matched frames; extra lobby messages; lobby handles instead of private ids;
data-hash mismatches handled at pairing; typed side asks plus ViewFrom; IOnlineSeat holds only Far; order rate limited by NetHost.
