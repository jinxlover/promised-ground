// Shared lighting for every lit pass (include it; set 0 is FrameLighting).
//
//   Surface s = ...;                         // world-space normals, linear albedo
//   vec3 colour = shade(s, worldPos);        // fragment shaders: sun + soft cascaded shadows + sky/bounce + SSAO
//   vec3 colour = shadeWithAo(s, p, ao, n);  // any stage: give the ambient occlusion and a 0..1 noise yourself
//   float lit = sunShadow(p, geomNormal, n); // sun visibility at a point (volumes can march with this)
//
// Later tasks: point lights (a flickering explosion light) go in frame.pointLights and are summed here; anything
// that casts sun shadows (meshes, alpha-tested twigs, explosion volumes) draws into the same cascades in ShadowPass.
#ifndef LIGHTING_GLSL
#define LIGHTING_GLSL

#define CASCADE_COUNT 4
// A cascade is used only where max(|x|, |y|) is below this; ShadowCascades.UsableEdge must match (tested).
#define CASCADE_USABLE_EDGE 0.96
// FrameLighting.MaxPointLights must match (tested).
#define MAX_POINT_LIGHTS 32
// FrameLighting.MaxVolumes and LightX/Y/Z must match (tested). LIGHT_*: the room a volume's light grid has in the atlas; v0.3.8 (air) each grid uses
// part of it, near-cubic cells sized by its box (VolumePass), and frame.volumeToUnit[i]'s spare row says how much (volumeGridCells).
#define MAX_VOLUMES 32
#define LIGHT_X 64
#define LIGHT_Y 64
#define LIGHT_Z 64
#define SUN_TILE 7.0
// v0.1.3 (perf, playtest 13): FrameLighting.PointTiles must match: the point lights' squares of the ground (pointLightsAt).
#define POINT_TILES 32
#define PI 3.14159265

// The planet's look colours (planet.json "look", PlanetLook.ColourNames: the names and order must match, tested). LOOK(LOOK_ASH) is the rgb.
#define LOOK_SLOTS 50
#define LOOK_SKY_GLOW 0
#define LOOK_CLOUDS_SEEN 1
#define LOOK_HAZE_TINT 2
#define LOOK_GRADE_COOL 3
#define LOOK_GRADE_WARM 4
#define LOOK_GRADE_TOE 5
#define LOOK_CLOUD_SHADE 6
#define LOOK_WALL_LIGHT 7
#define LOOK_GRASS_DAMP 8
#define LOOK_GRASS_MID 9
#define LOOK_GRASS_STRAW 10
#define LOOK_FAR_GRASS_DARK 11
#define LOOK_FAR_GRASS_LIGHT 12
#define LOOK_PRESSED_GRASS 13
#define LOOK_EARTH_TINT 14
#define LOOK_MUD_TINT 15
#define LOOK_CHALK_TINT 16
#define LOOK_EARTH_UNDER_SKY 17
#define LOOK_SCORCH 18
#define LOOK_CHAR 19
#define LOOK_ASH 20
#define LOOK_DUG 21
#define LOOK_FAR_LAND 22
#define LOOK_SHALLOW_WATER 23
#define LOOK_UNSEEN 24
#define LOOK_BLADE_DAMP 25
#define LOOK_BLADE_GREEN 26
#define LOOK_BLADE_STRAW 27
#define LOOK_BLADE_BURNT 28
#define LOOK_BLADE_FAR 29
#define LOOK_CLOD_DARK 30
#define LOOK_CLOD_LIGHT 31
#define LOOK_STONE_DARK 32
#define LOOK_STONE_LIGHT 33
#define LOOK_STONE_CHALK 34
#define LOOK_FUNGUS_MAT 35
#define LOOK_FUNGUS_FLESH 36
#define LOOK_FUNGUS_CAP 37
#define LOOK_SPORES 38
#define LOOK_SPIRE 39
#define LOOK_SPIRE_RIB 40
#define LOOK_BASALT 41
#define LOOK_GLOW_CRACK 42
#define LOOK_TRODDEN 43
#define LOOK_TEPHRA 44
#define LOOK_WILD_ASH 45
#define LOOK_ASH_DRIFT 46
#define LOOK_SKY_SMOKE 47
#define LOOK_DUST 48
#define LOOK_DUST_PALE 49
#define LOOK(i) frame.lookColour[i].rgb

layout(set = 0, binding = 0) uniform FrameUniforms
{
    mat4 viewProj;            // jittered
    mat4 viewProjNoJitter;
    mat4 invViewProj;         // inverse of the jittered viewProj
    mat4 invViewProjNoJitter;
    mat4 prevViewProj;        // last frame, unjittered
    mat4 cascade[CASCADE_COUNT];
    vec4 cascadeInfo[CASCADE_COUNT]; // x texel (m), y depth range (m), z radius (m)
    vec4 camera;              // xyz position, w time (s)
    vec4 sunDirection;        // xyz toward the sun, w tan(penumbra half angle)
    vec4 sunColour;           // rgb, w shadow map resolution
    vec4 skyColour;           // rgb, w near plane (m)
    vec4 groundColour;        // rgb bounce from the snow, w SSAO strength
    vec4 screen;              // w, h, 1/w, 1/h
    vec4 jitter;              // xy jitter (px), z frame index, w point light count
    vec4 pointLights[MAX_POINT_LIGHTS * 2]; // xyz pos, w radius; rgb colour*intensity
    // v0.1.3 (perf, playtest 13; Render/PointLightTiles): the ground round the lights' reach in POINT_TILES x POINT_TILES squares, a bit per light that may reach each.
    vec4 pointGrid;           // xy the corner's picture place, z metres a square, w 1 in use
    uvec4 pointTiles[POINT_TILES * POINT_TILES / 4];
    // Seen from the sun the world is cut into 32 x 32 squares of SUN_TILE metres, over and over; each lists the volumes that can
    // shade anything in it (a bit each), so a lit point only asks those (VolumePass.FinishPrepare).
    uvec4 sunTiles[256];
    vec4 volumeInfo;          // x 1 + highest volume slot in use, y floatBitsToUint = bit per slot in use
    mat4 volumeToUnit[MAX_VOLUMES]; // world -> unit box (0..1, y 0 = ground face)
    // Open air (all 0 in the old snow scene, which then looks exactly as before):
    vec4 horizon;             // rgb sky just above the horizon, w haze density at height 0 (1/m)
    vec4 zenith;              // rgb sky overhead, w height (m) in which the haze thins to a third
    vec4 world;               // xy map position of the picture's origin, z how dark cloud shadows are (0..1), w snow lying on things (0..1)
    // The planet's look (Build 5, planet.json "look"; FrameConstants.Look*). Today's values; look-wire reads them.
    vec4 lookSun;             // rgb sun, w elevation (degrees)
    vec4 lookSky;             // rgb sky fill, w cloud shadows
    vec4 lookFog;             // x haze a metre, y haze height (m), z exposure
    vec4 lookAmbient;         // rgb ground bounce tint, w AO the ground keeps
    vec4 lookWater;           // rgb deep water, w mirror
    vec4 lookGrade;           // x saturation, y contrast, z shadow coolness, w highlight warmth
    vec4 lookBlood;           // rgb human blood
    vec4 lookJuice;           // rgb bug juice, w metal
    // How blood and bug juice look (liquid-look W3, planet.json "look" "liquid"; liquid_look.glsl reads them).
    vec4 lookBloodDeep;       // rgb deep blood, w fresh roughness
    vec4 lookBloodDry;        // rgb dried blood, w its roughness
    vec4 lookBloodThrough;    // rgb light through thin blood, w how dark soaked soil gets
    vec4 lookJuiceDeep;       // rgb deep juice, w fresh roughness
    vec4 lookJuiceDry;        // rgb dried juice, w its metal
    vec4 lookJuiceThrough;    // rgb light through thin juice, w roughness once set
    vec4 lookSoakBlood;       // rgb soil soaked with blood, w how much soil takes the colour
    vec4 lookSoakJuice;       // rgb soil soaked with juice, w plume strength
    vec4 lookFilm;            // x shimmer, y shimmer left once set, z bands, w (v0.1.7) small ripples the wind raises on a pool
    vec4 lookColour[LOOK_SLOTS]; // the look's colours, slot by slot (LOOK_* below), rgb
    // How the ground varies over the planet (look-wire W4, planet.json "look" "ground"; Ground/GroundNumbers.cs fills them).
    vec4 lookGround;          // x share alive, y fleshy patches, z pale caps, w pale ash drifts
    vec4 lookTufts;           // x basalt from this steepness, y tufts left on ash, z tuft height, w tuft curl
    vec4 lookCracks;          // x crack width (m), y crack spacing (m), z fissure darkness, w 1 when cracks glow at all
    // Day and night (v0.1.2, night W1; Scene/DayClock.cs). By day night.x is 0 and none of it shows.
    vec4 night;               // x how dark 0 day .. 1 night (the sun's height), y stars 0..1, z plants' glow, w bugs' glow (look.day)
    vec4 moonDirection;       // xyz toward the moon as seen, w its disc's radius (radians)
    vec4 moonColour;          // rgb the disc, w how much of it shows
    vec4 starsColour;         // rgb the stars, w our lamps now (1 by day, look.day.ourLamps at full night)
    vec4 plantGlow;           // rgb the plants' glow (soft blue-lilac), w how much thicker they stand on wet ground (look.day.plantWet)
    vec4 bugGlow;             // rgb the bugs' glow (pale yellow-green), w seconds a dead bug's glow fades
    vec4 nightSeen;           // v0.1.3 (look): x soft light on our men and vehicles, y their pale edge, z soft light on our buildings, w the moon's sheen on lakes (all x the night; 0 by day)
    // track/render-perf (8 December 2026).
    vec4 outputSize;          // the picture TAA rebuilds (the window's): w, h, 1/w, 1/h; screen is the render's, which may be smaller
    vec4 fog;                 // the fog grid for far and old smoke (Render/FogGrid.cs): x slices, y farthest slice (m), z 1 = in use, w strength
    vec4 wind;                // v0.1.7 (item 6; Render/WindNow.cs): xy the way the wind blows (unit, x and z), zw how far a 1 m/s wind has carried the air (m)
    vec4 lookPoolBlood;       // v0.1.7 (item 4): a pool of blood: rgb what a metre of it swallows of each colour, w metres of it whose cloud hides the floor
    vec4 lookPoolJuice;       // the same for bug juice
    vec4 lookSalve;           // v0.3.1 (v031-medbug): the Medbug's salve: rgb its colour and light (look.salve), w seconds it glows on a wound (look.salveFade)
    // v0.3.8 (contract): the looks-and-speed tracks' slots, in the same order as FrameConstants (Render/FrameLighting.cs). 0 until a track fills them.
    vec4 hero;                // speed track (Render/HeroShare.cs): x hero share 0..1 (close-up beauty, follows the zoom), y m a rendered pixel at the focus, z camera-to-focus m, w the quality's step scale
    vec4 lookLight;           // light track (Render/LookSlots.Light.cs)
    vec4 lookLight2;          // light track
    vec4 lookAir;             // air track (Render/LookSlots.Air.cs)
    vec4 lookSoil;            // ground track (Render/LookSlots.Soil.cs)
    vec4 lookWalls;           // places track (Render/LookSlots.Walls.cs)
    vec4 lookShore;           // shore track (Render/LookSlots.Shore.cs)
    vec4 lookShore2;          // shore track
    vec4 craftWind[4];        // v0.3.10 (v0310-picture; Render/CraftWind.cs): the air under our aircraft's fans: xy its place (x and z), z 1 / its reach (m), w how strong 0..1; the first with w 0 ends them
} frame;

layout(set = 0, binding = 1) uniform sampler2DArrayShadow shadowMapCompare;
layout(set = 0, binding = 2) uniform sampler2DArray shadowMapRaw;
layout(set = 0, binding = 3) uniform sampler2D ambientOcclusionMap;
// Per volume slot light grid: r transmittance to the sun, g sky visibility, b fire glow, a blurred optical depth to the
// sun for the multiple-scattering fill (FrameLighting.VolumeLight).
layout(set = 0, binding = 4) uniform sampler3D volumeLight;

// v0.3.8 (light, G15): the sky is brighter on the sun's side. Its fill is (1 + look.light.skySide * dot(d across, sun across)) times frame.skyColour from each
// direction d of the sky, which averages to frame.skyColour over the whole sky (rt_ambient.comp ambSky gives the rays the same sky). What a surface facing n takes of
// that is its share of the even sky times (1 + this): two thirds of skySide times how far n leans toward the sun across the ground (0 facing straight up). Fades
// out as the sun sets, so at night the shade is even again.
float skyFillSide(vec3 n)
{
    vec3 across = vec3(frame.sunDirection.x, 0.0, frame.sunDirection.z);
    float len = length(across);
    return len > 1e-4 ? frame.lookLight.z * (2.0 / 3.0) * dot(n, across / len) * smoothstep(-0.05, 0.1, frame.sunDirection.y) : 0.0;
}
#include "rt.glsl"

// v0.1.3 (perf, playtest 13): the bits of the point lights that may reach p (lowest first, as the lights are numbered): only those are asked. Outside the grid none reaches.
uint pointLightsAt(vec3 p)
{
    int lights = clamp(int(frame.jitter.w), 0, MAX_POINT_LIGHTS);
    if (lights == 0)
        return 0u;
    uint all = lights >= 32 ? 0xFFFFFFFFu : (1u << uint(lights)) - 1u;
    if (frame.pointGrid.w <= 0.0)
        return all;
    ivec2 t = ivec2(floor((p.xz - frame.pointGrid.xy) / frame.pointGrid.z));
    if (any(lessThan(t, ivec2(0))) || any(greaterThanEqual(t, ivec2(POINT_TILES))))
        return 0u;
    uint at = uint(t.y * POINT_TILES + t.x);
    return frame.pointTiles[at >> 2][at & 3u] & all;
}

// v0.1.2 (lasers W2, B16 3.2): the bolts' own lights (Render/BoltLights.cs; a test holds the struct, the head and BOLT_CELLS to the C# twins). Line lights from 'from' to 'to'
// (from.w their reach, m; v0.1.8 round 2: to.w their reach on surfaces, m), binned into a grid of BOLT_CELLS squares of the ground round the camera: boltCells[cell] = first | count << 24 into the lists after the grid.
#define BOLT_CELLS 128
struct BoltLight { vec4 from; vec4 to; vec4 colour; };
layout(std430, set = 0, binding = 5) readonly buffer BoltLightBuffer
{
    vec4 boltGrid;  // xy the corner square's picture place, z metres a square, w squares a side
    uvec4 boltInfo; // x lights, y most a square, z lights that glow in clear air, w lights a volume step takes
    vec4 boltAir;   // x glow in clear air now, y how dark a burn chars a body, z (v0.1.3) the share of their light on surfaces, w metres within which it grows no stronger
    vec4 boltColour[5]; // each weapon's bolt colour: rifle, machine gun, marksman's, short gun, pistol (the burns on bodies glow in it)
    vec4 boltMore;      // v0.1.7: x the share of their light that falls on smoke, dust and gas (look.bolts.inSmoke); y (v0.1.7 fixes) how wide a bolt's glow in the air spreads now, in reaches (look.bolts.airWidth by day, nightAirWidth at night); v0.1.8 (night): z the most their glow in the air adds to a pixel, w the most their light gives smoke, as shares of the picture's white (look.bolts.airMost, smokeMost)
    BoltLight boltLights[];
};
layout(std430, set = 0, binding = 6) readonly buffer BoltCellBuffer { uint boltCells[]; };

// v0.1.8 (night): bolt light held under 'most' shares of the picture's white at this exposure (frame.lookFog.z), eased in so faint light keeps its strength.
vec3 boltCap(vec3 light, float most)
{
    float top = max(light.r, max(light.g, light.b)), cap = max(most, 1e-4) / max(frame.lookFog.z, 0.01);
    return top > 1e-6 ? light * (cap * tanh(min(top / cap, 10.0)) / top) : light;
}

// The nearest point of a bolt light's line to p.
vec3 boltNearest(BoltLight l, vec3 p)
{
    vec3 ab = l.to.xyz - l.from.xyz;
    return l.from.xyz + ab * clamp(dot(p - l.from.xyz, ab) / max(dot(ab, ab), 1e-6), 0.0, 1.0);
}

// The square of the bolt grid p stands in, its first list entry and how many (0 outside the grid or with no bolts).
uint boltCellAt(vec3 p, out uint first)
{
    first = 0u;
    if (boltInfo.x == 0u)
        return 0u;
    ivec2 c = ivec2(floor((p.xz - boltGrid.xy) / boltGrid.z));
    if (any(lessThan(c, ivec2(0))) || any(greaterThanEqual(c, ivec2(BOLT_CELLS))))
        return 0u;
    uint v = boltCells[c.y * BOLT_CELLS + c.x];
    first = uint(BOLT_CELLS * BOLT_CELLS) + (v & 0xFFFFFFu);
    return v >> 24;
}

// Light the bolts near p shed into a volume (smoke, dust, gas) per unit of scattering, looking along dir: forward scattering, as the sun's.
vec3 boltInVolume(vec3 p, vec3 dir)
{
    uint first;
    uint n = min(boltCellAt(p, first), boltInfo.w);
    vec3 sum = vec3(0.0);
    for (uint k = 0u; k < n; k++)
    {
        BoltLight l = boltLights[boltCells[first + k]];
        vec3 d = boltNearest(l, p) - p;
        float d2 = dot(d, d), r2 = l.from.w * l.from.w;
        if (d2 >= r2)
            continue;
        float window = clamp(1.0 - (d2 / r2) * (d2 / r2), 0.0, 1.0);
        float c = dot(dir, -d * inversesqrt(max(d2, 1e-4)));
        float g = 0.5, phase = (1.0 - g * g) / (4.0 * PI * pow(max(1.0 + g * g - 2.0 * g * c, 1e-4), 1.5));
        // v0.1.8 (night): within look.bolts.soft metres it grows no stronger, as on surfaces (it was 1 m here).
        sum += l.colour.rgb * window * window / (d2 + max(boltAir.w * boltAir.w, 1.0)) * phase * 4.0 * PI;
    }
    sum *= boltMore.x; // v0.1.7 (item 5): the share of their light on smoke, dust and gas
    // v0.1.8 (night, items 1 and 11): never more than look.bolts.smokeMost of the picture's white at this exposure. At night (exposure 3) a firing line lit the thin
    // smoke round it 50 times brighter than the moon did: a pale veil over the riflemen. Eased in (tanh), so a faint light keeps its strength and only a strong one is held.
    return boltCap(sum, boltMore.w);
}

// v0.3.8 (air, G14/G07): the cells volume slot i's light grid uses of its room in the atlas (VolumePass puts them in the spare row of
// frame.volumeToUnit[i]: near-cubic cells sized by the box, an eighth as many for a small or far cloud). 0 there: the whole room.
vec3 volumeGridCells(int i)
{
    mat4 m = frame.volumeToUnit[i];
    vec3 n = vec3(m[0].w, m[1].w, m[2].w);
    return n.x >= 1.0 ? n : vec3(LIGHT_X, LIGHT_Y, LIGHT_Z);
}

// Atlas coordinate of grid point t of slot i (in cells, cell k's middle at k + 0.5), kept half a cell inside the cells in use, so neither the
// rest of the room nor the next slot ever bleeds in.
vec3 volumeLightAt(vec3 t, vec3 cells, int i)
{
    vec3 c = clamp(t, vec3(0.5), cells - 0.5) / vec3(LIGHT_X, LIGHT_Y, LIGHT_Z);
    return vec3(c.x, c.y, (float(i) + c.z) / float(MAX_VOLUMES));
}

// Atlas coordinate of unit box point u in volume slot i.
vec3 volumeLightCoord(vec3 u, int i)
{
    vec3 cells = volumeGridCells(i);
    return volumeLightAt(u * cells, cells, i);
}

// v0.3.8 (air, G14): the light grid read at u through a smooth cubic (B-spline) filter, eight linear taps. Its cells are a third of a metre or more;
// through the plain linear filter, cells a few pixels across on screen showed as squares in a cloud's shadow on the ground and on the buildings under it.
vec4 volumeLightSmooth(vec3 u, int i)
{
    vec3 cells = volumeGridCells(i);
    vec3 t = u * cells - 0.5, b = floor(t), f = t - b;
    vec3 f2 = f * f, f3 = f2 * f;
    vec3 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0, w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0, w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0, w3 = f3 / 6.0;
    vec3 g0 = w0 + w1, g1 = w2 + w3;
    vec3 h0 = b - 0.5 + w1 / g0, h1 = b + 1.5 + w3 / g1;
    vec4 sum = vec4(0.0);
    for (int k = 0; k < 8; k++)
    {
        vec3 side = vec3(float(k & 1), float((k >> 1) & 1), float((k >> 2) & 1));
        vec3 g = mix(g0, g1, side);
        sum += g.x * g.y * g.z * textureLod(volumeLight, volumeLightAt(mix(h0, h1, side), cells, i), 0.0);
    }
    return sum;
}

// v0.3.8 (air, G14): the light grid at u, read at a different point within a cell of it for every ray step and frame (hashed from where the step is, which
// the march moves every frame), for the march (volume.comp). Over the frames its history and TAA keep, the grid is seen through a smooth filter instead
// of its cells, for one read a step.
vec4 volumeLightScattered(vec3 u, int i, vec3 p)
{
    vec3 cells = volumeGridCells(i);
    uvec3 q = floatBitsToUint(p);
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ q.z * 2654435761u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    vec3 r = vec3(float(h & 1023u), float((h >> 10) & 1023u), float((h >> 20) & 1023u)) / 1024.0 - 0.5;
    return textureLod(volumeLight, volumeLightAt(u * cells + r, cells, i), 0.0);
}

// v0.3.8 (light, G16): metres one rendered pixel spans at p, from the lens that draws this frame (first person's too): clip w is p's depth along the view, and the
// length of viewProj's y row is the lens's 1/tan(half the field of view), so a pixel is 2 w / (that * the render's height). 0 behind the eye.
// (frame.hero.y/z were the commander's view width and focus: in first person the eye has another lens and stands above that focus, off by up to tenfold.)
float lightingPixelMetres(vec3 p)
{
    mat4 m = frame.viewProjNoJitter;
    float depth = dot(vec4(m[0][3], m[1][3], m[2][3], m[3][3]), vec4(p, 1.0));
    float lens = length(vec3(m[0][1], m[1][1], m[2][1]));
    return depth > 1e-3 && lens > 0.0 ? 2.0 * depth / (lens * frame.screen.y) : 0.0;
}

// v0.3.8 (air, G14): how many pixels across one cell of slot i's light grid is on screen at p (its widest side).
float volumeCellPixels(int i, vec3 p)
{
    mat3 m = mat3(frame.volumeToUnit[i]);
    vec3 perMetre = vec3(length(vec3(m[0].x, m[1].x, m[2].x)), length(vec3(m[0].y, m[1].y, m[2].y)), length(vec3(m[0].z, m[1].z, m[2].z)));
    vec3 cell = 1.0 / max(perMetre * volumeGridCells(i), vec3(1e-6));
    // Metres a pixel there, from this frame's own lens (v0.3.8 join: frame.hero.y/z are the commander's view, off by up to tenfold at a body's eye, where the
    // cells then showed as squares unsmoothed); behind the eye (a ray's hit, not on screen), frame.hero's metres a pixel at the focus scaled by the distance.
    float perPixel = lightingPixelMetres(p);
    if (perPixel <= 0.0) perPixel = (frame.hero.z > 0.0 ? frame.hero.y / frame.hero.z : 0.3168 * frame.screen.w) * max(distance(p, frame.camera.xyz), 1.0);
    return max(cell.x, max(cell.y, cell.z)) / max(perPixel, 1e-6);
}

// Unit-space ray/box [0,1]^3 interval (tNear, tFar); empty when tNear > tFar.
vec2 unitBoxInterval(vec3 o, vec3 d)
{
    vec3 inv = 1.0 / d;
    vec3 t0 = (vec3(0.0) - o) * inv;
    vec3 t1 = (vec3(1.0) - o) * inv;
    vec3 lo = min(t0, t1), hi = max(t0, t1);
    return vec2(max(max(lo.x, lo.y), lo.z), min(min(hi.x, hi.y), hi.z));
}

// The same, also giving each axis's own entry (lo): the largest is the face the ray comes in by.
vec2 unitBoxInterval(vec3 o, vec3 d, out vec3 lo)
{
    vec3 inv = 1.0 / d;
    vec3 t0 = (vec3(0.0) - o) * inv;
    vec3 t1 = (vec3(1.0) - o) * inv;
    lo = min(t0, t1);
    vec3 hi = max(t0, t1);
    return vec2(max(max(lo.x, lo.y), lo.z), min(min(hi.x, hi.y), hi.z));
}

// v0.3.8 (speed back, A): the smooth read on the face of the box the sun's ray enters by (q on it), four taps. Across the face it is the same B-spline as
// volumeLightSmooth. Along the face's own axis that filter, at a point on the face, weighs the first layer of cells 47/48 and the next 1/48 (its two taps
// there: one clamped onto the first layer, one 1/24 of the way to the next); one linear tap 1/48 of a cell in from the first layer's middle gives exactly
// that, so the two reads meet at the face with no step.
float volumeLightSmoothFace(vec3 q, int i, int k, bool high)
{
    vec3 cells = volumeGridCells(i);
    vec3 t = q * cells - 0.5, b = floor(t), f = t - b;
    vec3 f2 = f * f, f3 = f2 * f;
    vec3 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0, w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0, w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0, w3 = f3 / 6.0;
    vec3 g0 = w0 + w1, g1 = w2 + w3;
    vec3 h0 = b - 0.5 + w1 / g0, h1 = b + 1.5 + w3 / g1;
    float onFace = high ? cells[k] - 0.5 - 1.0 / 48.0 : 0.5 + 1.0 / 48.0;
    h0[k] = onFace; h1[k] = onFace; g0[k] = 1.0; g1[k] = 0.0;
    ivec2 across = k == 0 ? ivec2(1, 2) : k == 1 ? ivec2(0, 2) : ivec2(0, 1);
    float sum = 0.0;
    for (int j = 0; j < 4; j++)
    {
        vec3 side = vec3(0.0);
        side[across.x] = float(j & 1);
        side[across.y] = float(j >> 1);
        vec3 g = mix(g0, g1, side);
        sum += g.x * g.y * g.z * textureLod(volumeLight, volumeLightAt(mix(h0, h1, side), cells, i), 0.0).r;
    }
    return sum;
}

// The smooth read of slot i's sun light at q: on the entry face (entry > 0: the point was outside the box) four taps, inside the box all eight.
// lo: each axis's entry (unitBoxInterval), d: the sun's direction in the box's units.
float volumeLightSmoothFrom(vec3 q, int i, float entry, vec3 lo, vec3 d)
{
    if (entry > 0.0)
    {
        int k = lo.x >= lo.y ? (lo.x >= lo.z ? 0 : 2) : (lo.y >= lo.z ? 1 : 2);
        return volumeLightSmoothFace(q, i, k, d[k] < 0.0); // going down an axis, the ray comes in by its far face
    }
    return volumeLightSmooth(q, i).r;
}

// 2D gradient noise (quintic), about 0..1. Value noise was tried first: its iso-lines follow the lattice, and shifting
// a sharp shadow edge by it drew straight, hard-cornered notches.
// The lattice hash is integer arithmetic. The old fract(sin(dot(i, k)) * 43758.5453) hash gave one lattice corner
// different gradients when reached from neighbouring cells (the compiler may fold dot(i + (1, 0), k) into
// dot(i, k) + k.x, and at |dot| ~ 2000 one rounding step changes the fract completely), so the noise jumped along
// the lattice lines and the shifted shadow edge showed straight-sided facets and creases (task 8 fix round 4;
// banded debug render of the noise, r4_dbg_noise_sinhash_zoom.png vs _inthash_zoom.png).
vec2 volumeGrad(vec2 i)
{
    uvec2 q = uvec2(ivec2(i));
    uint h = q.x * 1597334677u ^ q.y * 3812015801u;
    h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
    float a = float(h >> 8) * (6.2831853 / 16777216.0);
    return vec2(cos(a), sin(a));
}
float volumeGradientNoise(vec2 x)
{
    vec2 i = floor(x), f = fract(x);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float n00 = dot(volumeGrad(i), f);
    float n10 = dot(volumeGrad(i + vec2(1.0, 0.0)), f - vec2(1.0, 0.0));
    float n01 = dot(volumeGrad(i + vec2(0.0, 1.0)), f - vec2(0.0, 1.0));
    float n11 = dot(volumeGrad(i + vec2(1.0, 1.0)), f - vec2(1.0, 1.0));
    return 0.5 + 0.7 * mix(mix(n00, n10, u.x), mix(n01, n11, u.x), u.y);
}

// How much sunlight reaches p through the explosion volumes (1 = none in the way). A point inside a box reads the
// grid there; a point outside reads it where the ray toward the sun enters the box (the grid holds the
// transmittance from each cell out to the sun).
float volumeSunTransmittance(vec3 p)
{
    // Under the 18 degree sun a receiver's sun ray grazes 15-20 m through the cloud's low body, so the shadow edge is
    // the cloud's widest point over that whole path: long and ruler-straight along the sun's azimuth, whatever the
    // cloud's outline (shown in task 8 fix round 3: unchanged with the edge mask off and with the asset's billow ring
    // removed). The lookup is shifted sideways (across the sun) by up to 1.1 m with fixed 2D noise on the ground, so
    // the shadow outline wanders in and out at the size of a smoke lump; deep inside the shadow nothing changes.
    if (int(frame.volumeInfo.x) == 0)
        return 1.0;
    vec3 sunA = normalize(vec3(-frame.sunDirection.z, 0.0, frame.sunDirection.x) + vec3(1e-5, 0.0, 0.0)), sunB = cross(frame.sunDirection.xyz, sunA);
    uvec2 tile = uvec2(ivec2(floor(vec2(dot(p, sunA), dot(p, sunB)) / SUN_TILE)) & 31);
    uint tileAt = tile.y * 32u + tile.x, inUse = frame.sunTiles[tileAt >> 2][tileAt & 3u];
    if (inUse == 0u)
        return 1.0;
    // v0.3.11 (card): a square of the sun's grid is a whole column along the sun's ray, so most points in one stand beside, before or above its clouds. First which clouds
    // the way to the sun can meet at all, each box a little wider than the shift below ever moves the point (n is 0.5 and at most 0.495 either way: 1.09 m);
    // with none, nothing is in the way and the noise (eight hashes, sixteen sines and cosines) isn't worked out. The same answer.
    uint may = 0u;
    for (uint bits = inUse; bits != 0u; bits &= bits - 1u)
    {
        int i = findLSB(bits);
        mat3 m = mat3(frame.volumeToUnit[i]);
        vec3 u = (frame.volumeToUnit[i] * vec4(p, 1.0)).xyz, d = m * frame.sunDirection.xyz, wider = abs(m * sunA) * 1.15 + 1e-4;
        d = mix(d, vec3(1e-6), lessThan(abs(d), vec3(1e-6)));
        vec3 a = (-wider - u) / d, b = (1.0 + wider - u) / d, in_ = min(a, b), out_ = max(a, b);
        if (min(min(out_.x, out_.y), out_.z) >= max(max(max(in_.x, in_.y), in_.z), 0.0))
            may |= 1u << i;
    }
    inUse = may;
    if (inUse == 0u)
        return 1.0;
    {
        vec3 across = sunA;
        // Two octaves on rotated grids (no square-cell pattern), lump-sized.
        vec2 g = p.xz;
        float n = volumeGradientNoise(mat2(0.8, -0.6, 0.6, 0.8) * g / 4.5) * 0.75
                + volumeGradientNoise(mat2(0.352, 0.936, -0.936, 0.352) * g / 2.0 + 17.0) * 0.25;
        // Amplitude 2.2 m (gradient noise, slope ~0.5 at worst): the mapping never folds
        // over. With 2.8 m and a 1.3 m octave it did, and every fold showed as a hard-cornered notch in the outline.
        p += across * (n - 0.5) * 2.2;
    }
    float t = 1.0;
    while (inUse != 0u)
    {
        int i = findLSB(inUse);
        inUse &= inUse - 1u;
        vec3 u = (frame.volumeToUnit[i] * vec4(p, 1.0)).xyz;
        vec3 d = mat3(frame.volumeToUnit[i]) * frame.sunDirection.xyz;
        d = mix(d, vec3(1e-6), lessThan(abs(d), vec3(1e-6)));
        vec3 lo;
        vec2 span = unitBoxInterval(u, d, lo);
        if (span.y < max(span.x, 0.0))
            continue;
        vec3 q = u + d * max(span.x, 0.0);
        // The grid is clamped half a cell inside the box, so at the box's silhouette (as seen from the sun) the lookup
        // gave the shadow of a ray 0.2-0.4 m further in, then jumped to 1 just outside: hard straight edges along the
        // box outline wherever the cloud's shadow reached it. Fade toward 1 as the ray's path through the box (in
        // metres; d is per metre) shrinks to nothing at that silhouette.
        float path = span.y - max(span.x, 0.0);
        // v0.3.8 (air, G14): close up (frame.hero.x, the close-up share), where a cell of the grid is two pixels or more across, read it smoothly as well
        // (eight taps more), so its cells never show as squares; eased in over the first quarter of the share, so there is no jump. Wide views (share 0)
        // read one tap, as before: they cost what they did.
        // v0.3.8 (speed back, A): from a quarter of the share on, the smooth read is the whole answer, so the plain tap isn't read then. And a point outside
        // the box (most shadows on the ground: they land well away from the cloud) reads on the face the sun's ray enters by: four taps, not eight.
        float share = min(frame.hero.x * 4.0, 1.0), lit;
        bool smoothed = frame.hero.x > 0.0 && volumeCellPixels(i, p) >= 2.0;
        if (smoothed && share >= 1.0)
            lit = volumeLightSmoothFrom(q, i, span.x, lo, d);
        else
        {
            lit = textureLod(volumeLight, volumeLightCoord(q, i), 0.0).r;
            if (smoothed)
                lit = mix(lit, volumeLightSmoothFrom(q, i, span.x, lo, d), share);
        }
        t *= mix(1.0, lit, smoothstep(0.0, 2.5, path));
    }
    return t;
}

// The sky's light from a direction (no sun disc).
vec3 skyRadiance(vec3 d)
{
    float up = max(d.y, 0.0), toSun = max(dot(d, frame.sunDirection.xyz), 0.0);
    vec3 c = mix(frame.horizon.rgb, frame.zenith.rgb, 1.0 - exp(-up * 3.4));
    float glow = toSun * toSun; glow *= glow;
    vec3 g = LOOK(LOOK_SKY_GLOW); // glow round the sun, halo, halo sharpness
    return c + frame.sunColour.rgb * (g.x * glow + g.y * pow(toSun, g.z)) * (1.0 - 0.6 * up);
}
// v0.3.8 (contract): the sky as water and glass see it (skySeen), the shore track's own file, so it never edits next to the air track's lines above.
#include "sky_seen.glsl"

// v0.2 (performance, Step 2a): what of a colour at p still shows through the air to the camera (1 with no haze). hazed(x, p) - hazed(0, p) is x * hazeKeep(p):
// the sky and the bolts' glow cancel, so a light seen through the haze (a puddle's mirror, a crack's glow, a plant's glow) asks for this alone.
vec3 hazeKeep(vec3 p)
{
    if (frame.horizon.w <= 0.0)
        return vec3(1.0);
    float far = length(p - frame.camera.xyz), h = frame.zenith.w, a = max(frame.camera.y, -50.0) / h, b = max(p.y, -50.0) / h;
    float mean = abs(a - b) > 0.01 ? (exp(-b) - exp(-a)) / (a - b) : exp(-a);
    return exp(-frame.horizon.w * far * mean * LOOK(LOOK_HAZE_TINT));
}

// v0.1.2 (lasers W2): each near bolt's light scattered by the haze on the way (a point light in even fog, from the middle of its line): a faint glow round a bolt even in clear air.
// v0.2: a bolt seen along the ray d: t0 how far along its middle is nearest, h how far it is from the ray then, near how much of its glow reaches the ray.
void boltAlong(BoltLight l, vec3 d, out float t0, out float h, out float near)
{
    vec3 m = 0.5 * (l.from.xyz + l.to.xyz) - frame.camera.xyz;
    // v0.1.8 (night): nearer the ray than look.bolts.soft metres the glow grows no stronger (it was 0.2 m: the line's glow rose 7 times over and bloomed; the bolt itself is drawn).
    t0 = dot(m, d); h = sqrt(max(dot(m, m) - t0 * t0, max(boltAir.w * boltAir.w, 0.04)));
    // v0.1.3 (look, playtest #25): by day the glow stays near the beam (a few of its reaches). v0.1.7 fixes: at night too (boltMore.y reaches, look.bolts.nightAirWidth).
    // Before, at night every pixel took every near bolt's glow falling only as 1 / its distance from the ray, so a few machine guns washed the whole picture red and
    // rifles and guns together lilac.
    float r = max(l.from.w, 0.5) * max(boltMore.y, 0.1); near = exp(-h * h / (r * r));
}

// v0.2 (performance, Step 2b): the glow from the camera along d to 'far' metres, before the cap; the air glow grid (air_glow.comp) holds it worked out once a frame.
vec3 boltGlowAlong(vec3 d, float far)
{
    vec3 glow = vec3(0.0);
    for (uint k = 0u; k < boltInfo.z; k++)
    {
        BoltLight l = boltLights[k];
        float t0, h, near; boltAlong(l, d, t0, h, near);
        glow += l.colour.rgb * (atan((far - t0) / h) + atan(t0 / h)) / h * near;
    }
    return glow * (boltAir.x * 0.02);
}

// v0.2 (performance, Step 2b; docs/PERFORMANCE_FIXES.md 2.2): every lit pixel of the ground, men, bugs and buildings looped over every bolt for its glow in the air, twice over
// where the haze was asked twice. Now the glow is worked out once a frame on a grid over the picture (Render/AirGlow.cs, shaders/air_glow.comp): 256 x 144 cells, 48 slices
// spaced evenly in log distance from 2 m to 3000 m (the first from the camera). Each slice holds the glow up to its near side and what it adds, with where along the ray
// that rises and how sharply, so inside a slice the rise is put back where the bolt is, as the loop had it (exact for one bolt a slice; a glow-weighted mean for more).
// A pixel reads it through the same smooth filter across as the fog (fog_apply.comp). A point the picture doesn't show (a ray's hit off screen) still asks the bolts one by one.
#define AIR_X 256
#define AIR_Y 144
#define AIR_SLICES 48
#define AIR_NEAR 2.0
#define AIR_FAR 3000.0
#define AIR_REACH 64.0 // where and how sharply, in slices, are kept within this (beyond it the rise is as good as even across the slice)
// FrameLighting.AirGlowBinding must match: after the ray bindings on a card with rays, after the bolts' grid on one without.
#ifdef RT
#define AIR_GLOW_BINDING 11
#else
#define AIR_GLOW_BINDING 7
#endif
layout(set = 0, binding = AIR_GLOW_BINDING) uniform sampler3D airGlowGrid;
// v0.3.8 (contract): the contact shadow (light track): r 1 = lit, 0 = in a small thing's shadow, at the render's size. FrameLighting.ContactShadowBinding must match:
// after the air glow grid on either card. Until the light track fills it, FrameLighting binds a 1x1 white picture. Bindings 13 and 14 are the shore track's (rt.glsl).
#ifdef RT
#define CONTACT_SHADOW_BINDING 12
#else
#define CONTACT_SHADOW_BINDING 8
#endif
layout(set = 0, binding = CONTACT_SHADOW_BINDING) uniform sampler2D contactShadow;

float airDistance(float s) { return AIR_NEAR * pow(AIR_FAR / AIR_NEAR, s / float(AIR_SLICES)); }
float airSlice(float d) { return log(max(d, 1e-3) / AIR_NEAR) / log(AIR_FAR / AIR_NEAR) * float(AIR_SLICES); }
float airSliceStart(float s) { return s < 0.5 ? 0.0 : airDistance(s); } // the first slice starts at the camera

// The grid across at uv in texel layer 'layer' (two a slice): a B-spline from four linear taps, as fog_apply.comp reads the fog, so the cells never show as squares.
vec4 airGlowAt(vec2 uv, float layer)
{
    float z = (layer + 0.5) / float(2 * AIR_SLICES); // a layer's middle: nothing from the next layer mixes in
    vec2 size = vec2(AIR_X, AIR_Y), t = uv * size - 0.5, i = floor(t), f = t - i, f2 = f * f, f3 = f2 * f;
    vec2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0, w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0, w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0, w3 = f3 / 6.0;
    vec2 g0 = w0 + w1, g1 = w2 + w3, h0 = (i - 0.5 + w1 / g0) / size, h1 = (i + 1.5 + w3 / g1) / size;
    return g0.x * g0.y * textureLod(airGlowGrid, vec3(h0.x, h0.y, z), 0.0) + g1.x * g0.y * textureLod(airGlowGrid, vec3(h1.x, h0.y, z), 0.0)
         + g0.x * g1.y * textureLod(airGlowGrid, vec3(h0.x, h1.y, z), 0.0) + g1.x * g1.y * textureLod(airGlowGrid, vec3(h1.x, h1.y, z), 0.0);
}

// The bolts' glow on the way from the camera to p (direction d, 'far' metres), before the cap.
vec3 boltGlowTo(vec3 p, vec3 d, float far)
{
    if (boltInfo.z == 0u)
        return vec3(0.0);
    vec4 clip = frame.viewProjNoJitter * vec4(p, 1.0);
    if (clip.w > 1e-4)
    {
        vec2 uv = clip.xy / clip.w * 0.5 + 0.5;
        if (all(greaterThanEqual(uv, vec2(0.0))) && all(lessThanEqual(uv, vec2(1.0))))
        {
            float z = clamp(floor(airSlice(far)), 0.0, float(AIR_SLICES - 1));
            vec4 before = airGlowAt(uv, 2.0 * z), adds = airGlowAt(uv, 2.0 * z + 1.0);
            float ts = airSliceStart(z), te = airDistance(z + 1.0), span = te - ts, x = clamp(far, ts, te);
            float w = adds.r + adds.g + adds.b, share = (x - ts) / span; // with no glow worth the name, evenly
            if (w > 1e-6)
            {
                // The slice's rise put back where the bolt is: the arc tangent the loop summed, between the slice's sides.
                float t0 = ts + span * before.a / w, h = max(span * adds.a / w, 1e-3), a = atan((ts - t0) / h);
                share = (atan((x - t0) / h) - a) / max(atan((te - t0) / h) - a, 1e-7);
            }
            return before.rgb + adds.rgb * clamp(share, 0.0, 1.0);
        }
    }
    return boltGlowAlong(d, far);
}

// What the air between the camera and p does to a colour: far things fade towards the sky behind them, blue first.
vec3 hazed(vec3 colour, vec3 p)
{
    if (frame.horizon.w <= 0.0)
        return colour;
    vec3 to = p - frame.camera.xyz;
    float far = length(to);
    vec3 clear = hazeKeep(p);
    vec3 d = to / max(far, 1e-3);
    // v0.1.8 (night, item 1): all bolts' glow together adds at most look.bolts.airMost of the picture's white at this exposure. At night the exposure is 3 (0.68 by day) and
    // the glow 3.5 times the day's (nightAir), so one bolt near the camera lit a ball half the screen wide past white, red or blue.
    return colour * clear + skyRadiance(normalize(vec3(d.x, max(d.y, 0.02), d.z))) * (1.0 - clear) + boltCap(boltGlowTo(p, d, far), boltMore.z);
}

// v0.1.3 (look, playtest #8/#32): night cuts what our soldiers see, not what the player sees of his own side. Our men, labourers, vehicles and buildings take a soft, cool
// light from about where the player looks from (fill: a share of their colour) and a pale edge round them (rim), so they read on dark ground; the ground and the bugs stay dark.
// Both are 0 by day (frame.nightSeen is scaled by the night).
vec3 oursAtNight(vec3 albedo, vec3 n, vec3 p, float fill, float rim)
{
    vec3 eye = normalize(frame.camera.xyz - p);
    vec3 from = normalize(eye + vec3(0.0, 1.2, 0.0));
    vec3 cool = mix(vec3(0.62, 0.70, 0.86), frame.moonColour.rgb, 0.5);
    float lit = max(dot(n, from), 0.0) * 0.7 + 0.3;
    float edge = pow(1.0 - max(dot(n, eye), 0.0), 2.5);
    return cool * (albedo * fill * lit + rim * 0.25 * edge);
}

// v0.3.8 (light, G16): the same for something about 'across' metres wide (a man: 0.5; the pixel's size is lightingPixelMetres, above by the volumes' light grid). Far off at night a man is a pixel or two, and his soft light, spread over
// what that pixel also shows of the dark ground, averaged away to nothing: from ten pixels across down to one it grows to look.light.nightFar times (frame.lookLight.w),
// so a far man keeps about one pixel's worth of the near look.
vec3 oursAtNight(vec3 albedo, vec3 n, vec3 p, float fill, float rim, float across)
{
    float pixels = across / max(lightingPixelMetres(p), 1e-4);
    float far = mix(1.0, max(frame.lookLight.w, 1.0), 1.0 - smoothstep(1.0, 10.0, pixels));
    return oursAtNight(albedo, n, p, fill, rim) * far;
}

// Shadows of slow fair-weather clouds over the land: their noise at q, the point on the cloud layer's own map (cloudShade below works it out from p).
float cloudNoise(vec2 q)
{
    return volumeGradientNoise(q / 1150.0 + 3.7) * 0.72 + volumeGradientNoise(q / 390.0) * 0.28;
}

// v0.3.8 (speed back): the cloud noise worked out once a frame (Render/CloudMap.cs, shaders/cloud_map.comp) on a map of CLOUD_MAP_SIZE squares a side,
// CLOUD_MAP_TEXEL metres each, round the cloud layer's point over the camera. Every lit pixel worked out two gradient noises for it (8 hashes, 8 sines and 8
// cosines); now it reads four numbers and blends them. The noise's features are 390 and 1150 m across, so over 8 m it is as good as straight: the blend is
// off by about a ten-thousandth of its range, and the shade is made from it after (the steep edge, smoothstep, is never blended). The map wraps round
// (a square holds the point nearest the camera's that falls on it), so as the camera and the wind move only the strip at the far edge is worked out again.
// Off the map (more than ~4 km away) and outside fragment shaders (which may run before it is made) the noise is worked out here, as before.
#define CLOUD_MAP_SIZE 1024
#define CLOUD_MAP_TEXEL 8.0
// FrameLighting.CloudMapBinding must match: after the shore track's pictures on a card with rays, after the contact shadow on one without.
#ifdef RT
#define CLOUD_MAP_BINDING 15
#else
#define CLOUD_MAP_BINDING 9
#endif
layout(set = 0, binding = CLOUD_MAP_BINDING) uniform sampler2D cloudMap; // r the noise; nearest, repeating (gathered and blended here)

// The point on the cloud layer's map over the camera (the map's middle): cloud_map.comp is given the same from Render/CloudMap.cs.
vec2 cloudMapMiddle() { return frame.camera.xz + frame.world.xy + vec2(6.0, 2.5) * frame.camera.w; }

float cloudNoiseAt(vec2 q)
{
#ifdef STAGE_FRAGMENT
    // Two squares short of the edge: the four squares read are then all the ones nearest the camera's point, even if the map's middle moved by a hair.
    if (all(lessThan(abs(q - cloudMapMiddle()), vec2((float(CLOUD_MAP_SIZE) * 0.5 - 2.0) * CLOUD_MAP_TEXEL))))
    {
        vec2 t = q / CLOUD_MAP_TEXEL - 0.5, i = floor(t), f = t - i;
        // The four squares round t: asked for at their shared corner, so the card can't pick another four by rounding. x (i, i+1), y (i+1, i+1), z (i+1, i), w (i, i).
        vec4 g = textureGather(cloudMap, (i + 1.0) / float(CLOUD_MAP_SIZE));
        float n = mix(mix(g.w, g.z, f.x), mix(g.x, g.y, f.x), f.y);
        if (n > -1e20) // the map starts as "not made" (-1e30 in every square) until its first frame
            return n;
    }
#endif
    return cloudNoise(q);
}

float cloudShade(vec3 p)
{
    if (frame.world.z <= 0.0)
        return 1.0;
    vec2 q = (p.xz + frame.world.xy - frame.sunDirection.xz / max(frame.sunDirection.y, 0.2) * p.y) + vec2(6.0, 2.5) * frame.camera.w;
    return 1.0 - frame.world.z * smoothstep(0.56, 0.70, cloudNoiseAt(q));
}

struct Surface
{
    vec3 albedo;          // linear base colour
    vec3 normal;          // world space, shading normal (with normal maps)
    vec3 geometricNormal; // world space, the triangle's normal (shadow bias)
    float roughness;      // perceptual, 0..1
    float metallic;
    float occlusion;      // material cavity and known sky occlusion; ambient only
    float translucency;   // 0..1: snow-like light wrapping past the terminator
};

// Sun visibility found by the last shade() call (0 shadowed .. 1 lit), e.g. to gate sparkle.
float lightingSunShadow = 1.0;
// v0.1.6 (fp, round 13): set by a surface held a hand's length from the eye (the first-person arms and weapon). The open-air cut of rough specular below is for ground and
// cloth seen along the ground into a low sun; a held weapon is looked at square on, and with its sheen cut 78 % (paint at roughness 0.5) its iron read as flat dark boxes and
// the hands as flat skin. Held iron and skin keep their full specular; held cloth is still cut (review of round 14).
bool lightingHeld = false;
// v0.3.8 (contract): set by a surface before shade(); read by the light track's lobes. Coat: a clear wet or lacquered layer on top (0 none); fuzz: a soft sheen
// of fine hairs or fibres at grazing angles (0 none).
float lightingCoat = 0.0;
float lightingFuzz = 0.0;
// v0.3.8 (contract): the surface's own relief shading the sun (1 = no self-shadow, 0 = fully in its own shadow). The ground and places tracks set it before shade();
// the light track multiplies it into the sun term. Read by nothing yet.
float lightingSunOcclusion = 1.0;
// v0.3.8 (light, G10): how much the shading normal turns across the pixel (lightingNormalSpread), given by a caller that shades inside a branch that differs pixel to
// pixel (gore pieces' dry part), where screen derivatives would be undefined; below 0 (the default) shadeWithAo takes them itself.
float lightingSpread = -1.0;
// v0.3.8 (speed back, P3): the sun's shadow at the surface (sunShadow(p, normalize(its geometric normal), noise)), given by a caller that has it already for
// another shading of the same pixel (gore pieces: wet and dry parts); below 0 (the default) shadeWithAo and shadeFluid trace it themselves.
float lightingSunGiven = -1.0;

// Interleaved gradient noise, moved each frame so TAA averages it away.
float lightingNoise(vec2 pixel)
{
    pixel += float(int(frame.jitter.z) % 64) * vec2(47.0, 17.0);
    return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
}

vec2 vogelDisk(int i, int count, float phi)
{
    float r = sqrt((float(i) + 0.5) / float(count));
    float theta = float(i) * 2.39996323 + phi;
    return r * vec2(cos(theta), sin(theta));
}

// Samples of one shadow look-up; a shader with many thin surfaces (grass) lowers them.
int shadowBlockers = 8, shadowTaps = 12;

// Percentage-closer soft shadows in one cascade: blocker search, then a filter as wide as the penumbra.
float cascadeShadow(int c, vec3 p, float noise)
{
    vec4 sc = frame.cascade[c] * vec4(p, 1.0);
    vec2 uv = sc.xy * 0.5 + 0.5;
    float zr = sc.z;
    float texel = frame.cascadeInfo[c].x;
    float range = frame.cascadeInfo[c].y;
    float invRes = 1.0 / frame.sunColour.w;
    float tanPenumbra = frame.sunDirection.w;
    float phi = noise * 2.0 * PI;
    float eps = 0.02 / range; // 2 cm

    // Occluders up to ~15 m above the receiver can widen the penumbra.
    float searchTexels = clamp(15.0 * tanPenumbra / texel, 2.0, 28.0);
    float blockerSum = 0.0;
    float blockers = 0.0;
    for (int i = 0; i < shadowBlockers; i++)
    {
        vec2 o = vogelDisk(i, shadowBlockers, phi) * searchTexels * invRes;
        float zb = textureLod(shadowMapRaw, vec3(uv + o, float(c)), 0.0).r;
        if (zb > zr + eps)
        {
            blockerSum += zb;
            blockers += 1.0;
        }
    }
    if (blockers < 0.5)
        return 1.0;
    if (blockers > float(shadowBlockers) - 0.5 && frame.horizon.w > 0.0)
        return 0.0; // nothing but shade all round

    float distance = (blockerSum / blockers - zr) * range; // metres from occluder to receiver along the light
    float radius = clamp(distance * tanPenumbra / texel + 1.0, 1.0, 32.0);
    float lit = 0.0;
    for (int i = 0; i < shadowTaps; i++)
    {
        vec2 o = vogelDisk(i, shadowTaps, phi + 1.7) * radius * invRes;
        lit += texture(shadowMapCompare, vec4(uv + o, float(c), zr + eps * 0.25));
    }
    return lit / float(shadowTaps);
}

// Sun visibility at p from the shadow cascades only. The first cascade whose square holds p is used; near its edge
// the next cascade is picked with a dithered chance so the change of resolution never shows as a line.
float cascadeSunShadow(vec3 p, vec3 geometricNormal, float noise)
{
    vec3 l = frame.sunDirection.xyz;
    for (int c = 0; c < CASCADE_COUNT; c++)
    {
        float texel = frame.cascadeInfo[c].x;
        // Normal offset: lift the lookup off the surface by about a texel so it does not shadow itself.
        // Where a texel is metres wide hills shade their own slopes in stripes: there by twice that.
        float lift = 1.5 + 1.8 * smoothstep(1.0, 4.0, texel);
        vec3 q = p + geometricNormal * (texel * lift) + l * (texel * 0.5);
        vec4 sc = frame.cascade[c] * vec4(q, 1.0);
        float edge = max(abs(sc.x), abs(sc.y));
        if (edge < CASCADE_USABLE_EDGE && sc.z >= 0.0 && sc.z <= 1.0)
        {
            if (c + 1 < CASCADE_COUNT && smoothstep(CASCADE_USABLE_EDGE - 0.14, CASCADE_USABLE_EDGE, edge) > fract(noise * 7.31 + 0.13))
            {
                // Only hand over when the next cascade can really take this point.
                float nextTexel = frame.cascadeInfo[c + 1].x;
                vec3 nq = p + geometricNormal * (nextTexel * (1.5 + 1.8 * smoothstep(1.0, 4.0, nextTexel))) + l * (nextTexel * 0.5);
                vec4 nsc = frame.cascade[c + 1] * vec4(nq, 1.0);
                if (max(abs(nsc.x), abs(nsc.y)) < CASCADE_USABLE_EDGE && nsc.z >= 0.0 && nsc.z <= 1.0)
                    return cascadeShadow(c + 1, nq, noise);
            }
            return cascadeShadow(c, q, noise);
        }
    }
    return 1.0;
}

// v0.3.8 (light, G14): where on the sun's disc this pixel's one ray goes this frame. It was (noise, fract(noise * 61.8 + 0.37)): the second number came from the
// first, and with the noise's own step from frame to frame the angle round the disc crept by a twentieth of a turn a frame, so the few frames TAA keeps saw only
// part of the disc; along a thin shadow's edge (the bar across the ship's roof, e01) neighbouring pixels kept to their own side of it and the edge showed dotted.
// Now each pixel starts from two independent values (interleaved gradient noise at the pixel and at a far offset, unmoved) and walks a two-number sequence that
// covers the disc evenly over any few frames. Off a fragment (no pixel) it keeps the old pair.
vec2 lightingSunSample(float noise)
{
#ifdef STAGE_FRAGMENT
    vec2 pixel = gl_FragCoord.xy;
    vec2 start = vec2(fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715)))),
                      fract(52.9829189 * fract(dot(pixel + vec2(37.0, 113.0), vec2(0.00583715, 0.06711056)))));
    float k = float(int(frame.jitter.z) % 1024);
    return fract(start + k * vec2(0.7548776662, 0.5698402910));
#else
    return vec2(noise, fract(noise * 61.803399 + 0.37));
#endif
}

// v0.3.8 (speed back, P2): a fragment shader runs in 2 x 2 blocks of pixels, and the pixels of a block that the triangle doesn't cover ("helpers") run only so
// their neighbours can take screen slopes. Nothing they work out is drawn, and nothing after the sun's shadow takes slopes of it, so they skip the ray, the smoke
// and the clouds: the picture is the same to the bit.
bool lightingHelper()
{
#ifdef STAGE_FRAGMENT
    return gl_HelperInvocation;
#else
    return false;
#endif
}

// The sun's ray alone (RT: one traced ray, rt.glsl; the cascades above are no longer drawn. A card without rays: the cascades).
float sunRay(vec3 p, vec3 geometricNormal, float noise)
{
    if (lightingHelper())
        return 1.0;
#ifdef RT
    return rtSunShadow(p, geometricNormal, lightingSunSample(noise));
#else
    return cascadeSunShadow(p, geometricNormal, noise);
#endif
}

// Sun visibility at p: the sun's ray times the light let through by explosion and smoke volumes and by the clouds.
float sunShadow(vec3 p, vec3 geometricNormal, float noise)
{
    if (lightingHelper())
        return 1.0;
    return sunRay(p, geometricNormal, noise) * volumeSunTransmittance(p) * cloudShade(p);
}

// GGX / Smith / Schlick, in the renderer's convention where diffuse is albedo * E * cos (no 1/pi).
float distributionGgx(float nh, float a)
{
    float a2 = a * a;
    float d = nh * nh * (a2 - 1.0) + 1.0;
    return a2 / (PI * d * d);
}

// v0.3.8 (light, G10): the height-correlated Smith term (the visibility, 1 / (4 nv nl) included). The old Schlick fit (k = a / 2) let rough surfaces seen and lit
// at grazing angles shine far more than their facets can, which is half of why the shine had been cut off everything rougher than 0.3.
float visibilitySmith(float nv, float nl, float a)
{
    float a2 = a * a;
    float seen = nl * sqrt(nv * nv * (1.0 - a2) + a2), lit = nv * sqrt(nl * nl * (1.0 - a2) + a2);
    return 0.5 / max(seen + lit, 1e-5);
}

vec3 fresnelSchlick(vec3 f0, float vh)
{
    return f0 + (1.0 - f0) * pow(1.0 - vh, 5.0);
}

// Karis' fit of the split-sum environment BRDF.
vec3 environmentBrdf(vec3 f0, float roughness, float nv)
{
    const vec4 c0 = vec4(-1.0, -0.0275, -0.572, 0.022);
    const vec4 c1 = vec4(1.0, 0.0425, 1.04, -0.04);
    vec4 r = roughness * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    vec2 ab = vec2(-1.04, 1.04) * a004 + r.zw;
    return f0 * ab.x + ab.y;
}

// v0.3.8 (light, G18): the small shadows close up (contact_shadow.comp, Render/ContactShadowPass.cs): x on the sun, y on the shade, 1 = none. Only a drawn pixel has
// one, and only the surface the depth picture holds there (its depth is kept in b and a: water, glass and the held view drawn over it are not that surface). The
// share of the close-up look (frame.hero.x) weighs it, so it fades out with the zoom. The 1x1 white stand-in (no pass) says "lit at any depth".
vec2 lightingContact()
{
#ifdef STAGE_FRAGMENT
    if (frame.hero.x <= 0.0 || lightingHeld)
        return vec2(1.0);
    vec4 c = texelFetch(contactShadow, min(ivec2(gl_FragCoord.xy), textureSize(contactShadow, 0) - 1), 0);
    float code = floor(c.b * 255.0 + 0.5) * 256.0 + floor(c.a * 255.0 + 0.5);
    if (code < 65534.5 && abs(code / 65534.0 * 20.0 - 6.0 - log2(max(1.0 / gl_FragCoord.w, 1e-4))) > 0.03)
        return vec2(1.0);
    return mix(vec2(1.0), c.rg, frame.hero.x);
#else
    return vec2(1.0);
#endif
}

// v0.3.8 (light): what the sky and the ground's bounce look like mirrored along r by something this rough.
// The real sky along r as smooth things mirror it (read in open air only: lightingEnvironment).
vec3 lightingSkyAlong(vec3 r)
{
    return skyRadiance(normalize(vec3(r.x, max(r.y, 0.01), r.z)));
}

// The same, given that sky (lightingSkyAlong(r)), so two mirrors of one r look at it once.
vec3 lightingEnvironment(vec3 r, float roughness, vec3 skyR)
{
    vec3 environment = mix(frame.groundColour.rgb, frame.skyColour.rgb, smoothstep(-0.2, 0.3, r.y));
    if (frame.horizon.w > 0.0) // open air: smooth things mirror the real sky
        environment = mix(environment, mix(frame.groundColour.rgb, skyR, smoothstep(-0.08, 0.04, r.y)), (1.0 - roughness) * (1.0 - roughness));
    return environment;
}

vec3 lightingEnvironment(vec3 r, float roughness) { return lightingEnvironment(r, roughness, lightingSkyAlong(r)); }

#ifdef STAGE_FRAGMENT
// v0.3.8 (light, G10): how much a unit normal n turns across the pixel (squared, halved, at most 0.18), added to the squared roughness. Uses screen derivatives:
// call it where every pixel of the quad runs (outside branches that differ pixel to pixel).
float lightingNormalSpread(vec3 n)
{
    vec3 dndx = dFdx(n), dndy = dFdy(n);
    return min(0.5 * (dot(dndx, dndx) + dot(dndy, dndy)), 0.18);
}
#endif

vec3 shadeWithAo(Surface s, vec3 p, float ao, float noise)
{
    vec3 n = normalize(s.normal);
    vec3 ng = normalize(s.geometricNormal);
    vec3 v = normalize(frame.camera.xyz - p);
    vec3 l = frame.sunDirection.xyz;
    float nlRaw = dot(n, l);

    // Sun, worked out first (v0.3.8 speed back): the ray needs only p, ng and the noise, so little else is held while it is traced.
    // v0.3.8 (light, G20): light through thin things (caps, fronds, grass, wet shells and flesh) with the sun behind them, glowing in their own colour, as tight round
    // the sun as look.light.throughPower (frame.lookLight2), the same shape the wet liquids use (liquid_look.glsl). A thing lit from behind shades itself, so the sun's
    // shadow is asked past it (look.light.throughDepth m on toward the sun): the far side's shadow is what counts. Close up only (frame.hero.x), within 150 m of the focus.
    float behind = 0.0;
    bool thru = false;
    if (s.translucency > 0.0 && frame.hero.x > 0.0 && frame.lookLight2.x > 0.0)
    {
        behind = pow(clamp(dot(-v, l), 0.0, 1.0), max(frame.lookLight2.y, 1.0));
        bool near = true;
#ifdef RT
        near = length(p.xz - rt.frame.zw) < 150.0;
#endif
        thru = behind > 1e-3 && nlRaw < 0.0 && frame.lookLight2.w > 0.0 && near;
    }
    // v0.3.8 (speed back, L1): one ray, not two, where the surface faces the sun's far side by more than 0.36: there the sun on the surface itself (its wrap
    // reaches 0.3 past the edge at most) and crowd.frag's rim (0.35) are nothing, so only the light through needs a ray, the far side's. Nearer the edge both
    // are traced (in one loop, so the shader holds one copy of the ray). E, P6: the smoke and the clouds are read once, at the surface, for both.
    bool deep = thru && nlRaw < -0.36;
    float shadow = 1.0, through = 1.0;
    if (lightingSunGiven >= 0.0 && !thru)
    {
        shadow = lightingSunGiven; // v0.3.8 (speed back, P3): the caller traced it already (a gore piece's wet and dry parts share one)
        through = shadow;
    }
    else
    {
        float smoke = 1.0, clouds = 1.0;
        if (!lightingHelper())
        {
            smoke = volumeSunTransmittance(p);
            clouds = cloudShade(p);
        }
        int rays = thru && !deep ? 2 : 1;
        for (int k = 0; k < rays; k++)
        {
            float past = deep || k == 1 ? frame.lookLight2.w : 0.0; // the far side, or the surface itself (p + l * 0 is p to the bit)
            float lit = sunRay(p + l * past, ng, noise) * smoke * clouds;
            if (k == 0)
                shadow = lit;
            through = lit;
        }
    }

    float nv = max(dot(n, v), 1e-3);
    float roughness = clamp(s.roughness, 0.03, 1.0);
    float a = roughness * roughness, spread = 0.0;
#ifdef STAGE_FRAGMENT
    // v0.3.8 (light, G10): a pixel that spans many facing directions (bumps far off, a plate's edge) is as rough as all of them together: its roughness rises by how
    // much the normal turns across the pixel, so far ground and plates never sparkle under TAA now that they shine again.
    spread = lightingSpread >= 0.0 ? lightingSpread : lightingNormalSpread(n);
    a = sqrt(min(a * a + spread, 1.0));
    roughness = sqrt(a);
#endif
    vec3 f0 = mix(vec3(0.04), s.albedo, s.metallic);
    vec3 diffuseColour = s.albedo * (1.0 - s.metallic);
    vec2 contact = lightingContact();

    // v0.3.8: the surface's own relief (lightingSunOcclusion, set by the ground and the buildings) and the small shadows close up (G18) take from the sun too.
    float sunLit = shadow * lightingSunOcclusion * contact.x;
    lightingSunShadow = sunLit;
    float nl = max(nlRaw, 0.0);
    float wrap = s.translucency * 0.3;
    float diffuse = max((nlRaw + wrap) / (1.0 + wrap), 0.0);
    vec3 h = normalize(l + v);
    float nh = max(dot(n, h), 0.0), vh = max(dot(v, h), 0.0);
    vec3 f = fresnelSchlick(f0, vh);
    // v0.3.8 (light, G10): the sun's shine is shadowed in the small: a bump can't catch the sun from below the flat surface's own horizon (fades out as the flat
    // surface turns 35 degrees away from the sun), and the material's own cavities (its occlusion) hide it as they hide the sky's (specularOcclusion below). Only on
    // surfaces rough enough to have cavities: a smooth one (water, a wet coat) whose occlusion is the sky it can't see keeps its whole glint of the sun.
    float horizon = clamp(1.0 + 1.6 * dot(ng, l), 0.0, 1.0);
    float cavity = mix(1.0, clamp(pow(nl + s.occlusion, exp2(-16.0 * a - 1.0)) - 1.0 + s.occlusion, 0.0, 1.0), smoothstep(0.2, 0.5, roughness));
    vec3 specular = distributionGgx(nh, a) * visibilitySmith(nv, max(nl, 1e-3), a) * f * PI * (horizon * cavity);
    // In open air the sun is looked into: rough ground and cloth, all tiny shadows, must not glare like a wet road at a low angle.
    // v0.1.6 (review of round 14): held surfaces keep the full sheen of painted iron and skin, but cloth and the roughest grips (0.65 and up) are still cut: sleeves looked
    // into a low sun must not glare either.
    // v0.3.8 (light, G10): the cut ran from 0.30 to 0.58 and took 95-97% of the shine off plate (0.58), iron (0.59) and shell (0.62) too. It now starts at
    // look.light.sheenFrom and is whole by sheenTo (frame.lookLight.xy): only soil (the ground's textures are 0.84-0.97), cloth and paste keep it.
    float sheen = frame.horizon.w > 0.0 ? 1.0 - 0.97 * (lightingHeld ? smoothstep(0.62, 0.85, roughness) : smoothstep(frame.lookLight.x, frame.lookLight.y, roughness)) : 1.0;
    vec3 sun = diffuseColour * (1.0 - f * sheen) * diffuse + specular * nl * sheen;
    // v0.3.8 (light, G25): a clear wet coat over a living shell (lightingCoat, set by the surface): a second, sharper shine (roughness 0.2, 4% at facing) that no cut
    // takes, the light under it short by what it reflects.
    float coatA = sqrt(min(0.0016 + spread, 1.0)), coatF = 0.0;
    if (lightingCoat > 0.0)
    {
        coatF = fresnelSchlick(vec3(0.04), vh).x * lightingCoat;
        sun = sun * (1.0 - coatF) + vec3(distributionGgx(nh, coatA) * visibilitySmith(nv, max(nl, 1e-3), coatA) * PI * horizon * nl * coatF);
    }
    // v0.3.8 (light, G25): a soft sheen of fine hairs or fibres seen at a grazing angle (lightingFuzz, set by the surface: turf), lighter than the surface's colour.
    if (lightingFuzz > 0.0)
        sun += sqrt(diffuseColour) * (lightingFuzz * pow(1.0 - nv, 5.0) * diffuse);
    vec3 colour = sun * frame.sunColour.rgb * sunLit;
    // v0.3.8 (light, G20): the light through thin things (its ray is above).
    if (behind > 1e-3)
        colour += frame.sunColour.rgb * diffuseColour * (s.translucency * through * lightingSunOcclusion * frame.lookLight2.x * behind * frame.hero.x);

    // Sky above, snow bounce below; ambient occlusion from the material and from SSAO. v0.3.8 (light, G15): more of the sky's fill from the sun's side; G18: the
    // small shadows darken the shade a little too (contact.y).
    float occlusion = s.occlusion * mix(1.0, ao, frame.groundColour.w);
    vec3 irradiance = mix(frame.groundColour.rgb, frame.skyColour.rgb * (1.0 + skyFillSide(n)), n.y * 0.5 + 0.5);
#ifdef RT
    colour += diffuseColour * rtAmbient(irradiance, occlusion, s.occlusion, n, ng) * contact.y; // RT: the traced bounce light where a pixel has it (rt.glsl)
#else
    colour += diffuseColour * irradiance * occlusion * contact.y;
#endif
    vec3 r = reflect(-v, n);
    float specularOcclusion = clamp(pow(nv + occlusion, exp2(-16.0 * a - 1.0)) - 1.0 + occlusion, 0.0, 1.0) * occlusion;
    float coatSeen = lightingCoat > 0.0 ? fresnelSchlick(vec3(0.04), nv).x * lightingCoat : 0.0; // what the coat reflects of the sky, gone from under it
    vec3 skyR = lightingSkyAlong(r); // v0.3.8 (speed back, L6): the mirrored sky once, for the surface and its coat
    colour += lightingEnvironment(r, roughness, skyR) * environmentBrdf(f0, roughness, nv) * specularOcclusion * sheen * (1.0 - coatSeen);
    if (lightingCoat > 0.0) // the coat mirrors the sky too
        colour += lightingEnvironment(r, 0.2, skyR) * environmentBrdf(vec3(0.04), 0.2, nv) * (specularOcclusion * lightingCoat);

    // Point lights: inverse square with a smooth cut at the radius. RT: the strongest cast shadows (rt.glsl, "Shadows of lights").
    int lights = int(frame.jitter.w);
#ifdef RT
    rtLightsBegin(int(rt.counts.z + 0.5), rt.counts.z < 1.5);
#endif
    for (uint lightBits = pointLightsAt(p); lightBits != 0u; lightBits &= lightBits - 1u) // v0.1.3 (perf): only the lights that may reach p
    {
        int i = findLSB(lightBits);
        vec4 lp = frame.pointLights[i * 2];
        vec3 lc = frame.pointLights[i * 2 + 1].rgb;
        vec3 d = lp.xyz - p;
        float dist2 = dot(d, d);
        if (dist2 >= lp.w * lp.w)
            continue;
        vec3 pl = d * inversesqrt(max(dist2, 1e-4));
        float window = clamp(1.0 - pow(dist2 / (lp.w * lp.w), 2.0), 0.0, 1.0);
        float atten = window * window / (dist2 + 1.0);
        float pnl = max(dot(n, pl), 0.0);
        vec3 ph = normalize(pl + v);
        vec3 pf = fresnelSchlick(f0, max(dot(v, ph), 0.0));
        vec3 ps = distributionGgx(max(dot(n, ph), 0.0), a) * visibilitySmith(nv, max(pnl, 1e-3), a) * pf * PI;
        vec3 adds = (diffuseColour * (1.0 - pf) + ps) * pnl * lc * atten;
        colour += adds;
#ifdef RT
        rtLightNote(adds, lp.xyz, rtLightStop(lp.w), noise);
#endif
    }
#ifdef RT
    colour -= rtLightsBack(p, s.geometricNormal); // what a stopped ray takes back
#endif

    // v0.1.2 (lasers W2): bolt lights, from the nearest point of each bolt's line, the same falloff as a point light. RT: the strongest casts a shadow, near the camera.
#ifdef RT
    rtLightsBegin(dot(frame.camera.xyz - p, frame.camera.xyz - p) < rt.counts.w * rt.counts.w ? 1 : 0, false);
#endif
    uint boltFirst;
    uint bolts = boltCellAt(p, boltFirst);
    for (uint k = 0u; k < bolts; k++)
    {
        BoltLight l = boltLights[boltCells[boltFirst + k]];
        vec3 d = boltNearest(l, p) - p;
        // v0.1.8 (round 2, item 8): on surfaces a bolt lights within its ground reach (to.w: look.bolts.groundReach of its reach), fading out softly over all of it (smoothstep
        // on the distance, then squared), so no pool tens of metres wide with a hard rim. Smoke and the air keep the whole reach (from.w).
        float rs = l.to.w > 0.0 ? l.to.w : l.from.w, dist2 = dot(d, d), r2 = rs * rs;
        if (dist2 >= r2)
            continue;
        vec3 pl = d * inversesqrt(max(dist2, 1e-4));
        float x = sqrt(dist2 / r2), window = 1.0 - x * x * (3.0 - 2.0 * x);
        // v0.1.3 (look, playtest #27): a share of the light falls on surfaces, and within boltAir.w metres it grows no stronger: men by a bolt are lit, never bleached.
        float atten = window * window / (dist2 + max(boltAir.w * boltAir.w, 0.01)) * boltAir.z;
        float pnl = max(dot(n, pl), 0.0) * 0.85 + 0.15 * float(s.translucency > 0.0);
        vec3 ph = normalize(pl + v);
        vec3 pf = fresnelSchlick(f0, max(dot(v, ph), 0.0));
        vec3 ps = distributionGgx(max(dot(n, ph), 0.0), a) * visibilitySmith(nv, max(pnl, 1e-3), a) * pf * PI;
        vec3 adds = (diffuseColour * (1.0 - pf) + ps) * pnl * l.colour.rgb * atten;
        colour += adds;
#ifdef RT
        rtLightNote(adds, d + p, 0.15, noise); // d + p is the nearest point of the bolt
#endif
    }
#ifdef RT
    colour -= rtLightsBack(p, s.geometricNormal);
#endif
    return hazed(colour, p);
}

#ifdef STAGE_FRAGMENT
vec3 shade(Surface s, vec3 worldPos)
{
    float ao = texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r;
    return shadeWithAo(s, worldPos, ao, lightingNoise(gl_FragCoord.xy));
}
#endif

#endif
