# Promised Ground v0.2.1: play as the bugs

Everything that changed since v0.2. The main menu now says **v0.2.1**.

**Start a new game: v0.2 saves may not open in v0.2.1.**

## Play as the bugs
- **New Game has a "Play as" choice: Humans or Bugs.** Pick Bugs and you run the Hive; the computer runs the ship.
- **You win when the human headquarters falls. You lose when the Hive falls.**
- **You make the big choices; the swarm does the work.**
  - You choose where to grow, which households to raise and in which shell, where to found colonies, which buildings to grow, where to dig tunnels and where to attack.
  - Workers, Masons, carrying the dead and the link stay automatic.
- **Households (bug groups) only take orders inside nest range.** Range is the Great Comb's circle and the circle of any standing psy tower.
  - Outside it, a household refuses the order ("Out of reach: no Beadle").
  - **Add a Beadle (a Psybug) to a household** and it takes orders anywhere on the map. Beadles cost goods and walk out to their household.
  - A red line tells you how many households are out of reach.
- **Raising households:** pick the Great Comb or a colony's burrow and raise households in the shell you want (Plain, Iron, Copper, Coal, Stone, Crude, Heavy, or Mixed). They queue, and you can take one back.
- **Founding a colony:** choose a household, press "Found here" and click a field your bugs have found. When the party arrives, its burrow and its psy tower rise together.
- **Growing buildings:** the Grow bar (B) has the bug buildings: dig, sap garden, burrow and psy tower. They grow in range, or near a household that has a Beadle.
- **Tunnels:** choose "Dig" and click where the tunnel should come up.
- **Lessons (the bugs' research):** every body carried home gives points. Open Lessons and pick what to learn next. Each lesson needs the one before it. Smoke is known from the start.
- **The bugs' own screen.** The Hive and colony panels, the household panel, the swarm panel, the bugs' stores on the top bar, the link circles, the small map and the field book all speak in the bugs' own names (Great Comb, Household, Beadle, Sap). The names live in `data/bug_names.json` if you want to change any.
- **The fog works both ways.** As the bugs you only see what your bugs have seen.
- **The difficulty slider sets how quick the computer ship is** when you play the bugs.

## The ship, played by the computer
- When you play the bugs, the computer runs the whole human side. It:
  - builds homes, mines, depots, works and defences;
  - researches;
  - recruits and kits out squads;
  - runs ammunition crates to the front;
  - scouts, defends and attacks.
- It plays by the same rules and delay as a person. It only knows what its men have seen.
- Its numbers are on the War tab of the numbers page, under "The ship when the computer plays it".

## Window modes
- **Graphics now has a Window choice: Windowed, Borderless or Full screen.**
- **F11** switches between a window and the full-screen kind you picked last.
- Your old full-screen choice carries over.

## Known limits
- The bug side is new. Tell me what feels wrong when you play it.
