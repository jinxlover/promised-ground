# v0310-lift (issue 82)

The Lifter Mach 1 carries men, ammunition and wounded. Plan 20, sections 2.3 and 5.5. Branch `upstairs/v0310-lift`, on the hangar and the first half of the hand.
**Built and read, never run.** No test and no game run, as the rules say. First numbers only. **Nothing of it shows yet:** its row has `canCall` false and its research is hidden.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.CraftLift.cs` (the order, the trips), `...CraftLiftSpot.cs` (where it may come down), `...CraftLiftMen.cs` (the men aboard, ramp, doors, ropes), `...CraftLiftRoute.cs` (supply routes, crates, wounded), `...CraftDoorGuns.cs`.

## What happens
| When | What |
|---|---|
| **The call** | One for each group in hand: riflemen, Engineers or Medics on foot. Dir 0 lands them, 1 ropes them down; it never changes that by itself. No price (its coal was paid for in the bay). While every lifter is busy it waits for one |
| **Why not** | "No Lifter Mach 1", "Squads only", "Get them out first" (in a bunker or a truck), "Nobody left to fetch", "They are there", "No room to land", "No room to fetch them" (where the men stand), "Trees in the way", "No room for ropes", "Off the map", "Needs Research", "Too many trips", "Every Lifter Mach 1 has a route" |
| **Trips** | Twelve seats. Whole squads fly together while they fit, so a group of three squads of nine is three trips, flown by as many lifters as are free. Small squads in one hand (one `Call` each) that stand within 48 m of each other share a flight too. `CallGuess.Trips` says how many. A squad of more than twelve is fetched in two goes |
| **On their way somewhere** | A squad told Lift stops where it is and waits there. Driven off its place meanwhile, the lifter comes down where they are now |
| **The place** | The nearest good one to the click, within 48 m (ropes: 18 m). Each trip has its own, so several squads to one spot find room side by side. **With room for one only they take turns:** the next waits high beside it, "Waiting to land", and that doesn't count as its 60 s. Soldiers who stand where one comes down step out from under it, whatever squad they are of. **Land:** 16 m square, level, no water, tree, wall, wire, trench, building or wreck, not on a strip, its lanes or before a hangar. **Ropes:** a hole of 6 m between the trees, nothing taller than 3.5 m under the hull, and all four ropes must end where a man can stand: it turns until they do. A wall's step, a trench and a wood are all good, also where ours stand already |
| **It comes for them** | It always lands to fetch them, near the middle of those who stand together; one man far off is fetched afterwards. They step out from under it, then run round the hull and up the ramp two abreast. Doors open 20 s at most; it leaves when all who could still make it are in |
| **Left behind** | Who wasn't aboard in time waits near that spot and is fetched by the next flight while its coal lasts (8 km), else by the next lifter that is free |
| **There, landed** | The front six out of the side doors, the rest down the ramp, all in about 6 s on paper. Then they take up the place that was clicked |
| **There, roped** | It hangs with its drums 8 m up and turns. Four ropes, three men to a rope, 12 s in all. Each stands in the door, takes the rope, slides, lets go and steps back. He can't shoot on the way |
| **Bugs** | 10 within 60 m: it doesn't land, waits high, tries twice a second, after 60 s goes home: "Bugs at the landing place". The men aboard get out there. **Over ropes only bugs within 20 m count,** or it could never reach a wall that is under attack. On the ground with 10 within 20 m: it shuts its doors and goes with whoever is aboard |
| **The place is taken** | Looked at again when it arrives; another near it, else "No room to land" |
| **Men die waiting** | Those who are left are fetched. Nobody left: the trip is over, the lifter goes home |
| **Hit, a Rocket bug, "Come home"** | It turns with whoever is aboard, and they get out where it lands, at its hangar or in the field. **Men on the ropes come down first;** hurt badly it then sets down near by. Hurt badly while it stood open: home too. Hit with nobody aboard, another lifter takes the trip over; "Come home" or a Rocket bug ends it |
| **A known Rocket bug** | Its ring shows round the goal and round the men, "Rocket bug", before the click; the click sends it all the same. A ring that is found only later: the trip waits till it is gone, or till the same click again. The lifter in its bay says why |
| **Lost** | In the air everybody aboard dies, those on the ropes too; who has let go of the rope lives. On the ground they get out hurt. **Shot down, the trip is over:** those who still wait stay where they are, and no second lifter flies there without another click. Lost on the ground to something else, another fetches them |
| **Told something else** | Not aboard yet: that squad isn't fetched any more. In the air: it does it once it is out. Only that squad; the others on the flight go on. Another Lift: it goes there instead, also while it flies. Too late to turn (getting out, on the ropes, going home hurt): it is fetched again from where it gets out. With another squad on the same flight and not aboard yet, it gets a flight of its own |
| **Door guns** | Two machine guns, 80 m, five rounds a second each, each on its own side, sixty degrees each way. Only while it stands with its doors open or hangs over its ropes |
| **Supply route** (nobody in hand) | One lifter, which waits in its bay. It flies when the stores within 60 m of the place hold under half the cartridges its two crates bring and a squad is there, or when a man lies there who needs a hospital and a medic is near enough to bring him (only medics carry; else "No medics there", and it stays at home). Ropes: crates only. It goes on until "Come home", given wherever it is: rolling out, standing there, or on its way back already. **Never more routes than lifters:** a click more is refused, or takes the place of a route that has no lifter now. Its lifter lost, or its hangar: another takes the route, a new one too |
| **Crates** | Filled in the bay (8 s each) as the ammunition drop is: 80 cartridges, 30 shells, 20 rockets, or what there is. **Paid out of our stores then.** Rolled out beside the ramp as ammo crates, or lowered on the hook one by one. Brought home unused, not flying after all, or the route stopped: back into the stores at once, and what finds no room lies in a pile. Its hangar fell meanwhile: they stand beside it |
| **Wounded on a route** | The medics there bring them to where its ramp will be from the moment it is in the air. Four racks, then six seats; the colony's own people too. It stands longer, 40 s at most, for one who is nearly there. Then it lands by the ship's bay; only a medic brings them in |
| **A route stays at home** | A known Rocket bug reaches the place, 10 bugs seen there, no ammunition, no room: `CraftView.Why` says which. Chased off, it flies again after 30 s |

**No lifter goes anywhere unasked:** a trip is one click, a route is the player's standing order for supplies and wounded (plan 5.1). It attacks nothing on its way.

## Merged with strike and cover
Both are in this branch since 13 December (strike fc4cf1ea, pull request 123; cover with it; cover again at d65a78e0, its numbers in `craft.json`, and main); `CraftLiftHooks.cs` is gone, and a `Call` of kind Lift now comes here through strike's hooks (`Overhead.cs`). Built whole, never run.
- **`war.json` `calls`:** strike, cover, lift. Saves go by the place. **`CraftWhy`:** strike's twelve (13 to 24), cover's two (25, 26), then these five (27 to 31). **`CraftView`:** cover's two angles, then `Crates` and `Hook`.
- Strike's `LiftStays` hook is left empty on purpose: each trip sees for itself whether its lifter got away.

Where the three meet, put right in this merge:
| Where | What |
|---|---|
| `CraftCoverGuns.cs` (`CoverLooks`) | A covered squad's leader who is aboard an aircraft no longer stands behind the Billygoat's hits: the bugs would have looked for him where he flies. Else whoever of ours is near the circle, else nobody |
| `CraftCoverGuns.cs` (`OursAt`) | A lifter over its ropes counts as ours near by, as one that stands does: men come down there |
| `Fires.cs` (`Inside`) | Men who fly over a place aren't counted as ours in it, so a passing lifter doesn't turn a strike's line red. Men on the ropes are |
| `CraftDoorGuns.cs` | A hit wakes the nest and points at nobody, as a Billygoat's door gun does. Before, nobody in the nest noticed |
| `RemoteWar.Read.cs` | `Hook` is asked to be a number, as the angles are |

Left as it is: a landing place is not refused where a strike is on its way. The player gives both; the orange smoke shows it.

## How the medics' lifter (83) plugs in
- **Aboard:** `StepsIn(i, k, seat)` takes a man in by the ramp. `FliesHer(b)` is true for a man of `CraftSlot.Medics`: no trip lets him out, and he keeps his seat. A team may also be fetched by a Lift like any squad: then `Medics` is 0.
- **`FreeLifter`** asks one with medics last, and never one that has a Task of its own. So give it Task 6 while it is at its own work: the player's Lift then waits until that is done. "Your order first, then your route" is there for routes (`RouteLetsGo`).
- **Wounded in:** teach `RampOpen` its trips, and the rest follows: `RampFor` (from `CareTo`) sends any medic there, `RampDoor` says where, `WoundedIn` puts him in a rack. **Wounded out:** `Unloads`, with another place than the ship's bay (`CareDoor(ward)`).
- **A trip of its own:** a `TripKind` at the enum's end and a step beside `FetchStep` and `RouteStep`. `MayLand`, `DoorsOpen`, `DoorsShut`, `Settling`, `LeavesFor` and `TripPlace` are made for it. `MayLand` goes by `lifting.bugs`: its own limits (none within 80 m, 5 within 60 m) need a test of their own.
- Its 60 s, its 8 s and the clips for the racks (`StretcherOnLow` and the rest) are not used yet.

## Left, for whoever comes next
1. **Read one trip through in the joined code:** `LiftGiven`, `FreeLifter`, `SendsOut`, the trip, the hangar. Nothing was ever seen moving: not the turn over the ropes, the queue at the ramp, nor any of the seconds.
2. **Nothing hurts a lifter that stands in the field but a burst beside it.** No bug aims at an aircraft on the ground yet: bugs and minds (85). Until then landing among bugs costs less than plan 5.5 wants.
3. **Stretchers roll up and down the ramp by themselves,** over the floor's rollers. The two men at a rack's ends have their clips; 83 has them aboard anyway.
4. The wounded of a **fetched** squad stay behind, as when it walks off. A route or the medics' lifter gets them.
5. **hand:** take `canCall` false out of the `lift` row with the hangar's tile and the research cards. Its panel: Task, Why, Crates, Wounded. A route's lifter shows Task 5 in its bay too; "Come home" ends it there.
6. The computer's Lift: `HumanCraftCall` (85). A `Call` with the row, `Group` and `Dir`; a squad it sends stays its own. Let it ask `RingAt` first: its click counts as a warned one.
7. A route without a lifter (lent to a squad, or lost) has no mark on the maps, as marks come with an aircraft (`CraftView.Task`), and more would be a new list online. With Lift in hand and nobody else, the pointer near its place takes its mark. There can't be many: never more routes than lifters, but for those lost.
8. **hand:** it adds up `Trips` over the squads in hand. Two small squads that share a flight then read "2 trips" though one lifter takes both: count men in twelves there (`GroupInfo`), or leave it.

## The finished model (#121, on main; not in this branch yet)
Seats, racks and door guns moved after this branch began. The places in `CraftLiftMen.cs` and `CraftDoorGuns.cs` are now those of main's `lifter.vehicle.json`: three seats a side before the doors and three behind, racks 0.66 from the middle,
guns out at 0.56 forward and 1.48 aside. A gun turns 60 degrees toward the nose, 25 toward the tail, and 10 toward the tail with men on the ropes (the model's `ropes_down`), so it doesn't fire through them. The ropes and the ramp's foot are as they were.
If the model changes again these numbers go with it.

## Numbers
**Every distance, wait, pace, share and chance a player can feel is in `craft.json` `lifting`,** with its line in `settings.json` (War, "Lifter Mach 1s"; the fussy ones under "More"). 53 of them stood in the code until 13 December; they were only moved, none changed.
No range lets a number switch something off. For that five older ranges begin higher now (stretchers, sitting, crates, wait, routeShare), and stretchers and ropes end at four, which is all the model has.
**Left in code, each with a name and where it is from:** the model's places (seats, racks, ropes, drums, hook, ramp, doors, guns and how far they turn; the spots on the ground round its ramp and hull), the clips' lengths, how exactly it
must hang or stand (`OverIt`, `Still...`), how finely it looks for a place (`Spot...`, `RopeWays`), guards against nought, and the sizes of lists.

## Chosen here
- The plan's "won't land with 10 bugs within 60 m" is for landing; ropes have the shorter 20 m, above.
- The route's "half its ammunition" is the stores there, not what the men carry.
- A few bugs (under 10) right under it don't keep it from landing.
- It minds the trees' trunks, not their crowns: in a wood its fans may pass through high branches.
- One route to a place: a second click there only changes land or ropes.

## Report lines (files of others)
| File | What |
|---|---|
| `Craft.cs` | `FliesAlong` hands a man in a lifter to `TripRides`; five words; `Crates`, `Hook`, `Wounded` in the view; come home for one on the ground; `BoardCraft` takes anybody of ours who is carried in wounded |
| `CraftFly.cs` | `FlyHeight`: over its ropes the height is the ropes' |
| `Craft.cs`, second | `AlightCraft` and the look once a second ask for the one aircraft (`AnyAboard(q, number)`, in `CraftLift.cs`): a wounded man of the squad in another one doesn't keep it "Riding" |
| `CallMarks.Air.cs` (hand) | One line: a known Rocket bug's ring shows round the squads in hand too, with Lift |
| `CONTROLS.md` 1n | Two short sentences: how a route is stopped, one for each lifter |
| `CraftDown.cs` | `GetOut`: wounded of squads that are elsewhere get out too, and their squad isn't called to the wreck; every squad's, so a labourer too |
| `CraftSlots.cs` | `Flown`, `GunAt`, `GunLeft`, `GunRight` at the end of `CraftSlot` |
| `WarView.cs`, `View.cs`, `interface.json` | `CraftWhy` (5), `CraftView.Crates`, `.Hook`; `BodyJob.Roping`, "On the rope". Protocol stays 9 |
| `BattleSim.cs` | Each man aboard has a height of his own (`AboardHigh`; the contract's `AboardLift` put all of them at the aircraft's middle); one in a rack isn't put on a carried stretcher's bed |
| `Men.cs` | Two calls: he lets go of the rope; he is being fetched |
| `Orders.cs` | `LiftTold`, beside the other two that hear a person's own order |
| `Rescue.cs` | A lifter's ramp is a place to carry to (`LifterRamp - k`); a labourer may have hold of a man; racks in the stretchers' list |
| `V0310Data.cs`, `craft.json`, `settings.json`, `war.json` | 68 more numbers in `craft.lifting`, each with its line; the row `lift` and its word |
| `Flight/AirPart.Pieces.cs` | The ropes hang out when Doing is Ropes, as `Ropes` now says only how they will get down; the ramp stops at 63 degrees, its lip on the ground (its range in the finished model goes to 120, for the hook in the air) |
| `docs/ONLINE.md` 16 | What is sent; lift's lines gone from 16.2 |

**picture (89):** the hook and the winch (`CraftView.Hook`, metres down; joints `hook`, `winch`) and the crates aboard (`Crates`, places in `lifter.vehicle.json`) are not drawn, so a lowered crate appears when it touches. Door guns: `GunYaw`, `GunPitch` point where the last round went. The model's ropes are 8 m long: `ropeUp` above that leaves them short.
**sound (92):** a door gun's round is the squads' machine gun (Shot and Bolt, What 1), Body the aircraft's Number below nought.

## The review's fifteen points
All were real; all are mended, two of them (a route's lifter whose hangar fell; a word to one squad that moved another) named twice. What was chosen where the review left it open:
- **A stopped or lifterless route** isn't taken away by a second click on its place: a hand that clicks twice would undo its own order. Never more routes than lifters, and "Come home" that always works, do it.
- **After a loss the trip ends** and doesn't wait for the ring to go: the wreck is the word, and the next click is the player's. A ring found before a lifter leaves makes it wait, as nobody was lost yet.
- **Turns at one place** are only for lifters on a trip. One that is parked or broken there is in the way for good, and another place is looked for.
- **A squad's order in the air** is kept by squad (`_tripSays`), not by trip.
Not mended here, and why: bugs that go for a lifter on the ground (85: their aim); who walks with the stretchers (83: its medics do); the wounded of a fetched squad (the owner: only medics' lifters go for wounded unasked); hook, winch, crates and door guns in the picture (89).

## Checked
Release build: 0 errors, 18 warnings, as main. Number check, run again after the numbers were moved: the same 266 old faults. Save check: the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading (16 lists of trees are made once). **Not run:** tests and the game, saving with men on the ropes, anything online.
**Cost a tick:** a soldier on foot asks one number more, and while a lifter comes down or stands, the distance to it. Without a trip, 48 and 64 places looked at and, four times a second, our men for wounded a lifter brought. A trip that loads or unloads: our men a few times a tick. A question with Lift in hand: one place if the click is good, else up to some hundreds near it, twice if other trips fly; with squads in hand the same near the men.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_trips` (48) | a trip; named by its Number, never used again | `TripEnds`, `RouteStep`, `RouteStops` (`p = default`); `NewTrip` writes it whole |
| `_trips[].Craft` | names an aircraft by its Number, never used again | `FetchStep`, `RouteStep` as soon as it is gone or lost; `RouteLetsGo` |
| `_trips[].Squad1` | names a squad, + 1 (for the view only) | `LiftClears`, Squad |
| `_trips[]` crates and goods | trip | `CrateDown`; `CratesBack` (into the stores); lost with the aircraft |
| `_tripOf` | squad: the Number of its trip | `LiftClears`, Squad (`Fresh0310`: raised, split off, used again); `TripEnds`; `LiftTold`; once a second if that trip is over |
| `_tripSays` | squad: what it was told while aboard | `LiftClears`, Squad; `LetBe` (its trip ends, it leaves it, it is fetched anew); `Retold`; `LiftStops`; once a second with `_tripOf` |
| `_tripInto` (the fixes) | squad: the order into a building it got while it was aboard (What 2) | `LiftClears`, Squad; `GoesInNow`, which carries it out when they are out; `IntoOver` (any newer order); another Lift |
| `_trips[]` NextX, NextZ, NextRopes, Warned | trip | with the trip; the first three are read only by `TripEnds` |
| `_padAt` (8), `_padN` | places, gathered each tick; not saved | `PadsNow` |
| `_tripMan` | body of ours | `LiftClears`, Body: raised, freed, and carried with him when he moves (`MovedBody0310`); `TripGiven`, `LetBe`, `GetsOff` |
| `CraftSlot.Flown`, `GunAt`, `GunLeft`, `GunRight` | aircraft; the guns' name a bug by its Id | `FreeCraft`; `Flown` when it is coaled; the guns' when its doors shut, and asked by Id before each round |
| `_medicWard` with a ramp (old array) | medic; names an aircraft's place | asked each second (`RampOpen`): closed or gone, another place is found |
| `_tripTrees`, `_tripTreesOf` (16) | squares of the map; not saved | written over, the oldest first; the planet's trees don't change |

A squad in the air or at the ramp is `Carried`, so it is neither split nor merged there, and its men keep their places in the list. A squad raised in a lost one's place has no trip.

## The whole-release review's faults, mended (13 December)
Read and built, never run. From `v0310-fix-lift`.
- **Told into a bunker or a building with rooms while in the air:** nobody is given a place there before all who can walk are out of the aircraft; then the order is carried out (`GoesInLater`, `GoesInNow`). So nobody changes seats in the air and nobody stands outside for good. A squad told in again of which nobody has a place is laid anew. Take alive waits the same way.
- **A squad that waits for its Lift** (`WaitsForLift`) goes into no bunker, defence, cover farther off or other group of its own accord, and doesn't rout. The computer's that went in all the same is taken off the trip alone; those who share the flight are still fetched.
- **The man in direct control:** his squad isn't sent back to him; no doors wait and no second flight comes for him. Walked to the foot of the ramp he gets in, and the hand lets go. If he is all that is left to fetch, one lifter comes and waits its 20 s.
- **One man told something alone after the Lift** stays and does it, also when his squad is sent on at the far end (`SendsSquad`).
- **Lift ends a rout,** and what a squad had gone to man or defend by itself.
- **After the second reading:**
  - What a squad does of its own accord (`DefendOrder`: to man a defence, after bugs, back from either, falling back, back to the line) goes to those of its group who are there. Those in the air, and those who still wait for their
    flight when the head doesn't, are left out, and the shape is laid without them.
  - A single squad that waits doesn't go after bugs either (`OwnWill`), joins no other by the merging of small squads, and fetches no crate by itself. Engineers told Lift let go of their job, as with any order by hand, and take none till they are there.
  - One man told to look another way (Face) turns and is fetched with the rest; one of a medics' lifter's team stays with it.
  - Shift in the air comes after the building they were told into (`IntoOver`, `GoesInNow`). Told into a building with Shift, they do that at once, as on the ground.
  - Who was told something alone gets no place in that building and keeps his own order (`_aloneStay`, set only in `SendsSquad`).
  - Other groups' files, one line each: `Build.cs` (Teams), `Crates.cs` (CratesSelf), `Clear.cs` (EnterRooms), `Detach.cs` (Remnants), `Intent.cs` (TellLine), `SelfCare.cs` (FallBackNow), `Hands.cs` (two lines).
  - Left: a Build or Mend given to Engineers who wait for a Lift, or fly, doesn't take them off it (those orders never reach `GiveSquad`): the Lift's own place wins when they land.
- **Its aircraft gone,** a medic on his way to its ramp stands until the next second finds another bed; he doesn't set out for the middle of the map.

## For DEV_NOTES
- **A man in a lifter** is placed by `TripRides` from `_tripMan` (metres in the aircraft's own frame), and his height is `AboardHigh`. To move one aboard give him a `TripDoes` with `T` 0 and read `T` back on the one thread; never write his X, Z.
- The places inside an aircraft come twice: the model's sidecar and constants here (the rules read no models; everything else is in `craft.json`). When `build_air.py` moves a seat, look at `CraftLiftMen.cs` and `CraftDoorGuns.cs`.
- Several squads in hand are one `Call` each. What should be shared between them is found by place (`Shares`), not handed over.
- `OnField` and `InFrame` turn an aircraft's own frame (the model's X forward, Z right) into the field's and back. Right is (-cos Yaw, sin Yaw).
- `CraftSlot.Task` must be something while men are aboard a craft on the ground, or the hangar draws it in with them (`BaysGiven`); and None when it is to go in.
- `HomeCraft` can come out of `HurtCraft` at any moment, and it empties the Task: a trip sees `Home` in its next step and decides there.
- A wounded man who boards must not take his squad with him: `BoardCraft` sets `InCraft`; put it back (`WoundedIn`).
- Two lifters told to one spot: `TripPlace` gives each its own if it can (`TripRoom.Beside`), else the same (`InTurn`); whether it is free this moment is `Now`, asked twice a second by `MayLand`. A new trip of any kind should ask through `TripPlace` and `MayLand`.
- A task's X, Z (`_task[i]`) may be bent for a moment (`KeepsClear`): the squad's next thought writes the post back.
- `Squad.InCraft` names one aircraft; a wounded man of that squad may lie in another. Ask `AnyAboard(q, number)`.
- `PayBack` loses ammunition that finds no room; `CratesBack` shows the way that doesn't.
- `Footing.Fits` with a `Block` of your own asks for level, dry, free ground of any size. It knows no trees (`TreeWithin`), wire or trenches.
