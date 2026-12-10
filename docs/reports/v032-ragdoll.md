# v0.3.2 track: ragdoll (G17, dead bugs as live ragdolls)

Plan: E:/Dirtside-data/v032-prep/plan-v032-ragdoll.md. Contract: E:/Dirtside-data/v032-prep/contract.md (section 6.7).
Branch `track/v032-ragdoll` from `5acdd415`. No tests written or run; the game was never run. Release build: 0 errors, no new warnings.

## Done
- **Bug rig** (`Anim/BugRagdoll.cs`, `Anim/RagdollRig.cs`): 16 bodies for every bug skeleton (40 or 41 joints, fits the 64 live joints). Capsules fitted to each model's own mesh at load (head and the Porter's basket get spheres of their own). Thin parts get a mass floor. Joint friction and the curl's pull are shares of each joint's own weight moment, so a Chrism and a Bier fold alike.
- **Live world** (`Anim/RagdollLive.cs`, new `Anim/RagdollLive.Bugs.cs`): bug slots in the men's world (they meet men, vehicles, buildings, each other). One pool per bug model, built in size bands. Each slot has its own ground patch sized to the bug. The death curl: motors pull every joint toward the pose the death clip holds (burnt bugs harder).
- **Crowd** (`Crowd/CrowdLive.cs`, new `Crowd/CrowdLive.Bugs.cs`): who gets one (thrown first, then on screen, then nearest, within `bugNear`, at most `bugMost`). Starts from the drawn pose, moving as the rules throw it. Lost limbs and head leave the ragdoll and go to the gore from where they really are. Settled bugs become stills of their own (`bugStills`).
- **Shared with the men (on purpose):** frozen dead keep their bodies in the world as still obstacles, so the dead pile up; the bodies leave when the still is given back (carried, thrown again, hidden, moved by the rules, or the ground changes under them). A body thrown again from a still starts from the pose it lay in. Obstacles are looked for near each ragdoll (8 m cells), not anywhere in one box round them all.
- **CrowdPart.cs:** `Slot.Frozen`; `Where` skips the dead bug's slant and the sag for live ragdolls and stills; `Sunk` (live bugs don't sink, stills sink from when they froze); `Landed` (a falling bug's shed limb is handed back from its ragdoll); one more line: `PlaceOne` calls `LivePose` for `Live != 0` (a falling bug has `Live` below 0).
- **GorePart.cs:** `PartOff` asks `TornLive(body, part)`; `FromCrowd` gives a bug's piece its own parts list and shell colour (`RestingPiece.Look`).
- **Data/docs:** planet.json `ragdoll` note extended (the 11 bug numbers and settings lines were already in the contract). GAME_BIBLE 8.37. `tools/release_needs.d/v032-ragdoll.txt` (no new files the game opens).

## Choices (no owner questions)
- Men's code paths kept as they were; the rig object is used for bug pools only (plan wanted the men's rig moved into it too). Less risk, same result.
- Jolt's contact room raised 8192 to 16384 (more bodies now). No behaviour change unless the old room ran out.
- Plan's comment edit in `BattleSim.Thrown.cs` not made: a rules file, comments only, not worth a conflict.

## Review fixes (all four findings were right)
- **Burnt curl:** a bolt kill is still only pending charred when its ragdoll starts, so the curl now counts pending charring too. Found on the way: since v0.1.6 the line that turns pending charring into charring sat inside a comment (`CrowdPart.cs` `Landed`), so **no bolt's dead was ever charred**, men or bugs. Fixed (one line out of the comment). Bolt kills now look charred again, as v0.1.2 meant.
- **Piles agree with the sinking:** a frozen bug's resting bodies now sink with its still each tick (`SinkBug`): each body comes down by the still's sink share of its top's height, so its top is where the drawn top is (the shader squashes toward the same height). Things landing on a sunk pile land on what is drawn.
- **Barrage:** past 128 ground changes in a frame, every resting man and bug now lets its bodies go (`ChangedAll`).
- **Cost:** each resting slot keeps the box its bodies lie in when it rests; a ground change tests the box (no body reads).

## For the joiner and lead
- Joins last: rebase on field's `CrowdPart.cs`; my hunks are Slot (Frozen), PlaceOne line `s.Live != 0`, `Where` (slant and sag lines), `Sunk`, `Landed`.
- Nothing in View.cs, WarView.cs, SideView.cs. No rules change, nothing online, nothing saved, no keys, no icons.
- Load: about 2,240 more bodies and 140 ground patches are made on the first frame after load. If that hitch shows, `bugSlots` is the number.
- Crash check idea: start a war with bugs near the camera and shell them (deaths, throws, piles, a carrier picking one up).
- Patch-notes line: "Dead bugs near the camera are ragdolls: thrown by shells, legs folding as they fall; they pile up and lie where they land."
