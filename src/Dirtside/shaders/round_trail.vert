#version 450

// v0.1.6 (shells): the faint streak of a round's own light (its tracer, a pod's glow) behind it, along the path it really flew: the rules' arc (RoundPath, the same sum),
// over its last pc.more.w seconds of flight. A ribbon turned to the eye, true width (pc.more.z m) but never thinner than pc.more.y pixels, so the arc reads from the
// commander's height. No vertex buffer: SEGMENTS pieces, two triangles each, from the round's own record (Effects/FxRounds.cs).
#include "lighting.glsl"
#include "round_common.glsl"

layout(location = 0) in vec4 iFrom;   // xyz the muzzle (picture space), w seconds it flies
layout(location = 1) in vec4 iTo;     // xyz the burst, w seconds since it left (now)
layout(location = 2) in vec4 iColour; // rgb its light, w brightness

layout(location = 0) out float across;
layout(location = 1) out float along;
layout(location = 2) flat out vec4 light;

const int SEGMENTS = 20;

vec3 arcAt(float t)
{
    float T = max(iFrom.w, 1e-3); t = clamp(t, 0.0, T);
    return mix(iFrom.xyz, iTo.xyz, t / T) + vec3(0.0, 0.5 * GRAVITY * t * (T - t), 0.0);
}

vec3 wayAt(float t)
{
    float T = max(iFrom.w, 1e-3); t = clamp(t, 0.0, T);
    return normalize((iTo.xyz - iFrom.xyz) / T + vec3(0.0, GRAVITY * (0.5 * T - t), 0.0));
}

void main()
{
    int piece = gl_VertexIndex / 6, corner = gl_VertexIndex % 6;
    // corners: 0 (near, -), 1 (near, +), 2 (far, +), 3 (near, -), 4 (far, +), 5 (far, -)
    bool far = corner == 2 || corner == 4 || corner == 5;
    float side = (corner == 1 || corner == 2 || corner == 4) ? 1.0 : -1.0;
    float a = float(piece + (far ? 1 : 0)) / float(SEGMENTS);
    float t = iTo.w - a * pc.more.w;
    vec3 p = arcAt(t);
    vec3 toEye = frame.camera.xyz - p;
    float dist = max(length(toEye), 0.1);
    vec3 sideWay = normalize(cross(wayAt(t), toEye) + vec3(1e-6, 0.0, 0.0));
    float halfWidth = 0.5 * max(pc.more.z, pc.more.y * dist / max(pc.more.x, 1.0));
    p += sideWay * halfWidth * side;
    across = side; along = t < 0.0 ? 1.0 : a; light = iColour;
    gl_Position = frame.viewProj * vec4(p, 1.0);
}
