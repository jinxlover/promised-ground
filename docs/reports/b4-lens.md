# b4-lens: cameras for direct control (item 1)

Branch `track/b4-lens`, worktree `E:/Dirtside-data/wt/b4-lens`, cut from `build4` (52eae98). Plan L 1b and 3.2 (lens part), critic 3.11.

## Done
- **A lens per camera.** `Lens(FovDeg, Near, Far)` in Scene/OrbitCamera.cs. `Lens.Orbit` is the commander's (18 degrees, 0.5 m, no far limit).
  `Lens.Direct(fov, far)` is a driven view: near 0.08 m, fov and far from data (steer.json `fov` 70, `scopeFov` 15, truck `scopeFov` 20,
  war.json `battleTank.scopeFov` 12; `farClamp` 1200). Bad numbers are held in reason, never thrown.
- **An eye override.** `SetEye(position, forward)` / `ClearEye()` / `HasEye`. The orbit (focus, turn, pitch, width) is untouched underneath, so
  clearing the eye gives back exactly the view there was. Straight up or down, zero or NaN forward give a usable view, never NaN.
- **Clean switch both ways (T).** Every lens or eye change bumps `camera.Cut`; FrameRenderer then drops its TAA history for that frame, so
  first person, over the shoulder and back to the commander switch from one frame to the next without smearing the old view in.
- **The 13 users** read the lens instead of the constants: CrowdPass, MeshPass, BoxPass, PlacePass, FxParticles, LiveVolumes, ParticlePass
  (`frame.PixelsPerRadian`), GroundPass (tile detail and `Seen`), GorePart (`c.Camera.FovDeg`), PlayView in PlayCamera (mouse rays), LookTestWorld,
  FrameRenderer (the near plane the shaders read, `SkyColour.w`), ShadowCascades. `FrameInfo` carries `FovDeg, Near, Far, Forward`.
- **Far clamp 1200 m.** Depth stays reversed with an infinite far plane (every shader reads depth as near / d, so a finite far would break SSAO,
  focus blur, volumes and particles). Instead the passes leave out what is past `Far`: `FrameInfo.ClampFar` puts a real far plane into the camera
  frustum for the crowd, places and boxes; blasts and fires past it are skipped (`FrameInfo.Beyond`). The ground itself still runs to the horizon.
- **Detail and shadows refitted.** Detail levels use the lens's pixels per radian. Shadow cascades use the lens's fov, start no nearer than 0.5 m,
  stop at `Far`, and measure eye height from the ground under a driven eye.
- **PlayCamera.Hold / LetGo** for steer-look: `Hold(x, y, z, forward, lens)` in map metres each frame (the view looked at follows the body, the picture's
  origin comes along, the commander's keys are off it); `LetGo()` gives the commander's lens back, looking at where the body was, at his old height and turn.
- The default RTS matrices are exactly Build 3's (checked to the bit).

## Not done / for other tracks
- Choosing eye, forward and lens each frame (first person, shoulder with ground pull-in, scope, gun tank aim view), mouse capture, hiding his own
  body: steer-look (wave 2), with `Hold`/`LetGo`.
- No soft fade at 1200 m: things past it are simply left out (the haze hides most of it). A fade needs shader work in files this track doesn't own.
- `ViewWidthMetres` stays the commander's while driving; Picture.cs (dressing radius), Spatial.cs (sound zoom) and GorePart's stain window read it.
  steer-look may want to set those for close-up sound and dressing.

## Joint files
None changed (View.cs, Orders.cs, WarView.cs, PlayPart.cs untouched). Only owned files edited.

## Checks (tests/Dirtside.Tests/LensTests.cs, each seen failing once)
1. Default orbit matrices are exactly Build 3's, and come back exactly after first person and shoulder. Broken by moving the orbit lens 0.001 degrees: failed.
2. The eye override looks along the given forward (centre and 70-degree edge of the picture, right is right, odd forwards never NaN, far clamp culls
   past 1200 m, cascades shrink with the far limit). Broken by flipping the eye's backward: failed.
3. Switching lens and eye every frame allocates nothing. Broken by a string made in SetEye: failed.
Run once after restoring, with the existing CameraTests and ShadowCascadeTests: 36 passed. Build: no new warnings.

## Please try this in the game (after steer-look lands)
1. Press T next to a squad: first person. T again: over the shoulder. T again: the commander's view, exactly where it was. No smear on switching.
2. In first person look at the horizon: men, buildings and blasts past about 1.2 km are not drawn; shadows still look right near you.
3. Right-click to aim / use a scope: the view narrows (40, 15, 12 or 20 degrees) without a jump in detail.

## Questions for the owner
- Near plane 0.08 m for direct control is a renderer number in code (`Lens.DirectNear`), not in data; fov and far are in data. Fine?
- Past 1200 m things vanish rather than fade. Is that acceptable for now?

## Review (wave 1)
Read the whole diff against build4. The lens, eye override, far clamp, cascade refit and the 13 users are sound; the default matrices stay Build 3's. Fixed:
1. **Film blur in first person.** Depth of field followed the commander's zoom: if he was zoomed in before T, a driven eye focused on the ground at
   its feet and blurred everything past a few metres. Now no film blur while an eye is held (FrameRenderer.SettingsFor).
2. **First person to over the shoulder was not a clean switch.** Both use the same lens and the eye stays on, so no cut was counted and TAA smeared the
   old view in. Now an eye jump over 1.5 m counts a cut, and `OrbitCamera.MarkCut()` lets steer-look mark one by hand (a short shoulder pull-in).
3. **An eased lens reset TAA every frame.** Any fov change counted a cut, so a smooth aim zoom would run without TAA. Now only a snap (over 5 degrees,
   or a near-plane change) is a cut.
Checks: LensTests extended (walking is no cut, a shoulder jump is, a small fov ease is not, no blur at a driven eye); each new part seen failing once.
Lens, camera and cascade checks: 36 passed. Build: 0 errors.
