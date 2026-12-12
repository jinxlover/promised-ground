#version 450

// v0.3.8 (G23): the near-ground pipeline: the open ground (ground.frag) with what only the ground close to the eye pays for, so the far ground keeps its own
// shader and registers. Ground/GroundPass.cs draws the land within look.soil.nearDepth of the eye with it while the close-up share (frame.hero.x) is on.
// A close-up feature joins with its own define here (each one under its #ifdef in ground.frag):
//   NEAR_DEPTH  the ground's relief: felt for along the view ray, with its own small shadows (ground track)
#define NEAR_DEPTH 1
#include "ground.frag"
