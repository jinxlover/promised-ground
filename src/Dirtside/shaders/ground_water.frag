#version 450

// v0.3.8 (speed back, ground P1): a near-ground pipeline with one close-up feature, so a square pays only for what can show on it: the traced mirror alone (NEAR_MIRROR, a card with rays): squares that may hold water (GroundTiles.Node.Water) past the relief's reach and inside the mirror's.
// Ground/GroundPass.cs Land chooses it; ground_near.frag has both features, ground.frag none.
#define NEAR_MIRROR 1
#include "ground.frag"
