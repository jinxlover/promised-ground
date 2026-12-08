// The liquid's data on the card (Build 5, liquid-look W3; C# side src/Dirtside/Liquid/LiquidGpu.cs). One descriptor set, bound as set 1 by the liquid's own passes and as
// set 2 by the ground. Define LIQUID_SET before including to choose.
//   coarse: the rules' copy as our side last saw it, one metre cells in a window of 1024 x 1024 round the camera (wrapping)
//   fine:   the card's own flow, quarter-metre cells in a window of 1024 x 1024 (256 m) round the camera (wrapping), run in blocks of 64 x 64 that are wet
#ifndef LIQUID_COMMON_GLSL
#define LIQUID_COMMON_GLSL
#ifndef LIQUID_SET
#define LIQUID_SET 1
#endif
// Only the flow (liquid_flow.comp, which defines LIQUID_WRITES) writes the fine cells and their flux; every other stage only reads them. Validation, 2026-12-08: a vertex
// stage may not have a writable storage buffer without vertexPipelineStoresAndAtomics, which this game does not turn on.
#ifdef LIQUID_WRITES
#define LIQUID_FINE_ACCESS
#else
#define LIQUID_FINE_ACCESS readonly
#endif

#define FINE_SIDE 1024
#define FINE_CELL 0.25
#define BLOCK_CELLS 64
#define BLOCK_SLOTS 16
#define COARSE_SIDE 1024

layout(set = LIQUID_SET, binding = 0, std430) readonly buffer LiquidParams
{
    vec4 coarse;   // xy the coarse window's lowest cell (map metres), z 1 when anything is there, w the stain that reads as full (litres a m2)
    vec4 step;     // x seconds a step, y pull times pipe, z loss a step, w seconds since the war began (the rules' liquid clock)
    vec4 rules;    // x sets from (minutes), y sets after, z flow left once set, w film that stays put (m)
    vec4 origin;   // xy the map point that is the picture's origin, z time (s), w steps a frame
    vec4 plumes;   // x plumes, y seconds a plume shows, z its length (m), w how many fine blocks are drawn
    vec4 fine;     // xy the fine window's lowest cell (cells), zw its far corner (cells)
} lp;
layout(set = LIQUID_SET, binding = 1, std430) readonly buffer LiquidCoarse { uvec2 coarseCells[]; };   // packHalf2x16(volume m3, juice share), packHalf2x16(age minutes, 0)
layout(set = LIQUID_SET, binding = 2, std430) readonly buffer LiquidSoil { uint soilCells[]; };       // unorm: soaked share, stain share of full, juice share of the stain, seen
layout(set = LIQUID_SET, binding = 3, std430) LIQUID_FINE_ACCESS buffer LiquidFine { vec4 fineCells[]; };                // depth (m), juice share, age (minutes), speed (m/s)
layout(set = LIQUID_SET, binding = 4, std430) LIQUID_FINE_ACCESS buffer LiquidFlux { vec4 fluxCells[]; };                // outflow m3/s to +x, -x, +z, -z
layout(set = LIQUID_SET, binding = 5, std430) readonly buffer LiquidGround { float fineGround[]; };    // ground height of each fine cell (m)
layout(set = LIQUID_SET, binding = 6, std430) readonly buffer LiquidSlots { ivec4 slots[]; };         // per block slot: block x, z, state (0 empty, 1 flowing, 2 held as last seen), ground ready
layout(set = LIQUID_SET, binding = 7, std430) readonly buffer LiquidRun { ivec4 runBlocks[]; };       // blocks that flow this frame: slot, block x, z, 1 when new
layout(set = LIQUID_SET, binding = 8, std430) readonly buffer LiquidDraw { ivec4 drawBlocks[]; };     // blocks drawn: slot, block x, z, vertex step
layout(set = LIQUID_SET, binding = 9, std430) readonly buffer LiquidPlumes { vec4 plumeAt[]; };       // pairs: x, z, strength 0..1, juice share; seconds when, into-water x, z, 0

int slotOf(ivec2 block) { return (block.y & (BLOCK_SLOTS - 1)) * BLOCK_SLOTS + (block.x & (BLOCK_SLOTS - 1)); }
int fineIndex(ivec2 cell) { return (cell.y & (FINE_SIDE - 1)) * FINE_SIDE + (cell.x & (FINE_SIDE - 1)); }
// 0 nothing there, 1 flowing now, 2 held as last seen.
int fineState(ivec2 cell)
{
    ivec2 b = cell >> 6; ivec4 s = slots[slotOf(b)];
    return s.x == b.x && s.y == b.y ? s.z : 0;
}

// The rules' copy at a cell (map metres, floored): volume, juice share, age; false outside the window.
bool coarseAt(ivec2 c, out vec3 v)
{
    v = vec3(0.0); ivec2 o = ivec2(lp.coarse.xy), d = c - o;
    if (lp.coarse.z <= 0.0 || any(lessThan(d, ivec2(0))) || any(greaterThanEqual(d, ivec2(COARSE_SIDE)))) return false;
    uvec2 u = coarseCells[(c.y & (COARSE_SIDE - 1)) * COARSE_SIDE + (c.x & (COARSE_SIDE - 1))];
    v = vec3(unpackHalf2x16(u.x), unpackHalf2x16(u.y).x); return true;
}
vec4 soilAt(ivec2 c)
{
    ivec2 d = c - ivec2(lp.coarse.xy);
    if (lp.coarse.z <= 0.0 || any(lessThan(d, ivec2(0))) || any(greaterThanEqual(d, ivec2(COARSE_SIDE)))) return vec4(0.0);
    return unpackUnorm4x8(soilCells[(c.y & (COARSE_SIDE - 1)) * COARSE_SIDE + (c.x & (COARSE_SIDE - 1))]);
}
// Between cell middles, for the ground: soil (soaked, stain, stain's juice, seen) and the liquid (volume, juice share, age, 1 where inside the window).
void coarseBetween(vec2 map, out vec4 soil, out vec4 wet)
{
    vec2 g = map - 0.5; ivec2 i = ivec2(floor(g)); vec2 f = g - vec2(i);
    vec4 s00 = soilAt(i), s10 = soilAt(i + ivec2(1, 0)), s01 = soilAt(i + ivec2(0, 1)), s11 = soilAt(i + ivec2(1, 1));
    soil = mix(mix(s00, s10, f.x), mix(s01, s11, f.x), f.y);
    vec3 a, b, c, d; bool in_ = coarseAt(i, a); coarseAt(i + ivec2(1, 0), b); coarseAt(i + ivec2(0, 1), c); coarseAt(i + ivec2(1, 1), d);
    wet = vec4(mix(mix(a, b, f.x), mix(c, d, f.x), f.y), in_ ? 1.0 : 0.0);
    // The juice share of a cell where nothing lies says nothing: take it from the wet ones.
    float wa = step(1e-5, a.x), wb = step(1e-5, b.x), wc = step(1e-5, c.x), wd = step(1e-5, d.x), w = wa + wb + wc + wd;
    if (w > 0.0) wet.y = (a.y * wa + b.y * wb + c.y * wc + d.y * wd) / w;
}
// Inside the fine window's drawn area (where the card's own surface stands).
bool inFine(vec2 map)
{
    vec2 cell = map / FINE_CELL;
    return all(greaterThanEqual(cell, lp.fine.xy)) && all(lessThan(cell, lp.fine.zw));
}
#endif
