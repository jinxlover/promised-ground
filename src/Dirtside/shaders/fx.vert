#version 450

// Six vertices a particle, no vertex buffer: a screen quad round the streak from tail to head. Nothing is drawn thinner than
// pc.a.w pixels in radius: thinner things are widened and made fainter by as much.
#include "lighting.glsl"
#include "fx_common.glsl"

layout(std430, set = 1, binding = 3) readonly buffer LitIn { Lit p[]; } lit;

layout(location = 0) out vec2 vPix;
layout(location = 1) flat out vec4 vSeg;    // tail px, head px
layout(location = 2) flat out vec4 vRad;    // tail radius, head radius (px), cover, softness (m)
layout(location = 3) flat out vec4 vColour; // rgb, glow
layout(location = 4) flat out vec4 vPar;    // shape, seed, par.w, place at the tail
layout(location = 5) flat out vec3 vSun;
layout(location = 6) flat out vec3 vAmb;
layout(location = 7) flat out vec3 vRight;
layout(location = 8) flat out vec3 vUp;
layout(location = 9) flat out vec3 vBack;
layout(location = 10) flat out vec4 vMotion; // xy previous minus now (pixels, unjittered), z 1 = known (fx.frag tells TAA)

void main()
{
    Lit L = lit.p[gl_VertexIndex / 6];
    int corner = gl_VertexIndex % 6;
    gl_Position = vec4(-2.0, -2.0, 0.0, 1.0);
    vPix = vec2(0.0);
    vSeg = vRad = vColour = vPar = vec4(0.0);
    vSun = vAmb = vRight = vUp = vBack = vec3(0.0);
    vMotion = vec4(0.0);
    if (L.colour.a <= 0.002)
        return;
    int shape = int(L.par.x + 0.5);
    vec4 ch = frame.viewProj * vec4(L.head.xyz, 1.0), ct = frame.viewProj * vec4(L.tail.xyz, 1.0);
    float nearW = frame.skyColour.w * 1.05;
    if (ch.w < nearW || ct.w < nearW)
        return;
    vec2 hs = (ch.xy / ch.w * 0.5 + 0.5) * frame.screen.xy, ts = (ct.xy / ct.w * 0.5 + 0.5) * frame.screen.xy;
    float rH = 0.5 * L.head.w * pc.a.z / ch.w, rT = 0.5 * L.tail.w * pc.a.z / ct.w, cover = L.colour.a;
    vec2 d = hs - ts;
    float len = length(d);
    float grow = max(pc.a.w / max(max(rH, rT), 1e-4), 1.0);
    bool ball = shape == K_LUMP || shape == K_PUFF || len < 0.25;
    if (grow > 1.0)
    {
        cover /= mix(grow * grow, grow, ball ? 0.0 : clamp(len / (4.0 * pc.a.w), 0.0, 1.0));
        if (cover < 0.004)
            return;
        rH *= grow;
        rT *= grow;
    }
    if (ball)
    {
        ts = hs;
        rT = rH;
        len = 0.0;
    }
    vec2 axis = len > 1e-3 ? d / len : vec2(1.0, 0.0), side = vec2(-axis.y, axis.x);
    float wide = max(rH, rT) * (shape == K_FLASH ? 1.9 : 1.2) + 1.5;
    float u = corner == 1 || corner == 2 || corner == 4 ? 1.0 : 0.0, v = corner == 2 || corner == 4 || corner == 5 ? 1.0 : -1.0;
    vec2 pos = (u < 0.5 ? ts - axis * (rT * 1.2 + 1.5) : hs + axis * (rH * 1.2 + 1.5)) + side * v * wide;
    // Puffs are tested at their near side, so ground and walls never cut a straight line through them (the fragment shader fades them).
    float z = u < 0.5 ? ct.z / ct.w : ch.z / ch.w;
    if (shape == K_PUFF)
        z = frame.skyColour.w / max(ch.w - L.head.w * 0.5, nearW);
    gl_Position = vec4(pos * frame.screen.zw * 2.0 - 1.0, clamp(z, 0.0, 1.0), 1.0);
    vPix = pos;
    vSeg = vec4(ts, hs);
    vRad = vec4(rT, rH, cover, max(L.amb.w, 0.02));
    vColour = vec4(L.colour.rgb, L.par.z);
    vPar = vec4(L.par.x, L.par.y, L.par.w, L.sun.w);
    vSun = L.sun.rgb;
    vAmb = L.amb.rgb;
    vBack = normalize(frame.camera.xyz - L.head.xyz);
    vRight = normalize(cross(vec3(0.0, 1.0, 0.0), vBack) + vec3(1e-5, 0.0, 0.0));
    vUp = cross(vBack, vRight);
    if (L.was.w > 0.5)
    {
        vec4 now = frame.viewProjNoJitter * vec4(L.head.xyz, 1.0), before = frame.prevViewProj * vec4(L.was.xyz, 1.0);
        if (now.w > nearW && before.w > nearW)
            vMotion = vec4((before.xy / before.w - now.xy / now.w) * 0.5 * frame.screen.xy, 1.0, 0.0);
    }
}
