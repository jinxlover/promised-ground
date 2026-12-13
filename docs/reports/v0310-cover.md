# v0310-cover (issue 81)

A Billygoat over a place or a squad: the rules' side. Plan 20, sections 2.2, 5.4, 5.6, 6.4 and 9. Branch `upstairs/v0310-cover`, on the hangar and the first half of the hand.
**Finished: built, reviewed, the review's findings put right (below). Never run.** No test and no game run, as the rules say. First numbers only.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.CraftCover.cs` (order, flight, home and back, rings), `...CraftCoverGuns.cs` (guns, rockets, lamp, wind), `...CraftCoverHand.cs` (its gun by hand).

## What happens
| When | What |
|---|---|
| **The call** | A place, or one of our squads; 60 m round, 40 to 90 if dragged. It takes the Billygoat that will be there first: one ready in its bay, one that is being filled, or one on its way home with rounds left. No price: it was paid for when it was filled. It takes none of the ship's calls, needs no man who points, and no smoke falls |
| **Why not** | "No Billygoat", "All Billygoats are out", "No shells", "No coal", "Nobody left there", "Off the map", "Needs Research" |
| **There** | At 60 m, then at 25 m it flies round at half the circle's radius |
| **A squad** | The circle moves with its middle; squads joined as one, with the middle of all. All down: over them. Aboard a Lifter Mach 1: where they left, until they are out. **Split:** with those who stay. **Its men gone to another squad** (a remnant joining, or all of them split off): with them, also when they leave a wounded man behind. **Nobody of it there any more** (dead, or the last wounded picked up, in a bed or aboard): **the circle ends,** in the air or in the bay, and it goes home: "Squad gone" |
| **Looking** | Twice a second, for all its guns at once, only inside the circle, nearest to the middle first. From the air they see nothing under trees, in smoke, behind a hill or in a hole. By night as far as a man does, or where light falls |
| **Chin gun** | Rounds of a Sparrow's cannon, 8 a second, 12 to a burst, 450 in all. It turns on its ball, 110 degrees to each side of the nose. It leads what runs |
| **Door gun** | One man for two guns: he changes sides in 3 s. The squads' own machine gun, to 150 m. Ten of its rounds take one of the chin gun's, so nothing is fired for nothing |
| **Rockets** | Only at Shield, Tunnel, Hill and Rocket bugs, from 60 m on. It stops, turns and dips its nose (the tubes are fixed), and two leave, one from each side; again after 4 s, 20 s at most |
| **Ours** | Nothing is fired at a bug, or lands, within 8 m of one of ours: a man standing or lying, a vehicle, an aircraft on the ground (from its hull). Rockets 10 m, of where the bug is, of where it will be when they arrive, and of all between |
| **By day, by night** | By day its crew see the whole circle: what is in it is shown, and our guns may fire at it, but not what stands under trees or in smoke (6.6; on the map by squares of 64 m, so a square is dark only if it is all wood). This is sight, not light: at dusk nobody else sees further for it. By night its lamp lights 20 m where the chin gun points; with no bug there it searches the circle. No other fog is lifted |
| **Wind** | Lower than 45 m, a cloud of gas or smoke under it is gone in 6 s, ours too. The picture's cloud ends with it. Either side is told only where it watches |
| **Home** | After 120 s over the circle, or with its gun empty: "Reloading". Also hit, or driven off by a Rocket bug. The hangar's men fill it as they do any, and it goes back |
| **Until stopped** | Come home (`CraftDo` 0) ends the circle wherever the aircraft is: in the air, on the lane, in its bay. Moving its circle (`CraftDo` 3) works in all these places too; one on its way home turns round at once if it still can (not hit, rounds, clinker and time left), else it goes there when it is filled. Shot down: no circle stays over its wreck |
| **Short of shells** | It goes with half its rounds if there are no shells or no rockets for more |
| **A dart comes** | It dodges (Rocket bug's track) and fires nothing meanwhile |
| **A known Rocket bug's ring** | It flies its rounds just outside the ring, and outside the 60 m that aircraft on their way keep from it, if the circle's middle is within its gun's reach from there. Else it goes home, "Rocket bug", and waits in its bay till the ring is gone. **A circle the player puts inside a known ring is flown all the same;** once driven off, it waits too, unless the player orders it there again (also while it is still flying home) |
| **Its gun by hand** | The chin gun follows the look at its own rate and fires while Fire is held: its own rounds, never near ours, not while it dodges. The crew fly on; door gun and rockets go on. It ends when let go, when it lands or is shot down |

**The rule "it goes back by itself"** stands in one place: `BackByItself()` in `CraftCover.cs`. Returning false makes one click one visit; nothing else has to change.

## Merged with strike
Strike (fc4cf1ea, pull request 123) is in this branch since 13 December; `CraftCoverHooks.cs` is gone, and a `Call` of kind Cover now comes here through strike's hooks (`Overhead.cs`). Built whole, never run.
- **`war.json` `calls`:** strike, cover; lift's goes after them. Saves go by the place. **`CraftWhy`:** strike's twelve (13 to 24), then `Reload` 25, `SquadGone` 26; lift's after those.
- **Nobody under the circle:** its rounds, rockets and door gun go by -1 (strike's word for "no man stands behind it"): the nest is stung and it counts as ours, but the bugs learn nobody's place from it. It was body 0, who is a man.
- **`Sight.cs` (`Hides`):** the lines of both. New: the burst of our own aircraft's rocket is never hidden from us, as its Shot isn't; else it would fly on past its burst in the picture.
- **`cover` has `"canCall": false`,** so its tile is hidden and the order refused, as the contract asks until the hand is done. **hand:** take that out when the hangar's tile and the research cards come out, or no Billygoat can ever be called.
- A round and a rocket do what strike's `CraftLands` and `CraftRocketBursts` say, with the harm of `craftLoads` cannon and rockets.
- `CoverStays` (strike's hook for one that can't leave after all) is left empty on purpose: this track looks for itself each second.

## For others
- **hand:** frame 7 must carry `Steer.Craft` (two lines, `docs/ONLINE.md` 16.2). T on a Billygoat: send `Steer` with `Body` -1 and `Craft` its Number; let go with both empty. `SteerNow.Body` stays -1 while it is in hand: look at `Craft`. Words: "Ready", "Turning", "No rounds", "Dodging",
  "Ours are there", "Out of its reach"; refused: "No gun to take" (a Sparrow, a Lifter Mach 1), "Not in the air"; ended: "Landed", "Shot down".
- **hand, its panel:** Task and Why say it all: circle and no Why: there or on its way; Why "Reloading" or "Hit, going home" with the circle still shown: it comes back; "Rocket bug" in its bay: it waits.
- **picture:** the manned door gun's angles are in `CraftView.DoorYaw`, `DoorPitch` (`door_turn_l`, `door_gun_l` when positive, `_r` when negative; `AirModel.MoveOf` leaves all four at rest). The lamp points where the chin gun does (`lamp_turn`, `lamp`); at night (`IWar.Night` from `craft.json` `cover.dark`, half), with a circle and not on its way home, it shines and needs its light on the ground, 20 m.
- **minds:** the computer's Cover is an ordinary `Call` with the row's number, `Group` or place. Its squad stays with its commander; only a person's call takes a squad back.
- **sound:** the chin gun is a Shot of What 22, the door gun the squads' machine gun (What 1), a rocket Shot 11, all with Body the aircraft's Number below nought, as strike's.

## Chosen here
- A call is never refused because of a ring: the player may send it.
- Rockets only for the four armoured kinds, so they aren't spent on swarms.
- The crew leave flying bugs alone: the chin gun's rounds land on the ground.
- Coming out of its bay it must be whole and have coal; a hit one is mended first.
- `cover.wind` can be set from 10 (was 0), so that it can't be switched off; `cover.pause` from 0.1, `cover.loose` from 0.05. No range of cover's own lines reaches nought.
- **What was in the code is in `craft.json` `cover` now, the same numbers:** when it begins its rounds, the least round, the map's edge, the turn back for a new circle (half its time), how near the gun must lie, the waits, how it searches, the pair of rockets and the nose's dip, the wind's height and spread, how dark it is when the lamp takes over, and what the crew pick first (`pick...`, `pods...`: metres added to or taken off a bug's way).
- **Left in the code:** the model's places and how far its guns turn (`billygoat.vehicle.json`), the guns' pose at rest and the eye over the chin gun, the hull's share that `BlastCraft` uses too, a metre of rounding (`PastIt`), once-a-second beats, and guards.

## Report lines (files of others)
| File | What |
|---|---|
| `View.cs` | `Happening.BlownAway`: Other of a cloud an aircraft's fans blew away |
| `WarView.cs` | `CraftWhy.Reload`, `SquadGone`; `CraftView.DoorYaw`, `DoorPitch` |
| `Orders.cs` | `Steer.Craft`, `SteerNow.Craft` |
| `Craft.cs` | Come home ends the circle first (a line of its own before the switch); the circle and door gun into the view (`CoverShown`); the words "Reloading", "Squad gone" |
| `Steer.cs` | Three lines: an aircraft's gun is asked first, shown first, let go with the rest |
| `Online.cs` | The hand is let go on an aircraft too when its person leaves |
| `Night.cs` | One call in `MakeLit`; `LitAt` leaves a crew's circle out (no light), `InPool` what is hidden from the air |
| `Quiet.cs` | The same in `BugSeenNow`: a bug the crew can't see doesn't slow fast time |
| `RemoteWar.Read.cs` | The door gun's two angles are asked to be numbers too |
| `EffectsPart.cs`, `LiveVolumes.cs` | A cloud blown away only makes the one that stands there end sooner (`BlownAway`); it never starts one |
| `Sight.cs` | A crew's circle is watched by `CrewEyes`. `Hides`: a cloud blown away is told to nobody who doesn't watch the place; what our own aircraft fire is never hidden from us. `Hides`: a Shot or Bolt of nobody's body is hidden from the bugs where they don't watch. Without it the bug player would be told where an unseen aircraft fires |
| `PlaySound.cs`, `CommentPart.Happens.cs` | A cloud blown away is no new burst (Happening's Other -2) |
| `V0310Data.cs`, `craft.json`, `settings.json`, `war.json` | 54 more numbers in `craft.cover` (16, then 38 that stood in the code), each with its line; the row `cover` and its word |
| `docs/ONLINE.md` 16 | What is sent; cover's line gone from 16.2. Protocol stays 9 |

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults, also after the code's numbers went into `craft.json`. Save check: the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading. **Not run:** tests and the game, so nothing here was seen: not the flight round a squad, the nose's dip, the pace of its fire, nor whether a circle of 60 m feels right.
**Cost a tick:** without a Billygoat in the air, 64 places looked at. One over its circle: two guns' aim; twice a second each bug in its circle is asked for ours near it, trees and smoke; up to 8 rounds a second follow their line to the ground.

## The review, put right
| Found | Now |
|---|---|
| A circle ordered into a known ring while it flew home from that Rocket bug was forgotten a tick later | `CoverSlot.Driven`: being driven off is counted once; what is ordered afterwards stays. A new call too |
| A cloud of ours blown away was told to a bug player where no bug watches, and drew a new cloud there (found twice) | Hidden from either side where it doesn't watch; the picture only shortens |
| The door gun's bolts were hidden from us when the aircraft was over unwatched ground | Never hidden from us |
| A squad that merged and left a wounded man kept its circle over him, later over the hospital | With its men at once. Only wounded left: over them till they are carried off, then "Squad gone" |
| Rockets looked for ours where the bug was, not where it would be | Both places and all between, when they choose and when they fire |
| It fired beside our own parked aircraft | `OursAt` asks for them too, for all three guns and the gun by hand |
| The place beside a ring was so near that the way there led through the ring | One distance for both: `Beside`. The same held for a circle that lies just outside a ring: it moves out too |
| "Squad gone" wasn't said in the bay | It is, whatever stood there. A new call then says "Reloading" until it is filled |

Left as it is: our own smoke, blown away where none of ours watches (by night, or over woods), stays in our picture until its first time is up.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_cover` (64), all of it | aircraft slot | `CoverClears`, Craft: from `FreeCraft` (lost, or before its place is used again) |
| `_cover[].Squad1` | names a squad, + 1 | `CoverFollows`, every tick: nobody of it on his feet: the squad its men joined; nobody of it there: the circle ends (`CoverStops`). `CoverClears`, Squad (its place raised or used again): the same; `CraftMoveCircle` |
| `_cover[].Joined1` | names a squad, + 1 | written by `CoverClears`, Body with `from` (`NewSquad`, `MergeInto`); emptied within a second by `CoverFollows` while somebody of the old squad is on his feet, when the circle has followed, and by `CoverClears`, Squad |
| `_cover[]` of one shot down | aircraft | `StepCovers`, the tick it falls (`CoverEnds`), before `FreeCraft` |
| `_cover[]` the circle and the guns' state | aircraft | `CoverEnds` (stopped); `CoverGiven` writes it whole |
| `_cover[].Mark1`, `Door1`, `Hard1` with their Ids | name a bug's place + 1 | asked by Id before each use (`Marked`); emptied when it isn't over its circle |
| `_cover[].By1` | names a man's place + 1 | chosen afresh at each look; asked whether he lives before each use |
| `_cover[].Dares` | a Rocket bug's Id, never used again | `CraftMoveCircle`, `CoverGiven`; `StepCovers`, once each time it is driven off (`Driven`) |
| `_cover[].Driven` | aircraft | `StepCovers`, as soon as it flies and isn't on its way home; `CoverEnds`; with the slot |
| `_steerCraft`, `_steerCraftAsked` and what its sight shows | an aircraft's Number, never used again | `LetGo`; `CraftHandEnds` when it landed or is lost; not saved |
| `_rockets`, `_fly`, `_bolts` (old) | nothing: rounds in the air | as before: when they land |

## Left
The whole issue is built on the rules' side. For whoever comes next, in this order:
1. Read one circle through in the joined code once more before it is first played: call, bay, flight, rounds, home, bay, back.
2. Not this track's: `canCall` and the panel, T and its sight, frame 7 (hand); door gun and lamp moving and the lamp's light (picture); the computer's Cover (minds); sounds.

## For DEV_NOTES
- What is kept by a squad must ask three things: does anybody of it live (a dead squad's place isn't used again until its bodies are gone), where did its men go (`KeptBy.Body` with `from`: a remnant that joins another squad leaves an empty one behind), and is it in a band (one squad to the player, named by its first).
- The watched land is squares of 64 m (`Sight`); a pool in `_lit` is both an eye and a light. Eyes without light: a kind of their own (`LitCrew`).
- A happening without a body (Body below 0) is shown to both sides everywhere: `Hides` goes by whose body it names. Whoever sends one from something secret must add it there.
- `LiveVolumes` takes a Smoke or Gas happening at the place of a cloud it already draws as "that one, so many seconds more from now", and where none is it starts one: never send one for a place the viewer may not know. To shorten one: `BlownAway`.
- "Alive and not gone" counts a man in a hospital bed or on a stretcher as part of his squad. Is he there? `Carrier`, `Riding`, `InBay`, `InWard`. A remnant that joins another squad leaves its wounded behind (`Remnants`).
- An aircraft on the ground is no body: `Closest` never finds it. Whoever fires near ours asks `OursAt`.
- Flying somewhere keeps out of a ring only if the goal lies further than `snuffer.reach` + `clinker.margin` from its bug (`RingAhead`): nearer, the ring counts as meant, and the way goes straight through it.
- `CraftSlot.Home` and `Why` stand for the whole way home: what should happen once when it is sent home needs a mark of its own.
- An aircraft's `Task` must be empty on the ground, or it never finds its bay (`BaysGiven`, `CraftCame`). What it goes back to afterwards belongs in a list of the track's own, shown through a hook in `CraftOut`.
- `FlyCraft` runs before `StepCovers` in the same tick: turning `Yaw` there is kept; `Nose` and `Roll` are levelled a little each tick (`Leans`).
- `OnFans` with a goal behind it turns round: to stop an aircraft on fans, give it a goal its braking distance ahead.
- `Closest(.., standingOnly: false)` counts the wounded; `CountNear` doesn't.
