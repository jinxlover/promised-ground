#version 450
// v0.1.2 (night W1, B4 3): the glowing plants. By day a dull lilac-grey fungus of the approved palette (the fungus caps' colour, greyed). At night their glow masks light
// soft blue-lilac (look plantGlow, look.day.plantGlow), breathing slowly, each plant out of step with the next. Light they give off themselves only: no point lights.
#include "lighting.glsl"
#include "ground_common.glsl"
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 colour;     // x cavity, y how far up, z the glow mask, w breath phase
layout(location = 3) flat in float tone;
layout(location = 0) out vec4 outColour;
void main()
{
    shadowBlockers = 4; shadowTaps = 6;
    vec3 n = normalize(worldNormal); if (!gl_FrontFacing) n = -n;
    vec3 g = normalize(cross(dFdx(worldPosition), dFdy(worldPosition))); if (dot(g, frame.camera.xyz - worldPosition) < 0.0) g = -g; if (dot(n, g) < 0.0) n = -n;
    vec3 cap = LOOK(LOOK_FUNGUS_CAP), grey = vec3(dot(cap, vec3(0.3333)));
    vec3 albedo = mix(cap, grey, 0.45) * (0.8 + 0.4 * tone) * mix(0.75, 1.1, colour.y) * frame.lookColour[LOOK_FUNGUS_CAP].w; // v0.3.7 (F50): look plantDay (by day they read as white specks)
    float grain = texture(NOISE, worldPosition.xz * 1.7 + worldPosition.y * 0.9).g; albedo *= 0.8 + 0.4 * grain;
    // v0.3.8 (shore, G20): how much light comes through follows the part: thin cap edges and fronds high up let a low sun through, stems low down hardly (colour.y how
    // far up, each plant a little its own). shade()'s light through thin things (the light track) reads it.
    float thin = clamp(mix(0.2, 0.9, smoothstep(0.2, 0.8, colour.y)) * (0.85 + 0.3 * tone), 0.0, 1.0);
    Surface s; s.albedo = albedo; s.normal = n; s.geometricNormal = g; s.roughness = 0.62; s.metallic = 0.0; s.occlusion = clamp(colour.x, 0.35, 1.0); s.translucency = thin;
    rtBias = rtGroundBias(worldPosition); // RT: a plant stands in the ground
    vec3 lit = shade(s, worldPosition);
    // The glow: only as the night falls, in step with the rules' night; seen through the same haze as everything else.
    float breath = 0.72 + 0.28 * sin(frame.camera.w * (0.35 + 0.2 * tone) + colour.w), glow = colour.z * frame.night.x * frame.night.z * breath;
    if (glow > 0.0001)
    {
        float through = clamp(dot(hazeKeep(worldPosition), vec3(0.3333)), 0.0, 1.0); // v0.2 (Step 2a): was hazed(1) - hazed(0), the same
        lit += frame.plantGlow.rgb * glow * 0.9 * through;
    }
    outColour = vec4(lit, 1.0);
}
