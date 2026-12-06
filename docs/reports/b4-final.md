# b4-final: the last pass of Build 4

Branch `build4`, worktree `E:/Dirtside-data/wt/build4`. 5 December 2026. No agent ran the game. The owner plays it.

## 1. Release build
`dotnet build Dirtside.sln -c Release --no-incremental`: 0 errors and 51 warnings. I checked each warning line with git blame against 837b772. All 51 come from Build 3 or older, so Build 4 added none.

## 2. Crash checks
One run of SaveTests, SettingsTests, SavesTests, B3CrashTests and B4CrashTests: all 15 pass.
New checks:
- `tests/Dirtside.Sim.Tests/B4CrashTests.cs`, war (about 6 s). One small war with all of these at once:
  - a man driven in first person, then over the shoulder, then let go, with his rocket in flight
  - the howitzer tank (aim view) and the Ox, both fired by hand
  - a burst that throws bodies and tears off limbs, and one spot shelled down to the floor
  - pump, boiler, steam engine, small, medium and big poles, an electric mine, a belt, an arm and an electric furnace, plus the hand furnace
  - a tunnel that goes round a working fence and comes up, and probes
  - a squad in a bunker that runs out of ammunition, and its runner bringing a crate
  - a band beside a trench, and a bunker for the commander on its line
  - the war going from quiet to fighting, which is the music's signal

  Then the war is saved, loaded and stepped. I broke it once on purpose (a throw in the belt step) and it failed.
- Same file, small war (about 2 s): workers dig a line, then go home when idle, and riflemen dig beside their engineer. I broke it once (riflemen never dig) and it failed.
- `tests/Dirtside.Tests/B4CrashTests.cs` (about 1 s): T, T, T in a war (first person, over the shoulder, back to commanding) while walking and firing. The real music data starts calm and goes to battle when bugs reach the squad, using the same signal PlayApp uses. I broke it once (the playlist never goes to battle) and it failed.

I also read the Build 4 code changes (152 files) for crash risks: data lookups, `.First` and `!.Value`, switches with no default case, and modulo by counts. I found nothing that crashes. `WarBar` line 122 (`_from!.Value`) is safe, because every path that clears `_from` also clears `_press`. Settings lines: SettingsTests pass.

## 3. Items 1-14 and the owner's answers
| # | What | State | Why |
|---|---|---|---|
| 1 | Direct control, Call to Arms style | Partly | Built: T with three views for soldiers, the gun truck, the howitzer tank and the Ox (WASD, right-click scope, left-click fire). The first-person arms and rifle are boxes. In direct control, things past 1200 m vanish instead of fading. |
| 2 | Howitzer tank | Done | Aim view with rings and range, right-drag moves the view, the gun follows the cursor, it fires only when stopped. |
| 3 | Sound | Done | CC0 packs D3-D7 (credits in `assets/CREDITS.md`), several takes per sound, random pitch and volume. Freesound not used (it needs the owner's account). |
| 4 | Soundtrack | Done | The four songs as OGG (NVorbis), calm songs in turn with fades, battle music when fighting starts, separate Music and Effects sliders. |
| 5 | Shoulder rockets | Done | The rocket flies with a trail, bursts differently by what it hits, and has a back-blast. |
| 6 | Thrown bodies, gore | Done | Bodies thrown, limbs lost, splats, remains shown on carriers, Gore Off/Less/Full. |
| 7 | Ground with a floor | Done | 2.5 m floor, hills wear flat, routes re-planned. |
| 8 | Factory like Factorio | Partly | Built: hand furnace, idle workers go home after 180 s, power (pump, boiler, steam engine, three poles), painted belts, arms, electric mine and furnace. Not built: a hand furnace step in the tutorial, the "Digs iron" label (should say iron ore), iron ore on the resource strip. |
| 9 | Tunnels and sonic fence | Done | Tunnels come up outside rifle range at first and under troops once learnt. A powered fence turns them aside. |
| 10 | Probes before attacks | Done | Based only on what the bugs have seen. |
| 11 | Workers look like workers | Done | Cap, pale smock, tool roll, empty hands. |
| 12 | Shovels and digging | Done | Engineers, riflemen beside their engineer, and workers all dig. |
| 13 | Four Build 3 gaps | Done | Bunker runner (waits only while the bunker is being hit), bands take cover, the commander fills bunkers, the hide key can be rebound. |
| 14 | Old/new switches | Done | Removed: hints.on, --optimisations, --weapons, --animated, --velocity off, the cascade and divisor variables, DIRTSIDE_GORE. None left. The remaining environment variables are developer tools (validation layer, paint scheme, gore demo, test bastions). |
| A | T three views, Fall back on O, I research | Done | Key map: T direct control, O fall back, I research. |
| A | Research tree like Factorio | Partly | Cards, prerequisites, queue. A research loses its progress when another is put first. |
| A | Battle tank (Ox) modelled by us | Partly | The model is approved and in the game, and its ammo belt animates. Its turret is not a separate part in the rules, the crew ride outside, and the three shell kinds and smoke tins are not built. |
| A | Defaults (fires only when stopped, 180 s, 5 s, back-blast on, no Digger bug body, working names) | Done | |

## 4. Docs
- BUILD4_TRY: Build 3 saves won't open (the game refuses them with a reason), Fall back is on O, and a line about this pass.
- CONTROLS: already right (T, O, I, Q, P, hide key).
- PLAN section 1: a line for this pass.
- GAME_BIBLE 8.13: rows for the rocket in flight and the belt wreck.

## Questions for the owner
None new.
