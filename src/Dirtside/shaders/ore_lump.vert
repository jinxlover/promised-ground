#version 450
// v0.1.3 (look, playtest #24): an ore lump (ore_lump_common.glsl).
#include "box_common.glsl"
#include "ore_lump_common.glsl"
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 grain;
layout(location = 2) flat out vec4 colour;
layout(location = 3) flat out vec4 extra;
void main()
{
    vec3 unit; vec3 l = lumpLocal(unit); worldPosition = iAt.xyz + turned(l); grain = unit * 3.0 + lumpHash(lumpSeed() + 5u) * 40.0; colour = iColour; extra = iHalf; gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
