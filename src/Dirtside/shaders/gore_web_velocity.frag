#version 450
#include "gore_web_body.glsl"
layout(location = 0) out vec2 o;
void main() { vec3 n; float t; if (!webShape(n, t)) discard; o = screenOffset(nowClip, beforeClip); }
