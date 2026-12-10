# v0.3.1 track: melee (plan 07)

Branch `track/v031-melee` in `E:/Dirtside-data/wt/v031-melee`, from `c13d6a56`. The whole solution builds in Release with 0 errors and no new warnings. Every shader also
compiles offline (ShaderLoader.CompileAll, no graphics card). No tests were written or run, and the game was not run.

## What it does now
- **Big bugs charge.** The Tunnel bug, the Shield bug and the Hive guard charge. Before each charge the bug braces: it stops, turns slowly, digs in and goes still. Men in the lane who see it may dive clear.
  The bug then runs straight through. Men fly to the side they stood on, and a man under its feet is knocked flat. Each man is struck once per charge. A tank trap, a heavy vehicle, a big body or a wall stops it in a stumble.
  After the run it skids round, comes back to the men it knocked down and mauls them: it bites off limbs while they still live, bites them in half and tosses them. Hurting it badly makes it let go.
  Wild bugs tear at the dead (each body once). A household that is holding or falling back doesn't charge. The double right-click press order (`Household.Forced`) charges even one man.
- **Trucks get shoved and rolled.** A charge shoves a light vehicle. If the bug hits it from the side hard enough, the truck rolls over (real roll physics in the rules). Riders are thrown off and
  hurt, a man under the falling side is crushed and knocked flat, loads are set down and a towed gun is unhitched. A tipped vehicle can't drive or fire and blocks like a wall.
  Engineers turn it back onto its wheels, before building and mending (N8). The Construction Vehicle does it faster with its arm. The Construction Vehicle's label then says "Righting a vehicle".
- **Small bugs use their own weapons.** The Blade bug and the Biter cock their weapon, then strike. Each blow lands on an arm, a leg, the body, the head or the rifle. A man who survives a blow is staggered.
  A blow can tear off a living man's limb. A Biter can snap a rifle: the man can't fire or use the bayonet, and he walks to a crate, a depot or the ship to re-arm. His label says "Re-arming".
  This applies in first person too. Pack moves: three Blade bugs pull a man apart, or two Biters cut him in half. The partners walk to their places beside the main bug.
- **Lost limbs are mended.** A torn man goes down with a heavy wound and bleeds 2.5 times as fast. A medic carries him to the hospital. After `medics.limbHeal` (240 s) he comes back whole, with his weapon.
- **What you see:** new acts (brace, skid, stumble, ready) and new bug clips. The men's maul and pack clips, and the charge and truck falls, are made with `tools/killbake` and `tools/thrownbake`, which now fall at 8.83 m/s2.
  New Mixamo clips for the men: under a charge, diving clear, lying with a torn arm or leg, and standing or running with no weapon. Rolled trucks and their wrecks lie on their side or roof.
  There is dust at the brace, the skid, the stumble, the slide and the landing. At gore Off a man's lost limbs are drawn on whether he is alive or dead, and blood pools show as dark wet ground.
- **Live Jolt ragdolls.** Men near the camera who are thrown, knocked or dying become live ragdolls, pulled to where the rules put them. The number at once is set by `ragdoll.most`; past it, men use the baked falls.
  When a dead man comes to rest, his pose is frozen as a still. A living man blends into his get-up. Tears turn joints off, except at gore Off.

## View.cs / WarView.cs / SideView.cs
- **View.cs:** `BodyJob.ReArming` was appended, in a block marked v031-melee. It goes with the words "Re-arming" in data/interface.json ("jobs").
- **WarView.cs:** no change. `WreckView.Lies` (from the contract) now also sets 0x80 when the vehicle rolled to its left. This is written in docs/ONLINE.md.
- **SideView.cs:** no change.

## Changes from the plan (deviations)
1. Under a live ragdoll, the ground is a tilted box that follows the man, not a 64 by 64 height field. The binding gives no safe way to reach a body's height field. `ragdoll.patch` x `patchSpacing` set the box's size.
2. A man held by a bug (kill, maul or pack move) keeps the baked killed_ clip. Those clips are Jolt simulations of exactly that hold. Live pins on the drawn bug were not built, so the shared pin table was not moved either.
3. A limb torn from a live man flies as today's rigid gore piece, and the live joint breaks. It is not a separate ragdoll piece, so `ragdoll.pieces` is not read.
4. On a living ragdoll, weak joint motors (`ragdoll.living` of the bake's torque) hold his limbs. On a dead one the motors stay on for `ragdoll.effort` seconds, then go slack. There is no "tucked guard" pose.
5. A small bug's strike clip is chosen per bug, not by the part it aims at. The aim is decided when the blow lands, after the clip has started.
6. The tipped vehicle's lying box uses the geometry the picture rolls the hull about (the wider of track and box). Because of that, the roof's box sits further out than the plan's "moved by its track".
7. A wreck's roll side is kept in `Wreck.Lies` as bit 0x80, so the guest draws it rolled the right way.
8. The Aide's teams (the commander's) right a tipped vehicle near them first. Before, they took no vehicle work at all.
9. The old single-kind charge numbers (`kills.json charge` least, look, length, wide, speed, cooldown, knockSpeed, knockUp) were removed, together with their "Tunnel bug charge" settings group. The numbers now come from `charge.by`.
10. `torn_lower.wlanim` was kept as it was. Every bake of a move that cuts a man in half writes the same file, so I put back the shipped one.

## Files outside melee's own list (small hunks)
- `Battle/BattleSim.Bugs.cs` (bugmove): only the strike block of `Fights`, for the cock.
- `Battle/BattleSim.Steer.cs`: first person with no weapon (the contract says Steer.cs is melee's).
- `View.cs`: `BodyJob.ReArming` appended.
- `data/interface.json` (medbug): one word, "reArming".
- `docs/design/DOCTRINE.md`: 3b now reads "tear the dead apart where they lie" (N7).
- `assets/models/*.body.json`: bug acts, and the men's extras for the new clips.

## What the joiner and lead must know
- Join last, as the contract says. Expect conflicts in these places:
  - `Bugs.cs`, in the strike block (bugmove's lunge comes first; the cock sits at its end).
  - `CrowdPart.cs`: regroup and medbug hunks.
  - `LiquidColours.cs`: medbug's salve.
  - `kills.json`: rewritten by `killbake --holds` (formatting only).
  - `data/battle/settings.json`.
- Every man's body now loads `knocked_under`, `dive_left`, `dive_right` and the six new `killed_*` clips (KillClips.Men). It also loads the new extras (`wounded_*`, `unarmed_*`, the nine new thrown falls).
  If any of these files is missing, the game fails to load. They are all committed, and `tools/release_needs.txt` lists them.
- KnockBase moved up by six, because six moves were added at the end of kills.json.
- The crash check (plan 07 E.6) should cover a charge into men and a truck with riders side-on, a maul, a pack move, a Biter snapping a rifle and the re-arm, a torn man healed in a ward, righting, save and load mid-roll, and a wild bug at corpses.
  `RagdollLive` needs a skeleton and Jolt but no graphics card, so it can be stepped headless if the check wants to.
- Not online: nothing new is sent beyond the contract's fields. Live ragdolls are picture only.

## Needs the owner
Nothing was downloaded. The Mixamo clips came from the 1001 motions already in E:/Mixamo/incoming (listed in assets/CREDITS.md). No new sounds; those belong to the audio track.
Please play and watch, near the camera, at gore Off, Less and Full:
- a charge
- a truck rolled with men on it
- a man mauled, and one saved
- a man missing a limb carried in, who walks out whole
- a Biter snapping a rifle

Say whether anything crashes, hangs or looks wrong.
