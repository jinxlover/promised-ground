using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using SquadOrder = Dirtside.Sim.Battle.Order;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, track men: kept poses, poses in the hit rolls, heavy wounds, healed men to workers, Hold under fire, forced orders, big drags. Crash and break checks only;
/// how it plays is the owner's to judge in the game. Each was seen failing once with its part broken on purpose (docs/reports/b5-men.md).</summary>
public class B5MenTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static Squad[] Squads(BattleSim s) => (Squad[])Field(s, "_squads");
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static float Apart(in Body a, float x, float z) => MathF.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));

    private static BattleSim War(int squads, params (string, float)[] more)
    {
        var n = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0 }; foreach (var (k, v) in more) n[k] = v;
        return BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 0, Stock: 4), BattleNumbers.Own(0, 0).Make(n));
    }
    private static Squad Rifles(BattleSim s, int k = 0) => Squads(s).Where(q => q.Able > 3 && q.Trade == Trade.Soldiers).ElementAt(k);
    private static IEnumerable<int> Able(BattleSim s, Squad q) { var b = Bodies(s); for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able) yield return i; }

    /// <summary>Sends the squad to open ground (Where 0 for most men), lets it arrive, then (hold) tells it Hold (H). The men standing in the open.</summary>
    private static int[] Open(BattleSim s, Squad q, bool hold)
    {
        var b = Bodies(s); int[] open = [];
        foreach (var (dx, dz) in new[] { (70f, 0f), (0f, 70f), (-70f, 0f), (0f, -70f), (110f, 60f) })
        {
            s.Give(new Dirtside.Sim.Order(OrderKind.Move, q.I, q.X + dx, q.Z + dz)); for (var t = 0; t < 20 * 60 && q.Order != SquadOrder.Hold; t++) s.Step(); Steps(s, 60);
            if (hold) { s.Give(new Dirtside.Sim.Order(OrderKind.Hold, q.I)); Steps(s, 80); }
            open = Able(s, q).Where(i => b[i].Where == 0 && !b[i].InTrench && b[i].Within < 0).ToArray(); if (open.Length >= 3) return open;
        }
        Assert.Fail($"no open ground found ({open.Length} men in the open)"); return open;
    }

    /// <summary>Item 2: out of cover each man keeps one pose while bugs come and go for a minute; a new order lets him pick again.</summary>
    [Fact]
    public void An_open_man_keeps_his_pose_for_a_minute_and_picks_again_after_an_order()
    {
        using var s = War(1); Steps(s, 40); var q = Rifles(s); var b = Bodies(s); var open = Open(s, q, hold: true);
        var pose = open.ToDictionary(i => i, i => b[i].Pose); var at = open.ToDictionary(i => i, i => b[i].PoseAt); Assert.All(open, i => Assert.Equal(q.Since, b[i].PoseAt));
        for (var t = 0; t < 20 * 60; t++)
        {
            var near = t / 100 % 2 == 0 ? 4 : 0; q.Near = near; q.Crowd = near; q.Heard = near; foreach (var i in open) b[i].Press = 0; // bugs come and go, nobody shoots at them
            s.Step(); foreach (var i in open) if (b[i].Able && b[i].Where == 0) Assert.True(b[i].Pose == pose[i], $"man {i} went from {pose[i]} to {b[i].Pose} at {t / 20f:0.0} s with no new order");
        }
        var differed = false;
        for (var n = 0; n < 4 && !differed; n++)
        {
            s.Give(new Dirtside.Sim.Order(OrderKind.Move, q.I, q.X + (n % 2 == 0 ? 25 : -25), q.Z)); for (var t = 0; t < 20 * 60 && q.Order != SquadOrder.Hold; t++) s.Step(); Steps(s, 60);
            var now = Able(s, q).Where(i => b[i].Where == 0 && !b[i].InTrench && at.ContainsKey(i)).ToArray(); Assert.NotEmpty(now);
            foreach (var i in now) { Assert.NotEqual(at[i], b[i].PoseAt); differed |= b[i].Pose != pose[i]; }
        }
        Assert.True(differed, "four new orders and not one man took another pose");
    }

    /// <summary>The owner's Q11: a prone man out of cover is harder to hit and aims better (tactics.json poses); in a trench or on the move his pose counts for nothing.</summary>
    [Fact]
    public void Poses_change_hits_and_aim()
    {
        using var s = War(1); Steps(s, 40); var b = Bodies(s); var v = Able(s, Rifles(s)).First(); ref var m = ref b[v];
        m.Where = 0; m.InTrench = false; m.Within = -1; m.Act = Act.Aim; m.Pose = BodyPose.Stand; Assert.Equal(1f, s.PoseHide(v)); Assert.Equal(1f, s.PoseAim(v));
        m.Pose = BodyPose.Prone; Assert.True(s.PoseHide(v) < 0.75f, $"prone: {s.PoseHide(v)} of hits still land"); Assert.True(s.PoseAim(v) < 0.9f, $"prone: spread times {s.PoseAim(v)}");
        m.Pose = BodyPose.Crouch; Assert.InRange(s.PoseHide(v), s.PoseHide(v), 0.95f); m.Act = Act.Run; Assert.Equal(1f, s.PoseHide(v)); m.Act = Act.Aim; m.InTrench = true; Assert.Equal(1f, s.PoseHide(v));
        // and the rolls use it: 4000 splinter rolls on a prone man land about half as often as on a standing one
        m.InTrench = false; var hits = new int[2]; for (var k = 0; k < 2; k++) { m.Pose = k == 0 ? BodyPose.Stand : BodyPose.Prone; var d = new Dice(9); for (var n = 0; n < 4000; n++) if (s.PoseHide(v) >= 1 || d.Chance(s.PoseHide(v))) hits[k]++; }
        Assert.True(hits[1] < hits[0] * 0.8f, $"standing {hits[0]}, prone {hits[1]}");
    }

    /// <summary>Item 25: a bandaged heavy wound lies and bleeds out over medics.heavyBleed when no medic comes (no hospital); a light one gets up in the field.</summary>
    [Fact]
    public void A_heavy_wound_bleeds_out_without_a_medic_and_a_light_one_gets_up()
    {
        using var s = War(1, ("war.medics.heavyBleed", 5), ("tactics.people.back", 3)); Steps(s, 40); var b = Bodies(s); var men = Able(s, Rifles(s)).Where(i => b[i].Role == Role.Rifleman).Take(2).ToArray();
        foreach (var (i, heavy) in new[] { (men[0], true), (men[1], false) }) { ref var g = ref b[i]; g.Down = g.Stable = true; g.Heavy = heavy; g.Bleed = 0; g.Work = 0; g.Hp = 30; g.VX = g.VZ = 0; g.Target = -1; g.Act = Act.Wounded; g.ActTime = 0; }
        var up = false; for (var t = 0; t < 20 * 8; t++) { s.Step(); up |= !b[men[1]].Down && b[men[1]].Alive; }
        Assert.True(b[men[0]].Act == Act.Dead, $"the heavy wound still lives after 8 s (down {b[men[0]].Down}, stable {b[men[0]].Stable})"); Assert.True(up, "the light wound never got up");
    }

    /// <summary>Item 25: a heavy wound is carried in by the medic and healed; his squad died meanwhile, so he comes out a worker (kit and rank gone).</summary>
    [Fact]
    public void A_healed_man_whose_squad_is_gone_becomes_a_worker()
    {
        using var s = War(1, ("war.medics.calm", 2), ("war.medics.heal", 3)); Steps(s, 40); var b = Bodies(s); var q = Rifles(s);
        var medic = Able(s, q).First(i => b[i].Role == Role.Medic); var v = Able(s, q).First(i => b[i].Role == Role.Rifleman);
        ref var g = ref b[v]; g.Down = g.Stable = g.Heavy = true; g.Bleed = 0; g.Work = 0; g.Hp = 30; g.VX = g.VZ = 0; g.Target = -1; g.Act = Act.Wounded; g.Level = 2; g.Kit = 1;
        var kinds = s.BuildingKinds; var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "hospital");
        var ward = s.GetType().GetMethod("Place", Any)!.Invoke(s, [kind, b[medic].X + 30, b[medic].Z, 0f, 1f])!; var number = (int)Field(ward, "Number");
        var inside = false; for (var t = 0; t < 20 * 120 && !inside; t++) { s.Step(); inside = b[v].Within == number; } Assert.True(inside, "the medic never carried him in");
        for (var i = q.First; i < q.First + q.Count; i++) if (i != v) { b[i].Act = Act.Dead; b[i].Down = false; } // his squad dies while he lies in the ward
        int Workers() => b.Count(x => x.Side == Side.Humans && x.Role == Role.Hand && x.Alive && !x.Gone); var before = Workers();
        for (var t = 0; t < 20 * 10 && !b[v].Gone; t++) s.Step();
        Assert.True(b[v].Gone && !b[v].Alive, $"he is still a soldier (within {b[v].Within}, down {b[v].Down})"); Assert.Equal(before + 1, Workers());
        var worker = Enumerable.Range(0, b.Length).Where(i => b[i].Role == Role.Hand && b[i].Alive && !b[i].Gone).OrderBy(i => Apart(b[i], b[v].X, b[v].Z)).First(); Assert.Equal(0, b[worker].Level); Assert.Equal(0, b[worker].Kit);
    }

    /// <summary>Item 26 and the owner's "Hold means hold": a shell about to land on a man in the open: he steps out of it; told Hold (H), he stays.</summary>
    [Fact]
    public void A_man_steps_out_of_a_shell_but_under_Hold_he_stays()
    {
        using var s = War(1); Steps(s, 40); var q = Rifles(s); var b = Bodies(s); var launch = s.GetType().GetMethod("Launch", Any, [typeof(int), typeof(float), typeof(float), typeof(float), typeof(int), typeof(float)])!;
        foreach (var hold in new[] { false, true })
        {
            var open = Open(s, q, hold); var v = open[0]; float x = b[v].X, z = b[v].Z;
            var torn = 3.2f * MathF.Cbrt(((IChanging)s).Data.Mortar.Kg); // the danger circle of a mortar bomb (BattleSim.SelfCare.cs)
            launch.Invoke(s, [1, x, z, 1.9f, v, 0f]); Steps(s, 36); // a mortar bomb (1), landing in 1.9 s; 1.8 s pass
            var moved = Apart(b[v], x, z); if (hold) Assert.True(moved < 1, $"under Hold he moved {moved:0.0} m"); else Assert.True(moved > torn, $"he moved only {moved:0.0} m, still inside the bomb's {torn:0.0} m");
            Steps(s, 100); if (!b[v].Able) return; // the bomb took him: the Hold half can't be asked of this squad any more
        }
    }

    /// <summary>The forced order: pinned men neither crawl nor take cover nor step aside on the way; on arrival it is over (self-care again).</summary>
    [Fact]
    public void A_forced_squad_takes_no_cover_until_it_arrives()
    {
        using var s = War(1); Steps(s, 40); var q = Rifles(s); var b = Bodies(s); var care = (byte[])Field(s, "_careKind");
        s.Give(new Dirtside.Sim.Order(OrderKind.Move, q.I, q.X + 90, q.Z + 20, Force: true)); s.Step(); Assert.True(q.Forced, "a double right-click's order isn't forced");
        var g = new GroupInfo[64]; var n = s.CopyGroups(g); Assert.Equal("Running (forced)", g[..n].First(x => x.Number == q.I).Doing);
        for (var t = 0; t < 20 * 90 && q.Order != SquadOrder.Hold; t++)
        {
            foreach (var i in Able(s, q)) b[i].Press = 1.2f; s.Step(); care = (byte[])Field(s, "_careKind");
            if (q.Order is SquadOrder.Reinforce) foreach (var i in Able(s, q)) { Assert.True(b[i].Act is not (Act.Crawl or Act.TakeCover), $"man {i} went to ground ({b[i].Act}) on a forced order at {t / 20f:0.0} s"); Assert.Equal(0, care[i]); }
        }
        Assert.Equal(SquadOrder.Hold, q.Order); Assert.False(q.Forced, "arrived and still forced");
    }

    /// <summary>Review: the owner's "a squad that fell back on its own holds where it fell back to": on arrival it is under Hold (H); a fall back the player ordered is not.</summary>
    [Fact]
    public void A_squad_that_fell_back_by_itself_holds_there()
    {
        using var s = War(1); Steps(s, 40); var q = Rifles(s);
        foreach (var own in new[] { true, false })
        {
            s.Give(new Dirtside.Sim.Order(OrderKind.Back, q.I)); s.Step(); Assert.Equal(SquadOrder.FallBack, q.Order);
            if (own) ((bool[])Field(s, "_fellBack"))[q.I] = true; // as Hopeless marks it
            for (var t = 0; t < 20 * 90 && q.Order == SquadOrder.FallBack; t++) s.Step(); Assert.Equal(SquadOrder.Hold, q.Order);
            Assert.Equal(own, q.Holds);
        }
    }

    /// <summary>Review: a man in the open with nothing to shoot still turns the way he is told (Face), his kept pose or not.</summary>
    [Fact]
    public void An_open_man_turns_to_a_Face_order()
    {
        using var s = War(1); Steps(s, 40); var q = Rifles(s); var b = Bodies(s); var open = Open(s, q, false);
        foreach (var yaw in new[] { 0f, MathF.PI / 2 })
        {
            s.Give(new Dirtside.Sim.Order(OrderKind.Face, q.I, q.X + MathF.Sin(yaw) * 40, q.Z + MathF.Cos(yaw) * 40)); Steps(s, 320); // idle men far from bugs think every 8th tick (BattleSim.War.Quiet.cs)
            var bad = new List<string>(); foreach (var i in open) { if (!b[i].Able || b[i].Act is not (Act.Idle or Act.Aim)) continue; var off = MathF.Abs(MathF.IEEERemainder(b[i].Yaw - q.Face, MathF.Tau)); if (off >= 0.5f) bad.Add( $"man {i} faces {off:0.00} rad off the order; act {b[i].Act} role {b[i].Role} post {q.PostYaw[b[i].Slot]:0.00} face {q.Face:0.00} arc {q.Arc:0.00} yaw {b[i].Yaw:0.00} seen {q.SeenN} pose {b[i].Pose} where {b[i].Where} order {q.Order} holds {q.Holds}"); } Assert.True(bad.Count == 0, $"{bad.Count} of {open.Length}: " + string.Join(" | ", bad));
        }
    }

    /// <summary>Item 29: a band of 40-odd men dragged along 80 m stands along all 80 m in one row (Loose too); three squads given one drag share one even line; a dragged ring has the dragged radius.</summary>
    [Fact]
    public void A_big_band_dragged_along_80_m_spreads_over_80_m()
    {
        using var s = War(4); Steps(s, 40); var all = Squads(s).Where(q => q.Able > 3 && q.Trade == Trade.Soldiers).Take(4).ToArray(); Assert.Equal(4, all.Length);
        var mid = new Vector2(all.Average(q => q.X), all.Average(q => q.Z)) + new Vector2(150, 0); Vector2 a = mid - new Vector2(0, 40), c = mid + new Vector2(0, 40); var ghosts = new PostGuess[512];
        (float Long, float Deep, float Closest) Spread(int n)
        {
            var on = ghosts[..n].Select(p => p.Z).ToArray(); var off = ghosts[..n].Select(p => p.X - mid.X).ToArray(); var close = float.MaxValue;
            for (var i = 0; i < n; i++) for (var j = i + 1; j < n; j++) close = MathF.Min(close, Vector2.Distance(new(ghosts[i].X, ghosts[i].Z), new(ghosts[j].X, ghosts[j].Z)));
            return (on.Max() - on.Min(), off.Max() - off.Min(), close);
        }
        // three squads, one drag (Line)
        var n3 = s.CopyPosts(all.Take(3).Select(q => new Dirtside.Sim.Order(OrderKind.Move, q.I, a.X, a.Y, c.X, c.Y, What: 1)).ToArray(), ghosts); var (l3, d3, c3) = Spread(n3);
        Assert.True(l3 > 74, $"three squads on an 80 m drag stand along {l3:0} m"); Assert.True(d3 < 8, $"... {d3:0} m deep"); Assert.True(c3 > 0.9f, $"two men {c3:0.0} m apart");
        // one band of all four (Loose)
        foreach (var q in all.Skip(1)) s.Give(new Dirtside.Sim.Order(OrderKind.Join, all[0].I, What: q.I)); s.Step(); var band = new int[8]; Assert.Equal(4, s.CopyBand(all[0].I, band));
        var men = all.Sum(q => q.Able); Assert.True(men >= 40, $"{men} men");
        var nb = s.CopyPosts(new Dirtside.Sim.Order(OrderKind.Move, all[0].I, a.X, a.Y, c.X, c.Y, What: 1, Shape: Formation.Loose), ghosts); Assert.Equal(men, nb); var (lb, db, cb) = Spread(nb);
        Assert.True(lb > 74, $"a band of {men} on an 80 m drag stands along {lb:0} m"); Assert.True(db < 8, $"... {db:0} m deep: rows"); Assert.True(cb > 0.9f, $"two men {cb:0.0} m apart");
        // a ring dragged 30 m from its middle
        var nr = s.CopyPosts(new Dirtside.Sim.Order(OrderKind.Move, all[0].I, mid.X, mid.Y, mid.X + 30, mid.Y, What: 1, Shape: Formation.Ring), ghosts); var r = ghosts[..nr].Select(p => Vector2.Distance(new(p.X, p.Z), mid)).ToArray();
        Assert.True(r.Average() > 26 && r.Average() < 34, $"a 30 m ring drag: men {r.Average():0} m from the middle");
    }
}
