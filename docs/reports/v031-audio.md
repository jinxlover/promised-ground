# v0.3.1 audio track (plan 04, plus the sound hooks of 06 and 07)

Branch `track/v031-audio` in `E:/Dirtside-data/wt/v031-audio`, from `c13d6a56`. Status: **done**. Build: Release, 0 errors, no new warnings.
No tests written or run, the game not run, nothing downloaded.

## What changed
- **Cooldowns (plan 04).** Each take now rests after it plays (`takeCooldown`), and a sound won't play again near the same place
  until its `cooldown` has passed. When every take still rests, a `mustPlay` sound (deaths, kill crunch, the charge's warning, a
  limb bitten off, a rifle snapped, a truck going over) plays the take that rested longest; any other plays nothing.
  "Near the same place" is the merge reach (`voices.mergeMetres`, or `mergeShare` of the distance to the ears).
  First numbers (data/audio.json, the owner tunes them): chitter 4 s / takes 8 s; hit_bug 0.25 / 2; bug_death 0.5 / 2;
  kill_tear and kill_crunch 2 / 2; tunnel_burrow 3 / 2. `swarm.chitterPerSecond` 6 -> 3.
- **The new hooks (contract 5.4)**, from acts and happenings only: Medbug spit (Salve) and climb-on (Board); a big bug's brace
  rumble (the chitter within 20 m goes quiet while it braces), footfalls by its real pace, men struck, skid; maul bites and
  shakes; Blade bug slash and rip; Biter snip; rifle snapped (part 0); truck tipping past its side or roof, and a scrape loop
  while it slides. At gore Off the tearing sounds play hit_body.
- **Wired at last:** `kill_tear` (a part a bug tears off one of ours), `kill_crunch` (a kill move's kill beat), `tunnel_burrow`
  (the Tunnel bug going under or coming up). These already had approved takes, so they play now.
- **14 new sounds, 64 takes**, made with the forge from synthesis and CC0 recordings already on the PC. All 14 sit in
  data/audio.json "waiting" (silent) until the owner's votes.

## Review fixes
- **kill_crunch no longer plays for men who burn to death.** A man killed by fire is given the solo Burning move, which counted as a
  bug's kill move. Now only moves a bug makes count.
- **Online guests hear sounds that start when an act begins** (charge rumble, skid, Medbug climb, slash, snip, first footfall and
  shake). The guest gets bodies two ticks at a time; it now hears an act begun anywhere in the frame once, on the frame's tick.
  **Online file touched:** `src/Dirtside/Net/RemoteWar.Read.cs` gains `FreshSeconds` (read only by the sounds; nothing sent changes).
- Three numbers moved from code to data/audio.json hooks: `scrapeLeastDb` -18, `tipFrom` 0.05, `tipRoof` 3.08.
- The board's scratch folder removed; make_board.py now clears it after itself.
- **For the owner when tuning:** a take's rest counts across the whole battle. bug_chitter (6 takes, 8 s rest) can play at most
  0.75 a second anywhere, so `chitterPerSecond` 3 does not bite; hit_bug (6 takes, 2 s) at most 3 a second. Shorten
  `takeCooldown` if they come too seldom. Left as plan 04 set them.

## Files
- `src/Dirtside/Audio/`: ShuffleBag.cs (rest test), Rests.cs (new: the per-sound cooldown ring), Mixer.cs, AudioData.cs, SoundTable.cs.
- `src/Dirtside/Play/`: PlaySound.cs (the hooks), PlayBugSound.cs (chitter cooldown, brace hush).
- `src/Dirtside/Net/RemoteWar.Read.cs`: `FreshSeconds` (review fix).
- `data/audio.json`; `tools/audio/forge_v031.py`, `tools/audio/apply_v031.py`, `tools/audio/README.md`.
- No View.cs / SideView.cs / WarView.cs changes. Nothing allocated per tick or per sound (fixed arrays).

## The listening board
Artifact "New sounds for v0.3.1" (https://claude.ai/artifact/SYXoseMAdD4GkzsNSNB63w), made by
`E:/Dirtside-data/v031-prep/soundboard/make_board.py`. After the vote: save it as votes.json there and run
`python -P tools/audio/apply_v031.py . --votes E:/Dirtside-data/v031-prep/soundboard/votes.json`, then build. No crash check for sounds.

## Needs the owner
- Vote on the board. Until then the 14 new sounds are silent.
- Plan 04's question: if a bug sound still sounds wrong (not just too often) after the cooldowns, name it and it gets new takes.
