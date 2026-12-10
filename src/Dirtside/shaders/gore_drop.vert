#version 450
// A drop in flight: a card along its path, long when fast. Too small to see: one pixel wide and shown only part of the time.
#include "gore_common.glsl"
invariant gl_Position;
layout(location = 0) out vec2 q;              // in radii: x along the flight (head at +1), y across
layout(location = 1) flat out vec4 shape;     // tail length in radii, cover, chance, human
layout(location = 2) out vec3 world;
layout(location = 3) flat out vec3 along;
layout(location = 4) flat out vec3 across;
layout(location = 5) flat out vec3 toEye;
layout(location = 6) out vec4 nowClip;
layout(location = 7) out vec4 beforeClip;

void main()
{
    GoreDrop d = drops[gl_InstanceIndex]; float t = GORE_TIME - d.fromBirth.w, r = d.shape.x;
    gl_Position = vec4(0.0, 0.0, -1.0, 1.0); q = vec2(0.0); shape = vec4(0.0); world = vec3(0.0); along = across = toEye = vec3(0.0, 1.0, 0.0); nowClip = beforeClip = vec4(0.0, 0.0, 0.0, 1.0);
    if (t < 0.0 || t >= d.speedLife.w || (pc.info.x > 0.5 && r < max(0.012, pc.info.w * 0.7))) return;
    vec3 p = toWorld(flight(d.fromBirth.xyz, d.speedLife.xyz, d.shape.y, t)), v = flightSpeed(d.speedLife.xyz, d.shape.y, t);
    float salve = d.shape.w > 1.5 ? 2.0 + clamp(1.0 - t / max(d.speedLife.w, 0.01), 0.0, 1.0) : d.shape.w; // v0.3.1 (v031-medbug): liquid 2, the Medbug's salve: a drop that lands rests there as a bead and its light goes out
    if (d.shape.w > 1.5) { vec4 g = groundAt(p.xz + goreP.origin.xy); if (g.w > -1e8 && p.y < g.w + r * 0.6) { p.y = g.w + r * 0.6; v = vec3(0.0); } }
    vec3 e = pc.eye.w > 0.5 ? pc.eye.xyz - p : pc.eye.xyz; float far = length(e); e /= far;
    float pixels = pc.eye.w > 0.5 ? r * goreP.view.x / far : 1.0, cover = 1.0;
    if (pixels < 0.75) { cover = clamp(pixels / 0.75, 0.05, 1.0); r *= 0.75 / max(pixels, 0.01); }
    vec3 flat_ = v - e * dot(v, e); float s = length(flat_); along = s > 1e-3 ? flat_ / s : normalize(cross(e, vec3(0.31, 0.9, 0.2))); across = cross(e, along); toEye = e;
    // Young drops are still strings; they round off as they fly.
    float tail = clamp(s * mix(0.030, 0.012, smoothstep(0.0, 0.5, t)) / r, 0.0, 11.0);
    vec2 c = vec2[](vec2(-1, -1), vec2(1, -1), vec2(1, 1), vec2(-1, -1), vec2(1, 1), vec2(-1, 1))[gl_VertexIndex];
    q = vec2(c.x < 0.0 ? -1.0 - tail : 1.0, c.y) * 1.05;
    world = p + (along * q.x + across * q.y) * r; shape = vec4(tail, cover, d.shape.z, salve);
    gl_Position = pc.viewProj * vec4(world, 1.0);
    if (pc.eye.w > 0.5)
    {
        vec3 before = toWorld(flight(d.fromBirth.xyz, d.speedLife.xyz, d.shape.y, max(GORE_BEFORE - d.fromBirth.w, 0.0)));
        nowClip = frame.viewProjNoJitter * vec4(world, 1.0); beforeClip = frame.prevViewProj * vec4(world - p + before, 1.0);
    }
}
