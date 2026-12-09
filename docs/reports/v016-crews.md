# v0.1.6 crews (plan item 9)

Branch `track/v016-crews`, worktree `E:/Dirtside-data/wt/v016-crews`. Done. Builds clean (no new warnings). No tests or checks run, per the owner's rule.

## What was built
- **Gun pits: crew at real posts.** Each mortar and howitzer has five places in the gun's own frame, turning with it (`war.json` `gunCrew`): layer at the sight, loader at the breech (the mortar's beside the muzzle), ammo carrier at the shell crate, commander a step apart, and a hand-over spot. Taken from the gun models (`build_bastion.py`): clear of the wheels, shield and trails. The able men take the jobs in that order, so if the layer falls the next man steps up. Code: `src/Dirtside.Sim/Battle/BattleSim.GunCrew.cs`. Used for new pits, guns set up again and the battle's own guns (the old ring round the axle is gone).
- **Work round each shot:** first the crew make ready for 1 s (`gunCrew.ready`, `Tube.Hold`): the howitzer's layer pulls the lanyard, a mortar's loader lets the bomb go, the rest duck; then the round leaves and they stay down a moment. The making ready is taken out of the reload, so the guns fire as often as before and the player's salvos still land together. Then the loader works the breech lever, the carrier lifts a shell from the crate, carries it to the loader and holds it out, the loader rams it home, the commander points out the target. Between shots: the layer stays at the sight (the mortar's kneels at it), the rest wait at their posts. A mortar's loader holds the bomb at the muzzle until it fires. Timings in `gunCrew` with settings lines (Artillery tab, "Gun crews").
- **Eight Mixamo moves, all files already on this PC** (`tools/mixamo/clips.json`, every check passed): wait at post 0717 Idle, lay 0924 Button Pushing, load 0923 Push, duck 0944 Ducking, lanyard 0931 Pulling A Rope (first pull), breech 0930 Pulling Lever, point 0864 Pointing Forward, the tank layer seated 0775 Sitting Gun Motion. Lifting uses the existing 0638, carrying the existing carry clips, the mortar layer the existing kneel (0618).
- **Rifles slung** for all crew moves (the picture stows them).
- **Howitzer tank:** new places in the turret (`howitzer_tank.vehicle.json`, and the build script): commander standing at the open back left, layer on his seat under the sight hood, loader right of the breech, ammo carrier at the ready shells in the right wall. The layer lays and fires the gun from his seat (new Mixamo move 0775 Sitting Gun Motion, rifle put away; there is no standing room under the roof); the others work standing as a pit crew does. A fire mission's shell waits 1 s for the crew to make ready; a shot the player fires by hand goes at once. Its crew is the sergeant and riflemen, so no rocket tube. Textures untouched.
- **Ox:** its crew ride inside and are not drawn. Only the rail gunner shows, kneeling on the back deck with his hands on the gun's grips (the kneeling aim with the rifle put away; the kneeling fire's kick while it fires), rifle slung (`ox.vehicle.json` "crew"; the build script writes it too).
- New acts (`Lay, Load, Ears, Pull, Swab, Spot, AtPost`) appended to `Act`. **View.cs changed:** the enum only. Each shell's 1 s of making ready is new rules timing (data: `war.json gunCrew.ready`, settings line).
- GAME_BIBLE register 8.26. Release list has the 32 new clip files.

## Review fixes (second pass)
- Howitzer tank layer no longer sits idle holding his rifle: seated lay and fire, rifle slung.
- Ox rail gunner no longer stands idle or plays the medic's kneel: kneeling aim at the grips.
- The carried shell is no longer put in the carrier's hands by the rules (it stuck to him outside crew work and kept him off shell runs); the view draws it while he carries. `BattleSim.cs` view line changed.
- Lanyard pull and duck now come before the blast (see "Work round each shot"). Lanyard clip re-cut to frames 56-100 so the stroke ends as the round leaves.

## Not proven (only the game can show it)
- How the posts look against the real models (no picture taken: the game is the owner's to run).
- Men walking round as the gun turns: the posts turn with the barrel, so on a big turn the crew walk or run round with it.
- The Ox gunner's kneel against his gun's height (grips 0.74 m over the deck, 0.45 m in front of his feet).
- The tank layer's seated move against the sight hood and its wheels.

## Please look at (the owner)
1. A howitzer pit firing: layer at the sight, loader behind the breech, carrier bringing shells from the crate, commander pointing; heads down and the lanyard pulled just before each shot, not after; no rifles in hands.
2. A mortar pit firing: layer kneeling at the sight, loader holding the bomb at the muzzle until it fires.
3. A howitzer tank on a fire mission: crew spread in the turret, working; the layer seated with his hands at the sight, no rifle; nobody with a rocket tube.
4. An Ox: nobody sitting on its outside; one gunner kneeling at the rail gun's grips on the back deck.
5. Kill one man of a pit's crew: the others move up into his job.

## Question for the owner
- The Ox's hatches are shut in its model, so its commander stays inside. Want an open commander's hatch with him showing in it? That needs a change to the Ox's turret model.
