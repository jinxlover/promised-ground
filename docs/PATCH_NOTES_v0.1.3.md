# Promised Ground v0.1.3: patch notes

Everything that changed since v0.1.2. The main menu now says **v0.1.3**. This update fixes what the v0.1.2 playtest found, and makes the game draw faster.

**Start a new game: v0.1.2 saves may not open in v0.1.3.**

## Controls and the screen
- **Home always goes to the ship** in a war, even with the build list open (it closes the list).
- **The top bar stays put.** The mouse wheel over the speed buttons zooms the camera instead of scrolling the bar away.
- **Clicking a transport's sign on the map selects it.** Twice follows it. Shift adds, Ctrl takes every one on screen.
- **A Warren can be clicked.** Its panel shows its health, rooms cleared and the floor shown. PageUp / PageDown step its floors.
- **North is up** when a war starts, the same way as the New Game map and the minimap.
- **The build list shows one page of twelve**, every tile with its key. Tab shows the next page.
- **No card follows the pointer while placing.** One small line by the ghost gives its name and price. The full card stays on the build panel.
- **Prices fit their tiles.** Long prices wrap onto more lines instead of running into the next tile (the Clearing squad and the Construction Vehicle).
- **"L: map" sits under the minimap**, so the Ship mark never covers it.
- **No stray lines across the New Game map.**

## Words
- **Every research lock says "Needs Research".**
- **One number per good** on the top bar: what you can spend. A building's label says what it holds. A mine or works that stopped says just "Enough coal".
- **No counts on squad tags.** "11 left" is gone.
- **Artillery aim is one short line:** "12 s", "12 s, unseen", "Next", or "Ours inside". The circle is narrow wherever we see the enemy.
- **Order lines stay short** close in, and end at the target. Squad tags stay by their men.
- **Trench card:** just its name, and the time for the piece being drawn. Trenches and banks show no health.
- **"About to open fire" goes away** once the squad is firing.
- **A bug that is fighting or being shot says "Fighting"**, not "Resting".
- **Get crate on an empty depot says "Depot empty"** (or why else it can't fetch), and nothing is sent.

## Orders and soldiers
- **Many squads, one click: they form the chosen formation.** Line: one line across. Column: one column, the squad furthest ahead in front. Ring: one ring round the spot. Their paths don't cross.
- **Join with too many men makes squads of 60**, and one more with the rest. It is never refused for size.
- **Idle squads defend the base.** A rifle squad standing idle goes for bugs seen in the base, or bugs that struck our people, then walks back when it is quiet. Squads told Hold (H) stay.
- **Men shoot the bugs their rounds can hurt** first, and a Shield bug's front only when nothing else is there.
- **Nobody perches on a trench's edge.** A man held up on the rim steps down into the trench. A full trench packs closer before anyone stands behind it.
- **Works take the ship's goods.** The ship no longer holds back its first 100 of each ore.

## Looks
- **Our side shows at night.** Our men, vehicles and buildings get a soft cool light and a pale edge. The ground and the bugs stay dark.
- **Lakes are water**, blue near and far, mirroring the sky, with the moon's sheen at night.
- **Lasers are a little dimmer.** By day their glow stays near the beam, so the screen no longer tints red or white. Men firing are lit, not bleached.
- **Smoke has depth**, darker inside and underneath, not flat white blobs.
- **Ore lumps are broken rock**, coal a little glossy. Goods beside a building lie as their own pile, not a row of black boxes.
- **The sight view** (chosen squads) shows the night's cut, with rings for how far they see now and by day.

## Speed
- **Fast time runs beside the drawing**, so 16x and 64x keep the frame rate. If the rules can't keep up, the speed drops and the top bar says the real speed.
- **No freezes from test pictures** or the garbage collector during a battle.
- **Night costs what day costs.** Spotlights and carried crates no longer redraw every shadow each frame; lights that light nothing in view are skipped.
- **Sounds:** the same sound in the same spot joins the one playing, louder, instead of taking a voice. When voices are full, nearer, louder and rarer sounds win.

## How the game draws
- **Sharpness now saves real work.** The game draws the battle smaller and rebuilds the full picture from several frames. At Sharpness 0.77 it looks nearly as sharp as 1.00 and the graphics card does about 30% less work. A new PC starts at 0.77; yours keeps what you set (Settings, Graphics).
- **Smoke never jumps resolution** when it fills the screen.
- **Old and far smoke hangs as haze.** When a cloud fades, or there are too many at once, its smoke lingers as a lit haze that drifts with the wind. Sunlight makes shafts through it; fires and laser bolts light it.
- **Sparks, tracers and flying earth no longer smear** when they move fast.
- **Sharper when the camera pans**, with a better sharpen filter.
- **Cheaper shading in corners and creases.**

## Known
- Swaying grass can shimmer a little.
- Sparks behind thick haze are not dimmed by it.
