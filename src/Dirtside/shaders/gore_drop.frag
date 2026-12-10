#version 450
#include "gore_drop_body.glsl"
layout(location = 0) out vec4 o;
void main()
{
    vec3 n; if (!dropShape(n)) discard;
    // v0.3.1 (v031-medbug): shape.w 0 bug juice, 1 blood, 2..3 the Medbug's salve (2 + how much of its light is left): neon green leaning yellow (look.salve), clear, shimmering, its own light.
    float salve = step(1.5, shape.w), human = min(shape.w, 1.0) * (1.0 - salve), light = clamp(shape.w - 2.0, 0.0, 1.0) * salve;
    float edge = 1.0 - max(dot(n, toEye), 0.0); vec3 albedo, through; fluidColour(0.85 - 0.75 * edge, 0.0, human, albedo, through);
    albedo = mix(albedo, frame.lookSalve.rgb * 0.30, salve); through = mix(through, frame.lookSalve.rgb * 0.55 * (1.0 - edge), salve);
    vec3 lit = shadeFluid(n, n, world, albedo, through, mix(fluidRough(0.0, 0.0, human), 0.06, salve), 1.0, 1.0, lightingNoise(gl_FragCoord.xy), fluidMetal(0.0, human) * (1.0 - salve), mix(fluidFilm(0.0, 0.0, human), frame.lookFilm.x, salve), edge * 1.4 + shape.z);
    lit += frame.lookSalve.rgb * light * (0.9 + 0.6 * edge) * 1.6;
    o = vec4(goreAir(lit, world), 1.0);
}
