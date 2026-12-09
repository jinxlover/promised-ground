# Promised Ground v0.1.5: patch notes

Everything that changed since v0.1.4. The main menu now says **v0.1.5**.

**Start a new game: v0.1.4 saves may not open in v0.1.5.**

## Ray tracing
- **Light is ray traced on cards that can do it.** Sun shadows are traced, so soldiers, bugs, vehicles and flying debris all cast them, sharp at the foot and softer further out.
- **Lamps, fires, blasts and laser bolts cast shadows too.**
- **Light bounces once.** Corners, trenches and the ground under bodies darken more naturally, and fires warm what is near them.
- **It shows most close up:** deeper shadow between men in a trench and under rocks and bodies. From far away it looks much as before.
- **Older cards keep v0.1.4's lighting.** The game checks the card at start. There's no setting.
- If the frame rate drops, the game cuts ray work first, then the picture size.

## Spectate battle
- **New on the main menu: Spectate battle.** One fixed huge battle you watch. It plays the same every time.
- About 600 soldiers hold two dug trench lines. Howitzer and mortar pits stand behind, with Ox tanks and howitzer tanks.
- Eight waves bring 7,500 bugs, flame bugs among them. The first waves reach the trench in the first minutes.
- It starts at dusk and runs through the night.
- Move the camera as in a war. Home goes back behind the line. Pause, speeds from 0.25x to 4x, Restart and Menu are at the top.
- Nothing can be ordered or built.

## First person (press T on a soldier)
- **No more dark bar across the view**, and the key hint no longer runs into the squad boxes.
- **The sights line up.** Aiming (right mouse) looks through the gun's own sights.
- **New, finer guns and arms in first person.** Worn paint and bright steel at the edges, shaded hands, and hands on the grips, the flamer's and launcher's too.
- **Reloading keeps the gun in his hands**, and sprinting carries it low and across.
- **The far land shows** in first person and from the vehicles. Before, nothing past 1,200 m was drawn.
- **Sergeants, flamers, marksmen, short guns, launchers and officers** carry their lasers in the normal view again.
- First person isn't finished. Its look will get more work in a later update.

## Fixes
- Blood and bug juice pools flow correctly. They read the wrong data before.
- With very high ore sliders the New War page could spin forever. It now says no planet can be made with those numbers.
- Vehicles built one after another at a works no longer come out on top of each other and lock together.
