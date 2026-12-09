#version 450

// v0.1.6 (shells): a round's camera prepass: depth, and how far it moved on the screen since the last frame (previous minus current, pixels), for TAA.
#include "lighting.glsl"

layout(location = 7) in vec4 nowClip;
layout(location = 8) in vec4 beforeClip;

layout(location = 0) out vec2 outVelocity;

void main() { outVelocity = (beforeClip.xy / beforeClip.w - nowClip.xy / nowClip.w) * 0.5 * frame.screen.xy; }
