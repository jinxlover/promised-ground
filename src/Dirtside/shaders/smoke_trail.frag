#version 450

// v0.3.10 (v0310-bugs-seen): the ribbon's light: white by the sun and the sky that fall on it, soft across, haze before it. It gives no light of its own, so at night it is nearly dark.
#include "lighting.glsl"

layout(location = 0) in float across;
layout(location = 1) in float thick;
layout(location = 2) in vec3 place;
layout(location = 3) flat in vec3 albedo;

layout(location = 0) out vec4 outColour;

void main()
{
    float soft = 1.0 - across * across;
    float a = clamp(thick * soft, 0.0, 1.0);
    if (a < 0.003)
        discard;
    vec3 light = frame.sunColour.rgb * 0.35 + mix(frame.groundColour.rgb, frame.skyColour.rgb, 0.65) * 0.9;
    outColour = vec4(hazed(albedo * light, place) * a, a);
}
