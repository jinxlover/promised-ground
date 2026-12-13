# 16. A better way to make sounds, and every sound v0.3.10 needs

12 December 2026. Planning only: nothing in the repo was changed, no game run, no money spent, no sign-in, nothing installed, nothing played aloud.
What was done: our sound code was read; our 491 sound files, your 200 votes and 41 trial recordings were measured. The trial recordings (CC0, 137 MB) are in `E:/Dirtside-data/downloads/audio-probe-v0310`.
**Every number here is a first number and belongs in `data/`.**
**(critic)** Checked the same evening against the owner's answers, plan 20, our code and the licences themselves. Changes are marked "(critic)" and listed at the end.

> **Answered, 12 December 2026. Yes to both:** the sound model with its licence, and the two judge models. *"Go find a better sound pipeline and make the sounds and put them in without me checking."* So nothing here waits for a yes any more, and no board is made. The Freesound sign-in below was only a help; without it, the film-studio recordings and the free previews are used.

---

## 1. For the owner

**Recommendation: real film-studio recordings first, a sound model on this PC for what nobody ever recorded, and a repaired mixer under both.** It costs $0.

Your own votes point there. On the listening board of 5 December you kept **42 of 83 plain recordings (51%)** but only **23 of 92 of the takes we had cut, stacked or made (25%)**. For truck engines, tank engines and the 155 mm blast you kept **all 8** real recordings and 1 of our 8. On the v0.3.1 board you turned down all 14 of ours.

| I need your yes for | What it is | Size | Cost |
|---|---|---|---|
| **1. The sound model** | Stable Audio 3 Medium and its text reader, from Comfy-Org on Hugging Face. No sign-in. Runs in the ComfyUI already on this PC. A yes also accepts its licence, in your name: free under $1 million a year, and the sounds are ours as far as the law allows. If the game is ever meant to earn money, you fill in their free registration form first. (critic) You also promise never to use the model or its sounds to train a rival one. (critic) Nothing of theirs goes into the game or our GitHub, only the finished sounds, so by their text no "Powered by" badge is needed | 9.22 GB + 1.19 GB = **10.41 GB** | $0 |
| **2. Two sound judges** | CLAP from LAION ("does this sound like a jet?") and Audiobox Aesthetics from Meta ("is this a clean recording?"), both from Hugging Face, plus Meta's small Python package and one helper, in a folder of their own (critic: installed without its other helpers, which ComfyUI already has; else it would fetch several GB more) | 0.78 GB + 0.42 GB + a few MB = **about 1.2 GB** | $0 |

**(critic) Not a yes, but it helps:** 25 of the newer recordings are on Freesound, whose full-quality files need **you signed in** there, as on 5 December. Without it agents use the free previews of the same recordings (squeezed, good enough for radio clicks) or the film-studio ones. No sound is lost.

**Nothing needs paying for. Total: $0.** Without a yes to 1, 75 of the 88 sounds can still be made from real recordings, and the other 13 from real recordings that fit less well. Without a yes to 2, agents have only plain measurements, and section 4 shows those can't tell what you like.

**Needs no yes:** the film-studio recordings (CC0, already allowed), and all the mixer repairs.

**What no one can promise:** that you will like them. Agents can't hear. The checks can keep out broken, muddy, hissing, repeating or wrong sounds. They can't judge taste, and section 4 says how weak they are at it.

**One thing to know:** if model-made sounds go in, the itch.io page must say the game contains AI-made material, in the AI Disclosure part of its edit page. Their rules ask for that.

---

## 2. Why ours sound bad

Read from the code and measured from the files. Half of it is the mixer, so better files alone would not fix it.

1. **You mostly hear the dull copies.** The mixer swaps each near sound for its far version between 35 and 140 m from the ears (`Spatial.cs`, `NearEnd`, `FarFull`). The ears sit a quarter of the way up to the camera. With a view 300 m wide they are about 133 m from the ground, so you hear about 99% far version. The far versions are the weakest files we have: the far howitzer is an old rifle plus a toy sci-fi boom, and the far grenade is built from **creature eating and spitting noises**. All are already dulled, and the mixer's distance filter then **dulls them a second time**.
2. **Too few real takes.** 48 of 137 groups have one or two takes. Others are padded with the same cut at another tape speed: all five `body_thud_pick` takes are **one** recording, the four `shell_flight_pick` takes are one recording, and two of the three "many bugs die" takes are that same body thud. Seven takes are exact copies of files in other groups. Only the last two takes are avoided, so the same one can be back after two others.
3. **The wrong recording for the job.** The big shell's near burst is cut from recordings titled "distant explosions". You kept them on the board, where you heard them alone. In the game they stand in for a hit in front of you: one has **next to nothing above 800 Hz**, where a real studio explosion reaches 6,000 to 9,000. On laptop or phone speakers it nearly vanishes.
4. **Short loops.** Engines are 4 to 6 seconds round. The ear learns a 4-second loop at once.
5. **Stacked layers that never happened together.** A gunshot from one field, a toy "sci-fi" thruster and made-up noise, each with its own space round it. The rocket launch is a shotgun plus a sci-fi thruster.
6. **Levelled by peak.** Build 4 and 5 takes were set so their highest spike matched, which says little about how loud they sound. Only the v0.1.2 forge matched by loudness.
7. **One limiter for everything.** Levels are pushed up (+5 dB overall, +6 for guns, +5 for vehicles) into one limiter at -7.5 dB that takes a quarter of a second to recover. Every big burst can pull the whole battle down with it. How often it does was not measured: that needs a run.
8. **Everything is a flat point.** All files are mono, with no pitch change as things pass (only an engine's own speed changes it), and one-shots stay where they began. For a gun that is fine. For an aircraft it is fatal.

**A fault aircraft would show at once:** left and right are worked out from the ground direction only (`Spatial.Pan` drops height). A craft passing overhead would jump from one ear to the other in an instant.

---

## 3. Where good sounds can come from

### 3.1 The find: a Hollywood sound library, public domain, no sign-in
The **USC film school's effects collection** is on archive.org: the Gold, Red and Sunset Editorial (SSE) libraries. Every item used below is marked CC0 1.0, "digitized tapes provided by Craig Smith of USC", uploaded by the Internet Archive's own Jason Scott. (critic: all 180 items of the collection were checked; every one carries the CC0 mark.) 180 items, plain WAV files (the 22 tried are 24-bit, 48 kHz). They hold:
- 69 jet recordings up to four minutes long: fast low passes, constant engine noise, idles, starts, take-offs, landings.
- 22 helicopter recordings: hover, idle, lift-off, passes, landing.
- Fighter dives, passes and dying engines; bomb whistles; nearly 90 files of explosions, napalm among them; artillery and heavy machine guns; crashes; steam and air blasts.

Measured, they beat our files where it counts. The jets, the fighters and two of the three helicopters reach 18,000 to 22,000 Hz (one hover stops at 7,600), passes stand 29 to 41 dB over the quiet before them, and none of the 22 tried is clipped. Their weak side: old tape, mono, some hiss, and explosions that stop at 6,000 to 9,000 Hz. A close crack from a newer CC0 recording goes on top.

**(critic) How safe is that mark?** Good, not perfect. The tapes were made by Hollywood studios from the 1930s to the 1980s and given to USC; the mark was put on by those who saved them, not by the studios. Craig Smith also gives the same files out himself on Freesound as CC0 (479924 is his R12-27). Whether anybody disputes it was not looked into. So: keep a list of which file came from which tape, so any one can be swapped out if somebody ever objects. Whistles, voices and music from a film are never used.

**Second source: Freesound, CC0 only**, where newer stereo recordings live: an idling F-22 (187734), an afterburner (162242), a three-shot autocannon burst (854186), a ship's fast gun (163119), a rocket launch (854476), wasps and cicada wings filmed close (435589, 872856). (critic) **Every one of the 25 Freesound numbers in this file was opened: all 25 say CC0 1.0 on their own page.** Full-quality files need your signed-in Freesound page, as on 5 December. The previews need nothing but are squeezed.

**Leave out:** "The Designer's Choice" collection, also on archive.org and also marked CC0. Some of its titles suggest sounds taken from old films and cartoons, so its mark can't be trusted.

### 3.2 Everything compared
"Public repo" means: may the plain sound file sit in our public GitHub, where anyone can take it?

| Source | Public repo? | Verdict |
|---|---|---|
| **USC Gold, Red, SSE** (archive.org) | **Yes**, CC0 | **First choice** |
| **Freesound, CC0 filter** | **Yes** | **Second.** Check each file's own page |
| NASA, US military film | Yes, when the page says public domain | Reserve. On Wikimedia Commons without sign-in (for example "F-35A first GAU-22-A use", "FIM-92 Stinger firing"). Check for music and other people's film; never suggest the military approves of us |
| Kenney, OpenGameArt | Kenney CC0; OpenGameArt file by file | Clicks at most. These are toy sounds |
| Sonniss GDC bundles | **No.** Files may not be supplied "as sound effects to any other person" | Out, and no AI use either |
| Storyblocks | **No.** Original files may not be passed on | Out |
| BBC Sound Effects | **No.** Personal, study and research use only, by every report; their licence page would not open | Out |
| **Stable Audio 3 Medium**, on this PC | **Yes.** "As between You and Stability AI, You own any outputs". Banned: training a rival base model with it. (critic) Purely machine-made sounds may have no copyright at all, so others could copy them from our GitHub. That is true of CC0 ones too | **Best model to run here** |
| Stable Audio 3 Small SFX, on this PC | Yes, same licence | 2.27 GB. Weaker on every test in the maker's paper |
| **MOSS-SoundEffect v2.0**, on this PC | **Yes**, Apache 2.0 | **Reserve model.** 11.2 GB, 48 kHz, 30 s. Needs its own Python set-up. No scores published on its page, memory need not stated |
| Stable Audio Open 1.0 | Yes, same licence | Older and weaker in the same tests |
| TangoFlux | No: research use only | Out |
| Sony Woosh | No: non-commercial only, outputs included | Out |
| MMAudio, AudioLDM2 | No: non-commercial | Out |
| HunyuanVideo-Foley | Its own licence, made for film clips | Not worth it |
| ElevenLabs effects v3 | **Not safely.** Only "in respect of Output combined with other material"; not as separate files or in a library | Out while the repo is public. Fine on quality |
| Sonilo, Mirelo (through fal) | Page says commercial use is fine, says nothing on passing files on | Out until in writing |

**How the models scored** (the makers' own paper, on BBC recordings; 1 to 5 from listeners): Stable Audio 3 Medium 3.65 for quality and 3.95 for matching the words; Woosh 3.45 and 3.80; Stable Audio Open 2.95 and 3.30; TangoFlux 2.35 and 3.25. It is the maker's test, so read it as "best available", not proof. Medium needs 5.5 GB of card memory for 30 seconds; this card has 12.

**What paid would cost, if ever wanted** (fal's prices today; 60 sounds with 4 takes of 5 seconds = 240 clips; "pick" = make four of each, keep one):

| Service | 240 clips | With pick | All 300 takes of section 6, with pick |
|---|---|---|---|
| ElevenLabs effects v3, $0.002 a second | $2.40 | $9.60 | $16.21 |
| Sonilo v1.1, $0.0018 a second | $2.16 | $8.64 | $14.59 |
| Mirelo 2.0, $0.01 a second | $12.00 | $48.00 | $81.05 |
| Stable Audio 3 Small SFX, $0.0206 a clip | $4.94 | $19.78 | $24.72 |
| Stable Audio 2.5, $0.20 a clip | $48.00 | $192.00 | $240.00 |

Money is not the obstacle; the licences are.

### 3.3 How studios do an aircraft
- **One big war game's team** recorded real jets at an air show from quiet roads, and avoided chopped-up synthetic engines because they sounded unnatural. They make slow game jets *sound* fast.
- **Their earlier helicopter** is separate near and far engine loops, near and far rotor loops and a high turbine layer that fades first, crossfaded by distance, with a wind layer close up. **Passes are whole recordings, started so their middle lands on the moment of closest approach,** and cancelled if the craft turns away.
- **Pitch:** the live loop gets its pitch change from the mixer. A recorded pass already has its own, so it must not get a second one.
- **The tail** (the roll across the land after the pass) is its own recording from far away, never the near one with the top cut off.
- **Loudness is priority:** what matters most steps forward and the rest steps back.

---

## 4. How agents who can't hear can judge

### 4.1 First, the truth about simple measurements
I measured all 200 takes you voted on: length, brightness, reach, bass, spikiness, noise. **None of them tells your yes from your no.** 0.50 is a coin toss and 1.00 is perfect; the best got 0.62. So those numbers may throw out faults. **They may never be used to say "he'll like this one".**

### 4.2 The checks and their pass marks

| # | Check | Pass mark | Trust |
|---|---|---|---|
| 1 | **Clean file** | True peak at or under -1 dB; no three samples in a row stuck at the top; sound begins within 10 ms (slow ones excepted); ends below -60 dB; no offset | High |
| 2 | **Loudness** (broadcast standard, not peaks) | Within 1 dB of its level group (section 6) | High |
| 3 | **Noise** | One-shots: 30 dB between the loud part and the quiet part | High |
| 4 | **Reaches small speakers** | With everything under 180 Hz removed, a near sound loses no more than 12 dB. Reach compared with real recordings of the same thing, not a fixed figure | High for faults, none for taste |
| 5 | **Loop** | 20 s or longer (critic: 8 s or longer for things heard a few seconds at a time: a rocket, a missile, a turning gun); no jump over 1 dB at the join; the join no more sudden than the loudest twentieth of ordinary moments inside; no pattern repeating within it other than blades or engine strokes | High |
| 6 | **Real variety** | Every take from its own recording, or its own moment of one at least 2 s apart. **No tape-speed copies to fill a group.** No two takes closer than 0.97 in CLAP's eyes; no exact copies across groups | High |
| 7 | **Is it the right thing?** (CLAP) | Among 20 descriptions (jet pass, lorry, surf, drill, rain, vacuum cleaner and so on) its own comes first, or second behind a near twin. And within the range of the real reference recordings | Good for "wrong thing". **Weak for "how good"**: its match with human ratings is about 0.28 out of 1 |
| 8 | **Like the real thing?** | Distance from the reference set no more than the references' distance from each other, nine times in ten. At least five references per kind, never including the take's own source | Fair |
| 9 | **Recording quality** (Audiobox) | No more than 0.5 (of 10) under the middle of its reference set | Fair: matches people at 0.62 on mixed sounds, 0.73 on real ones |
| 10 | **In the fight** | Eight scenes mixed offline by a copy of the mixer's sums (a pass near, overhead and far; four craft; gunship circling; a crash in a full battle; hangar; bug missile; radio over guns; 60 craft passes in ten minutes). The pass stands 6 dB over the battle from 500 to 4,000 Hz; the limiter takes over 3 dB for at most one twentieth of the time, never over 6 | Good |
| 11 | **Tiredness** | In the ten-minute scene no take comes back within four plays or 20 s; no single narrow tone stands 15 dB out of a loop for over 10 s (that is what drills into the head) | Fair |

### 4.3 Proving the checks before trusting them
1. **Feed it known bad ones first:** a clipped file, a 4-second loop, five tape copies of one thud, a lorry named "jet", our old explosion bodies. Each must fail the check meant for it. A check that passes them is thrown out.
2. **Feed it your 200 votes.** CLAP and Audiobox may *rank* takes only if they tell your yes from your no better than 0.65. If not, they only veto, and the ranking is: real recording before model, then closest to the references.
3. **Use your kept takes** as part of the reference sets.
4. **Two agents pick blind** from the pictures and numbers, not told which is real, model or old. If they disagree, the real recording wins.

These are sorting tools for files in `tools/audio`, not tests of the game. They start nothing, and no test stays behind.

**How far to trust the lot:** very well that nothing broken, mislabelled, muddy or copy-pasted ships. Fairly well that each thing sounds like what it is. Not at all that you will love it. No measure tried here hears taste.

---

## 5. The pipeline

### 5.1 Mixer first (nothing needed from you)
All in `src/Dirtside/Audio`, with numbers in `data/audio.json`:

1. **Near and far per sound.** `nearEnd` and `farFull` become settings lines of each sound: aircraft 80 and 450 m, big bursts 120 and 500, small things as today.
2. **No double dulling:** the distance filter works on the near take only. Far takes are already far.
3. **Left and right with height:** overhead is the middle, and a pass sweeps smoothly across.
4. **Moving sounds.** A one-shot may ride on a craft, so a pass and a falling wreck travel.
5. **Pitch from speed** on live loops: 343 / (343 + speed away from the ears), kept between 0.7 and 1.5. At 120 m/s that is 1.5 coming and 0.74 going. Never on recorded passes.
6. **Passes start early.** The craft's path is known, so the recording starts where its peak will meet the moment the sound of closest approach arrives (nearest moment plus distance / 343). If the craft turns off or is hit, the pass fades in 0.3 s.
7. **Three groups, each with its own gentle limiter:** bursts; guns and aircraft; everything else. The last limiter moves from -7.5 to -2 dB. Ordinary loudness stays as it is, and only the peaks get their room back.
8. **Stepping back:** a pass or a burst within 150 m takes 4 dB off small guns, bugs and engines. (critic) The click of a new radio request takes 3 dB off everything but bursts **for a second and a half,** not for as long as it stays unanswered: a request stands 25 s, and the battle would have gone quiet because you were ignoring it.
9. **Repeats:** a take is not played again within four plays. Pitch varies by at most half a semitone for aircraft. Every craft keeps its own loop start point and its own small pitch offset, so four don't hum as one.
10. **Memory.** The new set is about 34 minutes of sound. Held as today (4 bytes a sample) it would add about 390 MB of memory. Hold 2 bytes a sample and store far takes at 24 kHz, and it adds about 180 MB, while the old sounds drop from about 175 to 87.

11. (critic) **The loader reads Ogg** for effects of 6 seconds and longer, as it does for music, unpacked once on spare threads while the menu shows (section 6, size). If that makes starting the game slower in a way you notice, the long ones go back to plain files.

**These repairs change how the existing sounds play too** (1, 2 and 7 most). They are fixes to playback, which you allow; no old file is changed. Say so in the notes for the build.

### 5.2 Making each sound
1. **Fetch** the items in section 6, each in its own folder under `E:/Dirtside-data/downloads/`, WAV files only. Whole items come to about 12 GB with their spare formats; the WAVs are less. 283 GB is free. Record item, file, licence and date.
2. **Find the moments:** cut passes, bursts and steady stretches automatically by level; drop any with speech, music or birds over them (CLAP).
3. **Clean gently:** take off hum below 30 Hz, steady tape hiss by at most 8 dB, clicks. No more. Over-cleaning makes sounds watery.
4. **One recording carries each sound.** At most two helpers: a close crack for attack, or a low thump under a burst, each at least 8 dB quieter and from the same sort of place. **No sci-fi packs, no made-up noise, no made-up tones.**
5. **The model only where section 6 says "Model":** start from the nearest real recording and let the model change it (a hover with shorter ringed blades), rather than from words alone. Eight tries a take, 8 steps each, with its prompt, seed and source kept in a list. All go through the same checks as the recordings.
6. **Near and far are different recordings** wherever both exist.
7. **Check** (section 4), level, save as 16-bit 48 kHz (far 24 kHz), and enter in `bank.json`, `assets/CREDITS.md` **and `data/credits.txt` (critic: the one players see; its heading "Sounds (all CC0, public domain)" is no longer true once a model-made sound is in, so those get a heading of their own)**. Model-made files say "made with Stable Audio 3 Medium", so nobody takes them for CC0.
8. **Merge without a board,** as you asked. One look at the whole list goes in the report: what came from where, what failed, what is weakest.
9. **A missing sound is better than a bad one.** If nothing passes for a small sound, it stays silent and the report says so. For the passes, engines, bursts, crash and missile something must go in: the best real recording.

Example model prompts: "Close recording of a heavy twin ducted fan aircraft hovering, steady, large ringed blades, turbine whine, outdoors, no music, no voices". "A single small solid-fuel rocket igniting and tearing away, dry, outdoors, close". "Large insect wings winding up fast under a wet membrane, close, dry".

### 5.3 Fallbacks
- **No yes to the model:** real recordings only. The 13 "Model" sounds use the recording named beside them, pitched by no more than 2 semitones.
- **Model fails the checks or the licence worries you:** MOSS-SoundEffect v2.0 (Apache 2.0). 11.2 GB and an install, so a new yes.
- **Both poor for one thing:** name it and you bring the file, as you once offered.

### 5.4 What can start now with nothing new
The mixer repairs, every download of CC0 recordings, cutting, checks 1 to 6 and 10, and 75 of the 88 sounds. Python, numpy, scipy and ffmpeg are here. ComfyUI is here and already knows this model.

---

## 6. Every sound this version needs

**(critic) 88 sounds, 307 takes, about 34 minutes,** 21 of them loops. As plain files that is about 180 MB on top of today's 87, in every player's download and in our public repo for ever (it already weighs 1.5 GB, and git never forgets a file, so each round of replacements adds again). **So everything of 6 seconds and longer is stored as Ogg: about 50 MB in all.** Files go in once, when they have passed, never draft by draft. (The price table in 3.2 was worked out for 300 takes.)

G, R and SSE numbers are files in the USC Gold, Red and Sunset libraries. File names were read from the lists; except for the 22 tried, **no one has measured them yet.** A wrong one is replaced by its neighbour.

**Level groups** (how loud the file is made; the game's own level comes after, in `data/audio.json`):

| Group | What | File level | Gives way to |
|---|---|---|---|
| **A** | Bursts and crashes | -12 LUFS at its loudest moment | Nothing |
| **B** | Passes, aircraft guns, rockets, falling | -15 | A |
| **C** | Engines, big fires | -20 across the loop | A, B |
| **D** | Machinery, doors, landing gear | -20 | A, B, and dropped first when full |
| **E** | Bug, wind, hiss, hangar bustle | -22 | A, B |
| **F** | Radio, not placed in the world | -22 | Burst ducks it by 2 at most, so it stays clear |

**Sparrow (strike craft: one jet on its back)**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `sparrow_start` | 3 | 12 | D | Engine lit in the hangar or on the strip | Real: G08 and G09 jet starts, R02-42 Jet Start Up |
| `sparrow_idle` | 2 | 20 loop | C | Standing with its engine lit | Real: G08-26/27 Jet Idles; Freesound 187734 idle jet |
| `sparrow_takeoff` | 3 | 14 | B | Run down the strip and off | Real: G08-10, G09-05 take-offs; Freesound 162242 afterburner |
| `sparrow_near` | 2 | 20 loop | C | In the air, near the ears | Real: G08-19 to 23 Constant Jet Noise, 50 s and longer |
| `sparrow_far` | 2 | 30 loop | C | In the air, far off: a rolling low roar | Real: G09-13 Distant Jet Fly By, G08-24; not a dulled copy of the near one |
| `sparrow_pass_low` | 6 | 9 | B | The pass at 25 m: timed to its nearest moment | Real: G08-13/15, G09-14 to 16, G09-23 fast fly-bys, G04-29 whoosh, Freesound 581097, 168079 |
| `sparrow_pass_high` | 4 | 11 | B | The pass at 45 m, and any crossing over 150 m away | Real: G08-04, G08-12, G10-03 |
| `sparrow_climb` | 4 | 7 | B | Full power after the drop | Real: G09-21 Jet Up and Away |
| `sparrow_land` | 3 | 12 | D | Touches down, tyre chirp, rolls out | Real: G09-11/12 lands, R02-24 tire skid |
| `sparrow_stop` | 3 | 9 | D | Engine runs down | Real: G09-19, G10-01 stops |
| `sparrow_hurt` | 2 | 20 loop | C | Over the near loop when badly hit: coughing, grinding | Real: R04-13 sputtering; model to vary |

**Sparrow's loads**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `cannon_air_near` | 5 | 1.4 | B | One burst of the two 30 mm | Real: R12-33 Large Automatic Artillery, Freesound 854186, 163119 |
| `cannon_air_far` | 4 | 2.2 | B | The same beyond about 250 m: a ripping burr | Real: same sources, distant ones first |
| `cannon_strikes` | 6 | 1.2 | B | Its shells walking along the ground | Real: our firearm library hits, SSE GUNS 50 cal ricochets, R12 bursts |
| `bomb_release` | 4 | 0.7 | D | Clunk of the rail, heard only near | Real: SSE MECHANICAL metal clicks, Red METAL; air: R28-07 big blasts of air |
| `bomb_fall` | 5 | 2.2 | B | The last two seconds before it lands | Real: R12-27 and G33-07 falling whistles, and others from R12 and G33. (critic: Freesound 479924 was listed as a third, but it **is** R12-27, so it would have been the same take twice) |
| `bomb_burst_near` | 6 | 5 | A | 12 kg bomb | Real: R30-06 Big Crisp Explosions, R28-38 Eleven Large Explosions, SSE EXPLOSIONS |
| `bomb_burst_far` | 4 | 6 | A | The same, far | Real: G33-32, SSE medium distant |
| `bomblets_near` | 5 | 3 | A | 24 small bombs as one long crackle | Real: G33-03 grenades, SSE hand grenades; each take lays 24 different hits at the rule's spacing |
| `bomblets_far` | 3 | 4 | A | The same, far | Real: as above |
| `fire_bomb_near` | 5 | 5 | A | Burst that turns into a rolling whoof | Real: SSE Napalm bomb explosion, R29-26; model for more |
| `fire_bomb_far` | 3 | 5 | A | The same, far | Real: as above |
| `fire_strip` | 2 | 24 loop | C | The burning line | Real: Red Fire, SSE FIRE, napalm burning |
| `smoke_load_pop` (planned as `smoke_pop`, which is an older sound of ours) | 4 | 1.5 | D | Each smoke tin opens | Real: SSE carbon dioxide blasts |
| `clinker_drop` (critic, new) | 4 | 1.5 | B | Any aircraft throws out hot clinker: flap, a rattle of iron, a breath of fire | Real: Red METAL, SSE metal clicks, R28-07 big blasts of air |
| `smoke_run` | 2 | 20 loop | E | The tins hissing | Real: SSE acetylene hiss, R17-35 |
| `rocket_leave` | 5 | 1.8 | B | A rocket leaves the rail (Sparrow and Billygoat) | Real: Freesound 854476, 840511, SSE small rocket launch |
| `rocket_fly` | 3 | 12 loop | B | The rocket in the air | Real: G33-25 Bazooka, R19-38/41 Rocket Fly By; model |
| `rocket_burst_near` | 5 | 4 | A | Rocket on armour: hard crack, metal | Real: G33-16, R29-33 metal debris |
| `rocket_burst_far` | 3 | 4 | A | The same, far | Real: SSE distant cluster |
| `big_bomb_thud` | 3 | 1.2 | D | It buries itself. Then two and a half seconds of nothing new | Real: G24 body falls slowed no more than 2 semitones, Red IMPACTS |
| `big_bomb_near` | 4 | 9 | A | 250 kg | Real: R09-52 Huge Explosion with Long Decay, R09-48 |
| `big_bomb_far` | 3 | 10 | A | The same, far | Real: R09-52, G33-28 |
| `earth_rain` | 4 | 4 | D | Soil and stone coming down after a big burst | Real: R09-48 sand debris, Freesound 530163, 560510 |

**Billygoat (gunship: two ringed fans)**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `billygoat_start` | 3 | 10 | D | Fans wind up | Model from G36-01/02 helicopter starts |
| `billygoat_idle` | 2 | 20 loop | C | On the ground, fans slow | Real: G36-05/06/21 idles |
| `billygoat_near` | 3 | 20 loop | C | Hovering or circling, near | Model from G36-19/20/22 hovers: shorter blades, ringed, more whine, less slap |
| `billygoat_far` | 2 | 30 loop | C | Far: a low flutter | Real: G36-09, G36-11 |
| `billygoat_pass` | 4 | 9 | B | Crossing at cruise | Real: G36-12, G36-16, Freesound 546806 |
| `billygoat_stop` | 3 | 9 | D | Fans run down | Real: G36-17/18 lands and stops |
| `chin_gun_near` | 5 | 1.2 | B | One burst of the single 30 mm, slower than Sparrow's | Real: SSE 50 cal Browning, R12-10 |
| `chin_gun_far` | 3 | 1.8 | B | The same, far | Real: as above |
| `chin_gun_turn` | 2 | 8 loop | D | The gun swinging, first person and near views only | Real: SSE SERVO, Freesound 683806 |
| `fan_wash` | 2 | 20 loop | E | Dust and grass under any hovering craft below 30 m | Real: R28 big blasts of air, SSE WIND; Freesound 240914 wheat |

**Lifter Mach 1 (four big fans)**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `lifter_start` | 3 | 12 | D | Four fans wind up one after another | Model from G36-02 |
| `lifter_near` | 3 | 20 loop | C | Near: heavier and lower than Billygoat, four fans beating against each other | Model from G36-08/22 and G06 engine props |
| `lifter_far` | 2 | 30 loop | C | Far | Real: G05/G06 two-engine props, distant |
| `lifter_pass` | 4 | 11 | B | Crossing at cruise | Real: G36-13/14, G05/G06 passes |
| `lifter_stop` | 2 | 10 | D | Fans run down | Real: G36-17/18 |
| `lifter_touch` | 4 | 1.8 | D | Skids take the weight, springs, metal | Real: Red METAL, Red IMPACTS |
| `lifter_ramp` | 3 | 4 | D | Back ramp down or up | Real: SSE DOORS, Red DOORS, Freesound 683806 |
| `lifter_door` | 3 | 1.8 | D | Side door slides for the ropes | Real: SSE large metal cabinet doors |
| `rope_out` | 4 | 1.4 | D | The ropes thrown (four in plan 20), slap the ground | Model; real cloth and rope cuts from Red FOLEY |
| `rope_slide` | 5 | 2.5 | D | Each man coming down, gloves on rope | Model; Red FOLEY |
| `rope_land` | 6 | 0.6 | D | Boots hit | Real: Red FOOTSTEPS, G24 body falls |
| `cargo_set` | 4 | 1.6 | D | Ammunition crate or stretcher set down | Real: Red FOLEY PROPS, Red IMPACTS |

**Airstrip and hangars**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `hangar_winch` (critic: was doors opening; the hangar has none) | 3 | 7 | D | An aircraft backed into its bay by the hand winch; a trolley pushed out | Real: SSE CHAINS, Freesound 454148 ratchet and pulley, 637583 rusty creak |
| `strip_lay` (critic: was doors closing) | 3 | 6 | D | An iron plank dropped on stone and pinned | Real: Red METAL, Red IMPACTS |
| `hangar_work` | 2 | 30 loop | E | Near a hangar with a craft being made ready: tools, chain, steps | Real: SSE riveting and TOOLS, CHAINS |
| `load_bomb` | 4 | 2.5 | D | A bomb hoisted and locked on its rail | Real: SSE CHAINS, Freesound 454148 ratchet |
| `load_belt` | 3 | 3 | D | Cannon belt fed in | Real: SSE gun mechanisms |
| `strip_roll` | 2 | 20 loop | D | Wheels on the strip | Real: G09-08 taxi on tarmac, R02-39 |

**The anti-air bug and its missile**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `aabug_idle` | 2 | 20 loop | E | Near it: slow breath, gas bubbling under plates | Model from the bug recordings he kept on the board |
| `aabug_dig` (critic, new) | 3 | 2 | E | Its back legs dig in and the stalks begin to lift | Real: the recordings behind our `tunnel_burrow`, Red IMPACTS earth |
| `aabug_rise` | 4 | 2.6 | E | It sees heat and rears up. The warning a player can act on | Model: cicada wind-up, taut membrane, no roar |
| `aabug_launch` | 5 | 1.8 | B | The missile tears off its back and goes: **steam, not powder** (critic, plan 20, 6.1) | Real: R28-07 big blasts of air, SSE steam and air bursts, SSE small rocket launch low under them; wet tear first |
| `aamissile_near` | 3 | 12 loop | B | In flight, near: burning hiss with an insect's whine that climbs as it closes | Model from Freesound 872856 cicada wings, 435589 wasp, rocket hiss |
| `aamissile_far` | 2 | 12 loop | B | In flight, far | Model: same |
| `aamissile_pass` | 4 | 2 | B | Goes by the ears or misses its craft | Real: R19-38/41 fly by; wasp on top |
| `aamissile_spent` | 3 | 2.5 | D | Burns out and drops | Model; R04-13 sputter |
| `aabug_grow` | 3 | 4 | E | Growing the next one | Model from egg shell and slime recordings he kept |
| `aabug_death` | 3 | 2.4 | E | Dies; its gas goes with it | Real cuts he kept, plus SSE air burst |

**Hits and wreck**

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `aa_burst_near` | 5 | 3 | A | The missile hits: wet slap, a shriek of steam, hot iron cracking, the engine dying (critic: was an explosion; plan 20 says "no great burst") | Real: SSE air burst and steam, R17-35 hiss, Red METAL; R20-34 for the knock |
| `aa_burst_far` | 3 | 4 | A | The same, far: a thump and a long hiss | Real: SSE distant, steam |
| `craft_hit` | 5 | 1.2 | B | Plate torn: stones, pieces, resin | Real: Red METAL, SSE METAL |
| `craft_burn` | 2 | 20 loop | C | Fire streaming from a craft in the air | Real: SSE acetylene, Red FIRE, wind |
| `sparrow_fall` | 4 | 7 | B | Falling: engine dying, air over broken plate. Ends in the crash | Real: G02-24 spins and dives, G04-16/17 dives, SSE motor sputters |
| `fans_fall` | 4 | 7 | B | Billygoat or Lifter falling: fans out of step | Model from G36 and G04-12 |
| `craft_crash_near` | 6 | 6 | A | It hits the ground | Real: SSE big heavy car crash, R29-33, Red CRASHES |
| `craft_crash_far` | 3 | 6 | A | The same, far | Real: as above |
| `wreck_burn` | 2 | 24 loop | C | The wreck burning | Real: Red FIRE, SSE FIRE |
| `wreck_settle` | 4 | 2.5 | D | Metal ticking and sagging as it cools | Real: Red CREAKS, SSE METAL |

**Radio call (no voices: the words are in the bubble)**
(critic) **Only for a sergeant's request and its line over the small map.** The soldiers' ordinary comments have bubbles too, and their plan says "text only, no sound".

| Sound | Takes | Length, s | Level | When | Where it comes from first |
|---|---|---|---|---|---|
| `radio_open` | 5 | 0.25 | F | A request comes up: key click and a breath of noise | Real: Freesound 47646, 760245, 522164 |
| `radio_close` | 5 | 0.3 | F | It goes away: squelch tail | Real: Freesound 524205, 760245 |
| `radio_bed` | 3 | 4 | F | Once, under the first 4 seconds of a request, very low (critic: not for all of its 25 s) | Real: SSE shortwave static, Freesound 766954 |
| `radio_urgent` | 3 | 0.5 | F | A squad asks for a strike: two quick key clicks, then noise | Real: same cuts, different rhythm |
| `radio_yes` | 3 | 0.4 | F | You granted it | Real: same family, rising pair of clicks |
| `radio_no` | 3 | 0.4 | F | No craft, no load, nobody sees it | Real: same family, one flat cut-off |

**Not made new, because it exists:** door guns on the Lifter (our machine gun), the gunship's lamp (spotlight click), a wreck's popping ammunition (cook-off), the earth and stone of the airstrip (our digging, built and hammer). **Not wanted:** any voice. **Crews going down with their craft:** they die (the owner), and no voice is made for it.

### How the mixer treats them

**Distance.** Full level inside this range, then 6 dB quieter for each doubling:

| | Full level within | Near turns to far | No longer heard past |
|---|---|---|---|
| Sparrow in the air, its passes | 90 m | 80 to 450 m | 2,500 m |
| Billygoat, Lifter Mach 1 | 45, 55 m | 60 to 350 m | 1,200 m |
| Cannon, chin gun | 40 m | 100 to 450 m | 2,000 m |
| Bombs, rockets, crashes | 30 to 60 m by weight | 120 to 500 m | 3,000 m |
| Big bomb | 120 m | 200 to 700 m | Whole map, as a rumble |
| Bug missile in flight | 40 m | 60 to 300 m | 1,200 m |
| Doors, ropes, loading, release clunks | 8 m | None | 120 m |

- Everything placed in the world arrives late by distance / 343, as today. At 700 m a bomb flashes two seconds before it is heard. Keep that: it is the best thing in our mixer.
- **Engines are heard further than the 250 m `engineWithin` of today.** Aircraft get their own range line.

**Height.** Distance is measured through the air, so 25 m up counts. Overhead is the middle. Closer than 60 m the wind layer (`fan_wash`) comes up under fans. Above 45 m the `sparrow_pass_high` takes are used.

**Zoom.** Further out than 600 m of view: far loops and bursts only, doors and release sounds off.

**How many at once.** The nearest three craft get all their layers (near, far, pass, hurt). Others get the far loop only. A second Sparrow on the same line gets its pass but shares the far loop. Loops stay within the mixer's 32 and one-shots within its 64. A pass counts as class 1, like a shell burst; the bug's warning and launch as class 1 too, so neither is lost in a full fight.

**Repeats.** Four plays before a take returns. Six takes of the low pass and four of the high, so a four-craft line never repeats itself. `radio_open` no oftener than every 2 s; many bubbles at once share one. The bug's warning no oftener than every 3 s in one place.

**Game speed.** The clock runs faster than the sound. At 2x a pass starts later to match; at 4x and above there are no passes, only loops and bursts.

**Fairness.** A side hears only what it could hear: a hidden anti-air bug's `aabug_idle` never plays to the human player until they have seen it. (wiring, issue 92: was "the rise and launch do play, because they are the warning".) The launch plays, as the warning, whenever our side knows of it: somebody watches, the crew it fires at saw it, or a Mast heard it; unwatched, it is heard at the mark on the map. The rise plays only when it is seen. What nobody of ours knows of is silent.

**The missile and what it says.** It climbs in pitch as it closes on a craft: a player learns "that sound means it's still following" with no words.

**A settings line for the player:** one more volume slider, "Aircraft", beside Effects, Interface and Ambience. A number, not a switch.

---

## 7. For whoever builds it

| Step | Files | Waits for |
|---|---|---|
| 1. Mixer repairs 1 to 10 | `Audio/Mixer.cs`, `Spatial.cs`, `SoundBank.cs`, `Limiter.cs`, `AudioData.cs`, `data/audio.json` | Nothing |
| 2. Fetch, cut, checks, proving the checks | `tools/audio/fetch.py`, `cut.py`, `judge.py`, `scene.py` (new). The old forge stays for the old sounds and is not used for new ones | Nothing: he said yes |
| 3. Real recordings: passes, engines, bursts, crash first | `assets/audio`, `bank.json`, `CREDITS.md` | 2 |
| 4. Model sounds | Same, through ComfyUI without a window, one job at a time on the card (`tools/run.py --gpu`) | Nothing: he said yes |
| 5. Wiring | `Play/PlayAirSound.cs` (new, beside `PlayBugSound.cs`), hooks in `PlaySound.cs` | The aircraft track: path known ahead, height, hits, ropes, winch, clinker; the Rocket bug's acts; the request line. (critic) In plan 20 that is tracks 2, 4, 5, 7, 9, 10 and 13 |

- The mixer is code, so it counts in the version's one crash check. Adding sound files needs none.
- Nothing may be made new per sound or per tick while the game runs, as now.
- Put the judges' package in its own folder (`pip install --target`), not into ComfyUI's, so ComfyUI can't break.
- The trial recordings are kept for step 2. Delete the folder after release.

### What was not checked
- Nobody has heard any of this. All of it is names, licences and measurements.
- The model has not been run here. "Fits the card" is from the maker's memory figures.
- Some Freesound previews look poor: 534856 is crushed flat; 546806 and 581097 stop between 6,000 and 6,700 Hz. Measure the full files before use; the USC ones come first.
- The mixer faults in section 2 are read from the code, not watched in a running game.
- Whether the game page on itch.io already states AI-made material.
- (critic) Whether unpacking the Ogg files makes the game start slower, and how much smaller they really come out (the 50 MB is a sum at 80 kbit a second).
- BBC's own licence page could not be opened. Its terms are from news reports; they all agree.

### Sources
[Gold tape jets](https://archive.org/details/GOLD_TAPE_08_09_10_11_Aircraft-Jets) · [Gold tape helicopters](https://archive.org/details/GOLD_TAPE_36_Helicopters) · [Gold tape explosions](https://archive.org/details/GOLD_TAPE_33_Explosions_and_War) · [SSE aircraft](https://archive.org/details/SSE_Library_AIRCRAFT) · [Red jets](https://archive.org/details/Red_Library_Aircraft_Jets) · [Stable Audio 3 Medium](https://huggingface.co/stabilityai/stable-audio-3-medium) · [the download without sign-in](https://huggingface.co/Comfy-Org/stable-audio-3) · [its paper](https://arxiv.org/html/2605.17991) · [its licence](https://stability.ai/community-license-agreement) · [MOSS-SoundEffect v2.0](https://huggingface.co/OpenMOSS-Team/MOSS-SoundEffect-v2.0) · [Woosh weights note](https://huggingface.co/AEmotionStudio/woosh-models/blob/main/README.md) · [ElevenLabs effects terms](https://elevenlabs.io/sound-effects-terms) · [Sonniss licence](https://sonniss.com/gdc-bundle-license/) · [Storyblocks licence](https://www.storyblocks.com/license) · [CLAP against human ratings](https://arxiv.org/html/2506.23553v3) · [Audiobox Aesthetics](https://arxiv.org/html/2502.05139v1) · [CLAP weights](https://huggingface.co/laion/larger_clap_general) · [Battlefield 4 helicopter](https://designingsound.org/2014/07/10/mr-president-gen-3-helicopter-implementation-in-frostbitebattlefield-4/) · [Battlefield 6 sound](https://www.asoundeffect.com/battlefield-6-game-audio/) · [itch.io rules](https://itch.io/docs/creators/quality-guidelines)

### Critic (12 December 2026)
Read against the owner's answers, plan 20, `src/Dirtside/Audio` at `5fa35370`, and the pages themselves. Nothing was made, installed, signed into, paid for or played.

**Licences looked up, not taken on trust**
- USC collection on archive.org: 180 of 180 items marked CC0 1.0. Where the mark comes from is now said plainly (3.1).
- Freesound: 25 of 25 numbers are CC0 1.0 on their own pages. One was the same recording as a tape already listed.
- Stable Audio 3: the copy named here needs no sign-in (the maker's own page does), and its licence still binds. Its terms were read on the maker's site: you own the sounds, free under $1 million a year, register before earning money, no rival model trained on it. Sizes are right: 9.22 and 1.19 GB.
- MOSS: Apache 2.0, 11.2 GB. CLAP: Apache 2.0, 0.78 GB. Audiobox: CC-BY 4.0, 0.42 GB; used only as a tool, so nothing of it is in the game.
- itch.io: their rules do ask for the AI Disclosure.

**Changed**
1. Made to fit plan 20: no hangar doors; a missile that hits with steam and not a blast; new sounds for clinker, digging in, winch and planks. 86 sounds became 88.
2. The radio is for requests only, and no longer quiets the battle for as long as you ignore one.
3. Long sounds stored as Ogg from the start: about 50 MB in the public repo, not 180.
4. The credits players see must change too.
5. Freesound's sign-in was buried in section 3; it now stands beside the yeses in section 1, with what happens without it.
6. The judges' package would have fetched gigabytes of helpers ComfyUI already has.

**Checked and left:** the near and far distances, the double dulling, the flat left and right, the limiter at a quarter second: all are in the code as described. The counts and minutes were added up again. ComfyUI here does know this model.
