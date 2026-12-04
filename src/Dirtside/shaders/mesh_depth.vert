#version 450

// Instanced meshes, depth only: sun shadow cascades and the camera prepass.
#include "mesh_common.glsl"

invariant gl_Position;

layout(location = 0) out vec2 uv;
layout(location = 1) flat out float fade;

void main()
{
    uv = inUv;
    fade = inParams.z;
    gl_Position = pc.viewProj * meshWorld();
}
