# v0.3.1 track: ragdoll (melee's deviations 1 to 3, built in full)

Branch `track/v031-ragdoll` in `E:/Dirtside-data/wt/v031-ragdoll`, from `9f46c400` (main-dirtside). The whole solution builds in Release with 0 errors and no new warnings (22, all
old). `tools/killbake` builds. Every shader compiles offline (ShaderLoader.CompileAll, fresh, no graphics card; broken once on purpose to see it fail, then the check was deleted).
The game was not run and no tests were written.

## What it does now (the owner's Q1: "bite off limbs, bite them in half and toss them ... with dynamic ragdolling")
1. **Real ground under every live ragdoll.** Each live slot has Jolt height fields filled from the drawn ground (`ISimView.Ground`: trench cuts and craters included): one under
   the man and one under each piece torn off him (each arm, each leg, the head, the legs and hips), each following its own piece. They follow when a body nears an edge, and are
   filled again when the ground changes there (a crater, a trench dug), waking whatever lies on them so it falls in. A body whose patch is not filled yet (past this frame's
   `fills`) is kept on the drawn ground until it is, never falls through. The old tilted box is gone.
2. **Held men are pinned live.** While a bug holds a man near the camera (kill, maul or pack move), his ragdoll is pinned to the bug's own grip and jaw points as the bug is drawn
   (kinematic pins moved with MoveKinematic each physics step, point joints made at war start). The pins close from the move's grip beat until the rules let him go, the gap
   closing over `pinClose`. A living man flails (`thrash`). Pack moves: the partners hold with their own grips. Striking limbs (stamp, swat, crush) are boxes that hit him.
   The holding bug is not an obstacle meanwhile. Let go, the pins drop and he falls live, thrown as the rules throw him. Held men get ragdolls first.
   The pin table is now shared by the bake and the live ragdolls (`src/Dirtside/Anim/KillPins.cs`), so they can't drift apart.
3. **Torn limbs and halves are ragdoll pieces.** A tear turns the joint off (never at gore Off); the arm, leg, head, or legs-and-hips fly on as their own small ragdoll in the same
   world, drawn as a second body of the man's kind showing only those parts (a new piece bit, `CrowdPass.PieceBit`, in the parts mask). The piece's seam is held to the piece,
   and its cut is closed by the stump cap turned round (built at load, shown only on pieces). The man's own pose keeps what flew off on him, so none of his seams stretch.
   When he stops being live, his pieces fly on alone until they rest, then keep their pose as stills. A piece's still is given back only off screen: the gore then lays its
   rigid piece exactly there, so it stays on the field. The gore no longer throws a second, rigid copy of a live man's limb (blood, spray and stump bleeding are unchanged).
   A tear no live piece can take goes back to the gore's rigid piece, so nothing ever vanishes.

## Numbers (data/battle/planet.json `ragdoll`, each with a settings line, tab Planet, group "Live ragdolls")
- `patch` 64 samples a side, `patchSpacing` 0.16 m (about 10 m): the ground under each (next load). Replaces `groundBox`.
- `pieces` 256: torn limbs kept as pieces at once (next load). `pinClose` 0.25 s, `thrash` 5 rad/s, `thrashEvery` 0.25 s (at once).
- (review) `fills` 6: ground patches filled a frame at most, new and changed ground first (at once). `patchRange` 16 m: the height a patch holds up and down from its middle
  (next load). `patchEdge` 0.45: how far from its middle (part of half its width) a body goes before its patch follows (at once).

## Review fixes (all six findings confirmed and fixed)
1. Carried goods were not drawn: the new piece call had swallowed the carry call in its comment. The carry call is back on its line; the piece call has its own.
2. Gore Off: every torn piece (riding, flying alone, or a still) goes at once; a riding piece's bodies leave his ragdoll. Pieces are never drawn at gore Off.
3. A man halved after losing a leg (lost before he was live): the halves piece no longer shows that leg (the parts lost before are kept per slot and left out of its pieces).
4. A crater or trench dug under a resting ragdoll wakes what lies on that ground when it is filled again (Jolt `ActivateBodies`), so it falls in.
5. Budget numbers moved to data (`fills`, `patchRange`, `patchEdge`). A man going live or a tear no longer fills ground outside the frame's limit: it waits its turn (new
   ground first, slots taking turns). The handover lists are sized at war start for every part of every piece and live man, and what the gore can't take in a frame waits for
   the next, so no limb is dropped; more ground changes in a frame than the list holds fills every patch in use again.
6. One patch per piece (see 1), so limbs thrown apart each lie on real ground.

## View.cs
No change.

## Changes from the plan
- A tear frees only what it cuts: a pin on the torn-off part keeps holding it until the rules let go (the bug keeps the arm or the legs in its jaws a moment); the man falls
  live when no pin holds his own part. Torn in two with both halves held, the bug pulls them apart.
- Far-away rays: a piece has no posed ray mesh of its own, so only near "hero" rays cast its shadow (bodies far off already do the same for live ragdolls).

## What the joiner must know
- Contract record `RagdollData` lost `GroundBox`, gained `Patch`, `PatchSpacing`, `Pieces`, `PinClose`, `Thrash`, `ThrashEvery`, `Fills`, `PatchRange`, `PatchEdge`.
- Live rows: 5 frames a slot now (his two, a hold, his piece's two), then the stills.
- `crowd_common.glsl crowdLost` and its C# twin `CrowdPart.LostPoint` know bit 31 (a piece) and parts 32..47 (turned caps). `CrowdLod.Pack` adds the turned caps.
- Files: `Anim/KillPins.cs` (new), `Anim/RagdollLive.cs`, `Crowd/CrowdLive.cs`, `Crowd/CrowdPart.cs`, `Crowd/CrowdPass.cs`, `Crowd/CrowdKills.cs`, `Crowd/CrowdMesh.cs`,
  `shaders/crowd_common.glsl`, `Gore/GorePart.cs`, `Render/Rt/RtCrowd.cs`, `Sim/War/V031Data.cs`, `tools/killbake/Program.cs`, `data/battle/planet.json`, `data/battle/settings.json`.
- Crash check (one, after the join): `RagdollLive` needs Jolt and a skeleton but no graphics card, so a headless step of it (starts, pins, tears, leave, release, dispose) is
  possible; the drawing needs the owner's run.

## Needs the owner
Please play near the camera at gore Off, Less and Full and say whether anything crashes, hangs or looks wrong:
- men knocked or killed on slopes, in trenches and in fresh craters (they should lie on the real ground)
- a man mauled or held in a pack move (he should swing and kick in the jaws, then drop or fly when let go)
- an arm, a head or the legs bitten off (the piece should tumble and lie, closed at the cut, with no stretched skin)
