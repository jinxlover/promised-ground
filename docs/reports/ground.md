# Track ground: report

Written 4 December 2026. Branch `track/ground`. Pictures in `E:/Dirtside-data/out/ground/`.

## Plan
1. `src/Dirtside.Sim/Earth/`: `Land` (pure height and land kinds from a seed), `Earth` (Land + every change, sparse 0.25 m pages, for ever). Rules and picture use the same object.
2. `src/Dirtside/Ground/`: quadtree of 64x64 patches with smooth level changes, heights and changes in texture layers, floating origin, sky and haze.
3. Trenches cut sharply by a distance field, with their own wall and floor mesh and timber.
4. Grass, stones and clods, dead trees. Puddles. Sun, shadows for the new distances.
5. LiveRun on the new ground, under 4 ms, pictures before and after a barrage.

## State
Nothing built yet.
