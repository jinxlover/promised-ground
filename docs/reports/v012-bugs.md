# v0.1.2 track: bugs (wave 1, rules)

Branch `track/v012-bugs`, worktree `E:/Dirtside-data/wt/v012-bugs`, cut from `v012` after C0 (2c562a6). Plans: B3 sections 2, 3, 5 with EXEC012's owner decisions; B9 critic 4 and 8.

## Done
1. **No cheating.** What bugs see is stamped with who holds it (`War/BattleSim.War.HiveKnow.cs`). Inside the Hive's 2 km it goes into the Hive's own copy at once. Inside a colony's psy tower reach it is the colony's own. Anywhere else the nest carries it until it walks into a circle or sends a Psybug. Every planner reads through helpers (`MenNear(who, ...)`, `NearKnown`, `NearestKnown`, `SquareFor`); the old shared arrays are gone, so a missed read doesn't compile. Gone: Front/NearestKnown from the ship, the hurt-work knowledge (HiveWar 36-37; the threat mark stays), NearOurs reading the truth (now what the reader knows). Opening rule 2 counts colonies the Hive has *heard* are lost.
2. **Colony scouts** (`HiveOpen.cs` ColonyScouts): while a colony knows nothing, `opening.scouts` groups of `scoutSize` walk a widening ring out to `scoutOut`, one every `scoutEvery` s (first ones free). A scout that sees us runs home; at home the colony knows, raises watchers, sends a Psybug.
3. **Psybug messengers** (`War/BattleSim.War.HiveMail.cs`): news to the Hive (colonies, nests in the field, the attack's party, a falling colony's last Psybug); the Hive's orders to anyone outside its circle wait in a mailbox per place (sized from `hive.places`) and one messenger per place carries them. Killed on the way: nothing arrives. A nest keeps `messenger.keep`. A party with no Psybugs keeps its last order, then wavers and goes wild (RunAttack stops; Linked counts only Psybugs at home). Probe results reach the Hive only with the probe's news. Listening Posts mark running messengers as HeardDot kind 2 (own colour, "Heard: a Psybug"). No news lines; F12 thoughts say who sent what.
4. **Tunnel bug** (`HiveDig.cs` rewritten): the nearest free Tunnel bug walks to A (a lone hole re-used, or open ground), burrows (`Act.Burrow`, `Burrowed` What 0), travels underground under the moving heave, B heaves for `tunnel.warn` (shellable: blown, it dies with `tunnel.crushed`, else turns back), then it comes up at B (`Emerge`, `Burrowed` What 1) and the holes stay joined (`Structure.Pair`, `BuildingNow.Pair`). Killed underground: A stays a lone hole. Out of the Hive's circle the dig order goes by messenger. Attacks (`tunnel.share`) and probes (`probe.byTunnel`) ask for digs.
5. **Going through, both ways:** `NestRoute` (search over at most 48 holes, fixed arrays) when an order lands; bodies walk into the mouth, wait `tunnel.through` s in a fixed ring per pair (`tunnel.inside`), come up one after another at the far end and wait there for their nest. **Closing** a hole (shovels or blast) cuts the pair: those inside come out of the other end (blown: the crushed share die); both closed: they die; the other hole stands alone. Our men never enter.
6. **Listening Posts:** each finished post hears `listen.hear` x finished posts, round itself (`IWar.PostHears`; label "Hears 12 km").
7. **Places:** caps from `hive.places` (landing and founding stop 4 short), raise/mend/found clock blocks of `places`, `Seat.Clocks` = 3 x places.
8. Builder bug musters with its own kind `bug_mason` (Muster.cs; its model, look and clips are bugart's). `IWar.InspectBug` answered (only what our side sees).
9. Data: hive.json tunnel (dropped `food`, `perTunnel`; `digFood` 30 per 100 m as B3 says), listen comment; settings lines renamed to match.

## Joint files changed
- `src/Dirtside.Sim/WarView.cs`: IWar gains `float PostHears => 0` (bugs W1 line, beside InspectBug). **No View.cs change.**
- `War/BattleSim.War.View.cs`: BuildingNow gets `Pair: s.Pair` (C0's field).
- `src/Dirtside/Play/WarLabels.cs`: Purpose.Post says "Hears N km". `src/Dirtside/Play/WarMap.cs`: kind 2 dot colour and "Heard: a Psybug".
- `Seat.cs`: PendingOrder.Here; `Clocks` is now the size of `Since` (Size()).
- For rts-ui: `BugInfo.Doing` codes are `BattleSim.BugRests..BugWorks` (0 resting, 1 attacking, 2 falling back, 3 carrying, 4 running alone, 5 burrowing, 6 building, 7 coming up, 8 at work).

## Checks (V012BugTests, each broken once and seen failing)
Hive copy empty until a messenger arrives (killed: stays empty); a messenger whose nest dies ends cleanly; a Tunnel bug makes a pair and a nest goes through both ways; filling A with bodies inside sends them out at B; 0/1/3 posts hear 0/6/18 km; clocks never meet at 128 places. All pass (`run.py --max 3`).
Old checks changed to the new rules and run once: B4TunnelTests (nest-rides-tunnel test removed: nests no longer ride), B4ProbeTests, B5FogTests tunnel parts, V011OpeningTests (rule 2 heard; watchers from what a colony knows), V011BugRulesTests hole test, SaveTests, V012ContractsTests.
**For the join (not run, long):** B4CrashTests and B5CrashTests (tunnel lines now call TunnelFor). Others touching the Hive's mind that may need the same kind of update: WarHiveTests, B3HiveFairTests, B3HiveLearnsTests, V011CrashTests.

## Not done / left to others
- GAME_BIBLE rows (Bier "Tunnel bug", Bug hole pair), DOCTRINE 3b line, BUG_INDUSTRY table: docs are W6 textdocs'.
- Models, clips (Burrow), glow: bugart W1. No new human moves, so nothing for the humans track.

## Please try (the owner)
1. New Game on Standard. Build a Listening Post, then two more: its label says Hears 6, 12, 18 km.
2. Watch the small map: yellow dots running between bug places are Psybugs. Kill them; the Hive should stay slow to find you.
3. Leave the bugs alone for a while: small bug groups walk out, see you, run home; watchers appear after.
4. Find a Tunnel bug digging (moving heave, tremor marks). Shell the heave where it surfaces. Later, a pair of holes: watch bugs vanish into one and come up at the other.
5. Fill one hole of a pair with Engineers while bugs are inside: they come out of the other.

## Questions for the owner
1. A colony's watchers and scouts carry what they see home on foot (or by Psybug); the colony doesn't know it the moment they see it. Reading taken: "between circles nothing passes but a Psybug".
2. Probes now teach the Hive only when their news gets back. Reading taken.
3. Food a Tunnel bug's dig costs: 30 per 100 m (B3); C0 had 20 a burrow. Say if you want it different.

## Review (wave 1)
Fixed:
1. An attack whose Psybugs were all dead but whose nests stood inside a circle never ended (RunAttack waited for ever, LinkHive never cut them), so no new attack could be planned. The plan now reaches a party that has a Psybug or a nest in a circle (`PartyLinked`).
2. The owner's "keeps its last order": LinkHive no longer sends a cut-off attack nest to the nearest circle; it keeps its order, wavers, goes wild. Other cut-off nests still walk to the nearest circle (today's rule).
3. "Done, nothing else near" ends an attack by the party's own word (it saw it), like "costs too much" and "too long".
4. After loading a war the attack scratch was 64 places again: nests of places past 64 never joined an attack. Now sized from `hive.places` when used.
5. Colony scouts that came home stayed as little nests for good and new ones were raised each time (nest slots run out over a long war). A colony now sends its old scouts out again first.
6. Settings text: `messenger.keep` said "kept running" (it is the Psybugs a nest keeps at home); `opening.scouts` said "sent early" (it is how many are out at once). hive.json comment to match.
Checked, no change: tunnel cut/pour/route logic, mailbox and clocks sized from places, posts' reach, label text, save of new state (`_errand`, Seat, mail are saved fields).
V012BugTests run once after the fixes: 6 of 6 pass.
