# v0.3.9 idle nests (issue 38)

The owner: "some households idling and not rejoining others ... They just idle and sit there." Plan: `docs/v039/40-owner-notes.md`, N4.

## The causes, found in the code
1. **The badly wounded lay down for good** (`Holds`, `Battle/BattleSim.Bugs.cs`). A bug under a third of its health breaks off and waits in cover for a Medbug. Every 30 seconds the wait began again, with no end, and a new attack order did not end it. With no Medbug left, the last wounded of a broken nest never moved again. This fits what was seen in Spectate best: nests of 1 to 17, spread over open ground, none moving.
2. **Spectate's nests belong to no place.** The link, going wild, joining up and the calls home all skip a nest without a place. The script (`Press`) sends one on only when its middle gets within 30 m of where it was sent, or its mark falls or moves off. One that stops short got no other word.
3. **In a war, a nest that answered a sting was never called back.** It got an attack order while still counted as at home, and nothing ended that. It stood where the fight ended, and nearly everything that picks nests skips one that is attacking.
4. **Wild nests went for other nests** when nobody of ours was near. That was the old rule.

## What they do now
- **A wounded bug** waits 30 seconds, longer only while a Medbug is at it or coming to it. Then it goes on and does not break off again until its nest's next attack order.
- **A nest nothing reaches or calls back** (`War/BattleSim.War.Strays.cs`, once a second): its middle stays within 15 m for 20 seconds and nobody of it is fighting. Then it joins the nearest nest with room for all of it within 500 m; else it goes for the nearest of ours within 350 m; else it goes home to the nearest place still standing, and is that place's from then on.
- **A nest of the Hive's own**, left over after a sting or an attack, goes home. If few are left it joins another first, now without a Psybug too. If it was stung in the last 20 seconds and somebody of ours is near, it goes for them.
- **A wild nest** does not wait the 20 seconds. It joins, or goes for ours, or heads home. Only a wild nest may join another wild one.
- **Bugs never fight bugs.** The game has one Hive, so there are no rival nests to keep fighting.
- Psybugs, Basket bugs, Builders and Medbugs left alone join or go home; they are not sent to attack.

**Left alone:** nests at their place, asleep, at work, on watch or on patrol; the Great Comb's guards; flights and Verger nests; any nest under a person's order; nests a cheat put down that were never sent anywhere.

## Report lines
- Numbers: `hive.json` `regroup.idle` (20 s) and `regroup.still` (15 m), both on the settings page.
- `JoinNow` is the end of the old `Begin`, split off so both use it. `View.cs`, the protocol and the AI commander: not touched.
- Docs changed to the new rule: `DEMO_TABLE.md`, `TACTICS.md`, `design/DOCTRINE.md`.

## Limits
- The causes come from reading the code. Nobody has watched the idle nests with F12 Thoughts yet, so cause 1 as the main one is a reading, not a measurement.
- "Nearest of ours" is where they truly are, as it already was for wild nests.
- A nest pinned against something it can't get round gets a new order every 20 seconds, but no new way round.

**Saves:** older ones load; the idle clock starts again from the load.
**Checked:** Release build, 0 errors, 18 warnings, as on main. No tests and no game runs (the one crash check comes at issue 43).
**Cost:** one pass over the nests a second; the search for men or a host only for a nest that is idle or wild. Nothing allocated per tick.
