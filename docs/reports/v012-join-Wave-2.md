# v0.1.2 join, Wave 2

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Done.

## Mixamo
`track/v012-mixamo` was already merged in Wave 1 (no commits beyond `v012`). Nothing to join.

## Joined (in order)
1. `track/v012-crates`: clean.
2. `track/v012-entrench`: three conflicts, both sides kept.
   - `BattleSim.Bands.cs` and `BattleSim.Orders.cs` (`GroupInfo`): entrench's `Stance`/`HoldFire` and crates' `Carrying` both filled.
   - `BattleSim.Orders.cs` (`Give`): entrench's line (Entrench and Stance are squad orders; Entrench only in a war) with crates' `CrateHeard` call put back after `TakeBack`, where crates had it.
   - `CommandPanel.cs`: a cell is lit for Hold fire, the stance set, or a crate switch that is on.
3. `track/v012-lasers`: clean.
4. `track/v012-artillery`: two conflicts, both sides kept.
   - `CrowdKind.cs`: the act fallbacks for the crate acts and `Drag` side by side.
   - `CommandsDraw.cs`: artillery's fire-mission marks while aiming, and crates' red Unload ring where a crate can't stand.
5. `track/v012-maps`: clean.
6. `track/v012-warrenart`: `GAME_BIBLE.md`. Both added a section 8.20. Lasers keep 8.20, warrenart is now **8.21**. Its report and `tools/blender/bugworks/{stacks,hive_inside}.py` point to 8.21.

No joint file was changed by the joins. `View.cs` was not touched.

## Named human clips converted (crates' and artillery's lists; entrench, lasers, maps and warrenart named none to wire)
Converted with mixamo's `tools/blender/mixamo_clips.py`, for all four soldier bodies. Every converter check passes (slide, under ground, seam, bent joints, decode).
| Act | Clip | Mixamo |
|---|---|---|
| CrateLift | `crate_lift` | 0638 Lifting Object (as `lift`) |
| CrateCarry | `crate_carry` | 0550 Walking While Carrying (as the team carry) |
| crate team stopped | `crate_carry_idle` | 0635 Box Idle |
| CrateLower | `crate_lower` | 0724 Dropping, first half |
| SetDown (runner, gun crew) | `set_down` | 0724 Dropping, first half (as the worker's) |
| Drag (gun crew) | `drag` | 0932 Pull Heavy Object. Mixamo's clip pulls on the spot, so it plays in place with no speed |

- Picture: `CrowdKind.CrateCarryIdle`. A crate team that stops plays the hold, not a walk frozen mid-step (`CrowdPart`). The rifle is slung for SetDown and Drag as it already was for the crate acts.
- The converter has a new `acts` command: it writes the body.json acts without converting every clip again. The worker's file came out unchanged.
- New files are listed in `tools/release_needs.d/join-wave2.txt`.
- Not done here: the lasers track's reload candidates (176/181/175/177/155). Reload is already a Mixamo clip, so nothing was waiting on them. The new laser weapons still need binding to the Rifle bone (lasers report, W5).

## Build and checks
- The solution builds with 0 errors after every join and at the end (55 warnings at every build).
- No conflict forced a logic rewrite, so no track's checks were run.
- My part only: `B11ClipTests` now also needs SetDown, CrateLift, CrateCarry, CrateLower and Drag on every soldier, plus the crate hold. All 6 pass. Broken once on purpose (CrateCarry taken out of `soldier_flame.body.json`) and it failed.

## Questions for the owner
- None new.
