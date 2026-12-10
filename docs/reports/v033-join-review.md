# v0.3.3 join review (adversarial pass over d70e8025..HEAD)

Reviewed on main-dirtside after the joiner's tip 8af7cc22. No tests written or run, the game never run.

## Found and fixed
- **The computer Hive stopped after its first attack** (`War/BattleSim.War.HiveWar.cs`, from the contract commit fc0bba0b). Two one-line hunks put a `//` comment
  in front of old code on the same line:
  - `EndAttack`: the `foreach` that sends every nest of the attack home (or back) sat inside the comment. Nests stayed on the attack, so `NewAttack` never found a free nest again.
  - `LeaveAttack`: `a.Nests.RemoveAt(n)` and the hold-point shift sat inside the comment. A nest that went wild or died stayed in the attack's list.
  Both comments are now `/* */`. Commit e68fa4b7. A scan of every added C# line found no other code inside a comment.

## Checked, nothing wrong
- Every contract hook in `BattleSim.V033.cs`, `CommandsV033.cs` and `BugPanelsV033.cs` has exactly one body.
- Lessons 6, 7, 8 (pits, hill, sky) match hive.json; makes and buildings only appended; kinds 18, 19, 20 in order; no duplicate keys in any data file.
- Damage paths a Mourner aloft must skip: section crush and drop crush go through BlastBody (FlyerReach); mines, wire, ram, bayonet, Ox slug all guarded.
- FxRounds: the stone is model 11, the falling sections are found by name.
- Protocol 4 on game and server; Cracks panel, LychCost and Ages in the head; Lift carries a flyer's height.
- Human computer player: its research list has every age step before the rows that need it; orbital shelling is gated through CallWhyNot.
- Saves: new fields are plain or guarded; `LearnAt` 16 slots makes an old save fail cleanly.

## For the lead
- The crash check list in the joiner's report stands. Add: let one computer-Hive attack end (or F12 call it back) and see the nests walk home.
- Spectate's `hiveKnows` does not list pits, hill or sky, so Spectate shows none of the three new bugs (left as is: Spectate is kept the same between builds).
