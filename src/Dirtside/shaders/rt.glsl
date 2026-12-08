// RT: what every shader needs to trace rays (included by lighting.glsl; Render/Rt/RayScene.cs fills the bindings).
// The loader makes every shader GLSL 4.60 with GL_EXT_ray_query (Gfx/ShaderLoader.cs Preprocess).
#ifndef RT_GLSL
#define RT_GLSL

// Instance mask bits (RayScene has the same).
#define RT_STATIC   1u   // ground, buildings, rocks: never move
#define RT_RIGID    2u   // vehicles, turrets, gore pieces: move whole
#define RT_PROXY    4u   // crowd bodies as baked poses
#define RT_HERO     8u   // close-up bodies skinned this frame
#define RT_CUTAWAY 16u   // what the cut-away view hides
#define RT_ALL (RT_STATIC | RT_RIGID | RT_PROXY | RT_HERO)

layout(set = 0, binding = 7) uniform accelerationStructureEXT sceneTlas;
// Bounce light of the last ambient pass: rgb light, a free. Black until that pass exists.
layout(set = 0, binding = 8) uniform sampler2D rtBounce;
layout(set = 0, binding = 9) uniform RtUniforms
{
    vec4 distances;   // x sun ray m, y AO ray m, z bounce ray m, w past this from the camera the sun ray tests still things only
    vec4 counts;      // x AO rays, y bounce every n-th pixel, z shadowed lights per pixel, w bolt light shadow range m
    vec4 biases;      // x ray start bias m, y more per metre from the camera, z share of the traced bounce in ambient, w fog slices per sun ray
    vec4 frame;       // x frame number, y instances in the scene
} rt;
// Per instance, by the custom index a hit reports: rgb flat colour, a glow.
layout(std430, set = 0, binding = 10) readonly buffer RtInstances { vec4 colour[]; } rtInstances;

// Anything between tMin and tMax along dir? Stops at the first thing found (shadows, AO).
bool rtHit(vec3 origin, vec3 dir, float tMin, float tMax, uint mask)
{
    rayQueryEXT q;
    rayQueryInitializeEXT(q, sceneTlas, gl_RayFlagsOpaqueEXT | gl_RayFlagsTerminateOnFirstHitEXT, mask, origin, tMin, dir, tMax);
    while (rayQueryProceedEXT(q)) {}
    return rayQueryGetIntersectionTypeEXT(q, true) != gl_RayQueryCommittedIntersectionNoneEXT;
}

// The nearest thing along dir: how far, and which instance (index into rtInstances.colour).
bool rtClosest(vec3 o, vec3 d, float tMin, float tMax, uint mask, out float t, out int custom)
{
    rayQueryEXT q;
    rayQueryInitializeEXT(q, sceneTlas, gl_RayFlagsOpaqueEXT, mask, o, tMin, d, tMax);
    while (rayQueryProceedEXT(q)) {}
    if (rayQueryGetIntersectionTypeEXT(q, true) == gl_RayQueryCommittedIntersectionNoneEXT)
    {
        t = tMax; custom = -1;
        return false;
    }
    t = rayQueryGetIntersectionTEXT(q, true);
    custom = rayQueryGetIntersectionInstanceCustomIndexEXT(q, true);
    return true;
}

#endif
