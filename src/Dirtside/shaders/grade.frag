#version 450

// Film look: exposure, bloom, a filmic tone curve (ACES fit with its colour matrices), then a muted grade (a little
// less saturation, cool shadows, warm highlights, soft contrast), a light vignette and fine grain, sRGB encoded
// (the output image is UNORM and stores values as written).
#include "lighting.glsl"

layout(set = 1, binding = 0) uniform sampler2D hdrColour;
layout(set = 1, binding = 1) uniform sampler2D bloom;
// v0.3.8 (light, G11): what the eye has got used to (adapt.comp: r the frame's mean brightness after the hour's exposure, log2; g 1 once measured), and a wide bloom
// level (the sum of the levels from it down, each the mean light round a pixel at a wider reach) as the light level of the area round each pixel.
layout(set = 1, binding = 2) uniform sampler2D adaptation;
layout(set = 1, binding = 3) uniform sampler2D wideLight;

layout(push_constant) uniform Push
{
    vec4 params; // x exposure, y glow mixed in (look.light.bloom), z grain, w vignette
    vec4 grade;  // x saturation, y contrast, z shadow coolness, w highlight warmth
    vec4 sharpen; // x sharpening 0..1 (0 = off); v0.3.8 (light): y one over the levels summed in the bloom, z the same for the wide level, w local contrast's most (stops)
    vec4 adapt;  // v0.3.8 (light, G11): x log2 of the mean the eye adapts toward (look.light.adaptKey), y the most it adapts by day (stops), z at night
} pc;

layout(location = 0) in vec2 uv;
layout(location = 0) out vec4 outColour;

// Stephen Hill's fit of the ACES RRT + ODT.
vec3 acesFitted(vec3 c)
{
    const mat3 toAces = mat3(0.59719, 0.07600, 0.02840, 0.35458, 0.90834, 0.13383, 0.04823, 0.01566, 0.83777);
    const mat3 fromAces = mat3(1.60475, -0.10208, -0.00327, -0.53108, 1.10813, -0.07276, -0.07367, -0.00605, 1.07602);
    c = toAces * c;
    vec3 a = c * (c + 0.0245786) - 0.000090537;
    vec3 b = c * (0.983729 * c + 0.4329510) + 0.238081;
    return clamp(fromAces * (a / b), 0.0, 1.0);
}

vec3 encodeSrgb(vec3 c)
{
    c = clamp(c, 0.0, 1.0);
    return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}

// Whole-number hash, seeded by the frame as a whole number: the old fract(sin(dot(p, k)) * 43758.5453) broke into
// diagonal stripes once the frame count grew, and its average sank as frames piled up (v0.3.7 F04; the lesson is
// written down at lighting.glsl volumeGrad).
float hash(uvec2 q, uint f)
{
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ f * 2654435761u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    return float(h >> 8) / 16777216.0;
}

void main()
{
    vec3 hdr = texture(hdrColour, uv).rgb;
    // v0.3.8 (light, G11): the glow is mixed in (its share of the picture is the glow round it), no longer added on top, so it never brightens the whole frame.
    hdr = mix(hdr, texture(bloom, uv).rgb * pc.sharpen.y, pc.params.y);
    // v0.3.8 (light, G11): the eye. The hour's exposure (and the player's brightness) as before, then at most look.light.adaptStops (adaptNight at night) toward
    // the key: a dark close-up opens up a little, a bright wide view closes a little. Then local contrast: the area round the pixel (the wide bloom level) is
    // brought toward the frame's mean by at most look.light.localContrast stops, the same for its neighbours, so wide bright and dark areas come together and
    // the fine detail keeps its contrast. Both multiply: black stays black (the shade's fill stays rust, never grey).
    vec4 eye = texelFetch(adaptation, ivec2(0), 0);
    float exposure = pc.params.x;
    if (eye.g > 0.5)
    {
        float most = mix(pc.adapt.y, pc.adapt.z, clamp(frame.night.x, 0.0, 1.0));
        exposure *= exp2(clamp(pc.adapt.x - eye.r, -most, most));
        if (pc.sharpen.w > 0.0)
        {
            float wide = log2(max(dot(texture(wideLight, uv).rgb * pc.sharpen.z, vec3(0.2126, 0.7152, 0.0722)) * max(frame.lookFog.z, 1e-4), 1e-5));
            exposure *= exp2(-pc.sharpen.w * tanh(0.5 * (wide - eye.r)));
        }
    }
    vec3 c = acesFitted(hdr * exposure);

    // Sharpen, contrast-adaptive: TAA, the upscale and the smoke's history leave the picture soft; the reference is crisp. The cross of four
    // neighbours (tone-mapped) is pulled away from by an amount that falls where the neighbourhood already has strong contrast or sits near
    // black or white, so flat areas and fine detail sharpen while hard edges don't ring and dark branches and smoke edges never clip to black.
    // Stronger when the picture was drawn smaller and rebuilt (frame.screen against frame.outputSize).
    ivec2 px = ivec2(gl_FragCoord.xy);
    ivec2 last = textureSize(hdrColour, 0) - 1;
    vec3 e1 = acesFitted(texelFetch(hdrColour, clamp(px + ivec2(1, 0), ivec2(0), last), 0).rgb * exposure);
    vec3 e2 = acesFitted(texelFetch(hdrColour, clamp(px - ivec2(1, 0), ivec2(0), last), 0).rgb * exposure);
    vec3 e3 = acesFitted(texelFetch(hdrColour, clamp(px + ivec2(0, 1), ivec2(0), last), 0).rgb * exposure);
    vec3 e4 = acesFitted(texelFetch(hdrColour, clamp(px - ivec2(0, 1), ivec2(0), last), 0).rgb * exposure);
    vec3 lo = min(c, min(min(e1, e2), min(e3, e4)));
    vec3 hi = max(c, max(max(e1, e2), max(e3, e4)));
    vec3 amp = sqrt(clamp(min(lo, 1.0 - hi) / max(hi, vec3(1e-4)), 0.0, 1.0));
    float upscaled = 1.0 - clamp(frame.screen.x * frame.outputSize.z, 0.0, 1.0);
    float strength = clamp(pc.sharpen.x * (1.0 + 0.8 * upscaled), 0.0, 1.0);
    vec3 w = -amp * mix(0.125, 0.2, strength) * step(1e-3, pc.sharpen.x);
    c = clamp((c + (e1 + e2 + e3 + e4) * w) / (1.0 + 4.0 * w), 0.0, 1.0);

    // Muted grade.
    float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
    c = mix(vec3(l), c, pc.grade.x);
    c = mix(c, smoothstep(0.0, 1.0, c), pc.grade.y);
    vec3 cool = LOOK(LOOK_GRADE_COOL);
    vec3 warm = LOOK(LOOK_GRADE_WARM);
    c *= mix(mix(vec3(1.0), cool, pc.grade.z), mix(vec3(1.0), warm, pc.grade.w), smoothstep(0.15, 0.85, l));
    // Lifted toe: the darkest tones keep a little cool detail instead of clipping (sRGB floor ~4-6 of 255).
    c = c + LOOK(LOOK_GRADE_TOE) * (1.0 - smoothstep(0.0, 0.03, c));

    // Vignette and grain.
    vec2 d = uv - 0.5;
    c *= 1.0 - pc.params.w * smoothstep(0.2, 0.8, dot(d, d) * 2.0);
    uint f = uint(max(frame.jitter.z, 0.0));
    float n = hash(uvec2(gl_FragCoord.xy), f) + hash(uvec2(gl_FragCoord.xy), f + 7919u) - 1.0;
    // Grain fades out in the deepest shadows, where half of it would otherwise clip at 0.
    c += n * pc.params.z * (0.4 + 0.6 * sqrt(max(l, 0.0))) * smoothstep(0.0, 0.012, min(c.r, min(c.g, c.b)));

    outColour = vec4(encodeSrgb(c), 1.0);
}
