# b4-tunnels: report

Track b4-tunnels (wave 1), item 9: tunnels, bug holes, breaches, detection. Branch `track/b4-tunnels`, worktree `E:/Dirtside-data/wt/b4-tunnels`, cut from build4 52eae98.

## Done
- **Tunnels (R step 2)**, `War/BattleSim.War.HiveDig.cs`. No digging bug: the nest digs. A nest walks (out of sight) to where it goes down, goes underground whole (held, not dead), and the head digs at `tunnel.speed`. Food is paid up front (`tunnel.food` per 100 m). States: going, digging, heaving, pouring, raid, fallen in.
- **Who tunnels:** each new attack of two nests or more sends `tunnel.share` of its nests (at most `tunnel.perTunnel`; two can ride one tunnel) by tunnel from where the attack gathers, or from a bug hole the Hive still holds nearer (re-use). They are a raid of their own. `DigTunnel(...)` is ready for the probes track (wave 2).
- **Where it comes up (R step 3):** before the lesson "beneath": `tunnel.outside` beyond the reach it knows we have there. That reach is the longest range its bugs were hurt from near there (recorded in `Stung`, `HiveMind.ReachAt`), never less than the longest small-arms reach read from weapons.json (the marksman's 250 m today; `firstReach` is gone from hive.json). After "beneath": with chance `tunnel.underChance` a hole aims at men seen in the last 30 s and the head steers after their footsteps (40 m) until within `tunnel.openWithin`. Its bugs killed after a hole opens count as `BreachLost`, which teaches "beneath".
- **Bug hole (R step 4):** the hole stands as a building the moment the head stops; the ground really rises for `tunnel.warn` seconds and the hole can be shot and shelled; then a crater opens (Earth.Crater, so it obeys the floor) and the family pours out steadily at `tunnel.pour` a second. Brought down: the tunnel falls in, `tunnel.crushed` of those below die (counted as blast kills), the rest come out at home; a bigger crater is left. After `tunnel.lasts` seconds the raid goes home and the hole stays the Hive's.
- **ComesOut** (Bugs.cs): in a war it never sends a nest back underground; it comes out at the open hole, with a free-spot nudge out of buildings.
- **Fence routing (R step 6):** routes round fence bands the Hive knows (follows the fence to its open end, plus `tunnel.clear`); a closed ring makes it come up outside. A band it didn't know (C0's `BandBlocks`, filled by the fence track in wave 5) stops the head; it feels the thumping, knows those posts and digs round. Working posts are heard within `tunnel.heard`.
- **Detection (R step 7):** tremor marks within `tunnel.tremor` of any squad or building of ours (up to `tunnel.tremorBlur` off, moved every 5 s); a listening post hears within `tunnel.postHears` (5 m off, every 2 s). First time: an alarm "The ground is shaking here". `CopyTremors` feeds the map and the picture.
- **Hive-fair:** the two new senses are written into the rule (HiveDig.cs header, one line in HiveHand.cs); F12 thoughts say when it feels footsteps, feels thumping or hears a post. Going down and opening are hive-only decisions that wait `hive.delay` and take a place in the hand limit; no OrderKind added.
- **Picture:** HoleDraw.cs (dark mouth in a ring of earth lumps, ruddy lip on the side they come out; fallen: dark scar; short ground cracks at tremor marks). EffectsPart: dust jumping off heaving ground, a burst and dust cloud when it opens (only where we watch). WarMap: trembling ring at each tremor mark, legend line, hover words. Heave happenings: What = seconds left, From up = it breaks open (for the sounds track).

## Files outside my list (smallest changes)
- `War/Build4Data.cs`: TunnelData loses FirstReach, gains Share, Hole, Lasts. `War/Build4State.cs`: Tunnel struct fields. `data/battle/settings.json`: firstReach line gone, three lines added.
- `War/BattleSim.War.HiveGrow.cs` CountHive: a nest in a tunnel counts for its place (one line). `War/BattleSim.War.HiveHand.cs`: one comment line (the fair rule).
- `Places/WarYard.cs`: skips bug holes (HoleDraw draws them) and disposes HoleDraw. No joint file changed.

## Checks (tests/Dirtside.Sim.Tests/B4TunnelTests.cs), each seen failing once
- Comes up outside reach before "beneath", beside a man after: broken by skipping the pull-back (it came up 25 m off).
- A held nest is not counted dead: broken by not counting held nests in the Hive's count.
- Save mid-tunnel: broken by marking the tunnels unsaved.
- Also run once: SaveTests.EverythingIsSavedOrMarked, the settings-lines check. Solution builds, no new warnings. The game was never run.

## Lines for b4-docs (HOW TO PLAY / BUILD4_TRY)
- "A trembling ring on the map means bugs are digging below. A listening post hears it sharper. Shell a heaving spot before it opens: the tunnel falls in on those inside."

## Please try this in the game
1. Start a war, hold a trench line, wait for an attack. Watch the map for a trembling ring and the alarm "The ground is shaking here".
2. Soon after, the ground heaves and a hole opens just outside rifle range; a whole nest pours out one by one.
3. Shell or mortar the heaving spot or the open hole: it should fall in, fewer bugs come out, a crater is left.
4. F12, "Teach the hive: Coming up beneath". Stand a squad still: some holes now open right under it.
5. Build a listening post near the front: the trembling ring gets smaller and moves less.
6. Say if the game slows with several tunnels digging.

## Questions for the owner
- How often tunnels come: a third of the nests of each attack (at most two per tunnel). Setting `tunnel.share`.
- Tunnels dig at 1.5 m/s from where the attack gathers (800 m out), so a tunnel raid comes up some minutes after the attack sets off: a second wave from below. Setting `tunnel.speed`.
- The known reach counts hits from our men and vehicles, not from the guns' crews (shells from kilometres back). Read as "outside our firing range"; say if mortar and howitzer hits should count too.
- The bug hole's bug name is still `[NAME SLOT]`.

## Review (wave 1)
Read the whole diff. Fixed:
- **Guns made tunnels useless.** Every shell hit recorded the gun's range (kilometres) as "our reach" near the front, so no ground was ever out of reach and each tunnel came up where it went down. Now gun crews' hits are not recorded (Hive.cs `Stung`). New check `ShellsFromTheGunsDoNotPushTheKnownReachOut`, seen failing once with the fix taken out.
- **False alarm at the map's middle.** When a tunnel was given up during its digging or heaving second, the cleared slot was still "felt" at (0, 0) and could raise "The ground is shaking here" there. Now only live tunnels are felt.
- **Ground rose without end.** While a hole waited longer than `tunnel.warn` (slow difficulty delay, a full hand, or the "command the bugs" cheat) the mound kept rising each second. It now rises only for `tunnel.warn` seconds.
- **Ten-minute give-up teleport.** A nest that never reached its start went down there anyway, far from where it stood. It now goes down where it stands.
Left as is: the hole's attack order lands with the opening decision (one seat landing), not a second wait. Checks run once: the four tunnel checks and SaveTests.EverythingIsSavedOrMarked, all pass. The game was not run.
