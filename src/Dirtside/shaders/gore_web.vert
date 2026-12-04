#version 450
// Sheets (a patch of fluid thrown as one piece) and strings (one strand): every point flies its own path, so the patch stretches
// and sags on its own. pc.info.y, z: cells across and along; 1 across is a string, a card turned to the eye.
#include "gore_common.glsl"
invariant gl_Position;
layout(location = 0) out vec2 uv;            // x -1..1 across, y 0..1 slow end to fast end
layout(location = 1) flat out vec4 shape;    // t / life, chance, human, tear
layout(location = 2) out vec3 world;
layout(location = 3) out vec3 nor;
layout(location = 4) out vec3 tanU;
layout(location = 5) out vec3 tanV;
layout(location = 6) out vec4 nowClip;
layout(location = 7) out vec4 beforeClip;
layout(location = 8) flat out float strand;
layout(location = 9) out float widthPx;

GoreWeb w; float seed;

vec3 speedAt(vec2 g)
{
    // Uneven: no two parts leave alike.
    float a = gnoise(vec2(g.x * 1.6 + 7.0, g.y * 2.1 + 3.0), uint(seed * 4096.0)) - 0.5, b = gnoise(vec2(g.x * 2.3 + 17.0, g.y * 2.9 + 13.0), uint(seed * 4096.0) + 5u) - 0.5;
    if (strand > 0.5)
    {
        uint s = uint(seed * 4096.0); float bend = gnoise(vec2(g.y * 2.2 + 5.0, 1.5), s + 7u) - 0.5, wave = gnoise(vec2(g.y * 6.5 + 5.0, 4.5), s + 8u) - 0.5, up = gnoise(vec2(g.y * 3.4 + 5.0, 7.5), s + 9u) - 0.5;
        return w.speedLife.xyz + w.reachDrag.xyz * (g.y + 0.35 * up * g.y * (1.0 - g.y)) + w.sideWidth.xyz * (bend * 1.7 + wave * 0.45) * g.y + vec3(0.0, length(w.sideWidth.xyz) * up * g.y * 1.2, 0.0);
    }
    float reach = g.y * (strand > 0.5 ? 1.0 : 0.72 + 0.28 * cos(g.x * 1.5) + 0.75 * a);
    return w.speedLife.xyz + w.reachDrag.xyz * reach + w.sideWidth.xyz * (g.x * (0.45 + 0.55 * g.y) + b * 0.9 * g.y) + vec3(0.0, 1.1 * a * g.y, 0.0) * (strand > 0.5 ? 0.8 : 1.0);
}
vec3 pointAt(vec2 g, float t) { return toWorld(flight(w.fromBirth.xyz + w.carryChance.xyz * t, speedAt(g), w.reachDrag.w, t)); }

void main()
{
    strand = pc.info.y < 1.5 ? 1.0 : 0.0; w = strand > 0.5 ? strings[gl_InstanceIndex] : sheets[gl_InstanceIndex]; seed = w.carryChance.w;
    float t = GORE_TIME - w.fromBirth.w, life = w.speedLife.w;
    gl_Position = vec4(0.0, 0.0, -1.0, 1.0); uv = vec2(0.0); shape = vec4(0.0); world = nor = tanU = tanV = vec3(0.0, 1.0, 0.0); nowClip = beforeClip = vec4(0.0, 0.0, 0.0, 1.0); widthPx = 1.0;
    if (t < 0.0 || t >= life) return;
    int quad = gl_VertexIndex / 6, across = int(pc.info.y); ivec2 cell = ivec2(quad % across, quad / across);
    ivec2 c = cell + ivec2[](ivec2(0, 0), ivec2(1, 0), ivec2(1, 1), ivec2(0, 0), ivec2(1, 1), ivec2(0, 1))[gl_VertexIndex % 6];
    vec2 g = vec2(float(c.x) / float(across) * 2.0 - 1.0, float(c.y) / pc.info.z); uv = g; shape = vec4(t / life, seed, w.more.x, w.more.y);
    float tb = max(GORE_BEFORE - w.fromBirth.w, 0.0); vec3 off = vec3(0.0);
    if (strand > 0.5)
    {
        vec3 p = pointAt(vec2(0.0, g.y), t), v = pointAt(vec2(0.0, g.y + 0.04), t) - p;
        vec3 e = pc.eye.w > 0.5 ? pc.eye.xyz - p : pc.eye.xyz; float far = length(e); e /= far;
        vec3 s = cross(e, v); float l = length(s); s = l > 1e-5 ? s / l : vec3(1.0, 0.0, 0.0);
        // Thins as it stretches, and gathers into beads before it parts.
        float bead = 0.5 + 0.5 * sin(g.y * (13.0 + 11.0 * seed) + seed * 40.0), pull = smoothstep(0.05, 0.6, t);
        float r = w.sideWidth.w * mix(1.0, 0.30 + 1.15 * bead * bead, pull) * mix(0.25, 1.0, smoothstep(0.0, 0.35, g.y)) * (0.75 + 0.5 * gnoise(vec2(g.y * 5.0, 2.0), uint(seed * 4096.0) + 3u)) * (1.0 + 1.3 * smoothstep(0.80, 0.93, g.y)) * smoothstep(1.0, 0.95, g.y) / (1.0 + 0.9 * t);
        widthPx = pc.eye.w > 0.5 ? r * goreP.view.x / far : 2.0; r *= max(1.0, 0.7 / max(widthPx, 0.02));
        off = s * g.x * r; world = p + off; nor = e; tanU = s; tanV = normalize(v + 1e-6);
    }
    else
    {
        world = pointAt(g, t); vec3 du = pointAt(g + vec2(0.08, 0.0), t) - world, dv = pointAt(g + vec2(0.0, 0.05), t) - world;
        tanU = du / 0.08; tanV = dv / 0.05; nor = normalize(cross(du, dv) + 1e-9);
    }
    gl_Position = pc.viewProj * vec4(world, 1.0);
    if (pc.eye.w > 0.5) { nowClip = frame.viewProjNoJitter * vec4(world, 1.0); beforeClip = frame.prevViewProj * vec4(pointAt(strand > 0.5 ? vec2(0.0, g.y) : g, tb) + off, 1.0); }
}
