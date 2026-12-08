# Render speed: smoke and anti-aliasing (track/render-perf)

The owner, 8 December 2026: "do steps 1-7" of `E:/Dirtside-data/research/aa-and-smoke.md`.

Worktree `E:/Dirtside-data/wt/render-perf`, branch `track/render-perf` from `main-dirtside` (d70506e).

## Steps
1. Smoke keeps its own history, marched at a quarter of the pixels a frame: in progress
2. Thin smoke: bigger steps, earlier stops: to do
3. Particles tell the anti-aliasing how they move; glowing ones are marked: to do
4. Anti-aliasing tweaks and a better sharpen: to do
5. Render smaller, rebuild full size (temporal upscaling): to do
6. Cheaper ambient shadowing (SSAO at half size): to do
7. Fog grid for far and old smoke: to do

## Checks
Crash checks only (build, shader compile, unit tests). The owner runs the game and the bench.
