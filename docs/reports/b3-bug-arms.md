# b3-bug-arms (Build 3, wave 1): Glue bug grenades, Flame bug body and weapon

Status: done, 5 Dec 2026. Branch `track/b3-bug-arms` (from `build3`). Built whole solution: 0 errors, no new warnings.
Tests: `B3BugArmsTests` 4/4 pass (each broken on purpose once and seen failing), `SaveTests` 7/7 pass.

## Done
- **Glue bug grenades** (`Bugs.cs` `Censes`/`GrenadeFor`, `Fight.cs` `Lob`/`Land`, `Fires.cs` `Puff`). Smoke always known; gas and HE only with `HiveMind.Known` bits. Rule: gas at a dug-in or bunkered gun with our melee within `spray.closeAt`; HE at men in the open, or when gas isn't known; else smoke. Each throw shows a Shot from the bug (30 mm: flash and tracer, no gun sound). Glue stops; `Splash()` stays, unused.
- **Smoke:** a Cloud `spray.smokeWide` across, `spray.smokeSeconds` long. **Gas:** Cloud kind 1, `gasWide`, `gasSeconds`, a `Gas` happening (Size = radius). `Smoked()` skips gas.
- **Gas on men** (`Fires.cs` `Airs`/`Gassing`/`Sleep`, once a second): inside, `Gassed` grows and nerve drops by `gas.nerve` (they break and run); at `gas.dropAfter` he falls asleep: Down, Stable, Asleep, no bleeding. `Men.cs` `Wounded`: a sleeper never gets up by himself. Outside, `Gassed` fades by `gas.fade`. Bugs ignore gas. The F12 heal cheat wakes them.
- **HE:** a blast of its own number (9, `BugHe` in `Fires.cs`), `spray.heKg`, the usual `Blast()`; counted in `Tally.Blasts`.
- **Flame bug** (`Role.Taper`, kind `bug_taper`): `Tapers()` walks behind the melee to `flame.reach` of the nearest man it sees, stops, burns every `flame.pause`. `Gout`/`Burn` (`Fight.cs`): Shot from the mouth, Fire at the landing, damage/press/nerve within `flame.wide`, x `flame.dugIn` for men in trenches. Leaves a fire (`_fires[128]`) that burns men `flame.hot` a second for `flame.burn` s (`Burning`, once a second). Shell `flame` multiplies reach, width and heat. No allocation (checked).
- Rockets prefer Flame bugs (`Men.cs`). `HiveMind.MeleeWon` counts men killed or downed by a bite (`Fight.cs` `Struck`).
- Dev names: shells "bug smoke", "bug gas", "bug grenade"; trade "Flame bug"; a sleeper's health line says "asleep from gas (until carried)". `SmokeNow` counts smoke only.
- **F12 cheat:** "Flame bugs" in the Put list (added last, so older numbers keep their meaning).
- **Picture:** `EffectsPart` draws `Gas` with `LiveVolumes.Gas`: the white smoke, tinted pale straw (0.95, 0.92, 0.72), lower and flatter. `SettingsCounts`: new causes "Bug grenades" and "Flame bugs", and counts `Gas` and `BugHe`.

## Not done
- No "teach the hive" cheat: gas and HE only appear once the hive-learns track (wave 2) sets the lesson bits or adds a cheat. Fire nests and lessons are theirs.
- The settings panel (`SettingsPart.cs`, not mine) doesn't print the new `Gas`/`BugHe` counts yet; the new kill causes show up by themselves.

## Joint additions
- None to joint files. Outside my list, one unavoidable word: `BattleSim.Muster.cs` `Insect()` maps `Role.Taper` to `TaperKind` (otherwise placed Flame bugs would be Blade bugs).
- New private state in my files: `_fires`, `_fireN`, `_gassedAny` (saved by the usual save; `SaveTests` pass). Blast number 9 = bug HE (sound falls back to the grenade sound by size).
- `LiveVolumes.Lasting` gained an optional `tall` argument (default 1).

## Doc lines
- GAME_BIBLE register: **Taper (players: "Flame bug").** Problem: our line digs in, and bites do less to men in a trench. Shape: the resin-and-heat belly of a Hearth worker, fed coal or crude, thrown as a burning gout that pours into trenches and leaves a fire. Price: soft and slow, must close to 25 m, crude-fed ones burst when they die.
- DOCTRINE 3c: the Censer is the **Glue bug** to players (it now throws smoke, then gas, then HE grenades); the Taper is the **Flame bug**.

## Owner's play list (please try, F12)
1. Start a battle or war. F12, Cheats: put "Glue bugs" and "Blade bugs" about 40 m in front of a squad that is shooting. Do you see each Glue bug's throw (flash from the bug), then white smoke land on the guns?
2. Gas and HE need the Hive to learn them (wave 2 adds the lesson or a cheat). Then: a pale low haze on a dug-in squad; men break and run, those who stay lie down asleep and never get up by themselves. HE: small bursts. Can you tell the three apart from the normal camera?
3. F12: put "Flame bugs" (with Blade bugs in front) before a dug-in squad. Can you pick the Flame bugs out? Do they burn men out of the trench, and do the fires stay a few seconds? Do rocket soldiers go for them?
4. F12: put "Flame bugs, crude-fed" beside plain "Flame bugs". The crude-fed ones should burn wider and further. Numbers: F1, "spray", "gas", "flame".

## Questions for the owner
- `flame.wide` (2.5) is read as the burn's radius (5 m across), not its width. Too big or right?
- Gas also stops a wounded man bleeding (he falls asleep, stable). Wanted, or should gas let the wounded bleed?
- Throws and gouts show as a 30 mm flash with no sound (bugs have no sounds yet). OK as a stand-in?

## Review (5 Dec 2026)
Read the whole diff against the plans (A items 1 and 2 steps 3, 4, 6; Z-critic 7; EXEC 4.2). Sim/renderer split, no per-tick allocation, numbers in data, save (automatic, `SaveTests` passed) all fine.
- **Fixed: gas was rarely chosen.** The rule "our melee within `spray.closeAt` of the target" looked only at the *nearest* bug and refused if that was a Glue or Flame bug, which is often the thrower itself. Now `MeleeNear()` asks whether any standing Blade, Shield or Truck bug is that close (no allocation).
- **Fixed: play item 4 could not be tried.** The F12 Put always makes plain-shelled bugs, so a crude-fed Flame bug only appeared in a war. Added "Flame bugs, crude-fed" at the end of the Put list (shell "crude").
- Left as is: deaths from a lingering fire (not the gout) count as "Wounds, later" in the counts panel, like other delayed deaths. Rockets add Flame bugs to their list but give them no extra weight (the Truck bug keeps its own).
- Built the whole solution (0 errors); `B3BugArmsTests` 4/4 pass.
