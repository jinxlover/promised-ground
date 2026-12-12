# v0.3.9 prep, part "command": chain of command and morale (Q3, Q8, Q9, Q10)

Read-only map of the code on main-dirtside (11 Dec 2026), then the design to build. Paths are under `src/Dirtside.Sim/` unless said.

## 1. What exists

**Squads are fixed blocks of bodies.** A `Squad` (Battle/State.cs:163-223) owns bodies `First .. First+Count`; the war makes 128 squad slots (`SquadSlots = MostEyes`, War/BattleSim.War.cs:145, Battle/BattleSim.cs:38) of `squads.size` 9 places each (War.cs:162-168, tactics.json `squads.size`). A squad can never physically hold more than its 9 places. Bitmasks such as `_sgSettled` are `ulong` per squad (Sergeant.cs:32), so a single squad block could never pass 64 anyway.

**Bands are how a group passes 9 men.** `Squad.Band` names the head (State.cs:186). Join (J) and Split (K) are `OrderKind.Join` / `Part` (Orders.cs:62-64, routed at Battle/BattleSim.Orders.cs:26). `GiveBand` (Battle/BattleSim.Bands.cs:21-40) caps a band at `MostInSquad` = tactics `squads.most` = **60** (Bands.cs:71, tactics.json:15, settings.json:2243 "Most men in a squad"); past 60 it fills one band and starts another (the owner's v0.1.3 words at Bands.cs:27). `CanJoin` allows Soldiers with Soldiers, Engineers with Engineers only (Bands.cs:17). `TidyBands` (Bands.cs:97-105, every 20 ticks from Hands.cs:135) drops empty members and passes the head on. The player, the commander and the computer player all see a band as one group (`CopyGroups`, Orders.cs:132-136); the commander's orders reach every member (War/BattleSim.War.Aide.cs:66). **So "up to the max of 60" is exactly today's band cap: no new limit is needed.**

**How the player splits groups today.** K = Part (Play/CommandsIntent.cs:280 -> Bands.cs:24,85). Ctrl+number on loose men = Detach (Play/Commands.cs:520-522 -> Battle/BattleSim.Detach.cs:46-64): men are copied into free squad slots (`NewSquad`, Detach.cs:83-103), over 9 men become several squads in one band (Detach.cs:70-79).

**Existing merge.** `Remnants` (Detach.cs:113-129, once a second from SelfCare.cs:52): after a self fall-back, a squad of `squads.mergeBelow` (2) or fewer joins the nearest same-trade squad within `squads.mergeReach` (40 m) by physically copying men into its free places (`MergeInto`, Detach.cs:135-150). The owner's squads only, never the commander's (Detach.cs:119).

**The sergeant.** Runs once a second per squad on the squads' many threads, writing only his own squad (Sergeant.cs:20-28, 145-159; called from ThinkSquad, Battle/BattleSim.Squads.cs:25). Who leads: `SquadLead` (Squads.cs:202-206): `Squad.Lead` if still that man, else any able man with `Role.Leader`. Lead lost (Sergeant.cs:151-156): the squad thinks slowly (`sergeant.leaderless` 3 s) for `handOverGreen` 8 s .. `handOverVeteran` 2 s by seasoning, then `Promote` (Sergeant.cs:163-171) makes the **first able rifleman** (else gunner's mate, else anyone but the medic) leader. No distinction between a real and a stand-in leader. DESIGN.md:144 already says "The most experienced man leads, and the next takes over".

**Nerve.** Per man, `Feel` (Battle/BattleSim.Men.cs:73-84). Its "leader near" bonus (drain x0.7, plus `people.leaderBack` regain) uses `q.Leader` (Men.cs:75), and `q.Leader` is simply **the first able, unbroken man** (`Count`, Squads.cs:35-36), not the sergeant. So losing the sergeant today costs only the one-off fear spike `people.leaderDown` (Battle/BattleSim.Fight.cs:138). Squad nerve `q.Nerve` = mean of able unbroken men (Squads.cs:36); the card shows `q.Nerve / people.nerve` (Orders.cs:138), people.nerve 72 (tactics.json:24).
Broken men (`b.Nerve < people.broken`) run to `RallyOf(q)` and mend above `people.mend` when no bug is within 28 m (Men.cs:23-28). The rally point is recomputed each second while anyone runs (`Rallies`, War/BattleSim.War.Steady.cs:37-46) from `BackTo` (Steady.cs:68-89: fall-back flag, else a depot, bank, trench, bunker or wall away from the bugs, else the ship). Squads fall back on their own when hopeless (`Hopeless` / `FallBackNow`, Battle/BattleSim.SelfCare.cs:250-286); the commander's squads go back through the commander's seat (SelfCare.cs:272-277).

**Medics and the hospital.** War/BattleSim.War.Medics.cs (once a second, StepMedics, from War.cs:411): medics carry gassed sleepers and bandaged heavy wounds to the nearest hospital with a bed (Medics.cs:63-87); a bed heals in `medics.heal` 120 s (Medics.cs:91-104). Healed men walk back to their squad; a healed man whose squad is gone **becomes a worker, kit and rank lost** (Medics.cs:9-11, 115-135). Only carried men get beds: a walking man in a ward is put out at once (Medics.cs:98). The ship's meeting point is `ship.RallyX/Z` (Medics.cs:121).

**Who runs squads.** Every war squad is `Player = true` (War.cs:165); `Aide` 0 = the person's own, 1/2 = under the commander (State.cs:185). The computer player hands its fighting squads to the commander (War/BattleSim.War.HumanArmy.cs:6-10, 46) and skips band members that are not heads (HumanArmy.cs:46, 98, 136, 208). Online, the rules run on the host only; the far player's Join/Part are checked at the door (War/BattleSim.War.Online.cs:113-117). Saves take every field not marked `[Made]` (Save/Marks.cs).

## 2. What the owner's answers require

- **Q3:** player -> sergeant -> men; morale runs through the sergeant. Today nerve doesn't see the sergeant at all (Men.cs:75): it must.
- **Q8:** sergeant dead -> join a squad that has a sergeant within ~150 m; none -> the most senior man is **acting** sergeant with **shakier nerve**, and the squad keeps trying to join whenever a sergeant comes within 150 m.
- **Q9:** merged group up to ~60 (plain reading: the existing `squads.most` 60, the band cap); a full group is skipped and the next nearest with room is tried. Players break groups by hand (K, Ctrl+number) as today.
- **Q10:** routed = sergeant dead AND 30% or fewer of its men left. Routed men go to a steady sergeant (his group's nerve above half) within ~250 m; else the nearest hospital to heal; no hospital: the ship. Healed, they form up there and join the nearest sergeant, or wait there as a reserve for orders.
- Both humans' players (the person and the computer player) use it; the bugs are untouched.

## 3. The design

One new file `War/BattleSim.War.Command.cs` (owner: this track), one new data section, small hooks in four files. No new orders, no new `Choice`/`Why` values, no `View.cs` or `GroupInfo` change, no renderer change except one colour line.

### 3.1 Data: tactics.json `command` (first numbers; one settings.json line each, tab Soldiers, group "Chain of command")
| key | first number | settings name |
|---|---|---|
| mergeReach | 150 | "A squad without a sergeant joins one within (m)" |
| routShare | 0.3 | "Routed when its sergeant is dead and this share of men or fewer is left" (%) |
| routReach | 250 | "Routed men run to a steady sergeant within (m)" |
| steadyNerve | 0.5 | "A steady squad keeps more than this share of its nerve" (%) |
| actingSteady | 0.5 | "How much an acting sergeant steadies his men" (%) |
| yard | 30 | "Routed men have reached the hospital within (m)" |

Reused, not copied: `squads.most` (group cap), `sergeant.handOverGreen/Veteran` (delay before an acting sergeant steps up), `medics.heal` (healing time in the yard). Loaded like the sergeant (`Or<CommandData>(t, "tactics.json", "command")`, BattleData.cs:106 pattern).

### 3.2 New saved state on `Squad` (State.cs, appended block)
`bool Acting` (its lead is a stand-in); `bool Split` (the player split it off: it never joins by itself); `bool Routed` (routed once; cleared when it gets a real sergeant again); `byte RoutLeg` (0 none, 1 running to the yard, 2 healing, 3 reserve); `int RoutTo` (hospital Number, -1 the ship); `float RoutX, RoutZ`; `int Chief = -1` (the body whose presence steadies the men, `[Made]`, worked out in Count). Old saves may break; the owner has said not to spend work on that.

### 3.3 Once a second, one thread: `Command()` (SelfCare.cs:52, the `% 20 == 10` slot, right after `Remnants()`)
Fixed arrays of 128 sized once (`CommandSize`, like `SergeantSize`, Sergeant.cs:50). Plain `for` loops only; `w.Buildings` by index (as Medics.cs:54).

**Pass 1, tally (every squad slot):** for each squad: real sergeant = `SquadLead(q) >= 0 && !q.Acting`; able = `Standing`; nerve. Add into per-band-head arrays: men, real-led (and that sergeant's body), nerve weighted by men. A lone squad is its own head.

**Pass 2, each Soldiers squad** that stands, isn't an empty spare, isn't in a truck or a building (`Truck`, `Enter`), isn't the steered squad (same tests as Remnants, Detach.cs:119, without the `Aide` test):
1. Has its own real sergeant, or its band has one: nothing to do (that is "merged"). If `Routed`, clear it.
2. **Rout** (not `Routed` yet): `Standing <= routShare x Filled` (Kit.cs:38). Mark `Routed`, then:
   - the nearest **steady group** within routReach: real-led, group nerve / people.nerve > steadyNerve, same hand (see "same hand"), room (`group men + Standing <= squads.most`), not itself running back or forced. Found: `JoinGroup`, then a forced Move to that sergeant (`q.Forced = true`: no stopping, as a double right-click; men still fight at arm's length, Men.cs:40). Log `Choice.Withdraw, Why.ManyDown`.
   - else the nearest standing hospital of ours (any beds), else the ship's meeting point: `RoutLeg = 1`, forced Move there, `q.RallyX/Z` set to it so broken men run there too. A commander's squad also gets `AideBack(k, ...)` so the commander leaves it alone (SelfCare.cs:298).
3. **Join** (not `Split`): the nearest real-led group, same hand, room, sergeant within mergeReach of this squad's middle; full groups are skipped (Q9). Found: `JoinGroup` and a plain Move to the head's area (`_sgAreaX/Z`, else the head's middle) through `GiveHands` (as Medics.cs:122 does, without the player's door, so the commander keeps its squads). Log `Choice.Regroup, Why.LeaderDown` (the feed already words Regroup for Remnants).
   None found: nothing; the sergeant's own hand-over (3.4) makes an acting sergeant, and this pass tries again next second ("whenever a sergeant comes near").
4. **Yard legs:** leg 1: the hospital fell -> pick again; within `yard` m -> Halt, `Forced = false`, leg 2. Leg 2: each able man below full health gains `Full / medics.heal` health a second (no bed used: beds stay for the carried). All whole -> form up: join the **nearest real-led group anywhere** with room and same hand, and walk there; none -> leg 3: Hold at the yard and join the band of any other leg-3 squad at the same yard (the reserve, one group, cap 60). Card word "In reserve" (already coloured). A reserve still joins any sergeant who comes within mergeReach (step 3).

**`JoinGroup(head, q)`:** `LeaveBand(q)` (Bands.cs:108), then `q.Band = head; head.Band = head` (as Bands.cs:38-39) without `_joinAt` bookkeeping or `TakeBack`; `q.Aide = head.Aide`; `q.Lead = -1` (an acting man steps down to the group's sergeant, keeping his chevron); `q.Acting = false`.
**Same hand:** both `Aide == 0` (the person's), or both `Aide != 0` (the commander's). Online the host runs both seats' squads the same way; the far player's own squads are `Aide == 0` on their side and never join the other side.
**Soldiers only.** Engineer teams keep today's hand-over: they build per squad (`Site`, `Hand`, `Team`), and banding them by themselves could pull a team off its job. (Question 2 below.)

### 3.4 The sergeant's look (Sergeant.cs:149-158, many threads, own squad only)
- `lead < 0` and the band has a real sergeant (read from Pass 1's array: written only on the one thread, read-only while squads think): think as led, no slow-down, no promote.
- Otherwise today's hand-over timer, then `Promote` picks the **most senior** able, unbroken man who isn't the medic (highest `Level`, then `Xp`; a rifleman wins a tie), and sets `q.Acting = true`. Log stays `TakeLead, LeaderDown`.

### 3.5 Morale through the chain (Q3, Q8's "shakier nerve")
- `Count` (Squads.cs:33-36, the squad's own thread, every 5 ticks) sets `q.Chief`: its own lead if it has one, else the band's sergeant body from Pass 1, else -1. `q.Leader` keeps its old meaning for everything else (posts, the feed).
- `Feel` (Men.cs:75) uses `q.Chief` in place of `q.Leader` for "leader near"; with `q.Acting` the bonus is scaled by `actingSteady` (drain x lerp(1, 0.7, actingSteady), regain `leaderBack x actingSteady`). No sergeant: no bonus. This is the one change of an existing feel: today any first man steadies; after it only the sergeant does.

### 3.6 The player's hand (Q9)
- **K (Part)** (Bands.cs:24): every member left without its own real sergeant gets `Split = true` and its most senior man as acting sergeant at once.
- **Ctrl+number (Detach)**: `NewSquad` (Detach.cs:83) sets `Split = true` on the squads it makes for the player (not for `TopUp`, Bands.cs:55).
- **J (Join)** clears `Split`. A Split squad still routs (a new event).
- Any player order to a routed squad (SquadTold, Orders.cs:49) ends its leg (`RoutLeg = 0`, `Forced` as the order says); `Routed` stays, so it doesn't rout again until it has had a sergeant.

### 3.7 Words
Squad card `Doing` (Orders.cs:171): leg 1 "Routed", leg 2 "Healing", leg 3 "In reserve". One colour line in Play/CommandsDraw.cs:295: "Routed" red. No new feed words (reused Choice/Why values).

## 4. Cost per tick
- Per tick: **nothing new** except one int read and one multiply in `Feel` (per man, on his think, about every 0.25 s) and up to 9 body reads in `Count` per squad every 5 ticks (SquadLead). No new loops over men per tick.
- Once a second (one thread): Pass 1 = 128 squads x up to 9 men (about 2,300 reads). Pass 2: a nearest search (128 squads) only for squads with no sergeant in their group, usually 0-5; worst case 128 x 128 = 16k distance tests. Yard healing: the men in a yard. Hospital search: the buildings list, only for a squad starting a rout. Well under a tenth of a millisecond a second.
- No allocation: fixed arrays sized once at the squad count; no LINQ, no `foreach` over a list the body changes.

## 5. Risks
1. **Re-merge undoing the player.** Without `Split`, a split-off squad would rejoin its old group within a second. Covered by 3.6.
2. **Thread races.** Band leadership is read across squads; it must come only from the one-thread arrays, never `SquadLead` on another squad from a squad's thread.
3. **Commander squads.** A join keeps the hand (`Aide`), and the commander already treats a band as one group. Its per-squad memory for the joiner goes stale; harmless (no Commander.cs change: the commander stays parked).
4. **Rout vs Hopeless vs Rallies.** Hopeless skips forced squads (SelfCare.cs:252); `Rallies` must skip squads on a yard leg (Steady.cs:41) or it moves their rally point each second.
5. **Bodies don't move between slots** (band joins only), so ids, kit and the picture's `Born` mapping are untouched. Only `Remnants` keeps copying bodies, as today.
6. **Nerve shift.** 3.5 makes leaderless squads break sooner than today. That is what Q8 asks; the numbers are the owner's to tune.
7. **Crash check (after the join only):** a headless war where sergeants die and squads join, rout, heal and form a reserve, then save and load mid-rout. Worth hitting: a hospital destroyed during leg 1, a squad parted then joined again, a computer-player war.

## 6. Questions for the owner (ask now, with defaults)
1. **Healed men whose squad is gone** today become workers (the owner's earlier rule, Medics.cs:9-11). Q10 says healed men form up and join a sergeant or wait as a reserve. Default: Q10 wins for routed men; men carried to a bed by medics keep today's rule. Or should Q10 replace the worker rule for everyone?
2. **Engineer teams:** default is today's rule (no automatic joins, no rout). Should they join other Engineer teams too?
3. **No hospital and no ship nearby:** the ship's meeting point heals routed men like a hospital yard. Default yes.

## Checked
Independent check, 11 Dec 2026, against main-dirtside at ad4d9cfa. I opened every file:line cited above.

**Verdict: sound, but needs these fixes first.** The plain readings of Q8, Q9 and Q10 are right, and so is "60 = squads.most, the band cap" (tactics.json:15, settings.json:2243, Bands.cs:71). Almost every citation holds. Four problems would stop it compiling or make it behave wrongly. Fix them before it goes into the contract.

**Citations confirmed:** State.cs:163-223 (Band :186, Lead :210); War.cs:145, 165, 168; BattleSim.cs:38; Bands.cs:17, 21-40, 27, 71, 85, 97-105, 108-114; Hands.cs:135; Detach.cs:46-64, 70-79, 83-103, 113-129 (:119), 135-150; Sergeant.cs:32, 50, 145-159, 163-171; Squads.cs:25, 33-38, 202-206; Men.cs:23-29, 40, 73-84; Fight.cs:138; Steady.cs:37-46, 68-89; SelfCare.cs:52, 250-286, 298; Medics.cs:9-11, 54, 63-87, 91-104, 98, 115-135, 121-122; War.cs:411; Orders.cs:49, 132-138, 171; CommandsIntent.cs:280; Commands.cs:520-522; CommandsDraw.cs:295 ("In reserve" is already green); HumanArmy.cs:46, 98, 136, 208; Aide.cs:66; BattleData.cs:106; DESIGN.md:144; tactics people.nerve 72 (:24); war.json medics.heal 120.
Small corrections. Online.cs:113-117 covers Detach to Join; Part has no line of its own and passes through the default at :131. The leaderDown spike also fires on a death (Fight.cs:199), and that one keys on `q.Leader`, not the sergeant.

### Must fix
1. **Name clashes (compile errors).** `private void Command()` already exists (Battle/BattleSim.Squads.cs:274; it is the battle-only commander, called from BattleSim.cs:84). `BattleData.CommandData` also already exists (BattleData.cs:26, the weapons.json "commands" section). Rename to `War/BattleSim.War.Chain.cs`, `Chain()`, `ChainSize()`, `ChainData` and a tactics.json `"chain"` section (settings `"at": "tactics.chain"`, plus a `"track"` field like its neighbours).
2. **`SquadTold` cannot take the leg-ending line.** It is a `partial void` declared at BattleSim.V035.cs:55 and already implemented at War/BattleSim.War.FireHere.cs:36, so a second body won't compile. It also runs inside `GiveSquad` for *every* order: the commander's (Aide.cs:66), each band member's (Bands.cs:122), and the rules' own moves. If it ended the leg there, the rout's own forced Move would cancel its own leg. Instead:
   - end the leg on the player's path only (Orders.cs `Give`, after the door) and in `GiveAide`;
   - give the rule's own moves through `GiveHands` (as Medics.cs:122 does; it does not call `SquadTold`);
   - set `RoutLeg` after the move is given.
3. **The stand-in keeps his chevron, so he counts as a real sergeant.** `Promote` gives a rifleman or gunner's mate `Role.Leader` (Sergeant.cs:168), and `SquadLead` falls back to any able `Role.Leader` (Squads.cs:205). After `JoinGroup` sets `Acting = false; Lead = -1`, Pass 1 finds the ex-acting man again with `!q.Acting` true and counts him as a real sergeant. The same happens when Ctrl+number (`NewSquad`) or `Remnants` (`MergeInto`) copies the acting man into another squad, because a squad-level `Acting` bool does not travel with him. Fix: make "acting" a mark on the man. `b = _b[src]` copies the man in Detach.cs:92 and :140, so a field on him goes with him. Then "real" = a lead found and not marked. A bool on the squad is not enough.
4. **Joining pulls one squad out of a band.** `JoinGroup` calls `LeaveBand(q)` for a single member, so a leaderless member is split from the player's band one squad at a time. Do it as `GiveBand` does (Bands.cs:25, 38): the squad's whole band joins, and room is checked with `BandAble` (Bands.cs:94).

### Should fix
5. **The group joined is not checked.** It should pass Remnants' tests for the target (Detach.cs:123): not in a truck, not told into a building, not forced, not the band of the man you drive. Two more points on the computer player:
   - Skip its errand squads. They are Aide 0 while on an errand (HumanArmy.cs:46), so "same hand" would treat them as the person's.
   - Its crate, scout and kit errands skip any banded squad (HumanArmy.cs:98, 136, 208), so auto-joins shrink its pool of errand squads. This is not a crash; list it as a known effect.
6. **Step 3 (join) should skip squads on legs 1 and 2.** Otherwise a routed squad on its way to heal is absorbed by any sergeant within 150 m it passes, even an unsteady one. Q10 sends routed men to a steady sergeant or to the hospital. A leg-3 reserve still joining a sergeant who comes near fits Q8.
7. **Broken men in a routed squad still run to the rally point Rallies picks.** Rallies reworks it every second (Steady.cs:41-44), and broken men run to it (Men.cs:23, 28). Rallies must skip *every* routed squad, including the "to a steady sergeant" case. In that case set `q.RallyX/Z` to the sergeant, so Q10's "broken men retreat toward another sergeant" holds for the running men too.
8. **`Feel` uses `leader` in four places, not two:** drain (Men.cs:76), regain (:77), crowd fear (:80) and `_fadeFast` (:84). All four must take `q.Chief`, and the acting scale must also apply to the crowd-fear factor.
9. **Which sergeant is `Chief` in a band that has several?** Use the one nearest each squad, worked out in Pass 1 on the one thread. That costs at most the band's squads per leaderless squad, once a second.
10. **Card words.** "Routed" and "Healing" must come before "Running (forced)" in `Doing` (Orders.cs:175), or the forced run hides them. A band's card comes from `BandInfo` (Orders.cs:136), so it needs the same words.

### Against the owner's answers
- Asked for and present: Q3 (morale through the sergeant), Q8 (join within 150 m; else the most senior man acts, with shakier nerve; keeps trying), Q9 (cap 60; full groups skipped; K and Ctrl+number still split), Q10 (sergeant dead and 30% or fewer; steady sergeant within 250 m; else hospital, else ship; healed men join the nearest sergeant or wait), both human players, bugs untouched. Nothing missing.
- Added without being asked; small, but say so to the owner:
  - leg-3 reserves at one yard band together;
  - K makes an acting sergeant at once (today it waits 2-8 s);
  - routed men heal in a "yard" outside the hospital, not in beds. This is needed because beds only take carried men (Medics.cs:98). It is a new healing rule; question 3 covers only the ship.
  - The `Split` flag is not an addition: Q9's "break groups up by hand" needs it.
- Q10 says "heal at the hospital", not "run forced". Making the trip a forced Move (stopping only for bugs at arm's length) is a choice. It is fine, but state it.
- Between parts: the join's own Move must not overwrite Q13's remembered last player order (part 12). Check this when the parts are joined.

### Cost, saves, online
Cost holds. Pass 1 makes about 2,300 reads once a second; the per-tick additions are one read in `Feel` and a lead check in `Count` every 5 ticks. No allocation, as long as the arrays are sized once and `w.Buildings` is walked by index. Pass 1 runs in `Queues` after the squads' threads finish (BattleSim.cs:84, Hands.cs:134), so the squads read its arrays without a race; the arrays can be up to 1 s stale, which is harmless. Saves: the new Squad fields save themselves unless marked `[Made]`. Old saves may break, which the owner allows. Online: no new order kinds; the host runs it all.
