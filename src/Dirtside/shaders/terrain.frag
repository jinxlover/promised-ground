#version 450

// Ground materials for both the terrain mesh (kind 0) and the trench mesh (kind 1 floor, kind 2 wall).
// Snow at two scales with large-scale variation (no visible repeat at the wide view), a broken mud lip along the
// trench, dirt rows on the ploughed furrows, wheel ruts, thrown earth round craters, a little sparkle; inside the
// trench wet mud underfoot and plank revetment walls. Lit by lighting.glsl (sun, cascaded soft shadows, sky and
// snow bounce, SSAO).

#include "lighting.glsl"
#include "ground_marks.glsl"

layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 trench; // x floor half width, y top half width, z depth
} pc;

// Texture sets (TerrainPass.MaterialSets order), three maps each: albedo, normal (OpenGL), AO/rough/metal.
layout(set = 1, binding = 0) uniform sampler2D textures[15];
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

struct Material
{
    vec3 albedo;  // linear
    vec3 normal;  // tangent space: x along T, y along B, z along N
    float ao;
    float rough;
};

Material fetchSet(int set, vec2 coord)
{
    Material s;
    s.albedo = texture(textures[set * 3 + 0], coord).rgb;
    s.normal = texture(textures[set * 3 + 1], coord).xyz * 2.0 - 1.0;
    vec3 arm = texture(textures[set * 3 + 2], coord).rgb;
    s.ao = arm.r;
    s.rough = arm.g;
    return s;
}

// Samples with the texture coordinates rotated by angle a; turns the normal back into the unrotated frame.
Material fetchRotated(int set, vec2 coord, float a)
{
    float c = cos(a), s = sin(a);
    Material r = fetchSet(set, mat2(c, s, -s, c) * coord);
    r.normal.xy = mat2(c, -s, s, c) * r.normal.xy;
    return r;
}

Material mixSurface(Material a, Material b, float t)
{
    Material r;
    r.albedo = mix(a.albedo, b.albedo, t);
    r.normal = mix(a.normal, b.normal, t);
    r.ao = mix(a.ao, b.ao, t);
    r.rough = mix(a.rough, b.rough, t);
    return r;
}

// Same texture sampled twice, at different scale and angle, blended by low-frequency noise: hides the repeat.
Material fetchTwoScale(int set, vec2 p, float tileA, float tileB, float blend)
{
    Material a = fetchSet(set, p / tileA);
    Material b = fetchRotated(set, p / tileB + vec2(0.37, 0.71), 0.9);
    return mixSurface(a, b, blend);
}

vec3 desaturate(vec3 c, float amount)
{
    float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
    return mix(c, vec3(l), amount);
}

// ---------------------------------------------------------------- ground (kind 0)

Material groundSurface(vec2 p, vec4 marks, out float snowAmount, out float wet)
{
    float floorHalf = pc.trench.x;
    float topHalf = pc.trench.y;
    float d = cutDistance.x;

    float large = fbm(p / 23.0);
    float medium = fbm(p / 5.3 + 4.0);
    float fine = valueNoise(p * 3.1);

    // Fresh snow: bright, slightly blue, gently varying in tone over tens of metres.
    Material snow = fetchTwoScale(SET_SNOW, p, TILE_SNOW, TILE_SNOW_LARGE, smoothstep(0.3, 0.7, medium));
    snow.albedo = desaturate(snow.albedo, 0.4) * 2.25 * vec3(0.97, 0.985, 1.03);
    // Lift the texture's dark twig marks (they would repeat as a pattern at the wide view); keep the grain.
    snow.albedo = max(snow.albedo, vec3(0.8, 0.82, 0.86));
    snow.albedo = mix(vec3(0.86, 0.88, 0.92), snow.albedo, 0.6);
    snow.albedo *= 0.94 + 0.08 * large;
    // The texture's dents repeat as a diagonal pattern under the low sun when strong; keep them soft.
    snow.normal.xy *= 0.4;
    // Wind-shaped undulation over ~10 m: under the low sun it gives the field soft light and shade.
    vec2 e = vec2(0.6, 0.0);
    float h0 = fbm(p / 11.0 + 31.0);
    vec2 slope = vec2(fbm((p + e.xy) / 11.0 + 31.0) - h0, fbm((p + e.yx) / 11.0 + 31.0) - h0) / e.x * 1.2;
    snow.normal.xy += vec2(-slope.x, slope.y);

    // Thin snow with soil showing through (ruts, spoil, crater rings).
    Material thin = fetchSet(SET_SNOWSOIL, p / TILE_SNOWSOIL);
    thin.albedo = desaturate(thin.albedo, 0.35) * vec3(1.05, 1.0, 0.95) * 1.25;

    Material mud = fetchSet(SET_MUD, p / TILE_MUD);
    mud.albedo *= vec3(1.0, 0.95, 0.9) * 0.9;

    // Frozen earth clods: the leafy soil texture with the green taken out.
    Material dirt = fetchRotated(SET_DIRT, p / TILE_DIRT, 0.4);
    dirt.albedo = desaturate(dirt.albedo, 0.75) * vec3(0.95, 0.82, 0.68) * 0.75;

    Material s = snow;
    snowAmount = 1.0;
    wet = 0.0;

    // Large soft patches where the snow is a little thinner (keeps the field from looking like a sheet).
    float thinPatch = smoothstep(0.62, 0.8, large * 0.6 + medium * 0.4) * 0.35;
    s = mixSurface(s, thin, thinPatch * (1.0 - masks.a));

    // Wheel ruts: packed snow with soil, a darker core; footprints and new ruts (marks.y) trodden the same way, their
    // edges catching the low sun.
    float rut = max(masks.g, marks.y);
    if (marks.y > 0.01)
    {
        vec2 e2 = vec2(MARKS_MASK_STEP, 0.0);
        vec2 grad = vec2(groundMarksAt(p + e2.xy).y - groundMarksAt(p - e2.xy).y,
                         groundMarksAt(p + e2.yx).y - groundMarksAt(p - e2.yx).y) / (2.0 * MARKS_MASK_STEP);
        // Trodden 4 cm down: the print's walls tilt the normal (x along +X, y along -Z).
        s.normal.xy += vec2(grad.x, -grad.y) * 0.06;
    }
    s = mixSurface(s, thin, smoothstep(0.05, 0.6, rut) * 0.8);
    s = mixSurface(s, mud, smoothstep(0.75, 1.0, rut) * smoothstep(0.35, 0.75, fine) * 0.55);
    // Trodden snow is packed and greyer than the loose snow round it.
    s.albedo *= mix(1.0, 0.66, smoothstep(0.1, 0.7, marks.y));

    // Ploughed field: dirt along the ridge tops, broken into dashes, about FURROW_SPACING apart.
    if (masks.a > 0.01)
    {
        float across = dot(p, FURROW_ACROSS) / FURROW_SPACING;
        float along = dot(p, FURROW_ALONG);
        float row = floor(across + 0.5);
        float toRidge = abs(fract(across + 0.5) - 0.5);
        // Rows wander gently (a hand-driven plough), over a few metres and a little within each metre.
        float wobble = (valueNoise(vec2(along * 0.35, row * 3.7)) - 0.5) * 0.32
                     + (valueNoise(vec2(along * 2.3, row * 1.9 + 5.0)) - 0.5) * 0.08;
        // Row width varies along the row and from row to row.
        float width = mix(0.16, 0.34, valueNoise(vec2(along * 0.6, row * 2.9 + 11.0))) * mix(0.8, 1.2, hash12(vec2(row, 3.0)));
        // Ragged edges: the row is a chain of soft soil clumps about 0.3 m long, not a ruled line.
        float clumpy = fbm(vec2(along * 2.4, row * 7.1)) * 0.6 + fbm(p * 3.1) * 0.4;
        float line = 1.0 - smoothstep(width * 0.1, width * mix(0.7, 1.2, clumpy), abs(toRidge + wobble));
        // Not a pen line: stubble and frozen clods poking through the snow along the ridge, as fine speckle, with
        // gaps where snow drifted over the row.
        // Soft, organic breaks (fbm, wide ramps): up close the rows must not show stencil-like hard shapes.
        float speckle = smoothstep(0.2, 0.6, clumpy) * (0.7 + 0.3 * fbm(p * 11.0 + row * 7.3));
        float drift = mix(0.35, 1.0, smoothstep(0.15, 0.4, valueNoise(vec2(along * 0.45, row * 5.1))));
        float rowTone = mix(0.6, 1.0, hash12(vec2(row, 17.0)));
        // A fainter second line in the trough between ridges: the field reads as dense fine rows.
        float trough = 1.0 - smoothstep(width * 0.2, width * 0.6, abs(abs(toRidge + wobble) - 0.5));
        float furrow = masks.a * max(line, trough * 0.2) * speckle * drift * rowTone;
        // Soft grey-blue soil and stubble, not black: lower contrast against the snow than a pen line.
        Material clod = mixSurface(dirt, thin, 0.4);
        clod.albedo *= vec3(0.56, 0.62, 0.74);
        s = mixSurface(s, clod, min(furrow * 1.1, 1.0));
        snowAmount -= furrow * 0.85;
        // Softer grey between rows where the plough turned soil under thin snow.
        s = mixSurface(s, thin, masks.a * (1.0 - smoothstep(0.1, 0.3, abs(toRidge + wobble))) * 0.2);
        // Trampled, dirtier patches across the field (feet and wheels), metres across.
        float trample = smoothstep(0.58, 0.75, fbm(p / 6.5 + 9.0)) * masks.a;
        s = mixSurface(s, thin, trample * 0.45);
        s = mixSurface(s, dirt, trample * smoothstep(0.55, 0.75, valueNoise(p * 2.6)) * 0.3);
        snowAmount -= trample * 0.4;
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
    Material lipEarth = mixSurface(dirt, mud, 0.5);
    s = mixSurface(s, lipEarth, lip);
    wet = max(wet, lip * 0.35);
    snowAmount -= lip + trodden * 0.5;

    // Craters: scorched wet earth in the bowl, then a ragged ring of thrown clods in the snow.
    // Not a clean donut: a brown splat of thrown earth with a ragged, warped edge and loose clumps beyond it, a
    // brown bowl with darker scorched patches (screenshot 3's craters).
    float crater = max(masks.b, marks.x);
    if (crater > 0.001)
    {
        float warp = (fbm(p * 0.9 + 21.0) - 0.5) * 0.55 + (valueNoise(p * 3.7) - 0.5) * 0.3;
        float splatMask = crater + warp * smoothstep(0.02, 0.25, crater);
        float splat = smoothstep(0.2, 0.28, splatMask);
        float clods = smoothstep(0.62, 0.78, valueNoise(p * 5.5) + crater * 0.5) * smoothstep(0.08, 0.3, crater) * (1.0 - splat);
        float bowl = smoothstep(0.72, 0.95, crater + (fine - 0.5) * 0.2);
        Material earth = mixSurface(dirt, mud, 0.55 + 0.35 * valueNoise(p * 2.1));
        earth.albedo = mix(vec3(dot(earth.albedo, vec3(0.333))), earth.albedo, 1.6) * vec3(1.25, 1.0, 0.72) * 1.15;
        s = mixSurface(s, thin, smoothstep(0.1, 0.2, splatMask) * 0.5);
        s = mixSurface(s, earth, max(splat, clods) * 0.95);
        float scorch = smoothstep(0.45, 0.7, fbm(p * 1.8 + 5.0)) * smoothstep(0.5, 0.85, crater);
        s.albedo *= mix(1.0, 0.6, scorch) * mix(1.0, 0.85, bowl);
        wet = max(wet, bowl * 0.4);
        snowAmount -= splat + clods + bowl;
    }

    // Snow melted round a burning wreck: slush at the edge, bare wet earth inside.
    float melt = marks.w;
    if (melt > 0.002)
    {
        float ragged = melt + (fbm(p * 1.3 + 40.0) - 0.5) * 0.35;
        // Mostly wet, thinned snow; a little bare wet earth only where it melted most.
        float bare = smoothstep(0.55, 0.85, ragged) * 0.55;
        float slush = smoothstep(0.05, 0.6, ragged) * (1.0 - bare);
        Material wetEarth = mixSurface(mud, dirt, 0.35);
        wetEarth.albedo *= 0.75;
        s = mixSurface(s, thin, slush * 0.6);
        s.albedo *= mix(1.0, 0.72, slush); // wet snow is greyer
        s = mixSurface(s, wetEarth, bare);
        wet = max(wet, max(bare * 0.7, slush * 0.45));
        snowAmount -= bare + slush * 0.35;
    }

    // Soot: solid where the ground burnt (a surface burst's bowl, under a wreck), specks of fragments and debris at
    // low values (an airburst's peppered snow, round craters and the wreck).
    float soot = marks.z;
    if (soot > 0.004)
    {
        // Specks about 6 cm across, sparse: a grey peppering at the game camera, single dark bits up close.
        vec2 q = mat2(0.8, 0.6, -0.6, 0.8) * p * 9.0;
        vec2 cell = floor(q);
        vec2 f = fract(q) - 0.25 - 0.5 * hash22(cell);
        float speck = step(1.0 - min(0.6, soot * 1.2), hash12(cell + 13.0))
            * (1.0 - smoothstep(0.16, 0.24, length(f) * mix(0.8, 1.5, hash12(cell + 7.0))));
        float solid = smoothstep(0.42, 0.85, soot + (fbm(p * 1.8 + 5.0) - 0.5) * 0.3);
        float dark = max(solid * 0.85, speck * 0.75);
        s.albedo = mix(s.albedo, s.albedo * vec3(0.2, 0.18, 0.16), dark);
        snowAmount -= dark;
    }
    snowAmount = clamp(snowAmount, 0.0, 1.0);

    return s;
}

// ---------------------------------------------------------------- trench (kinds 1 and 2)

// Terrain.TrenchCut: depth below the ground at a distance from a trench centreline (negative inside).
float trenchCut(float d)
{
    float floorHalf = pc.trench.x;
    float topHalf = pc.trench.y;
    float depth = pc.trench.z;
    if (d >= topHalf)
        return 0.0;
    return -depth * (1.0 - clamp((d - floorHalf) / (topHalf - floorHalf), 0.0, 1.0));
}

bool cutVisible()
{
    // Mirrors TrenchMesh.IsVisible (LipSlack, HideMargin in metres of depth): hide this Material outside its own
    // cut, and where another cut is deeper.
    float topHalf = pc.trench.y;
    if (cutDistance.x > topHalf + 0.005)
        return false;
    float margin = cutDistance.x <= pc.trench.x ? 0.02 : 0.002;
    return trenchCut(cutDistance.y) >= trenchCut(cutDistance.x) - margin;
}

Material floorSurface(vec2 p, out float wet)
{
    float floorHalf = pc.trench.x;
    Material mud = fetchRotated(SET_MUD, p / TILE_MUD, 1.3);
    mud.albedo *= 0.85;
    // Standing water in the low spots: darker, smooth and glossy.
    float puddle = smoothstep(0.58, 0.68, fbm(p * 0.9 + 3.0));
    mud.albedo *= mix(1.0, 0.55, puddle);
    mud.normal = mix(mud.normal, vec3(0.0, 0.0, 1.0), puddle * 0.85);
    mud.rough = mix(mud.rough, 0.08, puddle);
    // Trodden snow and soil pushed against the wall foot.
    float edgeSnow = smoothstep(floorHalf * 0.55, floorHalf, cutDistance.x) * smoothstep(0.55, 0.8, valueNoise(p * 4.0));
    Material thin = fetchSet(SET_SNOWSOIL, p / TILE_SNOWSOIL);
    thin.albedo = desaturate(thin.albedo, 0.4) * 0.7;
    mud = mixSurface(mud, thin, edgeSnow * 0.6);
    wet = mix(0.7, 1.0, puddle) * (1.0 - edgeSnow * 0.5);
    return mud;
}

Material wallSurface(vec2 wallUv, vec2 p, out float wet)
{
    float depth = pc.trench.z;
    float v = wallUv.y; // metres down from the lip

    Material plank = fetchSet(SET_PLANK, wallUv / TILE_PLANK);
    plank.albedo = desaturate(plank.albedo, 0.2) * vec3(1.0, 0.92, 0.8) * 1.5;

    Material earth = fetchRotated(SET_MUD, wallUv / TILE_MUD, 0.2);
    earth.albedo *= 0.8;

    // Bare earth above the boards, mud splashed up from the floor, the boards wetter toward the bottom.
    float n = fbm(vec2(wallUv.x * 1.3, v * 2.0));
    float topEarth = 1.0 - smoothstep(0.12, 0.24, v + (n - 0.5) * 0.18);
    float splash = smoothstep(depth - 0.55, depth - 0.1, v + (n - 0.5) * 0.35);
    Material s = mixSurface(plank, earth, max(topEarth, splash * 0.85));
    s.albedo *= mix(1.0, 0.65, smoothstep(0.2, depth, v));
    wet = smoothstep(depth * 0.4, depth, v) * 0.6;
    return s;
}

// ---------------------------------------------------------------- shading

void main()
{
    float floorHalf = pc.trench.x;
    float topHalf = pc.trench.y;
    float depth = pc.trench.z;
    vec2 p = worldPosition.xz;

    // Derivatives first, while every pixel of the 2x2 quad is still running. Pixels that are cut away are
    // discarded only at the end, so texture filtering next to the cut stays correct.
    vec2 footprint = fwidth(p);

    Material s;
    float snowAmount = 0.0;
    float wet = 0.0;
    float skyVisibility = 1.0;
    bool visible;

    if (kind < 0.5)
    {
        // The trench is drawn by its own mesh; the ground overlaps the wall top by 1.5 cm so no gap shows.
        visible = cutDistance.x >= topHalf - 0.015;
        s = groundSurface(p, groundMarksAt(p), snowAmount, wet);
    }
    else
    {
        visible = cutVisible();
        if (kind < 1.5)
        {
            s = floorSurface(p, wet);
            // Close to the walls less sky reaches the floor.
            skyVisibility = mix(0.42, 0.62, smoothstep(floorHalf, 0.0, cutDistance.x));
        }
        else
        {
            s = wallSurface(uv, p, wet);
            skyVisibility = mix(1.0, 0.32, pow(clamp(uv.y / depth, 0.0, 1.0), 0.75));
        }
    }

    // Tangent frame from the vertex; the texture normal bends the vertex normal.
    vec3 n0 = normalize(worldNormal);
    vec3 t = normalize(tangent.xyz - n0 * dot(tangent.xyz, n0));
    vec3 b = tangent.w * cross(n0, t);
    vec3 n = normalize(t * s.normal.x + b * s.normal.y + n0 * max(s.normal.z, 0.05));

    Surface lit;
    lit.albedo = s.albedo;
    lit.normal = n;
    lit.geometricNormal = n0;
    // Wet surfaces are smoother (puddles, wet boards), so they catch the low sun and the sky.
    float gloss = wet * (1.0 - s.rough);
    lit.roughness = mix(s.rough, 0.12, gloss);
    lit.metallic = 0.0;
    // Texture cavity, plus how much sky the bottom of a narrow trench can see (SSAO adds the small-scale part).
    lit.occlusion = mix(1.0, s.ao, 0.8) * skyVisibility;
    lit.translucency = snowAmount;
    rtBias = 0.1; // RT
    vec3 colour = shade(lit, worldPosition);

    // Snow sparkle: rare tiny glints, each cell at least about two pixels so they do not shimmer at wide zoom.
    if (snowAmount > 0.05)
    {
        vec3 l = frame.sunDirection.xyz;
        vec3 v = normalize(frame.camera.xyz - worldPosition);
        float cellSize = max(0.012, max(footprint.x, footprint.y) * 2.0);
        vec2 cell = floor(p / cellSize);
        float pick = hash12(cell + 71.0);
        if (pick > 0.992)
        {
            vec2 tilt = (hash22(cell) - 0.5) * 1.2;
            vec3 facet = normalize(vec3(tilt.x, 1.0, tilt.y));
            float glint = smoothstep(0.96, 0.995, dot(reflect(-l, facet), v));
            colour += frame.sunColour.rgb * glint * snowAmount * 1.6 * max(dot(n, l), 0.0) * lightingSunShadow;
        }
    }

    if (!visible)
        discard;
    outColour = vec4(colour, 1.0);
}
