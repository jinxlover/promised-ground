# b4-steer-look (wave 2): direct control, the picture and the controls

Branch `track/b4-steer-look`, worktree `E:/Dirtside-data/wt/b4-steer-look`, cut from `build4` after the wave 1 join (0ad0ae5). Items 1 and 2 (picture and controls).

## Done
- **T cycles three views** (Play/DirectPart.cs). A man: first person, over the shoulder, back to commanding. Gun truck (and the Ox in wave 3, same code: any driven body that is not a soldier, truck or howitzer tank): gunner's sight, chase camera, back. Howitzer tank: its top-down aim view, chase camera, back. Esc also leaves. T takes our man under the cursor, else the lowest-slot able man of the first squad in hand; refusals show the rules' reason in the middle of the screen. `PlayContext.Direct` / `DirectBody` are kept.
- **Infantry keys:** mouse look, left fire, right aim down the sights (40 degrees), Shift sprint, C crouch and Z prone (toggles; sprint stands him up), R reload, G grenade, Space vault, wheel or Q the launcher's tube, 1-9 jump into that man, middle button held shows ghosts where the squad would stand at the crosshair, released sends it there.
- **Vehicles:** W A S D drive, the mouse aims (the rules turn the gun), left fire, right the scope (truck 20 degrees, Ox 12). Chase camera behind and above, turned by the mouse, pulled in where the ground is in the way.
- **Howitzer tank aim view** (Play/DirectAim.cs): the cursor's ground point is the aim point (the rules turn the turret at its traverse); two range rings (least, reach); landing circle of the spread at the landing point (held to the reach ring); a thin line where the barrel points; display arc with apex g t^2/8 (g = 8.83, t = the rules' flight); distance, flight seconds and shells by the cursor, red when it can't, with Settling / Ready / Turning / Loading. Right-drag drags the ground (PlayCamera.Grabbing) while the gun keeps following the cursor; edge, arrows and wheel as always; left fires (only stopped and settled: the rules).
- **Feel:** the look lives in the picture at full frame rate and goes to the rules each frame; the man's place is predicted from his velocity and eased back (steer.predictEase); the lens eases between hip and sights. PlayApp calls DirectPart first with the real hands (before F10's blank hand and every other part), after `Wait()` and before `Advance`/`StepAhead`, so the hands are latched before the next tick; the camera is placed after the rules step. 1x is forced while driving (pause still works: **P** or the Pause key, since Space vaults). The cursor is caught with raw motion (Hands.Want), let go on Esc, the menu and focus loss; after focus loss a click in the window catches it again (that click doesn't fire). A driven man thrown by a blast (Thrown happening or lift) is followed through the air, then the view jumps to the man the rules gave the hand to.
- **Commands stand down** while driving (Commands.Update and Draw return early); every key but P, Pause and F9-F12 is direct control's while driving.
- **Stand-in HUD** (Play/DirectHud.cs): crosshair whose gap is the true spread, rounds/magazines, reload bar, stance word, health bar, squad boxes 1-9 (driven one lit), one-line key hint, hit mark; a two-box rifle lower right in first person (centred on the sights). Vehicle: speed, hull and turret arrow, reload bar, ammunition; the scope is a black frame with a centre mark. First person hides his own body (truck: the gunner).

## Not done
- No first-person arms or real weapon model (stand-in boxes, as planned). Close-up looks are the owner's to judge.
- The Ox's own gunner sight height and scope HUD are placeholders until wave 3 (ox track owns DirectPart/DirectHud then).

## Files outside my list (smallest changes)
- `Crowd/CrowdPart.cs`: `HiddenBody` (static, -1) and one condition in `PlaceOne`: the body seen through his own eyes isn't drawn.
- `Battle/BattleSim.Steer.cs`: **the rules strafed and turned the wrong way** (D went left: a body's right is (-cos yaw, sin yaw), and the camera agrees); two signs fixed. `_steerStay` (marked, held state): a squad the player sent away with the middle button stays there until the driven man comes back within squadFollow, instead of being pulled back to him at once.
- `Battle/BattleSim.Orders.cs`: one line in `Give` sets `_steerStay` for the driven squad (or its band).
- No joint file changed (View.cs, Orders.cs, WarView.cs, PlayPart.cs untouched).

## Checks (tests/Dirtside.Tests/DirectTests.cs; each seen failing once; the game was never run)
1. T enters (First), T Shoulder, T back (None, the rules let go, the commander's camera is back); T then Esc leaves; nobody in hand: stays None. Broken by skipping the shoulder step: failed.
2. D moves him to the right of the picture, not forward. Broken by putting back the rules' old strafe sign: failed (he went left).
3. No key does two things in direct control; T is never among them; every `KeyMap.DirectKeys` key is used; the keys left to the game don't clash (both layouts). Broken by a second "C": failed.
4. The steer path (Steer + Place, first person and shoulder, 100 frames each) allocates nothing. Broken by a string made each frame: failed (4720 bytes).
5. Aim arc numbers (apex g t^2/8, ends at the muzzle and the ground). Broken by /4: failed.
Also run once: SteerTests (6 pass after the rule edits) and SaveTests.EverythingIsSavedOrMarked (pass). Solution builds, no new warnings.
**A slip, caught:** my first commit put a comment in the middle of two rules lines and so commented out the man's and the hull's `Move` calls; SteerTests' walk check caught it and the next commit fixed it.

## Lines for b4-docs (CONTROLS.md, Direct control)
- T: first person, again over the shoulder, again back to commanding; Esc leaves. Vehicles: gunner's sight, chase camera. Howitzer tank: aim view, chase camera.
- Man: mouse look, left fire, right aim down the sights, W A S D, Shift sprint, C crouch, Z lie down, R reload, G grenade, Space vault, wheel or Q launcher's tube, 1-9 another man, middle button held: the squad's places at the crosshair, released: they go.
- Vehicle: W A S D drive, mouse aims, left fire, right scope. Howitzer tank: the cursor aims, right-drag moves the view, left fires once stopped and settled.
- While driving: speed is 1x; P or Pause pauses (Space vaults); order keys do nothing.

## Please try this in the game
1. Select a squad, T: you are its first man. Look, walk (D goes right), sprint, C, Z, Space out of the trench, shoot bugs, R, G. T: over the shoulder. T: back where you were.
2. Hold the middle button: ghosts at the crosshair; release: the squad goes and stays. Walk to them: they follow again. Press 3: you are the third man. Let your man die: the hand moves on.
3. Gun truck: T, drive W A S D, aim with the mouse, right for the scope, left fire. T for the chase camera.
4. Howitzer tank: T: rings, landing circle, arc and numbers at the cursor; right-drag far out; stop, wait for Ready, left click. T: chase camera. Esc.
5. Alt+Tab while driving: the cursor is yours; click back in: it is caught again.

## Questions for the owner
- Pause while driving is P (or Pause), because Space vaults. Fine?
- C and Z are toggles, and Shift sprint stands him up. Hold instead?
- The launcher's tube is on the wheel and Q (no key was named).
- T with nobody under the cursor takes the squad's lowest slot (the sergeant). Fine?
- A squad sent with the middle button stays there until you walk back to it.
- The first-person rifle is two boxes on the screen (stand-in); men up close and the 1.2 km cut are yours to judge.

## Review (wave 2 review, read only; the game was not run)
Read the whole diff against the owner's words for items 1 and 2 and plan L. The T cycle (man, vehicle, howitzer tank), Esc, cursor catch and release, 1x, latching before the step ahead, commands standing down, the thrown follow, the aim view's rings, circle, arc, line and words are all there. No old/new switch, no per-frame garbage found in the steer path.
Fixed:
- **Howitzer tank chase view: the right button drew the black scope frame** over a picture that never zoomed (it has no scope). Right does nothing there now.
- **The chase camera's distances were numbers in code** (9 m behind, 4.5 m up). Now `steer.chaseBack` / `steer.chaseUp` in data/battle/steer.json, with settings lines (Soldiers, Direct control). SteerData (Build4Data.cs) gets the two fields at its end.
Left as they are (picture-only placements, noted): the gunner's eye heights (2.2, 1.5, 2.6 m) and the 3 s thrown follow. In a trench the eye stays at standing height even when crouched (the rules' word is "In a trench").
Checks run once after the fix: DirectTests (6) and SettingsTests.ChangeCompare... pass; solution builds, no new warnings.
