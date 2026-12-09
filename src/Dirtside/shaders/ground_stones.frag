#version 450
#include "lighting.glsl"
#include "ground_common.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 bodyPosition;
layout(location = 2) in vec4 colour;
layout(location = 0) out vec4 outColour;
void main()
{
    shadowBlockers = 4; shadowTaps = 6;
    vec3 n = normalize(cross(dFdx(worldPosition), dFdy(worldPosition))); if (dot(n, frame.camera.xyz - worldPosition) < 0.0) n = -n;
    vec4 grain = texture(NOISE, bodyPosition.xz * 0.11 + bodyPosition.y * 0.07);
    Surface s; s.albedo = colour.rgb * (0.65 + 0.7 * grain.g); s.geometricNormal = n; s.normal = normalize(n + (vec3(grain.g, grain.b, grain.r) - 0.5) * 0.7);
    s.roughness = 0.88; s.metallic = 0.0; s.occlusion = clamp(0.75 + 0.35 * colour.a, 0.4, 1.0); s.translucency = 0.0;
    rtBias = rtGroundBias(worldPosition); // RT: a stone sits in the ground
    outColour = vec4(shade(s, worldPosition), 1.0);
}
