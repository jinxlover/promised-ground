# The pillar: macro over micro (the owner, grilled 11 Dec 2026)

**Updated 12 Dec 2026: v0.3.8 is merged and the owner said "start the 0.3.9 work on the basement PC".**

The owner's words: "One of the main pillars is that player agency matters in macro decisions more than in micro decisions that I want players to feel like they have the ability to micro if they want to, but that it's obvious that its more effective to play the macro strategy instead. For example troops should act intelligently on their own as opposed to other RTS games where they hardly do anything at all unless you are dirrectly moving them from point to point requiring insane levels of micromanagement."

It is the same idea as GAME_BIBLE pillar 1 ("You give the intent. They work out the rest.", docs/design/GAME_BIBLE.md:58, unconfirmed until now) and DESIGN.md section 4 ("The player says *what*. Soldiers work out *how*."). The owner confirms it (Q7: yes): pillar 1 gets the owner's tick and their words, plus a line in docs/PLAN.md section 1, through a reviewed pull request.

## The agreed answers
- **Q1. Macro and micro.** Macro is what, where and when: building, research, army makeup, which ground to take or hold, when to attack or dig in, calls from orbit, supply. Micro is how one fight is fought: which bug to shoot, exact spots, grenade timing. The game rewards macro far more.
- **Q2. How much more.** Micro "is literally just for fun". Micro can win a single fight, but never the war. Babysitting one squad costs attention while the rest of the war moves on.
- **Q3. Who thinks.** The squad. The chain of command is the player (the commander), then the sergeant, then the men; men follow their sergeant's orders, and morale runs through it. No computer general: the parked AI commander stays parked.
- **Q8. The sergeant killed.** The squad tries to merge automatically with another squad that has a sergeant, within about 150 m. If none is near, the most senior man becomes acting sergeant with shakier nerve, and the squad keeps trying to merge whenever a sergeant comes near.
- **Q9. Merged size.** A merged group may go over the normal squad size, up to a maximum of about 60 ("Up to the max of 60 or whatever"). Past that, the men try to find another group. Players can break groups up by hand if they want.
- **Q10. Full rout.** Broken means the sergeant is dead AND 30% or fewer of the men are left. Broken men retreat toward another sergeant whose squad holds more than half its nerve, within about 250 m. If none is found, they run back to the hospital on their own to heal (no hospital: the ship). Healed men form up at the hospital and join the nearest sergeant, or wait there as a reserve for orders.
- **Q4/Q11. Orders are intent.**
  - Right-click a building and they enter it.
  - Right-click defences and they mount them.
  - Right-click an area and they head that way, attacking enemies that get between them and the objective, then carrying on.
  - **Double right-click** means move and don't stop (no held key).
- **Q12. Hold fire.** They don't open fire, but once attacked they fight freely until it is calm, then go quiet again (option 2).
- **Q13. Back to the line.** After a squad falls back on its own (hopeless spot, nerve), it remembers the player's last order. When rallied and calm, it goes back to carry it out; if its spot is lost, it waits nearby.
- **Q14. Empty defences.** Idle squads near an empty bunker, wall or post man it themselves, but only when bugs come near; otherwise they stay where they were put.
- **Q5. The bugs.** The pillar applies to them as well, even more so: the bug player steers the Hive (what it grows, where it pushes), never single bugs. The Hive's own reflexes keep working.
- **Q6. Fixes.** "BIG YES": troops failing to look after themselves (standing idle under fire, ignoring bugs they can see, never returning to the line, guns dropping their own targeting after one order, logistics needing a hand) are bugs under this pillar, allowed in fixes-only updates. New order kinds wait for the owner's go; the answers above are the owner's go for what they describe.
- **Q15. When.** v0.3.9. Research and prep now, in a separate workflow. The result comes back to the upstairs agent as a contract, which it puts up (GitHub issues and the plan) only after v0.3.8 is finished and merged on GitHub.

## Known facts (from the read-only map, 11 Dec)
- **The sergeant already:** gives each man a side to watch, spreads targets, settles men into cover (35 m), keeps suppressing, staggers reloads, sends the hurt to the rear, smokes when crossing open ground, clears bug holes, strips the dead, and hands the lead to the next man after 2-8 s (src/Dirtside.Sim/War/BattleSim.War.Sergeant.cs).
- **Squads already:** open fire themselves; bound under fire; send an ammo runner; drag the wounded; step out of danger; fall back when hopeless (then stay there); break and rally on nerve; smoke when pinned; defend the base when idle; and use the fall-back flag.
- **Gaps:**
  - no standing intent beyond Hold, Attack-move, Patrol and Back;
  - no return to the line after falling back on their own;
  - squads outside the base ignore bugs they see beyond their range;
  - one Fire order switches a gun pit off its own targeting;
  - crates, the repair depot, the medic route and digging in all need a hand;
  - the bug player's Hive does nothing unless ordered;
  - DESIGN.md's Take and keep, Press, Casualties and Target first were never built.
