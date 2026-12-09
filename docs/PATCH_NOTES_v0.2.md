# Promised Ground v0.2: major performance fixes

Everything that changed since v0.1.8. The main menu now says **v0.2**.

This update is about speed. The game looks and plays the same as v0.1.8.

**Start a new game: v0.1.8 saves may not open in v0.2.**

## What changed
- **The processor and the graphics card now work at the same time.**
  - Before, the processor prepared a picture, handed it to the card, then sat idle until the card had drawn it. Each picture cost both their times added up.
  - Now the processor prepares the next picture while the card draws this one, so each picture costs only the slower of the two.
- **The ground is cheaper to draw.**
  - The glow of laser bolts in the air is worked out once a frame, instead of again for every pixel of ground, soldier and building.
  - Haze sums that cancelled each other out are gone.
  - Detail too small to see on far ground isn't read any more.
- **With ray tracing on, the old shadow work is skipped.** The game no longer prepares four shadow views that ray tracing doesn't use.
- **An old self-check is gone from play.** Every few seconds the game checked that the war came out the same as a recording. That's no longer needed, and it caused small hitches.

## How much faster
Spectate battle, quality high, picture size 0.76, RTX 3060, 60 Hz screen with V-sync. Before is the same battle measured before this update:

| Moment | Before | v0.2 |
|---|---|---|
| Calm start at dusk | 60 fps | 60 fps |
| First wave under the barrage | 45 fps | 53 fps |
| Trench fight, night falling | 46 fps | 50 fps |
| Night fight | 29 fps | 58 fps |
| Whole line from far off | 27 fps | 60 fps |
| 4x speed | 22 fps | 51 fps |
| Ox tanks drive out | 45 fps | 57 fps |

- The big gains are at 4x speed and where the processor was busy.
- The biggest fights aren't a solid 60 yet. The graphics card still needs a little more than its 16.7 ms there, mostly for smoke lighting and the depth blur. They're next on the list.
- In the "before" runs, the processor was also busy compiling, so the night and far-view numbers there look worse than they really were.

## Good to know
- **Clicks reach the picture one frame later** (about 1/60 of a second), because the processor now runs a picture ahead.
- **The game uses a few more MB of graphics memory** for the extra copies this needs.
