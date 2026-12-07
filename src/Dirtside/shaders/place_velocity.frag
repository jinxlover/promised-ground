#version 450
#include "place_common.glsl"
layout(location = 0) in vec3 local;
layout(location = 1) flat in vec4 state;
layout(location = 2) flat in vec2 sizeSeed;
layout(location = 3) in vec4 nowClip;
layout(location = 4) in vec4 beforeClip;
layout(location = 5) flat in uvec2 grown;
layout(location = 6) flat in vec4 cut;
layout(location = 0) out vec2 outVelocity;
void main()
{
    if (placeOrGrown(local, state, sizeSeed.x, sizeSeed.y, grown) < 0.0 || placeCutAway(local, cut)) discard;
    outVelocity = (beforeClip.xy / beforeClip.w - nowClip.xy / nowClip.w) * 0.5 * pc.misc.yz;
}
