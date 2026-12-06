# b5-look-wire (Build 5, wave 4, item 32): report

Branch `track/b5-look-wire` in `E:/Dirtside-data/wt/b5-look-wire`, cut from build5 after the wave 3 join (9bbb6a0).
Art (palette amounts, textures, spires): `art/b5-look` in `E:/Dirtside-data/wt/b5-look-sheet-art`, commit b2049e3. **Not approved.**
Samples for the owner: `E:/Dirtside-data/build5-prep/look-renders/ground-r1/ground_textures_r1.png`, `.../spires-r1/spires_r1.png`
(OWNER_LOOP.md has a new round 1 section; nothing overwritten).

## Done
- **Merged the look-sheet code** (`track/b5-look-sheet`) into this branch first: build5 did not have it, and every colour slot drawn here lives there.
  Conflicts with liquid-look (W3) kept both (liquid block beside the colour slots).
- **Ground from the look** (ground.frag, ground_common.glsl): living or dead comes from the land only (`living()`, twin of `Ground/GroundNumbers.cs Living.At`).
  Wet, low ground near water is alive (fungus with fleshy patches and pale caps). High, dry ground is dead (ash with pale drifts). Bare dead rock on steep or high ground is basalt.
  Trodden ground goes grey; dug ground, foxholes and spoil are tephra; burnt ground is char. About half is alive (`ground.alive` 0.5).
- **Glowing cracks**: `Ground/GlowField.cs` picks a few remote volcanic districts from the seed (dead ground, `districtFar` from both starts) and marks squares.
  Never within `startClear` (1500 m) of our landing or of the circle orbit saw the Hive in. Never inside our influence (`EdgeDepth`, with a margin). The land map
  carries it in its alpha and is worked out again whenever `InfluenceVersion` moves (`LandMap.Keep`). The shader draws thin, sparse, dull deep-red lines only there,
  never on living or dug ground. Tunnel cracks and heaves never glow (only districts do).
- **Tufts** (ground_grass.vert): fewer on ash (`ashTufts`), height and curl from data, ash and trodden tints. **Stones**: basalt on dead ground, pumice/tephra lumps.
- **Far land map** (LandMap.cs): dead ground takes the same ash tint, so the wide view matches.
- **Textures**: `GroundPass.TextureFiles` loads fungus / ashclods / tephra / ashmud where a whole pair exists, today's otherwise. Made by `build_ground.py --planet`.
- **Spires**: `tools/blender/build_spires.py` (Blender CPU) makes spire_a, b, c and spire_stump. Colours come from the look; LOD0 is at most 1,776 triangles, LOD1 114.
  `GroundDressing.TreeNames` uses them when all four exist, dead trees otherwise; the war litter's dead trees then become stumps.
- **Motes and vents** (`Ground/GroundMotes.cs`, `FxParticles.Motes/Vent`, fx.comp small kind 6): spores over living ground, embers over burnt ground and cracks,
  smoke over the nearest vents. Only within `moteReach` of the camera and none in the wide view; at most 600 motes and 2 vents. 0 on build5.
- **Dust from data**: look `dust` and `dustPale` (today's values) colour bursts and earth hits on open ground, and fx.comp's dust puffs.
- **Char stays** (WarGround.cs): under lasting fires, under buildings that fall (the ruin fades, the char stays) and under vehicle wrecks (cleared later, the char stays). No regrowth.
- **Docs**: ART.md section 0 tables and a "how the game draws it" block; GAME_BIBLE 8.14 register row for the planet's ground, spires and cracks.
- On build5 every new colour equals the one it is measured against, and every new amount is 0 or 1. So **nothing changes on screen until the owner's yes**.

## Data keys added
- planet.json look: colour slots `dust` and `dustPale` (slots 48, 49; `LOOK_SLOTS` 50), and the block `look.ground` (alive, flesh, caps, drifts, basaltSteep, ashTufts,
  tuftHeight, tuftCurl, crackWidth, crackEvery, crackDark, districts, districtRadius, districtFar, startClear, spores, embers, moteReach, vents). Each has a
  settings.json line (group "How the ground varies"). On build5, fungusMat/Flesh/Cap, wildAsh, ashDrift, trodden and basalt changed to the colours they are measured against.

## Lines outside my files
PlanetLook.cs (GroundLook record, two slots), FrameLighting.cs + lighting.glsl (three vec4: lookGround, lookTufts, lookCracks), FrameRenderer.cs (one Fill line),
fx.comp (mote kind, dust colours), Play/WarSight.cs (one line: `Map.Keep(_war)`), settings.json, GAME_BIBLE.md. View.cs untouched.

## Checks (tests/Dirtside.Tests/LookWireTests.cs), each seen failing once
- The ground look loads, and a missing key fails by name (broke: spores read without a check: failed). The ground shaders compile (broke: a typo in ground.frag: failed).
  New textures and spires fall back to today's (broke: `||` for `&&` on the pair: failed).
- No glowing square inside a test influence circle or near a start, and something does glow (broke: the influence skip removed: failed).
- Spires load under budget (art copy via DIRTSIDE_SPIRES; broke: a cut file: failed). LookSheetTests still pass. Build: no new warnings (52 before and after).

## Could not do / notes
- Vent smoke is particles (fx), not the volume pass's smoke column: LiveVolumes can only be reached through EffectsPart, which another track owns this wave.
- No cooling cracks in the landing ring: your 1.5 km rule wins.
- Nothing was run in the game. The game's ground may read lighter or darker than the Blender sheet. The textures were calibrated so the look's scale matches.
- The art branch predates the liquid block: at the merge, keep build5's `look.liquid`.

## Please try (after the owner approves the look and the lead merges art/b5-look)
1. From the highest camera: fungus in the valleys, ash on high ground? Can you tell ours from theirs?
2. Shell a fungal field: char and ash that stays? Clear a wreck and let a ruin fade: is the char still there?
3. Fly to a volcanic district (far from both starts): thin dull-red cracks, never orange? Build out toward one: the cracks under your influence go dark.
4. Zoom in on soldiers and bugs on fungus and on ash. Check the spores and embers near the camera, and the spires in the woods.
5. Frame rate in the wide view on a big fight, against Build 4.

## Questions for the owner
1. Vent smoke is particles now. Want the full volumetric column there later (it costs a volume slot)?
2. Volcanic districts: 4 of them, about 650 m across, at least 3 km from both starts. Right size and count?
3. Spires (spires_r1.png): tall ribbed horns with fins. Is that the look you want, or more bulbous and fleshy?

## Review (adversarial pass, 4d8c787)
Found by reading; fixed and built; LookWireTests + LookSheetTests run once after (6 passed).
1. **Bug, visible on build5:** `FxParticles.Small` overwrote every "earth struck" tint with the look's dust, so concrete/stone hits (grey grit) and workers' dig puffs (pale clay) turned dark brown; `Blast` dropped the per-burst colour variation. Fixed at the source: EffectsPart's `Earth` now reads look `dust`; the overrides are gone. Dig clay puffs follow `tephra / stoneChalk` (dug tephra; equal today).
2. **Missing:** "cracked rock where humans and war go" (AC section 3). Ground burnt through by war now cracks dark (`crackDark`, 0 today), and those cracks never glow. Glow stays districts-only.
3. **Shader risk:** the crack noise's `fwidth` sat inside a per-pixel branch (undefined derivatives at district edges). Now read in uniform control flow, only when cracks are on.
4. **Owner budget:** spores and embers could reach 1200; now at most 600 together (the art round's 400 + 200 fits).
5. **Critic C-AC:** ART.md's first flesh guess was still the near-blood 0.30, 0.16, 0.15; now the art round's duller, browner 0.22, 0.14, 0.13 with the "blood never passes for fungus flesh" rule.
Checked and sound: glow never inside influence or within startClear (cell margin covers the map's blur; recomputed on InfluenceVersion), the land map's new alpha is read only by the ground (ui.frag uses rgb), no new sim state to save, textures and spires fall back by whole sets, GroundMotes is picked up by LiveRun's reflection.
Notes: vents keep smoking over a district our influence has reached (only its glow goes dark). `GroundMotes`' wide-view cut-off (600 m) is a code constant.
