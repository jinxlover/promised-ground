# v0.1.2 sound track (art/v012-sound)

Status: done. Branch art/v012-sound (worktree E:/Dirtside-data/wt/v012-sound), cut from v012 after C0. Not merged yet; per the owner's
newest note (6 Dec 22:35) it merges straight in at a join, with no board and no checks.

## What already existed (checked first)
- **SoundCraft** (`C:\Program Files\ArtCraft\SoundCraft\soundcraft-cli.exe`): a headless editor with reverbs, saturator,
  synths and a session command language. It edits sessions; it does not render a group of varied takes from a recipe.
  Used to confirm the new files' format (it reads them as mono, 48 kHz, Int16). The new pipeline does its own processing.
- The Build 4-5 pipeline (`make_takes.py`, `make_new_takes.py`): cut, pitch, fade, stack, level by peak only. Kept as is.
- Local tools: ffmpeg, numpy, scipy, matplotlib. No sox, no csound. Nothing downloaded or installed, no paid generation.
- CC0 recordings already on the PC: the Freesound set the owner kept (`Desktop/AI STUFF/Sounds/Freesound`), the firearm
  library and the Kenney sci-fi pack (`E:/Dirtside-data/audio/raw_*`).

## The better pipeline (the forge)
- `tools/audio/forge.py`: builds each take in layers: transient, body, tail, then a made open-field room (convolution with
  a made impulse response: ground bounce, early reflections, a tail whose highs die first). Far takes go through distance
  (air takes the highs, the field rings longer, far ground sends dull echoes back). Layers are synthesis (pitch curves, FM,
  noise, a swept resonant filter, struck-metal modes, granular clouds) and the CC0 recordings above. Every take has its
  own seed, so takes differ but the same command makes the same files (checked: identical hashes on a re-render).
- Level: matched by loudness (BS.1770 K-weighting, the way broadcast measures it) to an existing game group at the same
  level in `data/audio.json` (laser rifle to the rifle, hits to the bullet hits, engine loop to the tank engine...), then
  held under -1 dBFS by a look-ahead limiter. Very clicky groups (cartridges) land up to 3 LU under their target rather
  than be squashed.
- `tools/audio/forge_v012.py`: one command renders every group, the bank entries, the CREDITS table, the audio.json
  changes and the reels. `tools/audio/look.py`: a waveform and spectrogram per reel, so an agent can see what it can't hear.

## The takes (116 files, 13 MB, all mono 48 kHz 16-bit PCM)
| Sound | Takes | Made of |
|---|---|---|
| laser_rifle (blue) | 6 near, 3 far | real gun crack's first ms, FM chirp rising, swept zap, air thump, rising whine |
| laser_gun (red) | 6 near, 3 far | deep falling saw and sub, ripping noise at about 55 Hz, heavy drive |
| laser_marksman (green) | 5 near, 3 far | sharp crack, struck-rod ringing (long), falling whistle, rolling thunder |
| laser_short (green) | 5 near, 3 far | 3-5 chopped pulses, heavy thump |
| laser_pistol (blue) | 5 near, 3 far | light crack, short climbing chirp |
| bolt_hit_flesh / iron / ground | 6 each | wet hit + sizzle / metal ping + sparks / dirt thud + sinking hiss |
| bolt_pass (new entry) | 5 | a whip that drops as it goes by |
| cartridge_out / in | 5 each | latch, ejecting clack, vented puff / seat, lock, climbing charge hum |
| sleeve_cool (new entry) | 4 | small hisses and ticks of shrinking metal |
| kill_tear / kill_crunch | 6 each | heavy wet tearing / bone and shell crunch, pitched low; serious |
| vehicle_engine (loop) | 3 | real diesel recordings under load + a made engine (firing pulses through the exhaust) |
| vehicle_tracks (loop) | 3 | real tank and tracked-machine recordings + link clatter, a squeal that comes and goes, rumble |
| vehicle_springs | 6 | leaf-spring knock, clank, creak, hull weight |
| wire_cut | 5 | blades, strand twang, barbs dragging |
| spotlight_on | 4 | breaker clunk, arc strike, lamp hum settling |
| tunnel_burrow | 4 | rumble, earth and gravel ground away, chewing, mandible clicks, stones falling |

- `data/audio.json`: the 18 groups leave "waiting" (the owner's 22:35 note: this branch merges straight in, no board), the five lasers get
  `far` takes, and `bolt_pass` and `sleeve_cool` get entries (B16 4.1 names them; C0 did not lay them out).
- Reels (never played): `E:/Dirtside-data/audio/reels_v012/<group>.wav`, levels in `levels.tsv`, pictures `look_*.png`.

## Checks
- No crash checks (the owner: no crash checks for sounds). Only the format: every file is checked by the script after
  writing (PCM, mono, 48000 Hz, 16-bit); the check was seen failing once on a 44.1 kHz float file. Every bank entry's file
  exists and every audio.json group resolves. The game project compiles (exit 0; no code changed, no new warnings).

## Could not do
- A listening board: not made. The owner's newest note (6 Dec, 22:35) says "Sounds don't go on a listening board ... the
  sound branch merges straight in". The reels are ready if he wants one after all.
- Nobody has listened to these: agents can't. Levels and shapes were checked by measurement and spectrogram only.

## For other tracks
- **lasers W2** (owns PlaySound.cs): play `bolt_pass` when a bolt passes within a few metres of the listener's side, and
  `sleeve_cool` after a burst; play `cartridge_out` / `cartridge_in` on the reload. Far takes need nothing: the mixer
  crossfades by distance. If lasers also adds `bolt_pass` or `sleeve_cool` to audio.json, keep one entry.
- **drive W3**: `vehicle_engine` and `vehicle_tracks` are 4 s seamless loops, pitch them by speed and load; `vehicle_springs`
  on a hard bump.
- **kills W3**: `kill_tear` on a tear (in place of today's hit sound, which its brief kept only "until the board's yes"),
  `kill_crunch` on a crushing or biting beat.
- **defences** (wire): `wire_cut` when wire is cut. **night** (spotlights): `spotlight_on` when a light switches on.
  **bugs** (Tunnel bug): `tunnel_burrow` when it digs in or comes up.
- Nobody plays any of these groups yet (checked: no code names them on v012). Without these calls they are in the bank
  and never heard; the join that merges this branch should check each one is played.

## Please try (the owner)
1. Fire each laser weapon near and from far away: rifle, machine gun, marksman's laser, short gun, pistol.
2. Watch bolts hit a bug, a vehicle and the ground; stand men near a stream of fire.
3. Watch a kill move up close.
4. Drive a vehicle over rough ground; cut wire; switch on a spotlight; watch a Tunnel bug dig.

## Questions for the owner
1. No board was made (your 22:35 note). Do you want one for these anyway before they go in?
2. Any group you don't like: say which and what's wrong; the recipe is changed and re-rendered with one command.

## Review (wave 1)
- Checked: all 116 files are mono 48 kHz 16-bit PCM, peaks between -30 and -1 dBFS, every one is in bank.json; the two
  loops meet cleanly at the seam; every group the brief named has takes, lasers have far takes.
- The board: the brief asked for one, but the owner's newest words (22:35) say sounds don't go on a board and the
  branch merges straight in. Kept as made (no board). Report wording fixed: it said the branch waits for his yes.
- Fixed: `tools/audio/make_takes.py` still made `thump`, `boiler_hiss` and `steam_engine` (C0 left this for this track):
  a rerun would have put the removed alarm-era and steam takes back in the bank. They are gone from the script.
- Added to "For other tracks": who must play kill_tear/kill_crunch, wire_cut, spotlight_on, tunnel_burrow and
  vehicle_springs; no code plays any of the new groups yet.
- No code changed, so no checks run (and none for sounds, the owner's rule).
