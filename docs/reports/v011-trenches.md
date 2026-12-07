# v0.1.1 track: trenches (wave 1), items 17 and 18

## Done
**Item 17, squads' own foxholes.** Why they were wrong: each pit was laid at a pair of the men's posts, running "across the way the squad faces".
When the men did not stand in a row across that facing (a column, a ring, men snapped to cover) the pits lay across the row of men and the men
looked along the row. A pit within 4 m of the one before was also refused, so every other pit was missing (the gaps). And a squad walked back
towards the ship faced the ship: it dug in with its back to the bugs.
- Pits now go **end to end in one row across the squad's front**, long side along the row, through the middle of the squad. The dug ground is one
  continuous line from the first spadeful. Men go into the pits in their order along the row (no crossing), two to a pit.
- **Every man faces the squad's front.** The front: towards bugs it sees; else the way it faces, unless that is back towards where it would fall
  back to (the ship), then away from there.
- **Joining the next line:** a row end within `digIn.joinNear` (6 m) of another of our trench lines (another squad's foxholes, a trench) gets a short
  joining piece dug through to it by the end pit's men.
- Once all is dug and the squad stays `digIn.joinAfter` seconds, the row becomes one trench line at once (its ground is dug already; no second
  digging as before). A squad that leaves keeps what it dug as plain trench.

**Item 18, men standing beside a trench.** Why: a trench takes a man every 1.6 m; who didn't fit was sent "3 m behind it", which is on the heaped
earth of the lip, and the cover search there liked the heap. Now:
- When a line is full the rest go on along the lines joined to it (any dug line within 7 m of an end), then any dug line within 10 m.
- Who still has no place takes the nearest other cover off the lip (`RestSpot`), else the nearest free ground off the lip.
- No man is ever posted on a lip (off a trench floor but within 3.1 m of it): the cover searches (`Best`, `Snap`, the open-ground posts) skip it.

## Lines outside my files (smallest change each)
- `src/Dirtside.Sim/Battle/BattleSim.Hands.cs` (`Best`, `Snap`) and `BattleSim.Orders.cs` (`PostsInCover`): one condition each, skip a lip spot.
- `data/battle/war.json` digIn: new key `joinNear: 6`, note text. `data/battle/settings.json`: its line ("Foxholes join a trench within (m)").
- No View.cs or other joint changed. New query `Footing.Lip(x, z)` (my file).

## Checks (`tests/Dirtside.Sim.Tests/V011TrenchTests.cs`, about 10 s together)
1. A dug-in squad's pits touch end to end and run along the row, across its front. Failed on the old code (3 pits, gaps).
2. Walked home in a column and dug in, every man within 45 degrees of the front, and the front not towards the ship. Failed on the old code.
3. Eleven sent to a trench with room for 11: all 11 in it. Broken on purpose (men 1.6x further apart): 7 in, failed.
4. Eleven sent to a trench with room for 8 and a trench joined beyond it: all 11 in a trench, none on a lip. Failed on the old code (3 left beside it).
Also updated `B5BuildersTests.ASquadInTheOpenDigsFoxholesThatJoin` for the new join; B5Builders and B3Cover pass.

## Please try this in the game
- Walk a squad somewhere open and wait: one straight dug line across its front, men in it looking out (also after walking it back towards base).
- Put two squads side by side a few metres apart: their lines join.
- Send a squad to a short trench: the ones who don't fit go along a joined trench or to other cover, never on the heaped edge.

## Questions for the owner
- "Face the enemy / the way the squad faces": I take the way the squad faces, except never back towards the base; bugs in sight win.
- The squad's men who don't fit and find no cover at all stand on open ground just behind the lip. Should they instead dig their own pits
  lengthening the trench?

## Review (wave 1)
Read the whole diff against the owner's words for items 17 and 18. Pits end to end across the front, long side along the row, men facing the front,
joining to the next line, the "3 m behind" cause of men on the lip: all there and in full. Two defects fixed:
- **A man could still pick a lip under fire.** Self-care's own cover search (`BattleSim.SelfCare.cs`, `Cover`) did not skip the lip, so a man in the
  open taking cover could still go to the heaped edge of a trench. It now skips it as the other searches do (one condition; a file outside this track).
- **A squad that tried to dig in and could not lay a single pit still had its facing turned** every second (`q.Face` was set before any pit was laid).
  It is set now only once a pit is laid.
Built; the four V011TrenchTests pass.
