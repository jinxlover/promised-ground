// v0.1.6 (shells): shared by round.vert / round.frag / round_velocity.frag / round_trail.* (Effects/FxRounds.cs).
#ifndef ROUND_COMMON_GLSL
#define ROUND_COMMON_GLSL

layout(push_constant) uniform RoundPush
{
    mat4 viewProj;
    vec4 material; // as MeshPass: x alpha cutoff (unused), y flags (unused), z roughness factor, w metallic factor
    vec4 tint;     // the material's base colour factor
    vec4 more;     // the trail: x screen pixels a radian, y the thinnest streak (pixels), z its width (m), w its seconds
} pc;

// Turns v by the unit quaternion q (xyz, w), as System.Numerics does.
vec3 roundTurn(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

#endif
