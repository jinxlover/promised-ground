#!/usr/bin/env bash
# Converts the chosen raw sound downloads to mono 48 kHz float WAV for the bank builder
# (WinterLine --build-sounds <stage>). Raw packs live on E: (never in the project); see README.md here and
# assets/CREDITS.md for where each came from. Needs ffmpeg. Nothing in the downloads is run.
set -euo pipefail
A="${1:-/e/WinterLine-data/audio}"
S="$A/stage"
F="$A/raw_firearm/Prepared SFX Library"
mkdir -p "$S"
conv() { ffmpeg -v error -y -i "$1" -ac 1 -ar 48000 -c:a pcm_f32le "$S/$2.wav"; }

conv "$F/AR-15/D_32P.wav" ar15_near;           conv "$F/AR-15/D_24P.wav" ar15_mid
conv "$F/AK-47/C_28P.wav" ak_near;             conv "$F/AK-47/C_31P.wav" ak_mid
conv "$F/Mosin Nagant/M_21P.wav" mosin_near;   conv "$F/Mosin Nagant/M_26P.wav" mosin_mid
conv "$F/1917/B_24P.wav" m1917_near;           conv "$F/1917/B_16P.wav" m1917_mid
conv "$F/Carl Gustav M45/G_31P.wav" cg45_near; conv "$F/Carl Gustav M45/G_20P.wav" cg45_mid
conv "$F/1911/A_42P.wav" m1911_near;           conv "$F/1911/A_34P.wav" m1911_mid

for f in "$A"/raw_kenney_impact/*/footstep_snow_00*.ogg "$A"/raw_kenney_impact/*/impactMetal_*.ogg \
         "$A"/raw_kenney_impact/*/impactSoft_medium_*.ogg; do
  conv "$f" "k_$(basename "$f" .ogg)"
done
for f in "$A"/raw_bang25/bang_*.ogg "$A"/raw_bang25/cannon_*.ogg; do conv "$f" "b_$(basename "$f" .ogg)"; done
conv "$A/raw_muffled/muffled_distant_explosion.wav" muffled_far
echo "staged into $S"
