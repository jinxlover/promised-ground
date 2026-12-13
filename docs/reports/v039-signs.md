# v0.3.9 signs (issue 41, plan N7)

Branch `basement/v039-signs`. G1, G6, G8, G15 and the Medic call of `docs/v039/infantry-gap-options.md`.
Built, with 0 errors and no new warnings. Clips, models and icons were looked at in pictures outside the game. **Nothing has been seen in the running game.**

## What the player sees
- **A word over a squad (G1):** Under fire, Wounded, Pinned, Broken or Routed, with a small icon, as a second line in the squad's own plate. Only while the squad is selected.
- **The man's thought (G1):** the mouse on one of our men shows one short line of what is on his mind ("Pinned down, head low", "Dragging a mate clear"). It is under his job, or alone when his squad is selected.
- **Rings (G1):** the ring at each man's feet is thinner (1.6 points, was 2.2). Still only for selected squads, and fainter for the squad under the mouse.
- **Medic call:** a wounded man who calls has a small plate with the medic's hand over him, selected or not, in views up to 220 m wide.
- **Who does what (G6):** worn on the man, up to 160 m away. The medic has a white square with the orange hand on two poles. The ammo bearer has boxes. A squad's engineer has a coil of wire and stakes. Rank bars were there already.
- **Cover (G8):** behind a bank or in a trench a man ducks between bursts and rises to fire. Under heavy pressure he holds his rifle over the top and fires blind. At a building's corner he steps out and leans to shoot at a bug he can't see from his place.
- **Life (G15):** the sergeant signals by hand when an order comes and no bug is near. In quiet, men look round at him now and then, shift their feet, look about and check their rifles, each in his own time.

## Nothing overlaps
The word, the thought and the Medic call all go through `Labels`, which keeps plates off each other and off the panels. With no room left, the least important one is not drawn.

## What changes in play
- **Ducked men are harder to hit:** the rules already count a man in cover as 0.75 m tall. Men behind banks now spend most of each pause that way.
- **Their rate of fire is the same.** The duck uses the pause that was there before.
- **Blind fire** spreads 3 times wider. It starts at 60 % of the pressure that pins a man; before, he fired aimed shots up to that point.
- **Leaning** lets men at a building shoot at bugs they couldn't before.
- **The sergeant starts 1.6 s later** than his men after an order in quiet. Never for a double right-click, and never the man the player drives.

## Numbers
All first numbers, for the owner to set: `tactics.json` "signs", ten of them, each with its line in `settings.json` (Soldiers, "Behind low cover, and signs of life"). `interface.json` hover.callsTo 220 is the widest view that shows Medic calls. The picture's own: small moves every 24 s at most, 6 turns in 10 (`CrowdLife.cs`).

## Limits
- A pause shorter than 0.5 s plus the 0.35 s rise is spent at the sights, so fast-firing men duck less.
- He leans only for the one bug he likes best, and only when he can see none of his three best.
- Flamers never lean. A launcher with his tube up makes no small moves.
- The sergeant signals standing, never from a crouch or lying down.
- The medic's mark is the open hand, not a red cross: that emblem is protected by law.

## How it works
- Rules: `src/Dirtside.Sim/Battle/BattleSim.Signs.cs`, called from `BattleSim.Men.cs`. Each man writes only himself and reads the others from the shared copy. Nothing allocates. A man at a building with no target does at most four extra looks, when he looks for targets.
- Picture: `src/Dirtside/Crowd/CrowdLife.cs`; labels in `SignWords.cs`, `HoverLabel.cs`, `CommandsDraw.cs`, `Labels.cs`.
- Clips: nine, from the Mixamo moves already on this PC; `PopUp` uses the old kneel-to-stand. The converter learned `side`, `step`, `raise`, and to take an upper body straight from another move. One fidget (Check Shoe) slid 4.5 cm and was left out.
- Models: `worn_medic`, `worn_ammo`, `worn_wire` (`tools/blender/humans/build_held.py`), reasons in `GAME_BIBLE.md` 8.54. `check_assets.py` passes them; its 64 failures are the same 64 as on main.
- Icons: `tools/icons/v012/v039signs.py`. The sheet was made again; the other icons are the same pixels.
- Saves: two new fields on a man (`LeanSide`, `Blind`). An older save loads them as off.
- `View.cs`: not changed.
