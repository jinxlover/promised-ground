#version 450

// Film look: exposure, bloom, a filmic tone curve (ACES fit with its colour matrices), then a muted grade (a little
// less saturation, cool shadows, warm highlights, soft contrast), a light vignette and fine grain, sRGB encoded
// (the output image is UNORM and stores values as written).
#include "lighting.glsl"

layout(set = 1, binding = 0) uniform sampler2D hdrColour;
layout(set = 1, binding = 1) uniform sampler2D bloom;

layout(push_constant) uniform Push
{
    vec4 params; // x exposure, y bloom strength, z grain, w vignette
    vec4 grade;  // x saturation, y contrast, z shadow coolness, w highlight warmth
    vec4 sharpen; // x unsharp amount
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

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

void main()
{
    vec3 hdr = texture(hdrColour, uv).rgb;
    hdr += texture(bloom, uv).rgb * pc.params.y;
    vec3 c = acesFitted(hdr * pc.params.x);

    // Sharpen (unsharp mask on the tone-mapped image, its four neighbours): TAA and the downsampled march leave the
    // picture soft; the reference is crisp. Limited so it cannot ring on the brightest edges.
    ivec2 px = ivec2(gl_FragCoord.xy);
    ivec2 last = textureSize(hdrColour, 0) - 1;
    vec3 around = acesFitted(texelFetch(hdrColour, clamp(px + ivec2(1, 0), ivec2(0), last), 0).rgb * pc.params.x)
                + acesFitted(texelFetch(hdrColour, clamp(px - ivec2(1, 0), ivec2(0), last), 0).rgb * pc.params.x)
                + acesFitted(texelFetch(hdrColour, clamp(px + ivec2(0, 1), ivec2(0), last), 0).rgb * pc.params.x)
                + acesFitted(texelFetch(hdrColour, clamp(px - ivec2(0, 1), ivec2(0), last), 0).rgb * pc.params.x);
    // A dark pixel beside snow may lose at most half its value: an absolute limit cut dark branches, hedgehogs
    // and smoke edges to pure black (0.5% of the wide view clipped).
    vec3 edge = (c - around * 0.25) * pc.sharpen.x;
    c = clamp(c + clamp(edge, -min(c * 0.5, vec3(0.12)), vec3(0.12)), 0.0, 1.0);

    // Muted grade.
    float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
    c = mix(vec3(l), c, pc.grade.x);
    c = mix(c, smoothstep(0.0, 1.0, c), pc.grade.y);
    vec3 cool = vec3(0.86, 0.95, 1.12);
    vec3 warm = vec3(1.03, 1.0, 0.96);
    c *= mix(mix(vec3(1.0), cool, pc.grade.z), mix(vec3(1.0), warm, pc.grade.w), smoothstep(0.15, 0.85, l));
    // Lifted toe: the darkest tones keep a little cool detail instead of clipping (sRGB floor ~4-6 of 255).
    c = c + vec3(0.0011, 0.0013, 0.0019) * (1.0 - smoothstep(0.0, 0.03, c));

    // Vignette and grain.
    vec2 d = uv - 0.5;
    c *= 1.0 - pc.params.w * smoothstep(0.2, 0.8, dot(d, d) * 2.0);
    float n = hash(gl_FragCoord.xy + frame.jitter.z * 17.13) + hash(gl_FragCoord.xy * 1.37 - frame.jitter.z * 5.71) - 1.0;
    // Grain fades out in the deepest shadows, where half of it would otherwise clip at 0.
    c += n * pc.params.z * (0.4 + 0.6 * sqrt(max(l, 0.0))) * smoothstep(0.0, 0.012, min(c.r, min(c.g, c.b)));

    outColour = vec4(encodeSrgb(c), 1.0);
}
