# v0.3.5 track: orders (C10 Fire here, C11 Crew it again, C12 Plug)

Worktree `E:/Dirtside-data/wt/v035-orders`, branch `track/v035-orders`, from `9b10f077`. Plan: `E:/Dirtside-data/v035-prep/plan-v035-orders.md`; the contract wins on names.
Release build: 0 errors, 22 old warnings. No tests written or run, the game not run.

## Done
- **C10 Fire here.** Ctrl+right-click on the ground with rifle squads in hand: badge "Fire here", one FireAt per rifle squad. Their riflemen, leader and gunner fire at the spot by
  the sergeant's suppressing fire (`War/BattleSim.War.FireHere.cs`, small hooks in `Sergeant.cs` Suppress/Suppressing/SuppressAt/SergeantSize). Card word "Firing here", a small
  orange cross at the spot (`CommandsDraw.cs`, from GroupInfo.FireX/Z). Ends on time (fireHere.seconds), on a bug seen within fireHere.near, on any move/stop/hold/back order; paused by Hold fire.
  Keys page line added.
- **C11 Crew it again.** Button on a silent Sky gun's or Gun nest's panel (`Play/WarPanels.Recrew.cs`, icon `order.recrew`). Rules in `War/BattleSim.War.Recrew.cs` and `Posts.cs`:
  pays recrew.food a man, needs room under the cap; the new crew stands at the ship's side nearest the gun and runs there (recrew.walk); word "Crew coming". The computer crews
  again instead of tearing down (takes down only with no room under the cap).
- **C12 Plug.** Call row offered (canCall dropped). `War/BattleSim.War.Plug.cs`: a small blast, the ground heaves, every bug hole in the radius is blown in, a tunnel being dug under
  it is brought down, a Pit bug lying in wait or going under there is buried. Danger ring as a shelling. The computer calls it on a known hole within humanAi.plugNear of its buildings.
  Model `round_orbit_plug` (`tools/blender/war/build_orbit.py`, LOD0 2844 / LOD1 972 tris, asset check ok), drawn by `FxRounds.cs`; icon `call.plug`.
- GAME_BIBLE 8.51 filled (before modelling); CONTROLS 1k.4; `tools/release_needs.d/v035-orders.txt`.

## Choices and reasons
- Refused for population: the game's own word "Needs homes", not the plan's "No room for more people" (one word for one rule).
- A new crew never overwrites a body still lying at the post (it would vanish): it takes a free post's places and the gun moves to that post; with none free it waits, paid,
  "Crew coming", and the food comes back if the gun falls first.
- Plug blows holes in by the explosives path (`Wreck`, BlownIn's crater; pairs cut by the tunnels' own step with tunnel.crushed), so `BugRules.cs` (siege's) is not edited.
- A tunnel being dug under the circle: dies by tunnel.crushed, else turns back (the rule a blown hole already uses).
- Fire here: bugs seen beyond fireHere.near don't end it (men with a bug shoot it, the rest keep firing at the spot). A Shift-queued order ends it when its turn comes; any fall-back ends it, the automatic ones too (gas at a port, a squad giving ground).
- The bore charge has no glow (plan), keeps the pale orbit streak. No new sounds: the blast and the heave are existing ones.
- Fire here is not used by the computer players: their squads are the AI commander's (parked by ruling).

## Outside my files (minimal hunks)
- `Play/Commands.cs`: one statement, `_ctrl = input.Ctrl;` beside `_alt` (Hover has no input).
- View: no change to View.cs/WarView.cs/SideView.cs. GroupInfo.FireX/FireZ (contract field) is now filled through the FireHereAt hook.
- After review: `Battle/BattleSim.Hands.cs` Obey, one line (FireHereObeyed: a queued order ends Fire here at its turn); `Battle/BattleSim.Squads.cs` Give, one statement (a fall-back ends it);
  `Battle/BattleSim.Bands.cs` BandInfo (a band's card gets the orange cross from its first member firing here).

## Review fixes (all five findings taken)
1. Fire here now ends on a Shift-queued order at its turn (Obey) and on every fall-back (Give), as CONTROLS 1k.4 says.
2. Bands get the orange cross (BandInfo fills FireX/FireZ).
3. Crew it again shows its food price beside the button (recrew.food x the post's crew; host's numbers, or the data files on a guest).
4. "Still crewed" removed: the button only shows on a silent gun, so a crewed post now ignores a stale press quietly.
5. A gun moved to a free post skips the old post for the rest of that tick.
Build after the fixes: 0 errors, 22 old warnings.

## For the joiner and the lead
- `make_icons.py --check` now misses only siege's and raid's cards. Remake the sheet after the last join.
- Crash check: Ctrl+right-click two squads then move; kill a Gun nest's crew and press Crew it again (also once while the dead still lie); Plug on a bug hole, on a digging tunnel's head,
  on empty ground; a war as the bugs so the ship's computer calls Plug and re-crews.
