// Plain boxes: the war's buildings as stand-ins (Places/BoxPass.cs). No vertex buffer: the card makes the cube.
layout(push_constant) uniform Push { mat4 viewProj; } pc;
layout(location = 0) in vec4 iAt;     // xyz middle of the foot, w yaw (0: the front looks along +Z)
layout(location = 1) in vec4 iHalf;   // half width, height, half depth, w light of its own
layout(location = 2) in vec4 iColour; // rgb, w 0 smooth .. 1 rough and dirty
const vec3 CORNERS[8] = vec3[8](vec3(-1, 0, -1), vec3(1, 0, -1), vec3(1, 1, -1), vec3(-1, 1, -1), vec3(-1, 0, 1), vec3(1, 0, 1), vec3(1, 1, 1), vec3(-1, 1, 1));
const int FACES[36] = int[36](4, 5, 6, 4, 6, 7, 1, 0, 3, 1, 3, 2, 5, 1, 2, 5, 2, 6, 0, 4, 7, 0, 7, 3, 7, 6, 2, 7, 2, 3, 0, 1, 5, 0, 5, 4);
const vec3 NORMALS[6] = vec3[6](vec3(0, 0, 1), vec3(0, 0, -1), vec3(1, 0, 0), vec3(-1, 0, 0), vec3(0, 1, 0), vec3(0, -1, 0));
vec3 turned(vec3 v) { float s = sin(iAt.w), c = cos(iAt.w); return vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c); }
vec3 corner() { return CORNERS[FACES[gl_VertexIndex]] * iHalf.xyz; }
