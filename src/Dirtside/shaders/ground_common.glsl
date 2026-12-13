// The ground's data for every ground shader (set 1): the squares, untouched heights and kinds, what was done to them, the textures.
// C# side: Ground/GroundTiles.cs and GroundPass.cs.
#ifndef GROUND_COMMON
#define GROUND_COMMON

layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 origin; // xy picture origin wrapped to 512 m (detail textures), zw whole (large patterns)
    vec4 misc;   // grass and stones: x instances a cell, y first cell. Land: x 1 / the map's width (0: no map), y how dark the unseen is. All: z radians a pixel, w 1 in a shadow map;
                 // v0.3.8 (G23): in the colour and depth passes w is look.soil.nearDepth instead, the near relief's reach (m; ground_near.frag reads it)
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
layout(set = 1, binding = 8) uniform sampler2D glowMap;  // v0.3.7 (F21): where cracks glow, 256 x 256, north up as landMap (Ground/LandMap.cs Glow)
#define NOISE groundTextures[10]
// v0.3.8 (speed back, ground P5): the noise texture's width, so no pixel asks the card for it (textureSize). GroundPass.NoiseTexels; the game stops at load if
// noise.png is another size.
#define NOISE_TEXELS 512.0

#define BASE_BORDER 3
#define BASE_TEXELS 72.0
#define CHANGE_TEXELS 264.0
// Earth.cs: FloorHalf, TopHalf (the depth is war.json digIn.depth: the trench mesh carries it, along.z)
#define TRENCH_FLOOR 0.62
#define TRENCH_TOP 0.86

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
    float texels = log2(max(seenFrom, 1e-4) * NOISE_TEXELS);
    float wide = textureLod(NOISE, whole / 1370.0, max(texels - 10.4, 0.0)).r, field = textureLod(NOISE, whole / 211.0 + 0.3, max(texels - 7.7, 0.0)).g, near = mix(textureLod(NOISE, wrapped / 32.0, max(texels - 5.0, 1.0)).g, 0.5, smoothstep(0.15, 0.6, seenFrom));
    float dry = clamp(0.5 + (wide - 0.5) * 1.0 + (field - 0.5) * 0.75 + (near - 0.5) * 0.7 - wet * 0.6, 0.0, 1.0);
    // Ash olive, between a darker damp green and last year's straw.
    return mix(mix(LOOK(LOOK_GRASS_DAMP), LOOK(LOOK_GRASS_MID), smoothstep(0.05, 0.55, dry)), LOOK(LOOK_GRASS_STRAW), smoothstep(0.55, 1.05, dry));
}

// ---- Build 5 (item 32, look-wire W4): where the planet is alive at landing. The same sum as Ground/GroundNumbers.cs Living.At, so the near ground, the far land map,
// the motes and the volcanic districts agree. From the land only: wet valleys, river banks and lakes alive (fungus), high dry ground dead (ash, basalt).
float lifeHash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return float(n >> 8) / 16777216.0; }
float lifeNoise(vec2 p, float size, uint salt)
{
    p /= size; vec2 f = floor(p), t = p - f; ivec2 i = ivec2(f); t = t * t * (3.0 - 2.0 * t);
    float a = lifeHash(uint(i.x) * 73856093u ^ uint(i.y) * 19349663u ^ salt), b = lifeHash(uint(i.x + 1) * 73856093u ^ uint(i.y) * 19349663u ^ salt);
    float c = lifeHash(uint(i.x) * 73856093u ^ uint(i.y + 1) * 19349663u ^ salt), d = lifeHash(uint(i.x + 1) * 73856093u ^ uint(i.y + 1) * 19349663u ^ salt);
    return mix(mix(a, b, t.x), mix(c, d, t.x), t.y);
}
// The sum that decides it, before the cut at 0.5 (v0.3.8, G13: the open ground widens the cut to the pixel, so its edge never follows the kinds' grid).
float livingSum(vec2 whole, float height, float wet, float water)
{
    float wide = lifeNoise(whole, 1900.0, 0x51u), mid = lifeNoise(whole, 420.0, 0xA3u), high = clamp((height + 20.0) / 190.0, 0.0, 1.0), shore = (water - 0.5) * 32.0;
    return 0.5 + (wide - 0.5) * 1.1 + (mid - 0.5) * 0.45 + wet * 0.45 + 0.35 * smoothstep(-14.0, -4.0, shore) - (high - 0.35) * 0.7 + (frame.lookGround.x - 0.5) * 1.6;
}
// 0 dead, 1 alive. whole: the land's own place (m); height (m); wet and water from the land's kinds.
float living(vec2 whole, float height, float wet, float water) { return smoothstep(0.42, 0.58, livingSum(whole, height, wet, water)); }
// Ratio of two look colours, so a colour equal to the one it replaces changes nothing.
vec3 lookRatio(vec3 a, vec3 b) { return a / max(b, vec3(1e-4)); }

// v0.3.8 (shore, G21): the one gust field, for the grass and the glowing plants alike, so a field moves together: gusts 64 m across walking over the land the way the
// one wind blows (frame.wind), 0 in a lull to 1.5 in a gust. wrapped: the place, wrapped as the detail textures are. Moved from ground_grass.vert (v0.1.7, item 6).
float gustAt(vec2 wrapped)
{
    float gust = textureLod(NOISE, (wrapped - frame.wind.zw * 5.8) / 64.0, 0.0).g;
    return gust * gust * 1.5;
}
// v0.3.10 (v0310-picture): the air our aircraft's fans throw down, outward over the ground from under each: which way and how hard at this place (picture metres, x and z), in running rings.
// own: 0..1, so that no two blades beat together. Nothing is asked where no such aircraft is near the view.
vec2 craftWash(vec2 at, float own)
{
    vec2 sum = vec2(0.0);
    for (int i = 0; i < 4; i++)
    {
        vec4 w = frame.craftWind[i]; if (w.w <= 0.0) break;
        vec2 d = at - w.xy; float off = length(d), r = off * w.z; if (r >= 1.0) continue;
        sum += d / max(off, 0.4) * w.w * (1.0 - r * r) * (0.75 + 0.25 * sin(frame.camera.w * 15.0 - off * 1.7 + own * 2.0));
    }
    return sum;
}
#endif
