#version 450
#include "belt_shape.glsl"
layout(location = 1) in vec2 local;
layout(location = 2) flat in vec4 state;
layout(location = 5) flat in float len;
void main()
{
    vec2 uv; if (!beltShape(local, state, uv)) discard; if (beltGhostPart(uv, len, state.w) && abs(uv.x) < 0.6) discard;
}
