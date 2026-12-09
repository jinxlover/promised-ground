# v016-sim: artillery shares targets; spectate bugs press on; scripted economy in spectate

Plan items 4 and 10 (E:/Dirtside-data/v016-prep/00-plan.md). Built clean (whole solution). No tests or game runs (owner's rule).

## Done
- **4, guns share targets.** Pits, howitzer tanks and Sowers that pick their own target now count our guns already
  shelling near each crowd: a crowd is worth its size / (1 + shareWeight x guns on it within shareNear m). So each
  prefers a crowd nobody is on; a big crowd can still draw a second gun. Guns the player gave a target never choose,
  so they keep it (their shells still count for the others). The pits' old weaker rule (x0.75 per gun within 20 m)
  is replaced by this. The Spectate barrage uses the same rule: batteries and howitzer tanks are told one by one,
  each seeing who was told before it. Numbers: weapons.json fire.shareNear 35, fire.shareWeight 1 (in settings).
- **10a, bugs press on.** Cause: the Spectate script sent each wave nest once, at its spot on the front line. A nest
  under an attack order fights only what comes within 9-15 m of its bugs, so once its bit of line was beaten it
  stood there; nests at the line's ends, where its fire is thinnest, survived and heaped up there. Spectate nests
  are not the Hive's, so nothing moved them on. Fix in the script's bug orders: every 3 s a nest that reached its
  spot, or whose mark died/moved, goes at the nearest of our people within 150 m, else our nearest building within
  150 m, else the ship. Normal wars: not affected; there the Hive moves its own parties on (RunAttack).
  The ship: the Spectate battle already has one (every war lands it); nothing to add.
- **10b, scripted economy.** spectate.json `economy`: steps at set seconds, given as player orders (Research, Make
  at the ship, Build with whoever is free, Switch a works), so the game's rules decide cost, builders and time;
  a refused step is retried every second for 240 s. First plan: research artillery; 3 engineers, 2 labourers; wire
  in front of both line ends; a bunker at each end; a third trench line behind the howitzers (8 posts); 2 more
  engineers; gun works by the ship; it makes mortars; 4 new mortar pits. `replace`: every 10 s, posts whose squad
  is down to under 3 men are empty; a free rifle squad goes there, and the ship makes squads (at most 3 waiting).
  To make this possible the Spectate war now starts with the starter kit (like every war), and the ship beds 1000
  in this battle only (spectate numbers), since the laid-out army is far over the normal cap.

## Review fixes
- **Mortar step could never happen.** The works' switch now keeps looking all battle (not 240 s from 330 s), so a works
  finished late is switched to mortars. The battle lands with more goods so the plan can be paid without mines: iron
  600, copper 100, food 800 (ship room iron 800, food 1000), spectate only. Two more labourers at 185 s to crew the works.
- **Barrage put 12 pits on one strip.** A battery takes one order for all its pits. The script no longer orders the
  pits: they choose targets pit by pit, as in a war, under the new sharing rule. The script still aims the 4 howitzer
  tanks, shared the same way. Pits now only fire at crowds our squads report (as in a war), not anywhere in range.
- **Bunkers stood empty.** A bunker step can have one post (`squads: 1`); replace sends a free squad into it once it is
  finished, the way a player sends a squad onto a bunker. Both end bunkers now have one.
- **Numbers in code.** Step check interval, tries and nudge are now economy.every / tries / nudge in spectate.json.
  Rejected: the 10 m in the bunker build order. It only sets which way the building faces, not a distance in the game.

## Not proven
Nothing was run. Whether the economy steps actually go through (enough iron/copper/food in time; spots free) is
untested. View.cs not touched.

## Owner should look at (Spectate battle)
1. Shells from the pits/tanks land on several crowds, not all on one.
2. Bugs that beat a part of the line move on to the second line, guns, base and the ship; no heaps sitting at the ends.
3. Engineers walk out and put up wire at the line ends, two bunkers, a third line; new squads walk up to fill gaps.
4. Around 3-7 minutes: gun works by the ship, it makes mortars, then 4 new mortar pits fill (say if they never come).
5. Both end bunkers get a squad inside once built.
6. The pits still fire often enough now they pick their own targets (they need squads to report the bugs).
