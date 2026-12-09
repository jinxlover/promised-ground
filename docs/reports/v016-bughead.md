# v016-bughead: the Tunnel bug's grown plough (plan item 8)

**Which bug:** the Tunnel bug (`bug_bier`), not the Shield bug. I looked at both: the Shield bug's digging shields are its arms.
The Tunnel bug had a flat two-board plough (`plough_l`/`plough_r`) standing in front of its face, plus two separate cheek shells.
That was the plate "layered over a face". Before pictures: `E:/Dirtside-data/v016-bughead/before/b/`.

**Status:** done.

- Register first: GAME_BIBLE 8.26 (head shield, lip, cheek lobes, mouth under the shield). 8.17's Tunnel bug line points to it.
- The stuck-on plough and cheek shells are gone. The head itself now grows from its round crown (under the first back plate) into a
  broad spade of shell, like a scarab's head: one surface, no seam. It has a notched lip with the jaws showing through the notch, a worn
  pale edge with an iron-fed band behind it, cheek lobes swept back with a ridge between the eyes, and a seam across the brow.
  Eyes moved to the shield's back corners. Feelers now come out from under the lobes.
- Code: `tools/blender/bugs/bier.py` (spade), `anatomy.py` (head() takes an optional reshaping step and LOD rows; other bugs are unchanged),
  `paint.py` (iron edge colour on head shell, only where a piece asks for it).
- Rebuilt with `build.py bier` (full, with occlusion). Triangles 30792 / 5500 / 922 (within the giant-bug limits 40000 / 8000 / 1000).
- Rig: same 40 joints. Only the feeler roots moved (from the old face to under the lobes). Clips turn joints only, so they were not rebuilt.
  Kill sockets are unchanged (jaw, grips).
- Gore: the head still tears off as one piece, shield included.

**Review stills (Blender, no game run):** `E:/Dirtside-data/v016-bughead/final/` (sheet, face, lods, gore, game).

**Not proven:** how it looks in the game's light and camera, and in motion (dig, charge, burrow, kills). Nothing was run in the game.
A man held in the jaws during a kill move may still touch the shield's lip at the sides of the notch (the old plough had the same problem).

**For the owner to look at:** a Tunnel bug up close in a war or Spectate battle: the face, the charge, and a kill.

No tests or checks were run (owner's rule).
