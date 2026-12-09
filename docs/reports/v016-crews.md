# v0.1.6 crews (plan item 9)

Branch `track/v016-crews`, worktree `E:/Dirtside-data/wt/v016-crews`. Done. Builds clean (no new warnings). No tests or checks run, per the owner's rule.

## What was built
- **Gun pits: crew at real posts.** Each mortar and howitzer has five places in the gun's own frame, turning with it (`war.json` `gunCrew`): layer at the sight, loader at the breech (the mortar's beside the muzzle), ammo carrier at the shell crate, commander a step apart, and a hand-over spot. Taken from the gun models (`build_bastion.py`): clear of the wheels, shield and trails. The able men take the jobs in that order, so if the layer falls the next man steps up. Code: `src/Dirtside.Sim/Battle/BattleSim.GunCrew.cs`. Used for new pits, guns set up again and the battle's own guns (the old ring round the axle is gone).
- **Work from each shot** (`Tube.ShotAt`): the howitzer's layer pulls the lanyard, everyone ducks from the blast, the loader works the breech lever, the carrier lifts a shell from the crate, carries it to the loader and holds it out, the loader rams it home, the commander points out the target. Between shots: the layer stays at the sight (the mortar's kneels at it), the rest wait at their posts. A mortar's loader holds the bomb at the muzzle until it fires. Timings in `gunCrew` with settings lines (Artillery tab, "Gun crews").
- **Seven Mixamo moves, all files already on this PC** (`tools/mixamo/clips.json`, every check passed): wait at post 0717 Idle, lay 0924 Button Pushing, load 0923 Push, duck 0944 Ducking, lanyard 0931 Pulling A Rope (first pull), breech 0930 Pulling Lever, point 0864 Pointing Forward. Lifting uses the existing 0638, carrying the existing carry clips, the mortar layer the existing kneel (0618).
- **Rifles slung** for all crew moves (the picture stows them).
- **Howitzer tank:** new places in the turret (`howitzer_tank.vehicle.json`, and the build script): commander standing at the open back left, layer on the seat under the sight hood, loader right of the breech, ammo carrier at the ready shells in the right wall. They do the same work as a pit crew. Its crew is now the sergeant and riflemen, so no rocket tube. Textures untouched.
- **Ox:** its crew ride inside and are not drawn. Only the rail gunner shows, kneeling on the back deck at his gun's grips, rifle slung (`ox.vehicle.json` "crew"; the build script writes it too).
- New acts (`Lay, Load, Ears, Pull, Swab, Spot, AtPost`) appended to `Act`. **View.cs changed:** the enum only.
- GAME_BIBLE register 8.26. Release list has the 28 new clip files.

## Not proven (only the game can show it)
- How the posts look against the real models (no picture taken: the game is the owner's to run).
- Men walking round as the gun turns: the posts turn with the barrel, so on a big turn the crew walk or run round with it.
- The Ox gunner's kneel against his gun's height.

## Please look at (the owner)
1. A howitzer pit firing: layer at the sight, loader behind the breech, carrier bringing shells from the crate, commander pointing; all duck at each shot; no rifles in hands.
2. A mortar pit firing: layer kneeling at the sight, loader holding the bomb at the muzzle until it fires.
3. A howitzer tank firing: crew spread in the turret, working; nobody with a rocket tube.
4. An Ox: nobody sitting on its outside; one gunner at the rail gun on the back deck.
5. Kill one man of a pit's crew: the others move up into his job.

## Question for the owner
- The Ox's hatches are shut in its model, so its commander stays inside. Want an open commander's hatch with him showing in it? That needs a change to the Ox's turret model.
