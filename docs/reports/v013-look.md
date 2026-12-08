# v0.1.3 look track

Branch `track/v013-look`, worktree `E:/Dirtside-data/wt/v013-look`, cut from `v013`. Playtest items #8/#32, #44, #47, #25, #27, #24, #22, #7.

## Status
Done in code. Release build: 0 errors, 49 warnings (all older; none new). The four crash checks pass, and each was seen failing once.

## Items
- **#8 / #32: our side at night.** Our men, labourers, vehicles and buildings get a soft, cool light and a pale edge at night (`oursAtNight` in `lighting.glsl`, used in `crowd.frag` and `place.frag`). The ground, the bugs and their works stay dark. Grown bug works never get it; the other bug works (the Hive, Warrens, holes) are marked with `Cut.W` = 1 so they don't either. Night still cuts what the soldiers see in the rules. The pink/red night-fight glow (#5) is unchanged. New numbers in `planet.json look.day`: `oursFill` 0.12, `oursRim` 0.3, `oursPlaces` 0.07, each with a settings line.
- **#44: lakes.** Water has a deep blue-teal colour (`look.water`). It mirrors at least `waterMirror` (0.12) of the sky. At night the moon puts a soft sheen over the whole lake and a brighter path towards the moon (`look.day.lakeMoon` 0.08). Zoomed far out, lakes stay water: they used to turn into the land map's dark brown, which looked like a pit. The land map and minimap water is now the New Game map's blue (`mapWater`).
- **#47: sight overlay.** The developer's "What the chosen squads see" view now applies the night's cut, as the rules do (`BattleSim.Sees`). It covers each chosen squad's full day reach, and draws a solid ring at how far it sees now and a dashed ring at how far it sees by day.
- **#25: laser glow.** Bolts are slightly dimmer: core 24 to 19, sheath 5 to 4, halo 0.8 to 0.65. By day a bolt's glow in the air stays within a few of its reaches; it used to add to every pixel, which tinted the whole screen. At full night that glow is exactly as before, so #5 is untouched.
- **#27: smoke and washed-out men.** Screen smoke is greyer, keeps a low fill, and is darker inside and underneath, so it shows depth instead of flat white blobs (`volume.comp`, white carved smoke only). Bolt light on surfaces is a share of its light (`bolts.onSurfaces` 0.4), and within `bolts.soft` (1.5 m) it stops getting stronger, so a man firing is lit, not bleached.
- **#24: coal mine boxes.** The ore lumps are now broken lumps of rock (`BoxShape.Lump`, `ore_lump.*`, the same shape as the field stones). Coal is a little glossy, and the faces turned up catch the ore's glint. The pale slab on top of each lump is gone. The big black slab by the mine was a row of stand-in boxes for the goods the mine held. Goods beside a building are now that good's own pile model (`pile_<good>.place`), filling as the building fills.
- **#22: north up.** In a war the view starts and resets north up (`PlayCamera.NorthYaw` 0: map -Z up, +X right), the same way the New Game map and the minimap draw it. The compass arrow now points up at the start. The battle behind the menu keeps its old turn.
- **#7: Warrens.** Clicking a known Warren (or the Hive) chooses it. Its panel shows its health, "Rooms cleared N of M" and "Floor N of M" while it is cut. PageUp/PageDown step its floors. The cut still opens only close up and in sight.

## Files outside my list (one line each)
- `src/Dirtside.Sim/Battle/BattleSim.Debug.cs`: `Sees` applies the night (a developer view only), and there is a new `SightOf`. `View.cs` is unchanged.
- `src/Dirtside.Sim/War/V012Data.cs`: `DayLook` gains `OursFill`, `OursRim`, `OursPlaces` and `LakeMoon`; `BoltsLook` gains `OnSurfaces` and `Soft`.
- The frame block gains `nightSeen` at its end (C# and GLSL). `DayClockTests` was changed to match.
- `Places/WarYard.cs`: it no longer draws goods boxes beside modelled buildings.

## Only the owner's play can confirm
- How dark the night is overall, and whether our side reads well without looking fake. The numbers are in Settings, under "Day and night".
- Lakes by day and by moonlight, near and from the whole-planet view.
- Laser brightness. The night fights' glow is untouched on purpose (#5).
- How the smoke looks, the ore lumps, and the coal pile beside the mine.
- North up: the sun now falls across the screen differently at the start. Smoke scripts that assume +X is down the screen (`PlaySmoke` "near 1 +X") now point another way.
- Choosing a Warren, its panel, and stepping its floors close up.

## Questions for the owner
- #8: I read "can't see your own men or base" as lifting only our side, not the whole night. The ground and the bugs stay as dark as before. Is that right?
- #22: north is the top of the New Game map and the minimap (map -Z). Should the view also start north up in the test battle, or keep its line across the screen as it does now?

## Crash checks (`tests/Dirtside.Tests/V013LookTests.cs`; each seen failing once)
1. The new numbers load, are finite and above 0, each has its settings line, and the shaders use them. Broken by dropping the `lakeMoon` settings line: it failed.
2. North is up in a war: forward is map -Z and right is +X. Broken by setting NorthYaw to 90: it failed.
3. A known Warren is chosen; ours, unknown ones, ruins and works with no floors are not; a cut Warren tells its floor. Broken by letting an unknown Warren be chosen: it failed.
4. Every shader compiles, the ore lump ones included. Broken by a typo in `ore_lump.frag`: it failed.
- Also run once, because my changes touch them: `DayClockTests` (the frame block) and `SettingsTests`. All pass.

## Review (8 Dec)
Each item checked against the playtest evidence and the owner's notes. #5, #17, #29, #30, #33, #42 untouched. No behaviour toggles; new numbers are in data with settings lines.
- **Fixed: lakes (#44).** In `ground.frag` the new comment had swallowed two statements on the same line: water lost its occlusion (0.62) and kept the ground's translucency. Split back out.
- **Fixed: night light (#8/#32).** A bug work's roof piece was drawn with `Cut = default`, so it could take our side's night light; it now keeps the building's `Cut.W`. A filled bug hole also gets `Cut.W` 1.
- Checked and sound: north up (camera yaw 0 gives map -Z up, +X right, the same as the New Game map, the minimap and the compass); Warren choosing, its panel and floor keys; the sight view uses the rules' own night test; ore lumps and pile models (every `pile_<good>` exists); bolt glow by day stays near the beam, night as before.
- Left as is (small): a chosen Warren's panel reads its health from the war, not from what we last saw. Ctrl+number on a chosen Warren saves it as a building group.
- **For the merge into main-dirtside:** main now has render-perf, which also adds to the frame block (`outputSize`, fog after the night block) and changes `volume.comp`. `nightSeen` must sit in the same place in `FrameLighting.cs` and `lighting.glsl`, and `DayClockTests` must match both.
- Build: 0 errors. `V013LookTests` (4) pass after the fixes.
