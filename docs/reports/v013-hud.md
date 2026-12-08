# v0.1.3 hud track

Branch `track/v013-hud`, worktree `E:/Dirtside-data/wt/v013-hud`, cut from `v013`. All built in code; never run as a game.

| # | What I did | Only the owner's play can confirm |
|---|---|---|
| 1 | Home is the Headquarters key with the build list open too: it closes the list, chooses the ship and looks at it. In a war Home never falls through to the old battle look at the fighting (`CommandsCamera.cs`, `PlayApp.cs`; test battles keep it). | Home from anywhere, list open or shut. |
| 4 | The top bar is a strip that never scrolls; the mouse wheel over it passes to the camera and zooms (`Ui.cs`: a strip panel takes no wheel and has no scroll). Clicks stay on the buttons. | Wheel over the speed buttons, then click 4x and 16x. |
| 16 | Top bar: one number per good, what can be spent (ship and supply depots), unchanged. A building's label now says "Holds: Iron 76 ..." (its own goods). A mine or works that stood down says just "Enough coal" (no third count). | Whether the three now read clearly. |
| 21 | Every lock from research reads "Needs Research": build list, ship's Make tiles (Construction Vehicle, Officer), works recipes, kits, the rules' refusal, the research tree's own state line. | - |
| 23 | No card follows the pointer while placing. One small line by the ghost: name and price (icons). The full card stays on the build panel (above it, as when resting on a tile). | How it feels while placing. |
| 26, 40 | "L: map" sits just under the minimap's frame, so no mark on the map can cover it. The "Ship" word also steps off the compass. | - |
| 28, 31, 38 | The cause: the Construction Vehicle's four costs ran past its tile into the Clearing squad's. Every tile's price now wraps into as many lines as it needs, each inside the tile (`CostCard.TilePrice`); the tile grows to fit. Build list, ship Make, works and kit tiles all use it. | The Make panel at your window size. |
| 45 | The build list shows one page of twelve at a time, every tile with its letter; Tab (or the page button) shows the next. No new keys, so no clash (the bar's letters R T F G H J Z X C V N M win while it is open, as before). | - |

**Crash checks** (`tests/Dirtside.Tests/V013HudTests.cs`, 4 checks, about 4 s): Home with the list open; Needs Research everywhere; a price inside its tile for 1 to 9 goods at three widths; a letter on every tile of each page. All four were seen failing with their part broken on purpose, then passing. Not checkable without a graphics card: #4 (the real `Ui`), #23 and #26 (drawing only).

**Build:** `Dirtside` and `Dirtside.Tests` build in Debug; no new warnings. The smoke script's build-list step presses page by page.

**View.cs:** not changed. Sim files touched: `BattleSim.War.View.cs` (LockOf), `BattleSim.War.Build.cs` (two refusals), `BattleSim.War.Supply.cs` ("Enough coal", made once; `EnoughSaid` no longer read).

**Questions for the owner**
- #1: with the build list open, Home now also closes the list (the ship is chosen, as Home always does). Say if the list should stay open instead.
- #16: I chose "make each plainly what it is": the bar is what you can spend; a building's label says what it holds; "Enough coal" has no number. The mine still stands down by all coal held anywhere, as before.

## Review
Each item checked against the playtest evidence and the owner's notes. All eight hold up:
- #1: Home reaches `Ship()` with the list open, and in a war `PlayApp` never falls through to the battle's look. Test battles keep it.
- #4: both top-bar panels count as strips (24 high). They never scroll, and the wheel goes on to the camera, which ignores whether the mouse is over a panel. A stale scroll can't stay, because a panel that doesn't overflow is reset to 0 each frame.
- #16: the bar's number is the stores' Ready. That is what `CanPay` spends, apart from ammo in crates, and no price uses ammo.
- #21: every lock goes through `NeedsResearch` or reads "Research". Nowhere else shows `Locked` raw.
- #23: no card by the pointer now. The card of what is in hand sits above the build panel.
- #26 and #40: the hint sits under the minimap frame, which is clear of the squad strip because the strip is centred.
- #28: line breaks are measured with the same widths the row is drawn with.
- #45: one page of twelve, so every tile on the page has its letter.

Fixed in review: HOW TO PLAY said the Tab page line twice. The research tree's colour key said "needs research first" and now says "Needs Research", as #21 asks. Two code comments still said the card follows the pointer. These were text only, so no checks were run; the build is clean.
Left alone: `cards.follow` and `followPicture` in data/interface.json are now unused. They are harmless, and `Ui.CardSpot` still has its v0.1.2 test.
