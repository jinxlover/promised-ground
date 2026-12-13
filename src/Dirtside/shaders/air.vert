#version 450

// v0.3.10 (v0310-picture): one piece of an aircraft (Flight/AirPass.cs), where it is now and where it was last frame. The colour pass, the prepass with velocity and the shadow cascades share this one
// vertex shader, so their depths agree to the bit.
#include "lighting.glsl"
#include "air_common.glsl"

invariant gl_Position;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec4 inColor;
// Per piece: its place now (picture space; w how much of it is there, 1 all) and its turn; the same last frame (w: its length along its own Y, 1 as made: a rope running out).
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iTurn;
layout(location = 7) in vec4 iBefore;
layout(location = 8) in vec4 iTurnBefore;

layout(location = 0) out vec3 world;
layout(location = 1) out vec3 normal;
layout(location = 2) out vec4 tangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 colour;
layout(location = 5) flat out float fade;
layout(location = 6) out vec4 nowClip;
layout(location = 7) out vec4 beforeClip;

void main()
{
    vec3 p = inPosition * vec3(1.0, iBefore.w, 1.0);
    world = iPlace.xyz + airTurn(iTurn, p);
    normal = airTurn(iTurn, inNormal);
    tangent = vec4(airTurn(iTurn, inTangent.xyz), inTangent.w);
    uv = inUv; colour = inColor; fade = iPlace.w;
    gl_Position = pc.viewProj * vec4(world, 1.0);
    nowClip = frame.viewProjNoJitter * vec4(world, 1.0);
    beforeClip = frame.prevViewProj * vec4(iBefore.xyz + airTurn(iTurnBefore, p), 1.0);
}
