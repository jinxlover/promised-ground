# Repair of W1's rules: report

Branch `repair/rules-w1` (from `join/w1`), working copy `E:/Dirtside-data/wt/battle`. Only `src/Dirtside.Sim`, `src/Dirtside.Tool`, `data` and their tests.

## Plan (worst first); ticked when seen working
- [ ] Same seed, same battle: one atomic ticket in the crew of threads, stress test that fails on the old code; hash covers ground and plans
- [ ] Ground: no allocation each tick, no list that grows for ever; allocation test on the country map
- [ ] People find their way round buildings; the tool counts who gets nowhere
- [ ] Bugs: shelled means go, no crowding, real folds in the country, some lines break
- [ ] Every household has a burrow, hidden, with a trail; the dead and those who leave go into it
- [ ] Riders climb down
- [ ] Bug town: works only where they are wanted, finished goods are cleared, trails, mounds made by the rules, one woods and water
- [ ] Human town: landing pod, burial carried, medic walks, no useless machines, guard posts
- [ ] Watch battles and towns again; merge into `join/w1`, build, one capture
