# b3-crowd-looks (Build 3 wave 3)

Item 9 picture (idle troops look alive), veterancy rank bars, kit stand-ins. Renderer only: no sim, data or joint file touched.
Branch `track/b3-crowd-looks`, cut from build3 at d64db7e.

## Done
- **Idle poses** (`Crowd/CrowdPart.cs` Step): a soldier whose act is Idle takes a pose from the mix for where he stands
  (`BodyView.Where`: open, trench, bank, bunker, truck, building) and, at a building (Where 5), for that building's Purpose
  via `BodyView.By`, or its own name (gun_works, ammo_works). Poses use existing clips only: idle, aim, cover (kneel), prone
  (shared `prone_aim` when it fits, else his `prone`), kneel_aim (shared clip, else cover), crouch (his crouched walk held
  still), reload. Each man looks off his post by up to the row's drift (45 degrees in most rows), eased.
- **Staggered**: a man changes every 4 to 9 s (by a hash of his Id), and only on ticks where tick mod 20 = his place mod 20,
  so no two men of a squad change on the same tick.
- **Officer with binoculars**: the sergeant (place 0; place 1 when he is dead or asleep) of a squad, while idle, plays aim and
  sweeps +-60 degrees over 8 s, with a small dark box at the head (stand-in binoculars).
- Gun crews, workers and drivers keep their own clips (no idle mix on them).
- **Rank bars**: 0-3 thin white boxes on the orange left shoulder from `BodyView.Level`; drawn only within 70 m of the camera.
- **Kit stand-ins** by `BodyView.Role`: Flamer an orange bottle box on the back, Marksman a tan sleeve on the rifle, Shortgun a
  short fat dark box on the rifle. Same 70 m rule.
- **`assets/anim/idles.json`**: the mix (shares and drift), by where, by purpose, by building name. Missing or broken file: the
  built-in mix (same numbers), said once in the log.
- The pick is a pure static function (`IdleLooks.Pick`, `IdleTable` in `Crowd/CrowdKind.cs`). Nothing allocated per body.
- **Checks** (`tests/Dirtside.Tests/B3IdleTests.cs`, 2): pick covers every Where and Purpose, same answer for same man and
  tick, never two changes on one tick, each man changes every 4-9 s; idles.json loads, missing/broken falls back. Both seen
  failing when broken on purpose (residue mod 10; loader ignoring the file), then passing. Build: no new warnings.

## Not done
- No real binoculars, sitting or leaning clip (stand-ins, as asked). Truck "sitting" is the kneel pose.

## Joint additions
- None. (Role numbers Flamer 17, Shortgun 18, Marksman 19, Crew 6, Hand 14, Driver 15 are copied from `Battle/State.cs`
  into CrowdPart as constants: if that enum is reordered, update them.)

## Doc lines
- `docs/engine-notes/animation-catalogue.md` (beside "cover idles" and "binoculars"): "Build 3: both are STAND-INS. Idle men
  pick from existing clips (idle, aim, cover, prone, kneel_aim, crouch = crouched walk held, reload) by a table in
  assets/anim/idles.json; the officer's binoculars are a small dark box at the head while he plays aim. Real clips wanted."

## Owner's play list (E item 9, please try)
1. Leave a squad idle in the open, zoomed in: do the men kneel, lie and crouch, look different ways, and change now and then (never all at once)?
2. The same in a trench, behind a bank, in a bunker zoomed in (cut-away), and on a truck.
3. Leave squads beside several kinds of building (ship, depot, works, mine, farm, gun works, hospital, fitting hall, a bunker from outside, listening post): does each look a bit different?
4. Does the sergeant sweep left and right with a dark box at his face? Kill him: does the next man take over?
5. Veterans: do 1-3 white bars show on the orange shoulder up close, and vanish zoomed out?
6. Fit kits: orange bottle on the Flamer's back, tan sleeve on the Marksman's rifle, fat box on the Shortgun?

## Questions for the owner
- In a band of merged squads, one officer scans for the whole band (the picture only knows the band). One per original squad instead?
- In a band of more than 20 men, two men with places 20 apart may change on the same tick. Fine?
