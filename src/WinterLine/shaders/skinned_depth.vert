#version 450

// Skinned meshes, depth only: the sun shadow cascades (with mesh_depth.frag).
#define SKIN_SET 1
#define MESH_SKINNED 1
#include "mesh_common.glsl"
#include "skinned_common.glsl"

invariant gl_Position;

layout(location = 0) out vec2 uv;
layout(location = 1) flat out float fade;

void main()
{
    SkinnedInstance instance = skinnedInstance();
    uv = inUv;
    fade = instance.params.z;
    gl_Position = pc.viewProj * skinnedWorld(instance);
}
