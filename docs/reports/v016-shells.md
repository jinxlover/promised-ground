# v016-shells: artillery rounds you can follow through the sky (plan item 11)

Owner: "add fully modeled round to the artillery units that you can follow the arc of through the sky for both bugs and humans".

## What I found
- The rules never flew a shell. A shot only booked a burst (a place and a second). Nothing was drawn between the gun's flash and the blast.
- Indirect fire today: our howitzer and mortar pits (player fire, their own fire, the Spectate barrage), the howitzer tank, and the Glue bug (smoke, gas and blast pods; resin at spotlights).

## What I did
- **Rules.** Every artillery round now keeps its muzzle and the moment it left (taken from the gun's own Shot), and flies a plain fall at 8.83 to its burst, arriving at the burst's place and moment. The burst itself is unchanged. One copy of the sum, `RoundPath`, for rules and picture.
- **The gun's flash** now points the way its round really leaves. **The howitzer tank's barrel** is shown laid at that same angle (before: a made-up rise with range, about 7 degrees off).
- **Models, real, own textures** (GAME_BIBLE 8.26 first): the Drum's 155 mm shell, the Pestle's 81 mm bomb (fins, charge rings), each also as smoke (grey band), and the Glue bug's grown pod (amber gall, veins, hard nose, a crown of dry resin threads). Tracer pellet in our rounds' base. Script: `tools/blender/war/build_rounds.py`. Stills: `E:/Dirtside-data/v016-prep/shells/`.
- **Picture** (`Effects/FxRounds.cs`, shaders `round*`): each round drawn at true size, nose along its flight, spinning, its nose on the arc (it leaves the muzzle nose first and strikes the burst point). Drawn as a moving thing (TAA velocity, sun shadows). Our tracer glows orange, a pod's skin glows faint amber; a pod's contents tint it (smoke, gas, crude, resin). A faint streak of its own light lies along the last 1.2 s of the path it flew, never thinner than 1.5 pixels, so the arc reads from the commander's height. Pods show only where we watch. Hundreds in the air: one instanced draw per model, nothing allocated per frame.
- **Numbers** in `planet.json` look.rounds, with settings lines (Planet tab, "Rounds in the air").
- **Icon**: Shells redrawn to match the new shell.

## Review fixes
- **Vertex colours were missing from the five models** (Blender's exporter writes the *render* colour layer, and only the active one was set). Without them every pod was tinted all over and the cavity shading was gone. Fixed in `build_rounds.py`, models rebuilt; all five GLBs now carry COLOR_0 (pod skin marked, cavity 0.8-1.0). Textures came out unchanged.
- **Shadow after the last round lands:** the shadow version now bumps once more when the count drops to zero.
- **Rejected:** "frame set bound in the shadow pass". MeshPass and GroundPass already bind the same frame set in their shadow passes; round.vert reads only the frame block (binding 0), never the shadow map, so the binding is legal.
- **For the lead:** own texture folders now 125 of 160 (this track adds five). Watch the total after joining.

## View.cs (line for the lead)
- Added `RoundKind`, `RoundView` and `ISimView.CopyRounds` (default: none). Nothing existing changed.

## Build
- `dotnet build Dirtside.sln -c Release`: succeeds, no new warnings. The seven new shaders compile (both variants) through the game's own ShaderLoader, offline.

## Not proven (nobody has run it)
- Never seen in the game. Brightness of tracer, glow and streak are first guesses.
- No crash check written or run (the lead's).

## Touches other tracks' files (small)
- `BattleSim.Fires.cs`, `BattleSim.Squads.cs` (v016-sim's area): one Launch line each gets a last argument.
- `BattleSim.War.GunTank.cs`: the barrel pitch line and one Launch line.
- `planet.json`, `PlanetLook.cs`, `settings.json`, `tools/release_needs.txt`, `assets/ui/icons/atlas.png`: additions only; may need a hand merge.
