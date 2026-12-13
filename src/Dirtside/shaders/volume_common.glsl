// Shared by volume_light.comp and volume.comp (include after lighting.glsl). Set 1 is VolumePass's set.
#ifndef VOLUME_COMMON_GLSL
#define VOLUME_COMMON_GLSL

// Mirrors VolumePass.VolumeGpu (std140).
struct Volume
{
    mat4 worldToUnit;
    vec4 frames;  // x frame A, y frame B, z blend, w fade (1 .. 0 over the last fifth of life)
    vec4 asset;   // x asset slot + 16 * (stacks of frames beside each other - 1) + 4096 * mips finer than these the files are, y frames in a stack, z voxels per frame along Z, w density max
    vec4 params;  // x temperature max (K), y age (s of sequence), z seed, w scale
    vec4 box;     // xyz world box size (scaled), w world voxel size (m)
    vec4 look;    // x kind (0 blast, 1 white smoke), y life share (0..1), z glow flicker, w 1/scale
    vec4 tint;    // rgb albedo multiplier (surface, soot), w glow multiplier (muffled or bright flash)
    vec4 lo;      // xyz unit-box corner round all there is, w seconds the detail noise has moved
    vec4 hi;      // xyz the other corner, w step multiplier
};

layout(set = 1, binding = 0) uniform VolumeTable { Volume v[MAX_VOLUMES]; } vols;
layout(set = 1, binding = 1) uniform sampler3D asset0;
layout(set = 1, binding = 2) uniform sampler3D asset1;
layout(set = 1, binding = 3) uniform sampler3D asset2;
layout(set = 1, binding = 4) uniform sampler3D asset3;
layout(set = 1, binding = 12) uniform sampler3D asset4;
layout(set = 1, binding = 13) uniform sampler3D asset5;
layout(set = 1, binding = 14) uniform sampler3D asset6;
layout(set = 1, binding = 15) uniform sampler3D asset7;
layout(set = 1, binding = 16) uniform sampler3D asset8;
layout(set = 1, binding = 17) uniform sampler3D asset9;
layout(set = 1, binding = 18) uniform sampler3D asset10;
layout(set = 1, binding = 19) uniform sampler3D asset11;
layout(set = 1, binding = 20) uniform sampler3D asset12;
layout(set = 1, binding = 21) uniform sampler3D asset13;
layout(set = 1, binding = 22) uniform sampler3D asset14;
layout(set = 1, binding = 23) uniform sampler3D asset15;
layout(set = 1, binding = 5) uniform sampler3D detailNoise;

// Extinction per metre of fully dense material (density 1 = the opaque inside of a lump).
#define VOL_EXTINCTION 7.0

vec2 assetFetch(int slot, vec3 c, float lod)
{
    if (slot == 0) return textureLod(asset0, c, lod).rg;
    if (slot == 1) return textureLod(asset1, c, lod).rg;
    if (slot == 2) return textureLod(asset2, c, lod).rg;
    if (slot == 3) return textureLod(asset3, c, lod).rg;
    if (slot == 4) return textureLod(asset4, c, lod).rg;
    if (slot == 5) return textureLod(asset5, c, lod).rg;
    if (slot == 6) return textureLod(asset6, c, lod).rg;
    if (slot == 7) return textureLod(asset7, c, lod).rg;
    if (slot == 8) return textureLod(asset8, c, lod).rg;
    if (slot == 9) return textureLod(asset9, c, lod).rg;
    if (slot == 10) return textureLod(asset10, c, lod).rg;
    if (slot == 11) return textureLod(asset11, c, lod).rg;
    if (slot == 12) return textureLod(asset12, c, lod).rg;
    if (slot == 13) return textureLod(asset13, c, lod).rg;
    if (slot == 14) return textureLod(asset14, c, lod).rg;
    return textureLod(asset15, c, lod).rg;
}

#ifdef PICK_ONE_FRAME
float framePick = -1.0;
#endif

// Where in the image a point of a frame is. One stack of frames along Z; cards with short 3D images have several beside each other.
vec3 framePlace(int i, int stacks, vec3 u, float frame, float z, float lod)
{
    float high = vols.v[i].asset.y;
    if (stacks == 1)
        return vec3(u.xy, (frame + z) / high);
    float stack = floor((frame + 0.5) / high);
    float h = 0.5 * exp2(ceil(lod)) * vols.v[i].box.w / vols.v[i].box.x; // half a texel at this mip: filtering never reaches the next stack
    return vec3((stack + clamp(u.x, h, 1.0 - h)) / float(stacks), u.y, (frame - stack * high + z) / high);
}

// (density in material units, temperature in K) at unit box point u, blended between the two frames, at a mip.
vec2 volumeRaw(int i, vec3 u, float lod)
{
    int packed_ = int(vols.v[i].asset.x);
    int slot = packed_ & 15, stacks = (packed_ >> 4 & 255) + 1;
    lod = max(lod - float(packed_ >> 12), 0.0); // small volumes: their finest is the files' next mip
    float dimZ = vols.v[i].asset.z;
    float h = 0.5 * exp2(ceil(lod)) / dimZ; // half a texel at this mip, so filtering never reaches the next frame
    float z = clamp(u.z, h, 1.0 - h);
#ifdef PICK_ONE_FRAME
    // The march takes one of the two frames at each step, at random in proportion: half the reads, and the steps of a ray
    // and TAA mix them.
    if (framePick >= 0.0)
    {
        vec2 one = assetFetch(slot, framePlace(i, stacks, u, framePick < vols.v[i].frames.z ? vols.v[i].frames.y : vols.v[i].frames.x, z, lod), lod);
        return vec2(one.x * vols.v[i].asset.w, one.y * vols.v[i].params.x);
    }
#endif
    vec2 a = assetFetch(slot, framePlace(i, stacks, u, vols.v[i].frames.x, z, lod), lod);
    vec2 b = assetFetch(slot, framePlace(i, stacks, u, vols.v[i].frames.y, z, lod), lod);
    vec2 r = mix(a, b, vols.v[i].frames.z);
    return vec2(r.x * vols.v[i].asset.w, r.y * vols.v[i].params.x);
}

// The rounded outline every cloud is kept inside (volumeEdgeFade): its middle and half sides in the unit box, where it has faded to nothing (in those half
// sides), and how far the noise moves it in and out in all.
const vec3 VOL_MIDDLE = vec3(0.5, 0.3, 0.5), VOL_ROUND = vec3(0.5, 0.75, 0.5);
#define VOL_FADED 0.86
float volumeSway(int i) { return abs(vols.v[i].look.x - 0.25) < 0.01 ? 0.42 : 0.24; } // bursts: deeper bays and capes, so nothing shows of the box

// Fades density to 0 well inside the box so no box face can show. The baked blast is dense to ~2-2.6 m from its sides
// with flat walls there (top projection of frame 52), and any fade measured from the faces (planes) leaves a straight
// silhouette: a ray running along a face picks up the furthest reach of the fade wherever it passes. So the fade is
// measured inside an ellipsoid filling the box instead - every silhouette of an ellipsoid is an ellipse, never a
// line - pushed in and out by lumpy noise (fixed in the box, different per copy) so the outline is lumpy, plus a thin
// safety fade at the faces. volume_light.comp uses the same function, so the ground shadow follows the same outline.
// fine = false skips the small noise octave (the light grid, 0.35 m cells, cannot hold it anyway).
float volumeEdgeFade(int i, vec3 u, bool fine)
{
    // v0.3.11 (card): what needs no noise first. The noise only moves the outline in and out by half of 'sway' (0.3 of it without the small octave, whose
    // place is then a flat 0.5), so well inside it the fade is 1 and well outside 0 whatever the noise says: the same answer without its one or two reads.
    vec3 face = smoothstep(vec3(0.0), vec3(0.03), min(u, 1.0 - u));
    float walls = face.x * face.z * smoothstep(0.0, 0.03, 1.0 - u.y) * smoothstep(0.0, 0.012, u.y);
    if (walls <= 0.0)
        return 0.0;
    // Ellipsoid centred 30% up, reaching the side faces' centres and 105% of the box height above its centre.
    float len = length((u - VOL_MIDDLE) / VOL_ROUND), sway = volumeSway(i), most = sway * (fine ? 0.5 : 0.3);
    if (len - most >= VOL_FADED)
        return 0.0;
    if (len + most <= 0.56)
        return walls;
    vec3 box = vols.v[i].box.xyz / vols.v[i].params.w; // unscaled metres
    vec3 seedOff = vec3(fract(vols.v[i].params.z * 0.0731), fract(vols.v[i].params.z * 0.1913), fract(vols.v[i].params.z * 0.0457)) * 23.0;
    float big = textureLod(detailNoise, u * box / 8.0 + seedOff, 0.0).r;
    float small = fine ? textureLod(detailNoise, u * box / 3.5 + seedOff.zxy, 0.0).g : 0.5;
    float lumpy = big * 0.6 + small * 0.4;
    return walls * (1.0 - smoothstep(0.56, VOL_FADED, len + sway * (0.5 - lumpy)));
}

// Kind 0.25 live bursts, 0.28 fires and black smoke, 0.22 white smoke that goes on.
bool volumeCarved(int i) { return abs(vols.v[i].look.x - 0.25) < 0.05; }
// Kind 0.28: fires and columns that go on.
bool volumeLasting(int i) { return abs(vols.v[i].look.x - 0.28) < 0.01; }

// Fade-out: edges eat in and the rest thins, reaching nothing at fade 0.
float volumeFadeDensity(float d, float fade)
{
    float e = 0.55 * (1.0 - fade);
    return clamp((d - e) / max(1.0 - e, 1e-3), 0.0, 1.0) * fade;
}

// The density the march draws AND the light pass shadows with (material units, 0..1), so smoke that is never drawn
// casts no shadow: raw density d, the edge fade, and the detail noise (0..1; the light pass passes 0.5, about its
// mean, since its 0.35 m cells cannot hold the noise). Edge fade both scales the density and raises the erosion
// threshold, so toward the edge lumps are eaten through the noise rather than thinned into a soft wall. Then a
// softer falloff and the fade-out.
float volumeShapeDensity(int i, float d, float edge, float detail, float up)
{
    float age = vols.v[i].params.y;
    if (volumeCarved(i))
    {
        // Live bursts: billows are carved out of a softened density, so the lumps the voxels hold (half a metre at best) get
        // crisp cauliflower skins and creases at every size. With age the skin softens and the creases open into wisps.
        float old = smoothstep(0.7, 2.8, age);
        float cut = mix(1.25, 1.75, old) * (1.0 - detail) + 0.5 * (1.0 - edge);
        d *= edge;
        if (volumeLasting(i))
            cut = cut * mix(0.15, 1.0, smoothstep(0.04, 0.25, up)) + 0.7 * smoothstep(0.3, 1.0, up); // whole flames at its foot, torn to wisps as it climbs
        return volumeFadeDensity(clamp((d - cut) / mix(0.14, 0.6, old), 0.0, 1.0), vols.v[i].frames.w);
    }
    bool blast = vols.v[i].look.x < 0.5;
    // White smoke is eaten deeper by the noise than before (it read as smooth cotton-wool spheres).
    float erode = (blast ? 0.5 : 0.56) + (blast ? 0.4 : 0.22) * smoothstep(1.0, 3.2, age);
    float x = min(erode * (1.0 - detail) + 0.6 * (1.0 - edge), 0.95);
    float dn = clamp((d * edge - x) / max(1.0 - x, 0.05), 0.0, 1.0);
    dn = pow(dn, 1.35);
    // White smoke: the noise also thins the inside, so it is never a solid ball (wisps and see-through gaps).
    if (!blast)
        dn *= mix(0.25, 1.0, smoothstep(0.25, 0.75, detail));
    return volumeFadeDensity(dn, vols.v[i].frames.w);
}

// Glow of a temperature: 0 below 900 K, 1 from 3100 K (VolumeAsset.Glow matches).
float volumeGlow(float kelvin)
{
    // The baked fire peaks near 3100 K, so that is treated as white-hot.
    return kelvin <= 0.0 ? 0.0 : pow(clamp((kelvin - 900.0) / 2200.0, 0.0, 1.0), 1.4);
}

// Where in the tiling detail noise a point is: rising with the cloud, another place for every copy.
vec3 volumeNoisePoint(int i, vec3 u)
{
    Volume V = vols.v[i];
    vec3 seedOff = vec3(fract(V.params.z * 0.1031), fract(V.params.z * 0.1301), fract(V.params.z * 0.0973)) * 17.0;
    float kind = V.look.x;
    // White smoke takes finer noise (wisps a metre or two across); live bursts coarser, for big lumps with small ones on them.
    return (u * V.box.xyz / V.params.w - vec3(0.0, V.lo.w * (kind < 0.5 ? 0.9 : 0.5), 0.0)) / (volumeCarved(i) ? 0.29 * V.box.y / V.params.w : kind < 0.5 ? 6.0 : 3.6) + seedOff;
}

// Old smoke thins (so the late cloud is never a solid rock) ; fresh hot gas is thin too.
float volumeExtinctionScale(int i, float glow)
{
    float age = vols.v[i].params.y;
    float kind = vols.v[i].look.x;
    // Live bursts: solid while they boil, then ever thinner, so what hangs is a veil and not a wall.
    if (volumeCarved(i))
        return (volumeLasting(i) ? 0.5 : mix(1.0, 0.085, smoothstep(0.75, 2.2, age)) * mix(1.0, 0.16, smoothstep(1.35, 2.2, age))) * mix(1.0, 0.6, glow);
    // White smoke is thinner throughout so light passes into it and its edges read as translucent wisps.
    float old = kind < 0.5 ? mix(1.0, 0.3, smoothstep(0.8, 3.0, age)) : 0.38 * mix(1.0, 0.7, smoothstep(2.0, 3.7, age));
    return old * mix(1.0, 0.6, glow);
}

// Approximate blackbody colour (linear, max channel 1) for 1000-6500 K.
vec3 blackbody(float kelvin)
{
    float t = kelvin / 100.0;
    float r = t <= 66.0 ? 1.0 : clamp(1.293 * pow(t - 60.0, -0.1332), 0.0, 1.0);
    float g = t <= 66.0 ? clamp(0.390 * log(t) - 0.632, 0.0, 1.0) : clamp(1.130 * pow(t - 60.0, -0.0755), 0.0, 1.0);
    float b = t >= 66.0 ? 1.0 : (t <= 19.0 ? 0.0 : clamp(0.543 * log(t - 10.0) - 1.196, 0.0, 1.0));
    return pow(vec3(r, g, b), vec3(2.2));
}

#endif
