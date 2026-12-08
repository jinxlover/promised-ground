#version 450
#include "place_common.glsl"
layout(location = 0) in vec3 local;
layout(location = 1) flat in vec4 state;
layout(location = 2) flat in vec2 sizeSeed;
layout(location = 5) flat in uvec2 grown;
layout(location = 6) flat in vec4 cut;
void main()
{
    if (placeOrGrown(local, state, sizeSeed.x, sizeSeed.y, grown) < 0.0 || placeCutAway(local, cut)) discard;
}
