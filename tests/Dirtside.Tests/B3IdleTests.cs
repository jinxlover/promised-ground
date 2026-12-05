using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 3, crowd-looks (item 9, looks only): the idle pose pick and its table. Code-stability checks, no game.</summary>
public class B3IdleTests
{
    /// <summary>Every place a man can idle has its own row and gives sound picks; the same man at the same tick always gets the same answer; and in a squad of
    /// twenty no two men change on the same tick, while each changes every 4 to 9 s.</summary>
    [Fact]
    public void Pick_covers_every_place_is_steady_and_never_changes_two_men_at_once()
    {
        var table = IdleTable.Default(); var rows = new List<int>();
        for (byte w = 0; w <= 5; w++) rows.Add(table.Row(w, null, null));
        foreach (var p in Enum.GetValues<Purpose>()) rows.Add(table.Row(5, p, null));
        rows.Add(table.Row(5, Purpose.Works, "gun_works"));
        Assert.Equal(rows.Count, rows.Distinct().Count());
        foreach (var row in rows)
        {
            Assert.InRange(row, 0, table.Rows - 1); var poses = new HashSet<IdlePose>();
            for (var id = 0; id < 200; id++)
            {
                var a = IdleLooks.Pick(table, row, id, id % 10, 1234 + id, false); var again = IdleLooks.Pick(IdleTable.Default(), row, id, id % 10, 1234 + id, false);
                Assert.Equal(a, again); Assert.True(Enum.IsDefined(a.Pose)); Assert.True(MathF.Abs(a.Yaw) <= table.Drift(row) + 1e-5f); Assert.False(a.Glasses); poses.Add(a.Pose);
            }
            Assert.True(poses.Count >= 2, $"row {row} always shows {poses.First()}");
        }
        var officer = IdleLooks.Pick(table, 0, 7, 0, 99, true); Assert.True(officer.Glasses); Assert.True(MathF.Abs(officer.Yaw) <= IdleLooks.Sweep + 1e-5f);

        const int men = 20; var was = new IdlePick[men]; var last = new long[men];
        for (var m = 0; m < men; m++) { was[m] = IdleLooks.Pick(table, 0, 5000 + m * 37, m, 0, false); last[m] = -1; }
        for (long tick = 1; tick < 20 * 120; tick++)
        {
            var changed = 0;
            for (var m = 0; m < men; m++)
            {
                var now = IdleLooks.Pick(table, 0, 5000 + m * 37, m, tick, false); if (now == was[m]) continue;
                changed++; was[m] = now; if (last[m] >= 0) Assert.InRange(tick - last[m], 4 * 20, 9 * 20); last[m] = tick;
            }
            Assert.True(changed <= 1, $"{changed} men of one squad changed on tick {tick}");
        }
        Assert.All(last, l => Assert.True(l > 0, "a man never changed"));
    }

    /// <summary>assets/anim/idles.json loads; a missing or broken file gives the built-in mix instead of a crash.</summary>
    [Fact]
    public void Idles_file_loads_and_a_missing_or_broken_one_falls_back()
    {
        var said = new List<string>(); var file = IdleTable.Load(Path.Combine(AssetFolder.Find(), "anim", "idles.json"), said.Add);
        Assert.True(file.FromFile, string.Join("; ", said)); Assert.Empty(said); Assert.True(file.Rows >= IdleTable.Default().Rows);
        var missing = IdleTable.Load(Path.Combine(Path.GetTempPath(), $"no-idles-{Guid.NewGuid():N}.json"), said.Add);
        Assert.False(missing.FromFile); Assert.Equal(IdleTable.Default().Rows, missing.Rows);
        var broken = Path.Combine(Path.GetTempPath(), $"broken-idles-{Guid.NewGuid():N}.json"); File.WriteAllText(broken, "{ \"where\": { \"open\": { \"cover\": \"lots\" ");
        try { var b = IdleTable.Load(broken, said.Add); Assert.False(b.FromFile); Assert.Equal(2, said.Count); }
        finally { File.Delete(broken); }
        // A purpose named by number that is no purpose (a slip in the file) is skipped, not a crash at load.
        var odd = IdleTable.Parse("{ \"purpose\": { \"99\": { \"idle\": 1 }, \"-1\": { \"aim\": 1 } } }"); Assert.Equal(IdleTable.Default().Rows, odd.Rows);
    }
}
