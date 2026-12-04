# Track gore: report

**State: started.** Everything below "Plan" moves to "Works" when it is true.

## Plan
1. Fluid: droplets, strings, ragged sheets. Real geometry in the depth, velocity and shadow passes, so it sorts, casts shadow and shines. Paths are closed form, simulated nowhere.
2. Pieces: rigid bodies on the processor at 20 ticks a second while they fly, then still instances in one ring.
3. Stains: a compact list of stamps (truth) drawn into three ground-aligned layers round the camera, shown by a pass that reads depth. Nothing needed from the terrain shader.
4. Deaths, hits, lost parts and blasts turned into those three.
5. Stand-in bug pieces made in code; `<kind>.gore.glb` replaces them when the file is there.
