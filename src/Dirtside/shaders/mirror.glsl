// v0.3.8 (shore, G19b): what water and pools mirror close up: the world round them, not only the sky. Included by ground.frag (its near variant,
// ground_mirror.frag, is the one that looks) and liquid_surface.frag, after lighting.glsl. On a card with rays only; without, a mirror shows the sky (skySeen), a
// hardware path, not a setting.
// In this order, per pixel:
//   1. last frame's finished picture (the TAA history) searched along the mirrored ray against last frame's half-size depth, through last frame's lens
//      (frame.prevViewProj). From our high camera what stands behind a puddle was on screen just above it, so most of what water mirrors is found here,
//      textured and lit as it was drawn. 8 steps (x the quality's step scale, frame.hero.w), denser near the water, then 4 halvings where it went behind.
//   2. not found there (it left the picture, or passed behind something nearer, or nothing within reach): one ray (mirrorHit, rt.glsl) out to
//      look.shore.mirrorReach, no shadow ray: what it meets takes its flat colour, lit by the sky's fill and the lamps and fires near it, and its own glow.
//      A flat colour in a sharp mirror would read as a blob, so the caller weighs it down where the water is calm (rayK).
//   3. nothing: the sky (the caller's skyMirrored).
// The caller says how much the ray may show (rayK); at 0 no ray is cast: a missed search shows the sky.
// Render/ShoreMirror.cs binds the pictures (rt.glsl shoreHistory, shoreDepth); frame.lookShore2.x is 1 only when they are last frame's of this same view.
#ifndef MIRROR_GLSL
#define MIRROR_GLSL

#ifdef RT
// Last frame's picture at a point in the world: where it was in the picture (uv), how far from the eye (w, m), and how far the drawn surface there was.
vec2 mirrorBefore(vec3 p, out float far, out float drawn)
{
    vec4 c = frame.prevViewProj * vec4(p, 1.0); far = c.w;
    vec2 uv = c.xy / max(c.w, 1e-4) * 0.5 + 0.5; ivec2 size = textureSize(shoreDepth, 0);
    drawn = texelFetch(shoreDepth, clamp(ivec2(uv * vec2(size)), ivec2(0), size - 1), 0).r;
    return uv;
}

// 1. The search in last frame's picture. o: where the ray leaves the mirror, r: the mirrored ray (unit), reach (m), jit 0..1 (where each pixel's steps fall, new
// each frame, so TAA fills between them). The answer: how much to believe 'colour' (0: not found; fading out near the picture's edges).
float mirrorScreen(vec3 o, vec3 r, float reach, float jit, out vec3 colour)
{
    colour = vec3(0.0);
    int steps = int(8.0 * max(frame.hero.w, 1.0) + 0.5);
    float before = 0.0;
    for (int i = 1; i <= steps; i++)
    {
        float s = (float(i) - jit) / float(steps), t = reach * s * s, far, drawn;
        vec2 uv = mirrorBefore(o + r * t, far, drawn);
        if (far < 0.1 || any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return 0.0; // left the picture: the ray decides
        if (far > drawn)
        {
            // It went behind what was drawn there: where, between the last two steps; then, did it go into that surface or pass behind something nearer?
            float a = before, b = t;
            for (int k = 0; k < 4; k++) { float m = 0.5 * (a + b), mf, md; mirrorBefore(o + r * m, mf, md); if (mf > md) b = m; else a = m; }
            float hf, hd; vec2 huv = mirrorBefore(o + r * b, hf, hd);
            if (hf - hd > 0.3 + 0.03 * hf + (b - a)) return 0.0; // behind something nearer: what stands there was hidden last frame
            colour = textureLod(shoreHistory, huv, 0.0).rgb;
            vec2 edge = min(huv, 1.0 - huv);
            return smoothstep(0.0, 0.06, min(edge.x, edge.y));
        }
        before = t;
    }
    return 0.0; // nothing in the picture within reach
}

// 2. The ray. Whether it met something; its light if so (flat colour, the sky's fill by the way it faces, the point lights near it, its own glow, as the ambient
// pass's bounce light finds things, without the sun's shadow ray).
vec3 mirrorRay(vec3 o, vec3 r, float reach, out bool found)
{
    vec3 at; vec4 tone;
    found = mirrorHit(o, r, reach, at, tone);
    if (!found) return vec3(0.0);
    bool ground = tone.a < 0.0; vec3 back = -r, faces = ground ? normalize(vec3(0.0, 1.0, 0.0) + back * 0.5) : back;
    vec3 light = mix(frame.groundColour.rgb, frame.skyColour.rgb, faces.y * 0.5 + 0.5);
    for (uint bits = pointLightsAt(at); bits != 0u; bits &= bits - 1u)
    {
        int i = findLSB(bits); vec4 lp = frame.pointLights[i * 2]; vec3 to = lp.xyz - at; float d2 = dot(to, to);
        if (d2 >= lp.w * lp.w) continue;
        float window = clamp(1.0 - pow(d2 / (lp.w * lp.w), 2.0), 0.0, 1.0); vec3 l = to * inversesqrt(max(d2, 1e-4));
        light += frame.pointLights[i * 2 + 1].rgb * (window * window / (d2 + 1.0) * (ground ? max(dot(faces, l), 0.0) : 0.25 + 0.25 * dot(back, l)));
    }
    vec3 colour = tone.rgb * light + vec3(1.0, 0.45, 0.14) * max(tone.a, 0.0); // what burns glows as rt_ambient.comp's AMB_GLOW
    return min(colour, vec3(6.0 / max(frame.lookFog.z, 0.1))); // one ray a pixel: no speck brighter than six times white for TAA to smear
}
#endif

// What a mirror at o sees along r (unit): 'sky' where nothing is found. k 0..1: how much to look for the world (the caller's gates: the hero share, the pixel's size,
// the distance from the eye; 0: the sky only, nothing traced). rayK 0..1: how much a ray's flat colour may show. jit 0..1: new each pixel and frame.
vec3 mirrorSeen(vec3 o, vec3 r, vec3 sky, float k, float rayK, float jit)
{
#ifdef RT
    if (k <= 0.0 || frame.lookShore.y <= 0.0) return sky;
    vec3 found = vec3(0.0); float sure = 0.0;
    if (frame.lookShore2.x > 0.5) sure = mirrorScreen(o, r, frame.lookShore.y, jit, found);
    if (sure < 1.0)
    {
        vec3 other = sky;
        if (rayK > 0.0) { bool hit; vec3 met = mirrorRay(o, r, frame.lookShore.y, hit); if (hit) other = mix(sky, met, rayK); }
        found = mix(other, found, sure);
    }
    return mix(sky, found, k);
#else
    return sky;
#endif
}
#endif
