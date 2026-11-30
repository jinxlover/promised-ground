# Winter Line: combat animation catalogue

Written 2026-11-29 at the user's request ("plan on suppressed animations, firing while suppressed over cover,
peeking behind window, around doorway, breach, high ready, low ready, etc, think of all the situations").
A planning document. Nothing here is built unless marked **have**. Grouping, methods and order are the agent's
proposals. Medic carries, stretchers and the ambulance are already saved for stage 3 (see the design document).

## The user's quality rule (2026-11-29)
"No hand editing expected to come, so do it yourself make sure the challenges are overcome no shortcomings are to
be accepted."
- **The agent does all animation editing** (scripted or keyframed in Blender). The user is never asked to edit.
- A known visible fault means the clip is **not done**. It is not shipped as a "listed weakness".
- If one method fails, change method (different generation prompts and constraints, scripted keyframes, IK, physics
  blend, pose-matched pairs, rig or kit changes) and keep going.
- If something still cannot be made right, report it as **not finished**, with video, what was tried and what could
  solve it. Never quietly lower a check or call it done. The user decides what happens next.

## How to keep this affordable: layers, not one clip per combination
Stance x situation x direction x weapon would be thousands of clips. Instead a soldier's pose is built from:
1. **Base body clip** (stance and movement): stand, crouch, kneel, prone, and their moves.
2. **Upper-body clip** over it (weapon carry or action): ready positions, reload, throw, signal.
3. **Aim layer** (procedural): spine and arms point the rifle at the target; hands stay on the grips by IK.
4. **Small additive reactions:** recoil, flinch, breathing, shiver, head turns.
5. **Fit to the world** (procedural): lean amount, muzzle just over the cover edge, feet and elbows on the ground.
6. **Physics:** ragdoll for the limp and dead.
7. **Matched pairs** only where two bodies must line up.

Method key: **G** generate with Kimodo and retarget; **L** layer or procedural code; **H** the agent has to edit or
keyframe it in Blender; **R** ragdoll; **P** matched pair.
Needs key: **C** cover reading from geometry; **W** windows, doors, buildings (not in the current slice);
**N** a weapon or prop that does not exist yet.

Cover comes in kinds the game must recognise: low (prone only), waist (fire over from a crouch), chest (stand and
fire over, such as a trench parapet), full height with a left or right edge (corner, tree, doorway, wreck), and
openings (window, loophole, breach hole). **Corners need left and right versions.** Mirroring a clip swaps the
rifle hand, so mirrored clips need the weapon hands re-solved, with real shoulder swapping as a separate action.

## 1. Weapon carries and readiness
- **have:** standing ready; aim kneeling; aim prone; kneeling fire.
- High ready; low ready; port arms; patrol carry; slung on the chest; slung on the back (G, L).
- Raise to aim and lower to ready, from every stance; check fire (muzzle down near friends) (L).
- Aim standing; aim from a crouch; aim sitting or braced on a knee; rifle rested on cover or sandbags (L, C).
- Shoulder transfer for the left side of cover (H).
- Fire: single shot, burst, long burst, from each stance; recoil as an additive (L).
- Reload: kneeling, prone, behind cover, on the move, tactical and empty (G, H). Clear a jam (H).
- Switch to sidearm and back; bayonet fix (G, H, N).

## 2. Getting around
- **have:** run; crouch walk; prone crawl.
- Walk; jog; sprint; slow tactical walk with rifle up; backwards walk while aiming; sidestep (G).
- Start, stop, plant-and-turn, turn in place left and right, 180 spin, for stand, crouch and prone (G, L).
- Head leads the turn; upper body keeps aiming while legs move another way (L).
- Crab sidestep along a trench; high crawl, low crawl, side roll, backwards crawl (G, H).
- Slopes, snow depth, stepping into craters, slipping and recovering on ice (L, G).
- Squeeze past a friend in a narrow trench; wait in a queue (stacking up) (G, L).

## 3. Stance changes
- **have:** drop to prone; get up from prone.
- Stand, crouch and kneel in all directions; combat drop from a sprint; slide into cover (G, H).
- Roll out of prone into cover; sit with back to cover; rise from sitting (G).

## 4. Cover (needs C)
- Approach and settle: slide in, back-to-wall, crouch behind low cover, lie behind low cover (G, L).
- Cover idles: hug cover, glance, check weapon, look to a friend, shift weight (G).
- **Peek:** over the top (quick head and eyes, then slow rise); around a left or right corner standing,
  crouched and prone; through a gap or loophole; peek then duck when shot at (G, L).
- **Aimed fire from cover:** rise over, fire, drop; lean out, fire, return; fire through a loophole (L).
- **Blind fire:** rifle over the top with head down; rifle round a corner, both sides (H, L).
- Reload behind cover; throw over cover; pull a friend down; signal from cover (G).
- Move along cover; round the end of cover; bound from cover to cover; vault out; climb over (G, H).
- Cover disappears or is flanked: flinch, break, relocate (L, G).

## 5. Suppression
Four states, driven by how much fire lands near: **alert**, **pressed**, **pinned**, **panicking**.
- Alert: flinch, duck the head on near misses, drop shoulders on a nearby blast (L).
- Pressed: crouch lower, shorter peeks, hurried and wider shots, glances around (L, G).
- Pinned: curl behind cover with hands on helmet, flatten into the snow, rifle clutched, jerks on each close
  hit, small crawl to better cover (G, H).
- **Firing while suppressed:** blind fire over the top; blind fire round a corner; quick snap shot and drop;
  one-handed spray while flattened; prone fire with the head low and poor aim (H, L).
- Panicking: scramble away, freeze, drop weapon and pick it up, crawl backwards (G, H).
- Recovering: slow lift of the head, deep breath, check self, check a friend, back to ready (G, L).
- Near blast: stagger, knocked off feet (R), ears covered, shake it off, "you good?" pat from a friend (R, G, P).
- Incoming artillery: look up, shout, **dive** (**have**, quick drop only), flatten, then rise (G).

## 6. Trenches
- Fire over the parapet from a fire step; rest on sandbags; duck below the lip (L, C).
- Move bent below the lip; take a corner or traverse (pie it); fire down the trench (G, L).
- Climb in; jump in; climb out under load; help a friend up out of the trench (G, H, P).
- Throw grenade out of the trench; kick or throw one back (G, H).
- Close fight at a trench corner: muzzle strike, butt stroke, grapple (H, P).
- Sit and rest against the wall; sleep; keep watch (G).

## 7. Windows, doorways, rooms and breaching (needs W, with cutaway buildings)
- Windows: stand beside and peek; kneel under the sill and rise to peek or fire; fire from back in the room;
  break glass with the muzzle; throw through; duck from fire through the window (G, L, H).
- Doorways: **peek round the frame**, left and right, high and low; fire from the frame; open a door slowly,
  fast, or kick it; shut or block it (G, H).
- Stacking up: line on the wall, squeeze-the-shoulder "ready" signal, point man, rear guard (G, P).
- **Breach:** kick; shoulder or ram; shotgun the lock (N); place a charge, take cover, blow it; breach through
  a blown wall hole (G, H, N).
- Entry: flash or frag first; button-hook and criss-cross entries; clear corners; slice the pie; dominate the
  room in pairs; call "clear" (G, P).
- Stairs: up and down aiming; cover the landing; ladders and hatches to roofs (G, H).
- Roof and balcony: parapet peek, lie at the edge, move across rubble (G, L).
- Narrow spaces use a shortened carry (high ready or compressed ready) so rifles do not pass through walls (L).

## 8. Obstacles
- Vault low cover, one hand or rolled; climb a wall; boost a friend over; drop down (G, H, P).
- Step through or crawl under wire; cut wire (N); step over rubble and logs (G, H).
- Jump a trench or ditch; wade water; fall through ice (G, H).

## 9. Grenades and thrown things
- **have:** grenade throw (rifle clips into the hip pouches; needs fixing).
- Prepare, cook, overarm from stand, kneel and prone; lob over cover; roll through a door; underarm (G, H).
- Smoke grenade; warning shout; **throw one back**; dive away; throw self flat (G, H).

## 10. Hit, wounded and dying
- Killed or knocked out: ragdoll from whatever pose they were in (R). Stage 2.
- Hit reactions that keep them up: shoulder, arm, leg, torso, helmet knocked off; stumble (L, H).
- Leg wound: limp, hop, fall and crawl; arm wound: one-handed carry and pistol only (G, H, L).
- Wounded on the ground: writhe, clutch, call for help, crawl to cover, fire a sidearm, pass out (G, H).
- Self-aid: tourniquet, bandage (visible bandage), then limp (G, H).
- Get up after being thrown: physics blended back into a get-up clip (R, H).

## 11. Rescue and medical (saved for stage 3)
Drag, two-person stretcher, ambulance loading, shoulder carry, pick-up, rope rescue from cover, kneeling
treatment, CPR, helping a revived soldier to walk (P, R, H, N).

## 12. Squad behaviour and communication
- Hand signals: halt, move up, look, enemy, cover me, rally, hold fire; point at a target (G).
- Shout over shoulder; tap to move; radio use; map check; binoculars; spotting for another weapon (G).
- Bounding with cover fire; peel back one by one; break contact (made from sections 2, 4 and 5).

## 13. Special weapons and crews (each needs N)
- Machine gun team: carry, set up bipod, fire, change belt and barrel, feed, move (G, H, P).
- Anti-tank: shoulder the launcher, check backblast, kneel fire, reload with a helper (G, H, P).
- Sniper: crawl, settle, cycle bolt, spotter pair (G, H).
- Mortar team: set up, drop round, duck, adjust (G, H, P).
- Mines and charges: place, arm, probe (G, H).

## 14. Vehicles
- Mount and dismount (rear ramp, side, hatch); ride on top and jump off; head out of a hatch, duck, close it (G, H).
- Bail out of a burning vehicle; crew become infantry; shelter behind a moving vehicle and advance with it;
  throw self clear of tracks (G, H, R).

## 15. Surrender and prisoners
Drop weapon, hands up, kneel, be searched, be led away, be freed, rejoin (G, P). Interrogation stays out until
the battle has fog of war.

## 16. Idle life and weather
Breathing, weight shifts, scanning, cold hands and stamping, blowing on hands, adjusting helmet and straps,
drinking, wiping goggles, brushing off snow, nervous glances; each soldier offset so nobody moves in step (L, G).

## Systems the animation depends on (build these before most clips)
1. Layering and masks (upper and lower body), blend timing and transitions.
2. Aim layer and weapon IK, including left-side hand solving.
3. Cover reading: height, edges, side, safe lean distance, openings.
4. Weapon and rifle collision: switch to a compressed carry or tilt the rifle near walls and teammates.
5. Foot, knee and elbow fitting to ground, snow and slopes.
6. Ragdoll in and out, with get-up poses.
7. A pairing system that lines two soldiers up.
8. A rules table choosing animation from stance, suppression, wound, cover and order, with no snapping.

## Suggested order (proposal)
| Wave | Contents | Why |
|---|---|---|
| A | Systems 1-3 and 5; ready positions and aim; turns, starts and stops | Everything else sits on these |
| B | Trench and outdoor cover: peeks, aimed fire, blind fire, reload; the four suppression states | Biggest visible gain in the winter trench |
| C | Wounded reactions, self-aid, grenades, vaults, trench climbing, squad signals | Battle behaviour |
| D | Rescue and medical (already saved for stage 3) | Pairs and ragdoll, hardest alignment |
| E | Windows, doors, breaching, stairs, rooftops | Needs buildings and their cutaways first |
| F | Special weapons, vehicles, surrender, extra idle life | Needs the units and props |

All of this beyond stage 2's current list belongs in stage 3 or later unless the user moves it.

## How each clip gets accepted
Preview from the game camera and from the side; rifle never through the body or the cover it uses; feet and hands
planted where they should be; transitions in and out checked, not only the clip; both corner sides checked; seen
in the game on snow before it counts. Kimodo is expected to be weak at precise hand work, two-person contact and
poses that touch scenery: budget the agent's own editing there.
