# Sound tools

- `stage_sources.sh [E:/Dirtside-data/audio]`: converts the chosen raw downloads (CC0 packs, each in its own
  folder under `E:\Dirtside-data\audio\raw_*`; the archives are in `dl_*`) to mono 48 kHz float WAV in `stage\`.
  Only ffmpeg reads the downloads; nothing in them is run.
- `Dirtside.exe --build-sounds E:\Dirtside-data\audio\stage`: slices the recordings, synthesises the rest
  (explosions, guns, rockets, engines, tracks, fire, cook-off, wind, debris), normalises every file (one-shots -1 dBFS
  peak, loops -18 dBFS RMS) and writes `assets\audio\*.wav` + `bank.json` (group, file, source, recording or made).
  Same input, same files.
- `python -P tools/audio/scan.py E:/Dirtside-data/audio [out.tsv]`: lists every raw download with length, channels, peak and RMS
  level, brightness (spectral centroid) and how many separate hits it holds. Agents can't listen; this is how takes are picked.
- `python -P tools/audio/make_takes.py E:/Dirtside-data/audio <repo>` (Build 4): cuts, pitches, fades and layers the approved
  CC0 packs (raw_firearms, raw_kenney_scifi, raw_kenney_ui, raw_creatures) into the live game's takes (57 groups), replaces
  their entries in `bank.json`, writes one audition reel per group to `E:/Dirtside-data/audio/reels` (never played) and
  `made.tsv` (what each take came from, for CREDITS.md). Same input, same files. Run it after `--build-sounds`, which
  rewrites the whole bank.
- `Dirtside.exe --audio-mix out.wav [--from S] [--to S] [--view NAME | --focus X,Z,WIDTH[,YAW]] [--events NAME]
  [--volume PERCENT] [--only CATEGORY]`: the offline mix of the scene's own timeline (the same mixer as the live
  window), for captures and loudness checks. Nothing is played aloud.

Sources, licences and every shipped file: `assets\CREDITS.md`. Every sound number (levels, takes, the hooks): `data\audio.json`.
- `python -P tools/audio/apply_votes.py [<repo>] [--votes F] [--board F]` (Build 5): applies the owner's listening-board votes
  (E:/Dirtside-data/build5-prep/soundboard/votes.json): kept game takes plus kept Freesound CC0 cuts become `<row>_pick` groups,
  "no" takes go, pump and belt sounds are removed, rows with nothing kept wait (data/audio.json "waiting", silent), new takes
  ("new_N") the owner rejects are deleted. Reads the takes he heard from git (build5 3edc932): run it twice, same files.
- `python -P tools/audio/make_new_takes.py [<repo>]` (Build 5, art/b5-sound only until the owner's yes): the new takes for
  bugs growing a building, the Sower, the Plough and the tunnel heave, layered from the CC0 recordings he kept.
- The board itself: `E:/Dirtside-data/build5-prep/soundboard/make_board.py` (round 2: the new takes on top, voted rows carried over).
- **The forge (v0.1.2): `tools/audio/forge.py` + `python -P tools/audio/forge_v012.py [<repo>] [--only a,b]`.** The better
  pipeline. Each take is built in layers (transient, body, tail), put in a made open-field room (convolution), with far
  takes made by distance (air absorption, longer field, dull far echoes), and levelled by loudness (BS.1770, matched to an
  existing game group) under a -1 dBFS look-ahead limiter. Layers are synthesis (pitch curves, FM, noise colours, a swept
  resonant filter, struck-metal modes, granular clouds) and CC0 recordings already on the PC. One command renders all 20
  v0.1.2 groups (116 takes), the bank entries, the CREDITS table, `data/audio.json` (the groups leave "waiting", lasers get
  far takes) and reels in `E:/Dirtside-data/audio/reels_v012` (with `levels.tsv`). Same command, same files.
  `--only` renders files and reels only (no bank, credits or audio.json).
- `python -P tools/audio/look.py <reels folder> [group ...]`: a waveform and spectrogram picture per reel, for agents who
  can't listen.
- **v0.3.1:** the 14 sounds made for v0.3.1 (forge_v031.py, apply_v031.py and their board) were taken out: the owner wants no
  new sounds unless they name one, and will bring the sound file themselves.

## v0.3.10: the new way (aircraft, loads, strip, Rocket bug, wrecks, radio)
Real recordings cut cleanly first, the sound model only for what nobody recorded. The old forge is not used for these. Plan: `16-sound-pipeline.md`.
Downloads, the judges and work files: `E:/Dirtside-data/v0310-sound`, never in the repo. Run in this order; each step keeps what is there.

| Step | Command | Does |
|---|---|---|
| 1 | `python tools/audio/fetch.py tapes`, then `freesound` | Fetches the CC0 tapes (archive.org, checked against their md5) and the CC0 Freesound previews. Keeps item, licence and page of each |
| 2 | edit `takes_v0310.json` | The recipe: for each sound its level group, length and candidates, best first. `cut.py events NAME` lists the bursts in a tape |
| 3 | `python tools/run.py --gpu --max 20 -- E:/ComfyUI/venv/Scripts/python.exe tools/audio/model.py` | Makes the tries in `model_v0310.json` with Stable Audio 3 Medium, in the process itself: no server, no window |
| 4 | `python tools/audio/cut.py make [GROUP...]` | Cuts every candidate |
| 5 | `E:/ComfyUI/venv/Scripts/python.exe tools/audio/check.py prove`, then `pick [GROUP...]` | Each check against a file it must refuse; then keeps the first takes that pass |
| 6 | `python tools/audio/place.py [GROUP...]` | Levels, stores, and writes `bank.json`, the rows in `data/audio.json`, `assets/CREDITS.md` and `assets/audio/sources_v0310.json` |

Learned on the way:
- **Look at a tape before cutting it.** Nearly every one begins with a man saying its name, many are short loops repeated, and several are the same recording under two numbers.
- **Neither judge knows the owner's taste** (197 votes: 0.49 to 0.63, where 0.5 is a coin toss). They only refuse. Audiobox didn't even notice muffling or hiss, so it has no say.
- **CLAP answers to exact words.** "jet engine" is right for 95 in 100 real jets, "a jet plane flying by" for none. Try the words on real recordings first.
- "Is it nearer to its own kind than to any other?" works. "Is it as near as real ones are to each other?" refused real jets.
- **Copies hide.** Tapes repeat one recording inside themselves and under other numbers, a layer can be another sound's main recording, and our older sounds used some of the same Freesound files. `pick` compares with everything, but run `final` after `place.py`: it looks both ways.
- **Look for a sound's name in `bank.json` before giving it to a new one.** `place.py` replaces the files of every name in the recipe.
- **Ogg spoils a file's two ends.** A loop carries 0.1 s of its other end at each, and `SoundBank` trims it off.
