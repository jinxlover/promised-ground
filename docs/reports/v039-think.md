# v0.3.9 F12 and "what is it thinking" (issue 37)

## Why F12 showed nothing
A Spectate battle is made with a short list of parts, `PlayApp.Watching`, and the developer panel (`DevPart`) was not on it. Nothing was there to take the key.
The owner saw it missing only in Spectate. In a normal offline war the panel is made and takes F12 (read in the code, not played). It stays off in an online war.

## What changed
- **F12 works in Spectate.** There it has no Cheats tab and no tools (put, explosion, kill, heal, move, ages, win or lose), and it shows no cheat line: a watcher changes nothing. Look inside, What happened, Speed, Problem and The Hive thinks are there.
- **Thoughts:** a box at the top of the panel, above the tabs. With it ticked, point at any man, bug or vehicle. The readout says who it is, what it and its squad or nest are doing, the order it has and from whom, why, what it is after, where it goes, who it follows, its nerve (a bug: its nest's will), and for a bug whether a nest or a Psybug reaches it. Standing idle, it says "Idle because ...".
- It stays on when the panel is closed, until the box is unticked. Off in direct control and on the big map.
- The readout stands beside the unit: right, left, under or over it, whichever is free of the panels and the window's edge. One shows at a time; the ordinary hover label keeps quiet meanwhile, and other labels move aside.

## Where the reasons come from
Stored where the choice is made, as a `Why` code; the picture only puts it into words (`DevThink.cs`).
- `Log`: every choice already written to the decision log is kept on the body, squad or nest too.
- `GiveSquad`: an order from the player, the AI commander or Spectate's plan (`Squad.ToldBy`, `ToldWhat`).
- Squads by themselves: routed, healing, no sergeant, joined another, bugs near, empty defence, spot lost, going back, better cover.
- Nests: what the Hive gives them to do (`SetDoing`), stung, cost too much, link cut, gone wild, the bug player's order.
- Worked out when asked, from stored state: no orders, last order done, no work, pinned, holding fire, waiting for help, nest asleep, falling back inside an attack.

## Report lines
- `State.cs`: 27 codes at the end of `Why`; `Body.Did`, `DidAt`; `Squad.Did`, `ToldBy`, `ToldWhat`; `Household.Did`. `View.cs`, `WarView.cs`, `Orders.cs` and the protocol: not touched.
- For issue 38 (households): `Household.Because` is live. `LinkCut`, `GoneWild`, `NothingToDo` and `Asleep` are the idle ones to look for.

## Limits
- A man's own choice shows for three seconds, then his squad's reason.
- A household is read through any of its bugs; there is no separate nest marker to point at.
- A nest whose order still waits for a Psybug to carry it shows the reason it was given, not that it waits.
- An order waiting in a Shift queue shows as the order as soon as it is given.

**Saves:** older ones load; the new fields start empty and fill with the next choices.
**Checked:** Release build, 0 errors, 18 warnings, as on main. No tests and no game runs (the one crash check comes at issue 43), so nobody has seen the readout on screen yet.
**Cost a tick:** a few field writes for each logged choice; nothing allocated. The readout's words are made four times a second, only while it is shown.
