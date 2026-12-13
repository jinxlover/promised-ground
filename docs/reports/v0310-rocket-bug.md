# v0.3.10 Rocket bug (issue 80): the bug and its darts, what our side knows, what aircraft do about it

Plan: `docs/v0310/20-aircraft-plan.md` section 6. Files: `War/BattleSim.War.Snuffer.cs` (the bug), `War/BattleSim.War.Darts.cs` (its darts), `Play/CommandsSnuffer.cs`, `Crowd/CrowdStems.cs`.
**Nothing raises an aircraft yet** (the hangar track does), so its darts only go at fires for now. **Built and read, never run:** no test and no game run, as the rules say. First numbers only.

## What happens
| When | What |
|---|---|
| Grown | At the Great Comb only, 480 s, 80 iron, 120 copper, 80 coal, 500 food, while a Hearth stands, three alive at most. With an ordinary household. The computer Hive grows its first 480 s after its bugs first saw an aircraft, the next after 600 s |
| Sent | The computer puts it 225 m behind the nearest of ours it knows, on the side of the place nearest to where aircraft passed most, never out of its psy reach. Its household is in no attack, scouting or founding, and goes by no tunnel |
| Told to attack | It stays 225 m behind its household's goal, or where it is |
| It stands still | Digs in, listens. Feels an engine within 900 m (1,200 at night), not one under 15 m that is further than 250 m off, nor one behind a hill. Stems up; it fires within 700 m, not under 60 m |
| It fires | One dart, another after 3 s. Then it packs up and goes 80 m round its place, and digs in again. Linked ones leave an aircraft another is firing at. A man within 6 m: it fights him as any bug would |
| A dart | 60 m/s up to 220 in 2.5 s, then slower. Five times a second it takes the hottest, nearest thing in front of it: an engine, or a fire (a burning wreck too), twice as hot. It turns toward where that is now, never ahead of it. It leaves along its stalk, 82 degrees up, and bends over at its own 1.2 rad/s (0.3 to 0.9 s); until then it keeps to what it was raised for. After 700 m it is spent and falls |
| It hits an engine | 500 harm and an engine out: a Sparrow or Billygoat goes home, a Lifter Mach 1 carries on. A second: a Sparrow is lost, half the engines of the others are out and they go home or set down |
| It hits the ground | Wet salt: fires within 4 m go out. A small burst |
| A new dart | 90 s, 10 coal, 15 food, one at a time, while a Hearth stands |
| At home, the sky quiet | Now and then (300 s) a dart at a fire 240 to 300 m off, only with all four on its back |
| Hit from behind with stems up | The bladders: six times the harm. Killed so, it boils over and scalds whoever stands within 5 m, theirs too |
| Our men | Marksman first, unless bugs are upon his squad; launchers aim behind its middle, at the bladders; squads and tanks a little first. Seen further than 85 m, as a Shield bug is |

**A dart outlives both ends.** Its aircraft gone: `FreeCraft` sets `Target` to 0 and it flies on and chooses again. Its bug gone: `From` is an Id, looked up by `SlotOf`, and the burst is nobody's.

## Where the numbers fight
A dart now leaves along its stalk and bends over at its own turn rate (the owner's rule: no flaw left in the picture). Before, it set off at once on its way, 34 degrees up or more. Worked out on paper with the rules' own numbers (no aircraft dodging, no clinker), **never run in the game:**
- **`blind` (0.5 s) against `turn` (1.2 rad/s):** after half a second it still points too high to feel what it was raised for (`cone`, 34 degrees), and would lose almost all. So it keeps to that one until it is in front of it (`DartSlot.Bent`). Until then it also takes no clinker.
- **`turn` against `least` (60 m):** nearer than about 240 m it can't bend low enough for an aircraft lower than 50 m; it flies over it. One 100 m up or more it hits as before. `least` is the plan's number and stays, so it still fires at low ones that near, and misses. To end that: raise `least`, or `turn`.
- **`turn` against `home` (120 m):** no fire nearer than about 240 m can be hit, whichever way the bug faces. `home` is now 300, and the new `homeLeast` 240.
- From 200 m out it hits about as often as before (a Sparrow at 70 m/s, every way it can fly and 25 to 150 m up: 62 in 100 both ways at 300 m, 54 where it was 60 at 200 m).

## Chosen here
- **The bug player's "that aircraft first"** (a right click) moves nobody: it only says which one when several are felt. It is forgotten when that aircraft is gone.
- `fireHeat` 2: a fire at 140 m pulls as an engine at 100 m.
- "Near a Psybug": it goes nowhere special for one. Its household has its own.
- **The stems that fire and the last death** are told by the rules (`BodyView.Legs`), not by the body's number, as the model's report asks.

## The second part
Files: `War/BattleSim.War.RocketMarks.cs` (what our side knows), `War/BattleSim.War.CraftDodge.cs` (what aircraft do).

| When | What |
|---|---|
| Our people see one | A mark exactly where it stands, looked at once a second |
| It fires, and its place is watched, or the crew it fires at can see it (no hill between) | The same: its trail's foot is where it stands |
| It fires, unseen, within a Mast's hearing | A rough mark, up to 120 m wrong. It never replaces a better one near it |
| A mark goes | After 180 s without news; when our people look there and it is gone; when they see it die. Dead unseen: it stays its 180 s |
| On its way, home too | An aircraft goes round the known rings and 60 m more, on the side with the shorter way. The goal or the aircraft inside a ring, or no way round on the map: straight on |
| Its crew see a dart coming for them | Within 350 m and more than 100 m off: a box of clinker, one at a time. A Sparrow turns across the dart's way, the others toward the ship, all down to 12 m at 25 m/s. Until 3 s after the last dart lost it |
| Climbing away, landing, men on its ropes | Clinker only |
| Shaken off | No box left: home, "Rocket bug". Else on with what it was told |
| Clinker | Three times an engine's heat for 2 s as it falls; a dart more than 100 m off may take it. Where it lands, a fire 1.5 m wide for 6 s that burns whoever stands there, ours too. That fire is hot to a dart as any other |

**Still to come, after strike:** a Sparrow sent at one.

## For the tracks that come after
- **picture:** darts are in `CopyRounds` as kind Dart; `FxRounds` draws falls only (`ONLINE.md` 16.3 has what it must learn). `held_dart`, `held_dart_bud`, the steam and the spent dart's white mark are not drawn: `BodyView.Rockets` says how many stand. How far the next one has grown isn't sent. A burst of What 29 in the air is drawn as any small burst.
- **sound:** the launch is a Shot of What 29, size 30; every burst a Blast of What 29. No sound of their own yet.
- **hand:** a right click on an aircraft must give `Attack` with its Number in `What`, for a household with a Snuffer. The marks and rings on both maps: draw `IWar.CopyRocketMarks` (dashed, dimming from Seen to Seen + Lasts; Rough: somewhere near). `RingAt` says in the rules whether a place lies in a known ring.
- **strike, cover, lift, medics' lifter:** `SendCraft`, `CircleCraft` and going home keep clear by themselves on the way; where you send one, and its circle, are yours: ask `RingAt`. While `CraftSlot.Breaks` is over 0 it flies by itself: let nothing go. `CraftShookOff` (strike) is called when it may come round once more. A new flight of its own making must call `Around` before `OnWings` or `OnFans`.
- **hangar:** fill `CraftSlot.Boxes` again (how many: `boxes` in its row). Until then an aircraft has only those it was raised with.
- **picture, sound:** clinker is a `RoundKind.Clinker` fall and lands as a `Fire` happening.

## Changed in shared files
`Battle/`: `V033.cs` (nest kind 4, `KeptOut`), `Muster.cs` (its rank), `Men.cs`, `Squads.cs` (our men), `Fight.cs` (bladders), `Rounds.cs`, `BattleSim.cs` (the view). `War/`: `War.cs` (`RaiseHouse`), `BugHand.cs`, `BugView.cs`, `HiveGrow.cs`, `Craft.cs` (`CraftOut`), `Verger.cs` (`JointAim`), `Sergeant.cs`, `Tank.cs`, `CraftSlots.cs`. `SideView.cs` (`NestNow`). `Play/`: `BugPanels.cs`, `BugPanelsV033.cs`, `BugHands.cs`, `CommandPanel.cs`. `Crowd/`: `CrowdKind.cs`, `CrowdPart.cs`, `CrowdLive.Bugs.cs`. **The second part:** `WarView.cs` (`RocketMarkNow`, `CopyRocketMarks`), `CraftSlots.cs`, `CraftFly.cs`, `Craft.cs`, `V0310Data.cs`; `Net/`: `FrameWriter.cs`, `NetHost.cs`, `RemoteWar.War.cs` (panel 46).

## Numbers
`tactics.json` `snuffer` (34 more, each with its settings line), `hive.json` `bugPlayer.seesCraft` and `seesCraftNight`, `war.json` makes row `snuffer`, `bug_names.json` words. The second part: `snuffer.marked`, `markBlur`; `craft.json` `clinker`: 6 more.

## Every new array, and the line that clears it
| Array or field | Kept by what | Cleared by |
|---|---|---|
| `_snuff` | body | `SnufferClears`, Body: the place is emptied, or takes what stood at the place he moved from. And `StepSnuffer`: another Id in that place starts afresh |
| `_craftSeen` (64) | aircraft | `SnufferClears`, Craft |
| `_rocketMarks` (16) | nothing: a place, with the bug's Id, which is never used again | `StepRocketMarks` and `RocketDied`: `= default`. Full: the oldest goes |
| `CraftSlot.Breaks`, `BreakYaw` | aircraft | `FreeCraft`: `_craft[k] = default`; `OffGround` at each new flight |
| `DartSlot.Clinker`, `Serial`, `Far`, `Hot`, `HotX`, `HotY`, `HotZ` | dart | `FreeDart`: `_darts[k] = default` |
| `_scald` (8) | nothing: a place on the ground | `StepScalds`: `_scald[n] = default`, as it boils over. Full: nobody is scalded |
| `_snuffers` (32) | nothing: a list of bodies | `FindSnuffers`, made again every second; each is asked whether it still lives before it is used |

## Checked
Release build: 0 errors, 18 warnings, as on main. The number check names the same old faults as main. `Dirtside.Tool save --faults` names the one old fault (`s_postsFull`). **Not run:** tests, the game, saving and loading with a dart in the air, anything online.
**Cost a tick:** nothing without a Rocket bug but a look twice a second through the aircraft in the air. With three: each looks at 64 aircraft five times a second; each dart at 64 aircraft a tick, and at the fires and the ground between five times a second. Lower than the tallest building, a dart also looks at every building, about four times a tick; higher up at none. The second part: each aircraft in the air looks at 12 darts five times a second, and at 16 marks a tick while any is known; each dart at what is falling five times a second.
