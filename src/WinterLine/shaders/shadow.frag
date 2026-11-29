#version 450

// Cuts away what terrain.frag cuts away, so shadows and the prepass see the same surfaces: the ground roofed over
// the trenches, and trench surfaces hidden by a deeper cut. Must mirror terrain.frag (checked by tests).
layout(push_constant) uniform Push
{
    mat4 viewProj;
    vec4 params; // x mode (0 ground, 1 trench, 2 solid), y floor half width, z top half width, w depth
} pc;

layout(location = 0) in vec2 cut;

float trenchCut(float d)
{
    float floorHalf = pc.params.y;
    float topHalf = pc.params.z;
    if (d >= topHalf)
        return 0.0;
    return -pc.params.w * (1.0 - clamp((d - floorHalf) / (topHalf - floorHalf), 0.0, 1.0));
}

void main()
{
    float topHalf = pc.params.z;
    if (pc.params.x < 0.5)
    {
        if (cut.x < topHalf - 0.015)
            discard;
    }
    else if (pc.params.x < 1.5)
    {
        if (cut.x > topHalf + 0.005)
            discard;
        float margin = cut.x <= pc.params.y ? 0.02 : 0.002;
        if (trenchCut(cut.y) < trenchCut(cut.x) - margin)
            discard;
    }
}
