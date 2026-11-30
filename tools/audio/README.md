# Sound tools

- `stage_sources.sh [E:/WinterLine-data/audio]`: converts the chosen raw downloads (CC0 packs, each in its own
  folder under `E:\WinterLine-data\audio\raw_*`; the archives are in `dl_*`) to mono 48 kHz float WAV in `stage\`.
  Only ffmpeg reads the downloads; nothing in them is run.
- `WinterLine.exe --build-sounds E:\WinterLine-data\audio\stage`: slices the recordings, synthesises the rest
  (explosions, guns, rockets, engines, tracks, fire, cook-off, wind, debris), normalises every file (one-shots -1 dBFS
  peak, loops -18 dBFS RMS) and writes `assets\audio\*.wav` + `bank.json` (group, file, source, recording or made).
  Same input, same files.
- `WinterLine.exe --audio-mix out.wav [--from S] [--to S] [--view NAME | --focus X,Z,WIDTH[,YAW]] [--events NAME]
  [--volume PERCENT] [--only CATEGORY]`: the offline mix of the scene's own timeline (the same mixer as the live
  window), for captures and loudness checks. Nothing is played aloud.

Sources, licences and every shipped file: `assets\CREDITS.md`. Balance: `src\WinterLine\Audio\SoundTable.cs`.
