#version 450
// The crowd's surface: a body's texture set (or paint made here, for stand-ins), shell coloured by what the bug is made of,
// wet flesh between, mud from the ground up, blood where it is hurt. Lit like everything else by lighting.glsl.
#include "lighting.glsl"
#define CROWD_SET 2
#include "crowd_common.glsl"

// The same material sets as every mesh (MeshPass.MaterialSets); the snow maps are not used here.
layout(set = 1, binding = 0) uniform sampler2D albedoMap;
layout(set = 1, binding = 1) uniform sampler2D normalMap;
layout(set = 1, binding = 2) uniform sampler2D armMap;
layout(set = 1, binding = 6) uniform sampler2D earthAlbedoMap;

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 worldTangent;
layout(location = 3) in vec2 uv;
layout(location = 4) in vec4 colour;
layout(location = 5) in vec4 pattern;
layout(location = 6) flat in vec4 mood;
layout(location = 7) flat in uvec2 lookAge;
layout(location = 8) flat in vec3 shift;

layout(location = 0) out vec4 outColour;

float hash31(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
float noise3(vec3 p)
{
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash31(i), hash31(i + vec3(1, 0, 0)), f.x), mix(hash31(i + vec3(0, 1, 0)), hash31(i + vec3(1, 1, 0)), f.x), f.y),
               mix(mix(hash31(i + vec3(0, 0, 1)), hash31(i + vec3(1, 0, 1)), f.x), mix(hash31(i + vec3(0, 1, 1)), hash31(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float brightness(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

void main()
{
    int flags = int(pc.material.x + 0.5);
    bool looks = (flags & 1) != 0, painted = (flags & 2) != 0;
    vec3 n0 = normalize(worldNormal);
    if ((flags & 4) != 0 && !gl_FrontFacing)
        n0 = -n0;
    vec3 geometric = normalize(cross(dFdx(worldPosition), dFdy(worldPosition)));
    if (dot(geometric, n0) < 0.0)
        geometric = -geometric;

    vec3 at = pattern.xyz + shift;
    float own = mood.x, size = max(length(fwidth(pattern.xyz)), 1e-5);
    vec4 lookShell = crowdLooks[lookAge.x * 2u], lookWear = crowdLooks[lookAge.x * 2u + 1u];
    float broad = noise3(at * 3.1), fine = mix(noise3(at * 23.0), 0.5, smoothstep(0.02, 0.06, size));

    vec3 albedo, n = n0;
    float roughness, metallic, occlusion, shell = 0.0, wet = 0.0;
    if (painted)
    {
        // Stand-ins: shell, flesh and worn rims from the vertex colours, grain from noise along the body.
        shell = colour.r;
        float keep = 1.0 - smoothstep(0.012, 0.045, size);
        float streak = noise3(at * vec3(2.5, 26.0, 26.0)), pits = mix(0.5, noise3(at * 17.0 + 3.0), keep), scratch = smoothstep(0.80, 0.90, noise3(at * vec3(7.0, 60.0, 60.0) + 13.0)) * keep;
        float rust = smoothstep(0.42, 0.72, broad * 0.75 + fine * 0.3);
        // Dark in the middle of each plate and in under the one before it, horn-brown where it grew last, worn pale and ragged at the rim.
        float grown = smoothstep(0.0, 0.55, colour.g);
        vec3 plate = lookShell.rgb * mix(0.38, 1.15, grown * 0.6 + streak * 0.5) * (0.75 + 0.5 * pits);
        plate = mix(plate, lookShell.rgb * vec3(1.55, 0.95, 0.55) + vec3(0.012, 0.003, 0.0), rust * 0.55);
        float rim = smoothstep(0.62, 0.86, colour.g + (fine - 0.5) * 0.45 + (broad - 0.5) * 0.35);
        plate = mix(plate, lookWear.rgb * (0.35 + 0.6 * fine), max(rim * 0.9, scratch * 0.5 * (0.4 + grown)));
        float fibre = 0.55 + 0.45 * sin((at.x * 46.0 + broad * 9.0)) * keep;
        vec3 flesh = mix(vec3(0.075, 0.009, 0.012), vec3(0.24, 0.035, 0.036), fibre * 0.6 + broad * 0.4);
        albedo = mix(flesh, plate, shell);
        roughness = mix(0.34, clamp(lookShell.a + 0.35 * (pits - 0.5) + 0.15 * rust - 0.10 * rim, 0.15, 1.0), shell);
        metallic = lookWear.a * shell * (1.0 - 0.6 * rust);
        occlusion = mix(0.25, 1.0, colour.b);
        albedo *= mix(0.45, 1.0, colour.b);
        wet = 1.0 - shell;
        vec3 dents = vec3(noise3(at * 8.0 + 7.0), noise3(at * 8.0 + 19.0), noise3(at * 8.0 + 41.0)) - 0.5;
        vec3 bump = vec3(noise3(at * 34.0 + 7.0), noise3(at * 34.0 + 19.0), noise3(at * 34.0 + 41.0)) - 0.5;
        n = normalize(n0 + dents * 0.40 + bump * 0.45 * keep);
    }
    else
    {
        vec4 base = texture(albedoMap, uv);
        vec3 arm = texture(armMap, uv).rgb, nt = texture(normalMap, uv).xyz * 2.0 - 1.0;
        vec3 t0 = normalize(worldTangent.xyz - n0 * dot(n0, worldTangent.xyz) + vec3(1e-5, 0.0, 0.0));
        vec3 b0 = cross(n0, t0) * (worldTangent.w < 0.0 ? -1.0 : 1.0);
        n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));
        albedo = base.rgb * pc.tint.rgb;
        roughness = clamp(arm.g * pc.material.z, 0.04, 1.0);
        metallic = arm.b * pc.material.w;
        occlusion = arm.r * mix(1.0, colour.b, 0.85);
        if (looks)
        {
            // The shell is painted neutral (docs/BODIES.md): its light and dark go to the material's colour, its palest edges to the wear.
            shell = base.a;
            float tone = brightness(base.rgb) / max(pc.material.y, 0.01);
            vec3 plate = lookShell.rgb * mix(vec3(tone), base.rgb / max(pc.material.y, 0.01), 0.3);
            // The worn rims are broken by dirt and chips: never a clean stripe.
            float stay = smoothstep(0.30, 0.62, noise3(at * 5.3 + 17.0) * 0.6 + noise3(at * 17.0 + 3.0) * 0.4);
            plate = mix(plate, lookWear.rgb * min(tone * 0.38, 1.0), smoothstep(1.5, 2.3, tone) * mix(0.16, 0.92, stay));
            albedo = mix(albedo * vec3(0.66, 0.50, 0.56), plate, shell); // raw wine red, not pink
            roughness = mix(roughness, clamp(arm.g * lookShell.a / 0.75, 0.08, 1.0), shell);
            metallic = mix(metallic, lookWear.a, shell);
            wet = 1.0 - shell;
        }
        float worn = (1.0 - colour.a) * smoothstep(0.25, 0.65, fine);
        albedo = mix(albedo, looks ? lookWear.rgb : vec3(0.25, 0.245, 0.215), worn * 0.7);
    }
    albedo *= painted ? 0.58 + 0.36 * own : 0.74 + 0.40 * own;

    // Mud: thick on the feet, splashed up the sides, rubbed in broad patches; more on the ones that came out of the ground.
    vec3 earth = texture(earthAlbedoMap, at.xz / 1.7).rgb * vec3(0.55, 0.46, 0.38);
    float splash = smoothstep(0.75, 0.0, pattern.w + (broad - 0.5) * 0.7);
    float mud = clamp(mood.y * (0.9 * splash + 0.55 * smoothstep(0.52, 0.78, noise3(at * 1.9 + 5.0)) * (0.5 + fine)) + (painted ? 0.0 : colour.g * 0.5), 0.0, 1.0);
    albedo = mix(albedo, earth, mud * 0.85);
    roughness = mix(roughness, 0.82, mud * 0.8);
    metallic *= 1.0 - mud;
    wet *= 1.0 - mud;

    // Blood: violet and wet while fresh, drying to black tar.
    float old = clamp(float(lookAge.y) / 80.0, 0.0, 1.0);
    if (mood.z > 0.0)
    {
        float run = noise3(at * vec3(3.2, 1.8, 3.2) + 71.0) * 0.42 + noise3(at * vec3(11.0, 5.0, 11.0) + 29.0) * 0.36 + fine * 0.22;
        float line = 0.80 - mood.z * 0.27;
        float blood = smoothstep(line, line + 0.09, run);
        albedo = mix(albedo, mix((flags & 8) != 0 ? vec3(0.085, 0.004, 0.003) : vec3(0.046, 0.0025, 0.016), vec3(0.010, 0.006, 0.008), old), blood * 0.92);
        roughness = mix(roughness, mix(0.12, 0.4, old), blood);
        metallic *= 1.0 - blood;
        wet = max(wet, blood);
    }
    // Within seconds the dead are dull, dark and dusty: what still shines and shows colour is alive. (The wet open places keep theirs longest.)
    float top = smoothstep(0.15, 0.85, n0.y);
    float man = (flags & 8) != 0 ? 1.0 : 0.0, dead = lookAge.y > 0u ? 1.0 : 0.0; // mixed, not branched: from branches the compiler made a choice between vectors that spirv-val refuses
    float gone = dead * smoothstep(0.1, 1.0, old), grey = brightness(albedo);
    vec3 dust = mix(vec3(grey) * vec3(0.62, 0.54, 0.46), earth * 0.62, 0.30 + 0.35 * top * (0.4 + 0.9 * broad));
    // Helmets and shoulders are bleached and dusty: men show as light points in a dark trench. On a living bug's back lie sun and the dust of the road.
    vec3 bleached = mix(albedo, max(albedo * 1.9, vec3(0.200, 0.180, 0.142) * (0.7 + 0.6 * fine)), smoothstep(1.18, 1.45, pattern.y) * top * 0.80 * man);
    vec3 alive = bleached * mix(0.72 + 0.44 * top * shell, 1.0, man);
    albedo = mix(alive, mix(albedo, dust, gone * mix(0.88, 0.45, wet)), dead);
    roughness = mix(roughness, 0.92, gone * 0.9);
    metallic *= 1.0 - gone;

    Surface s;
    s.albedo = albedo;
    s.normal = n;
    s.geometricNormal = geometric;
    s.roughness = roughness;
    s.metallic = metallic;
    s.occlusion = occlusion;
    s.translucency = 0.35 * wet * (1.0 - old);
    vec3 lit = shade(s, worldPosition);
    // A thin bright edge of sunlight round the living.
    if (lookAge.y == 0u)
    {
        vec3 eye = normalize(frame.camera.xyz - worldPosition);
        float edge = pow(1.0 - max(dot(n, eye), 0.0), 3.0);
        lit += (frame.sunColour.rgb * lightingSunShadow * max(dot(n, frame.sunDirection.xyz) + 0.35, 0.0) * 0.050 + frame.skyColour.rgb * 0.035) * edge * (1.0 - 0.5 * mud);
    }
    // Fire inside shows through the soft, sunken places.
    if (mood.w > 0.0)
        lit += pc.glow.rgb * mood.w * (1.0 - shell) * mix(1.0, 0.15, colour.b) * (0.6 + 0.8 * broad);
    outColour = vec4(lit, 1.0);
}
