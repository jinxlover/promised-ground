# b4-fence: report

Track b4-fence (wave 5), item 9's counter: the sonic fence, on power. Branch `track/b4-fence`, worktree `E:/Dirtside-data/wt/b4-fence`, cut from build4 f9e6b23 (after the wave 4 join). The game was never run.

## Done
- **Thump posts on power** (`War/BattleSim.War.Fence.cs`). A post every `fence.poleEvery` (40 m), both ends included. Each post must stand in a pole's supply square (the power step already asks `fence.kw` for each post). A post works while the fence stands, has power and isn't broken. With too little power it thumps more slowly.
- **Thumps:** every `fence.thumpEvery` (3 s), a `Thump` happening at the post's foot (Size = `fence.ringReach`, Other = fence, What = post). New posts start a little apart, so thumps ripple along the line.
- **Bands:** each stretch between two working posts holds a band `fence.bandHalf` (25 m) either side. A post without power, or broken, opens its two stretches. `BandBlocks` (asked by the tunnels for each step of a head) refuses any step that comes into a band deeper than it started. A head already inside one, under a fence built over a tunnel, may dig out but never further in. A closed ring keeps tunnels out completely: they come up outside it.
- **Heard by the Hive:** working posts fill the bands the tunnels track's `HearPosts` listens to (1500 m, `Know`).
- **Broken posts:** enemy blasts hurt the post nearest them. Past `fence.postHp` (300, new) the post breaks, the news says "A thump post is broken: the fence has a gap", and the fence is hurt too, so Engineers come to mend it. Mended whole, its posts stand again. Our own shells don't hurt it (the rule for all our buildings).
- **Words on the fence:** "Thump posts working: 3 of 9. Each post needs a pole's square on it" (or "Broken posts wait for Engineers").
- **Line building, priced per metre:** `sonic_fence` can now be built after research `thumpers`. Iron 3 and copper 1 for each 10 m, 0.5 s of work for each metre, the same as 12 iron, 4 copper and 20 s for each 40 m post. Laid on the ground: no digging, no cover (C0's `IsDug` already kept it out of `Lay` and cover).
- **Picture (stand-ins):** `Places/FenceDraw.cs`: a 6 m grey post on a dark foot plate, with an orange cap that is bright while it thumps and dull with no power. A broken post is a stump with its top lying beside it. A post not built yet is a pale stub. A thin line on the ground between posts is rust-orange where the band holds and grey at a gap. `Effects/EffectsPart.cs`: each thump makes a puff of pale dust at the foot and a ring of kicked-up dust that runs out to `ringReach` in three steps (the shockwave). It shows only where our side watches, at most 6 a tick.

## Files outside my list (smallest change each)
- `WarView.cs` (joint): `FenceView` gains `bool Broken = false` at the end.
- `War/Build4State.cs`: `FenceBook` gains its posts (`FencePost`) and a scratch copy (marked). `War/Build4Data.cs`: `FenceData.PostHp`. `data/battle/war.json`: the fence row and `fence.postHp`. `settings.json`: the postHp line.
- `War/BattleSim.War.cs`: the fence is not solid (it was a 1.2 m block at the middle of the line). Men walk past its posts.
- `War/BattleSim.War.Build.cs` (mine this wave): `StepFence` in the building step. `BlastWalls` hurts a fence at its posts, and `HurtWall` passes the hurt to the nearest post.
- `Places/WarYard.cs`: disposes FenceDraw.
- `War/BattleSim.War.HiveDig.cs` (tunnels' file): **`PlanTunnel` now goes round a fence's end at two corners of a square beyond it.** Before, the straight leg towards the point beyond the end clipped the last post's band, and the head gave up and came up at the fence's end. My first check caught this: the tunnel came up 119 m from the squad. Unavoidable for "they can tunnel around it". The tunnel checks still pass.

## Checks (`tests/Dirtside.Sim.Tests/B4FenceTests.cs`), each seen failing once
1. A tunnel whose straight way crosses a working band never enters it, goes round, and comes up by our squad. The Hive doesn't hear the posts (`tunnel.heard` 0), so the head runs into the fence unknowing. Seen failing twice: with `BandBlocks` broken (the head came within 1.3 m of the fence), and before the routing fix above (it came up 119 m off).
2. A closed ring round our squad: the head never gets in, and it comes up outside the ring's band. Seen failing with `BandBlocks` broken (3.5 m from the ring).
3. An unpowered middle post doesn't thump, its two stretches hold no band, and nothing is blocked there. A pole beside it closes the gap. 50 fence steps allocate nothing. Seen failing with power ignored ("the middle post works without a pole") and with `BandBlocks` broken.
Also run once: the four tunnel checks (I changed HiveDig.cs), `SaveTests.EverythingIsSavedOrMarked`, `EveryNumberIsDescribed...`. All pass. The solution builds with no new warnings.

## Lines for b4-docs (CONTROLS / HOW TO PLAY / BUILD4_TRY)
- "Sonic fence (after the research 'sonic fence'): draw it like a trench line. Every post needs power, so run a line of poles along it (hold Alt to see the poles' squares). Bugs can't tunnel under a stretch between two working posts; a ring of fence keeps tunnels out. The bugs hear it from far off."
- "The ground line is orange where the fence holds and grey at a gap. A dull cap means no power."

## Please try this in the game
1. Research steam power, listening and the sonic fence. Build a pump, boiler, engine and a line of small poles out to where tunnels come up.
2. Draw a fence along the poles. Do the posts rise as it's built? Do the caps light orange, and does each post thump every 3 s with a puff of dust and a ring running out? Is it easy to see?
3. Wait for an attack. Do tunnels come round the fence's ends (trembling rings beyond them), not under it?
4. Take down a pole beside a middle post (Power tab, "Take down a pole"). Does that cap go dull, the ground line turn grey there, and the fence say "Thump posts working: 4 of 5"? Do tunnels find the gap?
5. Close a ring of fence round a base. Do holes open only outside it?
6. Say if a long fence, or several, makes the game slow.

## Questions for the owner
1. Bugs don't chew the posts: the posts aren't solid (the ground keeps one solid block per building). Only enemy blasts break them. Should bugs attack the posts?
2. With too little power a post thumps more slowly but still holds its band. Or should a post on low power stop holding?
3. While a fence is in hand the power view doesn't open by itself (WarBar belongs to yards-look this wave). Hold Alt. Want it automatic?
4. Default kept: the thump only stops tunnels; it doesn't scare or hurt bugs above ground.

## Review (wave 5 review, read by hand)
Checked against the owner's words and plan R step 5: posts on power (a post per 40 m, each in a pole's square, kW each), thump every 3 s with ring and dust, bands between two working posts, an unpowered or broken post opens its two stretches, a closed ring keeps tunnels out, the Hive hears working posts within 1500 m, priced per 10 m and timed per metre like the other lines, left out of cover and digging, stand-ins as asked, `Thump` emitted, new state saved (posts) or marked (scratch), postHp in data and settings, no old/new switch, no allocation in the fence steps. All there.
- **Fixed: tunnels round a fence that bends.** The way round an end turned its square by the stretch the tunnel crossed, not the end stretch. Where a fence bends (an L, three sides of a box: two lines joined end to end) that put the first corner on the end post, inside the band, and the head gave up and came up at the fence. Now the square is turned by the end stretch, and the way first follows the fence on the head's side with a turning point outside each bend (`Bends`, `HeadSide` in `BattleSim.War.HiveDig.cs`). Straight fences plan exactly as before.
- New check `AWayRoundABentFenceKeepsOutOfItsBands`: an L fence, the head just outside its band; no leg of the planned way comes into a band. Seen failing with the bend points switched off (a leg came 3 m from a band). Fence, tunnel and probe checks run once after: 11 pass. Builds with no new warnings.
- Left as is (not a crash): a fence whose open end points away from the aim (the way must go round the end and come back along the far side) is not planned in one go; the head feels the band, plans again, and if blocked twice comes up outside the fence, which still keeps them from tunnelling under it.
