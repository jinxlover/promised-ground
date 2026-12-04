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
        cover = 1.0 - smoothstep(r * 0.25, r + 0.8, dist);
        rgb = vColour.rgb * vColour.a * mix(0.15, 1.0, s * s);
        adds = true;
    }
    else if (shape == K_FLASH)
    {
        float n = textureLod(billows, vec3(s * 0.22 - seed * 3.7, c / max(rH, 1.0) * 0.12 + seed, seed * 1.9), 0.0).g;
        float rr = mix(rT, rH, sin(min(s * 1.7, 1.0) * 3.1416)) * (0.55 + 0.9 * n) * sqrt(max(1.0 - s * s, 0.0)) + 0.4;
        float q = length(vec2(c, max(-a, 0.0)));
        cover = 1.0 - smoothstep(rr * 0.25, rr * 1.25, q);
        rgb = mix(vec3(1.0, 0.8, 0.5), vec3(1.0, 0.3, 0.06), smoothstep(0.1, 0.9, s)) * vColour.rgb * vColour.a * (0.5 + n);
        adds = true;
    }
    else if (shape == K_DIRT)
    {
        // A chain of these makes one jet: the noise runs on from link to link (place along the jet), the ends overlap softly.
        float along = mix(vPar.w, vPar.z, s);
        vec3 nc = vec3(along * 1.15 + seed * 7.1, c / r * 0.1 + seed * 3.3, seed * 5.7 + along * 0.2);
        vec4 n = textureLod(billows, nc, 0.0);
        vec4 f = textureLod(billows, nc * vec3(3.3, 4.1, 3.7) + 0.4, 0.0);
        float body = n.g * 0.6 + f.b * 0.4;
        float rr = r * (0.45 + 0.85 * n.b);
        float e = abs(c) / rr;
        float big = smoothstep(6.0, 40.0, r);
        cover = 1.0 - smoothstep(mix(0.75, 0.35, big), 1.0 + 0.6 / max(rr, 0.6), e);
        // Broken up toward the tip and as it thins: clods and gaps, not a stick.
        float gaps = smoothstep(0.25, 1.0, along) * 0.5 + 0.42 * (1.0 - vRad.z) - 0.02;
        cover *= smoothstep(gaps - 0.1, gaps + 0.16, body + 0.22 * (1.0 - e));
        float endT = clamp(1.0 + a / max(rT * 0.8, 1.0), 0.0, 1.0), endH = clamp(1.0 - (a - len) / max(rH * 0.8, 1.0), 0.0, 1.0);
        cover *= endT * endH;
        vec2 sx = vec2(-ax.y, ax.x) * sign(c);
        vec3 nrm = normalize((vRight * sx.x - vUp * sx.y) * e * 0.9 + vBack * max(1.05 - 0.6 * e, 0.1) + vUp * 0.2);
        float nl = max(dot(nrm, l), 0.0);
        rgb = vColour.rgb * (0.55 + 0.9 * body) * (vSun * (0.18 + 0.95 * nl) + vAmb * 0.8);
        rgb += vec3(1.0, 0.36, 0.08) * vColour.a;
    }
    else if (shape == K_LUMP)
    {
        vec2 o = (vPix - hs) / max(rH, 0.5);
        float cs = cos(vPar.z), sn = sin(vPar.z);
        vec2 t = vec2(cs * o.x + sn * o.y, -sn * o.x + cs * o.y);
        t.x *= 0.78 + 0.35 * fract(seed * 7.3);
        float ang = atan(t.y, t.x);
        float rim = 0.74 + 0.12 * sin(3.0 * ang + seed * 40.0) + 0.08 * sin(5.0 * ang + seed * 91.0);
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
        if (q2 > 1.3)
            discard;
        float turn = seed * 6.28 + vPar.z * 0.5, cs = cos(turn), sn = sin(turn);
        vec2 t = vec2(cs * o.x + sn * o.y, -sn * o.x + cs * o.y);
        vec3 nc = vec3(t * 0.085, seed * 4.7 + vPar.z * 0.09);
        vec4 n = textureLod(billows, nc, 0.0);
        float fine = textureLod(billows, nc * 2.9 + 0.3, 0.0).g;
        float body = n.g * 0.55 + n.r * 0.2 + fine * 0.25;
        float dens = 1.0 - q2 - (1.0 - body) * (0.75 + 0.5 * vPar.z);
        cover = smoothstep(-0.05, 0.5, dens);
        vec3 nrm = normalize(vRight * o.x - vUp * o.y + vBack * sqrt(max(1.0 - min(q2, 1.0), 0.05)));
        float through = exp(-1.6 * clamp(0.6 - 0.75 * dot(nrm, l), 0.0, 2.0));
        rgb = vColour.rgb * (0.45 + 1.1 * body) * (vSun * (0.12 + 1.05 * through) + vAmb * (0.75 + 0.3 * nrm.y));
        rgb += mix(vec3(1.0, 0.25, 0.04), vec3(1.0, 0.75, 0.4), clamp(vColour.a / 20.0, 0.0, 1.0)) * vColour.a * smoothstep(0.35, 0.9, body);
    }
    cover = min(cover * vRad.z, 1.0);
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
        cover *= mix(1.0, shape == K_DIRT ? 0.4 : 0.1, smoothstep(0.6, 3.0, dFrag - near / vd.r));
    if (cover < 0.003)
        discard;
    outColour = adds ? vec4(rgb * cover, 0.0) : vec4(rgb * cover, cover);
}
