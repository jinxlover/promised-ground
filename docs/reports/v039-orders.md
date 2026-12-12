# v0.3.9 report: v039-orders (issue 34: orders as intent)

Plan: `docs/v039/plan-v039-orders.md`. Nothing here has been seen in play: Release build only (0 errors, 18 warnings, as on main). No tests and no game runs, as the plan says.

## What it does now
- **Fight through (Q4).** A plain right-click move used to run past or into bugs. Now, when a bug the squad sees bars the way (20 m either side of it), or one of its men was just hurt by a bug, they stop and shoot, and bound if they are under fire. They run on 3 s after the way is clear. The order stays a Move. Card: "Fighting through".
- **Double right-click (Q11)** on a building is now forced too. The two clicks must land within 12 pixels, so two quick orders to two places are two plain orders.
- **Several squads on a wall (Q4).** They keep the one click, and each takes the fire-step places still free. Before, they lined up across the wall.
- **Hold fire answers (Q12, owner H).** Attacked means: a man hurt by a bug, or a bug within 12 m, for this squad or one within 30 m. They then fight freely and go quiet after 10 s of calm. A squad roused only by its neighbour rouses no other. The card's muzzle is hollow while they fire back. A man told alone to hold fire answers with his squad.
- **Back to the line (Q13).** A squad that falls back by itself remembers the player's last order. Landed, nobody running, nerve back, no bugs for 10 s, rested and its runner home: it goes back. If 3 or more bugs we can see are within 40 m of the spot, or the building can't be entered, it waits 60 m short and looks again each second. Card: "Back to the line", "Waiting near".
- **What it remembers:** Move, Attack, Patrol (from its first end), Follow, Entrench, and Stop (as a place). Hold, Back and other work end the memory. Only a person's own orders count, here or online; never the computer player's.

## Changed from the plan, and why
- The neighbours' check runs once a second on one thread, not in each squad's own look. Squads look at the same moment on many threads, so reading each other's stamps there could give two machines different answers. The cost: up to a second's delay.
- Entrench is remembered with the place where it was given. They walk back there first, then dig in.
- A squad sent onto a transport, or carried by one, forgets its order: the place where the truck stood means nothing later.
- A squad told to follow somebody who is gone forgets the order; there is no spot to wait near.
- The state is kept on every member of a band, so it lasts when another squad becomes the head.
- A squad firing at a spot (Fire here) isn't called back while it fires.

## Known effects
- Fire here isn't remembered: it never reaches the hook. The Shift queue isn't kept either.
- An Attack order on a place full of bugs counts as a lost spot, so after falling back they wait 60 m short until fewer than 3 are seen there.
- An order that was forced is forced again on the way back.
- `HurtAt` is a tick stamp that several threads may write; they all write the same number.
- Fight through and Hold fire's answer hold for the computer player's squads too. Vehicles are unchanged.
- The crew of a place they manned: the order is given again with state 3, which posts (issue 35) reads.

## Cost
Per squad every 5 ticks: one pass over the bugs it sees (64 at most). Once a second: Hold-fire squads against all squads, and the squads that fell back. Nothing is allocated per tick.

## For the crash check at the join
The list is in the plan ("What the one crash check must exercise").
