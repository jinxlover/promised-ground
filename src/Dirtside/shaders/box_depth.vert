#version 450
#include "box_common.glsl"
invariant gl_Position;
void main() { vec3 worldPosition = iAt.xyz + turned(corner()); gl_Position = pc.viewProj * vec4(worldPosition, 1.0); }
