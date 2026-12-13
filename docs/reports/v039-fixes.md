# v0.3.9 report: fixes before the release

A second review of everything new in v0.3.9 found one crash and about eleven smaller faults. Each has its own part: `v039-fix-men.md`, `v039-fix-sites.md`, `v039-fix-picture.md`.

- **The crash:** a medic split off (or merged away) while walking to a man they were to carry stopped the war within a second.
- **In the join:** a Medic team sent to a man forgets its older move; the stretcher's height is measured from the drawn ground at both ends, so it stays right over and inside a trench.

**Crash check** (rules only, no window, then deleted): seen failing with the crash put back, then passed on the real code. It ran three times on the real code, because the first two missed some scenes through mistakes in its own setup. The last run reached every scene asked for, with 26 saves and loads: the two-man stretcher, healing in the yard, the reserve, back to the line, buildings begun on top of men and vehicles, a crate fetched round a wall, sleeping nests woken.

**Drawn once, hidden** (the owner said yes, 12 December 2026), before these fixes: Spectate with F12 and a war, four minutes, no crash.

**Left for later:** with a long wall about 58 m from the depot, a squad's crate team walked to and fro along it and gave up, again and again. Nearer walls are fine. Likely where the long way hands over to the near one, at 60 m (`LongWay`, `War/BattleSim.War.cs`); not proven.
