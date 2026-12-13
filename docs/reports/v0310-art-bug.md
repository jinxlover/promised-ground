# v0.3.10 art: the Rocket bug (its own name Snuffer)

Branch `upstairs/v0310-art-bug` from `5fa35370`. Plan: `E:/Dirtside-data/v0310-prep/20-aircraft-plan.md` 6, 8.4, 9. Register: GAME_BIBLE 8.55 (written before the model), 8.10, 4.1; BUG_INDUSTRY 3.
**State: the art is done. Nothing in `src/` or `data/` was touched, and the game was not run:** everything below was seen in Blender, coloured by the game's own sums (`look_snuffer.py`), not in the game.
`30-contract.md` names no files for this bug, so these names stand.
**After the review (12 December):** every point was a real fault and is fixed; see "The review" at the end.

Review sheets: `E:/Dirtside-data/v0310-art/bug/sheets/` (1 views, 2 close and size, 3 near, middle and far, 4 darts and marks, 5 moves).

## Files
Game axes: X ahead, Y up, Z its right. Metres.

| File | True size | Levels (triangles) | Frame |
|---|---|---|---|
| `bug_snuffer.glb`, `.gore.glb`, `.body.json`, set 2048 | body 4.6 long (4.9 with feelers), back plates to 1.9 high, 2.3 across the plates, 3.5 claw to claw; about 5 tall with stalks up | 15,598 / 4,746 / 924 (budget 16k / 5k / 1k) | feet at 0, faces +X. 48 joints, the most allowed |
| `held_dart.glb`, `.body.json`, set 1024: carried, fins flat | 2.2 long, 0.20 thick | 966 / 188 (plan 1,000 / 200) | foot at 0, lies along **+X** |
| `held_dart_bud.glb`, `.body.json`, set 512: growing | 0.90 long, 0.16 thick | 345 / 72 | the same |
| `round_dart.glb`, set 1024: in flight, fins out, tail open | 2.3 long, 0.52 across the fins | 998 / 200 | nose along **+Z**, origin at its middle, as every round (`FxRounds`) |
| `round_dart_spent.glb`, set 1024: split, hollow, on its salt | 2.3 by 1.6, 0.27 high | 998 / 190 | on the ground, Y up |
| `bug_snuffer_<clip>.wlanim`, 19 of them | | | 30 a second |

There are no impostors: none of our bugs has one. Far off they use the third level, and so does this. The plan gives it no nest (it is grown at the Great Comb), so none was made. The carcass is the body held at the end of a death clip plus the gore file, as for every bug.

## Sockets (`bug_snuffer.body.json`)
Stem 1 is its far left, 4 its far right (z -0.75, -0.25, +0.25, +0.75).

| Socket | Joint | Point on the joint | What for |
|---|---|---|---|
| `dart_1` .. `dart_4` | `stalk_N_b` | 0.46, 0, 0 | Where a dart's foot sits. Draw `held_dart` here with **no turn** (`Prop(..., Quaternion.Identity)`), as the Mourner's stone |
| `steam_1` .. `steam_4` | `stalk_N_b` | 0.26, 0, 0 | The slits: white steam out sideways at the launch |
| `root_1` .. `root_4` | `stalk_N_a` | 0, 0, 0 | The hinge; its two bladders lie 0.33 behind it, on `abd_a`. The weak spot, and where it boils over |
| `load`, `mouth` | `plate_3`, `head` | | As on every bug (a Medbug's seat; where it is fed) |
| `grip_l`, `grip_r`, `jaw` | `arm_l_c`, `arm_r_c`, `head` | in the file | As on every bug |

## Moving parts
| Part | Joint | Axis and range |
|---|---|---|
| Four stems | `stalk_N_a` (hinge, x -1.36, height 1.74 outer, 1.85 inner), `stalk_N_b` (the bend, 0.40 further) | Up about the side axis: 1.14 rad at the hinge and 0.34 at the bend, 85 degrees in all. All in the clips |
| Jaws, palps, feelers, five plates, legs, two working limbs | the bugs' shared names | In the clips. The ragdoll's 16 bodies all have their joints; the stems ride `abd_a` |

## Clips
| Act | Clip | Seconds | What |
|---|---|---|---|
| Idle, Walk (1.4 m/s), Run (2.6), Strike, Flinch, Emerge | the same names | | Stalks lie in their forks and knock a little |
| Burrow | `dig_in` | 2.6, holds | Standing to dug in |
| Lift | `rise` | 2.8, holds | Stalks up one by one, 1 to 4 |
| Aim | `aim` | 4.0, loop | Dug in, all up |
| Fire, Fire2, Fire3, Fire4 | `launch_1` .. `launch_4` | 1.8, holds | **The dart leaves at 0.80 s:** hide `held_dart` on that stem, start `round_dart` at `dart_N`. Starts and ends on `aim`'s first frame |
| SetDown | `stand_down` | 2.8, holds | Stalks down, feet out, standing |
| Reload | `reload` | 3.0, loop | Dug in, stems half up, being fed |
| Work | `work` | 4.8, loop | At home: treading salt and spores into the ash, one stem listening |
| Dead, Dead2, Dead3 | `die`, `die_b`, `die_c` | 3.8, 4.0, 3.8 | On its belly; on its side; **`die_c` is the bladders boiling over** and starts dug in with stalks up. In all three the four stalks go limp and fall until something holds them: the ground, the back, or one another. **Let the clip play to its end** before the body is frozen: the last stalk lands about 3 s in |

**Growing a dart** (90 s), g from 0 to 1. Scale and place only, no new code for the mesh:
- g under 0.4: `held_dart_bud`, scale 0.25 + 0.75 g / 0.4, at `dart_N`.
- then t = (g - 0.4) / 0.6: `held_dart`, scale 0.82 + 0.18 t, moved back down the stem by 0.86 (1 - t) along -X of the joint. It slides up out of the hollow stem.
- An empty stem stays up as a stump, so the candles standing are the darts ready. No joint needs driving for it.

## For the code tracks
- **Choose the act yourself** for Fire (which stem) and Dead (3 when it boils, or when killed with stalks up): left alone, the crowd picks by the body's number. If it dies dug in, `die` and `die_b` start standing.
- `bodies.json` needs its row (plan 9) and its back point: `{"name": "bug_snuffer", "ahead": 0.262, "up": 1.716}` (from `backs.py`; run it after adding the row). A clinging Medbug sits between stalks 2 and 3.
- Its shell look is always its own dark brown copper (`looks` plain and copper).
- `FxRounds.Models` needs `round_dart`, and `round_dart_spent` drawn as a lying thing. Their Diffuse alpha is 1 everywhere, so nothing glows. The salt paste on the spent one is part of the model. The last soft whitening round it is for the game: a white ground mark about 3 m across, its middle 0.4 m ahead of the model's origin.
- If a body dies with stems already empty, the clips still fit: an empty stem lies where its stalk would have led it.
- The ragdoll drives 16 bodies and the stems only ride `abd_a`. Under the ragdoll they keep the turns of the frame it took over from, so for this bug let the death clip finish, or drive the stems' turns from the clip.
- The stems are in the gore file (`stalk_1` .. `stalk_4`) but are not named as breakable parts. To make them so: `B.known = B.extra` in `snuffer.py`, and the rules must know bits 12 to 15.
- `bug_names.json` and `interface.json` still need its words.

## Pictures
`card.bug.snuffer` (field book), `card.make.snuffer` (the bug player's tile), `mark.snuffer` (the sighting on both maps), `mark.dart`, `mark.dart_grow` (its panel). The sheet was made again here. **After the art branches are joined, run `python tools/icons/make_icons.py` once more:** each branch has its own `atlas.png`.

## Building it again
`python tools/run.py --max 12 -- python tools/blender/bugs/build.py snuffer`, then `anim.py snuffer`, `dart.py`; cards: `render_cards.py -- bug.snuffer make.snuffer`; pictures to look at: `look_snuffer.py`.

Shared tools changed, by adding only: `paint.py` (copper green, salt, clear skins, the stalk's wax), `extras.py`, `build.py` (can be imported; a piece only the far levels have shades nothing), `anim.py` (a step after the body is placed, used only if a kind asks), `check_assets.py` (its budget; a dart's fins may share texture). The other bugs were not rebuilt.
What touches the ground is worked out in `snuffer_ground.py`, not posed by hand. A death takes a minute or two to make.

## Checked
`check_assets.py` passes all seven model files. Its other failures were there before. Every file in `release_needs.txt` for this bug exists. Planted feet slide 0 mm.
**Not checked:** anything in the running game, frame rate, the third level's look at the game's real switch distance.

Measured by skinning the written clips on flat ground (lowest point; minus is under):

| | Pads | Head | Stalks |
|---|---|---|---|
| Dug in, rising, aiming, launching | -0.01, planted | clear | 0.37 m or more between any two |
| Work | -0.02 at the hardest press | 0.00 | |
| Walk, run, idle, reload | 0.05 or more clear | clear (reload: touches, 0.00) | |
| The three deaths, at the end | -0.01 | 0.00 to +0.04 | each lies on the ground, the back or another stalk; never closer than 0.21 at rest (0.19 for a moment while `die_b` falls; a dart is 0.20 thick) |

Claws go 0.05 in. In `die` a shoulder's underside is pressed 0.07 in, hidden under the chest.

## The review
| Found | Done |
|---|---|
| Working limbs cut off in the middle and far models | A shoulder piece in both, the upper arm's end closed, a wrist in both. The legs had the same fault (no hip, open knees, a splinter for a foot): mended too. So was a hole in the tail in the middle model |
| Far bladders float | All eight are there now, small and sunk in the yoke |
| Dead bodies sink; pads miss the ground | Pads and chin are solved to the ground, in every clip |
| Dead stalks stand in the air, two pass through each other | They fall as dead weight and stop on what they meet. The clips are about a second longer for it |
| Wrist, feelers | A red wrist sunk into both parts, a rounded cuff; a socket, a narrowing first piece, a round knuckle with the second piece starting inside it |
| Pads have claws, salt unseen | No claws: three broad round lobes, 0.46 m across, white on the front, the sides and the shin |
| Bladders like orange plastic | Brown resin and pale grey straw, dark in the middle and lighter at the edge, a liquid line, vessels, dregs; sizes and fullness differ. The darts' sacs are the same resin with no line |
| Spent dart | A thick wet middle, round tongues, drops, crumbs, no corner; six peels 0.7 to 1.1 m long, fanned open round the dark hollow |
| Over budget | 998 / 200 and 998 / 190 |
| Marks | Drawn again: the bug from the side with four tall stalks; a slanted stalk with its red strip and fins; a red bud in its cup under a dashed outline. Looked at in 32, 24 and 16 pixels |

Rejected: none.
