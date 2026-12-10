# mp-netwar (v0.3 online: the war's traffic, both ends)

Branch `track/mp-netwar`, worktree `E:/Dirtside-data/wt/mp-netwar`, cut from `c05e4d22`. **Status: done.** Builds clean
(`dotnet build Dirtside.sln -c Release`: 0 errors, no warnings in the new files). No tests written or run, the game never run.

## What it does
- **WsPipe** (`Net/WsPipe.cs`): a real ClientWebSocket on its own task, protocol pings (KeepAliveInterval/Timeout), a read always
  waiting, a send queue (`most` caps it), messages over `match.pieceBytes` go as fragments, reconnects at the given waits, stops for good
  on 4000/4005 ("over"), 4001 ("token"), 4002 ("replaced"), 4006 ("refused"), 1000 ("closed"). Unsent messages are dropped on a drop.
- **NetHost** (host): orders through `GiveAs` (with the rate cap and an Answer each), steering through `SteerAs`, questions answered
  through the guest's eyes (`ViewFrom(far)` + side overloads, every argument checked), frames every `ticksPerFrame` ticks: bodies and
  places as differences, happenings, rounds, fog, 33 panel lists (only changed ones), steering, the ground record, ground checks.
  Brotli. A full queue skips ahead. Start, rejoin, Resume, pause (3 each, 60 s), Gone/Back (PersonLeft/PersonBack), rejoin wait, End
  (rules' end, leave, not back, ready timeout, mismatched files), Again, chat.
- **RemoteWar** (guest): every ISim/IWar/ICommanded/IBugWar/ISideWar/IEarthed/IChanging member, from the frames, from questions
  (`AskCache`, last answer kept), or worked out here (fog, link circles, influence, time of day). Jitter buffer (`bufferMs`, two steps
  over `bufferMostMs`, holds when dry), in-between ticks interpolated. Every count, kind and number checked; a bad frame is dropped,
  counted, and a full frame asked for.
- **Ground**: the record goes in order; pages only where the guest watches the whole page (except at a fresh start); a rejoin goes on
  from the record where the guest's last stepped tick left it. Heights only.
- Window places that assumed a BattleSim: Commands (FirstHousehold), PlaySound (incoming shells from rounds), FieldBook (bug book on
  the guest), ProblemReport (`State(ISim, …)` and a guest state), BattleTape (far player's orders aren't "not yours"), WarGround (runs
  on the guest). Records, Saves, DevFeed, DevDraw unchanged (humans' records / host only / dev tools off online).
- docs/ONLINE.md 7.1 and 7.2 written. online.json `match` gained ackSeconds, steerPerSecond, pagesPerMessage, checkPages.

## Contract changes (none to frozen files)
- Ask kinds 15-23 added (`AskMore`, 7.2) for the one-thing panels (Unlocks, Modules, InspectBug, Kit, KitOf, Man, HoldsFire,
  LineWay, RoundsNear). Wire.cs untouched; the server passes Asks unchanged.
- Frame head `full` = 2: full, pages follow. Ack tick -1: "send a full frame". A Ready with whole hash 0 answers a check.
  str 0xFFFF = null; string/int lists are count + 1 (0 = null). Answer `has` is always 0.
- NetHost and RemoteWar share a base class, `MatchLink`. Added: RemoteWar `End`, `Tally`, `FirstHousehold`, `KindSeen`,
  `Look(x, z, wide)`, `AnswerVersion`, `Run`; MatchLink `EndWords`.
- `Dispose` says nothing to the other game (no End): a closed host keeps its war for Resume.

## For mp-warwin and the lead
- Host loop: poll `host.MayStep` **on the stepping thread, between steps, also while paused or waiting** (it sends the pages and the
  first frame then); then `BeforeStep(); tape.Feed(); Step(); tape.Stepped(); AfterStep();`. `host.Frame(now)` on the window thread.
- Guest: `RemoteWar.Make` blocks until the host's first full frame (the crash check must run the host's loop on another thread
  meanwhile). `Frame(now)` and `Look(camX, camZ, viewWidth)` once a frame; `Step()` in StepOnce; Over with no winner: `EndWords`
  says why ("files", "broken", "lost", or ""). A late order refusal: `AnswerVersion` grows (BugHands.Told could be called then).
- **Earth**: the host now steps on its own clock. WarGround paints soil on the window thread; that must not overlap a step (the rules
  and the ground record change the same Earth). Page reads here survive it, the rules may not.
- The guest is always the Bugs (the Humans player hosts), so humans-only hands (ITruckHands, Records) aren't carried for a guest.
