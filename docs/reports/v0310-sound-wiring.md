# v0.3.10 sound wiring (issue 92)

Our aircraft, what they drop, the strip, the hangars, the Rocket bug and the radio line are heard. Plan 20, 8.6 and `16-sound-pipeline.md` 6 and 7. Branch `upstairs/v0310-wire`, on the mixer, the 88 sounds and main.
**Built and read, never run and never heard.** First numbers only: `data/audio.json`, block `air`, what each does is said there. All 75 rows have a caller, so all 88 sounds (13 rows hold a near and a far one).

| File | What |
|---|---|
| `Play/PlayAirSound.cs` (new) | Everything kept from tick to tick: aircraft, falling loads, missiles, Rocket bugs, hangars, men on ropes |
| `Play/PlayRadioSound.cs` (new) | The radio's clicks, once a frame |
| `Play/PlaySound.cs` | The happenings: shots 11, 22, 29, bursts 22 to 29, smoke cans, the three new fires, a Rocket bug's death |
| `Audio/AirData.cs` (new), `AudioData.cs` | The numbers |
| `Mixer.cs`, `LiveAudio.cs`, `PlaySettings.cs`, `PlayApp.App.cs`, `PlayMenu.cs` | Menu > Sound > **Aircraft**: engines, passes, starts and falls. Their guns and bombs go with Effects |
| `PlayApp.cs` | One line: the sound is told whose side listens and the game's speed |
| `RadioLine.cs` (hand's) | `Refused`: how often Send was pressed and nothing could fly. `Shown`: the line is on the screen now |
| `War/BattleSim.War.Sight.cs` (the rules' fog) | Two lines in `Hides`, see "After the last review" |

## Plan 8.6, line by line
| Moment | Sound | When |
|---|---|---|
| **Sparrow** starts | `sparrow_start` | Its engine is lit: it leaves its bay or its place. The steady sound comes up under it over 8 s |
| stands lit, taxis | `sparrow_idle`, `strip_roll` | While it does. Wheels by speed |
| take-off | `sparrow_takeoff` | The run begins; it goes along with it |
| in the air | `sparrow_engine` near and far | Always, to 2,500 m |
| **pass overhead** | `sparrow_pass_low`, `_high` | Made ready 5.5 s before its nearest moment while it flies straight; the mixer lays the loudest moment on it. Low: under 35 m and within 150 m. Not above 600 m off. Ends when it turns, is hit, or the view goes elsewhere |
| away after the drop | `sparrow_climb` | Its attack is over |
| landing, stopping | `sparrow_land`, `sparrow_stop` | The wheels touch; the engine is shut off (bay, winch, or 4 s parked) |
| **Billygoat, Lifter** fans | `billygoat_` and `lifter_` `start`, `engine`, `pass`, `stop`; `billygoat_idle`; `fan_wash` | As above. A Lifter has no idle of its own: its near sound, 5 dB down and a little lower. Wind under 30 m, within 60 m |
| landing gear | `lifter_touch` | Both kinds, Billygoat 3 dB down |
| **Cannon from the air** | `cannon_air` near and far | One recording is a whole burst: the next after 1.25 s, if it still fires |
| **chin gun**, its turning | `chin_gun`, `chin_gun_turn` | The same, 1.45 s. Turning: within 35 m |
| shells on the ground | `cannon_strikes` | Three a second at most, not one a shell |
| door guns | the squads' machine gun | As before, nothing new |
| **Let go** | `bomb_release` | Each load, three a second at most; only near |
| falling | `bomb_fall` | The last 2.2 s of bombs, fire bombs and the big bomb, one in 0.7 s |
| **Bombs** | `bomb_burst` | Each. A whole load in a wreck: 3 dB louder, with `earth_rain` |
| **small bombs** | `bomblets` | One crackle for all that fall together |
| **fire bombs** | `fire_bomb`, then `fire_strip` | Each burst; one sound for the whole line of fire |
| **smoke** | `smoke_load_pop`, then `smoke_run` | Each tin (not `smoke_pop`); one hiss for all |
| **rockets** | `rocket_leave`, `rocket_fly`, `rocket_burst` | Each leaves and bursts; four heard flying at once. **The flight ends on its own Blast, What 27** |
| **Big bomb**: thud, held breath, burst | `big_bomb_thud`, nothing new within 250 m for 2.5 s, `big_bomb`, `earth_rain` | |
| **Engine going out** | `craft_hit`, `sparrow_hurt` | Each hit of 1.5 in 100 or more; coughing with the engine out or under half health |
| on fire in the air | `craft_burn` | Under 0.3 health, louder while it falls |
| **the fall** | `sparrow_fall`, `fans_fall` | Goes along with it, cut as the crash gets here |
| **the crash**, the wreck | `craft_crash`, `wreck_burn`, `wreck_settle` | Where it struck; its fire for as long as it burns; iron ticking now and then for 90 s. Lost while it stood: `craft_hit` |
| **Clinker** | `clinker_drop` | Each box. Where it lands: the fire we have |
| Ropes, doors, ramp | `lifter_door`, `rope_out`, `rope_slide`, `rope_land`, `lifter_ramp` | Doors before and after; each man who slides and lands; ramp down and up |
| Crates, stretchers out | `cargo_set` | Each |
| **Rocket bug** digging in, stalk rising | `aabug_dig`, `aabug_rise` | One the viewer's side sees |
| the launch | `aabug_launch` | Where the viewer's side watches; unwatched, at its mark on the map when our side knows of it (its target's crew saw it, a Mast heard it) |
| at rest, growing, dying | `aabug_idle`, `aabug_grow`, `aabug_death` | The nearest two within 70 m, seen; a missile begun; its death is never lost among the others |
| **the dart** flying, passing, burnt out | `aamissile_fly`, `aamissile_pass`, `aamissile_spent` | Its whine climbs by up to 45 in 100 from 500 m on as it closes on an aircraft. Within 60 m of the ears. When it only falls |
| **the wet hit** | `aa_burst` | Into an engine, also over ground nobody watches; on the ground 6 dB down; its own bladders boiling over 8 dB down |
| **Strip**: planks, winch, trolley | `strip_lay`, `hangar_winch` | A man pinning, every 8 s, 1.5 s apart; while one is drawn in, every 7.5 s; a trolley 6 dB down. Earth and stone: the digging we have |
| Hangar | `hangar_work`, `load_bomb`, `load_belt` | While a bay works; a load hung or taken off; belts or rounds |
| **Radio**: a request | `radio_open`, or `radio_urgent` when a strike is asked for; `radio_bed` once under it | When the line is drawn, never without it, at most one in 2 s |
| sent | `radio_yes` | Sent, or the player drew his own (only with the line on the screen) |
| refused | `radio_no` | Send pressed and nothing can fly, or the war went on 2 s and the rules left it standing |
| unanswered | `radio_close` | The line goes off the air while it is on the screen |

## Limits
- **The nearest three aircraft are heard whole.** Of the rest one of each kind, its far sound only. At most four missiles, four aircraft rockets, two hangars, two breathing bugs, four of each Sparrow pass, two of the others'. What gives way to another while it goes along with something fades.
- **At 4x and faster:** no passes and no small sounds. Engines, guns and bursts as today's trucks and shells; from 8x no engines either. Zoomed out past 600 m: the same.
- **Pause:** the mixer stands still with all it plays. Only the radio is heard, as the line is used there.
- **Fairness:** everything comes from what the viewer's side is shown. Aircraft: `CopyCraft`, which shows the bugs only those they see. Happenings: after `Hides`. Missiles: only where somebody watches, as they are drawn. An aircraft that leaves the bugs' sight goes without a crash.
- **Online and Spectate** read the same views; nothing new is sent and the protocol stays 9.

## Chosen here
- **What nobody of ours knows of is silent.** `16`, "Fairness", wanted a Rocket bug's rise and launch to play always, as the warning; the job said nothing hidden is given away. So the launch is heard whenever our side knows of it, unwatched at the mark the maps show (a Mast's rough mark: that rough place). Nearly every launch at an aircraft is seen by its crew. The rise is heard only when it is seen. `16` says so now. **The lead may want it otherwise.**
- A pass and the steady engine would be heard twice: the engine steps back 8 dB meanwhile, a decibel a tick.
- `craft_crash` for one that is gone from the air in a single tick as well.

## Left
1. **The ship's own bombing craft stay silent.** No sound was made for them and the issue names none.
2. **How loud, how frequent, how repeated:** nobody has heard it. `--audio-mix` can't tell (see "Checked"), so it is the owner's to judge by playing. All of it is in `data/audio.json`: a sound's own `db`, and the block `air`.
3. A bomb's whistle starts at its landing place. One that leaves lower than about 20 m starts late, part way in.
4. Whether two men pinning planks, or four tins, are too much is for the owner's ears.

## After the last review
Main was merged in (asks, picture, medics' lifter). `PlayRadioSound.cs` was read against asks (84): a request goes Asking, then Sent or Answered, at the next whole second Over; the last one stays in `AskNow`. Both ways give the click they should, also when a guest only sees Over.

| Finding | Done |
|---|---|
| A pass goes on at full after the view jumped | Fixed: `Looks`. Where the view was follows it within half a second, as jumps are eased over some ticks; more than `passJump` (150 m) between the two ends all passes, and the aircraft may make new ones at once |
| 24 places for sounds that go along | Fixed: 96, and with none free the furthest gun burst gives way. A burst that was refused no longer keeps the gun silent |
| Aircraft at 0 still ducks | Fixed in `Mixer.cs` |
| Radio clicks without a line | Fixed: `RadioLine.Shown`. Map open, interface hidden, menu: silent, and the click comes when the line first shows. First shown when off the air already: no click |
| Far aircraft dulled twice | Fixed: the far take stays in the far place, full at every distance |
| A missile's hit on our own aircraft silent over unwatched ground | Fixed in the rules' `Hides`, so the picture shows its steam there too, and an online guest gets both |
| Rocket bug's warning | The launch: yes, when our side knows. The rise: no. See "Chosen here" |
| `aabug_grow` twice | Fixed: only when one begins |
| A paused guest hears "refused" | Fixed: only when the war itself went on for 2 s |
| A crashed aircraft's fire tells the bug player where | Fixed in `Hides`: a fire that is nobody's (a wreck, a burning building, fallen clinker) is hidden from the bugs' side where no bug watches. Not with `ours: true`: that would also wake nests and burn their works as an attack of ours. As with fire bombs, bugs that come there later don't see flames that began before |

## After the review of the whole release
- **A pass ends when its aircraft turns** (`passes.turned`, degrees) or its moment slips by more than `passes.slips` seconds: braking for a drop doesn't end it. When the mixer ends one by itself, its aircraft hears of it (`Sounding`) and its steady engine comes up again.
- **Aircraft on fans begin no pass while they brake or land,** and one that will stop before its nearest point takes its pass back.
- **A tin's hiss ends when an aircraft's fans blow its cloud away.**

## Every kept array, and the line that clears it
All of them are emptied by `PlayAirSound.Forget`, which `Hearing.StopAll` calls when the battle is another one (asked by reference each tick, also for a save that is further on) or its clock went back. And before that:

| Array | Kept by | Cleared by |
|---|---|---|
| `_p` (64) | aircraft's Number | `Planes`: `default` in the tick it isn't in the list; written whole (`new Plane`) when a place is taken |
| `_going` (96) | recording on its way | `Along` at its end; `Cut` when its aircraft falls, is hit or is gone; `CutAll` at 4x; `Looks`, passes, when the view jumps; a gun's is written over when none is free |
| `_darts` (16) | missile's Serial, never used again | `Rounds`: not in the list, or where nobody watches |
| `_bugs` (8) | body's Id | `End`: not seen this tick |
| `_acts` (24) | body's Id | `End`: he does something else, or is far off |
| `_sheds` (32) | hangar's Number | `Hangars`: it isn't there |
| `_cans` (64) | a place | `FromCan` as it opens; written over, the oldest first; read only within half a second of its landing |
| `_settling`, `_down`, `_crackles`, `_lost` (8 each), `_held` | a place and a time | their time is over; written over, the oldest first |
| `_near`, `_breathing` and what goes with them, `_marks` (16) | one tick | filled again each tick |
| `_marksSeen`, `_looked`, `_jumped` | alone | `Forget` |
| `_fireIs`, `_fireMany` (`PlaySound`, beside the old fires) | a fire's place | `AddFire` writes both; `StopAll` |
| `_tins` (64, `PlaySound`) | a tin's place and time; names a fire's place | `BlownAway`; `AddFire` when that fire's place is used again; the oldest is written over; `StopAll` |
| `_rocketFrom` (was `_rocketSower`) | a rocket's place | `Rocket` writes it; read only while `_rocketOn` |
| `_number`, `_said`, `_refused`, `_shown`, `_pressed`, `_sending`, `_sentAt` (`PlayRadioSound`) | the request | `Frame`: another battle |
| The four `LoopSet`s | aircraft, missile, bug, hangar | `LoopSet.End`: not wanted this tick |

## Checked
Release build, with main merged in: 0 errors, 18 warnings, as on main. Nothing is made per tick, frame or sound, by reading. `--audio-mix` read the bank and the new block without complaint, then stopped: this worktree has no `assets/volumes` (1.6 GB, not in git). That mix is the old film scene and holds none of these sounds, so no new level was measured. **Not run:** the game, tests, anything online.

## For DEV_NOTES
- The lines under "Sound" there.
