#version 450

// v0.1.6 (shells): an artillery round in the air (Effects/FxRounds.cs): its model at true size, turned nose along its flight and spun about it, where the rules'
// arc (RoundPath) has it now. The colour pass, the prepass with velocity and the shadow cascades share this one vertex shader, so their depths agree to the bit.
#include "lighting.glsl"
#include "round_common.glsl"

invariant gl_Position;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec4 inColor;
// Per round: where it is now (picture space; w its size, 1 as made) and its turn; the same last frame; the pod's contents (rgb, a how much); its glow (rgb, w strength).
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iTurn;
layout(location = 7) in vec4 iBefore;
layout(location = 8) in vec4 iTurnBefore;
layout(location = 9) in vec4 iTint;
layout(location = 10) in vec4 iGlow;

layout(location = 0) out vec3 world;
layout(location = 1) out vec3 normal;
layout(location = 2) out vec4 tangent;
layout(location = 3) out vec2 uv;
layout(location = 4) out vec4 colour;
layout(location = 5) flat out vec4 tint;
layout(location = 6) flat out vec4 glow;
layout(location = 7) out vec4 nowClip;
layout(location = 8) out vec4 beforeClip;

void main()
{
    vec3 p = inPosition * iPlace.w;
    world = iPlace.xyz + roundTurn(iTurn, p);
    normal = roundTurn(iTurn, inNormal);
    tangent = vec4(roundTurn(iTurn, inTangent.xyz), inTangent.w);
    uv = inUv; colour = inColor; tint = iTint; glow = iGlow;
    gl_Position = pc.viewProj * vec4(world, 1.0);
    nowClip = frame.viewProjNoJitter * vec4(world, 1.0);
    beforeClip = frame.prevViewProj * vec4(iBefore.xyz + roundTurn(iTurnBefore, p), 1.0);
}
