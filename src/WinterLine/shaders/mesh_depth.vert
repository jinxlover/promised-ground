#version 450

// Instanced meshes, depth only: sun shadow cascades and the camera prepass.
#include "mesh_common.glsl"

invariant gl_Position;

layout(location = 0) out vec2 uv;

void main()
{
    uv = inUv;
    gl_Position = pc.viewProj * meshWorld();
}
