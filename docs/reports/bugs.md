# bugs: the first three bugs

**Job:** `bug_hurrier`, `bug_shoveller`, `bug_bier`: model, textures, rig, clips, gore pieces, to `docs/BODIES.md`. Then, if time: `bug_porter`, `bug_biter`.

## How it works (`tools/blender/bugs/`)
Every piece of a bug (plate, leg segment, jaw, spike, muscle) is a curved surface with two coordinates. The same surface is sampled coarsely for the game
mesh (three levels) and at one point per texel for the fine version, so textures line up exactly and there are no bake errors.
| File | What |
|---|---|
| `kit.py` | Surfaces, noise, packing, tangent-space normals, .glb writer |
| `paint.py` | Shell, chitin, flesh, bone, eye: fine relief, colour, roughness |
| `hurrier.py`, ... | The shapes and the joints of one bug |
| `build.py` | geometry, occlusion (Blender), textures, export |
| `look.py` | Blender: turntable and game-camera pictures from the exported files |
| `anim.py` | Clips: legs solved to planted feet, `.wlanim` |

## Progress
- [x] Hurrier: model (5,988 / 1,246 / 216 triangles, 40 joints), textures, gore, 11 clips. Exported and loadable; being polished
- [ ] Shoveller: first version made - [ ] Bier: first version made
- [ ] check_assets budgets - [ ] `--inspect` views

## To know
- Extra variants are listed as `"others"` in `body.json` (Strike: `strike_b`, Dead: `die_b`), as the crowd track reads them.
- `.gore.glb` uses the body's own texture set. Small edit in `MeshPass.OwnSetFolder` so `<kind>.gore` finds it.
- Pictures are in `E:/Dirtside-data/out/bugs/`. Work files in `E:/Dirtside-data/blender/bugs/`.

## Stand-ins and unfinished
See the end of this file when finished.
