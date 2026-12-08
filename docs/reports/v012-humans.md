# v0.1.2 track: humans (wave 5)

Branch `track/v012-humans`, worktree `E:/Dirtside-data/wt/v012-humans`, cut from `v012` at 6bd5d18 (W4 join; track/v012-mixamo merged).

## Status
Models, picture code and clips in; checks being written (see "Not done yet").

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

## Not done yet
- Checks (NoStandInsTests, ShippedClipTests, HeldViewTests), release list, final build.

## Clips converted (this track)
| Clip | Act / use | Mixamo |
|---|---|---|
| `up_from_back` | after knocked back, left, right | 0323 Getting Up From Back |
| `up_from_stomach` | after knocked forward | 0324 Getting Up From Stomach |
| `kneel_body` | sergeant: kneel at a body (extra, for the sergeant track) | 0618 Kneeling Inspecting |
| `hand_over` | sergeant: hand over (extra, for the sergeant track) | 0150 Toss Grenade |

Every other list (economy, crates, artillery, drive, kills, rooms, armour) was converted at the joins (W1-W4 join reports); kill clips baked at W3.

## Please try (owner)

## Questions for the owner
