# v0.3.11 ground (issue 143)

Branch of worktree `E:/Dirtside-data/wt/v0311-ground`. State: built, 0 errors, no new warnings; all 243 shaders compile fresh (broken once on purpose: caught); the numbers load. **Never run on the card: the picture and the card's time are still to be looked at.**

## What was wrong, what changed
| Seen | Cause | Mended |
|---|---|---|
| Bright white patches on trodden and shelled ground | **Shine, not colour.** The mud's picture is made wet (roughness 0.52, lifted to 0.60 to 0.62 before the light) and is laid on all trodden ground, dry or not. Since v0.3.8 ground keeps its whole shine up to roughness 0.68. So by a low moon (or sun) opposite the eye it mirrored the light | Dry trodden mud is matte (0.88), damp mud keeps its gloss close up. From about 9 cm a pixel no ground but standing water is smoother than 0.80 (`farMatte`, ground and trenches) |
| Their square edges | Far ground is shaded once per 2x2 or 4x4 pixels, but v0.3.8 kept its edges 1.5 **pixels** wide, narrower than such a block: all or nothing. The dug ground's layer was read at one point of the block | Edges 1.5 **blocks** wide. The layer is read over the whole block, its slope and height too. Where every pixel is shaded the edges are as before |
| Spires' shadows in separate squares at 420 m | One ray at the middle of a 4x4 block | Two rays a 4x4 block; two more only where neighbours don't agree. 2x2: one, and two more at edges. The block takes its share of shadow |
| Airstrip lost in the dark | Lamps were out unless an aircraft needed that piece, and their baked light is a few corners of the model from afar | Whole and mended pieces burn low all night (0.3 of full), full where an aircraft needs them. Both lamps of a piece light its planks and stone in `place.frag`, also where it is drawn cell by cell (a patched piece nearer than 350 m): no point light taken |

New numbers: `look.strip.lampLow` 0.3, `lampLight` 30 (Airstrips and hangars).

## Measured or read
- **Worked out with the game's own light formula** (`E:/Dirtside-data/v0311-prep/ground/shine.py`), beside plants at 1: looked at from 40 degrees up, trodden mud by a moon 20 degrees up **about 7 before, 1.4 damp and 1.0 dry after**; by day sun about 6.5, then 1.3 and 1.0. A lower look is worse: from 25 degrees about 20 before, 1.9 and 1.1 after. (The first 10.6 took roughness 0.52; the checker found that `wetten` lifts it to 0.62 first.) In the picture m02_30s a plain patch measures 7 times the plants; in m10, with the moon aside, the patches are gone. So it fits.
- **Shadow, the same steps on the processor** (`shadow.py`, `shadow.png`): before, the picture of m07 exactly; after, one line fading to its tip. Rays a block for one thin shadow: 4x4 1 to 2.1, 2x2 1 to 1.06. A battlefield full of shadows has more edges, so more: not measured.
- Read only: everything else, and the cost below.

## Cost on the card (read, not measured)
- 2x2 blocks on dug ground: 4 reads of the soil instead of 1, two noise reads less. From 0.4 m a pixel: up to one read less.
- Ground from 0.45 m a pixel: the second copy of the plants' picture isn't read (two big reads less).
- One more ray per 16 pixels in the farthest ground, and two at shadow edges.
- Lamps: a few sums on the strip's own pixels. Near ground: no new code but the matte sum.
- The far ground's shader holds one more copy of the ray. **To measure:** "terrain" at 300 m over the shelled line and at 420 m over the strip, against v0.3.10 (2.65 to 3.06 ms in `proof.log`).

## Open
- **The owner's call:** the plan and GAME_BIBLE said the strip's lamps burn only while something rolls or lands, because light draws bugs. The rules have no such drawing, so a low light costs nothing in the game. `lampLow` 0 is the old dark. GAME_BIBLE's two lines say it as it is now.
- A broken piece is dark unless an aircraft needs it.
- The pale squares along the trenches' lips (m10_line, moon aside) are dug pale tephra: colour, not shine. Their edges get the same softening; their paleness is as it was designed.
- In first person, far bumps turned from a low light can trace their sun ray twice (here and for the light through the plants): a small cost, not mended.
- Pictures to take again: m02_30s, m04_line, m06_rocket_bug, m07_strip, m01_strip, and one by day toward the sun.
- Dried blood and juice of the near stain layer (`gore_stain.frag`, roughness up to 0.62) shine by their own formula; not looked into.
- The Billygoat's lamp as a solid white cone (the same issue) isn't this lane's.

## The checker's changes (read and built; shaders compiled, broken once on purpose)
- A mended piece stays "patched" for good and is drawn in cells within 350 m, so it would have stayed a dark gap in the lit strip for the rest of the battle. Now lit like the rest.
- The far ground's smoke and cloud shade was worked out for pixels that are never drawn (helpers); skipped again, as before this lane.
- The "before" numbers of the shine corrected, here and in the shader's comment.

## For DEV_NOTES
- `lightingSunGiven` worked out by a caller: keep `lightingHelper()` round the smoke and the clouds, or triangle edges pay for nothing.
- A strip's piece has three drawings (whole model, far model, cells within `look.strip.near`): what one gets, all need. A cell's place on its piece is in Tint.yz, below 0 in Tint.x when it is turned half round.
- **A rough surface under 0.68 shines in full** (`look.light.sheenFrom`): look at a new texture's own roughness (blue of `*_n.png`). `ashmud_n` and `mud_n` are 0.52; notes that say the ground's textures are 0.84 to 0.97 forget the mud.
- White ground at night: compare pictures with the moon opposite and aside before touching colours. If it goes with the moon, it is shine.
- `dFdx` in `ground.frag` runs from block to block where the rate image is 2x2 or 4x4. Divide by `shadeRate` for what is measured in pixels (texture levels, line widths), never for the width of an edge.
- TAA can't smooth inside a 4x4 block: its colour box there has one colour. What must be soft has to be soft within one frame.
- `lightingSunGiven` takes a shadow worked out before `shade()`; with rays it must hold smoke and clouds too.
- Shaders without the card: a small program that loads `Dirtside.dll`, sets `APP_CONTEXT_BASE_DIRECTORY` to the build folder and calls `ShaderLoader.CompileAll(folder, null, true)` (`E:/Dirtside-data/v0311-prep/ground/compile`).
