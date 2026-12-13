# v0310-cover (issue 81)

A Billygoat over a place or a squad: the rules' side. Plan 20, sections 2.2, 5.4, 5.6, 6.4 and 9. Branch `upstairs/v0310-cover`, on the hangar and the first half of the hand.
**Built and read, never run.** No test and no game run, as the rules say. First numbers only.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.CraftCover.cs` (order, flight, home and back, rings), `...CraftCoverGuns.cs` (guns, rockets, lamp, wind), `...CraftCoverHand.cs` (its gun by hand), `...CraftCoverHooks.cs` (**goes at the merge with strike**, below).

## What happens
| When | What |
|---|---|
| **The call** | A place, or one of our squads; 60 m round, 40 to 90 if dragged. It takes the Billygoat that will be there first: one ready in its bay, one that is being filled, or one on its way home with rounds left. No price: it was paid for when it was filled. It takes none of the ship's calls, needs no man who points, and no smoke falls |
| **Why not** | "No Billygoat", "All Billygoats are out", "No shells", "No coal", "Nobody left there", "Off the map", "Needs Research" |
| **There** | At 60 m, then at 25 m it flies round at half the circle's radius |
| **A squad** | The circle moves with its middle; squads joined as one, with the middle of all. All down: over them. Aboard a Lifter Mach 1: where they left, until they are out. **Split:** with those who stay. **Its men gone to another squad** (a remnant joining, or all of them split off): with them. **Nobody lives: the circle ends,** in the air or in the bay, and it goes home: "Squad gone" |
| **Looking** | Twice a second, for all its guns at once, only inside the circle, nearest to the middle first. From the air they see nothing under trees, in smoke, behind a hill or in a hole. By night as far as a man does, or where light falls |
| **Chin gun** | Rounds of a Sparrow's cannon, 8 a second, 12 to a burst, 450 in all. It turns on its ball, 110 degrees to each side of the nose. It leads what runs |
| **Door gun** | One man for two guns: he changes sides in 3 s. The squads' own machine gun, to 150 m. Ten of its rounds take one of the chin gun's, so nothing is fired for nothing |
| **Rockets** | Only at Shield, Tunnel, Hill and Rocket bugs, from 60 m on. It stops, turns and dips its nose (the tubes are fixed), and two leave, one from each side; again after 4 s, 20 s at most |
| **Ours** | Nothing is fired at a bug, or lands, within 8 m of one of ours, standing or lying; rockets 10 m |
| **By day, by night** | By day its crew see the whole circle: what is in it is shown, and our guns may fire at it, but not what stands under trees or in smoke (6.6; on the map by squares of 64 m, so a square is dark only if it is all wood). This is sight, not light: at dusk nobody else sees further for it. By night its lamp lights 20 m where the chin gun points; with no bug there it searches the circle. No other fog is lifted |
| **Wind** | Lower than 45 m, a cloud of gas or smoke under it is gone in 6 s, ours too. The picture's cloud ends with it |
| **Home** | After 120 s over the circle, or with its gun empty: "Reloading". Also hit, or driven off by a Rocket bug. The hangar's men fill it as they do any, and it goes back |
| **Until stopped** | Come home (`CraftDo` 0) ends the circle wherever the aircraft is: in the air, on the lane, in its bay. Moving its circle (`CraftDo` 3) works in all these places too; one on its way home because of a Rocket bug turns round at once. Shot down: no circle stays over its wreck |
| **Short of shells** | It goes with half its rounds if there are no shells or no rockets for more |
| **A dart comes** | It dodges (Rocket bug's track) and fires nothing meanwhile |
| **A known Rocket bug's ring** | It flies its rounds just outside the ring if the circle's middle is within its gun's reach from there. Else it goes home, "Rocket bug", and waits in its bay till the ring is gone. **A circle the player puts inside a known ring is flown all the same;** once driven off, it waits too |
| **Its gun by hand** | The chin gun follows the look at its own rate and fires while Fire is held: its own rounds, never near ours, not while it dodges. The crew fly on; door gun and rockets go on. It ends when let go, when it lands or is shot down |

**The rule "it goes back by itself"** stands in one place: `BackByItself()` in `CraftCover.cs`. Returning false makes one click one visit; nothing else has to change.

## For the merge with strike, lift and the others
Tried on 13 December in a scratch copy, thrown away since: this branch, strike (2fd9d702), then lift (32b54017), without the two files of stand-in hooks: **the whole solution builds, 0 errors, the 18 old warnings.** Clashes: with strike only the row in `war.json`; with lift lines that stand beside each other, keep both:
`war.json` `calls`, `craft.json` (`cover` is mine, `lifting` lift's), `settings.json` (the same two lines), `CraftOut` in `Craft.cs`, the end of `CraftWhy` and of `CraftView` in `WarView.cs`.
- **Delete `BattleSim.War.CraftCoverHooks.cs`.** It holds strike's three hooks (`CoverGuess`, `CoverGiven`, `CoverWhy`) and stand-ins for strike's `CannonSpeed`, `CraftRound` and `CraftRocketAway`, so that this branch builds by itself. With both, the build fails and says so. Until then no `Call` reaches this track.
- **`war.json` `calls`:** keep both rows, strike's first, then `cover`, then lift's. Saves go by the place.
- **`cover` has `"canCall": false`,** so its tile is hidden and the order refused, as the contract asks until the hand is done. **hand:** take that out when the hangar's tile and the research cards come out, or no Billygoat can ever be called.
- A round and a rocket do what strike's `CraftLands` and `CraftRocketBursts` say, with the harm of `craftLoads` cannon and rockets.
- **`By`** of a round or rocket is the squad's leader, else the nearest of ours by the circle, **else body 0**, as the plan says. Then the nest that is hit would be told where body 0 stands, wherever that is (`Stung`): strike's `CraftBurst` could set `_nobodys` for a craft's burst nobody points for. The door gun's bolts do it already.
- `CoverStays` (strike's hook for one that can't leave after all) is left empty on purpose: this track looks for itself each second.
- `CraftWhy` `Reload` and `SquadGone`: lift adds four there too. Keep all, in any order, and put the numbers in `docs/ONLINE.md` 16 right (13, 14 now).

## For others
- **hand:** frame 7 must carry `Steer.Craft` (two lines, `docs/ONLINE.md` 16.2). T on a Billygoat: send `Steer` with `Body` -1 and `Craft` its Number; let go with both empty. `SteerNow.Body` stays -1 while it is in hand: look at `Craft`. Words: "Ready", "Turning", "No rounds", "Dodging",
  "Ours are there", "Out of its reach"; refused: "No gun to take" (a Sparrow, a Lifter Mach 1), "Not in the air"; ended: "Landed", "Shot down".
- **hand, its panel:** Task and Why say it all: circle and no Why: there or on its way; Why "Reloading" or "Hit, going home" with the circle still shown: it comes back; "Rocket bug" in its bay: it waits.
- **picture:** the manned door gun's angles are in `CraftView.DoorYaw`, `DoorPitch` (`door_turn_l`, `door_gun_l` when positive, `_r` when negative; `AirModel.MoveOf` leaves all four at rest). The lamp points where the chin gun does (`lamp_turn`, `lamp`); at night (`IWar.Night` over half), with a circle and not on its way home, it shines and needs its light on the ground, 20 m.
- **minds:** the computer's Cover is an ordinary `Call` with the row's number, `Group` or place. Its squad stays with its commander; only a person's call takes a squad back.
- **sound:** the chin gun is a Shot of What 22, the door gun the squads' machine gun (What 1), a rocket Shot 11, all with Body the aircraft's Number below nought, as strike's.

## Chosen here
- A call is never refused because of a ring: the player may send it.
- Rockets only for the four armoured kinds, so they aren't spent on swarms.
- The crew leave flying bugs alone: the chin gun's rounds land on the ground.
- Coming out of its bay it must be whole and have coal; a hit one is mended first.
- `cover.wind` can be set from 10 (was 0), so that it can't be switched off.

## Report lines (files of others)
| File | What |
|---|---|
| `WarView.cs` | `CraftWhy.Reload`, `SquadGone`; `CraftView.DoorYaw`, `DoorPitch` |
| `Orders.cs` | `Steer.Craft`, `SteerNow.Craft` |
| `Craft.cs` | Come home ends the circle first (a line of its own before the switch); the circle and door gun into the view (`CoverShown`); the words "Reloading", "Squad gone" |
| `Steer.cs` | Three lines: an aircraft's gun is asked first, shown first, let go with the rest |
| `Online.cs` | The hand is let go on an aircraft too when its person leaves |
| `Night.cs` | One call in `MakeLit`; `LitAt` leaves a crew's circle out (no light), `InPool` what is hidden from the air |
| `Quiet.cs` | The same in `BugSeenNow`: a bug the crew can't see doesn't slow fast time |
| `RemoteWar.Read.cs` | The door gun's two angles are asked to be numbers too |
| `Sight.cs` | A crew's circle is watched by `CrewEyes`. `Hides`: a Shot or Bolt of nobody's body is hidden from the bugs where they don't watch. Without it the bug player would be told where an unseen aircraft fires |
| `PlaySound.cs`, `CommentPart.Happens.cs` | A cloud blown away is no new burst (Happening's Other -2) |
| `V0310Data.cs`, `craft.json`, `settings.json`, `war.json` | 16 more numbers in `craft.cover`, each with its line; the row `cover` and its word |
| `docs/ONLINE.md` 16 | What is sent; cover's line gone from 16.2. Protocol stays 9 |

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults. Save check: the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading. **Not run:** tests and the game, so nothing here was seen: not the flight round a squad, the nose's dip, the pace of its fire, nor whether a circle of 60 m feels right.
**Cost a tick:** without a Billygoat in the air, 64 places looked at. One over its circle: two guns' aim; twice a second each bug in its circle is asked for ours near it, trees and smoke; up to 8 rounds a second follow their line to the ground.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_cover` (64), all of it | aircraft slot | `CoverClears`, Craft: from `FreeCraft` (lost, or before its place is used again) |
| `_cover[].Squad1` | names a squad, + 1 | `CoverFollows`, every tick: nobody of it lives: the squad its men joined, else the circle ends (`CoverStops`). `CoverClears`, Squad (its place raised or used again): the same; `CraftMoveCircle` |
| `_cover[].Joined1` | names a squad, + 1 | written by `CoverClears`, Body with `from` (`NewSquad`, `MergeInto`); emptied within a second by `CoverFollows`, and by `CoverClears`, Squad |
| `_cover[]` of one shot down | aircraft | `StepCovers`, the tick it falls (`CoverEnds`), before `FreeCraft` |
| `_cover[]` the circle and the guns' state | aircraft | `CoverEnds` (stopped); `CoverGiven` writes it whole |
| `_cover[].Mark1`, `Door1`, `Hard1` with their Ids | name a bug's place + 1 | asked by Id before each use (`Marked`); emptied when it isn't over its circle |
| `_cover[].By1` | names a man's place + 1 | chosen afresh at each look; asked whether he lives before each use |
| `_cover[].Dares` | a Rocket bug's Id, never used again | `CraftMoveCircle`, `CoverGiven`; driven off once |
| `_steerCraft`, `_steerCraftAsked` and what its sight shows | an aircraft's Number, never used again | `LetGo`; `CraftHandEnds` when it landed or is lost; not saved |
| `_rockets`, `_fly`, `_bolts` (old) | nothing: rounds in the air | as before: when they land |

## Left
The whole issue is built on the rules' side. For whoever comes next, in this order:
1. The merge above. One circle was read through in the joined code (call, bay, flight, rounds, home, bay, back): it holds together.
2. Body 0 (above): one line in strike's `CraftBurst`, not in it yet at 2fd9d702.
3. Not this track's: `canCall` and the panel, T and its sight, frame 7 (hand); door gun and lamp moving and the lamp's light (picture); the computer's Cover (minds); sounds.

## For DEV_NOTES
- What is kept by a squad must ask three things: does anybody of it live (a dead squad's place isn't used again until its bodies are gone), where did its men go (`KeptBy.Body` with `from`: a remnant that joins another squad leaves an empty one behind), and is it in a band (one squad to the player, named by its first).
- The watched land is squares of 64 m (`Sight`); a pool in `_lit` is both an eye and a light. Eyes without light: a kind of their own (`LitCrew`).
- A happening without a body (Body below 0) is shown to both sides everywhere: `Hides` goes by whose body it names. Whoever sends one from something secret must add it there.
- `LiveVolumes` takes a Smoke or Gas happening at the place of a cloud it already draws as "that one, so many seconds more from now": the way to shorten one too.
- An aircraft's `Task` must be empty on the ground, or it never finds its bay (`BaysGiven`, `CraftCame`). What it goes back to afterwards belongs in a list of the track's own, shown through a hook in `CraftOut`.
- `FlyCraft` runs before `StepCovers` in the same tick: turning `Yaw` there is kept; `Nose` and `Roll` are levelled a little each tick (`Leans`).
- `OnFans` with a goal behind it turns round: to stop an aircraft on fans, give it a goal its braking distance ahead.
- `Closest(.., standingOnly: false)` counts the wounded; `CountNear` doesn't.
