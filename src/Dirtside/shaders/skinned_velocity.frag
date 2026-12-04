#version 450

// Depth prepass of moving meshes plus the velocity target: previous minus current screen position in pixels
// (Render/Velocity.cs is the CPU reference). Cut-outs match mesh_depth.frag / mesh.frag exactly.
#define SKIN_SET 1
#include "mesh_common.glsl"
#include "skinned_common.glsl"

layout(set = 0, binding = 0) uniform sampler2D albedoMap;

layout(location = 0) in vec2 uv;
layout(location = 1) flat in float fade;
layout(location = 2) in vec4 currentClip;
layout(location = 3) in vec4 previousClip;

layout(location = 0) out vec2 outVelocity;

void main()
{
    if (fade < 1.0 && fadedOut(fade))
        discard;
    if (pc.material.x > 0.0 && cardAlpha(albedoMap, uv) < pc.material.x)
        discard;
    vec2 now = currentClip.xy / currentClip.w;
    vec2 before = previousClip.xy / previousClip.w;
    outVelocity = (before - now) * 0.5 * skinFrame.screen.xy;
}
