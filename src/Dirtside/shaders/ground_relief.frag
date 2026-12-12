#version 450

// v0.3.8 (speed back, ground P1): a near-ground pipeline with one close-up feature, so a square pays only for what can show on it: the relief alone (NEAR_DEPTH): the land within look.soil.nearDepth of the eye that cannot show the traced mirror.
// Ground/GroundPass.cs Land chooses it; ground_near.frag has both features, ground.frag none.
#define NEAR_DEPTH 1
#include "ground.frag"
