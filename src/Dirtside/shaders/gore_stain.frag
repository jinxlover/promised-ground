#version 450
// Lays the stain layers on the picture: rebuilds each pixel's place from depth, and where it is at ground level lights the fluid
// lying there. Anything low enough gets stained too: boots, wheels, fallen bodies, the foot of a wall.
#include "gore_common.glsl"
layout(location = 0) out vec4 o;

vec4 layerAt(int i, vec2 map)
{
    vec2 uv = map / goreP.layer[i].z;
    return i == 0 ? textureLod(stainA, uv, 0.0) : i == 1 ? textureLod(stainB, uv, 0.0) : textureLod(stainC, uv, 0.0);
}
float inside(int i, vec2 map)
{
    vec2 f = abs((map - goreP.layer[i].xy) / goreP.layer[i].z - 0.5);
    return 1.0 - smoothstep(0.44, 0.49, max(f.x, f.y));
}
// How high the fluid stands, 0..1, from how much lies there.
float stand(float amount) { return 1.0 - exp(-1.35 * max(amount - 0.05, 0.0)); }

void main()
{
    ivec2 px = ivec2(gl_FragCoord.xy); float d = texelFetch(goreDepth, px, 0).r;
    if (d <= 0.0) discard;
    vec4 w = frame.invViewProj * vec4((vec2(px) + 0.5) * frame.screen.zw * 2.0 - 1.0, d, 1.0); vec3 p = w.xyz / w.w;
    vec2 map = p.xz + goreP.origin.xy; float far = distance(p, frame.camera.xyz), pixel = far / goreP.view.x;

    // The finest layer whose texels are not smaller than about half a pixel; blend into the next near its rim.
    float want = log2(max(pixel / goreP.layer[0].w, 1.0)) * 0.5; int i = int(clamp(floor(want), 0.0, 2.0)); float next = clamp(want - float(i), 0.0, 1.0);
    if (inside(i, map) <= 0.0 && i < 2) { i++; next = 0.0; }
    if (inside(i, map) <= 0.0 && i < 2) { i++; next = 0.0; }
    if (inside(i, map) <= 0.0) discard;
    if (i < 2) next = max(next, 1.0 - inside(i, map));
    vec4 s = layerAt(i, map); if (next > 0.0 && i < 2) s = mix(s, layerAt(i + 1, map), next);
    if (s.a < 0.006) discard;

    vec4 g = groundAt(map); float lift = g.w < -1e8 ? 0.0 : p.y - g.w;
    float low = 1.0 - smoothstep(0.16, 0.42, abs(lift) - 0.05 * min(s.a, 3.0));
    if (low <= 0.0) discard;
    vec3 geo = g.xyz;
    bool object = lift > 0.10;
    if (object) { vec3 q = normalize(cross(dFdx(p), dFdy(p))); geo = normalize(g.xyz * 1.1 + (dot(q, frame.camera.xyz - p) < 0.0 ? -q : q)); } // grass is too thin for its own slope alone

    // Finer than the layer: ragged edges and grain of the earth under thin films.
    float grain = gfbm(map * 13.0, 3u), coarse = gnoise(map * 2.3, 5u);
    float fineNoise = pixel < 0.03 ? gnoise(map * 60.0, 9u) : 0.5;
    float amount = s.a * (0.72 + 0.56 * grain) * (0.85 + 0.3 * coarse);
    if (object) amount *= smoothstep(0.35, 0.6, grain + 0.25 * low);
    float cover = smoothstep(0.07, 0.20 + 0.05 * fineNoise, amount);
    float soak = smoothstep(0.004, 0.08, s.a) * 0.22;

    float birth = s.r / max(s.b, 1e-3) * 1000.0, human = clamp(s.g / max(s.b, 1e-3), 0.0, 1.0);
    human = 1.0 - marbled(1.0 - human, map, GORE_TIME, max(GORE_TIME - birth, 0.0)); // red and purple stay apart in streaks, never brown
    float height = stand(amount), age = max(GORE_TIME - birth, 0.0);
    float dry = smoothstep(12.0, 70.0 + 160.0 * height, age * (0.8 + 0.5 * coarse)), skin = smoothstep(6.0, 60.0, age);

    // Slope of the fluid's own surface: the rounded rim catches the light, the middle lies flat.
    float e = max(goreP.layer[i].w * 1.1, pixel * 0.8);
    float hx = stand(layerAt(i, map + vec2(e, 0.0)).a) - stand(layerAt(i, map - vec2(e, 0.0)).a);
    float hz = stand(layerAt(i, map + vec2(0.0, e)).a) - stand(layerAt(i, map - vec2(0.0, e)).a);
    vec2 slope = vec2(hx, hz) / (2.0 * e) * 0.022; slope *= min(1.0, 0.9 / max(length(slope), 1e-4));
    // Earth, clods and lumps show through thin fluid; deep fluid is level with slow ripples.
    float wetness = 1.0 - dry, level = smoothstep(0.25, 0.9, height), bump = mix(0.16, 0.03, level) + 0.22 * dry;
    vec2 rough2 = vec2(gfbm((map + vec2(0.012, 0.0)) * 13.0, 3u) - grain, gfbm((map + vec2(0.0, 0.012)) * 13.0, 3u) - grain) / 0.012 * 0.045 * bump;
    if (pixel < 0.03) rough2 += (vec2(gnoise(map * 60.0 + vec2(0.4, 0.0), 9u), gnoise(map * 60.0 + vec2(0.0, 0.4), 9u)) - fineNoise) * bump * 0.5;
    // Slow swells in standing fluid: they break the sun's reflection into long bright shapes.
    vec4 swell = gnoise3(vec3(map * 2.1, 0.5)), swell2 = gnoise3(vec3(map * 6.3, 3.5));
    rough2 += (swell.yz * 0.13 + swell2.yz * 0.075) * (0.35 + 0.65 * level) * mix(1.0, 0.5, dry);
    // Clots and threads standing in it.
    float clot = 0.0;
    if (pixel < 0.06)
    {
        vec4 k = gnoise3(vec3(map * 17.0, 8.5)), m = gnoise3(vec3(map * 44.0, 4.5)); clot = smoothstep(0.60, 0.74, k.x) * level;
        rough2 -= (k.yz * 0.42 * smoothstep(0.52, 0.62, k.x) + m.yz * 0.10 * clot) * level * (1.0 - smoothstep(0.03, 0.06, pixel));
    }
    float thick = smoothstep(0.15, 0.85, height);
    vec3 n = normalize(geo - vec3(slope.x + rough2.x, 0.0, slope.y + rough2.y));
    // Dried skin splits where it lay deep.
    float crack = 0.0;
    if (dry > 0.3 && pixel < 0.02) { float c = abs(gnoise(map * 8.0, 21u) - 0.5); crack = (1.0 - smoothstep(0.0, 0.035, c)) * smoothstep(0.35, 0.9, dry) * thick; }
    vec3 albedo, through; fluidColour(thick, dry, human, albedo, through); albedo *= mix(0.62, 0.8, thick);
    float rough = mix(mix(0.22, 0.30, skin), 0.62, dry); rough = mix(max(rough, 0.42), rough, smoothstep(0.1, 0.45, height)); rough = min(rough + crack * 0.3, 1.0);
    rough = max(rough, 0.5 * smoothstep(0.025, 0.09, pixel)); // from afar the swells are smaller than a pixel: many small mirrors are a dull one
    float ao = texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r * (1.0 - 0.6 * crack);
    // Bug juice keeps its metal and shimmer as it sets and dries (a graphite-violet crust with an oily sheen); blood dries to a matte crust.
    rough = mix(rough, min(rough, fluidRough(dry, skin, 0.0) + 0.04 * crack), 1.0 - human);
    float metal = fluidMetal(dry, human) * (1.0 - crack), film = fluidFilm(dry, skin, human), filmThick = height * 1.3 + coarse * 0.8 + 0.25 * sin(GORE_TIME * 0.21 + grain * 6.0) * wetness;
    vec3 c = shadeFluid(n, geo, p, albedo * (1.0 - 0.5 * crack), through * 0.03, rough, mix(0.08, 1.0, smoothstep(0.35, 0.85, height)) * mix(1.0, 0.16, dry * human) * mix(0.8, 0.22, smoothstep(0.012, 0.05, pixel)), ao, lightingNoise(gl_FragCoord.xy), metal, film, filmThick);
    float alpha = low * max(cover * mix(0.80, 0.985, thick), soak);
    if (!(alpha >= 0.0)) discard;
    o = vec4(goreAir(c, p) * alpha, alpha);
}
