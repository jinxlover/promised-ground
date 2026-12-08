# v0.1.4 lasers: new laser takes for the listening board (track/v014-lasers)

**What:** `tools/audio/forge_v014_lasers.py` makes new takes for the five lasers and the bolt on iron, built the way the
research (`E:/Dirtside-data/v014-prep/02-laser-sounds-research.md`, Part B) says: a struck-wire chirp that falls
(high first, steep then lingering), made by a dispersion filter struck with a real metal hit; a real gun report under it,
pitched down and saturated on its own; the rattle; no rising whines; sub only on the marksman (50 ms).

**Where:** only `E:/Dirtside-data/audio/reels_v014_lasers` (takes per group, far takes, one reel per group, levels.tsv,
mass-fire previews `mass_<rifle|gun|squad>_new.wav` and `_now.wav`, mass.tsv, look_*.png). Nothing in assets/audio,
bank.json, CREDITS.md or data/audio.json: the owner picks first.

**Counts:** rifle and machine gun 10 near takes, the others 6; 5 far takes each (about 0.95 s); bolt on iron 6.
Lengths within the caps (pistol 0.22 s, rifle 0.35, gun 0.13, marksman 0.7, short burst count x gap + 0.08, iron 0.4).

**Checked by pictures and numbers (agents can't listen):** every chirp falls; the mass previews have no sub-bass pile
(energy under 100 Hz 0.000 new against 0.010-0.069 now). Fixed on the way: a click where the chirp ended (the lows all
arrived at once), and the marksman swelling at its end (the metal hits are bass-heavy; now tilted up before striking).

**For the owner:** listen to the reels and the three `mass_*_new` against `mass_*_now`. No game files changed.
