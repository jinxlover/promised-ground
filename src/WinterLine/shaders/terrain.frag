#version 450

// Ground materials for both the terrain mesh (kind 0) and the trench mesh (kind 1 floor, kind 2 wall).
// Snow at two scales with large-scale variation (no visible repeat at the wide view), a broken mud lip along the
// trench, dirt rows on the ploughed furrows, wheel ruts, thrown earth round craters, a little sparkle; inside the
// trench wet mud underfoot and plank revetment walls. Lighting is task 2's simple sun + sky; task 4 replaces it.

layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 sunDirection; // xyz toward the sun; w trench floor half width
    vec4 sunColour;    // rgb sun radiance;  w trench top half width
    vec4 skyColour;    // rgb sky fill;      w trench depth
    vec4 camera;       // xyz camera position
} pc;

// Texture sets (TerrainPass.MaterialSets order), three maps each: albedo, normal (OpenGL), AO/rough/metal.
layout(set = 0, binding = 0) uniform sampler2D textures[15];
#define SET_SNOW 0
#define SET_SNOWSOIL 1
#define SET_MUD 2
#define SET_DIRT 3
#define SET_PLANK 4

// Tile sizes in metres. Every one gives at least 256 texels per metre on the 2048 px textures
// (checked by GroundMaterialTests); smaller is sharper but repeats sooner.
#define TILE_SNOW 3.1
#define TILE_SNOW_LARGE 7.4
#define TILE_SNOWSOIL 3.6
#define TILE_MUD 2.4
#define TILE_DIRT 2.8
#define TILE_PLANK 2.0

// Must match Terrain.FurrowSpacing and the furrow direction in Terrain.cs.
#define FURROW_SPACING 0.7
const vec2 FURROW_ALONG = normalize(vec2(0.523, 0.852));
const vec2 FURROW_ACROSS = vec2(FURROW_ALONG.y, -FURROW_ALONG.x);

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec4 masks; // r trench mud/spoil, g wheel rut, b crater, a furrow strength
layout(location = 3) in vec4 tangent;
layout(location = 4) in vec2 uv;
layout(location = 5) in vec2 cutDistance; // own cut, nearest other cut
layout(location = 6) flat in float kind;

layout(location = 0) out vec4 outColour;

// ---------------------------------------------------------------- noise

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

vec2 hash22(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.xx + p3.yz) * p3.zy);
}

float valueNoise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float a = hash12(i);
    float b = hash12(i + vec2(1.0, 0.0));
    float c = hash12(i + vec2(0.0, 1.0));
    float d = hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm(vec2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    for (int i = 0; i < 4; i++)
    {
        sum += amp * valueNoise(p);
        p = mat2(1.6, 1.2, -1.2, 1.6) * p + 17.1;
        amp *= 0.5;
    }
    return sum / 0.9375;
}

// ---------------------------------------------------------------- materials

struct Surface
{
    vec3 albedo;  // linear
    vec3 normal;  // tangent space: x along T, y along B, z along N
    float ao;
    float rough;
};

Surface fetchSet(int set, vec2 coord)
{
    Surface s;
    s.albedo = texture(textures[set * 3 + 0], coord).rgb;
    s.normal = texture(textures[set * 3 + 1], coord).xyz * 2.0 - 1.0;
    vec3 arm = texture(textures[set * 3 + 2], coord).rgb;
    s.ao = arm.r;
    s.rough = arm.g;
    return s;
}

// Samples with the texture coordinates rotated by angle a; turns the normal back into the unrotated frame.
Surface fetchRotated(int set, vec2 coord, float a)
{
    float c = cos(a), s = sin(a);
    Surface r = fetchSet(set, mat2(c, s, -s, c) * coord);
    r.normal.xy = mat2(c, -s, s, c) * r.normal.xy;
    return r;
}

Surface mixSurface(Surface a, Surface b, float t)
{
    Surface r;
    r.albedo = mix(a.albedo, b.albedo, t);
    r.normal = mix(a.normal, b.normal, t);
    r.ao = mix(a.ao, b.ao, t);
    r.rough = mix(a.rough, b.rough, t);
    return r;
}

// Same texture sampled twice, at different scale and angle, blended by low-frequency noise: hides the repeat.
Surface fetchTwoScale(int set, vec2 p, float tileA, float tileB, float blend)
{
    Surface a = fetchSet(set, p / tileA);
    Surface b = fetchRotated(set, p / tileB + vec2(0.37, 0.71), 0.9);
    return mixSurface(a, b, blend);
}

vec3 desaturate(vec3 c, float amount)
{
    float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
    return mix(c, vec3(l), amount);
}

// ---------------------------------------------------------------- ground (kind 0)

Surface groundSurface(vec2 p, out float snowAmount, out float wet)
{
    float floorHalf = pc.sunDirection.w;
    float topHalf = pc.sunColour.w;
    float d = cutDistance.x;

    float large = fbm(p / 23.0);
    float medium = fbm(p / 5.3 + 4.0);
    float fine = valueNoise(p * 3.1);

    // Fresh snow: bright, slightly blue, gently varying in tone over tens of metres.
    Surface snow = fetchTwoScale(SET_SNOW, p, TILE_SNOW, TILE_SNOW_LARGE, smoothstep(0.3, 0.7, medium));
    snow.albedo = desaturate(snow.albedo, 0.4) * 2.25 * vec3(0.97, 0.985, 1.03);
    // Lift the texture's dark twig marks (they would repeat as a pattern at the wide view); keep the grain.
    snow.albedo = max(snow.albedo, vec3(0.8, 0.82, 0.86));
    snow.albedo = mix(vec3(0.86, 0.88, 0.92), snow.albedo, 0.6);
    snow.albedo *= 0.94 + 0.08 * large;
    // The texture's dents repeat as a diagonal pattern under the low sun when strong; keep them soft.
    snow.normal.xy *= 0.4;

    // Thin snow with soil showing through (ruts, spoil, crater rings).
    Surface thin = fetchSet(SET_SNOWSOIL, p / TILE_SNOWSOIL);
    thin.albedo = desaturate(thin.albedo, 0.35) * vec3(1.05, 1.0, 0.95) * 1.25;

    Surface mud = fetchSet(SET_MUD, p / TILE_MUD);
    mud.albedo *= vec3(1.0, 0.95, 0.9) * 0.9;

    // Frozen earth clods: the leafy soil texture with the green taken out.
    Surface dirt = fetchRotated(SET_DIRT, p / TILE_DIRT, 0.4);
    dirt.albedo = desaturate(dirt.albedo, 0.75) * vec3(0.95, 0.82, 0.68) * 0.75;

    Surface s = snow;
    snowAmount = 1.0;
    wet = 0.0;

    // Large soft patches where the snow is a little thinner (keeps the field from looking like a sheet).
    float thinPatch = smoothstep(0.62, 0.8, large * 0.6 + medium * 0.4) * 0.35;
    s = mixSurface(s, thin, thinPatch * (1.0 - masks.a));

    // Wheel ruts: packed snow with soil, a darker core.
    float rut = masks.g;
    s = mixSurface(s, thin, smoothstep(0.05, 0.6, rut) * 0.8);
    s = mixSurface(s, mud, smoothstep(0.75, 1.0, rut) * smoothstep(0.35, 0.75, fine) * 0.55);

    // Ploughed field: dirt along the ridge tops, broken into dashes, about FURROW_SPACING apart.
    if (masks.a > 0.01)
    {
        float across = dot(p, FURROW_ACROSS) / FURROW_SPACING;
        float along = dot(p, FURROW_ALONG);
        float row = floor(across + 0.5);
        float toRidge = abs(fract(across + 0.5) - 0.5);
        float wobble = (valueNoise(vec2(along * 1.1, row * 3.7)) - 0.5) * 0.1;
        // Line width varies along the row: thick where the plough threw up clods, thin elsewhere.
        float width = mix(0.05, 0.15, valueNoise(vec2(along * 0.8, row * 2.9 + 11.0)));
        float line = 1.0 - smoothstep(width * 0.5, width, abs(toRidge + wobble));
        // Long dark runs with short breaks, broken up into clods close up.
        float dash = smoothstep(0.22, 0.45, valueNoise(vec2(along * 0.55, row * 5.1)))
            * smoothstep(0.15, 0.5, valueNoise(p * 7.0));
        float furrow = masks.a * line * dash;
        Surface clod = dirt;
        clod.albedo *= 0.55;
        s = mixSurface(s, clod, furrow * 0.95);
        snowAmount -= furrow;
        // Softer grey between rows where the plough turned soil under thin snow.
        s = mixSurface(s, thin, masks.a * (1.0 - smoothstep(0.1, 0.25, toRidge)) * 0.25);
    }

    // Thrown spoil beside the trench: clumps of earth in the snow, thinning out.
    float spoil = masks.r * (0.55 + 0.9 * (fbm(p * 1.7) - 0.5)) + (fine - 0.5) * 0.3;
    float spoilEarth = smoothstep(0.32, 0.55, spoil);
    s = mixSurface(s, thin, smoothstep(0.15, 0.35, spoil) * 0.7);
    s = mixSurface(s, dirt, spoilEarth * 0.85);
    snowAmount -= spoilEarth;

    // The lip: broken snow and earth for the last 3 to 30 cm before the wall, ragged edge, with clumps of snow
    // hanging on; trodden grey snow just beyond it.
    float ragged = fbm(p * 2.2);
    float edge = topHalf + 0.03 + 0.27 * ragged * ragged + 0.05 * (valueNoise(p * 13.0) - 0.5);
    float lip = 1.0 - smoothstep(edge - 0.04, edge + 0.015, d);
    float clump = smoothstep(0.6, 0.72, valueNoise(p * 6.0)) * (1.0 - smoothstep(topHalf, topHalf + 0.15, d));
    lip *= 1.0 - clump * 0.95;
    float trodden = (1.0 - smoothstep(edge, edge + 0.35, d)) * (1.0 - lip);
    s = mixSurface(s, thin, trodden * 0.45);
    Surface lipEarth = mixSurface(dirt, mud, 0.5);
    s = mixSurface(s, lipEarth, lip);
    wet = max(wet, lip * 0.35);
    snowAmount -= lip + trodden * 0.5;

    // Craters: scorched wet earth in the bowl, then a ragged ring of thrown clods in the snow.
    float crater = masks.b;
    float bowl = smoothstep(0.7, 0.92, crater + (fine - 0.5) * 0.15);
    float clods = smoothstep(0.55, 0.7, crater * 0.8 + fbm(p * 2.8) * 0.55) * smoothstep(0.05, 0.3, crater);
    s = mixSurface(s, dirt, clods * 0.9);
    s = mixSurface(s, mud, bowl);
    s.albedo *= mix(1.0, 0.45, bowl * 0.8);
    wet = max(wet, bowl * 0.5);
    snowAmount = clamp(snowAmount - clods - bowl, 0.0, 1.0);

    return s;
}

// ---------------------------------------------------------------- trench (kinds 1 and 2)

// Terrain.TrenchCut: depth below the ground at a distance from a trench centreline (negative inside).
float trenchCut(float d)
{
    float floorHalf = pc.sunDirection.w;
    float topHalf = pc.sunColour.w;
    float depth = pc.skyColour.w;
    if (d >= topHalf)
        return 0.0;
    return -depth * (1.0 - clamp((d - floorHalf) / (topHalf - floorHalf), 0.0, 1.0));
}

bool cutVisible()
{
    // Mirrors TrenchMesh.IsVisible (LipSlack, HideMargin in metres of depth): hide this surface outside its own
    // cut, and where another cut is deeper.
    float topHalf = pc.sunColour.w;
    if (cutDistance.x > topHalf + 0.005)
        return false;
    float margin = cutDistance.x <= pc.sunDirection.w ? 0.02 : 0.002;
    return trenchCut(cutDistance.y) >= trenchCut(cutDistance.x) - margin;
}

Surface floorSurface(vec2 p, out float wet)
{
    float floorHalf = pc.sunDirection.w;
    Surface mud = fetchRotated(SET_MUD, p / TILE_MUD, 1.3);
    mud.albedo *= 0.62;
    // Standing water in the low spots: darker, smooth and glossy.
    float puddle = smoothstep(0.58, 0.68, fbm(p * 0.9 + 3.0));
    mud.albedo *= mix(1.0, 0.55, puddle);
    mud.normal = mix(mud.normal, vec3(0.0, 0.0, 1.0), puddle * 0.85);
    mud.rough = mix(mud.rough, 0.08, puddle);
    // Trodden snow and soil pushed against the wall foot.
    float edgeSnow = smoothstep(floorHalf * 0.55, floorHalf, cutDistance.x) * smoothstep(0.55, 0.8, valueNoise(p * 4.0));
    Surface thin = fetchSet(SET_SNOWSOIL, p / TILE_SNOWSOIL);
    thin.albedo = desaturate(thin.albedo, 0.4) * 0.7;
    mud = mixSurface(mud, thin, edgeSnow * 0.6);
    wet = mix(0.7, 1.0, puddle) * (1.0 - edgeSnow * 0.5);
    return mud;
}

Surface wallSurface(vec2 wallUv, vec2 p, out float wet)
{
    float depth = pc.skyColour.w;
    float v = wallUv.y; // metres down from the lip

    Surface plank = fetchSet(SET_PLANK, wallUv / TILE_PLANK);
    plank.albedo = desaturate(plank.albedo, 0.25) * vec3(1.0, 0.95, 0.88) * 1.35;

    Surface earth = fetchRotated(SET_MUD, wallUv / TILE_MUD, 0.2);
    earth.albedo *= 0.8;

    // Bare earth above the boards, mud splashed up from the floor, the boards wetter toward the bottom.
    float n = fbm(vec2(wallUv.x * 1.3, v * 2.0));
    float topEarth = 1.0 - smoothstep(0.12, 0.24, v + (n - 0.5) * 0.18);
    float splash = smoothstep(depth - 0.55, depth - 0.1, v + (n - 0.5) * 0.35);
    Surface s = mixSurface(plank, earth, max(topEarth, splash * 0.85));
    s.albedo *= mix(1.0, 0.45, smoothstep(0.2, depth, v));
    wet = smoothstep(depth * 0.4, depth, v) * 0.6;
    return s;
}

// ---------------------------------------------------------------- shading

void main()
{
    float floorHalf = pc.sunDirection.w;
    float topHalf = pc.sunColour.w;
    float depth = pc.skyColour.w;
    vec2 p = worldPosition.xz;

    // Derivatives first, while every pixel of the 2x2 quad is still running. Pixels that are cut away are
    // discarded only at the end, so texture filtering next to the cut stays correct.
    vec2 footprint = fwidth(p);

    Surface s;
    float snowAmount = 0.0;
    float wet = 0.0;
    float skyVisibility = 1.0;
    bool visible;

    if (kind < 0.5)
    {
        // The trench is drawn by its own mesh; the ground overlaps the wall top by 1.5 cm so no gap shows.
        visible = cutDistance.x >= topHalf - 0.015;
        s = groundSurface(p, snowAmount, wet);
    }
    else
    {
        visible = cutVisible();
        if (kind < 1.5)
        {
            s = floorSurface(p, wet);
            // Close to the walls less sky reaches the floor.
            skyVisibility = mix(0.32, 0.5, smoothstep(floorHalf, 0.0, cutDistance.x));
        }
        else
        {
            s = wallSurface(uv, p, wet);
            skyVisibility = mix(0.85, 0.4, clamp(uv.y / depth, 0.0, 1.0));
        }
    }

    // Tangent frame from the vertex; the texture normal bends the vertex normal.
    vec3 n0 = normalize(worldNormal);
    vec3 t = normalize(tangent.xyz - n0 * dot(tangent.xyz, n0));
    vec3 b = tangent.w * cross(n0, t);
    vec3 n = normalize(t * s.normal.x + b * s.normal.y + n0 * max(s.normal.z, 0.05));

    vec3 l = normalize(pc.sunDirection.xyz);
    vec3 v = normalize(pc.camera.xyz - worldPosition);
    vec3 h = normalize(l + v);

    float sun = max(dot(n, l), 0.0);
    // The trench walls shade their own floor from a low sun; a soft stand-in until task 4's shadows.
    if (kind > 0.5)
        sun *= mix(0.35, 1.0, skyVisibility);
    float sky = (0.55 + 0.45 * n.y) * skyVisibility;
    vec3 light = pc.sunColour.rgb * sun + pc.skyColour.rgb * sky;

    vec3 colour = s.albedo * light * mix(1.0, s.ao, 0.8);

    // Wet surfaces: a tight sun glint and a little sky reflection.
    float gloss = wet * (1.0 - s.rough);
    float spec = pow(max(dot(n, h), 0.0), mix(16.0, 180.0, gloss)) * gloss;
    colour += pc.sunColour.rgb * spec * 0.25 * step(0.0, dot(n0, l));
    colour += pc.skyColour.rgb * gloss * 0.08 * pow(1.0 - max(dot(n, v), 0.0), 3.0);

    // Snow sparkle: rare tiny glints, each cell at least about two pixels so they do not shimmer at wide zoom.
    if (snowAmount > 0.05)
    {
        float cellSize = max(0.012, max(footprint.x, footprint.y) * 2.0);
        vec2 cell = floor(p / cellSize);
        float pick = hash12(cell + 71.0);
        if (pick > 0.992)
        {
            vec2 tilt = (hash22(cell) - 0.5) * 1.2;
            vec3 facet = normalize(vec3(tilt.x, 1.0, tilt.y));
            float glint = smoothstep(0.96, 0.995, dot(reflect(-l, facet), v));
            colour += pc.sunColour.rgb * glint * snowAmount * 1.6 * sun;
        }
    }

    if (!visible)
        discard;
    outColour = vec4(colour, 1.0);
}
