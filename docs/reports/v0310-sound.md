# v0.3.10 sound

Step 1, the mixer repairs, comes first. **Steps 2 to 4, the 88 new sounds, are further down.**

## Step 1: the mixer repairs

Repairs 1 to 10 of the sound plan. Branch `upstairs/v0310-sound`. No sound file was changed, added or removed in this step. Nobody has heard it: everything below was measured from wavs written by `--audio-mix` and by a small program outside the repo that feeds a made-up battle to the game's own mixer. No window, nothing played.

## What was wrong and what was done
| | Was | Now |
|---|---|---|
| 1 | Every sound turned into its far version between 35 and 140 m | Each sound has its own `nearEnd` and `farFull`. Big shells and big guns 120 to 500 m, aircraft 80 to 450 m, the rest as before |
| 2 | Far versions, already dull, were dulled again by distance | The distance filter works on the near version only. Far versions play 3 dB lower to make up for it |
| 3 | Left and right ignored height, so a craft overhead jumped across | Worked out through the air. Overhead is the middle |
| 4 | One-shots stayed where they began; loops moved in steps 20 times a second | `Ride` sends a one-shot along with a craft. Moving sounds glide, and are heard from where they were when the sound left them |
| 5 | No change of pitch as things pass | Live loops rise coming and fall going, 0.7 to 1.5. Engines and rockets use it now. Never on recorded passes |
| 6 | No such thing as a pass | A sound marked `"pass": true` starts early, so its loudest moment meets the craft's nearest point as heard. Turned away or hit: gone in 0.3 s. None at 4x speed or faster |
| 7 | One limiter at -7.5 dB for everything | Bursts, guns and aircraft, and the rest each have their own with a soft start. The last one is at -2 dB |
| 8 | Blasts took 6 dB off small sounds, engines not among them | A blast or a pass within 150 m takes 4 dB off small guns, bugs, engines, dirt and steps. A sound marked `"stepBack": true` (the radio call) takes 3 dB off everything but bursts for 1.5 s |
| 9 | Only the last two takes were avoided. Loops all began at their first sample | The last four are avoided. Each craft keeps its own take, starting point and small change of pitch |
| 10 | Four bytes a sample | Two, and far files may be 24 kHz |

Also: a rocket's burn now starts and stops when its sound gets to you, not before its launch is heard. The mixer's clock no longer loses precision in wars of many hours.

## Before and after
| | Before | After |
|---|---|---|
| Sounds in memory | 170 MB | 85 MB |
| One huge burst pulls the guns down by | 19 dB, back after 0.8 s | 0.1 dB |
| Craft overhead: biggest jump from ear to ear in 5 ms (2 = from one ear to the other) | 0.62 | 0.02 |
| 1000 Hz tone on a craft at 120 m/s | 1000 coming, 1000 going | 1500 coming, 742 going |
| Four craft with one engine recording, over one (6 = four engines, 12 = one hum) | 12.0 dB | 6.9 dB |
| Others between two plays of one take (5 or more takes) | 2 | 4 |
| A pass, nearest point heard at 10.17 s | none | loudest at 10.16 s |
| Memory made while a battle plays | not measured | 0 bytes in 50 s |

Loudness (LUFS, higher is louder), five minutes of made-up battle at each view width; "heavy" has four times as much going on. "Room" is how far the peaks stand over the average, "clear" the share above 2,000 Hz (dB).

| View | Loudness | Room | Clear |
|---|---|---|---|
| 40 m | -19.3 to -20.4 | 13.0 to 17.2 | -13.5 to -12.1 |
| 70 m | -20.2 to -21.3 | 13.9 to 17.5 | -13.4 to -12.2 |
| 150 m | -23.7 to -24.3 | 17.1 to 18.7 | -13.7 to -12.4 |
| 300 m | -28.8 to -28.9 | 20.6 to 20.3 | -13.6 to -10.4 |
| 600 m | -32.9 to -33.6 | 19.0 to 17.8 | -10.8 to -7.7 |
| 40 m heavy | -17.2 to -17.4 | 10.6 to 14.1 | -14.0 to -12.4 |
| 300 m heavy | -24.2 to -24.3 | 16.7 to 16.0 | -18.6 to -13.2 |

The film scene (`--audio-mix`, 12 to 600 m wide) is 0.2 to 1.8 dB quieter at every width. Nothing is louder on average. Single peaks can be: up to 3 dB higher in a close fight, which is the point of 7. Work for the processor is about the same; other jobs on the PC made it too uneven to say more.

To keep the average down, `master` went from 5 to 4.8, and the sounds that now keep their near version longer (155 mm burst, howitzer, tank gun) came down 1.5 dB.

## For the next steps
- **Aircraft sounds:** use `"cat": "aircraft"`. Distances, limiter and the half-semitone limit come with it. Loops: give `LoopSet.Want` the velocity and the tick's time. Passes and wrecks: `ISoundOut.Ride`, then `MoveLoop` each tick and `StopLoop` when it turns or is hit. Send a pass well before the craft is nearest, at least as early as its peak is into the recording.
- Nothing in the game uses `pass`, `stepBack` or `Ride` yet. They wait for their sounds.
- **Left out of this step:** long sounds as Ogg (11) and the "Aircraft" volume slider, which come with the sounds.
- **Still weak:** the files. A shell in front of you now plays its near version, so the dull ones among those are heard more. In a very heavy fight seen from close up, the limiters for bursts and guns still hold back more than 3 dB about half the time.
- A group of five takes or fewer played in one fixed order, because only one take was left to pick. Cured after the review: two are always left (`ShuffleBag`). Groups of six and more keep the plan's four.

Build: Release, 0 errors, 18 warnings, as on main. No save or online change. Not started in the game.
Measuring tools: `E:/Dirtside-data/v0310-sound` (`film.sh`, `probe/`, `measure.py`, film wavs in `before` and `after`).

# Steps 2 to 4: the 88 new sounds
**All 88 sounds and all 307 takes are made, checked and in the bank: 49.4 MB, 32 minutes.** 273 takes are real recordings, 34 come from the sound model. Nobody has heard one of them. The game was not started, nothing was played. Each one is silent until the aircraft work asks for it.

| Family | Sounds | Takes | Recorded | Model | MB |
|---|---|---|---|---|---|
| Sparrow | 11 | 34 | 34 | 0 | 3.7 |
| Its loads | 23 | 92 | 90 | 2 | 17.4 |
| Billygoat | 10 | 29 | 23 | 6 | 3.6 |
| Lifter Mach 1, ropes, cargo | 12 | 43 | 35 | 8 | 5.8 |
| Strip and hangars | 6 | 17 | 17 | 0 | 3.5 |
| Rocket bug and its missile | 10 | 32 | 18 | 14 | 6.3 |
| Hits, falls, crashes, wrecks | 10 | 38 | 34 | 4 | 7.3 |
| Radio | 6 | 22 | 22 | 0 | 1.8 |

**From the model** (Stable Audio 3 Medium, 232 tries): the start and near fans of the Billygoat and the Lifter; the fans falling; the bug idle and rearing up; its missile flying and burning out; 2 of 5 rope slides, 2 of 3 rockets in flight. Most began from a real recording. The plan wanted the model for `rope_out` and `aabug_grow` too, but there real ones passed.

Sources: 1,537 film-studio recordings fetched from archive.org (CC0, each checked against its md5) and 46 Freesound previews (each page read: CC0 1.0). Titles that name a film, a series or a studio were never fetched. 33 takes have one added layer, at least 8 dB under the recording, only where the plan's table names it. The small-bomb takes lay 24 recorded bursts one after another, as the plan asks.

## The checks
- **Each was first given a file it must refuse:** clipped, late, hissing, muddy, our own 4-second engine loop, a loop that repeats, a loop that jumps, a whine, the five copies of one thud, a lorry called a jet. All 17 checks in use refused theirs and let a good one by.
- **The two judges can't tell the owner's yes from his no** (197 votes: 0.49 to 0.63; 0.5 is a coin toss, the plan asks 0.65). So they only refuse, and never rank by taste.
- **Thrown out:** Audiobox's mark. It gave a muffled or hissing burst the same mark as the clean one. CLAP has no say over a kind of sound where it fails on real recordings more than four times in ten: steam, ratchets, tools, the missile.
- **828 candidates were cut, 307 refused:** heard as something else or nearer to another kind of recording (most), a bad loop (about 40), hiss (about 30), clipped or cut off (about 20), copies. Found that way: a "constant jet noise" tape that is a 4.4-second loop, and several tapes that are one recording under two numbers.
- **Copies, done again after the review.** The first check looked at the first seconds only, and only when the judge already found two sounds alike. It let more than 40 pairs by, and the line here that said "no fault" was wrong. Now every take is cut into half-second pieces and each is slid over the whole of every other sound in the bank, at 13 tape speeds for the short ones; and no two takes may hold the same seconds of one tape. It was first made to refuse five known copies, the two dives among them.
- **Last look:** all 307 stored files measured again as the game reads them, and against the whole bank: no fault.

## In a fight
Ten scenes through the game's own mixer, with and without the new sounds, written to wavs (`E:/Dirtside-data/v0310-sound/air`).
- At the first levels the guns-and-aircraft limiter held back up to 15 dB. The levels were brought down until it let go.
- **Passes now stand 8 to 14 dB over the battle** where the ear is keenest (500 to 4,000 Hz); the plan asks 6.
- **Over the plan's limit still:** four Sparrows passing inside two seconds (6.3 dB, over 3 dB for a fifth of the time; on the real strip they go 8 s apart), and the strip seen from close up (6.9 dB for a moment).
- **The Lifter's pass does not reach the 6 dB:** 5.4 at most over a whole fight. It is mostly low. It will be felt more than heard.

## Loading
Sounds of 6 s and longer (114 files) are Ogg, unpacked once on spare threads: the bank reads in 3.3 s and the last long one is ready 2.6 s later, measured on a busy PC. Until then a long sound is silence of the right length. The bank now takes 250 MB of memory (85 before). Nothing is made per sound or per tick.
A looped Ogg carries a tenth of a second of its other end at each side, because Ogg spoils a file's two ends; `SoundBank` trims it and blends the join.

## Weakest, for the owner's ears first
- `sparrow_hurt` is a car and a lorry misfiring, and all four `sparrow_fall` are propeller planes diving, as the plan named. Nobody recorded a jet coughing or falling.
- `aabug_idle`, first take: more a crackle than a breath.
- `aamissile_near` and `_far`: the insect's buzz is clear, the rocket in it is thin.
- `fire_bomb_near`: the napalm recording the plan named first was refused; the takes are lighter: three torches or fire bottles, one flame thrower, one gas jet. All recorded now.
- `clinker_drop`, `lifter_touch`: scrap metal and a man falling on a car bonnet standing in for clinker and skids.
- `rope_out`: a parachute's snap and a whip, not a rope.
- `aabug_grow` is now three stretches of one rubber plunger, and one `aabug_death` is the same plunger.
- `sparrow_fall`, last take: cut from two biplanes in a dogfight.

## For the wiring
75 rows at the end of `"sounds"` in `data/audio.json`. Near and far sit in one row: `sparrow_engine`, `billygoat_engine`, `lifter_engine`, `cannon_air`, `chin_gun`, `bomb_burst`, `bomblets`, `fire_bomb`, `rocket_burst`, `big_bomb`, `aa_burst`, `craft_crash`, `aamissile_fly`. Every other row has its sound's own name from the plan.
- Passes (`Mixer.Ride`): `sparrow_pass_low`, `sparrow_pass_high`, `billygoat_pass`, `lifter_pass`, `aamissile_pass`. At most two of each at once.
- `sparrow_fall` and `fans_fall` end hard: start the crash where they stop. Send them, `sparrow_takeoff` and `sparrow_climb` with `Ride` as well.
- `radio_open` and `radio_urgent` make the battle step back. `radio_bed` goes under a request once.
- `aamissile_fly` is meant to climb in pitch as it closes: the caller does that.
- **Left for the wiring:** the player's "Aircraft" volume slider, which would do nothing yet.
- Levels: change `loud` in `tools/audio/place.py`, then `place.py rows`.

## Fixed after the review
- **32 takes cut afresh** in 22 sounds, because they were the same recording as another take or as an older sound of ours. The review named 6 pairs; the new check found more: `fire_bomb_near`, `earth_rain`, `rocket_burst_near`, `cannon_air_far`, `chin_gun_near` and `_far`, `billygoat_idle`, `lifter_ramp`, `bomb_fall`, `big_bomb_thud`, `aamissile_pass`, `bomblets_far`. Still 88 sounds and 307 takes.
- **The smoke load's sound is now `smoke_load_pop`.** Its old name, `smoke_pop`, was already an older sound of ours, which it had overwritten. That file and its row are back as they were. The plan (16, 5) still says `smoke_pop`: the wiring must ask for `smoke_load_pop`.
- `cooldown` now works for interface sounds: `radio_open` and `radio_urgent` asked for again within 2 s play nothing and don't push the battle down again. `max` did nothing on the six radio rows and is gone from them.
- `aa_burst_far` no longer ends in 1.2 s of silence.

## Before release
- The pull request has to quote the owner's words of 12 December ("Go find a better sound pipeline and make the sounds and put them in without me checking"): the reviewer on GitHub is told "no new sounds" (`.github/scripts/claude_review.py`, line 27).
- The itch.io page has to say the game holds AI-made sounds.
- The downloads (10.6 GB, `E:/Dirtside-data/v0310-sound/ia`) can go after release; `fetch.py` gets them again.
- `tools/release_needs.txt` names all 307 files. Player credits: `data/credits.txt`. Every take's source: `assets/CREDITS.md` and `assets/audio/sources_v0310.json`.

Build: Release, 0 errors, 18 warnings, as on main. No save or online change.
