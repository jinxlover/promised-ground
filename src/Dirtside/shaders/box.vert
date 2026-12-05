#version 450
#include "box_common.glsl"
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 local;
layout(location = 3) flat out vec4 size;
layout(location = 4) flat out vec4 colour;
void main()
{
    local = corner(); worldPosition = iAt.xyz + turned(local); worldNormal = turned(NORMALS[gl_VertexIndex / 6]); size = iHalf; colour = iColour; gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
