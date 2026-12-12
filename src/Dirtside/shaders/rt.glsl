// RT: what every shader needs to trace rays (included by lighting.glsl; Render/Rt/RayScene.cs fills the bindings).
// On a card with rays the loader makes every shader GLSL 4.60 with GL_EXT_ray_query and defines RT (Gfx/ShaderLoader.cs Preprocess).
// v0.1.5: on a card without, RT is not defined: nothing here traces and set 0 has no bindings past 6. A surface may still set rtBias and rtSkip
// (they change nothing then); the files that use the rest pick v0.1.4's lines with #ifdef RT / #else.
#ifndef RT_GLSL
#define RT_GLSL

// Instance mask bits (RayScene has the same).
#define RT_STATIC   1u   // ground, buildings, rocks: never move
#define RT_RIGID    2u   // vehicles, turrets, gore pieces: move whole
#define RT_PROXY    4u   // crowd bodies as baked poses
#define RT_HERO     8u   // close-up bodies skinned this frame
#define RT_CUTAWAY 16u   // what the cut-away view hides
#define RT_ALL (RT_STATIC | RT_RIGID | RT_PROXY | RT_HERO)

#ifndef RT
// The plain lighting: what a surface may set before it is lit, read by nothing.
float rtBias = 0.03;
bool rtSkip = false;
float rtGroundBias(vec3 p) { return 0.0; }
#else
layout(set = 0, binding = 7) uniform accelerationStructureEXT sceneTlas;
// Bounce light of this frame's ambient pass (rt_ambient.comp): rgb the light that reaches the pixel's surface from all round it, a how far it is to be
// believed (0 where nothing was traced: the sky, the held view, far from where the camera looks).
layout(set = 0, binding = 8) uniform sampler2D rtBounce;
layout(set = 0, binding = 9) uniform RtUniforms
{
    vec4 distances;   // x sun ray m, y AO ray m, z bounce ray m, w past this from the camera the sun ray tests still things only
    vec4 counts;      // x AO rays, y bounce every n-th pixel, z shadowed lights per pixel, w bolt lights cast shadows within this of the camera, m
    vec4 biases;      // x ray start bias m, y more per metre from the camera, z share of the traced bounce in ambient, w frames between a fog cell's sun rays (fog_inject.comp)
    vec4 frame;       // x frame number, y instances in the scene, zw where the camera looks on the ground (picture x, z): the traced ground is finest round it
} rt;
// Per instance, by the custom index a hit reports: rgb flat colour, a glow (how strongly it burns); a below 0 marks the ground, which faces up
// (RayScene.Pack, RayScene.PackGround).
layout(std430, set = 0, binding = 10) readonly buffer RtInstances { vec4 colour[]; } rtInstances;
// v0.3.8 (contract): 11 is the air glow grid and 12 the contact shadow (lighting.glsl). 13, 14: reserved for the shore track (last frame's TAA history,
// last frame's half depth: FrameLighting.ShoreHistoryBinding, ShoreDepthBinding), cards with rays only. FrameLighting binds 1x1 placeholders until it fills them.
// v0.3.8 (shore, G19b): what water mirrors close up (mirror.glsl). Render/ShoreMirror.cs points them at last frame's pictures for the slot each frame records
// into; until then they are 1x1 white, and frame.lookShore2.x is 0, so nothing reads them.
layout(set = 0, binding = 13) uniform sampler2D shoreHistory;  // last frame's finished picture (TAA's history, the output's size), linear
layout(set = 0, binding = 14) uniform sampler2D shoreDepth;    // last frame's depth at half the render's size: r metres from the eye (AMB_FAR where the sky shows)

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

// v0.3.8 (light, G14): the point on the sun's disc comes from lighting.glsl lightingSunSample (two independent numbers a pixel, an even two-number walk over frames),
// no longer from one noise value and a number made from it.
// rt-prove: whether moving things (crowds, gore, vehicles) are asked too: within rt.distances.w (m) of where the camera looks, across the
// ground. Not from the eye: the orbit camera stands 70 m back for a 40 m view and 270 m back for a 150 m one, so from the eye a wide view lost
// every body's shadow. Crowd/CrowdPass.cs measures the crowd's reach from the same point.
bool rtNearFocus(vec3 p) { return length(p.xz - rt.frame.zw) < rt.distances.w; }

// 1 when p sees the sun, 0 when something stands between: one ray somewhere on the sun's disc (tan of its half angle in frame.sunDirection.w), so
// the edge of a shadow is soft by distance once the frames are averaged. n is the surface's own normal (not a bent one). Past rt.distances.w from
// where the camera looks (rtNearFocus) only still things are asked. A cut-away building still shades its rooms.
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
    uint mask = rtNearFocus(p) ? (RT_ALL | RT_CUTAWAY) : (RT_STATIC | RT_CUTAWAY);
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

// ---- Bounce light in place of the two-colour sky (T5). 'hemisphere' is what the surface took before: the sky above, the ground's bounce below,
// by its normal, and 'occlusion' what was left of it. The traced light already knows what stands in the way, so only the material's own
// occlusion (own) is laid on it. It is gathered round the flat surface the depth picture shows, so a bumped normal (n against the flat ng) gets
// the share more or less the old sum would have given it. Only a pixel being drawn has a place in the bounce picture: every other stage, and
// the held view, keeps the hemisphere.
vec3 rtAmbient(vec3 hemisphere, float occlusion, float own, vec3 n, vec3 ng)
{
#ifdef STAGE_FRAGMENT
    if (!rtSkip && rt.biases.z > 0.0)
    {
        vec4 bounce = texture(rtBounce, gl_FragCoord.xy * frame.screen.zw);
        const vec3 weigh = vec3(0.3, 0.6, 0.1);
        float level = dot(mix(frame.groundColour.rgb, frame.skyColour.rgb * (1.0 + skyFillSide(ng)), ng.y * 0.5 + 0.5), weigh); // v0.3.8 (light, G15): the flat surface's own share of the sun-side sky, as the bumped one's
        float bumps = clamp(dot(hemisphere, weigh) / max(level, 1e-4), 0.5, 1.5);
        return mix(hemisphere * occlusion, bounce.rgb * (own * bumps), clamp(rt.biases.z * bounce.a, 0.0, 1.0));
    }
#endif
    return hemisphere * occlusion;
}

// ---- Shadows of lights: explosions, fires, lamps, bolts (T5). The loop over the lights stays as it was and adds every light unshadowed; it
// tells rtLightNote what each one added, and when it is done rtLightsBack says how much of that to take back: what the strongest two (or one)
// added, if a ray towards them is stopped. With 'byChance' one light is picked instead, the likelier the more it adds, and stands for them all:
// stopped, everything noted goes back (the frames average it). The lights change places in their list every frame, so nothing is kept.
int rtLightRays = 0;
bool rtLightByChance = false;
vec3 rtLightSum = vec3(0.0), rtLightAddA = vec3(0.0), rtLightAddB = vec3(0.0);
vec4 rtLightAtA = vec4(0.0), rtLightAtB = vec4(0.0); // xyz where the light is, w how far short of it the ray stops
float rtLightWeighA = 0.0, rtLightWeighB = 0.0, rtLightWeighAll = 0.0, rtLightSeen = 0.0;

void rtLightsBegin(int rays, bool byChance)
{
    rtLightRays = rtSkip ? 0 : clamp(rays, 0, 2); rtLightByChance = byChance;
    rtLightSum = vec3(0.0); rtLightWeighA = 0.0; rtLightWeighB = 0.0; rtLightWeighAll = 0.0; rtLightSeen = 0.0;
}

// How far short of a light of this reach a ray stops: the light stands in its own fire, wreck or shell hole, which must not shade everything round it.
float rtLightStop(float reach) { return clamp(0.06 * reach, 0.15, 1.0); }

void rtLightNote(vec3 adds, vec3 at, float stop, float noise)
{
    float weigh = dot(adds, vec3(0.3, 0.6, 0.1));
    if (rtLightRays == 0 || weigh <= 1e-4)
        return;
    rtLightSum += adds; rtLightWeighAll += weigh; rtLightSeen += 1.0;
    if (rtLightByChance)
    {
        // Each light in turn takes the place with the chance of its share of all so far: at the end each holds it with the chance of its share of all.
        if (fract(noise * 7.31 + rtLightSeen * 0.618034) * rtLightWeighAll < weigh) { rtLightAtA = vec4(at, stop); rtLightWeighA = weigh; }
        return;
    }
    if (weigh > rtLightWeighA)
    {
        rtLightAddB = rtLightAddA; rtLightAtB = rtLightAtA; rtLightWeighB = rtLightWeighA;
        rtLightAddA = adds; rtLightAtA = vec4(at, stop); rtLightWeighA = weigh;
    }
    else if (weigh > rtLightWeighB) { rtLightAddB = adds; rtLightAtB = vec4(at, stop); rtLightWeighB = weigh; }
}

bool rtLightStopped(vec3 o, vec4 at, uint mask)
{
    vec3 d = at.xyz - o;
    float far = length(d);
    return far - at.w > 0.05 && rtHit(o, d / far, 0.0, far - at.w, mask);
}

// The light to take back from what was noted. n is the surface's own normal (not a bent one); the ray starts off it as the sun's does.
vec3 rtLightsBack(vec3 p, vec3 n)
{
    if (rtLightRays == 0 || rtLightWeighA <= 0.0)
        return vec3(0.0);
#ifdef STAGE_FRAGMENT
    if (gl_HelperInvocation) // v0.3.8 (speed back, P2): a helper pixel's light is never drawn (lighting.glsl lightingHelper)
        return vec3(0.0);
#endif
    vec3 eye = frame.camera.xyz - p;
    float far = length(eye);
    if (dot(n, eye) < 0.0) n = -n;
    vec3 o = p + n * (max(rtBias, rt.biases.x) + rt.biases.y * far);
    uint mask = rtNearFocus(p) ? (RT_ALL | RT_CUTAWAY) : (RT_STATIC | RT_CUTAWAY);
    vec3 back = vec3(0.0);
    if (rtLightByChance)
        return rtLightStopped(o, rtLightAtA, mask) ? rtLightSum : back;
    if (rtLightStopped(o, rtLightAtA, mask)) back += rtLightAddA;
    if (rtLightRays > 1 && rtLightWeighB > 0.0 && rtLightStopped(o, rtLightAtB, mask)) back += rtLightAddB;
    return back;
}

// v0.3.8 (shore, G19b): the nearest thing a mirrored ray meets within reach: where (at) and its flat colour and glow (rtInstances; a below 0 marks the ground).
// Only what is drawn as seen: what the cut-away view hides is not mirrored either. false: nothing within reach.
bool mirrorHit(vec3 o, vec3 d, float reach, out vec3 at, out vec4 tone)
{
    float t; int custom;
#ifdef STAGE_FRAGMENT
    if (gl_HelperInvocation) { at = o + d * reach; tone = vec4(0.0); return false; } // v0.3.8 (speed back, P2): a helper pixel's mirror is never drawn
#endif
    if (!rtClosest(o, d, 0.15, reach, RT_ALL, t, custom)) { at = o + d * reach; tone = vec4(0.0); return false; }
    at = o + d * t; tone = rtInstances.colour[custom];
    return true;
}

#endif // RT
#endif
