using System.Reflection;
using System.Text.Json;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Saving. If EverythingIsSavedOrMarked fails, read what it says; docs/SAVING.md has the rest.</summary>
public class SaveTests : IDisposable
{
    private static readonly SaveInfo Info = new("test", "own", new DateTime(2026, 12, 4), 1, "", "test");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside save tests", Guid.NewGuid().ToString("N")); private string New(string name) { Directory.CreateDirectory(_folder); return Path.Combine(_folder, name); }
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact]
    public void EverythingIsSavedOrMarked()
    {
        var f = SavedState.Faults(typeof(BattleSim)).Concat(SavedState.Strays(typeof(BattleSim).Assembly)).ToList(); Assert.True(f.Count == 0, "\n" + string.Join("\n", f)); Assert.True(SavedState.Kinds(typeof(BattleSim)) > 80, "hardly anything is reached from the war any more");
    }

    // ---- What the check must see. A check that never failed proves nothing.

    private interface IThing; private sealed class Other { public Timer? Clock; }
    private sealed class Bad { public Action? Todo; public IThing? Thing; public IReadOnlyList<int>? Row; public nint Place; public Other? Inner; [Made("by hand")] public Action? Fine; public int Good; }
    private sealed class Child : Parent { public new int Same; } private class Parent { public int Same; }
    [Fact]
    public void TheCheckSeesWhatCantBeSaved()
    {
        var f = SavedState.Faults(typeof(Bad)); foreach (var n in (string[])["Todo", "Thing", "Row", "Place", "Clock"]) Assert.Contains(f, x => x.Contains("." + n + " ")); Assert.Equal(5, f.Count); Assert.Single(SavedState.Faults(typeof(Child)));
        Assert.Contains(SavedState.Strays(typeof(SaveTests).Assembly), x => x.StartsWith("SaveTests.Forgotten ")); Assert.DoesNotContain(SavedState.Strays(typeof(SaveTests).Assembly), x => x.Contains("Remembered"));
    }
    private static int Forgotten; [Made("a test")] private static int Remembered; static SaveTests() { Forgotten++; Remembered++; }

    // ---- The same war

    /// <summary>A fight with everything in it: shells in the air, people falling, others on the ground, a building half built, craters, smoke.</summary>
    private static BattleSim Fight(int threads)
    {
        var s = BattleSim.NewWar(11, new WarSetup(Half: 600, Apart: 600, Squads: 8, Bugs: 1500), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.buildings.depot.seconds"] = 400, ["war.start.mortars"] = 4 }), threads); var n = s.War; s.Building(n.Ours, out var ship); s.Building(n.Theirs, out var hive); s.Do(new Cheat(CheatKind.CommandBugs, 1));
        s.Give(new Order(OrderKind.Build, -1, ship.X - 70, ship.Z + 90, What: WarTests.Kind(s, "depot"))); s.Give(new Order(OrderKind.Make, n.Ours, What: WarTests.Make(s, "squad"))); var mid = (ship.X + hive.X) / 2; for (var k = 0; k < 8; k++) s.Give(new Order(OrderKind.Attack, k, mid, ship.Z + (k - 4) * 25)); for (var k = 0; k < 12; k++) s.Give(new Order(OrderKind.Attack, s.FirstHousehold + k, mid + 40, ship.Z));
        var mortars = new GroupInfo[512]; var g = mortars[..s.CopyGroups(mortars)].First(x => x.Kind == GroupKind.Mortars).Number; var buildings = new BuildingNow[512];
        for (var i = 0; i < 6000; i++)
        {
            if (s.Tick % 200 == 0) { s.Give(new Order(OrderKind.Fire, g, mid + 30, ship.Z - 40, mid + 30, ship.Z + 40)); s.Do(new Cheat(CheatKind.Burst, X: mid + 50, Z: ship.Z + i % 30, Size: 1)); } s.Step();
            if (s.Tally.BugsLost < 50 || s.Tally.Down == 0 || (int)typeof(BattleSim).GetField("_flyN", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(s)! == 0) continue; var falls = false; foreach (ref readonly var b in s.Bodies) if (b.Act == Act.Dead && b.ActTime < 0.5f) falls = true;
            if (falls && buildings[..s.CopyBuildings(buildings)].Any(b => b.Built is > 0.05f and < 0.95f)) return s;
        }
        Assert.Fail($"no such moment: {s.Tally.BugsLost} bugs lost, {s.Tally.Down} down, {s.Tally.Blasts} blasts"); return s;
    }

    [Fact]
    public void TheSameWarGoesOnAfterLoading()
    {
        using var s = Fight(4); var file = New("a.war"); WarSave.Take(s, Info).Write(file); var then = s.Hash(); Assert.Equal("test", WarSave.Look(file).Info.Name); Assert.Equal(400, WarSave.Look(file).Changed["war.buildings.depot.seconds"]); WarSave.Check(file);
        using (var same = WarSave.Load(file, 2)) { Assert.Equal(then, same.Hash()); Assert.Empty(same.DiffersFrom(s)); } for (var i = 0; i < 2000; i++) s.Step(); var end = s.Hash(); Assert.NotEqual(then, end);
        foreach (var threads in (int[])[1, 10]) { using var l = WarSave.Load(file, threads); Assert.Equal(threads, l.Threads); for (var i = 0; i < 2000; i++) l.Step(); Assert.Empty(l.DiffersFrom(s)); Assert.Equal(end, l.Hash()); }
    }

    [Fact]
    public void AWarThatGoesOnWhileItIsWrittenIsSavedAsItWas()
    {
        using var s = Fight(4); string a = New("now.war"), b = New("later.war"); WarSave.Take(s, Info).Write(a); var save = WarSave.Take(s, Info); for (var i = 0; i < 300; i++) s.Step(); Assert.True(save.State.PagesTakenEarly > 20, "the ground didn't change meanwhile"); save.Write(b); using var x = WarSave.Load(a); using var y = WarSave.Load(b); Assert.Empty(x.DiffersFrom(y)); Assert.NotEmpty(x.DiffersFrom(s)); // and the comparison does see a difference
    }

    [Fact]
    public void ABrokenFileIsSaidToBeBrokenAndTheOldOneStays()
    {
        using var s = BattleSim.NewWar(3, new WarSetup(Half: 500, Apart: 400, Squads: 1, Bugs: 100)); s.Step(); var file = New("a.war"); WarSave.Take(s, Info).Write(file); var whole = File.ReadAllBytes(file); foreach (var at in (int[])[3, 40, whole.Length / 2, whole.Length - 2000]) { var b = (byte[])whole.Clone(); b[at] ^= 4; File.WriteAllBytes(file + "x", b); Assert.Throws<SaveTrouble>(() => WarSave.Check(file + "x")); Assert.Throws<SaveTrouble>(() => WarSave.Load(file + "x").Dispose()); }
        File.WriteAllBytes(file + "x", whole[..(whole.Length / 2)]); Assert.Throws<SaveTrouble>(() => WarSave.Check(file + "x")); using (File.Open(file + ".new", FileMode.Create, FileAccess.Write, FileShare.None)) Assert.ThrowsAny<IOException>(() => WarSave.Take(s, Info).Write(file)); Assert.Equal(whole, File.ReadAllBytes(file)); WarSave.Check(file); WarSave.Take(s, Info).Write(file); // a failed save keeps nothing back
        using var other = new BattleSim(new BattleSetup(1, 10, 10, BattleField.Barrows(1), 1)); Assert.Throws<SaveTrouble>(() => WarSave.Take(other, Info));
    }

    // ---- Older saves. Was and Now stand for the same type before and after a change.

    private enum Word1 { A, B } private enum Word2 { A, B, C } private enum Word3 { B, A }
    private struct Spot1 { public short N; public float X; public Word1 W; } private struct Spot2 { public float New; [Starts(-1)] public int Minus; public float X; public Word2 W; public short N; }
    private sealed class Was { public int Count; public Spot1[] Spots = []; public Spot1 One; public readonly int[,] Table = new int[2, 2]; public List<string> Words = []; public Was? Self; public Queue<int> Line = []; public Dictionary<int, string> Names = []; public int Useless; public (int, string) Pair; public int? Maybe; public Queue<int>?[] Rare = new Queue<int>?[300]; }
    [Dropped("Useless")] private sealed class Now { public float Added = 7; public List<string> Words = []; public int Count; public Spot2 One; public Spot2[] Spots = []; [Grows] public readonly int[,] Table = new int[2, 3]; public Now? Self; public Queue<int> Line = []; public Dictionary<int, string> Names = []; public List<int> More = [1]; public (int, string) Pair; public int? Maybe; public Queue<int>?[] Rare = new Queue<int>?[300]; }
    private sealed class Gone { public float Count; public Spot3 One; public readonly int[,] Table = new int[2, 2]; } private struct Spot3 { public Word3 W; }

    private static (MemoryStream, OldShapes) Keep(Was w, string to)
    {
        var s = new MemoryStream(); SavedState.Take(w).Write(s); s.Position = 0; var notes = System.Text.Encoding.UTF8.GetString(SavedState.Notes(typeof(Was))).Replace("SaveTests.Was", "SaveTests." + to); foreach (var n in (string[])["Word", "Spot"]) notes = notes.Replace($"SaveTests.{n}1", $"SaveTests.{n}{(to == "Now" ? 2 : 3)}"); return (s, SavedState.ReadNotes(System.Text.Encoding.UTF8.GetBytes(notes)));
    }

    [Fact]
    public void AnOlderSaveOpensWhenThingsWereOnlyAdded()
    {
        var w = new Was { Count = 5, Spots = [new() { N = 1, X = 2, W = Word1.B }, new() { N = 3, X = 4 }], One = new() { N = 9, X = 8 }, Words = ["a", "a", "b"], Line = new([3, 1, 2]), Names = new() { [4] = "four" }, Useless = 3, Pair = (6, "six"), Maybe = 12 }; w.Table[0, 1] = 1; w.Table[1, 0] = 2; w.Self = w; w.Rare[250] = w.Line;
        var (s, old) = Keep(w, "Now"); Assert.Empty(old.Troubles(SavedState.Reach(typeof(Now)))); var n = new Now(); n.Table[1, 2] = 77; SavedState.Fill(n, s, old); Assert.Same(n, n.Self); Assert.Same(n.Line, n.Rare[250]); Assert.Single(n.Rare, r => r is not null); Assert.Equal((5, 7f), (n.Count, n.Added)); Assert.Equal(w.Words, n.Words); Assert.Equal([3, 1, 2], n.Line); Assert.Equal("four", n.Names[4]); Assert.Equal([1], n.More); Assert.Equal((6, "six"), n.Pair); Assert.Equal(12, n.Maybe);
        Assert.Equal((2, (short)1, 2f, Word2.B, -1, 0f), (n.Spots.Length, n.Spots[0].N, n.Spots[0].X, n.Spots[0].W, n.Spots[0].Minus, n.Spots[0].New)); Assert.Equal((9, 8f, -1), (n.One.N, n.One.X, n.One.Minus)); Assert.Equal((1, 2, 0, 77), (n.Table[0, 1], n.Table[1, 0], n.Table[0, 2], n.Table[1, 2]));
    }

    [Fact]
    public void AnOlderSaveIsRefusedWhenThingsMeanSomethingElse()
    {
        var t = string.Join("\n", Keep(new Was(), "Gone").Item2.Troubles(SavedState.Reach(typeof(Gone)))); foreach (var x in (string[])["Count was Int32 and is Single", "Useless (Int32) is gone", "Word3.A was number 0 and is 1", "Spot3.X (Single) is gone"]) Assert.Contains(x, t);
    }
}
