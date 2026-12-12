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
layout(location = 9) flat in int scheme;
layout(location = 10) in vec4 glowDots; // v0.1.2 bugart: weight, spacing, share, seed
layout(location = 11) in float burnt;   // v0.1.2 (lasers W2): on a part a bolt burnt
layout(location = 12) flat in uint burnLook; // weapon (bits 0-2), how cooled 0..63 (3-8), charred (9); v0.3.1: the salve on a bug (10-17)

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

// A stencilled digit in a box 0..1 wide and high (y up): seven bars with gaps, as a stencil must have.
float bar(vec2 p, vec2 at, vec2 reach, float soft) { vec2 d = abs(p - at) - reach; return 1.0 - smoothstep(-soft, soft, max(d.x, d.y)); }
float digit(vec2 p, int n, float soft)
{
    const int on[10] = int[10](0x77, 0x24, 0x5D, 0x6D, 0x2E, 0x6B, 0x7B, 0x25, 0x7F, 0x6F); // bits: top, left up, right up, middle, left down, right down, bottom
    int b = on[n];
    float v = 0.0;
    vec2 flat_ = vec2(0.27, 0.085), tall = vec2(0.115, 0.185);
    if ((b & 1) != 0) v = max(v, bar(p, vec2(0.5, 0.915), flat_, soft));
    if ((b & 2) != 0) v = max(v, bar(p, vec2(0.115, 0.70), tall, soft));
    if ((b & 4) != 0) v = max(v, bar(p, vec2(0.885, 0.70), tall, soft));
    if ((b & 8) != 0) v = max(v, bar(p, vec2(0.5, 0.50), flat_, soft));
    if ((b & 16) != 0) v = max(v, bar(p, vec2(0.115, 0.30), tall, soft));
    if ((b & 32) != 0) v = max(v, bar(p, vec2(0.885, 0.30), tall, soft));
    if ((b & 64) != 0) v = max(v, bar(p, vec2(0.5, 0.085), flat_, soft));
    return v;
}

// v0.1.2 bugart: faint pale dots on a bug at night, like glow-in-the-dark stars on a ceiling. Where and how many come from the body file (paint.py
// glow: weight, spacing, share, seed, so each kind has its own pattern); the colour and the night from the frame (planet.json look bugGlow,
// day.bugGlow, IWar.Night). Light of its own: it lights nothing else. A dead bug's dots fade over day.bugFade seconds. Too small to see apart,
// the dots blur into their mean, so a far bug is a faint haze, never a flicker.
vec3 bugDots(float size)
{
    vec3 glow = crowdFrame.bugGlow.rgb;
    float weight = glowDots.x, age = float(lookAge.y) / 8.0;
    if (weight < 0.004 || dot(glow, vec3(1.0)) <= 0.0)
        return vec3(0.0);
    float fade = lookAge.y == 0u ? 1.0 : 1.0 - clamp(age / max(crowdFrame.bugGlow.w, 0.05), 0.0, 1.0);
    float cell = max(glowDots.y * 0.4, 0.01), share = glowDots.z;
    vec3 p = pattern.xyz / cell + glowDots.w * 61.0;
    vec3 i = floor(p), f = fract(p);
    float star = 0.0;
    if (hash31(i + 0.5) < share)
    {
        vec3 c = 0.25 + 0.5 * vec3(hash31(i + 11.0), hash31(i + 23.0), hash31(i + 37.0));
        // v0.3.8 (light, G16): never narrower than about a rendered pixel (size is a pixel in pattern units, cell one cell's), so far off a dot covers its pixel
        // and TAA keeps it, where a smaller one fell between the jittered samples and was averaged away. Its light stays as it was: a dot widened past its own
        // radius is dimmed by (own radius / new radius) squared, so it carries the same light spread wider, and the far mean below still matches it.
        float own = 0.10 + 0.10 * hash31(i + 5.0);
        float r = max(own, 0.75 * size / cell);
        float keep = own / r;
        star = (1.0 - smoothstep(r * 0.35, r, length(f - c))) * (0.55 + 0.45 * hash31(i + 71.0)) * keep * keep;
    }
    // The mean brightness of a cell, for when the dots are smaller than a pixel.
    float mean = share * 0.011;
    star = mix(star, mean, smoothstep(0.15 * cell, 0.6 * cell, size));
    return glow * star * weight * fade;
}

void main()
{
    int flags = int(pc.material.x + 0.5);
    bool looks = (flags & 1) != 0, painted = (flags & 2) != 0, army = (flags & 16) != 0;
    vec3 n0 = normalize(worldNormal);
    if ((flags & 4) != 0 && !gl_FrontFacing)
        n0 = -n0;
    vec3 geometric = normalize(cross(dFdx(worldPosition), dFdy(worldPosition)));
    if (dot(geometric, n0) < 0.0)
        geometric = -geometric;

    vec3 at = pattern.xyz + shift;
    float own = mood.x, size = max(length(fwidth(pattern.xyz)), 1e-5);
    vec4 lookShell = crowdLooks[lookAge.x * 2u], lookWear = crowdLooks[lookAge.x * 2u + 1u];
    // v0.3.8 (speed back, P1): the fine grain is exactly 0.5 once a pixel is 6 cm of pattern or more (every body in a wide view), so it isn't worked out there.
    float broad = noise3(at * 3.1), fine = 0.5;
    if (size < 0.06)
        fine = mix(noise3(at * 23.0), 0.5, smoothstep(0.02, 0.06, size));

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
        vec4 armChip = texture(armMap, uv);
        vec3 arm = armChip.rgb, nt = texture(normalMap, uv).xyz * 2.0 - 1.0;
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
            // v0.3.8 (speed back, P1): only the palest edges wear at all, so the noise that breaks the wear is asked only there.
            float wearT = smoothstep(1.5, 2.3, tone);
            if (wearT > 0.0)
            {
                float stay = smoothstep(0.30, 0.62, noise3(at * 5.3 + 17.0) * 0.6 + noise3(at * 17.0 + 3.0) * 0.4);
                plate = mix(plate, lookWear.rgb * min(tone * 0.38, 1.0), wearT * mix(0.16, 0.92, stay));
            }
            albedo = mix(albedo * vec3(0.66, 0.50, 0.56), plate, shell); // raw wine red, not pink
            roughness = mix(roughness, clamp(arm.g * lookShell.a / 0.75, 0.08, 1.0), shell);
            metallic = mix(metallic, lookWear.a, shell);
            wet = 1.0 - shell;
        }
        if (army)
        {
            // The army's colours through the masks (docs/BODIES.md): the texture is neutral grey, 1.0 at sRGB 128.
            int s0 = CROWD_SCHEMES + scheme * 8, k0 = pc.kind.w * 4;
            vec4 m = texture(paintMasks, vec3(uv, float(pc.kind.w))), number = crowdPaint[k0 + 2];
            float left = step(pattern.z, 0.0); // a soldier's own left is -Z
            if (crowdPaint[k0].w < 0.5) m.b *= crowdPaint[s0 + 3].w > 0.5 ? 1.0 - left : left; // a machine (the Ox) wears its accent on both sides
            vec3 coatOf = crowdPaint[s0].rgb * max(0.0, 1.0 - m.r - m.g - m.b - m.a) + crowdPaint[s0 + 1].rgb * m.r + crowdPaint[s0 + 2].rgb * m.g + crowdPaint[s0 + 3].rgb * m.b + (crowdPaint[k0 + 3].w > 0.5 ? crowdPaint[k0 + 3].rgb : crowdPaint[s0 + 4].rgb) * m.a; // the band, or a kind's own zone there (the worker's smock)
            // His number, on the chest.
            vec2 q = vec2(0.5 - (number.x + pattern.z) / max(number.z, 1e-3), 0.5 + (pattern.y - number.y) / max(number.w, 1e-3));
            if (m.g > 0.5 && pattern.x > 0.0 && q.x > 0.0 && q.x < 1.0 && q.y > 0.0 && q.y < 1.0 && size < 0.02) // v0.3.8 (speed back, P1): from 2 cm a pixel the number is faded to nothing (below)
            {
                int n = int(own * 98.99) + 1, d = q.x < 0.5 ? n / 10 : n % 10;
                coatOf = mix(coatOf, crowdPaint[s0 + 5].rgb, 0.92 * digit(vec2(fract(q.x * 2.0) * 1.18 - 0.09, q.y), d, clamp(size / number.w, 0.02, 0.5)) * smoothstep(0.02, 0.006, size));
            }
            float tone = base.g / 0.2159, w = clamp(crowdPaint[s0].w * (0.45 + 1.1 * own), 0.0, 0.95);
            vec3 coated = coatOf * tone;
            // Chips: the paint goes first where its order is lowest; under it dark horn, pale where most worn. A dark edge gives it thickness.
            float chip = 1.0 - smoothstep(w - 0.04, w + 0.04, armChip.a);
            coated *= 1.0 - 0.35 * (1.0 - smoothstep(w + 0.04, w + 0.16, armChip.a));
            coated = mix(coated, mix(crowdPaint[k0].rgb, crowdPaint[k0 + 1].rgb, 1.0 - smoothstep(w * 0.25, w * 0.6, armChip.a)) * (0.6 + 0.4 * tone), chip);
            albedo = mix(albedo, coated, base.a);
        }
        float worn = (1.0 - colour.a) * smoothstep(0.25, 0.65, fine);
        albedo = mix(albedo, looks ? lookWear.rgb : vec3(0.25, 0.245, 0.215), worn * 0.7);
    }
    // v0.1.2 (humans W5): a stump cap (u below -0.5: tools/blender/humans/build_gore.py), shown only where a part was torn off: raw, wet flesh. Mixed, not branched (spirv-val).
    float raw = step(uv.x, -0.5);
    vec3 rawFlesh = mix(vec3(0.075, 0.009, 0.012), vec3(0.26, 0.035, 0.036), broad * 0.6 + fine * 0.4);
    albedo = mix(albedo, rawFlesh, raw); roughness = mix(roughness, 0.28, raw); metallic *= 1.0 - raw; occlusion = mix(occlusion, 0.75, raw); wet = max(wet, raw);
    albedo *= painted ? 0.58 + 0.36 * own : army ? 0.92 + 0.16 * own : 0.74 + 0.40 * own;

    // Mud: thick on the feet, splashed up the sides, rubbed in broad patches; more on the ones that came out of the ground.
    vec3 earth = texture(earthAlbedoMap, at.xz / 1.7).rgb * vec3(0.55, 0.46, 0.38);
    float splash = smoothstep(0.75, 0.0, pattern.w + (broad - 0.5) * 0.7);
    float mud = clamp(mood.y * (0.9 * splash + (army ? 0.30 : 0.55) * smoothstep(0.52, 0.78, noise3(at * 1.9 + 5.0)) * (0.5 + fine)) + (painted ? 0.0 : colour.g * 0.5), 0.0, 1.0);
    albedo = mix(albedo, earth, mud * 0.85);
    roughness = mix(roughness, 0.82, mud * 0.8);
    metallic *= 1.0 - mud;
    wet *= 1.0 - mud;

    // Wounds (Build 5, liquid-look W3): a man bleeds red; a bug bleeds purple, metallic juice that keeps its metal as it dries. Colours from planet.json through the frame block.
    float old = clamp(float(lookAge.y) / 80.0, 0.0, 1.0), juiceWound = 0.0;
    if (mood.z > 0.0)
    {
        float run = noise3(at * vec3(3.2, 1.8, 3.2) + 71.0) * 0.42 + noise3(at * vec3(11.0, 5.0, 11.0) + 29.0) * 0.36 + fine * 0.22;
        float line = 0.80 - mood.z * 0.27;
        float blood = smoothstep(line, line + 0.09, run);
        float humanBlood = (flags & 8) != 0 ? 1.0 : 0.0; // mixed, not branched (spirv-val, as below)
        vec3 fresh = mix(mix(frame.lookJuice.rgb, frame.lookJuiceDeep.rgb, 0.5), mix(frame.lookBlood.rgb, frame.lookBloodDeep.rgb, 0.55), humanBlood);
        albedo = mix(albedo, mix(fresh, mix(frame.lookJuiceDry.rgb, frame.lookBloodDry.rgb, humanBlood), old), blood * 0.92);
        roughness = mix(roughness, mix(mix(frame.lookJuiceDeep.w, frame.lookJuiceThrough.w, old), mix(frame.lookBloodDeep.w, frame.lookBloodDry.w, old), humanBlood), blood);
        metallic = mix(metallic, mix(mix(frame.lookJuice.w, frame.lookJuiceDry.w, old), 0.0, humanBlood), blood);
        wet = max(wet, blood); juiceWound = blood * (1.0 - humanBlood);
    }
    // v0.3.1 (v031-medbug, plan 06 A.4): where a Medbug spat, salve over the wound (the same run of noise as the juice): neon green leaning yellow (look.salve), shimmering, with its own
    // light; the light goes out over look.salveFade seconds, then a clear wet gloss dries off over as long again. Bugs only, never a kind with tracks (those bits are its tracks' run).
    float salveAge = (flags & 8) == 0 && pc.glow.w < 0.5 ? float(burnLook >> 10 & 255u) : 0.0, fade = max(frame.lookSalve.w, 0.1); vec3 salveLight = vec3(0.0); // half seconds + 1, 0 none (CrowdMedbug.cs)
    float salve = salveAge > 0.5 ? clamp(1.0 - (salveAge - 1.0) * 0.5 / (2.0 * fade), 0.0, 1.0) : 0.0;
    if (salve > 0.0)
    {
        float run = noise3(at * vec3(3.2, 1.8, 3.2) + 71.0) * 0.42 + noise3(at * vec3(11.0, 5.0, 11.0) + 29.0) * 0.36 + fine * 0.22;
        float line = 0.80 - max(mood.z, 0.4) * 0.27, coat = smoothstep(line - 0.08, line + 0.05, run) * mix(1.0, 0.55, shell), shine = clamp(salve * 2.0 - 1.0, 0.0, 1.0);
        float shimmer = 0.65 + 0.35 * sin(dot(at, vec3(17.0, 23.0, 13.0)) + frame.camera.w * 2.6 + broad * 6.0);
        albedo = mix(albedo, frame.lookSalve.rgb * 0.32, coat * mix(0.25, 0.85, shine)); roughness = mix(roughness, 0.07, coat * salve); metallic *= 1.0 - coat * salve; wet = max(wet, coat * salve);
        salveLight = frame.lookSalve.rgb * coat * shine * shimmer * 1.4;
    }
    // v0.1.2 (lasers W2, B16 3.4): where a bolt struck, the part is charred black (look.bolts.scorch; all black on a body a bolt killed) with ember cracks that glow in the
    // bolt's colour, then orange, then go out over look.bolts.burnCool.
    vec3 ember = vec3(0.0);
    if (burnt > 0.02)
    {
        float cool = float((burnLook >> 3) & 63u) / 63.0, charred = (burnLook & 512u) != 0u ? 1.0 : 0.0;
        float cracks = smoothstep(0.62, 0.74, noise3(at * 9.0 + 13.0)) * (0.5 + 0.5 * noise3(at * 23.0 + 3.0));
        float scorched = clamp(burnt * mix(boltAir.y, 1.0, charred) * (0.55 + 0.45 * noise3(at * 4.0 + 7.0)), 0.0, 1.0);
        albedo = mix(albedo, vec3(0.022, 0.019, 0.017), scorched);
        roughness = mix(roughness, 0.95, scorched);
        metallic *= 1.0 - scorched;
        wet *= 1.0 - scorched;
        vec3 bolt = boltColour[min(burnLook & 7u, 4u)].rgb;
        ember = mix(bolt * 5.0, vec3(1.0, 0.28, 0.05) * 2.5, smoothstep(0.08, 0.45, cool)) * (1.0 - smoothstep(0.55, 1.0, cool)) * cracks * burnt;
    }
    // Within seconds the dead are dull, dark and dusty: what still shines and shows colour is alive. (The wet open places keep theirs longest.)
    float top = smoothstep(0.15, 0.85, n0.y);
    float bleach = (flags & 24) == 8 ? 1.0 : 0.0, man = (flags & 8) != 0 ? 1.0 : 0.0, dead = lookAge.y > 0u ? 1.0 : 0.0; // mixed, not branched: from branches the compiler made a choice between vectors that spirv-val refuses
    float gone = dead * smoothstep(0.1, 1.0, old) * (1.0 - 0.8 * juiceWound), grey = brightness(albedo); // bug juice on the dead keeps its metal and colour
    vec3 dust = mix(vec3(grey) * vec3(0.62, 0.54, 0.46), earth * 0.62, 0.30 + 0.35 * top * (0.4 + 0.9 * broad));
    // Helmets and shoulders are bleached and dusty: men show as light points in a dark trench. On a living bug's back lie sun and the dust of the road.
    vec3 bleached = mix(albedo, max(albedo * 1.9, vec3(0.200, 0.180, 0.142) * (0.7 + 0.6 * fine)), smoothstep(1.18, 1.45, pattern.y) * top * 0.80 * bleach); // a painted army is never bleached: its white and its orange stay what they are
    vec3 alive = bleached * mix(0.72 + 0.44 * top * shell, 1.0, man);
    albedo = mix(alive, mix(albedo, dust, gone * mix(army ? 0.60 : 0.88, 0.45, wet)), dead);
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
    // Build 5 (fp W1): the held view (material bit 32) skips the screen's ambient occlusion, which was worked out for the world's lens, not the hands'.
    rtSkip = (flags & 32) != 0; // RT: the held view traces nothing
    lightingHeld = (flags & 32) != 0; // v0.1.6 (fp, round 13): the held view keeps its full specular (lighting.glsl)
    if (pc.kind.y > 1) rtBias = 0.07; // RT: a skinned body's ray mesh is a nearby pose at the far level: it and the drawn skin differ by centimetres
    // v0.3.8 (light, G25): a living bug's shell wears a clear wet coat (look.light.coat, frame.lookLight2.z) that glints; mud, char and death take it off.
    lightingCoat = shell * (1.0 - dead) * (1.0 - man) * (1.0 - mud) * (1.0 - raw) * frame.lookLight2.z * (1.0 - smoothstep(0.02, 0.3, burnt));
    // v0.3.8 (speed back, L4): one call (shade() is shadeWithAo with the screen's AO), so the shader holds one copy of the lighting, not two.
    float screenAo = texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r;
    vec3 lit = shadeWithAo(s, worldPosition, (flags & 32) != 0 ? 1.0 : screenAo, lightingNoise(gl_FragCoord.xy));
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
    // v0.1.3 (look, playtest #8/#32): our living men, labourers and vehicles stay readable at night (mixed, not branched).
    // v0.3.8 (speed back, L5): it is nothing by day (both numbers 0), so by day it isn't worked out.
    if (frame.nightSeen.x != 0.0 || frame.nightSeen.y != 0.0)
        lit += oursAtNight(albedo, n, worldPosition, frame.nightSeen.x, frame.nightSeen.y, 0.5) * man * (1.0 - dead); // v0.3.8 (light, G16): stronger once a man is only a pixel or two across
    lit += bugDots(size);
    lit += ember; // light of its own: the burns' ember cracks
    lit += salveLight; // v0.3.1: the salve's own light
    lit += pc.glow.rgb * mood.w * colour.r * 1.8 * (0.7 + 0.6 * broad) * (painted ? 0.0 : 1.0); // v0.3.1 (v031-medbug): the Medbug's crop (vertex colour r) glows with its salve, by how full it is (CrowdPart)
    // v0.1.2 (humans W5, B16): a laser's cartridge window and sleeve holes (material flag 64) glow in their own paint, the bolt's colour: dimly with what is left, bright while he fires
    // (CrowdPart.Weapon puts how much in the body's glow byte).
    lit += albedo * mood.w * 18.0 * float((flags & 64) != 0);
    outColour = vec4(lit, 1.0);
}
