#version 450
#include "gore_drop_body.glsl"
void main() { vec3 n; if (!dropShape(n)) discard; }
