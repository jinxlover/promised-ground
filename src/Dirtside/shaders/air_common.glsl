// v0.3.10 (v0310-picture): shared by air.vert / air.frag / air_velocity.frag (Flight/AirPass.cs).
#ifndef AIR_COMMON_GLSL
#define AIR_COMMON_GLSL

layout(push_constant) uniform AirPush
{
    mat4 viewProj;
    vec4 material; // as MeshPass: z roughness factor, w metallic factor
    vec4 tint;     // the material's base colour factor
    vec4 more;     // x which hull's paint it wears (its layer in the masks, its eight rows in the table), -1 none
} pc;

// Turns v by the unit quaternion q (xyz, w), as System.Numerics does.
vec3 airTurn(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

#ifdef STAGE_FRAGMENT
// An aircraft about to fly through the commander's eye: an ordered 4x4 dither, the same in the prepass and the colour pass (as mesh_common.glsl fadedOut).
bool airFaded(float fade)
{
    const float m[16] = float[](0., 8., 2., 10., 12., 4., 14., 6., 3., 11., 1., 9., 15., 7., 13., 5.);
    ivec2 i = ivec2(mod(gl_FragCoord.xy, 4.0));
    return fade < (m[i.x + i.y * 4] + 0.5) / 16.0;
}
#endif
#endif
