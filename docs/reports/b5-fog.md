# b5-fog (Build 5, wave 2): items 13, 14, 36

Worktree `E:/Dirtside-data/wt/b5-fog`, branch `track/b5-fog`, cut from `build5` at d17f693 (after the wave 1 join). The worktree did not exist when this run began; it was made then.

## Status
Done. Solution builds with no new warnings. Checks pass, each seen failing once.

## Done
**Item 14, fog of war (only what our side has seen is drawn)**
- Bug buildings (Hive, burrows, holes, towers, nests): hidden until found; once found they're drawn **as last seen** (`Structure.Seen*`, refreshed only while watched): built share, health, ruin. A building ruined out of sight still stands until we look. Nothing about what's inside them shows (busy, goods, men). `BuildingNow.LastSeen` is true while nobody watches it. This applies to places, `CopyBuildings` (unseen bug buildings are now left out), `Building()`, links, map signs, labels and the Hive's health in the war summary.
- The dead: a corpse shows where it is while we watch it. When nobody watches, it shows **where we last saw it**. It is hidden if we never saw it dead, and it goes when we look where it lay and it isn't there. So bugs dragging corpses through fog show nothing. Saved (`_deadX/_deadZ/_deadSeen`).
- Bug paths: bugs walking where nobody watches no longer wear the ground. Their wear waits in a bounded list (4096) and is laid down when that place is next watched. Saved.
- One gate, `IWar.Hides(happening)`: anything made by or done to a bug where nobody watches is skipped by effects (`EffectsPart`), blood and gore (`GorePart`), sounds (`PlaySound`) and fight signs (`WarSight.Fighting`). Ground changes are never hidden.
- Moving bugs were already shown only inside current sight. The faded "N bugs were here" signs are kept.
- Liquid (for liquid-look W3): `IWar.Watched` / `WatchedSide` / `WatchedSquare` / `WatchedVersion` expose the squares watched now. Live flow should show only there, and stains and pools only where `IWar.Seen` says the land was seen.

**Item 13, icons on their units**
- `WarMarks`: every frame each squad's sign is the mean of its men as drawn (blended between ticks like the crowd), not the squad's 5-tick mean. A truck's sign is the truck's drawn place.
- A truck carrying men shows one sign: the riders' squad sign, on the truck.
- A sign moving faster than `signs.joinBelow` (2 m/s) is never joined with standing ones and is never pushed aside by `Apart`. A joined sign stands on its member nearest the middle.

**Item 36, readable breaches**
- Rules: once a second `CopyHeaves` lists each tunnel's heave where we watch: the digging head (true place, sized by the bugs inside, its direction), the head waiting under the hole, and bugs going back home after a fall-in. Unwatched, a tunnel is only a tremor mark. Where watched, a `Heave` happening with a level `From` (the way it goes) carries the dust and the `heaveRumble` hook. The heave never touches the ground or the liquid.
- Picture (`HoleDraw`): a travelling bulge of plain earth lumps (never glowing). It rises ahead, settles behind and ripples, with short cracks at its front, and is carried smoothly between the once-a-second updates. A faint crack line stays where it was seen (picture only, fades over 90 s). `EffectsPart` throws clods and low dust along it.
- Pouring out: each bug comes up from the middle of the mouth. It rises out of the ground over `tunnel.rise` (0.8 s; `Lift` below the ground), then walks `tunnel.walkOut` (3 m, new key) the way the hole faces before it spreads. It's one after another at `tunnel.pour` 6 a second, with a little earth thrown up for each (Heave happening, What 65535, silent for now).

## Joint-file changes
- `WarView.cs` (IWar, defaults change nothing): `Hides(in Happening)`, `Watched`, `WatchedSide`, `WatchedSquare`, `WatchedVersion`.
- `War/Build4Data.cs` (TunnelData; not in my list, needed for the new number): `WalkOut = 3`.
- New data key `hive.json tunnel.walkOut` 3, with its `settings.json` line.

## Checks (each broken once on purpose)
- `B5FogTests.ATunnelHeavesAtItsHeadOnlyWhereWatched`: broken by listing unwatched heaves; failed "a heave under ground nobody watches".
- `B5FogTests.BugsPourOutOfAHoleOneByOneRising` (40+ bugs, never two the same tick, rising Lift, none in a building): broken by turning off the rise; failed "came up standing".
- `B5FogTests.OnlyWhatWasSeenIsDrawn` (Hive hidden until seen, stays standing when ruined out of sight; a dead bug never seen isn't drawn, and once seen and carried off stays where seen; Hides; wear waits until watched): broken by turning off the seen copy; failed "the Hive was ruined out of sight and the view shows it".
- `B5SignTests.ASignStaysOnAFastTruck` (20 m/s): broken by letting moving signs join; failed "the riders' sign stands at -25, off the truck".
- Run after restoring: the 3 fog checks + SaveTests (10 passed), B5SignTests + SettingsTests (3 passed). The fog checks were run once more for their timings (1 s, 6 s, 3 s).

## Could not do / notes
- Gore: gated where it is made. Blood from bugs nobody watches is never made, and stains already made stay as they were seen. Stains are not re-hidden.
- PlaySound: the moving heave currently plays Build 4's heave sound where watched. sound-final W5 routes level-`From` heaves to `heaveRumble`.
- `Building(number)` still answers for an unseen bug building (tests use the Hive's place), but it is left out of every list.
- The save summary line still counts all bugs alive (not drawn in the game).

## Please try (owner)
1. Start a war and send a squad toward the Hive. Bug burrows and buildings appear only once your men are near. Pull back: they stay as you saw them. Shell one you can't see: it stays standing on screen until you look again.
2. Watch the fog at the edge of your sight: no blood, flashes, corpses being dragged or new paths appear where nobody of yours is.
3. Zoom far out and drive a truck fast: its sign stays on it. A loaded truck shows its squad's sign on it, not two signs.
4. Wait for a bug tunnel near your lines: where your men can see, a bulge of earth runs over the ground with cracks and dust and leaves a crack line. Then the hole opens and bugs climb up out of it one after another and walk out before spreading.

## Questions for the owner
1. Build 4's heave right before a hole opens still raises the ground a little at the hole (it was there before; the hole then becomes a crater). Your "heave is look only" rule is applied to the new moving heave. Should that last-seconds rise also become look only?
2. Blood and stains from fights nobody of ours watched are never drawn, even after we walk there later. Is that right, or should the stains appear once we see the ground?

## Review
Reviewed by reading `git diff build5...HEAD`. Four real defects, all fixed:
1. **Signs never made room (item 13).** In `WarMarks.Apart` the new comment ran on over the rest of the line, so the push that moves overlapping signs apart was commented out for every sign. Fixed: the comment is closed; moving signs and the Ship/Hive still stay put, the others make room.
2. **Squad signs drifted off their men (item 13).** `WarMarks.Men` cleared only the counts each frame, so last frame's mean was added in again (a 10-man squad's sign sat about a tenth further from the map's middle each frame). Fixed: all the sums are cleared. New check `B5SignTests.ASquadSignStaysOnItsMenFrameAfterFrame`; seen failing once with the old clear ("group 0's sign at 163.8, its men at 150.2").
3. **The heave touched the ground (owner: "the heave is look only").** Build 4's heave before a hole opens still raised the ground (and so the liquid) at the hole. Taken as the owner's words say: no heave touches the ground. The rise is gone; the bulge over the waiting head (already in `CopyHeaves`) shows it, with Build 4's dust. The hole still opens as a crater. Answers the old question 1. New check `B5FogTests.TheHeaveBeforeAHoleNeverRaisesTheGround`; seen failing once with the rise put back ("rose from 10.02 to 10.22").
4. **Stains of fights we didn't watch never appeared (Z5-critic C3: "drawn as last seen on ground our side has watched").** Blood from a bug that died unwatched was dropped for good. Now no spray or flying gore is made, but the place is kept (512 at most, oldest give way) and a settled stain and pool are laid once our side watches it (`GorePart.Unseen` / `SeenNow`). Answers the old question 2. Renderer only, not saved (stains aren't).
Checks run after the fixes: B5FogTests (4 passed), B5SignTests (2 passed). Solution builds.

Questions for the owner (from the review)
- A bug that dies unseen leaves a stain we find later, but it is always the bug colour (the picture can't tell who it was once it's hidden).
