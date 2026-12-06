// Ghosts (Places/GhostPass.cs, Build 5 item 9): what is being placed or waits to be built, drawn see-through over the finished picture.
#ifndef GHOST_COMMON_GLSL
#define GHOST_COMMON_GLSL
layout(push_constant) uniform GhostPush
{
    mat4 viewProj;   // this frame, without jitter: the picture is already settled
    vec4 camera;     // xyz eye (picture metres), w time (s)
    vec4 sun;        // xyz toward the sun, w 0: the depth step (nothing drawn), 1: the colour step
    vec4 screen;     // 1/width, 1/height, x-ray strength behind things, rim strength
    vec4 look;       // fill opacity, mix toward the tint, rising band strength, depth bias (share)
} pc;
#endif
