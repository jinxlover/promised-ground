#version 450

// Shapes and shades one particle; output is premultiplied (sparks: alpha 0, so they add light).
// Shapes: sparks a soft hot core brightest at the head; spray (fingers, snow spikes) a tapered ribbon with a ragged
// wobbling edge and a fat tip, the root glowing from the fire for a moment; grains small hard dots; clods lumpy discs
// lit through a tumbling fake normal (once landed: base sunk, with a contact shadow and earth crumbs on the snow);
// snow puffs soft lumpy balls; flakes soft discs.
// Then: soft fade where it meets the scene (no hard cut lines), and hidden behind dark smoke (SceneTargets.VolumeDepth
// g/b: smoke that is not glowing), so a spark inside the hot core shows but not one behind dense smoke.
#include "lighting.glsl"
#include "particle_common.glsl"

layout(set = 1, binding = 2) uniform sampler2D sceneDepth;
layout(set = 1, binding = 3) uniform sampler2D volumeDepth;

layout(location = 0) in vec2 vPix;
layout(location = 1) flat in vec4 vSeg;
layout(location = 2) flat in vec4 vRad;
layout(location = 3) flat in vec4 vColour;
layout(location = 4) flat in vec4 vParams;
layout(location = 5) flat in vec3 vSun;
layout(location = 6) flat in vec3 vAmb;
layout(location = 7) flat in vec3 vRight;
layout(location = 8) flat in vec3 vUp;
layout(location = 9) flat in vec3 vBack;
layout(location = 10) flat in vec4 vGround;    // landed clod: contact px xy, lump distance, contact distance
layout(location = 11) flat in vec4 vGroundInv; // px offset -> ground offset in clod sizes (2x2, by columns)
layout(location = 12) flat in vec4 vShadow;    // sun shadow offset on the ground (clod sizes), size (m)

layout(location = 0) out vec4 outColour;

float hash1(float x) { return fract(sin(x * 127.1 + 311.7) * 43758.5453); }

// Smooth 1D value noise, 0..1.
float noise1(float x)
{
    float i = floor(x), f = fract(x);
    return mix(hash1(i), hash1(i + 1.0), f * f * (3.0 - 2.0 * f));
}

// Sphere normal at disc offset o (-1..1, screen y down), in world space.
vec3 discNormal(vec2 o)
{
    float z = sqrt(max(1.0 - dot(o, o), 0.04));
    return normalize(vRight * o.x - vUp * o.y + vBack * z);
}

// A clod's outline: a lumpy, stretched disc turned by its tumble. Returns the cover; q is the offset on the unit
// disc (for the fake normal), rr the local radius in pixels.
float clodShape(vec2 o, float rH, float seed, float spin, out vec2 q, out float rr)
{
    float cs = cos(spin), sn = sin(spin);
    vec2 t = vec2(cs * o.x + sn * o.y, -sn * o.x + cs * o.y);
    float stretch = 1.0 + 0.5 * fract(seed * 0.1371);
    t.x /= stretch;
    float ang = atan(t.y, t.x);
    float lump = 1.0 + 0.16 * sin(3.0 * ang + seed) + 0.1 * sin(5.0 * ang + 2.0 * seed) + 0.06 * sin(9.0 * ang - seed);
    rr = rH * 0.8 * lump / sqrt(stretch);
    q = o / max(rr * sqrt(stretch), 0.5);
    return clamp(rr - length(t) + 0.5, 0.0, 1.0);
}

// Premultiplied "a over b".
vec4 over(vec4 a, vec4 b) { return a + b * (1.0 - a.a); }

// How much of a particle at depth dFrag shows through the dark smoke of one VolumeDepth texel (g/b: 15% / 65%).
float darkSeen(vec4 vd, float dFrag, float near)
{
    if (vd.g <= 0.0)
        return 1.0;
    float ds = near / vd.g;
    float dh = vd.b > 0.0 ? near / vd.b : 1e9;
    return dFrag <= ds ? 1.0
         : dFrag <= dh ? mix(1.0, 0.3, (dFrag - ds) / max(dh - ds, 1e-3))
         : 0.3 * exp(-(dFrag - dh) / 0.6);
}

void main()
{
    vec2 p = vPix;
    vec2 ts = vSeg.xy, hs = vSeg.zw;
    float rT = vRad.x, rH = vRad.y;
    int kind = int(vRad.w + 0.5);
    vec2 d = hs - ts;
    float l2 = dot(d, d);
    float s = l2 > 1e-4 ? clamp(dot(p - ts, d) / l2, 0.0, 1.0) : 1.0;
    float dist = length(p - (ts + d * s));
    float r = mix(rT, rH, s);
    float seed = vParams.w * 97.3;
    vec3 albedo = vColour.rgb;
    vec3 l = frame.sunDirection.xyz;

    float cover;
    vec3 rgb;
    bool additive = false;
    if (kind == KIND_SPARK)
    {
        // Hot core with a soft glow round it; the burning head brightest, cooling toward the tail.
        float core = 1.0 - smoothstep(r * 0.3, r + 0.8, dist);
        cover = core;
        rgb = albedo * vParams.z * mix(0.22, 1.0, s * s);
        additive = true;
    }
    else if (kind == KIND_FINGER || kind == KIND_SNOWSPIKE || kind == KIND_FLAME)
    {
        // Spray (and flame tongues): a soft, granular streak. Streak coordinates: a along the flight from the tail,
        // c across it. A streak shorter than a pixel is a disc at the head (no axis to fill the quad with).
        float lenPx = sqrt(l2);
        vec2 ax = lenPx > 1.0 ? d / lenPx : vec2(1.0, 0.0);
        vec2 across = vec2(-ax.y, ax.x);
        float a = dot(p - ts, ax), c = dot(p - ts, across);
        if (lenPx <= 1.0)
        {
            a = 1.0;
            c = length(p - hs);
        }
        float L = max(lenPx, 1.0);
        float su = a / L; // unclamped: < 0 behind the root, > 1 past the tip
        float sc = clamp(su, 0.0, 1.0);
        float rad = mix(rT, rH, sc);
        if (kind == KIND_FLAME)
            c -= sin(sc * 4.2 + seed) * rH * 0.8 * sc; // the tongue curls toward its tip
        // Rounded (elliptic) ends, never a straight cut or a linear wedge.
        float endT = clamp(-su * L / max(rT * 1.5, 1.0), 0.0, 1.0);
        float endH = clamp((su - 1.0) * L / max(rH * 1.1, 1.0), 0.0, 1.0);
        rad *= sqrt(max(1.0 - endT * endT, 0.0)) * sqrt(max(1.0 - endH * endH, 0.0));
        float along = sc * L / max(rH, 1.0);
        float sideSign = sign(c);
        float wob = noise1(along * 2.2 + seed + sideSign * 7.3);
        float rr = rad * (0.72 + 0.45 * wob);
        // Soft edge, a good part of the radius wide.
        // How big the streak is on screen: small ones are solid spikes, big ones (near views) clumpy and grainy.
        float big = smoothstep(18.0, 60.0, rH);
        // Soft edge: narrow while the streak is small (a crisp, dark spike), half the radius when it is big.
        float bodyCover = clamp((rr - abs(c)) / max(rr * mix(0.18, 0.5, big), 1.0) + mix(0.5, 0.3, big), 0.0, 1.0);

        // Granular body: two staggered layers of soft dots in streak space.
        float cs = max(rH * 0.24, 1.2);
        float grains = 0.0;
        for (int layer = 0; layer < 2; layer++)
        {
            vec2 g = vec2(a, c) / cs + float(layer) * vec2(0.5, 0.37);
            vec2 cell = floor(g);
            float k = seed + float(layer) * 17.0;
            float h1 = hash1(dot(cell, vec2(12.9898, 78.233)) + k);
            float h2 = hash1(dot(cell, vec2(39.3468, 11.135)) + k * 1.37);
            float h3 = hash1(dot(cell, vec2(73.156, 52.235)) + k * 0.71);
            vec2 centre = 0.12 + 0.76 * vec2(h2, h3);
            float rd = cs * (0.14 + 0.5 * h1 * h1);
            float q = length((fract(g) - centre) * cs);
            grains = max(grains, (1.0 - smoothstep(rd * 0.3, rd, q)) * step(0.3, h3));
        }
        // Long fast streaks keep a streaky, motion-blurred core; short slow ones (and every tip) are only grains.
        float stretch = L / max(rH, 1.0);
        float lines = noise1(c / max(rH * 0.18, 0.7) + seed * 1.9);
        float streaky = smoothstep(1.5, 4.0, stretch) * (1.0 - smoothstep(0.75, 1.1, su));
        // A thin continuous haze of fine earth under the grains, densest along the middle of the streak.
        float core = 1.0 - smoothstep(0.35, 1.0, abs(c) / max(rr, 1e-3));
        // The haze is broken into 2D clumps (along and across), so a wide streak never reads as a flat plank.
        float clump = 0.5 * (noise1(a / max(rH * 0.9, 1.0) + seed * 0.61) + noise1(c / max(rH * 0.45, 1.0) + seed * 2.9));
        // Seen from afar (a few pixels wide) the grains are sub-pixel: the haze carries the spike there.
        float haze = mix(0.85, 0.65, smoothstep(5.0, 22.0, rH));
        float loose = max(grains * 0.85, haze * core * (0.55 + 0.45 * clump) * (0.75 + 0.25 * lines));
        float density = mix(loose, (0.65 + 0.35 * lines) * (0.75 + 0.25 * grains) * (0.7 + 0.3 * clump), streaky);
        // A few pixels wide (wide and medium views) the grain pattern cannot show: draw the spray as a solid streaky
        // spike, which is what gives the blast its spiky silhouette there.
        // Up to blast-close-up size (radius below ~12 px, fading out by ~45 px) a finger is a thick, dark, almost
        // solid spike with a soft ragged edge; the clumps and grains take over only when it is big on screen, so a
        // near streak is never a flat plank and a distant one never a faint speckle.
        // Smooth (no stripes across it) and denser at the root than the tip: a tapered soft streak, not a stick.
        float solid = 0.9 * (0.95 + 0.05 * lines) * (1.0 - smoothstep(0.6, 1.15, abs(c) / max(rr, 1e-3)))
                    * (1.0 - 0.7 * smoothstep(0.85, 1.15, su));
        density = mix(max(solid, density), density, big);
        cover = bodyCover * density * mix(1.0, 0.4, smoothstep(0.25, 1.0, sc));
        // A few loose grains just past the tip.
        float past = smoothstep(0.95, 1.1, su) * (1.0 - smoothstep(1.2, 1.5, su));
        // (only within the quad's margin past the head, so they are never cut off by its straight end)
        cover = max(cover, grains * past * step(abs(c), rH * 0.9) * step((su - 1.0) * L, rH * 1.25) * 0.8);

        if (kind == KIND_FLAME)
        {
            // Emissive tongue: yellow-white root, orange to dull red tip, flickering along its length.
            vec3 hot = mix(vec3(1.0, 0.25, 0.05), vec3(1.0, 0.72, 0.35), pow(1.0 - sc, 1.5));
            cover = bodyCover * (0.55 + 0.45 * lines);
            rgb = hot * albedo * vParams.z * (0.6 + 0.4 * noise1(along * 1.3 + seed * 2.0));
            additive = true;
        }
        else
        {
            float body = 1.0 - abs(c) / max(rr, 1e-3);
            vec3 n = normalize(vUp * 0.6 + vBack * 0.8 + vRight * (sideSign * (1.0 - body) * 0.6));
            float nl = max(dot(n, l), 0.0);
            float blotch = noise1(a / max(rH * 0.7, 1.0) + seed * 0.37 + floor(c / max(rH * 0.5, 1.0)) * 3.1);
            float shade = (0.65 + 0.6 * blotch) * mix(0.75, 1.0, smoothstep(0.0, 0.5, body));
            rgb = albedo * shade * (vSun * (0.25 + 0.5 * nl) + vAmb * 0.75);
            // The root glows orange from the fire for a moment after the burst.
            vec3 fire = kind == KIND_FINGER ? vec3(1.0, 0.45, 0.12) : vec3(1.0, 0.7, 0.45);
            rgb += fire * vParams.z * pow(1.0 - sc, 3.0);
        }
    }
    else if (kind == KIND_GRAIN)
    {
        cover = clamp(r - dist + 0.5, 0.0, 1.0);
        rgb = albedo * (vSun * 0.7 + vAmb);
    }
    else if (kind == KIND_CLOD || kind == KIND_CLOD_LANDED)
    {
        vec2 o = p - hs;
        vec2 q;
        float rr;
        cover = clodShape(o, rH, seed, vParams.y, q, rr);
        vec3 n = discNormal(q);
        // Facets that turn with the tumble.
        float sp = vParams.y;
        n = normalize(n + 0.4 * vec3(sin(sp * 1.3 + q.x * 3.7 + seed), cos(sp + q.y * 3.9), sin(sp * 0.7 + q.x * 2.9 - q.y * 2.3)));
        float nl = max(dot(n, l), 0.0);
        rgb = albedo * (vSun * nl * 1.15 + vAmb * (0.55 + 0.45 * n.y));
        if (kind == KIND_CLOD_LANDED)
        {
            // Lying in the snow: the base is sunk; round it on the ground a dark contact ring, a soft shadow cast
            // away from the sun, a trodden smear and a ragged splash of earth crumbs.
            float near = frame.skyColour.w;
            float zs = texelFetch(sceneDepth, ivec2(gl_FragCoord.xy), 0).r;
            float dScene = zs > 0.0 ? near / zs : 1e9;
            float size = vShadow.z;
            vec3 snowShade = vec3(0.04, 0.06, 0.11) * vAmb; // blends toward a deep blue: a cool contact shadow

            // Sunk base: the side toward the contact point (lower on screen) is under the snow, so the contact
            // shade shows there instead.
            vec2 down = vGround.xy - hs;
            vec2 dn = dot(down, down) > 1e-6 ? normalize(down) : vec2(0.0, 1.0);
            float side = dot(o, dn) / max(rr, 0.5) + 0.3 * (noise1(atan(o.y, o.x) * 3.0 + seed) - 0.5);
            cover *= 1.0 - 0.9 * smoothstep(0.3, 0.85, side);
            // The lump shows over the ground right round it, but not through anything clearly in front.
            cover *= clamp((dScene - vGround.z + 0.6 * size) / 0.06, 0.0, 1.0);
            vec4 lump = vec4(rgb, 1.0) * cover;

            vec2 g = mat2(vGroundInv.xy, vGroundInv.zw) * (p - vGround.xy); // ground offset in clod sizes
            float rg = length(g);
            float ga = atan(g.y, g.x);
            // Only on the ground patch itself (not on a soldier in front or the far side of a trench).
            float tol = 1.6 * size * (rg + 0.3) + 0.08;
            float onGround = 1.0 - smoothstep(tol, tol * 1.6, abs(dScene - vGround.w));
            float ao = 0.7 * exp(-pow(max(rg - 0.4, 0.0), 2.0) * 4.5);
            float sl = length(vShadow.xy);
            vec2 sd = sl > 1e-3 ? vShadow.xy / sl : vec2(1.0, 0.0);
            vec2 sg = g - vShadow.xy;
            float along = dot(sg, sd), across = dot(sg, vec2(-sd.y, sd.x));
            // (In shade already, the colour it darkens toward is the shade round it, so no sun test is needed.)
            float castShade = 0.7 * exp(-(along * along / (0.4 + sl) + across * across / 0.3));
            float shade = 1.0 - (1.0 - ao) * (1.0 - castShade);
            // A trodden smear of earth and snow right round the base, broken up all round.
            float smear = 0.3 * exp(-rg * rg * 1.6) * (0.5 + 0.5 * noise1(ga * 3.0 + seed * 1.3));
            // Crumbs: soft dots on a jittered grid, out to a ragged reach (only where they would be a few pixels).
            float reach = 0.8 + 0.9 * noise1(ga * 1.6 + seed * 3.1);
            vec2 gc = g / 0.2 + seed;
            vec2 cell = floor(gc);
            float h1 = hash1(dot(cell, vec2(12.9898, 78.233)) + seed);
            float h2 = hash1(dot(cell, vec2(39.3468, 11.135)) + seed * 1.37);
            float h3 = hash1(dot(cell, vec2(73.156, 52.235)) + seed * 0.71);
            float cr = 0.1 + 0.25 * h1;
            float dc = length(fract(gc) - (0.25 + 0.5 * vec2(h2, h3)));
            float crumb = (1.0 - smoothstep(cr * 0.5, cr, dc)) * step(0.5, h3)
                        * (1.0 - smoothstep(reach * 0.75, reach, rg)) * smoothstep(0.3, 0.5, rg) * smoothstep(3.0, 9.0, rH);
            vec3 earth = albedo * (vSun * 0.35 + vAmb * 0.7);
            vec4 ground = over(vec4(earth, 1.0) * crumb * 0.9,
                               over(vec4(mix(snowShade, earth, 0.5), 1.0) * smear, vec4(snowShade, 1.0) * shade));
            vec4 sum = over(lump, ground * onGround);
            cover = sum.a;
            rgb = sum.rgb / max(sum.a, 1e-4);
        }
    }
    else if (kind == KIND_SNOWPUFF)
    {
        vec2 o = (p - hs) / max(rH, 0.5);
        float ang = atan(o.y, o.x);
        float rad = length(o) / (0.8 + 0.25 * noise1(ang * 2.5 + seed));
        float fluff = noise1(ang * 4.0 + rad * 3.0 + seed * 1.7);
        cover = exp(-rad * rad * 3.2) * smoothstep(1.2, 0.3, rad) * (0.65 + 0.35 * fluff);
        vec3 n = discNormal(o * 0.8);
        float nl = max(dot(n, l), 0.0);
        rgb = albedo * (vSun * (0.4 + 0.6 * nl) + vAmb);
    }
    else
    {
        // Flake.
        float rad = length(p - hs) / max(rH, 0.5);
        cover = 1.0 - smoothstep(0.3, 1.0, rad);
        rgb = albedo * (vSun * 0.75 + vAmb);
    }
    // (Alpha above 1 firms up a soft shape's core, as rocket trails use; the cover itself never passes 1.)
    cover = min(cover * vColour.a * vRad.z, 1.0);

    // Soft contact with the scene, then the smoke in front.
    float near = frame.skyColour.w;
    // (A landed clod's quad sits nearer than its ground patch: its own distance is the lump's, and it has already
    // been tested against the scene.)
    bool landed = kind == KIND_CLOD_LANDED;
    float dFrag = landed ? vGround.z : near / max(gl_FragCoord.z, 1e-7);
    ivec2 px = ivec2(gl_FragCoord.xy);
    float zs = texelFetch(sceneDepth, px, 0).r;
    float dScene = zs > 0.0 ? near / zs : 1e9;
    float softRange = kind == KIND_SNOWPUFF ? 0.8 : kind == KIND_FLAKE ? 0.25 : 0.06;
    if (!landed)
        cover *= clamp((dScene - dFrag) / softRange, 0.0, 1.0);
    // Most of a streak's quad is empty margin: skip the filtered smoke test there.
    if (cover < 0.002)
        discard;
    vec4 vd = texelFetch(volumeDepth, px, 0);
    // The smoke test is filtered over a small disc of pixels (like percentage-closer shadow filtering). Where a
    // smoke lump's depth changes steeply on screen (near its edge) and a streak's depth hardly changes along it,
    // the 15% and 65% depths cross the streak in two straight lines a few pixels apart: unfiltered, a square cut
    // with a lighter parallelogram step. Filtered (centre plus 8 taps out to 7 px, turned per pixel and frame), the
    // streak fades into the smoke over about 2 x 7 px instead.
    // Inside smoke every tap agrees, so nothing behind dense smoke shows through. A tap on something nearer than the
    // particle (a crate, the ground) is skipped: its march stopped there and says nothing about smoke further away.
    float seen = darkSeen(vd, dFrag, near), seenW = 1.0;
    float spin = lightingNoise(gl_FragCoord.xy) * 6.2831853;
    ivec2 maxPx = ivec2(frame.screen.xy) - 1;
    for (int k = 0; k < 8; k++)
    {
        float rad = 7.0 * sqrt((float(k) + 0.5) / 8.0);
        float ang = float(k) * 2.3999632 + spin;
        ivec2 q = clamp(px + ivec2(round(vec2(cos(ang), sin(ang)) * rad)), ivec2(0), maxPx);
        float zq = texelFetch(sceneDepth, q, 0).r;
        if (zq > 0.0 && near / zq < dFrag)
            continue;
        seen += darkSeen(texelFetch(volumeDepth, q, 0), dFrag, near);
        seenW += 1.0;
    }
    cover *= seen / seenW;
    // A glowing core can end the march before any dark smoke is counted (vd.g = 0): debris and flakes behind the
    // fireball itself (r = where the volume turns half opaque) fade too, with a margin; sparks shine through it.
    if (vd.r > 0.0 && kind != KIND_SPARK && kind != KIND_FLAME)
    {
        float dv = near / vd.r;
        // Spray fingers start inside the fireball: their inner part stays half visible over its glow (as in the
        // reference, dark spikes cross the fire); loose debris and flakes behind it are hidden.
        bool spray = kind == KIND_FINGER || kind == KIND_SNOWSPIKE;
        cover *= spray ? mix(1.0, 0.55, smoothstep(1.0, 3.5, dFrag - dv)) : mix(1.0, 0.12, smoothstep(0.4, 1.6, dFrag - dv));
    }
    if (cover < 0.002)
        discard;
    outColour = additive ? vec4(rgb * cover, 0.0) : vec4(rgb * cover, cover);
}
