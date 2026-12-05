# Build 3, track hive-learns (wave 2): the Hive learns from its losses; bugs carry bodies only after a fight

Worktree E:/Dirtside-data/wt/b3-hive-learns, branch track/b3-hive-learns (cut from build3 at de40852). Finished 5 Dec 2026.

## Done
- **Lessons from this war's losses only** (`War/BattleSim.War.HiveLearn.cs`, new). Every 5 s the Hive checks hive.json "lessons" in order: a lesson's need (its "after" known, then MeleeLost and bill, or HumansHome) starts a clock; it is learnt "settle" seconds later if the need still holds. `MeleeLost` is now counted in `Fallen` (Blade and Shield bugs of an attacking nest killed by rounds or blasts); `MeleeWon` was already counted by bug-arms; `HumansHome` in `BroughtHome`. Reasons with numbers go to the F12 thoughts.
- **Soak waves** (`HiveWar.cs` RunAttack). When it strikes and knows soak waves, the nests with the fewest Flame and Glue bugs (about hive.soakShare of the fighters) go first; the main body waits at its gathering point until a soak bug is within hive.breachAt of the aim, or the soak nests have lost hive.soakSpent, or hive.mainWait seconds. It then goes for the gap (where a soak bug came nearest), then on to the aim. All orders go through `Send`, so hive-fair's seat (delay, hand limit) covers them. Giving up counts only the main body's losses.
- **Fire nests**: once flame is known, a new nest is a fire nest with chance hive.fireNests, with tactics.json "fireHousehold" (about 30% Flame bugs). `RaiseHouse` takes `fire`; `GrowHive` calls the new `RaiseNest`. Weaker or stronger fire comes from the shell, as bug-arms built it.
- **Marking and carrying (owner's rule)**. Each second the Hive notes where bugs fight (a bug hurt, or at somebody's throat; a ring of 256 spots). Bodies within carry.markReach of a fight are marked (`Body.Marked`): our dead and our men asleep from gas, and bug dead. Carriers take a body only when no fight has been within carry.quietReach for carry.calm s; ours only once marked; never one a medic holds (`Carrier` set) or one inside a building (`Within`). A carrier already on its way stops and waits if a fight comes near. A sleeper carried home dies there (counted as one of ours lost, with a line in the news) and counts in `HumansHome`. Bug dead are recycled as before (plus the calm rule).
- **News** (plain, first time only): "The bugs held back their second wave", "Flame bugs come with the bugs' attack", "The Glue bugs have something new to throw: gas / blasts".
- **F12 cheat "Teach the hive: <lesson>"**: one button per lesson in the developer panel (war only); it teaches that lesson and the ones it needs.
- **Checks** (`B3HiveLearnsTests.cs`, 4): a lesson comes from losses only (bill 4 no, bill 40 yes after settle); soak nests go first and the main body waits until mainWait; a fire nest holds 25-35% Flame bugs; a carrier doesn't come during a fight and does after the calm. All four seen failing once (broken on purpose), then passing. SaveTests passed once.
- Builds with no new warnings.

## Not done
- Glue bugs in the waiting main body don't throw smoke for the soak wave (they wait at their gathering point, out of range). Bug-arms' grenade rule still works once they come in.

## Joint additions
- `src/Dirtside.Sim/Cheats.cs`: `CheatKind.Teach` appended at the end (no numbers move). Unavoidable for the F12 cheat.
- `src/Dirtside/Play/DevPart.cs`: a "Teach the hive" row of buttons in the cheats tab (war only). Unavoidable: the owner tests with F12. Nobody else owns this file in wave 2.
- `HiveMind`: `LearnAt[8]`, `Used`, `FightX/FightZ/FightAt[256]`, `Fights`, `FightLast`. `HiveAttack`: `Soak`, `Wave`, `SoakStart`, `MainStart`, `Released`, `GapX/GapZ/GapD`. All saved (no marks needed). No data keys added.

## Doc lines
- DOCTRINE.md 3c, add a row: `| **Taper** | Flame bug |` (own name keeps the church words of Censer and Verger).
- DOCTRINE.md 3d, after the gas bullet: "**They never carry in a fight.** Bugs near a fight mark the bodies, theirs and ours, and those of our men asleep from gas. Carriers come for the marked once nothing has fought near them for a while (hive.json carry). Ours carried home asleep are eaten for what they teach."
- BUG_INDUSTRY.md (same line, if it fits better there than in DOCTRINE).
- ARMS_RACE.md 1, under "How they fight": "In Build 3 the Hive learns from this war's losses only: soak waves after its melee keeps dying to guns, then Flame bugs, gas and blasts. The player hears of each the first time it shows (a news line); the reasons with numbers are in F12."

## Owner's play list (please try)
1. Start a war, open F12, press "Teach the hive: Soak waves". Wait for the next big attack: the first part should come in alone, and the rest follow a little later where the first got closest. The news says "The bugs held back their second wave".
2. F12 "Teach the hive: Flame bugs". New nests from then on are sometimes fire nests (about 3 in 10): look for Flame bugs walking behind the Blade bugs in the next attacks.
3. Hold a trench line through a big attack without cheats. Does the Hive learn soak waves on its own afterwards (F12 thoughts say "Learning soak waves ... It knows in 120 s")?
4. Bodies: during a fight, no bug should carry anything off. A while after it is quiet (about 20 s with no fighting within 120 m), Basket bugs and workers come out for the bodies, ours too, and our men asleep from gas. A sleeper a medic is carrying is never taken.

## Questions for the owner
- A lesson's need: I read "melee lost AND bill" (soak) or "men carried home" (gas), and for HE "melee lost OR men carried home", as the plan's table says. Numbers are in hive.json.
- Our dead that no bug was near when they fell (for instance killed by our own shells) are never marked, so the bugs never carry them; they rot away as before. Say if bugs should fetch those too.
- "Carried home" counts our dead as well as sleepers toward HumansHome (BUG_LESSONS: our dead teach them). Only sleepers are eaten alive.

## Review (5 Dec 2026)
- Read the whole diff against the owner's words (bodies marked, carried only after the fight) and the plans. Lessons, soak waves, fire nests, news, F12 and data/settings lines hold up.
- **Fixed:** the nests' own burial (`Houses.cs` Burial) still picked bodies by the old rule. In a war it could give a bearer one of our dead no bug ever marked (killed by our own shells) or a body beside a fight; the new Bearer guard then made it stand beside that body for good. Burial now asks `MayCarry` too (war only), when it keeps a body and when it picks one. Battles outside a war are unchanged.
- Built with no new warnings; B3HiveLearnsTests (4) passed once. Nothing run.
