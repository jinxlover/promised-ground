#version 450
#include "place_common.glsl"
layout(location = 0) in vec3 local;
layout(location = 1) flat in vec4 state;
layout(location = 2) flat in vec2 sizeSeed;
void main()
{
    if ((state.x < 0.999 || state.y < 0.5) && placeThere(local, state, sizeSeed.x, sizeSeed.y) < 0.0) discard;
}
