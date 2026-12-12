# v0.3.9 prep, part 11: intent orders (Q4, Q11, Q12, Q13, Q14)

Read-only research, 11 Dec 2026. Paths are under `src/`. The owner's answers are the spec. Where an answer was vague, the plain reading is marked **(plain reading)**.
This needs no renderer or shader work. Changes to the picture are limited to card words and the badge text; `View.cs` is not touched.

## 1. What exists today

**How a right-click becomes an order (the window side)**
- `Dirtside/Play/CommandsIntent.cs:81-97` `Hover` decides once per frame what a right-click would do. The order of checks: a bug (Attack); Ctrl gives Fire here; Engineers over a hurt vehicle give Repair; a door that takes them gives **Enter** (`:89-90`, which asks the rules' `CanEnter`); own squad gives Face; another of our groups gives Follow; builders give Mend; vehicles over the repair depot give Wrench; anything else is the ground, which gives **Move** (`:96`).
- `CommandsOrders.cs:187-195` `RightDown` reads that answer. The order is given on release: `:197-212` (bug: `AttackBug` `:231`; door: `GoIn` `CommandsIntent.cs:224`, which is a Move with What 2; ground: `Go`, a Move).
- **Double right-click already exists.** `CommandsOrders.cs:190`: a second press within `commands.forceWindow` (0.35 s, `data/battle/weapons.json:20`) sets `_force`, and every order made from that release carries `Force: true` (`Commands.cs:283,297,312`; `CommandsIntent.cs:237-242`). It has no distance check, so two quick right-clicks in **different places** also force the second one. Commands.cs:61 clears `_force` on frames when no right-click is held.
- Things that clash with double right-click. Docs: double **left**-click follows a unit with the camera (`docs/CONTROLS.md:157`), which is no clash. Double right-click on a Warren's wall breaches it (`CONTROLS.md:274`, `Sim/War/BattleSim.War.Clear.cs:36-37`). That is still "don't stop", so it fits. On the bug side, double right-click is a charge (`CONTROLS.md:320`, `War/BattleSim.War.Chrism.cs:272-286`). It is separate and out of scope. Nothing in the code uses a held key for "forced".

**What the rules do with it (`Dirtside.Sim`)**
- Entry points: `Battle/BattleSim.Orders.cs:14` `Give` takes the person's orders, and the rules' own orders call `GiveAny` (`:17`). `GiveSquad` is at `:47`. `GiveHands` (`Battle/BattleSim.Hands.cs:29`) handles Move, Attack, Hold, Back, Stop, Patrol, Follow and the Shift queue. `Obey` is at `:75`.
- **Plain Move** means `Order.Reinforce` (`Hands.cs:83`). Every man gets `Duty.Fast` (`Squads.cs:169,177`), and a running man never stops to shoot (`Men.cs:52`: only `Duty.Hold`, or `Duty.Go` with a target within 45 m, holds). If the move heads toward bugs it can see, the squad bounds: half covers and fires, half runs (`Squads.cs:85-100`, decided once per order). If bugs block a move that is not judged "toward", the men run on and only knife a bug within 2.4 m (`Men.cs:40`). They never stop to clear the bugs in their way and then carry on. `docs/CONTROLS.md:22` promises "shooting on the way only if attacked".
- **Attack-move** (A) means `Order.Counter` and `Duty.Go`. The men walk and stop for any target within 45 m (`Men.cs:52`).
- **Forced** (double right-click): `q.Forced` (`Hands.cs:80`). It turns off self-care (`SelfCare.cs:167`), the base layer (`FootBase.cs:31`), going to ground (`Men.cs:55,64`), bounding (`Squads.cs:87,160`), rescues (`Squads.cs:149,187`), the hopeless fall-back (`SelfCare.cs:252`) and base defence (`Defend.cs:69`). It ends on arrival (`Squads.cs:18,75`). The card says "Running (forced)" (`Orders.cs:174`). **Q11 is already built.**
- **Entering a building:** `Hands.cs:32` turns a Move or Attack with What 2 into `Enter` (`War/BattleSim.War.Garrison.cs:79`). `CanEnter` (`:37-53`) and `EnterAt` (`:65-76`) take our bunkers and gun towers (a gun tower is a bunker row, `War/BattleSim.War.GunTower.cs:5`), buildings with rooms (Warrens, the Hive, ours with rooms) and cargo trucks. Any other building is a plain move into cover around it.
- **Walls:** a right-click on or near a wall puts the men on its fire step, facing out (`War/BattleSim.War.Cover.cs:31-35` `TrenchPosts`, then `_netKind = Wall`; `FillTrench.cs:128`). Trenches work the same way, with the men in the trench.
- **Gun nest and Sky gun ("posts"):** they are crewed only by their own post crew, a separate squad list (`War/BattleSim.War.Posts.cs`: crews raised by `MusterWar`, re-raised with "Crew it again", `War/BattleSim.War.Recrew.cs`). A rifle squad right-clicked on a nest just moves there. No rifle squad can work a nest gun (`War/BattleSim.War.Nest.cs:23` `NestGunner` needs a `Post`).
- **Hold fire today:** `q.HoldFire` (`Orders.cs:58`). While it is on, the opening range drops to a hard-coded 12 m (`War/BattleSim.War.Steady.cs:28` `OpensFrom`, and the man's own `Men.cs:102`). There are no grenades (`Men.cs:117`), no suppressing (`War/BattleSim.War.Sergeant.cs:264`), no base defence (`Defend.cs:69`) and no "open fire" on a crowd (`Squads.cs:16`). An attack order only suspends it (`q.Suspended`, `Hands.cs:26`, reset at `:141`). So a squad on Hold fire answers a bite at 12 m but **never fires back at spitters or bugs further out**. `CONTROLS.md:28` claims "until they are attacked. Then they defend themselves". The code does not do that. `squads.holdFire` (`tactics.json:18`) is loaded and never used (`docs/TACTICS.md:215`).
- **Falling back on its own:** `Hopeless` (`Battle/BattleSim.SelfCare.cs:250-265`) runs once a second. If the squad is overrun, too few are left, it is out of ammo, shaken, or "early", `FallBackNow` (`:269-286`) gives it an `OrderKind.Back`. On arrival `HoldWhereFell` (`:44`) sets `q.Holds = true`. It **holds there forever**, until the player gives an order (`:16-17`, `:39-40`). The player's last order is not kept anywhere: `Give` keeps only `q.Before` (one step of `Order`, `Squads.cs:31`), and the queue is wiped (`Hands.cs:40`). A squad on any move (Reinforce or Counter) never falls back on its own (`SelfCare.cs:254,317`).
- **Base defence:** `War/BattleSim.War.Defend.cs`. Once a second (`SelfCare.cs:52`, phase 13) it finds intruders, meaning bugs inside our influence that are seen or bit someone (`:26-50`). The nearest free idle squads attack-move at them (`:74-89`). They remember where they stood (`q.DefendX/Z`) and walk back after `selfCare.defendBack` s of quiet (`:80-81`). **This is the pattern to copy for Q13 and Q14.**
- **Idle squads and cover today:** `War/BattleSim.War.Cover.cs:127-163` `IdleCover`. After `commands.idleWait` (6 s) of quiet (`weapons.json:19`), an idle squad goes **by itself and with no bugs near** into a bunker with room within `idleCoverReach` (25 m), or onto a trench, wall, bank or the back of a building when that is a clear gain (`:134-162`), inside its sergeant's 35 m area (`:106-110`).

## 2. What the answers require, and what is missing

| Answer | Today | Gap |
|---|---|---|
| Q4 right-click a building: enter | Bunkers, gun towers, rooms, trucks | None, for buildings that hold men |
| Q4 right-click defences: mount | Wall step and trench: yes. Bunker: enter | **Gun nest** cannot be manned by a squad (open question A) |
| Q4 right-click an area: go, fight what gets between them and the goal, carry on | Plain Move runs through, or bounds once if "toward" | **New: fight through** |
| Q11 double right-click: move and don't stop, no held key | Built (`Force`) | Only the missing distance check (open question C) |
| Q12 Hold fire option 2 | 12 m self-defence only | **New: provoked until calm** |
| Q13 back to the line | Holds forever after a self fall-back | **New: remember the last order, return when rallied and calm, wait near if the spot is lost** |
| Q14 idle squads man empty defences only when bugs come near | IdleCover moves in **without** bugs; nothing mans an empty defence because bugs come | **New: man on alarm.** IdleCover conflicts with it (open question B) |

## 3. The design to build

All numbers go in a new `"intent"` block in `data/battle/tactics.json`, each with a `settings.json` line ("How they behave" tab). They are first numbers only and are never tuned. A new `BattleData.IntentData` record is read as `Sergeant` is (`BattleData.cs:106`). No toggles, no sounds, no AI-commander work.

### 3.1 Fight through (Q4 area right-click)
- New per-squad arrays, sized once to `Infantry`: `_pushFor[]` (the `q.Since` it belongs to), `_pushSeen[]` (the tick a bug last stood in the way).
- In `ThinkSquad` (`Squads.cs:12`, every 5 ticks per squad, its own thread, writes only its squad), add `PushCheck(q)` when `_w != null`, `q.Order == Reinforce`, `!q.Forced`, `q.Enter < 0`, `q.Truck < 0`, `q.Follows < 0` and `!HoldsFire(q)`. It reads `q.Seen[0..SeenN)` (at most 64, `State.cs:178`). A bug is "in the way" when it is alive, not aloft, `along` the line from the squad's middle to `(q.GoX, q.GoZ)` lies between `-intent.behind` (5 m) and `min(length, OpensFrom(q))`, and it is within `intent.lane` (20 m) of that line. A squad member struck within the last 2 s also counts (`q.StruckAt`, `Fight.cs:110`). If so: `_pushFor = q.Since`, `_pushSeen = _tick`.
- `Pushing(q)` means `_pushFor[q.I] == q.Since && _tick - _pushSeen[q.I] < intent.clearFor` (3 s).
- Effect: in `Assign`, `Squads.cs:169` and `:177` become `q.Order == Order.Counter || Pushing(q) ? Duty.Go : Duty.Fast`. While pushing, they fight as an attack-move does: they walk, stop to shoot, and bound if `Bounding` says so. Three seconds after the way is clear they run on to the goal. The order stays a Move, so queues, Shift orders, the card and the ghost are all unchanged.
- **Plain reading:** a squad stopped by a fight is in a fight, so `Hopeless` may judge it. `SelfCare.cs:254` and `:317` let `Reinforce && Pushing(q)` through. Q13 then brings it back to the move.
- Card word (`Orders.cs:177` `Doing`): "Fighting through" while `Pushing`.
- Docs: `CONTROLS.md:22` Move says "fights through what stands in the way, then goes on".

### 3.2 Hold fire, option 2 (Q12)
- New `Squad.HurtAt` (int, saved). It is set in `HurtPerson` (`Fight.cs:125`) when the harm is `Bites`, `BugFire` or `BugSpit` (`War/BattleSim.War.Records.cs:6`). Check at build time that this runs on one thread, as the `StruckAt` write at `Fight.cs:110` does. If it does not, use a per-body stamp that `ThinkSquad` reads. `StruckAt` is not reused, because it drives the "Hand to hand" word (`Orders.cs:173`).
- New `_provokedAt[]` per squad. In `ThinkSquad`, when `q.HoldFire` is on, refresh it to `_tick` if any of these is true: `HurtAt` is within the last second; `q.Inside > 0` (a bug within 8 m); or it is already provoked and the fight is still on (`q.Near + q.Crowd > 0`).
- `HoldsFire(q)` (`Hands.cs:26`) becomes `q.HoldFire && !(_w != null && (q.Suspended || _tick - _provokedAt[q.I] < intent.calm))`, where `intent.calm` is 10 s. Every reader of `HoldsFire` (range, grenades, suppressing, open fire) then frees up by itself while they are provoked, and goes quiet again 10 s after the last bug left their range. One exception: `MayDefend` (`Defend.cs:69`) calls `HoldsFire(q)` today, so it must read `q.HoldFire` instead. Otherwise a provoked squad would go out hunting intruders.
- The card already greys the Hold fire icon while it is suspended (`Dirtside/Play/CommandsDraw.cs:279`). Send `Suspended = (q.Suspended || provoked) && q.HoldFire` in `GroupInfo` (`Orders.cs:138`, `Bands.cs:182`). No new picture is needed.
- **Plain reading:** "attacked" means a man of this squad is hurt by a bug, or a bug is within 8 m. Mates nearby being attacked do not count, because Q12 says "once attacked". Fix the line at `CONTROLS.md:28`.
- The 12 m in `Steady.cs:28` and `Men.cs:102` becomes a data number (`intent.quietRange`, 12).
- Vehicles on Hold fire (Ox, Sower, Thatch: `Tank.cs:73`, `Armed.cs:204`, `Thatch.cs:101`) are left as they are. Q12 is about troops.

### 3.3 Back to the line (Q13)
- New per-squad arrays: `_lastOrder[]` (`Told`, saved; the same struct as `Squad.Queue`), `_hasLast[]`, `_lastState[]` (byte: 0 none, 1 fell back, 2 waiting near, 3 going back) and `_waitAt[]` (tick).
- Remembering: in `Give` (`Orders.cs:14`, the person's hand only), set a field `_byHand = true` around `GiveAny`. In `GiveSquad` and `GiveToBand`, when `_byHand` is true and the kind is Move, Attack, Hold, Stop, Patrol, Follow, Entrench or FireAt, copy the order into `_lastOrder[q.I]` (the band head's for a band). Hold, Stop and Entrench are stored as a Move to where the squad stood when it got the order, followed by a Hold. Face, Stance, HoldFire and Post leave it alone. The rules' own orders (`DefendOrder`, `FallBackNow`, `IdleCover`) never overwrite it. **(Plain reading:** "last order" is the one being carried out. The Shift queue is not kept, as today.)
- `FallBackNow` (`SelfCare.cs:269`), for the player's squads only (`q.Aide == 0`): `_lastState = 1`. `HoldWhereFell` (`:44`) still sets `q.Holds` on arrival, so they stay put while they recover.
- `BackToLine()` runs once a second, one thread, at a free phase (`_tick % 20 == 15`). It looks only at squads with `_lastState != 0`. **Rallied and calm** means all of these: arrived (`q.Order == Hold`); no broken man; `q.Nerve >= people.shaken` (`settings.json:912`); `q.Ammo >= intent.ammo` (0.3; their runner fetches while they hold, `Squads.cs:186`); `q.Near + q.Inside + q.Crowd == 0` for `intent.calm` s (`q.Quiet`, `Squads.cs:17`); and at least `selfCare.rest` s (30) since `_fellAt`.
  - **Spot lost** means at least `intent.lostBugs` (3) bugs our side sees within `intent.lostReach` (40 m) of the order's point (`_w.Sight.Bugs`, as in `Defend.cs:35`), or an Enter target that is ruined, full or bug-held (`CanEnter`), or a Follow target that has no one standing. If lost, the squad moves to a point `intent.waitShort` (60 m) short of the spot on the line back toward itself. It only moves if that point is nearer the spot than where it stands, and it takes cover there. `_lastState = 2`, and it checks again every second.
  - Otherwise it re-gives `_lastOrder` through `GiveSquad` or `GiveToBand` with `_byHand = false`, and sets `_lastState = 3`. If it falls back again on the way, the same thing repeats.
- Forget the remembered order when: the player gives a new order, the squad is lost (`Standing == 0`), or its men merge into another squad (`Remnants` and `MergeInto`, `Detach.cs:113`; the part-10 merge work). The receiving squad keeps its own order.
- Card words: "Waiting" (state 2) and "Back to the line" (state 3) in `Doing`.

### 3.4 Man empty defences when bugs come (Q14)
- `ManTick()` runs once a second, one thread, at phase `% 20 == 14`, right after `DefendTick` (13), so it can use `_intruders` (`Defend.cs:15`).
- First it collects up to 128 of our standing defences into fixed arrays, in one `for` pass over `w.Buildings` (no `foreach`): bunkers and gun towers with no man of ours inside (`s.Men` all < 0), and wall lines (`IsWallLine`, `Walls.cs:50`).
- A squad may man one when it is: a player's rifle squad, idle (`q.Order == Hold`, not `q.Holds`, not forced, `Aide == 0`, no queue, patrol, follow, truck or bunker, not `Defending`), and **not already in a defence** (half its men or more in a trench, on a step or in a building, as `Defend.cs:56` counts). Hold fire squads may man one, because manning is not opening fire.
- **Bugs come near** means the squad sees a bug within `intent.manNear` (120 m), or an intruder lies within `manNear` of it.
- It takes the nearest empty defence within `intent.manReach` (40 m). For a bunker or tower it uses `Enter(q, Move What 2)`, as `Cover.cs:137` does. For a wall it uses the nearest step point that has no man of ours within `intent.wallGap` (15 m) in the post grid (`PostNear`), then `Send(Reinforce)`, and the wall net puts the men on the step (`Cover.cs:34`). It records where it stood (`_manFromX/Z`) and sets `_manning[q.I]`.
- `MayDefend` (`Defend.cs:67`) returns false while manning. Defences come before going out after intruders. **(Plain reading.)**
- **Plain reading of "otherwise they stay where they were put":** once it has been calm for `intent.manBack` s (30), the squad walks back to where it was put. Any other order also takes them out by the door (`Garrison.cs` header).
- Gun nests: see open question A.

## 4. Cost per tick (the owner wants high fps)

| New check | How often | Cost |
|---|---|---|
| Fight-through corridor | Each squad on a plain move, once every 5 ticks (staggered, own thread) | At most 64 seen bugs: a dot and a cross each |
| Hold fire provoked | Each squad on Hold fire, once every 5 ticks | A few compares |
| Hurt stamp | Each bug hit on a man | One int write |
| Back to the line | Once a second, only squads that fell back by themselves | Compares, plus a scan of seen households for the lost check (squads waiting × households) |
| Manning | Once a second: one pass over buildings, then only idle squads with bugs near | Buildings, then (idle squads × up to 128 defences) |

The per-squad arrays are made once, at war start, sized to `Infantry`. Nothing is allocated per tick, and there is no `foreach` over a list that can change. The remembered `Told` and the states are saved; the scratch arrays get `[Save.Made]`.

## 5. Risks
- **Plain moves get slower and bloodier near bugs**, because they now stop to fight. That is the owner's design: a double right-click is the run. `intent.lane` too wide means they stop for bugs off to the side; too narrow means they walk into them. The owner judges this in play.
- **Fall back, recover, return, overrun loop:** squads keep trying, which spends lives. No cap is added, because the owner did not ask for one.
- **Remembered orders can go stale:** a patrol into bug land, or a ruined bunker. The "lost" check and the Follow fallback cover the common cases.
- **Three idle systems now touch the same squads:** IdleCover, Defend and Manning. The order of precedence (manning, then defend, then cover) must be written in one place.
- **Hold fire and base defence:** `MayDefend` calls `HoldsFire(q)` (`Defend.cs:69`). Change it to `q.HoldFire`, or a provoked squad will start hunting intruders. Hold fire means it does not start fights.
- **Threads:** `_pushSeen` and `_provokedAt` are written by the squad's own thread (`ThinkSquad`, `BattleSim.cs:154`) and read by its men. A torn int is harmless. Confirm the thread for the `HurtPerson` stamp.
- **Crash check after the join only:** save and load mid-fall-back, a squad waiting near a lost spot, and a squad inside a bunker it manned.

## 6. Open questions for the owner (ask now)
- **A. Gun nest "post":** should a rifle squad near an empty nest (a) stand in its sack ring as cover with its own machine gunner, while the heavy gun stays silent until Crew it again, or (b) have one man work the nest's heavy gun (a new link from man to post in `NestGunner`)? Recommended: (b), because "man it" sounds like the gun fires. The Sky gun (anti-air) is left to its crew.
- **B. Idle cover today:** idle squads already walk by themselves, with no bugs near, into a bunker within 25 m or onto a trench or wall step (`Cover.cs:127-162`). Q14 says "otherwise they stay where they were put". Recommended: put bunkers and walls behind the bugs-near rule, and keep the short quiet move into trench or bank cover inside their 35 m area.
- **C. Double right-click:** today two quick right-clicks in **different** places also force the second order. Should a double right-click need both clicks within a few pixels of each other (a new number in `interface.json`)? Recommended: yes.

## Checked

Independent check, 11 Dec 2026. I opened every cited file:line in `src/`, `data/` and `docs/`, and checked the design against 00-pillar-grill.md Q4 and Q11-Q14. Most citations are right. The ones below are wrong or missing, and the builder must take them in.

**Verdict:** sound, with corrections. The design follows the owner's answers. There is one unasked addition (item 7) to drop or ask about, and six gaps or clashes in the code (items 1-6) to fold in.

### Facts that are wrong
- **Hold fire is never suspended.** `q.Suspended` is never set to true anywhere. Every write sets it false (`Hands.cs:83-86,101,139,141`; `Garrison.cs:94,303`; `Clear.cs:45`; `Sergeant.cs:109`; `Orders.cs:58`). So "an attack order only suspends it" is false: an attack (even a right-click on a bug, `Sergeant.cs:109`) leaves a hold-fire squad quiet. `Hands.cs:84` records the owner's v0.1.2 rule that it lasts through attack-moves. The greyed icon (`CommandsDraw.cs:279`, `Bands.cs:182`) never shows today. In 3.2, `HoldsFire` should read `q.HoldFire && !(_w != null && _tick - _provokedAt[q.I] < calm)`. Drop the dead `Suspended` term, or keep it knowingly.
- **Hold fire's "12 m" is not one number.** The 12 m from `Steady.cs:28` is stretched ×1.25 when bugs are near, ×1.35 for gunners and ×2 for marksmen (`Men.cs:106`), so 12-30 m. Men in buildings with rooms do not fire at all under Hold fire (`Rooms.cs:437,446`), and neither do men riding a truck (`Men.cs:342`). `intent.quietRange` replaces only the base 12.
- **A plain Move hardly ever bounds.** The player's plain Move sets `q.Quick` (`Orders.cs` Send). `Squads.cs:168` skips bounding while `q.Inside == 0` and two thirds are fit. In 3.1, if a pushing squad should bound, `Pushing(q)` must also bypass that `q.Quick` clause at `:168`. Otherwise they only walk and stop to shoot (`Men.cs:52`, `Duty.Go`, 45 m).
- `q.Quiet` (`Squads.cs:17`) is stamped only by `Near + Inside`, not `Crowd`. The calm test in 3.3 needs its own check of Crowd.
- `MergeInto` is at `Detach.cs:135`; `:113` is `Remnants`.
- `Commands.cs:61` clears `_force` whenever the hand is not the right button (`_hand != Hand.Right`), not "on frames with no right-click held". It means the same thing.

### Gaps and clashes the design misses
1. **Two or more squads clicked on a wall do not mount it (Q4).** `LineUp` (`Bands.cs:234`) checks only for trenches: `TrenchNear` uses `_netKind`, which is Trench outside `TrenchPosts` (`Cover.cs:15-20`). So several squads get a line across the way (What 1, `Bands.cs:240-250`) and never reach the fire step. One squad is fine (`Hands.cs:158,162`, then `Cover.cs:34`). Fix: in `LineUp`, also check for a wall, under `_netKind = Wall`, and keep the plain click.
2. **A double right-click on a building is never forced.** `GoIn` (`CommandsIntent.cs:226`) sends no `Force: _force`. So `q.Forced = o.Force` (`Hands.cs:32`) is always false for Enter, and the Warren-wall breach (`Clear.cs:55`, which needs `o.Force`) cannot happen from the mouse, although `CONTROLS.md:274` promises it. This is a one-word fix under Q6/Q11: add `Force: _force` in `GoIn`.
3. **Online, the far player's human orders skip `Give`.** They come in at `GiveAny` (`Online.cs:73`). `_byHand` must be set there too, or Q13 never remembers the far player's orders.
4. **Manning must come before defending, but it runs after.** `DefendTick` runs at phase 13 (`SelfCare.cs:52`) and sends free idle squads out first (`Defend.cs:45,87`, `Defending = true`). `ManTick` at 14 would then find them taken. That is the opposite of the stated order (manning, then defend, then cover). Run `ManTick` before `DefendTick`: phase 12 on last second's `_intruders`, or split `DefendTick` into "find intruders", then manning, then "send". Or have `FreeToDefend` skip a squad that manning will take.
5. **A remembered Hold can never come back into play.** A squad told H has `q.Holds` set (`Hands.cs:80`), and `Hopeless` returns at once for it (`SelfCare.cs:252`), so it never falls back by itself. Drop Hold from the remembered kinds. Also, re-giving a Patrol starts the patrol from where the squad stands (`Hands.cs:89` sets A to `q.X/Z`). Keep the original A, B and send it to A first, or accept the change and say so.
6. **Smaller gaps:**
   - A squad gassed out of a bunker falls back by the rules' own order (`Garrison.cs:298-304`, not `FallBackNow`), so it is not remembered. Plain reading of Q13 ("falls back on its own"): include it. The spot counts as lost while its ports are gassed (`PortsGassed`).
   - A man told Hold fire alone (`Alone.Quiet == 1`, `Orders.cs:199,220`; `Men.cs:102,117`) is not covered by 3.2. Free him too while his squad is provoked.
   - The card word "Waiting" is already a vehicle word (`Drive.cs:667`). Use "Waiting near" so the two can't be confused.

### Against the owner's answers
7. **Added, not asked:** 3.1 lets a squad on a plain Move that is fighting through fall back by itself (`SelfCare.cs:254,317` opened for `Reinforce && Pushing`). Today no squad on a move falls back by itself (`FreeToLeave`, `:315-318`). An attack-move would still not fall back, which is uneven. Through `LeaveEarly` (`:301-310`), a whole neighbouring line could also leave. Drop it, or ask the owner.
8. **Q12 "once attacked":** `CONTROLS.md:28` says "they or the people beside them". The design narrows it to "this squad". That is a plain reading and is flagged, but it changes a written promise, so it should go in the open questions or the doc should be fixed in the same pull request (the design already says to fix the doc).
9. **Q13 "rallied and calm":** the `Ammo >= 0.3` gate is not in the answer. With no crate in reach (`Squads.cs:186` `CanFetch`), the squad waits forever. Keep it only as part of "rallied", and say so on the card.
10. **Q14:** the walk-back after calm (`manBack`) and keeping the trench and bank moves in `IdleCover` are plain readings, and open question B asks about them. That is right: ask now. No other additions were found. Q11 is built, apart from item 2.

### Confirmed
- `Hover` (`CommandsIntent.cs:81-96`), `RightDown`/`RightHeld` (`CommandsOrders.cs:187-211`) and the force window (`:190`, 0.35 s, `weapons.json:20`, no distance check) are as described.
- Forced flags (`Hands.cs:80`, `Squads.cs:18,75`, `SelfCare.cs:167,252`, `Defend.cs:69`) are as described.
- `Hopeless`/`FallBackNow`/`HoldWhereFell` (`SelfCare.cs:44,250-285`) hold where the squad fell back until the next order. `Defend.cs` is as described.
- `IdleCover` (`Cover.cs:131-163`) takes bunkers and wall steps with no bugs near.
- The gun nest needs a `Post` (`Nest.cs:23`).
- `squads.holdFire` is unused (`TACTICS.md:215`).
- Phases 14 and 15 of the second are free.
- `ThinkSquad` runs per squad, in parallel (`BattleSim.cs:154` `GroupPiece`).
