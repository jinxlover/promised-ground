# v0.3.10 comments, bubble (issue 87, C2)

Where a man's words stand, and what gives way. Plan: `docs/v0310/21-comments-plan.md` section 3 and section 8, C2. **Nobody speaks yet:** who says what is **talk** (C3).
What a player can notice now: building labels and squad tags no longer lie under "PAUSED", the saved line, the speed lines, the online chat and its lines, or the panel, boxes and hint of a man driven by hand.

## What is in
| File | What |
|---|---|
| `Play/Labels.Speech.cs` (new) | The bubble: a dark pill with a small tail, one line, over his head; else up and left; else up and right. It picks once and keeps to it |
| `Play/PlayApp.Notices.cs` (new) | Tells the labels where the window's own lines will stand, before the labels are placed |
| `Labels.cs` | Speech is placed last, after all labels are placed and drawn. `KeepWords` keeps the place of loose words |
| `CommandsDraw.cs` | Every ring at a man's feet says where it is. Only comments look at that |
| `DirectHud.cs`, `DirectHud.Sky.cs` | The block at the bottom left, the squad boxes and the hint keep their places. No comment within 240 by 160 points round the sight, nor on the black round a scope |
| `OnlineWarPart.cs`, `PlayApp.App.cs`, `PlayApp.cs`, `SavesApp.cs` | Chat, notices and speed lines: where they stand is now worked out in one place, for keeping and for drawing |
| `data/interface.json` "speech" | The pill's shape: 10 numbers. Letters, reach and times are C1's, in `look.comments` |

- **Nothing moves for a comment:** the labels never see the bubbles, the rings kept for them, or the heads.
- **No room, no words.** A new one needs 3 points clear all round. One that loses its place fades in half of `fadeOut` (0.15 s) and doesn't come back.
- **Never further than `reach`** (26 points) from his head, whatever the numbers say: the distances are shares of it.
- **Under the mouse** it fades to a third. Hover words or Thoughts over the man: his own go at once.
- **Pause** holds what shows and starts nothing. F10 drops everything.

## For talk (C3)
In `Draw`, each frame that comments can show, with `c.Labels`:
1. `Listen(look, share, dt, held)`. `share` is `look.Share(width)`, and 1 in direct control. `dt` by the wall's clock (it is cut at 0.1 s here). `held`: paused. Not called, or share 0: every bubble is gone at once.
2. Read `Spoke`: who of those offered **in the frame before** found room, or `Labels.Nobody`. The bubble is placed after all parts have drawn, so the answer comes one frame later.
3. `Tell(born, head)` for each who speaks. Not told (dead, out of sight, off the list): gone at once. False: it is over, or fading.
4. Only when somebody is to speak: `Mate(at, size)` for heads near him, then `Offer(born, head, text, look.Shows(words), instead)`, the most important first. `instead`: the man whose words give way, but only if this one finds room.
5. `Hush(at, size)`, every frame while anyone speaks: a man who is down, a medic at work.

- `head` is on the window in points, where he is **drawn**, at 2.1 m or lower: as `Commands.Head` and `Where` do it, not `HoverLabel.Where`.
- A man by `Born`. What isn't a man (an aircraft, C4): a number below 0, so it can't be taken for one.
- Limits, gaps, the 3 at once, and the man under a medic sign are all C3's. Here there is room for 16 bubbles and 32 offers.
- Not done here, as Labels knows no men: the man at the far edge of his squad first; only men within 40 m in direct control.

## Report lines (shared files)
- `Labels.cs`: mine. `Overhead.cs`, `View.cs`, `WarView.cs`, `Orders.cs`, `Wire.cs`: not touched. Nothing is sent or saved.
- `DirectPart.cs`: three words in `Draw`, to hand the labels to the HUD. **`DirectPart.Thatch.cs`** has a HUD of its own, so it got the same three places. Neither was on the plan's list.
- `SavesApp.cs`: "Saved" and "Saving..." are drawn after the labels too. Not on the plan's list.
- `InterfaceData.cs` and `interface.json`: the "speech" block. As everything in that file, it has no line on the settings page.
- **hand** (plan 20, 13): `DirectPart.Air.cs` must call `c.Labels.Keep` for its blocks and `c.Labels.Sight` for its sight.

**Checked:** Release build, 0 errors, 18 warnings, as on main. The number check names the same 266 old faults, none about comments. The save check names its one old fault (`s_postsFull`).
**Not run:** tests and the game. Nobody has seen a bubble yet: its look, and whether a squad in hand leaves room often enough, show only in play.
**Cost:** comments off, next to nothing. On, at most 16 small boxes against the places already kept. Nothing is made each frame: the lists are kept and emptied.

## Every new array, and the line that clears it
All are in the window's `Labels`, made anew with each battle or loaded save. None is kept by a slot of a body, squad or building: a man is named by `Born`, which is never used again.

| What | Kept by | Cleared by |
|---|---|---|
| `_bubbles` (16) | place in the list, names a man by `Born` | `Speak`, each frame: over, not told, or off the window, and the rest of the list is wiped; `Silence` when a frame has no `Listen`, and on F10 (`Skip`) |
| `_wishes` (32) | this frame's offers | `Forget`, at the end of each `Speak` and in `Silence` |
| `_hush`, `_mates` | this frame's places | the same |

## For DEV_NOTES
- **What is drawn after `Labels.Draw`** (`PlayApp.Work`: TopLine, the speed lines, the save line, the online part) must say its place in `PlayApp.KeepNotices`, or labels lie under it.
- **`Labels.Keep`** pushes labels away. **`Labels.Hush`** only stops comments. Use Hush for anything that shouldn't move a label.
