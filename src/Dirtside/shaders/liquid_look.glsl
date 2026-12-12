// What blood and bug juice look like, for every pass that draws them: gore (drops, strings, sheets, mist, pieces, stains), the liquid's surface and the ground under it.
// Build 5 (liquid-look W3). Human blood is red; bug juice is purple, metallic and shimmering. Every colour and number comes from planet.json "look" "liquid" through the frame
// block (lighting.glsl look*): none are written here.
#ifndef LIQUID_LOOK_GLSL
#define LIQUID_LOOK_GLSL
#include "lighting.glsl"

uint lhash(uvec3 q)
{
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ q.z * 2798796415u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    return h;
}
float lhash1(uvec3 q) { return float(lhash(q) >> 8) / 16777216.0; }
float lnoise(vec2 p, uint s)
{
    vec2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f); uvec2 q = uvec2(ivec2(i));
    return mix(mix(lhash1(uvec3(q, s)), lhash1(uvec3(q + uvec2(1, 0), s)), f.x), mix(lhash1(uvec3(q + uvec2(0, 1), s)), lhash1(uvec3(q + uvec2(1, 1), s)), f.x), f.y);
}

// thick 0 a film light passes, 1 nearly black; dry 0 wet .. 1 dried; human 1 blood, 0 bug juice. albedo: what it is lit with; through: light that shows through thin edges.
void fluidColour(float thick, float dry, float human, out vec3 albedo, out vec3 through)
{
    thick = clamp(thick, 0.0, 1.0); dry = clamp(dry, 0.0, 1.0);
    vec3 thin = mix(frame.lookJuice.rgb, frame.lookBlood.rgb, human), deep = mix(frame.lookJuiceDeep.rgb, frame.lookBloodDeep.rgb, human);
    albedo = mix(mix(thin, deep, thick), mix(frame.lookJuiceDry.rgb, frame.lookBloodDry.rgb, human), dry);
    through = mix(frame.lookJuiceThrough.rgb, frame.lookBloodThrough.rgb, human) * (1.0 - thick) * (1.0 - dry);
}
// How metallic: bug juice is, fresh and dried (never matte); blood is not.
float fluidMetal(float dry, float human) { return mix(mix(frame.lookJuice.w, frame.lookJuiceDry.w, clamp(dry, 0.0, 1.0)), 0.0, human); }
// Roughness: set 0 running .. 1 stopped where it lies.
float fluidRough(float dry, float set_, float human)
{
    float juice = mix(frame.lookJuiceDeep.w, frame.lookJuiceThrough.w, clamp(max(set_, dry), 0.0, 1.0));
    float blood = mix(frame.lookBloodDeep.w, frame.lookBloodDry.w, clamp(dry, 0.0, 1.0));
    return mix(juice, blood, human);
}
// How much the juice shimmers: less once it has set, a faint oil-slick sheen when dried.
float fluidFilm(float dry, float set_, float human) { return frame.lookFilm.x * mix(1.0, frame.lookFilm.y, clamp(max(set_, dry * 0.7), 0.0, 1.0)) * (1.0 - human); }

// A stand-in for thin-film colour: the reflection's tint turns through violet, blue and green-gold with the angle and the film's thickness.
vec3 filmTint(float nv, float thickness)
{
    float phase = frame.lookFilm.z * thickness * (0.45 + 0.55 * nv);
    return 0.5 + 0.5 * cos(6.2831853 * (phase + vec3(0.0, 0.33, 0.67)));
}

// The sky a wet surface mirrors. v0.3.8 (shore, G19a): the sky itself (skySeen: the same cloud, smoke, sun, moon and stars the player sees; its own invented clouds are
// gone), so every wet thing mirrors one sky; below the horizon the ground's dim bounce, as before. blur: radians the look is spread over (sky_seen.glsl).
// Without the sun's disc (skyMirrored): every caller adds the sun's own highlight.
vec3 fluidSky(vec3 r, float blur)
{
    float up = smoothstep(-0.12, 0.1, r.y);
    return mix(frame.groundColour.rgb * 0.25, skyMirrored(normalize(vec3(r.x, max(r.y, 0.02), r.z)), blur), up);
}

// Lights a fluid surface. metal: share that is a coloured mirror (bug juice); film: how strongly the mirror's tint shifts; thickness: the film's (drifts with noise and flow).
vec3 shadeFluid(vec3 n, vec3 geo, vec3 p, vec3 albedo, vec3 through, float rough, float gloss, float ao, float noise, float metal, float film, float thickness)
{
    vec3 v = normalize(frame.camera.xyz - p), l = frame.sunDirection.xyz;
    float nv = max(dot(n, v), 1e-3), nl = dot(n, l), a = max(rough * rough, 0.002);
    float shadow = lightingSunGiven >= 0.0 ? lightingSunGiven : sunShadow(p, geo, noise); // v0.3.8 (speed back, P3): a gore piece gives it
    vec3 tint = mix(vec3(1.0), filmTint(nv, thickness) * 1.6, clamp(film, 0.0, 1.0));
    vec3 f0 = mix(vec3(0.052, 0.043, 0.047), clamp(albedo * tint * 2.2, 0.0, 1.0), metal), diffuse = albedo * (1.0 - metal);
    vec3 h = normalize(l + v), f = fresnelSchlick(f0, max(dot(v, h), 0.0));
    vec3 spec = min(distributionGgx(max(dot(n, h), 0.0), a) * visibilitySmith(nv, max(nl, 1e-3), a) * PI, 2.2) * f * max(nl, 0.0) * gloss;
    vec3 c = (diffuse * max((nl + 0.15) / 1.15, 0.0) + spec) * frame.sunColour.rgb * shadow;
    c += through * frame.sunColour.rgb * shadow * (0.10 * max(-nl, 0.0) + 0.55 * pow(max(dot(-v, l), 0.0), 4.0) + 0.06);
    vec3 irradiance = mix(frame.groundColour.rgb * 0.5, frame.skyColour.rgb, n.y * 0.5 + 0.5);
    c += (diffuse + through * 0.25) * irradiance * ao;
    c += fluidSky(reflect(-v, n), 0.03) * environmentBrdf(f0, rough, nv) * ao * mix(0.55, 1.0, shadow) * max(gloss, metal * 0.6); // v0.3.8: small and curved, so spread (no stars, the coarse cloud)
    int lights = int(frame.jitter.w);
    for (uint lightBits = pointLightsAt(p); lightBits != 0u; lightBits &= lightBits - 1u) // v0.1.3 (perf): only the lights that may reach p
    {
        int i = findLSB(lightBits);
        vec4 lp = frame.pointLights[i * 2]; vec3 d = lp.xyz - p; float d2 = dot(d, d);
        if (d2 > lp.w * lp.w) continue;
        vec3 pl = d * inversesqrt(max(d2, 1e-4)); float w = 1.0 - (d2 * d2) / (lp.w * lp.w * lp.w * lp.w), pnl = max(dot(n, pl), 0.0);
        vec3 ph = normalize(pl + v);
        vec3 ps = min(distributionGgx(max(dot(n, ph), 0.0), max(a, 0.02)) * visibilitySmith(nv, max(pnl, 1e-3), max(a, 0.02)) * PI, 40.0) * fresnelSchlick(f0, max(dot(v, ph), 0.0));
        c += (diffuse + ps) * pnl * frame.pointLights[i * 2 + 1].rgb * w * w / (d2 + 1.0);
    }
    return c;
}

// Where red and purple meet they don't average into brown: the juice share is a threshold over flowing noise, so a half-and-half place shows marbled streaks, finer as they mix.
float marbled(float juice, vec2 map, float t, float mixedFor)
{
    if (juice <= 0.001) return 0.0; if (juice >= 0.999) return 1.0;
    float scale = mix(1.6, 7.0, clamp(mixedFor / 20.0, 0.0, 1.0));
    float n = lnoise(map * scale + vec2(0.07, -0.05) * t, 91u) * 0.65 + lnoise(map * scale * 2.7 - vec2(0.03, 0.06) * t, 93u) * 0.35;
    return smoothstep(-0.04, 0.04, juice - n);
}
#endif
