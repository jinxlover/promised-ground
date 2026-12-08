# Promised Ground v0.1.4: patch notes

Everything that changed since v0.1.3. The main menu now says **v0.1.4**. This update fixes what the v0.1.3 playtest found.

**Start a new game: v0.1.3 saves may not open in v0.1.4.**

## Goods and labourers
- **One shared stock.** Iron ore, iron, copper, coal, food, steel and the guns are one stock across the ship and every supply depot linked to it. A depot is linked when its area of influence touches the ship's or another linked depot's.
- **Every good has its own room.** The ship gives some, each linked depot adds more. One good can no longer fill the base.
- **The ship takes goods in.** Labourers carry mine, farm and pile goods to the nearest linked store, the ship included.
- **Works and furnaces draw straight from the stock.** Nothing is carried to them, but they still need their crew. One outside the network says "Not connected". Ammunition is carried to the depots as before.
- **A linked depot that falls loses nothing.** Its goods stay in the stock; only the room drops. Goods over the room stay until spent.
- **A depot that isn't linked** keeps its own small stock, and joins the shared stock when it is linked again.
- **Stuck labourers give up.** A carrier who makes no headway shows "Stuck", drops the job, and takes another or counts as idle. Carriers now walk to their own spot by a building's wall instead of its middle.
- **Top bar: "Labourers free / owned".** The "Idle" count is gone (it counted idle buildings). The next-idle-building key still works.

## Orders and soldiers
- **Many squads clicked onto a dug trench fill it.** They spread along the whole joined trench, round its bends, nearest the click first, out both ways, and their paths don't cross. When it is full, the rest stand behind it.
- **A drag round a bend in a trench** puts everyone in the trench too.
- **Dragged lines no longer clump.** Each man stays near his own spot in the line, whatever cover lies nearby. Squads resting in cover keep their spacing the same way.
- **Engineers keep working.** A team working on its own moves on from job to job across the base, and reaches 180 m (was 150). It never wanders past your area of influence by itself.

## Trenches
- **No floating men.** Men in a trench stand on its floor, always.
- **Trenches are 1.45 m deep** (were 1.7). Standing, a man's head and rifle show over the lip and he fires from there. Crouched, he is hidden.
- **The earth heap beside a trench is lower**, so a man on the floor can see and fire over it.
- **A line being dug** shows its dark ghost only where the earth is not cut yet, and reads 99% until it is really done.
- Trench depth and heap height are on the settings page under War.

## The screen and words
- **Health bars show only while Alt is held**, and only for the groups you have selected. They sit under the white rings and never overlap.
- **Barbed wire and tank traps cards** just say what they do. A line's price shows "/10 m" and its time "/m" beside the icons.
- **Shorter cards everywhere.** Words that repeated a price, count, bar or icon already shown are cut: farm, gun pits, bunker, rifle squad, Engineers, labourers, Construction Vehicle, Clearing squad, map signs and research cards.

## The start
- **The starter kit stands inside your area of influence**, every building whole, mines on the side of their field nearest the ship.
- **A small copper field near the ship, with a copper mine** in the starter kit. The kit lands 24 labourers (was 20) to crew it.

## Look and sound
- **Fire lights its own smoke from inside.** The side of the smoke facing the flames glows orange; deep inside it is dark red, with an uneven flicker.
- **New laser sounds.** Every shot now falls in pitch, like a struck steel wire, with a real gunshot under it for weight. Each gun has its own voice: the pistol quick and light, the rifle a clean zap, the machine gun short and gritty (each shot over before the next), the marksman long and shimmering, the short gun a chopped burst. No more rising whines or rumbling low thumps, so big fights stay clear.
- **Bolt hits.** A bolt on metal now pings; hits on bodies and ground are shorter.
