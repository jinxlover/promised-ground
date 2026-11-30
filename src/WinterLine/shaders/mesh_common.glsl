// Shared by mesh.vert / mesh_depth.vert / mesh.frag / mesh_depth.frag (MeshPass).
#ifndef MESH_COMMON_GLSL
#define MESH_COMMON_GLSL

layout(push_constant) uniform MeshPush
{
    mat4 viewProj;
    vec4 material; // x alpha cutoff (0 = opaque), y flags (1 = snow layer, 2 = double sided, 4 = snow material, 8 = skinned), z roughness factor, w metallic factor
    vec4 tint;     // rgb base colour factor, a unused
} pc;

// Skinned vertex shaders (skinned_common.glsl) declare their own inputs and read instances from a buffer.
#if defined(STAGE_VERTEX) && !defined(MESH_SKINNED)
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec4 inColor;
// Per instance: the model matrix (System.Numerics rows, read as GLSL columns = its transpose, so M * v) and params.
layout(location = 5) in vec4 inModel0;
layout(location = 6) in vec4 inModel1;
layout(location = 7) in vec4 inModel2;
layout(location = 8) in vec4 inModel3;
layout(location = 9) in vec4 inParams; // x variation 0..1, y snow bias, z camera fade (1 solid)

mat4 instanceModel()
{
    return mat4(inModel0, inModel1, inModel2, inModel3);
}

// The one expression for the clip position, so the prepass and the colour pass agree to the bit.
vec4 meshWorld()
{
    return instanceModel() * vec4(inPosition, 1.0);
}
#endif

#ifdef STAGE_FRAGMENT
// Camera fade: an ordered 4x4 dither, identical in the prepass and the colour pass (TAA smooths it).
bool fadedOut(float fade)
{
    const float m[16] = float[](0., 8., 2., 10., 12., 4., 14., 6., 3., 11., 1., 9., 15., 7., 13., 5.);
    ivec2 i = ivec2(mod(gl_FragCoord.xy, 4.0));
    return fade < (m[i.x + i.y * 4] + 0.5) / 16.0;
}
#endif

// Alpha test for twig cards: coverage would thin out in small mips, so alpha grows with the mip level.
float cardAlpha(sampler2D albedo, vec2 uv)
{
#ifdef STAGE_FRAGMENT
    float lod = max(textureQueryLod(albedo, uv).x, 0.0);
    return texture(albedo, uv).a * (1.0 + lod * 0.3);
#else
    return 1.0;
#endif
}

#endif
