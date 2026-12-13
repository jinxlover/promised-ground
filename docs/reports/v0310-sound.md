# v0.3.10 sound, step 1: the mixer repairs

Repairs 1 to 10 of the sound plan. Branch `upstairs/v0310-sound`. No sound file was changed, added or removed. Nobody has heard it: everything below was measured from wavs written by `--audio-mix` and by a small program outside the repo that feeds a made-up battle to the game's own mixer. No window, nothing played.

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
- A group of five takes or fewer now always plays in the same order, because only one take is left to pick. More takes cure it.

Build: Release, 0 errors, 18 warnings, as on main. No save or online change. Not started in the game.
Measuring tools: `E:/Dirtside-data/v0310-sound` (`film.sh`, `probe/`, `measure.py`, film wavs in `before` and `after`).
