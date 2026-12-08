# v0.1.4 track hud: health bars (note 3), card text (note 6), starter mines (note 5)

Worktree E:/Dirtside-data/wt/v014-hud, branch track/v014-hud (cut from v014). View.cs not touched.

## Note 3: health bars
- Bars show only while Alt is held, only for the groups in hand. No bars from hurt, hover, the strip card or being a vehicle (`Commands.BarShows`).
- Each bar stands under the lowest of its men's white rings (the rings now report their lowest point: `Halo` in CommandsDraw.cs). Bars that would touch are moved down one bar and a gap at a time until none overlap (`Commands.SpreadBars`).
- interface.json rts: `hurt` removed (nothing reads it now); `barGap` 3 added.

## Note 6: card text
- Barbed wire: "Slows what crosses it." Tank traps: "Stops big bugs and vehicles."
- A line's card (wire, traps, bank, trench) shows a small "/10 m" beside its price and "/m" beside its time (a trench being drawn shows its whole time, so no "/m" then). The step comes from builders.lineStep.
- Cut in the sweep (each repeated an icon, number, bar or price already on screen):
  - Farm: "New people cost food." (every make's price shows its food)
  - Howitzer pit / Mortar pit: "Needs a finished howitzer/mortar." (the price shows the gun)
  - Bunker: "firing out of slits" (the picture shows it) -> "Holds one squad."
  - Rifle squad: "Eleven soldiers," -> "One is an engineer." (the card shows population x11)
  - Engineers: "Four people. They build..." -> "Build and mend everything." (x4 shown)
  - Labourers: "Four people for..." -> "Work mines, farms and works." (x4 shown)
  - Construction Vehicle: "Two crew." cut (x2 shown)
  - Clearing squad: "Eight men for clearing buildings." -> "Clears buildings." (x8 shown)
  - Map sign tips: ship and Hive lose their health % (the sign's bar shows it); transports lose their count (the sign shows it); a live bug household loses its bug count (the sign shows it).
- Checked and kept (nothing else on screen shows it): home beds, repair depot "for iron", panel health %, crew counts on labels, "Low on ammo" (the "!" alone doesn't say what is short). data/research.json and recipes.json are the old factory design, not shown in the war.

## Note 5: starter mines
- Every starter-kit building now stands only where a player could build it: its whole footprint inside the influence of what already stands (the ship's, for the mines, which go first). A mine takes the spot on its field nearest the ship that the ground allows. One that can't fit is left out, never placed outside.
- Owner's ask: a small copper field near the ship (planet.json ore_copper `near` 12000, `nearFrom` 100, `nearTo` 135 m; settings line added), east of the ship (away from the Hive and the landing), on flat ground; the kit gets "mine:copper". The proving ground gets one too. The rest of each map is unchanged (own dice).
- Kit labourers 20 -> 24 (a crew for the third mine; the owner's number to change).
- Steep ground can push a mine off the nearest edge of its field (it then takes the nearest flat spot), still whole inside the influence.

## Checks (each seen failing once, broken on purpose)
- V014KitTests (sim): 6 proving grounds + 8 planets: every kit building whole inside the influence; mines on coal, iron and copper. Failed when the inside check was removed.
- V014HudTests: bars only with Alt and in hand (failed when vehicles/hurt showed bars); bars never overlap (failed when not moved); the wire card's words and its "/10 m", "/m" (failed when not drawn).
- Also run once: V012ContractsTests, ChangeTests (settings coverage): pass. Failing on this branch but not from this track: B5ContractsTests.Players_read_inserter_and_supply_depot and V011TextTests.Player_words_name_no_game_and_wait_plainly (settings.json names with "depot", "arm", "waits for" in groups this track didn't touch).
- Build: no new warnings.

## Only the owner's play can confirm
- Bars under the rings look right and stay readable with many groups in hand.
- The copper field's place near the ship, and the kit's layout.
- "/10 m" and "/m" sit well beside the icons.

## Questions for the owner
- The near copper field is placed only by our ship, not by the Hive. Should the Hive get one too?
- Kit labourers raised from 20 to 24 so the copper mine has a crew. Keep?

## Review (v0.1.4 review pass)
- Note 3: checked. Bars only with Alt and only for groups in hand; hurt, hover, strip card and vehicles no longer show one. The rings are drawn (Chosen_) before the bars in the same frame, so the bar uses this frame's rings. SpreadBars only moves bars down and ends with no overlaps (each bar moves past each earlier one at most once). No per-frame allocation. No change needed.
- Note 6: the sweep missed one kind: research cards whose words only repeated the "Opens:" line under them. Cut (data/battle/war.json, research makes): artillery "Unlocks the gun works and the pits.", officers "Unlocks officers at the ship.", listening post "Unlocks the listening post.", Construction Vehicle "Unlocks the Construction Vehicle.", field kit "Unlocks the fitting hall.", repair depot "Unlocks the repair depot.", rocketry "The Sower rocket truck, and rockets.". The research panel now skips an empty line (ResearchTree.cs). Kept: howitzer tank, battle tank, steel (their "Opens:" doesn't say it).
- Note 5: checked KitOne (whole footprint inside the influence, nearest spot to the ship first, left out if none) and the copper field on both map kinds. Fixed: on the proving ground, if none of the 32 spots tried was free, the copper field went on the ship itself; now no field is made then (the kit leaves the mine out, as the owner's rule says).
- Built (no errors). Ran V014KitTests and V014HudTests once after the fixes: pass.
