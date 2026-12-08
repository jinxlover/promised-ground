#version 450
// v0.1.3 (look, playtest #24): an ore lump: broken faces, grain through the rock, its ore's colour (planet.json, as on the map and the crates); smooth ore (coal) shines a
// little on its faces, and the faces turned up catch the ore's glint (extra.w), so dark ore reads on dark ground without a pale slab on top.
#include "lighting.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 grain;
layout(location = 2) flat in vec4 colour;
layout(location = 3) flat in vec4 extra;
layout(location = 0) out vec4 outColour;
void main()
{
    shadowBlockers = 4; shadowTaps = 6;
    vec3 n = normalize(cross(dFdx(worldPosition), dFdy(worldPosition))); if (dot(n, frame.camera.xyz - worldPosition) < 0.0) n = -n;
    float big = volumeGradientNoise(grain.xz * 0.9 + grain.y * 0.3), small = volumeGradientNoise(grain.zy * 3.7 + 11.0);
    vec3 albedo = colour.rgb * (0.70 + 0.45 * big) * (0.85 + 0.30 * small);
    // The faces turned to the sky are worn and dusty, and catch the glint.
    float up = smoothstep(0.35, 0.85, n.y);
    albedo = mix(albedo, max(albedo * 1.8, vec3(0.16, 0.155, 0.15)), up * extra.w);
    Surface s; s.albedo = albedo; s.geometricNormal = n; s.normal = normalize(n + (vec3(big, small, big * small) - 0.5) * 0.35);
    s.roughness = clamp(colour.w + (small - 0.5) * 0.15, 0.2, 1.0); s.metallic = 0.0; s.occlusion = mix(0.7, 1.0, smoothstep(-0.6, 0.6, n.y)); s.translucency = 0.0;
    outColour = vec4(shade(s, worldPosition), 1.0);
}
