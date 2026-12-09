// Shared by fog_inject.comp, fog_integrate.comp and fog_apply.comp: the fog grid for far and old smoke (Render/FogGrid.cs).
// A grid over the picture, FOG_X x FOG_Y cells across and frame.fog.x slices deep, spaced evenly in log distance along each ray from
// FOG_NEAR to frame.fog.y metres. Smoke that has outlived its marched cloud, and smoke too far or too many for the 32 marched slots, is
// kept as soft puffs; each frame the puffs are poured into the grid, every cell is lit (the sun through the shadow cascades, so solid things
// cast shafts through it; the sky; fires; laser bolts), summed front to back along each ray, and laid over the picture by depth.
#ifndef FOG_COMMON_GLSL
#define FOG_COMMON_GLSL

#define FOG_X 128
#define FOG_Y 72
#define FOG_NEAR 2.0

struct FogPuff
{
    vec4 at;   // xyz centre, w radius (m)
    vec4 look; // rgb albedo, w extinction at the centre (1/m)
    vec4 more; // x seed, y how ragged (0..1), zw unused
};

layout(std430, set = 1, binding = 0) readonly buffer Puffs { FogPuff puffs[]; };
layout(set = 1, binding = 1, rgba16f) uniform image3D scatterGrid;    // rgb light scattered toward the camera per metre, a extinction (1/m)
layout(set = 1, binding = 2, rgba16f) uniform image3D summedGrid;     // rgb light gathered from the camera to the far side of the cell, a transmittance
layout(set = 1, binding = 3) uniform sampler3D summed;                // the same, filtered (fog_apply)
layout(set = 1, binding = 4) uniform sampler3D fogNoise;              // the volumes' tiling detail noise
layout(set = 1, binding = 5) uniform sampler2D sceneDepthFog;
layout(set = 1, binding = 6, rgba16f) uniform image2D sceneColourFog;
layout(set = 1, binding = 7) uniform sampler3D lastScatter;           // v0.1.6 (item 6): last frame's scatter grid, filtered (fog_inject keeps a share of it)

layout(push_constant) uniform FogPush
{
    vec4 params; // x puffs, y seconds (unused since v0.1.7: the noise drifts by frame.wind's travel), z share of last frame's grid kept (0: none), w unused
    vec4 wind;   // xyz wind (m/s)
    vec4 eye;    // xyz last frame's camera (picture place)
} fogPush;

float fogSlices() { return frame.fog.x; }

// Distance along the ray (m) at slice coordinate s (0 = FOG_NEAR, slices = frame.fog.y).
float fogDistance(float s) { return FOG_NEAR * pow(frame.fog.y / FOG_NEAR, s / fogSlices()); }

// Slice coordinate of a distance along the ray.
float fogSlice(float d) { return log(max(d, 1e-3) / FOG_NEAR) / log(frame.fog.y / FOG_NEAR) * fogSlices(); }

// The ray through a point of the picture (0..1), unjittered so the grid holds still.
vec3 fogRay(vec2 uv)
{
    vec4 farH = frame.invViewProjNoJitter * vec4(uv * 2.0 - 1.0, 1e-6, 1.0);
    vec4 nearH = frame.invViewProjNoJitter * vec4(uv * 2.0 - 1.0, 1.0, 1.0);
    return normalize(farH.xyz / farH.w - nearH.xyz / nearH.w);
}

#endif
