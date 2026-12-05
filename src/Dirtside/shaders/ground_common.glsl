// The ground's data for every ground shader (set 1): the squares, untouched heights and kinds, what was done to them, the textures.
// C# side: Ground/GroundTiles.cs and GroundPass.cs.
#ifndef GROUND_COMMON
#define GROUND_COMMON

layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 origin; // xy picture origin wrapped to 512 m (detail textures), zw whole (large patterns)
    vec4 misc;   // grass and stones: x instances a cell, y first cell. Land: x 1 / the map's width (0: no map), y how dark the unseen is. All: z radians a pixel, w 1 in a shadow map
} pc;

struct Patch
{
    vec4 place;  // xy corner, z width, w distance where it has its parent's shape
    vec4 layers; // x base layer, y change layer (< 0 none), zw corner in the base layer (grid steps)
    vec4 change; // xy corner in the change layer (texels), z change texels a metre, w base grid steps a metre
};

layout(set = 1, binding = 0) uniform sampler2DArray baseHeights;  // r32f, one texel a grid step
layout(set = 1, binding = 1) uniform sampler2DArray baseKinds;    // road, water, wet, bare
layout(set = 1, binding = 2) uniform sampler2DArray changeShape;  // rise (m), distance to a trench line (m)
layout(set = 1, binding = 3) uniform sampler2DArray changeSoil;   // bare earth, pressed flat, burnt, chalk
layout(set = 1, binding = 4, std430) readonly buffer Patches { Patch patches[]; };
layout(set = 1, binding = 5) uniform sampler2D groundTextures[11]; // grass, clods, chalk, mud, planks: colour + height, normal + rough + occlusion; noise
layout(set = 1, binding = 6) uniform sampler2D landMap;  // the whole land, north up, as it is shown (Ground/LandMap.cs)
layout(set = 1, binding = 7) uniform sampler2D landSeen;
#define NOISE groundTextures[10]

#define BASE_BORDER 3
#define BASE_TEXELS 72.0
#define CHANGE_TEXELS 264.0
// Earth.cs: FloorHalf, TopHalf, TrenchDepth
#define TRENCH_FLOOR 0.62
#define TRENCH_TOP 0.86
#define TRENCH_DEPTH 1.7

float baseAt(Patch p, ivec2 v) { return texelFetch(baseHeights, ivec3(v + ivec2(p.layers.zw) + BASE_BORDER, int(p.layers.x)), 0).r; }

// Untouched height anywhere in a patch (m metres from its corner), between grid points.
float baseBetween(Patch p, vec2 m)
{
    vec2 g = m * p.change.w; vec2 f = floor(g); ivec2 v = ivec2(f); g -= f;
    return mix(mix(baseAt(p, v), baseAt(p, v + ivec2(1, 0)), g.x), mix(baseAt(p, v + ivec2(0, 1)), baseAt(p, v + ivec2(1, 1)), g.x), g.y);
}

vec3 changeUv(Patch p, vec2 m) { return vec3((p.change.xy + m * p.change.z) / CHANGE_TEXELS, p.layers.y); }
vec3 kindUv(Patch p, vec2 m) { return vec3((m * p.change.w + p.layers.zw + float(BASE_BORDER) + 0.5) / BASE_TEXELS, p.layers.x); }

// Slow changes of the grass's colour over the land; the blades and the mat below them use the same.
// seenFrom: metres a pixel covers (0: close by). From far off the fine part is only its mean, or it would show as a grid.
vec3 grassTone(vec2 whole, vec2 wrapped, float wet, float seenFrom)
{
    float texels = log2(max(seenFrom, 1e-4) * float(textureSize(NOISE, 0).x));
    float wide = textureLod(NOISE, whole / 1370.0, max(texels - 10.4, 0.0)).r, field = textureLod(NOISE, whole / 211.0 + 0.3, max(texels - 7.7, 0.0)).g, near = mix(textureLod(NOISE, wrapped / 32.0, max(texels - 5.0, 1.0)).g, 0.5, smoothstep(0.15, 0.6, seenFrom));
    float dry = clamp(0.5 + (wide - 0.5) * 1.0 + (field - 0.5) * 0.75 + (near - 0.5) * 0.7 - wet * 0.6, 0.0, 1.0);
    // Ash olive, between a darker damp green and last year's straw.
    return mix(mix(vec3(0.385, 0.385, 0.31), vec3(0.52, 0.49, 0.415), smoothstep(0.05, 0.55, dry)), vec3(0.64, 0.555, 0.43), smoothstep(0.55, 1.05, dry));
}
#endif
