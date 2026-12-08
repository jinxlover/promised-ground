using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 10: the Hive probes before an offensive (track probes). Does-it-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/b4-probes.md).</summary>
public class B4ProbeTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));

    /// <summary>A war where the Hive knows nothing yet: no guard ring (any place may be a target), every nest may go, no tunnels; the seat waits as usual.</summary>
    private static (BattleSim S, HiveMind M) Blank(int squads)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 600), With(("hive.hive.guard", 0), ("hive.hive.keep", 0), ("hive.hive.probe.byTunnel", 0))); for (var t = 0; t < 60; t++) s.Step(); // the Hive has counted its nests
        var m = (HiveMind)Field(s, "_hive"); m.Mind.Buildings.Clear(); Array.Clear(m.Mind.At); Array.Clear(m.Mind.Men); m.Now = null; return (s, m);
    }

    /// <summary>A lone depot of ours the Hive has just seen, where our ship stands.</summary>
    private static (float X, float Z) KnowADepot(BattleSim s, HiveMind m)
    {
        s.Building(s.War.Ours, out var ship); var depot = Array.FindIndex(s.Data.Buildings, b => b.Does == Purpose.Depot);
        m.Mind.Buildings.Add(new HiveKnows { Number = 999_999, Kind = depot, X = ship.X, Z = ship.Z, Tick = (int)s.Tick }); return (ship.X, ship.Z);
    }

    /// <summary>With its strength twice what it believes the depot needs, an unprobed Hive waits (it wants three times); each probe raises its confidence; after two it attacks.
    /// The probe's order passes the Seat.</summary>
    [Fact]
    public void AnUnprobedHiveWaitsAndProbesMakeItSureEnoughToAttack()
    {
        var (s, m) = Blank(0); using var _s = s; var (x, z) = KnowADepot(s, m); var strength = (int)Call(s, "FreeStrength")!; Assert.True(strength > 100, $"only {strength} free bugs");
        s.Data.Hive = s.Data.Hive with { Probe = s.Data.Hive.Probe! with { Base = strength / 2f, PerMan = 0, PerGun = 0, PerLine = 0 } };
        Call(s, "KnowSectors", strength); var need = (float)Call(s, "Believed", x, z, 0, 0, 0)!; Assert.Equal(strength / 2f, need, 1);
        var sector = (int)Call(s, "SectorAt", x, z, false)!; Assert.True(sector >= 0, "the depot made no sector");
        var sure0 = (float)Call(s, "Confidence", sector)!; Call(s, "NewAttack"); Assert.True(m.Now is null, $"it attacked a place it believed needs {need:F0} with {strength}, only {sure0 * 100:F0}% sure");
        // A probe goes, through the seat.
        Call(s, "SendProbes"); Assert.Equal(1, (int)Call(s, "ProbesOut")!); var probe = ((HiveProbe[])Field(s, "_probes")).First(p => p.State != 0);
        var seat = m.Seat; Assert.Contains(Enumerable.Range(0, seat.Count).Select(k => seat.Pending[(seat.Head + k) % Seat.Ring]), p => p.Group == probe.Nest);
        // It comes back, twice: each time it is surer.
        var sure = sure0; for (var n = 0; n < 2; n++)
        {
            var p = probe with { Contact = (int)s.Tick, SeenMost = 10 }; var args = new object?[] { p, p.Start, "test" }; typeof(BattleSim).GetMethod("EndProbe", Any)!.Invoke(s, args);
            // v0.1.2 (bugs W1): what it found reaches the Hive with its news (here: it has just come home).
            m.NestDelivered[p.Nest] = (int)s.Tick; typeof(BattleSim).GetMethod("Heard", Any)!.Invoke(s, [args[0], p.Start]);
            var now = (float)Call(s, "Confidence", sector)!; Assert.True(now > sure + 0.05f, $"probe {n + 1} left it {now * 100:F0}% sure (was {sure * 100:F0}%)"); sure = now;
        }
        Call(s, "NewAttack"); Assert.True(m.Now is not null, $"two fresh probes, {sure * 100:F0}% sure, {strength} against {need:F0}: still no attack");
    }

    /// <summary>What it believes a place needs comes from what it saw, never from what is there: our squads standing there unseen add nothing; seen, they do.
    /// And the probes' file never reads our side as it truly is.</summary>
    [Fact]
    public void WhatItBelievesComesOnlyFromWhatItSaw()
    {
        var (s, m) = Blank(3); using var _s = s; var q = ((Squad[])Field(s, "_squads")).First(x => x.Used > 0 && x.Able > 0 && x.Trade == Trade.Soldiers); var pd = s.Data.Hive.Probe!;
        Call(s, "KnowSectors", 1000); var unseen = (float)Call(s, "Believed", q.X, q.Z, 0, 0, 0)!; Assert.Equal(pd.Base, unseen, 1);
        Call(s, "Spotted", q.X, q.Z, 10, false, 0); Call(s, "KnowSectors", 1000); var seen = (float)Call(s, "Believed", q.X, q.Z, 0, 0, 0)!; Assert.Equal(pd.Base + pd.PerMan * 10, seen, 1);
        var dir = AppContext.BaseDirectory; while (dir is not null && !Directory.Exists(Path.Combine(dir, "src", "Dirtside.Sim"))) dir = Path.GetDirectoryName(dir); Assert.NotNull(dir);
        var code = File.ReadAllText(Path.Combine(dir!, "src", "Dirtside.Sim", "War", "BattleSim.War.HiveProbe.cs"));
        foreach (var truth in (string[])["_squads", "_b[", "!.Buildings", "w.Buildings", "Footsteps(", "FirstBug"]) Assert.False(code.Contains(truth, StringComparison.Ordinal), $"BattleSim.War.HiveProbe.cs reads \"{truth}\": our side as it truly is");
    }

    /// <summary>Defence (its need now hive.json probe.defend*): nests already defending are counted and sent on, so a threat held for a while doesn't pull ever more nests out. Seen failing once
    /// (the review found the counting loop lost behind a comment).</summary>
    [Fact]
    public void DefendersAlreadyOutAreCounted()
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 600), With(("hive.hive.probe.defendBase", 30), ("hive.hive.probe.defendPerMan", 0), ("hive.hive.probe.defendMargin", 1))); using var _s = s;
        for (var t = 0; t < 60; t++) s.Step(); var m = (HiveMind)Field(s, "_hive"); var p = m.Places[0];
        int Defending() { var n = 0; for (var i = 0; i < m.Doing.Length; i++) if (m.Doing[i] == HiveMind.Defending) n++; return n; }
        Call(s, "Spotted", p.X + 50, p.Z, 10, false, 0); Call(s, "Defend", false); var first = Defending(); Assert.True(first > 0, "nobody went out to defend");
        for (var k = 0; k < 3; k++) Call(s, "Defend", false); Assert.Equal(first, Defending());
    }
}
