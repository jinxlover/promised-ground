# v0.3.9 upkeep (issue 30)

Guns, damaged vehicles and squads low on ammunition look after themselves (the owner's Q6). Built on main `3aac1cb8`. Plan: `docs/v039/plan-v039-upkeep.md`.

**Patch notes**
- Guns go back to their own targets after a shoot you ordered. Press Hold (H) or Hold fire (F) to keep them quiet.
- Damaged vehicles parked idle drive to a repair depot and back by themselves. Hold (H) keeps one where it is.
- Squads low on ammunition with no store near fetch a crate themselves, only by a safe way.

**What went in**
- **T14 guns** (`Battle/BattleSim.Fires.cs`, `War/BattleSim.War.Guns032.cs`): when a Fire, Smoke or Walk is over the battery is its own again. Hold and Cease keep it quiet; Stop ends the shoot and
  hands it back at once; a laid Hold line keeps it.
- **T15 vehicles** (`StepMendErrands`, `War/BattleSim.War.RepairDepot.cs`): once a second, a hurt idle Sower, Ox, howitzer tank, Plough or Thatch is sent to the nearest repair depot within `callReach`,
  and home once whole with no bug within `calm`. Any order given meanwhile ends the errand.
- **T16 crates** (`CratesSelf`, `War/BattleSim.War.Crates.cs`): the player's Get crate, sent by the squad itself, and set down by the squad.

**Where it differs from the plan, and why**
- The vehicle's Move goes through `VehicleTold` and `GiveSquad` (as `GiveAide` does), not `GiveAny`, which would take a vehicle back from the AI commander, send its whole band, or hitch a packed gun near the spot.
- "`Since` changed means another order" is not enough: every vehicle kind also stamps `Since` when it arrives. The errand accepts that stamp when the order is Hold (not the player's H) and its goal is
  still the errand's. So two more saved arrays, `_mendToX` and `_mendToZ`.
- "Nobody aboard" is not `Lift.None`: these vehicles are `Lift.Driving` with their own crew from birth. It tests that no other squad boarded (`Holds`).
- "Badly hurt" is the card's own Damaged or destroyed (`PartState`), not `PartsHurt`, which is true for a scratch. Once there it stays until every part is whole.
- Not sent: one that can't move, is on its side, said "Can't get there", or has its own shells or rockets to fetch first (it would leave the depot again).
- A Plough at the depot takes no digging work until it is whole.
- A crate counts as back by the squad within `crateSetFrom` of its middle or its leader: carriers stop by the leader, who can be further than that from the middle of a spread squad.
- `_crateSelf` (saved) and `CrateLift.Self`: a crate put down for danger and taken up again is still the squad's own errand.
- The crate order calls `FetchOrder` directly, as `CratesAgain` does, so the player's last "why not" words are kept. In a band only the head squad fetches (the existing rule).

**Known limits**
- The card shows "Off to the repair depot" only when no part is damaged: "Damaged", "Tracks broken" and the like come first (`Doing`, `Battle/BattleSim.Orders.cs`, not this track's file).
- "Safe way" is the plan's test: no shell, fire, gas or fire mark at the depot or halfway. It does not look for bugs along the way; the carriers put the crate down if bugs come.

**Risk:** the team is 4 of a squad's 9 men. They can't fire while carrying, for up to 1.2 km there and back.

**Not changed:** `View.cs`, order kinds, `Choice`, `Why`, data, icons. `Wire.Protocol` stays 7.

**Checked:** full Release build, 0 errors, 18 warnings, as on main; none in a file this change touches. No tests and no game runs, so none of this has been seen in play (the one crash check comes at issue 43).

**Cost:** once a second, 80 vehicle slots and one pass over the squads; building searches only for vehicles that are hurt or on an errand and squads that are calm and low. Nothing allocated per tick.
