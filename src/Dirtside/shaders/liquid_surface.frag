#version 450
// The liquid's surface (Build 5, liquid-look W3): red blood and purple, metallic, shimmering bug juice, level where it stands, rippling where it runs. Where red and purple meet
// they lie in marbled streaks, never brown. It thickens as it ages: the shine dulls and the shimmer halves.
// v0.1.7 (item 4, the owner: "These are full pools of liquid but they visually read as empty or painted holes, because the liquid inside is too opaque"): a pool is seen
// through. Two parts, drawn over the ground (premultiplied):
//   the body: a cloud in the liquid that hides the floor more the deeper it is and the flatter it is seen (look.liquid bloodMurk, juiceMurk), lit as a thick liquid. The
//     floor under it was already drawn dimmed and tinted by the depth over it (liquid_common.glsl poolSwallows), so at the edge and in the shallows the crater floor shows
//     through, and the pool goes dark where it is deep.
//   the surface: a mirror of the sky, the sun and the lamps (Fresnel: faint seen from above, strong at a low angle), with small ripples the wind raises (look.liquid ripple,
//     the one wind of frame.wind), slow swells, ripples where it runs, and a meniscus where it meets the ground: the surface curls up there and catches the light.
// No bands: the colour follows the depth smoothly, and the juice's shimmer follows drifting patches, not the depth.
#include "liquid_look.glsl"
#include "liquid_common.glsl"
// v0.3.8 (shore, G19b)
#include "mirror.glsl"
layout(location = 0) in vec3 world;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 liquid;
layout(location = 3) in vec2 map;
layout(location = 0) out vec4 o;

void main()
{
    float depth = liquid.x; if (depth <= 0.0) discard;
    float t = lp.origin.z, speed = liquid.w, age = liquid.z;
    float set_ = smoothstep(lp.rules.x, lp.rules.y, age);
    float juice = marbled(liquid.y, map, t, age * 60.0), human = 1.0 - juice;
    vec3 geo = normalize(normal), v = normalize(frame.camera.xyz - world);

    // ---- The surface's shape. Ripples where it runs, slow swells where it stands, small wind ripples (gone where a pixel is wider than they are); all go flat as it sets.
    vec2 flow = vec2(lnoise(map * 3.1 + vec2(t * 0.6 * speed, 0.0), 11u), lnoise(map * 3.1 + vec2(0.0, t * 0.6 * speed) + 17.0, 13u)) - 0.5;
    vec2 swell = vec2(lnoise(map * 0.9 + t * 0.05, 15u), lnoise(map * 0.9 - t * 0.04 + 7.0, 19u)) - 0.5;
    vec2 mapX = dFdx(map), mapY = dFdy(map); float pixel = max(length(mapX), length(mapY)); // metres a pixel
    vec2 air = map - frame.wind.zw * 0.45; // the wind's ripples travel with it
    vec2 breeze = (vec2(lnoise(air * 6.0, 29u), lnoise(air.yx * 6.0 + 3.0, 31u)) - 0.5) + (vec2(lnoise(air * 15.0 + 9.0, 37u), lnoise(air.yx * 15.0 - 5.0, 41u)) - 0.5) * 0.5;
    float breezeK = frame.lookFilm.w * (1.0 - 0.85 * set_) * (1.0 - smoothstep(0.02, 0.09, pixel));
    vec3 n = normalize(geo + vec3(flow.x, 0.0, flow.y) * clamp(speed * 0.8, 0.0, 0.35) * (1.0 - set_) + vec3(swell.x, 0.0, swell.y) * 0.06 * (1.0 - 0.6 * set_)
                       + vec3(breeze.x, 0.0, breeze.y) * breezeK);
    // The meniscus: within a centimetre or two of the edge the surface curls up against the ground, its normal leaning toward the deep side, so the rim catches the light.
    vec2 slopeOnScreen = vec2(dFdx(depth), dFdy(depth)); mat2 j = mat2(mapX, mapY);
    vec2 deeper = abs(determinant(j)) > 1e-12 ? inverse(transpose(j)) * slopeOnScreen : vec2(0.0); // the depth's slope over the map
    // The depth is spread linearly over a whole cell (25 cm, more far off), so the rim is measured as metres to the edge (depth over its slope), not as depth, and it fades
    // out where a pixel is wider than a few centimetres (it is too small to see there; drawn wider it would ring far pools with a bright halo).
    float slope = length(deeper), toEdge = slope > 1e-4 ? depth / slope : 1e3;
    float rim = (1.0 - smoothstep(0.0, max(0.02, pixel), toEdge)) * (1.0 - smoothstep(0.03, 0.12, pixel));
    if (dot(deeper, deeper) > 1e-8) { vec2 way = normalize(deeper); n = normalize(n + vec3(way.x, 0.0, way.y) * rim * 0.55); }
    float nv = max(dot(n, v), 1e-3);

    // ---- The body: how much of the floor its cloud hides, and its own colour (thin at the edge, deep red or violet further in, smoothly).
    float slant = 1.0 / max(sqrt(max(1.0 - (1.0 - nv * nv) / 1.77, 0.0)), 0.3); // the eye's way through it, bent steeper as it enters
    float murk = max(mix(frame.lookPoolJuice.w, frame.lookPoolBlood.w, human), 0.005);
    float cover = (1.0 - exp(-depth * slant / murk)) * smoothstep(0.0, 0.004, depth);
    vec3 albedo, through; fluidColour(1.0 - exp(-depth / murk), 0.0, human, albedo, through);
    vec3 l = frame.sunDirection.xyz; float nl = dot(n, l);
    float shadow = sunShadow(world, geo, lightingNoise(gl_FragCoord.xy)), ao = texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r;
    vec3 irradiance = mix(frame.groundColour.rgb * 0.5, frame.skyColour.rgb, n.y * 0.5 + 0.5);
    vec3 body = albedo * (frame.sunColour.rgb * shadow * max(l.y, 0.0) * 0.9 + irradiance * ao);
    body += through * frame.sunColour.rgb * shadow * (0.55 * pow(max(dot(-v, l), 0.0), 4.0) + 0.06); // light through it toward a low sun
    for (uint bits = pointLightsAt(world); bits != 0u; bits &= bits - 1u)
    {
        int i = findLSB(bits); vec4 at = frame.pointLights[i * 2]; vec3 d = at.xyz - world; float d2 = dot(d, d);
        if (d2 > at.w * at.w) continue;
        float w = 1.0 - (d2 * d2) / (at.w * at.w * at.w * at.w);
        body += albedo * frame.pointLights[i * 2 + 1].rgb * w * w / (d2 + 1.0) * 0.8;
    }

    // ---- The surface: a mirror. Blood and fresh juice as wet glass (juice's mirror tinted and shimmering, more so where it is deep); dull once set.
    float rough = fluidRough(0.0, set_, human), film = fluidFilm(0.0, set_, human), metal = fluidMetal(0.0, human) * mix(0.3, 1.0, cover);
    float filmThick = lnoise(map * 1.7 + vec2(t * 0.08), 23u) * 1.5 + lnoise(map * 0.45 - vec2(t * 0.03, -t * 0.02), 25u) * 1.2 + speed * t * 0.15; // patches, never the depth's contours
    vec3 tint = mix(vec3(1.0), filmTint(nv, filmThick) * 1.6, clamp(film, 0.0, 1.0));
    vec3 f0 = mix(vec3(0.022, 0.020, 0.021), clamp(albedo * tint * 2.2, 0.0, 1.0), metal);
    float a = max(rough * rough, 0.002); vec3 h = normalize(l + v);
    vec3 fv = fresnelSchlick(f0, nv);
    // v0.3.8 (shore): the sky it mirrors is the drawn sky (G19a), spread by the pixel and the breeze's ripples; close up on a card with rays, what stands round the pool
    // too (G19b, mirror.glsl): while zoomed in (the hero share), where a pixel is under 6 cm (gone by 12 cm) and within the mirror's reach from the eye (frame.lookShore2.z,
    // as the ground's water). The sky's fine cloud and stars go with the pixel's size and the zoom (mirrorSpread), as on the ground's water (checker: pools paid them wide).
    vec3 r = reflect(-v, n); float far = length(world - frame.camera.xyz);
    vec3 seen = fluidSky(r, pixel / max(far, 0.1) + length(breeze) * breezeK * 0.1 + mirrorSpread(pixel));
    float traced = frame.hero.x * (1.0 - smoothstep(0.06, 0.12, pixel)) * (1.0 - smoothstep(0.8, 1.0, far / max(frame.lookShore2.z, 1e-3))) * smoothstep(0.0, 0.05, cover + dot(fv, vec3(0.333)));
    // The ray after a missed search only where the pool mirrors more than water's floor by the angle (as the ground's water; juice's coloured mirror always).
    float rayK = mix(0.55, 1.0, smoothstep(0.01, 0.05, breezeK + speed * 0.05)) * smoothstep(0.25, 1.0, max(fv.r, max(fv.g, fv.b)) / max(frame.lookWater.w, 0.04));
    if (traced > 0.0 && r.y > -0.1) seen = mirrorSeen(world, r, seen, traced * smoothstep(-0.1, 0.0, r.y), rayK, lightingNoise(gl_FragCoord.xy));
    vec3 mirror = seen * environmentBrdf(f0, rough, nv) * mix(0.55, 1.0, shadow) * mix(0.6, 1.0, ao);
    mirror += min(distributionGgx(max(dot(n, h), 0.0), a) * visibilitySmith(nv, max(nl, 1e-3), a) * PI, 6.0) * fresnelSchlick(f0, max(dot(v, h), 0.0)) * max(nl, 0.0) * frame.sunColour.rgb * shadow;
    for (uint bits = pointLightsAt(world); bits != 0u; bits &= bits - 1u)
    {
        int i = findLSB(bits); vec4 at = frame.pointLights[i * 2]; vec3 d = at.xyz - world; float d2 = dot(d, d);
        if (d2 > at.w * at.w) continue;
        vec3 pl = d * inversesqrt(max(d2, 1e-4)), ph = normalize(pl + v); float w = 1.0 - (d2 * d2) / (at.w * at.w * at.w * at.w), pnl = max(dot(n, pl), 0.0);
        mirror += min(distributionGgx(max(dot(n, ph), 0.0), max(a, 0.02)) * visibilitySmith(nv, max(pnl, 1e-3), max(a, 0.02)) * PI, 40.0) * fresnelSchlick(f0, max(dot(v, ph), 0.0))
                  * pnl * frame.pointLights[i * 2 + 1].rgb * w * w / (d2 + 1.0);
    }

    // ---- Over the floor: what shows of the floor is what the cloud and the mirror leave. The haze is laid over the pool as if it were solid, then thinned by how much shows.
    float alpha = clamp(cover + dot(fv, vec3(0.333)) * (1.0 - cover), 0.0, 1.0);
    if (alpha < 1e-4) discard;
    vec3 c = (body * cover + mirror) / alpha; // as if it were solid, for the haze
    vec3 hz = hazed(c, world); if (!(hz.r + hz.g + hz.b < 1e5 && hz.r + hz.g + hz.b >= 0.0)) hz = frame.lookBloodDry.rgb;
    o = vec4(hz * alpha, alpha);
}
