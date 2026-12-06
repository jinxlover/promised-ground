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
