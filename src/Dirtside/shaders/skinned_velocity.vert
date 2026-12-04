#version 450

// Skinned meshes in the camera's depth prepass, which also writes the velocity target (skinned_velocity.frag):
// this frame's and last frame's unjittered clip positions, from this and last frame's pose and model matrix.
#define SKIN_SET 1
#define MESH_SKINNED 1
#include "mesh_common.glsl"
#include "skinned_common.glsl"

invariant gl_Position;

layout(location = 0) out vec2 uv;
layout(location = 1) flat out float fade;
layout(location = 2) out vec4 currentClip;
layout(location = 3) out vec4 previousClip;

void main()
{
    SkinnedInstance instance = skinnedInstance();
    vec4 world = skinnedWorld(instance);
    uv = inUv;
    fade = instance.params.z;
    currentClip = skinFrame.viewProjNoJitter * world;
    previousClip = skinFrame.prevViewProj * skinnedPreviousWorld(instance);
    gl_Position = pc.viewProj * world;
}
