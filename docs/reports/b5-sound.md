# b5-sound (Build 5, wave 1): report

Branches: `track/b5-sound` (worktree E:/Dirtside-data/wt/b5-sound): the owner's voted picks, pump and belt silent; goes into build5
like any track. `art/b5-sound` (worktree E:/Dirtside-data/wt/b5-sound-art): the new takes, NOT approved; it is built on top of
track/b5-sound (fast-forwarded before the first art commit), so merging it after the track merges is clean. The lead merges it only
after the owner's yes.

## Done
1. **The owner's votes applied** (AE item 18): `tools/audio/apply_votes.py`. Every voted row whose takes changed now plays its own
   group `<row>_pick` = the kept game takes + the kept Freesound files (cut at their loudest separate events, faded, one-shots
   -1 dBFS peak; loops -18 dBFS RMS, crossfaded into loops). 28 rows changed; bug_swarm, hit_bug, link_tone, tank_cannon unchanged
   (every take kept). The takes he heard are read from git (build5 3edc932), so the script run twice gives the same files (checked:
   same wav hashes, same bank.json). Old groups of voted rows that nothing names any more are deleted (18 groups); groups named only
   in code (the scene's `_auto` shots and the like) are never touched.
   - Small one-shot pools are filled up to their old size (at most 6) with tape-speed copies (+-0.75..3 semitones) of the kept
     takes, so the frequent sounds still vary (hit_body kept only 1 take: 6 now, all from it; glue_spray, glue_splash likewise 5).
   - CREDITS.md: a Build 5 table of every pick file and the Freesound files used (all CC0, with links); rows of deleted files removed.
2. **Pump and belt play nothing**: their sounds are gone from data/audio.json, their hooks from Play/PlaySound.cs (the belt-lane
   code removed), their takes from the bank. The electric mine played the pump's hum, so it is silent too (question 2).
3. **New sounds, made by us** (art branch; `tools/audio/make_new_takes.py`, only the CC0 recordings he kept, no synthetic tones):
   bug_grow 3 (slow wet swell: viscous fall + gob splash slowed 20/30/40 %, bone and shell crunches, a soft wet settle),
   sower_ripple 4 (cannon-shot thump, fire whooshes, gas hiss), sower_howl 3 loops (steam escape lowered, mortar whistle, fire,
   wavering), sower_far 3 (16 rockets in 4 s, heard far), plough_work 3 loops (excavator, bulldozer, tracked machine),
   plough_bite 3 (shovel an octave down, stones, low clank), plough_dump 3 (dull heavy thump, earth, stones, bucket knock),
   heave_rumble 3 loops (far explosions' tails at half speed, earth cracking, roots snapping, wet earth shifting).
   SoundCraft (Desktop/AI STUFF/Tools, ArtCraft) was checked first; ffmpeg + numpy (as make_takes.py) did all of it.
4. **Silent until the yes**: data/audio.json has a `waiting` list (built_theirs, bugGrow, sowerRipple, sowerHowl, sowerFar,
   ploughWork, ploughBite, ploughDump, heaveRumble). A waiting sound may lack its bank group and then plays nothing; every other
   sound must have takes (SoundTable.Groups, AudioData.Waiting). The contracts' -80 dB placeholders are replaced by real first
   levels. On art/b5-sound the list is empty. After the owner votes the new rows, `apply_votes.py` deletes the "no" takes (file
   names kept, so it is repeatable) and puts a group with none left back on the waiting list (dry-run checked, then reverted).
5. **Listening board, round 2**: `E:/Dirtside-data/build5-prep/soundboard/make_board.py` (no arguments) renders the 25 new takes to
   `previews/<row>__new_N.mp3` (loops played twice so the joint is heard) and writes board.json: the 8 new rows on top (card ids
   `new_N`), the 35 voted round-1 rows carried over unchanged. Round 1's files kept as board_round1.json and make_board_round1.py.
   I did not publish; the lead republishes artifact a8329aab-f267-436b-9449-d332c968985f.

## Files
Track: tools/audio/apply_votes.py, tools/audio/README.md, assets/audio/* (bank.json, 105 *_pick wavs, old groups deleted),
data/audio.json, assets/CREDITS.md, src/Dirtside/Play/PlaySound.cs, src/Dirtside/Audio/AudioData.cs and SoundTable.cs (the waiting
list; outside the brief's file list, needed so silence is not a broken bank), tests/Dirtside.Tests/B5SoundTests.cs (new),
SoundsTests.cs (its "no silent sound" line now allows exactly the waiting ones). View.cs not touched.
Art: tools/audio/make_new_takes.py, assets/audio/{bug_grow,sower_*,plough_work,plough_bite,plough_dump,heave_rumble}__N.wav,
bank.json, data/audio.json (waiting emptied), CREDITS.md (new-takes table).

## Checks (run once at the end; each seen failing once)
- B5SoundTests: bank.json and audio.json load and every non-waiting sound points at files that exist (broken once: a pick wav moved
  away, all three failed, "bank.json names files that are not there: dig_pick__3.wav"); pump and belt play nothing and the live
  sounds start without them (broken once: a "pump" sound put back, failed); the waiting sounds are exactly the silent ones.
- With SoundsTests and AudioTests: 29 passed on track/b5-sound; B5SoundTests + SoundsTests: 7 passed on art/b5-sound.
- Solution builds; no warnings in the files I touched.

## Could not do
- Listen. Agents can't: picks and new takes were judged by length, loudness envelope and brightness only. The owner's ears decide.
- Hooks for the new sounds (Sower ripple and howl, Plough work, bite, dump, heave, bug growth): wave 5's sound-final wires them.

## Readings and questions for the owner
1. On the board, the 4th "Now" card of the howitzer, Ox gun and big-shell rows was the far-away take (now_3), not a 4th take
   (the plan AE read it as take 4). So for the big shell blast you kept the far version and the two distant-explosion recordings and
   rejected all three close takes: close up it now plays the two distant-explosion recordings (6 cuts); far off it plays its far
   takes as before. Is a close 155 mm burst meant to sound that distant?
2. The electric mine used the pump's hum, so it is now silent too. Keep it silent, or give it another kept sound?
3. Where you kept every take a row showed, its unshown takes stay (e.g. hit_bug has 6, you heard 3). Where you rejected some, only
   the ones you kept stay.
4. Rows with few kept takes are filled with slightly faster or slower copies of them so repeats don't sound identical.

## Please try (the owner)
1. Open the listening board (the lead republishes it) and judge the 8 new rows at the top; at least one "Keep" per row you like.
2. In a game: fire, blasts, bug deaths, digging, the alarm, trucks and the Ox: each should be one of the sounds you kept.
3. Build a pump, an electric mine and a belt: they make no sound.

## Review (adversarial pass)
Read the whole diff (track and art), the votes, the board, apply_votes.py, make_new_takes.py, make_board.py and the C# changes.
- **Fixed: rejected takes still shipped.** apply_votes.py kept any old group whose name was quoted anywhere in the code, and every
  voted row's old group has its sound's name (`S("bug_death")`), so 12 old groups (55 wavs: bug_chitter, bug_death, bug_death_mass,
  bug_gas, glue_spray, glue_splash, smoke_burst, body_thud, horn, tank_engine, steam_engine, dig) stayed in the bank and were loaded
  into memory, though nothing played them. Now only group names that audio.json uses as values, or that code asks the bank for
  (`_bank.Has("...")`), count. Re-run: every pick wav identical (same hashes), audio.json unchanged, the 55 files and their CREDITS
  rows gone. New check `Old_groups_of_voted_rows_are_gone_from_the_bank` (seen failing on the old bank).
- Fixed: a non-text entry in audio.json `waiting` threw a bare .NET error; it now gives the file's own "waiting" message.
- Checked, fine: every voted row maps to the right cards (far cards by file name); pump, belt and their hooks are gone; new rows wait
  and are silent on build5; the art branch's 25 takes exist, are mono 48 kHz, loops are steady, nothing is silent; the board's new
  cards are `new_N` = `<group>__N.wav`, as apply_votes.py expects, and make_board.py run twice gives the same rows.
- Checks: B5SoundTests + SoundsTests + AudioTests, 30 passed (once, at the end).
- Question for the owner (added): the "bugs growing" takes use 315931 (viscous fall), as your note asked, though on the board you
  turned it down for both glue rows. If you'd rather it not be in there, say so on the board.
