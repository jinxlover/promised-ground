#version 450
// A broken-off part, flying or lying.
#include "gore_common.glsl"
invariant gl_Position;
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec4 inColour;
layout(location = 0) out vec3 world;
layout(location = 1) out vec3 normal;
layout(location = 2) out vec4 tangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 colour;
layout(location = 5) out vec3 own;             // place on the piece, metres at size 1
layout(location = 6) flat out uint which;
layout(location = 7) out vec4 nowClip;
layout(location = 8) out vec4 beforeClip;

void main()
{
    which = visible[gl_InstanceIndex]; GorePiece p = pieces[which];
    own = inPosition; world = toWorld(p.posScale.xyz) + turn(p.quat, inPosition * p.posScale.w);
    // What lies there is trodden and sinks in: every part of it comes down towards the ground, so a heap is low.
    float sunk = smoothstep(2.5, 11.0, GORE_TIME - p.birth) * (0.42 + 0.30 * p.chance);
    if (sunk > 0.0) { float g = groundAt(p.posScale.xz).w; if (g > -1e8 && world.y > g && p.posScale.y < g + 2.5) world.y = g + (world.y - g) * (1.0 - sunk) - 0.015 * sunk; }
    normal = turn(p.quat, inNormal); tangent = vec4(turn(p.quat, inTangent.xyz), inTangent.w); uv = inUv; colour = inColour;
    gl_Position = pc.viewProj * vec4(world, 1.0);
    nowClip = frame.viewProjNoJitter * vec4(world, 1.0); beforeClip = frame.prevViewProj * vec4(toWorld(p.prevPos.xyz) + turn(p.prevQuat, inPosition * p.posScale.w), 1.0);
}
