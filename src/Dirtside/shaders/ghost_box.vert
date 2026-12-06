#version 450
// A ghost of the stand-in boxes (Places/WarYard.cs builds them exactly as it builds the real ones). No vertex buffer: the card makes the cube.
#include "ghost_common.glsl"
layout(location = 0) in vec4 iAt;     // xyz middle of the foot (picture metres), w yaw
layout(location = 1) in vec4 iHalf;   // half width, height, half depth
layout(location = 2) in vec4 iColour; // the box's own colour
layout(location = 3) in vec4 iTint;   // ghost colour, a its strength
layout(location = 4) in vec4 iInfo;   // x built (0: not started), y height of the whole, z seed, w picture height below which it is built already
invariant gl_Position;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 local;
layout(location = 3) flat out vec4 base;
layout(location = 4) flat out vec4 tint;
layout(location = 5) flat out vec4 info;
const vec3 CORNERS[8] = vec3[8](vec3(-1, 0, -1), vec3(1, 0, -1), vec3(1, 1, -1), vec3(-1, 1, -1), vec3(-1, 0, 1), vec3(1, 0, 1), vec3(1, 1, 1), vec3(-1, 1, 1));
const int FACES[36] = int[36](4, 5, 6, 4, 6, 7, 1, 0, 3, 1, 3, 2, 5, 1, 2, 5, 2, 6, 0, 4, 7, 0, 7, 3, 7, 6, 2, 7, 2, 3, 0, 1, 5, 0, 5, 4);
const vec3 NORMALS[6] = vec3[6](vec3(0, 0, 1), vec3(0, 0, -1), vec3(1, 0, 0), vec3(-1, 0, 0), vec3(0, 1, 0), vec3(0, -1, 0));
vec3 turned(vec3 v) { float s = sin(iAt.w), c = cos(iAt.w); return vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c); }
void main()
{
    local = CORNERS[FACES[gl_VertexIndex]] * iHalf.xyz; worldPosition = iAt.xyz + turned(local); worldNormal = turned(NORMALS[gl_VertexIndex / 6]);
    base = vec4(iColour.rgb, 0.0); tint = iTint; info = iInfo; gl_Position = pc.viewProj * vec4(worldPosition, 1.0);
}
