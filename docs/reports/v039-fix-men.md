# v0.3.9 fixes: the men (found by the release review)

Release build only: 0 errors, 18 warnings, as before. No tests, no game runs, so nobody has seen these in play. No numbers were added or changed.

## Fixed
1. **The crash.** A medic on his way to a man he is to carry, who was split off, used to top up a group, or joined another squad by himself, left his job behind on an empty place, and the war stopped within a second.
   He now lets the job go before he moves, and it calls for a medic again. Two more guards in `War/BattleSim.War.Rescue.cs` drop any job left on an empty place.
   - Every other place that moves, frees or reuses a man's place was read: topping up a group, remnants joining, new squads, labourers and trucks, gun and post crews, men going back aboard. All moves go through `NewSquad` and `MergeInto`, so the one fix (`CareMoves`) covers them. The others can't leave a medic's job behind.
   - The same step also clears what the new place's last man had (call time, ship's bay, carriers), and takes the man's own half-done bandage and calm time with him.
   - A new Medic team raised in a fallen team's place no longer inherits its order to go to a certain wounded man.
2. **Engineers and Medics split off together** now make a squad each. Soldiers, Engineers and Medics are sorted apart.
3. **The men left behind** when the sergeant and most of the squad are split off no longer rout. Men moved out alive are counted for each squad (`Squad.MovedOut`, saved) and are not losses. Real losses still make them rout.
   - The squad's "too few left" fall back used the same wrong count, so it is put right as well.
4. **A routed squad with one man told alone** now takes him along to the yard, or to the sergeant it runs to. If the player tells a man alone while they run, he does as told, and the others still reach the yard, heal and join.
   - If every man left is told alone while they run (often only one is left), that ends the run, as an order to the whole squad does. He used to read Routed for good. Now he does as told, and joins a sergeant who is within reach.
5. **Stretchers** are only shown to a local bug player where his bugs are watching, as the men who carry them.

## Changed outside the new fields
`State.cs`: `Squad.MovedOut` (0 in a save from before). `BattleSim.V039.cs`: set back with the other squad fields of v0.3.9. `View.cs` is untouched.

## For the crash check at the join
Split off a medic who is walking to a bandaged, heavily wounded man, and run on for two seconds. Split Engineers and Medics off together. Split a sergeant and six men off. Save and load.
