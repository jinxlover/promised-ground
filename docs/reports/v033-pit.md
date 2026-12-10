# v0.3.3 track pit: the Pit bug (Lych)

Branch `track/v033-pit` from `2afece53`. Plan: `E:/Dirtside-data/v033-prep/plan-v033-pit.md`; the contract wins on names. Built in full; Release build clean (0 errors, no new warnings).
No tests written or run, the game never run.

## What it does
- **The Lych** lies under worn ground. Once the Hive knows "pits" (after "beneath", growth 2), nests are born with a few (household.lychs 0.024) and the computer Hive grows more.
- **Sent** (once a minute, through the Hive's seat) to a square where its own eyes saw our men or wheels 3 separate times (each after 30 s with nobody seen there, each within 30 minutes of the last, the last within 30 minutes). There it reads the ground for the most worn spot: bare, pressed earth, our roads, our vehicles' usual stops. Never in or by a trench, near our buildings, in water, or near another Lych.
- **Going under:** it walks to a point out of the reach the Hive believes we have (or a lone bug hole) and digs in. It travels the rest under ground. Squads and listening posts feel it as they feel a tunnel.
- **Waiting:** after a minute a faint ring of cracked earth shows, only where we look. It is never on the map, with no word and no sound.
- **The strike:** it lets riflemen pass and opens under a labourer, anyone carrying, a sergeant, medic, gunner, his mate or an Engineer (anyone after 10 minutes), or under a track. A man goes into a pit move, held alive. Up to two free mates (his own squad first) run to the rim and haul him out. Killing the Lych or hurting it into letting go also saves him. If nobody saves him by the kill beat, he is pulled under and carried home through the ground. A vehicle gets its track or wheels broken plus one blow through the side.
- **After the strike:** it is spent, at half pace for 90 s, walking home, and is used again later.
- **Shelled or burnt:** a shell or a fire on its lid reaches it. Killed, it dies under ground. Hurt, it is flushed out spent.
- **The bug player** has two buttons: Grow a Lych, and Lie in wait (then a left click on the ground).
- **Online:** cracks and the cost go through the contract's Panel.Cracks and HeadNow.LychCost.

## Files
- **Rules:** `Sim/War/BattleSim.War.Lych.cs` (every pit hook, CopyCracks, LychCost). Small hunks in `HiveKnow.cs` (Uses counted) and `Sight.cs` (CopyTremors adds the Lychs).
- **Window:** `Play/CommandsLych.cs` (PitArm, PitLit, LychLine). Small hunks in `Play/BugHands.cs` (Hand.Pit), `Places/HoleDraw.cs` (the cracked ring), `Crowd/CrowdKind.cs` (pit_out as knock way 7, `KillClips.Pit`) and `Crowd/CrowdLive.cs` (one condition: see below).
- **Data:** hive.json lesson "pits", bugPlayer lych/lychsMost/lychsAtOnce, lych.pit 2.0. kills.json pit_sink and pit_drag. tactics.json lychs. Settings lines. bug_names "hint.pit". bodies.json backs row.
- **Art:**
  - `tools/blender/bugs/lych.py`: the model, gore and clips. Kill moves through kills.py STYLE "pit"; the lid tips up like a hatch.
  - Mixamo clips 834, 914, 250 and 932, already on disk (nothing downloaded): killed_pit_sink, killed_pit_drag and pit_out for the four soldier families and the worker, plus worker_haul.
  - `tools/blender/mixamo_clips.py` gains sink, drag and hold.
  - Icons `tools/icons/v012/v033lych.py` (order.lych, order.pit, lesson.pits), card bug.lych, sheet remade.
- **Docs:** GAME_BIBLE 8.41 plus the register and names table, CONTROLS 1i.4 plus the household rows, BUG_INDUSTRY, CONTRACTS, CREDITS. Release list `tools/release_needs.d/v033-pit.txt`.

## Choices and changes from the plan or contract
- **lych.pit 1.6 → 2.0:** a 1.6 m crater is only 0.7 m deep. A man must sink to the chest inside the bowl, not through the ground.
- **No Inside(+1) for a hidden Lych:** it would hold its whole nest out of probes for up to 30 minutes. A living Lych under ground keeps its household slot anyway.
- **The plan's per-body `_hauled` is a fixed pull table** (32 pulls, 4 haulers each).
- **Haul clip for the worker only:** soldiers play Drag through the contract's chain, and Drag is the same Mixamo move.
- **No BugRagdoll.cs entry:** the shared rig fits the model by itself (standard joints).
- **The lid's plates hinge at their back edges:** the plate joints sit at each plate's rear.

## Hunks outside my own files (minimal, tagged v0.3.3 (v033-pit))
- **`Crowd/CrowdLive.cs`** (perf's and bomber's file): a man in a pit move never becomes a live ragdoll (he sinks below the ground).
- **`tools/blender/bugs/paint.py`:** a GLOW row (no dots on the lid) and an optional plate "earth" attribute. **`tools/blender/bugs/extras.py`:** the kind's row.
- **`assets/models/worker.body.json`:** the Haul act.
- **Warning:** `mixamo_clips.py acts` also rewrites the eight `.fp.body.json` files (their `fp_reload` becomes `reload`). This is an old problem in the tool. I put those files back; don't commit them if you run it.

## View-border lines
- None. No change to View.cs, WarView.cs or SideView.cs.

## For the joiner and lead
- Join after ages: "pits" waits for growth 2 (one work stood).
- Remake the icon sheet at the join.
- Crash check:
  - F12 Pit bugs near men.
  - Teach "pits", then on a bug-played war use Grow a Lych and Lie in wait.
  - Shell a tremor mark.
  - Save and load.
- Old v0.3.2 saves fail cleanly; every new array is read through a length check.

## Review fixes (after the reviewer's pass)
- **Vehicles' usual stops now count.** A comment had swallowed the two lines that count a stop (StoodN, StoodAt); they are back as code.
- **The man the player steers is never picked to haul** (he never hauls, so he only blocked a rescue slot).
- **A used way:** a sighting counts only after the square was quiet 30 s, whoever saw it (no more counts from two holders taking turns), and a gap over lych.seenWithin starts the count again. The Hive's copy takes the newer count, not the biggest ever. A square that is never quiet (a held position) counts once: that is a place, not a way.
- **Old saves:** the Uses counts are sized on first use, so the computer Hive places Lychs on an old save too.
- **After a load mid-pull** the haulers kept in a pull get their man again every quarter second, so the rescue goes on.
- **GAME_BIBLE 8.41:** "lurches into the pit" was wrong; the Lych comes up beside the hull. The "where it lies" row says what the count really is.
- **Numbers out of code** into hive.json lych (each with a settings line): walkMost 900, arrive 3, homeAt 8, holeAt 4, moveOn 10, fireFlush 0.85, missSpeed 3, missUp 40, backStep 10, wheelsWorth 1.5. Hunk in `V033Data.cs` (LychData gains them at the end, defaults as before).
