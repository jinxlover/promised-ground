#version 450
// The liquid's surface (Build 5, liquid-look W3): red blood and purple, metallic, shimmering bug juice, level where it stands, rippling where it runs. Where red and purple meet
// they lie in marbled streaks, never brown. It thickens as it ages: the shine dulls and the shimmer halves. Deep in a trench it is opaque and level: a flooded trench reads.
#include "liquid_look.glsl"
#include "liquid_common.glsl"
layout(location = 0) in vec3 world;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec4 liquid;
layout(location = 3) in vec2 map;
layout(location = 0) out vec4 o;

void main()
{
    float depth = liquid.x; if (depth <= 0.0) discard;
    float t = lp.origin.z, speed = liquid.w, age = liquid.z;
    float set_ = smoothstep(lp.rules.x, lp.rules.y, age), thick = smoothstep(0.004, 0.12, depth);
    float juice = marbled(liquid.y, map, t, age * 60.0), human = 1.0 - juice;
    // Ripples where it runs, slow swells where it stands; both go flat as it sets.
    vec2 flow = vec2(lnoise(map * 3.1 + vec2(t * 0.6 * speed, 0.0), 11u), lnoise(map * 3.1 + vec2(0.0, t * 0.6 * speed) + 17.0, 13u)) - 0.5;
    vec2 swell = vec2(lnoise(map * 0.9 + t * 0.05, 15u), lnoise(map * 0.9 - t * 0.04 + 7.0, 19u)) - 0.5;
    vec3 n = normalize(normalize(normal) + vec3(flow.x, 0.0, flow.y) * clamp(speed * 0.8, 0.0, 0.35) * (1.0 - set_) + vec3(swell.x, 0.0, swell.y) * 0.06 * (1.0 - 0.6 * set_));
    vec3 albedo, through; fluidColour(thick, 0.0, human, albedo, through);
    float rough = fluidRough(0.0, set_, human), metal = fluidMetal(0.0, human), film = fluidFilm(0.0, set_, human);
    float filmThick = depth * 6.0 + lnoise(map * 1.7 + vec2(t * 0.08), 23u) * 1.5 + speed * t * 0.15;
    float ao = texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r;
    vec3 c = shadeFluid(n, normalize(normal), world, albedo, through * (1.0 - thick), rough, 1.0, ao, lightingNoise(gl_FragCoord.xy), metal, film, filmThick);
    float alpha = smoothstep(0.0, 0.006, depth);
    vec3 h = hazed(c, world); if (!(h.r + h.g + h.b < 1e5 && h.r + h.g + h.b >= 0.0)) h = frame.lookBloodDry.rgb;
    o = vec4(h * alpha, alpha);
}
