#version 450
#include "gore_drop_body.glsl"
layout(location = 0) out vec2 o;
void main() { vec3 n; if (!dropShape(n)) discard; o = screenOffset(nowClip, beforeClip); }
