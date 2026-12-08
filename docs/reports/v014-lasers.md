# v0.1.4 lasers: new laser takes for the listening board (track/v014-lasers)

**What:** `tools/audio/forge_v014_lasers.py` makes new takes for the five lasers and the three bolt hits, built the way
the research (`E:/Dirtside-data/v014-prep/02-laser-sounds-research.md`, Part B) says: a struck-wire chirp that falls
(high first, steep then lingering), made by a dispersion filter struck with a whitened real metal hit; a real gun report
under it, set by loudness and saturated on its own; the rattle on the blue guns only; no rising whines; sub only on the
marksman (50 ms).

**Where:** only `E:/Dirtside-data/audio/reels_v014_lasers` (takes per group, far takes, one reel per group, levels.tsv,
mass-fire previews `mass_<rifle|gun|squad>_new.wav` and `_now.wav`, mass.tsv, look_*.png). Nothing in assets/audio,
bank.json, CREDITS.md or data/audio.json: the owner picks first.

**Second pass (two reviews):** every take is now loudest within 25 ms of its start (the metal strike is whitened; its
own ringing came out as tone bursts in the middle). Each chirp's whole fall takes D and its low end is quieter than its
top. The body is laid by loudness (3-5 LU under the chirp), so the report is heard. The machine gun's bolt is 0.09 s, under
its 0.1 s shot gap. The guns keep their colour marks: rattle on blue only, drive on red's body only. The short gun's pulses
come from one strike, in steps of 2.5 dB. The iron clank is high-passed. The flesh and ground hits are trimmed to
0.35 s, with their sub cut. Far takes: 0.45-0.9 s by gun, with 400-800 Hz dipped. Takes in a group sit at one
loudness. The script redraws any take that fails its checks (late peak, no front edge, no fall, too like an earlier take).
The mass previews now play the way the game mixes (distance law, near/far crossfade, low-pass, 6 voices, merging).

**Limits:**
- The hits sit 1.3-5.4 LU under today's takes. They are short and spiky, and more level would squash their peaks over 6 dB.
- The near takes are brighter than today's (rifle about 4.0 kHz against 3.2), because the spec's falls start at 8-11 kHz.
- In mass fire there is less 1-4 kHz than today. The real report brings 300-1000 Hz instead of today's sub thump.

**For the owner:** listen to the reels and the three `mass_*_new` against `mass_*_now`. No game files changed.
