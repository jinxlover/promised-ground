#version 450

// v0.3.10 (v0310-picture): an aircraft's camera prepass: depth, and how far it moved on the screen since the last frame (previous minus current, pixels), for TAA.
#include "lighting.glsl"
#include "air_common.glsl"

layout(location = 5) flat in float fade;
layout(location = 6) in vec4 nowClip;
layout(location = 7) in vec4 beforeClip;

layout(location = 0) out vec2 outVelocity;

void main()
{
    if (fade < 1.0 && airFaded(fade))
        discard;
    outVelocity = (beforeClip.xy / beforeClip.w - nowClip.xy / nowClip.w) * 0.5 * frame.screen.xy;
}
