#version 450

// Ash-olive grass, umber earth where it was broken, chalk where it was dug deep, soot where it burnt, standing water in the hollows.
// Build 5 (item 32, look-wire W4): the planet alive with fungus where it is left alone (wet valleys, banks), ash and basalt on high dry ground, dull deep-red cracks
// in a few remote volcanic districts; humans tread it to grey, dig it to pale tephra and burn it to char. Every colour from planet.json "look": a new colour equal to the
// one it replaces (as on build5 until the owner's yes) changes nothing.
#include "ground_surface.glsl"
#define LIQUID_SET 2
#include "liquid_look.glsl"
#include "liquid_common.glsl"
// v0.3.8 (shore, G19b): the traced mirror, drawn by the near variant (ground_near.frag, NEAR_MIRROR)
#include "mirror.glsl"

layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec2 slope;
layout(location = 2) in vec3 kindAt;
layout(location = 3) in vec3 changeAt;
layout(location = 4) flat in float changeScale;
layout(location = 0) out vec4 outColour;

// v0.3.8 (G13): a grid mask (the land's kinds, the change layer's soil) read through a smooth B-spline: four linear reads, as fog_apply.comp reads the fog grid.
// Read once and linearly and then cut sharply, its edges went in squares and stairs along the grid where a pixel is half a metre or more.
// v0.3.8 (speed back, ground P5): texels, the grid's width (BASE_TEXELS or CHANGE_TEXELS), given rather than asked of the card (textureSize) on every pixel.
vec4 smoothRead(sampler2DArray grid, vec3 uv, float texels)
{
    vec2 size = vec2(texels);
    vec2 t = uv.xy * size - 0.5, i = floor(t), f = t - i;
    vec2 f2 = f * f, f3 = f2 * f;
    vec2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0, w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0, w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0, w3 = f3 / 6.0;
    vec2 g0 = w0 + w1, g1 = w2 + w3;
    vec2 h0 = (i - 0.5 + w1 / g0) / size, h1 = (i + 1.5 + w3 / g1) / size;
    return g0.x * g0.y * textureLod(grid, vec3(h0.x, h0.y, uv.z), 0.0) + g1.x * g0.y * textureLod(grid, vec3(h1.x, h0.y, uv.z), 0.0)
         + g0.x * g1.y * textureLod(grid, vec3(h0.x, h1.y, uv.z), 0.0) + g1.x * g1.y * textureLod(grid, vec3(h1.x, h1.y, uv.z), 0.0);
}

// v0.3.11 (ground, issue 143): the change layer where one sample stands for a block of pixels (the rate image's 2x2 and 4x4): four linear reads that cover the block, so
// what falls between two samples counts by its share. One read at the block's middle took all of it or nothing, and shelled ground broke up into squares.
// half_: half the way between the reads on each axis (texels); never under half a texel, so it is as smooth as smoothRead where the block is small.
vec4 blockRead(sampler2DArray grid, vec3 uv, vec2 half_)
{
    vec2 h = half_ / CHANGE_TEXELS;
    return 0.25 * (textureLod(grid, uv + vec3(h.x, h.y, 0.0), 0.0) + textureLod(grid, uv + vec3(-h.x, h.y, 0.0), 0.0) + textureLod(grid, uv + vec3(h.x, -h.y, 0.0), 0.0) + textureLod(grid, uv - vec3(h.x, h.y, 0.0), 0.0));
}

#if defined(RT) && !defined(NEAR_DEPTH) && !defined(NEAR_MIRROR)
#define BLOCK_SUN 1
// v0.3.11 (ground, issue 143): the sun's shadow for a block of pixels shaded once. One ray at its middle made a long thin shadow (a spire's, from 420 m up) a row of
// separate black squares: whole blocks in it or out of it. 4x4: two rays, a quarter block off the middle on one diagonal. Then, only where this block and its
// neighbours don't agree (the edge of a shadow), two more on the other diagonal; 2x2: one ray as before, and the two more there. So the block takes the share of it that
// lies in shadow. along, down: one pixel's step over the ground. A ray that starts beside the middle starts a quarter of that way higher, so ground that curves up there doesn't
// count as a shadow. The rays are in one loop, so the shader holds one copy more.
float blockSun(vec3 p, vec3 n, vec3 along, vec3 down, float block, float noise)
{
    vec3 one = (along + down) * (0.25 * block), other = (along - down) * (0.25 * block);
    bool wide = block > 3.0; float sum = 0.0, count = 0.0; int last = wide ? 2 : 1;
    for (int i = 0; i < 4; i++)
    {
        if (i >= last) break;
        vec3 off = wide ? (i == 0 ? one : i == 1 ? -one : i == 2 ? other : -other) : (i == 0 ? vec3(0.0) : i == 1 ? one : -one);
        sum += sunRay(p + off + n * (0.25 * length(off)), n, noise); count += 1.0;
        if (i + 1 == (wide ? 2 : 1)) { float seen = sum / count; if (abs(dFdxFine(seen)) + abs(dFdyFine(seen)) + seen * (1.0 - seen) > 0.01) last += 2; }
    }
    return sum / count;
}
#endif

// v0.3.8 (G13): over()'s softness, widened so its edge spans at least 1.5 pixels; fw: how much its cover changes from one pixel to the next.
float overSoft(float soft, float fw) { float q = min(1.5 * fw, 0.9); return max(soft, q / (1.0 - q)); }

#ifdef NEAR_DEPTH
// v0.3.8 (G23): the bare earth's height (0 lowest .. 1 highest, the colour map's alpha) at p (wrapped m): ash clods, with tephra or mud over them by `second`, as the
// bare earth below mixes them (without their crisp edges). Read with the pixel's own gradients, wherever p has moved to.
float slotHeight(int set, vec2 p, mat2 turn) { return textureGrad(groundTextures[set * 2], turn * p / TILE, turn * gradX / TILE, turn * gradY / TILE).a; }
float reliefHeight(vec2 p, bool tephra, float second)
{
    float h = second < 1.0 ? slotHeight(CLODS, p, TURN_B) : 0.0;
    if (second > 0.0) h = mix(h, tephra ? slotHeight(CHALK, p, TURN_A) : slotHeight(MUD, p, STRAIGHT), second);
    return h;
}
#endif

void main()
{
    // ---- ground track ----
    vec2 wrapped = worldPosition.xz + pc.origin.xy, whole = worldPosition.xz + pc.origin.zw;
    // v0.3.7 (F27): where the far ground is shaded once per 2x2 pixels (Render/GroundRate.cs), the card's differences span two pixels, so that square took a blurrier
    // texture level and faded its detail early, and stood out from its full-rate neighbours as a mosaic. A fragment's own size (gl_FragCoord moves by it) brings them
    // back to one pixel: both rates now read the same levels and fade alike. At full rate it is 1 and nothing changes.
    vec2 shadeRate = max(vec2(abs(dFdx(gl_FragCoord.x)), abs(dFdy(gl_FragCoord.y))), vec2(1.0)); float block = max(shadeRate.x, shadeRate.y), rateBias = -log2(block);
    vec3 dfdx = dFdx(worldPosition) / shadeRate.x, dfdy = dFdy(worldPosition) / shadeRate.y; gradX = dfdx.xz; gradY = dfdy.xz;
    float footprint = max(length(gradX), length(gradY));
    float gridSmooth = smoothstep(0.4, 0.6, footprint); // v0.3.8 (G13): the masks read smoothly from about half a metre a pixel
    // v0.3.8 (speed back, ground P5): the plain read only where it still counts (gridSmooth under 1). Kinds has one level and a linear sampler with no anisotropy,
    // so textureLod(.., 0) is the old texture(.., rateBias) read exactly, and safe in a branch.
    vec4 kind = gridSmooth < 1.0 ? textureLod(baseKinds, kindAt, 0.0) : vec4(0.0);
    if (gridSmooth > 0.0) kind = mix(kind, smoothRead(baseKinds, kindAt, BASE_TEXELS), gridSmooth);
    vec4 soil = vec4(0.0); float rise = 0.0, trench = 4.0, sunk = 0.0; vec2 bend = vec2(0.0);
    if (changeAt.z >= 0.0)
    {
        vec2 shape = textureLod(changeShape, changeAt, 0.0).rg; rise = shape.r; trench = shape.g;
        if (trench < TRENCH_TOP - 0.01) discard;
        // What was trodden or thrown has no straight edge: where it is looked up wanders by up to a metre.
        // v0.2 (performance, Step 2c): in a trench's floor (trench 1 m or less) it doesn't wander, so the four reads are skipped there. Nor where a pixel is 1.6 m wide
        // or more: the wander is a pixel or two by then, and it fades out from 0.8 m so nothing jumps.
        // v0.3.8 (G13): from 0.8 m a pixel a broader wander of one read takes its place instead of nothing (with it gone the grid showed in the edges, at 300 m at night).
        vec2 stray = vec2(0.0);
        vec2 half_ = clamp((abs(gradX) + abs(gradY)) * (0.25 * block * changeScale), 0.5, 3.0); // v0.3.11: blockRead's, inside the layer's border of 4 texels
        float strayBy = 2.6 * smoothstep(1.0, 3.2, trench), strayNear = 1.0 - smoothstep(0.8, 1.6, footprint);
        if (strayBy > 0.0)
        {
            if (strayNear > 0.0) stray = strayNear * (vec2(textureGrad(NOISE, whole / 6.7, gradX / 6.7, gradY / 6.7).g, textureGrad(NOISE, whole.yx / 6.7 + 0.37, gradX / 6.7, gradY / 6.7).b) - 0.5
                + (block > 1.5 ? vec2(0.0) /* v0.3.11: a few centimetres of wander under a block half a metre wide */ : 0.45 * (vec2(textureGrad(NOISE, whole.yx / 1.9, gradX / 1.9, gradY / 1.9).b, textureGrad(NOISE, whole / 1.9 + 0.6, gradX / 1.9, gradY / 1.9).g) - 0.5)));
            if (strayNear < 1.0) stray += (1.0 - strayNear) * 1.4 * (textureGrad(NOISE, whole / 23.0, gradX / 23.0, gradY / 23.0).gb - 0.5);
        }
        vec3 soilAt = changeAt + vec3(stray * strayBy * changeScale / CHANGE_TEXELS, 0.0);
        if (block > 1.5) soil = blockRead(changeSoil, soilAt, half_); // v0.3.11
        else
        {
            if (gridSmooth < 1.0) soil = textureLod(changeSoil, soilAt, 0.0); // v0.3.8 (speed back, ground P5): not where the smooth read has the whole say
            if (gridSmooth > 0.0) soil = mix(soil, smoothRead(changeSoil, soilAt, CHANGE_TEXELS), gridSmooth);
        }
        // v0.3.11: on a block of pixels the slope is the block's, and the height the mean of the same four reads: a crater's one steep texel no longer bares a whole block.
        float arm = block > 1.5 ? clamp(1.5 * max(half_.x, half_.y), 0.75, 3.0) : 0.75, e = arm / CHANGE_TEXELS, k = changeScale / (2.0 * arm);
        float east = textureLod(changeShape, changeAt + vec3(e, 0.0, 0.0), 0.0).r, west = textureLod(changeShape, changeAt - vec3(e, 0.0, 0.0), 0.0).r;
        float north = textureLod(changeShape, changeAt + vec3(0.0, e, 0.0), 0.0).r, south = textureLod(changeShape, changeAt - vec3(0.0, e, 0.0), 0.0).r;
        bend = vec2(east - west, north - south) * k; if (block > 1.5) rise = 0.25 * (east + west + north + south);
        // A hole is a hole against the ground round it, 6 m out: a hill shelled lower as a whole is ground, not one great puddle. Heaped rims round it don't count.
        float a = 6.0 * changeScale / CHANGE_TEXELS;
        float around = 0.25 * (textureLod(changeShape, changeAt + vec3(a, 0.0, 0.0), 0.0).r + textureLod(changeShape, changeAt - vec3(a, 0.0, 0.0), 0.0).r
                             + textureLod(changeShape, changeAt + vec3(0.0, a, 0.0), 0.0).r + textureLod(changeShape, changeAt - vec3(0.0, a, 0.0), 0.0).r);
        sunk = rise - min(around, 0.0);
    }
    vec2 lie = slope + bend; float steep = length(lie);
    // v0.2 (performance, Step 2c): mid and fine are read only where they are not all faded to 0.5 (the same values; the reads take the gradients, so a branch is safe).
    vec4 wide = noiseAt(wrapped, 128.0), mid = vec4(0.5), fine = vec4(0.5);
    if (footprint < 0.45) mid = mix(noiseAt(wrapped.yx, 16.0), vec4(0.5), smoothstep(0.10, 0.45, footprint)); // seen from far off, a pattern 16 m wide would show as a grid
    float patches_ = texture(NOISE, whole.yx / 83.0, rateBias).g * 0.75 + texture(NOISE, whole / 37.0, rateBias).g * 0.25; // wets and drys, without a pattern that repeats in the wide view
    if (footprint < 0.2) fine = mix(noiseAt(wrapped, 4.0), vec4(0.5), smoothstep(0.04, 0.2, footprint));
    float road = (1.0 - kind.r) * 8.0, shore = (kind.g - 0.5) * 32.0 + (mid.g - 0.5) * 2.0 + (fine.g - 0.5) * 0.5, wet = kind.b;
    // v0.3.8 (G13): what the grid masks change by from one pixel to the next: their cuts are kept at least 1.5 pixels wide, so an edge read from the grid never shows
    // the grid's steps. v0.3.11 (issue 143): from one sample to the next. It was divided back to one pixel where a sample is a block of 2x2 or 4x4, so there every
    // edge was narrower than a block and came out as squares, all or nothing.
    float roadCut = 1.5 * fwidth(road), shoreCut = 1.5 * fwidth(shore);

    float blurred = clamp(footprint * 1.2, 0.0, 0.9); // what is under a pixel can only be mixed
    // ---- how bare
    float ragged = (mid.b - 0.5) * 0.9 + (fine.g - 0.5) * 0.5;
    float bare = soil.r + ragged * 0.9 * clamp(4.0 * soil.r * (1.0 - soil.r), 0.0, 1.0);
    float track = 1.0 - smoothstep(2.1 - max(0.6, roadCut), 2.1 + max(0.6, roadCut), road + ragged * 1.2); float wheel = smoothstep(0.35 + max(0.2, roadCut), 0.35 - max(0.2, roadCut), abs(road - 0.95 + ragged * 0.2));
    bare = max(bare, track * mix(0.62, 1.0, wheel));
    bare = max(bare, smoothstep(0.30, 1.0, kind.a + (mid.g - 0.5) * 0.7 + (patches_ - 0.5) * 1.6) * 0.66);
    bare = max(bare, smoothstep(0.55, 0.95, steep + ragged * 0.25));
    bare = max(bare, smoothstep(0.70, 1.25, wet + (patches_ - 0.5) * 1.5) * 0.72);
    bare *= 1.0 - smoothstep(0.7, 2.2, footprint) * step(1e-9, pc.misc.x); // its edges are the grid's when a pixel is metres wide; the map has the colour by then
    bare = max(bare, smoothstep(-1.6 - max(1.0, shoreCut), -1.6 + max(1.0, shoreCut), shore));
    bare = clamp(bare, 0.0, 1.0);
    // What the bare earth is made of (v0.3.8: worked out here, not only under the bare earth below, because the near relief needs it before the fetches): damp, trodden
    // to mud, dug to tephra; and how much each cover changes from one pixel to the next, for over()'s edges (G13).
    float low = smoothstep(-0.15, -0.75, sunk), damp = clamp(max(max(wet * 1.1, low * 0.9), smoothstep(-5.0, -1.0, shore)) + (mid.r - 0.5) * 0.5 + 0.05, 0.0, 1.0);
    float trodden = clamp(max(wheel * track, smoothstep(0.5, 1.0, wet) * 0.8) + (soil.g * 0.7 - soil.r * 0.25) * smoothstep(0.35, 0.6, mid.g) , 0.0, 1.0);
    float mudT = max(trodden, smoothstep(0.55, 0.9, damp) * 0.8);
    float chalk = max(soil.a, smoothstep(0.7, 1.1, steep) * smoothstep(0.50, 0.62, wide.g) * 0.8) * (0.55 + 0.9 * mid.g), chalkT = min(chalk, 0.92);
    float bareW = fwidth(bare), mudW = fwidth(mudT), chalkW = fwidth(chalkT); // v0.3.11: from sample to sample, as roadCut
#ifdef NEAR_DEPTH
    // v0.3.8 (G23): ground with real depth up close, in the near-ground pipeline only (ground_near.frag: the land within look.soil.nearDepth of the eye, while the
    // close-up share frame.hero.x is on). The bare earth's height (each slot's colour alpha, depths in SLOT_DEPTH) is felt for along the view ray, so clods and
    // crusts hide each other, and every slot below is read where the ray met it; then four steps toward the sun give each lump a small shadow, sharp where it
    // touches. Fades out by 4 cm a pixel, by 0.8 of the reach (no seam where the near squares end), under the living mat (its blades are real) and on steep faces
    // (their texture comes from the side).
    float reliefLit = 1.0;
    {
        // v0.3.8 (join): reach 0 (look.soil.nearDepth 0) can still reach here, on the water squares the shore's mirror draws with this shader: no relief there, and no
        // smoothstep with both edges at 0, which is undefined.
        float reach = pc.misc.w, dist = distance(worldPosition, frame.camera.xyz);
        float strength = reach <= 0.0 ? 0.0 : frame.lookSoil.x * min(frame.hero.x * 2.0, 1.0) * (1.0 - smoothstep(0.015, 0.04, footprint)) * (1.0 - smoothstep(0.55 * reach, 0.8 * reach, dist))
                       * smoothstep(0.25, 0.75, bare) * (1.0 - smoothstep(0.45, 0.6, steep));
        if (strength > 0.001)
        {
            bool tephra = chalkT > mudT; float second = tephra ? chalkT : mudT; second = second < 0.02 ? 0.0 : second > 0.98 ? 1.0 : second;
            float deep = mix(SLOT_DEPTH[CLODS], tephra ? SLOT_DEPTH[CHALK] : SLOT_DEPTH[MUD], second) * strength;
            vec3 v = normalize(worldPosition - frame.camera.xyz); float down = max(-v.y, 0.12);
            vec2 slide = v.xz / down * deep; // sideways (m) over the relief's whole depth
            // Normal 6 steps, High 9, more at a grazing look (up to 12); the start jittered a little each frame, so TAA smooths the steps away; one refine between the last two.
            int steps = clamp(int(round(6.0 * frame.hero.w * frame.hero.x * mix(1.0, 2.0, smoothstep(0.7, 0.2, down)))), 3, 12);
            float dt = 1.0 / float(steps), t = dt * lightingNoise(gl_FragCoord.xy), last = 0.0, lastGap = -1.0;
            for (int i = 0; i < 12; i++)
            {
                if (i >= steps) break;
                float gap = 1.0 - reliefHeight(wrapped + slide * t, tephra, second) - t;
                if (gap <= 0.0) { if (lastGap >= 0.0) t = mix(last, t, lastGap / max(lastGap - gap, 1e-4)); break; }
                last = t; lastGap = gap; t = min(t + dt, 1.0);
            }
            vec2 hit = wrapped + slide * t;
            vec3 sun = frame.sunDirection.xyz;
            if (sun.y > 0.02 && t > 0.02)
            {
                vec2 climb = sun.xz / max(sun.y, 0.1) * deep; float block = 0.0;
                for (int k = 1; k <= 4; k++)
                {
                    float up = t * float(k) * 0.2, there = 1.0 - reliefHeight(hit + climb * up, tephra, second);
                    block = max(block, clamp((t - up - there) * 10.0 / float(k), 0.0, 1.0));
                }
                reliefLit = 1.0 - block * min(strength, 1.0);
            }
            wrapped = hit;
        }
    }
#endif

    Stuff s; float leaf = 1.0;
    vec3 tone = grassTone(whole, wrapped, wet, footprint);
    // ---- alive or dead (item 32): fungus with fleshy patches and pale caps where the planet lives, ash with pale drifts where it is dead; trodden ground is grey paste.
    // v0.3.8 (G13): the cut between living and dead ground kept at least 1.5 pixels wide (it is read from the kinds' grid); and (the owner's Q2) calmer far off:
    // from about 4 cm a pixel look.soil.farCalm of the gap between their colours goes, toward their own mix (no new tint). Up close the full contrast stays. The far land map (LandMap.Make) is made with the same share gone, so the hand-over below keeps it calm.
    float life = livingSum(whole, worldPosition.y, kind.b, kind.g), lifeCut = max(0.08, 1.5 * fwidth(life));
    float alive = smoothstep(0.5 - lifeCut, 0.5 + lifeCut, life), aliveSeen = mix(alive, 0.5, frame.lookSoil.w * smoothstep(0.04, 0.35, footprint));
    float drift = smoothstep(0.5, 0.75, patches_ * 0.7 + mid.r * 0.3 + (frame.lookGround.w - 0.5) * 0.6);
    vec3 deadTint = mix(lookRatio(LOOK(LOOK_WILD_ASH), LOOK(LOOK_FUNGUS_MAT)), lookRatio(LOOK(LOOK_ASH_DRIFT), LOOK(LOOK_FUNGUS_MAT)), drift);
    float flesh = smoothstep(0.5, 0.72, mid.r * 0.6 + patches_ * 0.4 + (frame.lookGround.y - 0.5) * 0.8), cap = smoothstep(0.62, 0.8, fine.r * 0.7 + mid.g * 0.3 + (frame.lookGround.z - 0.5) * 0.8);
    vec3 lifeTint = mix(mix(vec3(1.0), lookRatio(LOOK(LOOK_FUNGUS_FLESH), LOOK(LOOK_FUNGUS_MAT)), flesh), lookRatio(LOOK(LOOK_FUNGUS_CAP), LOOK(LOOK_FUNGUS_MAT)), cap * (1.0 - flesh));
    vec3 groundTint = mix(mix(deadTint, lifeTint, aliveSeen), lookRatio(LOOK(LOOK_TRODDEN), LOOK(LOOK_FUNGUS_MAT)), clamp(soil.g * 0.85, 0.0, 1.0));
    if (bare < 0.97)
    {
        s = fetch(GRASS, wrapped, STRAIGHT, TILE);
        if (footprint < 0.45) s = mixed(s, fetch(GRASS, wrapped, TURN_A, TILE * 2.0), smoothstep(0.35, 0.65, mid.g)); // v0.3.11: from 0.45 m a pixel the far colour below has the whole say, and one copy's mean is the other's
        float grey = dot(s.albedo, vec3(0.3, 0.6, 0.1)); s.albedo = mix(vec3(grey), s.albedo, 0.58) * tone * 0.92;
        // Tussocks: light and dark lumps a step across, which the blades near the camera stand on.
        vec2 e = vec2(0.22 / 16.0, 0.0); float lump = mid.b;
        // v0.2 (Step 2c): not where the land's map has the whole say (pc.misc.x, footprint 5 m and more: the bend is dropped there below).
        if (pc.misc.x <= 0.0 || footprint < 5.0)
            s.bend += vec2(textureGrad(NOISE, wrapped.yx / 16.0 + e.yx, gradX / 16.0, gradY / 16.0).b - lump, textureGrad(NOISE, wrapped.yx / 16.0 + e.xy, gradX / 16.0, gradY / 16.0).b - lump) * 1.7;
        s.albedo *= 0.62 + 0.72 * lump;
        s.albedo = mix(s.albedo, s.albedo * LOOK(LOOK_PRESSED_GRASS), soil.g * 0.6); // pressed grass shows its pale stems
        s.height = s.height * 0.8 + 0.2 * mid.b;
        // From further off the small pattern would look woven: it gives way to lumps of every size that never repeat.
        float off = smoothstep(0.014, 0.05, footprint);
        if (off > 0.0)
        {
            // v0.2 (performance, Step 2c): each read only where it isn't faded to 0.5 (a beyond 0.22 m a pixel, b and c beyond 1.3 m), with the gradients (inside a branch).
            float stay = 1.0 - smoothstep(0.06, 0.22, footprint); float still = 1.0 - smoothstep(0.45, 1.3, footprint), a = 0.5, b = 0.5, c = 0.5;
            if (footprint < 0.22) a = mix(0.5, textureGrad(NOISE, whole / 5.3, gradX / 5.3, gradY / 5.3).g, stay);
            if (footprint < 1.3)
            {
                vec2 cx = (gradX + gradX.yx * vec2(0.6, -0.6)) / 23.0, cy = (gradY + gradY.yx * vec2(0.6, -0.6)) / 23.0;
                b = mix(0.5, textureGrad(NOISE, whole.yx / 11.9 + 0.4, gradX.yx / 11.9, gradY.yx / 11.9).b, (0.25 + 0.75 * stay) * still);
                c = mix(0.5, textureGrad(NOISE, (whole + whole.yx * vec2(0.6, -0.6)) / 23.0, cx, cy).r, (0.35 + 0.65 * stay) * still);
            }
            vec3 flat_ = mix(LOOK(LOOK_FAR_GRASS_DARK), LOOK(LOOK_FAR_GRASS_LIGHT), smoothstep(0.40, 0.64, c * 0.55 + b * 0.45)) * tone * max(0.30, 0.95 + 1.5 * (a - 0.5) + 1.1 * (b - 0.5)); s.albedo = mix(s.albedo, flat_, off * mix(0.72, 1.0, smoothstep(0.12, 0.45, footprint))); s.bend *= 1.0 - 0.6 * off; s.ao = mix(s.ao, 0.9, off * 0.7);
        }
        s.albedo *= groundTint;
    }
    // ---- old fields: every few hundred steps another one, ploughed another way, the furrows overgrown and broken; only a hint left on some.
    if (road > 4.0 && footprint < 0.55)
    {
        vec2 f = whole + (vec2(texture(NOISE, whole / 310.0, rateBias).r, texture(NOISE, whole.yx / 310.0, rateBias).g) - 0.5) * 90.0, cell = floor(f / 74.0);
        float own = fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5), strong = smoothstep(0.30, 0.55, own) * (0.45 + 0.55 * fract(own * 7.3));
        if (strong > 0.0)
        {
            float a = own * 37.0; vec2 along = vec2(cos(a), sin(a)); float across = dot(whole, vec2(-along.y, along.x)) + (mid.g - 0.5) * 0.5 + (patches_ - 0.5) * 2.5;
            float keep = smoothstep(0.34, 0.60, patches_ * 0.6 + mid.r * 0.4 + 0.16) * strong * smoothstep(0.55, 0.16, footprint), wave = sin(across * 5.2);
            s.bend += vec2(-along.y, along.x) * cos(across * 5.2) * 0.42 * keep * smoothstep(0.25, 0.05, footprint);
            s.albedo *= 1.0 + 0.44 * wave * keep;
            bare = max(bare, smoothstep(0.15, 0.95, -wave + (fine.g - 0.5) * 1.6 + (mid.b - 0.5) * 1.5) * keep * 0.62);
        }
    }
    float puddle = 0.0, deep = 0.0;
    if (bare > 0.02)
    {
        Stuff e = fetch(CLODS, wrapped, TURN_B, TILE), m = fetch(MUD, wrapped, STRAIGHT, TILE);
        if (steep > 0.6)
        {
            // Steep faces (crater walls, river banks) take the texture from the side, or it would be drawn down them in streaks.
            bool facesX = abs(lie.x) > abs(lie.y); vec2 side = facesX ? worldPosition.zy : worldPosition.xy, kx = gradX, ky = gradY;
            gradX = facesX ? dfdx.zy : dfdx.xy; gradY = facesX ? dfdy.zy : dfdy.xy; Stuff w = fetch(CLODS, side + (facesX ? pc.origin.yx : pc.origin.xy) * vec2(1.0, 0.0), STRAIGHT, TILE);
            w.bend = w.bend.x * (facesX ? vec2(0.0, 1.0) : vec2(1.0, 0.0)) - lie / steep * w.bend.y * 0.5; gradX = kx; gradY = ky; e = mixed(e, w, smoothstep(0.6, 0.95, steep));
        }
        e.albedo = mix(vec3(dot(e.albedo, vec3(0.3, 0.6, 0.1))), e.albedo, 0.62) * LOOK(LOOK_EARTH_TINT); e.bend *= 0.5; m.albedo *= LOOK(LOOK_MUD_TINT); m.bend *= 0.8;
        // v0.3.11 (issue 143): the mud's picture is made wet (roughness 0.52; clods and tephra are 0.92 and 0.95; wetten below lifts it to 0.62 at least), so it keeps all its shine (lighting.glsl, sheen). Trodden
        // ground that is dry is grey paste and never glares (docs/ART.md): only damp mud keeps the wet roughness.
        m.rough = mix(max(m.rough, 0.88), m.rough, smoothstep(0.3, 0.7, damp));
        // Bare dead ground on steep and high faces is basalt (item 32).
        float basalt = (1.0 - alive) * max(smoothstep(frame.lookTufts.x, frame.lookTufts.x + 0.3, steep + ragged * 0.2), smoothstep(0.55, 0.85, clamp((worldPosition.y + 20.0) / 190.0, 0.0, 1.0) + (mid.g - 0.5) * 0.3));
        e.albedo *= mix(vec3(1.0), lookRatio(LOOK(LOOK_BASALT), LOOK(LOOK_CLOD_DARK)), basalt);
        e = mixed(e, m, over(e.height, m.height, mudT, overSoft(0.15, mudW)));
        if (chalk > 0.03) { Stuff c = fetch(CHALK, wrapped, TURN_A, TILE); c.albedo *= LOOK(LOOK_CHALK_TINT) * lookRatio(LOOK(LOOK_TEPHRA), LOOK(LOOK_STONE_CHALK)); /* dug tephra: foxholes, spoil, deep digging */ c.bend *= 0.5; e = mixed(e, c, over(e.height, c.height, chalkT, overSoft(0.12, chalkW))); }
        e.albedo *= 0.82 + 0.36 * wide.b * mid.g * 2.0;
        e.albedo *= 1.0 - 0.28 * track; wetten(e, damp * 0.9);

        // ---- standing water: crater floors below a level that differs from place to place, wheel ruts, bog, the river
        // v0.3.8 (speed back, ground P1): Ground/GroundTiles.cs marks the squares where the traced mirror below can show (puddle over 0.3, so deep over about 0.11)
        // from these sums: a rise under -0.25 m (DeepRise), a slope over 0.12 (SteepSlope), the land's kinds (MayHoldWater). Change them with these.
        float level = mix(0.42, 1.60, smoothstep(0.25, 0.75, textureLod(NOISE, wrapped / 64.0, 2.0).g));
        float flatGround = 1.0 - smoothstep(0.10, 0.22, length(slope));
        float hole = (-sunk - level) * 4.0 * flatGround; float rut = wheel * track * (wet * 0.8 + patches_ * 2.0 - 1.62) * 2.2; float bog = (wet * 0.9 + mid.r * 0.35 + patches_ * 1.7 - 2.30) * 2.2 - 3.0 * smoothstep(0.03, 0.12, length(slope)) - 9.0 * step(0.1, rise);
        float stand = max(max(hole, rut), bog) - e.height * 0.18 - 0.04 - 6.0 * smoothstep(3.6, 2.4, trench); stand += (fine.g - 0.5) * 0.22 + (mid.b - 0.5) * 0.25; deep = max(stand, shore * 1.2); puddle = smoothstep(-0.02 - blurred * 0.35, 0.34 + blurred * 0.8, deep);
        // A wide soft border of wet mud; v0.3.8 (G17): glossy in its low parts as it nears the water (wetFilm), not held matte at 0.60.
        float rim = smoothstep(-0.95, 0.02, stand); e.albedo *= 1.0 - 0.60 * rim; e.rough = mix(max(e.rough, 0.60), wetGlossHere(), wetFilm(e.height, rim)); e.bend *= 1.0 - 0.5 * rim;
        leaf = bare > 0.97 ? 0.0 : 1.0 - over(s.height, e.height, bare, overSoft(0.10 + blurred, bareW)); if (bare > 0.97) s = e; else s = mixed(e, s, leaf);
        puddle *= 1.0 - leaf;
    }
    if (bare > 0.02) s.albedo *= mix(vec3(1.0), LOOK(LOOK_EARTH_UNDER_SKY), 1.0 - leaf); // earth stays umber under the blue of the sky
    // ---- soot
    if (soil.b > 0.01)
    {
        float b = clamp(soil.b + (ragged * 0.9 + (mid.g - 0.5) * 0.6) * smoothstep(0.0, 0.25, soil.b), 0.0, 1.0), char_ = smoothstep(0.15, 0.9, b);
        s.albedo = mix(s.albedo, s.albedo * LOOK(LOOK_SCORCH), smoothstep(0.02, 0.2, b));
        vec3 ash = mix(LOOK(LOOK_CHAR), LOOK(LOOK_ASH), smoothstep(0.66, 0.9, fine.b) * 0.35);
        s.albedo = mix(s.albedo, ash, char_ * mix(0.78, 0.92, leaf)); s.rough = mix(s.rough, 0.95, char_); s.bend *= 1.0 - 0.4 * char_ * leaf;
    }

    if (sunk < 0.0) s.albedo = mix(s.albedo, dot(s.albedo, vec3(0.33, 0.55, 0.12)) * LOOK(LOOK_DUG) * lookRatio(LOOK(LOOK_TEPHRA), LOOK(LOOK_STONE_CHALK)), 0.6 * (1.0 - leaf) * smoothstep(-0.02, -0.25, sunk)); // dug earth is umber, not rust (Build 5: pale tephra)

    // ---- blood and bug juice (Build 5, liquid-look W3), as our side last saw them: soil they soaked into is darker, a little glossy and faintly tinted (red-brown, or violet
    // where juice soaked in); what dried leaves a stain: a matte brown-black crust for blood, a graphite-violet crust with metal flecks for juice. Glossy and dark, so it reads
    // on black ash and fungus ground as well as earth. Colours from planet.json through the frame block.
    vec4 soilNow = vec4(0.0), wetNow = vec4(0.0); float liquidMetal = 0.0, farPool = 0.0, farJuice = 0.0;
    if (lp.coarse.z > 0.0) coarseBetween(whole, soilNow, wetNow);
    if (soilNow.w > 0.0)
    {
        float grainL = textureGrad(NOISE, whole / 3.1, gradX / 3.1, gradY / 3.1).g, broadL = textureGrad(NOISE, whole.yx / 11.0 + 0.2, gradX / 11.0, gradY / 11.0).b;
        float juiceSoak = soilNow.y > 0.02 ? soilNow.z : wetNow.y;
        float soaked = smoothstep(0.02, 0.9, soilNow.x * (0.75 + 0.5 * grainL));
        vec3 soakTint = mix(frame.lookSoakBlood.rgb, frame.lookSoakJuice.rgb, juiceSoak);
        s.albedo = mix(s.albedo, s.albedo * soakTint, soaked * frame.lookSoakBlood.w) * (1.0 - frame.lookBloodThrough.w * soaked * 0.6);
        s.rough = mix(mix(s.rough, 0.38, soaked * 0.55), wetGlossHere(), wetFilm(s.height, soaked)); // v0.3.8 (G17): glossy in its pits once soaked through
        float stain = soilNow.y * (0.55 + 0.9 * grainL) * (0.8 + 0.4 * broadL), cover = smoothstep(0.06, 0.40, stain);
        float juiceStain = marbled(soilNow.z, whole, 0.0, 30.0);
        s.albedo = mix(s.albedo, mix(frame.lookBloodDry.rgb, frame.lookJuiceDry.rgb, juiceStain) * (0.8 + 0.4 * grainL), cover * 0.92);
        s.rough = mix(s.rough, mix(frame.lookBloodDry.w, frame.lookJuiceThrough.w, juiceStain), cover); s.bend *= 1.0 - 0.5 * cover;
        liquidMetal = cover * juiceStain * frame.lookJuiceDry.w * smoothstep(0.30, 0.70, textureGrad(NOISE, whole / 0.9, gradX / 0.9, gradY / 0.9).r);
        // From afar, beyond the card's own surface, the pools themselves tint the ground.
        if (wetNow.w > 0.0 && !inFine(whole)) { farPool = smoothstep(0.002, 0.06, wetNow.x); farJuice = marbled(wetNow.y, whole, frame.camera.w, wetNow.z * 60.0); }
    }

    // ---- From very far the patterns above would repeat, and rivers fall between the grid's points: there the land takes its colour from its own map, and slopes are drawn steeper than they are.
    float away = pc.misc.x > 0.0 ? smoothstep(0.9, 5.0, footprint) : 0.0, seen = 1.0, beyond = 0.0; vec2 onMap = whole * pc.misc.x + 0.5;
    if (pc.misc.x > 0.0) { lie *= 1.0 + 1.6 * smoothstep(0.4, 2.5, footprint) * (1.0 - away); if (pc.misc.y > 0.0) { vec2 over = max(abs(onMap - 0.5) - 0.5, 0.0) / pc.misc.x; seen = texture(landSeen, onMap, rateBias).r; beyond = smoothstep(0.0, 250.0, max(over.x, over.y)); seen *= 1.0 - beyond; } }
    if (away > 0.0) { vec3 far = mix(pow(texture(landMap, onMap, rateBias).rgb, vec3(2.2)) * LOOK(LOOK_FAR_LAND), vec3(0.03), beyond); s.albedo = mix(s.albedo, far, away); lie *= 1.0 - away; s.bend *= 1.0 - away; s.rough = mix(s.rough, 0.95, away); s.ao = mix(s.ao, 1.0, away); /* v0.1.3 (look, #44): from far, lakes stay water (the land's own shore), rivers come from the map's colour */ float lake = smoothstep(0.5, 3.0, shore); puddle = mix(puddle, lake, away); deep = mix(deep, max(deep, lake), away); }

    // ---- cracks (item 32). Glowing: thin, sparse, dull deep red lines in the few volcanic districts the land map marks (its alpha; Ground/GlowField.cs), never within
    // startClear of a start nor inside our influence (the map leaves those out), never on living ground, dug ground or ground torn by tunnels (only districts glow).
    // Dark: where humans and war burnt the ground through, it cracks (look "ground" crackDark), and those cracks never glow. Noise read in uniform control flow (fwidth).
    float crack = 0.0;
    if (frame.lookCracks.w + frame.lookCracks.z > 0.0)
    {
        float every = frame.lookCracks.y, n = textureGrad(NOISE, whole / every, gradX / every, gradY / every).r, n2 = textureGrad(NOISE, whole.yx / (every * 3.7) + 0.31, gradX / (every * 3.7), gradY / (every * 3.7)).g;
        float px = abs(n - 0.5) / max(abs(dFdx(n)) / shadeRate.x + abs(dFdy(n)) / shadeRate.y, 1e-5) /* v0.3.7 (F27): fwidth per pixel */, widthPx = frame.lookCracks.x / max(footprint, 1e-4);
        float lines = (1.0 - smoothstep(widthPx * 0.5, widthPx * 0.5 + 1.0, px)) * smoothstep(0.52, 0.66, n2) * min(1.0, widthPx + 0.25) * (1.0 - smoothstep(2.0, 3.0, footprint));
        float undug = 1.0 - smoothstep(0.2, 0.6, soil.a + soil.r * 0.5);
        float district = pc.misc.x > 0.0 ? smoothstep(0.0, 0.4, texture(glowMap, onMap, rateBias).r * (1.0 - alive) * undug) /* v0.3.7 (F21): its own picture */ : 0.0, scorched = smoothstep(0.55, 0.95, soil.b) * undug;
        crack = lines * district;
        s.albedo *= 1.0 - frame.lookCracks.z * lines * max(district, scorched);
    }

    s.rough = max(s.rough, farMatte()); // v0.3.11 (issue 143): mud, wet soil and dried blood alike (ground_surface.glsl)
    Surface lit;
    vec2 full = lie + s.bend; lit.normal = normalize(vec3(-full.x, 1.0, -full.y)); lit.geometricNormal = normalize(vec3(-lie.x, 1.0, -lie.y));
    lit.albedo = s.albedo; lit.roughness = s.rough; lit.metallic = liquidMetal; lit.translucency = 0.35 * leaf;
    if (farPool > 0.0)
    {
        vec3 a, t; fluidColour(0.8, 0.0, 1.0 - farJuice, a, t);
        lit.albedo = mix(lit.albedo, a, farPool); lit.roughness = mix(lit.roughness, fluidRough(0.0, smoothstep(lp.rules.x, lp.rules.y, wetNow.z), 1.0 - farJuice), farPool);
        lit.metallic = mix(lit.metallic, fluidMetal(0.0, 1.0 - farJuice), farPool); lit.normal = normalize(mix(lit.normal, lit.geometricNormal, farPool)); lit.translucency *= 1.0 - farPool;
    }
    // v0.1.7 (item 4): under the card's own pools the floor is seen through the liquid, tinted and darker with depth, without a shine of its own (liquid_common.glsl).
    { float under_; lit.albedo *= poolSwallows(worldPosition, whole, under_); lit.roughness = mix(lit.roughness, 1.0, under_); lit.metallic *= 1.0 - under_; }
    lit.occlusion = mix(1.0, s.ao, 0.85) * mix(1.0, 0.95, smoothstep(-0.2, -1.3, sunk));
#ifdef NEAR_DEPTH
    // v0.3.8 (G23): the relief's own small shadows: a little in the shade, all of it in the sun (lighting.glsl multiplies lightingSunOcclusion into the sun); not on water.
    reliefLit = mix(reliefLit, 1.0, puddle); lit.occlusion *= mix(1.0, reliefLit, 0.35); lightingSunOcclusion = reliefLit;
#endif
    // ---- shore track: water ----
    vec2 ripple = vec2(0.0); float scum = 0.0;
    if (puddle > 0.0)
    {
        // Water: muddy, level, with a breath of wind on it; most of its light is the sky's (the metal share stands in for a strong mirror).
        vec2 t = frame.wind.zw * 0.354; float calm = smoothstep(0.35, 0.02, footprint);
        vec2 wave = (vec2(textureLod(NOISE, (wrapped + t * 3.0) / 16.0, 1.0).b, textureLod(NOISE, (wrapped.yx - t * 2.0) / 16.0, 1.0).b) - 0.5) * 0.16 * smoothstep(0.5, 4.0, shore) * smoothstep(1.2, 0.1, footprint);
        ripple = wave + (vec2(textureLod(NOISE, (wrapped + t) / 2.0, 0.0).g, textureLod(NOISE, (wrapped.yx - t) / 2.0, 0.0).g) - 0.5) * (0.11 + 0.05 * step(0.0, shore)) * calm;
        // Shallow water is the mud seen through it, deep water is brown; how much sky it shows is up to the angle it is seen at.
        lit.albedo = mix(lit.albedo, mix(lit.albedo * LOOK(LOOK_SHALLOW_WATER), frame.lookWater.rgb, smoothstep(0.15, 0.9, deep)), puddle); lit.metallic = 0.0; lit.normal = normalize(mix(lit.normal, vec3(ripple.x, 1.0, ripple.y), puddle)); lit.roughness = puddle > 0.5 ? mix(0.08, 0.3, away) : max(lit.roughness, 0.60); lit.occlusion = mix(lit.occlusion, 0.62, puddle); lit.translucency *= 1.0 - puddle; // v0.1.3 (look, #44): metallic 0, the mirror is drawn below (review: this comment had swallowed the occlusion and translucency)
        // Where blood or juice ran into a river or lake: a short coloured plume at the inflow, leaning out from the bank, drawn in streaks downstream and fading (liquid-look W3).
        int plumes = int(lp.plumes.x); float plumeK = 0.0, plumeJuice = 0.0;
        for (int k = 0; k < plumes && k < 64; k++)
        {
            vec4 a = plumeAt[k * 2], b = plumeAt[k * 2 + 1]; float age = lp.step.w - b.x; if (age < 0.0 || age > lp.plumes.y) continue;
            vec2 d = whole - a.xy; if (dot(d, d) > (lp.plumes.z + 8.0) * (lp.plumes.z + 8.0)) continue;
            vec2 dir = b.yz; float along = dot(d, dir), across = dot(d, vec2(-dir.y, dir.x)), life = age / max(lp.plumes.y, 1e-3);
            float reach = lp.plumes.z * sqrt(clamp(life * 3.0, 0.05, 1.0)), width = 1.0 + max(along, 0.0) * 0.35 + age * 0.05;
            float streak = textureLod(NOISE, (whole - dir * age * 0.4) / 5.0 + vec2(across * 0.05, 0.0), 0.0).g;
            float here = smoothstep(reach + 2.0, reach * 0.3, along) * smoothstep(-2.5, 0.5, along) * exp(-across * across / (width * width)) * (0.55 + 0.9 * streak) * (1.0 - life) * a.z;
            if (here > plumeK) { plumeK = here; plumeJuice = step(streak, a.w); }
        }
        plumeK = clamp(plumeK * frame.lookSoakJuice.w, 0.0, 1.0) * puddle;
        if (plumeK > 0.0) { lit.albedo = mix(lit.albedo, mix(frame.lookBlood.rgb, frame.lookJuice.rgb, plumeJuice) * 0.6, plumeK); lit.metallic = max(lit.metallic, plumeK * plumeJuice * frame.lookJuice.w * 0.5); }
        // v0.3.8 (shore, G29): a thin pale scum where the water meets the bank (a ring just inside its edge, crater pools and lakes alike), broken up by a pattern that drifts
        // with the one wind; the bank's own pale (ash drift on dead ground, spores on living), matte, and it hides the mirror. Gone where a pixel is over 0.3 m, and
        // a close-up extra: it follows the close-up share (frame.hero.x), so the wide view never reads it (checker: a pixel at the wide view's focus is under 0.3 m).
        if (frame.lookShore.w > 0.0 && footprint < 0.3 && frame.hero.x > 0.0)
        {
            vec2 drift = wrapped - frame.wind.zw * 0.25;
            float band = smoothstep(0.03, 0.22, puddle) * (1.0 - smoothstep(0.30, 0.75, puddle)), broken = textureLod(NOISE, drift / 1.7, 0.0).r * 0.65 + textureLod(NOISE, drift.yx / 0.45 + 0.3, 0.0).g * 0.35;
            scum = band * smoothstep(0.42, 0.62, broken) * frame.lookShore.w * (1.0 - smoothstep(0.15, 0.3, footprint)) * (1.0 - plumeK) * smoothstep(0.0, 0.5, frame.hero.x);
            lit.albedo = mix(lit.albedo, mix(LOOK(LOOK_ASH_DRIFT), LOOK(LOOK_SPORES), alive) * 0.85, scum); lit.roughness = mix(lit.roughness, 0.85, scum); lit.normal = normalize(mix(lit.normal, lit.geometricNormal, scum));
        }
    }
    // v0.3.8 (shore, G19b): how much the traced mirror looks for the world here: in the near variant on a card with rays, while zoomed in (the hero share), where a pixel
    // is under 6 cm (gone by 12 cm), fading out before the near squares end, on water. Elsewhere 0: the sky and the rim below. The near squares' reach is
    // frame.lookShore2.z (ShoreMirror.NearReach); Ground/GroundPass.cs splits the land at no less than that (the larger of it and the relief's look.soil.nearDepth),
    // so the mirror is gone before the near squares end whatever reach they are given (checker: tied to the squares, not to a second copy of the distance).
    float traced = 0.0;
#if defined(RT) && defined(NEAR_MIRROR)
    if (puddle > 0.3) traced = frame.hero.x * (1.0 - smoothstep(0.06, 0.12, footprint)) * (1.0 - smoothstep(0.8, 1.0, length(worldPosition - frame.camera.xyz) / max(frame.lookShore2.z, 1e-3))) * smoothstep(0.3, 0.45, puddle);
#endif
    // v0.2 (performance, Step 2c): only near the camera. It fades out as a pixel grows from the search's first step (0.35 m) to twice it, where its steps fall within a pixel or two.
    // v0.3.8 (shore, G19b): and where the traced mirror takes over (it shows the rim itself).
    float mirrorNear = (1.0 - smoothstep(0.35, 0.7, footprint)) * (1.0 - traced);
    if (puddle > 0.0 && changeAt.z >= 0.0 && mirrorNear > 0.0)
    {
        // What stands round a shell hole is mirrored in its water: feel along the mirrored ray for the rim.
        vec3 r = reflect(normalize(worldPosition - frame.camera.xyz), vec3(0.0, 1.0, 0.0)); vec2 way = r.xz / max(length(r.xz), 1e-3); float climb = r.y / max(length(r.xz), 1e-3), rim = 0.0;
        for (int i = 0; i < 5; i++) { float d = 0.35 * exp2(float(i) * 0.8); rim = max(rim, smoothstep(-0.08, 0.10, textureLod(changeShape, changeAt + vec3(way * d * changeScale / CHANGE_TEXELS, 0.0), 0.0).r - rise - climb * d)); }
        lit.occlusion *= 1.0 - 0.72 * rim * puddle * mirrorNear;
    }
    // v0.3.8 (speed back, ground P2): everything shade() does not touch is worked out before it (the water's sky and mirror, the moon on it, the cracks' glow, the
    // far wall's light, the unseen fade's weights), so only their sum and two numbers stay alive across shade(), not the surface, the ripples, the scum and the
    // pixel's spread. shade() takes lit as a copy and writes nothing these read (mirrorHit takes no rtBias); the three adds are summed first (rounding only).
    vec3 extra = vec3(0.0);
    if (puddle > 0.0)
    {
        // v0.1.3 (look, playtest #44): water is water, near or far, by day and by night. It mirrors the sky (at least look waterMirror of it, more at a grazing look) and at night
        // the moon: a soft sheen over all of it and a brighter path towards the moon (look.day.lakeMoon x the night, frame.nightSeen.w), so a lake reads as moonlit water, not a pit.
        // v0.3.8 (shore, G19a): the sky it mirrors is the drawn sky (skyMirrored: cloud, smoke columns, stars and the moon's disc; the sun is its highlight in shade()), spread by the pixel and the
        // ripples, so stars stay out of rippled water. The moon's disc is in that sky now, so calm water shows the disc and only rippled water keeps the brighter path
        // (ripples spread the moon into one; so does water seen from far, whose ripples are smaller than a pixel), and the moon is not counted twice.
        // G19b: close up on a card with rays, what stands round the water too (mirror.glsl), from where the eye's ray meets the water's level, not the floor under it.
        vec3 eyeWay = normalize(worldPosition - frame.camera.xyz), v = -eyeWay, nw = normalize(lit.normal), r = reflect(-v, nw);
        float fres = 0.02 + 0.98 * pow(1.0 - max(dot(nw, v), 0.0), 5.0);
        // How far the look is spread: the pixel's own angle, the ripples', and (mirrorSpread) the ripples a pixel over a quarter metre holds and the zoom: no stars and
        // no fine cloud on far water or in the wide view, which saves their sums there.
        float blur = min(length(dfdx), length(dfdy)) / max(length(worldPosition - frame.camera.xyz), 0.1) + length(ripple) * 0.1 + mirrorSpread(footprint);
        vec3 seenWay = normalize(vec3(r.x, max(r.y, 0.02), r.z)), skyIn = skyMirrored(seenWay, blur);
#if defined(RT) && defined(NEAR_MIRROR)
        if (traced > 0.0)
        {
            float level = mix(0.42, 1.60, smoothstep(0.25, 0.75, textureLod(NOISE, wrapped / 64.0, 2.0).g)), flatGround = 1.0 - smoothstep(0.10, 0.22, length(slope)); // as the standing water above
            float waterY = worldPosition.y + max(-sunk - level, 0.0) * flatGround, toFloor = length(worldPosition - frame.camera.xyz), toWater = min((waterY - frame.camera.y) / min(eyeWay.y, -1e-3), toFloor);
            vec3 surface = toWater > 0.0 ? frame.camera.xyz + eyeWay * toWater : vec3(worldPosition.x, waterY, worldPosition.z); // between the eye and the floor it shows
            // The ray (after the screen search misses) only where the water mirrors more than its floor (look waterMirror) by the angle: a low look, first person. Seen
            // steeply it shows its floor's share of whatever it finds, so the search alone does there (checker: from the high camera most missed rays go to the sky).
            float rayK = mix(0.55, 1.0, smoothstep(0.01, 0.05, length(ripple))) * smoothstep(0.25, 1.0, fres / max(frame.lookWater.w, 0.04));
            skyIn = mirrorSeen(surface, seenWay, skyIn, traced, rayK, lightingNoise(gl_FragCoord.xy));
        }
#endif
        vec3 mirror = skyIn * max(fres, frame.lookWater.w) * lit.occlusion * (1.0 - 0.8 * scum);
        float toMoon = max(dot(r, frame.moonDirection.xyz), 0.0);
        vec3 moon = frame.moonColour.rgb * frame.moonColour.w * frame.nightSeen.w * (0.4 + 0.6 * pow(toMoon, 8.0) + 2.0 * pow(toMoon, 64.0) * max(smoothstep(0.01, 0.05, length(ripple)), smoothstep(0.3, 0.9, footprint))) * (1.0 - 0.8 * scum);
        extra = (mirror + moon) * hazeKeep(worldPosition) * puddle; // v0.2 (Step 2a): through the haze (was hazed(x) - hazed(0), the same)
    }
    if (crack > 0.0) extra += LOOK(LOOK_GLOW_CRACK) * crack * (1.0 - puddle) * hazeKeep(worldPosition); // the glow, through the haze (v0.2, Step 2a: was hazed(x) - hazed(0), the same)
    // Sunlight from the far wall of a hole, which no shadow map knows: without it every crater is a black disc.
    float down = smoothstep(-0.05, -0.9, sunk); if (down > 0.0) extra += lit.albedo * (1.0 - 0.8 * puddle) * s.ao * frame.sunColour.rgb * LOOK(LOOK_WALL_LIGHT) * 0.085 * down;
    // The land nobody has seen, darker and grey: its weight and dimming, for after shade().
    float unseenK = seen < 1.0 ? (1.0 - seen) * mix(pc.misc.y, smoothstep(0.0, 0.3, pc.misc.y), beyond) : 0.0, unseenDim = 1.0 - 0.8 * beyond;
    rtBias = rtGroundBias(worldPosition); // RT
#ifdef BLOCK_SUN
    if (block > 1.5) // v0.3.11: shade() then traces none. The helpers must run blockSun (it takes slopes) but skip the smoke and the clouds, as sunShadow does
    {
        float given = blockSun(worldPosition, normalize(lit.geometricNormal), dfdx, dfdy, block, lightingNoise(gl_FragCoord.xy));
        lightingSunGiven = lightingHelper() ? given : given * volumeSunTransmittance(worldPosition) * cloudShade(worldPosition);
    }
#endif
    vec3 colour = shade(lit, worldPosition) + extra;
    if (unseenK > 0.0) colour = mix(colour, dot(colour, vec3(0.3, 0.6, 0.1)) * LOOK(LOOK_UNSEEN) * unseenDim, unseenK);
    outColour = vec4(colour, 1.0);
}
