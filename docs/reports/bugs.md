# bugs: the first bugs

**Done:** `bug_hurrier`, `bug_shoveller`, `bug_bier`, and from the workers' sheet `bug_biter`, `bug_porter`: models with three levels, textures, rigs, clips,
torn pieces, `body.json`, all to `docs/BODIES.md`. Seen working in the crowd track's own renderer (a temporary copy): `--live yard` and a battle of 2,600.

| | Triangles | Joints | Clips |
|---|---|---|---|
| Hurrier | 5,988 / 1,234 / 216 | 40 | 10: idle, walk 1.6, run 5, strike, strike_b, flinch, emerge, work, die, die_b |
| Shoveller | 11,846 / 2,730 / 308 | 40 | the same ten: walk 2.2, run 4.2 |
| Bier | 37,488 / 6,808 / 870 | 40 | the same ten: walk 1.4 (three feet down), run 2.8 |
| Biter | 5,908 / 1,292 / 232 | 40 | the same ten: walk 1.6, run 3.8, its own work (biting ore off) |
| Porter | 5,836 / 1,408 / 244 | 41 | no die_b (the basket), plus lift; `basket` is a thirteenth part |

**Look at:** `E:/Dirtside-data/out/bugs/`: `beside_the_sheet.png` (concept left, ours right), `live_b.png`, `yard_all_b.png`, `inspect/` (our renderer), `bug_*_die_b.png`, `bug_*_emerge.png`.

## How it works (`tools/blender/bugs/`)
Every piece is a curved surface with two coordinates. It is sampled coarsely for the game mesh and once per texel for the fine version, so the maps line up exactly.
`kit.py` surfaces, noise, atlas, normals, .glb - `anatomy.py` legs, heads, plates, sickles, shields - `paint.py` relief and colour - `hurrier.py shoveller.py bier.py worker.py biter.py porter.py` the bugs
- `finish.py` torn pieces, body.json - `build.py <bug>` (2 minutes, processor only; `--draft`, `--count`) - `anim.py <bug>` clips - `look.py` pictures in Blender. `heavy.py`: movement of the big ones.
A new bug is about 60 lines of numbers on this kit. **It replaces Blender sculpting and baking by our own code;** Blender does the occlusion and the pictures.

## For the others
- Clip variants are `"others"` in `body.json`, as the crowd reads them. Feet are solved to the ground; the exporter fails if a planted foot slides.
- The Bier's sockets: `rider_1..4`, `smoke_1..2` are joints (plates), not exact points. The chimneys and the six young clinging to it are part of their plate and go with it.
- `check_assets.py`: budgets, parts as whole joints, clips matching the skin, a torn piece for every part; its self-test breaks a bug three ways.

## Edits outside my files
`MeshPass.OwnSetFolder` (`<kind>.gore` uses the body's textures), `Inspect.cs` (any body with its own `_idle` clip), `check_assets.py`.

## Not finished, not tested
- **Model textures need about 1.3 GB, the old limit is 0.8.** The WinterLine truck and soldiers are most of it and failed before; our five take 0.31. Whoever drops the old models settles it.
- The Bier has 97 texels a metre: right for the game's view, soft in a close-up. `build.py bier --size 4096` fixes that for 256 MB.
- Left and right legs share textures. Breathing slits are painted and the body moves, but the slits don't open and close (clips can only turn joints).
- Close up, legs and jaws show their facets: the triangle budget. Feet don't reach for uneven ground. The old snow scene was the only ground to judge on.
- Torn pieces were seen in Blender, not yet flying in the gore track. Nobody but me has judged the look.
