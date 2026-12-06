#version 450
#include "gore_drop_body.glsl"
layout(location = 0) out vec4 o;
void main()
{
    vec3 n; if (!dropShape(n)) discard;
    float edge = 1.0 - max(dot(n, toEye), 0.0); vec3 albedo, through; fluidColour(0.85 - 0.75 * edge, 0.0, shape.w, albedo, through);
    o = vec4(goreAir(shadeFluid(n, n, world, albedo, through, fluidRough(0.0, 0.0, shape.w), 1.0, 1.0, lightingNoise(gl_FragCoord.xy), fluidMetal(0.0, shape.w), fluidFilm(0.0, 0.0, shape.w), edge * 1.4 + shape.z), world), 1.0);
}
