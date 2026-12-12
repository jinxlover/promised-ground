# v0.3.9 plan: contract (wave 0)

**Read `docs/v039-contract.md` first. The owner's answers A-H win over this plan where they differ; changes made for them are marked "(owner A-H)".**

The lead's first code pull request, after the docs PR (T19) is merged and after v0.3.8 is on main. It puts in every shared line once, so the five tracks build side by side. **Nothing is filled: every hook is an empty partial method, every new field is read by nobody, the game plays exactly as v0.3.8.** Pattern: v0.3.5's contract (`docs/reports/v035-contract.md`, hooks in `src/Dirtside.Sim/Battle/BattleSim.V035.cs`). Paths under `src/Dirtside.Sim/` unless said. Re-check each line number on the main v0.3.8 leaves.

Branch `basement/v039-contract` from `origin/main`. Report `docs/reports/v039-contract.md` (one screen), written first and kept current. Commit message lines end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## 1. State fields (`Battle/State.cs`)
Append to `Squad` (after the v0.3.2 block, before the constructor, `Battle/State.cs:215-222`) one block per owner, commented `// ---- v0.3.9 (contract). Each owned by the track named.`:
- chain: `public bool Split, Routed; public byte RoutLeg; public int RoutTo = -1; public float RoutX, RoutZ;` and `[Made("v0.3.9: worked out each second")] public int Chief = -1;`
  - Split: the player split it off (K, Ctrl+number); it never joins a group by itself until J. Routed: it routed and has had no sergeant since. RoutLeg: 0 none, 1 running to the yard, 2 healing, 3 reserve. RoutTo: the hospital's Number, -1 the ship. RoutX/Z: the yard. Chief: the body whose presence steadies the men (own sergeant, else the group's nearest).
- orders: `public int HurtAt = -100000; public byte LineState; public bool HasLast; public Dirtside.Sim.Order LastOrder;`
  - HurtAt: tick a man of it was last hurt by a bug. LineState: 0 none, 1 fell back by itself, 2 waiting near a lost spot, 3 going back. HasLast/LastOrder: the person's last order it carries out (the struct `Squad.Queue` uses, `Battle/State.cs:182`).
- posts: `public bool Manning; public float ManX, ManZ; public int ManPost = -1;`
  - Manning: it went to man a defence by itself; ManX/Z: where it stood; ManPost: the Gun nest post it works (-1 none).
- Reset all of them (to the defaults above) wherever a slot is raised or reused: `RaiseSquad` (`War/BattleSim.War.cs:187`) and `NewSquad`'s reset lines (`Battle/BattleSim.Detach.cs:85-88`). `NewSquad` does **not** set Split: that is chain's line (in `Muster`, `Battle/BattleSim.Detach.cs:75`, which only `DetachOrder` calls, :62; critic: :75 is Muster, not Detach).

Append to `Body` (`Battle/State.cs:53`): `public bool Acting;` (chain: he leads as a stand-in; copied with him by `b = _b[src]`, `Battle/BattleSim.Detach.cs:92,140`).

Append to `Battery` (`Battle/State.cs:298-308`): `public bool Kept;` (upkeep: the player told it Hold or Hold fire; it starts nothing by itself).

`War/HiveState.cs` `HiveMind` (beside `Held`, :192-194): `public Dirtside.Sim.Order[] HeldOrder = []; public int[] AnsweredAt = [];` sized with `Held` in SizeMind, `AnsweredAt` filled with -100000 (hive: the person's last order to a nest; when it last answered a sting).

## 2. Data rows (first numbers; never tuned)
- `data/battle/tactics.json`, three new sections after `selfCare`:
  - `"chain": { "_": "v0.3.9: the chain of command (the owner's Q3, Q8-Q10)", "mergeReach": 150, "routShare": 0.3, "routReach": 250, "steadyNerve": 0.5, "actingSteady": 0.5, "yard": 30 }`
  - `"intent": { "_": "v0.3.9: orders as intent (Q4, Q12, Q13)", "behind": 5, "lane": 20, "clearFor": 3, "calm": 10, "quietRange": 12, "lostBugs": 3, "lostReach": 40, "waitShort": 60, "beside": 30 }` (critic: `provokedNear` 8 dropped; a bug within `quietRange` is both the range they answer at and "attacked", so one number, not two that disagree)
  - `"manning": { "_": "v0.3.9: manning defences and seen bugs (Q14, Q6)", "near": 120, "reach": 40, "wallGap": 15, "back": 30, "seenLeash": 110, "seenPer": 1.5, "seenCrowd": 30 }` (critic: `seenCrowd` was a hard 30 m in posts' T13 crowd test; numbers live in data)
- `data/battle/weapons.json` `commands` (:17-20): `"forcePixels": 12`.
- `data/battle/war.json` `repairDepot` (:193-194): `"calm": 80, "callReach": 600`; `supply` (:145): `"crateFrom": 600`.
- `data/battle/hive.json` `bugPlayer` (:50): `"answerCalm": 15`.

## 3. Records (`Battle/BattleData.cs` and the record files)
- New records, each in its track's new file (as `SergeantData` lives in `War/BattleSim.War.Sergeant.cs:14`), with defaults equal to the numbers above:
  - `War/BattleSim.War.Chain.cs`: `public sealed record ChainData(float MergeReach = 150, float RoutShare = 0.3f, float RoutReach = 250, float SteadyNerve = 0.5f, float ActingSteady = 0.5f, float Yard = 30);`.
  - `War/BattleSim.War.Intent.cs`: `IntentData(Behind, Lane, ClearFor, Calm, QuietRange, LostBugs, LostReach, WaitShort, Beside)` (critic: no ProvokedNear).
  - `War/BattleSim.War.Man.cs`: `ManningData(Near, Reach, WallGap, Back, SeenLeash, SeenPer, SeenCrowd)` (critic: SeenCrowd = 30).
  - Load in `BattleData.cs` beside :106: `Chain = Or<ChainData>(t, "tactics.json", "chain"), Intent = Or<IntentData>(t, "tactics.json", "intent"), Manning = Or<ManningData>(t, "tactics.json", "manning")`, and the properties on `BattleData`. Don't name a new record `CommandData`: that name exists (`BattleData.cs:26`).
- Add with defaults at the end: `CommandData.ForcePixels = 12` (critic: the record is `CommandData`, `Battle/BattleData.cs:26-28`, where `ForceWindow` is declared; there is no `CommandsData`; read at `src/Dirtside/Play/CommandsOrders.cs:227`); `RepairDepotData` (`War/Build5Data.cs:35`) `Calm = 80, CallReach = 600`; `SupplyData` (`War/WarData.cs:43`) `CrateFrom = 600`; `BugPlayerData` (`War/V021BugData.cs:17`) `AnswerCalm = 15`.

## 4. Settings lines (`data/battle/settings.json`)
New group lines at the end of the list, one owner each, every number with a name in plain words and a range. 27 numbers (owner H added `beside`). v0.3.8 also adds lines to this file (`upstairs/v038-*` branches change `data/battle/settings.json`), so append after whatever v0.3.8 left:
- `{"tab": "Soldiers", "group": "Chain of command", "at": "tactics.chain", "track": "v039-chain", ...}`: mergeReach "A squad without a sergeant joins one within (m)" [0, 1000]; routShare "Routed when its sergeant is dead and this share of men or fewer is left" [0, 1] %; routReach "Routed men run to a steady sergeant within (m)" [0, 2000]; steadyNerve "A steady squad keeps more than this share of its nerve" [0, 1] %; actingSteady "How much an acting sergeant steadies his men" [0, 1] %; yard "Routed men have reached the hospital within (m)" [5, 200].
- `{"tab": "How they behave", "group": "Orders as intent", "at": "tactics.intent", "track": "v039-orders", ...}`: behind "A plain move fights bugs from this far behind its front (m)" [0, 50]; lane "A plain move fights bugs this far either side of its way (m)" [0, 100]; clearFor "Seconds clear before a plain move runs on" [0, 30]; calm "Seconds of calm before Hold fire goes quiet again" [0, 120]; quietRange "Under Hold fire a bug within this counts as an attack (m)" [0, 60] (critic: provokedNear removed); lostBugs "A spot counts as lost with this many bugs on it" [1, 50] step 1; lostReach "Bugs this near a spot hold it (m)" [5, 300]; waitShort "A squad waits this far short of a lost spot (m)" [0, 300]; beside "Hold fire also answers for a squad attacked within (m)" [0, 100] (owner H).
- `{"tab": "Soldiers", "group": "Manning defences", "at": "tactics.manning", "track": "v039-posts", ...}`: near "Idle squads man a defence when a bug is within (m)" [0, 400]; reach "They man an empty defence within (m)" [0, 200]; wallGap "Room between squads on one wall (m)" [0, 100]; back "Seconds of calm before they walk back" [0, 300]; seenLeash "Squads go for seen bugs at most this far from their spot (m)" [0, 400]; seenPer "Not into more than this many bugs for each man" [0, 10]; seenCrowd "Bugs this close together count as one crowd (m)" [5, 100] (critic).
- `{"tab": "How they behave", "group": "Soldiers under your command", "at": "weapons.commands", "track": "v039-orders", ...}`: forcePixels "A double right-click must land within (pixels)" [0, 100] step 1.
- `{"tab": "War", "group": "Repair depot (v0.3.9)", "at": "war.repairDepot", "track": "v039-upkeep", ...}`: calm "Damaged vehicles go only with no bug within (m)" [0, 500]; callReach "Damaged vehicles drive to a depot within (m)" [0, 5000]. Reword the existing `driveBelow` (`data/battle/settings.json:696`) to "Damaged vehicles drive there below".
- `{"tab": "War", "group": "Squads fetch crates", "at": "war.supply", "track": "v039-upkeep", ...}`: crateFrom "A squad fetches a crate from a depot within (m)" [0, 5000].
- `{"tab": "The Hive", "group": "When a person plays it (v0.3.9)", "at": "hive.bugPlayer", "track": "v039-hive", ...}`: answerCalm "Seconds without a sting before a nest goes back to your order" [0, 120].

## 5. Hooks (`Battle/BattleSim.V039.cs`, new; empty partial methods, documented like `Battle/BattleSim.V035.cs:40-70`)
| Hook | Owner | Called from (the contract adds the call) |
|---|---|---|
| `partial void StepChain();` | chain | `Battle/BattleSim.SelfCare.cs:52`, the `% 20 == 10` block: `Rallies(); Remnants(); StepChain(); CratesAgain();` (not `Chain()`: names exist at `Battle/BattleSim.Squads.cs:274` Command and `War/BattleSim.War.Research.cs:49` Chain) |
| `partial void ChainTold(Squad q, in Told o);` | chain | GiveSquad (`Battle/BattleSim.Orders.cs:47`), right after `SquadTold(q, o)`: `if (_w is not null && _byHand) { ChainTold(q, o); IntentTold(q, o); }` |
| `partial void ChainWord(Squad q, ref string? word);` | chain | `Doing(Squad)` (`Battle/BattleSim.Orders.cs:171`), right after FireHereWord, before "Running (forced)": `if (_w is not null) { string? w = null; ChainWord(q, ref w); if (w is null) IntentWord(q, ref w); if (w is not null) return w; }`. BandInfo uses Doing(head) (`Battle/BattleSim.Bands.cs:181`), so bands get it too |
| `partial void SquadIntent(Squad q);` | orders | ThinkSquad (`Battle/BattleSim.Squads.cs:17`), after `Lives(q)`: `if (_w is not null) SquadIntent(q);` (its own thread, every 5 ticks, before Assign) |
| `partial void IntentTold(Squad q, in Told o);` | orders | as ChainTold |
| `partial void IntentWord(Squad q, ref string? word);` | orders | as ChainWord |
| `partial void FellBackAlone(Squad q);` | orders | FallBackNow's person branch (`Battle/BattleSim.SelfCare.cs:280-282`), after the order is given (band: once, with the head); GasOut (`War/BattleSim.War.Garrison.cs:298`; the `Send(q, Order.FallBack, ...)` is at :303, critic) after `Send(...)` |
| `partial void BackToLine();` | orders | SelfCareTick (`Battle/BattleSim.SelfCare.cs:52`): `if (_tick % ISimView.TicksPerSecond == 15 && _w is not null) BackToLine();` |
| `partial void MenMerged(Squad from, Squad into);` | orders | Remnants (`Battle/BattleSim.Detach.cs:128`), after `MergeInto(...)` |
| `partial void ManTick();` | posts | SelfCareTick: `if (_tick % ISimView.TicksPerSecond == 12 && _w is not null) ManTick();` (before DefendTick at 13) |
| `partial void MountAt(Squad q, in Told o, ref bool took);` | posts | GiveHands (`Battle/BattleSim.Hands.cs:29`), first line for `o.Kind is OrderKind.Move or OrderKind.Attack` when `_w is not null && !o.Then && (_byHand || q.LineState == 3)`: `var took = false; MountAt(q, o, ref took); if (took) return true;` (critic: the rules' own moves through GiveHands, chain's joins and routs, `Medics.cs:122`, base defence, must never mount a nest by accident; only the person's right-click, or orders' back-to-the-line re-give of it, which sets `LineState = 3` before re-giving) |
| `partial void ManWork(int i, ref Body b, Squad q, FxList fx, ref bool took);` | posts | `Man()` in `Battle/BattleSim.Men.cs`, right after the `Role.Crew` line (:44), before `Look`: `if (_w is not null && q.ManPost >= 0) { var took = false; ManWork(i, ref b, q, fx, ref took); if (took) return; }` (his own thread; after Base, broken men and close fights, so he still runs, ducks and knifes) |

Also:
- `private bool _byHand;` (in V039.cs). `Give` (`Battle/BattleSim.Orders.cs:14`): `_byHand = true; try { GiveAny(order); } finally { _byHand = false; }` on the humans' branch. `GiveAs` far-person humans branch (`War/BattleSim.War.Online.cs:73`): the same around `GiveAny(order)`.
- `MayDefend` (`War/BattleSim.War.Defend.cs:69`): `HoldsFire(q)` becomes `q.HoldFire`. Same behaviour today, since `q.Suspended` is never set true; it stops orders' T09 from sending a provoked squad hunting intruders.
- Empty track files with their record and a header comment naming the owner: `War/BattleSim.War.Chain.cs`, `War/BattleSim.War.Intent.cs`, `War/BattleSim.War.Man.cs`.

## 6. Not in the contract
No new `OrderKind`, `Choice`, `Why`, view field, `GroupInfo` field or icon. `View.cs`, `WarView.cs`, `SideView.cs` untouched (no report line needed). `Wire.Protocol` stays 7 (`src/Dirtside/Net/Wire.cs:15`); the data hash changes with the data by itself.

## 7. Done when
- Release build: 0 errors, no new warnings in contract lines.
- A static data check (as v0.3.5's): every new number has a settings line and sits inside its range. Not a test file; a one-off look.
- No tests run, the game not run. The pull request says "plays as v0.3.8" and lists the hooks.
- `docs/reports/v039-contract.md` written; tracks branch from main after it merges.

## Per-tick cost
None: empty hooks, one bool around orders, resets only when a slot is raised.
