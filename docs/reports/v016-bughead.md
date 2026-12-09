# v016-bughead: the Tunnel bug's grown plough (plan item 8)

**Which bug:** the Tunnel bug (`bug_bier`), not the Shield bug. I looked at both: the Shield bug's digging shields are its arms.
The Tunnel bug had a flat two-board plough (`plough_l`/`plough_r`) standing in front of its face, plus two separate cheek shells.
That was the plate "layered over a face". Before pictures: `E:/Dirtside-data/v016-bughead/before/b/`.

**Status:** done, review fixes in.

- Register first: GAME_BIBLE 8.26 (head shield, lip, cheek lobes, mouth under the shield). 8.17's Tunnel bug line points to it.
- The stuck-on plough and cheek shells are gone. The head itself grows from its round crown (under the first back plate) into a
  broad spade of shell, like a scarab's head: one surface, no seam. Two low cutting lobes with a square notch between them, arched
  high over the jaws; worn pale edge, iron-fed band behind it; cheek lobes swept back with a ridge between the eyes.
- Code: `tools/blender/bugs/bier.py` (spade, charge clip), `anatomy.py` (head() takes an optional reshaping step and LOD rows; other
  bugs unchanged), `paint.py` (iron edge colour on head shell, only where a piece asks for it).
- Triangles 30792 / 5500 / 922 (giant-bug limits 40000 / 8000 / 1000). Same 40 joints; kill sockets unchanged; body file unchanged
  (byte for byte: parts, joints and sockets did not change). Gore: the head still tears off as one piece.

**Review fixes (second pass):**
1. Lip too low for motion: fixed. The lip is raised; the head's lowest point at rest is 0.37 m again (as the old plough). In walk,
   run, strike, flinch and the kills it now dips about as the old head did (at most a quarter metre, about as far as the feet sink).
   The charge clip buried the head over a metre (the old plough did too): its head-down pitch and drop are eased so the lip skims
   the ground (now 0.24 m at the deepest bob). Charge clip rebuilt.
2. Painted seam across the brow: removed. No line across the face now.
3. Held man passing through the shield (Shake kill, he is held at the jaws): fixed by the shape. The notch is wider and arched up
   over the jaws, so the space where his chest, head and arms hang is clear of shell (measured on the surface: none left there).
- Not changed: the death clip (shared by all heavy bugs) drives the head into the ground on purpose ("the head ploughs in"); it did
  so before too. The dig clip (Work) also puts the head and arms into the ground, as digging.

**Review stills (Blender, no game run):** `E:/Dirtside-data/v016-bughead/final/` (sheet, face, lods, gore, game) and
`E:/Dirtside-data/v016-bughead/motion/` (charge, Shake kill, others).

**Not proven:** the game's light and camera; the held man in the real Shake kill (his baked clip was not rebuilt; the jaw socket did
not move, so it should not need it).

**For the owner to look at:** a Tunnel bug up close in a war or Spectate battle: the face, the charge (the lip should skim, not
sink), and a Shake kill on a man in a trench (he should hang in the arch, not through the shell).

No tests or checks were run (owner's rule).
