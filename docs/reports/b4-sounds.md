# b4-sounds: report

Track `track/b4-sounds`, worktree `E:/Dirtside-data/wt/b4-sounds`, cut from build4 after the wave 1 join (0ad0ae5). Items 3 and 4
(the sounds). Plan M steps 1-2, 7, 8, 10, 12; check-M; Z4 2.2 items 4-6, 3.10, section 5. Nothing was played aloud; the game was never run.

## Done
- **Downloads (approved D3, D5, D6, D7, all CC0)** into `E:/Dirtside-data/audio/dl_*`, unpacked to `raw_*` (Unity's installed 7z for the
  firearm .7z; nothing in them was run): Free Firearm Sound Library (194 MB), Kenney Sci-fi Sounds, Kenney Interface Sounds (both from
  their OpenGameArt pages; kenney.nl's own link refused a script), 80 CC0 creature SFX. Licences checked (Kenney License.txt; the other
  two pages say CC0). **D4 Freesound skipped**: it needs an account only the owner may make.
- **Real takes, 57 groups, 221 takes** (`tools/audio/make_takes.py`, picked with `tools/audio/scan.py` by length, level, brightness and
  hit count): rifles from 8 real rifles, the machine gun from real AK bursts pitched down, howitzer / mortar / tank gun / launcher from
  real gunshots pitched far down with a low boom and a rolling tail, blasts layered (crack + body + falling dirt, picked separately),
  bugs from the creature pack pitched down (chitter 12 takes, quiet deaths 7, a mass take, swarm beds that breathe, a link tone, glue,
  fuel), human deaths (kit rattle + thud), digging, thumps, heaves, engines and machines, fire, wind, far battle, clicks and order answers.
  Pitch and level vary on every play, a shuffle bag never repeats the last takes. Every synth fallback in the live table is gone.
- **Audition reels**: one WAV per group, every take half a second apart, in `E:/Dirtside-data/audio/reels` (never played).
- **Every audio.json group hooked** (`Play/PlaySound.cs` Hearing, `Play/PlayBugSound.cs`): shots by calibre and weapon (rifle, MG,
  launcher, rocket, mortar, howitzer, glue spray, flamer), blasts (glue splash, fuel burst), hits and torn parts ours or theirs, deaths
  (ours plain, theirs quiet; 12+ close together in a second = one mass take), built (ours clank, theirs soil), wrecked, fire loops for as
  long as they burn, horn, alarm, research, unloading and moulting, thrown bodies landing, thump, heave, tank rounds (Cannon),
  rocket_flight from ignition to its burst, shell_flight before shells and mortar bombs land (CopyShells, as DevDraw; no View.cs change),
  engines of the 8 nearest trucks / ploughs / tanks by speed, the 4 nearest diggers' shovels, furnaces / boilers / steam engines / pumps /
  electric mines / running belts (buildings, steam pieces, yard things, lanes), the distant battle bed, wind.
  Bugs: a 3 x 3 swarm-bed grid round the ears (one loop per cell, louder per doubling), chitter from the nearest only (stops for a moment
  when one dies nearby), link tone at the nearest towers, the Hive and Psybugs (fades when the link is lost).
  Interface: a click on every panel press, an order answer for every order the battle records; both play through a pause.
- Numbers in data: new `hooks` block in `data/audio.json` (counts, ranges, dig rhythm, swarm levels, rocket speed, far fighting).
- Menu line "The bugs have no sounds yet." replaced. `assets/CREDITS.md`: every new file with its source and licence. `tools/audio/README.md`.

## Files outside my list (smallest changes)
- `Audio/AudioData.cs`: reads the optional `hooks` block. `Audio/UiVoices.cs` (new), `Audio/Mixer.cs` (+3 lines), `Audio/LiveAudio.cs`
  (+7): interface sounds that are heard through a pause. `Audio/SoundTable.cs` Groups(): the bank must hold every live sound's own takes.
- `Play/Ui.cs`: one static counter `Ui.Clicks` (+1 in Touch). No joint file changed.

## Checks (`tests/Dirtside.Tests/SoundsTests.cs`, through tools/run.py; each seen failing once)
| Check | How it was broken |
|---|---|
| every audio.json group has its own takes (no fallback, none silent; frequent ones 5+ takes) | bug_chitter pointed at a missing group |
| 10,000 bug happenings and 10,000 bugs a tick: sends stay inside the pools, voices and loops inside the limits, 0 bytes after warm-up | a chitter per near bug (1961 sent in one tick) |
| a click is heard while the battle is paused | the interface render line removed |

The audio-engine's AudioTests also ran (my changes touch their files): its shipped-bank check caught two loops over -1 dBFS; fixed. 25/25 pass.
Solution builds, no new warnings.

## Not done
- No Freesound files (no account): bugs, glue, digging, trucks, machines, wind and alarms are made from the Kenney and creature packs, pitched
  and layered. Wind, siren and horn are the least "real": they come from Kenney's designed sci-fi noises.
- The film viewer's old snow sounds stay in the bank (the scene table uses them); the live game no longer plays them.
- Not heard yet in a game: everything above is checked only by code. Listening is the owner's.

## Please try this in the game
1. Esc > Sound: Effects and Music sliders; the line under them no longer says the bugs are silent.
2. Watch a firefight up close: rifles and MG never sound the same twice; hits on bugs crack, hits on men thud.
3. Fire the howitzers and mortars at a spot you watch: a rush comes in just before each lands; mortars "thoonk" differently from the big gun.
4. Zoom in on a bug swarm: a breathing bed under them, chitter from the nearest; kill some near you: the chitter stops for a moment.
5. Kill many bugs at once (artillery on a crowd): one wet mass sound, not a pile-up.
6. Click buttons and give orders, also while paused: a click and a short radio-like answer.
7. Drive a truck and the Plough near the camera: engines rise with speed. Let men dig a trench: shovels.
8. Fire smoke shells, and let the bugs throw gas near you: a muffled pop and hiss for smoke, a low slow hiss for gas.
9. Burn something with the flamer: a fire roar for as long as it burns. Fight far away: a low rumble of distant battle.
10. Listen to the reels in `E:/Dirtside-data/audio/reels` and name any group that sounds wrong; a take is one line to change.

## Questions for the owner
- Freesound needs a free account only you can make. With it, wind, sirens, trucks and real dirt/bug recordings can replace the
  Kenney-made ones (about 50 files, ~150 MB, CC0 only). Want that?
- Order answer: read as one short click-and-radio blip per order (at most one per 0.12 s), not a voice. A voice line would be a `[LINE SLOT]`.
- `assets/audio` grew from 24 MB to 66 MB (loops of 6-20 s). Fine for the friend download?

## Review (wave 2 reviewer, 2026-12-05)
Read the whole diff. Fixed:
- **Smoke shells and the bugs' gas were silent** (Smoke and Gas happenings had no hook; the owner asked for every event heard). New groups
  `smoke_burst` (a real shotgun pop pitched far down and muffled, with a hiss) and `bug_gas` (a low slow hiss over a pitched-down breath),
  4 and 3 takes, credited; hooked in Hearing. New check `Smoke_shells_and_the_bugs_gas_are_heard`, seen failing once (gas hook removed).
- **steam_engine's two takes were the same file** (byte for byte): take 1 now uses another thruster recording, a semitone lower.
  Rerunning make_takes.py changed nothing else (same seed), so every other take is as before.
- **Hits on bugs our side can't see played the human thud**: the picture leaves unseen bugs out, ours are always in it, so a struck body
  not found is now taken as a bug.
- Three mixing numbers moved from code to `hooks` in data/audio.json: `swarmDbMost` 24, `engineIdleDb` -5, `distantFade` 4.
Checked and fine: no per-tick allocation in the hooks (fixed arrays, LoopSet slots), no old/new switch, no joint file touched, UI voices
locked with the mixer, kind names match bodies.json and war.json. Sounds and audio checks: 26/26 pass.
Left as is: the rocket loop follows a straight line at hooks.rocketSpeed until the rocket's blast (the real rocket path comes from the
blast-rules track); a shell whose whole flight is shorter than shell_flight.before gets no incoming sound.
