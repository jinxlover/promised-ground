# Playable build: ORDERS (commands and artillery)
Branch `play/orders`, copy `E:/Dirtside-data/wt/play-orders`.

**Changes to the contracts (`Orders.cs`), both with a default, so nobody else's code breaks:**
- `CopyStakes(order, into, out block)`: where the first shells should fall and the block they fill (it may be drawn to a crowd close by).
- `Firing(group)`: what a battery's order has come to: seconds until the next salvo lands, salvos left, whether somebody watches.
- Body numbers everywhere are `BodyView.Id`.

## What works
- **Every squad and both batteries take orders.** Until then, and after U, the computer commands them. Move, Attack, Hold and Back use the squads' old thinking (cover, taking turns to run, rescue, ammunition). In the open each man looks for a hole or bank near his place. A squad away from the line sees with its own eyes, and bugs it shoots at come for it.
- **The guns.** A drawn block; the first salvo lands together after about 12 s; a second after the lookout has answered; then every 7 s. Loose when nobody sees it, tighter after the first. Short, long, until told. Smoke hides both ways, for one minute a shell.
- **The hands** (`src/Dirtside/Play/Commands.cs`, `CommandsDraw.cs`): everything in the brief, the strip along the bottom, and one line of help that follows what you are doing. Extra: with only guns selected, a right click drops a short one there.

| Keys | |
|---|---|
| Left click, box, double click, Shift | take command |
| Right click | attack there, or go for that bug |
| M then click, H, B, U | move, hold (guns: stop), fall back, back to the computer |
| G then drag; G again | shells; more of them |
| Shift+G then drag | smoke |
| Ctrl+1..9, 1..9 | remember and take groups; twice goes there |

## Numbers for the settings panel
All in `data/battle/weapons.json`: new fields in `howitzer` and `mortar` (`arc` to `danger`), and new sections `fire`, `smoke`, `commands`. Read where used, so a change acts at once. `resupply` 10 s a shell for guns under the player, so they don't run dry for good; 0 turns it off.

## Changed along the way
The battle now has six howitzers and four mortars, as its data file always said. It had five and five.

## Tested
`OrderTests` (same orders, same battle with 1 and 10 threads; squads go and come back; the salvo lands together when the guess said) and `CommandTests` (clicks and drags by script on a real battle).

Also seen once in the real window (hidden, with `play/window` merged in a trial copy): selecting, attacking, aiming, the salvo, smoke and the menu's key page all work. Pictures: `E:/Dirtside-data/play-orders-pics`. Merging with `play/window` gave no conflicts; `play/tuning` touches nearby lines in `BattleData.cs`, `BattleSim.cs` and `State.cs`.

## Not done
Nobody has played it by hand yet. 
Howitzers and mortars are one group each, not gun by gun. Bugs' planning doesn't know about smoke: they lose sight through it, but don't use it. No heat, Walk, Hold fire, numbered points or double salvo (step B of ARTILLERY.md).
