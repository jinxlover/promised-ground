# Track crowd: thousands of living bodies

**Status:** started. Plan below, nothing seen working yet.

## Plan
1. `Crowd/CrowdKind.cs`: reads `<kind>.glb`, `<kind>.body.json`, clips; bakes every clip into bone rows. A broken file names itself and that kind uses its stand-in.
2. `Crowd/CrowdInsect.cs`: stand-in insect in code (body, five plates, four legs, two working limbs, head, gait, strike, death). Soldiers use `soldier_skinned.glb`.
3. `Crowd/CrowdPart.cs`: the live part. Bodies matched by Id, ground and tilt each tick, positions and clips between ticks each frame, riders, loads.
4. `Crowd/CrowdPass.cs` + `shaders/crowd*`: one record per body, skinned in the vertex shader, shadows, depth and velocity, colour with looks.
5. Measure 1,000 / 3,000 / 10,000, fix what is slow.
