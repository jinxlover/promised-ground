#version 450

// Shapes and lights one live particle; premultiplied (glowing ones write alpha 0, so they only add light).
#include "lighting.glsl"
#include "fx_common.glsl"

layout(set = 1, binding = 4) uniform sampler2D sceneDepth;
layout(set = 1, binding = 5) uniform sampler2D volumeDepth;
layout(set = 1, binding = 6) uniform sampler3D billows; // the volumes' detail noise

layout(location = 0) in vec2 vPix;
layout(location = 1) flat in vec4 vSeg;
layout(location = 2) flat in vec4 vRad;
layout(location = 3) flat in vec4 vColour;
layout(location = 4) flat in vec4 vPar;
layout(location = 5) flat in vec3 vSun;
layout(location = 6) flat in vec3 vAmb;
layout(location = 7) flat in vec3 vRight;
layout(location = 8) flat in vec3 vUp;
layout(location = 9) flat in vec3 vBack;
layout(location = 10) flat in vec4 vMotion;
// SceneTargets.Particles: what TAA should know about this pixel (the largest value written wins; see there for the bits).
layout(set = 1, binding = 8, r32ui) uniform coherent uimage2D particleInfo;
// Tested against the scene's depth before shading (this shader writes no depth), so hidden particles leave nothing in particleInfo.
layout(early_fragment_tests) in;

layout(location = 0) out vec4 outColour;

void main()
{
    vec2 ts = vSeg.xy, hs = vSeg.zw, d = hs - ts;
    float rT = vRad.x, rH = vRad.y, len = length(d), seed = vPar.y;
    int shape = int(vPar.x + 0.5);
    vec2 ax = len > 0.5 ? d / len : vec2(1.0, 0.0);
    float a = len > 0.5 ? dot(vPix - ts, ax) : 0.0;
    float s = len > 0.5 ? clamp(a / len, 0.0, 1.0) : 1.0;
    float c = len > 0.5 ? dot(vPix - ts, vec2(-ax.y, ax.x)) : 0.0;
    float dist = length(vPix - (ts + d * s)), r = max(mix(rT, rH, s), 0.01);
    vec3 l = frame.sunDirection.xyz, rgb;
    float cover;
    bool adds = false;
    if (shape == K_GLOW)
    {
        if (seed > 1.5)
        {
            float q = dist / max(r, 1.0);
            cover = exp(-4.5 * q * q) * smoothstep(1.2, 0.8, q);
            rgb = vColour.rgb * vColour.a;
        }
        else if (seed > 0.5)
        {
            // Tracer: the light runs out behind the head.
            cover = 1.0 - smoothstep(r * 0.2, r + 0.9, dist);
            rgb = mix(vColour.rgb, vec3(1.0, 0.86, 0.62), smoothstep(0.82, 1.0, s)) * vColour.a * (0.03 + 0.97 * s * s * s);
        }
        else
        {
            cover = 1.0 - smoothstep(r * 0.25, r + 0.8, dist);
            rgb = vColour.rgb * vColour.a * mix(0.15, 1.0, s * s);
        }
        adds = true;
    }
    else if (shape == K_FLASH)
    {
        // A tongue of burning gas: narrow at the muzzle, full a third of the way out, torn to a point.
        float n = textureLod(billows, vec3(s * 0.3 - seed * 3.7, c / max(rH, 1.0) * 0.16 + seed, seed * 1.9), 0.0).g;
        float along = clamp(a / max(len * 1.25, 1.0), 0.0, 1.0);
        float rr = max(rH, rT) * (0.35 + 1.4 * sqrt(along)) * pow(1.0 - along, 1.15) * (0.45 + 1.0 * n) + 0.35;
        float q = length(vec2(c, max(-a, 0.0)));
        cover = exp(-2.2 * q * q / (rr * rr)) * step(0.0, 1.25 * len - a);
        rgb = mix(vec3(1.0, 0.82, 0.5), vec3(1.0, 0.27, 0.05), clamp(0.35 + 0.75 * along + 0.6 * (q / rr - 0.4), 0.0, 1.0)) * vColour.rgb * vColour.a * (0.5 + n);
        adds = true;
    }
    else if (shape == K_DIRT)
    {
        // A chain of these makes one jet: not a stick but a swarm of clods and crumbs, packed solid along the middle and loose at the
        // edges and the tip. Two sizes of round lump from the billow noise; the thinner the swarm, the smaller the lumps left of it.
        float along = mix(vPar.w, vPar.z, s), over = len > 0.5 ? max(max(-a, a - len), 0.0) : dist;
        float e = length(vec2(c, over)) / r;
        float stretch = clamp(len / r, 1.0, 14.0);
        vec3 nc = vec3(s * stretch * 0.034 + vPar.w * 5.3 + seed * 3.17, c / r * 0.075 + seed * 1.31, seed * 2.71);
        float lumps = textureLod(billows, nc, 0.0).a, crumbs = textureLod(billows, nc * 2.6 + 0.37, 0.0).a;
        float drift = textureLod(billows, vec3(along * 0.5 + seed, seed * 5.1, c / r * 0.03), 0.0).g;
        bool trail = vColour.a < -0.5; // smoke behind a lump: soft, eaten by noise, no clods in it
        float pack = (1.28 - 1.1 * e - 0.40 * smoothstep(0.65, 1.0, along)) * (0.62 + 0.62 * drift) * min(vRad.z, 1.0);
        float fineness = smoothstep(3.0, 9.0, r); // a few pixels wide: no room for lumps, just thinner or thicker
        float body = mix(0.62, max(lumps, crumbs * 0.95), fineness);
        cover = smoothstep(0.98 - 0.9 * pack, 1.12 - 0.9 * pack, body + 0.12);
        cover = mix(0.85 * smoothstep(0.05, 0.75, pack), max(cover, 0.5 * smoothstep(0.1, 0.8, pack)), fineness); // fine dust between; all there is to see from far off
        if (trail)
        {
            float soft = textureLod(billows, nc * 0.55 + seed, 0.0).g * 0.6 + lumps * 0.4;
            cover = smoothstep(0.0, 0.8, (1.05 - e * e) - (1.0 - soft) * 1.15) * 0.8;
        }
        vec2 sx = vec2(-ax.y, ax.x) * sign(c);
        vec3 nrm = normalize((vRight * sx.x - vUp * sx.y) * e * 0.9 + vBack * max(1.05 - 0.6 * e, 0.1) + vUp * 0.2);
        float nl = max(dot(nrm, l), 0.0);
        rgb = vColour.rgb * (0.45 + 0.85 * body) * (vSun * (trail ? 0.35 + 0.8 * nl : 0.07 + 1.35 * nl) + vAmb * (trail ? 0.9 : 0.62));
        rgb += vec3(1.0, 0.36, 0.08) * max(vColour.a, 0.0);
    }
    else if (shape == K_LUMP)
    {
        vec2 o = (vPix - hs) / max(rH, 0.5);
        float cs = cos(vPar.z), sn = sin(vPar.z);
        vec2 t = vec2(cs * o.x + sn * o.y, -sn * o.x + cs * o.y);
        t.x *= 0.78 + 0.35 * fract(seed * 7.3);
        float ang = atan(t.y, t.x);
        float rim = 0.6 + 0.4 * textureLod(billows, vec3(vec2(cos(ang), sin(ang)) * 0.07 + seed * 3.1, seed * 7.7), 0.0).g + 0.05 * sin(5.0 * ang + seed * 91.0);
        float q = length(t);
        cover = clamp((rim - q) * rH + 0.5, 0.0, 1.0);
        float z = sqrt(max(1.0 - q * q / (rim * rim), 0.02));
        vec3 nrm = normalize(vRight * o.x - vUp * o.y + vBack * z);
        vec3 fac = textureLod(billows, vec3(t * 0.12, seed + vPar.z * 0.03), 0.0).gba;
        nrm = normalize(nrm + (fac - 0.5) * 1.1);
        rgb = vColour.rgb * (0.7 + 0.6 * fac.x) * (vSun * max(dot(nrm, l), 0.0) * 1.15 + vAmb * (0.55 + 0.45 * nrm.y)) + vec3(1.0, 0.3, 0.06) * vColour.a;
    }
    else if (shape == K_DOT)
    {
        cover = clamp(r - dist + 0.5, 0.0, 1.0);
        rgb = vColour.rgb * (vSun * 0.7 + vAmb);
    }
    else
    {
        // Smoke or dust: a ball with billows cut into its edge, lit as the sun falls on it and dimmed on the far side.
        vec2 o = (vPix - hs) / max(rH, 0.5);
        float q2 = dot(o, o);
        if (q2 > 1.1) // v0.3.11 (card): past here dens below is under 0 whatever the billows say (it was 1.3: a sixth of every puff read them for nothing)
            discard;
        float turn = seed * 6.28 + vPar.z * 0.5, cs = cos(turn), sn = sin(turn);
        vec2 t = vec2(cs * o.x + sn * o.y, -sn * o.x + cs * o.y);
        vec3 nc = vec3(t * 0.2 + seed * 2.3, seed * 4.7 + vPar.z * 0.12);
        vec4 n = textureLod(billows, nc, 0.0);
        float fine = textureLod(billows, nc * 2.9 + 0.3, 0.0).g;
        float body = n.g * 0.55 + n.r * 0.2 + fine * 0.25;
        float dens = 1.1 - q2 - (1.0 - body) * (1.05 + 0.6 * vPar.z);
        cover = smoothstep(0.0, 0.55, dens);
        vec3 nrm = normalize(vRight * o.x - vUp * o.y + vBack * sqrt(max(1.0 - min(q2, 1.0), 0.05)));
        float through = exp(-1.6 * clamp(0.6 - 0.75 * dot(nrm, l), 0.0, 2.0));
        rgb = vColour.rgb * (0.45 + 1.1 * body) * (vSun * (0.12 + 1.05 * through) + vAmb * (0.75 + 0.3 * nrm.y));
        rgb += mix(vec3(1.0, 0.25, 0.04), vec3(1.0, 0.75, 0.4), clamp(vColour.a / 20.0, 0.0, 1.0)) * vColour.a * smoothstep(0.35, 0.9, body);
    }
    cover = min(cover * (shape == K_DIRT ? min(vRad.z * 4.0, 1.0) : vRad.z), 1.0);
    if (cover < 0.003)
        discard;

    float near = frame.skyColour.w;
    ivec2 px = ivec2(gl_FragCoord.xy);
    float dFrag = near / max(gl_FragCoord.z, 1e-7);
    if (shape == K_PUFF)
        dFrag += vRad.w * 1.4; // back to its middle
    float dScene = near / max(texelFetch(sceneDepth, px, 0).r, 1e-7);
    if (shape == K_PUFF || shape == K_DIRT)
        cover *= clamp((dScene - dFrag) / vRad.w + (shape == K_PUFF ? 1.0 : 0.0), 0.0, 1.0);
    // Behind smoke: the depth where it turns dense, read a few pixels off at random so the fade has no hard line.
    float j = lightingNoise(gl_FragCoord.xy) * 6.2831853;
    vec4 vd = texelFetch(volumeDepth, clamp(px + ivec2(vec2(cos(j), sin(j)) * 3.0), ivec2(0), ivec2(frame.screen.xy) - 1), 0);
    if (vd.g > 0.0)
    {
        float ds = near / vd.g, dh = vd.b > 0.0 ? near / vd.b : 1e9;
        cover *= dFrag <= ds ? 1.0 : dFrag <= dh ? mix(1.0, 0.3, (dFrag - ds) / max(dh - ds, 1e-3)) : 0.3 * exp(-(dFrag - dh) / 0.8);
    }
    if (vd.r > 0.0 && !adds)
        cover *= mix(1.0, shape == K_DIRT ? 0.6 : 0.1, smoothstep(0.6, 3.0, dFrag - near / vd.r));
    if (cover < 0.003)
        discard;
    outColour = adds ? vec4(rgb * cover, 0.0) : vec4(rgb * cover, cover);

    // For TAA: glowing streaks and flashes change too fast for any history (trust it least); soft smoke a little; solid lumps, grains and
    // ribbons of earth are followed to where they were last frame instead.
    float reactive = adds ? cover : shape == K_PUFF ? 0.35 * cover : shape == K_DIRT ? 0.45 * cover : 0.15 * cover;
    bool solid = vMotion.z > 0.5 && cover > 0.5 && (shape == K_LUMP || shape == K_DOT || shape == K_DIRT);
    uint r7 = uint(clamp(reactive, 0.0, 1.0) * 127.0 + 0.5);
    if (r7 > 0u || solid)
    {
        uvec2 m = solid ? uvec2(clamp(round(vMotion.xy * 16.0) + 2048.0, vec2(0.0), vec2(4095.0))) : uvec2(2048u);
        imageAtomicMax(particleInfo, px, (r7 << 25) | (solid ? 1u << 24 : 0u) | (m.x << 12) | m.y);
    }
}
