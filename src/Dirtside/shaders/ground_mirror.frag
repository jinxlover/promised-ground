#version 450
// v0.3.8 (shore, G19b): ground.frag for the squares near the eye on a card with rays (Ground/GroundPass.cs draws them with it while the hero share is above 0,
// out to twice look.shore.mirrorReach): the same ground, with the traced mirror in its water (mirror.glsl). The far squares keep ground.frag and its registers.
// ShaderLoader drops the included file's own #version line. Another near-only define can join this one here.
#define NEAR_MIRROR 1
#include "ground.frag"
