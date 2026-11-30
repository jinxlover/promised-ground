// Shared by the skinned vertex shaders (skinned.vert, skinned_depth.vert, skinned_velocity.vert) and
// skinned_velocity.frag (SkinnedMeshPass). The including file defines SKIN_SET (the set index of the skin buffers in
// its pipeline layout) and, for vertex shaders, MESH_SKINNED before including mesh_common.glsl.
#ifndef SKINNED_COMMON_GLSL
#define SKINNED_COMMON_GLSL

// One drawn soldier (SkinnedMeshPass.GpuInstance, std430, 160 bytes). Matrices are System.Numerics rows read as GLSL
// columns (their transpose), so M * v here is v * M on the CPU.
struct SkinnedInstance
{
    mat4 model;
    mat4 prevModel;   // last frame's model matrix (velocity)
    vec4 params;      // x variation 0..1, y snow bias, z camera fade (1 solid)
    ivec4 bones;      // x first palette matrix of this frame's pose, y of last frame's pose
};

layout(std430, set = SKIN_SET, binding = 0) readonly buffer SkinnedInstances { SkinnedInstance skinnedInstances[]; };
// Skinning matrices (Pose.SkinMatrices: inverse bind * joint, model space), one block of joints per pose.
layout(std430, set = SKIN_SET, binding = 1) readonly buffer SkinPalette { mat4 skinPalette[]; };
layout(std140, set = SKIN_SET, binding = 2) uniform SkinFrame
{
    mat4 viewProjNoJitter; // this frame, unjittered
    mat4 prevViewProj;     // last frame, unjittered (FrameConstants.PrevViewProj)
    vec4 screen;           // w, h, 1/w, 1/h
} skinFrame;

#ifdef STAGE_VERTEX
layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUv;
layout(location = 4) in vec4 inColor;
layout(location = 5) in uvec4 inJoints;
layout(location = 6) in vec4 inWeights;

// Linear blend skinning (Anim/Skinning.cs is the CPU reference).
mat4 skinMatrix(int base)
{
    return skinPalette[base + int(inJoints.x)] * inWeights.x + skinPalette[base + int(inJoints.y)] * inWeights.y
         + skinPalette[base + int(inJoints.z)] * inWeights.z + skinPalette[base + int(inJoints.w)] * inWeights.w;
}

SkinnedInstance skinnedInstance()
{
    return skinnedInstances[gl_InstanceIndex];
}

// The one expression for this frame's world position, so the velocity prepass, the shadow pass and the colour pass
// agree to the bit (all three declare gl_Position invariant).
vec4 skinnedWorld(SkinnedInstance instance)
{
    return instance.model * (skinMatrix(instance.bones.x) * vec4(inPosition, 1.0));
}

vec4 skinnedPreviousWorld(SkinnedInstance instance)
{
    return instance.prevModel * (skinMatrix(instance.bones.y) * vec4(inPosition, 1.0));
}
#endif

#endif
