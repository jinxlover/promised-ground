#version 450
#include "place_common.glsl"
layout(location = 0) in vec3 local;
layout(location = 1) flat in vec4 state;
layout(location = 2) flat in vec2 sizeSeed;
layout(location = 3) in vec4 nowClip;
layout(location = 4) in vec4 beforeClip;
layout(location = 0) out vec2 outVelocity;
void main()
{
    if ((state.x < 0.999 || state.y < 0.5) && placeThere(local, state, sizeSeed.x, sizeSeed.y) < 0.0) discard;
    outVelocity = (beforeClip.xy / beforeClip.w - nowClip.xy / nowClip.w) * 0.5 * pc.misc.yz;
}
