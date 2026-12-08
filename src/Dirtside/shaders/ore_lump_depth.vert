#version 450
// v0.1.3 (look, playtest #24): an ore lump in the prepass and the sun's shadows (the same sum as ore_lump.vert).
#include "box_common.glsl"
#include "ore_lump_common.glsl"
invariant gl_Position;
void main() { vec3 unit; vec3 l = lumpLocal(unit); gl_Position = pc.viewProj * vec4(iAt.xyz + turned(l), 1.0); }
