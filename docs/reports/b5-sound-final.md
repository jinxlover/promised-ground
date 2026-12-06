# b5-sound-final (Build 5, wave 5): report

Branch `track/b5-sound-final` (worktree E:/Dirtside-data/wt/b5-sound-final), cut from build5 73144f8 (after the wave 4 join).

## Done
1. **The kept voted takes are in.** Sound W1 (`track/b5-sound`: the owner's board picks, pump and belt silent, the `waiting` list) had
   never been joined to build5, so I merged it here first (no conflicts). Joining this branch joins it too.
2. **Every new sound hook is wired** (`src/Dirtside/Play/PlaySound.cs`):
   - **Sower:** each rocket off the rack (Shot What 11) plays `sowerRipple`, and its rising howl `sowerHowl` flies with it until it bursts
     (Blast What 10 ends the nearest Sower rocket's howl). Beyond `hooks.sowerFarFrom` (300 m) the whole ripple is one far take
     `sowerFar`, once a ripple for each Sower (`sowerFarEvery` 5 s), with no launches or howls.
   - **Plough:** a scoop beginning (Plough What 0) keeps the `ploughWork` loop on the Plough for `ploughHold` s; it plays at
     `ploughLowDb` and rises to full over `ploughLift` s after the bite. Bite (What 1) plays `ploughBite`, dump (What 2) `ploughDump`;
     on a building or mending (dust only) both are 6 dB quieter.
   - **Heave:** a heave on the move (level From) plays the `heaveRumble` loop where it is, `heaveHold` s after its last sign. Fog gate
     twice: the war's `Hides` at the happening, and `WatchedAt` every tick while it rumbles. The waiting head and the hole breaking open
     keep Build 4's `heave` sound; a bug's clod as it climbs out plays nothing.
   - **Bugs growing a building:** a bug building with Built < 1, known, not a last-seen ghost, watched now and within `growWithin`
     swells `bugGrow` every `growEvery` s, each building on its own beat.
   - **Pump and belt stay silent** (W1 removed their sounds, hooks and takes).
3. **Silent until the owner's yes, fully wired:** the 8 new sounds and `built_theirs` stay on audio.json's `waiting` list, so they play
   nothing on build5. `art/b5-sound` (W1's new takes, at least 3 per group, on the listening board) empties that list and adds the
   groups: **the lead's merge of art/b5-sound alone makes them play.** Checked: it merges into this branch with no conflicts, and its
   bank has every new group (sower_ripple 4, the rest 3 each).
4. New numbers in `data/audio.json` "hooks": sowerFarFrom, sowerFarEvery, sowerSpeed, sowerMostSeconds, ploughs, ploughWithin,
   ploughHold, ploughLift, ploughLowDb, heaves, heaveWithin, heaveHold, growWithin, growEvery. I put them at the top of "hooks" so the art
   branch's one changed line doesn't clash.
5. CREDITS.md: no new sources used by this track. W1's Build 5 table (picks) is in. The new-takes table comes with art/b5-sound.

## Joint and outside lines
- `src/Dirtside/Audio/AudioData.cs`: 14 new HookData numbers and their reading. It's outside my file list but it's where hooks are read.
- No change to View.cs, Orders.cs, WarView.cs or PlayPart.cs. No sim changes, no saved state.

## Checks (`B5SoundFinalTests`, run once at the end with B5SoundTests: 7 passed; each seen failing once)
- Every new hook names a sound with takes, or waits silent (never a stand-in). Broken once by taking `sowerFar` off the waiting list:
  failed ("the sound table needs groups that are not in the bank: sower_far").
- The Sower near gives launch plus howl. Far off, a whole ripple gives exactly one far take and no launches. Broken once by flipping the
  distance test: failed.
- The Plough's work loop, bite and dump, and the moving heave's rumble are heard; a bug's clod is not. Broken once by dropping the
  heave call: failed.
- The solution builds: 0 errors, no warnings in the files I changed.

## Could not do
- Listen. The owner's ears decide on the board. v0.1 stays held until the new sounds are approved (EXEC5 Q1).

## Please try this in the game (after the lead merges art/b5-sound)
1. Fire a Sower close by: a launch for each rocket, with a howl that flies away and stops when it bursts.
2. Zoom out or fire from far away: one far ripple sound, not 16 launches.
3. Give a Plough a trench: a working engine sound that swells as the scoop lifts, a bite and a dump.
4. Watch the ground over a moving tunnel: a rumble that follows the heave. Look away (fog): it stops.
5. Watch a hive building grow: a slow wet swell every few seconds. Pumps and belts make no sound.

## Questions for the owner
1. Until you approve the new takes, the Sower makes no launch sound (the brief says silent, not stand-ins). Before this, build5 played the
   old rocket launch for it. Should it borrow that sound while it waits?
2. The far Sower sound starts at 300 m (`sowerFarFrom`). Is that the right distance?

## Review (wave 5 review pass)
Read the whole diff against build5 and the sim code that makes each happening. No defects found, nothing changed, no checks run.
- Sower: Shot What 11 / Blast What 10 match `BattleSim.Rockets.cs` (SalvoShot, SalvoRocket); far over near by distance; one far take a ripple per Sower; howls end on their own kind's burst only.
- Plough: What 0/1/2 and Other match `BattleSim.War.Plough.cs` (bite Other 1 = on the surface, dump Other 1 = no earth); the work loop follows the Plough's body. AD section 7's bucket knock is layered into the `plough_dump` takes on art/b5-sound (Freesound 171246), so no hook is missing.
- Heave: only the level-From heave (`HiveDig.cs:140`, emitted only where watched) rumbles; gated again every tick by `WatchedAt` (which honours show-all). Hole heaves keep Build 4's sound; clods silent.
- Bug growth: bug buildings with Built < 1 grow in `BattleSim.War.Build.cs:173`; the swell is gated by fog, known, not a ghost, distance.
- Pump and belt: no sound path left (`MachineSound` returns null; no pump/belt sounds in audio.json).
- Silent until the yes: all 8 new sounds and built_theirs are on `waiting`; `art/b5-sound` empties that list and merges into this branch with no conflicts (`git merge-tree` clean); its CREDITS.md lists every Freesound CC0 source its takes use.
- v0.1 stays held until the owner approves the new takes on the board.
