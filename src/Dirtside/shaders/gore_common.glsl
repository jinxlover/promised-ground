// Shared by every gore pass. Set 0 is the frame (lighting.glsl), set 1 all gore data (src/Dirtside/Gore/GoreGpu.cs).
// "map" is a position on the map; world = map minus goreP.origin.xy, as the picture uses it.
#include "lighting.glsl"

struct GorePiece { vec4 posScale; vec4 quat; vec4 prevPos; vec4 prevQuat; float chance; uint shell; float wet, birth; }; // prevPos.w: human; shell: colour (square root) and roughness
struct GoreDrop { vec4 fromBirth; vec4 speedLife; vec4 shape; };        // shape: radius, drag, chance, human
struct GoreWeb { vec4 fromBirth; vec4 speedLife; vec4 reachDrag; vec4 sideWidth; vec4 carryChance; vec4 more; }; // more: human, tear
struct GorePuff { vec4 fromBirth; vec4 speedLife; vec4 shape; };
struct Stamp { float x, z, radius, birth; vec2 along; float amount; uint code; };

layout(set = 1, binding = 0) readonly buffer GoreParams { vec4 origin; vec4 layer[3]; vec4 heights; vec4 view; } goreP;
layout(set = 1, binding = 1) readonly buffer GorePieces { GorePiece pieces[]; };
layout(set = 1, binding = 2) readonly buffer GoreVisible { uint visible[]; };
layout(set = 1, binding = 3) readonly buffer GoreDrops { GoreDrop drops[]; };
layout(set = 1, binding = 4) readonly buffer GoreStrings { GoreWeb strings[]; };
layout(set = 1, binding = 5) readonly buffer GoreSheets { GoreWeb sheets[]; };
layout(set = 1, binding = 6) readonly buffer GoreStamps { Stamp stamps[]; };
layout(set = 1, binding = 7) uniform sampler2D stainA;
layout(set = 1, binding = 8) uniform sampler2D stainB;
layout(set = 1, binding = 9) uniform sampler2D stainC;
layout(set = 1, binding = 10) uniform sampler2D goreDepth;
layout(set = 1, binding = 11) readonly buffer GorePuffs { GorePuff puffs[]; };

layout(set = 1, binding = 12) readonly buffer GoreHeights { float groundHeights[]; };

layout(push_constant) uniform Push { mat4 viewProj; vec4 eye; vec4 info; } pc;

#define GORE_TIME goreP.origin.z
#define GORE_BEFORE goreP.origin.w

// ------------------------------------------------------------------ noise
uint ghash(uvec3 q)
{
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ q.z * 2798796415u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    return h;
}
float ghash1(uvec3 q) { return float(ghash(q) >> 8) / 16777216.0; }
vec2 ghash2(uvec3 q) { uint h = ghash(q); return vec2(h & 0xffffu, h >> 16) / 65536.0; }
float gnoise(vec2 p, uint s)
{
    vec2 i = floor(p), f = p - i; f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); uvec2 q = uvec2(ivec2(i));
    return mix(mix(ghash1(uvec3(q, s)), ghash1(uvec3(q + uvec2(1, 0), s)), f.x), mix(ghash1(uvec3(q + uvec2(0, 1), s)), ghash1(uvec3(q + uvec2(1, 1), s)), f.x), f.y);
}
float gfbm(vec2 p, uint s) { return gnoise(p, s) * 0.55 + gnoise(mat2(1.6, 1.2, -1.2, 1.6) * p, s + 7u) * 0.3 + gnoise(mat2(1.4, 3.4, -3.4, 1.4) * p, s + 13u) * 0.15; }
// Value and slope of 3D noise.
vec4 gnoise3(vec3 p)
{
    vec3 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), d = 30.0 * f * f * (f * (f - 2.0) + 1.0); uvec3 q = uvec3(ivec3(i));
    float a = ghash1(q), b = ghash1(q + uvec3(1, 0, 0)), c = ghash1(q + uvec3(0, 1, 0)), e = ghash1(q + uvec3(1, 1, 0));
    float g = ghash1(q + uvec3(0, 0, 1)), h = ghash1(q + uvec3(1, 0, 1)), k = ghash1(q + uvec3(0, 1, 1)), l = ghash1(q + uvec3(1, 1, 1));
    float k1 = b - a, k2 = c - a, k3 = g - a, k4 = a - b - c + e, k5 = a - c - g + k, k6 = a - b - g + h, k7 = -a + b + c - e + g - h - k + l;
    return vec4(a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z,
        d * vec3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
}

// ------------------------------------------------------------------ flight (GoreFluid.At)
vec3 flight(vec3 from, vec3 speed, float drag, float t)
{
    float e = (1.0 - exp(-drag * t)) / drag;
    return vec3(from.x + speed.x * e, from.y + (speed.y + GRAVITY / drag) * e - GRAVITY / drag * t, from.z + speed.z * e);
}
vec3 flightSpeed(vec3 speed, float drag, float t)
{
    float e = exp(-drag * t);
    return vec3(speed.x * e, (speed.y + GRAVITY / drag) * e - GRAVITY / drag, speed.z * e);
}
vec3 toWorld(vec3 map) { return vec3(map.x - goreP.origin.x, map.y, map.z - goreP.origin.y); }
vec3 turn(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

vec2 screenOffset(vec4 now, vec4 before) { return (before.xy / before.w - now.xy / now.w) * 0.5 * frame.screen.xy; }

// ------------------------------------------------------------------ what fluid looks like
// thick 0 a film light passes, 1 nearly black; age01 0 wet .. 1 dry tar.
void fluidColour(float thick, float dry, float human, out vec3 albedo, out vec3 through)
{
    vec3 thin = mix(vec3(0.078, 0.0034, 0.0135), vec3(0.15, 0.006, 0.0045), human);
    vec3 deep = mix(vec3(0.020, 0.0012, 0.0095), vec3(0.036, 0.0014, 0.0011), human);
    albedo = mix(thin, deep, clamp(thick, 0.0, 1.0));
    through = mix(vec3(0.36, 0.008, 0.044), vec3(0.75, 0.03, 0.015), human) * (1.0 - clamp(thick, 0.0, 1.0)) * (1.0 - dry);
    albedo = mix(albedo, mix(vec3(0.0095, 0.0052, 0.0060), vec3(0.020, 0.0075, 0.0055), human), dry);
}

// The sky a wet surface mirrors: brighter at the horizon, a wide glow round the sun.
vec3 fluidSky(vec3 r)
{
    float up = smoothstep(-0.12, 0.1, r.y);
    vec3 sky = mix(vec3(dot(frame.skyColour.rgb, vec3(0.33))), frame.skyColour.rgb, 0.45) * mix(1.05, 0.34, sqrt(clamp(r.y, 0.0, 1.0)));
    // Broken cloud: without light and dark to mirror, wet looks like paint.
    vec2 c = r.xz / (max(r.y, 0.0) + 0.35); float cloud = smoothstep(0.38, 0.62, gnoise(c * 2.6 + 50.0, 71u) * 0.65 + gnoise(c * 6.5 + 90.0, 73u) * 0.35);
    sky *= mix(0.18, 1.45, cloud);
    float toSun = max(dot(r, frame.sunDirection.xyz), 0.0);
    sky += frame.sunColour.rgb * (0.05 * pow(toSun, 5.0) + 0.10 * pow(toSun, 40.0));
    return mix(frame.groundColour.rgb * 0.25, sky, up);
}

vec3 shadeFluid(vec3 n, vec3 geo, vec3 p, vec3 albedo, vec3 through, float rough, float gloss, float ao, float noise)
{
    vec3 v = normalize(frame.camera.xyz - p), l = frame.sunDirection.xyz;
    float nv = max(dot(n, v), 1e-3), nl = dot(n, l), a = rough * rough;
    float shadow = sunShadow(p, geo, noise);
    vec3 f0 = vec3(0.052, 0.043, 0.047);
    vec3 h = normalize(l + v), f = fresnelSchlick(f0, max(dot(v, h), 0.0));
    vec3 spec = min(distributionGgx(max(dot(n, h), 0.0), a) * visibilitySmith(nv, max(nl, 1e-3), a) * PI, 2.2) * f * max(nl, 0.0) * gloss;
    vec3 c = (albedo * max((nl + 0.15) / 1.15, 0.0) + spec) * frame.sunColour.rgb * shadow;
    c += through * frame.sunColour.rgb * shadow * (0.10 * max(-nl, 0.0) + 0.55 * pow(max(dot(-v, l), 0.0), 4.0) + 0.06);
    vec3 irradiance = mix(frame.groundColour.rgb * 0.5, frame.skyColour.rgb, n.y * 0.5 + 0.5);
    c += (albedo + through * 0.25) * irradiance * ao;
    c += fluidSky(reflect(-v, n)) * environmentBrdf(f0, rough, nv) * ao * mix(0.55, 1.0, shadow) * gloss;
    int lights = int(frame.jitter.w);
    for (int i = 0; i < lights && i < MAX_POINT_LIGHTS; i++)
    {
        vec4 lp = frame.pointLights[i * 2]; vec3 d = lp.xyz - p; float d2 = dot(d, d);
        if (d2 > lp.w * lp.w) continue;
        vec3 pl = d * inversesqrt(max(d2, 1e-4)); float w = 1.0 - (d2 * d2) / (lp.w * lp.w * lp.w * lp.w), pnl = max(dot(n, pl), 0.0);
        vec3 ph = normalize(pl + v);
        vec3 ps = min(distributionGgx(max(dot(n, ph), 0.0), max(a, 0.02)) * visibilitySmith(nv, max(pnl, 1e-3), max(a, 0.02)) * PI, 40.0) * fresnelSchlick(f0, max(dot(v, ph), 0.0));
        c += (albedo + ps) * pnl * frame.pointLights[i * 2 + 1].rgb * w * w / (d2 + 1.0);
    }
    return c;
}

// Haze between a thing and the eye. Every gore pass goes through here.
// A not-a-number at a pixel's edge would be smeared by everything after it: it becomes plain dark blood.
vec3 goreAir(vec3 c, vec3 p) { vec3 h = hazed(c, p); return h.r + h.g + h.b < 1e5 && h.r + h.g + h.b >= 0.0 ? h : vec3(0.02, 0.003, 0.006); }

// Ground height at a map point from the half-metre grid (GoreHeights); below -1e8 where not known yet.
float heightPoint(ivec2 i)
{
    int n = int(goreP.heights.w); ivec2 lo = ivec2(round(goreP.heights.xy / goreP.heights.z));
    if (any(lessThan(i, lo)) || any(greaterThanEqual(i, lo + n))) return -1e9;
    return groundHeights[(i.y & (n - 1)) * n + (i.x & (n - 1))];
}

// xyz: up from the ground here; w: its height.
vec4 groundAt(vec2 map)
{
    vec2 g = map / goreP.heights.z; ivec2 i = ivec2(floor(g)); vec2 f = g - vec2(i);
    float a = heightPoint(i), b = heightPoint(i + ivec2(1, 0)), c = heightPoint(i + ivec2(0, 1)), d = heightPoint(i + ivec2(1, 1));
    if (min(min(a, b), min(c, d)) < -1e8) return vec4(0.0, 1.0, 0.0, -1e9);
    float h = mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
    return vec4(normalize(vec3(-mix(b - a, d - c, f.y), goreP.heights.z, -mix(c - a, d - b, f.x))), h);
}
