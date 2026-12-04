#version 450
#include "lighting.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 colour;
layout(location = 0) out vec4 outColour;
void main()
{
    shadowBlockers = 4; shadowTaps = 5;
    Surface s; s.albedo = colour.rgb * mix(0.75, 1.15, colour.a); s.normal = normalize(normal); s.geometricNormal = vec3(0.0, 1.0, 0.0);
    s.roughness = 0.62; s.metallic = 0.0; s.occlusion = mix(0.62, 1.0, colour.a); s.translucency = 0.9;
    outColour = vec4(shade(s, worldPosition), 1.0);
}
