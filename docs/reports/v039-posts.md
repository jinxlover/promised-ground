# v0.3.9 report: v039-posts (issue 35: manning defences, going for seen bugs)

Plan: `docs/v039/plan-v039-posts.md`. Nothing here has been seen in play: Release build only (0 errors, 18 warnings, as on main). No tests and no game runs, as the plan says.

## What it does now
- **A rifle squad mans a crewless Gun nest (Q4, owner A).** Right-click a nest with no crew: the squad takes cover round it and one man, a machine gunner if it has one, else a rifleman, fires the gun. He goes down: the next one takes it within a second. It ends when the crew is back, the nest falls or the squad is sent elsewhere. A crewed nest is a plain move, as before. Sky guns stay with their own crews.
- **Idle squads man empty defences when bugs come near (Q14).** A bug within 120 m: they take the nearest empty bunker, gun tower, Gun nest or free stretch of wall within 40 m, at least 15 m from another squad on the wall. After 30 s of calm they walk back to where they stood. Squads told Hold, on patrol, with queued orders, already in a trench, on a step or in a building stay put. Hold-fire squads may man; they don't shoot until attacked, at the nest's gun too.
- **Idle squads go for bugs they can see (Q6).** With nothing in its opening range, a squad goes for the nearest bug it sees outside the base, to just short of its opening range, then walks back after 20 s of quiet. Not after flyers, not into more than 1.5 bugs a man within 30 m, never more than 110 m from where it stood. With 45 m of shooting distance that reaches bugs about 155 m out, which is all they can see (150 m).
- Idle squads still walk into cover with no bugs near (owner B), unchanged.

## Changed from the plan, and why
- **How it knows the squad was sent elsewhere.** The plan compared `Squad.Since`, but that also changes when a squad arrives, so manning would have ended on arrival. It compares where the squad was sent (`GoX`, `GoZ`) instead.
- **The gun's belts are kept by squad, not in the man's own magazines.** His magazines are matched to his pack once a second, so belts there would have thrown his cartridges away. The belts are in his hands only while he works the gun.
- **An empty nest** means no fit crewman at all, not just none at the gun; otherwise a squad would jump in each time a crewman fetches cartridges.
- A squad put on a nest by hand doesn't leave it for the base's defence or for better cover.
- A squad defending the base doesn't start its walk home while it is shooting or has bugs in its opening range.
- The nest's card counts the rifle squad's man as crew and says "No cartridges near" when the gun is dry, not "No crew".

## One line outside this track's files
`War/BattleSim.War.Intent.cs`, from the review of the orders pull request: a single man told alone to hold fire now answers an attack on his squad. The orders report already said so, but the code only looked at the whole squad's switch.

## Known effects
- A nest manned by riflemen isn't resupplied: nobody runs for cartridges. It fires what the post and its stack hold.
- A nest order queued with Shift is a plain move when its turn comes.
- Several separate squads sent at once are spread out, so only one whose own spot falls on the nest mans it. One squad or a band works.
- T (direct control) on the man at the gun drives the man, not the gun.

## Saves
By squad, saved: where manning sent it, its calm clock, the gunner, the belts. An old save loads with nobody manning anything.

## Cost
Once a second, one thread: our buildings are looked through only when an idle squad has a bug near, into at most 128 defences. Seen bugs: each squad's own list (64 at most), twice. The man at the gun costs what a crew gunner costs. Nothing is allocated per tick.

## For the crash check at the join
The list is in the plan ("What the one crash check must exercise").
