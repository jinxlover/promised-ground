#version 450

// Depth only: alpha-tested twig cards cut out exactly as mesh.frag does (same uv, same derivatives in the prepass).
#include "mesh_common.glsl"

layout(set = 0, binding = 0) uniform sampler2D albedoMap;

layout(location = 0) in vec2 uv;
layout(location = 1) flat in float fade;

void main()
{
    if (fade < 1.0 && fadedOut(fade))
        discard;
    if (pc.material.x > 0.0 && cardAlpha(albedoMap, uv) < pc.material.x)
        discard;
}
