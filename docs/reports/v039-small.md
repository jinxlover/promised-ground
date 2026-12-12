# v0.3.9 small fixes (N1, issue 32)

Not seen in play: no game runs and no tests, as the rules for v0.3.9 say. It builds.

## Shots stop at unfinished buildings

**Cause.** Shots, looks and steps all ask one grid of what stands (`Footing`). A building was put into it only by `Finish`, so until the last stone was laid nothing was there.

**Now.** `BattleSim.Rise` (`War/BattleSim.War.cs`) puts the whole block in as soon as any work has been done on the outline, at the finished height and size. It is asked where buildings grow: ours once a second (the player's and the computer's), the bugs' each tick. An outline nobody has begun still blocks nothing. `Structure.Risen` remembers it and is saved; a war saved before v0.3.9 gets it within a second of loading.

What follows from that:
- **It is solid, not only a screen.** Bodies and vehicles go round it, as round the finished building. Anybody inside when work begins can walk out: a step is refused only when it goes from outside to inside. That is the rule that already held at the moment a building was finished.
- **Enemy rounds that meet it now hurt it,** and bugs on the attack claw at it. Blasts always did hurt it.
- **Builders.** On big buildings the ring of work places cut the corners, so some places lay inside the walls and could no longer be reached. `Spot` moves those straight out through the nearer wall. This also helps men who mend big finished buildings. Builder bugs held at a wall's corner count as at work when they are within `masons.reach` of the wall.
- **Built over a standing one of ours (Improve):** the old building's block does the work while it stands. If it falls first, the new outline's block goes in.
- **Gates:** the leaves don't swing before the gate is finished, so until then the ways go round it.
- **Destroyed or taken down before it is finished:** the block goes with it.
- **Walls** needed no change: each piece stands as soon as it is laid. Trenches, pits, wire, traps, mines and burrows don't block when finished, so they don't before.

## Flares shelved

The sergeant's kit has no `item_flare` (`data/battle/items.json`). It was the only place that gave them out; the rest only moved them between men. The code, the models and the numbers stay. `docs/CONTROLS.md` says they are shelved.

- **Nights are darker for our men until flares come back.** Night sight is unchanged and the spotlight still lights the ground.
- A war saved before v0.3.9 keeps the flares its men already carry, and they will fire those.

## Worth a look in play
- A squad behind a half-built bunker or works: no shots through it, either way.
- A large building (the works) built by a full Engineers team from start to finish: nobody stuck at a corner.
- A vehicle parked on an outline when work begins: it should drive off.
