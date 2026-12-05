# fix-sleep: blasts and sleeping nests; 128 squads

Branch `fix/sleep-and-squads`, from main-dirtside ea9761f. Done. Code tests only; the game was not run.

## 1. Blasts passed through sleeping nests (fixed)
- Bugs of a nest deep asleep are left out of the "who is near whom" table to save time. Blasts find their victims in that table, so a shell landing in a sleeping nest hurt nobody and woke nobody.
- Now (`Battle/BattleSim.Fight.cs`): after the table, a blast also checks every sleeping nest whose outline it reaches (plus any nest woken this same tick) and hurts those bugs the same way. Quiet ticks cost nothing extra: the check only runs when something bursts, and skips nests the blast can't reach.
- A hurt sleeper wakes its nest through the existing "stung" path (only when one of ours fired the shell).
- The per-body blast rules moved unchanged into `BlastBody`, so both paths use the same rules.
- Rifle rounds still don't see sleepers. That can't happen in play: a nest only sleeps when nothing of ours is within 768 m, beyond any rifle.

## 2. Code still assuming 64 squads (fixed)
- `Battle/BattleSim.Houses.cs` Learn: nests forgot guns and losses for lookouts 0-63 only. Now all 128.
- `Battle/BattleSim.Squads.cs`: in a war, gun crews and gangs (squad 128 and up) borrowed squad 64's eyes. A gang shooting also marked squad 64 as "fired". Now they have no lookout (-1). `EyeBit` gives such a squad no bit, because shifting past 127 would wrap onto another squad. `Squad.Lookout` now starts at -1 instead of 0, so an empty squad no longer looks like squad 0.
- `Battle/BattleSim.Houses.cs` DeadGround: array sized 128, not 64 (battle only, so harmless before).
- Window `src/Dirtside/Play/CommandsDraw.cs`: squads 65-128 were all labelled "Squad 64". The name list now runs to 256.

Left as they are, on purpose:
- Battle mode (not war) keeps 64 lookouts: `Footing.SeenBy` is one 64-bit word per 4 m square, `MakeLookouts` caps at 64, and `SendScouts` uses `1UL << k`. Squads in a battle share the nearest lookout, so the number of squads isn't capped by this.
- `Squad.Seen[64]`: the 64 nearest bugs a squad sees, for its men to choose targets from. It counts bugs, not squads.
- `BattleSim.Muster.cs`: a battle has at most 64 squads, and the breaking test makes squads bigger instead. That's a battle-setup choice; the comment's reason is out of date.
- Not squads, but worth knowing: `Squad.QHas` is 64 bits, one per man. A squad of more than 64 men (only possible in the breaking test) would mix up queued orders for men 65 and up.
- Other 64s (news list, page cells, hive places, the 64 m sight grid, `HeatSide`) aren't about squads.

## Tests
- New: `tests/Dirtside.Sim.Tests/SleepAndSquadTests.cs`. Before the fix: "a 20 kg shell on a sleeping bug left it whole (2890 of 2890)" and "lookout 100 never fades: gun 1, cost 1". Putting the old 64 fallback back makes it fail: "squad 224 has no eyes of its own but looks through lookout 64". After the fix both pass.
- Whole Sim suite: 82 passed, including EverythingIsSavedOrMarked. Window tests: 468 passed.
- Saves: no saved field was added or removed. Old saves still open: a squad's lookout is worked out again within 5 ticks.
- No View.cs change.

## Second look (review pass)
- Found a gap: a nest woken after the table was made in a tick (the once-a-second count, when one of ours comes near) still had its bugs outside the table, but the blast check went by the Hive's "asleep" flag, so a shell in that tick missed them. Now the table notes which nests have bugs left out (`_asleep`, not saved, remade every tick) and blasts check exactly those. New test `ABlastFindsANestWokenSinceTheTable` failed before ("left its bug whole (2890 of 2890)") and passes now.
- Checked and fine: a nest just falling asleep (its bugs are still in the table that tick, so the normal search finds them); bugs at the edge of a 3 m square (both searches measure the same distance); nests far from the table's pages (the sleeper check doesn't use the table). A hurt sleeper wakes the nest at once (`Stung`), when one of ours fired. Quiet ticks: one extra comparison per body while the table is made, nothing else.
- One more 64 left: the commander's "spread the line" mask was 64 bits (battle only, at most 64 squads, so it never broke). Now 128 bits.
- Tests: SleepAndSquad, Battle, WarHive and Save tests, 21 passed.
