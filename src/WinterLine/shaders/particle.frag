#version 450

// Shapes and shades one particle; output is premultiplied (sparks: alpha 0, so they add light).
// Shapes: sparks a soft hot core brightest at the head; spray (fingers, snow spikes) a tapered ribbon with a ragged
// wobbling edge and a fat tip, the root glowing from the fire for a moment; grains small hard dots; clods lumpy discs
// lit through a tumbling fake normal; snow puffs soft lumpy balls; flakes soft discs.
// Then: soft fade where it meets the scene (no hard cut lines), and hidden behind dark smoke (SceneTargets.VolumeDepth
// g/b: smoke that is not glowing), so a spark inside the hot core shows but not one behind dense smoke.
#include "lighting.glsl"
#include "particle_common.glsl"

layout(set = 1, binding = 2) uniform sampler2D sceneDepth;
layout(set = 1, binding = 3) uniform sampler2D volumeDepth;

layout(location = 0) in vec2 vPix;
layout(location = 1) flat in vec4 vSeg;
layout(location = 2) flat in vec4 vRad;
layout(location = 3) flat in vec4 vColour;
layout(location = 4) flat in vec4 vParams;
layout(location = 5) flat in vec3 vSun;
layout(location = 6) flat in vec3 vAmb;
layout(location = 7) flat in vec3 vRight;
layout(location = 8) flat in vec3 vUp;
layout(location = 9) flat in vec3 vBack;

layout(location = 0) out vec4 outColour;

float hash1(float x) { return fract(sin(x * 127.1 + 311.7) * 43758.5453); }

// Smooth 1D value noise, 0..1.
float noise1(float x)
{
    float i = floor(x), f = fract(x);
    return mix(hash1(i), hash1(i + 1.0), f * f * (3.0 - 2.0 * f));
}

// Sphere normal at disc offset o (-1..1, screen y down), in world space.
vec3 discNormal(vec2 o)
{
    float z = sqrt(max(1.0 - dot(o, o), 0.04));
    return normalize(vRight * o.x - vUp * o.y + vBack * z);
}

void main()
{
    vec2 p = vPix;
    vec2 ts = vSeg.xy, hs = vSeg.zw;
    float rT = vRad.x, rH = vRad.y;
    int kind = int(vRad.w + 0.5);
    vec2 d = hs - ts;
    float l2 = dot(d, d);
    float s = l2 > 1e-4 ? clamp(dot(p - ts, d) / l2, 0.0, 1.0) : 1.0;
    float dist = length(p - (ts + d * s));
    float r = mix(rT, rH, s);
    float seed = vParams.w * 97.3;
    vec3 albedo = vColour.rgb;
    vec3 l = frame.sunDirection.xyz;

    float cover;
    vec3 rgb;
    bool additive = false;
    if (kind == KIND_SPARK)
    {
        // Hot core with a soft glow round it; the burning head brightest, cooling toward the tail.
        float core = 1.0 - smoothstep(r * 0.3, r + 0.8, dist);
        cover = core;
        rgb = albedo * vParams.z * mix(0.22, 1.0, s * s);
        additive = true;
    }
    else if (kind == KIND_FINGER || kind == KIND_SNOWSPIKE)
    {
        // Ragged spray: the edge wobbles along the streak, differently on each side, and the tip breaks into lumps.
        float lenPx = max(sqrt(l2), 1e-3);
        vec2 ax = d / lenPx;
        vec2 across = vec2(-ax.y, ax.x);
        float a = dot(p - ts, ax), c = dot(p - ts, across);
        float su = a / lenPx; // unclamped: < 0 behind the root, > 1 past the tip
        float along = s * lenPx / max(rH, 1.0);
        float sideSign = sign(c);
        float wob = noise1(along * 2.6 + seed + sideSign * 7.3);
        float rr = r * (0.78 + 0.34 * wob);
        // Pointed ends instead of round caps.
        if (su > 1.0)
            rr *= max(1.0 - (su - 1.0) * lenPx / max(rH * 1.3, 1.0), 0.0);
        else if (su < 0.0)
            rr *= max(1.0 + su * lenPx / max(rT * 1.5, 1.0), 0.0);
        float soft = kind == KIND_SNOWSPIKE ? max(rr * 0.35, 0.8) : max(rr * 0.12, 0.8);
        float ribbon = clamp((rr - abs(c)) / soft + 0.5, 0.0, 1.0);
        // The outer part breaks up into fine particles: hashed cells along and across the streak, a dot in some.
        float cs = max(rH * 0.42, 1.6);
        vec2 g = vec2(a, c) / cs;
        vec2 cell = floor(g);
        float h1 = hash1(dot(cell, vec2(12.9898, 78.233)) + seed);
        float h2 = hash1(dot(cell, vec2(39.3468, 11.135)) + seed * 1.37);
        float h3 = hash1(dot(cell, vec2(73.156, 52.235)) + seed * 0.71);
        vec2 centre = 0.18 + 0.64 * vec2(h2, h3);
        float h4 = hash1(dot(cell, vec2(5.731, 91.17)) + seed * 2.3);
        float dotCover = clamp(cs * (0.08 + 0.26 * h4 * h4) - length((fract(g) - centre) * cs) + 0.5, 0.0, 1.0);
        float suCell = (cell.x + 0.5) * cs / lenPx;
        float region = smoothstep(0.6, 0.9, suCell) * (1.0 - smoothstep(1.15, 1.45, suCell))
                     * step(abs((cell.y + 0.5) * cs), rH * (0.6 + 0.9 * h3)) * step(h1, 0.42);
        float breakup = smoothstep(0.8, 1.15, su);
        // Motion-blurred earth, not a solid strip: fine lines along the flight, so it reads as a stream of grains.
        float lines = noise1(c / max(rH * 0.16, 0.7) + seed * 1.9);
        float density = kind == KIND_SNOWSPIKE ? 0.6 + 0.4 * lines : 0.72 + 0.28 * lines;
        cover = max(ribbon * density * (1.0 - 0.7 * breakup), dotCover * region);
        float body = 1.0 - abs(c) / max(rr, 1e-3);
        vec3 n = normalize(vUp * 0.6 + vBack * 0.8 + vRight * (sideSign * (1.0 - body) * 0.6));
        float nl = max(dot(n, l), 0.0);
        // Lumpy earth: blotches along and across, darker at the ragged edges.
        float blotch = noise1(a / max(rH * 0.7, 1.0) + seed * 0.37 + floor(c / max(rH * 0.5, 1.0)) * 3.1);
        float shade = (0.65 + 0.6 * blotch) * mix(0.75, 1.0, smoothstep(0.0, 0.5, body));
        rgb = albedo * shade * (vSun * (0.25 + 0.5 * nl) + vAmb * 0.75);
        // The root glows orange from the fire for a moment after the burst.
        vec3 fire = kind == KIND_FINGER ? vec3(1.0, 0.45, 0.12) : vec3(1.0, 0.7, 0.45);
        rgb += fire * vParams.z * pow(1.0 - s, 3.0);
    }
    else if (kind == KIND_GRAIN)
    {
        cover = clamp(r - dist + 0.5, 0.0, 1.0);
        rgb = albedo * (vSun * 0.7 + vAmb);
    }
    else if (kind == KIND_CLOD)
    {
        vec2 o = p - hs;
        float ang = atan(o.y, o.x) - vParams.y;
        float lump = 1.0 + 0.17 * sin(3.0 * ang + seed) + 0.1 * sin(5.0 * ang + 2.0 * seed);
        float rr = rH * 0.85 * lump;
        cover = clamp(rr - length(o) + 0.5, 0.0, 1.0);
        vec2 q = o / max(rr, 0.5);
        vec3 n = discNormal(q);
        // Facets that turn with the tumble.
        float sp = vParams.y;
        n = normalize(n + 0.4 * vec3(sin(sp * 1.3 + q.x * 3.7 + seed), cos(sp + q.y * 3.9), sin(sp * 0.7 + q.x * 2.9 - q.y * 2.3)));
        float nl = max(dot(n, l), 0.0);
        rgb = albedo * (vSun * nl * 1.15 + vAmb * (0.55 + 0.45 * n.y));
    }
    else if (kind == KIND_SNOWPUFF)
    {
        vec2 o = (p - hs) / max(rH, 0.5);
        float ang = atan(o.y, o.x);
        float rad = length(o) / (0.8 + 0.25 * noise1(ang * 2.5 + seed));
        float fluff = noise1(ang * 4.0 + rad * 3.0 + seed * 1.7);
        cover = exp(-rad * rad * 3.2) * smoothstep(1.2, 0.3, rad) * (0.65 + 0.35 * fluff);
        vec3 n = discNormal(o * 0.8);
        float nl = max(dot(n, l), 0.0);
        rgb = albedo * (vSun * (0.4 + 0.6 * nl) + vAmb);
    }
    else
    {
        // Flake.
        float rad = length(p - hs) / max(rH, 0.5);
        cover = 1.0 - smoothstep(0.3, 1.0, rad);
        rgb = albedo * (vSun * 0.75 + vAmb);
    }
    cover *= vColour.a * vRad.z;

    // Soft contact with the scene, then the smoke in front.
    float near = frame.skyColour.w;
    float dFrag = near / max(gl_FragCoord.z, 1e-7);
    ivec2 px = ivec2(gl_FragCoord.xy);
    float zs = texelFetch(sceneDepth, px, 0).r;
    float dScene = zs > 0.0 ? near / zs : 1e9;
    float softRange = kind == KIND_SNOWPUFF ? 0.8 : kind == KIND_FLAKE ? 0.25 : 0.06;
    cover *= clamp((dScene - dFrag) / softRange, 0.0, 1.0);
    vec4 vd = texelFetch(volumeDepth, px, 0);
    if (vd.g > 0.0)
    {
        float ds = near / vd.g;
        float dh = vd.b > 0.0 ? near / vd.b : 1e9;
        float seen = dFrag <= ds ? 1.0
                   : dFrag <= dh ? mix(1.0, 0.3, (dFrag - ds) / max(dh - ds, 1e-3))
                   : 0.3 * exp(-(dFrag - dh) / 0.6);
        cover *= seen;
    }
    if (cover < 0.002)
        discard;
    outColour = additive ? vec4(rgb * cover, 0.0) : vec4(rgb * cover, cover);
}
