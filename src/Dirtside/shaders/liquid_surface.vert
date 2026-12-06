#version 450
// The liquid's surface over each drawn block (Build 5, liquid-look W3): a grid at the fine cells' middles, height = ground + depth. Where a cell is dry its corner sinks under
// the ground, so the edge falls between a wet corner and a dry one and the fragment shader cuts it there.
#include "lighting.glsl"
#include "liquid_common.glsl"
layout(push_constant) uniform Push { mat4 viewProj; vec4 info; } pc; // info: x first drawn block, y cells a vertex step, z vertices a side
layout(location = 0) out vec3 world;
layout(location = 1) out vec3 normal;
layout(location = 2) out vec4 liquid; // depth above the cut (m), juice share, age (minutes), speed (m/s)
layout(location = 3) out vec2 map;

float topAt(ivec2 cell, ivec2 fallback, out vec4 v)
{
    if (fineState(cell) == 0) cell = fallback;
    int i = fineIndex(cell); v = fineCells[i]; return fineGround[i] + v.x;
}

void main()
{
    ivec4 b = drawBlocks[int(pc.info.x) + gl_InstanceIndex]; int side = int(pc.info.z), stepCells = int(pc.info.y);
    ivec2 at = ivec2(gl_VertexIndex % side, gl_VertexIndex / side) * stepCells, block = ivec2(b.y, b.z) * BLOCK_CELLS, cell = block + min(at, ivec2(BLOCK_CELLS - 1));
    ivec2 want = block + at; if (fineState(want) != 0) cell = want; // the far edge takes the next block's first cells when it is there
    vec4 v; float top = topAt(cell, cell, v), ground = fineGround[fineIndex(cell)];
    vec4 e; float tx = topAt(cell + ivec2(stepCells, 0), cell, e), tw = topAt(cell - ivec2(stepCells, 0), cell, e), tz = topAt(cell + ivec2(0, stepCells), cell, e), ts = topAt(cell - ivec2(0, stepCells), cell, e);
    float wet = v.x - 0.0015;
    map = (vec2(cell) + 0.5) * FINE_CELL;
    world = vec3(map.x - lp.origin.x, wet > 0.0 ? top : ground - 0.05, map.y - lp.origin.y);
    normal = normalize(vec3(-(tx - tw), 4.0 * FINE_CELL * float(stepCells), -(tz - ts)));
    liquid = vec4(wet > 0.0 ? wet : -0.01, v.y, v.z, v.w);
    gl_Position = pc.viewProj * vec4(world, 1.0);
}
