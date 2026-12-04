#version 450
// Depth of squares with trenches: the ground is open above them (the trench has its own mesh).
#include "lighting.glsl"
#include "ground_common.glsl"
layout(location = 3) in vec3 changeAt;
void main() { if (changeAt.z >= 0.0 && textureLod(changeShape, changeAt, 0.0).g < TRENCH_TOP - 0.01) discard; }
