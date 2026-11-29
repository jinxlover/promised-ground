#version 450

// Six vertices per particle, no vertex buffer: a screen-aligned quad round the particle's streak from tail to head
// (both projected), wide enough for the thicker end. Depth follows the streak (z/w is linear in screen space), so
// a streak running into the ground or behind a mesh is cut where it really passes behind it.
// Thin things are never thinner than pc.draw.z pixels in radius: thinner ones are widened and made fainter by the
// same factor (energy kept), so TAA's jitter cannot make a sub-pixel streak or flake blink in and out.
#include "lighting.glsl"
#include "particle_common.glsl"

layout(std430, set = 1, binding = 1) readonly buffer LitIn { Lit p[]; } lit;

layout(location = 0) out vec2 vPix;
layout(location = 1) flat out vec4 vSeg;    // tail px xy, head px xy
layout(location = 2) flat out vec4 vRad;    // tail radius px, head radius px, alpha scale, kind
layout(location = 3) flat out vec4 vColour;
layout(location = 4) flat out vec4 vParams;
layout(location = 5) flat out vec3 vSun;
layout(location = 6) flat out vec3 vAmb;
layout(location = 7) flat out vec3 vRight;
layout(location = 8) flat out vec3 vUp;
layout(location = 9) flat out vec3 vBack;
// Landed clods only: ground contact point (px xy), lump distance, contact distance; the screen-to-ground matrix
// (px -> ground offset in clod sizes); the sun shadow's offset on the ground (clod sizes), size (m).
layout(location = 10) flat out vec4 vGround;
layout(location = 11) flat out vec4 vGroundInv;
layout(location = 12) flat out vec4 vShadow;

void hide() { gl_Position = vec4(-2.0, -2.0, 0.0, 1.0); }

void main()
{
    int index = gl_VertexIndex / 6;
    int corner = gl_VertexIndex % 6;
    Lit L = lit.p[index];
    if (L.colour.a <= 0.002)
    {
        hide();
        return;
    }
    int kind = int(L.params.x + 0.5);
    vec3 H = L.head.xyz, T = L.tail.xyz;
    vec4 ch = frame.viewProj * vec4(H, 1.0);
    vec4 ct = frame.viewProj * vec4(T, 1.0);
    float nearW = frame.skyColour.w * 1.02;
    if (ch.w < nearW && ct.w < nearW)
    {
        hide();
        return;
    }
    // Clip the streak at the near plane in world space.
    if (ch.w < nearW)
    {
        H = mix(T, H, (nearW - ct.w) / (ch.w - ct.w));
        ch = frame.viewProj * vec4(H, 1.0);
    }
    else if (ct.w < nearW)
    {
        T = mix(H, T, (nearW - ch.w) / (ct.w - ch.w));
        ct = frame.viewProj * vec4(T, 1.0);
    }
    vec2 hs = (ch.xy / ch.w * 0.5 + 0.5) * frame.screen.xy;
    vec2 ts = (ct.xy / ct.w * 0.5 + 0.5) * frame.screen.xy;
    float rH = 0.5 * L.head.w * pc.draw.x / ch.w;
    float rT = 0.5 * L.tail.w * pc.draw.x / ct.w;
    vec2 d = hs - ts;
    float len = length(d);
    bool point = kind == KIND_CLOD || kind == KIND_CLOD_LANDED || kind == KIND_SNOWPUFF || kind == KIND_FLAKE || len < 0.25;

    float alphaScale = 1.0;
    float rMaxRaw = max(max(rH, rT), 1e-4);
    float grow = max(pc.draw.z / rMaxRaw, 1.0);
    if (grow > 1.0)
    {
        float streak = point ? 0.0 : clamp(len / (4.0 * pc.draw.z), 0.0, 1.0);
        alphaScale /= mix(grow * grow, grow, streak);
        rH *= grow;
        rT *= grow;
    }
    if (kind == KIND_FLAKE)
    {
        // Out of focus near the lens: a big soft disc with the same total light.
        float blur = clamp(pc.draw.y * max(pc.info.w / ch.w - 1.0, 0.0), 0.0, 44.0);
        float r2 = sqrt(rH * rH + blur * blur);
        alphaScale *= (rH * rH) / (r2 * r2);
        // Never a huge disc: capped at 48 px, and faded out as a flake comes within ~2.5 m of the lens.
        float capped = min(r2, 48.0);
        alphaScale *= smoothstep(1.0, 2.5, ch.w);
        rH = rT = capped;
    }
    // Nothing grows past 400 px in radius (a streak through the near plane), and so never fills the screen.
    rH = min(rH, 400.0);
    rT = min(rT, 400.0);
    if (point)
    {
        ts = hs;
        rT = rH;
        d = vec2(1.0, 0.0);
        len = 0.0;
    }

    vec2 axis = len > 1e-3 ? d / len : vec2(1.0, 0.0);
    vec2 side = vec2(-axis.y, axis.x);
    // Room for ragged edges (spray) and the anti-aliasing pixel.
    // Margins hold everything the fragment shader can draw: ragged edges (1.2 r), a flame's curl (up to ~2.1 r),
    // the rounded tail cap (1.5 rT) and head cap plus loose grains (1.3 rH), and the anti-aliasing pixel.
    float halfWidth = max(rH, rT) * (kind == KIND_FLAME ? 2.3 : 1.35) + 1.5;
    int u = (corner == 1 || corner == 2 || corner == 4) ? 1 : 0;
    int v = (corner == 2 || corner == 4 || corner == 5) ? 1 : 0;
    vec2 pos = (u == 0 ? ts - axis * (rT * 1.6 + 1.5) : hs + axis * (rH * 1.4 + 1.5)) + side * (v == 0 ? -halfWidth : halfWidth);
    float z = clamp(u == 0 ? ct.z / ct.w : ch.z / ch.w, 0.0, 1.0);

    vGround = vec4(hs, ch.w, ch.w);
    vGroundInv = vec4(0.0);
    vShadow = vec4(0.0);
    if (kind == KIND_CLOD_LANDED)
    {
        // The lump lies sunk in the snow; round it on the ground: a soft contact shadow cast away from the sun and
        // a ragged splash of earth. The quad covers that ground patch and sits nearer the camera than all of it, so
        // the depth test never cuts it; particle.frag tests the lump and the ground patch against the scene itself.
        float size = L.head.w;
        vec3 G = H - vec3(0.0, CLOD_REST_LIFT * size, 0.0);
        vec4 cg = frame.viewProj * vec4(G, 1.0);
        vec4 cx = frame.viewProj * vec4(G + vec3(size, 0.0, 0.0), 1.0);
        vec4 cz = frame.viewProj * vec4(G + vec3(0.0, 0.0, size), 1.0);
        vec2 gs = (cg.xy / cg.w * 0.5 + 0.5) * frame.screen.xy;
        vec2 ex = (cx.xy / cx.w * 0.5 + 0.5) * frame.screen.xy - gs;
        vec2 ez = (cz.xy / cz.w * 0.5 + 0.5) * frame.screen.xy - gs;
        float det = ex.x * ez.y - ex.y * ez.x;
        if (abs(det) < 1e-4 || cg.w < nearW)
        {
            hide();
            return;
        }
        // Inverse of [ex ez] (columns), stored column by column.
        vGroundInv = vec4(ez.y, -ex.y, -ez.x, ex.x) / det;
        vec3 l = frame.sunDirection.xyz;
        vec2 shadow = -l.xz / max(l.y, 0.2) * 0.32;
        float sl = length(shadow);
        shadow *= min(sl, 1.1) / max(sl, 1e-4);
        vShadow = vec4(shadow, size, 0.0);
        vGround = vec4(gs, ch.w, cg.w);
        float reach = (1.9 + length(shadow)) * max(length(ex), length(ez)) + rH * 1.4 + 2.0;
        pos = gs + vec2(u == 0 ? -reach : reach, v == 0 ? -reach : reach);
        vec3 toEye = normalize(frame.camera.xyz - G);
        vec4 cn = frame.viewProj * vec4(G + toEye * min(2.2 * size + 0.3, max(cg.w - nearW * 1.5, 0.0)), 1.0);
        z = clamp(cn.z / cn.w, 0.0, 1.0);
    }
    gl_Position = vec4(pos * frame.screen.zw * 2.0 - 1.0, z, 1.0);

    vec3 back = normalize(frame.camera.xyz - H);
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), back) + vec3(1e-5, 0.0, 0.0));
    vPix = pos;
    vSeg = vec4(ts, hs);
    vRad = vec4(rT, rH, alphaScale, float(kind));
    vColour = L.colour;
    vParams = L.params;
    vSun = L.sun.rgb;
    vAmb = L.ambient.rgb;
    vRight = right;
    vUp = cross(back, right);
    vBack = back;
}
