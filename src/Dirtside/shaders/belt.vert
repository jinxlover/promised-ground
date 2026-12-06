#version 450
#include "belt_common.glsl"
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec2 local;
layout(location = 2) flat out vec4 state;
layout(location = 3) flat out vec4 lane0;
layout(location = 4) flat out vec4 lane1;
layout(location = 5) flat out float len;
void main()
{
    worldPosition = beltCorner(local); state = iState; lane0 = iLane0; lane1 = iLane1; len = iAt.z; gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
