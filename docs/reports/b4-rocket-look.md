# b4-rocket-look: report (item 5, the look)

Branch `track/b4-rocket-look`, worktree `E:/Dirtside-data/wt/b4-rocket-look`, cut from `build4` 9d75c80 (after the wave 2 join).
Plans: N-rockets steps 4-6, critic 2.3 items 6-7, EXEC4 rocket-look. The game was never run.

## Done
- **The missile flies on the card** (`Effects/FxParticles.cs` new `FxRockets`, `shaders/fx.comp` `rocket`): one record per rocket (tube's mouth, way, the rules' own
  motor numbers from weapons.json `launcher.rocket`, launch time). The card draws from it each frame: a dark half-metre body along its flight, the tracer in its tail, the
  sustainer's flame and glare while it burns, and a point light on that flame (rockets take the first two light slots). Same path maths as the rules (`RocketPath`), started
  at the tick the rules start it, so it meets its burst. When the Blast (What = rocket, Body = shooter) comes, the missile stops there; any small gap (a trench's depth) is
  spread over the flight so the end lands in the blast.
- **Smoke trail laid by distance**: a puff every 0.5 m it flew while the motor burned (none in the first 11 m, a clean coast after burn-out, as a real one), each drifting on
  the wind, rising, widening, curling and fading over 6 s (the look test's TrailEmitter maths, now on the card). Far rockets, or many at once, lay one puff a metre.
- **Launch and back-blast**: flash at the mouth, a flame out of the back, 24 puffs of grey launch smoke, 34 puffs of earth-coloured dust thrown in a cone behind; light
  flashes at both ends.
- **Explosion by what it struck**, for every blast (rocket, howitzer, mortar, grenade, the howitzer tank's and the Ox's alike): the body in Other (bug shell: shell splinters;
  armoured bug, truck or tank: metal sparks; a man: the gore shows it), a finished building standing at the point (ours: grey grit, chips, sparks, no earth fountain; a bug
  building: shell splinters), the air (over 1.5 m up, nothing standing: fire, sparks and smoke, no earth), else the ground (the full earth fountain). A bright flash light
  at every burst.
- **Cannon** happening (Ox / howitzer tank round leaving the gun): big muzzle flash and smoke, dust lifted under the muzzle, a flash of light.
- **Back-blast wedge**: while the player drives a launcher with the tube up and one of ours stands within `backHurt` in the `backCone` behind, red strokes mark the cone on
  the ground (plan N 4.1's HUD wedge, drawn in the world instead, in my own files).
- **Tube on the shoulder** (`Crowd/CrowdPart.cs`, STAND-IN boxes: dark tube, fatter warhead in front, orange band at the back): after a rocket leaves (and while the driven
  man has the tube raised) the tube sits on his right shoulder along the aim, set back so its end is behind him, kicks back 0.15 s at launch; his rifle is Stowed (never a
  wound); a rocket's Fire shows as a held aim (no rifle recoil). Otherwise the tube is slung across his back and he uses his rifle. The soldier's rifle is its own part
  (`rifle` in every soldier body.json), so no rifle-plus-tube doubling (critic 2.3 item 6). A shouldered tube is drawn out to 220 m.
- Caps: 64 rockets drawn at once (the oldest gives way), 4 blocks of 64 each, 192 for all rockets together. Nothing allocated per frame or per body.

## Not done / for others
- Flight sound loop (plan N step 7) is PlaySound's (audio tracks), not my files. The launch sound already plays from the Shot.
- If the Ox track sends both a Shot and a Cannon for one round, the muzzle flash shows twice: send Cannon only.
- The wedge and the raised tube read the rules' stance word "Rocket tube" (BattleSim.Steer.cs StanceTube, private); if that word changes, change it in EffectsPart.cs
  (`TubeWord`) and CrowdPart.cs too.
- No new clip (kneeling shoulder-fire): the aim clip is used, as the plan said.

## Files
Only my own: Effects/FxParticles.cs, Effects/EffectsPart.cs, shaders/fx.comp, shaders/fx_common.glsl, Crowd/CrowdPart.cs; new tests/Dirtside.Tests/B4RocketLookTests.cs.
No joint file changed. No saved state added (picture only). No data numbers added (picture numbers stay beside the renderer, as the plan said).

## Checks (`B4RocketLookTests`), each seen failing once
- 300 rockets in 10 s: never over 64 kept, never over 192 blocks a frame. Broken: Plan ignored its budget; failed.
- A rocket ends in its burst; a near one lays its whole trail. Broken: the burst's correction dropped; failed.
- No garbage per frame (100 rockets, then 200 frames). Broken: one object made in Plan; failed.
- A blast judges what it struck. Broken: shell and metal swapped; failed.
- fx.comp, fx.vert, fx.frag compile (no graphics card). Broken: a missing semicolon in fx.comp; failed.
- Also run once: B4WorkerLookTests and the gravity check (they read CrowdPart and fx.comp). All pass. Whole solution builds; no warnings in my files.

## Please try this in the game
1. Start a war and let Shield or Truck bugs come. Watch a launcher man: tube on his shoulder, rifle gone, a flash and dust behind him, a dark missile with a red tail
   and a white flame, a smoke trail that drifts and curls, then the burst.
2. Watch rockets hit a bug, the ground, one of our buildings and fly off into the air: do the four bursts look different (splinters, earth, grey grit with sparks, no earth)?
3. Shell an attack with the howitzer tank (and the Ox when it comes): its bursts use the same looks.
4. Drive a launcher (T), raise the tube, stand a man right behind him: red strokes should mark the danger behind you.
5. Fire many rockets at once (several squads): nothing should stutter; far trails get thinner.

## Questions for the owner
- The trail shows only while the motor burns (about 11 m to 93 m out), as on a real PG-7; past that the missile flies on with only its red tracer. Say if you want smoke
  all the way to the target.
- The tube stays on the shoulder 4.5 s after each rocket, then is slung while he uses his rifle. Say if he should keep it up whenever bugs he would rocket are near.

## Review (wave 3 reviewer)
Read the whole diff (EffectsPart, FxParticles/FxRockets, fx.comp, CrowdPart, the checks) against the owner's item 5 and the sim's Shot/Blast sends. All asked-for parts are there:
missile seen in flight, trail laid as it flies, launch and back-blast puffs, bursts by what they struck with flash and light (howitzer, howitzer tank and Ox alike), tube on the
shoulder with the rifle stowed. No old/new switch, nothing allocated per frame, caps hold. Two real defects, both fixed:
- **Wrong rocket ended**: when two of one man's rockets were up and the later one burst first, the earlier one was ended (and bent wrongly). Now the burst ends the rocket
  whose path is nearest it. New check `A_burst_ends_the_right_one_of_his_rockets`, seen failing with the old rule, passing now.
- **Wedge width fixed at 60 degrees on the card**: the red back-blast wedge ignored `launcher.rocket.backCone` in data. It now carries the data's angle to the shader.
- Left as is: the Ox's own Cannon happening has no sender yet (the Ox track's); the howitzer tank's muzzle is a Shot (What 3), drawn as before.
Checks run once after the fixes: B4RocketLookTests, 8 of 8 pass (the shader compile check covers the fx.comp change).
