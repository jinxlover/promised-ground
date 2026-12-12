#version 450

// v0.3.8 (G23): the near-ground pipeline: the open ground (ground.frag) with what only the ground close to the eye pays for, so the far ground keeps its own
// shader and registers. Ground/GroundPass.cs draws the land within look.soil.nearDepth of the eye with it while the close-up share (frame.hero.x) is on.
// A close-up feature joins with its own define here (each one under its #ifdef in ground.frag):
//   NEAR_DEPTH  the ground's relief: felt for along the view ray, with its own small shadows (ground track)
//   NEAR_MIRROR the traced mirror in its water, on a card with rays (its code is under #if defined(RT) && defined(NEAR_MIRROR); shore track, G19b). Its reach is
//               ShoreMirror.NearReach (frame.lookShore2.z); GroundPass splits the land at the larger of the two reaches, and each fades out inside its own.
// v0.3.8 (speed back, ground P1): this one (both) only for the squares within look.soil.nearDepth that may hold water; ground_relief.frag (NEAR_DEPTH alone) and
// ground_water.frag (NEAR_MIRROR alone) take the rest of the near squares.
#define NEAR_DEPTH 1
#define NEAR_MIRROR 1
#include "ground.frag"
