# v0310-strike (issue 78)

A Sparrow flies the line the player drew. Plan 20, sections 2.1, 3 and 5.1. Code in `War/`: `Overhead.cs` (the calls), `CraftStrike.cs` (the line, who flies it, when), `CraftLoads.cs` (the pass, what falls).
**Being built.** Built and read, never run.

## For cover, lift, medics' lifter and asks: the hooks (`Overhead.cs`, `CraftStrike.cs`)
One implementation each, in your own file. A Cover or a Lift never gets a place in `_calls`.

| Hook | When |
|---|---|
| `CoverGuess`, `LiftGuess(in Told o, CallData r, ref CallGuess g)` | `GuessCall`, before the limit, the man who points and the smoke. Fill `g` whole |
| `CoverGiven`, `LiftGiven(in Told o, CallData r, ref string why)` | the order. `why`: the words of a refusal, "" when taken. Call `TakeBack(o.Group)` yourself |
| `CoverWhy`, `LiftWhy(ref string why)` | the tile's why not, asked each frame |
| `CoverStays`, `LiftStays`, `KeptStays(int k, CraftWhy why)` | `CraftStays` is strike's: it hands on who wasn't a strike's. Look at the aircraft's Task; it is emptied right after |
