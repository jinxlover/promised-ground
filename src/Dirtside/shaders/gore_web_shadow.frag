#version 450
#include "gore_web_body.glsl"
void main() { vec3 n; float t; if (!webShape(n, t)) discard; }
