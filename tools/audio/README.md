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
- **v0.3.1 (v031-audio): `python -P tools/audio/forge_v031.py [<repo>] [--only a,b]`.** The 14 new sounds of the Medbug and the
  bug melee (chrism_spit, chrism_skitter, charge_rumble, charge_run, charge_hit, skid, maul_bite, maul_shake, blade_slash,
  blade_rip, biter_snip, rifle_snap, vehicle_tip, vehicle_scrape), 64 takes, made with the forge from synthesis and CC0
  recordings already on the PC. Writes only to `E:/Dirtside-data/audio/reels_v031` (takes, reels, levels.tsv, made.json).
  Their listening board: `E:/Dirtside-data/v031-prep/soundboard` (make_board.py; the page is the artifact "New sounds for
  v0.3.1"). The sounds wait in data/audio.json "waiting" (silent) until the owner's votes are applied with
  `python -P tools/audio/apply_v031.py [<repo>] --votes <votes.json>` (kept takes into assets/audio, bank.json,
  release_needs.txt and CREDITS.md; a sound with nothing kept stays waiting). No crash check for sounds.
