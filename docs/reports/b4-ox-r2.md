# b4-ox-r2: the Ox model, round 2

Branch `track/b4-ox-r2`, worktree `E:/Dirtside-data/wt/b4-ox-r2`, cut from `build4` (0ad0ae5). Follows the owner's words on round 1 (`E:/Dirtside-data/build4-prep/tank-renders/OWNER_LOOP.md`): "the back rack the machine gun should be attached to the railing with a box at the bottom of it representing ammo, and an animated ammo belt. Add more details as well but the rest is good." Shape, layout, proportions and colours are round 1's.

## Done
- **Rear machine gun on the deck rail** (`rail_gun()` in `tools/blender/build_ox.py`): a square pintle post bolted to the deck at the back rail's middle and clamped to the rail, a yoke, the gun looking back (receiver, feed cover and tray, spade grips, slotted jacket, flash hider). Ammo box (painted coat, lid, latch, handle) in a tray on an arm off the post, right under the feed, below the rail. The belt rises out of the lid's slot and curves into the feed tray. The gun is now part of the **hull** piece; round 1's turret gun and its mount are gone.
- **The belt** is its own mesh node `belt` under the hull's LOD0 in `ox_hull.glb` (hull frame, no offset; 192 triangles; also inside LOD0's merged mesh, so it draws today). Its UVs lie in one strip of the hull's maps; the strip holds 20 rounds, the belt shows 19. How to animate it is written in `ox.vehicle.json` `"belt"`: in the game's UVs, `uv_rect` [0.862, 0.02, 0.898, 0.98], `period_v` 0.048; sample at `v - period_v * fract(rounds fed)` for any vertex inside `uv_rect`; rounds then move from the box into the gun, one period per round fired. LOD1 has no belt.
- **Riders re-checked:** seats are now two rows at x -2.45 and -3.05 (were -2.55, -3.15). The back row's middle seat is the gunner's (`rear_gun.gunner_seat` 4): the grips are 0.2 m behind him. The side seats are 0.9 m from the gun and box. `rear_gun` is now in the hull's frame: `at` (muzzle) and `pivot` (pintle top).
- **More detail** (whole tank 35,056 triangles at LOD0, 10,880 at LOD1, inside the truck's 40k / 12k): wider bevels on the hull core, sponsons and turret walls; weld beads at the nose tip, down the hull walls, across the back and up the turret's corners; panel lines on the deck, nose, gun back and stowage; bolt rows round the turret's foot, the hull walls, the back, the white plate, the orange plate, the mantlet and the barrel collars; links with grousers, a guide tooth and end connectors; two toothed rings on the sprocket and on the idler, hub drums with bolts; road wheels with rims, hubs and bolts; spare links on the nose under two bars; a tow cable with eyes and clamps on the left wall; two track bars and a hammer in clamps, three water cans in a rack on the right wall; stowage boxes on the hull's back corners, left wall, turret sides; a rolled sheet strapped under the turret's back band; driver's hatch on hinges with a handle and two periscopes; commander's and loader's hatches on hinges with handles; three periscopes before the commander; hinged slit lids; lamps with guards; tail lamps; exhaust outlets with guards; lifting eyes; a whip aerial; a middle rail along the deck sides.
- **Chips and dust** through the existing masks: chip order (arm alpha) is lowest low on the tank and on thin edge faces, so paint goes there first; painted grey is lighter low down and iron and rubber go dusty (Diffuse). Vertex dirt and edge wear as before.
- **The pale line on cut plate edges** (VEHICLES.md section 2): every black plate's edge faces (deck and nose strips, roof slates, hatches, skirts) map across a strip that is dark with a pale line through its middle.
- **Neck test fixed** as the review asked: the Ox on a plateau whose edge drops 2.5 m just past its muzzle, the bug 11 m out at the bottom.

## Files outside my list (smallest change)
- `tools/blender/check_assets.py`: one line, a mesh node named `belt` is allowed under ox_hull's LOD0.
- `tests/Dirtside.Tests/OxModelTests.cs`: length ranges follow the move (hull 7.9-8.3 m with the rail gun out back, turret 3.8-4.2 m without it); one new case: the hull loads with a `belt` node that has a mesh.

## Fixed along the way (found in my own renders)
- **Edge wear faded whole plates.** `common.edge_wear` writes wear per vertex, and our plates share corners with their bevels, so every plate took its corners' wear. Round 1's assets had this too (its renders didn't show the vertex colours). Now the colours sit on face corners and only the thin edge faces keep the wear.
- **Small painted parts would always show bare metal.** Swatch parts (rails, bolts) had chip order 0.12, under Registry Issue's usual wear (about 0.3), so in the game they'd show bare steel. They now hold their paint (0.65).
- Renders use the exported .glb files and their maps, coloured the way crowd.frag reads the masks, so chips and wear show. `-- neck` renders only the two neck pictures.

## Renders (`E:/Dirtside-data/build4-prep/tank-renders/`, round 1 untouched)
ox_r2_front34, ox_r2_rear34, ox_r2_side, ox_r2_top, ox_r2_rtscam (115 m across, 46 degrees down, 18 degree lens: PlayApp/PlayCamera/OrbitCamera), ox_r2_rtscam_zoom (the tank's pixels from rtscam, blown up 5x), ox_r2_mg, ox_r2_neck_level, ox_r2_neck_dipped. Note appended to OWNER_LOOP.md as "Round 2 (done)". Not approved: waiting for the owner.

## Checks (crash checks only; the game was never run)
- `OxModelTests`: 5 cases pass (one run at the end). The new belt case was seen failing once on purpose (looked for a node that isn't there), then restored.
- `tools/blender/check_assets.py`: the three Ox pieces pass (hull 29,184 / 8,708, turret 4,780 / 1,588, gun 1,092 / 584). The 8 other failures are the same ones that were there before.
- The exported belt's UVs checked in the .glb: v 0.068 (box) to 0.98 (gun), u 0.866 to 0.894.

## For b4-ox (wave 3)
- Everything in the round 1 report's "For b4-ox" still stands (machine paint zones, pinned sizes, Carrier).
- `rear_gun` moved from the turret's frame to the hull's (`"piece": "Hull"`), with a `pivot` and `gunner_seat`.
- Animate the belt from `ox.vehicle.json` `"belt"` (see Done). The belt's triangles are both in LOD0's merged mesh and in the `belt` node; scrolling every vertex whose UV is inside `uv_rect` needs no separate draw.
- `size.rail_gun_out`: the rail gun's muzzle is 0.78 m past the hull's back.

## Questions for the owner
- Is the rail gun where you meant (middle of the back rail, looking back), and does the box and belt read?
- Round 1's turret sweeps its back corners over the front row of riders when it turns (corner radius 2.55 m from the ring). Unchanged here; say if the deck or the turret should give way.
