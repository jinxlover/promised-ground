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
    vec4 frame;       // x frame number, y instances in the scene, zw where the camera looks on the ground (picture x, z): the traced ground is finest round it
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

// ---- Sun shadows (T2). What a surface sets before it is lit:
// how far off itself its rays start (m; never less than rt.biases.x), and whether it traces at all (the held view does not: its lens is not the world's).
float rtBias = 0.03;
bool rtSkip = false;

// 1 when p sees the sun, 0 when something stands between: one ray somewhere on the sun's disc (tan of its half angle in frame.sunDirection.w), so
// the edge of a shadow is soft by distance once the frames are averaged. n is the surface's own normal (not a bent one). Past rt.distances.w from
// the camera only still things are asked. A cut-away building still shades its rooms.
float rtSunShadow(vec3 p, vec3 n, vec2 noise)
{
    if (rtSkip) return 1.0;
    vec3 l = frame.sunDirection.xyz, eye = frame.camera.xyz - p;
    float far = length(eye);
    if (dot(n, eye) < 0.0) n = -n; // the side that is seen is the side that is lit
    vec3 t = normalize(abs(l.y) < 0.99 ? cross(l, vec3(0.0, 1.0, 0.0)) : cross(l, vec3(1.0, 0.0, 0.0))), b = cross(l, t);
    float r = sqrt(noise.x) * frame.sunDirection.w, a = noise.y * 6.2831853;
    vec3 d = normalize(l + (t * cos(a) + b * sin(a)) * r);
    vec3 o = p + n * (max(rtBias, rt.biases.x) + rt.biases.y * far);
    uint mask = far < rt.distances.w ? (RT_ALL | RT_CUTAWAY) : (RT_STATIC | RT_CUTAWAY);
    return rtHit(o, d, 0.0, rt.distances.x, mask) ? 0.0 : 1.0;
}

// The same for a point in the air (smoke, sparks, fog): one ray at the middle of the sun, no surface to stand off.
float rtSunPlain(vec3 p, uint mask)
{
    return rtHit(p, frame.sunDirection.xyz, 0.05, rt.distances.x, mask) ? 0.0 : 1.0;
}

// The traced ground is a plain grid of heights; the drawn ground is finer near the camera and blends between its levels. The grid is 0.5 m near
// the point the camera looks at, 2 m further out and 8 m beyond that (Render/Rt/RtGround.cs has the same reaches), and the ground's own rays
// start that much further off it, or the grid would shade the ground it stands for.
float rtGroundBias(vec3 p)
{
    vec2 d = abs(p.xz - rt.frame.zw);
    float m = max(d.x, d.y);
    return m < 96.0 ? 0.05 : m < 384.0 ? 0.3 : 1.2;
}

#endif
