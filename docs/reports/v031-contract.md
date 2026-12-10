# v0.3.1 contract (wave 0)

The shared ground for the six v0.3.1 tracks, so they can build side by side. The game plays exactly as v0.3 until a track fills its part.
Full contract: `E:/Dirtside-data/v031-prep/contract.md` (names, owners, hooks, join order).

## Done
- Shared fields and words: `Body` (Born, NextX/NextZ, DiedAt, Charged, Cock, Sac, GrowPart/Grow), `Snap` (LegLeft, StopLeft, NextVX/NextVZ, Move, Phase, Aloft), `Near.OnBack`,
  `Household` (Forced, Will, Band, HoldSince, Tries, RallyX/Z, CameBy, Lost20), `Squad` and `Tube` fields for the infantry, `Role.Chrism`, `FxKind` Salve/Brace/Seize/Ram,
  `KillState`/`KillNow` fields, `DriveState` tip fields, `Wreck.Lies`.
- Picture border: `Act` Brace/Skid/Stumble/Ready, `HappeningKind.Salve`, `BodyView` Born/Tip/GrowPart/Grow, `ISimView.CopyMoved` + `Moved`, `BugNow` regroup fields,
  `NestNow` Joining/Chrisms/ChrismsComing, `IBugWar.ChrismCost`, `WreckView.Lies`, `OrderKind.Chrism`.
- Online: protocol 2 (game and server); body bits Tip and Grow, Born with Ident; new frame section Moved; HeadNow.ChrismCost; the Medbug order checked for the bugs, refused for the ship.
- Data: every new number the plans name, in `data/battle/*.json` with the plans' first numbers, read into records (`War/V031Data.cs`), each with a settings line.
- Hooks (empty until filled; contract.md section 4): StepRegroup, RegroupWord, JoiningCount (regroup); StepChrisms, Tends, SalveDeed, KilledChrism, BlastedChrism, ChargeWord,
  ChrismCount (medbug); StrideSnap, KilledDanger, MoodWord (bugmove); Charger, ChargeSnap, BraceDeed, SeizeDeed, RamDeed, KilledCharge (melee).
- No-ops that are now in place: Medbugs left out of fighters and fights; a snapped weapon can't fire; a lost limb never stands; the Hive's books carry regroup state and the Closing phase.

## View.cs / SideView.cs / WarView.cs lines (the rule's report line)
- View.cs: 4 acts, 1 happening, 4 BodyView fields, `ISimView.CopyMoved`, `Moved`. SideView.cs: BugNow and NestNow fields, `IBugWar.ChrismCost`. WarView.cs: `WreckView.Lies`.

## Commits
b171bb82, fbc7b5e7, 0fe1dd07, 764a8be0, d83cb416 (tracks branch from the last, or from the commit that adds this line).

## Build
`dotnet build Dirtside.sln -c Release`: succeeded, no new warnings.

## Not done here (by design)
Behaviour, values that change play (squad size 9, trench places 1.25 m, bug speeds, audio cooldowns), models, clips, sounds: those are the tracks' work.
