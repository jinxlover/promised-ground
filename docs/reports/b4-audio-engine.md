# b4-audio-engine: report

Track `track/b4-audio-engine`, worktree `E:/Dirtside-data/wt/b4-audio-engine`, cut from build4 (52eae98). Items 3 and 4 (sound engine, soundtrack).
Plan M steps 3-6, 9, 11 (section 4 rebuilt as a playlist, Z4 2.2), check-M. The game was never run; nothing was played aloud.

## Done
- **Soundtrack (item 4).** The owner's 4 WAVs (170 MB) are OGG Vorbis q6, 48 kHz stereo in `assets/music/` (calm_01-03, battle_01; 18 MB).
  NVorbis 0.10.5 (approved) reads them a block at a time on the sound thread, never whole (`Audio/MusicPlayer.cs`, `OggSong`).
  `Audio/Playlist.cs`: calm songs in turn, 6 s cross-fades; the battle song comes in when the war stops being quiet (`Quiet(out why)`;
  outside a war: shots or blasts in the last 5 s); calm returns after 30 s of quiet; a battle song ending mid-fight cross-fades into its
  own start; the main menu plays calm songs only, at menuDb -18; in the game musicDb -14; per-song trim (battle -1 dB); music ducks
  3 dB under big blasts; music plays on through pause and the Esc menu. A missing or damaged song is named on the console and skipped.
- **Two sliders**: Sound page has "Effects" (`PlaySettings.Volume`) and "Music" (`PlaySettings.MusicVolume`, 0.6 usual).
- **Numbers in data**: every sound number left `SoundTable.cs` for `data/audio.json` (live sounds, the film viewer's table under
  "scene", categories incl. bugs/ui/music, master, menu duck 0.45, voices 64/32, noRepeat, duck, music). Built into the program
  (EmbeddedResource) because the packer ships only data/battle and data/paint; a data/audio.json beside the assets wins. Bad file:
  a clear message naming the row (`Audio/AudioData.cs`).
- **Fallbacks, automatic per sound**: each live sound plays its own takes when the bank has them, else its `fallback` (today's sound),
  never a setting. With no takes and no fallback it is silent until the sounds track adds them (console lists them at start).
- **Mixer**: shuffle bag per group (never the last 2), pitch in semitones and level in dB ranges, layers (each take picked on its own,
  ending with their sound), priority classes (0 never gives way ... 4 first), live loops by handle (`StartLoop/MoveLoop/StopLoop`,
  fade by `fadeOut`), ducking bus (blast >= 1 kg within 150 m: debris, footsteps, small arms, bugs -6 dB, coming back one after another),
  pooled cues and voices, no LINQ in Render/MakeRoom. PlaySound reuses its own cues; the mixer copies them.
- `tools/release_needs.txt` lists the four songs.

## Not done / left for others
- Silent until takes come (sounds track, wave 2): shell_flight, bug_chitter, bug_death, bug_swarm, link_tone, glue_spray, glue_splash,
  fuel_burst, human_death, built_ours, built_theirs, alarm, horn, research, ui_click, ui_order, distant_battle, thump, heave, dig, belt,
  steam_engine, pump, body_thud. Hooking those events is M 7, 8, 10, 12 (sounds track). Menu line "The bugs have no sounds yet." left for it.
- No music on the loading screen before the first battle behind the menu is shown (the sound starts with it).

## Files outside my list
- `NuGet.config`: NVorbis added to the allowlist (restore refuses it otherwise). No other package came with it.
- Joints: none changed.

## Checks (tests/Dirtside.Tests/AudioTests.cs; run through tools/run.py; each seen failing once)
| Check | How it was broken |
|---|---|
| audio.json loads, fallbacks are in the bank, bad JSON / wrong value / wrong category give clear messages | number check removed |
| shuffle bag never repeats the last 2 over 10,000 picks (2, 3, 4, 6 takes) | avoid set to 0 |
| OGG reader: missing and damaged files give messages; a real song streams; a player with no songs is silent and says so | missing-file check removed |
| playlist: calm, battle on fighting, own restart, calm after 30 s quiet, in turn, menu calm, bad song skipped | fighting ignored |
| live sounds + loops by handle allocate nothing after warm-up; a loop stops by handle; a blast ducks | failed for real first (Enum.ToString in duck slot, 160 B/tick), fixed |
All 5 pass. Solution builds with no new warnings.

## Please try this in the game
1. Start the game: the calm music fades in under the main menu, quiet.
2. Esc > Sound: move "Music" to 0 and back; move "Effects": the music should not change.
3. Start a war and wait: calm songs follow one another with a slow cross-fade, no gaps or clicks.
4. Let the bugs reach your men: the battle song comes in within a moment. Win the fight and wait 30 s: calm comes back.
5. Fire artillery near where you look: the music and small sounds dip briefly under the big blasts.
6. Is the music level right for you? It should sit under the battle, never over it.

## Questions for the owner
- Music level: -14 dB in the game, -18 on the menu, battle song 1 dB lower than the calm ones. Change in data/audio.json "music" if wanted.
- "Battle begins" read as the war's own "not quiet" (fighting, or the enemy near our people), the same signal that stops fast-forward.

## Review (wave 1, adversarial read)
Read the whole diff against build4. Found and fixed three real defects; the rest holds (playlist, cross-fades, own-restart,
streaming, pooled cues/voices, shuffle bag, ducking, sliders, fallbacks, release_needs, no old/new switch).
- **Battle music stuck on after a new battle.** `PlaySound` lives across battles but the battle clock starts again at 0, so the
  last battle's "fought at" time sat in the future and the soundtrack thought it was fighting for minutes. Now a clock that went
  back forgets it. The 5 s window was a number in code: now `music.fightingWithin` in data/audio.json.
- **Two numbers for the music's level.** `categories.music.db` (-14) did nothing; only `music.musicDb` was used. The category row
  is gone and is taken from `music.musicDb`, so there is one number to change.
- **Lost dirt after a blast.** The falling-dirt sound was skipped whenever `debris_dirt` takes existed, even if the blast itself
  was still on its fallback (which plays no layers). Now it is skipped only when the blast really plays its layers.
Checks: the audio.json check also asserts the music level and fightingWithin come from data (seen failing once with the
value changed); the five audio checks pass.
