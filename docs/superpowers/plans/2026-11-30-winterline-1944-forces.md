# Winter Line: 1944 USA and Germany forces (what stage 2 needs now)

**Goal:** replace the present-day placeholder forces with 1944 US and German ones, first for the supply-truck cook-off
clip: winter 1944 on the existing map, a US 2.5-ton CCKW-353 truck hit by a German Panzerschreck team, with every
soldier and vehicle in view period correct. Then Task 8b (cook-off research, effects, capture) runs on that scene.
**Sources:** design doc ("What done means", "Final proof"), stage 2 plan ("Change from the user" sections),
`docs/ww2-roster-1944.md` (section 8A, markings rule), SDD reports for tasks 2, 3, 4, 5, 6, 8, 8a and the tank pass.
**For every agent briefed:** read `Desktop\AI STUFF\AAAGENTSLOOKHEREFIRST\lore\INDEX.md` (open only matching stories:
borrowed commit, 40 GB shot run, clean check that checked nothing, toy-town grid, invisible truck) and section 1 of
`AgentInstruction.md`. Check `Desktop\AI STUFF\Tools` (ArtCraft CLIs) before making images. No downloads or installs
without the user's approval (sound files are pre-approved; nothing else).

## User rules built in
- Every model: one agent builds it, a second textures it, a third (who did neither) checks the textures up close and
  from the game camera. Up to two fix rounds, then report what is left; never pass a fault silently.
- Real counterparts, small details changed. No real logos, names or unit codes; no hate symbols (roster markings rule:
  US white star allowed; no eagles, runes, skulls; red cross replaced by our own medic marker).
- Destroyed parts are modelled (hub stumps, torn canvas, bent bows), never just hidden.
- Good enough at normal game view; textures themselves must be high quality.
- Tests scaled to the change; stills only, no progress videos (clips are made and kept on E:, shown only at the end).
- No optimisation before the final 60 fps gate (Task 9). Report load time and VRAM; do not tune.
- Factions, units, weapons, vehicles, uniforms and their sounds are data, so later periods are new files, not code.
- Existing animation clips are never re-solved or re-exported (see "Weapons and bodies without touching the clips").

## What the renderer does today (checked in code)
- Colour = one of 11 shared **tiling** library sets (`MeshPass.MaterialLibrary`: bark, twig_card, planks, burlap,
  metal, snow, earth, paint, cloth, skin, leather; 512-2048 px, Diffuse / nor_gl / arm) times the glTF material's
  base-colour **tint**. The material **name** picks the set (`cloth.jacket` = cloth set, own tint). Images inside a glb
  are ignored (exports use `export_image_format NONE`).
- UVs are box-projected **in metres** for tiling (`common.box_uv`). No unique unwrap, so nothing can be painted on one
  spot of a model: no white star, no stitching, no worn wood grain along a stock, no per-part grime.
- Vertex colour is **masks**, not colour: r snow allowance, g dirt, b cavity, a edge wear. Snow and dirt patterns use
  bind-pose positions on skinned meshes. Per-instance params: tone, snow, fade, mud.
- Skinned meshes share MeshPass's material sets. One descriptor set per library entry (fixed count).
- `check_assets.py`: triangle budgets (tank 80k/20k, carrier 40k/12k, soldier 30k/8k, trees 60k/20k, bushes 8k/3k,
  **everything else 3k**), library-only material names, no texture-size or memory budget. It already fails the
  shipped `soldier_skinned` on older rules.
- VRAM now: library textures about 0.2 GB, volumes about 0.85 GB (16 volume slots, all used) on a 12 GB card.
So today a texture agent can only choose names, tints and masks. That cannot meet "high quality textures", and
markings cannot exist. Task 1 fixes this before any texturing is judged.

## Weapons and bodies without touching the clips
- The rifle is merged into `soldier_skinned(_b).glb`, rigid on joint `Rifle` (child of LeftHand); the clips solved
  both hands to its grips. Rebuilding the rig with `export_clips.py export` moves the Rifle bind 3.8 mm and rewrites
  every `.wlanim`, so that command is **banned** for this work.
- New soldier bodies are exported by a new body-only exporter that **copies the shipped skin** (29 joint names,
  parents, inverse binds) from `soldier_skinned.glb` and fails if anything differs by more than 1e-6. No vertex is
  weighted to `Rifle`. The 11 clips then play unchanged on every new body.
- Weapons become their own models, drawn as rigid one-joint skinned instances whose matrix is the soldier's `Rifle`
  joint (from the shipped bind and `Pose.ModelMatrices`). Each weapon is modelled in the Rifle joint frame (metres,
  bore +Y, top +Z, right grip (0, 0, -0.05), handguard (0, 0.22, -0.012)), with an optional hold offset in its data.
  M1 and Kar98k (about 1.1 m) fit the current 1.06 m rifle's grips almost exactly.
- Panzerschreck (1.64 m): hold offset puts the tube on the right shoulder above the rifle line; the gunner uses only
  kneel_aim, kneel_fire, idle_ready, crouch_walk and run (role data lists allowed clips). If it crosses the helmet in
  the aim clips, use a hand-authored static pose (below) rather than a new clip.
- Static poses (seated truck crew; Panzerschreck aim fallback): small JSON files of joint rotations on the shipped
  skeleton, loaded as one-frame poses and blended like clips. They are new data, not clip exports.
- Ragdolls already override the Rifle joint as a dropped body; the attached weapon follows it, sized from its data.
- Crossing checks (weapon or arms through thicker winter clothing) are **report-only** (ruling S4): fix what reads at
  game view, accept slight overlaps up close.

## Tasks
Asset agents work in Blender and Python only; C# agents run one at a time (shared `bin/obj`). Everyone stages and
commits only their own files by path; no one edits another task's files. GPU work: at most one game capture and one
Blender render or bake at a time, each with time and memory limits.

### Task 1a: export conventions (C# agent E1, small, first; unblocks the builders)
Files: `tools/blender/common.py`, `tools/blender/check_assets.py` (+ selftest), `docs/asset-conventions.md`.
- Own texture sets: material name `own.<set>`; maps at `assets/textures/models/<model>/<set>/{Diffuse, nor_gl, arm}.png`
  (sRGB albedo; OpenGL normal; AO, roughness, metal). UV0 for `own.*` parts is a unique unwrap in 0..1 with margins.
  Library materials keep working unchanged for scenery.
- Helpers: unique unwrap with island margin, texel-density report (px per metre per set), export that keeps `own.*`.
- check_assets: `own.*` maps exist, power of two, at most 2048 (truck, soldier bodies) or 1024 (weapons, cargo, debris);
  UVs inside 0..1; density floors (soldiers 512, weapons 1024, truck 384 px/m); estimated texture VRAM for the whole
  asset folder, failing above 0.8 GB for model sets. Budgets: `truck` 40k/12k with parts like the carrier
  (Cab, Hood, Bed, Canvas, Tailgate, Wheel_[LR]n, Cargo_*, Door_*, Seat_*, plus wrecked-state parts), `soldier_*`
  bodies 30k/8k, `weapon_*` 6k, `cargo_*` and `debris_*` 2k. Fix the old soldier_skinned false failure.
- Verify: selftest catches each new rule on a broken file; existing assets still pass. Commit.

### Task 1b: own texture sets in the game, and an inspection capture (E1, after 1a)
Files: `Render/MeshPass.cs`, `Render/SkinnedMeshPass.cs`, `Assets/GlbLoader.cs` (if needed), `Program.cs`, tests.
- Material sets become library sets plus one set per `own.*` material found in loaded models (loaded once, shared by
  both passes). Snow layer, dirt and wear masks, params and tint (white for `own.*`) work the same.
- `--inspect <glb> [--state S] --view close|game`: renders one model in the real renderer on the snow field under the
  scene sun, four turns up close plus the default game camera, with a soldier for scale; weapons shown in a soldier's
  hands. This is the checker's tool. Startup log prints texture VRAM.
- Proof: a checker-pattern test model with a letter in one corner shows the right way round (no flipped V, sRGB right,
  normal map lit from the right side), and a deliberately wrong one is visibly caught. Library-only scene captures
  hash-equal to before. Suite passes.

### Task 2: separate weapons, body-only soldiers, static poses (E1, after 1b)
Files: `tools/blender/export_body.py` (new), `Scene/Units.cs`, `Render/LookTestWorld.cs`, `Anim/` (pose loader),
`assets/anim/poses/*.json`, tests.
- Body-only exporter and its skin-equality check (above). Weapon attachment as above, with data: id, model, hold offset,
  muzzle, grips, ragdoll box, sound id, magazine, tracer loading and colour.
- Static poses: `seated_driver`, `seated_passenger`, and `pzs_aim` only if Task 4's check needs it.
- Proof without new art: split today's soldier into body plus rifle model; captures at three times match the merged
  version within anti-aliasing noise. A seated pose sits on a box at seat height without crossing it. Suite passes.

### Task 3: factions as data (C# agent E2, after Task 2)
Files: `assets/data/factions/{us_1944,de_1944,modern_placeholder}.json`, `assets/data/{weapons,munitions}.json`,
`Scene/Gunfire.cs`, `Scene/Munitions.cs`, `Scene/TrailEmitter.cs`, `Audio/SoundTable.cs` (keys only), loaders, tests.
- A faction file: id, period, side, tracer colours, bodies and their tone variants, roles (rifleman, leader,
  at_gunner, at_loader, driver, passenger) with body, weapon and allowed clips, vehicles. Replace the hard-coded
  `"a"/"b"`, `soldier_skinned*.glb`, `Weapons.RifleA/B` and the leader rule with lookups.
- 1944 entries, research-tagged like the roster: M1 Garand (clip ping; a leader's marking clip may be tracer), Kar98k
  (no tracer), RPzB 54 rocket (about 110 m/s, motor burns out about 2 m past the muzzle, smoke both ends, no long
  trail; replaces the PG-7 profile for this munition), 88 mm HEAT on a soft vehicle, US 105/155 mm and German 8 cm
  mortar HE for background fire, Mk 2 and stick grenades, Teller mine. Sound rows already exist for these.
- Present-day units become the `modern_placeholder` faction: kept for regression tests and to prove a second period
  loads, never placed in 1944 scenarios. Missing or unknown ids: `AssetException` naming the file.
- Verify: both 1944 factions and the placeholder load; the old look scene with the placeholder faction is
  hash-equal to before. Suite passes.

### Task 4: soldiers (builder S, texturer Soft, checker), starts after 1a
- Builder S (`tools/blender/build_soldier_1944.py`, own blend on E:, never saves `soldier.blend`): US winter
  infantryman and German winter infantryman, two silhouettes each (US: M1943 jacket; wool overcoat. Germany:
  greatcoat; reversible parka grey side out), all 1944 kit from roster section 2 (M1 helmet with net vs flared M42
  helmet; light canvas webbing vs dark leather Y-straps, rifle pouches, fluted gas-mask canister). Same body weights
  and skeleton; clothing kept close to today's shell at shoulders and arms. Masks (snow, dirt, cavity) set by the
  builder. Exported with `export_body.py`. Also a Panzerschreck gunner with the shield version (no hood or mask needed).
- Texturer Soft (`tools/blender/texture_soldiers_1944.py`): wool, herringbone, canvas, leather, painted steel, skin;
  seams, pockets and wear in the normal and albedo; US warm olive-brown with light canvas, German cool grey-green with
  dark leather; winter grime. No eagle or badges; plain NCO helmet bar allowed.
- Check: `--inspect` close and game, plus a lineup capture of both factions in the snow; crossing report on the 11
  clips. Faction read from the game camera must be clear by helmet outline and colour value alone.

### Task 5: weapons and rocket (builder W, texturer Hard, checker), starts after 1a
- M1 Garand, Kar98k, RPzB 54 with shield, RPzB rocket (in flight, and a carried pair for the loader). Built in the
  Rifle joint frame; muzzle and grip points in data. Texturer Hard: walnut or beech stock with grain along the part,
  parkerised and blued steel, olive launcher paint with chips, rocket markings as plain stencil shapes (no real text).
- Check: close renders and in a soldier's hands at game view; Panzerschreck aim checked against the helmet.

### Task 6: CCKW truck, cargo, wreck parts (builder V, texturer Hard, checker), starts after 1a
- Builder V (`tools/blender/build_truck.py`, as the carrier per the task 5 report): CCKW-353 cargo truck with winch at
  public dimensions (6.86 x 2.24 x 2.77 m, 4.17 m wheelbase, ten tyres), open canvas-top cab, half doors, fixed-side
  bed, bows and canvas tilt, tailgate, fuel tank, spare wheel. Parts and sidecar (wheels, steering, contacts,
  collision boxes per part, seat markers for the crew). States: intact; damaged (hit area holed, canvas torn,
  tyres flat); burnt-out (bows bare, tyres burnt to rims and hub stumps, bed boards charred through, cab seats to
  springs). Separable pieces with modelled breaks: hood panel, tailgate, doors, wheels, canvas shreds, jerrycans.
  Cargo set with a declared load: jerrycans, small-arms ammo boxes and crates, mortar ammo tubes, ration boxes.
- Texturer Hard: olive drab paint with wear, rust and road grime; canvas tilt; rubber tyres that read as rubber at
  game view; wood bed; white star on hood and doors (allowed); burnt set (soot, scorched primer, rust, ash) as its
  own texture sets for the burnt-state parts. No bumper codes or names.
- Check: `--inspect cckw --state intact|damaged|burnt` close and game, plus scale beside a soldier.

### Task 7: the winter 1944 truck scene (E2, after Tasks 3-6 pass their checks)
Files: `assets/scenarios/winter_1944_truck.json`, `Scene/LookTestVehicles.cs`, `Scene/LookTestBlasts.cs`,
`Scene/Squad.cs` (faction mapping only), README.
- Same map. Side a = US, side b = Germany; the existing squad layout gets 1944 bodies, weapons and roles. The truck
  drives the carrier's route with seated driver and passenger. The Panzerschreck team (gunner and loader with Kar98k)
  takes over the scene's rocket: visible launch, backblast both ends, flight, 88 mm hit on the truck. The other
  scripted present-day fire is mapped to 1944 munitions or removed: no 125 mm, 30 mm or PG-7 anywhere, no tank coax
  or carrier HMG unless the user picks the tank option below. Stage 1 soldier statues are not used in 1944 scenes.
- Damage: truck state switches scripted (damaged at the hit; burnt once flames hide the change), pieces fly as
  closed-form arcs with their collision boxes; crew react or ragdoll against the truck.
- Verify: stills from the game camera at the hit, early fire and late burn plus one close still; nothing
  present-day visible (scripted list check plus a look); determinism hash; one validated capture; suite passes;
  load time and VRAM reported. Then Task 8b proceeds as planned on this scene.

## Order and parallel work
1a first (short). Then in parallel: builders S, W and V (Blender only), and E1 on 1b then 2. E2's Task 3 after Task 2.
Texturers start when their builder hands over; their final in-game check needs 1b (and Task 2 for weapons in hands).
The checker works per batch as each texturer finishes. Task 7 after everything passes. Approximate agents: 2 C#,
3 builders, 2 texturers (Soft: soldiers; Hard: weapons, truck, cargo), 1 checker kept for all batches so faction
consistency is judged by one eye (start a fresh checker if its context grows large). Fix rounds resume the same
texturer. Every agent writes its report early and keeps it current, so a cut-off run resumes cheaply.

## Risks
- Rifle bind drift if anyone runs the clip exporter: banned here; the body exporter's equality check stops it.
- Thicker winter clothing and the long launcher cross bodies in some clip frames: report-only, fixed where visible.
- UV flips, colour space or normal convention errors make good textures look wrong: Task 1b's test model.
- Load time rises with full-size PNGs (no compression until Task 9); VRAM estimate about +0.5 GB, within budget.
- Removing the tank changes the approved stage 1 picture: comparisons with `STYLE_ANCHOR.png` become look checks.
- Volume slots are full: new cook-off volumes in 8b need the slot chain extended (8b's job).
- Historical details flagged [?] in the roster (open cab in winter, shield version, tracer colours) are checked
  before they go into data; uncertain ones are marked in the data files.
- Shared checkout: path-only staging and serial C# builds; check_assets and common.py belong to 1a only.

## Needs the user's decision
1. **The tank and troop carrier on the winter map.** Recommended: drop them from the 1944 scene (the CCKW is the moving
   vehicle). Alternative: build an M4 Sherman now with its own builder, texturer and checker; it is reused for D-Day.
2. **Optional:** if procedural textures (loom) fall short on cloth or wood, ask to download a few CC0 scanned material
   sets from Poly Haven (sizes given at the time). Default: no download.

## What the D-Day showcase adds (planned separately later)
- Beach map: tide flat, shingle, seawall, bluff, one draw; water, surf, spray, wet sand; rising tide.
- LCVP with working ramp (then LCA, LCM, LCT); DD Sherman and dozer Sherman, intact and knocked out.
- US summer assault soldier (assault vest, life belt) and German summer coastal soldier; boat-section roles.
- Weapons: M1 carbine, BAR, Thompson, M1919A4, M2HB, bazooka, 60 mm mortar, flamethrower, bangalore, satchel;
  MG 42, MP 40, 8 cm mortar; muzzle, tracer and sound data for each.
- Obstacles (Belgian gates, stakes and log ramps, hedgehogs, tetrahedra, wire, "Minen" signs) and defences (MG
  pillbox, Tobruk pit, casemate with side embrasure and one gun, trenches, mortar pits).
- New motion (wading, ramp exit, bipod and tripod MG, mortar crew, carrying wounded): needs new clips, so it needs
  a way to add clips without re-exporting the existing ones, confirmed with the user first.
- Background ships, bomber and P-47 flyovers, rocket-craft salvo; many more soldiers; its own sound; saved as a
  repeatable scenario that writes the performance report for the 60 fps gate.
