# v021-bugsim: the bug player's rules (v0.2.1)

Branch `track/v021-bugsim`, worktree `E:/Dirtside-data/wt/v021-bugsim`. Brief: `E:/Dirtside-data/v021-prep/track-v021-bugsim.md`.
Status: **done, builds** (`dotnet build Dirtside.sln -c Release`). No tests written, the game never run (the testing rule).

## What it does (only in a war played as the bugs; a human war is unchanged)
- **Order door:** `Give` -> `BugGive` in a bug war; the old body is `GiveAny`, which the rules' own callers use (Squads.cs:198, TruckOrders.cs:63, Spectate.cs:44).
- **Bug orders:** Move, Attack, Hold/Stop (Stop = Hold), Back, Auto (back to the swarm), Psybug, Found, Dig, Build, Remove, Make, Unmake, Learn. Everything else is refused silently.
- **Psybug rule:** a nest with a Psybug with it takes orders anywhere; without, refused (`reach`) if its middle or the order's point is out of range (the Hive's link, any standing psy tower). Wild: `wild`.
- **Psybugs:** bug-war nests are born with `nestPsybugs` (0) and `psybugsMost` (6) empty places (not the Hive's guards: they are never the person's and are raised whole). A Psybug order pays, grows one at the nearest place, and it walks (errand Join) until within `joinReach` of its nest.
- **Held nests:** every order but Auto holds and wakes the nest; the sting answer, the watcher's run and going home when the place is lost leave it alone. Auto, a re-raised slot, death and going wild clear it. Auto wakes nothing and is never refused for range (the swarm takes the nest back).
- **Raising nests:** Make queues at the Hive or a colony burrow (shell, or mixed; a fire nest needs flame); raised the first second it can be, no seat. A colony raises only with burrow and tower standing.
- **Founding:** a found field, free, 600 m from other places; the party walks; on arrival burrow and psy tower rise at once, paid together.
- **Growing:** dig, sap garden, burrow (a colony's lost one), psy tower (a colony's, or standing alone). In range, or within `growReach` of a nest with a Psybug. Paid now; Builder bugs grow it.
- **Tunnels:** the person's tunnels go under and open with no seat wait (`Tunnel.Player`).
- **Lessons:** points from bodies carried home (`pointsBug` 1, `pointsHuman` 5); pick in the `after` order; learnt `settle` seconds later; smoke known from the start.
- **Opening:** the war is on from the landing; no watchers, scouts, probes, attacks, messengers, spreading or arms race of the Hive's own. Nests sleep at home until ordered, stung, or our men come near their place.

## Contract-file changes (report lines)
- `Orders.cs`: contract hunk C only. `SideView.cs`, `War/BattleSim.War.Side.cs`: contract A, B, byte-identical to 00-design.md.
- `War/BattleSim.War.View.cs` `CopyQueue`: a bug building answers from its place's raise queue (`CopyNestQueue`).
- View parts in Hive files use `ShowAllNow` and `Viewer`: `CopyLinks`, `InspectBug`, `CopyHeaves`.

## Choices and deviations (read these)
- **New number `bugPlayer.placeReach` (600 m)**, with a settings line: the brief said "within hive.place m", but `hive.place` is "Bugs a new place feeds", not metres.
- **CanGrow's `BuildGuess.Why`** (the ghost) carries section 1.5's fallback words ("Out of reach", "No place to grow it"); `BugWhy` carries the keys.
- **Lesson points lines** are one per lesson (`lessons.smoke.points`...), not a `*` line, so each shows its own name.
- A held nest's pending swarm orders are forgotten (`Seat.Forget`) when the person orders it. A new order to a nest walking to found a colony calls the founding off.
- The person's tunnel still follows the lesson rule: before "beneath" its far end is pulled back out of the reach the bugs know (as for the Hive).

- **Three more numbers** (review): `bugPlayer.hiveMouths` (200 m: Hive burrows a Psybug can be grown at), `fieldPick` (40 m: Found picks a field this near its edge), `psybugsAtOnce` (16: most Psybugs one order grows), each with a settings line. The 600 m (`ChooseField`) and 250 m (`WakePlace`) stay copies of the existing in-code numbers, as the brief asked.
- **Refusal keys** (review): an order to something that is not one of the person's nests says `kind`; to a nest all underground, `busy`; Remove of a wrong building `kind`; Unmake of a wrong building `place`, of a wrong queue place `kind`. Only orders of other kinds stay silent.
- **Human war unchanged** (review): the errand and Held clearing when a nest slot is raised again runs only in a bug war.

## For the joiner
- Nothing runs until v021-side's `PlayerSideIs` joins (`BugWar` is false until then).
- `IBugWar` is answered in `War/BattleSim.War.BugView.cs`; `BugWhy` keys as section 1.5.
