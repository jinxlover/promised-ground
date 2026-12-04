#version 450
#include "gore_common.glsl"
layout(location = 7) in vec4 nowClip;
layout(location = 8) in vec4 beforeClip;
layout(location = 0) out vec2 o;
void main() { o = screenOffset(nowClip, beforeClip); }
