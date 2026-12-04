# SOLDIER: report

**State: done (4 Dec).** The battle shows the new soldiers in black, white and orange. Coffins, spade signs and the old soldiers are gone. Gravity is 8.83 from one place.
**Contracts (`Orders.cs`, `PlayPart.cs`): not touched.**

Pictures, `E:\Dirtside-data\out\soldier\`: `compare.png` (approved picture above, ours below, then the same men in Limekiln), `g_front.png` and `g_fight.png` (the trench), `g_far.png`, `g_all.png` (all eight schemes at once).

## What is there
- **Rifleman, machine gunner, sergeant, flame trooper.** Four models and looks; **the rules only use the first two.** About 7,500 to 8,000 / 1,770 / 225 triangles, the old skeleton and clips.
- **Clips:** the aim pose no longer looks up past a brim. Standing easy now holds the gun low, so the white chest shows.
- **Paint:** neutral grey models, masks, colours from `data/paint/schemes.json` (eight schemes). Change `wears` there, or set `DIRTSIDE_PAINT=Limekiln` (`all`: everyone different). In code: `PaintSchemes.Worn`, which can change while a battle runs.
  Each man has a number on his chest and his own wear. Painted bodies skip the bleaching, and `Earthy` never sees them.
- **Nothing falls back to WinterLine's man:** a person without files wears the rifleman (the factory's colonists do now).
- **Where the coffins stood:** sandbags, crates and shells. Signs on the gate, bell tower and hall are blank plates.
- **Gravity:** `Planet.Gravity` in `Dirtside.Sim`; every shader gets `GRAVITY`.
- `--live lineup` stands the soldiers up to be looked at.

## Beside the approved picture, honestly
- **Right:** helmet, white band, open face, two white slabs, dark bands, orange on his own left, quilted coat split behind, knees, shins, boxy guns, roll, drum, visor and bottle, apron.
- **Weaker:** the surface is cleaner, with fewer scratches, rust and dents. One young face for everybody. Boots are smooth. The gunner's belt is shorter. The sergeant holds his gun in both hands with the cleaver at his hip, because the shared clips need two hands. In sunlight the coat looks lighter than in the picture.
- **Plates go through each other** in some poses: the apron and the belly plate when a knee comes up.
- **From far** (130 m wide) only the orange sparks and dark bodies read. From 40 m the white reads too.

## Not done
- No `.gore.glb` for soldiers: their rules have no breakable parts, so it wasn't cheap.
- Emblems, struck-out numbers, other faces, patterns, the paint screen.
- The old ragdoll (`RagdollBake.cs`, only in WinterLine's test scenes, not in the battle) still uses its library's own gravity.
- The Vulkan checking layer isn't on this PC, so the new shader wasn't checked by it.

## Rebuild
`python tools/blender/humans/make_clips.py`, then Blender with `tools/blender/humans/build_soldiers.py -- --models soldier_rifle,soldier_gunner` (about 5 minutes, processor only). Shapes in `suit.py`, surfaces in `suit_paint.py`.
The face comes from the CC0 base body in `E:\Dirtside-data\downloads\human-base` (copied from the older project's folder, nothing downloaded).

## Tests
`SoldierTests` (new: masks, budgets, gravity, nothing rejected left) with the crowd, places, gore and emitter tests: 51 pass. `BattleTests`: 5 pass. The whole suite was not run.

## Edits that may meet others' work
`Live/LiveRun.cs` (one line and the usage text), `Gfx/ShaderLoader.cs` (GRAVITY), `Places/LayerTextures.cs` (Upload is shared now), `docs/BODIES.md` (one note), `data/battle/bastion.json`.
