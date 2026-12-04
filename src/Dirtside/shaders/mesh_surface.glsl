// Body of mesh.frag (still meshes) and skinned.frag (SKINNED_FRAGMENT defined: patterns from the bind pose).

// Instanced meshes (trees, props, trench dressing), shaded by lighting.glsl's shade().
// Each material set: its albedo / normal / ARM maps, plus the shared snow maps and the earth albedo.
// Vertex colour: r snow allowance, g dirt / wetness, b cavity occlusion (tools/blender/common.py).
#include "lighting.glsl"
#include "mesh_common.glsl"

#define TILE_SNOW 1.6

layout(set = 1, binding = 0) uniform sampler2D albedoMap;
layout(set = 1, binding = 1) uniform sampler2D normalMap;
layout(set = 1, binding = 2) uniform sampler2D armMap;
layout(set = 1, binding = 3) uniform sampler2D snowAlbedoMap;
layout(set = 1, binding = 4) uniform sampler2D snowNormalMap;
layout(set = 1, binding = 5) uniform sampler2D snowArmMap;
layout(set = 1, binding = 6) uniform sampler2D earthAlbedoMap;

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 worldTangent;
layout(location = 3) in vec2 uv;
layout(location = 4) in vec4 vertexColor;
layout(location = 5) flat in vec4 params;
#ifdef SKINNED_FRAGMENT
// Skinned (moving) meshes look texture patterns (snow patches, dirt, noise) up in their bind pose, so they stay put
// on the body instead of sliding over it; still meshes use the world position and normal (stage 1, unchanged).
layout(location = 6) in vec3 patternPosition;
layout(location = 7) in vec3 patternNormal;
#define PATTERN_AT patternPosition
#define PATTERN_UP normalize(patternNormal).y
#else
#define PATTERN_AT worldPosition
#define PATTERN_UP n0.y
#endif

layout(location = 0) out vec4 outColour;

float hash31(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

// The terrain's snow tone (terrain.frag): the snow texture is lifted to bright, faintly blue fresh snow.
vec3 snowTone(vec3 a)
{
    a = mix(vec3(dot(a, vec3(0.299, 0.587, 0.114))), a, 0.6) * 2.25 * vec3(0.97, 0.985, 1.03);
    a = max(a, vec3(0.8, 0.82, 0.86));
    return mix(vec3(0.86, 0.88, 0.92), a, 0.6);
}

float valueNoise(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash31(i), hash31(i + vec3(1, 0, 0)), f.x), mix(hash31(i + vec3(0, 1, 0)), hash31(i + vec3(1, 1, 0)), f.x), f.y),
               mix(mix(hash31(i + vec3(0, 0, 1)), hash31(i + vec3(1, 0, 1)), f.x), mix(hash31(i + vec3(0, 1, 1)), hash31(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void main()
{
    if (params.z < 1.0 && fadedOut(params.z))
        discard;
    vec4 base = texture(albedoMap, uv);
    if (pc.material.x > 0.0 && cardAlpha(albedoMap, uv) < pc.material.x)
        discard;

    bool doubleSided = mod(floor(pc.material.y / 2.0), 2.0) > 0.5;
    bool snowLayer = mod(pc.material.y, 2.0) > 0.5;
    bool isSnow = mod(floor(pc.material.y / 4.0), 2.0) > 0.5;

    vec3 n0 = normalize(worldNormal);
    vec3 t0 = worldTangent.xyz;
    if (doubleSided && !gl_FrontFacing)
        n0 = -n0;
    t0 = normalize(t0 - n0 * dot(n0, t0) + vec3(1e-5, 0.0, 0.0));
    vec3 b0 = cross(n0, t0) * (worldTangent.w < 0.0 ? -1.0 : 1.0);
    vec3 nt = texture(normalMap, uv).xyz * 2.0 - 1.0;
    vec3 n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));

    vec3 geometric = normalize(cross(dFdx(worldPosition), dFdy(worldPosition)));
    if (dot(geometric, n0) < 0.0)
        geometric = -geometric;

    vec3 arm = texture(armMap, uv).rgb;
    vec3 albedo = base.rgb * pc.tint.rgb * (0.88 + 0.24 * params.x);
    if (isSnow)
    {
        albedo = snowTone(base.rgb) * pc.tint.rgb;
        nt.xy *= 0.4;
        n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));
    }
    float roughness = clamp(arm.g * pc.material.z, 0.04, 1.0);
    float metallic = arm.b * pc.material.w;
    float occlusion = arm.r * mix(1.0, vertexColor.b, 0.85);

    // Worn paint on vehicle edges (vertex colour a below 1; every other model has a = 1): scuffed lighter, broken up.
    float wear = 1.0 - vertexColor.a;
    if (wear > 0.01)
    {
        float scuff = valueNoise(PATTERN_AT * 18.0);
        float w = wear * smoothstep(0.25, 0.65, scuff + wear * 0.35);
        albedo = mix(albedo, vec3(0.25, 0.245, 0.215) * (0.8 + 0.4 * scuff), w * 0.85);
        roughness = mix(roughness, 0.5, w);
    }

    // Dirt and wet mud splashed up from the ground (vertex colour g).
    vec3 earth = texture(earthAlbedoMap, PATTERN_AT.xz / 1.7).rgb * vec3(0.62, 0.55, 0.5);
    float dirt = clamp(vertexColor.g * (0.75 + 0.5 * valueNoise(PATTERN_AT * 6.0)), 0.0, 1.0);
    // Per soldier (params.w, 0 for still meshes): mud worked further up the legs and smeared in patches over the kit.
    float grime = params.w * (0.6 * smoothstep(0.55, 0.0, PATTERN_AT.y) + 0.45 * smoothstep(0.55, 0.8, valueNoise(PATTERN_AT * 3.0)));
    dirt = clamp(dirt * (1.0 + params.w) + grime, 0.0, 1.0);
    albedo = mix(albedo, earth, dirt * 0.8);
    roughness = mix(roughness, 0.55, dirt * 0.5);
    metallic *= 1.0 - dirt;

    float translucency = 0.0;
    if (snowLayer && frame.world.w > 0.0)
    {
        // Snow settles on up-facing surfaces, broken up at two scales; the vertex colour says where it can.
        vec2 snowUv = PATTERN_AT.xz / TILE_SNOW;
        vec3 snowAlbedo = snowTone(texture(snowAlbedoMap, snowUv).rgb);
        vec3 snowArm = texture(snowArmMap, snowUv).rgb;
        vec3 snt = texture(snowNormalMap, snowUv).xyz * 2.0 - 1.0;
        vec3 snowNormal = normalize(vec3(snt.x * 0.4, max(snt.z, 0.1), snt.y * 0.4));
        float breakup = valueNoise(PATTERN_AT * 7.0) * 0.6 + valueNoise(PATTERN_AT * 31.0) * 0.4;
        // The vertex colour moves the threshold rather than fading the snow, so snow lies in crisp patches
        // (1: everywhere facing up; 0.5: only flat tops; 0: none).
        float up = PATTERN_UP;
        float cover = smoothstep(0.45, 0.6, up + (breakup - 0.5) * 0.6 + (vertexColor.r - 1.0) * 0.7 + params.y);
        // A light hoar frost where snow may settle.
        albedo = mix(albedo, vec3(0.62, 0.65, 0.7), 0.06 * vertexColor.r);
        albedo = mix(albedo, snowAlbedo, cover);
        n = normalize(mix(n, snowNormal, cover));
        roughness = mix(roughness, snowArm.g, cover);
        metallic *= 1.0 - cover;
        occlusion = mix(occlusion, max(occlusion, 0.8), cover);
        translucency = 0.55 * cover;
    }

    Surface s;
    s.albedo = albedo;
    s.normal = n;
    s.geometricNormal = geometric;
    s.roughness = roughness;
    s.metallic = metallic;
    s.occlusion = occlusion;
    s.translucency = max(translucency, pc.material.x > 0.0 ? 0.2 : (isSnow ? 0.55 : 0.0));
    outColour = vec4(shade(s, worldPosition), 1.0);
}
