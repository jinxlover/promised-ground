// The yards' belts (Places/BeltDraw.cs, Build 4 item 8): painted tiles on the ground in Factorio's manner, drawn our own way. No vertex buffer: six corners
// a plate. A plate is one tile (1.5 m), a tile turning a corner, or far away one strip of many tiles with a colour for each lane.
layout(push_constant) uniform Push { mat4 viewProj; } pc;
layout(location = 0) in vec4 iAt;    // x, z of the middle of its back edge (picture), its length along (m), which way it runs 0..3 (0 +Z, 1 +X, 2 -Z, 3 -X)
layout(location = 1) in vec4 iY;     // the ground under its corners, lifted: back-left, back-right, front-right, front-left (left = -u)
layout(location = 2) in vec4 iState; // how far its surface has moved (m), shape (0 straight, 1 a corner fed from -u, 2 from +u, 3 a far strip), 0 dark 1 moving 2 stuck, built 0..1
layout(location = 3) in vec4 iLane0; // a far strip: the colour of what rides lane 0 (-u), w how full
layout(location = 4) in vec4 iLane1; // the same for lane 1 (+u)
const float HALF = 0.75;
const vec2 CORNERS[6] = vec2[6](vec2(0, 0), vec2(1, 0), vec2(1, 1), vec2(0, 0), vec2(1, 1), vec2(0, 1));

// The corner of this vertex: picture position, and (u across in metres from the middle, v along from the back edge).
vec3 beltCorner(out vec2 local)
{
    vec2 st = CORNERS[gl_VertexIndex]; float yaw = iAt.w * 1.5707963; vec2 ahead = vec2(sin(yaw), cos(yaw)), right = vec2(cos(yaw), -sin(yaw));
    local = vec2((st.x * 2.0 - 1.0) * HALF, st.y * iAt.z); vec2 xz = iAt.xy + right * local.x + ahead * local.y;
    float y = mix(mix(iY.x, iY.y, st.x), mix(iY.w, iY.z, st.x), st.y); return vec3(xz.x, y, xz.y);
}
