# LOOP-WHOLE: the whole war, played by orders (second time, after the join)

**State: in progress (second run).** Copy E:/Dirtside-data/wt/loop-whole, branch loop/whole, on loop/base 009a089 (fast-forward, no clash).
Now with Engineers who really build, trench lines, bunkers, five research entries and a Hive that grows, fights and defends.
Logs: `E:/Dirtside-data/out/loop-whole/second/`.

## So far (updated as legs finish)
- **Try 1 (leg1.txt): the Hive never found us.** Woken at 1:11 by one squad 15 km from home; that squad died, the Hive forgot where it came from,
  and its scouts walked at most 16.5 km out in random directions and turned home after an hour (about 11 km). The ship is 17 km away.
  6 hours of nothing: 14,480 bugs, 0 attacks, ship untouched. **Fault of hive; fixed small** (see Fixed).
- Also in try 1, the scripted player's own fault: one iron mine, 8,000 shells made, every works stood still for want of iron. Player fixed.
- **Try 2 (A.txt, B.txt): the war is real.** An hour after waking with no attack, the player pushes the depot chain out anyway (2:12).
  The Hive answers every step: lone depots, the road, the gun pit, the staging area; 7 attacks by 7:00, up to 1,538 bugs in 14 nests.


---

# The first time (before the join), kept for comparison

**State: done. The war was won by orders alone at 15:57 of game time, and lost (by doing nothing) at 2:32.** But it was won
against a Hive that does almost nothing, so **the demo is not ready** as LOOP.md means it (see "Not reached").
Copy E:/Dirtside-data/wt/loop-whole, branch loop/whole, from loop/base 05d77a4. Nothing pushed, nothing left running.

**Try it:** `Dirtside.Tool whole [--seed 1] [--hours H] [--wall MIN] [--keep FILE] [--from FILE] [--lose] [--look]`
(`src/Dirtside.Tool/WholeTool.cs`). A scripted player looks every 10 game seconds at what our side may know and gives orders.
No cheats. It runs in legs (`--keep`, `--from`) so no single run goes over 15 minutes. Logs: `E:/Dirtside-data/out/loop-whole`
(`cleanA.txt`, `cleanB.txt`: the war that counts; `lose.txt`).

## The war that counts (standard planet, seed 1, headquarters 17.0 km apart, 4 threads)
| Game time | Step |
|---|---|
| 0:00 | Landed. Copper found 0.4 km away. Mines on iron and nitre, an ammunition works, a farm, a depot ordered. A bank line (180 m, 300 m out) ordered to Engineers |
| 0:01 | All of that stands (outlines rise by themselves) |
| 0:22 | Artillery researched; gun works ordered |
| 0:26 | First howitzer made |
| 0:27 | One squad sent to 1.5 km of the Hive to shoot at what it finds |
| 1:08 | **The Hive is awake** |
| 2:36 | The attack reaches the ship (125 bugs within 2.5 km, rising to 1,936) |
| 3:01 | First gun truck made |
| 3:48 | **Attack held**: no bugs within 2.5 km; ship at 97.7%. Lost on the way: the gun works, mines, trucks, both first gun trucks, the Engineers |
| 3:52 | **Depot chain** every 2.5 km stands to 0.9 km from the Hive (all 7 depots rose within 4 minutes) |
| 3:54 | Eight howitzer pits 650 m from the Hive; a depot 760 m from it so they can draw shells |
| 4:38 | Howitzers fire at the Hive until told |
| **15:57** | **The Hive falls. Won.** |
| 2:32 (second war) | Wake the Hive at once and do nothing: **the ship falls. Lost.** |

Every hour (ms a tick, times as fast, MB kept / in all, Hive health, bugs):
1: 0.42, 120x, 224/263, 100%, 4,000 · 2: 0.80, 63x, 421/460, 100%, 3,967 · 3: 1.10, 45x, 452/498, 100%, 3,299 · 4: 0.97, 51x, 470/534, 100%, 57 ·
5: 0.92, 54x, 475/535, 93% · 6: 0.79, 63x, 475/534, 82% · 7: 0.77, 65x, 73% · 8: 0.79, 63x, 66% · 9: 0.81, 62x, 57% · 10: 0.78, 64x, 478/536, 53% ·
11: 0.80, 62x, 493/578, 45% · 12: 0.79, 63x, 39% · 13: 0.81, 62x, 26% · 14: 0.81, 61x, 18% · 15: 0.82, 61x, 494/573, 8%.
Memory stops growing after hour 4. PC time: 9.8 + 5.7 = **15.5 minutes** for the whole war (two legs), a little over LOOP.md's 15.

## Fixed here (small)
1. **The first howitzer pit in a war crashed the game** (`BattleSim.Men.cs`, `Served`): gun crews looked up their gun as if they were the last groups, but in a war the gangs of workers and trucks come after them. Index out of range for howitzers; mortar crews looked at the wrong gun. One line. Old battle unchanged (7AF4A401445AFBE1).
2. **A depot chain carried 100 shells at a time down its whole length** (`BattleSim.War.Haul.cs`, one expression): every depot kept its own share before passing anything on, so only one packet moved. Now a depot passes on what the depots behind it ask for. Shelling the Hive went from about 5% of its health in 13 hours to 5 to 13% an hour. `supply --chain`: crates at 8 km after 30 min (was 40). Its truck-killing check picked a truck hauling on another line beside it; it now finds the line that was really cut (cut, healed after 118 s).
- Tests after the fixes: War and Save rule tests 21 of 21 (EverythingIsSavedOrMarked among them), `supply --chain` passes, old battle the same on 1, 3, 10 threads.

## Not reached by orders: faults of the tracks that own them
- **hive (not joined): the war is not the war of LOOP.md.** The Hive grows nothing and sends its nests at the ship once; after that 46 to 57 bugs are left on the whole planet for 12 hours. Nothing defends the Hive, so eight howitzers 650 m away shell it down without a fight. No "largest battle of the war" at the end, no nests over the planet, no tenth-hour front. **This is why the demo isn't ready.**
- **build: Engineers build nothing.** Outlines rise by themselves anywhere, 16 km out in bug land, in 30 s, with nobody there. The Engineers were all killed at 3:48 and the war never needed them again. The "trench line" is an earth bank that appears at once; there is no trench line or bunker kind. Research has one entry.
- **works: a depot in the middle kept "full" (Want 100) passed nothing on** at all; the chain stood still. Probably cured by fix 2 (a depot now passes on what is asked behind it); not checked again.
- **Ammunition and depots near guns:** a pit draws only within 250 m of a depot, and a howitzer reaches 700 m. My first last depot was 251 m from the pits and they had no shells for 8 hours. A player sees only "No shells". Not a fault of the rules, but the panel could say "no depot within 250 m".
- The gun trucks (made, sent to the front, held there) never fired at the Hive's walls: rifles and machine guns don't hurt buildings (`AimsAtWall` is empty). Only artillery brings a headquarters down.

## For the joiner
- No contract changed. Shared files touched: `BattleSim.Men.cs` (one line, joint's), `BattleSim.War.Haul.cs` (one expression, works'). New: `WholeTool.cs`, one line in `Program.cs`; `SupplyTool.cs` check made sturdier.
- The scripted player wasted iron on 67 howitzers (its cap looked at the wrong count) and stood every works still once at 0:00 when the ship's iron ran out. Neither changes the steps above.
- Same war, same orders: the first 10 hours were played twice (an early leg and the clean leg) with the same step times.
