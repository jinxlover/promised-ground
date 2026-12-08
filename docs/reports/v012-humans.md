# v0.1.2 track: humans (wave 5)

Branch `track/v012-humans`, worktree `E:/Dirtside-data/wt/v012-humans`, cut from `v012` at 6bd5d18 (W4 join; track/v012-mixamo merged).

## Status
**Done.** Release build: 0 errors, 55 warnings before and after (no new ones). My crash checks pass; each seen failing once.

## Done
- **Officer's own body** `soldier_officer.glb` (suit.py job "officer", build_soldiers.py): our plate and coat, a raised comb on the helmet's crown,
  four metal bars on the front edge of the orange shoulder, binoculars on a webbing strap at the chest, map case, holster. No peaked cap. He plays the
  sergeant's clips (`CrowdKind.SameClips`). The rules now say who the officer is (`BodyView.Officer`), and the crowd draws him in his body.
- **Each kind of soldier in his own body** (CrowdPart `RoleKinds`): sergeant, flamer, officer drawn as their own models; marksman, short gun and
  launcher wear the rifleman's body (`CrowdKind.SameBody`) with their own first person.
- **Lasers on the men** (B16 4.2): the old baked guns are cut off the bodies (`build_gore.py strip`); each man's laser is drawn on the Rifle joint
  in that joint's frame (grips and muzzle where the moves expect them): `held_laser_{rifle,gun,marksman,shortgun,pistol}.glb` (build_held.py,
  three levels each). The cartridge window and sleeve holes glow in the bolt's colour, dim with the charge left (`BodyView.Charge`), bright while
  firing (crowd.frag flag 64).
- **Real held items** (build_held.py): binoculars, rank bar, the flamer's bottle, the launcher's tube (crowd and held view), the folding tool
  (opened in the hands, folded on the pack), the Engineers' pick, cutters and sandbags. `work.json` kit pieces name their models. The box props are gone.
- **First person for every soldier** (build_fp.py): rifleman, gunner, flamer, sergeant, officer, marksman, short gun, launcher (tube up). Lasers keep
  their own textures (`own.<set>@<model>`, MeshPass). Legs views for the five bodies. Workers can't be driven, so none.
- **Men's gore** (build_gore.py `gore`): `<body>.gore.glb` for rifle, gunner, flame, sergeant, officer, worker: arms, legs, head and the lower half
  (part `halves`, the Hips joint), cut from the body, cut closed with raw flesh. GorePart uses them; the code-built `man_arm/leg/head/lower` are deleted.
- **Stumps** (build_gore.py `stumps`): raw caps where each part comes off, shown only when it is lost (u = -1 marks flesh, v the part's bit:
  CrowdLod.Pack numbers them 16 + bit for crowd_common.glsl `crowdLost`).
- **Clips**: getting up after a knock (Mixamo 323 back, 324 stomach; the rifle slung meanwhile), kneel at a body (618), hand over (150: Mixamo has
  no hand-over; its one-hand toss with the rifle kept up). All converter checks pass. Every man's body file lists his extra clips (`extras`) and a
  listed or kill clip that is missing is a load error, never skipped.

## Joint files changed
- `View.cs`: **report line:** `BodyView.Officer` (bool) and `BodyView.Charge` (byte, 0..255 of the magazine), filled in `BattleSim.cs` Show.
- `MeshPass.cs`: own sets may name another model's set (`own.<set>@<model>`); `MaxOwnSets` 64 -> 96.
- `CrowdPass.cs`: only a body's own set takes the look and the army's paint; `paint.glow*`/`own.glow*` runs get flag 64.
- `crowd.frag`, `gore_piece_own.frag`, `CrowdMesh.cs` (stump caps), `GorePart.cs` (men's pieces), `check_assets.py` (`@` sets, same-body names),
  `mixamo_clips.py` (acts copied to kinds that play another's clips).

- **Cards**: make.squad and make.officer rendered from their own bodies with their lasers (render_cards.py `armed`). The icon sheet is made at the join.
- **Bolts in first person** leave the held laser (HeldView.Sight, EffectsPart), not the rules' muzzle (the lasers track's note).
- **Kill clips**: tools/killbake --holds run again on the new models: every clip and every hold came out the same.
- Release list: `tools/release_needs.d/humans.txt` (81 files). GAME_BIBLE 8.24 rows written first.

## Checks (each run with `run.py --max 3`, each seen failing once)
| Check | Broken on purpose |
|---|---|
| `NoStandInsTests`: no body in bodies.json, nor the Sower, nor any kind of soldier, his first person or legs is a model made in code or said broken | soldier_officer.glb taken away |
| `NoStandInsTests`: every held thing, the opened tool and every kit model is its own model | held_tube.glb taken away |
| `NoStandInsTests`: each man's body has its gore file with six pieces, each cut closed, stump caps on levels 0 and 1; no man's piece built in code | soldier_officer.gore.glb taken away (also found a missing head cap on level 1, fixed) |
| `ShippedClipTests`: every kind of man (and his first person) loads every clip, every listed extra and every kill clip; 48 joints at most; clip numbers in a byte; moving acts travel | soldier_rifle_kneel_body.wlanim taken away |
| `HeldViewTests`: first person for all eight kinds loads, holds a laser or tube, its own sets have textures; every kit piece below the head | soldier_marksman.fp.glb taken away |
Also run once, all pass: B11SkeletonTests, B11ClipTests, V012KillPictureTests, B4GoreLookTests (now checks the gore files), B4WorkerLookTests, SkinnedLoadTests, HeldWeaponTests, V012BoltWindowTests (78).
Asset rules (`check_assets.py`): held_, kit_, the gore files and the first-person files pass. Every soldier body still fails the 512 px/m texel floor (440-470 px/m), as all of them did before this track; the officer is the same (464).

## Not done, and why
- The sergeant's acts for hand over and kneel at a body are the sergeant track's (same wave): the clips are ready as extras (`hand_over`, `kneel_body`) on every soldier.
- Mixamo has no hand-over move: `hand_over` is its one-hand toss with the rifle kept up (0150).
- The officer's chest binoculars stay on his chest while he raises the held pair to look (both show for those seconds).
- The game-wide estimate of model texture memory was already over check_assets' 0.8 GB note (2.08 GB); the officer adds 64 MB.
- Docs (BODIES.md, CONTRACTS) are the text-and-docs track's (W6).

## Clips converted (this track)
| Clip | Act / use | Mixamo |
|---|---|---|
| `up_from_back` | after knocked back, left, right | 0323 Getting Up From Back |
| `up_from_stomach` | after knocked forward | 0324 Getting Up From Stomach |
| `kneel_body` | sergeant: kneel at a body (extra, for the sergeant track) | 0618 Kneeling Inspecting |
| `hand_over` | sergeant: hand over (extra, for the sergeant track) | 0150 Toss Grenade |

Every other list (economy, crates, artillery, drive, kills, rooms, armour) was converted at the joins (W1-W4 join reports); kill clips baked at W3.

## Please try (owner)
1. Start a New Game and zoom in on a squad: every man holds a laser (blue rifles; the gunner's red; the marksman's and short gun's green). While they fire, the window and the sleeve's holes light up.
2. Find the squad leader: he is in the sergeant's own body (the number board on its staff, the pistol). Make an officer at the ship: he shows the orange comb on his helmet, bars on his orange shoulder and binoculars on his chest.
3. Let a flamer squad fight: the flamer wears his own body with the bottle on his back.
4. Drive a gunner, a flamer, a sergeant, the officer, a marksman, a short-gun man and a launcher (fire a rocket) in first person: each holds his own weapon; the bolts leave its muzzle.
5. Dig with an Engineer team: the folding tool in their hands, pick, cutters and sandbags on their packs.
6. Let bugs tear men apart (gore on Full): torn arms, legs, heads and lower halves are the men's own pieces, with raw ends; the bodies show raw stumps. A Tunnel bug's tear: the upper half ends at the waist.
7. Let a Shield bug knock a man down: he gets up (from his back or his front) instead of popping up.

## Questions for the owner
1. Every squad leader is now drawn in the sergeant's own body, with the tall number board on its staff (before, sergeants looked like riflemen). Keep the board on every leader?
2. The officer is the squad's own man made officer (as the rules have it); he is drawn in the officer's body while he is its officer. Right?
3. Mixamo has no hand-over move; the sergeant's hand over is a short one-hand toss to the mate. Fine, or should a hand-over be made in Blender?

## Review (wave 5, adversarial pass)
Checked against the brief, B4 section 4 (items 4, 8, 9, 10, 12, 14), B7 2.5 B-C and 2.6, B11, B16 4.2 and q62: every named clip list (economy, crates, artillery, drive, rooms, armour, kills, lasers) has its files on every man's body; death falls are capped at 1 m by the Mixamo converter (CAP, mixamo track); kill clips, gore pieces, stumps, lasers, officer, held items, tool, kit, tube and every first person are in and listed in `release_needs.d/humans.txt`.

Fixed:
- **Getting up was out of step with the rules.** The rules let a knocked man go the moment his lying ended, while the picture then played an 8.5 s Mixamo get-up (2.3 s more lying at its start, 2.4 s standing still at its end). He slid across the ground lying down while the rules ran and fired. Now: the get-ups are cut to the rise itself (frames 57-192 and 44-179, 4.5 s each, re-converted, all checks pass) and the rules hold him `knock.getUp` s (4.5, kills.json) still and doing nothing, then free him. The picture starts the get-up the moment the rules stand him up, and never for a man left lying wounded.
- **Own texture sets near the limit.** 92 distinct own sets ship already against `MeshPass.MaxOwnSets` 96: the next track's models would have thrown "more than 96 own texture sets". Raised to 160 (descriptor room only).

Left as noted above: the officer's chest binoculars show while he holds the pair up (a model change to fix: the strap pair is part of his body mesh).

`View.cs`: no change in this review. `knock.getUp` has no settings line: it must match the get-up clips' length, so it isn't a balance number.
Checks (each `run.py --max 3`): V012KillTests knock check now also needs the slow get-up (broken once: the get-up phase switched off, it failed); ShippedClipTests man clips pass. Release build: 0 errors.
