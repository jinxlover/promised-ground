#version 450

// v0.1.6 (shells): the streak's light: brightest at the round, gone at the end of its seconds, soft across. Premultiplied with alpha 0: it only adds light, as a beam does.
#include "lighting.glsl"

layout(location = 0) in float across;
layout(location = 1) in float along;
layout(location = 2) flat in vec4 light;

layout(location = 0) out vec4 outColour;

void main()
{
    float head = 1.0 - clamp(along, 0.0, 1.0);
    float k = head * head * (1.0 - across * across);
    outColour = vec4(light.rgb * light.w * k, 0.0);
}
